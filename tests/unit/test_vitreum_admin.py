from __future__ import annotations

from dataclasses import dataclass, field

import pytest

from goose_video_studio.vitreum_admin import (
    AdminContext,
    AdminCore,
    ConversationMessage,
    MessageDirection,
    ModelDecision,
    SQLiteAdminStore,
    VerifiedInboundDM,
)


@dataclass
class CapturingModel:
    decision: ModelDecision
    calls: list[AdminContext] = field(default_factory=list)

    async def draft_reply(self, context: AdminContext) -> ModelDecision:
        self.calls.append(context)
        return self.decision


@dataclass
class FakeTransport:
    fail_count: int = 0
    calls: list[dict[str, str]] = field(default_factory=list)
    delivered_by_key: dict[str, str] = field(default_factory=dict)

    async def send_reply(
        self,
        *,
        tenant_id: str,
        account_id: str,
        conversation_id: str,
        text: str,
        reply_to_message_id: str,
        idempotency_key: str,
    ) -> str:
        self.calls.append(
            {
                "tenant_id": tenant_id,
                "account_id": account_id,
                "conversation_id": conversation_id,
                "text": text,
                "reply_to_message_id": reply_to_message_id,
                "idempotency_key": idempotency_key,
            }
        )
        if self.fail_count:
            self.fail_count -= 1
            raise RuntimeError("provider unavailable")
        if idempotency_key not in self.delivered_by_key:
            self.delivered_by_key[idempotency_key] = f"out-{len(self.delivered_by_key) + 1}"
        return self.delivered_by_key[idempotency_key]


def inbound_event(*, event_id: str = "evt-1", message_id: str = "msg-1") -> VerifiedInboundDM:
    return VerifiedInboundDM(
        event_id=event_id,
        tenant_id="tenant-a",
        account_id="zernio-account-a",
        conversation_id="conv-1",
        message_id=message_id,
        sender_id="ig-customer-1",
        text="What time are you open tomorrow?",
        observed_at="2026-11-20T18:00:00+00:00",
        signature_verified=True,
    )


@pytest.mark.asyncio
async def test_fresh_dm_is_durable_then_grounded_reply_uses_truth_history_and_style(tmp_path):
    db_path = tmp_path / "admin.sqlite3"
    store = SQLiteAdminStore(db_path)
    store.add_business_fact(
        "tenant-a",
        "hours",
        "Open 09:00-17:00 Monday through Friday.",
        source="owner_approved",
    )
    historical = ConversationMessage(
        provider_message_id="hist-owner-1",
        conversation_id="conv-1",
        direction=MessageDirection.OUTBOUND,
        text="Absolutely — happy to help.",
        observed_at="2026-11-19T12:00:00+00:00",
        is_owner=True,
    )
    bootstrap_model = CapturingModel(
        ModelDecision(
            reply_text="unused",
            confidence=1.0,
        )
    )
    bootstrap_transport = FakeTransport()
    bootstrap = AdminCore(
        store=store,
        model=bootstrap_model,
        transport=bootstrap_transport,
    )
    bootstrap.ingest_historical_message("tenant-a", historical)

    event = inbound_event()
    assert bootstrap.ingest_provider_event(event) is True
    assert bootstrap.ingest_provider_event(event) is False

    # Ingestion must only persist/dedupe. It must not run model inference or send.
    assert bootstrap_model.calls == []
    assert bootstrap_transport.calls == []

    # Reopen the same SQLite file to prove that a process restart does not lose the event.
    reopened = SQLiteAdminStore(db_path)
    model = CapturingModel(
        ModelDecision(
            reply_text="We're open 09:00-17:00 Monday through Friday.",
            confidence=0.97,
            used_truth_keys=["hours"],
        )
    )
    transport = FakeTransport()
    core = AdminCore(store=reopened, model=model, transport=transport)

    result = await core.process_next()

    assert result is not None
    assert result.status == "sent"
    assert result.provider_message_id == "out-1"
    assert len(model.calls) == 1
    context = model.calls[0]
    assert context.business_truth == {
        "hours": "Open 09:00-17:00 Monday through Friday."
    }
    assert context.style_examples == ["Absolutely — happy to help."]
    assert [message.provider_message_id for message in context.recent_messages] == [
        "hist-owner-1",
        "msg-1",
    ]
    assert transport.calls[0]["reply_to_message_id"] == "msg-1"
    assert transport.calls[0]["idempotency_key"] == "admin-reply:evt-1"

    audit_kinds = [row["kind"] for row in reopened.audit_rows("tenant-a")]
    assert audit_kinds == ["provider_event_ingested", "automatic_reply_sent"]


