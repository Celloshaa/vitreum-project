from __future__ import annotations

import hashlib
import json
import os
import re
import shutil
import stat
import tempfile
import uuid
from dataclasses import dataclass
from pathlib import Path
from typing import Literal

from cryptography.fernet import Fernet, InvalidToken

from .profile_store import PortableProfileStore, ProfileArtifactError


_PROFILE_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
_SAFE_NATIVE_ID = re.compile(
    r"^(?:[0-9]+|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})$",
    re.IGNORECASE,
)
_DIGEST = re.compile(r"^[0-9a-f]{64}$")
_PROFILE_STATE_PREFIX = "."
_PROFILE_STATE_SUFFIX = ".profile-state.json"
_ADVANCED_AUTH_MARKER = ".vitreum-advanced-auth.json"
_BROWSER_AUTH_MARKER = ".vitreum-browser-auth.json"
_ARTIFACT_AUTH_SUFFIX = ".profile.auth.json"
_REQUIRED_PROFILE_STORAGE = (
    "Default/Network/Cookies",
    "Default/Cookies",
)
_EXCLUDED_NAMES = {
    _ADVANCED_AUTH_MARKER,
    _BROWSER_AUTH_MARKER,
    ".profile.auth.json",
    "DevToolsActivePort",
    "SingletonCookie",
    "SingletonLock",
    "SingletonSocket",
}


class LegacyProfileMigrationError(RuntimeError):
    """Raised when a legacy profile cannot be migrated without ambiguity."""


@dataclass(frozen=True)
class LegacyProfileMigrationResult:
    status: Literal["migrated", "already_present"]
    destination: Path
    digest: str
    source: Literal["raw", "artifact"]


