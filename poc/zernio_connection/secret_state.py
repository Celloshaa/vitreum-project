from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Any

from cryptography.fernet import Fernet, InvalidToken


class SecretBox:
    """Encrypted-at-rest PoC state. Secrets are never written as plaintext."""

    def __init__(self, state_dir: Path) -> None:
        self.state_dir = Path(state_dir)
        self.state_dir.mkdir(parents=True, exist_ok=True, mode=0o700)
        self.key_path = self.state_dir / "session_master.key"
        external = os.getenv("ZERNIO_SESSION_MASTER_KEY", "").strip()
        if external:
            key = external.encode()
            self.mode = "external_key"
        else:
            if self.key_path.exists():
                key = self.key_path.read_bytes().strip()
            else:
                key = Fernet.generate_key()
                tmp = self.key_path.with_suffix(".tmp")
                tmp.write_bytes(key)
                os.chmod(tmp, 0o600)
                tmp.replace(self.key_path)
                os.chmod(self.key_path, 0o600)
            self.mode = "local_poc_key"
        self.fernet = Fernet(key)

    def seal_bytes(self, raw: bytes) -> bytes:
        return self.fernet.encrypt(raw)

    def open_bytes(self, sealed: bytes) -> bytes:
        try:
            return self.fernet.decrypt(sealed)
        except InvalidToken as exc:
            raise ValueError("Encrypted state could not be decoded") from exc

    def write_json(self, path: Path, data: dict[str, Any]) -> None:
        path = Path(path)
        path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
        raw = json.dumps(data, ensure_ascii=False, separators=(",", ":"), default=str).encode()
        sealed = self.seal_bytes(raw)
        tmp = path.with_suffix(path.suffix + ".tmp")
        tmp.write_bytes(sealed)
        os.chmod(tmp, 0o600)
        tmp.replace(path)
        os.chmod(path, 0o600)

    def read_json(self, path: Path) -> dict[str, Any]:
        try:
            raw = self.open_bytes(Path(path).read_bytes())
            data = json.loads(raw)
        except (ValueError, json.JSONDecodeError, OSError) as exc:
            raise ValueError("Encrypted state could not be decoded") from exc
        if not isinstance(data, dict):
            raise ValueError("Encrypted state is not a JSON object")
        return data
