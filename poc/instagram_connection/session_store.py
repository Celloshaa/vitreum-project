from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Any

from instagrapi import Client

from secure_state import SecretBox


class SessionStore:
    def __init__(self, state_dir: Path) -> None:
        self.state_dir = Path(state_dir)
        self.state_dir.mkdir(parents=True, exist_ok=True, mode=0o700)
        self.secrets = SecretBox(self.state_dir)

    def path(self, key: str) -> Path:
        return self.state_dir / f"{key}.session.enc"

    def legacy_path(self, key: str) -> Path:
        return self.state_dir / f"{key}.session.json"

    def exists(self, key: str) -> bool:
        return self.path(key).exists() or self.legacy_path(key).exists()

    def save_settings(self, key: str, settings: dict[str, Any]) -> None:
        self.secrets.write_json(self.path(key), settings)

    def load_settings(self, key: str) -> dict[str, Any]:
        encrypted = self.path(key)
        if encrypted.exists():
            return self.secrets.read_json(encrypted)

        legacy = self.legacy_path(key)
        if not legacy.exists():
            raise FileNotFoundError(encrypted)

        data = json.loads(legacy.read_text())
        if not isinstance(data, dict):
            raise ValueError("Legacy session is not a JSON object")
        self.save_settings(key, data)
        legacy.unlink(missing_ok=True)
        return data

    def load_client(self, key: str) -> Client:
        client = Client()
        client.set_settings(self.load_settings(key))
        return client

    def save_client(self, key: str, client: Client) -> None:
        self.save_settings(key, client.get_settings())

    def delete(self, key: str) -> None:
        self.path(key).unlink(missing_ok=True)
        self.legacy_path(key).unlink(missing_ok=True)

    @property
    def encryption_mode(self) -> str:
        return self.secrets.mode
