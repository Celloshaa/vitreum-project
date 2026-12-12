"""Exact-PTS frame extraction helpers."""

from __future__ import annotations

import subprocess
from pathlib import Path

from goose_video_studio.errors import ExternalToolFailed


def extract_frame_at_pts(source: Path, pts: int, destination: Path) -> Path:
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.is_file() and destination.stat().st_size > 0:
        return destination
    command = [
        "ffmpeg",
        "-v",
        "error",
        "-y",
        "-copyts",
        "-i",
        str(source),
        "-vf",
        f"select=eq(pts\\,{pts})",
        "-vsync",
        "0",
        "-frames:v",
        "1",
        str(destination),
    ]
    try:
        subprocess.run(command, check=True, capture_output=True, text=True)
    except FileNotFoundError as exc:
        raise ExternalToolFailed("ffmpeg is required but was not found") from exc
    except subprocess.CalledProcessError as exc:
        destination.unlink(missing_ok=True)
        raise ExternalToolFailed(exc.stderr.strip() or "exact frame extraction failed") from exc
    if not destination.is_file() or destination.stat().st_size == 0:
        raise ExternalToolFailed(f"ffmpeg did not emit frame at PTS {pts}")
    return destination
