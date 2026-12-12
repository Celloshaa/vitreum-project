"""Cross-module Pydantic contracts for Goose Video Studio."""

from __future__ import annotations

from datetime import UTC, datetime
from pathlib import Path
from typing import Annotated, Literal

from pydantic import BaseModel, ConfigDict, Field, PositiveInt, model_validator

UnitScore = Annotated[float, Field(ge=0.0, le=1.0)]


class ContractModel(BaseModel):
    """Strict immutable base for persisted and cross-module contracts."""

    model_config = ConfigDict(extra="forbid", frozen=True)


class TimeBase(ContractModel):
    numerator: PositiveInt
    denominator: PositiveInt


class PTSRange(ContractModel):
    start_pts: int
    end_pts: int
    time_base: TimeBase

    @model_validator(mode="after")
    def validate_pts_range(self) -> PTSRange:
        if self.end_pts <= self.start_pts:
            raise ValueError("end_pts must be greater than start_pts")
        return self


class SourceManifestEntry(ContractModel):
    source_id: str = Field(min_length=1)
    absolute_path: Path
    byte_size: PositiveInt
    mtime_ns: int = Field(ge=0)

    @model_validator(mode="after")
    def validate_absolute_path(self) -> SourceManifestEntry:
        if not self.absolute_path.is_absolute():
            raise ValueError("absolute_path must be absolute")
        return self


class InspectedSource(ContractModel):
    source_id: str = Field(min_length=1)
    time_base: TimeBase
    start_pts: int = 0
    duration_pts: PositiveInt
    video_codec: str = Field(min_length=1)
    audio_codec: str | None = None
    has_audio: bool
    rotation_degrees: int = 0


class SourceAsset(ContractModel):
    source_id: str = Field(min_length=1)
    path: Path
    content_hash: str = Field(min_length=1)
    time_base: TimeBase
    start_pts: int = 0
    duration_pts: PositiveInt
    video_codec: str = Field(min_length=1)
    audio_codec: str | None = None
    has_audio: bool
    rotation_degrees: int = 0


class TimeMap(PTSRange):
    candidate_id: str = Field(min_length=1)
    source_id: str = Field(min_length=1)
    proxy_start_seconds: float = Field(ge=0.0)
    proxy_end_seconds: float = Field(gt=0.0)

    @model_validator(mode="after")
    def validate_proxy_range(self) -> TimeMap:
        if self.proxy_end_seconds <= self.proxy_start_seconds:
            raise ValueError("proxy_end_seconds must be greater than proxy_start_seconds")
        return self


class Shot(PTSRange):
    shot_id: str = Field(min_length=1)
    source_id: str = Field(min_length=1)
    confidence: UnitScore | None = None


class TemporalSample(ContractModel):
    sample_id: str = Field(min_length=1)
    source_id: str = Field(min_length=1)
    pts: int
    time_base: TimeBase
    shot_id: str | None = None
    proxy_path: Path | None = None
    face_present: bool = False


class TranscriptWord(PTSRange):
    text: str = Field(min_length=1)
    confidence: UnitScore | None = None


class TranscriptSegment(PTSRange):
    source_id: str = Field(min_length=1)
    text: str = Field(min_length=1)
    language: str | None = None
    words: tuple[TranscriptWord, ...] = ()


class MusicSection(PTSRange):
    label: str = Field(min_length=1)


class MusicMap(ContractModel):
    source_id: str = Field(min_length=1)
    time_base: TimeBase
    bpm: float | None = Field(default=None, gt=0.0)
    beat_pts: tuple[int, ...] = ()
    downbeat_pts: tuple[int, ...] = ()
    sections: tuple[MusicSection, ...] = ()


class MomentQuery(ContractModel):
    query_text: str = Field(min_length=1)
    slot_label: str = Field(min_length=1)
    face_centric: bool = False
    transcript_relevant: bool = True
    max_hits: PositiveInt | None = None


class MomentHit(PTSRange):
    hit_id: str = Field(min_length=1)
    source_id: str = Field(min_length=1)
    slot_label: str = Field(min_length=1)
    semantic_score: float
    face_score: float | None = None
    transcript_score: float | None = None
    evidence: tuple[str, ...] = ()


