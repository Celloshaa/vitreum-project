"""Cached FFmpeg analysis proxy creation without altering source cadence."""

from __future__ import annotations

import subprocess
from pathlib import Path

from goose_video_studio.errors import ExternalToolFailed


def create_analysis_proxy(source: Path, destination: Path) -> Path:
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.is_file() and destination.stat().st_size > 0:
        return destination

    command = [
        "ffmpeg",
        "-v",
        "error",
        "-y",
        "-i",
        str(source),
        "-map",
        "0:v:0",
        "-an",
        "-c:v",
        "libx264",
        "-preset",
        "veryfast",
        "-crf",
        "18",
        "-pix_fmt",
        "yuv420p",
        "-fps_mode",
        "passthrough",
        str(destination),
    ]
    try:
        subprocess.run(command, check=True, capture_output=True, text=True)
    except FileNotFoundError as exc:
        raise ExternalToolFailed("ffmpeg is required but was not found") from exc
    except subprocess.CalledProcessError as exc:
        destination.unlink(missing_ok=True)
        raise ExternalToolFailed(exc.stderr.strip() or "ffmpeg proxy creation failed") from exc
    return destination
