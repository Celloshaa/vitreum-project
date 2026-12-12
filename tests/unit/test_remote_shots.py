from __future__ import annotations

import subprocess

import pytest

from goose_video_studio.contracts import InspectedSource, TimeBase
from goose_video_studio.media.shots import TransNetV2ShotDetector, _remote_detection_source
from goose_video_studio.remote.colab import RESULT_PREFIX


class FakeController:
    def __init__(self, payload: str) -> None:
        self.payload = payload
        self.installs: list[tuple[str, ...]] = []
        self.sources: list[str] = []

    def install(self, packages: tuple[str, ...]) -> None:
        self.installs.append(packages)

    def exec(self, source: str) -> subprocess.CompletedProcess[str]:
        self.sources.append(source)
        return subprocess.CompletedProcess(
            args=["colab", "exec"],
            returncode=0,
            stdout=f"{RESULT_PREFIX}{self.payload}\n",
            stderr="",
        )


SOURCE = InspectedSource(
    source_id="source-1",
    time_base=TimeBase(numerator=1, denominator=90_000),
    start_pts=100,
    duration_pts=1900,
    video_codec="h264",
    audio_codec="aac",
    has_audio=True,
)


def test_remote_detector_maps_scene_indices_to_original_pts_without_local_ffmpeg(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    controller = FakeController(
        '{"scenes":[[0,9],[10,19]],"pts_by_frame":[[0,100],[10,1000]]}'
    )

    def local_subprocess_forbidden(*_: object, **__: object) -> object:
        raise AssertionError("detect_remote must not execute local FFmpeg")

    monkeypatch.setattr(subprocess, "run", local_subprocess_forbidden)
    detector = TransNetV2ShotDetector(controller)  # type: ignore[arg-type]
    shots = detector.detect_remote(
        "/content/gvs-jobs/source/analysis.mp4",
        "http://127.0.0.1:43210/source/source-1",
        "secret",
        SOURCE,
    )
    assert [(shot.start_pts, shot.end_pts) for shot in shots] == [
        (100, 1000),
        (1000, 2000),
    ]
    assert controller.installs == [("transnetv2-pytorch==1.0.5",)]
    assert "http://127.0.0.1:43210/source/source-1" in controller.sources[0]
    assert "Authorization: Bearer secret" in controller.sources[0]


def test_remote_detector_falls_back_to_full_source_when_model_returns_no_scene() -> None:
    controller = FakeController('{"scenes":[],"pts_by_frame":[]}')
    detector = TransNetV2ShotDetector(controller)  # type: ignore[arg-type]
    shots = detector.detect_remote(
        "/content/gvs-jobs/source/analysis.mp4",
        "http://127.0.0.1:43210/source/source-1",
        "secret",
        SOURCE,
    )
    assert len(shots) == 1
    assert shots[0].start_pts == 100
    assert shots[0].end_pts == 2000


def test_remote_detection_source_keeps_original_header_and_pts_mapping() -> None:
    code = _remote_detection_source(
        "/content/analysis.mp4",
        "http://127.0.0.1:43210/source/source-1",
        "secret",
    )
    assert "predict_video(ANALYSIS_VIDEO" in code
    assert '"ffmpeg"' in code
    assert "Authorization: Bearer secret" in code
    assert "showinfo" in code
    compile(code, "<remote-transnet>", "exec")
