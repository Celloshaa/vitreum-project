from __future__ import annotations

import json
import sqlite3
from dataclasses import asdict, dataclass, field
from datetime import UTC, datetime
from enum import StrEnum
from pathlib import Path
from typing import Any, Protocol, Sequence


def _utcnow() -> datetime:
    return datetime.now(UTC)


class AssetKind(StrEnum):
    IMAGE = "image"
    VIDEO = "video"


class StoryRunStatus(StrEnum):
    CAPTURE_REQUIRED = "capture_required"
    TIMING_REQUIRED = "timing_required"
    QC_FAILED = "qc_failed"
    READY = "ready"
    PUBLISHED = "published"
    FAILED = "failed"


@dataclass(frozen=True)
class StoryDirective:
    directive_id: str
    tenant_id: str
    account_id: str
    goal: str
    overlay_text: str
    cta_text: str | None = None
    relevant_tags: tuple[str, ...] = ()
    preferred_kind: AssetKind | None = None
    publish_window_start: datetime | None = None
    publish_window_end: datetime | None = None
    allow_immediate_if_uncertain: bool = False
    created_at: datetime = field(default_factory=_utcnow)


@dataclass(frozen=True)
class CaptureBrief:
    directive_id: str
    preferred_kind: AssetKind
    orientation: str
    instructions: tuple[str, ...]
    reason: str


@dataclass(frozen=True)
class AssetCandidate:
    asset_id: str
    path: Path
    kind: AssetKind
    captured_at: datetime
    tags: tuple[str, ...] = ()
    approved: bool = True
    source: str = "owner"


@dataclass(frozen=True)
class BrandTemplate:
    template_id: str
    brand_label: str
    accent_rgb: tuple[int, int, int] = (255, 255, 255)
    text_rgb: tuple[int, int, int] = (255, 255, 255)
    overlay_alpha: int = 132
    logo_path: Path | None = None
    font_path: Path | None = None


@dataclass(frozen=True)
class TimingEvidence:
    candidate_at: datetime
    score: float
    sample_size: int
    source: str


@dataclass(frozen=True)
class TimingDecision:
    publish_at: datetime | None
    reason: str
    evidence_count: int


@dataclass(frozen=True)
class QCResult:
    passed: bool
    checks: dict[str, bool]
    reasons: tuple[str, ...] = ()


@dataclass(frozen=True)
class ComposedStory:
    output_path: Path
    kind: AssetKind
    width: int
    height: int
    duration_seconds: float | None
    qc: QCResult


@dataclass(frozen=True)
class StoryPublication:
    provider_story_id: str
    status: str
    scheduled_for: datetime | None = None


@dataclass(frozen=True)
class StoryOutcome:
    provider_story_id: str
    metrics: dict[str, float | int | str | None]
    observed_at: datetime


@dataclass(frozen=True)
class StoryRunResult:
    directive_id: str
    status: StoryRunStatus
    capture_brief: CaptureBrief | None = None
    composition: ComposedStory | None = None
    timing: TimingDecision | None = None
    publication: StoryPublication | None = None
    reason: str | None = None


class StoryRenderer(Protocol):
    def compose(
        self,
        *,
        directive: StoryDirective,
        asset: AssetCandidate,
        brand: BrandTemplate,
        output_dir: Path,
    ) -> ComposedStory: ...


class StoryTransport(Protocol):
    async def publish_story(
        self,
        *,
        account_id: str,
        media_path: Path,
        publish_at: datetime | None,
        idempotency_key: str,
    ) -> StoryPublication: ...

    async def get_story_insights(
        self,
        *,
        account_id: str,
        provider_story_id: str,
    ) -> StoryOutcome: ...


