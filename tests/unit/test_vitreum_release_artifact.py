import hashlib
import importlib.util
import io
import json
from pathlib import Path
import tarfile

import pytest


SHA = "a" * 40
ENVIRONMENT = "development"
DEFAULT = object()


def load():
    path = Path(__file__).resolve().parents[2] / "ops/development/verify-release-artifact.py"
    spec = importlib.util.spec_from_file_location("verify_release_artifact", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def add_member(archive, name, content):
    data = content if isinstance(content, bytes) else content.encode("utf-8")
    info = tarfile.TarInfo(name)
    info.size = len(data)
    info.mode = 0o644
    archive.addfile(info, io.BytesIO(data))


def create_artifact(tmp_path, *, manifest=DEFAULT, members=None, name=None):
    archive_path = tmp_path / (name or f"vitreum-{SHA}.tar.gz")
    artifact_manifest = {"git_sha": SHA, "environment_target": ENVIRONMENT}
    if manifest is not DEFAULT:
        artifact_manifest = manifest
    with tarfile.open(archive_path, "w:gz") as archive:
        if members is None:
            if artifact_manifest is not None:
                add_member(archive, "manifest.json", json.dumps(artifact_manifest))
            add_member(archive, "backend/Vitreum.Host", b"self-contained-host")
            add_member(archive, "frontend/index.html", "<!doctype html>")
            add_member(archive, "runtime/node/bin/node", b"node")
            add_member(archive, "deployment/run-stack.sh", b"#!/usr/bin/env bash")
            add_member(archive, "postgres/root/usr/lib/postgresql/15/bin/postgres", b"postgres")
        else:
            for member_name, content in members:
                add_member(archive, member_name, content)
    digest = hashlib.sha256(archive_path.read_bytes()).hexdigest()
    checksum_path = tmp_path / f"{archive_path.name}.sha256"
    checksum_path.write_text(f"{digest}  {archive_path.name}\n", encoding="utf-8")
    return archive_path, checksum_path, digest


def verify(archive_path, checksum_path, *, sha=SHA, environment=ENVIRONMENT):
    return load().verify_release_artifact(archive_path, checksum_path, sha, environment)


def test_verifies_release_archive_checksum_paths_and_manifest(tmp_path):
    archive_path, checksum_path, _ = create_artifact(tmp_path)
    verify(archive_path, checksum_path)


@pytest.mark.parametrize(
    "referenced_name",
    [f"/tmp/vitreum-{SHA}.tar.gz", f"incoming/vitreum-{SHA}.tar.gz", f"./vitreum-{SHA}.tar.gz"],
)
def test_rejects_checksum_entry_with_qualified_archive_path(tmp_path, referenced_name):
    archive_path, checksum_path, digest = create_artifact(tmp_path)
    checksum_path.write_text(f"{digest}  {referenced_name}\n", encoding="utf-8")
    with pytest.raises(ValueError, match="checksum file references"):
        verify(archive_path, checksum_path)


def test_rejects_archive_checksum_mismatch(tmp_path):
    archive_path, checksum_path, _ = create_artifact(tmp_path)
    checksum_path.write_text(f"{'b' * 64}  {archive_path.name}\n", encoding="utf-8")
    with pytest.raises(ValueError, match="checksum mismatch"):
        verify(archive_path, checksum_path)


def test_rejects_archive_with_nested_instead_of_root_manifest(tmp_path):
    manifest = json.dumps({"git_sha": SHA, "environment_target": ENVIRONMENT})
    archive_path, checksum_path, _ = create_artifact(
        tmp_path,
        members=[
            ("nested/manifest.json", manifest),
            ("backend/Vitreum.Host", b"self-contained-host"),
        ],
    )
    with pytest.raises(ValueError, match="root manifest.json is missing"):
        verify(archive_path, checksum_path)


@pytest.mark.parametrize(
    ("manifest", "message"),
    [
        ({"git_sha": "b" * 40, "environment_target": ENVIRONMENT}, "git_sha mismatch"),
        ({"git_sha": SHA, "environment_target": "production"}, "environment_target mismatch"),
    ],
)
def test_rejects_manifest_sha_or_environment_mismatch(tmp_path, manifest, message):
    archive_path, checksum_path, _ = create_artifact(tmp_path, manifest=manifest)
    with pytest.raises(ValueError, match=message):
        verify(archive_path, checksum_path)


def test_rejects_archive_with_unsafe_member_path(tmp_path):
    manifest = json.dumps({"git_sha": SHA, "environment_target": ENVIRONMENT})
    archive_path, checksum_path, _ = create_artifact(
        tmp_path,
        members=[
            ("manifest.json", manifest),
            ("../escape.txt", "unsafe"),
        ],
    )
    with pytest.raises(ValueError, match="unsafe archive member path"):
        verify(archive_path, checksum_path)


def test_rejects_archive_missing_required_root_entries(tmp_path):
    manifest = json.dumps({"git_sha": SHA, "environment_target": ENVIRONMENT})
    archive_path, checksum_path, _ = create_artifact(
        tmp_path,
        members=[
            ("manifest.json", manifest),
            ("backend/Vitreum.Host", b"self-contained-host"),
        ],
    )
    with pytest.raises(ValueError, match="missing required root entries: frontend, runtime, deployment, postgres"):
        verify(archive_path, checksum_path)


def test_rejects_archive_named_for_another_sha(tmp_path):
    archive_path, checksum_path, _ = create_artifact(
        tmp_path,
        name=f"vitreum-{'b' * 40}.tar.gz",
    )
    with pytest.raises(ValueError, match="archive name"):
        verify(archive_path, checksum_path)
