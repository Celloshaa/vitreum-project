"""Remote all-in-one-infer music structure analysis."""

from __future__ import annotations

import json
import subprocess
from fractions import Fraction
from pathlib import Path

from goose_video_studio.contracts import MusicMap, MusicSection, SourceAsset
from goose_video_studio.errors import ExternalToolFailed, ModelOutputInvalid
from goose_video_studio.media.probe import probe_source
from goose_video_studio.remote.colab import RESULT_PREFIX, ColabController, parse_result


def extract_music_audio(source: Path, destination: Path) -> Path:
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
        "-vn",
        "-c:a",
        "pcm_s16le",
        str(destination),
    ]
    try:
        subprocess.run(command, check=True, capture_output=True, text=True)
    except FileNotFoundError as exc:
        raise ExternalToolFailed("ffmpeg is required but was not found") from exc
    except subprocess.CalledProcessError as exc:
        destination.unlink(missing_ok=True)
        raise ExternalToolFailed(exc.stderr.strip() or "music audio extraction failed") from exc
    return destination


class MusicAnalyzer:
    def __init__(self, controller: ColabController, cache_dir: Path) -> None:
        self.controller = controller
        self.cache_dir = cache_dir
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(("all-in-one-infer",))
        self._bootstrapped = True

    def analyze(self, path: str | Path) -> MusicMap:
        source = probe_source(path)
        if not source.has_audio:
            return MusicMap(source_id=source.source_id, time_base=source.time_base)

        audio_path = extract_music_audio(
            source.path,
            self.cache_dir / source.content_hash / "music.wav",
        )
        self.bootstrap()
        remote_audio = "/content/gvs-music-input.wav"
        self.controller.upload(audio_path, remote_audio)
        envelope = parse_result(self.controller.exec(_analysis_source(remote_audio)).stdout)
        return _to_music_map(source, envelope)


def _seconds_to_pts(source: SourceAsset, seconds: float) -> int:
    ticks = Fraction(str(seconds)) * source.time_base.denominator / source.time_base.numerator
    return source.start_pts + round(ticks)


def _to_music_map(source: SourceAsset, payload: dict[str, object]) -> MusicMap:
    bpm_raw = payload.get("bpm")
    beats_raw = payload.get("beats")
    downbeats_raw = payload.get("downbeats")
    sections_raw = payload.get("segments")
    if not isinstance(bpm_raw, (int, float)) or float(bpm_raw) <= 0:
        raise ModelOutputInvalid("all-in-one-infer returned invalid BPM")
    if not isinstance(beats_raw, list) or not isinstance(downbeats_raw, list):
        raise ModelOutputInvalid("all-in-one-infer returned invalid beat arrays")
    if not isinstance(sections_raw, list):
        raise ModelOutputInvalid("all-in-one-infer returned invalid segments")

    try:
        beat_pts = tuple(_seconds_to_pts(source, float(value)) for value in beats_raw)
        downbeat_pts = tuple(_seconds_to_pts(source, float(value)) for value in downbeats_raw)
    except (TypeError, ValueError) as exc:
        raise ModelOutputInvalid("all-in-one-infer beat values are invalid") from exc

    sections: list[MusicSection] = []
    for item in sections_raw:
        if not isinstance(item, dict):
            raise ModelOutputInvalid("music segment must be a JSON object")
        try:
            start = float(item["start"])
            end = float(item["end"])
            label = str(item["label"])
        except (KeyError, TypeError, ValueError) as exc:
            raise ModelOutputInvalid("music segment fields are invalid") from exc
        start_pts = _seconds_to_pts(source, start)
        end_pts = _seconds_to_pts(source, end)
        if start < 0 or end <= start or end_pts <= start_pts or not label:
            raise ModelOutputInvalid("music segment timing/label is invalid")
        sections.append(
            MusicSection(
                label=label,
                start_pts=start_pts,
                end_pts=end_pts,
                time_base=source.time_base,
            )
        )

    return MusicMap(
        source_id=source.source_id,
        time_base=source.time_base,
        bpm=float(bpm_raw),
        beat_pts=beat_pts,
        downbeat_pts=downbeat_pts,
        sections=tuple(sections),
    )


def _analysis_source(remote_audio: str) -> str:
    template = """\
import json
from allin1_infer import analyze

AUDIO_PATH = __AUDIO_PATH__
result = analyze(AUDIO_PATH, model="harmonix-all", device="cuda")

segments = [
    {
        "start": float(segment.start),
        "end": float(segment.end),
        "label": str(segment.label),
    }
    for segment in result.segments
]
payload = {
    "bpm": float(result.bpm),
    "beats": [float(value) for value in result.beats],
    "downbeats": [float(value) for value in result.downbeats],
    "segments": segments,
}
del result
print(__RESULT_PREFIX__ + json.dumps(payload))
"""
    return template.replace("__AUDIO_PATH__", json.dumps(remote_audio)).replace(
        "__RESULT_PREFIX__", json.dumps(RESULT_PREFIX)
    )
