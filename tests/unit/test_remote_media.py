from __future__ import annotations

import subprocess
from pathlib import Path

import pytest

from goose_video_studio.contracts import SourceManifestEntry
from goose_video_studio.errors import InvalidMedia
from goose_video_studio.remote.colab import RESULT_PREFIX
from goose_video_studio.remote.media import (
    RemoteMediaInspector,
    _ffprobe_source,
    inspected_source_from_ffprobe,
)


class FakeController:
    def __init__(self, payload: str) -> None:
        self.payload = payload
        self.sources: list[str] = []

    def exec(self, source: str) -> subprocess.CompletedProcess[str]:
        self.sources.append(source)
        return subprocess.CompletedProcess(
            args=["colab", "exec"],
            returncode=0,
            stdout=f"{RESULT_PREFIX}{self.payload}\n",
            stderr="",
        )


def test_remote_inspector_uses_forwarded_url_and_authorization_header() -> None:
    controller = FakeController(
        '{"ffprobe":{"streams":['
        '{"codec_type":"video","codec_name":"h264","time_base":"1/90000",'
        '"start_pts":0,"duration_ts":900000},'
        '{"codec_type":"audio","codec_name":"aac"}],"format":{}}}'
    )
    inspector = RemoteMediaInspector(controller)  # type: ignore[arg-type]
    source = SourceManifestEntry(
        source_id="source one",
        absolute_path=Path("/media/source.mp4"),
        byte_size=123,
        mtime_ns=456,
    )
    result = inspector.inspect(
        source,
        source_base_url="http://127.0.0.1:43210",
        bearer_token="secret",
    )
    assert result.source_id == "source one"
    assert result.duration_pts == 900000
    assert result.has_audio is True
    assert result.audio_codec == "aac"
    remote_source = controller.sources[0]
    assert "http://127.0.0.1:43210/source/source%20one" in remote_source
    assert "Authorization: Bearer secret" in remote_source
    assert "ffprobe" in remote_source


def test_parser_uses_format_duration_and_rotation_side_data() -> None:
    result = inspected_source_from_ffprobe(
        "source-1",
        {
            "streams": [
                {
                    "codec_type": "video",
                    "codec_name": "hevc",
                    "time_base": "1/1000",
                    "duration": None,
                    "side_data_list": [{"rotation": -90}],
                }
            ],
            "format": {"duration": "2.5"},
        },
    )
    assert result.duration_pts == 2500
    assert result.rotation_degrees == -90
    assert result.has_audio is False


def test_parser_rejects_missing_video_stream() -> None:
    with pytest.raises(InvalidMedia, match="no video stream"):
        inspected_source_from_ffprobe(
            "source-1",
            {"streams": [{"codec_type": "audio", "codec_name": "aac"}]},
        )


def test_remote_ffprobe_header_rejects_newline_in_token() -> None:
    with pytest.raises(ValueError, match="newlines"):
        _ffprobe_source(url="http://127.0.0.1/source/a", bearer_token="bad\nvalue")
