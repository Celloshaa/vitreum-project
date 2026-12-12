"""Deterministic dry-run Coach over captured public Instagram evidence."""

from __future__ import annotations

import hashlib
from collections import defaultdict
from datetime import datetime

from .contracts import (
    CandidateClass,
    CoachPlan,
    CommunityAction,
    CommunityDirective,
    CommunityOpportunity,
    CustomerSimulationState,
    ExecutionRoute,
    NicheProfile,
    OpportunityGrade,
    PublicInstagramEvidence,
    RouteState,
    TargetGrade,
)


_CLASS_WEIGHT = {
    CandidateClass.COMPLEMENTARY_BUSINESS: 4,
    CandidateClass.LOCAL_HUB: 3,
    CandidateClass.CREATOR: 3,
    CandidateClass.PARTNER_SUPPLIER: 3,
    CandidateClass.CUSTOMER_COMMUNITY: 3,
    CandidateClass.DIRECT_PEER: 2,
    CandidateClass.IRRELEVANT: 0,
    CandidateClass.RISKY: 0,
}

_TARGET_RANK = {
    TargetGrade.T3_STRONG: 30,
    TargetGrade.T2_RELEVANT: 20,
    TargetGrade.T1_WEAK: 10,
    TargetGrade.T0_IRRELEVANT_OR_RISKY: 0,
}

_OPPORTUNITY_RANK = {
    OpportunityGrade.O3_HIGH_VALUE_NOW: 300,
    OpportunityGrade.O2_WORTHWHILE: 200,
    OpportunityGrade.O1_OBSERVE: 100,
    OpportunityGrade.O0_NO_ACTION: 0,
}


def _stable_id(prefix: str, *parts: str) -> str:
    raw = "|".join(parts).encode("utf-8")
    return f"{prefix}_{hashlib.sha256(raw).hexdigest()[:16]}"


def _overlaps(left: list[str], right: list[str]) -> bool:
    lhs = [item.casefold().strip() for item in left if item.strip()]
    rhs = [item.casefold().strip() for item in right if item.strip()]
    return any(a in b or b in a for a in lhs for b in rhs)


def _topic_overlap_count(profile: NicheProfile, evidence: PublicInstagramEvidence) -> int:
    hits = 0
    for topic in profile.relevant_topics:
        if _overlaps([topic], evidence.topics):
            hits += 1
    return min(hits, 2)


def _relevance_score(profile: NicheProfile, evidence: PublicInstagramEvidence) -> int:
    score = _CLASS_WEIGHT[evidence.candidate_class]
    score += _topic_overlap_count(profile, evidence) * 2
    if profile.geographies and evidence.geographies:
        score += 2 if _overlaps(profile.geographies, evidence.geographies) else -2
    return max(score, 0)


def _target_grade(evidence: PublicInstagramEvidence, score: int) -> TargetGrade:
    if evidence.candidate_class in {CandidateClass.IRRELEVANT, CandidateClass.RISKY}:
        return TargetGrade.T0_IRRELEVANT_OR_RISKY
    if score >= 6:
        return TargetGrade.T3_STRONG
    if score >= 4:
        return TargetGrade.T2_RELEVANT
    if score >= 2:
        return TargetGrade.T1_WEAK
    return TargetGrade.T0_IRRELEVANT_OR_RISKY


def _opportunity_grade(
    evidence: PublicInstagramEvidence,
    target_grade: TargetGrade,
) -> OpportunityGrade:
    if target_grade is TargetGrade.T0_IRRELEVANT_OR_RISKY:
        return OpportunityGrade.O0_NO_ACTION
    if evidence.content_url and target_grade is TargetGrade.T3_STRONG:
        return OpportunityGrade.O3_HIGH_VALUE_NOW
    if evidence.content_url and target_grade is TargetGrade.T2_RELEVANT:
        return OpportunityGrade.O2_WORTHWHILE
    if target_grade in {TargetGrade.T3_STRONG, TargetGrade.T2_RELEVANT}:
        return OpportunityGrade.O2_WORTHWHILE
    return OpportunityGrade.O1_OBSERVE


def _draft_comment(profile: NicheProfile, evidence: PublicInstagramEvidence) -> str:
    topic = next(
        (
            topic
            for topic in profile.relevant_topics
            if _overlaps([topic], evidence.topics)
        ),
        profile.relevant_topics[0] if profile.relevant_topics else "موضوع",
    )
    summary = evidence.summary.strip().rstrip(".")
    return f"[DRY-RUN DRAFT] نکته‌ی مشخص درباره «{summary}» با موضوع «{topic}» مرتبط است."


