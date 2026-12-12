"""Build exact UTF-8 SRT captions from selected source ranges."""

from __future__ import annotations

import argparse
from fractions import Fraction
from pathlib import Path

from goose_video_studio.contracts import ReelPlan


def write_caption_srt(plan: ReelPlan, destination: str | Path) -> Path:
    """Write caption evidence onto the final timeline without re-transcribing."""
    cues: list[tuple[Fraction, Fraction, str]] = []
    timeline_start = Fraction(0)

    for refined in plan.ranges:
        ticks_to_seconds = Fraction(
            refined.time_base.numerator,
            refined.time_base.denominator,
        )
        for segment in refined.captions:
            start_pts = max(segment.start_pts, refined.start_pts)
            end_pts = min(segment.end_pts, refined.end_pts)
            if end_pts <= start_pts:
                continue
            start = timeline_start + (start_pts - refined.start_pts) * ticks_to_seconds
            end = timeline_start + (end_pts - refined.start_pts) * ticks_to_seconds
            cues.append((start, end, segment.text))

        timeline_start += (
            refined.end_pts - refined.start_pts
        ) * ticks_to_seconds

    destination_path = Path(destination)
    destination_path.parent.mkdir(parents=True, exist_ok=True)
    lines: list[str] = []
    for index, (start, end, text) in enumerate(cues, start=1):
        lines.extend(
            [
                str(index),
                f"{_srt_timestamp(start)} --> {_srt_timestamp(end)}",
                text,
                "",
            ]
        )
    destination_path.write_text("\n".join(lines), encoding="utf-8")
    return destination_path


def _srt_timestamp(seconds: Fraction) -> str:
    milliseconds = round(seconds * 1000)
    hours, remainder = divmod(milliseconds, 3_600_000)
    minutes, remainder = divmod(remainder, 60_000)
    whole_seconds, milliseconds = divmod(remainder, 1000)
    return f"{hours:02d}:{minutes:02d}:{whole_seconds:02d},{milliseconds:03d}"


def main() -> None:
    parser = argparse.ArgumentParser(description="Write ReelPlan caption evidence as UTF-8 SRT")
    parser.add_argument("--plan", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()

    plan = ReelPlan.model_validate_json(args.plan.read_text(encoding="utf-8"))
    output = write_caption_srt(plan, args.output)
    print(output)


if __name__ == "__main__":
    main()