class CandidateWindow(PTSRange):
    candidate_id: str = Field(min_length=1)
    source_id: str = Field(min_length=1)
    slot_label: str = Field(min_length=1)
    proxy_path: Path | None = None


class CandidateBundle(ContractModel):
    bundle_id: str = Field(min_length=1)
    windows: tuple[CandidateWindow, ...]
    time_maps: tuple[TimeMap, ...]
    created_at: datetime = Field(default_factory=lambda: datetime.now(UTC))

    @model_validator(mode="after")
    def validate_time_maps(self) -> CandidateBundle:
        window_ids = {window.candidate_id for window in self.windows}
        map_ids = {time_map.candidate_id for time_map in self.time_maps}
        if len(window_ids) != len(self.windows):
            raise ValueError("candidate_id values must be unique")
        if len(map_ids) != len(self.time_maps):
            raise ValueError("time map candidate_id values must be unique")
        if window_ids != map_ids:
            raise ValueError("every candidate window must have exactly one time map")
        return self


class SemanticJudgment(ContractModel):
    candidate_id: str = Field(min_length=1)
    semantic_fit: UnitScore
    subject_consistency_evidence: str | None = None
    expression_action: str | None = None
    composition: str | None = None
    transition_suitability: str | None = None
    story_value: str | None = None
    recommended_hold_seconds: float | None = Field(default=None, gt=0.0)


class TemporalQuery(ContractModel):
    candidate_id: str = Field(min_length=1)
    query: str = Field(min_length=1)
    caption_required: bool = False


class TemporalInterval(ContractModel):
    candidate_id: str = Field(min_length=1)
    query: str = Field(min_length=1)
    start_offset_seconds: float = Field(ge=0.0)
    end_offset_seconds: float = Field(gt=0.0)
    confidence: UnitScore | None = None

    @model_validator(mode="after")
    def validate_offsets(self) -> TemporalInterval:
        if self.end_offset_seconds <= self.start_offset_seconds:
            raise ValueError("end_offset_seconds must be greater than start_offset_seconds")
        return self


class RefinedRange(PTSRange):
    source_id: str = Field(min_length=1)
    candidate_id: str | None = None
    reason: str | None = None
    captions: tuple[TranscriptSegment, ...] = ()


class EditRequirements(ContractModel):
    narrative_slots: tuple[str, ...]
    captions_required: bool = False
    music_required: bool = False
    hook_requirement: str | None = None
    reveal_requirement: str | None = None
    closing_requirement: str | None = None
    effect_requirements: tuple[str, ...] = ()
    requested_duration_seconds: float | None = Field(default=None, gt=0.0)


class ReelPlan(ContractModel):
    ranges: tuple[RefinedRange, ...]
    music_path: Path | None = None
    output_width: PositiveInt = 1080
    output_height: PositiveInt = 1920


class QCIssue(ContractModel):
    severity: Literal["blocking", "warning", "info"]
    code: str = Field(min_length=1)
    message: str = Field(min_length=1)


class QCReport(ContractModel):
    passed: bool
    issues: tuple[QCIssue, ...] = ()
    measurements: dict[str, float | int | str | bool] = Field(default_factory=dict)

Capability = Literal[
    "source_inspection",
    "shot_structure",
    "semantic_index",
    "speech_transcription",
    "caption_alignment",
    "music_structure",
    "candidate_retrieval",
    "take_quality_comparison",
    "editorial_candidate_judgment",
    "temporal_grounding",
    "subject_track_or_isolate",
    "video_restore_or_upscale",
    "video_retime",
    "dialogue_enhance",
    "music_separate_or_remix",
    "voice_convert",
    "generative_video_edit",
    "timeline_edit",
    "rough_cut_render",
    "editorial_review",
    "technical_qc",
    "final_render",
]


class EditorialIntent(ContractModel):
    story_objective: str = Field(min_length=1)
    must_include: tuple[str, ...] = ()
    avoid: tuple[str, ...] = ()
    requested_duration_seconds: float | None = Field(default=None, gt=0.0)
    requested_width: PositiveInt | None = None
    requested_height: PositiveInt | None = None
    requested_fps: float | None = Field(default=None, gt=0.0)
    caption_language: str | None = None
    caption_style_request: str | None = None
    speech_requirement: str | None = None
    music_requirement: str | None = None
    visual_style_requirements: tuple[str, ...] = ()
    effect_requirements: tuple[str, ...] = ()
    voice_conversion_requirement: str | None = None
    generative_edit_requirements: tuple[str, ...] = ()


