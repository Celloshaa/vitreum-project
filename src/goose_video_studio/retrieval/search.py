"""Local semantic/transcript retrieval over persisted Video Studio evidence."""

from __future__ import annotations

import hashlib
import re
from collections import defaultdict
from pathlib import Path

import numpy as np

from goose_video_studio.contracts import MomentHit, MomentQuery, Shot, SourceAsset, TemporalSample
from goose_video_studio.errors import ModelOutputInvalid
from goose_video_studio.retrieval.embed import SigLIP2Embedder
from goose_video_studio.retrieval.index import VisualIndex


def _hit_id(source_id: str, slot_label: str, start_pts: int, end_pts: int) -> str:
    payload = f"{source_id}\0{slot_label}\0{start_pts}\0{end_pts}".encode()
    return f"hit-{hashlib.sha256(payload).hexdigest()[:20]}"


def _fts_query(text: str) -> str | None:
    tokens = [token for token in re.findall(r"\w+", text, flags=re.UNICODE) if token != "_"]
    if not tokens:
        return None
    return " OR ".join(f'"{token.replace(chr(34), chr(34) * 2)}"' for token in tokens)


def _overlaps(left: MomentHit, right: MomentHit) -> bool:
    return (
        left.source_id == right.source_id
        and left.slot_label == right.slot_label
        and left.start_pts < right.end_pts
        and right.start_pts < left.end_pts
    )


def _max_optional(left: float | None, right: float | None) -> float | None:
    values = [value for value in (left, right) if value is not None]
    return max(values) if values else None


def _merge_hits(left: MomentHit, right: MomentHit) -> MomentHit:
    if left.time_base != right.time_base:
        raise ModelOutputInvalid("overlapping retrieval hits disagree on source time base")
    start_pts = min(left.start_pts, right.start_pts)
    end_pts = max(left.end_pts, right.end_pts)
    return MomentHit(
        hit_id=_hit_id(left.source_id, left.slot_label, start_pts, end_pts),
        source_id=left.source_id,
        slot_label=left.slot_label,
        start_pts=start_pts,
        end_pts=end_pts,
        time_base=left.time_base,
        semantic_score=max(left.semantic_score, right.semantic_score),
        face_score=_max_optional(left.face_score, right.face_score),
        transcript_score=_max_optional(left.transcript_score, right.transcript_score),
        evidence=tuple(dict.fromkeys((*left.evidence, *right.evidence))),
    )


def _merge_overlapping_hits(hits: list[MomentHit]) -> list[MomentHit]:
    ordered = sorted(
        hits,
        key=lambda hit: (hit.source_id, hit.slot_label, hit.start_pts, hit.end_pts),
    )
    merged: list[MomentHit] = []
    for hit in ordered:
        if merged and _overlaps(merged[-1], hit):
            merged[-1] = _merge_hits(merged[-1], hit)
        else:
            merged.append(hit)
    return merged


def _coverage_order(hits: list[MomentHit]) -> list[MomentHit]:
    """Keep one top hit per source before source-local alternatives."""
    by_source: dict[str, list[MomentHit]] = defaultdict(list)
    for hit in hits:
        by_source[hit.source_id].append(hit)
    for source_hits in by_source.values():
        source_hits.sort(key=lambda hit: hit.semantic_score, reverse=True)

    heads = [source_hits[0] for source_hits in by_source.values() if source_hits]
    heads.sort(key=lambda hit: hit.semantic_score, reverse=True)
    head_ids = {hit.hit_id for hit in heads}
    rest = [hit for hit in hits if hit.hit_id not in head_ids]
    rest.sort(key=lambda hit: hit.semantic_score, reverse=True)
    return [*heads, *rest]


