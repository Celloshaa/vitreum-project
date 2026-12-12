"""Loopback-only authenticated byte-range access to selected source files."""

from __future__ import annotations

import hmac
import threading
from collections.abc import Iterable
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import BinaryIO
from urllib.parse import unquote, urlsplit

from goose_video_studio.contracts import SourceManifestEntry
from goose_video_studio.errors import SourceChanged

_READ_CHUNK_BYTES = 1024 * 1024


def manifest_source(source_id: str, path: str | Path) -> SourceManifestEntry:
    """Snapshot one selected source without reading its media payload."""
    resolved = Path(path).resolve(strict=True)
    if not resolved.is_file():
        raise ValueError(f"source is not a file: {resolved}")
    stat = resolved.stat()
    return SourceManifestEntry(
        source_id=source_id,
        absolute_path=resolved,
        byte_size=stat.st_size,
        mtime_ns=stat.st_mtime_ns,
    )


class SourceGateway:
    """Serve exactly one job's source allowlist from host loopback."""

    def __init__(
        self,
        sources: Iterable[SourceManifestEntry],
        bearer_token: str,
        *,
        port: int = 0,
    ) -> None:
        source_entries = tuple(sources)
        source_map = {source.source_id: source for source in source_entries}
        if not source_map:
            raise ValueError("at least one source is required")
        if len(source_map) != len(source_entries):
            raise ValueError("source_id values must be unique")
        if not bearer_token:
            raise ValueError("bearer_token must not be empty")
        self._sources = source_map
        self._bearer_token = bearer_token
        self._port = port
        self._server: _SourceHTTPServer | None = None
        self._thread: threading.Thread | None = None
        self._bytes_served = 0
        self._bytes_lock = threading.Lock()

    @property
    def bytes_served(self) -> int:
        with self._bytes_lock:
            return self._bytes_served

    @property
    def port(self) -> int:
        if self._server is None:
            raise RuntimeError("source gateway is not running")
        return self._server.server_address[1]

    @property
    def base_url(self) -> str:
        return f"http://127.0.0.1:{self.port}"

    def start(self) -> None:
        if self._server is not None:
            return
        server = _SourceHTTPServer(("127.0.0.1", self._port), _SourceRequestHandler)
        server.gateway = self
        thread = threading.Thread(
            target=server.serve_forever,
            name="gvs-source-gateway",
            daemon=True,
        )
        thread.start()
        self._server = server
        self._thread = thread

    def stop(self) -> None:
        server = self._server
        if server is None:
            return
        server.shutdown()
        server.server_close()
        thread = self._thread
        if thread is not None:
            thread.join()
        self._server = None
        self._thread = None

    def _authorized(self, authorization: str | None) -> bool:
        if authorization is None or not authorization.startswith("Bearer "):
            return False
        return hmac.compare_digest(authorization.removeprefix("Bearer "), self._bearer_token)

    def _source(self, source_id: str) -> SourceManifestEntry | None:
        return self._sources.get(source_id)

    def _verify_source(self, source: SourceManifestEntry) -> None:
        try:
            stat = source.absolute_path.stat()
        except FileNotFoundError as exc:
            raise SourceChanged(f"source disappeared: {source.source_id}") from exc
        if not source.absolute_path.is_file():
            raise SourceChanged(f"source is no longer a file: {source.source_id}")
        if stat.st_size != source.byte_size or stat.st_mtime_ns != source.mtime_ns:
            raise SourceChanged(f"source changed after job creation: {source.source_id}")

    def _write_and_record(self, writer: BinaryIO, chunk: bytes) -> None:
        with self._bytes_lock:
            writer.write(chunk)
            self._bytes_served += len(chunk)


class _SourceHTTPServer(ThreadingHTTPServer):
    daemon_threads = True
    gateway: SourceGateway


class _SourceRequestHandler(BaseHTTPRequestHandler):
    server: _SourceHTTPServer

    def do_HEAD(self) -> None:  # noqa: N802
        self._serve(send_body=False)

    def do_GET(self) -> None:  # noqa: N802
        self._serve(send_body=True)

    def log_message(self, format: str, *args: object) -> None:
        return

    def _serve(self, *, send_body: bool) -> None:
        gateway = self.server.gateway
        if not gateway._authorized(self.headers.get("Authorization")):
            self.send_response(401)
            self.send_header("WWW-Authenticate", "Bearer")
            self.send_header("Content-Length", "0")
            self.end_headers()
            return

        source_id = _source_id_from_path(self.path)
        if source_id is None:
            self.send_error(404)
            return
        source = gateway._source(source_id)
        if source is None:
            self.send_error(404)
            return

        try:
            gateway._verify_source(source)
        except SourceChanged:
            self.send_response(409)
            self.send_header("Content-Length", "0")
            self.end_headers()
            return

        try:
            start, end, partial = _parse_range(self.headers.get("Range"), source.byte_size)
        except ValueError:
            self.send_response(416)
            self.send_header("Accept-Ranges", "bytes")
            self.send_header("Content-Range", f"bytes */{source.byte_size}")
            self.send_header("Content-Length", "0")
            self.end_headers()
            return

        length = end - start + 1
        self.send_response(206 if partial else 200)
        self.send_header("Accept-Ranges", "bytes")
        self.send_header("Content-Type", "application/octet-stream")
        self.send_header("Content-Length", str(length))
        if partial:
            self.send_header("Content-Range", f"bytes {start}-{end}/{source.byte_size}")
        self.end_headers()
        if not send_body:
            return

        with source.absolute_path.open("rb") as handle:
            handle.seek(start)
            remaining = length
            while remaining:
                chunk = handle.read(min(_READ_CHUNK_BYTES, remaining))
                if not chunk:
                    break
                try:
                    gateway._write_and_record(self.wfile, chunk)
                except (BrokenPipeError, ConnectionResetError):
                    break
                remaining -= len(chunk)


def _source_id_from_path(raw_path: str) -> str | None:
    path = urlsplit(raw_path).path
    prefix = "/source/"
    if not path.startswith(prefix):
        return None
    source_id = unquote(path[len(prefix) :])
    if not source_id or "/" in source_id:
        return None
    return source_id


def _parse_range(header: str | None, size: int) -> tuple[int, int, bool]:
    if header is None:
        return 0, size - 1, False
    if not header.startswith("bytes=") or "," in header:
        raise ValueError("unsupported byte range")
    spec = header.removeprefix("bytes=").strip()
    if "-" not in spec:
        raise ValueError("invalid byte range")
    first, last = spec.split("-", 1)
    if not first:
        try:
            suffix_length = int(last)
        except ValueError as exc:
            raise ValueError("invalid suffix range") from exc
        if suffix_length <= 0:
            raise ValueError("invalid suffix range")
        start = max(0, size - suffix_length)
        return start, size - 1, True

    try:
        start = int(first)
    except ValueError as exc:
        raise ValueError("invalid range start") from exc
    if start < 0 or start >= size:
        raise ValueError("range start outside source")
    if not last:
        return start, size - 1, True
    try:
        end = int(last)
    except ValueError as exc:
        raise ValueError("invalid range end") from exc
    if end < start:
        raise ValueError("range end precedes start")
    return start, min(end, size - 1), True
