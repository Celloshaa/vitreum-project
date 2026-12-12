"""Typed Community Growth Coach contracts for Phase 1."""

from __future__ import annotations

from datetime import datetime
from enum import StrEnum

from pydantic import BaseModel, Field


class CandidateClass(StrEnum):
    DIRECT_PEER = "DIRECT_PEER"
    COMPLEMENTARY_BUSINESS = "COMPLEMENTARY_BUSINESS"
    LOCAL_HUB = "LOCAL_HUB"
    CREATOR = "CREATOR"
    PARTNER_SUPPLIER = "PARTNER_SUPPLIER"
    CUSTOMER_COMMUNITY = "CUSTOMER_COMMUNITY"
    IRRELEVANT = "IRRELEVANT"
    RISKY = "RISKY"


class CommunityAction(StrEnum):
    LIKE = "LIKE"
    COMMENT = "COMMENT"
    FOLLOW = "FOLLOW"
    OBSERVE = "OBSERVE"
    NO_ACTION = "NO_ACTION"


class TargetGrade(StrEnum):
    T3_STRONG = "T3_STRONG"
    T2_RELEVANT = "T2_RELEVANT"
    T1_WEAK = "T1_WEAK"
    T0_IRRELEVANT_OR_RISKY = "T0_IRRELEVANT_OR_RISKY"


class OpportunityGrade(StrEnum):
    O3_HIGH_VALUE_NOW = "O3_HIGH_VALUE_NOW"
    O2_WORTHWHILE = "O2_WORTHWHILE"
    O1_OBSERVE = "O1_OBSERVE"
    O0_NO_ACTION = "O0_NO_ACTION"


class ExecutionRoute(StrEnum):
    OFFICIAL_PROVIDER = "OFFICIAL_PROVIDER"
    PRIVATE_LIMITED_FALLBACK = "PRIVATE_LIMITED_FALLBACK"
    UNSUPPORTED = "UNSUPPORTED"


class RouteState(StrEnum):
    AVAILABLE = "AVAILABLE"
    BLOCKED_PREREQUISITE = "BLOCKED_PREREQUISITE"
    NOT_QUALIFIED = "NOT_QUALIFIED"
    RISK_REJECTED = "RISK_REJECTED"
    NOT_SUPPORTED = "NOT_SUPPORTED"


class DirectiveStatus(StrEnum):
    PLANNED = "PLANNED"
    QUEUED = "QUEUED"
    LEASED = "LEASED"
    COMPLETED = "COMPLETED"
    SKIPPED = "SKIPPED"
    EXPIRED = "EXPIRED"
    FAILED = "FAILED"


class ActionCapacity(BaseModel):
    """Per-cycle safety capacity, never a quota target."""

    like: int = Field(default=10, ge=1, le=10)
    follow: int = Field(default=10, ge=1, le=10)
    comment: int = Field(default=10, ge=1, le=10)

    def for_action(self, action: CommunityAction) -> int:
        return {
            CommunityAction.LIKE: self.like,
            CommunityAction.FOLLOW: self.follow,
            CommunityAction.COMMENT: self.comment,
        }.get(action, 0)


class NicheProfile(BaseModel):
    customer_id: str
    version: str = "v1"
    business_type: str
    geographies: list[str]
    languages: list[str] = Field(default_factory=list)
    target_audiences: list[str] = Field(default_factory=list)
    relevant_topics: list[str] = Field(default_factory=list)
    business_goals: list[str] = Field(default_factory=list)
    capacity: ActionCapacity = Field(default_factory=ActionCapacity)


class CustomerSimulationState(BaseModel):
    customer_id: str
    relationship_state_by_target: dict[str, str] = Field(default_factory=dict)
    prior_action_count_by_target: dict[str, int] = Field(default_factory=dict)
    cooldown_actions: set[CommunityAction] = Field(default_factory=set)
    account_health: str = "healthy"


class PublicInstagramEvidence(BaseModel):
    evidence_id: str
    profile_username: str
    profile_url: str
    candidate_class: CandidateClass
    observed_at: datetime
    provenance_uri: str
    summary: str
    geographies: list[str] = Field(default_factory=list)
    topics: list[str] = Field(default_factory=list)
    content_url: str | None = None
    content_kind: str | None = None
    published_at: datetime | None = None
    evidence_confidence: float = Field(default=0.9, ge=0.0, le=1.0)


class CommunityOpportunity(BaseModel):
    opportunity_id: str
    customer_id: str
    target_account_id: str
    source_content_id: str | None = None
    detected_at: datetime
    expires_at: datetime | None = None
    target_grade: TargetGrade
    opportunity_grade: OpportunityGrade
    candidate_actions: list[CommunityAction]
    evidence_refs: list[str]
    expected_outcome_class: str
    expected_value_tier: str
    relationship_state: str
    saturation_state: str
    route_options: list[ExecutionRoute]
    confidence: float = Field(ge=0.0, le=1.0)
    status: str = "OPEN"


class CommunityDirective(BaseModel):
    directive_id: str
    customer_id: str
    opportunity_id: str
    target_account_id: str
    action: CommunityAction
    action_payload: str | None = None
    rationale: str
    evidence_refs: list[str]
    evidence_confidence: float = Field(ge=0.0, le=1.0)
    expected_outcome_class: str
    execution_route: ExecutionRoute
    route_state: RouteState
    not_before: datetime
    expires_at: datetime | None = None
    policy_version: str = "community-phase1"
    niche_profile_version: str = "v1"
    ranker_version: str = "community-lexicographic-v1"
    requires_owner_approval: bool = False
    status: DirectiveStatus = DirectiveStatus.PLANNED
    coach_rank: int = Field(default=0, ge=0)
    dry_run_only: bool = True


class CustomerExecutionBinding(BaseModel):
    customer_id: str
    profile_id: str
    route_id: str


class CoachPlan(BaseModel):
    customer_id: str
    opportunities: list[CommunityOpportunity]
    directives: list[CommunityDirective]
    no_action_reasons: list[str] = Field(default_factory=list)


class RealPublicFixture(BaseModel):
    name: str
    version: str
    observed_at: datetime
    customers: list[NicheProfile]
    customer_states: list[CustomerSimulationState]
    bindings: list[CustomerExecutionBinding]
    evidence: list[PublicInstagramEvidence]


class ClaimedDirective(BaseModel):
    directive: CommunityDirective
    binding: CustomerExecutionBinding
    lease_token: str


class DryRunEvent(BaseModel):
    at: datetime
    event: str
    customer_id: str | None = None
    directive_id: str | None = None
    action: CommunityAction | None = None
    profile_id: str | None = None
    route_id: str | None = None
    simulated_seconds: int = 0
    detail: str | None = None


class DryRunReport(BaseModel):
    started_at: datetime
    finished_at: datetime
    customer_count: int
    directive_count: int
    completed_count: int
    expired_count: int
    switch_count: int
    max_parallel_runtime: int
    simulated_active_seconds: int
    action_counts: dict[str, int]
    customer_action_counts: dict[str, dict[str, int]]
    events: list[DryRunEvent]
