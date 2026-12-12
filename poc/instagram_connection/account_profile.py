from __future__ import annotations

import hashlib
import json
import threading
import time
import urllib.request
from pathlib import Path
from typing import Any

from secure_state import SecretBox


class AccountProfileError(RuntimeError):
    """Raised when an account's pinned connection identity drifts."""


def _stable_hash(value: Any) -> str:
    raw = json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False, default=str)
    return hashlib.sha256(raw.encode()).hexdigest()


def _device_identity(settings: dict[str, Any]) -> dict[str, Any]:
    return {
        "device_settings": settings.get("device_settings") or {},
        "uuids": settings.get("uuids") or {},
        "locale": settings.get("locale"),
        "country": settings.get("country"),
        "country_code": settings.get("country_code"),
        "timezone_offset": settings.get("timezone_offset"),
        "timezone_name": settings.get("timezone_name"),
    }


class AccountProfileStore:
    """Encrypted immutable connection identity for each Instagram account.

    Passwords, cookies and authorization are never stored here. The profile
    preserves device/UUID/locale/timezone identity from the first connection
    attempt and pins the exact network route plus observed egress IP.
    """

    def __init__(self, state_dir: Path) -> None:
        self.state_dir = Path(state_dir)
        self.state_dir.mkdir(parents=True, exist_ok=True, mode=0o700)
        self.secrets = SecretBox(self.state_dir)
        self._egress_cache: dict[str, tuple[float, str]] = {}
        self._lock = threading.Lock()

    def path(self, key: str) -> Path:
        return self.state_dir / f"{key}.profile.enc"

    def load(self, key: str) -> dict[str, Any] | None:
        path = self.path(key)
        if not path.exists():
            return None
        return self.secrets.read_json(path)

    def save(self, key: str, profile: dict[str, Any]) -> None:
        self.secrets.write_json(self.path(key), profile)

    def delete(self, key: str) -> None:
        self.path(key).unlink(missing_ok=True)

    def apply_pinned_identity(self, key: str, client) -> dict[str, Any] | None:
        profile = self.load(key)
        if not profile:
            return None
        identity = profile.get("client_identity")
        if not isinstance(identity, dict):
            return profile

        current = dict(client.get_settings())
        for name in (
            "device_settings",
            "uuids",
            "locale",
            "country",
            "country_code",
            "timezone_offset",
            "timezone_name",
        ):
            if name in identity:
                current[name] = identity[name]
        client.set_settings(current)
        return profile

    @staticmethod
    def _route_fingerprint(proxy: str | None) -> str:
        # Hash the full DSN so sticky-session/user credentials that select a
        # different proxy route cannot silently replace the pinned route.
        return _stable_hash(proxy or "direct")

    def _egress_ip(self, proxy: str | None) -> str:
        route = self._route_fingerprint(proxy)
        now = time.monotonic()
        with self._lock:
            cached = self._egress_cache.get(route)
            if cached and now - cached[0] < 60:
                return cached[1]

        if proxy:
            import requests

            response = requests.get(
                "https://api.ipify.org?format=json",
                proxies={"http": proxy, "https": proxy},
                timeout=8,
            )
            response.raise_for_status()
            ip = str(response.json().get("ip") or "").strip()
        else:
            with urllib.request.urlopen("https://api.ipify.org?format=json", timeout=8) as response:
                ip = str(json.loads(response.read().decode()).get("ip") or "").strip()

        if not ip:
            raise AccountProfileError("Could not determine account egress identity")
        with self._lock:
            self._egress_cache[route] = (now, ip)
        return ip

    def ensure(self, key: str, client, proxy: str | None) -> dict[str, Any]:
        settings = client.get_settings()
        identity = _device_identity(settings)
        device_hash = _stable_hash(identity)
        proxy_hash = self._route_fingerprint(proxy)
        egress_ip = self._egress_ip(proxy)

        existing = self.load(key)
        if existing is None:
            profile = {
                "version": 2,
                "created_at": int(time.time()),
                "device_fingerprint": device_hash,
                "client_identity": identity,
                "proxy_fingerprint": proxy_hash,
                "egress_ip": egress_ip,
                "network_mode": "proxy" if proxy else "direct",
            }
            self.save(key, profile)
            return profile

        # Migrate the first profile format in place without changing identity.
        if not isinstance(existing.get("client_identity"), dict):
            existing["version"] = 2
            existing["client_identity"] = identity
            existing["device_fingerprint"] = device_hash
            existing["proxy_fingerprint"] = proxy_hash
            self.save(key, existing)

        if existing.get("device_fingerprint") != device_hash:
            raise AccountProfileError("Pinned Instagram device identity changed")
        if existing.get("proxy_fingerprint") != proxy_hash:
            raise AccountProfileError("Pinned Instagram proxy route changed")
        if existing.get("egress_ip") != egress_ip:
            raise AccountProfileError("Pinned Instagram egress IP changed")
        return existing

    def rebind_network(self, key: str, client, proxy: str | None) -> dict[str, Any]:
        """Explicitly migrate only the network route for a paused account.

        This never changes the pinned device identity.  Call it only after the
        new proxy/egress has been deliberately provisioned and verified.
        """
        existing = self.load(key)
        if existing is None:
            return self.ensure(key, client, proxy)

        settings = client.get_settings()
        device_hash = _stable_hash(_device_identity(settings))
        if existing.get("device_fingerprint") != device_hash:
            raise AccountProfileError(
                "Refusing network migration because the pinned device identity changed"
            )

        egress_ip = self._egress_ip(proxy)
        updated = dict(existing)
        updated.update(
            proxy_fingerprint=self._route_fingerprint(proxy),
            egress_ip=egress_ip,
            network_mode="proxy" if proxy else "direct",
            network_migrated_at=int(time.time()),
        )
        self.save(key, updated)
        return updated
