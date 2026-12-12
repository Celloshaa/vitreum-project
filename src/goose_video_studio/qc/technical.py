"""Focused deterministic QC for a rendered Reel/Short."""

from __future__ import annotations

import argparse
import json
import math
import re
import subprocess
from collections.abc import Mapping
from fractions import Fraction
from pathlib import Path

from goose_video_studio.contracts import QCIssue, QCReport, ReelPlan, SourceAsset
from goose_video_studio.errors import ExternalToolFailed, InvalidMedia

_BLACK_RE = re.compile(
    r"black_start:(?P<start>-?\d+(?:\.\d+)?)\s+"
    r"black_end:(?P<end>-?\d+(?:\.\d+)?)\s+"
    r"black_duration:(?P<duration>\d+(?:\.\d+)?)"
)
_INTEGRATED_RE = re.compile(r"\bI:\s*(-?inf|-?\d+(?:\.\d+)?)\s+LUFS")
_PEAK_RE = re.compile(r"\bPeak:\s*(-?inf|-?\d+(?:\.\d+)?)\s+dBFS")


def run_technical_qc(
    rendered_path: str | Path,
    plan: ReelPlan,
    *,
    sources: Mapping[str, SourceAsset] | None = None,
    allowed_black_ranges: tuple[tuple[float, float], ...] = (),
) -> QCReport:
    """Verify deterministic output facts without editorial guesswork."""
    path = Path(rendered_path).expanduser().resolve()
    if not path.is_file():
        raise InvalidMedia(f"rendered file does not exist: {path}")

    probe = _probe(path)
    video = next(
        (stream for stream in probe["streams"] if stream.get("codec_type") == "video"),
        None,
    )
    if not isinstance(video, dict):
        raise InvalidMedia("rendered file has no video stream")

    width = int(video.get("width") or 0)
    height = int(video.get("height") or 0)
    fps = _frame_rate(video)
    duration = _duration_seconds(probe, video)
    issues: list[QCIssue] = []

    if width != plan.output_width or height != plan.output_height:
        issues.append(
            QCIssue(
                severity="blocking",
                code="resolution_mismatch",
                message=(
                    f"expected {plan.output_width}x{plan.output_height}, "
                    f"got {width}x{height}"
                ),
            )
        )

    expected_duration = sum(
        (item.end_pts - item.start_pts)
        * item.time_base.numerator
        / item.time_base.denominator
        for item in plan.ranges
    )
    frame_seconds = 1.0 / fps
    if abs(duration - expected_duration) > frame_seconds:
        issues.append(
            QCIssue(
                severity="blocking",
                code="duration_mismatch",
                message=(
                    f"render duration {duration:.6f}s differs from planned "
                    f"{expected_duration:.6f}s by more than one output frame"
                ),
            )
        )

    duplicates = _duplicate_ranges(plan)
    for source_id, start_pts, end_pts in duplicates:
        issues.append(
            QCIssue(
                severity="blocking",
                code="duplicate_range",
                message=f"duplicate source range {source_id}:{start_pts}-{end_pts}",
            )
        )

    if sources is not None:
        for item in plan.ranges:
            source = sources.get(item.source_id)
            if source is None:
                issues.append(
                    QCIssue(
                        severity="blocking",
                        code="missing_provenance",
                        message=f"no SourceAsset provenance for {item.source_id}",
                    )
                )
            elif not source.path.is_file():
                issues.append(
                    QCIssue(
                        severity="blocking",
                        code="offline_source",
                        message=f"source media is offline: {source.path}",
                    )
                )

    black_ranges = _black_ranges(path, frame_seconds)
    unexpected_black = [
        span
        for span in black_ranges
        if not _covered_by_allowed_range(span, allowed_black_ranges)
    ]
    for start, end, _duration in unexpected_black:
        issues.append(
            QCIssue(
                severity="blocking",
                code="black_gap",
                message=f"unexpected black run from {start:.6f}s to {end:.6f}s",
            )
        )

    integrated_lufs, true_peak_dbfs = _audio_measurements(path, probe["streams"])
    if true_peak_dbfs is not None and true_peak_dbfs > 0.0:
        issues.append(
            QCIssue(
                severity="blocking",
                code="audio_clipping",
                message=f"true peak exceeds 0 dBFS: {true_peak_dbfs:.2f} dBFS",
            )
        )

    measurements: dict[str, float | int | str | bool] = {
        "width": width,
        "height": height,
        "fps": fps,
        "duration_seconds": duration,
        "planned_duration_seconds": expected_duration,
        "black_run_count": len(black_ranges),
        "unexpected_black_run_count": len(unexpected_black),
        "duplicate_range_count": len(duplicates),
    }
    if integrated_lufs is not None:
        measurements["integrated_lufs"] = integrated_lufs
    if true_peak_dbfs is not None:
        measurements["true_peak_dbfs"] = true_peak_dbfs

    return QCReport(
        passed=not any(issue.severity == "blocking" for issue in issues),
        issues=tuple(issues),
        measurements=measurements,
    )


