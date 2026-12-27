from __future__ import annotations

import hashlib
import io
import json
import os
import re
import tempfile
import zipfile
from pathlib import Path

from cryptography.fernet import Fernet, InvalidToken


_PROFILE_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
_ARTIFACT_METADATA = ".vitreum-profile-artifact.json"
_REQUIRED_PROFILE_STORAGE = (
    "Default/Network/Cookies",
    "Default/Cookies",
)


class ProfileArtifactError(RuntimeError):
    """Raised when a retired legacy browser profile artifact cannot be restored."""


class PortableProfileStore:
    """Retired legacy artifact reader used only by verified one-time migration."""

    def __init__(
        self,
        artifacts_root: str | Path,
        *,
        key: str | bytes | None = None,
    ) -> None:
        self.artifacts_root = Path(artifacts_root)
        self.artifacts_root.mkdir(parents=True, exist_ok=True, mode=0o700)

        if key is None:
            raise ProfileArtifactError("an independently supplied browser profile key is required")
        key_bytes = key.encode("ascii") if isinstance(key, str) else key
        self.key_mode = "external_key"

        try:
            self._fernet = Fernet(key_bytes)
        except (TypeError, ValueError) as exc:
            raise ProfileArtifactError("browser profile key is invalid") from exc

    @staticmethod
    def _validate_profile_id(profile_id: str) -> str:
        value = str(profile_id).strip()
        if not _PROFILE_ID.fullmatch(value):
            raise ValueError("profile_id must contain only letters, digits, '.', '_' or '-'")
        return value

    def artifact_path(self, profile_id: str) -> Path:
        safe = self._validate_profile_id(profile_id)
        return self.artifacts_root / f"{safe}.profile.enc"

    def exists(self, profile_id: str) -> bool:
        return self.artifact_path(profile_id).is_file()

    def _validate_plain_archive(self, profile_id: str, plain: bytes) -> None:
        safe_id = self._validate_profile_id(profile_id)
        try:
            with zipfile.ZipFile(io.BytesIO(plain), "r") as archive:
                identity = json.loads(archive.read(_ARTIFACT_METADATA))
                if identity != {"version": 1, "profileId": safe_id}:
                    raise ProfileArtifactError("stored browser profile identity does not match")
                names: list[str] = []
                for info in archive.infolist():
                    if info.filename == _ARTIFACT_METADATA:
                        continue
                    candidate = Path(info.filename)
                    if candidate.is_absolute() or ".." in candidate.parts:
                        raise ProfileArtifactError("stored browser profile archive is invalid")
                    names.append(info.filename)
                if not any(name in _REQUIRED_PROFILE_STORAGE for name in names):
                    raise ProfileArtifactError(
                        "stored browser profile is missing required profile storage"
                    )
                if archive.testzip() is not None:
                    raise ProfileArtifactError("stored browser profile archive is unreadable")
        except ProfileArtifactError:
            raise
        except (KeyError, OSError, ValueError, zipfile.BadZipFile) as exc:
            raise ProfileArtifactError("stored browser profile archive is invalid") from exc

    def verify_artifact(self, profile_id: str) -> str:
        """Validate the encrypted artifact and return its sealed SHA-256 digest."""
        artifact = self.artifact_path(profile_id)
        try:
            sealed = artifact.read_bytes()
        except OSError as exc:
            raise ProfileArtifactError("stored browser profile is unavailable") from exc
        try:
            plain = self._fernet.decrypt(sealed)
        except (InvalidToken, ValueError) as exc:
            raise ProfileArtifactError("stored browser profile could not be decrypted") from exc
        self._validate_plain_archive(profile_id, plain)
        return hashlib.sha256(sealed).hexdigest()

    def restore(self, profile_id: str, destination: str | Path, *, replace_existing: bool = False) -> bool:
        artifact = self.artifact_path(profile_id)
        if not artifact.is_file():
            return False

        try:
            sealed = artifact.read_bytes()
        except OSError as exc:
            raise ProfileArtifactError("stored browser profile is unavailable") from exc
        try:
            plain = self._fernet.decrypt(sealed)
        except (InvalidToken, ValueError) as exc:
            raise ProfileArtifactError("stored browser profile could not be decrypted") from exc
        self._validate_plain_archive(profile_id, plain)

        destination_path = Path(destination)
        destination_path.parent.mkdir(parents=True, exist_ok=True)
        try:
            with (
                zipfile.ZipFile(io.BytesIO(plain), "r") as archive,
                tempfile.TemporaryDirectory(dir=destination_path.parent) as temporary,
            ):
                staging = Path(temporary) / "profile"
                staging.mkdir(mode=0o700)
                entries = [info for info in archive.infolist() if info.filename != _ARTIFACT_METADATA]
                for info in entries:
                    candidate = (staging / info.filename).resolve()
                    if staging.resolve() not in candidate.parents:
                        raise ProfileArtifactError("stored browser profile archive is invalid")
                archive.extractall(staging, members=entries)
                if destination_path.is_symlink():
                    raise ProfileArtifactError("browser profile destination is a symbolic link")
                if destination_path.exists() and replace_existing:
                    prior = Path(temporary) / "previous"
                    destination_path.rename(prior)
                    try:
                        staging.replace(destination_path)
                    except OSError:
                        prior.rename(destination_path)
                        raise
                    return True
                if destination_path.exists():
                    destination_path.rmdir()
                staging.replace(destination_path)
        except (KeyError, OSError, ValueError, zipfile.BadZipFile) as exc:
            raise ProfileArtifactError("stored browser profile archive is invalid") from exc
        return True