def migrate_legacy_profile(
    legacy_profile_id: str,
    internal_user_id: str | uuid.UUID,
    verified_instagram_id: str,
    *,
    legacy_profiles_root: str | Path,
    legacy_artifacts_root: str | Path,
    destination_profiles_root: str | Path,
    source: Literal["auto", "raw", "artifact"] = "auto",
    key: str | bytes | None = None,
    key_file: str | Path | None = None,
) -> LegacyProfileMigrationResult:
    """Migrate one verified legacy browser profile into the permanent raw layout."""

    if source not in {"auto", "raw", "artifact"}:
        raise LegacyProfileMigrationError("source must be auto, raw, or artifact")
    profile_id = _validate_profile_id(legacy_profile_id)
    user_hex = _validate_user_id(internal_user_id)
    native_id = _validate_native_id(verified_instagram_id)
    _validate_explicit_key_arguments(key, key_file)

    profiles_root = _optional_directory(legacy_profiles_root, "legacy profiles root")
    artifacts_root = _optional_directory(legacy_artifacts_root, "legacy artifacts root")
    destination_root = _optional_directory(
        destination_profiles_root,
        "destination profiles root",
    )

    raw_path = profiles_root / profile_id if profiles_root is not None else None
    raw_exists = _optional_profile_directory(raw_path, "legacy raw profile")
    artifact_path = (
        artifacts_root / f"{profile_id}.profile.enc"
        if artifacts_root is not None
        else None
    )
    artifact_exists = _optional_regular_file(artifact_path, "legacy profile artifact")

    if source == "auto":
        if raw_exists and artifact_exists:
            raise LegacyProfileMigrationError(
                "both raw and encrypted legacy profiles exist; choose an explicit source"
            )
        if not raw_exists and not artifact_exists:
            raise LegacyProfileMigrationError("legacy browser profile was not found")
        selected_source: Literal["raw", "artifact"] = (
            "raw" if raw_exists else "artifact"
        )
    else:
        selected_source = source
        if selected_source == "raw" and not raw_exists:
            raise LegacyProfileMigrationError("legacy raw browser profile was not found")
        if selected_source == "artifact" and not artifact_exists:
            raise LegacyProfileMigrationError("legacy browser profile artifact was not found")

    sealed_digest = _validate_state_marker(
        profiles_root,
        profile_id,
        artifact_path if artifact_exists else None,
    )
    marker_digest = sealed_digest
    if marker_digest is None and artifact_exists and artifact_path is not None:
        marker_digest = _sha256_file(artifact_path)
    artifact_auth_platform_id = _validate_artifact_auth_marker(
        artifacts_root,
        profile_id,
        marker_digest,
    )

    key_bytes: bytes | None = None
    if selected_source == "raw":
        assert raw_path is not None
        _validate_tree(raw_path)
        _validate_advanced_markers(raw_path, profile_id, artifact_auth_platform_id)
        _validate_required_storage(raw_path)
    else:
        assert artifact_path is not None
        assert artifacts_root is not None
        key_bytes = _resolve_explicit_key(key, key_file)
        store = PortableProfileStore(artifacts_root, key=key_bytes)
        try:
            verified_digest = store.verify_artifact(profile_id)
        except ProfileArtifactError as exc:
            raise LegacyProfileMigrationError(str(exc)) from exc
        if sealed_digest is not None and verified_digest != sealed_digest:
            raise LegacyProfileMigrationError("legacy profile state digest is conflicting")

    destination_path = (
        Path(destination_profiles_root).expanduser()
        / user_hex
        / f"account_{native_id}"
    )
    user_root = destination_path.parent
    if destination_root is None:
        destination_root = Path(destination_profiles_root).expanduser()
    existing_destination = _optional_profile_directory(
        destination_path,
        "destination profile",
    )

    created_root = False
    created_user_root = False
    temporary_root: Path | None = None
    try:
        if not destination_root.exists():
            destination_root.mkdir(parents=True, mode=0o700)
            created_root = True
        if not user_root.exists():
            user_root.mkdir(mode=0o700)
            created_user_root = True
        temporary_root = Path(
            tempfile.mkdtemp(prefix=".vitreum-migration-", dir=user_root)
        )
        staging = temporary_root / "profile"
        if selected_source == "raw":
            assert raw_path is not None
            _copy_raw_profile(raw_path, staging)
        else:
            assert artifacts_root is not None
            assert key_bytes is not None
            store = PortableProfileStore(artifacts_root, key=key_bytes)
            try:
                if not store.restore(profile_id, staging, replace_existing=False):
                    raise LegacyProfileMigrationError(
                        "legacy browser profile artifact was not found"
                    )
            except ProfileArtifactError as exc:
                raise LegacyProfileMigrationError(str(exc)) from exc

        _validate_tree(staging)
        _validate_advanced_markers(staging, profile_id, artifact_auth_platform_id)
        _strip_legacy_files(staging)
        _validate_required_storage(staging)
        staged_digest = _tree_digest(staging)

        existing_destination = _optional_profile_directory(
            destination_path,
            "destination profile",
        )
        if existing_destination and _directory_is_nonempty(destination_path):
            destination_digest = _tree_digest(destination_path)
            if destination_digest != staged_digest:
                raise LegacyProfileMigrationError(
                    "destination browser profile already exists with different data"
                )
            return LegacyProfileMigrationResult(
                "already_present",
                destination_path,
                staged_digest,
                selected_source,
            )
        os.replace(staging, destination_path)
        if _tree_digest(destination_path) != staged_digest:
            raise LegacyProfileMigrationError(
                "migrated browser profile did not match its verified source"
            )
        return LegacyProfileMigrationResult(
            "migrated",
            destination_path,
            staged_digest,
            selected_source,
        )
    except LegacyProfileMigrationError:
        raise
    except (OSError, ValueError, ProfileArtifactError, InvalidToken) as exc:
        raise LegacyProfileMigrationError(
            "legacy browser profile migration could not be completed"
        ) from exc
    finally:
        if temporary_root is not None:
            shutil.rmtree(temporary_root, ignore_errors=True)
        if created_user_root and user_root.exists() and not any(user_root.iterdir()):
            user_root.rmdir()
        if created_root and destination_root.exists() and not any(destination_root.iterdir()):
            destination_root.rmdir()


def _validate_profile_id(value: str) -> str:
    profile_id = str(value).strip()
    if not _PROFILE_ID.fullmatch(profile_id):
        raise LegacyProfileMigrationError("legacy profile ID is invalid")
    return profile_id


def _validate_user_id(value: str | uuid.UUID) -> str:
    try:
        parsed = value if isinstance(value, uuid.UUID) else uuid.UUID(str(value).strip())
    except (ValueError, AttributeError) as exc:
        raise LegacyProfileMigrationError("internal user ID is invalid") from exc
    if parsed.int == 0:
        raise LegacyProfileMigrationError("internal user ID is invalid")
    return parsed.hex


def _validate_native_id(value: str) -> str:
    native_id = str(value).strip()
    if not _SAFE_NATIVE_ID.fullmatch(native_id):
        raise LegacyProfileMigrationError("verified Instagram ID is invalid")
    if "-" in native_id:
        return str(uuid.UUID(native_id))
    return native_id


def _validate_explicit_key_arguments(
    key: str | bytes | None,
    key_file: str | Path | None,
) -> None:
    if key is not None and key_file is not None:
        raise LegacyProfileMigrationError("supply either key or key_file, not both")


