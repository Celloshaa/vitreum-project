from __future__ import annotations

import hashlib
import io
import json
import os
import re
import tempfile
import time
import zipfile
from dataclasses import dataclass
from pathlib import Path
from typing import Any

from cryptography.fernet import Fernet, InvalidToken


_PROFILE_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
_ARTIFACT_METADATA = ".vitreum-profile-artifact.json"
_AUTH_MARKER_SUFFIX = ".profile.auth.json"
_AUTH_MARKER_VERSION = 1
_REQUIRED_PROFILE_STORAGE = (
    "Default/Network/Cookies",
    "Default/Cookies",
)
_ARTIFACT_DIGEST = re.compile(r"^[0-9a-f]{64}$")
_EXCLUDED_NAMES = {
    _ARTIFACT_METADATA,
    "DevToolsActivePort",
    "SingletonCookie",
    "SingletonLock",
    "SingletonSocket",
}
_EXCLUDED_DIRS = {
    "Cache",
    "Code Cache",
    "GPUCache",
    "GrShaderCache",
    "GraphiteDawnCache",
    "ShaderCache",
    "Crashpad",
    "ActorSafetyLists",
    "CertificateRevocation",
    "component_crx_cache",
    "GPUPersistentCache",
    "hyphen-data",
    "OnDeviceHeadSuggestModel",
    "OptimizationHints",
    "optimization_guide_model_store",
    "Safe Browsing",
    "WasmTtsEngine",
    "ZxcvbnData",
}


class ProfileArtifactError(RuntimeError):
    """Raised when a portable browser profile cannot be checkpointed or restored."""


@dataclass(frozen=True)
class AuthMarkerCheck:
    """Result of validating a durable auth marker against its artifact."""

    status: str
    artifact_digest: str | None = None


