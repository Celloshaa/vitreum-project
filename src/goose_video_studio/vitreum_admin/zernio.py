from __future__ import annotations

from typing import Any, Protocol

from .core import VerifiedInboundDM


class ZernioMessagesAPI(Protocol):
    async def asend_inbox_message(
        self,
        conversation_id: str,
        account_id: str,
        *,
        idempotency_key: str | None = None,
        message: str | None = None,
        **kwargs: Any,
    ) -> dict[str, Any]: ...


class ZernioSDKLike(Protocol):
    messages: ZernioMessagesAPI


class ZernioContractError(RuntimeError):
    """Raised when a Zernio payload violates the contract Admin Core depends on."""


class ZernioSocialTransport:
    """Thin adapter over Zernio's official SDK message resource.

    The domain supplies a reply-to message id for audit/correlation, but
    Instagram does not support send-side quote replies in the current Zernio
    contract. A normal reply is a send into the same conversation, so the
    adapter deliberately does not pass replyTo for Instagram.
    """

    def __init__(self, sdk: ZernioSDKLike) -> None:
        self._sdk = sdk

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
        del tenant_id, reply_to_message_id
        response = await self._sdk.messages.asend_inbox_message(
            conversation_id,
            account_id,
            idempotency_key=idempotency_key,
            message=text,
        )
        message_id = _sent_message_id(response)
        if message_id is None:
            raise ZernioContractError("Zernio send response did not include data.messageId")
        return message_id


def verified_dm_from_zernio(
    payload: dict[str, Any],
    *,
    tenant_id: str,
    signature_verified: bool,
) -> VerifiedInboundDM:
    """Normalize a verified Zernio message.received webhook into Admin Core."""

    if payload.get("event") != "message.received":
        raise ZernioContractError("Expected Zernio message.received event")

    message = _required_dict(payload, "message")
    account = _required_dict(payload, "account")
    sender = _required_dict(message, "sender")

    if message.get("platform") != "instagram":
        raise ZernioContractError("Expected Instagram message")
    if message.get("direction") != "incoming":
        raise ZernioContractError("Expected incoming message")

    event_id = _required_str(payload, "id")
    account_id = _required_str_any(account, "accountId", "id")
    conversation_id = _required_str(message, "conversationId")
    platform_message_id = _required_str(message, "platformMessageId")
    sender_id = _required_str(sender, "id")
    observed_at = _required_str(message, "sentAt")
    text = message.get("text")
    if text is None:
        text = ""
    if not isinstance(text, str):
        raise ZernioContractError("message.text must be a string or null")

    return VerifiedInboundDM(
        event_id=event_id,
        tenant_id=tenant_id,
        account_id=account_id,
        conversation_id=conversation_id,
        message_id=platform_message_id,
        sender_id=sender_id,
        text=text,
        observed_at=observed_at,
        signature_verified=signature_verified,
    )


def _sent_message_id(response: dict[str, Any]) -> str | None:
    data = response.get("data")
    if isinstance(data, dict):
        value = data.get("messageId")
        if isinstance(value, str) and value:
            return value
    return None


def _required_dict(container: dict[str, Any], key: str) -> dict[str, Any]:
    value = container.get(key)
    if not isinstance(value, dict):
        raise ZernioContractError(f"{key} must be an object")
    return value


def _required_str(container: dict[str, Any], key: str) -> str:
    value = container.get(key)
    if not isinstance(value, str) or not value:
        raise ZernioContractError(f"{key} must be a non-empty string")
    return value


def _required_str_any(container: dict[str, Any], *keys: str) -> str:
    for key in keys:
        value = container.get(key)
        if isinstance(value, str) and value:
            return value
    raise ZernioContractError(f"One of {', '.join(keys)} must be a non-empty string")
