from __future__ import annotations

import json
from pathlib import Path
from types import SimpleNamespace

from goose_video_studio.contracts import (
    SourceAsset,
    TimeBase,
    TranscriptSegment,
    TranscriptWord,
)
from goose_video_studio.music.analyze import _analysis_source, _to_music_map
from goose_video_studio.remote.colab import RESULT_PREFIX
from goose_video_studio.retrieval.index import VisualIndex
from goose_video_studio.speech.align import _alignment_source
from goose_video_studio.speech.asr import (
    SpeechTranscriber,
    _buzz_source,
    _faster_source,
    _to_contract_segments,
)
from goose_video_studio.speech.detect import (
    SpeechEvidence,
    _detection_source,
    _unload_source,
)
from goose_video_studio.speech.pipeline import SpeechPipeline

TB = TimeBase(numerator=1, denominator=90_000)
SOURCE = SourceAsset(
    source_id="source-1",
    path=Path("/media/source.mp4"),
    content_hash="abc",
    time_base=TB,
    start_pts=900,
    duration_pts=900_000,
    video_codec="h264",
    audio_codec="aac",
    has_audio=True,
)


def test_audio_remote_scripts_are_syntactically_valid() -> None:
    sources = [
        _detection_source("/content/audio.wav"),
        _unload_source(),
        _faster_source("/content/audio.wav"),
        _buzz_source("/content/audio.wav", ((0.0, 1.0),)),
        _alignment_source(
            "/content/audio.wav",
            [{"start": 0.0, "end": 1.0, "text": "سلام"}],
        ),
        _analysis_source("/content/music.wav"),
    ]
    for index, source in enumerate(sources):
        compile(source, f"<audio-remote-{index}>", "exec")
    assert 'for prefix in ("whisperx", "transformers")' in sources[4]
    assert "importlib.invalidate_caches()" in sources[4]
    assert "from allin1_infer import analyze" in sources[5]
    assert 'analyze(AUDIO_PATH, model="harmonix-all", device="cuda")' in sources[5]


def test_speech_evidence_routes_persian_and_mixed_without_threshold_policy() -> None:
    persian = SpeechEvidence(
        has_speech=True,
        languages=("fa",),
        ranges_seconds=((0.0, 1.0),),
    )
    mixed = SpeechEvidence(
        has_speech=True,
        languages=("fa", "en"),
        ranges_seconds=((0.0, 1.0), (2.0, 3.0)),
    )

    assert persian.persian_only
    assert not persian.mixed_language
    assert mixed.mixed_language
    assert not mixed.persian_only


def test_asr_seconds_map_back_to_authoritative_source_pts() -> None:
    segments = _to_contract_segments(
        SOURCE,
        [{"start": 0.5, "end": 1.5, "text": "سلام"}],
        "fa",
    )

    assert len(segments) == 1
    assert segments[0].start_pts == SOURCE.start_pts + 45_000
    assert segments[0].end_pts == SOURCE.start_pts + 135_000
    assert segments[0].time_base == TB


def test_music_seconds_map_back_to_authoritative_source_pts() -> None:
    music = _to_music_map(
        SOURCE,
        {
            "bpm": 120.0,
            "beats": [0.5, 1.0],
            "downbeats": [1.0],
            "segments": [
                {"start": 0.0, "end": 2.0, "label": "intro"},
                {"start": 2.0, "end": 4.0, "label": "chorus"},
            ],
        },
    )

    assert music.bpm == 120.0
    assert music.beat_pts == (
        SOURCE.start_pts + 45_000,
        SOURCE.start_pts + 90_000,
    )
    assert music.downbeat_pts == (SOURCE.start_pts + 90_000,)
    assert music.sections[1].label == "chorus"
    assert music.sections[1].start_pts == SOURCE.start_pts + 180_000


def test_transcriber_uses_buzz_for_persian_and_faster_whisper_for_mixed(
    tmp_path: Path,
) -> None:
    class FakeController:
        def __init__(self) -> None:
            self.installs: list[tuple[str, ...]] = []
            self.sources: list[str] = []

        def install(self, packages) -> None:
            self.installs.append(tuple(packages))

        def upload(self, local_path, remote_path: str) -> None:
            del local_path, remote_path

        def exec(self, source: str):
            self.sources.append(source)
            if "WhisperForConditionalGeneration" in source:
                payload = {"segments": [{"start": 0.0, "end": 1.0, "text": "سلام"}]}
            elif "WhisperModel(" in source:
                payload = {"segments": [{"start": 0.0, "end": 1.0, "text": "hello"}]}
            else:
                payload = {"unloaded": True}
            return SimpleNamespace(stdout=RESULT_PREFIX + json.dumps(payload) + "\n")

    audio = tmp_path / "speech.wav"
    audio.write_bytes(b"audio")

    persian_controller = FakeController()
    persian_segments = SpeechTranscriber(persian_controller).transcribe(
        SOURCE,
        audio,
        SpeechEvidence(
            has_speech=True,
            languages=("fa",),
            ranges_seconds=((0.0, 1.0),),
        ),
    )
    assert persian_segments[0].language == "fa"
    assert "huggingface-hub>=1.5.0,<2.0" in persian_controller.installs[0]
    assert "transformers==5.16.1" in persian_controller.installs[0]
    assert any("WhisperForConditionalGeneration" in source for source in persian_controller.sources)
    assert not any("WhisperModel(" in source for source in persian_controller.sources)

    mixed_controller = FakeController()
    mixed_segments = SpeechTranscriber(mixed_controller).transcribe(
        SOURCE,
        audio,
        SpeechEvidence(
            has_speech=True,
            languages=("fa", "en"),
            ranges_seconds=((0.0, 1.0),),
        ),
    )
    assert mixed_segments[0].language == "mixed"
    assert any("WhisperModel(" in source for source in mixed_controller.sources)
    assert not any(
        "WhisperForConditionalGeneration" in source for source in mixed_controller.sources
    )


