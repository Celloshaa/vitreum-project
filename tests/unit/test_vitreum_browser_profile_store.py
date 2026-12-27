from __future__ import annotations

import hashlib
import io
import json
import zipfile
from pathlib import Path

import pytest
from cryptography.fernet import Fernet

from vitreum.browser.profile_store import PortableProfileStore, ProfileArtifactError


def _write_artifact(
    artifacts_root: Path,
    key: bytes,
    *,
    profile_id: str = "tenant-a",
    metadata_profile_id: str | None = None,
    files: dict[str, str] | None = None,
) -> tuple[Path, str]:
    payload = dict(files or {"Default/Cookies": "session-marker"})
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", compression=zipfile.ZIP_DEFLATED) as archive:
        archive.writestr(
            ".vitreum-profile-artifact.json",
            json.dumps(
                {"version": 1, "profileId": metadata_profile_id or profile_id}
            ),
        )
        for name, content in payload.items():
            archive.writestr(name, content)
    sealed = Fernet(key).encrypt(buffer.getvalue())
    artifacts_root.mkdir(parents=True, exist_ok=True)
    artifact = artifacts_root / f"{profile_id}.profile.enc"
    artifact.write_bytes(sealed)
    return artifact, hashlib.sha256(sealed).hexdigest()


def test_legacy_artifact_reader_verifies_and_restores_current_profile_data(
    tmp_path: Path,
) -> None:
    key = Fernet.generate_key()
    artifacts_root = tmp_path / "artifacts"
    artifact, digest = _write_artifact(
        artifacts_root,
        key,
        files={
            "Default/Cookies": "session-marker",
            "Default/Local Storage/leveldb/000001.log": "local-state-marker",
        },
    )
    original_artifact = artifact.read_bytes()
    store = PortableProfileStore(artifacts_root, key=key)

    assert store.verify_artifact("tenant-a") == digest
    assert store.exists("tenant-a") is True

    destination = tmp_path / "restored"
    assert store.restore("tenant-a", destination) is True
    assert (destination / "Default" / "Cookies").read_text(encoding="utf-8") == "session-marker"
    assert (
        destination / "Default" / "Local Storage" / "leveldb" / "000001.log"
    ).read_text(encoding="utf-8") == "local-state-marker"
    assert artifact.read_bytes() == original_artifact


def test_legacy_artifact_cannot_be_restored_under_another_identity(
    tmp_path: Path,
) -> None:
    key = Fernet.generate_key()
    artifacts_root = tmp_path / "artifacts"
    artifact, _ = _write_artifact(artifacts_root, key, profile_id="tenant-a")
    store = PortableProfileStore(artifacts_root, key=key)
    store.artifact_path("scout-a").write_bytes(artifact.read_bytes())

    destination = tmp_path / "restored-scout"
    with pytest.raises(ProfileArtifactError, match="identity"):
        store.restore("scout-a", destination)
    assert not destination.exists()


def test_legacy_artifact_verification_requires_chrome_storage(tmp_path: Path) -> None:
    key = Fernet.generate_key()
    artifacts_root = tmp_path / "artifacts"
    _write_artifact(
        artifacts_root,
        key,
        files={"Default/Preferences": "{}"},
    )
    store = PortableProfileStore(artifacts_root, key=key)

    with pytest.raises(ProfileArtifactError, match="required profile storage"):
        store.verify_artifact("tenant-a")


def test_legacy_artifact_reader_requires_an_explicit_key(tmp_path: Path) -> None:
    with pytest.raises(ProfileArtifactError, match="explicitly supplied"):
        PortableProfileStore(tmp_path / "artifacts")
