from datetime import datetime, timezone
from pathlib import Path

from goose_video_studio.vitreum_growth_coach_proof import (
    FixtureState,
    ProductionProofLevel,
    SemanticMode,
    build_baseline_ledger,
    canonical_action_ids,
    canonical_guardrail_ids,
    write_ledger,
)
from goose_video_studio.vitreum_growth_coach_proof.contracts import FeasibilityVerdict


REPO_ROOT = Path(__file__).resolve().parents[2]


def test_frozen_case_inventory_is_exact() -> None:
    actions = canonical_action_ids()
    guardrails = canonical_guardrail_ids()

    assert len(actions) == 65
    assert actions[:3] == ["A01", "A02", "A03"]
    assert actions[19:22] == ["A20", "B01", "B02"]
    assert actions[-3:] == ["D10", "D11", "D12"]
    assert len(guardrails) == 15
    assert guardrails[0] == "R01"
    assert guardrails[-1] == "R15"


def test_baseline_ledger_materializes_truthful_p0_states() -> None:
    ledger = build_baseline_ledger(
        REPO_ROOT,
        generated_at=datetime(2026, 12, 13, tzinfo=timezone.utc),
    )

    assert len(ledger.actions) == 65
    assert len(ledger.guardrails) == 15
    assert all(case.no_fallback for case in [*ledger.actions, *ledger.guardrails])
    assert all(case.feasibility_verdict is FeasibilityVerdict.UNASSESSED for case in ledger.actions)
    assert all(
        case.production_proof_level is ProductionProofLevel.UNASSESSED
        for case in ledger.actions
    )

    fixtures = {fixture.fixture_id: fixture for fixture in ledger.fixtures}
    assert fixtures["PUBLIC_EVIDENCE_FIXTURE_001"].state is FixtureState.MATERIALIZED
    assert fixtures["RELATIONSHIP_FIXTURE_001"].state is FixtureState.MATERIALIZED
    assert fixtures["AI_FIXTURE_001"].state is FixtureState.MATERIALIZED
    assert fixtures["BT_FIXTURE_001"].state is FixtureState.BLOCKED
    assert fixtures["FIRST_PARTY_FIXTURE_001"].state is FixtureState.BLOCKED
    assert fixtures["CONTENT_ASSET_FIXTURE_001"].state is FixtureState.PARTIAL
    assert fixtures["OUTCOME_FIXTURE_001"].state is FixtureState.BLOCKED


def test_runtime_readiness_keeps_credentials_and_execution_separate() -> None:
    ledger = build_baseline_ledger(REPO_ROOT)
    runtime = {record.capability_id: record for record in ledger.runtime_readiness}

    qa = runtime["instagram_qa_credentials"]
    assert qa.state.value == "AVAILABLE"
    assert set(qa.credential_ids) == {
        "instagram.vitreum_1",
        "instagram.vitreum_2",
        "instagram.vitreum_customer",
    }
    assert qa.exercised is False

    scout = runtime["scout_public_acquisition"]
    assert scout.state.value == "PARTIAL"
    assert scout.exercised is False
    assert scout.blocker

    workers_ai = runtime["cloudflare_workers_ai_semantic_runtime"]
    assert workers_ai.state.value == "AVAILABLE"
    assert set(workers_ai.credential_ids) == {"cloudflare.owner", "workers_ai.backup"}
    assert workers_ai.exercised is False

    first_party = runtime["zernio_first_party_live_acceptance"]
    assert first_party.state.value == "PARTIAL"
    assert first_party.task_id == "dbd55266-3568-422e-a054-2115d15bb6f1"
    assert first_party.exercised is False


def test_semantic_standin_does_not_upgrade_production_proof() -> None:
    ledger = build_baseline_ledger(REPO_ROOT)
    case = ledger.actions[0].model_copy(update={"semantic_mode": SemanticMode.ASSISTANT_STANDIN})

    assert case.semantic_mode is SemanticMode.ASSISTANT_STANDIN
    assert case.production_proof_level is ProductionProofLevel.UNASSESSED
    assert case.feasibility_verdict is FeasibilityVerdict.UNASSESSED


def test_ledger_serializes_for_later_tranches(tmp_path: Path) -> None:
    ledger = build_baseline_ledger(
        REPO_ROOT,
        generated_at=datetime(2026, 12, 13, tzinfo=timezone.utc),
    )
    output = tmp_path / "growth-coach-ledger.json"

    write_ledger(ledger, output)

    text = output.read_text(encoding="utf-8")
    assert '"case_id": "A01"' in text
    assert '"case_id": "D12"' in text
    assert '"case_id": "R15"' in text
    assert '"fixture_id": "PUBLIC_EVIDENCE_FIXTURE_001"' in text
