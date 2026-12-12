import importlib.util
import json
import os
from pathlib import Path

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


def test_cleanup_rejects_unready_release_before_deleting(tmp_path):
    ready_state(tmp_path)
    old = tmp_path / "releases" / ("b" * 40)
    old.mkdir()
    (tmp_path / "ready.json").write_text(json.dumps({"git_sha": "b" * 40}))
    with pytest.raises(ValueError, match="matching current and ready"):
        load("prune-builds.py").prune_builds(tmp_path)
    assert old.exists()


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
