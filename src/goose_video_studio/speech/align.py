"""Remote WhisperX forced alignment for selected Persian transcript ranges."""

from __future__ import annotations

import json
from collections.abc import Sequence
from fractions import Fraction
from pathlib import Path

from goose_video_studio import config
from goose_video_studio.contracts import SourceAsset, TranscriptSegment, TranscriptWord
from goose_video_studio.errors import ModelOutputInvalid
from goose_video_studio.remote.colab import (
    RESULT_PREFIX,
    ColabController,
    parse_result,
    unload_state_source,
)
from goose_video_studio.speech.asr import _BUZZ_STATE


class WhisperXAligner:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._bootstrapped = False

    def bootstrap(self) -> None:
        if self._bootstrapped:
            return
        self.controller.install(
            (
                config.WHISPERX_PACKAGE,
                config.TRANSFORMERS_PACKAGE,
                config.HF_HUB_PACKAGE,
            )
        )
        self._bootstrapped = True

    def align(
        self,
        source: SourceAsset,
        audio_path: Path,
        segments: Sequence[TranscriptSegment],
    ) -> list[TranscriptSegment]:
        if not segments:
            return []
        if any(segment.language != "fa" for segment in segments):
            raise ValueError("WhisperX Persian alignment accepts only fa transcript segments")
        self.bootstrap()
        parse_result(
            self.controller.exec(
                unload_state_source(
                    _BUZZ_STATE,
                    (
                        "state",
                        "model",
                        "processor",
                        "waveform",
                        "features",
                        "ids",
                        "segments",
                        "chunk",
                    ),
                )
            ).stdout
        )
        remote_audio = "/content/gvs-speech-input.wav"
        self.controller.upload(audio_path, remote_audio)
        remote_segments = [
            {
                "start": _pts_to_seconds(
                    source,
                    segment.start_pts,
                ),
                "end": _pts_to_seconds(
                    source,
                    segment.end_pts,
                ),
                "text": segment.text,
            }
            for segment in segments
        ]
        envelope = parse_result(
            self.controller.exec(_alignment_source(remote_audio, remote_segments)).stdout
        )
        return _parse_aligned_segments(source, envelope.get("segments"))


def _pts_to_seconds(source: SourceAsset, pts: int) -> float:
    offset = pts - source.start_pts
    return offset * source.time_base.numerator / source.time_base.denominator


def _seconds_to_pts(source: SourceAsset, seconds: float) -> int:
    ticks = Fraction(str(seconds)) * source.time_base.denominator / source.time_base.numerator
    return source.start_pts + round(ticks)


def _parse_aligned_segments(
    source: SourceAsset,
    raw_segments: object,
) -> list[TranscriptSegment]:
    if not isinstance(raw_segments, list):
        raise ModelOutputInvalid("WhisperX response must contain aligned segments")
    aligned: list[TranscriptSegment] = []
    for item in raw_segments:
        if not isinstance(item, dict):
            raise ModelOutputInvalid("WhisperX segment must be a JSON object")
        try:
            start = float(item["start"])
            end = float(item["end"])
            text = str(item["text"]).strip()
        except (KeyError, TypeError, ValueError) as exc:
            raise ModelOutputInvalid("WhisperX segment fields are invalid") from exc
        if start < 0 or end <= start or not text:
            raise ModelOutputInvalid("WhisperX aligned segment is invalid")

        words: list[TranscriptWord] = []
        raw_words = item.get("words", [])
        if not isinstance(raw_words, list):
            raise ModelOutputInvalid("WhisperX words must be a list")
        for raw_word in raw_words:
            if not isinstance(raw_word, dict):
                raise ModelOutputInvalid("WhisperX word must be a JSON object")
            if "start" not in raw_word or "end" not in raw_word:
                continue
            try:
                word_start = float(raw_word["start"])
                word_end = float(raw_word["end"])
                word_text = str(raw_word.get("word", "")).strip()
                score_value = raw_word.get("score")
                score = float(score_value) if score_value is not None else None
            except (TypeError, ValueError) as exc:
                raise ModelOutputInvalid("WhisperX word fields are invalid") from exc
            if not word_text or word_start < 0 or word_end <= word_start:
                continue
            words.append(
                TranscriptWord(
                    text=word_text,
                    start_pts=_seconds_to_pts(source, word_start),
                    end_pts=_seconds_to_pts(source, word_end),
                    time_base=source.time_base,
                    confidence=score,
                )
            )

        aligned.append(
            TranscriptSegment(
                source_id=source.source_id,
                text=text,
                language="fa",
                start_pts=_seconds_to_pts(source, start),
                end_pts=_seconds_to_pts(source, end),
                time_base=source.time_base,
                words=tuple(words),
            )
        )
    return aligned


def _alignment_source(
    remote_audio: str,
    segments: list[dict[str, float | str]],
) -> str:
    template = """\
import gc
import importlib
import json
import sys

# A prior model stage may have imported a different Transformers version before
# WhisperX installs its compatible version into this persistent kernel. Qwen is
# unloaded before alignment, so refresh only these Python module namespaces
# instead of restarting the Colab kernel/VM.
for prefix in ("whisperx", "transformers"):
    for name in tuple(sys.modules):
        if name == prefix or name.startswith(prefix + "."):
            sys.modules.pop(name, None)
importlib.invalidate_caches()

import torch
import whisperx

AUDIO_PATH = __AUDIO_PATH__
SEGMENTS = __SEGMENTS__

audio = whisperx.load_audio(AUDIO_PATH)
model_a, metadata = whisperx.load_align_model(
    language_code="fa",
    device="cuda",
)
result = whisperx.align(
    SEGMENTS,
    model_a,
    metadata,
    audio,
    "cuda",
    return_char_alignments=False,
)
items = []
for segment in result["segments"]:
    words = []
    for word in segment.get("words", []):
        words.append({
            "word": word.get("word", ""),
            "start": word.get("start"),
            "end": word.get("end"),
            "score": word.get("score"),
        })
    items.append({
        "start": segment["start"],
        "end": segment["end"],
        "text": segment["text"],
        "words": words,
    })
payload = {"segments": items}
del model_a, metadata, audio, result
gc.collect()
if torch.cuda.is_available():
    torch.cuda.empty_cache()
print(__RESULT_PREFIX__ + json.dumps(payload, ensure_ascii=False))
"""
    return (
        template.replace("__AUDIO_PATH__", json.dumps(remote_audio))
        .replace("__SEGMENTS__", json.dumps(segments, ensure_ascii=False))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )
