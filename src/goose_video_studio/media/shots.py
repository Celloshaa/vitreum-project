"""Remote TransNetV2 shot detection with exact local PTS mapping."""

from __future__ import annotations

import json
import re
import subprocess
from pathlib import Path

from goose_video_studio.contracts import InspectedSource, Shot, SourceAsset
from goose_video_studio.errors import ExternalToolFailed, ModelOutputInvalid
from goose_video_studio.remote.colab import (
    RESULT_PREFIX,
    ColabController,
    parse_result,
    unload_state_source,
)

_TRANSNET_STATE = "_gvs_transnet_state"


class TransNetV2ShotDetector:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(("transnetv2-pytorch==1.0.5",))
        self._bootstrapped = True

    @staticmethod
    def _selected_frame_pts(path: Path, frame_indices: list[int]) -> dict[int, int]:
        unique = sorted(set(frame_indices))
        if not unique:
            return {}
        expression = "+".join(f"eq(n\\,{index})" for index in unique)
        command = [
            "ffmpeg",
            "-hide_banner",
            "-copyts",
            "-i",
            str(path),
            "-vf",
            f"select={expression},showinfo",
            "-vsync",
            "0",
            "-f",
            "null",
            "-",
        ]
        try:
            completed = subprocess.run(command, check=True, capture_output=True, text=True)
        except FileNotFoundError as exc:
            raise ExternalToolFailed("ffmpeg is required but was not found") from exc
        except subprocess.CalledProcessError as exc:
            raise ExternalToolFailed(
                exc.stderr.strip() or "failed to map scene frames to PTS"
            ) from exc
        pts_values = [
            int(value) for value in re.findall(r"showinfo[^\n]*?pts:\s*(-?\d+)", completed.stderr)
        ]
        if len(pts_values) != len(unique):
            raise ExternalToolFailed(
                f"expected {len(unique)} boundary PTS values, got {len(pts_values)}"
            )
        return dict(zip(unique, pts_values, strict=True))

    def detect(self, analysis_video: Path, original: Path, source: SourceAsset) -> list[Shot]:
        self.bootstrap()
        remote_video = "/content/gvs-transnet-input.mp4"
        self.controller.upload(analysis_video, remote_video)
        envelope = parse_result(self.controller.exec(_detection_source(remote_video)).stdout)
        raw = envelope.get("scenes")
        if not isinstance(raw, list):
            raise ModelOutputInvalid("TransNetV2 remote response has no scene list")

        scene_pairs = _scene_pairs(raw)

        source_end = source.start_pts + source.duration_pts
        frame_indices: list[int] = []
        for start_frame, end_frame in scene_pairs:
            frame_indices.extend((start_frame, end_frame + 1))
        mapped = self._selected_frame_pts(original, frame_indices[:-1] if frame_indices else [])

        shots: list[Shot] = []
        for index, (start_frame, end_frame) in enumerate(scene_pairs):
            start_pts = mapped.get(start_frame, source.start_pts)
            end_pts = mapped.get(end_frame + 1, source_end)
            if end_pts <= start_pts:
                continue
            shots.append(
                Shot(
                    shot_id=f"{source.source_id}:shot:{index}",
                    source_id=source.source_id,
                    start_pts=start_pts,
                    end_pts=end_pts,
                    time_base=source.time_base,
                )
            )
        if not shots:
            shots.append(
                Shot(
                    shot_id=f"{source.source_id}:shot:0",
                    source_id=source.source_id,
                    start_pts=source.start_pts,
                    end_pts=source_end,
                    time_base=source.time_base,
                )
            )
        return shots

    def detect_remote(
        self,
        analysis_video: str,
        original_url: str,
        bearer_token: str,
        source: InspectedSource,
    ) -> list[Shot]:
        """Detect shots entirely inside Colab and return original authoritative PTS."""
        if "\r" in bearer_token or "\n" in bearer_token:
            raise ValueError("bearer_token must not contain newlines")
        self.bootstrap()
        envelope = parse_result(
            self.controller.exec(
                _remote_detection_source(analysis_video, original_url, bearer_token)
            ).stdout
        )
        raw_scenes = envelope.get("scenes")
        raw_mapped = envelope.get("pts_by_frame")
        scene_pairs = _scene_pairs(raw_scenes)
        if not isinstance(raw_mapped, list):
            raise ModelOutputInvalid("TransNetV2 remote response has no PTS mapping")
        mapped: dict[int, int] = {}
        for item in raw_mapped:
            if (
                not isinstance(item, list)
                or len(item) != 2
                or not all(isinstance(value, int) for value in item)
            ):
                raise ModelOutputInvalid("TransNetV2 PTS mapping entries are invalid")
            mapped[item[0]] = item[1]

        source_end = source.start_pts + source.duration_pts
        shots: list[Shot] = []
        for index, (start_frame, end_frame) in enumerate(scene_pairs):
            start_pts = mapped.get(start_frame, source.start_pts)
            end_pts = (
                mapped.get(end_frame + 1, source_end)
                if index + 1 < len(scene_pairs)
                else source_end
            )
            if end_pts <= start_pts:
                continue
            shots.append(
                Shot(
                    shot_id=f"{source.source_id}:shot:{index}",
                    source_id=source.source_id,
                    start_pts=start_pts,
                    end_pts=end_pts,
                    time_base=source.time_base,
                )
            )
        if not shots:
            shots.append(
                Shot(
                    shot_id=f"{source.source_id}:shot:0",
                    source_id=source.source_id,
                    start_pts=source.start_pts,
                    end_pts=source_end,
                    time_base=source.time_base,
                )
            )
        return shots

    def unload(self) -> None:
        source = unload_state_source(
            _TRANSNET_STATE,
            ("model", "predictions", "scenes", "result"),
        )
        parse_result(self.controller.exec(source).stdout)


