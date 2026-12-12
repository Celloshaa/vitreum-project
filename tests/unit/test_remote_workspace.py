from __future__ import annotations

import subprocess
from pathlib import Path

import pytest

from goose_video_studio.contracts import SourceManifestEntry
from goose_video_studio.remote.colab import RESULT_PREFIX
from goose_video_studio.remote.workspace import RemoteMediaWorkspace, _workspace_path


class FakeController:
    def __init__(self, responses: list[str]) -> None:
        self.responses = responses
        self.sources: list[str] = []

    def exec(self, source: str) -> subprocess.CompletedProcess[str]:
        self.sources.append(source)
        payload = self.responses.pop(0)
        return subprocess.CompletedProcess(
            args=["colab", "exec"],
            returncode=0,
            stdout=f"{RESULT_PREFIX}{payload}\n",
            stderr="",
        )


SOURCE = SourceManifestEntry(
    source_id="source one",
    absolute_path=Path("/media/source.mp4"),
    byte_size=123,
    mtime_ns=456,
)


def test_workspace_rejects_header_injection() -> None:
    with pytest.raises(ValueError, match="newlines"):
        RemoteMediaWorkspace(
            FakeController([]),  # type: ignore[arg-type]
            source_base_url="http://127.0.0.1:40000",
            bearer_token="bad\r\ntoken",
        )


def test_analysis_proxy_runs_ffmpeg_remotely_against_forwarded_url() -> None:
    controller = FakeController(['{"path":"/content/gvs-jobs/x/analysis.mp4"}'])
    workspace = RemoteMediaWorkspace(
        controller,  # type: ignore[arg-type]
        source_base_url="http://127.0.0.1:40000/",
        bearer_token="secret",
    )
    assert workspace.analysis_proxy(SOURCE) == "/content/gvs-jobs/x/analysis.mp4"
    code = controller.sources[0]
    assert '"ffmpeg"' in code
    assert "Authorization: Bearer secret" in code
    assert "http://127.0.0.1:40000/source/source%20one" in code
    assert "fps_mode" in code and "passthrough" in code


def test_keyframe_pts_remain_compact_host_evidence() -> None:
    controller = FakeController(['{"pts":[0,90000,180000]}'])
    workspace = RemoteMediaWorkspace(
        controller,  # type: ignore[arg-type]
        source_base_url="http://127.0.0.1:40000",
        bearer_token="secret",
    )
    assert workspace.keyframe_pts(SOURCE) == [0, 90000, 180000]
    code = controller.sources[0]
    assert '"ffprobe"' in code
    assert "skip_frame" in code and "nokey" in code


def test_exact_frame_extraction_is_remote_and_deduplicated() -> None:
    controller = FakeController(
        ['{"paths":["/content/gvs-jobs/x/frames/10.jpg",'
         '"/content/gvs-jobs/x/frames/20.jpg"]}']
    )
    workspace = RemoteMediaWorkspace(
        controller,  # type: ignore[arg-type]
        source_base_url="http://127.0.0.1:40000",
        bearer_token="secret",
    )
    paths = workspace.extract_frames(SOURCE, [20, 10, 20])
    assert paths == [
        "/content/gvs-jobs/x/frames/10.jpg",
        "/content/gvs-jobs/x/frames/20.jpg",
    ]
    code = controller.sources[0]
    assert '"ffmpeg"' in code
    assert "frame_pts" in code
    assert "pts_values = [10, 20]" in code


def test_remote_workspace_key_is_stable_without_reading_source_payload() -> None:
    first = _workspace_path("source-1")
    second = _workspace_path("source-1")
    assert first == second
    assert first.startswith("/content/gvs-jobs/")
