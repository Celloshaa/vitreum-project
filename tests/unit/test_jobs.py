from __future__ import annotations

from pathlib import Path

import pytest

from goose_video_studio.contracts import (
    CandidateRetrievalRequest,
    DAGNode,
    EditorialIntent,
    SemanticDAG,
)
from goose_video_studio.jobs import ReelJobStore
from goose_video_studio.planning.dag import with_nodes


def _intent() -> EditorialIntent:
    return EditorialIntent(story_objective="show the strongest before to finished reveal")


def test_job_creation_stats_sources_without_reading_media_payload(tmp_path: Path, monkeypatch) -> None:
    source_folder = tmp_path / "sources"
    source_folder.mkdir()
    (source_folder / "b.mov").write_bytes(b"b" * 11)
    (source_folder / "a.mp4").write_bytes(b"a" * 7)
    (source_folder / ".hidden").write_bytes(b"ignored")
    store = ReelJobStore(tmp_path / "jobs")

    def fail_read_bytes(*_args, **_kwargs):
        raise AssertionError("job creation must not read source payload bytes")

    monkeypatch.setattr(Path, "read_bytes", fail_read_bytes)
    job = store.create(source_folder, "make a polished reveal Reel", _intent())

    assert job.status == "created"
    assert [source.absolute_path.name for source in job.sources] == ["a.mp4", "b.mov"]
    assert [source.byte_size for source in job.sources] == [7, 11]
    assert [node.node_id for node in job.dag.nodes] == [
        "source-inspection",
        "shot-structure",
        "semantic-index",
    ]
    assert store.get(job.job_id) == job


def test_plan_reel_accepts_semantic_additions_and_persists_them(tmp_path: Path) -> None:
    source_folder = tmp_path / "sources"
    source_folder.mkdir()
    (source_folder / "clip.mp4").write_bytes(b"video")
    store = ReelJobStore(tmp_path / "jobs")
    job = store.create(source_folder, "find the reveal", _intent())
    refined = with_nodes(
        job.dag,
        (
            DAGNode(
                node_id="find-reveal",
                capability="candidate_retrieval",
                depends_on=("semantic-index",),
                request=CandidateRetrievalRequest(slot_label="reveal", query="finished reveal"),
                rationale="the requested story requires a finished reveal moment",
            ),
        ),
    )

    planned = store.plan(job.job_id, refined)

    assert planned.status == "planned"
    assert planned.dag == refined
    assert store.get(job.job_id) == planned


def test_plan_reel_rejects_mutated_baseline(tmp_path: Path) -> None:
    source_folder = tmp_path / "sources"
    source_folder.mkdir()
    (source_folder / "clip.mp4").write_bytes(b"video")
    store = ReelJobStore(tmp_path / "jobs")
    job = store.create(source_folder, "find the reveal", _intent())
    changed_source_inspection = job.dag.nodes[0].model_copy(
        update={"rationale": "changed baseline authority"}
    )
    mutated = SemanticDAG(nodes=(changed_source_inspection, *job.dag.nodes[1:]))

    with pytest.raises(ValueError, match="baseline"):
        store.plan(job.job_id, mutated)