def _probe(path: Path) -> dict[str, object]:
    completed = _run(
        [
            "ffprobe",
            "-v",
            "error",
            "-show_streams",
            "-show_format",
            "-of",
            "json",
            str(path),
        ]
    )
    try:
        payload = json.loads(completed.stdout)
    except json.JSONDecodeError as exc:
        raise ExternalToolFailed("ffprobe returned invalid JSON") from exc
    if not isinstance(payload, dict) or not isinstance(payload.get("streams"), list):
        raise InvalidMedia("ffprobe returned no usable streams")
    return payload


def _frame_rate(video: dict[str, object]) -> float:
    raw = str(video.get("avg_frame_rate") or video.get("r_frame_rate") or "0/1")
    try:
        value = float(Fraction(raw))
    except (ValueError, ZeroDivisionError) as exc:
        raise InvalidMedia(f"invalid output frame rate: {raw!r}") from exc
    if value <= 0:
        raise InvalidMedia(f"invalid output frame rate: {raw!r}")
    return value


def _duration_seconds(probe: dict[str, object], video: dict[str, object]) -> float:
    format_data = probe.get("format")
    raw = video.get("duration")
    if raw is None and isinstance(format_data, dict):
        raw = format_data.get("duration")
    try:
        value = float(raw)
    except (TypeError, ValueError) as exc:
        raise InvalidMedia("rendered file has no usable duration") from exc
    if value <= 0:
        raise InvalidMedia("render duration must be positive")
    return value


def _duplicate_ranges(plan: ReelPlan) -> list[tuple[str, int, int]]:
    seen: set[tuple[str, int, int, int, int]] = set()
    duplicates: list[tuple[str, int, int]] = []
    for item in plan.ranges:
        key = (
            item.source_id,
            item.start_pts,
            item.end_pts,
            item.time_base.numerator,
            item.time_base.denominator,
        )
        if key in seen:
            duplicates.append((item.source_id, item.start_pts, item.end_pts))
        seen.add(key)
    return duplicates


def _black_ranges(path: Path, frame_seconds: float) -> list[tuple[float, float, float]]:
    completed = _run(
        [
            "ffmpeg",
            "-hide_banner",
            "-nostats",
            "-i",
            str(path),
            "-vf",
            f"blackdetect=d={frame_seconds:.9f}",
            "-an",
            "-f",
            "null",
            "-",
        ],
        check=False,
    )
    if completed.returncode != 0:
        raise ExternalToolFailed(completed.stderr.strip() or "ffmpeg blackdetect failed")
    return [
        (
            float(match.group("start")),
            float(match.group("end")),
            float(match.group("duration")),
        )
        for match in _BLACK_RE.finditer(completed.stderr)
    ]


def _covered_by_allowed_range(
    black: tuple[float, float, float],
    allowed: tuple[tuple[float, float], ...],
) -> bool:
    start, end, _duration = black
    return any(
        start >= allowed_start and end <= allowed_end
        for allowed_start, allowed_end in allowed
    )


def _audio_measurements(
    path: Path,
    streams: list[object],
) -> tuple[float | None, float | None]:
    if not any(
        isinstance(stream, dict) and stream.get("codec_type") == "audio"
        for stream in streams
    ):
        return None, None
    completed = _run(
        [
            "ffmpeg",
            "-hide_banner",
            "-nostats",
            "-i",
            str(path),
            "-af",
            "ebur128=peak=true",
            "-f",
            "null",
            "-",
        ],
        check=False,
    )
    if completed.returncode != 0:
        raise ExternalToolFailed(completed.stderr.strip() or "ffmpeg loudness analysis failed")
    integrated = _last_finite(_INTEGRATED_RE, completed.stderr)
    peak = _last_finite(_PEAK_RE, completed.stderr)
    return integrated, peak


def _last_finite(pattern: re.Pattern[str], text: str) -> float | None:
    matches = pattern.findall(text)
    for raw in reversed(matches):
        try:
            value = float(raw)
        except ValueError:
            continue
        if math.isfinite(value):
            return value
    return None


def _run(
    command: list[str],
    *,
    check: bool = True,
) -> subprocess.CompletedProcess[str]:
    try:
        return subprocess.run(command, capture_output=True, text=True, check=check)
    except FileNotFoundError as exc:
        raise ExternalToolFailed(f"required executable was not found: {command[0]}") from exc
    except subprocess.CalledProcessError as exc:
        raise ExternalToolFailed(exc.stderr.strip() or f"{command[0]} failed") from exc


def main() -> None:
    parser = argparse.ArgumentParser(description="Run deterministic Goose Video Studio QC")
    parser.add_argument("--render", required=True, type=Path)
    parser.add_argument("--plan", required=True, type=Path)
    parser.add_argument("--sources", type=Path)
    args = parser.parse_args()

    plan = ReelPlan.model_validate_json(args.plan.read_text(encoding="utf-8"))
    sources: dict[str, SourceAsset] | None = None
    if args.sources is not None:
        raw_sources = json.loads(args.sources.read_text(encoding="utf-8"))
        if not isinstance(raw_sources, list):
            raise InvalidMedia("sources JSON must be an array of SourceAsset objects")
        parsed = [SourceAsset.model_validate(item) for item in raw_sources]
        sources = {source.source_id: source for source in parsed}

    report = run_technical_qc(args.render, plan, sources=sources)
    print(report.model_dump_json())
    if not report.passed:
        raise SystemExit(2)


if __name__ == "__main__":
    main()
