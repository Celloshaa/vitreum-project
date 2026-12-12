"""Candidate-only clip packaging with exact original timeline mapping."""

from __future__ import annotations

import hashlib
import subprocess
from dataclasses import dataclass, replace
from pathlib import Path

from goose_video_studio.contracts import (
    CandidateBundle,
    CandidateWindow,
    MomentHit,
    SourceAsset,
    TimeMap,
)
from goose_video_studio.errors import ExternalToolFailed
from goose_video_studio.retrieval.index import VisualIndex
from goose_video_studio.retrieval.quality import DOVERRanker, QualityScore


@dataclass(frozen=True)
class _Candidate:
    window: CandidateWindow
    semantic_score: float
    hit_ids: tuple[str, ...]


def _candidate_id(source_id: str, slot_label: str, start_pts: int, end_pts: int) -> str:
    payload = f"{source_id}\0{slot_label}\0{start_pts}\0{end_pts}".encode()
    return f"candidate-{hashlib.sha256(payload).hexdigest()[:20]}"


def _bundle_id(candidate_ids: list[str]) -> str:
    payload = "\0".join(candidate_ids).encode()
    return f"bundle-{hashlib.sha256(payload).hexdigest()[:20]}"


class CandidateBundler:
    def __init__(self, index: VisualIndex, cache_dir: Path, ranker: DOVERRanker) -> None:
        self.index = index
        self.cache_dir = cache_dir
        self.ranker = ranker

    def build(self, hits: list[MomentHit]) -> CandidateBundle:
        if not hits:
            return CandidateBundle(bundle_id="bundle-empty", windows=(), time_maps=())

        slot_order = list(dict.fromkeys(hit.slot_label for hit in hits))
        candidates = self._natural_candidates(hits)
        clips: dict[str, Path] = {}
        maps: dict[str, TimeMap] = {}
        materialized: list[_Candidate] = []
        for candidate in candidates:
            source = self._required_source(candidate.window.source_id)
            clip_path = self._clip_path(candidate.window)
            _extract_candidate_clip(
                source,
                candidate.window.start_pts,
                candidate.window.end_pts,
                clip_path,
            )
            window = candidate.window.model_copy(update={"proxy_path": clip_path})
            materialized.append(replace(candidate, window=window))
            clips[window.candidate_id] = clip_path
            maps[window.candidate_id] = TimeMap(
                candidate_id=window.candidate_id,
                source_id=window.source_id,
                start_pts=window.start_pts,
                end_pts=window.end_pts,
                time_base=window.time_base,
                proxy_start_seconds=0.0,
                proxy_end_seconds=(
                    (window.end_pts - window.start_pts)
                    * window.time_base.numerator
                    / window.time_base.denominator
                ),
            )

        quality_targets = self._quality_targets(materialized)
        scores: dict[str, QualityScore] = {}
        if quality_targets:
            try:
                scores = self.ranker.score(
                    {candidate_id: clips[candidate_id] for candidate_id in quality_targets}
                )
            finally:
                unload = getattr(self.ranker, "unload", None)
                if callable(unload) and getattr(self.ranker, "_bootstrapped", False):
                    unload()

        ordered = self._slot_coverage_order(materialized, scores, slot_order)
        windows = tuple(candidate.window for candidate in ordered)
        time_maps = tuple(maps[window.candidate_id] for window in windows)
        return CandidateBundle(
            bundle_id=_bundle_id([window.candidate_id for window in windows]),
            windows=windows,
            time_maps=time_maps,
        )

    def _natural_candidates(self, hits: list[MomentHit]) -> list[_Candidate]:
        expanded = [self._expand_hit(hit) for hit in hits]
        expanded.sort(
            key=lambda item: (
                item.window.source_id,
                item.window.slot_label,
                item.window.start_pts,
                item.window.end_pts,
            )
        )
        merged: list[_Candidate] = []
        for candidate in expanded:
            if merged and self._overlaps(merged[-1].window, candidate.window):
                left = merged[-1]
                start_pts = min(left.window.start_pts, candidate.window.start_pts)
                end_pts = max(left.window.end_pts, candidate.window.end_pts)
                candidate_id = _candidate_id(
                    left.window.source_id,
                    left.window.slot_label,
                    start_pts,
                    end_pts,
                )
                merged[-1] = _Candidate(
                    window=CandidateWindow(
                        candidate_id=candidate_id,
                        source_id=left.window.source_id,
                        slot_label=left.window.slot_label,
                        start_pts=start_pts,
                        end_pts=end_pts,
                        time_base=left.window.time_base,
                    ),
                    semantic_score=max(left.semantic_score, candidate.semantic_score),
                    hit_ids=tuple(dict.fromkeys((*left.hit_ids, *candidate.hit_ids))),
                )
            else:
                merged.append(candidate)
        return merged

    def _expand_hit(self, hit: MomentHit) -> _Candidate:
        source = self._required_source(hit.source_id)
        if source.time_base != hit.time_base:
            raise ValueError("retrieval hit time base does not match indexed source")
        overlapping_shots = [
            shot
            for shot in self.index.get_shots(hit.source_id)
            if shot.start_pts < hit.end_pts and hit.start_pts < shot.end_pts
        ]
        start_pts = min([hit.start_pts, *(shot.start_pts for shot in overlapping_shots)])
        end_pts = max([hit.end_pts, *(shot.end_pts for shot in overlapping_shots)])
        source_end = source.start_pts + source.duration_pts
        start_pts = max(source.start_pts, start_pts)
        end_pts = min(source_end, end_pts)
        candidate_id = _candidate_id(hit.source_id, hit.slot_label, start_pts, end_pts)
        return _Candidate(
            window=CandidateWindow(
                candidate_id=candidate_id,
                source_id=hit.source_id,
                slot_label=hit.slot_label,
                start_pts=start_pts,
                end_pts=end_pts,
                time_base=hit.time_base,
            ),
            semantic_score=hit.semantic_score,
            hit_ids=(hit.hit_id,),
        )

    @staticmethod
    def _overlaps(left: CandidateWindow, right: CandidateWindow) -> bool:
        return (
            left.source_id == right.source_id
            and left.slot_label == right.slot_label
            and left.start_pts < right.end_pts
            and right.start_pts < left.end_pts
        )

    @staticmethod
    def _quality_targets(candidates: list[_Candidate]) -> set[str]:
        by_slot: dict[str, list[_Candidate]] = {}
        for candidate in candidates:
            by_slot.setdefault(candidate.window.slot_label, []).append(candidate)
        return {
            candidate.window.candidate_id
            for slot_candidates in by_slot.values()
            if len(slot_candidates) > 1
            for candidate in slot_candidates
        }

    @staticmethod
    def _slot_coverage_order(
        candidates: list[_Candidate],
        scores: dict[str, QualityScore],
        slot_order: list[str],
    ) -> list[_Candidate]:
        by_slot: dict[str, list[_Candidate]] = {slot: [] for slot in slot_order}
        for candidate in candidates:
            by_slot[candidate.window.slot_label].append(candidate)

        def rank_key(candidate: _Candidate) -> tuple[float, float]:
            quality = scores.get(candidate.window.candidate_id)
            return (
                quality.fused if quality is not None else float("-inf"),
                candidate.semantic_score,
            )

        for slot_candidates in by_slot.values():
            slot_candidates.sort(key=rank_key, reverse=True)

        heads = [by_slot[slot].pop(0) for slot in slot_order if by_slot[slot]]
        alternatives = [candidate for slot in slot_order for candidate in by_slot[slot]]
        alternatives.sort(key=rank_key, reverse=True)
        return [*heads, *alternatives]

    def _required_source(self, source_id: str) -> SourceAsset:
        source = self.index.get_source(source_id)
        if source is None:
            raise KeyError(f"unknown source: {source_id}")
        return source

    def _clip_path(self, window: CandidateWindow) -> Path:
        return self.cache_dir / "candidates" / f"{window.candidate_id}.mp4"


