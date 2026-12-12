from __future__ import annotations

import tempfile
import unittest
from collections import Counter
from datetime import UTC, datetime, timedelta
from pathlib import Path

from goose_video_studio.vitreum_community import (
    CandidateClass,
    CommunityAction,
    CommunityDirective,
    CustomerExecutionBinding,
    CustomerSimulationState,
    ExecutionRoute,
    NicheProfile,
    OpportunityGrade,
    PublicInstagramEvidence,
    RouteState,
    SQLiteCommunityScheduler,
    SimulatedCommunityCoach,
    build_fixture_plans,
    load_real_public_fixture,
    run_scheduler_dry_run,
)

ROOT = Path(__file__).resolve().parents[2]
FIXTURE = ROOT / "VITREUM_COMMUNITY_REAL_PUBLIC_EVIDENCE_V1.json"
NOW = datetime(2026, 11, 30, 18, 45, tzinfo=UTC)


def make_directive(
    directive_id: str,
    *,
    customer_id: str = "customer-a",
    action: CommunityAction = CommunityAction.LIKE,
    rank: int = 100,
    not_before: datetime = NOW,
    expires_at: datetime | None = None,
) -> CommunityDirective:
    return CommunityDirective(
        directive_id=directive_id,
        customer_id=customer_id,
        opportunity_id=f"opp-{directive_id}",
        target_account_id="real.public.target",
        action=action,
        rationale="test directive",
        evidence_refs=["https://www.instagram.com/real.public.target/"],
        evidence_confidence=0.9,
        expected_outcome_class="relationship",
        execution_route=ExecutionRoute.PRIVATE_LIMITED_FALLBACK,
        route_state=RouteState.NOT_QUALIFIED,
        not_before=not_before,
        expires_at=expires_at,
        coach_rank=rank,
        dry_run_only=True,
    )


class CommunityCoachTests(unittest.TestCase):
    def test_real_public_fixture_uses_real_instagram_targets(self):
        fixture = load_real_public_fixture(FIXTURE)

        self.assertEqual(len(fixture.customers), 3)
        self.assertGreaterEqual(len(fixture.evidence), 10)
        self.assertTrue(
            all(
                item.profile_url.startswith("https://www.instagram.com/")
                for item in fixture.evidence
            )
        )
        direct_content = [
            item for item in fixture.evidence if item.content_url is not None
        ]
        self.assertGreaterEqual(len(direct_content), 4)
        self.assertTrue(
            all(
                item.content_url and item.content_url.startswith("https://www.instagram.com/")
                for item in direct_content
            )
        )

    def test_fixture_plans_are_variable_bounded_and_cover_core_actions(self):
        fixture = load_real_public_fixture(FIXTURE)
        plans = build_fixture_plans(fixture, cycle_start=NOW)

        all_actions: list[CommunityAction] = []
        for plan in plans:
            counts = Counter(directive.action for directive in plan.directives)
            for action in (
                CommunityAction.LIKE,
                CommunityAction.FOLLOW,
                CommunityAction.COMMENT,
            ):
                if counts[action]:
                    self.assertGreaterEqual(counts[action], 1)
                    self.assertLessEqual(counts[action], 10)
            all_actions.extend(directive.action for directive in plan.directives)
            self.assertTrue(all(directive.dry_run_only for directive in plan.directives))
            self.assertTrue(
                all(
                    directive.route_state is RouteState.NOT_QUALIFIED
                    for directive in plan.directives
                )
            )

        self.assertIn(CommunityAction.LIKE, all_actions)
        self.assertIn(CommunityAction.FOLLOW, all_actions)
        self.assertIn(CommunityAction.COMMENT, all_actions)

    def test_coach_prefers_no_action_for_risky_evidence(self):
        profile = NicheProfile(
            customer_id="customer-risk",
            business_type="local salon",
            geographies=["Kansas City"],
            relevant_topics=["beauty"],
            business_goals=["booking"],
        )
        state = CustomerSimulationState(customer_id=profile.customer_id)
        evidence = PublicInstagramEvidence(
            evidence_id="risky",
            profile_username="follow.train",
            profile_url="https://www.instagram.com/follow.train/",
            candidate_class=CandidateClass.RISKY,
            observed_at=NOW,
            provenance_uri="https://example.test/public-evidence",
            summary="Engagement exchange and follow-train pattern.",
            geographies=["Kansas City"],
            topics=["beauty"],
        )

        plan = SimulatedCommunityCoach().plan_customer(
            profile,
            state,
            [evidence],
            cycle_start=NOW,
        )

        self.assertEqual(plan.directives, [])
        self.assertEqual(plan.opportunities[0].opportunity_grade, OpportunityGrade.O0_NO_ACTION)
        self.assertTrue(plan.no_action_reasons)

    def test_comment_draft_is_contextual_and_never_posted_by_coach(self):
        fixture = load_real_public_fixture(FIXTURE)
        plan = next(
            item
            for item in build_fixture_plans(fixture, cycle_start=NOW)
            if item.customer_id == "sim_skincare_brand"
        )
        comments = [
            directive
            for directive in plan.directives
            if directive.action is CommunityAction.COMMENT
        ]

        self.assertGreaterEqual(len(comments), 1)
        self.assertTrue(all(item.requires_owner_approval for item in comments))
        self.assertTrue(
            all(
                item.action_payload and item.action_payload.startswith("[DRY-RUN DRAFT]")
                for item in comments
            )
        )


