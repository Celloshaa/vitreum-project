from __future__ import annotations

import hashlib
import io
import json
import os
import zipfile
from pathlib import Path

import pytest
from cryptography.fernet import Fernet

from vitreum.browser import (
    LegacyProfileMigrationError,
    migrate_legacy_profile,
)


PROFILE_ID = "legacy-account"
USER_ID = "12345678-1234-5678-9abc-def012345678"
USER_HEX = "12345678123456789abcdef012345678"
NATIVE_ID = "23634762195"
PLATFORM_ID = "platform-a"


def _advanced_marker(platform_id: str = PLATFORM_ID) -> str:
    return json.dumps(
        {
            "version": 1,
            "platformUserId": platform_id,
            "verifiedAt": 1766700000,
        }
    )


def _write_raw_profile(
    profiles_root: Path,
    *,
    profile_id: str = PROFILE_ID,
    cookies: str | None = "raw-cookie",
    include_markers: bool = True,
) -> Path:
    raw = profiles_root / profile_id
    cookies_path = raw / "Default" / "Cookies"
    cookies_path.parent.mkdir(parents=True, exist_ok=True)
    if cookies is not None:
        cookies_path.write_text(cookies, encoding="utf-8")
    preferences = raw / "Default" / "Preferences"
    preferences.write_text("{}", encoding="utf-8")
    local_storage = raw / "Default" / "Local Storage" / "leveldb" / "000001.log"
    local_storage.parent.mkdir(parents=True, exist_ok=True)
    local_storage.write_text("site-state", encoding="utf-8")
    cache = raw / "Default" / "Cache" / "cache.bin"
    cache.parent.mkdir(parents=True, exist_ok=True)
    cache.write_text("cache-state", encoding="utf-8")
    if include_markers:
        (raw / ".vitreum-advanced-auth.json").write_text(
            _advanced_marker(),
            encoding="utf-8",
        )
        (raw / ".vitreum-browser-auth.json").write_text(
            json.dumps(
                {
                    "version": 1,
                    "profileId": profile_id,
                    "platformUserId": PLATFORM_ID,
                }
            ),
            encoding="utf-8",
        )
        (raw / "SingletonLock").write_text("lock", encoding="utf-8")
        (raw / "DevToolsActivePort").write_text("9222", encoding="utf-8")
        (raw / "legacy.profile.lock").write_text("lock", encoding="utf-8")
        (raw / "legacy.profile-state.json").write_text("{}", encoding="utf-8")
    return raw


def _write_artifact(
    artifacts_root: Path,
    key: bytes,
    *,
    profile_id: str = PROFILE_ID,
    files: dict[str, str] | None = None,
    metadata_profile_id: str | None = None,
) -> tuple[Path, str]:
    payload = dict(
        files
        or {
            "Default/Cookies": "artifact-cookie",
            "Default/Preferences": "{}",
            "Default/Local Storage/leveldb/000001.log": "artifact-site-state",
            ".vitreum-advanced-auth.json": _advanced_marker(),
            ".vitreum-browser-auth.json": json.dumps(
                {
                    "version": 1,
                    "profileId": profile_id,
                    "platformUserId": PLATFORM_ID,
                }
            ),
            "SingletonLock": "lock",
            "DevToolsActivePort": "9222",
            "artifact.profile.lock": "lock",
            "artifact.profile-state.json": "{}",
        }
    )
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


def _write_state_marker(
    profiles_root: Path,
    digest: str,
    *,
    profile_id: str = PROFILE_ID,
    state: str = "clean",
) -> Path:
    profiles_root.mkdir(parents=True, exist_ok=True)
    marker = profiles_root / f".{profile_id}.profile-state.json"
    marker.write_text(
        json.dumps(
            {
                "version": 1,
                "profileId": profile_id,
                "state": state,
                "artifactDigest": digest,
            }
        ),
        encoding="utf-8",
    )
    return marker


def _migrate(
    tmp_path: Path,
    *,
    profiles_root: Path | None = None,
    artifacts_root: Path | None = None,
    destination_root: Path | None = None,
    **kwargs: object,
):
    return migrate_legacy_profile(
        str(kwargs.pop("legacy_profile_id", PROFILE_ID)),
        str(kwargs.pop("internal_user_id", USER_ID)),
        str(kwargs.pop("verified_instagram_id", NATIVE_ID)),
        legacy_profiles_root=profiles_root or tmp_path / "legacy-profiles",
        legacy_artifacts_root=artifacts_root or tmp_path / "legacy-artifacts",
        destination_profiles_root=destination_root or tmp_path / "profiles",
        **kwargs,
    )


