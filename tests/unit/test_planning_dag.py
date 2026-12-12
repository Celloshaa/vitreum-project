from __future__ import annotations

import pytest
from pydantic import ValidationError

from goose_video_studio.contracts import (
    CandidateRetrievalRequest,
    DAGNode,
    EditorialIntent,
    SemanticDAG,
    SourceInspectionRequest,
    SpeechTranscriptionRequest,
)
from goose_video_studio.planning.dag import initial_evidence_dag, with_nodes


def test_editorial_intent_preserves_only_explicit_optional_constraints() -> None:
    intent = EditorialIntent(story_objective="show the transformation clearly")
    assert intent.requested_duration_seconds is None
    assert intent.requested_width is None
    assert intent.requested_height is None
    assert intent.requested_fps is None
    assert intent.effect_requirements == ()
    assert intent.voice_conversion_requirement is None
    assert intent.generative_edit_requirements == ()


def test_initial_dag_is_exact_three_node_evidence_chain() -> None:
    dag = initial_evidence_dag(("source-a", "source-b"))
    assert [node.capability for node in dag.nodes] == [
        "source_inspection",
        "shot_structure",
        "semantic_index",
    ]
    assert dag.nodes[0].depends_on == ()
    assert dag.nodes[1].depends_on == ("source-inspection",)
    assert dag.nodes[2].depends_on == ("source-inspection", "shot-structure")
    assert dag.nodes[0].request.source_ids == ("source-a", "source-b")
    assert set(DAGNode.model_fields) == {
        "node_id",
        "capability",
        "depends_on",
        "request",
        "rationale",
    }


def test_dag_round_trips_typed_request_discriminator() -> None:
    dag = initial_evidence_dag(("source-a",))
    restored = SemanticDAG.model_validate_json(dag.model_dump_json())
    assert restored == dag
    assert isinstance(restored.nodes[0].request, SourceInspectionRequest)


def test_node_rejects_request_type_that_does_not_match_capability() -> None:
    with pytest.raises(ValidationError, match="request type must match capability"):
        DAGNode(
            node_id="bad",
            capability="speech_transcription",
            request=CandidateRetrievalRequest(slot_label="reveal", query="finished look"),
            rationale="invalid fixture",
        )


def test_dag_rejects_unknown_dependency_and_cycle() -> None:
    with pytest.raises(ValidationError, match="unknown dependencies"):
        SemanticDAG(
            nodes=(
                DAGNode(
                    node_id="speech",
                    capability="speech_transcription",
                    depends_on=("missing",),
                    request=SpeechTranscriptionRequest(source_ids=("source-a",)),
                    rationale="speech matters to story selection",
                ),
            )
        )

    with pytest.raises(ValidationError, match="cycle"):
        SemanticDAG(
            nodes=(
                DAGNode(
                    node_id="a",
                    capability="speech_transcription",
                    depends_on=("b",),
                    request=SpeechTranscriptionRequest(source_ids=("source-a",)),
                    rationale="fixture a",
                ),
                DAGNode(
                    node_id="b",
                    capability="speech_transcription",
                    depends_on=("a",),
                    request=SpeechTranscriptionRequest(source_ids=("source-a",)),
                    rationale="fixture b",
                ),
            )
        )


def test_refinement_adds_only_explicit_nodes_and_preserves_existing_nodes() -> None:
    initial = initial_evidence_dag(("source-a",))
    speech = DAGNode(
        node_id="speech",
        capability="speech_transcription",
        depends_on=("source-inspection",),
        request=SpeechTranscriptionRequest(source_ids=("source-a",)),
        rationale="spoken content determines the tutorial story selection",
    )
    refined = with_nodes(initial, (speech,))
    assert refined.nodes[: len(initial.nodes)] == initial.nodes
    assert refined.nodes[-1] == speech
    assert "music_structure" not in {node.capability for node in refined.nodes}


def test_refinement_cannot_silently_replace_completed_plan_node() -> None:
    initial = initial_evidence_dag(("source-a",))
    replacement = DAGNode(
        node_id="source-inspection",
        capability="source_inspection",
        request=SourceInspectionRequest(source_ids=("source-a",)),
        rationale="replacement should be rejected",
    )
    with pytest.raises(ValueError, match="cannot replace"):
        with_nodes(initial, (replacement,))
