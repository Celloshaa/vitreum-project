from __future__ import annotations

import json
import subprocess
from pathlib import Path

import pytest

from goose_video_studio.errors import ModelOutputInvalid
from goose_video_studio.remote.colab import RESULT_PREFIX
from goose_video_studio.remote.qwen import QwenRunner
from goose_video_studio.remote.qwen import _inference_source as qwen_source
from goose_video_studio.remote.timelens import (
    TimeLensRunner,
    _parse_intervals,
)
from goose_video_studio.remote.timelens import (
    _inference_source as timelens_source,
)


class FakeController:
    def __init__(self, outputs: list[dict[str, object]]) -> None:
        self.outputs = iter(outputs)
        self.installs: list[tuple[str, ...]] = []
        self.uploads: list[tuple[Path, str]] = []
        self.sources: list[str] = []

    def install(self, packages) -> None:
        self.installs.append(tuple(packages))

    def upload(self, local_path, remote_path: str) -> None:
        self.uploads.append((Path(local_path), remote_path))

    def exec(self, source: str) -> subprocess.CompletedProcess[str]:
        self.sources.append(source)
        payload = next(self.outputs)
        stdout = RESULT_PREFIX + json.dumps(payload) + "\n"
        return subprocess.CompletedProcess(["colab"], 0, stdout=stdout, stderr="")


def test_qwen_runner_bootstraps_once_and_requires_json_object(tmp_path: Path) -> None:
    video = tmp_path / "tiny.mp4"
    video.write_bytes(b"video")
    controller = FakeController(
        [
            {
                "text": '{"ok": true}',
                "model_revision": "qwen-revision",
                "peak_vram_bytes": 123,
            },
            {
                "text": '{"ok": false}',
                "model_revision": "qwen-revision",
                "peak_vram_bytes": 124,
            },
        ]
    )
    runner = QwenRunner(controller)

    value, metadata = runner.infer_json(video, 'Return only {"ok": true}.')
    second, _ = runner.infer_json(video, 'Return only {"ok": false}.')

    assert value == {"ok": True}
    assert second == {"ok": False}
    assert metadata == {
        "model_revision": "qwen-revision",
        "peak_vram_bytes": 123,
    }
    assert len(controller.installs) == 1
    assert "bitsandbytes>=0.46.1" in controller.installs[0]
    assert "huggingface-hub>=1.5.0,<2.0" in controller.installs[0]
    assert "transformers==5.16.1" in controller.installs[0]
    assert controller.uploads[0][1] == "/content/gvs-qwen-input.mp4"
    assert "BitsAndBytesConfig(load_in_8bit=True)" in controller.sources[0]
    assert "enable_thinking=False" in controller.sources[0]
    assert "revision = model_info(MODEL_ID).sha" in controller.sources[0]


def test_qwen_runner_can_return_raw_invalid_text_for_structured_repair(tmp_path: Path) -> None:
    video = tmp_path / "tiny.mp4"
    video.write_bytes(b"video")
    controller = FakeController(
        [
            {
                "text": "not-json-yet",
                "model_revision": "qwen-revision",
                "peak_vram_bytes": 125,
            }
        ]
    )

    raw, metadata = QwenRunner(controller).infer_text(video, "Return JSON.")

    assert raw == "not-json-yet"
    assert metadata["model_revision"] == "qwen-revision"


def test_qwen_remote_source_is_syntactically_valid() -> None:
    compile(qwen_source("/content/tiny.mp4", 'Return {"ok": true}.'), "<qwen-remote>", "exec")


@pytest.mark.parametrize(
    ("text", "expected"),
    [
        ("[[0, 1.5], [2, 3]]", [(0.0, 1.5), (2.0, 3.0)]),
        ("<answer>[[1, 2]]</answer>", [(1.0, 2.0)]),
        ("\x60\x60\x60json\n[[3, 4]]\n\x60\x60\x60", [(3.0, 4.0)]),
    ],
)
def test_timelens_interval_parser_accepts_official_json_shape(
    text: str,
    expected: list[tuple[float, float]],
) -> None:
    assert _parse_intervals(text) == expected


@pytest.mark.parametrize(
    "text",
    [
        '{"start": 0, "end": 1}',
        "[[1, 1]]",
        "[[-1, 1]]",
        '[["0", 1]]',
        "[[0, 1, 2]]",
    ],
)
def test_timelens_interval_parser_rejects_invalid_shapes(text: str) -> None:
    with pytest.raises(ModelOutputInvalid):
        _parse_intervals(text)


def test_timelens_runner_uses_remote_model_and_returns_metadata(tmp_path: Path) -> None:
    video = tmp_path / "tiny.mp4"
    video.write_bytes(b"video")
    controller = FakeController(
        [
            {
                "text": "[[0.25, 1.75]]",
                "model_revision": "timelens-revision",
                "peak_vram_bytes": 456,
            }
        ]
    )
    runner = TimeLensRunner(controller)

    intervals, metadata = runner.ground(video, "A red frame appears.")

    assert intervals == [(0.25, 1.75)]
    assert metadata == {
        "model_revision": "timelens-revision",
        "peak_vram_bytes": 456,
    }
    assert len(controller.installs) == 1
    assert "qwen-vl-utils[decord]>=0.0.14" in controller.installs[0]
    assert "huggingface-hub>=1.5.0,<2.0" in controller.installs[0]
    assert "transformers==5.16.1" in controller.installs[0]
    assert controller.uploads[0][1] == "/content/gvs-timelens-input.mp4"
    assert "revision = model_info(MODEL_ID).sha" in controller.sources[0]
    assert "Output format MUST be a JSON array of [start, end] pairs." in controller.sources[0]


def test_timelens_remote_source_is_syntactically_valid() -> None:
    compile(
        timelens_source("/content/tiny.mp4", "A red frame appears."),
        "<timelens-remote>",
        "exec",
    )