class SimulatedCommunityCoach:
    """Produces auditable dry-run directives; it never executes social writes."""

    def plan_customer(
        self,
        profile: NicheProfile,
        state: CustomerSimulationState,
        evidence: list[PublicInstagramEvidence],
        *,
        cycle_start: datetime,
    ) -> CoachPlan:
        if state.customer_id != profile.customer_id:
            raise ValueError("customer simulation state does not match niche profile")

        opportunities: list[CommunityOpportunity] = []
        directives: list[CommunityDirective] = []
        no_action_reasons: list[str] = []
        action_counts: dict[CommunityAction, int] = defaultdict(int)
        commented_targets: set[str] = set()

        ranked: list[
            tuple[int, PublicInstagramEvidence, TargetGrade, OpportunityGrade]
        ] = []

        for item in evidence:
            score = _relevance_score(profile, item)
            target_grade = _target_grade(item, score)
            opportunity_grade = _opportunity_grade(item, target_grade)
            rank = _OPPORTUNITY_RANK[opportunity_grade] + _TARGET_RANK[target_grade]
            ranked.append((rank, item, target_grade, opportunity_grade))

        ranked.sort(
            key=lambda row: (
                -row[0],
                -(row[1].published_at.timestamp() if row[1].published_at else 0.0),
                row[1].evidence_id,
            )
        )

        for rank, item, target_grade, opportunity_grade in ranked:
            target_id = item.profile_username.casefold()
            relationship_state = state.relationship_state_by_target.get(
                target_id, "unobserved"
            )
            prior_count = state.prior_action_count_by_target.get(target_id, 0)
            saturation_state = "clear" if prior_count == 0 else "prior_interaction"

            candidate_actions: list[CommunityAction] = []
            if opportunity_grade is OpportunityGrade.O3_HIGH_VALUE_NOW:
                candidate_actions = [CommunityAction.COMMENT, CommunityAction.LIKE]
            elif opportunity_grade is OpportunityGrade.O2_WORTHWHILE:
                candidate_actions = (
                    [CommunityAction.LIKE]
                    if item.content_url
                    else [CommunityAction.FOLLOW]
                )
            elif opportunity_grade is OpportunityGrade.O1_OBSERVE:
                candidate_actions = [CommunityAction.OBSERVE]
            else:
                candidate_actions = [CommunityAction.NO_ACTION]

            opportunity = CommunityOpportunity(
                opportunity_id=_stable_id(
                    "opp", profile.customer_id, item.evidence_id
                ),
                customer_id=profile.customer_id,
                target_account_id=target_id,
                source_content_id=item.content_url,
                detected_at=cycle_start,
                target_grade=target_grade,
                opportunity_grade=opportunity_grade,
                candidate_actions=candidate_actions,
                evidence_refs=[item.evidence_id, item.provenance_uri],
                expected_outcome_class=(
                    "relationship_or_qualified_attention"
                    if opportunity_grade
                    in {
                        OpportunityGrade.O3_HIGH_VALUE_NOW,
                        OpportunityGrade.O2_WORTHWHILE,
                    }
                    else "observe"
                ),
                expected_value_tier=(
                    "high"
                    if opportunity_grade is OpportunityGrade.O3_HIGH_VALUE_NOW
                    else "medium"
                    if opportunity_grade is OpportunityGrade.O2_WORTHWHILE
                    else "low"
                ),
                relationship_state=relationship_state,
                saturation_state=saturation_state,
                route_options=[ExecutionRoute.PRIVATE_LIMITED_FALLBACK],
                confidence=item.evidence_confidence,
                status=(
                    "REJECTED"
                    if opportunity_grade is OpportunityGrade.O0_NO_ACTION
                    else "OPEN"
                ),
            )
            opportunities.append(opportunity)

            if state.account_health != "healthy":
                no_action_reasons.append(
                    f"{item.evidence_id}: account health is {state.account_health}"
                )
                continue
            if opportunity_grade in {
                OpportunityGrade.O0_NO_ACTION,
                OpportunityGrade.O1_OBSERVE,
            }:
                no_action_reasons.append(
                    f"{item.evidence_id}: {opportunity_grade.value}"
                )
                continue

            action: CommunityAction
            if item.content_url:
                if (
                    opportunity_grade is OpportunityGrade.O3_HIGH_VALUE_NOW
                    and target_id not in commented_targets
                    and CommunityAction.COMMENT not in state.cooldown_actions
                    and action_counts[CommunityAction.COMMENT]
                    < profile.capacity.comment
                ):
                    action = CommunityAction.COMMENT
                    commented_targets.add(target_id)
                elif (
                    CommunityAction.LIKE not in state.cooldown_actions
                    and action_counts[CommunityAction.LIKE] < profile.capacity.like
                ):
                    action = CommunityAction.LIKE
                else:
                    no_action_reasons.append(
                        f"{item.evidence_id}: content action capacity/cooldown"
                    )
                    continue
            elif (
                CommunityAction.FOLLOW not in state.cooldown_actions
                and action_counts[CommunityAction.FOLLOW] < profile.capacity.follow
            ):
                action = CommunityAction.FOLLOW
            else:
                no_action_reasons.append(
                    f"{item.evidence_id}: follow capacity/cooldown"
                )
                continue

            action_counts[action] += 1
            payload = _draft_comment(profile, item) if action is CommunityAction.COMMENT else None
            rationale = (
                f"{target_grade.value}/{opportunity_grade.value}; "
                f"class={item.candidate_class.value}; "
                f"real public evidence={item.evidence_id}"
            )
            directives.append(
                CommunityDirective(
                    directive_id=_stable_id(
                        "dir", profile.customer_id, item.evidence_id, action.value
                    ),
                    customer_id=profile.customer_id,
                    opportunity_id=opportunity.opportunity_id,
                    target_account_id=target_id,
                    action=action,
                    action_payload=payload,
                    rationale=rationale,
                    evidence_refs=[item.evidence_id, item.profile_url]
                    + ([item.content_url] if item.content_url else []),
                    evidence_confidence=item.evidence_confidence,
                    expected_outcome_class=opportunity.expected_outcome_class,
                    execution_route=ExecutionRoute.PRIVATE_LIMITED_FALLBACK,
                    route_state=RouteState.NOT_QUALIFIED,
                    not_before=cycle_start,
                    expires_at=None,
                    niche_profile_version=profile.version,
                    requires_owner_approval=action is CommunityAction.COMMENT,
                    coach_rank=rank,
                    dry_run_only=True,
                )
            )

        return CoachPlan(
            customer_id=profile.customer_id,
            opportunities=opportunities,
            directives=directives,
            no_action_reasons=no_action_reasons,
        )
