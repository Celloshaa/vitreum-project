from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any

import pytest

from goose_video_studio.vitreum_admin import (
    AdminCore,
    ModelDecision,
    SQLiteAdminStore,
    ZernioContractError,
    ZernioSocialTransport,
    verified_dm_from_zernio,
)


@dataclass
class FakeMessagesResource:
    response: dict[str, Any] = field(
        default_factory=lambda: {
            "success": True,
            "data": {"messageId": "ig-platform-out-1", "conversationId": "conv-1"},
        }
    )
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
        return self.response


@dataclass
class FakeSDK:
    messages: FakeMessagesResource = field(default_factory=FakeMessagesResource)


@dataclass
class GroundedModel:
    calls: int = 0

    async def draft_reply(self, context):
        self.calls += 1
        assert context.business_truth["hours"] == "Open 09:00-17:00."
        return ModelDecision(
            reply_text="We're open 09:00-17:00.",
            confidence=0.99,
            used_truth_keys=["hours"],
        )


def zernio_webhook() -> dict[str, Any]:
    return {
        "id": "evt-z-1",
        "event": "message.received",
        "timestamp": "2026-11-20T18:00:01+00:00",
        "account": {
            "id": "zernio-account-1",
            "accountId": "zernio-account-1",
            "platform": "instagram",
            "username": "vitreum_2",
        },
        "conversation": {
            "id": "conv-1",
            "platform": "instagram",
            "participantId": "ig-user-42",
        },
        "message": {
            "id": "zernio-message-1",
            "conversationId": "conv-1",
            "platform": "instagram",
            "platformMessageId": "ig-platform-in-1",
            "direction": "incoming",
            "text": "What time are you open?",
            "attachments": [],
            "sender": {"id": "ig-user-42", "username": "customer"},
            "sentAt": "2026-11-20T18:00:00+00:00",
            "isRead": False,
        },
    }


def test_verified_dm_from_zernio_maps_current_webhook_contract():
    event = verified_dm_from_zernio(
        zernio_webhook(),
        tenant_id="tenant-a",
        signature_verified=True,
    )

    assert event.event_id == "evt-z-1"
    assert event.tenant_id == "tenant-a"
    assert event.account_id == "zernio-account-1"
    assert event.conversation_id == "conv-1"
    assert event.message_id == "ig-platform-in-1"
    assert event.sender_id == "ig-user-42"
    assert event.text == "What time are you open?"
    assert event.observed_at == "2026-11-20T18:00:00+00:00"
    assert event.signature_verified is True


@pytest.mark.parametrize(
    ("field", "value", "match"),
    [
        ("event", "message.sent", "message.received"),
        ("platform", "facebook", "Instagram"),
        ("direction", "outgoing", "incoming"),
    ],
)
def test_verified_dm_from_zernio_rejects_wrong_event_semantics(field, value, match):
    payload = zernio_webhook()
    if field == "event":
        payload["event"] = value
    else:
        payload["message"][field] = value

    with pytest.raises(ZernioContractError, match=match):
        verified_dm_from_zernio(
            payload,
            tenant_id="tenant-a",
            signature_verified=True,
        )


@pytest.mark.asyncio
async def test_zernio_transport_uses_official_sdk_send_contract_and_idempotency():
    sdk = FakeSDK()
    transport = ZernioSocialTransport(sdk)

    message_id = await transport.send_reply(
        tenant_id="tenant-a",
        account_id="zernio-account-1",
        conversation_id="conv-1",
        text="Hello",
        reply_to_message_id="ig-platform-in-1",
        idempotency_key="admin-reply:evt-z-1",
    )

    assert message_id == "ig-platform-out-1"
    assert sdk.messages.calls == [
        {
            "conversation_id": "conv-1",
            "account_id": "zernio-account-1",
            "idempotency_key": "admin-reply:evt-z-1",
            "message": "Hello",
            "kwargs": {},
        }
    ]


@pytest.mark.asyncio
async def test_zernio_transport_fails_closed_when_response_has_no_platform_message_id():
    sdk = FakeSDK(messages=FakeMessagesResource(response={"success": True, "data": {}}))
    transport = ZernioSocialTransport(sdk)

    with pytest.raises(ZernioContractError, match="data.messageId"):
        await transport.send_reply(
            tenant_id="tenant-a",
            account_id="zernio-account-1",
            conversation_id="conv-1",
            text="Hello",
            reply_to_message_id="ig-platform-in-1",
            idempotency_key="admin-reply:evt-z-1",
        )


@pytest.mark.asyncio
async def test_normalized_zernio_event_runs_through_admin_core_to_sdk_send(tmp_path):
    store = SQLiteAdminStore(tmp_path / "admin.sqlite3")
    store.add_business_fact(
        "tenant-a",
        "hours",
        "Open 09:00-17:00.",
        source="owner_approved",
    )
    sdk = FakeSDK()
    model = GroundedModel()
    core = AdminCore(
        store=store,
        model=model,
        transport=ZernioSocialTransport(sdk),
    )

    event = verified_dm_from_zernio(
        zernio_webhook(),
        tenant_id="tenant-a",
        signature_verified=True,
    )
    assert core.ingest_provider_event(event)

    result = await core.process_next()

    assert result is not None
    assert result.status == "sent"
    assert result.provider_message_id == "ig-platform-out-1"
    assert model.calls == 1
    assert sdk.messages.calls[0]["idempotency_key"] == "admin-reply:evt-z-1"