class MomentSearcher:
    def __init__(self, index: VisualIndex, embedder: SigLIP2Embedder) -> None:
        self.index = index
        self.embedder = embedder

    def search(self, query: MomentQuery) -> list[MomentHit]:
        sources = self._sources()
        if not sources:
            return []

        hits: list[MomentHit] = []
        if self._has_visual_evidence():
            query_vector = self.embedder.encode_texts((query.query_text,))[0]
            try:
                hits.extend(self._visual_hits(query, query_vector, sources))
            finally:
                unload = getattr(self.embedder, "unload", None)
                if callable(unload) and getattr(self.embedder, "_bootstrapped", False):
                    unload()

        if query.transcript_relevant:
            hits.extend(self._transcript_hits(query, sources))

        merged = _merge_overlapping_hits(hits)
        ordered = _coverage_order(merged)
        if query.max_hits is not None:
            return ordered[: query.max_hits]
        return ordered

    def _sources(self) -> dict[str, SourceAsset]:
        with self.index._connect() as connection:
            rows = connection.execute(
                "SELECT source_id, payload_json FROM sources ORDER BY rowid"
            ).fetchall()
        return {
            str(row["source_id"]): SourceAsset.model_validate_json(row["payload_json"])
            for row in rows
        }

    def _has_visual_evidence(self) -> bool:
        with self.index._connect() as connection:
            row = connection.execute("SELECT 1 FROM samples LIMIT 1").fetchone()
        return row is not None

    def _visual_hits(
        self,
        query: MomentQuery,
        query_vector: np.ndarray,
        sources: dict[str, SourceAsset],
    ) -> list[MomentHit]:
        if query_vector.ndim != 1:
            raise ModelOutputInvalid("SigLIP2 query embedding must be rank 1")
        hits: list[MomentHit] = []
        for source in sources.values():
            hits.extend(self._source_visual_hits(query, query_vector, source))
        return hits

    def _source_visual_hits(
        self,
        query: MomentQuery,
        query_vector: np.ndarray,
        source: SourceAsset,
    ) -> list[MomentHit]:
        with self.index._connect() as connection:
            sample_rows = connection.execute(
                """
                SELECT sample_id, frame_embedding_row, payload_json
                FROM samples
                WHERE source_id = ?
                ORDER BY pts
                """,
                (source.source_id,),
            ).fetchall()
            face_rows = connection.execute(
                """
                SELECT sample_id, face_embedding_row
                FROM faces
                WHERE source_id = ?
                """,
                (source.source_id,),
            ).fetchall()

        if not sample_rows:
            return []
        source_cache = self.index.cache_dir / source.content_hash
        frame_matrix = self._load_matrix(source_cache / "frame_embeddings.npy")
        face_matrix = (
            self._load_matrix(source_cache / "face_embeddings.npy")
            if query.face_centric and face_rows
            else None
        )
        if frame_matrix.shape[1] != query_vector.shape[0]:
            raise ModelOutputInvalid("SigLIP2 frame/query embedding dimensions differ")

        face_scores: dict[str, float] = {}
        if face_matrix is not None:
            if face_matrix.shape[1] != query_vector.shape[0]:
                raise ModelOutputInvalid("SigLIP2 face/query embedding dimensions differ")
            for row in face_rows:
                matrix_row = int(row["face_embedding_row"])
                if matrix_row < 0 or matrix_row >= face_matrix.shape[0]:
                    raise ModelOutputInvalid("face embedding row is outside persisted matrix")
                score = float(face_matrix[matrix_row] @ query_vector)
                sample_id = str(row["sample_id"])
                face_scores[sample_id] = max(face_scores.get(sample_id, -np.inf), score)

        shots = {shot.shot_id: shot for shot in self.index.get_shots(source.source_id)}
        hits: list[MomentHit] = []
        for row in sample_rows:
            sample = TemporalSample.model_validate_json(row["payload_json"])
            matrix_row = int(row["frame_embedding_row"])
            if matrix_row < 0 or matrix_row >= frame_matrix.shape[0]:
                raise ModelOutputInvalid("frame embedding row is outside persisted matrix")
            frame_score = float(frame_matrix[matrix_row] @ query_vector)
            face_score = face_scores.get(sample.sample_id) if query.face_centric else None
            semantic_score = (
                (frame_score + face_score) / 2.0 if face_score is not None else frame_score
            )
            start_pts, end_pts = self._sample_range(source, sample, shots)
            evidence = ["siglip-frame"]
            if face_score is not None:
                evidence.append("siglip-face")
            hits.append(
                MomentHit(
                    hit_id=_hit_id(source.source_id, query.slot_label, start_pts, end_pts),
                    source_id=source.source_id,
                    slot_label=query.slot_label,
                    start_pts=start_pts,
                    end_pts=end_pts,
                    time_base=source.time_base,
                    semantic_score=semantic_score,
                    face_score=face_score,
                    evidence=tuple(evidence),
                )
            )
        return hits

    @staticmethod
    def _load_matrix(path: Path) -> np.ndarray:
        if not path.is_file():
            raise ModelOutputInvalid(f"persisted embedding matrix is missing: {path}")
        matrix = np.load(path, allow_pickle=False)
        if matrix.ndim != 2 or not np.isfinite(matrix).all():
            raise ModelOutputInvalid(f"persisted embedding matrix is invalid: {path}")
        return matrix.astype(np.float32, copy=False)

    @staticmethod
    def _sample_range(
        source: SourceAsset,
        sample: TemporalSample,
        shots: dict[str, Shot],
    ) -> tuple[int, int]:
        shot = shots.get(sample.shot_id) if sample.shot_id else None
        if shot is not None:
            return shot.start_pts, shot.end_pts
        source_end = source.start_pts + source.duration_pts
        start_pts = min(max(sample.pts, source.start_pts), source_end - 1)
        return start_pts, start_pts + 1

    def _transcript_hits(
        self,
        query: MomentQuery,
        sources: dict[str, SourceAsset],
    ) -> list[MomentHit]:
        match = _fts_query(query.query_text)
        if match is None:
            return []
        with self.index._connect() as connection:
            rows = connection.execute(
                """
                SELECT source_id, start_pts, end_pts, bm25(transcript_fts) AS rank
                FROM transcript_fts
                WHERE transcript_fts MATCH ?
                ORDER BY rank, rowid
                """,
                (match,),
            ).fetchall()

        hits: list[MomentHit] = []
        for position, row in enumerate(rows):
            source_id = str(row["source_id"])
            source = sources.get(source_id)
            if source is None:
                continue
            start_pts = int(row["start_pts"])
            end_pts = int(row["end_pts"])
            transcript_score = 1.0 / (position + 1.0)
            hits.append(
                MomentHit(
                    hit_id=_hit_id(source_id, query.slot_label, start_pts, end_pts),
                    source_id=source_id,
                    slot_label=query.slot_label,
                    start_pts=start_pts,
                    end_pts=end_pts,
                    time_base=source.time_base,
                    semantic_score=transcript_score,
                    transcript_score=transcript_score,
                    evidence=("transcript",),
                )
            )
        return hits