def test_artifact_migration_restores_raw_profile_and_strips_markers(
    tmp_path: Path,
) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    artifacts_root = tmp_path / "legacy-artifacts"
    key = Fernet.generate_key()
    artifact, digest = _write_artifact(artifacts_root, key)
    state_marker = _write_state_marker(profiles_root, digest)
    original_artifact = artifact.read_bytes()
    original_state = state_marker.read_bytes()

    result = _migrate(
        tmp_path,
        profiles_root=profiles_root,
        artifacts_root=artifacts_root,
        key=key,
    )

    destination = tmp_path / "profiles" / USER_HEX / f"account_{NATIVE_ID}"
    assert result.status == "migrated"
    assert result.source == "artifact"
    assert result.destination == destination
    assert (destination / "Default" / "Cookies").read_text(encoding="utf-8") == "artifact-cookie"
    assert (
        destination / "Default" / "Local Storage" / "leveldb" / "000001.log"
    ).read_text(encoding="utf-8") == "artifact-site-state"
    for marker in (
        ".vitreum-advanced-auth.json",
        ".vitreum-browser-auth.json",
        "SingletonLock",
        "DevToolsActivePort",
        "artifact.profile.lock",
        "artifact.profile-state.json",
    ):
        assert not (destination / marker).exists(), marker
    assert artifact.read_bytes() == original_artifact
    assert state_marker.read_bytes() == original_state

    repeated = _migrate(
        tmp_path,
        profiles_root=profiles_root,
        artifacts_root=artifacts_root,
        key=key,
    )
    assert repeated.status == "already_present"
    assert repeated.digest == result.digest


def test_raw_migration_preserves_cache_and_source_without_copying_markers(
    tmp_path: Path,
) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    raw = _write_raw_profile(profiles_root)
    original_cookies = (raw / "Default" / "Cookies").read_bytes()
    original_markers = sorted(path.name for path in raw.iterdir())

    result = _migrate(
        tmp_path,
        profiles_root=profiles_root,
        artifacts_root=tmp_path / "missing-artifacts",
        source="raw",
    )

    destination = tmp_path / "profiles" / USER_HEX / f"account_{NATIVE_ID}"
    assert result.status == "migrated"
    assert result.source == "raw"
    assert (destination / "Default" / "Cookies").read_bytes() == original_cookies
    assert (destination / "Default" / "Cache" / "cache.bin").read_text(encoding="utf-8") == "cache-state"
    assert not (destination / ".vitreum-advanced-auth.json").exists()
    assert not (destination / ".vitreum-browser-auth.json").exists()
    assert not (destination / "SingletonLock").exists()
    assert sorted(path.name for path in raw.iterdir()) == original_markers
    assert (raw / ".vitreum-advanced-auth.json").is_file()


def test_migration_is_idempotent_and_refuses_newer_destination_data(
    tmp_path: Path,
) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    _write_raw_profile(profiles_root)
    first = _migrate(
        tmp_path,
        profiles_root=profiles_root,
        artifacts_root=tmp_path / "missing-artifacts",
        source="raw",
    )
    repeated = _migrate(
        tmp_path,
        profiles_root=profiles_root,
        artifacts_root=tmp_path / "missing-artifacts",
        source="raw",
    )
    assert repeated.status == "already_present"
    assert repeated.digest == first.digest

    cookies = first.destination / "Default" / "Cookies"
    cookies.write_text("newer-raw-data", encoding="utf-8")
    with pytest.raises(LegacyProfileMigrationError, match="different data"):
        _migrate(
            tmp_path,
            profiles_root=profiles_root,
            artifacts_root=tmp_path / "missing-artifacts",
            source="raw",
        )
    assert cookies.read_text(encoding="utf-8") == "newer-raw-data"


def test_auto_refuses_ambiguous_raw_and_artifact_and_explicit_choice_works(
    tmp_path: Path,
) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    artifacts_root = tmp_path / "legacy-artifacts"
    key = Fernet.generate_key()
    _write_raw_profile(profiles_root)
    _artifact, digest = _write_artifact(artifacts_root, key)
    _write_state_marker(profiles_root, digest)

    with pytest.raises(LegacyProfileMigrationError, match="choose an explicit source"):
        _migrate(
            tmp_path,
            profiles_root=profiles_root,
            artifacts_root=artifacts_root,
            key=key,
        )
    assert not (tmp_path / "profiles").exists()

    raw_result = _migrate(
        tmp_path,
        profiles_root=profiles_root,
        artifacts_root=artifacts_root,
        key=key,
        source="raw",
    )
    assert raw_result.source == "raw"
    assert (raw_result.destination / "Default" / "Cookies").read_text(encoding="utf-8") == "raw-cookie"
    assert (raw_result.destination / "Default" / "Cache" / "cache.bin").is_file()

    artifact_destination = tmp_path / "artifact-profiles"
    artifact_result = _migrate(
        tmp_path,
        profiles_root=profiles_root,
        artifacts_root=artifacts_root,
        destination_root=artifact_destination,
        key=key,
        source="artifact",
    )
    assert artifact_result.source == "artifact"
    assert (artifact_result.destination / "Default" / "Cookies").read_text(encoding="utf-8") == "artifact-cookie"
    assert not (artifact_result.destination / "Default" / "Cache" / "cache.bin").exists()


