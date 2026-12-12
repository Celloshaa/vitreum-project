import asyncio

from actions import ActionDispatcher, ActionIntent, ActorRef, ZernioActionTransport


class FakeProvider:
    def __init__(self) -> None:
        self.calls = []

    async def mark_conversation_read(self, *, account_id: str, conversation_id: str):
        self.calls.append((account_id, conversation_id))
        return {"ok": True}


async def main():
    provider = FakeProvider()
    dispatcher = ActionDispatcher(ZernioActionTransport(provider))
    intent = ActionIntent(
        kind="conversation.mark_read",
        connection_id="connection",
        resource_id="conversation",
    )
    human = await dispatcher.dispatch(ActorRef("human", "user"), intent)
    mock_ai = await dispatcher.dispatch(ActorRef("mock-non-openai", "test-agent"), intent)
    assert provider.calls == [
        ("connection", "conversation"),
        ("connection", "conversation"),
    ]
    assert human["intent"] == mock_ai["intent"] == "conversation.mark_read"
    assert human["actor"]["kind"] != mock_ai["actor"]["kind"]
    print({
        "same_intent": True,
        "same_zernio_transport_mapping": True,
        "provider_calls": len(provider.calls),
        "openai_dependency": False,
    })


asyncio.run(main())
