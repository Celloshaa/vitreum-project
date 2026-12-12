from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Any

from cryptography.fernet import Fernet, InvalidToken


class SecretBox:
    """Small encrypted-at-rest store for Instagram auth/session material.

    Production can require an externally supplied Fernet key by setting
    IG_REQUIRE_EXTERNAL_SESSION_KEY=1. The local 0600 key fallback exists only
    so the comparative PoC remains self-contained.
    """

    def __init__(self, state_dir: Path) -> None:
        self.state_dir = Path(state_dir)
        self.state_dir.mkdir(parents=True, exist_ok=True, mode=0o700)
        self.key_path = self.state_dir / "session_master.key"
        external = os.getenv("INSTAGRAM_SESSION_MASTER_KEY", "").strip()
        require_external = os.getenv("IG_REQUIRE_EXTERNAL_SESSION_KEY", "").strip() == "1"

        if external:
            key = external.encode()
            self.mode = "external_key"
        elif require_external:
            raise RuntimeError(
                "INSTAGRAM_SESSION_MASTER_KEY is required when "
                "IG_REQUIRE_EXTERNAL_SESSION_KEY=1"
            )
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

    def seal_text(self, value: str) -> str:
        return self.fernet.encrypt(value.encode()).decode()

    def open_text(self, value: str) -> str:
        try:
            return self.fernet.decrypt(value.encode()).decode()
        except (InvalidToken, ValueError, UnicodeDecodeError) as exc:
            raise ValueError("Encrypted value could not be decoded") from exc

    def write_json(self, path: Path, data: dict[str, Any]) -> None:
        path = Path(path)
        encoded = json.dumps(
            data,
            ensure_ascii=False,
            separators=(",", ":"),
            default=str,
        ).encode()
        sealed = self.fernet.encrypt(encoded)
        tmp = path.with_suffix(path.suffix + ".tmp")
        tmp.write_bytes(sealed)
        os.chmod(tmp, 0o600)
        tmp.replace(path)
        os.chmod(path, 0o600)

    def read_json(self, path: Path) -> dict[str, Any]:
        try:
            plain = self.fernet.decrypt(Path(path).read_bytes())
            data = json.loads(plain)
        except (InvalidToken, ValueError, json.JSONDecodeError) as exc:
            raise ValueError("Encrypted state could not be decoded") from exc
        if not isinstance(data, dict):
            raise ValueError("Encrypted state is not a JSON object")
        return data
