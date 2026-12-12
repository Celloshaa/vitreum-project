"""Coverage-driven sampling from source timing plus explicit local refinement."""

from __future__ import annotations

from dataclasses import dataclass

from goose_video_studio.contracts import Shot, TimeBase


@dataclass(frozen=True)
class DenseRange:
    start_seconds: float
    end_seconds: float
    interval_seconds: float

    def __post_init__(self) -> None:
        if self.start_seconds < 0 or self.end_seconds <= self.start_seconds:
            raise ValueError("dense range must be positive and ordered")
        if self.interval_seconds <= 0:
            raise ValueError("dense interval must be positive")


def pts_to_seconds(pts: int, time_base: TimeBase) -> float:
    return pts * time_base.numerator / time_base.denominator


def dense_targets(dense: DenseRange) -> list[float]:
    values: list[float] = []
    value = dense.start_seconds
    while value < dense.end_seconds:
        values.append(value)
        value += dense.interval_seconds
    return values


def coverage_targets(
    shots: list[Shot],
    keyframe_pts: list[int],
    *,
    dense_ranges: tuple[DenseRange, ...] = (),
) -> list[float]:
    """Return source-derived baseline targets plus explicitly requested dense ranges.

    Baseline density is taken from the media's own keyframe cadence instead of a
    product-wide FPS/seconds constant. Every detected shot also gets a center
    target so short shots cannot disappear between keyframes.
    """
    if not shots:
        return []
    time_base = shots[0].time_base
    targets = {pts_to_seconds(pts, time_base) for pts in keyframe_pts}
    for shot in shots:
        center_pts = shot.start_pts + (shot.end_pts - shot.start_pts) // 2
        targets.add(pts_to_seconds(center_pts, shot.time_base))
    for dense in dense_ranges:
        targets.update(dense_targets(dense))
    return sorted(targets)