class SourceInspectionRequest(ContractModel):
    type: Literal["source_inspection"] = "source_inspection"
    source_ids: tuple[str, ...] = Field(min_length=1)


class ShotStructureRequest(ContractModel):
    type: Literal["shot_structure"] = "shot_structure"
    source_ids: tuple[str, ...] = Field(min_length=1)


class SemanticIndexRequest(ContractModel):
    type: Literal["semantic_index"] = "semantic_index"
    source_ids: tuple[str, ...] = Field(min_length=1)


class SpeechTranscriptionRequest(ContractModel):
    type: Literal["speech_transcription"] = "speech_transcription"
    source_ids: tuple[str, ...] = Field(min_length=1)


class CaptionAlignmentRequest(ContractModel):
    type: Literal["caption_alignment"] = "caption_alignment"
    candidate_ids: tuple[str, ...] = Field(min_length=1)
    language: str = Field(min_length=1)


class MusicStructureRequest(ContractModel):
    type: Literal["music_structure"] = "music_structure"
    source_ids: tuple[str, ...] = Field(min_length=1)


class CandidateRetrievalRequest(ContractModel):
    type: Literal["candidate_retrieval"] = "candidate_retrieval"
    slot_label: str = Field(min_length=1)
    query: str = Field(min_length=1)


class TakeQualityComparisonRequest(ContractModel):
    type: Literal["take_quality_comparison"] = "take_quality_comparison"
    slot_label: str = Field(min_length=1)
    candidate_ids: tuple[str, ...] = Field(min_length=2)


class EditorialCandidateJudgmentRequest(ContractModel):
    type: Literal["editorial_candidate_judgment"] = "editorial_candidate_judgment"
    slot_label: str = Field(min_length=1)
    candidate_ids: tuple[str, ...] = Field(min_length=1)


class TemporalGroundingRequest(ContractModel):
    type: Literal["temporal_grounding"] = "temporal_grounding"
    candidate_id: str = Field(min_length=1)
    query: str = Field(min_length=1)


class SubjectTrackOrIsolateRequest(ContractModel):
    type: Literal["subject_track_or_isolate"] = "subject_track_or_isolate"
    candidate_id: str = Field(min_length=1)
    purpose: str = Field(min_length=1)


class VideoRestoreOrUpscaleRequest(ContractModel):
    type: Literal["video_restore_or_upscale"] = "video_restore_or_upscale"
    candidate_id: str = Field(min_length=1)
    defect: str = Field(min_length=1)


class VideoRetimeRequest(ContractModel):
    type: Literal["video_retime"] = "video_retime"
    candidate_id: str = Field(min_length=1)
    instruction: str = Field(min_length=1)


class DialogueEnhanceRequest(ContractModel):
    type: Literal["dialogue_enhance"] = "dialogue_enhance"
    candidate_id: str = Field(min_length=1)
    defect: str = Field(min_length=1)


class MusicSeparateOrRemixRequest(ContractModel):
    type: Literal["music_separate_or_remix"] = "music_separate_or_remix"
    source_id: str = Field(min_length=1)
    instruction: str = Field(min_length=1)


class VoiceConvertRequest(ContractModel):
    type: Literal["voice_convert"] = "voice_convert"
    candidate_id: str = Field(min_length=1)
    instruction: str = Field(min_length=1)


class GenerativeVideoEditRequest(ContractModel):
    type: Literal["generative_video_edit"] = "generative_video_edit"
    candidate_id: str = Field(min_length=1)
    instruction: str = Field(min_length=1)


class TimelineEditRequest(ContractModel):
    type: Literal["timeline_edit"] = "timeline_edit"
    selected_candidate_ids: tuple[str, ...] = Field(min_length=1)


class RoughCutRenderRequest(ContractModel):
    type: Literal["rough_cut_render"] = "rough_cut_render"
    timeline_revision: str = Field(min_length=1)


class EditorialReviewRequest(ContractModel):
    type: Literal["editorial_review"] = "editorial_review"
    render_revision: str = Field(min_length=1)