def _extract_candidate_clip(
    source: SourceAsset,
    start_pts: int,
    end_pts: int,
    destination: Path,
) -> Path:
    if destination.is_file() and destination.stat().st_size > 0:
        return destination
    if start_pts < source.start_pts or end_pts > source.start_pts + source.duration_pts:
        raise ValueError("candidate interval is outside source bounds")
    if end_pts <= start_pts:
        raise ValueError("candidate interval is empty")
    destination.parent.mkdir(parents=True, exist_ok=True)
    tick_seconds = source.time_base.numerator / source.time_base.denominator
    start_seconds = (start_pts - source.start_pts) * tick_seconds
    duration_seconds = (end_pts - start_pts) * tick_seconds
    command = [
        "ffmpeg",
        "-v",
        "error",
        "-y",
        "-ss",
        f"{start_seconds:.9f}",
        "-i",
        str(source.path),
        "-t",
        f"{duration_seconds:.9f}",
        "-map",
        "0:v:0",
        "-map",
        "0:a:0?",
        "-c:v",
        "libx264",
        "-preset",
        "veryfast",
        "-crf",
        "18",
        "-pix_fmt",
        "yuv420p",
        "-c:a",
        "aac",
        "-fps_mode",
        "passthrough",
        str(destination),
    ]
    try:
        subprocess.run(command, check=True, capture_output=True, text=True)
    except FileNotFoundError as exc:
        raise ExternalToolFailed("ffmpeg is required but was not found") from exc
    except subprocess.CalledProcessError as exc:
        destination.unlink(missing_ok=True)
        raise ExternalToolFailed(exc.stderr.strip() or "candidate clip extraction failed") from exc
    return destination
