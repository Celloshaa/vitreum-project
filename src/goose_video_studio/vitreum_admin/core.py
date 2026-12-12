from __future__ import annotations

import json
import sqlite3
import uuid
from collections.abc import Iterable
from datetime import UTC, datetime
from enum import StrEnum
from pathlib import Path
from typing import Protocol

from pydantic import BaseModel, Field


def _utcnow() -> str:
    return datetime.now(UTC).isoformat()


class MessageDirection(StrEnum):
    INBOUND = "inbound"
    OUTBOUND = "outbound"


class KnowledgeCandidateStatus(StrEnum):
    PENDING = "pending"
    APPROVED = "approved"
    REJECTED = "rejected"


class ResponseCommandStatus(StrEnum):
    PENDING = "pending"
    RETRYABLE = "retryable"
    SENT = "sent"
    ESCALATED = "escalated"


class VerifiedInboundDM(BaseModel):
    event_id: str
    tenant_id: str
    account_id: str
    conversation_id: str
    message_id: str
    sender_id: str
    text: str
    observed_at: str
    signature_verified: bool = True


class ConversationMessage(BaseModel):
    provider_message_id: str
    conversation_id: str
    direction: MessageDirection
    text: str
    observed_at: str
    is_owner: bool = False


class AdminContext(BaseModel):
    tenant_id: str
    conversation_id: str
    inbound_message: ConversationMessage
    business_truth: dict[str, str]
    recent_messages: list[ConversationMessage]
    style_examples: list[str]
    pending_knowledge_candidates: list[str]


class ModelDecision(BaseModel):
    reply_text: str | None = None
    confidence: float = Field(ge=0.0, le=1.0)
    used_truth_keys: list[str] = Field(default_factory=list)
    knowledge_candidates: list[str] = Field(default_factory=list)
    escalate_reason: str | None = None


class ProcessResult(BaseModel):
    event_id: str
    status: str
    command_id: str | None = None
    provider_message_id: str | None = None
    reason: str | None = None


class ResponseModel(Protocol):
    async def draft_reply(self, context: AdminContext) -> ModelDecision: ...


class SocialTransport(Protocol):
    async def send_reply(
        self,
        *,
        tenant_id: str,
        account_id: str,
        conversation_id: str,
        text: str,
        reply_to_message_id: str,
        idempotency_key: str,
    ) -> str: ...