def _optional_directory(value: str | Path, label: str) -> Path | None:
    path = Path(value).expanduser()
    try:
        info = path.lstat()
    except FileNotFoundError:
        return None
    except OSError as exc:
        raise LegacyProfileMigrationError(f"{label} is unavailable") from exc
    if stat.S_ISLNK(info.st_mode) or not stat.S_ISDIR(info.st_mode):
        raise LegacyProfileMigrationError(f"{label} must be a real directory")
    return path


def _optional_profile_directory(path: Path | None, label: str) -> bool:
    if path is None:
        return False
    try:
        info = path.lstat()
    except FileNotFoundError:
        return False
    except OSError as exc:
        raise LegacyProfileMigrationError(f"{label} is unavailable") from exc
    if stat.S_ISLNK(info.st_mode) or not stat.S_ISDIR(info.st_mode):
        raise LegacyProfileMigrationError(f"{label} must be a real directory")
    return True


def _optional_regular_file(path: Path | None, label: str) -> bool:
    if path is None:
        return False
    try:
        info = path.lstat()
    except FileNotFoundError:
        return False
    except OSError as exc:
        raise LegacyProfileMigrationError(f"{label} is unavailable") from exc
    if stat.S_ISLNK(info.st_mode) or not stat.S_ISREG(info.st_mode):
        raise LegacyProfileMigrationError(f"{label} must be a regular file")
    return True


def _require_regular_file(path: Path, label: str) -> None:
    try:
        info = path.lstat()
    except OSError as exc:
        raise LegacyProfileMigrationError(f"{label} is unavailable") from exc
    if stat.S_ISLNK(info.st_mode) or not stat.S_ISREG(info.st_mode):
        raise LegacyProfileMigrationError(f"{label} must be a regular file")


def _read_json(path: Path, label: str) -> dict[str, object]:
    _require_regular_file(path, label)
    try:
        payload = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeError, ValueError) as exc:
        raise LegacyProfileMigrationError(f"{label} is malformed") from exc
    if not isinstance(payload, dict):
        raise LegacyProfileMigrationError(f"{label} is malformed")
    return payload


def _is_int(value: object) -> bool:
    return isinstance(value, int) and not isinstance(value, bool)


def _validate_state_marker(
    profiles_root: Path | None,
    profile_id: str,
    artifact_path: Path | None,
) -> str | None:
    if profiles_root is None:
        return None
    state_path = profiles_root / (
        f"{_PROFILE_STATE_PREFIX}{profile_id}{_PROFILE_STATE_SUFFIX}"
    )
    if not _optional_regular_file(state_path, "legacy profile state marker"):
        return None
    payload = _read_json(state_path, "legacy profile state marker")
    if payload.get("version") != 1 or not _is_int(payload.get("version")):
        raise LegacyProfileMigrationError("legacy profile state marker is malformed")
    if payload.get("profileId") != profile_id:
        raise LegacyProfileMigrationError("legacy profile state marker is conflicting")
    if payload.get("state") != "clean":
        raise LegacyProfileMigrationError("legacy profile is not in a clean state")
    digest = payload.get("artifactDigest")
    if not isinstance(digest, str) or not _DIGEST.fullmatch(digest):
        raise LegacyProfileMigrationError("legacy profile state marker is malformed")
    if artifact_path is None:
        raise LegacyProfileMigrationError("legacy profile state references a missing artifact")
    artifact_digest = _sha256_file(artifact_path)
    if artifact_digest != digest:
        raise LegacyProfileMigrationError("legacy profile artifact conflicts with its state marker")
    return digest


def _validate_artifact_auth_marker(
    artifacts_root: Path | None,
    profile_id: str,
    sealed_digest: str | None,
) -> str | None:
    if artifacts_root is None:
        return None
    marker_path = artifacts_root / f"{profile_id}{_ARTIFACT_AUTH_SUFFIX}"
    if not _optional_regular_file(marker_path, "legacy profile auth marker"):
        return None
    if sealed_digest is None:
        raise LegacyProfileMigrationError("legacy profile auth marker has no artifact")
    payload = _read_json(marker_path, "legacy profile auth marker")
    if payload.get("version") != 1 or not _is_int(payload.get("version")):
        raise LegacyProfileMigrationError("legacy profile auth marker is malformed")
    if payload.get("profileId") != profile_id:
        raise LegacyProfileMigrationError("legacy profile auth marker is conflicting")
    platform_user_id = payload.get("platformUserId")
    if not isinstance(platform_user_id, str) or not platform_user_id.strip():
        raise LegacyProfileMigrationError("legacy profile auth marker is malformed")
    if payload.get("artifactDigest") != sealed_digest:
        raise LegacyProfileMigrationError("legacy profile auth marker conflicts with its artifact")
    if not _is_int(payload.get("verifiedAt")):
        raise LegacyProfileMigrationError("legacy profile auth marker is malformed")
    return platform_user_id.strip()


