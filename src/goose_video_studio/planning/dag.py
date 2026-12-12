"""Minimal constructors for the evolving semantic Reel DAG."""

from __future__ import annotations

from collections.abc import Iterable

from goose_video_studio.contracts import (
    DAGNode,
    SemanticDAG,
    SemanticIndexRequest,
    ShotStructureRequest,
    SourceInspectionRequest,
)


def initial_evidence_dag(source_ids: Iterable[str]) -> SemanticDAG:
    """Create the three baseline evidence nodes required by every multi-source Reel."""
    ids = tuple(source_ids)
    if not ids:
        raise ValueError("at least one source_id is required")
    if len(set(ids)) != len(ids):
        raise ValueError("source_id values must be unique")
    return SemanticDAG(
        nodes=(
            DAGNode(
                node_id="source-inspection",
                capability="source_inspection",
                request=SourceInspectionRequest(source_ids=ids),
                rationale="authoritative source timing and media facts are required downstream",
            ),
            DAGNode(
                node_id="shot-structure",
                capability="shot_structure",
                depends_on=("source-inspection",),
                request=ShotStructureRequest(source_ids=ids),
                rationale="structural shot boundaries define coverage units for retrieval",
            ),
            DAGNode(
                node_id="semantic-index",
                capability="semantic_index",
                depends_on=("source-inspection", "shot-structure"),
                request=SemanticIndexRequest(source_ids=ids),
                rationale="searchable footage evidence is required to discover story moments",
            ),
        )
    )


def with_nodes(current: SemanticDAG, additions: Iterable[DAGNode]) -> SemanticDAG:
    """Return the refined current DAG while preserving already-planned nodes unchanged."""
    new_nodes = tuple(additions)
    if not new_nodes:
        return current
    existing = {node.node_id for node in current.nodes}
    duplicate = existing.intersection(node.node_id for node in new_nodes)
    if duplicate:
        raise ValueError(f"refinement cannot replace existing nodes: {sorted(duplicate)}")
    return SemanticDAG(nodes=(*current.nodes, *new_nodes))
