from __future__ import annotations

import re
import threading
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Callable

from instagrapi import Client
from instagrapi.exceptions import (
    AccountSuspended,
    ChallengeRequired,
    ClientError,
    ClientThrottledError,
    FeedbackRequired,
    LoginRequired,
    PleaseWaitFewMinutes,
)

from account_profile import AccountProfileError
from account_runtime import configure_account_client
from session_store import SessionStore

BASE = Path(__file__).resolve().parent
STATE = BASE / ".state"
_ACCOUNT_KEY = re.compile(r"^[0-9a-f]{20}$")


@dataclass(frozen=True)
class FallbackResult:
    ok: bool
    code: str
    state: str
    idempotent_noop: bool = False
    data: dict[str, Any] = field(default_factory=dict)


class AdapterStop(RuntimeError):
    def __init__(self, code: str, state: str) -> None:
        super().__init__(code)
        self.code = code
        self.state = state


class NarrowFallbackAdapter:
    """Saved-session-only private-mobile write adapter.

    This class deliberately has no login/bootstrap method. A caller may provision a
    session elsewhere through an explicitly approved one-time onboarding flow, but
    runtime actuation can only load an existing encrypted SessionStore entry.

    Every account is serialized in-process. Production must pair this with a durable
    per-account lease when more than one worker process can execute the same account.
    """

    def __init__(
        self,
        state_dir: Path = STATE,
        *,
        session_store: SessionStore | None = None,
        profile_configurer: Callable[[str, Client], Any] = configure_account_client,
    ) -> None:
        self.sessions = session_store or SessionStore(state_dir)
        self.profile_configurer = profile_configurer
        self._locks_guard = threading.Lock()
        self._locks: dict[str, threading.Lock] = {}

    def _lock_for(self, account_key: str) -> threading.Lock:
        with self._locks_guard:
            return self._locks.setdefault(account_key, threading.Lock())

    @staticmethod
    def _validate_key(account_key: str) -> None:
        if not _ACCOUNT_KEY.fullmatch(account_key):
            raise AdapterStop("ACCOUNT_KEY_INVALID", "blocked")

    def _load_client(self, account_key: str) -> Client:
        self._validate_key(account_key)
        if not self.sessions.exists(account_key):
            raise AdapterStop("SESSION_MISSING", "reconnect_required")
        client = self.sessions.load_client(account_key)
        try:
            self.profile_configurer(account_key, client)
        except AccountProfileError:
            raise AdapterStop("PROFILE_DRIFT", "attention_required")
        except Exception as exc:
            # Never surface the exception string: proxy/network exceptions can embed
            # credentials or route details.
            raise AdapterStop(
                f"PROFILE_CHECK_{type(exc).__name__.upper()}",
                "temporarily_unavailable",
            ) from exc
        return client

    def _save_client(self, account_key: str, client: Client) -> None:
        self.sessions.save_client(account_key, client)

    @staticmethod
    def _actor_id(client: Client) -> str:
        value = getattr(client, "user_id", None)
        if not value:
            settings = client.get_settings()
            value = settings.get("user_id") if isinstance(settings, dict) else None
        if not value:
            raise AdapterStop("SESSION_IDENTITY_MISSING", "reconnect_required")
        return str(value)

    @staticmethod
    def _map_exception(exc: Exception) -> FallbackResult:
        if isinstance(exc, (AccountSuspended, ChallengeRequired)):
            return FallbackResult(False, type(exc).__name__, "attention_required")
        if isinstance(exc, LoginRequired):
            return FallbackResult(False, "LOGIN_REQUIRED", "reconnect_required")
        if isinstance(exc, (PleaseWaitFewMinutes, ClientThrottledError, FeedbackRequired)):
            return FallbackResult(False, type(exc).__name__, "temporarily_limited")
        if isinstance(exc, AdapterStop):
            return FallbackResult(False, exc.code, exc.state)
        if isinstance(exc, ClientError):
            return FallbackResult(False, type(exc).__name__, "remote_error")
        return FallbackResult(False, type(exc).__name__, "unexpected_error")

    def _run(
        self,
        account_key: str,
        operation: Callable[[Client], FallbackResult],
    ) -> FallbackResult:
        try:
            self._validate_key(account_key)
        except Exception as exc:
            return self._map_exception(exc)

        with self._lock_for(account_key):
            try:
                client = self._load_client(account_key)
                return operation(client)
            except Exception as exc:
                return self._map_exception(exc)

    def validate_session(self, account_key: str, expected_username: str | None = None) -> FallbackResult:
        def operation(client: Client) -> FallbackResult:
            info = client.account_info()
            username = str(getattr(info, "username", "") or "")
            if expected_username and username.lower() != expected_username.lower():
                raise AdapterStop("ACCOUNT_IDENTITY_MISMATCH", "attention_required")
            self._save_client(account_key, client)
            return FallbackResult(
                True,
                "SESSION_VALID",
                "ready",
                data={
                    "user_id": str(getattr(info, "pk", "") or ""),
                    "username": username,
                },
            )

        return self._run(account_key, operation)

    def follow(self, account_key: str, target_user_id: str) -> FallbackResult:
        target = str(target_user_id)

        def operation(client: Client) -> FallbackResult:
            before = client.user_friendship_v1(target)
            if bool(getattr(before, "following", False)) or bool(
                getattr(before, "outgoing_request", False)
            ):
                state = "following" if getattr(before, "following", False) else "requested"
                return FallbackResult(True, "FOLLOW_ALREADY_SET", state, True)

            if not client.user_follow(target):
                raise AdapterStop("FOLLOW_WRITE_REJECTED", "write_failed")

            after = client.user_friendship_v1(target)
            following = bool(getattr(after, "following", False))
            requested = bool(getattr(after, "outgoing_request", False))
            if not following and not requested:
                raise AdapterStop("FOLLOW_READBACK_FAILED", "write_unverified")

            self._save_client(account_key, client)
            return FallbackResult(
                True,
                "FOLLOW_OK",
                "following" if following else "requested",
            )

        return self._run(account_key, operation)

    def unfollow(self, account_key: str, target_user_id: str) -> FallbackResult:
        target = str(target_user_id)

        def operation(client: Client) -> FallbackResult:
            before = client.user_friendship_v1(target)
            if not bool(getattr(before, "following", False)) and not bool(
                getattr(before, "outgoing_request", False)
            ):
                return FallbackResult(True, "UNFOLLOW_ALREADY_SET", "not_following", True)

            if not client.user_unfollow(target):
                raise AdapterStop("UNFOLLOW_WRITE_REJECTED", "write_failed")

            after = client.user_friendship_v1(target)
            if bool(getattr(after, "following", False)) or bool(
                getattr(after, "outgoing_request", False)
            ):
                raise AdapterStop("UNFOLLOW_READBACK_FAILED", "write_unverified")

            self._save_client(account_key, client)
            return FallbackResult(True, "UNFOLLOW_OK", "not_following")

        return self._run(account_key, operation)

    def like(self, account_key: str, media_pk: str) -> FallbackResult:
        media_pk = str(media_pk)

        def operation(client: Client) -> FallbackResult:
            before = client.media_info(media_pk, use_cache=False)
            if bool(getattr(before, "has_liked", False)):
                return FallbackResult(True, "LIKE_ALREADY_SET", "liked", True)

            media_id = str(getattr(before, "id", "") or "")
            if not media_id:
                raise AdapterStop("MEDIA_ID_MISSING", "write_blocked")
            if not client.media_like(media_id):
                raise AdapterStop("LIKE_WRITE_REJECTED", "write_failed")

            after = client.media_info(media_pk, use_cache=False)
            if not bool(getattr(after, "has_liked", False)):
                raise AdapterStop("LIKE_READBACK_FAILED", "write_unverified")

            self._save_client(account_key, client)
            return FallbackResult(True, "LIKE_OK", "liked")

        return self._run(account_key, operation)

    def unlike(self, account_key: str, media_pk: str) -> FallbackResult:
        media_pk = str(media_pk)

        def operation(client: Client) -> FallbackResult:
            before = client.media_info(media_pk, use_cache=False)
            if not bool(getattr(before, "has_liked", False)):
                return FallbackResult(True, "UNLIKE_ALREADY_SET", "not_liked", True)

            media_id = str(getattr(before, "id", "") or "")
            if not media_id:
                raise AdapterStop("MEDIA_ID_MISSING", "write_blocked")
            if not client.media_unlike(media_id):
                raise AdapterStop("UNLIKE_WRITE_REJECTED", "write_failed")

            after = client.media_info(media_pk, use_cache=False)
            if bool(getattr(after, "has_liked", False)):
                raise AdapterStop("UNLIKE_READBACK_FAILED", "write_unverified")

            self._save_client(account_key, client)
            return FallbackResult(True, "UNLIKE_OK", "not_liked")

        return self._run(account_key, operation)

    def comment(
        self,
        account_key: str,
        media_pk: str,
        text: str,
        *,
        cleanup: bool = False,
    ) -> FallbackResult:
        media_pk = str(media_pk)
        text = text.strip()
        if not text or len(text) > 500:
            return FallbackResult(False, "COMMENT_TEXT_REJECTED", "blocked")

        def operation(client: Client) -> FallbackResult:
            actor_id = self._actor_id(client)
            media = client.media_info(media_pk, use_cache=False)
            media_id = str(getattr(media, "id", "") or "")
            if not media_id:
                raise AdapterStop("MEDIA_ID_MISSING", "write_blocked")

            before = client.media_comments(media_id, amount=50)
            existing = next(
                (
                    c
                    for c in before
                    if str(getattr(c, "text", "")) == text
                    and str(getattr(getattr(c, "user", None), "pk", "")) == actor_id
                ),
                None,
            )
            if existing is not None:
                return FallbackResult(
                    True,
                    "COMMENT_ALREADY_SET",
                    "present",
                    True,
                    {"comment_pk": str(getattr(existing, "pk", "") or "")},
                )

            created = client.media_comment(media_id, text)
            created_pk = str(getattr(created, "pk", "") or "")
            if not created_pk:
                raise AdapterStop("COMMENT_WRITE_REJECTED", "write_failed")

            after = client.media_comments(media_id, amount=50)
            verified = next(
                (
                    c
                    for c in after
                    if str(getattr(c, "pk", "")) == created_pk
                    and str(getattr(c, "text", "")) == text
                    and str(getattr(getattr(c, "user", None), "pk", "")) == actor_id
                ),
                None,
            )
            if verified is None:
                raise AdapterStop("COMMENT_READBACK_FAILED", "write_unverified")

            cleaned = False
            if cleanup:
                try:
                    delete_pk = int(created_pk)
                except ValueError as exc:
                    raise AdapterStop("COMMENT_PK_INVALID", "cleanup_failed") from exc
                if not client.comment_bulk_delete(media_id, [delete_pk]):
                    raise AdapterStop("COMMENT_CLEANUP_REJECTED", "cleanup_failed")
                remaining = client.media_comments(media_id, amount=50)
                if any(str(getattr(c, "pk", "")) == created_pk for c in remaining):
                    raise AdapterStop("COMMENT_CLEANUP_READBACK_FAILED", "cleanup_unverified")
                cleaned = True

            self._save_client(account_key, client)
            return FallbackResult(
                True,
                "COMMENT_OK",
                "deleted_after_readback" if cleaned else "present",
                data={"comment_pk": created_pk, "cleanup": cleaned},
            )

        return self._run(account_key, operation)
