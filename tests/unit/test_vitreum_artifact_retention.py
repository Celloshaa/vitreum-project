import importlib.util
import json
import os
from pathlib import Path
import subprocess

import pytest


def load(name):
    path = Path(__file__).resolve().parents[2] / "ops/development" / name
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def ready_state(root):
    sha = "a" * 40
    current = root / "releases" / sha
    current.mkdir(parents=True)
    (current / "manifest.json").write_text(json.dumps({"git_sha": sha}))
    (root / "current").symlink_to(current)
    (root / "ready.json").write_text(json.dumps({"git_sha": sha}))
    return current


def test_ready_cleanup_keeps_current_state_and_new_transfers(tmp_path):
    current = ready_state(tmp_path)
    old = []
    for folder in ("releases", "incoming", "downloads", "artifact-downloads"):
        path = tmp_path / folder / ("b" * 40)
        path.mkdir(parents=True)
        (path / "build").write_text("obsolete")
        os.utime(path, ns=(1, 1))
        old.append(path)
    newer = tmp_path / "incoming" / ("c" * 40)
    newer.mkdir()
    boundary = (tmp_path / "ready.json").stat().st_mtime_ns
    os.utime(newer, ns=(boundary + 1, boundary + 1))
    for name in ("postgres-data", "browser-profiles", "secrets", "logs"):
        (tmp_path / name).mkdir()
        (tmp_path / name / "keep").write_text("durable")
    outside = tmp_path / "durable"
    outside.mkdir()
    (tmp_path / "releases" / ("d" * 40)).symlink_to(outside)
    cleanup = load("prune-builds.py").prune_builds
    assert len(cleanup(tmp_path)) == 4
    assert all(not path.exists() for path in old)
    assert current.exists() and newer.exists() and outside.exists()
    assert all((tmp_path / name / "keep").read_text() == "durable"
               for name in ("postgres-data", "browser-profiles", "secrets", "logs"))
    assert cleanup(tmp_path) == []


def test_cleanup_retains_rollback_release_and_prunes_actual_build_layouts(tmp_path):
    ready_state(tmp_path)
    previous = tmp_path / "releases" / ("b" * 40)
    previous.mkdir()
    (previous / "manifest.json").write_text(json.dumps({"git_sha": "b" * 40}))
    (tmp_path / "previous").symlink_to(previous)
    old_sha = "c" * 40
    old = [
        tmp_path / "releases" / old_sha,
        tmp_path / "incoming" / f"artifact-{old_sha}",
        tmp_path / "incoming" / f"extracted-{old_sha}",
        tmp_path / "incoming" / f"vitreum-{old_sha}.tar.gz",
        tmp_path / "incoming" / "codex.Ab12Cd",
        tmp_path / "incoming" / f".staging-{old_sha}-abc123",
        tmp_path / "artifact-downloads" / old_sha[:7],
        tmp_path / "diagnostics" / f"{old_sha[:7]}-artifact",
    ]
    for path in old:
        if path.suffix == ".gz":
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text("obsolete")
        else:
            path.mkdir(parents=True)
            (path / "build").write_text("obsolete")
        os.utime(path, ns=(1, 1))
    consumed_artifacts = [
        tmp_path / "artifact-downloads" / ("a" * 7),
        tmp_path / "artifact-downloads" / ("b" * 7),
    ]
    for path in consumed_artifacts:
        path.mkdir(parents=True)
        os.utime(path, ns=(1, 1))
    retained_diagnostic = tmp_path / "diagnostics" / "ux-audit-keep"
    retained_diagnostic.mkdir()
    removed = load("prune-builds.py").prune_builds(tmp_path)
    assert {entry for entry in removed} == {
        f"releases/{old_sha}", f"incoming/artifact-{old_sha}",
        f"incoming/extracted-{old_sha}", f"incoming/vitreum-{old_sha}.tar.gz",
        "incoming/codex.Ab12Cd", f"incoming/.staging-{old_sha}-abc123",
        f"artifact-downloads/{old_sha[:7]}",
        f"artifact-downloads/{'a' * 7}", f"artifact-downloads/{'b' * 7}",
        f"diagnostics/{old_sha[:7]}-artifact",
    }
    assert all(not path.exists() for path in old)
    assert all(not path.exists() for path in consumed_artifacts)
    assert previous.exists() and retained_diagnostic.exists()


def test_cleanup_rejects_invalid_rollback_before_deleting(tmp_path):
    ready_state(tmp_path)
    old = tmp_path / "releases" / ("b" * 40)
    old.mkdir()
    (tmp_path / "previous").symlink_to(tmp_path / "missing")
    with pytest.raises(FileNotFoundError):
        load("prune-builds.py").prune_builds(tmp_path)
    assert old.exists()


def test_cleanup_rejects_unready_release_before_deleting(tmp_path):
    ready_state(tmp_path)
    old = tmp_path / "releases" / ("b" * 40)
    old.mkdir()
    (tmp_path / "ready.json").write_text(json.dumps({"git_sha": "b" * 40}))
    with pytest.raises(ValueError, match="matching current and ready"):
        load("prune-builds.py").prune_builds(tmp_path)
    assert old.exists()


