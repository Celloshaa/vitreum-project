from __future__ import annotations

import subprocess
from pathlib import Path

import pytest

from goose_video_studio.contracts import (
    QCIssue,
    QCReport,
    ReelPlan,
    RefinedRange,
    SourceAsset,
    TimeBase,
    TranscriptSegment,
    TranscriptWord,
)
from goose_video_studio.editing.captions import write_caption_srt
from goose_video_studio.editing.review import correct_blocking_review
from goose_video_studio.errors import ExternalToolFailed
from goose_video_studio.qc.technical import run_technical_qc
from goose_video_studio.retrieval.index import VisualIndex
from goose_video_studio.speech.pipeline import SpeechPipeline

TB = TimeBase(numerator=1, denominator=1_000)


def _source(path: Path, *, source_id: str = "source-1") -> SourceAsset:
    return SourceAsset(
        source_id=source_id,
        path=path,
        content_hash=source_id,
        time_base=TB,
        start_pts=0,
        duration_pts=10_000,
        video_codec="h264",
        audio_codec="aac",
        has_audio=True,
    )


def _insert_source(index: VisualIndex, source: SourceAsset) -> None:
    with index._connect() as connection:
        connection.execute(
            """
            INSERT INTO sources(source_id, content_hash, path, payload_json)
            VALUES (?, ?, ?, ?)
            """,
            (
                source.source_id,
                source.content_hash,
                str(source.path),
                source.model_dump_json(),
            ),
        )


def test_selected_persian_caption_range_uses_whisperx_and_clips_words(
    tmp_path: Path,
    monkeypatch,
) -> None:
    source = _source(tmp_path / "source.mp4")
    index = VisualIndex(tmp_path / "data", tmp_path / "cache")
    _insert_source(index, source)
    index.replace_transcript(
        source.source_id,
        [
            TranscriptSegment(
                source_id=source.source_id,
                text="سلام دنیا",
                language="fa",
                start_pts=900,
                end_pts=2_100,
                time_base=TB,
            )
        ],
    )
    audio = tmp_path / "speech.wav"
    audio.write_bytes(b"audio")
    monkeypatch.setattr(
        "goose_video_studio.speech.pipeline.extract_speech_audio",
        lambda _source_path, _destination: audio,
    )

    class FakeAligner:
        calls = 0

        def align(self, _source, _audio, _segments):
            self.calls += 1
            return [
                TranscriptSegment(
                    source_id=source.source_id,
                    text="سلام دنیا",
                    language="fa",
                    start_pts=900,
                    end_pts=2_100,
                    time_base=TB,
                    words=(
                        TranscriptWord(
                            text="سلام",
                            start_pts=950,
                            end_pts=1_300,
                            time_base=TB,
                        ),
                        TranscriptWord(
                            text="دنیا",
                            start_pts=1_400,
                            end_pts=2_050,
                            time_base=TB,
                        ),
                    ),
                )
            ]

    pipeline = SpeechPipeline(object(), tmp_path / "cache", index)
    aligner = FakeAligner()
    pipeline.aligner = aligner
    captions = pipeline.captions_for_range(
        RefinedRange(
            source_id=source.source_id,
            candidate_id="c-1",
            reason="selected speech",
            start_pts=1_000,
            end_pts=2_000,
            time_base=TB,
        )
    )

    assert aligner.calls == 1
    assert len(captions) == 1
    assert captions[0].start_pts == 1_000
    assert captions[0].end_pts == 2_000
    assert [word.text for word in captions[0].words] == ["سلام", "دنیا"]
    assert captions[0].words[0].start_pts == 1_000
    assert captions[0].words[-1].end_pts == 2_000


def test_non_persian_caption_range_reuses_persisted_asr_without_whisperx(
    tmp_path: Path,
) -> None:
    source = _source(tmp_path / "source.mp4")
    index = VisualIndex(tmp_path / "data", tmp_path / "cache")
    _insert_source(index, source)
    index.replace_transcript(
        source.source_id,
        [
            TranscriptSegment(
                source_id=source.source_id,
                text="hello world",
                language="mixed",
                start_pts=900,
                end_pts=2_100,
                time_base=TB,
            )
        ],
    )

    class ForbiddenAligner:
        def align(self, *args, **kwargs):
            raise AssertionError("WhisperX must not run for mixed/non-Persian captions")

    pipeline = SpeechPipeline(object(), tmp_path / "cache", index)
    pipeline.aligner = ForbiddenAligner()
    captions = pipeline.captions_for_range(
        RefinedRange(
            source_id=source.source_id,
            start_pts=1_000,
            end_pts=2_000,
            time_base=TB,
        )
    )

    assert len(captions) == 1
    assert captions[0].text == "hello world"
    assert captions[0].start_pts == 1_000
    assert captions[0].end_pts == 2_000


