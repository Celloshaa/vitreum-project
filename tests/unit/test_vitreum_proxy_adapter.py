from __future__ import annotations

import base64
import socket
import socketserver
import threading
from dataclasses import dataclass, field
from pathlib import Path

from goose_video_studio.vitreum_browser.proxy_adapter import (
    AuthenticatedHttpProxyAdapter,
    UpstreamHttpProxy,
)
from flame_route_runtime import DEFAULT_CONNECT_TIMEOUT_SECONDS, FlameRouteAdapter
from route_vault import (
    ProxyRouteSecret,
    load_proxy_route,
    upsert_proxy_route,
)
from secure_state import SecretBox


def _recv_headers(sock: socket.socket) -> tuple[bytes, bytes]:
    data = bytearray()
    marker = b"\r\n\r\n"
    while marker not in data:
        chunk = sock.recv(4096)
        if not chunk:
            break
        data.extend(chunk)
    raw = bytes(data)
    if marker not in raw:
        return raw, b""
    head, tail = raw.split(marker, 1)
    return head + marker, tail


@dataclass
class UpstreamCapture:
    requests: list[bytes] = field(default_factory=list)
    tunneled: list[bytes] = field(default_factory=list)


class FakeUpstream:
    def __init__(self) -> None:
        self.capture = UpstreamCapture()
        capture = self.capture

        class Handler(socketserver.BaseRequestHandler):
            def handle(self) -> None:
                headers, buffered = _recv_headers(self.request)
                capture.requests.append(headers)
                method = headers.split(b" ", 1)[0].upper()
                if method == b"CONNECT":
                    self.request.sendall(
                        b"HTTP/1.1 200 Connection established\r\n"
                        b"Proxy-Agent: fake\r\n\r\n"
                    )
                    payload = buffered or self.request.recv(4096)
                    capture.tunneled.append(payload)
                    self.request.sendall(payload)
                    return

                self.request.sendall(
                    b"HTTP/1.1 200 OK\r\n"
                    b"Content-Length: 2\r\n"
                    b"Connection: close\r\n\r\nOK"
                )

        class Server(socketserver.ThreadingTCPServer):
            allow_reuse_address = True
            daemon_threads = True

        self.server = Server(("127.0.0.1", 0), Handler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()

    @property
    def address(self) -> tuple[str, int]:
        host, port = self.server.server_address[:2]
        return str(host), int(port)

    def close(self) -> None:
        self.server.shutdown()
        self.server.server_close()
        self.thread.join(timeout=2)


def _adapter(upstream: FakeUpstream) -> AuthenticatedHttpProxyAdapter:
    host, port = upstream.address
    return AuthenticatedHttpProxyAdapter(
        UpstreamHttpProxy(host, port, "flame-user", "flame-pass")
    )


def test_http_request_injects_upstream_auth_and_relays_response() -> None:
    upstream = FakeUpstream()
    adapter = _adapter(upstream)
    endpoint = adapter.start()
    try:
        _, address = endpoint.split("://", 1)
        host, port = address.rsplit(":", 1)
        with socket.create_connection((host, int(port)), timeout=2) as client:
            client.sendall(
                b"GET http://example.test/path HTTP/1.1\r\n"
                b"Host: example.test\r\n"
                b"Proxy-Authorization: Basic should-be-replaced\r\n\r\n"
            )
            response = client.recv(4096)

        expected = base64.b64encode(b"flame-user:flame-pass")
        request = upstream.capture.requests[0]
        assert b"HTTP/1.1 200 OK" in response
        assert b"Proxy-Authorization: Basic " + expected in request
        assert b"should-be-replaced" not in request
    finally:
        adapter.stop()
        upstream.close()


def test_connect_tunnel_forwards_buffered_payload() -> None:
    upstream = FakeUpstream()
    adapter = _adapter(upstream)
    endpoint = adapter.start()
    try:
        _, address = endpoint.split("://", 1)
        host, port = address.rsplit(":", 1)
        with socket.create_connection((host, int(port)), timeout=2) as client:
            client.sendall(
                b"CONNECT example.test:443 HTTP/1.1\r\n"
                b"Host: example.test:443\r\n\r\n"
                b"hello"
            )
            response = client.recv(4096)
            if b"hello" not in response:
                response += client.recv(4096)

        expected = base64.b64encode(b"flame-user:flame-pass")
        request = upstream.capture.requests[0]
        assert request.startswith(b"CONNECT example.test:443 HTTP/1.1")
        assert b"Proxy-Authorization: Basic " + expected in request
        assert b"HTTP/1.1 200 Connection established" in response
        assert b"hello" in response
        assert upstream.capture.tunneled == [b"hello"]
    finally:
        adapter.stop()
        upstream.close()


def test_expected_network_timeout_closes_client_without_traceback(capsys) -> None:
    class TimeoutAdapter(AuthenticatedHttpProxyAdapter):
        def _handle(self, client: socket.socket) -> None:
            raise TimeoutError("simulated upstream timeout")

    adapter = TimeoutAdapter(UpstreamHttpProxy("127.0.0.1", 9, "user", "pass"))
    endpoint = adapter.start()
    try:
        _, address = endpoint.split("://", 1)
        host, port = address.rsplit(":", 1)
        with socket.create_connection((host, int(port)), timeout=2) as client:
            client.settimeout(2)
            assert client.recv(1) == b""
        captured = capsys.readouterr()
        assert "Traceback" not in captured.err
        assert "simulated upstream timeout" not in captured.err
    finally:
        adapter.stop()


def test_flame_route_uses_residential_connect_timeout() -> None:
    route = FlameRouteAdapter()

    assert DEFAULT_CONNECT_TIMEOUT_SECONDS == 20.0
    assert route.connect_timeout == DEFAULT_CONNECT_TIMEOUT_SECONDS


def test_flame_route_uses_runtime_bundle_override(monkeypatch, tmp_path: Path) -> None:
    runtime_bundle = tmp_path / "runtime-route.enc"
    explicit_bundle = tmp_path / "explicit-route.enc"
    monkeypatch.setenv("VITREUM_ADVANCED_ROUTE_BUNDLE", str(runtime_bundle))

    assert FlameRouteAdapter().bundle == runtime_bundle
    assert FlameRouteAdapter(bundle=explicit_bundle).bundle == explicit_bundle


def test_route_vault_keeps_bundle_route_only(tmp_path: Path) -> None:
    state = tmp_path / "state"
    bundle = tmp_path / "instagram_test_accounts.enc"
    box = SecretBox(state)
    box.write_json(bundle, {"proxy_routes": {}})

    upsert_proxy_route(
        box,
        "flame_trial_premium",
        ProxyRouteSecret(
            host="proxy.flameproxies.com",
            port=8989,
            username="route-user",
            password="route-pass",
        ),
        path=bundle,
    )

    data = box.read_json(bundle)
    route = load_proxy_route(box, "flame_trial_premium", path=bundle)

    assert set(data) == {"proxy_routes"}
    assert route.host == "proxy.flameproxies.com"
    assert route.port == 8989
    assert route.username == "route-user"
    assert route.password == "route-pass"
