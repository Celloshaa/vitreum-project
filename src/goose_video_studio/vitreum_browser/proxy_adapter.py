from __future__ import annotations

import base64
import selectors
import socket
import socketserver
import threading
from dataclasses import dataclass, field


_HEADER_LIMIT = 64 * 1024


@dataclass(frozen=True)
class UpstreamHttpProxy:
    host: str
    port: int
    username: str = field(repr=False)
    password: str = field(repr=False)

    def authorization_header(self) -> bytes:
        token = base64.b64encode(f"{self.username}:{self.password}".encode()).decode()
        return f"Proxy-Authorization: Basic {token}\r\n".encode()


class _ThreadingTCPServer(socketserver.ThreadingTCPServer):
    allow_reuse_address = True
    daemon_threads = True


class AuthenticatedHttpProxyAdapter:
    """Expose a local unauthenticated HTTP proxy backed by one authenticated HTTP proxy."""

    def __init__(
        self,
        upstream: UpstreamHttpProxy,
        *,
        listen_host: str = "127.0.0.1",
        listen_port: int = 0,
        connect_timeout: float = 10.0,
    ) -> None:
        self.upstream = upstream
        self.listen_host = listen_host
        self.listen_port = listen_port
        self.connect_timeout = connect_timeout
        self._server: _ThreadingTCPServer | None = None
        self._thread: threading.Thread | None = None

    @property
    def endpoint(self) -> str:
        if self._server is None:
            raise RuntimeError("proxy adapter is not running")
        host, port = self._server.server_address[:2]
        return f"http://{host}:{port}"

    def is_alive(self) -> bool:
        return (
            self._server is not None
            and self._thread is not None
            and self._thread.is_alive()
        )

    def start(self) -> str:
        if self._server is not None:
            if self.is_alive():
                return self.endpoint
            self._server.server_close()
            self._server = None
            self._thread = None

        adapter = self

        class Handler(socketserver.BaseRequestHandler):
            def handle(self) -> None:
                try:
                    adapter._handle(self.request)
                except OSError:
                    # Upstream timeouts/resets are expected network failures.
                    # Close the client connection fail-closed instead of leaking
                    # socketserver tracebacks into runtime logs.
                    return

        self._server = _ThreadingTCPServer((self.listen_host, self.listen_port), Handler)
        self._thread = threading.Thread(
            target=self._server.serve_forever,
            name="vitreum-proxy-adapter",
            daemon=True,
        )
        self._thread.start()
        return self.endpoint

    def stop(self) -> None:
        server = self._server
        thread = self._thread
        self._server = None
        self._thread = None
        if server is None:
            return
        if thread is not None and thread.is_alive():
            server.shutdown()
        server.server_close()
        if thread is not None and thread.is_alive():
            thread.join(timeout=2)

    def __enter__(self) -> "AuthenticatedHttpProxyAdapter":
        self.start()
        return self

    def __exit__(self, exc_type, exc, tb) -> None:
        self.stop()

    def _handle(self, client: socket.socket) -> None:
        client.settimeout(self.connect_timeout)
        first, buffered = self._read_headers(client)
        if not first:
            return

        line, _, rest = first.partition(b"\r\n")
        parts = line.split(b" ", 2)
        if len(parts) != 3:
            return

        method = parts[0].upper()
        upstream = socket.create_connection(
            (self.upstream.host, self.upstream.port),
            timeout=self.connect_timeout,
        )
        try:
            upstream.settimeout(self.connect_timeout)
            rewritten = self._inject_proxy_authorization(line, rest)
            upstream.sendall(rewritten)

            if method == b"CONNECT":
                response, upstream_buffered = self._read_headers(upstream)
                if not response:
                    return
                client.sendall(response)
                if upstream_buffered:
                    client.sendall(upstream_buffered)
                status_line = response.split(b"\r\n", 1)[0]
                if b" 200 " not in status_line:
                    return
                if buffered:
                    upstream.sendall(buffered)
            elif buffered:
                upstream.sendall(buffered)

            self._relay(client, upstream)
        finally:
            upstream.close()

    def _inject_proxy_authorization(self, request_line: bytes, headers: bytes) -> bytes:
        kept: list[bytes] = []
        for header in headers.split(b"\r\n"):
            if not header:
                continue
            name = header.split(b":", 1)[0].strip().lower()
            if name in {b"proxy-authorization", b"proxy-connection"}:
                continue
            kept.append(header)

        return (
            request_line
            + b"\r\n"
            + self.upstream.authorization_header()
            + b"Proxy-Connection: Keep-Alive\r\n"
            + b"\r\n".join(kept)
            + b"\r\n\r\n"
        )

    @staticmethod
    def _read_headers(sock: socket.socket) -> tuple[bytes, bytes]:
        data = bytearray()
        marker = b"\r\n\r\n"
        while marker not in data:
            chunk = sock.recv(4096)
            if not chunk:
                break
            data.extend(chunk)
            if len(data) > _HEADER_LIMIT:
                raise ValueError("proxy header block exceeded limit")

        raw = bytes(data)
        if marker not in raw:
            return raw, b""
        head, tail = raw.split(marker, 1)
        return head + marker, tail

    @staticmethod
    def _relay(left: socket.socket, right: socket.socket) -> None:
        selector = selectors.DefaultSelector()
        left.setblocking(False)
        right.setblocking(False)
        selector.register(left, selectors.EVENT_READ, right)
        selector.register(right, selectors.EVENT_READ, left)
        try:
            while selector.get_map():
                for key, _ in selector.select(timeout=30):
                    source = key.fileobj
                    target = key.data
                    try:
                        chunk = source.recv(64 * 1024)
                    except BlockingIOError:
                        continue
                    if not chunk:
                        try:
                            selector.unregister(source)
                        except Exception:
                            pass
                        try:
                            target.shutdown(socket.SHUT_WR)
                        except OSError:
                            pass
                        continue
                    target.sendall(chunk)
        finally:
            selector.close()