def _validate_advanced_markers(
    root: Path,
    profile_id: str,
    artifact_platform_id: str | None,
) -> None:
    advanced_path = root / _ADVANCED_AUTH_MARKER
    platform_user_id: str | None = None
    if _optional_regular_file(advanced_path, "legacy advanced auth marker"):
        payload = _read_json(advanced_path, "legacy advanced auth marker")
        if payload.get("version") != 1 or not _is_int(payload.get("version")):
            raise LegacyProfileMigrationError("legacy advanced auth marker is malformed")
        marker_profile_id = payload.get("profileId")
        if marker_profile_id is not None and marker_profile_id != profile_id:
            raise LegacyProfileMigrationError("legacy advanced auth marker is conflicting")
        platform = payload.get("platformUserId")
        if not isinstance(platform, str) or not platform.strip():
            raise LegacyProfileMigrationError("legacy advanced auth marker is malformed")
        if not _is_int(payload.get("verifiedAt")):
            raise LegacyProfileMigrationError("legacy advanced auth marker is malformed")
        platform_user_id = platform.strip()

    browser_path = root / _BROWSER_AUTH_MARKER
    if _optional_regular_file(browser_path, "legacy browser auth marker"):
        payload = _read_json(browser_path, "legacy browser auth marker")
        version = payload.get("version")
        if version is not None and (not _is_int(version) or version != 1):
            raise LegacyProfileMigrationError("legacy browser auth marker is malformed")
        marker_profile_id = payload.get("profileId")
        if marker_profile_id is not None and marker_profile_id != profile_id:
            raise LegacyProfileMigrationError("legacy browser auth marker is conflicting")
        platform = payload.get("platformUserId")
        if platform is not None:
            if not isinstance(platform, str) or not platform.strip():
                raise LegacyProfileMigrationError("legacy browser auth marker is malformed")
            if platform_user_id is not None and platform_user_id != platform.strip():
                raise LegacyProfileMigrationError("legacy browser auth markers are conflicting")
            platform_user_id = platform.strip()

    if artifact_platform_id is not None and platform_user_id is not None:
        if artifact_platform_id != platform_user_id:
            raise LegacyProfileMigrationError("legacy profile auth markers are conflicting")


def _resolve_explicit_key(
    key: str | bytes | None,
    key_file: str | Path | None,
) -> bytes:
    if key_file is not None:
        path = Path(key_file).expanduser()
        _require_regular_file(path, "browser profile key file")
        try:
            raw_key = path.read_bytes().strip()
        except OSError as exc:
            raise LegacyProfileMigrationError("browser profile key file is unreadable") from exc
    elif key is not None:
        if isinstance(key, bytes):
            raw_key = key.strip()
        else:
            try:
                raw_key = key.strip().encode("ascii")
            except UnicodeEncodeError as exc:
                raise LegacyProfileMigrationError("browser profile key is invalid") from exc
    else:
        raise LegacyProfileMigrationError(
            "an explicit browser profile key or key file is required"
        )
    if not raw_key:
        raise LegacyProfileMigrationError("browser profile key is invalid")
    try:
        Fernet(raw_key)
    except (TypeError, ValueError) as exc:
        raise LegacyProfileMigrationError("browser profile key is invalid") from exc
    return raw_key


def _validate_tree(root: Path) -> None:
    stack = [root]
    while stack:
        current = stack.pop()
        try:
            with os.scandir(current) as entries:
                for entry in entries:
                    path = Path(entry.path)
                    info = path.lstat()
                    if stat.S_ISLNK(info.st_mode):
                        raise LegacyProfileMigrationError(
                            "browser profile contains a symbolic link"
                        )
                    if stat.S_ISDIR(info.st_mode):
                        stack.append(path)
                    elif not stat.S_ISREG(info.st_mode):
                        raise LegacyProfileMigrationError(
                            "browser profile contains a special file"
                        )
        except LegacyProfileMigrationError:
            raise
        except OSError as exc:
            raise LegacyProfileMigrationError(
                "browser profile tree is unreadable"
            ) from exc


def _is_excluded(name: str) -> bool:
    return (
        name in _EXCLUDED_NAMES
        or name.endswith(".profile.lock")
        or name.endswith(_PROFILE_STATE_SUFFIX)
        or name.endswith(_ARTIFACT_AUTH_SUFFIX)
    )


