from __future__ import annotations

import asyncio
import sys
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

import pytest

POC = Path(__file__).resolve().parents[2] / "poc" / "zernio_connection"
if str(POC) not in sys.path:
    sys.path.insert(0, str(POC))

from admin_runtime import AdminRuntime  # noqa: E402


@dataclass
class FakeMessagesResource:
    calls: list[dict[str, Any]] = field(default_factory=list)

    async def asend_inbox_message(
        self,
        conversation_id: str,
        account_id: str,
        *,
        idempotency_key: str | None = None,
        message: str | None = None,
        **kwargs: Any,
    ) -> dict[str, Any]:
        self.calls.append(
            {
                "conversation_id": conversation_id,
                "account_id": account_id,
                "idempotency_key": idempotency_key,
                "message": message,
                "kwargs": kwargs,
            }
        )
        return {
            "success": True,
            "data": {
                "messageId": "ig-platform-out-qa-1",
                "conversationId": conversation_id,
            },
        }


@dataclass
class FakeSDK:
    messages: FakeMessagesResource = field(default_factory=FakeMessagesResource)


def inbound_payload(text: str, *, event_id: str = "evt-live-1") -> dict[str, Any]:
    return {
        "id": event_id,
        "event": "message.received",
        "timestamp": "2026-11-24T19:00:01+00:00",
        "account": {
            "id": "zernio-account-qa",
            "accountId": "zernio-account-qa",
            "platform": "instagram",
            "username": "vitreum_2",
        },
        "conversation": {
            "id": "conv-live-1",
            "platform": "instagram",
            "participantId": "ig-user-qa",
        },
        "message": {
            "id": "zernio-message-live-1",
            "conversationId": "conv-live-1",
            "platform": "instagram",
            "platformMessageId": "ig-platform-in-live-1",
            "direction": "incoming",
            "text": text,
            "attachments": [],
            "sender": {"id": "ig-user-qa", "username": "customer"},
            "sentAt": "2026-11-24T19:00:00+00:00",
            "isRead": False,
        },
    }


async def wait_for_audit(runtime: AdminRuntime, tenant_id: str, kind: str) -> None:
    for _ in range(100):
        if any(row["kind"] == kind for row in runtime.store.audit_rows(tenant_id)):
            return
        await asyncio.sleep(0.01)
    raise AssertionError(f"audit kind not observed: {kind}")


@pytest.mark.asyncio
async def test_live_runtime_worker_sends_only_grounded_business_truth(tmp_path):
    sdk = FakeSDK()
    runtime = AdminRuntime(state_dir=tmp_path, zernio_sdk=sdk, retry_delay_seconds=0.01)
    runtime.store.add_business_fact(
        "tenant-a",
        "hours",
        "For this QA fixture, hours are 09:00-17:00 Monday-Friday.",
        source="qa_acceptance_fixture",
    )
    runtime.store.add_style_example("tenant-a", "Short and direct, please.")

    runtime.start()
    try:
        assert runtime.ingest_zernio(
            inbound_payload("What are your hours?"),
            tenant_id="tenant-a",
        )
        await wait_for_audit(runtime, "tenant-a", "automatic_reply_sent")
    finally:
        await runtime.stop()

    assert sdk.messages.calls == [
        {
            "conversation_id": "conv-live-1",
            "account_id": "zernio-account-qa",
            "idempotency_key": "admin-reply:evt-live-1",
            "message": "For this QA fixture, hours are 09:00-17:00 Monday-Friday.",
            "kwargs": {},
        }
    ]
    assert [row["kind"] for row in runtime.store.audit_rows("tenant-a")] == [
        "provider_event_ingested",
        "automatic_reply_sent",
    ]


@pytest.mark.asyncio
async def test_live_runtime_worker_escalates_unmatched_question_without_send(tmp_path):
    sdk = FakeSDK()
    runtime = AdminRuntime(state_dir=tmp_path, zernio_sdk=sdk, retry_delay_seconds=0.01)
    runtime.store.add_business_fact(
        "tenant-a",
        "hours",
        "For this QA fixture, hours are 09:00-17:00 Monday-Friday.",
        source="qa_acceptance_fixture",
    )

    runtime.start()
    try:
        assert runtime.ingest_zernio(
            inbound_payload("How much does a haircut cost?", event_id="evt-live-2"),
            tenant_id="tenant-a",
        )
        await wait_for_audit(runtime, "tenant-a", "response_escalated")
    finally:
        await runtime.stop()

    assert sdk.messages.calls == []
    with runtime.store._connect() as db:
        row = db.execute(
            "SELECT reason,state FROM escalations WHERE event_id=?",
            ("evt-live-2",),
        ).fetchone()
    assert row is not None
    assert row["reason"] == "model_escalation:qa_no_grounded_match"
    assert row["state"] == "open"
