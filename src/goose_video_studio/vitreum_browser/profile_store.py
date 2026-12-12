from __future__ import annotations

import io
import os
import re
import zipfile
from pathlib import Path

from cryptography.fernet import Fernet, InvalidToken


_PROFILE_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
_EXCLUDED_NAMES = {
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

        self.key_path = self.artifacts_root / "profile_master.key"
        if supplied is None:
            if self.key_path.exists():
                key_bytes = self.key_path.read_bytes().strip()
            else:
                key_bytes = Fernet.generate_key()
                tmp = self.key_path.with_suffix(".tmp")
                tmp.write_bytes(key_bytes)
                os.chmod(tmp, 0o600)
                tmp.replace(self.key_path)
            os.chmod(self.key_path, 0o600)
            self.key_mode = "local_key"
        else:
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
            for path in source_path.rglob("*"):
                if not path.is_file():
                    continue
                relative = path.relative_to(source_path)
                if not self._should_archive(relative):
                    continue
                try:
                    archive.write(path, relative.as_posix())
                except (OSError, PermissionError):
                    continue

        sealed = self._fernet.encrypt(buffer.getvalue())
        destination = self.artifact_path(profile_id)
        tmp = destination.with_suffix(destination.suffix + ".tmp")
        tmp.write_bytes(sealed)
        os.chmod(tmp, 0o600)
        tmp.replace(destination)
        os.chmod(destination, 0o600)
        return destination

    def restore(self, profile_id: str, destination: str | Path) -> bool:
        artifact = self.artifact_path(profile_id)
        if not artifact.is_file():
            return False

        try:
            plain = self._fernet.decrypt(artifact.read_bytes())
        except (InvalidToken, ValueError) as exc:
            raise ProfileArtifactError("stored browser profile could not be decrypted") from exc

        destination_path = Path(destination)
        destination_path.mkdir(parents=True, exist_ok=True)
        root = destination_path.resolve()
        try:
            with zipfile.ZipFile(io.BytesIO(plain), "r") as archive:
                for info in archive.infolist():
                    candidate = (destination_path / info.filename).resolve()
                    if candidate != root and root not in candidate.parents:
                        raise ProfileArtifactError("stored browser profile archive is invalid")
                archive.extractall(destination_path)
        except zipfile.BadZipFile as exc:
            raise ProfileArtifactError("stored browser profile archive is invalid") from exc
        return True
