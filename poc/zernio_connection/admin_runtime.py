from __future__ import annotations

import asyncio
import re
import sys
from pathlib import Path
from typing import Any

HERE = Path(__file__).resolve().parent
REPO_ROOT = HERE.parents[1]
SRC = REPO_ROOT / "src"
if str(SRC) not in sys.path:
    sys.path.insert(0, str(SRC))

from goose_video_studio.vitreum_admin import (  # noqa: E402
    AdminContext,
    AdminCore,
    ModelDecision,
    SQLiteAdminStore,
    VerifiedInboundDM,
    ZernioContractError,
    ZernioSocialTransport,
    verified_dm_from_zernio,
)


class QASafeResponseModel:
    """Deterministic acceptance model that can only echo approved Business Truth.

    This is intentionally not the production AI runtime. It exists only to prove the
    live Phase-1G transport/domain path without making an accidental model-provider
    architecture decision. Unknown or ambiguous requests fail closed to escalation.
    """

    _ALIASES: dict[str, tuple[str, ...]] = {
        "hours": ("hours", "open", "opening", "close", "closing", "time", "ساعت", "باز", "بسته"),
        "price": ("price", "cost", "fee", "قیمت", "هزینه"),
        "location": ("location", "where", "address", "آدرس", "کجا"),
        "address": ("address", "location", "where", "آدرس", "کجا"),
        "services": ("service", "services", "offer", "خدمات", "سرویس"),
        "booking": ("book", "booking", "appointment", "رزرو", "نوبت"),
        "phone": ("phone", "call", "number", "تلفن", "شماره"),
    }

    async def draft_reply(self, context: AdminContext) -> ModelDecision:
        if not context.business_truth:
            return ModelDecision(
                confidence=0.0,
                escalate_reason="qa_no_approved_business_truth",
            )

        text = context.inbound_message.text.casefold()
        matched: list[str] = []
        for key in context.business_truth:
            normalized_key = re.sub(r"[_-]+", " ", key.casefold()).strip()
            phrases = {normalized_key}
            for token in normalized_key.split():
                if len(token) >= 3:
                    phrases.add(token)
            phrases.update(self._ALIASES.get(normalized_key, ()))
            if any(phrase and phrase.casefold() in text for phrase in phrases):
                matched.append(key)

        if len(matched) != 1:
            return ModelDecision(
                confidence=0.0,
                escalate_reason=(
                    "qa_no_grounded_match" if not matched else "qa_ambiguous_grounded_match"
                ),
            )

        key = matched[0]
        return ModelDecision(
            reply_text=context.business_truth[key],
            confidence=1.0,
            used_truth_keys=[key],
        )


class AdminRuntime:
    """Live dev/acceptance bridge from verified Zernio events into Admin Core."""

    def __init__(
        self,
        *,
        state_dir: Path,
        zernio_sdk: Any,
        retry_delay_seconds: float = 5.0,
    ) -> None:
        self.store = SQLiteAdminStore(state_dir / "admin.sqlite3")
        self.core = AdminCore(
            store=self.store,
            model=QASafeResponseModel(),
            transport=ZernioSocialTransport(zernio_sdk),
        )
        self.retry_delay_seconds = retry_delay_seconds
        self._wake = asyncio.Event()
        self._stop = asyncio.Event()
        self._worker_task: asyncio.Task[None] | None = None

    def ingest(self, event: VerifiedInboundDM) -> bool:
        inserted = self.core.ingest_provider_event(event)
        if inserted:
            self._wake.set()
        return inserted

    def ingest_zernio(self, payload: dict[str, Any], *, tenant_id: str) -> bool:
        event = verified_dm_from_zernio(
            payload,
            tenant_id=tenant_id,
            signature_verified=True,
        )
        return self.ingest(event)

    def start(self) -> None:
        if self._worker_task is None or self._worker_task.done():
            self._stop.clear()
            self._worker_task = asyncio.create_task(
                self._worker_loop(),
                name="vitreum-admin-dm-worker",
            )

    async def stop(self) -> None:
        self._stop.set()
        self._wake.set()
        task = self._worker_task
        if task is not None:
            await task
        self._worker_task = None

    async def _worker_loop(self) -> None:
        while not self._stop.is_set():
            result = await self.core.process_next()
            if result is None:
                self._wake.clear()
                if self.core.store.next_pending_event() is not None:
                    continue
                wake_task = asyncio.create_task(self._wake.wait())
                stop_task = asyncio.create_task(self._stop.wait())
                done, pending = await asyncio.wait(
                    {wake_task, stop_task},
                    return_when=asyncio.FIRST_COMPLETED,
                )
                for task in pending:
                    task.cancel()
                await asyncio.gather(*pending, return_exceptions=True)
                continue
            if result.status == "retryable":
                try:
                    await asyncio.wait_for(
                        self._stop.wait(),
                        timeout=self.retry_delay_seconds,
                    )
                except TimeoutError:
                    pass