class CommunitySchedulerTests(unittest.TestCase):
    def test_queue_is_idempotent_and_coach_rank_controls_order(self):
        with tempfile.TemporaryDirectory() as tmp:
            scheduler = SQLiteCommunityScheduler(Path(tmp) / "community.sqlite3")
            binding = CustomerExecutionBinding(
                customer_id="customer-a",
                profile_id="profile-a",
                route_id="route-a",
            )
            low = make_directive("low", rank=10)
            high = make_directive("high", rank=900)

            self.assertTrue(scheduler.enqueue(low, binding, now=NOW))
            self.assertFalse(scheduler.enqueue(low, binding, now=NOW))
            self.assertTrue(scheduler.enqueue(high, binding, now=NOW))

            claimed = scheduler.claim_next("worker-a", now=NOW)
            self.assertIsNotNone(claimed)
            assert claimed is not None
            self.assertEqual(claimed.directive.directive_id, "high")

    def test_single_runtime_lease_blocks_second_worker_and_recovers_when_stale(self):
        with tempfile.TemporaryDirectory() as tmp:
            scheduler = SQLiteCommunityScheduler(Path(tmp) / "community.sqlite3")
            binding = CustomerExecutionBinding(
                customer_id="customer-a",
                profile_id="profile-a",
                route_id="route-a",
            )
            scheduler.enqueue(make_directive("lease-me"), binding, now=NOW)

            first = scheduler.claim_next("worker-a", now=NOW, lease_seconds=30)
            self.assertIsNotNone(first)
            self.assertEqual(scheduler.runtime_owner(), "worker-a")
            self.assertIsNone(
                scheduler.claim_next("worker-b", now=NOW + timedelta(seconds=5))
            )

            recovered = scheduler.claim_next(
                "worker-b",
                now=NOW + timedelta(seconds=31),
                lease_seconds=30,
            )
            self.assertIsNotNone(recovered)
            assert recovered is not None
            self.assertEqual(recovered.directive.directive_id, "lease-me")
            self.assertEqual(scheduler.runtime_owner(), "worker-b")

    def test_not_before_and_expiry_are_deterministic(self):
        with tempfile.TemporaryDirectory() as tmp:
            scheduler = SQLiteCommunityScheduler(Path(tmp) / "community.sqlite3")
            binding = CustomerExecutionBinding(
                customer_id="customer-a",
                profile_id="profile-a",
                route_id="route-a",
            )
            future = NOW + timedelta(hours=2)
            scheduler.enqueue(
                make_directive("future", not_before=future),
                binding,
                now=NOW,
            )
            scheduler.enqueue(
                make_directive(
                    "expired",
                    rank=999,
                    expires_at=NOW - timedelta(seconds=1),
                ),
                binding,
                now=NOW,
            )

            self.assertIsNone(scheduler.claim_next("worker-a", now=NOW))
            self.assertEqual(scheduler.next_queued_time(), future)
            counts = scheduler.status_counts()
            self.assertEqual(counts.get("EXPIRED"), 1)

            claimed = scheduler.claim_next("worker-a", now=future)
            self.assertIsNotNone(claimed)
            assert claimed is not None
            self.assertEqual(claimed.directive.directive_id, "future")

    def test_heartbeat_extends_active_single_slot(self):
        with tempfile.TemporaryDirectory() as tmp:
            scheduler = SQLiteCommunityScheduler(Path(tmp) / "community.sqlite3")
            binding = CustomerExecutionBinding(
                customer_id="customer-a",
                profile_id="profile-a",
                route_id="route-a",
            )
            scheduler.enqueue(make_directive("heartbeat"), binding, now=NOW)
            claimed = scheduler.claim_next("worker-a", now=NOW, lease_seconds=30)
            self.assertIsNotNone(claimed)
            assert claimed is not None

            self.assertTrue(
                scheduler.heartbeat(
                    "worker-a",
                    claimed.lease_token,
                    now=NOW + timedelta(seconds=20),
                    lease_seconds=30,
                )
            )
            self.assertIsNone(
                scheduler.claim_next("worker-b", now=NOW + timedelta(seconds=35))
            )


