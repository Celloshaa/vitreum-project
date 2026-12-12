"""Progress-aware correction loop for low-resolution editorial review."""

from __future__ import annotations

from collections.abc import Callable
from pathlib import Path

from goose_video_studio.contracts import QCIssue, QCReport
from goose_video_studio.errors import ExternalToolFailed

RenderReview = Callable[[], Path]
Review = Callable[[Path], QCReport]
Correct = Callable[[tuple[QCIssue, ...]], None]


def correct_blocking_review(
    render_review: RenderReview,
    review: Review,
    correct: Correct,
) -> QCReport:
    """Correct blockers while evidence changes; fail on the same unresolved defect.

    There is intentionally no pass counter. A new/changed blocker is actionable;
    seeing the exact same blocking signature after applying its correction means
    that correction made no observable progress and the loop terminates.
    """
    previous_signature: tuple[tuple[str, str], ...] | None = None

    while True:
        preview = render_review()
        report = review(preview)
        blockers = tuple(issue for issue in report.issues if issue.severity == "blocking")
        if not blockers:
            return report

        signature = tuple(sorted((issue.code, issue.message) for issue in blockers))
        if previous_signature is not None and signature == previous_signature:
            raise ExternalToolFailed(
                "blocking editorial review made no progress: "
                + "; ".join(f"{code}: {message}" for code, message in signature)
            )
        previous_signature = signature
        correct(blockers)