class SQLiteAdminStore:
    """Small durable Phase-1 store behind an interface that can later move to PostgreSQL."""

    def __init__(self, path: str | Path) -> None:
        self.path = Path(path)
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self._ensure_schema()

    def _connect(self) -> sqlite3.Connection:
        db = sqlite3.connect(self.path)
        db.row_factory = sqlite3.Row
        db.execute("PRAGMA foreign_keys=ON")
        db.execute("PRAGMA journal_mode=WAL")
        return db

    def _ensure_schema(self) -> None:
        with self._connect() as db:
            db.executescript(
                """
                CREATE TABLE IF NOT EXISTS business_truth (
                    tenant_id TEXT NOT NULL,
                    key TEXT NOT NULL,
                    value TEXT NOT NULL,
                    source TEXT NOT NULL,
                    updated_at TEXT NOT NULL,
                    PRIMARY KEY (tenant_id, key)
                );

                CREATE TABLE IF NOT EXISTS conversation_messages (
                    tenant_id TEXT NOT NULL,
                    conversation_id TEXT NOT NULL,
                    provider_message_id TEXT NOT NULL,
                    direction TEXT NOT NULL,
                    text TEXT NOT NULL,
                    observed_at TEXT NOT NULL,
                    is_owner INTEGER NOT NULL DEFAULT 0,
                    PRIMARY KEY (tenant_id, provider_message_id)
                );
                CREATE INDEX IF NOT EXISTS idx_messages_conversation
                    ON conversation_messages(tenant_id, conversation_id, observed_at);

                CREATE TABLE IF NOT EXISTS style_examples (
                    tenant_id TEXT NOT NULL,
                    example_id TEXT NOT NULL,
                    conversation_id TEXT,
                    text TEXT NOT NULL,
                    source_message_id TEXT,
                    created_at TEXT NOT NULL,
                    PRIMARY KEY (tenant_id, example_id)
                );

                CREATE TABLE IF NOT EXISTS knowledge_candidates (
                    tenant_id TEXT NOT NULL,
                    candidate_id TEXT NOT NULL,
                    claim TEXT NOT NULL,
                    source_message_id TEXT,
                    status TEXT NOT NULL,
                    created_at TEXT NOT NULL,
                    approved_at TEXT,
                    PRIMARY KEY (tenant_id, candidate_id)
                );

                CREATE TABLE IF NOT EXISTS provider_events (
                    event_id TEXT PRIMARY KEY,
                    tenant_id TEXT NOT NULL,
                    account_id TEXT NOT NULL,
                    event_type TEXT NOT NULL,
                    conversation_id TEXT NOT NULL,
                    provider_message_id TEXT NOT NULL,
                    sender_id TEXT NOT NULL,
                    text TEXT NOT NULL,
                    observed_at TEXT NOT NULL,
                    received_at TEXT NOT NULL,
                    processed_at TEXT,
                    last_error TEXT,
                    attempt_count INTEGER NOT NULL DEFAULT 0
                );
                CREATE INDEX IF NOT EXISTS idx_provider_events_pending
                    ON provider_events(processed_at, received_at);

                CREATE TABLE IF NOT EXISTS response_commands (
                    command_id TEXT PRIMARY KEY,
                    event_id TEXT NOT NULL UNIQUE REFERENCES provider_events(event_id),
                    tenant_id TEXT NOT NULL,
                    status TEXT NOT NULL,
                    response_text TEXT NOT NULL,
                    confidence REAL NOT NULL,
                    used_truth_keys TEXT NOT NULL,
                    idempotency_key TEXT NOT NULL UNIQUE,
                    attempt_count INTEGER NOT NULL DEFAULT 0,
                    last_error TEXT,
                    provider_message_id TEXT,
                    created_at TEXT NOT NULL,
                    sent_at TEXT
                );

                CREATE TABLE IF NOT EXISTS escalations (
                    escalation_id TEXT PRIMARY KEY,
                    event_id TEXT NOT NULL UNIQUE REFERENCES provider_events(event_id),
                    tenant_id TEXT NOT NULL,
                    reason TEXT NOT NULL,
                    state TEXT NOT NULL,
                    created_at TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS admin_audit (
                    audit_id INTEGER PRIMARY KEY AUTOINCREMENT,
                    tenant_id TEXT NOT NULL,
                    event_id TEXT,
                    kind TEXT NOT NULL,
                    payload_json TEXT NOT NULL,
                    created_at TEXT NOT NULL
                );
                """
            )

    def add_business_fact(self, tenant_id: str, key: str, value: str, *, source: str) -> None:
        with self._connect() as db:
            db.execute(
                """
                INSERT INTO business_truth(tenant_id,key,value,source,updated_at)
                VALUES(?,?,?,?,?)
                ON CONFLICT(tenant_id,key) DO UPDATE SET
                    value=excluded.value,
                    source=excluded.source,
                    updated_at=excluded.updated_at
                """,
                (tenant_id, key, value, source, _utcnow()),
            )

    def business_truth(self, tenant_id: str) -> dict[str, str]:
        with self._connect() as db:
            rows = db.execute(
                "SELECT key,value FROM business_truth WHERE tenant_id=? ORDER BY key",
                (tenant_id,),
            ).fetchall()
        return {str(row["key"]): str(row["value"]) for row in rows}

    def add_style_example(
        self,
        tenant_id: str,
        text: str,
        *,
        conversation_id: str | None = None,
        source_message_id: str | None = None,
    ) -> str:
        example_id = str(uuid.uuid4())
        with self._connect() as db:
            db.execute(
                """
                INSERT INTO style_examples(
                    tenant_id,example_id,conversation_id,text,source_message_id,created_at
                ) VALUES(?,?,?,?,?,?)
                """,
                (
                    tenant_id,
                    example_id,
                    conversation_id,
                    text,
                    source_message_id,
                    _utcnow(),
                ),
            )
        return example_id

    def style_examples(self, tenant_id: str, *, limit: int = 8) -> list[str]:
        with self._connect() as db:
            rows = db.execute(
                """
                SELECT text FROM style_examples
                WHERE tenant_id=?
                ORDER BY created_at DESC
                LIMIT ?
                """,
                (tenant_id, limit),
            ).fetchall()
        return [str(row["text"]) for row in rows]

    def add_knowledge_candidate(
        self, tenant_id: str, claim: str, *, source_message_id: str | None = None
    ) -> str:
        candidate_id = str(uuid.uuid4())
        with self._connect() as db:
            db.execute(
                """
                INSERT INTO knowledge_candidates(
                    tenant_id,candidate_id,claim,source_message_id,status,created_at
                ) VALUES(?,?,?,?,?,?)
                """,
                (
                    tenant_id,
                    candidate_id,
                    claim,
                    source_message_id,
                    KnowledgeCandidateStatus.PENDING,
                    _utcnow(),
                ),
            )
        return candidate_id

    def pending_candidates(self, tenant_id: str, *, limit: int = 20) -> list[str]:
        with self._connect() as db:
            rows = db.execute(
                """
                SELECT claim FROM knowledge_candidates
                WHERE tenant_id=? AND status=?
                ORDER BY created_at DESC
                LIMIT ?
                """,
                (tenant_id, KnowledgeCandidateStatus.PENDING, limit),
            ).fetchall()
        return [str(row["claim"]) for row in rows]

    def approve_candidate(
        self, tenant_id: str, candidate_id: str, *, truth_key: str, source: str = "owner_approved"
    ) -> None:
        with self._connect() as db:
            row = db.execute(
                """
                SELECT claim,status FROM knowledge_candidates
                WHERE tenant_id=? AND candidate_id=?
                """,
                (tenant_id, candidate_id),
            ).fetchone()
            if row is None:
                raise KeyError(candidate_id)
            if str(row["status"]) != KnowledgeCandidateStatus.PENDING:
                raise ValueError("Knowledge candidate is not pending")
            now = _utcnow()
            db.execute(
                """
                UPDATE knowledge_candidates
                SET status=?,approved_at=?
                WHERE tenant_id=? AND candidate_id=?
                """,
                (KnowledgeCandidateStatus.APPROVED, now, tenant_id, candidate_id),
            )
            db.execute(
                """
                INSERT INTO business_truth(tenant_id,key,value,source,updated_at)
                VALUES(?,?,?,?,?)
                ON CONFLICT(tenant_id,key) DO UPDATE SET
                    value=excluded.value,
                    source=excluded.source,
                    updated_at=excluded.updated_at
                """,
                (tenant_id, truth_key, str(row["claim"]), source, now),
            )

    def add_message(self, tenant_id: str, message: ConversationMessage) -> bool:
        with self._connect() as db:
            cursor = db.execute(
                """
                INSERT OR IGNORE INTO conversation_messages(
                    tenant_id,conversation_id,provider_message_id,direction,text,observed_at,is_owner
                ) VALUES(?,?,?,?,?,?,?)
                """,
                (
                    tenant_id,
                    message.conversation_id,
                    message.provider_message_id,
                    message.direction,
                    message.text,
                    message.observed_at,
                    1 if message.is_owner else 0,
                ),
            )
        return cursor.rowcount == 1

    def recent_messages(
        self, tenant_id: str, conversation_id: str, *, limit: int = 20
    ) -> list[ConversationMessage]:
        with self._connect() as db:
            rows = db.execute(
                """
                SELECT provider_message_id,conversation_id,direction,text,observed_at,is_owner
                FROM conversation_messages
                WHERE tenant_id=? AND conversation_id=?
                ORDER BY observed_at DESC
                LIMIT ?
                """,
                (tenant_id, conversation_id, limit),
            ).fetchall()
        messages = [
            ConversationMessage(
                provider_message_id=str(row["provider_message_id"]),
                conversation_id=str(row["conversation_id"]),
                direction=MessageDirection(str(row["direction"])),
                text=str(row["text"]),
                observed_at=str(row["observed_at"]),
                is_owner=bool(row["is_owner"]),
            )
            for row in rows
        ]
        messages.reverse()
        return messages

    def ingest_verified_event(self, event: VerifiedInboundDM) -> bool:
        if not event.signature_verified:
            raise ValueError("Provider event must be signature-verified before Admin ingestion")

        received_at = _utcnow()
        with self._connect() as db:
            cursor = db.execute(
                """
                INSERT OR IGNORE INTO provider_events(
                    event_id,tenant_id,account_id,event_type,conversation_id,
                    provider_message_id,sender_id,text,observed_at,received_at
                ) VALUES(?,?,?,?,?,?,?,?,?,?)
                """,
                (
                    event.event_id,
                    event.tenant_id,
                    event.account_id,
                    "message.received",
                    event.conversation_id,
                    event.message_id,
                    event.sender_id,
                    event.text,
                    event.observed_at,
                    received_at,
                ),
            )
            inserted = cursor.rowcount == 1
            if inserted:
                db.execute(
                    """
                    INSERT OR IGNORE INTO conversation_messages(
                        tenant_id,conversation_id,provider_message_id,direction,text,observed_at,is_owner
                    ) VALUES(?,?,?,?,?,?,0)
                    """,
                    (
                        event.tenant_id,
                        event.conversation_id,
                        event.message_id,
                        MessageDirection.INBOUND,
                        event.text,
                        event.observed_at,
                    ),
                )
                self._audit_in_tx(
                    db,
                    event.tenant_id,
                    event.event_id,
                    "provider_event_ingested",
                    {"event_type": "message.received", "message_id": event.message_id},
                )
        return inserted

    def next_pending_event(self) -> sqlite3.Row | None:
        with self._connect() as db:
            return db.execute(
                """
                SELECT * FROM provider_events
                WHERE processed_at IS NULL
                ORDER BY received_at,event_id
                LIMIT 1
                """
            ).fetchone()

    def command_for_event(self, event_id: str) -> sqlite3.Row | None:
        with self._connect() as db:
            return db.execute(
                "SELECT * FROM response_commands WHERE event_id=?",
                (event_id,),
            ).fetchone()

    def create_response_command(
        self,
        *,
        event_id: str,
        tenant_id: str,
        response_text: str,
        confidence: float,
        used_truth_keys: Iterable[str],
    ) -> sqlite3.Row:
        command_id = str(uuid.uuid4())
        idempotency_key = f"admin-reply:{event_id}"
        with self._connect() as db:
            db.execute(
                """
                INSERT OR IGNORE INTO response_commands(
                    command_id,event_id,tenant_id,status,response_text,confidence,
                    used_truth_keys,idempotency_key,created_at
                ) VALUES(?,?,?,?,?,?,?,?,?)
                """,
                (
                    command_id,
                    event_id,
                    tenant_id,
                    ResponseCommandStatus.PENDING,
                    response_text,
                    confidence,
                    json.dumps(sorted(set(used_truth_keys))),
                    idempotency_key,
                    _utcnow(),
                ),
            )
            row = db.execute(
                "SELECT * FROM response_commands WHERE event_id=?",
                (event_id,),
            ).fetchone()
        assert row is not None
        return row

    def mark_retryable(self, event_id: str, command_id: str, error: str) -> None:
        with self._connect() as db:
            db.execute(
                """
                UPDATE response_commands
                SET status=?,attempt_count=attempt_count+1,last_error=?
                WHERE command_id=?
                """,
                (ResponseCommandStatus.RETRYABLE, error, command_id),
            )
            db.execute(
                """
                UPDATE provider_events
                SET last_error=?,attempt_count=attempt_count+1
                WHERE event_id=?
                """,
                (error, event_id),
            )
            row = db.execute(
                "SELECT tenant_id FROM provider_events WHERE event_id=?",
                (event_id,),
            ).fetchone()
            if row:
                self._audit_in_tx(
                    db,
                    str(row["tenant_id"]),
                    event_id,
                    "provider_send_failed",
                    {"command_id": command_id, "error": error},
                )

    def mark_sent(
        self,
        *,
        event_id: str,
        command_id: str,
        provider_message_id: str,
        conversation_id: str,
        tenant_id: str,
        response_text: str,
    ) -> None:
        now = _utcnow()
        with self._connect() as db:
            db.execute(
                """
                UPDATE response_commands
                SET status=?,provider_message_id=?,attempt_count=attempt_count+1,
                    last_error=NULL,sent_at=?
                WHERE command_id=?
                """,
                (ResponseCommandStatus.SENT, provider_message_id, now, command_id),
            )
            db.execute(
                "UPDATE provider_events SET processed_at=?,last_error=NULL WHERE event_id=?",
                (now, event_id),
            )
            db.execute(
                """
                INSERT OR IGNORE INTO conversation_messages(
                    tenant_id,conversation_id,provider_message_id,direction,text,observed_at,is_owner
                ) VALUES(?,?,?,?,?,?,1)
                """,
                (
                    tenant_id,
                    conversation_id,
                    provider_message_id,
                    MessageDirection.OUTBOUND,
                    response_text,
                    now,
                ),
            )
            self._audit_in_tx(
                db,
                tenant_id,
                event_id,
                "automatic_reply_sent",
                {"command_id": command_id, "provider_message_id": provider_message_id},
            )

    def escalate(self, event_id: str, tenant_id: str, reason: str) -> str:
        escalation_id = str(uuid.uuid4())
        now = _utcnow()
        with self._connect() as db:
            db.execute(
                """
                INSERT OR IGNORE INTO escalations(
                    escalation_id,event_id,tenant_id,reason,state,created_at
                ) VALUES(?,?,?,?,?,?)
                """,
                (escalation_id, event_id, tenant_id, reason, "open", now),
            )
            db.execute(
                """
                UPDATE provider_events
                SET processed_at=?,last_error=NULL
                WHERE event_id=?
                """,
                (now, event_id),
            )
            self._audit_in_tx(
                db,
                tenant_id,
                event_id,
                "response_escalated",
                {"reason": reason},
            )
        return escalation_id

    def audit_rows(self, tenant_id: str) -> list[sqlite3.Row]:
        with self._connect() as db:
            return db.execute(
                """
                SELECT * FROM admin_audit
                WHERE tenant_id=?
                ORDER BY audit_id
                """,
                (tenant_id,),
            ).fetchall()

    @staticmethod
    def _audit_in_tx(
        db: sqlite3.Connection,
        tenant_id: str,
        event_id: str | None,
        kind: str,
        payload: dict[str, object],
    ) -> None:
        db.execute(
            """
            INSERT INTO admin_audit(tenant_id,event_id,kind,payload_json,created_at)
            VALUES(?,?,?,?,?)
            """,
            (tenant_id, event_id, kind, json.dumps(payload, sort_keys=True), _utcnow()),
        )