@pytest.mark.asyncio
async def test_historical_style_and_candidates_do_not_become_business_truth_without_approval(
    tmp_path,
):
    store = SQLiteAdminStore(tmp_path / "admin.sqlite3")
    model = CapturingModel(
        ModelDecision(
            reply_text="Thanks for asking.",
            confidence=0.9,
        )
    )
    transport = FakeTransport()
    core = AdminCore(store=store, model=model, transport=transport)

    historical = ConversationMessage(
        provider_message_id="hist-owner-price",
        conversation_id="conv-old",
        direction=MessageDirection.OUTBOUND,
        text="My usual tone is short and friendly. Haircuts are $50.",
        observed_at="2026-10-01T12:00:00+00:00",
        is_owner=True,
    )
    assert core.ingest_historical_message(
        "tenant-a",
        historical,
        knowledge_candidates=["Haircuts are $50."],
    )

    assert store.business_truth("tenant-a") == {}
    assert store.style_examples("tenant-a") == [
        "My usual tone is short and friendly. Haircuts are $50."
    ]
    assert store.pending_candidates("tenant-a") == ["Haircuts are $50."]

    candidate_id = None
    with store._connect() as db:
        row = db.execute(
            """
            SELECT candidate_id FROM knowledge_candidates
            WHERE tenant_id=? AND status='pending'
            """,
            ("tenant-a",),
        ).fetchone()
        assert row is not None
        candidate_id = str(row["candidate_id"])

    store.approve_candidate(
        "tenant-a",
        candidate_id,
        truth_key="haircut_price",
    )
    assert store.business_truth("tenant-a") == {"haircut_price": "Haircuts are $50."}


@pytest.mark.asyncio
async def test_low_confidence_or_unapproved_fact_escalates_without_send(tmp_path):
    store = SQLiteAdminStore(tmp_path / "admin.sqlite3")
    store.add_business_fact(
        "tenant-a",
        "hours",
        "Open 09:00-17:00 Monday through Friday.",
        source="owner_approved",
    )
    model = CapturingModel(
        ModelDecision(
            reply_text="The service costs $99.",
            confidence=0.95,
            used_truth_keys=["unapproved_price"],
            knowledge_candidates=["The service may cost $99."],
        )
    )
    transport = FakeTransport()
    core = AdminCore(store=store, model=model, transport=transport)

    assert core.ingest_provider_event(inbound_event())
    result = await core.process_next()

    assert result is not None
    assert result.status == "escalated"
    assert result.reason == "unapproved_truth_reference:unapproved_price"
    assert transport.calls == []
    assert store.business_truth("tenant-a") == {
        "hours": "Open 09:00-17:00 Monday through Friday."
    }
    assert store.pending_candidates("tenant-a") == ["The service may cost $99."]

    with store._connect() as db:
        row = db.execute(
            "SELECT reason,state FROM escalations WHERE event_id='evt-1'"
        ).fetchone()
        assert row is not None
        assert row["reason"] == "unapproved_truth_reference:unapproved_price"
        assert row["state"] == "open"


@pytest.mark.asyncio
async def test_provider_outage_reuses_same_command_and_recovers_without_duplicate_model_call(
    tmp_path,
):
    store = SQLiteAdminStore(tmp_path / "admin.sqlite3")
    store.add_business_fact(
        "tenant-a",
        "hours",
        "Open 09:00-17:00 Monday through Friday.",
        source="owner_approved",
    )
    model = CapturingModel(
        ModelDecision(
            reply_text="We're open 09:00-17:00 Monday through Friday.",
            confidence=0.99,
            used_truth_keys=["hours"],
        )
    )
    transport = FakeTransport(fail_count=1)
    core = AdminCore(store=store, model=model, transport=transport)

    assert core.ingest_provider_event(inbound_event())

    first = await core.process_next()
    assert first is not None
    assert first.status == "retryable"
    assert len(model.calls) == 1
    assert len(transport.calls) == 1

    second = await core.process_next()
    assert second is not None
    assert second.status == "sent"
    assert len(model.calls) == 1
    assert len(transport.calls) == 2
    assert transport.calls[0]["idempotency_key"] == transport.calls[1]["idempotency_key"]
    assert second.provider_message_id == "out-1"

    assert await core.process_next() is None


def test_unverified_provider_event_is_rejected_before_persistence(tmp_path):
    store = SQLiteAdminStore(tmp_path / "admin.sqlite3")
    core = AdminCore(
        store=store,
        model=CapturingModel(ModelDecision(reply_text="x", confidence=1.0)),
        transport=FakeTransport(),
    )
    event = inbound_event().model_copy(update={"signature_verified": False})

    with pytest.raises(ValueError, match="signature-verified"):
        core.ingest_provider_event(event)

    assert store.next_pending_event() is None
