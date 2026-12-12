from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path
from typing import Any

from secure_state import SecretBox


DEFAULT_BUNDLE = Path(__file__).resolve().parent / "test_credentials" / "instagram_test_accounts.enc"
ROUTES_KEY = "proxy_routes"


@dataclass(frozen=True)
class ProxyRouteSecret:
    host: str
    port: int
    username: str
    password: str


def load_bundle(secret_box: SecretBox, path: Path = DEFAULT_BUNDLE) -> dict[str, Any]:
    return secret_box.read_json(path)


def save_bundle(secret_box: SecretBox, data: dict[str, Any], path: Path = DEFAULT_BUNDLE) -> None:
    secret_box.write_json(path, data)


def upsert_proxy_route(
    secret_box: SecretBox,
    route_id: str,
    route: ProxyRouteSecret,
    *,
    path: Path = DEFAULT_BUNDLE,
) -> None:
    data = load_bundle(secret_box, path)
    routes = data.get(ROUTES_KEY)
    if routes is None:
        routes = {}
        data[ROUTES_KEY] = routes
    if not isinstance(routes, dict):
        raise ValueError("proxy_routes must be an object")

    routes[route_id] = {
        "host": route.host,
        "port": int(route.port),
        "username": route.username,
        "password": route.password,
    }
    save_bundle(secret_box, data, path)


def load_proxy_route(
    secret_box: SecretBox,
    route_id: str,
    *,
    path: Path = DEFAULT_BUNDLE,
) -> ProxyRouteSecret:
    data = load_bundle(secret_box, path)
    routes = data.get(ROUTES_KEY)
    if not isinstance(routes, dict):
        raise KeyError(route_id)
    value = routes.get(route_id)
    if not isinstance(value, dict):
        raise KeyError(route_id)
    return ProxyRouteSecret(
        host=str(value["host"]),
        port=int(value["port"]),
        username=str(value["username"]),
        password=str(value["password"]),
    )


def parse_generated_proxy_line(value: str) -> ProxyRouteSecret:
    parts = value.strip().split(":", 3)
    if len(parts) != 4:
        raise ValueError("expected host:port:username:password")
    host, port, username, password = parts
    if not host or not username or not password:
        raise ValueError("proxy line contains an empty field")
    return ProxyRouteSecret(host=host, port=int(port), username=username, password=password)