def _detection_source(remote_video: str) -> str:
    template = """\
import json
from transnetv2_pytorch import TransNetV2

STATE_KEY = __STATE_KEY__
VIDEO = __VIDEO__
if STATE_KEY not in globals():
    model = TransNetV2(device="cuda")
    model.eval()
    globals()[STATE_KEY] = model
model = globals()[STATE_KEY]
_, predictions, _ = model.predict_video(VIDEO, quiet=True)
scenes = model.predictions_to_scenes(predictions.detach().cpu().numpy(), threshold=0.5)
result = {"scenes": [[int(start), int(end)] for start, end in scenes]}
print(__RESULT_PREFIX__ + json.dumps(result))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_TRANSNET_STATE))
        .replace("__VIDEO__", json.dumps(remote_video))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )


def _scene_pairs(raw: object) -> list[tuple[int, int]]:
    if not isinstance(raw, list):
        raise ModelOutputInvalid("TransNetV2 remote response has no scene list")
    scene_pairs: list[tuple[int, int]] = []
    for item in raw:
        if (
            not isinstance(item, list)
            or len(item) != 2
            or not all(isinstance(value, int) for value in item)
        ):
            raise ModelOutputInvalid("TransNetV2 scenes must be integer frame-index pairs")
        start, end = item
        if start < 0 or end < start:
            raise ModelOutputInvalid("TransNetV2 scene frame indices are invalid")
        scene_pairs.append((start, end))
    return scene_pairs


def _remote_detection_source(analysis_video: str, original_url: str, bearer_token: str) -> str:
    template = r"""
import json
import re
import subprocess
from transnetv2_pytorch import TransNetV2

STATE_KEY = __STATE_KEY__
ANALYSIS_VIDEO = __ANALYSIS_VIDEO__
ORIGINAL_URL = __ORIGINAL_URL__
HEADERS = __HEADERS__
if STATE_KEY not in globals():
    model = TransNetV2(device="cuda")
    model.eval()
    globals()[STATE_KEY] = model
model = globals()[STATE_KEY]
_, predictions, _ = model.predict_video(ANALYSIS_VIDEO, quiet=True)
scenes_array = model.predictions_to_scenes(predictions.detach().cpu().numpy(), threshold=0.5)
scenes = [[int(start), int(end)] for start, end in scenes_array]

indices = []
for index, (start, end) in enumerate(scenes):
    indices.append(start)
    if index + 1 < len(scenes):
        indices.append(end + 1)
unique = sorted(set(indices))
pts_by_frame = []
if unique:
    expression = "+".join(f"eq(n\\,{frame})" for frame in unique)
    command = [
        "ffmpeg", "-hide_banner", "-copyts",
        "-headers", HEADERS, "-i", ORIGINAL_URL,
        "-vf", f"select={expression},showinfo", "-vsync", "0",
        "-f", "null", "-",
    ]
    completed = subprocess.run(command, check=False, capture_output=True, text=True)
    if completed.returncode != 0:
        raise RuntimeError(completed.stderr.strip() or "failed to map scene frames to PTS")
    pts_values = [
        int(value)
        for value in re.findall(r"showinfo[^\n]*?pts:\s*(-?\d+)", completed.stderr)
    ]
    if len(pts_values) != len(unique):
        raise RuntimeError(
            f"expected {len(unique)} boundary PTS values, got {len(pts_values)}"
        )
    pts_by_frame = [[frame, pts] for frame, pts in zip(unique, pts_values)]

print(__RESULT_PREFIX__ + json.dumps({"scenes": scenes, "pts_by_frame": pts_by_frame}))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_TRANSNET_STATE))
        .replace("__ANALYSIS_VIDEO__", json.dumps(analysis_video))
        .replace("__ORIGINAL_URL__", json.dumps(original_url))
        .replace("__HEADERS__", json.dumps(f"Authorization: Bearer {bearer_token}\r\n"))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )
