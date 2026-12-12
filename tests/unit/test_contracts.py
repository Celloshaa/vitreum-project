from __future__ import annotations

import asyncio
from pathlib import Path

import pytest
from pydantic import BaseModel, ValidationError

from goose_video_studio import config
from goose_video_studio.contracts import (
    CandidateBundle,
    CandidateWindow,
    EditRequirements,
    MomentHit,
    MomentQuery,
    MusicMap,
    MusicSection,
    QCIssue,
    QCReport,
    ReelPlan,
    RefinedRange,
    SemanticJudgment,
    Shot,
    SourceAsset,
    TemporalInterval,
    TemporalQuery,
    TemporalSample,
    TimeBase,
    TimeMap,
    TranscriptSegment,
    TranscriptWord,
)
from goose_video_studio.errors import (
    ExternalToolFailed,
    FrozenModelIncompatible,
    GooseVideoStudioError,
    InvalidMedia,
    ModelOutputInvalid,
    ProviderUnavailable,
)
from goose_video_studio.mcp.server import mcp

TB = TimeBase(numerator=1, denominator=90_000)
WORD = TranscriptWord(text="سلام", start_pts=10, end_pts=20, time_base=TB, confidence=0.9)
SECTION = MusicSection(label="chorus", start_pts=100, end_pts=200, time_base=TB)
WINDOW = CandidateWindow(
    candidate_id="c-1",
    source_id="source-1",
    slot_label="reveal",
    start_pts=100,
    end_pts=500,
    time_base=TB,
    proxy_path=Path("/tmp/c-1.mp4"),
)
TIME_MAP = TimeMap(
    candidate_id="c-1",
    source_id="source-1",
    start_pts=100,
    end_pts=500,
    time_base=TB,
    proxy_start_seconds=0.0,
    proxy_end_seconds=4.0,
)
REFINED = RefinedRange(
    source_id="source-1",
    candidate_id="c-1",
    start_pts=120,
    end_pts=450,
    time_base=TB,
    reason="reveal",
)


ROUND_TRIP_VALUES: tuple[BaseModel, ...] = (
    SourceAsset(
        source_id="source-1",
        path=Path("/media/source.mp4"),
        content_hash="sha256:abc",
        time_base=TB,
        start_pts=0,
        duration_pts=900_000,
        video_codec="h264",
        audio_codec="aac",
        has_audio=True,
    ),
    TIME_MAP,
    Shot(
        shot_id="shot-1",
        source_id="source-1",
        start_pts=0,
        end_pts=100,
        time_base=TB,
        confidence=0.98,
    ),
    TemporalSample(
        sample_id="sample-1",
        source_id="source-1",
        pts=50,
        time_base=TB,
        shot_id="shot-1",
        face_present=True,
    ),
    TranscriptSegment(
        source_id="source-1",
        text="سلام دنیا",
        language="fa",
        start_pts=10,
        end_pts=30,
        time_base=TB,
        words=(WORD,),
    ),
    WORD,
    MusicMap(
        source_id="source-1",
        time_base=TB,
        bpm=120.0,
        beat_pts=(100, 150, 200),
        downbeat_pts=(100, 200),
        sections=(SECTION,),
    ),
    MomentQuery(
        query_text="finished makeup reveal",
        slot_label="reveal",
        face_centric=True,
    ),
    MomentHit(
        hit_id="hit-1",
        source_id="source-1",
        slot_label="reveal",
        start_pts=100,
        end_pts=500,
        time_base=TB,
        semantic_score=0.91,
        face_score=0.88,
        evidence=("siglip",),
    ),
    WINDOW,
    CandidateBundle(bundle_id="bundle-1", windows=(WINDOW,), time_maps=(TIME_MAP,)),
    SemanticJudgment(
        candidate_id="c-1",
        semantic_fit=0.95,
        subject_consistency_evidence="same subject",
        expression_action="smile then reveal",
        composition="centered",
        transition_suitability="clean motion",
        story_value="strong reveal",
        recommended_hold_seconds=1.5,
    ),
    TemporalQuery(candidate_id="c-1", query="reveal onset"),
    TemporalInterval(
        candidate_id="c-1",
        query="reveal onset",
        start_offset_seconds=0.5,
        end_offset_seconds=2.0,
        confidence=0.9,
    ),
    REFINED,
    EditRequirements(
        narrative_slots=("before", "reveal"),
        captions_required=True,
        music_required=True,
    ),
    ReelPlan(ranges=(REFINED,), music_path=Path("/media/music.wav")),
    QCReport(
        passed=False,
        issues=(QCIssue(severity="blocking", code="black_gap", message="gap detected"),),
        measurements={"peak_dbfs": -1.0},
    ),
)


@pytest.mark.parametrize("value", ROUND_TRIP_VALUES, ids=lambda value: type(value).__name__)
def test_every_public_contract_round_trips_json(value: BaseModel) -> None:
    restored = type(value).model_validate_json(value.model_dump_json())
    assert restored == value


def test_candidate_bundle_has_no_product_candidate_cap() -> None:
    windows = tuple(
        CandidateWindow(
            candidate_id=f"c-{index}",
            source_id="source-1",
            slot_label="process",
            start_pts=index * 100_000,
            end_pts=(index + 1) * 100_000,
            time_base=TB,
            proxy_path=Path(f"/tmp/c-{index}.mp4"),
        )
        for index in range(40)
    )
    time_maps = tuple(
        TimeMap(
            candidate_id=window.candidate_id,
            source_id=window.source_id,
            start_pts=window.start_pts,
            end_pts=window.end_pts,
            time_base=window.time_base,
            proxy_start_seconds=0.0,
            proxy_end_seconds=8.0,
        )
        for window in windows
    )
    bundle = CandidateBundle(bundle_id="bundle-many", windows=windows, time_maps=time_maps)
    assert len(bundle.windows) == 40


def test_pts_ranges_reject_inverted_or_empty_intervals() -> None:
    with pytest.raises(ValidationError):
        CandidateWindow(
            candidate_id="c-invalid",
            source_id="source-1",
            slot_label="before",
            start_pts=10,
            end_pts=10,
            time_base=TB,
        )
    with pytest.raises(ValidationError):
        RefinedRange(
            source_id="source-1",
            start_pts=20,
            end_pts=10,
            time_base=TB,
        )


def test_bundle_requires_exact_one_to_one_time_map() -> None:
    with pytest.raises(ValidationError):
        CandidateBundle(bundle_id="bundle-invalid", windows=(WINDOW,), time_maps=())


def test_execution_profile_is_frozen_without_candidate_caps() -> None:
    assert config.PYTHON_VERSION == "3.11"
    assert config.REMOTE_PROVIDER == "colab"
    assert config.VIDEO_GPU_SESSION == "video-studio-gpu"
    assert config.SEMANTIC_MODEL == "Qwen/Qwen3.5-9B"
    assert config.SEMANTIC_PRECISION == "8bit"
    assert config.TEMPORAL_MODEL == "MCG-NJU/TimeLens2-4B"

    forbidden = {
        "MAX_CLIPS",
        "MAX_WINDOWS",
        "MAX_CLIP_SECONDS",
        "MAX_TOTAL_SECONDS",
        "MAX_BUNDLE_MB",
    }
    assert forbidden.isdisjoint(vars(config))


def test_moment_query_max_hits_is_optional_preference() -> None:
    query = MomentQuery(query_text="finished makeup reveal", slot_label="reveal")
    assert query.max_hits is None


def test_mcp_exposes_only_current_director_facing_job_tools() -> None:
    async def names() -> set[str]:
        tools = await mcp.list_tools()
        return {tool.name for tool in tools}

    assert asyncio.run(names()) == {
        "create_reel_job",
        "plan_reel",
        "get_reel_status",
    }


def test_create_reel_job_schema_requires_typed_editorial_intent() -> None:
    async def schema() -> dict[str, object]:
        tools = await mcp.list_tools()
        tool = next(item for item in tools if item.name == "create_reel_job")
        return tool.input_schema

    input_schema = asyncio.run(schema())
    assert input_schema["required"] == ["folder", "brief", "intent"]
    assert input_schema["properties"]["intent"] == {"$ref": "#/$defs/EditorialIntent"}


def test_edit_requirements_has_no_forced_duration() -> None:
    requirements = EditRequirements(narrative_slots=("before", "reveal"))
    assert requirements.requested_duration_seconds is None


@pytest.mark.parametrize(
    "error_type",
    [
        ProviderUnavailable,
        FrozenModelIncompatible,
        InvalidMedia,
        ModelOutputInvalid,
        ExternalToolFailed,
    ],
)
def test_typed_errors_share_one_boundary_base(error_type: type[Exception]) -> None:
    assert issubclass(error_type, GooseVideoStudioError)