def test_activation_keeps_rollback_and_is_idempotent_for_the_same_release(tmp_path):
    scripts = Path(__file__).resolve().parents[2] / "ops/development"
    state_root = tmp_path / "state"
    env = {**os.environ, "VITREUM_STATE_ROOT": str(state_root)}

    def artifact(sha):
        source = tmp_path / f"artifact-{sha[:7]}"
        (source / "backend").mkdir(parents=True, exist_ok=True)
        (source / "frontend").mkdir(exist_ok=True)
        (source / "deployment").mkdir(exist_ok=True)
        (source / "backend/Vitreum.Host").write_text("binary")
        (source / "frontend/index.html").write_text("app")
        for name in ("run-stack.sh", "activate-release.sh", "rollback-release.sh"):
            (source / "deployment" / name).write_text("#!/usr/bin/env bash\n")
        (source / "manifest.json").write_text(json.dumps({"git_sha": sha}))
        return source

    def run(script, *args):
        completed = subprocess.run(
            ["bash", str(scripts / script), *map(str, args)],
            env=env, check=True, capture_output=True, text=True,
        )
        return completed.stdout.strip()

    first, second = "a" * 40, "b" * 40
    first_target = state_root / "releases" / first
    second_target = state_root / "releases" / second
    assert run("activate-release.sh", artifact(first), first) == str(first_target)
    assert (state_root / "current").resolve() == first_target
    assert not (state_root / "previous").exists()
    assert os.access(first_target / "backend/Vitreum.Host", os.X_OK)

    assert run("activate-release.sh", artifact(second), second) == str(second_target)
    assert (state_root / "current").resolve() == second_target
    assert (state_root / "previous").resolve() == first_target
    assert run("activate-release.sh", artifact(second), second) == str(second_target)
    assert (state_root / "previous").resolve() == first_target
    assert sorted(path.name for path in (state_root / "releases").iterdir()) == sorted([first, second])

    assert run("rollback-release.sh") == str(first_target)
    assert (state_root / "current").resolve() == first_target
    assert (state_root / "previous").resolve() == second_target


def test_deploy_rejects_unverified_archive_before_activation(tmp_path):
    scripts = Path(__file__).resolve().parents[2] / "ops/development"
    state_root = tmp_path / "state"
    state_root.mkdir()
    completed = subprocess.run(
        ["bash", str(scripts / "deploy-release.sh"), "-", "a" * 40, "0" * 64],
        input=b"not an archive",
        env={**os.environ, "VITREUM_STATE_ROOT": str(state_root)},
        capture_output=True,
    )
    assert completed.returncode == 65
    assert not (state_root / "releases").exists()
    assert not (state_root / "current").exists()
    assert not (state_root / "incoming").exists() or not any(
        path.name.startswith((".deploy-", ".extract-"))
        for path in (state_root / "incoming").iterdir()
    )


def test_ssh_deploy_command_accepts_only_exact_deploy_shape(tmp_path):
    scripts = Path(__file__).resolve().parents[2] / "ops/development"
    fake = tmp_path / "fake-deploy.sh"
    fake.write_text('#!/usr/bin/env bash\nprintf "%s|" "$@"; cat\n')
    sha, checksum = "a" * 40, "b" * 64
    accepted = subprocess.run(
        ["bash", str(scripts / "ssh-deploy-command.sh")],
        input="payload",
        env={**os.environ, "SSH_ORIGINAL_COMMAND": f"deploy {sha} {checksum}",
             "VITREUM_DEPLOY_SCRIPT": str(fake)},
        check=True, capture_output=True, text=True,
    )
    assert accepted.stdout == f"-|{sha}|{checksum}|payload"
    for command in ("", "deploy x y", f"deploy {sha} {checksum}; id", "bash -c id"):
        rejected = subprocess.run(
            ["bash", str(scripts / "ssh-deploy-command.sh")],
            env={**os.environ, "SSH_ORIGINAL_COMMAND": command,
                 "VITREUM_DEPLOY_SCRIPT": str(fake)},
            capture_output=True, text=True,
        )
        assert rejected.returncode == 64


def test_ci_cleanup_keeps_latest_environment_builds_and_inflight_runs():
    runs = [dict(id=i, head_branch=branch, status=status, conclusion=conclusion,
                 created_at=f"2026-12-{i:02}") for i, branch, status, conclusion in (
                     (1, "dev", "completed", "success"),
                     (2, "main", "completed", "success"),
                     (3, "dev", "completed", "success"),
                     (4, "dev", "in_progress", None),
                     (5, "task/old", "completed", "success"))]
    def artifact(i, run, prefix="vitreum"):
        sha = str(run) * 40
        return dict(id=i, name=f"{prefix}-{sha}", created_at=f"2026-12-{i:02}",
                    workflow_run=dict(id=run, head_sha=sha))
    artifacts = [artifact(1, 1), artifact(2, 2), artifact(3, 3), artifact(4, 4),
                 artifact(5, 5), artifact(6, 1, "backend-openapi"),
                 artifact(7, 3, "backend-openapi"), artifact(8, 1, "owner-output")]
    select = load("prune-ci-artifacts.py").obsolete_artifacts
    assert {a["id"] for a in select(artifacts, runs)} == {1, 5, 6}
    # A newly uploaded build can prune predecessors before its job completes.
    assert {a["id"] for a in select(artifacts, runs, current_run=4)} == {1, 3, 5, 6, 7}


def test_ci_pagination_reads_all_pages_without_version_specific_flags(monkeypatch):
    module = load("prune-ci-artifacts.py")
    def output(args, **kwargs):
        assert args == ["gh", "api", "--paginate", "repos/owner/repo/actions/artifacts"]
        return '{"artifacts":[{"id":1}]}\n {"artifacts":[{"id":2}]}'
    monkeypatch.setattr(module.subprocess, "check_output", output)
    assert module.pages("repos/owner/repo/actions/artifacts", "artifacts") == [{"id": 1}, {"id": 2}]
