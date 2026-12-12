from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Protocol

from zernio_client import ZernioClient


@dataclass(frozen=True)
class ActorRef:
    """Who decided to take an action; never a transport implementation detail."""

    kind: str
    actor_id: str


@dataclass(frozen=True)
class ActionIntent:
    """Provider-neutral product action emitted by a human, AI, or automation actor."""

    kind: str
    connection_id: str
    resource_id: str
    data: dict[str, Any] = field(default_factory=dict)
    idempotency_key: str | None = None


class ActionTransport(Protocol):
    async def execute(self, intent: ActionIntent) -> dict[str, Any]: ...


class ActionDispatcher:
    def __init__(self, transport: ActionTransport) -> None:
        self.transport = transport

    async def dispatch(self, actor: ActorRef, intent: ActionIntent) -> dict[str, Any]:
        # Actor provenance belongs to product/audit logic. Provider execution depends
        # only on the normalized intent, so swapping Human/AI actors never changes
        # provider code.
        result = await self.transport.execute(intent)
        return {
            "actor": {"kind": actor.kind, "id": actor.actor_id},
            "intent": intent.kind,
            "result": result,
        }


class ZernioActionTransport:
    """Thin mapping from Vitreum action intents to the official Zernio SDK adapter."""

    def __init__(self, provider: ZernioClient) -> None:
        self.provider = provider

    async def execute(self, intent: ActionIntent) -> dict[str, Any]:
        if intent.kind == "conversation.mark_read":
            return await self.provider.mark_conversation_read(
                account_id=intent.connection_id,
                conversation_id=intent.resource_id,
            )
        raise ValueError(f"Unsupported Vitreum action intent: {intent.kind}")
