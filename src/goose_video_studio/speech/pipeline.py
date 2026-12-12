"""Direct speech indexing and selected-range caption evidence."""

from __future__ import annotations

from pathlib import Path

from goose_video_studio.contracts import (
    RefinedRange,
    SourceAsset,
    TranscriptSegment,
    TranscriptWord,
)
from goose_video_studio.remote.colab import ColabController
from goose_video_studio.retrieval.index import VisualIndex
from goose_video_studio.speech.align import WhisperXAligner
from goose_video_studio.speech.asr import SpeechTranscriber
from goose_video_studio.speech.detect import SpeechDetector, extract_speech_audio


class SpeechPipeline:
    """Route immutable sources through only the speech work they require."""

    def __init__(
        self,
        controller: ColabController,
        cache_dir: Path,
        index: VisualIndex,
    ) -> None:
        self.cache_dir = cache_dir
        self.index = index
        self.detector = SpeechDetector(controller)
        self.transcriber = SpeechTranscriber(controller)
        self.aligner = WhisperXAligner(controller)

    def index_source(self, source: SourceAsset) -> list[TranscriptSegment]:
        if self.index.transcript_indexed(source.source_id):
            return self.index.get_transcript(source.source_id)

        if not source.has_audio:
            self.index.replace_transcript(source.source_id, [])
            return []

        audio_path = extract_speech_audio(
            source.path,
            self.cache_dir / source.content_hash / "speech.wav",
        )
        evidence = self.detector.analyze(audio_path)
        if not evidence.has_speech:
            self.index.replace_transcript(source.source_id, [])
            return []

        segments = self.transcriber.transcribe(source, audio_path, evidence)
        self.index.replace_transcript(source.source_id, segments)
        return segments

    def captions_for_range(self, refined: RefinedRange) -> list[TranscriptSegment]:
        """Return caption evidence clipped to one selected source range.

        Persian source segments are word-aligned with WhisperX only here, after
        selection. Other/mixed-language segments reuse faster-whisper timing.
        """
        source = self.index.get_source(refined.source_id)
        if source is None:
            raise KeyError(f"unknown source: {refined.source_id}")

        selected = [
            segment
            for segment in self.index.get_transcript(refined.source_id)
            if segment.end_pts > refined.start_pts and segment.start_pts < refined.end_pts
        ]
        if not selected:
            return []

        if all(segment.language == "fa" for segment in selected):
            audio_path = extract_speech_audio(
                source.path,
                self.cache_dir / source.content_hash / "speech.wav",
            )
            selected = self.aligner.align(source, audio_path, selected)

        return [
            clipped
            for segment in selected
            if (clipped := _clip_segment(segment, refined)) is not None
        ]


def _clip_segment(
    segment: TranscriptSegment,
    refined: RefinedRange,
) -> TranscriptSegment | None:
    start_pts = max(segment.start_pts, refined.start_pts)
    end_pts = min(segment.end_pts, refined.end_pts)
    if end_pts <= start_pts:
        return None

    words = tuple(
        clipped
        for word in segment.words
        if (clipped := _clip_word(word, start_pts, end_pts)) is not None
    )
    text = " ".join(word.text for word in words).strip() if words else segment.text
    return TranscriptSegment(
        source_id=segment.source_id,
        text=text,
        language=segment.language,
        start_pts=start_pts,
        end_pts=end_pts,
        time_base=segment.time_base,
        words=words,
    )


def _clip_word(
    word: TranscriptWord,
    range_start_pts: int,
    range_end_pts: int,
) -> TranscriptWord | None:
    start_pts = max(word.start_pts, range_start_pts)
    end_pts = min(word.end_pts, range_end_pts)
    if end_pts <= start_pts:
        return None
    return TranscriptWord(
        text=word.text,
        start_pts=start_pts,
        end_pts=end_pts,
        time_base=word.time_base,
        confidence=word.confidence,
    )
