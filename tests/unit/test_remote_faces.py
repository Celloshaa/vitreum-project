from __future__ import annotations

import subprocess

from goose_video_studio.media.faces import (
    FaceCrop,
    YuNetFaceDetector,
    _remote_crop_source,
    _remote_path_detection_source,
)
from goose_video_studio.remote.colab import RESULT_PREFIX


class FakeController:
    def __init__(self, payloads: list[str]) -> None:
        self.payloads = payloads
        self.installs: list[tuple[str, ...]] = []
        self.sources: list[str] = []

    def install(self, packages: tuple[str, ...]) -> None:
        self.installs.append(packages)

    def exec(self, source: str) -> subprocess.CompletedProcess[str]:
        self.sources.append(source)
        payload = self.payloads.pop(0)
        return subprocess.CompletedProcess(
            args=["colab", "exec"],
            returncode=0,
            stdout=f"{RESULT_PREFIX}{payload}\n",
            stderr="",
        )


def test_yunet_detects_and_crops_colab_resident_frames() -> None:
    controller = FakeController(
        [
            '{"detections":[[{"x":1,"y":2,"width":30,"height":40,"score":0.9}]]}',
            '{"paths":[["/content/gvs-jobs/x/faces/10-face-0.jpg"]]}',
        ]
    )
    detector = YuNetFaceDetector(controller)  # type: ignore[arg-type]
    batches = detector.detect_remote_paths(["/content/gvs-jobs/x/frames/10.jpg"])
    assert batches == [[FaceCrop(x=1, y=2, width=30, height=40, score=0.9)]]
    paths = detector.crop_remote_paths(
        ["/content/gvs-jobs/x/frames/10.jpg"],
        batches,
    )
    assert paths == [["/content/gvs-jobs/x/faces/10-face-0.jpg"]]
    assert controller.installs == [("opencv-python-headless",)]
    assert "/content/gvs-jobs/x/frames/10.jpg" in controller.sources[0]
    assert "/content/gvs-jobs/x/frames/10.jpg" in controller.sources[1]


def test_remote_yunet_scripts_compile_without_local_archive_contract() -> None:
    detect_code = _remote_path_detection_source(["/content/frames/1.jpg"])
    crop_code = _remote_crop_source(
        ["/content/frames/1.jpg"],
        [[{"x": 0, "y": 0, "width": 10, "height": 10, "score": 1.0}]],
    )
    compile(detect_code, "<remote-yunet-paths>", "exec")
    compile(crop_code, "<remote-yunet-crops>", "exec")
    assert "zipfile" not in detect_code
    assert "zipfile" not in crop_code
