from __future__ import annotations

import http.client
import os
from pathlib import Path

import pytest
from pydantic import ValidationError

from goose_video_studio.contracts import SourceManifestEntry
from goose_video_studio.source_gateway import SourceGateway, manifest_source


def _request(
    gateway: SourceGateway,
    method: str,
    path: str,
    *,
    token: str | None = "secret",
    range_header: str | None = None,
) -> tuple[int, dict[str, str], bytes]:
    connection = http.client.HTTPConnection("127.0.0.1", gateway.port, timeout=2)
    headers: dict[str, str] = {}
    if token is not None:
        headers["Authorization"] = f"Bearer {token}"
    if range_header is not None:
        headers["Range"] = range_header
    connection.request(method, path, headers=headers)
    response = connection.getresponse()
    body = response.read()
    result = response.status, {key.lower(): value for key, value in response.getheaders()}, body
    connection.close()
    return result


@pytest.fixture
def source_file(tmp_path: Path) -> Path:
    path = tmp_path / "source.mp4"
    path.write_bytes(b"0123456789abcdef")
    return path


@pytest.fixture
def gateway(source_file: Path) -> SourceGateway:
    value = SourceGateway((manifest_source("source-1", source_file),), "secret")
    value.start()
    try:
        yield value
    finally:
        value.stop()


def test_manifest_snapshots_absolute_path_without_payload_hash(source_file: Path) -> None:
    entry = manifest_source("source-1", source_file)
    stat = source_file.stat()
    assert entry.absolute_path == source_file.resolve()
    assert entry.byte_size == stat.st_size
    assert entry.mtime_ns == stat.st_mtime_ns
    with pytest.raises(ValidationError):
        SourceManifestEntry(
            source_id="source-1",
            absolute_path=Path("relative.mp4"),
            byte_size=1,
            mtime_ns=0,
        )


def test_gateway_requires_unique_sources_and_token(source_file: Path) -> None:
    entry = manifest_source("source-1", source_file)
    with pytest.raises(ValueError, match="unique"):
        SourceGateway((entry, entry), "secret")
    with pytest.raises(ValueError, match="bearer_token"):
        SourceGateway((entry,), "")


def test_gateway_binds_loopback_and_serves_authenticated_full_get(gateway: SourceGateway) -> None:
    assert gateway.base_url.startswith("http://127.0.0.1:")
    status, headers, body = _request(gateway, "GET", "/source/source-1")
    assert status == 200
    assert headers["accept-ranges"] == "bytes"
    assert headers["content-length"] == "16"
    assert body == b"0123456789abcdef"
    assert gateway.bytes_served == len(body)


@pytest.mark.parametrize(
    ("range_header", "expected", "content_range"),
    [
        ("bytes=2-5", b"2345", "bytes 2-5/16"),
        ("bytes=12-", b"cdef", "bytes 12-15/16"),
        ("bytes=-4", b"cdef", "bytes 12-15/16"),
        ("bytes=14-99", b"ef", "bytes 14-15/16"),
    ],
)
def test_gateway_supports_single_byte_ranges(
    gateway: SourceGateway,
    range_header: str,
    expected: bytes,
    content_range: str,
) -> None:
    status, headers, body = _request(
        gateway,
        "GET",
        "/source/source-1",
        range_header=range_header,
    )
    assert status == 206
    assert headers["content-range"] == content_range
    assert headers["content-length"] == str(len(expected))
    assert body == expected


def test_head_returns_metadata_without_serving_payload(gateway: SourceGateway) -> None:
    status, headers, body = _request(
        gateway,
        "HEAD",
        "/source/source-1",
        range_header="bytes=4-7",
    )
    assert status == 206
    assert headers["content-range"] == "bytes 4-7/16"
    assert headers["content-length"] == "4"
    assert body == b""
    assert gateway.bytes_served == 0


def test_gateway_rejects_unauthorized_unknown_and_multiple_range(gateway: SourceGateway) -> None:
    assert _request(gateway, "GET", "/source/source-1", token=None)[0] == 401
    assert _request(gateway, "GET", "/source/missing")[0] == 404
    status, headers, body = _request(
        gateway,
        "GET",
        "/source/source-1",
        range_header="bytes=0-1,4-5",
    )
    assert status == 416
    assert headers["content-range"] == "bytes */16"
    assert body == b""


def test_gateway_rejects_source_changed_after_manifest(
    gateway: SourceGateway,
    source_file: Path,
) -> None:
    stat = source_file.stat()
    os.utime(source_file, ns=(stat.st_atime_ns, stat.st_mtime_ns + 1_000_000))
    status, _, body = _request(gateway, "GET", "/source/source-1")
    assert status == 409
    assert body == b""
