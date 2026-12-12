"""Remote ffprobe inspection through the qualified source transport."""

from __future__ import annotations

import json
from fractions import Fraction
from urllib.parse import quote

from goose_video_studio.contracts import InspectedSource, SourceManifestEntry, TimeBase
from goose_video_studio.errors import InvalidMedia
from goose_video_studio.remote.colab import ColabController, parse_result


class RemoteMediaInspector:
    """Read source metadata in Colab without local media decoding or hashing."""

    def __init__(self, controller: ColabController) -> None:
        self.controller = controller

    def inspect(
        self,
        source: SourceManifestEntry,
        *,
        source_base_url: str,
        bearer_token: str,
    ) -> InspectedSource:
        url = f"{source_base_url.rstrip('/')}/source/{quote(source.source_id, safe='')}"
        result = parse_result(
            self.controller.exec(_ffprobe_source(url=url, bearer_token=bearer_token)).stdout
        )
        payload = result.get("ffprobe")
        if not isinstance(payload, dict):
            raise InvalidMedia("remote ffprobe returned no structured payload")
        return inspected_source_from_ffprobe(source.source_id, payload)


def inspected_source_from_ffprobe(
    source_id: str,
    payload: dict[str, object],
) -> InspectedSource:
    streams = payload.get("streams")
    if not isinstance(streams, list):
        raise InvalidMedia("ffprobe returned no streams")

    video = next(
        (stream for stream in streams if isinstance(stream, dict) and stream.get("codec_type") == "video"),
        None,
    )
    if not isinstance(video, dict):
        raise InvalidMedia("source has no video stream")
    audio = next(
        (stream for stream in streams if isinstance(stream, dict) and stream.get("codec_type") == "audio"),
        None,
    )

    time_base = _parse_time_base(video.get("time_base"))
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
    side_data_list = video.get("side_data_list")
    if isinstance(side_data_list, list):
        for side_data in side_data_list:
            if isinstance(side_data, dict) and side_data.get("rotation") is not None:
                rotation = int(side_data["rotation"])
                break

    return InspectedSource(
        source_id=source_id,
        time_base=time_base,
        start_pts=start_pts,
        duration_pts=duration_pts,
        video_codec=str(video.get("codec_name") or "unknown"),
        audio_codec=str(audio.get("codec_name")) if isinstance(audio, dict) else None,
        has_audio=isinstance(audio, dict),
        rotation_degrees=rotation,
    )


def _parse_time_base(value: object) -> TimeBase:
    try:
        numerator, denominator = str(value).split("/", 1)
        return TimeBase(numerator=int(numerator), denominator=int(denominator))
    except (AttributeError, ValueError) as exc:
        raise InvalidMedia(f"invalid video time_base: {value!r}") from exc


def _ffprobe_source(*, url: str, bearer_token: str) -> str:
    if "\r" in bearer_token or "\n" in bearer_token:
        raise ValueError("bearer_token must not contain newlines")
    authorization_header = json.dumps(f"Authorization: Bearer {bearer_token}\r\n")
    return f"""\
import json
import subprocess

command = [
    "ffprobe",
    "-v", "error",
    "-headers", {authorization_header},
    "-show_streams",
    "-show_format",
    "-of", "json",
    {json.dumps(url)},
]
completed = subprocess.run(command, check=False, capture_output=True, text=True)
if completed.returncode != 0:
    raise RuntimeError(completed.stderr.strip() or "ffprobe failed")
payload = json.loads(completed.stdout)
print("GVS_RESULT=" + json.dumps({{"ffprobe": payload}}))
"""