class CommunityDryRunTests(unittest.TestCase):
    def test_real_fixture_runs_three_customers_through_one_runtime_without_writes(self):
        fixture = load_real_public_fixture(FIXTURE)

        with tempfile.TemporaryDirectory() as tmp:
            report = run_scheduler_dry_run(
                fixture,
                Path(tmp) / "community.sqlite3",
                cycle_start=NOW,
            )

        self.assertEqual(report.customer_count, 3)
        self.assertEqual(report.max_parallel_runtime, 1)
        self.assertGreater(report.directive_count, 0)
        self.assertEqual(report.completed_count, report.directive_count)
        self.assertEqual(report.expired_count, 0)
        self.assertGreater(report.switch_count, 0)
        self.assertGreater(report.simulated_active_seconds, 0)
        self.assertGreater(report.action_counts.get("LIKE", 0), 0)
        self.assertGreater(report.action_counts.get("FOLLOW", 0), 0)
        self.assertGreater(report.action_counts.get("COMMENT", 0), 0)
        for per_customer in report.customer_action_counts.values():
            for count in per_customer.values():
                self.assertLessEqual(count, 10)

        action_events = [event for event in report.events if event.event == "DRY_RUN_ACTION"]
        self.assertEqual(len(action_events), report.completed_count)
        self.assertTrue(
            all(
                event.detail
                and "write suppressed" in event.detail
                for event in action_events
            )
        )
        self.assertTrue(
            all(
                event.route_id and event.route_id.startswith("route-pending-")
                for event in action_events
            )
        )

    def test_capacity_model_accepts_ten_customers_without_parallel_runtime(self):
        fixture = load_real_public_fixture(FIXTURE)
        base_customer = fixture.customers[0]
        base_state = fixture.customer_states[0]
        base_binding = fixture.bindings[0]

        fixture.customers = [
            base_customer.model_copy(update={"customer_id": f"capacity-{index}"})
            for index in range(10)
        ]
        fixture.customer_states = [
            base_state.model_copy(update={"customer_id": f"capacity-{index}"})
            for index in range(10)
        ]
        fixture.bindings = [
            base_binding.model_copy(
                update={
                    "customer_id": f"capacity-{index}",
                    "profile_id": f"profile-{index}",
                    "route_id": f"route-{index}",
                }
            )
            for index in range(10)
        ]

        with tempfile.TemporaryDirectory() as tmp:
            report = run_scheduler_dry_run(
                fixture,
                Path(tmp) / "capacity.sqlite3",
                cycle_start=NOW,
            )

        self.assertEqual(report.customer_count, 10)
        self.assertEqual(report.max_parallel_runtime, 1)
        self.assertEqual(report.completed_count, report.directive_count)


if __name__ == "__main__":
    unittest.main()