def _copy_raw_profile(source: Path, destination: Path) -> None:
    destination.mkdir(mode=0o700)
    stack = [(source, destination)]
    while stack:
        current_source, current_destination = stack.pop()
        try:
            with os.scandir(current_source) as entries:
                for entry in entries:
                    source_path = Path(entry.path)
                    info = source_path.lstat()
                    if stat.S_ISLNK(info.st_mode) or not (
                        stat.S_ISDIR(info.st_mode) or stat.S_ISREG(info.st_mode)
                    ):
                        raise LegacyProfileMigrationError(
                            "browser profile contains an unsupported file"
                        )
                    if _is_excluded(entry.name):
                        continue
                    target = current_destination / entry.name
                    if stat.S_ISDIR(info.st_mode):
                        target.mkdir(mode=stat.S_IMODE(info.st_mode) or 0o700)
                        stack.append((source_path, target))
                    else:
                        shutil.copyfile(source_path, target)
                        shutil.copymode(source_path, target)
        except LegacyProfileMigrationError:
            raise
        except OSError as exc:
            raise LegacyProfileMigrationError(
                "legacy browser profile could not be copied"
            ) from exc


def _strip_legacy_files(root: Path) -> None:
    stack = [root]
    while stack:
        current = stack.pop()
        with os.scandir(current) as entries:
            for entry in entries:
                path = Path(entry.path)
                info = path.lstat()
                if stat.S_ISLNK(info.st_mode):
                    raise LegacyProfileMigrationError(
                        "browser profile contains a symbolic link"
                    )
                if stat.S_ISDIR(info.st_mode):
                    stack.append(path)
                elif stat.S_ISREG(info.st_mode) and _is_excluded(entry.name):
                    path.unlink()
                elif not stat.S_ISREG(info.st_mode):
                    raise LegacyProfileMigrationError(
                        "browser profile contains a special file"
                    )


def _validate_required_storage(root: Path) -> None:
    for relative in _REQUIRED_PROFILE_STORAGE:
        candidate = root / relative
        try:
            info = candidate.lstat()
        except FileNotFoundError:
            continue
        except OSError as exc:
            raise LegacyProfileMigrationError(
                "browser profile storage is unreadable"
            ) from exc
        if stat.S_ISLNK(info.st_mode) or not stat.S_ISREG(info.st_mode):
            raise LegacyProfileMigrationError("browser profile storage is invalid")
        return
    raise LegacyProfileMigrationError(
        "browser profile is missing required Chrome storage"
    )


def _directory_is_nonempty(path: Path) -> bool:
    try:
        with os.scandir(path) as entries:
            return next(entries, None) is not None
    except OSError as exc:
        raise LegacyProfileMigrationError(
            "destination browser profile is unreadable"
        ) from exc


def _tree_digest(root: Path) -> str:
    _validate_tree(root)
    entries: list[tuple[str, Path, str]] = []
    stack = [root]
    while stack:
        current = stack.pop()
        try:
            with os.scandir(current) as children:
                for child in children:
                    path = Path(child.path)
                    relative = path.relative_to(root).as_posix()
                    info = path.lstat()
                    if stat.S_ISDIR(info.st_mode):
                        entries.append(("directory", path, relative))
                        stack.append(path)
                    elif stat.S_ISREG(info.st_mode):
                        entries.append(("file", path, relative))
                    else:
                        raise LegacyProfileMigrationError(
                            "browser profile contains an unsupported file"
                        )
        except LegacyProfileMigrationError:
            raise
        except OSError as exc:
            raise LegacyProfileMigrationError(
                "browser profile tree is unreadable"
            ) from exc
    entries.sort(key=lambda item: item[2])
    digest = hashlib.sha256()
    for kind, path, relative in entries:
        if kind == "directory":
            digest.update(b"D\0" + relative.encode("utf-8") + b"\0")
            continue
        digest.update(b"F\0" + relative.encode("utf-8") + b"\0")
        size = path.stat().st_size
        digest.update(str(size).encode("ascii") + b"\0")
        with path.open("rb") as source:
            for chunk in iter(lambda: source.read(1024 * 1024), b""):
                digest.update(chunk)
        digest.update(b"\0")
    return digest.hexdigest()


def _sha256_file(path: Path) -> str:
    _require_regular_file(path, "legacy profile artifact")
    digest = hashlib.sha256()
    try:
        with path.open("rb") as source:
            for chunk in iter(lambda: source.read(1024 * 1024), b""):
                digest.update(chunk)
    except OSError as exc:
        raise LegacyProfileMigrationError("legacy profile artifact is unreadable") from exc
    return digest.hexdigest()
