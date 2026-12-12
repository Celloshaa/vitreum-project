"""Silero VAD and language routing through remote faster-whisper."""

from __future__ import annotations

import json
import subprocess
from dataclasses import dataclass
from pathlib import Path

from goose_video_studio.errors import ExternalToolFailed, ModelOutputInvalid
from goose_video_studio.remote.colab import (
    RESULT_PREFIX,
    ColabController,
    parse_result,
    unload_state_source,
)

_FASTER_WHISPER_STATE = "_gvs_faster_whisper_state"
_FASTER_WHISPER_MODEL = "large-v3-turbo"


@dataclass(frozen=True)
class SpeechEvidence:
    has_speech: bool
    languages: tuple[str, ...]
    ranges_seconds: tuple[tuple[float, float], ...]

    @property
    def persian_only(self) -> bool:
        return self.has_speech and self.languages == ("fa",)

    @property
    def mixed_language(self) -> bool:
        return len(self.languages) > 1


def extract_speech_audio(source: Path, destination: Path) -> Path:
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
        "-ac",
        "1",
        "-ar",
        "16000",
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
        raise ExternalToolFailed(exc.stderr.strip() or "speech audio extraction failed") from exc
    return destination


class SpeechDetector:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(("faster-whisper",))
        self._bootstrapped = True

    def analyze(self, audio_path: Path) -> SpeechEvidence:
        self.bootstrap()
        remote_audio = "/content/gvs-speech-input.wav"
        self.controller.upload(audio_path, remote_audio)
        envelope = parse_result(self.controller.exec(_detection_source(remote_audio)).stdout)
        has_speech = envelope.get("has_speech")
        languages = envelope.get("languages")
        ranges = envelope.get("ranges")
        if not isinstance(has_speech, bool):
            raise ModelOutputInvalid("speech detector returned invalid has_speech")
        if not isinstance(languages, list) or not all(
            isinstance(language, str) and language for language in languages
        ):
            raise ModelOutputInvalid("speech detector returned invalid languages")
        if not isinstance(ranges, list):
            raise ModelOutputInvalid("speech detector returned invalid ranges")

        parsed_ranges: list[tuple[float, float]] = []
        for item in ranges:
            if (
                not isinstance(item, list)
                or len(item) != 2
                or not all(isinstance(value, (int, float)) for value in item)
            ):
                raise ModelOutputInvalid("speech ranges must be numeric pairs")
            start, end = float(item[0]), float(item[1])
            if start < 0 or end <= start:
                raise ModelOutputInvalid("speech ranges must be positive and ordered")
            parsed_ranges.append((start, end))

        unique_languages = tuple(dict.fromkeys(languages))
        if has_speech != bool(parsed_ranges):
            raise ModelOutputInvalid("speech presence does not match VAD ranges")
        if has_speech and not unique_languages:
            raise ModelOutputInvalid("speech language evidence is missing")
        if not has_speech and unique_languages:
            raise ModelOutputInvalid("language evidence exists without speech")
        return SpeechEvidence(
            has_speech=has_speech,
            languages=unique_languages,
            ranges_seconds=tuple(parsed_ranges),
        )

    def unload(self) -> None:
        parse_result(self.controller.exec(_unload_source()).stdout)


def _unload_source() -> str:
    return unload_state_source(
        _FASTER_WHISPER_STATE,
        (
            "model",
            "audio",
            "speech",
            "languages",
            "ranges",
            "chunk",
            "features",
            "language",
            "result",
        ),
    )


def _detection_source(remote_audio: str) -> str:
    template = """\
import json
from faster_whisper import WhisperModel
from faster_whisper.audio import decode_audio
from faster_whisper.vad import VadOptions, get_speech_timestamps

STATE_KEY = __STATE_KEY__
AUDIO_PATH = __AUDIO_PATH__
MODEL_ID = __MODEL_ID__

if STATE_KEY not in globals():
    globals()[STATE_KEY] = WhisperModel(
        MODEL_ID,
        device="cuda",
        compute_type="float16",
    )
model = globals()[STATE_KEY]
audio = decode_audio(AUDIO_PATH, sampling_rate=model.feature_extractor.sampling_rate)
speech = get_speech_timestamps(audio, VadOptions())
sampling_rate = model.feature_extractor.sampling_rate
languages = []
ranges = []
for item in speech:
    start_sample = int(item["start"])
    end_sample = int(item["end"])
    if end_sample <= start_sample:
        continue
    ranges.append([start_sample / sampling_rate, end_sample / sampling_rate])
    chunk = audio[start_sample:end_sample]
    features = model.feature_extractor(chunk)
    language, _, _ = model.detect_language(
        features=features,
        language_detection_segments=1,
    )
    if language not in languages:
        languages.append(language)

print(__RESULT_PREFIX__ + json.dumps({
    "has_speech": bool(ranges),
    "languages": languages,
    "ranges": ranges,
}))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_FASTER_WHISPER_STATE))
        .replace("__AUDIO_PATH__", json.dumps(remote_audio))
        .replace("__MODEL_ID__", json.dumps(_FASTER_WHISPER_MODEL))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )
