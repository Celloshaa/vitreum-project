"""Write-free multi-customer Community scheduler simulation."""

from __future__ import annotations

import argparse
import json
from collections import Counter, defaultdict
from datetime import UTC, datetime, timedelta
from pathlib import Path

from .coach import SimulatedCommunityCoach
from .contracts import (
    CommunityAction,
    CustomerExecutionBinding,
    DryRunEvent,
    DryRunReport,
    RealPublicFixture,
)
from .scheduler import SQLiteCommunityScheduler


_ACTION_SECONDS = {
    CommunityAction.LIKE: 5,
    CommunityAction.FOLLOW: 7,
    CommunityAction.COMMENT: 12,
}
_PROFILE_SWITCH_SECONDS = 10


def load_real_public_fixture(path: str | Path) -> RealPublicFixture:
    return RealPublicFixture.model_validate_json(Path(path).read_text(encoding="utf-8"))


def build_fixture_plans(
    fixture: RealPublicFixture,
    *,
    cycle_start: datetime,
) -> list:
    states = {state.customer_id: state for state in fixture.customer_states}
    coach = SimulatedCommunityCoach()
    return [
        coach.plan_customer(
            profile,
            states[profile.customer_id],
            fixture.evidence,
            cycle_start=cycle_start,
        )
        for profile in fixture.customers
    ]


def run_scheduler_dry_run(
    fixture: RealPublicFixture,
    scheduler_path: str | Path,
    *,
    cycle_start: datetime,
    worker_id: str = "community-dry-run",
) -> DryRunReport:
    if cycle_start.tzinfo is None:
        raise ValueError("cycle_start must be timezone-aware")

    scheduler = SQLiteCommunityScheduler(scheduler_path)
    plans = build_fixture_plans(fixture, cycle_start=cycle_start)
    bindings = {binding.customer_id: binding for binding in fixture.bindings}

    queued: list[tuple] = []
    for plan in plans:
        binding = bindings[plan.customer_id]
        queued.extend((directive, binding) for directive in plan.directives)
    scheduler.enqueue_many(queued, now=cycle_start)

    current = cycle_start.astimezone(UTC)
    active_binding: CustomerExecutionBinding | None = None
    events: list[DryRunEvent] = []
    switch_count = 0
    simulated_active_seconds = 0
    completed_count = 0
    action_counts: Counter[str] = Counter()
    customer_action_counts: dict[str, Counter[str]] = defaultdict(Counter)

    while True:
        claimed = scheduler.claim_next(
            worker_id,
            now=current,
            lease_seconds=300,
        )
        if claimed is None:
            next_at = scheduler.next_queued_time()
            if next_at is not None and next_at > current:
                current = next_at
                continue
            break

        binding = claimed.binding
        if (
            active_binding is None
            or active_binding.profile_id != binding.profile_id
            or active_binding.route_id != binding.route_id
        ):
            switch_count += 1
            events.append(
                DryRunEvent(
                    at=current,
                    event="PROFILE_ROUTE_SWITCH",
                    customer_id=binding.customer_id,
                    profile_id=binding.profile_id,
                    route_id=binding.route_id,
                    simulated_seconds=_PROFILE_SWITCH_SECONDS,
                    detail="infrastructure simulation only; not an Instagram safety delay",
                )
            )
            current += timedelta(seconds=_PROFILE_SWITCH_SECONDS)
            simulated_active_seconds += _PROFILE_SWITCH_SECONDS
            active_binding = binding

        action_seconds = _ACTION_SECONDS[claimed.directive.action]
        events.append(
            DryRunEvent(
                at=current,
                event="DRY_RUN_ACTION",
                customer_id=claimed.directive.customer_id,
                directive_id=claimed.directive.directive_id,
                action=claimed.directive.action,
                profile_id=binding.profile_id,
                route_id=binding.route_id,
                simulated_seconds=action_seconds,
                detail="write suppressed; directive consumed by deterministic dry-run executor",
            )
        )
        current += timedelta(seconds=action_seconds)
        simulated_active_seconds += action_seconds
        completed_count += 1
        action_counts[claimed.directive.action.value] += 1
        customer_action_counts[claimed.directive.customer_id][
            claimed.directive.action.value
        ] += 1

        scheduler.complete(
            claimed.directive.directive_id,
            worker_id,
            claimed.lease_token,
            result={"dry_run": True, "write_performed": False},
            now=current,
        )

    scheduler.release_runtime(worker_id)
    counts = scheduler.status_counts()
    return DryRunReport(
        started_at=cycle_start,
        finished_at=current,
        customer_count=len(fixture.customers),
        directive_count=sum(len(plan.directives) for plan in plans),
        completed_count=completed_count,
        expired_count=counts.get("EXPIRED", 0),
        switch_count=switch_count,
        max_parallel_runtime=1,
        simulated_active_seconds=simulated_active_seconds,
        action_counts=dict(action_counts),
        customer_action_counts={
            customer_id: dict(counts)
            for customer_id, counts in customer_action_counts.items()
        },
        events=events,
    )


def _parse_time(raw: str | None) -> datetime:
    if raw:
        value = datetime.fromisoformat(raw.replace("Z", "+00:00"))
        if value.tzinfo is None:
            raise ValueError("--cycle-start must include a timezone")
        return value
    return datetime.now(UTC)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fixture", type=Path)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--cycle-start")
    args = parser.parse_args()

    fixture = load_real_public_fixture(args.fixture)
    report = run_scheduler_dry_run(
        fixture,
        args.db,
        cycle_start=_parse_time(args.cycle_start),
    )
    rendered = report.model_dump_json(indent=2)
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(rendered + "\n", encoding="utf-8")
    print(rendered)


if __name__ == "__main__":
    main()
