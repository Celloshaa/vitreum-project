"""Machine-checkable contracts for Growth Coach E2E feasibility proof."""

from __future__ import annotations

from datetime import datetime
from enum import StrEnum

from pydantic import BaseModel, Field, model_validator


class CaseKind(StrEnum):
    ACTION = "ACTION"
    GUARDRAIL = "GUARDRAIL"


class SemanticMode(StrEnum):
    NOT_USED = "NOT_USED"
    ASSISTANT_STANDIN = "ASSISTANT_STANDIN"
    REAL_RUNTIME = "REAL_RUNTIME"


class ProductionProofLevel(StrEnum):
    UNASSESSED = "UNASSESSED"
    SOURCE_CONTRACT = "SOURCE_CONTRACT"
    UNIT_COMPONENT = "UNIT_COMPONENT"
    HOSTED_INTEGRATION = "HOSTED_INTEGRATION"
    LIVE_READ_ONLY = "LIVE_READ_ONLY"
    LIVE_CONTROLLED_WRITE = "LIVE_CONTROLLED_WRITE"
    TRUE_VITREUM_E2E = "TRUE_VITREUM_E2E"


class FeasibilityVerdict(StrEnum):
    UNASSESSED = "UNASSESSED"
    E2E_FEASIBILITY_PROVEN = "E2E_FEASIBILITY_PROVEN"
    FEASIBLE_MISSING_PRIMITIVE = "FEASIBLE_MISSING_PRIMITIVE"
    PROVIDER_OR_PRODUCT_UNSUPPORTED = "PROVIDER_OR_PRODUCT_UNSUPPORTED"
    ACCOUNT_STATE_BLOCKED = "ACCOUNT_STATE_BLOCKED"
    NOT_FEASIBLE_WITH_CURRENT_ROUTE = "NOT_FEASIBLE_WITH_CURRENT_ROUTE"


class FixtureState(StrEnum):
    MATERIALIZED = "MATERIALIZED"
    PARTIAL = "PARTIAL"
    BLOCKED = "BLOCKED"
    REFERENCE_ONLY = "REFERENCE_ONLY"


class RuntimeState(StrEnum):
    AVAILABLE = "AVAILABLE"
    PARTIAL = "PARTIAL"
    BLOCKED = "BLOCKED"


class ProofCase(BaseModel):
    case_id: str
    kind: CaseKind
    family: str
    no_fallback: bool = True
    semantic_mode: SemanticMode = SemanticMode.NOT_USED
    production_proof_level: ProductionProofLevel = ProductionProofLevel.UNASSESSED
    feasibility_verdict: FeasibilityVerdict = FeasibilityVerdict.UNASSESSED
    fixture_ids: list[str] = Field(default_factory=list)
    evidence_refs: list[str] = Field(default_factory=list)
    blocker: str | None = None


class FixtureRecord(BaseModel):
    fixture_id: str
    state: FixtureState
    source_refs: list[str] = Field(default_factory=list)
    evidence_refs: list[str] = Field(default_factory=list)
    blocker: str | None = None
    notes: str | None = None


class RuntimeReadiness(BaseModel):
    capability_id: str
    state: RuntimeState
    exercised: bool = False
    credential_ids: list[str] = Field(default_factory=list)
    task_id: str | None = None
    evidence_refs: list[str] = Field(default_factory=list)
    blocker: str | None = None
    notes: str | None = None


def canonical_action_ids() -> list[str]:
    return (
        [f"A{i:02d}" for i in range(1, 21)]
        + [f"B{i:02d}" for i in range(1, 20)]
        + [f"C{i:02d}" for i in range(1, 15)]
        + [f"D{i:02d}" for i in range(1, 13)]
    )


def canonical_guardrail_ids() -> list[str]:
    return [f"R{i:02d}" for i in range(1, 16)]


class ProofLedger(BaseModel):
    schema_version: str = "growth-coach-e2e-proof-v1"
    generated_at: datetime
    source_authority: str
    actions: list[ProofCase]
    guardrails: list[ProofCase]
    fixtures: list[FixtureRecord]
    runtime_readiness: list[RuntimeReadiness]

    @model_validator(mode="after")
    def validate_frozen_coverage(self) -> "ProofLedger":
        expected_actions = canonical_action_ids()
        expected_guardrails = canonical_guardrail_ids()
        action_ids = [case.case_id for case in self.actions]
        guardrail_ids = [case.case_id for case in self.guardrails]

        if action_ids != expected_actions:
            raise ValueError("actions must exactly match frozen A01-D12 order")
        if guardrail_ids != expected_guardrails:
            raise ValueError("guardrails must exactly match frozen R01-R15 order")
        if any(case.kind is not CaseKind.ACTION for case in self.actions):
            raise ValueError("action rows must use kind=ACTION")
        if any(case.kind is not CaseKind.GUARDRAIL for case in self.guardrails):
            raise ValueError("guardrail rows must use kind=GUARDRAIL")
        if any(not case.no_fallback for case in [*self.actions, *self.guardrails]):
            raise ValueError("all proof rows must retain no_fallback=true")

        fixture_ids = [fixture.fixture_id for fixture in self.fixtures]
        if len(fixture_ids) != len(set(fixture_ids)):
            raise ValueError("fixture IDs must be unique")
        runtime_ids = [record.capability_id for record in self.runtime_readiness]
        if len(runtime_ids) != len(set(runtime_ids)):
            raise ValueError("runtime capability IDs must be unique")
        return self
