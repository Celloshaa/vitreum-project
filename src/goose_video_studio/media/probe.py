"""ffprobe-backed source metadata and exact frame PTS lookup."""

from __future__ import annotations

import hashlib
import json
import subprocess
from fractions import Fraction
from pathlib import Path

from goose_video_studio.contracts import SourceAsset, TimeBase
from goose_video_studio.errors import ExternalToolFailed, InvalidMedia


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def _ffprobe_json(args: list[str]) -> dict[str, object]:
    command = ["ffprobe", "-v", "error", *args, "-of", "json"]
    try:
        completed = subprocess.run(command, check=True, capture_output=True, text=True)
    except FileNotFoundError as exc:
        raise ExternalToolFailed("ffprobe is required but was not found") from exc
    except subprocess.CalledProcessError as exc:
        raise InvalidMedia(exc.stderr.strip() or "ffprobe failed") from exc
    try:
        return json.loads(completed.stdout)
    except json.JSONDecodeError as exc:
        raise ExternalToolFailed("ffprobe returned invalid JSON") from exc


def _parse_time_base(value: str) -> TimeBase:
    try:
        numerator, denominator = value.split("/", 1)
        return TimeBase(numerator=int(numerator), denominator=int(denominator))
    except (AttributeError, ValueError) as exc:
        raise InvalidMedia(f"invalid video time_base: {value!r}") from exc


def probe_source(path: str | Path) -> SourceAsset:
    source_path = Path(path).expanduser().resolve()
    if not source_path.is_file():
        raise InvalidMedia(f"source file does not exist: {source_path}")

    payload = _ffprobe_json(["-show_streams", "-show_format", str(source_path)])
    streams = payload.get("streams")
    if not isinstance(streams, list):
        raise InvalidMedia("ffprobe returned no streams")

    video = next((stream for stream in streams if stream.get("codec_type") == "video"), None)
    if not isinstance(video, dict):
        raise InvalidMedia("source has no video stream")
    audio = next((stream for stream in streams if stream.get("codec_type") == "audio"), None)

    time_base = _parse_time_base(str(video.get("time_base")))
    start_pts = int(video.get("start_pts") or 0)
    duration_pts_value = video.get("duration_ts")
    if duration_pts_value is None:
        format_data = payload.get("format")
        duration_seconds = video.get("duration")
        if duration_seconds is None and isinstance(format_data, dict):
            duration_seconds = format_data.get("duration")
        if duration_seconds is None:
            raise InvalidMedia("video stream has no usable duration")
        ticks_per_second = Fraction(time_base.denominator, time_base.numerator)
        duration_pts = round(Fraction(str(duration_seconds)) * ticks_per_second)
    else:
        duration_pts = int(duration_pts_value)
    if duration_pts <= 0:
        raise InvalidMedia("video duration must be positive")

    rotation = 0
    tags = video.get("tags")
    if isinstance(tags, dict) and tags.get("rotate") is not None:
        rotation = int(tags["rotate"])
    for side_data in video.get("side_data_list") or []:
        if isinstance(side_data, dict) and side_data.get("rotation") is not None:
            rotation = int(side_data["rotation"])
            break

    digest = sha256_file(source_path)
    return SourceAsset(
        source_id=f"sha256:{digest}",
        path=source_path,
        content_hash=digest,
        time_base=time_base,
        start_pts=start_pts,
        duration_pts=duration_pts,
        video_codec=str(video.get("codec_name") or "unknown"),
        audio_codec=str(audio.get("codec_name")) if isinstance(audio, dict) else None,
        has_audio=isinstance(audio, dict),
        rotation_degrees=rotation,
    )


def pts_to_seconds(pts: int, time_base: TimeBase) -> float:
    return pts * time_base.numerator / time_base.denominator


def keyframe_pts(path: str | Path) -> list[int]:
    payload = _ffprobe_json(
        [
            "-select_streams",
            "v:0",
            "-skip_frame",
            "nokey",
            "-show_frames",
            "-show_entries",
            "frame=best_effort_timestamp",
            str(Path(path)),
        ]
    )
    frames = payload.get("frames")
    if not isinstance(frames, list):
        return []
    values: list[int] = []
    for frame in frames:
        if isinstance(frame, dict) and frame.get("best_effort_timestamp") is not None:
            values.append(int(frame["best_effort_timestamp"]))
    return values


def nearest_frame_pts(path: str | Path, target_seconds: float) -> int:
    command = [
        "ffmpeg",
        "-hide_banner",
        "-loglevel",
        "info",
        "-ss",
        f"{max(0.0, target_seconds):.9f}",
        "-copyts",
        "-i",
        str(Path(path)),
        "-map",
        "0:v:0",
        "-vf",
        "showinfo",
        "-frames:v",
        "1",
        "-f",
        "null",
        "-",
    ]
    try:
        completed = subprocess.run(command, check=True, capture_output=True, text=True)
    except FileNotFoundError as exc:
        raise ExternalToolFailed("ffmpeg is required but was not found") from exc
    except subprocess.CalledProcessError as exc:
        raise InvalidMedia(exc.stderr.strip() or "ffmpeg frame seek failed") from exc

    import re

    match = re.search(r"showinfo[^\n]*?\bn:\s*0\b[^\n]*?\bpts:\s*(-?\d+)", completed.stderr)
    if match is None:
        raise InvalidMedia(f"no video frame found at or after {target_seconds:.6f}s")
    return int(match.group(1))