class AdminCore:
    """Provider-neutral realtime DM intelligence above a verified social transport boundary."""

    def __init__(
        self,
        *,
        store: SQLiteAdminStore,
        model: ResponseModel,
        transport: SocialTransport,
        min_confidence: float = 0.75,
        history_limit: int = 20,
        style_limit: int = 8,
    ) -> None:
        self.store = store
        self.model = model
        self.transport = transport
        self.min_confidence = min_confidence
        self.history_limit = history_limit
        self.style_limit = style_limit

    def ingest_provider_event(self, event: VerifiedInboundDM) -> bool:
        """Durably ingest and dedupe only; model inference/send happens in the worker."""
        return self.store.ingest_verified_event(event)

    def ingest_historical_message(
        self,
        tenant_id: str,
        message: ConversationMessage,
        *,
        knowledge_candidates: Iterable[str] = (),
    ) -> bool:
        inserted = self.store.add_message(tenant_id, message)
        if inserted and message.is_owner:
            self.store.add_style_example(
                tenant_id,
                message.text,
                conversation_id=message.conversation_id,
                source_message_id=message.provider_message_id,
            )
        if inserted:
            for claim in knowledge_candidates:
                self.store.add_knowledge_candidate(
                    tenant_id,
                    claim,
                    source_message_id=message.provider_message_id,
                )
        return inserted

    async def process_next(self) -> ProcessResult | None:
        event = self.store.next_pending_event()
        if event is None:
            return None

        event_id = str(event["event_id"])
        tenant_id = str(event["tenant_id"])
        command = self.store.command_for_event(event_id)

        if command is None:
            context = self._context_for_event(event)
            decision = await self.model.draft_reply(context)

            for claim in decision.knowledge_candidates:
                self.store.add_knowledge_candidate(
                    tenant_id,
                    claim,
                    source_message_id=str(event["provider_message_id"]),
                )

            reason = self._policy_block_reason(context, decision)
            if reason is not None:
                self.store.escalate(event_id, tenant_id, reason)
                return ProcessResult(event_id=event_id, status="escalated", reason=reason)

            assert decision.reply_text is not None
            command = self.store.create_response_command(
                event_id=event_id,
                tenant_id=tenant_id,
                response_text=decision.reply_text,
                confidence=decision.confidence,
                used_truth_keys=decision.used_truth_keys,
            )

        status = str(command["status"])
        if status == ResponseCommandStatus.SENT:
            return ProcessResult(
                event_id=event_id,
                status="sent",
                command_id=str(command["command_id"]),
                provider_message_id=str(command["provider_message_id"]),
            )
        if status == ResponseCommandStatus.ESCALATED:
            return ProcessResult(
                event_id=event_id,
                status="escalated",
                command_id=str(command["command_id"]),
            )

        command_id = str(command["command_id"])
        try:
            provider_message_id = await self.transport.send_reply(
                tenant_id=tenant_id,
                account_id=str(event["account_id"]),
                conversation_id=str(event["conversation_id"]),
                text=str(command["response_text"]),
                reply_to_message_id=str(event["provider_message_id"]),
                idempotency_key=str(command["idempotency_key"]),
            )
        except Exception as exc:  # noqa: BLE001 - transport adapters normalize later
            self.store.mark_retryable(event_id, command_id, type(exc).__name__)
            return ProcessResult(
                event_id=event_id,
                status="retryable",
                command_id=command_id,
                reason=type(exc).__name__,
            )

        self.store.mark_sent(
            event_id=event_id,
            command_id=command_id,
            provider_message_id=provider_message_id,
            conversation_id=str(event["conversation_id"]),
            tenant_id=tenant_id,
            response_text=str(command["response_text"]),
        )
        return ProcessResult(
            event_id=event_id,
            status="sent",
            command_id=command_id,
            provider_message_id=provider_message_id,
        )

    def _context_for_event(self, event: sqlite3.Row) -> AdminContext:
        tenant_id = str(event["tenant_id"])
        conversation_id = str(event["conversation_id"])
        recent = self.store.recent_messages(
            tenant_id,
            conversation_id,
            limit=self.history_limit,
        )
        inbound = next(
            (
                message
                for message in reversed(recent)
                if message.provider_message_id == str(event["provider_message_id"])
            ),
            None,
        )
        if inbound is None:
            inbound = ConversationMessage(
                provider_message_id=str(event["provider_message_id"]),
                conversation_id=conversation_id,
                direction=MessageDirection.INBOUND,
                text=str(event["text"]),
                observed_at=str(event["observed_at"]),
            )
        return AdminContext(
            tenant_id=tenant_id,
            conversation_id=conversation_id,
            inbound_message=inbound,
            business_truth=self.store.business_truth(tenant_id),
            recent_messages=recent,
            style_examples=self.store.style_examples(tenant_id, limit=self.style_limit),
            pending_knowledge_candidates=self.store.pending_candidates(tenant_id),
        )

    def _policy_block_reason(
        self, context: AdminContext, decision: ModelDecision
    ) -> str | None:
        if decision.escalate_reason:
            return f"model_escalation:{decision.escalate_reason}"
        if decision.confidence < self.min_confidence:
            return "low_confidence"
        if not decision.reply_text or not decision.reply_text.strip():
            return "empty_reply"

        approved = set(context.business_truth)
        unknown_keys = sorted(set(decision.used_truth_keys) - approved)
        if unknown_keys:
            return "unapproved_truth_reference:" + ",".join(unknown_keys)
        return None