class StoryTimingPolicy:
    """Selects evidence-backed timing without social-media folklore."""

    def __init__(self, *, min_sample_size: int = 3, min_score: float = 0.0) -> None:
        self.min_sample_size = min_sample_size
        self.min_score = min_score

    def decide(
        self,
        directive: StoryDirective,
        evidence: Sequence[TimingEvidence],
        *,
        now: datetime | None = None,
    ) -> TimingDecision | None:
        current = now or _utcnow()
        eligible: list[TimingEvidence] = []
        for item in evidence:
            when = item.candidate_at
            if when.tzinfo is None:
                raise ValueError("TimingEvidence.candidate_at must be timezone-aware")
            if when < current:
                continue
            if item.sample_size < self.min_sample_size or item.score < self.min_score:
                continue
            if directive.publish_window_start and when < directive.publish_window_start:
                continue
            if directive.publish_window_end and when > directive.publish_window_end:
                continue
            eligible.append(item)
        if not eligible:
            return None
        selected = max(
            eligible,
            key=lambda item: (item.score, item.sample_size, -item.candidate_at.timestamp()),
        )
        return TimingDecision(
            publish_at=selected.candidate_at,
            reason=f"evidence:{selected.source}",
            evidence_count=selected.sample_size,
        )


class SQLiteStoryStore:
    """Durable Phase-1 Story state; production persistence can move to PostgreSQL."""

    def __init__(self, path: Path) -> None:
        self.path = Path(path)
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self._init_schema()

    def _connect(self) -> sqlite3.Connection:
        db = sqlite3.connect(self.path)
        db.row_factory = sqlite3.Row
        return db

    def _init_schema(self) -> None:
        with self._connect() as db:
            db.executescript(
                """
                CREATE TABLE IF NOT EXISTS story_runs (
                    directive_id TEXT PRIMARY KEY,
                    tenant_id TEXT NOT NULL,
                    account_id TEXT NOT NULL,
                    status TEXT NOT NULL,
                    directive_json TEXT NOT NULL,
                    source_asset_id TEXT,
                    output_path TEXT,
                    qc_json TEXT,
                    publish_at TEXT,
                    provider_story_id TEXT,
                    provider_status TEXT,
                    insights_json TEXT,
                    error TEXT,
                    created_at TEXT NOT NULL,
                    updated_at TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS story_audit (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    directive_id TEXT NOT NULL,
                    tenant_id TEXT NOT NULL,
                    kind TEXT NOT NULL,
                    data_json TEXT NOT NULL,
                    created_at TEXT NOT NULL
                );
                """
            )

    def begin(self, directive: StoryDirective) -> None:
        now = _utcnow().isoformat()
        payload = {
            **asdict(directive),
            "created_at": directive.created_at.isoformat(),
            "preferred_kind": directive.preferred_kind.value if directive.preferred_kind else None,
            "publish_window_start": (
                directive.publish_window_start.isoformat()
                if directive.publish_window_start
                else None
            ),
            "publish_window_end": (
                directive.publish_window_end.isoformat()
                if directive.publish_window_end
                else None
            ),
        }
        with self._connect() as db:
            db.execute(
                """
                INSERT INTO story_runs(
                    directive_id,tenant_id,account_id,status,directive_json,created_at,updated_at
                ) VALUES(?,?,?,?,?,?,?)
                ON CONFLICT(directive_id) DO NOTHING
                """,
                (
                    directive.directive_id,
                    directive.tenant_id,
                    directive.account_id,
                    StoryRunStatus.READY,
                    json.dumps(payload, default=str),
                    now,
                    now,
                ),
            )
            self._audit_in_tx(
                db,
                directive.directive_id,
                directive.tenant_id,
                "directive_received",
                {"goal": directive.goal},
            )

    def update(
        self,
        directive: StoryDirective,
        *,
        status: StoryRunStatus,
        asset: AssetCandidate | None = None,
        composition: ComposedStory | None = None,
        timing: TimingDecision | None = None,
        publication: StoryPublication | None = None,
        error: str | None = None,
    ) -> None:
        qc_json = json.dumps(asdict(composition.qc)) if composition else None
        with self._connect() as db:
            db.execute(
                """
                UPDATE story_runs
                SET status=?,
                    source_asset_id=COALESCE(?,source_asset_id),
                    output_path=COALESCE(?,output_path),
                    qc_json=COALESCE(?,qc_json),
                    publish_at=COALESCE(?,publish_at),
                    provider_story_id=COALESCE(?,provider_story_id),
                    provider_status=COALESCE(?,provider_status),
                    error=?,
                    updated_at=?
                WHERE directive_id=?
                """,
                (
                    status,
                    asset.asset_id if asset else None,
                    str(composition.output_path) if composition else None,
                    qc_json,
                    timing.publish_at.isoformat() if timing and timing.publish_at else None,
                    publication.provider_story_id if publication else None,
                    publication.status if publication else None,
                    error,
                    _utcnow().isoformat(),
                    directive.directive_id,
                ),
            )
            self._audit_in_tx(
                db,
                directive.directive_id,
                directive.tenant_id,
                f"story_{status}",
                {
                    "asset_id": asset.asset_id if asset else None,
                    "provider_story_id": publication.provider_story_id if publication else None,
                    "error": error,
                },
            )

    def record_outcome(
        self,
        *,
        directive_id: str,
        tenant_id: str,
        outcome: StoryOutcome,
    ) -> None:
        payload = {
            "provider_story_id": outcome.provider_story_id,
            "metrics": outcome.metrics,
            "observed_at": outcome.observed_at.isoformat(),
        }
        with self._connect() as db:
            db.execute(
                """
                UPDATE story_runs
                SET insights_json=?,updated_at=?
                WHERE directive_id=?
                """,
                (json.dumps(payload), _utcnow().isoformat(), directive_id),
            )
            self._audit_in_tx(db, directive_id, tenant_id, "story_outcome_recorded", payload)

    def run(self, directive_id: str) -> sqlite3.Row | None:
        with self._connect() as db:
            return db.execute(
                "SELECT * FROM story_runs WHERE directive_id=?",
                (directive_id,),
            ).fetchone()

    def audit_rows(self, directive_id: str) -> list[sqlite3.Row]:
        with self._connect() as db:
            return list(
                db.execute(
                    "SELECT * FROM story_audit WHERE directive_id=? ORDER BY id",
                    (directive_id,),
                )
            )

    def _audit_in_tx(
        self,
        db: sqlite3.Connection,
        directive_id: str,
        tenant_id: str,
        kind: str,
        data: dict[str, Any],
    ) -> None:
        db.execute(
            """
            INSERT INTO story_audit(directive_id,tenant_id,kind,data_json,created_at)
            VALUES(?,?,?,?,?)
            """,
            (
                directive_id,
                tenant_id,
                kind,
                json.dumps(data, default=str),
                _utcnow().isoformat(),
            ),
        )


