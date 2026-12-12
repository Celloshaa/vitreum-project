"""Colab-resident deterministic media workspace fed by source Range URLs."""

from __future__ import annotations

import hashlib
import json
from urllib.parse import quote

from goose_video_studio.contracts import SourceManifestEntry
from goose_video_studio.errors import ExternalToolFailed, ModelOutputInvalid
from goose_video_studio.remote.colab import ColabController, parse_result


class RemoteMediaWorkspace:
    """Create analysis media inside the one persistent Colab session."""

    def __init__(
        self,
        controller: ColabController,
        *,
        source_base_url: str,
        bearer_token: str,
    ) -> None:
        if "\r" in bearer_token or "\n" in bearer_token:
            raise ValueError("bearer_token must not contain newlines")
        self.controller = controller
        self.source_base_url = source_base_url.rstrip("/")
        self.bearer_token = bearer_token

    def source_url(self, source_id: str) -> str:
        return f"{self.source_base_url}/source/{quote(source_id, safe='')}"

    def analysis_proxy(self, source: SourceManifestEntry) -> str:
        envelope = parse_result(
            self.controller.exec(
                _analysis_proxy_source(
                    url=self.source_url(source.source_id),
                    bearer_token=self.bearer_token,
                    workspace=_workspace_path(source.source_id),
                )
            ).stdout
        )
        remote_path = envelope.get("path")
        if not isinstance(remote_path, str) or not remote_path:
            raise ModelOutputInvalid("remote proxy response has no path")
        return remote_path

    def keyframe_pts(self, source: SourceManifestEntry) -> list[int]:
        envelope = parse_result(
            self.controller.exec(
                _keyframe_source(
                    url=self.source_url(source.source_id),
                    bearer_token=self.bearer_token,
                )
            ).stdout
        )
        raw = envelope.get("pts")
        if not isinstance(raw, list) or not all(isinstance(value, int) for value in raw):
            raise ModelOutputInvalid("remote keyframe response has invalid PTS values")
        return raw

    def extract_frames(self, source: SourceManifestEntry, pts_values: list[int]) -> list[str]:
        if not pts_values:
            return []
        ordered = sorted(set(pts_values))
        envelope = parse_result(
            self.controller.exec(
                _frame_extraction_source(
                    url=self.source_url(source.source_id),
                    bearer_token=self.bearer_token,
                    workspace=_workspace_path(source.source_id),
                    pts_values=ordered,
                )
            ).stdout
        )
        raw = envelope.get("paths")
        if not isinstance(raw, list) or not all(isinstance(value, str) for value in raw):
            raise ModelOutputInvalid("remote frame extraction returned invalid paths")
        if len(raw) != len(ordered):
            raise ModelOutputInvalid("remote frame extraction count does not match requested PTS")
        return raw


def _workspace_path(source_id: str) -> str:
    key = hashlib.sha256(source_id.encode("utf-8")).hexdigest()
    return f"/content/gvs-jobs/{key}"


def _http_headers(bearer_token: str) -> str:
    return f"Authorization: Bearer {bearer_token}\r\n"


def _analysis_proxy_source(*, url: str, bearer_token: str, workspace: str) -> str:
    return f"""\
import json
import subprocess
from pathlib import Path

workspace = Path({json.dumps(workspace)})
workspace.mkdir(parents=True, exist_ok=True)
output = workspace / "analysis.mp4"
if not output.is_file() or output.stat().st_size == 0:
    command = [
        "ffmpeg", "-v", "error", "-y",
        "-headers", {json.dumps(_http_headers(bearer_token))},
        "-i", {json.dumps(url)},
        "-map", "0:v:0", "-an",
        "-c:v", "libx264", "-preset", "veryfast", "-crf", "18",
        "-pix_fmt", "yuv420p", "-fps_mode", "passthrough",
        str(output),
    ]
    completed = subprocess.run(command, check=False, capture_output=True, text=True)
    if completed.returncode != 0:
        output.unlink(missing_ok=True)
        raise RuntimeError(completed.stderr.strip() or "analysis proxy creation failed")
if not output.is_file() or output.stat().st_size == 0:
    raise RuntimeError("analysis proxy is empty")
print("GVS_RESULT=" + json.dumps({{"path": str(output)}}))
"""


def _keyframe_source(*, url: str, bearer_token: str) -> str:
    return f"""\
import json
import subprocess

command = [
    "ffprobe", "-v", "error",
    "-headers", {json.dumps(_http_headers(bearer_token))},
    "-select_streams", "v:0", "-skip_frame", "nokey",
    "-show_frames", "-show_entries", "frame=best_effort_timestamp",
    "-of", "json", {json.dumps(url)},
]
completed = subprocess.run(command, check=False, capture_output=True, text=True)
if completed.returncode != 0:
    raise RuntimeError(completed.stderr.strip() or "keyframe probe failed")
payload = json.loads(completed.stdout)
pts = [
    int(frame["best_effort_timestamp"])
    for frame in payload.get("frames", [])
    if frame.get("best_effort_timestamp") is not None
]
print("GVS_RESULT=" + json.dumps({{"pts": pts}}))
"""


def _frame_extraction_source(
    *,
    url: str,
    bearer_token: str,
    workspace: str,
    pts_values: list[int],
) -> str:
    if not pts_values:
        raise ValueError("pts_values must not be empty")
    return f"""\
import json
import subprocess
from pathlib import Path

workspace = Path({json.dumps(workspace)})
frame_dir = workspace / "frames"
frame_dir.mkdir(parents=True, exist_ok=True)
pts_values = {json.dumps(pts_values)}
missing = [pts for pts in pts_values if not (frame_dir / f"{{pts}}.jpg").is_file()]
if missing:
    expression = "+".join(f"eq(pts\\\\,{{pts}})" for pts in missing)
    command = [
        "ffmpeg", "-v", "error", "-y", "-copyts",
        "-headers", {json.dumps(_http_headers(bearer_token))},
        "-i", {json.dumps(url)},
        "-vf", f"select={{expression}}",
        "-vsync", "0", "-frame_pts", "1",
        str(frame_dir / "%d.jpg"),
    ]
    completed = subprocess.run(command, check=False, capture_output=True, text=True)
    if completed.returncode != 0:
        raise RuntimeError(completed.stderr.strip() or "exact frame extraction failed")
paths = [str(frame_dir / f"{{pts}}.jpg") for pts in pts_values]
if any(not Path(path).is_file() or Path(path).stat().st_size == 0 for path in paths):
    raise RuntimeError("ffmpeg did not emit every requested PTS frame")
print("GVS_RESULT=" + json.dumps({{"paths": paths}}))
"""