@pytest.mark.parametrize(
    "overrides",
    [
        {"legacy_profile_id": "../escape"},
        {"internal_user_id": "not-a-uuid"},
        {"verified_instagram_id": "not-a-native-id"},
    ],
)
def test_invalid_identifiers_are_refused_without_creating_destination(
    tmp_path: Path,
    overrides: dict[str, str],
) -> None:
    with pytest.raises(LegacyProfileMigrationError):
        _migrate(tmp_path, **overrides)
    assert not (tmp_path / "profiles").exists()


def test_missing_source_is_refused_without_touching_destination(tmp_path: Path) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    profiles_root.mkdir()
    with pytest.raises(LegacyProfileMigrationError, match="not found"):
        _migrate(tmp_path, profiles_root=profiles_root)
    assert not (tmp_path / "profiles").exists()


@pytest.mark.parametrize(
    "mutate_marker",
    [
        lambda marker: marker.write_text("{", encoding="utf-8"),
        lambda marker: marker.write_text(
            json.dumps(
                {
                    "version": 1,
                    "profileId": "other-profile",
                    "state": "clean",
                    "artifactDigest": "0" * 64,
                }
            ),
            encoding="utf-8",
        ),
        lambda marker: marker.write_text(
            json.dumps(
                {
                    "version": 1,
                    "profileId": PROFILE_ID,
                    "state": "dirty",
                    "artifactDigest": "0" * 64,
                }
            ),
            encoding="utf-8",
        ),
    ],
)
def test_malformed_or_dirty_state_markers_are_refused(
    tmp_path: Path,
    mutate_marker,
) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    artifacts_root = tmp_path / "legacy-artifacts"
    key = Fernet.generate_key()
    _write_raw_profile(profiles_root)
    _artifact, digest = _write_artifact(artifacts_root, key)
    marker = _write_state_marker(profiles_root, digest)
    mutate_marker(marker)

    with pytest.raises(LegacyProfileMigrationError):
        _migrate(
            tmp_path,
            profiles_root=profiles_root,
            artifacts_root=artifacts_root,
            key=key,
            source="raw",
        )
    assert not (tmp_path / "profiles").exists()


def test_conflicting_state_digest_is_refused(tmp_path: Path) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    artifacts_root = tmp_path / "legacy-artifacts"
    key = Fernet.generate_key()
    _write_artifact(artifacts_root, key)
    _write_state_marker(profiles_root, "0" * 64)

    with pytest.raises(LegacyProfileMigrationError, match="conflicts"):
        _migrate(
            tmp_path,
            profiles_root=profiles_root,
            artifacts_root=artifacts_root,
            key=key,
            source="artifact",
        )
    assert not (tmp_path / "profiles").exists()


def test_malformed_advanced_marker_is_refused(tmp_path: Path) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    raw = _write_raw_profile(profiles_root)
    (raw / ".vitreum-advanced-auth.json").write_text("not-json", encoding="utf-8")

    with pytest.raises(LegacyProfileMigrationError, match="malformed"):
        _migrate(
            tmp_path,
            profiles_root=profiles_root,
            artifacts_root=tmp_path / "missing-artifacts",
            source="raw",
        )
    assert not (tmp_path / "profiles").exists()


def test_conflicting_advanced_and_artifact_auth_markers_are_refused(
    tmp_path: Path,
) -> None:
    artifacts_root = tmp_path / "legacy-artifacts"
    key = Fernet.generate_key()
    artifact, digest = _write_artifact(
        artifacts_root,
        key,
        files={
            "Default/Cookies": "artifact-cookie",
            ".vitreum-advanced-auth.json": _advanced_marker("platform-a"),
        },
    )
    (artifacts_root / f"{PROFILE_ID}.profile.auth.json").write_text(
        json.dumps(
            {
                "version": 1,
                "profileId": PROFILE_ID,
                "platformUserId": "platform-b",
                "artifactDigest": digest,
                "verifiedAt": 1766700000,
            }
        ),
        encoding="utf-8",
    )

    with pytest.raises(LegacyProfileMigrationError, match="conflicting"):
        _migrate(
            tmp_path,
            artifacts_root=artifacts_root,
            key=key,
            source="artifact",
        )
    assert artifact.is_file()
    assert not (tmp_path / "profiles").exists()


def test_symlink_and_special_files_anywhere_in_raw_profile_are_refused(
    tmp_path: Path,
) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    raw = _write_raw_profile(profiles_root)
    outside = tmp_path / "outside"
    outside.write_text("secret", encoding="utf-8")
    symlink = raw / "SingletonLock"
    symlink.unlink()
    symlink.symlink_to(outside)

    with pytest.raises(LegacyProfileMigrationError, match="symbolic link"):
        _migrate(
            tmp_path,
            profiles_root=profiles_root,
            artifacts_root=tmp_path / "missing-artifacts",
            source="raw",
        )
    assert not (tmp_path / "profiles").exists()

    symlink.unlink()
    fifo = raw / "special-pipe"
    os.mkfifo(fifo)
    with pytest.raises(LegacyProfileMigrationError, match="special file"):
        _migrate(
            tmp_path,
            profiles_root=profiles_root,
            artifacts_root=tmp_path / "missing-artifacts",
            source="raw",
        )
    assert not (tmp_path / "profiles").exists()


def test_missing_required_chrome_storage_is_refused(tmp_path: Path) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    _write_raw_profile(profiles_root, cookies=None)

    with pytest.raises(LegacyProfileMigrationError, match="required Chrome storage"):
        _migrate(
            tmp_path,
            profiles_root=profiles_root,
            artifacts_root=tmp_path / "missing-artifacts",
            source="raw",
        )
    assert not (tmp_path / "profiles").exists()

    artifacts_root = tmp_path / "legacy-artifacts"
    key = Fernet.generate_key()
    _write_artifact(
        artifacts_root,
        key,
        files={"Default/Preferences": "{}"},
    )
    with pytest.raises(LegacyProfileMigrationError, match="required profile storage"):
        _migrate(
            tmp_path,
            profiles_root=tmp_path / "missing-profiles",
            artifacts_root=artifacts_root,
            key=key,
            source="artifact",
        )
    assert not (tmp_path / "profiles").exists()


def test_artifact_requires_explicit_working_key_and_ignores_environment(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    artifacts_root = tmp_path / "legacy-artifacts"
    key = Fernet.generate_key()
    _write_artifact(artifacts_root, key)
    monkeypatch.setenv("VITREUM_BROWSER_PROFILE_KEY", key.decode("ascii"))

    with pytest.raises(LegacyProfileMigrationError, match="explicit browser profile key"):
        _migrate(tmp_path, artifacts_root=artifacts_root, source="artifact")
    assert not (tmp_path / "profiles").exists()

    wrong_key = Fernet.generate_key()
    with pytest.raises(LegacyProfileMigrationError, match="could not be decrypted"):
        _migrate(
            tmp_path,
            artifacts_root=artifacts_root,
            key=wrong_key,
            source="artifact",
        )
    assert not (tmp_path / "profiles").exists()

    key_file = tmp_path / "profile.key"
    key_file.write_bytes(key + b"\n")
    result = _migrate(
        tmp_path,
        artifacts_root=artifacts_root,
        key_file=key_file,
        source="artifact",
    )
    assert result.status == "migrated"

    invalid_key_file = tmp_path / "invalid.key"
    invalid_key_file.write_text("not-a-fernet-key", encoding="utf-8")
    with pytest.raises(LegacyProfileMigrationError, match="key is invalid"):
        _migrate(
            tmp_path,
            artifacts_root=artifacts_root,
            destination_root=tmp_path / "invalid-key-profiles",
            key_file=invalid_key_file,
            source="artifact",
        )

    with pytest.raises(LegacyProfileMigrationError, match="not both"):
        _migrate(
            tmp_path,
            artifacts_root=artifacts_root,
            destination_root=tmp_path / "both-keys-profiles",
            key=key,
            key_file=key_file,
            source="artifact",
        )


def test_empty_destination_directory_is_safely_populated(tmp_path: Path) -> None:
    profiles_root = tmp_path / "legacy-profiles"
    _write_raw_profile(profiles_root)
    destination = tmp_path / "profiles" / USER_HEX / f"account_{NATIVE_ID}"
    destination.mkdir(parents=True)

    result = _migrate(
        tmp_path,
        profiles_root=profiles_root,
        artifacts_root=tmp_path / "missing-artifacts",
        source="raw",
    )

    assert result.status == "migrated"
    assert (destination / "Default" / "Cookies").read_text(encoding="utf-8") == "raw-cookie"