class TechnicalQCRequest(ContractModel):
    type: Literal["technical_qc"] = "technical_qc"
    timeline_revision: str = Field(min_length=1)


class FinalRenderRequest(ContractModel):
    type: Literal["final_render"] = "final_render"
    timeline_revision: str = Field(min_length=1)


CapabilityRequest = Annotated[
    SourceInspectionRequest
    | ShotStructureRequest
    | SemanticIndexRequest
    | SpeechTranscriptionRequest
    | CaptionAlignmentRequest
    | MusicStructureRequest
    | CandidateRetrievalRequest
    | TakeQualityComparisonRequest
    | EditorialCandidateJudgmentRequest
    | TemporalGroundingRequest
    | SubjectTrackOrIsolateRequest
    | VideoRestoreOrUpscaleRequest
    | VideoRetimeRequest
    | DialogueEnhanceRequest
    | MusicSeparateOrRemixRequest
    | VoiceConvertRequest
    | GenerativeVideoEditRequest
    | TimelineEditRequest
    | RoughCutRenderRequest
    | EditorialReviewRequest
    | TechnicalQCRequest
    | FinalRenderRequest,
    Field(discriminator="type"),
]


class DAGNode(ContractModel):
    node_id: str = Field(min_length=1)
    capability: Capability
    depends_on: tuple[str, ...] = ()
    request: CapabilityRequest
    rationale: str = Field(min_length=1)

    @model_validator(mode="after")
    def validate_request_and_dependencies(self) -> DAGNode:
        if self.request.type != self.capability:
            raise ValueError("request type must match capability")
        if self.node_id in self.depends_on:
            raise ValueError("node cannot depend on itself")
        if len(set(self.depends_on)) != len(self.depends_on):
            raise ValueError("depends_on values must be unique")
        return self


class SemanticDAG(ContractModel):
    nodes: tuple[DAGNode, ...]

    @model_validator(mode="after")
    def validate_graph(self) -> SemanticDAG:
        node_by_id = {node.node_id: node for node in self.nodes}
        if len(node_by_id) != len(self.nodes):
            raise ValueError("node_id values must be unique")
        for node in self.nodes:
            missing = set(node.depends_on) - node_by_id.keys()
            if missing:
                raise ValueError(f"unknown dependencies for {node.node_id}: {sorted(missing)}")
        _validate_acyclic(node_by_id)
        return self


def _validate_acyclic(node_by_id: dict[str, DAGNode]) -> None:
    visiting: set[str] = set()
    visited: set[str] = set()

    def visit(node_id: str) -> None:
        if node_id in visited:
            return
        if node_id in visiting:
            raise ValueError("DAG contains a dependency cycle")
        visiting.add(node_id)
        for dependency in node_by_id[node_id].depends_on:
            visit(dependency)
        visiting.remove(node_id)
        visited.add(node_id)

    for node_id in node_by_id:
        visit(node_id)


JobStatus = Literal[
    "created",
    "planned",
    "inspecting",
    "running",
    "review_ready",
    "ready_to_export",
    "completed",
    "failed",
    "cancelled",
]


class ReelJob(ContractModel):
    job_id: str = Field(min_length=1)
    source_folder: Path
    brief: str = Field(min_length=1)
    intent: EditorialIntent
    sources: tuple[SourceManifestEntry, ...] = Field(min_length=1)
    dag: SemanticDAG
    status: JobStatus = "created"
    final_output_path: Path | None = None
    last_error: str | None = None
    created_at: datetime = Field(default_factory=lambda: datetime.now(UTC))
    updated_at: datetime = Field(default_factory=lambda: datetime.now(UTC))

    @model_validator(mode="after")
    def validate_job(self) -> ReelJob:
        if not self.source_folder.is_absolute():
            raise ValueError("source_folder must be absolute")
        source_ids = tuple(source.source_id for source in self.sources)
        if len(set(source_ids)) != len(source_ids):
            raise ValueError("job source_id values must be unique")
        baseline = {"source-inspection", "shot-structure", "semantic-index"}
        node_ids = {node.node_id for node in self.dag.nodes}
        if not baseline.issubset(node_ids):
            raise ValueError("job DAG must preserve baseline evidence nodes")
        return self