def test_speech_pipeline_skips_asr_without_speech_and_reuses_persisted_result(
    tmp_path: Path,
    monkeypatch,
) -> None:
    index = VisualIndex(tmp_path / "data", tmp_path / "cache")
    with index._connect() as connection:
        connection.execute(
            """
            INSERT INTO sources(source_id, content_hash, path, payload_json)
            VALUES (?, ?, ?, ?)
            """,
            (SOURCE.source_id, SOURCE.content_hash, str(SOURCE.path), SOURCE.model_dump_json()),
        )

    audio = tmp_path / "speech.wav"
    audio.write_bytes(b"audio")
    monkeypatch.setattr(
        "goose_video_studio.speech.pipeline.extract_speech_audio",
        lambda source, destination: audio,
    )

    class NoSpeechDetector:
        calls = 0

        def analyze(self, audio_path: Path) -> SpeechEvidence:
            del audio_path
            self.calls += 1
            return SpeechEvidence(has_speech=False, languages=(), ranges_seconds=())

    class ForbiddenTranscriber:
        def transcribe(self, *args, **kwargs):
            del args, kwargs
            raise AssertionError("ASR must not run when VAD found no speech")

    pipeline = SpeechPipeline(object(), tmp_path / "cache", index)
    detector = NoSpeechDetector()
    pipeline.detector = detector
    pipeline.transcriber = ForbiddenTranscriber()

    assert pipeline.index_source(SOURCE) == []
    assert index.transcript_indexed(SOURCE.source_id)
    assert pipeline.index_source(SOURCE) == []
    assert detector.calls == 1


def test_transcript_segments_words_and_fts_share_the_local_evidence_store(
    tmp_path: Path,
) -> None:
    index = VisualIndex(tmp_path / "data", tmp_path / "cache")
    with index._connect() as connection:
        connection.execute(
            """
            INSERT INTO sources(source_id, content_hash, path, payload_json)
            VALUES (?, ?, ?, ?)
            """,
            (SOURCE.source_id, SOURCE.content_hash, str(SOURCE.path), SOURCE.model_dump_json()),
        )

    word = TranscriptWord(
        text="سلام",
        start_pts=SOURCE.start_pts + 45_000,
        end_pts=SOURCE.start_pts + 72_000,
        time_base=TB,
        confidence=0.95,
    )
    segment = TranscriptSegment(
        source_id=SOURCE.source_id,
        text="سلام دنیا",
        language="fa",
        start_pts=SOURCE.start_pts + 45_000,
        end_pts=SOURCE.start_pts + 135_000,
        time_base=TB,
        words=(word,),
    )

    index.replace_transcript(SOURCE.source_id, [segment])

    assert index.get_transcript(SOURCE.source_id) == [segment]
    with index._connect() as connection:
        word_count = connection.execute(
            "SELECT COUNT(*) FROM transcript_words WHERE source_id = ?",
            (SOURCE.source_id,),
        ).fetchone()[0]
        hits = connection.execute(
            """
            SELECT source_id, start_pts, end_pts
            FROM transcript_fts
            WHERE transcript_fts MATCH ?
            """,
            ("سلام",),
        ).fetchall()
    assert word_count == 1
    assert [tuple(hit) for hit in hits] == [
        (SOURCE.source_id, segment.start_pts, segment.end_pts)
    ]

    index.replace_transcript(SOURCE.source_id, [])
    assert index.get_transcript(SOURCE.source_id) == []
    with index._connect() as connection:
        assert connection.execute(
            "SELECT COUNT(*) FROM transcript_fts WHERE source_id = ?",
            (SOURCE.source_id,),
        ).fetchone()[0] == 0
        assert connection.execute(
            "SELECT COUNT(*) FROM transcript_words WHERE source_id = ?",
            (SOURCE.source_id,),
        ).fetchone()[0] == 0


def test_selected_audio_models_are_present_only_in_remote_source() -> None:
    detector = _detection_source("/content/audio.wav")
    buzz = _buzz_source("/content/audio.wav", ((0.0, 1.0),))
    align = _alignment_source(
        "/content/audio.wav",
        [{"start": 0.0, "end": 1.0, "text": "سلام"}],
    )
    music = _analysis_source("/content/music.wav")

    assert "large-v3-turbo" in detector
    assert "BuzzASR/persian" in buzz
    assert 'language_code="fa"' in align
    assert 'analyze(AUDIO_PATH, model="harmonix-all", device="cuda")' in music