class PortableProfileStore:
    """Encrypted, runtime-independent artifacts for durable Chrome profiles.

    Chrome uses an ordinary user-data-dir while it is active. After Chrome stops,
    the profile can be checkpointed into one encrypted artifact and later restored
    into a different compatible path/host. Transient process locks and caches are
    deliberately excluded from the artifact.
    """

    def __init__(
        self,
        artifacts_root: str | Path,
        *,
        key: str | bytes | None = None,
    ) -> None:
        self.artifacts_root = Path(artifacts_root)
        self.artifacts_root.mkdir(parents=True, exist_ok=True, mode=0o700)

        supplied = key
        if supplied is None:
            supplied = os.getenv("VITREUM_BROWSER_PROFILE_KEY", "").strip() or None

        if supplied is None:
            raise ProfileArtifactError("an independently supplied browser profile key is required")
        key_bytes = supplied.encode("ascii") if isinstance(supplied, str) else supplied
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

    def auth_marker_path(self, profile_id: str) -> Path:
        safe = self._validate_profile_id(profile_id)
        return self.artifacts_root / f"{safe}{_AUTH_MARKER_SUFFIX}"

    def _fsync_artifacts_root(self) -> None:
        directory = os.open(self.artifacts_root, os.O_RDONLY | os.O_DIRECTORY)
        try:
            os.fsync(directory)
        finally:
            os.close(directory)

    @staticmethod
    def _should_archive(relative: Path) -> bool:
        if relative.name in _EXCLUDED_NAMES:
            return False
        return not any(part in _EXCLUDED_DIRS for part in relative.parts)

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

    def checkpoint(self, profile_id: str, source: str | Path) -> Path:
        source_path = Path(source)
        if not source_path.is_dir():
            raise ProfileArtifactError("browser profile directory is unavailable")

        safe_id = self._validate_profile_id(profile_id)
        buffer = io.BytesIO()
        with zipfile.ZipFile(
            buffer,
            mode="w",
            compression=zipfile.ZIP_DEFLATED,
            compresslevel=3,
        ) as archive:
            archive.writestr(_ARTIFACT_METADATA, json.dumps({"version": 1, "profileId": safe_id}))
            try:
                for path in source_path.rglob("*"):
                    relative = path.relative_to(source_path)
                    if path.is_symlink() or not path.is_file() or not self._should_archive(relative):
                        continue
                    archive.write(path, relative.as_posix())
            except OSError as exc:
                raise ProfileArtifactError("browser profile could not be read consistently") from exc

        plain = buffer.getvalue()
        self._validate_plain_archive(safe_id, plain)
        sealed = self._fernet.encrypt(plain)
        try:
            sealed_plain = self._fernet.decrypt(sealed)
        except (InvalidToken, ValueError) as exc:
            raise ProfileArtifactError("browser profile checkpoint could not be verified") from exc
        self._validate_plain_archive(safe_id, sealed_plain)

        destination = self.artifact_path(safe_id)
        temporary: Path | None = None
        try:
            with tempfile.NamedTemporaryFile(dir=self.artifacts_root, delete=False) as output:
                temporary = Path(output.name)
                output.write(sealed)
                output.flush()
                os.fsync(output.fileno())
            os.chmod(temporary, 0o600)
            temporary.replace(destination)
            self._fsync_artifacts_root()
        except OSError as exc:
            raise ProfileArtifactError("browser profile checkpoint could not be committed") from exc
        finally:
            if temporary is not None:
                temporary.unlink(missing_ok=True)
        if self.verify_artifact(safe_id) != hashlib.sha256(sealed).hexdigest():
            raise ProfileArtifactError("browser profile checkpoint could not be verified")
        return destination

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

    def read_auth_marker(self, profile_id: str) -> dict[str, Any] | None:
        safe_id = self._validate_profile_id(profile_id)
        path = self.auth_marker_path(safe_id)
        try:
            payload = json.loads(path.read_text(encoding="utf-8"))
        except (FileNotFoundError, OSError, ValueError):
            return None
        if not isinstance(payload, dict) or payload.get("version") != _AUTH_MARKER_VERSION:
            return None
        if payload.get("profileId") != safe_id:
            return None
        platform_user_id = payload.get("platformUserId")
        artifact_digest = payload.get("artifactDigest")
        verified_at = payload.get("verifiedAt")
        if not isinstance(platform_user_id, str) or not platform_user_id.strip():
            return None
        if not isinstance(artifact_digest, str) or not _ARTIFACT_DIGEST.fullmatch(artifact_digest):
            return None
        if isinstance(verified_at, bool) or not isinstance(verified_at, int):
            return None
        return {
            "version": _AUTH_MARKER_VERSION,
            "profileId": safe_id,
            "platformUserId": platform_user_id,
            "artifactDigest": artifact_digest,
            "verifiedAt": verified_at,
        }

    def auth_platform_user_id(self, profile_id: str) -> str | None:
        marker = self.read_auth_marker(profile_id)
        if marker is None:
            return None
        return str(marker["platformUserId"])

    def clear_auth_marker(self, profile_id: str) -> None:
        path = self.auth_marker_path(profile_id)
        try:
            existed = path.exists()
            path.unlink(missing_ok=True)
            if existed:
                self._fsync_artifacts_root()
        except OSError as exc:
            raise ProfileArtifactError("browser profile auth marker could not be removed") from exc

    def check_auth_marker(self, profile_id: str, expected_platform_user_id: str) -> AuthMarkerCheck:
        safe_id = self._validate_profile_id(profile_id)
        path = self.auth_marker_path(safe_id)
        marker = self.read_auth_marker(safe_id)
        if marker is None:
            if path.exists():
                try:
                    self.clear_auth_marker(safe_id)
                except ProfileArtifactError:
                    pass
            return AuthMarkerCheck("stale")
        if not self.exists(safe_id):
            try:
                self.clear_auth_marker(safe_id)
            except ProfileArtifactError:
                pass
            return AuthMarkerCheck("stale")
        try:
            digest = self.verify_artifact(safe_id)
        except ProfileArtifactError:
            try:
                self.clear_auth_marker(safe_id)
            except ProfileArtifactError:
                pass
            return AuthMarkerCheck("stale")
        if marker["artifactDigest"] != digest:
            try:
                self.clear_auth_marker(safe_id)
            except ProfileArtifactError:
                pass
            return AuthMarkerCheck("stale")
        if marker["platformUserId"] != str(expected_platform_user_id).strip():
            return AuthMarkerCheck("different_account", digest)
        return AuthMarkerCheck("valid", digest)

    def write_auth_marker(self, profile_id: str, platform_user_id: str) -> str:
        safe_id = self._validate_profile_id(profile_id)
        expected = str(platform_user_id).strip()
        if not expected:
            raise ProfileArtifactError("browser profile auth marker requires an account identity")
        digest = self.verify_artifact(safe_id)
        payload = {
            "version": _AUTH_MARKER_VERSION,
            "profileId": safe_id,
            "platformUserId": expected,
            "artifactDigest": digest,
            "verifiedAt": int(time.time()),
        }
        path = self.auth_marker_path(safe_id)
        temporary: Path | None = None
        try:
            with tempfile.NamedTemporaryFile(dir=self.artifacts_root, delete=False) as output:
                temporary = Path(output.name)
                output.write(json.dumps(payload, separators=(",", ":")).encode("utf-8"))
                output.flush()
                os.fsync(output.fileno())
            os.chmod(temporary, 0o600)
            temporary.replace(path)
            self._fsync_artifacts_root()
        except OSError as exc:
            raise ProfileArtifactError("browser profile auth marker could not be stored") from exc
        finally:
            if temporary is not None:
                temporary.unlink(missing_ok=True)
        return digest
