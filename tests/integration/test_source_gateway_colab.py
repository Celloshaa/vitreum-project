from __future__ import annotations

import json
import os
import secrets
import shutil
from pathlib import Path

import pytest

from goose_video_studio.remote.colab import RESULT_PREFIX, ColabController, parse_result
from goose_video_studio.remote.media import RemoteMediaInspector
from goose_video_studio.remote.source_transport import SourceTransport
from goose_video_studio.source_gateway import SourceGateway, manifest_source

_SOURCE_ENV = "GVS_REAL_COLAB_SOURCE"
_CLI_ENV = "GVS_COLAB_CLI"


def _real_source() -> Path:
    raw = os.environ.get(_SOURCE_ENV)
    if not raw:
        pytest.skip(f"set {_SOURCE_ENV} to run the real hosted-Colab source-transport gate")
    path = Path(raw).expanduser().resolve(strict=True)
    if not path.is_file():
        pytest.fail(f"{_SOURCE_ENV} is not a file: {path}")
    return path


def _colab_cli() -> str:
    configured = os.environ.get(_CLI_ENV)
    if configured:
        path = Path(configured).expanduser()
        if not path.is_file():
            pytest.fail(f"{_CLI_ENV} does not point to a file: {path}")
        return str(path)
    discovered = shutil.which("colab")
    if discovered is None:
        pytest.fail(f"official Colab CLI not found; set {_CLI_ENV}")
    return discovered


def _transport_probe_source(
    *,
    url: str,
    bearer_token: str,
    expected_hex: str,
    remote_port: int,
) -> str:
    return f"""\
import json
import urllib.request

url = {json.dumps(url)}
token = {json.dumps(bearer_token)}
expected_hex = {json.dumps(expected_hex)}
remote_port = {remote_port}
headers = {{"Authorization": f"Bearer {{token}}"}}

head = urllib.request.Request(url, headers=headers, method="HEAD")
with urllib.request.urlopen(head, timeout=20) as response:
    head_status = response.status
    accept_ranges = response.headers.get("Accept-Ranges")

end = max(0, len(bytes.fromhex(expected_hex)) - 1)
range_headers = dict(headers)
range_headers["Range"] = f"bytes=0-{{end}}"
request = urllib.request.Request(url, headers=range_headers)
with urllib.request.urlopen(request, timeout=20) as response:
    range_status = response.status
    content_range = response.headers.get("Content-Range")
    body_hex = response.read().hex()

port_hex = f"{{remote_port:04X}}"
listeners = []
with open("/proc/net/tcp", "r", encoding="utf-8") as handle:
    for row in handle.read().splitlines()[1:]:
        fields = row.split()
        local, state = fields[1], fields[3]
        address_hex, candidate_port = local.split(":", 1)
        if state == "0A" and candidate_port.upper() == port_hex:
            listeners.append(address_hex.upper())

print({json.dumps(RESULT_PREFIX)} + json.dumps({{
    "head_status": head_status,
    "accept_ranges": accept_ranges,
    "range_status": range_status,
    "content_range": content_range,
    "body_hex": body_hex,
    "listeners": listeners,
}}))
"""


def _seek_and_render_source(
    *,
    url: str,
    bearer_token: str,
    offsets: list[float],
    clip_seconds: float,
) -> str:
    header_literal = json.dumps(f"Authorization: Bearer {bearer_token}\r\n")
    return f"""\
import json
import subprocess
from pathlib import Path

url = {json.dumps(url)}
headers = {header_literal}
offsets = {json.dumps(offsets)}
clip_seconds = {clip_seconds!r}

for offset in offsets:
    command = [
        "ffmpeg", "-v", "error", "-ss", f"{{offset:.6f}}",
        "-headers", headers, "-i", url,
        "-t", f"{{clip_seconds:.6f}}", "-map", "0:v:0", "-f", "null", "-",
    ]
    completed = subprocess.run(command, check=False, capture_output=True, text=True)
    if completed.returncode != 0:
        raise RuntimeError(completed.stderr.strip() or f"range seek failed at {{offset}}")

output = Path("/content/gvs-q9-selected.mp4")
command = [
    "ffmpeg", "-v", "error", "-y", "-ss", f"{{offsets[0]:.6f}}",
    "-headers", headers, "-i", url,
    "-t", f"{{clip_seconds:.6f}}", "-map", "0:v:0", "-an",
    "-c:v", "libx264", "-preset", "veryfast", "-pix_fmt", "yuv420p",
    str(output),
]
completed = subprocess.run(command, check=False, capture_output=True, text=True)
if completed.returncode != 0:
    output.unlink(missing_ok=True)
    raise RuntimeError(completed.stderr.strip() or "selected-range render failed")
if not output.is_file() or output.stat().st_size == 0:
    raise RuntimeError("selected-range render is empty")

print({json.dumps(RESULT_PREFIX)} + json.dumps({{
    "rendered": True,
    "output_bytes": output.stat().st_size,
}}))
"""


def test_real_colab_reverse_loopback_range_transport() -> None:
    source_path = _real_source()
    cli = _colab_cli()
    source = manifest_source("qualification-source", source_path)
    token = secrets.token_urlsafe(32)
    sample_size = min(64, source.byte_size)
    if sample_size <= 0 or source.byte_size <= sample_size:
        pytest.fail("qualification source must be larger than the explicit Range probe")
    with source_path.open("rb") as handle:
        expected = handle.read(sample_size)

    controller = ColabController(cli=cli)
    gateway = SourceGateway((source,), token)
    transport: SourceTransport | None = None
    session_ready = False

    gateway.start()
    try:
        controller.ensure_session()
        session_ready = True

        transport = SourceTransport(controller, gateway.port)
        transport.start()
        remote_port = transport.remote_port
        assert remote_port is not None

        url = f"{transport.source_base_url}/source/{source.source_id}"
        probe = parse_result(
            controller.exec(
                _transport_probe_source(
                    url=url,
                    bearer_token=token,
                    expected_hex=expected.hex(),
                    remote_port=remote_port,
                )
            ).stdout
        )
        assert probe["head_status"] == 200
        assert probe["accept_ranges"] == "bytes"
        assert probe["range_status"] == 206
        assert probe["content_range"] == f"bytes 0-{sample_size - 1}/{source.byte_size}"
        assert probe["body_hex"] == expected.hex()
        assert "0100007F" in probe["listeners"]
        assert "00000000" not in probe["listeners"]
        assert gateway.bytes_served == sample_size

        inspected = RemoteMediaInspector(controller).inspect(
            source,
            source_base_url=transport.source_base_url,
            bearer_token=token,
        )
        duration_seconds = (
            inspected.duration_pts
            * inspected.time_base.numerator
            / inspected.time_base.denominator
        )
        assert duration_seconds > 0

        clip_seconds = min(0.75, max(0.1, duration_seconds / 20))
        latest_start = max(0.0, duration_seconds - clip_seconds)
        offsets = [
            min(latest_start, duration_seconds * 0.10),
            min(latest_start, duration_seconds * 0.75),
        ]
        before_seek = gateway.bytes_served
        rendered = parse_result(
            controller.exec(
                _seek_and_render_source(
                    url=url,
                    bearer_token=token,
                    offsets=offsets,
                    clip_seconds=clip_seconds,
                )
            ).stdout
        )
        assert rendered["rendered"] is True
        assert isinstance(rendered["output_bytes"], int)
        assert rendered["output_bytes"] > 0
        assert gateway.bytes_served > before_seek

        transport.ensure_alive()
    finally:
        if transport is not None:
            transport.stop()
        gateway.stop()
        if session_ready:
            controller.stop()
