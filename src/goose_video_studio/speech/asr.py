"""Remote speech transcription routing for Persian and multilingual audio."""

from __future__ import annotations

import json
from fractions import Fraction
from pathlib import Path

from goose_video_studio import config
from goose_video_studio.contracts import SourceAsset, TranscriptSegment
from goose_video_studio.errors import ModelOutputInvalid
from goose_video_studio.remote.colab import (
    RESULT_PREFIX,
    ColabController,
    parse_result,
    unload_state_source,
)
from goose_video_studio.speech.detect import (
    _FASTER_WHISPER_MODEL,
    _FASTER_WHISPER_STATE,
    SpeechEvidence,
    _unload_source,
)

_BUZZ_MODEL = "BuzzASR/persian"
_BUZZ_STATE = "_gvs_buzz_persian_state"


class SpeechTranscriber:
    def __init__(self, controller: ColabController) -> None:
        self.controller = controller
        self._faster_bootstrapped = False
        self._buzz_bootstrapped = False

    def transcribe(
        self,
        source: SourceAsset,
        audio_path: Path,
        evidence: SpeechEvidence,
    ) -> list[TranscriptSegment]:
        if not evidence.has_speech:
            return []
        remote_audio = "/content/gvs-speech-input.wav"
        self.controller.upload(audio_path, remote_audio)

        if evidence.persian_only:
            self._bootstrap_buzz()
            parse_result(self.controller.exec(_unload_source()).stdout)
            envelope = parse_result(
                self.controller.exec(_buzz_source(remote_audio, evidence.ranges_seconds)).stdout
            )
            raw_segments = envelope.get("segments")
            language = "fa"
        else:
            self._bootstrap_faster()
            envelope = parse_result(self.controller.exec(_faster_source(remote_audio)).stdout)
            raw_segments = envelope.get("segments")
            language = "mixed" if evidence.mixed_language else evidence.languages[0]

        return _to_contract_segments(source, raw_segments, language)

    def _bootstrap_faster(self) -> None:
        if self._faster_bootstrapped:
            return
        self.controller.install(("faster-whisper",))
        self._faster_bootstrapped = True

    def _bootstrap_buzz(self) -> None:
        if self._buzz_bootstrapped:
            return
        self.controller.install(
            (
                config.HF_HUB_PACKAGE,
                "torchaudio",
                config.TRANSFORMERS_PACKAGE,
            )
        )
        self._buzz_bootstrapped = True

    def unload_buzz(self) -> None:
        source = unload_state_source(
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
        parse_result(self.controller.exec(source).stdout)


def _seconds_to_pts(source: SourceAsset, seconds: float) -> int:
    ticks = Fraction(str(seconds)) * source.time_base.denominator / source.time_base.numerator
    return source.start_pts + round(ticks)


def _to_contract_segments(
    source: SourceAsset,
    raw_segments: object,
    language: str,
) -> list[TranscriptSegment]:
    if not isinstance(raw_segments, list):
        raise ModelOutputInvalid("ASR response must contain a segment list")
    segments: list[TranscriptSegment] = []
    for item in raw_segments:
        if not isinstance(item, dict):
            raise ModelOutputInvalid("ASR segment must be a JSON object")
        try:
            start_seconds = float(item["start"])
            end_seconds = float(item["end"])
            text = str(item["text"]).strip()
        except (KeyError, TypeError, ValueError) as exc:
            raise ModelOutputInvalid("ASR segment fields are invalid") from exc
        if start_seconds < 0 or end_seconds <= start_seconds:
            raise ModelOutputInvalid("ASR segment timing is invalid")
        if not text:
            continue
        start_pts = _seconds_to_pts(source, start_seconds)
        end_pts = _seconds_to_pts(source, end_seconds)
        if end_pts <= start_pts:
            continue
        segments.append(
            TranscriptSegment(
                source_id=source.source_id,
                text=text,
                language=language,
                start_pts=start_pts,
                end_pts=end_pts,
                time_base=source.time_base,
            )
        )
    return segments


def _faster_source(remote_audio: str) -> str:
    template = """\
import json
from faster_whisper import WhisperModel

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
segments, info = model.transcribe(
    AUDIO_PATH,
    beam_size=5,
    vad_filter=True,
    multilingual=True,
    condition_on_previous_text=False,
)
items = [
    {
        "start": float(segment.start),
        "end": float(segment.end),
        "text": segment.text.strip(),
    }
    for segment in segments
]
print(__RESULT_PREFIX__ + json.dumps({
    "language": info.language,
    "language_probability": float(info.language_probability),
    "segments": items,
}, ensure_ascii=False))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_FASTER_WHISPER_STATE))
        .replace("__AUDIO_PATH__", json.dumps(remote_audio))
        .replace("__MODEL_ID__", json.dumps(_FASTER_WHISPER_MODEL))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )


def _buzz_source(
    remote_audio: str,
    ranges_seconds: tuple[tuple[float, float], ...],
) -> str:
    template = """\
import json
import torch
import torchaudio
from huggingface_hub import model_info
from transformers import WhisperForConditionalGeneration, WhisperProcessor

STATE_KEY = __STATE_KEY__
MODEL_ID = __MODEL_ID__
AUDIO_PATH = __AUDIO_PATH__
RANGES = __RANGES__

if STATE_KEY not in globals():
    revision = model_info(MODEL_ID).sha
    processor = WhisperProcessor.from_pretrained(MODEL_ID, revision=revision)
    model = WhisperForConditionalGeneration.from_pretrained(
        MODEL_ID,
        revision=revision,
        torch_dtype=torch.float16,
    ).to("cuda").eval()
    globals()[STATE_KEY] = {
        "model": model,
        "processor": processor,
        "revision": revision,
    }
state = globals()[STATE_KEY]
model = state["model"]
processor = state["processor"]
waveform, sampling_rate = torchaudio.load(AUDIO_PATH)
if waveform.shape[0] > 1:
    waveform = waveform.mean(dim=0, keepdim=True)
if sampling_rate != 16000:
    waveform = torchaudio.functional.resample(waveform, sampling_rate, 16000)
    sampling_rate = 16000

segments = []
for start, end in RANGES:
    start_sample = max(0, int(round(float(start) * sampling_rate)))
    end_sample = min(waveform.shape[1], int(round(float(end) * sampling_rate)))
    if end_sample <= start_sample:
        continue
    chunk = waveform[0, start_sample:end_sample]
    features = processor(
        chunk.numpy(),
        sampling_rate=16000,
        return_tensors="pt",
    ).input_features.to("cuda").half()
    with torch.inference_mode():
        ids = model.generate(
            features,
            num_beams=1,
            no_repeat_ngram_size=3,
            repetition_penalty=1.2,
        )
    text = processor.batch_decode(ids, skip_special_tokens=True)[0].strip()
    segments.append({
        "start": float(start),
        "end": float(end),
        "text": text,
    })

print(__RESULT_PREFIX__ + json.dumps({
    "model_revision": state["revision"],
    "segments": segments,
}, ensure_ascii=False))
"""
    return (
        template.replace("__STATE_KEY__", json.dumps(_BUZZ_STATE))
        .replace("__MODEL_ID__", json.dumps(_BUZZ_MODEL))
        .replace("__AUDIO_PATH__", json.dumps(remote_audio))
        .replace("__RANGES__", json.dumps([list(item) for item in ranges_seconds]))
        .replace("__RESULT_PREFIX__", json.dumps(RESULT_PREFIX))
    )
