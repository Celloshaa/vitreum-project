from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Awaitable, TypeVar

from zernio import (
    Zernio,
    ZernioAPIError as SDKAPIError,
    ZernioError as SDKError,
    ZernioRateLimitError as SDKRateLimitError,
)

T = TypeVar("T")


class ZernioError(RuntimeError):
    """Stable Vitreum-facing provider error wrapper around the official SDK."""

    def __init__(
        self,
        status: int,
        code: str,
        message: str,
        request_id: str | None = None,
        *,
        retry_at: str | None = None,
        rate_limit: int | None = None,
        rate_remaining: int | None = None,
    ) -> None:
        super().__init__(message)
        self.status = status
        self.code = code
        self.message = message
        self.request_id = request_id
        self.retry_at = retry_at
        self.rate_limit = rate_limit
        self.rate_remaining = rate_remaining


class ZernioClient:
    """
    Thin Vitreum domain adapter over Zernio's official Python SDK.

    Transport policy (timeouts, safe retries, request ids and rate-limit parsing)
    remains owned by the official SDK. This adapter only names the small subset
    of provider operations Vitreum currently consumes.
    """

    def __init__(self, api_key: str, trace_path: Path) -> None:
        self.sdk = Zernio(api_key=api_key)
        self.trace_path = Path(trace_path)

    async def _call(self, operation: str, awaitable: Awaitable[T]) -> T:
        try:
            result = await awaitable
            self._trace(operation, "ok", None)
            return result
        except SDKRateLimitError as exc:
            self._trace(operation, "rate_limited", None)
            retry_at = exc.reset_time.isoformat() if exc.reset_time else None
            raise ZernioError(
                429,
                "RATE_LIMITED",
                str(exc),
                retry_at=retry_at,
                rate_limit=exc.limit,
                rate_remaining=exc.remaining,
            ) from exc
        except SDKAPIError as exc:
            details = exc.details if isinstance(exc.details, dict) else {}
            code = str(details.get("code") or f"HTTP_{exc.status_code or 500}")
            request_id = (
                str(details.get("request_id") or details.get("requestId") or "") or None
            )
            self._trace(operation, "api_error", request_id)
            raise ZernioError(
                int(exc.status_code or 500),
                code,
                str(exc.message),
                request_id,
            ) from exc
        except SDKError as exc:
            self._trace(operation, "transport_error", None)
            raise ZernioError(503, type(exc).__name__, str(exc)) from exc

    def _trace(self, operation: str, outcome: str, request_id: str | None) -> None:
        self.trace_path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
        row = {
            "operation": operation,
            "outcome": outcome,
            "request_id": request_id,
        }
        with self.trace_path.open("a", encoding="utf-8") as f:
            f.write(json.dumps(row, separators=(",", ":")) + "\n")

    async def list_profiles(self) -> list[dict[str, Any]]:
        data = await self._call("profiles.list", self.sdk.profiles.alist_profiles())
        return data.get("profiles", [])

    async def create_profile(
        self,
        name: str,
        *,
        idempotency_key: str | None = None,
    ) -> dict[str, Any]:
        data = await self._call(
            "profiles.create",
            self.sdk.profiles.acreate_profile(
                name,
                idempotency_key=idempotency_key,
            ),
        )
        return data.get("profile") or data

    async def list_accounts(
        self,
        *,
        profile_id: str | None = None,
        platform: str | None = None,
    ) -> list[dict[str, Any]]:
        data = await self._call(
            "accounts.list",
            self.sdk.accounts.alist_accounts(
                profile_id=profile_id,
                platform=platform,
            ),
        )
        return data.get("accounts", [])

    async def account_health(self, account_id: str) -> dict[str, Any]:
        return await self._call(
            "accounts.health",
            self.sdk.accounts.aget_account_health(account_id),
        )

    async def disconnect(self, account_id: str) -> dict[str, Any]:
        return await self._call(
            "accounts.disconnect",
            self.sdk.accounts.adelete_account(account_id),
        )

    async def move_account(self, account_id: str, profile_id: str) -> dict[str, Any]:
        return await self._call(
            "accounts.move",
            self.sdk.accounts.amove_account_to_profile(account_id, profile_id),
        )

    async def update_profile(self, profile_id: str, **changes: Any) -> dict[str, Any]:
        return await self._call(
            "profiles.update",
            self.sdk.profiles.aupdate_profile(profile_id, **changes),
        )

    async def delete_profile(self, profile_id: str) -> dict[str, Any]:
        return await self._call(
            "profiles.delete",
            self.sdk.profiles.adelete_profile(profile_id),
        )

    async def analytics(
        self,
        *,
        account_id: str,
        limit: int | None = None,
    ) -> dict[str, Any]:
        return await self._call(
            "analytics.get",
            self.sdk.analytics.aget_analytics(
                platform="instagram",
                account_id=account_id,
                limit=limit,
            ),
        )

    async def mark_conversation_read(
        self, *, account_id: str, conversation_id: str
    ) -> dict[str, Any]:
        return await self._call(
            "messages.mark_read",
            self.sdk.messages.amark_conversation_read(conversation_id, account_id),
        )

    async def instagram_publishing_limit(self, account_id: str) -> dict[str, Any]:
        return await self._call(
            "instagram.publishing_limit",
            self.sdk.instagram.aget_instagram_publishing_limit(account_id),
        )

    async def instagram_connect_url(
        self,
        *,
        profile_id: str,
        redirect_url: str,
        reconnect_account_id: str | None = None,
        brand_name: str | None = None,
        language: str | None = None,
    ) -> str:
        data = await self._call(
            "connect.instagram",
            self.sdk.connect.aget_connect_url(
                "instagram",
                profile_id,
                reconnect_account_id=reconnect_account_id,
                redirect_url=redirect_url,
                scopes="posting,analytics,comments,messaging",
                login_method="instagram_login",
                brand_name=brand_name,
                language=language,
            ),
        )
        url = str(data.get("authUrl") or "")
        if not url:
            raise ZernioError(502, "MISSING_AUTH_URL", "Zernio did not return authUrl")
        return url

    async def list_oauth_apps(self) -> dict[str, Any]:
        return await self._call(
            "connect.oauth_apps.list",
            self.sdk.connect.alist_o_auth_apps(),
        )

    async def set_conversation_thread_control(
        self,
        *,
        conversation_id: str,
        account_id: str,
        action: str,
        target: str | None = None,
        target_app_id: str | None = None,
        metadata: str | None = None,
    ) -> dict[str, Any]:
        return await self._call(
            "messages.thread_control",
            self.sdk.messages.aset_conversation_thread_control(
                conversation_id,
                account_id,
                action,
                target=target,
                target_app_id=target_app_id,
                metadata=metadata,
            ),
        )

    async def get_webhooks(self) -> list[dict[str, Any]]:
        data = await self._call(
            "webhooks.list",
            self.sdk.webhooks.aget_webhook_settings(),
        )
        for key in ("webhooks", "settings", "endpoints"):
            if isinstance(data.get(key), list):
                return data[key]
        return []

    async def create_webhook(self, body: dict[str, Any]) -> dict[str, Any]:
        return await self._call(
            "webhooks.create",
            self.sdk.webhooks.acreate_webhook_settings(
                name=str(body["name"]),
                url=str(body["url"]),
                events=list(body["events"]),
                secret=str(body["secret"]) if body.get("secret") else None,
                is_active=bool(body.get("isActive", True)),
            ),
        )

    async def update_webhook(
        self,
        webhook_id: str,
        *,
        name: str,
        url: str,
        events: list[str],
        secret: str,
        is_active: bool = True,
    ) -> dict[str, Any]:
        return await self._call(
            "webhooks.update",
            self.sdk.webhooks.aupdate_webhook_settings(
                webhook_id=webhook_id,
                name=name,
                url=url,
                events=events,
                secret=secret,
                is_active=is_active,
            ),
        )

    async def test_webhook(self, webhook_id: str) -> dict[str, Any]:
        return await self._call(
            "webhooks.test",
            self.sdk.webhooks.atest_webhook(webhook_id),
        )
