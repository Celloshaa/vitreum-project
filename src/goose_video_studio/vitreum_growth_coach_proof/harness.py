"""Executable Growth Coach P0 proof harness."""

from __future__ import annotations

import argparse
import json
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from .contracts import (
    CaseKind,
    FixtureRecord,
    FixtureState,
    ProofCase,
    ProofLedger,
    RuntimeReadiness,
    canonical_action_ids,
    canonical_guardrail_ids,
)

FIXTURE_MANIFEST = Path("fixtures/growth_coach/P0_FIXTURE_MANIFEST.json")
RUNTIME_READINESS = Path("fixtures/growth_coach/P0_RUNTIME_READINESS_2026-12-13.json")


def _load_json(path: Path) -> dict[str, Any]:
    with path.open("r", encoding="utf-8") as handle:
        value = json.load(handle)
    if not isinstance(value, dict):
        raise ValueError(f"{path} must contain a JSON object")
    return value


def _validate_public_evidence(path: Path) -> None:
    payload = _load_json(path)
    evidence = payload.get("evidence")
    if not isinstance(evidence, list) or not evidence:
        raise ValueError("public evidence fixture must contain non-empty evidence")
    required = {"evidence_id", "profile_username", "observed_at", "provenance_uri"}
    ids: list[str] = []
    for row in evidence:
        if not isinstance(row, dict) or not required.issubset(row):
            raise ValueError("public evidence row is missing required provenance fields")
        ids.append(str(row["evidence_id"]))
    if len(ids) != len(set(ids)):
        raise ValueError("public evidence IDs must be unique")


def _validate_relationship_state(path: Path) -> None:
    payload = _load_json(path)
    states = payload.get("customer_states")
    if not isinstance(states, list) or not states:
        raise ValueError("relationship fixture must contain customer_states")
    customer_ids = [str(row.get("customer_id", "")) for row in states if isinstance(row, dict)]
    if not all(customer_ids) or len(customer_ids) != len(set(customer_ids)):
        raise ValueError("relationship customer IDs must be non-empty and unique")


def _validate_ai_golden(path: Path) -> None:
    payload = _load_json(path)
    scoring = payload.get("scoring")
    output = payload.get("expected_output_contract")
    if not isinstance(scoring, dict) or not isinstance(output, dict):
        raise ValueError("AI golden fixture is missing scoring/output contracts")
    dimensions = scoring.get("dimensions")
    hard_failures = scoring.get("hard_failures")
    required_fields = output.get("required_fields")
    if not isinstance(dimensions, list) or not dimensions:
        raise ValueError("AI golden fixture must define scoring dimensions")
    if not isinstance(hard_failures, list) or not hard_failures:
        raise ValueError("AI golden fixture must define hard failures")
    if not isinstance(required_fields, list) or not required_fields:
        raise ValueError("AI golden fixture must define required output fields")


def _validate_fixture_sources(repo_root: Path, fixtures: list[FixtureRecord]) -> None:
    validators = {
        "PUBLIC_EVIDENCE_FIXTURE_001": _validate_public_evidence,
        "RELATIONSHIP_FIXTURE_001": _validate_relationship_state,
        "AI_FIXTURE_001": _validate_ai_golden,
    }
    for fixture in fixtures:
        if fixture.state is FixtureState.BLOCKED and not fixture.blocker:
            raise ValueError(f"{fixture.fixture_id} is BLOCKED without blocker")
        for source_ref in fixture.source_refs:
            if source_ref.startswith(("shrimp://", "developer://", "owner://")):
                continue
            path = repo_root / source_ref
            if not path.exists():
                raise ValueError(f"{fixture.fixture_id} source does not exist: {source_ref}")
        validator = validators.get(fixture.fixture_id)
        if validator and fixture.state is FixtureState.MATERIALIZED:
            validator(repo_root / fixture.source_refs[0])


def load_fixture_manifest(repo_root: Path) -> list[FixtureRecord]:
    payload = _load_json(repo_root / FIXTURE_MANIFEST)
    records = payload.get("fixtures")
    if not isinstance(records, list):
        raise ValueError("fixture manifest must contain a fixtures list")
    fixtures = [FixtureRecord.model_validate(record) for record in records]
    _validate_fixture_sources(repo_root, fixtures)
    return fixtures


def load_runtime_readiness(repo_root: Path) -> list[RuntimeReadiness]:
    payload = _load_json(repo_root / RUNTIME_READINESS)
    records = payload.get("records")
    if not isinstance(records, list):
        raise ValueError("runtime readiness must contain a records list")
    return [RuntimeReadiness.model_validate(record) for record in records]


def _action_family(action_id: str) -> str:
    return action_id[0]


def build_baseline_ledger(
    repo_root: Path,
    *,
    generated_at: datetime | None = None,
) -> ProofLedger:
    fixtures = load_fixture_manifest(repo_root)
    runtime_readiness = load_runtime_readiness(repo_root)
    timestamp = generated_at or datetime.now(timezone.utc)

    actions = [
        ProofCase(case_id=action_id, kind=CaseKind.ACTION, family=_action_family(action_id))
        for action_id in canonical_action_ids()
    ]
    guardrails = [
        ProofCase(case_id=guardrail_id, kind=CaseKind.GUARDRAIL, family="R")
        for guardrail_id in canonical_guardrail_ids()
    ]
    return ProofLedger(
        generated_at=timestamp,
        source_authority="R9B + R10 + P1-07.2-P0",
        actions=actions,
        guardrails=guardrails,
        fixtures=fixtures,
        runtime_readiness=runtime_readiness,
    )


def write_ledger(ledger: ProofLedger, output: Path) -> None:
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(
        json.dumps(ledger.model_dump(mode="json"), indent=2, ensure_ascii=False) + "\n",
        encoding="utf-8",
    )


def main() -> None:
    parser = argparse.ArgumentParser(description="Build the Growth Coach E2E proof ledger.")
    parser.add_argument("--repo-root", type=Path, default=Path.cwd())
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()

    ledger = build_baseline_ledger(args.repo_root.resolve())
    if args.output:
        write_ledger(ledger, args.output)
    else:
        print(json.dumps(ledger.model_dump(mode="json"), indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