class StoryCoordinator:
    def __init__(
        self,
        *,
        store: SQLiteStoryStore,
        renderer: StoryRenderer,
        transport: StoryTransport,
        timing_policy: StoryTimingPolicy | None = None,
        output_dir: Path,
    ) -> None:
        self.store = store
        self.renderer = renderer
        self.transport = transport
        self.timing_policy = timing_policy or StoryTimingPolicy()
        self.output_dir = Path(output_dir)

    async def execute(
        self,
        directive: StoryDirective,
        *,
        assets: Sequence[AssetCandidate],
        brand: BrandTemplate,
        timing_evidence: Sequence[TimingEvidence] = (),
        now: datetime | None = None,
    ) -> StoryRunResult:
        self.store.begin(directive)
        asset = self._select_asset(directive, assets)
        if asset is None:
            brief = self._capture_brief(directive)
            self.store.update(
                directive,
                status=StoryRunStatus.CAPTURE_REQUIRED,
                error=brief.reason,
            )
            return StoryRunResult(
                directive_id=directive.directive_id,
                status=StoryRunStatus.CAPTURE_REQUIRED,
                capture_brief=brief,
                reason=brief.reason,
            )

        composition = self.renderer.compose(
            directive=directive,
            asset=asset,
            brand=brand,
            output_dir=self.output_dir,
        )
        if not composition.qc.passed:
            reason = "; ".join(composition.qc.reasons) or "deterministic_qc_failed"
            self.store.update(
                directive,
                status=StoryRunStatus.QC_FAILED,
                asset=asset,
                composition=composition,
                error=reason,
            )
            return StoryRunResult(
                directive_id=directive.directive_id,
                status=StoryRunStatus.QC_FAILED,
                composition=composition,
                reason=reason,
            )

        timing = self.timing_policy.decide(directive, timing_evidence, now=now)
        if timing is None:
            if directive.allow_immediate_if_uncertain:
                timing = TimingDecision(
                    publish_at=None,
                    reason="explicit_immediate_fallback",
                    evidence_count=0,
                )
            else:
                self.store.update(
                    directive,
                    status=StoryRunStatus.TIMING_REQUIRED,
                    asset=asset,
                    composition=composition,
                    error="insufficient_timing_evidence",
                )
                return StoryRunResult(
                    directive_id=directive.directive_id,
                    status=StoryRunStatus.TIMING_REQUIRED,
                    composition=composition,
                    reason="insufficient_timing_evidence",
                )

        idempotency_key = f"story:{directive.directive_id}"
        try:
            publication = await self.transport.publish_story(
                account_id=directive.account_id,
                media_path=composition.output_path,
                publish_at=timing.publish_at,
                idempotency_key=idempotency_key,
            )
        except Exception as exc:
            self.store.update(
                directive,
                status=StoryRunStatus.FAILED,
                asset=asset,
                composition=composition,
                timing=timing,
                error=type(exc).__name__,
            )
            return StoryRunResult(
                directive_id=directive.directive_id,
                status=StoryRunStatus.FAILED,
                composition=composition,
                timing=timing,
                reason=type(exc).__name__,
            )

        self.store.update(
            directive,
            status=StoryRunStatus.PUBLISHED,
            asset=asset,
            composition=composition,
            timing=timing,
            publication=publication,
        )
        return StoryRunResult(
            directive_id=directive.directive_id,
            status=StoryRunStatus.PUBLISHED,
            composition=composition,
            timing=timing,
            publication=publication,
        )

    async def refresh_outcome(
        self,
        *,
        directive_id: str,
        tenant_id: str,
        account_id: str,
    ) -> StoryOutcome:
        row = self.store.run(directive_id)
        if row is None or not row["provider_story_id"]:
            raise KeyError(directive_id)
        outcome = await self.transport.get_story_insights(
            account_id=account_id,
            provider_story_id=str(row["provider_story_id"]),
        )
        self.store.record_outcome(
            directive_id=directive_id,
            tenant_id=tenant_id,
            outcome=outcome,
        )
        return outcome

    def _select_asset(
        self,
        directive: StoryDirective,
        assets: Sequence[AssetCandidate],
    ) -> AssetCandidate | None:
        required_tags = set(directive.relevant_tags)
        ranked: list[tuple[int, float, AssetCandidate]] = []
        for asset in assets:
            if not asset.approved or not asset.path.exists():
                continue
            if directive.preferred_kind and asset.kind != directive.preferred_kind:
                continue
            overlap = len(required_tags.intersection(asset.tags))
            if required_tags and overlap == 0:
                continue
            ranked.append((overlap, asset.captured_at.timestamp(), asset))
        if not ranked:
            return None
        ranked.sort(key=lambda row: (row[0], row[1]), reverse=True)
        return ranked[0][2]

    def _capture_brief(self, directive: StoryDirective) -> CaptureBrief:
        kind = directive.preferred_kind or AssetKind.IMAGE
        instructions = [
            "Capture the real work/product/service relevant to this directive.",
            "Use vertical 9:16 framing with the primary subject away from UI-safe edges.",
            "Avoid screenshots, watermarks, confidential data, and unapproved customer likenesses.",
        ]
        if kind == AssetKind.VIDEO:
            instructions.append(
                "Use a steady short vertical clip; avoid music/rights-sensitive audio unless approved."
            )
        return CaptureBrief(
            directive_id=directive.directive_id,
            preferred_kind=kind,
            orientation="9:16",
            instructions=tuple(instructions),
            reason="no_suitable_approved_asset",
        )