def test_caption_srt_preserves_utf8_multiline_and_exact_timeline_mapping(
    tmp_path: Path,
) -> None:
    first = RefinedRange(
        source_id="source-1",
        start_pts=1_000,
        end_pts=2_000,
        time_base=TB,
        captions=(
            TranscriptSegment(
                source_id="source-1",
                text="سلام\nدنیا\nسه خط",
                language="fa",
                start_pts=1_100,
                end_pts=1_900,
                time_base=TB,
            ),
        ),
    )
    second = RefinedRange(
        source_id="source-2",
        start_pts=5_000,
        end_pts=6_000,
        time_base=TB,
        captions=(
            TranscriptSegment(
                source_id="source-2",
                text="پایان",
                language="fa",
                start_pts=5_250,
                end_pts=5_750,
                time_base=TB,
            ),
        ),
    )
    plan = ReelPlan(
        ranges=(first, second),
        output_width=180,
        output_height=320,
    )

    output = write_caption_srt(plan, tmp_path / "captions.srt")
    text = output.read_text(encoding="utf-8")

    assert "00:00:00,100 --> 00:00:00,900" in text
    assert "سلام\nدنیا\nسه خط" in text
    assert "00:00:01,250 --> 00:00:01,750" in text
    assert "پایان" in text


def _render_fixture(path: Path, *, duration: float, color: str, audio: bool = False) -> None:
    command = [
        "ffmpeg",
        "-v",
        "error",
        "-y",
        "-f",
        "lavfi",
        "-i",
        f"color=c={color}:size=180x320:rate=30:duration={duration}",
    ]
    if audio:
        command.extend(
            [
                "-f",
                "lavfi",
                "-i",
                f"sine=frequency=440:sample_rate=48000:duration={duration}",
                "-shortest",
            ]
        )
    command.extend(["-c:v", "libx264", "-pix_fmt", "yuv420p"])
    if audio:
        command.extend(["-c:a", "aac"])
    command.append(str(path))
    subprocess.run(command, check=True)


def _plan(*ranges: RefinedRange) -> ReelPlan:
    return ReelPlan(
        ranges=tuple(ranges),
        output_width=180,
        output_height=320,
    )


def test_technical_qc_passes_clean_render_and_measures_audio(tmp_path: Path) -> None:
    render = tmp_path / "clean.mp4"
    _render_fixture(render, duration=1.0, color="white", audio=True)
    plan = _plan(
        RefinedRange(
            source_id="source-1",
            start_pts=0,
            end_pts=1_000,
            time_base=TB,
        )
    )

    report = run_technical_qc(render, plan)

    assert report.passed
    assert report.measurements["width"] == 180
    assert report.measurements["height"] == 320
    assert "integrated_lufs" in report.measurements
    assert "true_peak_dbfs" in report.measurements


def test_technical_qc_catches_black_gap_and_duplicate_ranges(tmp_path: Path) -> None:
    render = tmp_path / "defect.mp4"
    _render_fixture(render, duration=2.0, color="black")
    repeated = RefinedRange(
        source_id="source-1",
        start_pts=0,
        end_pts=1_000,
        time_base=TB,
    )
    report = run_technical_qc(render, _plan(repeated, repeated))

    codes = {issue.code for issue in report.issues if issue.severity == "blocking"}
    assert not report.passed
    assert "black_gap" in codes
    assert "duplicate_range" in codes


def test_blocking_review_allows_multiple_improving_passes_without_a_pass_cap(
    tmp_path: Path,
) -> None:
    previews = [tmp_path / f"preview-{index}.mp4" for index in range(3)]
    for path in previews:
        path.write_bytes(b"preview")
    reports = iter(
        [
            QCReport(
                passed=False,
                issues=(QCIssue(severity="blocking", code="crop", message="face clipped"),),
            ),
            QCReport(
                passed=False,
                issues=(QCIssue(severity="blocking", code="crop", message="chin clipped"),),
            ),
            QCReport(passed=True),
        ]
    )
    render_calls = 0
    correction_calls: list[tuple[QCIssue, ...]] = []

    def render_review() -> Path:
        nonlocal render_calls
        path = previews[render_calls]
        render_calls += 1
        return path

    result = correct_blocking_review(
        render_review,
        lambda _path: next(reports),
        correction_calls.append,
    )

    assert result.passed
    assert render_calls == 3
    assert len(correction_calls) == 2


def test_blocking_review_fails_when_same_defect_repeats_after_correction(
    tmp_path: Path,
) -> None:
    preview = tmp_path / "preview.mp4"
    preview.write_bytes(b"preview")
    repeated = QCReport(
        passed=False,
        issues=(QCIssue(severity="blocking", code="crop", message="face clipped"),),
    )
    corrections: list[tuple[QCIssue, ...]] = []

    with pytest.raises(ExternalToolFailed, match="no progress"):
        correct_blocking_review(
            lambda: preview,
            lambda _path: repeated,
            corrections.append,
        )

    assert len(corrections) == 1


def test_instagram_reel_skill_encodes_backend_and_review_policy() -> None:
    text = Path(".goose/skills/instagram-reel-producer/SKILL.md").read_text(encoding="utf-8")

    assert "One canonical writable timeline: SynthCut" in text
    assert "CapCut, Blender, Premiere and other secondary editors are not required" in text
    assert "Two lines can be a readability preference, never a content-truncation rule" in text
    assert "If the same blocker remains" in text
    assert "arbitrary pass count" in text
