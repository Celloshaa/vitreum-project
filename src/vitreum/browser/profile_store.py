from __future__ import annotations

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

    @staticmethod
    def _should_archive(relative: Path) -> bool:
        if relative.name in _EXCLUDED_NAMES:
            return False
        return not any(part in _EXCLUDED_DIRS for part in relative.parts)

    def checkpoint(self, profile_id: str, source: str | Path) -> Path:
        source_path = Path(source)
        if not source_path.is_dir():
            raise ProfileArtifactError("browser profile directory is unavailable")

        buffer = io.BytesIO()
        with zipfile.ZipFile(
            buffer,
            mode="w",
            compression=zipfile.ZIP_DEFLATED,
            compresslevel=3,
        ) as archive:
            safe_id = self._validate_profile_id(profile_id)
            archive.writestr(_ARTIFACT_METADATA, json.dumps({"version": 1, "profileId": safe_id}))
            try:
                for path in source_path.rglob("*"):
                    relative = path.relative_to(source_path)
                    if path.is_symlink() or not path.is_file() or not self._should_archive(relative):
                        continue
                    archive.write(path, relative.as_posix())
            except OSError as exc:
                raise ProfileArtifactError("browser profile could not be read consistently") from exc

        sealed = self._fernet.encrypt(buffer.getvalue())
        destination = self.artifact_path(profile_id)
        temporary: Path | None = None
        try:
            with tempfile.NamedTemporaryFile(dir=self.artifacts_root, delete=False) as output:
                temporary = Path(output.name)
                output.write(sealed)
                output.flush()
                os.fsync(output.fileno())
            temporary.replace(destination)
            directory = os.open(self.artifacts_root, os.O_RDONLY | os.O_DIRECTORY)
            try:
                os.fsync(directory)
            finally:
                os.close(directory)
        except OSError as exc:
            raise ProfileArtifactError("browser profile checkpoint could not be committed") from exc
        finally:
            if temporary is not None:
                temporary.unlink(missing_ok=True)
        return destination

    def restore(self, profile_id: str, destination: str | Path, *, replace_existing: bool = False) -> bool:
        artifact = self.artifact_path(profile_id)
        if not artifact.is_file():
            return False

        try:
            plain = self._fernet.decrypt(artifact.read_bytes())
        except (InvalidToken, ValueError) as exc:
            raise ProfileArtifactError("stored browser profile could not be decrypted") from exc

        destination_path = Path(destination)
        destination_path.parent.mkdir(parents=True, exist_ok=True)
        try:
            with (
                zipfile.ZipFile(io.BytesIO(plain), "r") as archive,
                tempfile.TemporaryDirectory(dir=destination_path.parent) as temporary,
            ):
                identity = json.loads(archive.read(_ARTIFACT_METADATA))
                if identity != {"version": 1, "profileId": self._validate_profile_id(profile_id)}:
                    raise ProfileArtifactError("stored browser profile identity does not match")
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
