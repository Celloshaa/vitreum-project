from __future__ import annotations

import asyncio
import hashlib
import hmac
import json
import os
import secrets
import sqlite3
import uuid
import unicodedata
from datetime import datetime, timezone
from pathlib import Path
from typing import Any
from urllib.parse import urlsplit

from fastapi import Cookie, FastAPI, HTTPException, Request
from fastapi.responses import HTMLResponse, JSONResponse, RedirectResponse, StreamingResponse
from fastapi.staticfiles import StaticFiles

from password_auth import hash_password, password_needs_rehash, verify_password
from secret_state import SecretBox
from ui import VITREUM_ADMIN_HTML
from zernio_client import ZernioClient, ZernioError
from actions import ActionDispatcher, ActionIntent, ActorRef, ZernioActionTransport
from admin_runtime import AdminRuntime, ZernioContractError
from community_browser import CommunityBrowserError, CommunityBrowserManager
from community_browser_ui import COMMUNITY_BROWSER_INJECTION
from instagram_recovery_ui import INSTAGRAM_RECOVERY_INJECTION
from provider_catalog import automation_capabilities, customer_capabilities


HERE = Path(__file__).resolve().parent
ENVIRONMENT = os.getenv("VITREUM_ENVIRONMENT", "legacy").strip().lower() or "legacy"
EXPECTED_PUBLIC_BASES = {
    "development": "https://vitreum-dev.7x0.ir",
    "production": "https://vitreum.7x0.ir",
}
if ENVIRONMENT not in {"legacy", *EXPECTED_PUBLIC_BASES}:
    raise RuntimeError(f"Unsupported VITREUM_ENVIRONMENT: {ENVIRONMENT}")

state_override = os.getenv("VITREUM_STATE_DIR", "").strip()
STATE = Path(state_override).expanduser().resolve() if state_override else HERE / ".state"
SESSIONS = STATE / "sessions"
PRODUCT_USERS = STATE / "product-users"
TRACE = STATE / "api-trace.jsonl"
api_key_file_override = os.getenv("ZERNIO_API_KEY_FILE", "").strip()
API_KEY_FILE = (
    Path(api_key_file_override).expanduser().resolve()
    if api_key_file_override
    else STATE / "zernio_api_key.enc"
)
USER_INDEX_FILE = STATE / "instagram-user-index.enc"
LOGIN_INDEX_FILE = STATE / "login-username-index.enc"
ACCOUNT_INDEX_FILE = STATE / "account-index.enc"
WEBHOOK_STATE_FILE = STATE / "webhook.enc"
EVENT_DB = STATE / "events.sqlite3"
COMMUNITY_RUNTIME_STATE = Path("/var/lib/developer/runtime/vitreum/community-browser")
community_state_override = os.getenv("VITREUM_COMMUNITY_STATE_DIR", "").strip()
if community_state_override:
    COMMUNITY_BROWSER_STATE = Path(community_state_override).expanduser().resolve()
elif ENVIRONMENT in EXPECTED_PUBLIC_BASES:
    COMMUNITY_BROWSER_STATE = STATE / "community-browser"
elif os.name != "nt" and COMMUNITY_RUNTIME_STATE.exists():
    COMMUNITY_BROWSER_STATE = COMMUNITY_RUNTIME_STATE
else:
    COMMUNITY_BROWSER_STATE = STATE / "community-browser"

PUBLIC_BASE = os.getenv("ZERNIO_PUBLIC_BASE", "https://zernio.7x0.ir").rstrip("/")
expected_public_base = EXPECTED_PUBLIC_BASES.get(ENVIRONMENT)
if expected_public_base and PUBLIC_BASE != expected_public_base:
    raise RuntimeError(
        f"{ENVIRONMENT} must use ZERNIO_PUBLIC_BASE={expected_public_base}, got {PUBLIC_BASE}"
    )
WEBHOOK_NAME = os.getenv(
    "ZERNIO_WEBHOOK_NAME",
    (
        f"Vitreum {ENVIRONMENT.title()} Instagram"
        if ENVIRONMENT in EXPECTED_PUBLIC_BASES
        else "Vitreum Instagram Acceptance"
    ),
).strip()
if not WEBHOOK_NAME:
    raise RuntimeError("ZERNIO_WEBHOOK_NAME must not be empty")

COOKIE_NAME = "vitreum_zernio_session"
REGISTER_WEBHOOK = os.getenv("ZERNIO_REGISTER_WEBHOOK", "0") == "1"
ADMIN_LIVE = os.getenv("VITREUM_ADMIN_LIVE", "0") == "1"
ZERNIO_OAUTH_APP_ID = os.getenv("ZERNIO_OAUTH_APP_ID", "").strip() or None
ZERNIO_CONNECT_WELCOME = os.getenv("ZERNIO_CONNECT_WELCOME", "0") == "1"
ZERNIO_CONNECT_BRAND_NAME = os.getenv("ZERNIO_CONNECT_BRAND_NAME", "Vitreum").strip() or "Vitreum"
ZERNIO_CONNECT_LOGO_URL = os.getenv("ZERNIO_CONNECT_LOGO_URL", "").strip() or None
ZERNIO_CONNECT_LANGUAGE = os.getenv("ZERNIO_CONNECT_LANGUAGE", "en").strip() or "en"
ALLOWED_OAUTH_HOSTS = {
    "instagram.com",
    "www.instagram.com",
    "facebook.com",
    "www.facebook.com",
    "zernio.com",
    "www.zernio.com",
}
# Presentation-only: this controls the number of cards in this acceptance UI.
# It is not an API/product cap; other product reads must page according to their need.
RECENT_CONTENT_PREVIEW_ITEMS = 8

WEBHOOK_EVENTS = [
    "account.connected",
    "account.disconnected",
    "conversation.started",
    "conversation.control_changed",
    "message.received",
    "message.sent",
    "message.edited",
    "message.deleted",
    "message.delivered",
    "message.read",
    "message.failed",
    "reaction.received",
    "referral.received",
    "comment.received",
    "post.scheduled",
    "post.platform.published",
    "post.platform.failed",
    "post.published",
    "post.partial",
    "post.failed",
    "post.cancelled",
    "post.external.created",
    "post.external.updated",
    "post.external.deleted",
    "analytics.synced",
]

box = SecretBox(STATE)
identity_lock = asyncio.Lock()
event_condition = asyncio.Condition()
event_generation = 0
app = FastAPI(title="Vitreum Instagram Zernio Acceptance", docs_url=None, redoc_url=None)
app.mount("/qa-assets", StaticFiles(directory=HERE / "qa_assets"), name="qa-assets")
community_browser = CommunityBrowserManager(COMMUNITY_BROWSER_STATE)

admin_runtime: AdminRuntime | None = None


@app.on_event("startup")
async def start_admin_runtime() -> None:
    global admin_runtime
    if not ADMIN_LIVE:
        return
    runtime = AdminRuntime(state_dir=STATE, zernio_sdk=client().sdk)
    runtime.start()
    admin_runtime = runtime


@app.on_event("shutdown")
async def stop_admin_runtime() -> None:
    global admin_runtime
    runtime = admin_runtime
    admin_runtime = None
    if runtime is not None:
        await runtime.stop()
    await asyncio.to_thread(community_browser.shutdown)


def utcnow() -> str:
    return datetime.now(timezone.utc).isoformat()


def valid_id(value: str) -> bool:
    return bool(value) and all(ch.isalnum() or ch in "_-" for ch in value)


def session_path(session_id: str) -> Path:
    if not valid_id(session_id):
        raise HTTPException(400, "Invalid session")
    return SESSIONS / f"{session_id}.enc"


def user_path(user_id: str) -> Path:
    if not valid_id(user_id):
        raise HTTPException(404, "Vitreum user not found")
    return PRODUCT_USERS / f"{user_id}.enc"


def read_session(session_id: str) -> dict[str, Any]:
    path = session_path(session_id)
    if not path.exists():
        raise HTTPException(401, "Session not found")
    return box.read_json(path)


def save_session(session_id: str, data: dict[str, Any]) -> None:
    box.write_json(session_path(session_id), data)


def read_user(user_id: str) -> dict[str, Any]:
    path = user_path(user_id)
    if not path.exists():
        return {}
    value = box.read_json(path)
    return value if value.get("userId") == user_id else {}


def save_user(user_id: str, data: dict[str, Any]) -> None:
    box.write_json(user_path(user_id), {**data, "userId": user_id})


def read_user_index() -> dict[str, str]:
    if not USER_INDEX_FILE.exists():
        return {}
    raw = box.read_json(USER_INDEX_FILE)
    values = raw.get("users") if isinstance(raw.get("users"), dict) else {}
    return {str(k): str(v) for k, v in values.items() if str(k) and valid_id(str(v))}


def save_user_index(index: dict[str, str]) -> None:
    box.write_json(USER_INDEX_FILE, {"users": index})


def normalize_login_username(value: str) -> str:
    return unicodedata.normalize("NFKC", value.strip()).casefold()


def read_login_index() -> dict[str, str]:
    if not LOGIN_INDEX_FILE.exists():
        return {}
    raw = box.read_json(LOGIN_INDEX_FILE)
    values = raw.get("usernames") if isinstance(raw.get("usernames"), dict) else {}
    return {
        str(username): str(user_id)
        for username, user_id in values.items()
        if str(username) and valid_id(str(user_id))
    }


def save_login_index(index: dict[str, str]) -> None:
    box.write_json(LOGIN_INDEX_FILE, {"usernames": index})


def ensure_same_origin(request: Request) -> None:
    parsed = urlsplit(PUBLIC_BASE)
    expected = f"{parsed.scheme}://{parsed.netloc}"
    origin = (request.headers.get("origin") or "").rstrip("/")
    if origin != expected:
        raise HTTPException(403, "Origin validation failed")

def read_account_index() -> dict[str, Any]:
    if not ACCOUNT_INDEX_FILE.exists():
        return {"accounts": {}}
    raw = box.read_json(ACCOUNT_INDEX_FILE)
    source = raw.get("accounts") if isinstance(raw.get("accounts"), dict) else {}
    accounts: dict[str, Any] = {}
    for account_id, value in source.items():
        if not isinstance(value, dict):
            continue
        user_id = str(value.get("user_id") or "")
        profile_id = str(value.get("profile_id") or "")
        if valid_id(user_id) and profile_id:
            accounts[str(account_id)] = {
                "user_id": user_id,
                "profile_id": profile_id,
                "updated_at": value.get("updated_at"),
            }
    return {"accounts": accounts}


def project_account_lifecycle_event(event_type: str, account_id: str) -> None:
    if event_type not in {"account.connected", "account.disconnected"} or not account_id:
        return
    entry = read_account_index().get("accounts", {}).get(account_id)
    if not isinstance(entry, dict):
        return
    user_id = str(entry.get("user_id") or "")
    if not valid_id(user_id):
        return
    user = read_user(user_id)
    if not user:
        return
    if event_type == "account.connected":
        user["connected"] = True
        user["connectedAt"] = utcnow()
        user.pop("disconnectedAt", None)
        save_user(user_id, user)
        return
    user["connected"] = False
    user["disconnectedAt"] = utcnow()
    save_user(user_id, user)
    unbind_account(account_id)


def project_latest_account_lifecycle(
    account_id: str, *, not_before: str | None = None
) -> None:
    if not EVENT_DB.exists():
        return
    query = """
        SELECT event_type FROM events
        WHERE account_id=? AND routed=1
          AND event_type IN ('account.connected','account.disconnected')
    """
    params: list[Any] = [account_id]
    if not_before:
        query += " AND received_at>=?"
        params.append(not_before)
    query += " ORDER BY rowid DESC LIMIT 1"
    with sqlite3.connect(EVENT_DB) as db:
        row = db.execute(query, params).fetchone()
    if row:
        project_account_lifecycle_event(str(row[0]), account_id)


def bind_account(account_id: str, user_id: str, profile_id: str) -> None:
    index = read_account_index()
    accounts = index.setdefault("accounts", {})
    accounts[account_id] = {
        "user_id": user_id,
        "profile_id": profile_id,
        "updated_at": utcnow(),
    }
    box.write_json(ACCOUNT_INDEX_FILE, index)
    if EVENT_DB.exists():
        with sqlite3.connect(EVENT_DB) as db:
            columns = {str(row[1]) for row in db.execute("PRAGMA table_info(events)").fetchall()}
            if {"account_id", "routed"}.issubset(columns):
                db.execute(
                    "UPDATE events SET routed=1 WHERE account_id=? AND routed=0",
                    (account_id,),
                )
    notify_event_waiters_soon()


def unbind_account(account_id: str) -> None:
    index = read_account_index()
    accounts = index.setdefault("accounts", {})
    accounts.pop(account_id, None)
    box.write_json(ACCOUNT_INDEX_FILE, index)


def api_key() -> str:
    if not API_KEY_FILE.exists():
        raise RuntimeError("Encrypted Zernio API key is missing")
    value = box.read_json(API_KEY_FILE).get("api_key")
    if not isinstance(value, str) or not value:
        raise RuntimeError("Encrypted Zernio API key is invalid")
    return value


def client() -> ZernioClient:
    return ZernioClient(api_key(), TRACE)


def object_id(item: dict[str, Any]) -> str | None:
    value = item.get("_id") or item.get("id") or item.get("accountId")
    return str(value) if value else None


def profile_id_of(item: dict[str, Any]) -> str | None:
    value = item.get("profileId")
    if isinstance(value, dict):
        return str(value.get("_id") or value.get("id") or "") or None
    if value:
        return str(value)
    profile = item.get("profile")
    if isinstance(profile, dict):
        return str(profile.get("_id") or profile.get("id") or "") or None
    return None


def new_session() -> tuple[str, dict[str, Any]]:
    session_id = secrets.token_urlsafe()
    state = {
        "created_at": utcnow(),
        "authenticated": False,
        "connectionIntent": None,
        "connectionFailureReason": None,
    }
    save_session(session_id, state)
    return session_id, state


def revoke_session(session_id: str) -> None:
    path = session_path(session_id)
    if path.exists():
        path.unlink()
        # Wake SSE waiters so a revoked session stops immediately without polling.
        notify_event_waiters_soon()


def rotate_authenticated_session(
    old_session_id: str | None,
    user_id: str,
    auth_method: str,
) -> tuple[str, dict[str, Any]]:
    if not valid_id(user_id) or not read_user(user_id):
        raise HTTPException(401, "Vitreum user not found")
    new_session_id = secrets.token_urlsafe()
    state = {
        "created_at": utcnow(),
        "authenticated": True,
        "authenticated_at": utcnow(),
        "authMethod": auth_method,
        "userId": user_id,
        "connectionIntent": None,
        "connectionFailureReason": None,
    }
    save_session(new_session_id, state)
    if old_session_id and valid_id(old_session_id) and old_session_id != new_session_id:
        revoke_session(old_session_id)
    return new_session_id, state


def authenticated_user(state: dict[str, Any]) -> dict[str, Any] | None:
    if state.get("authenticated") is not True:
        return None
    user_id = str(state.get("userId") or "")
    if not valid_id(user_id):
        return None
    user = read_user(user_id)
    return user or None


def require_authenticated_session(
    session_id: str | None,
) -> tuple[dict[str, Any], dict[str, Any]]:
    if not session_id:
        raise HTTPException(401, "Authentication required")
    state = read_session(session_id)
    user = authenticated_user(state)
    if not user:
        raise HTTPException(401, "Authentication required")
    return state, user


def set_session_cookie(response: HTMLResponse | RedirectResponse | JSONResponse, session_id: str) -> None:
    response.set_cookie(
        COOKIE_NAME,
        session_id,
        httponly=True,
        secure=urlsplit(PUBLIC_BASE).scheme == "https",
        samesite="lax",
        path="/",
    )


def browser_session(
    cookie_value: str | None,
) -> tuple[str, dict[str, Any], bool]:
    if cookie_value and valid_id(cookie_value) and session_path(cookie_value).exists():
        return cookie_value, read_session(cookie_value), False
    session_id, state = new_session()
    return session_id, state, True


async def exact_account(profile_id: str, account_id: str) -> dict[str, Any] | None:
    accounts = await client().list_accounts(profile_id=profile_id, platform="instagram")
    for account in accounts:
        if object_id(account) == account_id and profile_id_of(account) == profile_id:
            return account
    return None


async def find_account_by_id(account_id: str) -> dict[str, Any] | None:
    accounts = await client().list_accounts(platform="instagram")
    for account in accounts:
        if object_id(account) == account_id:
            return account
    return None

def normalize_instagram_username(value: str) -> str:
    return unicodedata.normalize("NFKC", str(value or "").strip()).lstrip("@").casefold()


async def find_bound_account_by_username(
    username: str,
) -> tuple[dict[str, Any], dict[str, Any]] | None:
    target = normalize_instagram_username(username)
    if not target:
        return None

    local_accounts = read_account_index().get("accounts", {})
    matches: list[tuple[dict[str, Any], dict[str, Any]]] = []
    for account in await client().list_accounts(platform="instagram"):
        if normalize_instagram_username(str(account.get("username") or "")) != target:
            continue
        account_id = object_id(account)
        profile_id = profile_id_of(account)
        if not account_id or not profile_id:
            continue
        binding = local_accounts.get(account_id)
        if not isinstance(binding, dict):
            continue
        user_id = str(binding.get("user_id") or "")
        if (
            not valid_id(user_id)
            or str(binding.get("profile_id") or "") != profile_id
        ):
            continue
        user = read_user(user_id)
        if (
            not user
            or str(user.get("accountId") or "") != account_id
            or str(user.get("profileId") or "") != profile_id
        ):
            continue
        platform_user_id = str(account.get("platformUserId") or "")
        stored_platform_user_id = str(user.get("instagramId") or "")
        if (
            platform_user_id
            and stored_platform_user_id
            and platform_user_id != stored_platform_user_id
        ):
            continue
        matches.append((account, user))

    return matches[0] if len(matches) == 1 else None


async def account_is_healthy(account_id: str, profile_id: str) -> tuple[bool, dict[str, Any] | None]:
    account = await exact_account(profile_id, account_id)
    if not account:
        return False, None
    try:
        health = await client().account_health(account_id)
    except ZernioError:
        return False, account
    token_status = health.get("tokenStatus") if isinstance(health.get("tokenStatus"), dict) else {}
    healthy = health.get("status") == "healthy" and token_status.get("valid") is not False
    return healthy, account


async def resolve_status(state: dict[str, Any]) -> tuple[str, dict[str, Any] | None]:
    user = authenticated_user(state)
    if not user:
        return "not_connected", None
    account_id = str(user.get("accountId") or "")
    profile_id = str(user.get("profileId") or "")
    if not account_id or not profile_id or not user.get("connected", False):
        return "not_connected", None
    healthy, account = await account_is_healthy(account_id, profile_id)
    if healthy:
        return "connected", account
    return "reconnect_required", account


async def ensure_provisional_profile(session_id: str, state: dict[str, Any]) -> tuple[dict[str, Any], str]:
    user = authenticated_user(state)
    if user:
        profile_id = str(user.get("profileId") or "")
        if profile_id:
            return state, profile_id

    profile_id = str(state.get("provisionalProfileId") or "")
    if profile_id:
        return state, profile_id

    profile_name = f"vitreum-login-{session_id[:10]}"
    idempotency_key = str(state.get("profileCreateIdempotencyKey") or "")
    if not idempotency_key:
        idempotency_key = str(uuid.uuid4())
        state["profileCreateIdempotencyKey"] = idempotency_key
        save_session(session_id, state)

    created = await client().create_profile(
        profile_name,
        idempotency_key=idempotency_key,
    )
    profile_id = object_id(created) or ""
    if not profile_id:
        raise HTTPException(502, "Zernio profile creation returned no id")
    state["provisionalProfileId"] = profile_id
    state["profileCreatedAt"] = utcnow()
    save_session(session_id, state)
    return state, profile_id


async def cleanup_empty_profile(profile_id: str) -> None:
    if not profile_id:
        return
    try:
        accounts = await client().list_accounts(profile_id=profile_id)
        if not any(a.get("isActive") for a in accounts):
            await client().delete_profile(profile_id)
    except ZernioError:
        return


async def sync_profile_metadata(
    profile_id: str,
    *,
    name: str | None = None,
    description: str | None = None,
) -> None:
    if not profile_id:
        raise HTTPException(500, "Canonical provider profile mapping is incomplete")
    changes: dict[str, Any] = {}
    if name is not None:
        changes["name"] = name
    if description is not None:
        changes["description"] = description
    if changes:
        await client().update_profile(profile_id, **changes)


async def bind_identity_after_oauth(
    session_id: str,
    state: dict[str, Any],
    fresh_account: dict[str, Any],
) -> tuple[dict[str, Any], dict[str, Any]]:
    fresh_account_id = object_id(fresh_account) or ""
    fresh_profile_id = profile_id_of(fresh_account) or ""
    platform_user_id = str(fresh_account.get("platformUserId") or "")
    username = str(fresh_account.get("username") or "")
    connect_started_at = str(state.get("connectStartedAt") or "") or None
    if not fresh_account_id or not fresh_profile_id or not platform_user_id:
        raise HTTPException(409, "Instagram identity could not be verified")

    async with identity_lock:
        user_index = read_user_index()
        existing_user_id = user_index.get(platform_user_id)

        if existing_user_id:
            user = read_user(existing_user_id)
            old_account_id = str(user.get("accountId") or "")
            old_profile_id = str(user.get("profileId") or "")

            # A cold login may have created a temporary duplicate provider connection.
            # If the canonical transport is still healthy, keep it and discard only the
            # newly-authorized duplicate after it has proven the Instagram identity.
            if old_account_id and old_profile_id and old_account_id != fresh_account_id:
                old_healthy, old_account = await account_is_healthy(old_account_id, old_profile_id)
                if old_healthy and old_account:
                    try:
                        await client().disconnect(fresh_account_id)
                    except ZernioError as exc:
                        if exc.status != 404:
                            raise
                    unbind_account(fresh_account_id)
                    await cleanup_empty_profile(fresh_profile_id)
                    user = {
                        **user,
                        "username": str(old_account.get("username") or username),
                        "lastLoginAt": utcnow(),
                    }
                    # Canonical Vitreum identity remains in encrypted local indexes.
                    save_user(existing_user_id, user)
                    bind_account(old_account_id, existing_user_id, old_profile_id)
                    state = {
                        **state,
                        "userId": existing_user_id,
                        "authenticated": True,
                        "authMethod": "instagram_oauth",
                        "connectionIntent": None,
                        "connectionFailureReason": None,
                    }
                    state.pop("provisionalProfileId", None)
                    save_session(session_id, state)
                    return state, old_account

            # Canonical transport is missing/unhealthy: adopt the fresh verified connection.
            if old_account_id and old_account_id != fresh_account_id:
                try:
                    await client().disconnect(old_account_id)
                except ZernioError as exc:
                    if exc.status != 404:
                        pass
                unbind_account(old_account_id)

            canonical_profile_id = fresh_profile_id
            if old_profile_id and old_profile_id != fresh_profile_id:
                try:
                    moved = await client().move_account(fresh_account_id, old_profile_id)
                    moved_account = moved.get("account") if isinstance(moved.get("account"), dict) else None
                    if moved_account:
                        fresh_account = moved_account
                    canonical_profile_id = old_profile_id
                    fresh_profile_id = profile_id_of(fresh_account) or canonical_profile_id
                except ZernioError:
                    canonical_profile_id = fresh_profile_id

            user = {
                **user,
                "userId": existing_user_id,
                "instagramId": platform_user_id,
                "accountId": fresh_account_id,
                "profileId": canonical_profile_id,
                "username": username,
                "lastLoginAt": utcnow(),
            }
            # Canonical Vitreum identity remains in encrypted local indexes.
            save_user(existing_user_id, user)
            bind_account(fresh_account_id, existing_user_id, canonical_profile_id)
            project_latest_account_lifecycle(
                fresh_account_id, not_before=connect_started_at
            )
            if old_profile_id and old_profile_id != canonical_profile_id:
                await cleanup_empty_profile(old_profile_id)
            if fresh_profile_id != canonical_profile_id:
                await cleanup_empty_profile(fresh_profile_id)
            user_id = existing_user_id
        else:
            user_id = secrets.token_urlsafe()
            await sync_profile_metadata(
                fresh_profile_id,
                name=f"vitreum-user-{user_id[:12]}",
                description="Vitreum Instagram user",
            )
            user_index[platform_user_id] = user_id
            save_user_index(user_index)
            user = {
                "userId": user_id,
                "instagramId": platform_user_id,
                "accountId": fresh_account_id,
                "profileId": fresh_profile_id,
                "username": username,
                "connected": False,
                "createdAt": utcnow(),
                "lastLoginAt": utcnow(),
            }
            save_user(user_id, user)
            bind_account(fresh_account_id, user_id, fresh_profile_id)
            project_latest_account_lifecycle(
                fresh_account_id, not_before=connect_started_at
            )

        state = {
            **state,
            "userId": user_id,
            "authenticated": True,
            "authMethod": "instagram_oauth",
            "connectionIntent": None,
            "connectionFailureReason": None,
        }
        state.pop("provisionalProfileId", None)
        save_session(session_id, state)
        return state, fresh_account


def oauth_host_allowed(url: str) -> bool:
    host = (urlsplit(url).hostname or "").lower()
    return host in ALLOWED_OAUTH_HOSTS


def ensure_event_db() -> None:
    STATE.mkdir(parents=True, exist_ok=True, mode=0o700)
    required = {
        "event_id",
        "event_type",
        "account_id",
        "resource_id",
        "routed",
        "payload_sha256",
        "payload_ciphertext",
        "received_at",
    }
    with sqlite3.connect(EVENT_DB) as db:
        existing = {
            str(row[1])
            for row in db.execute("PRAGMA table_info(events)").fetchall()
        }
        if existing and not required.issubset(existing):
            suffix = datetime.now(timezone.utc).strftime("%Y%m%d%H%M%S")
            db.execute(f"ALTER TABLE events RENAME TO events_legacy_{suffix}")
        db.execute(
            """CREATE TABLE IF NOT EXISTS events (
                event_id TEXT PRIMARY KEY,
                event_type TEXT NOT NULL,
                account_id TEXT,
                resource_id TEXT,
                routed INTEGER NOT NULL,
                payload_sha256 TEXT NOT NULL,
                payload_ciphertext BLOB NOT NULL,
                received_at TEXT NOT NULL
            )"""
        )


def event_resource_id(payload: dict[str, Any], event_type: str) -> str | None:
    candidates: list[Any] = []
    if event_type.startswith("post."):
        post = payload.get("post")
        if isinstance(post, dict):
            candidates.extend([post.get("id"), post.get("_id"), post.get("postId")])
    if event_type.startswith("message.") or event_type == "reaction.received":
        message = payload.get("message")
        if isinstance(message, dict):
            candidates.extend([message.get("id"), message.get("_id"), message.get("messageId")])
    if event_type == "comment.received":
        comment = payload.get("comment")
        if isinstance(comment, dict):
            candidates.extend([comment.get("id"), comment.get("_id"), comment.get("commentId")])
    if event_type.startswith("account."):
        account = payload.get("account")
        if isinstance(account, dict):
            candidates.extend([account.get("accountId"), account.get("id"), account.get("_id")])
    for value in candidates:
        if value:
            return str(value)
    return None


async def notify_event_waiters() -> None:
    global event_generation
    async with event_condition:
        event_generation += 1
        event_condition.notify_all()


def notify_event_waiters_soon() -> None:
    try:
        loop = asyncio.get_running_loop()
    except RuntimeError:
        return
    loop.create_task(notify_event_waiters())


def webhook_ready() -> bool:
    if not REGISTER_WEBHOOK or not WEBHOOK_STATE_FILE.exists():
        return False
    try:
        return box.read_json(WEBHOOK_STATE_FILE).get("verified") is True
    except ValueError:
        return False


ensure_event_db()


async def ensure_webhook() -> dict[str, Any] | None:
    if not REGISTER_WEBHOOK:
        return None
    endpoint_url = f"{PUBLIC_BASE}/api/zernio/webhook"
    if WEBHOOK_STATE_FILE.exists():
        stored = box.read_json(WEBHOOK_STATE_FILE)
        if (
            stored.get("url") == endpoint_url
            and stored.get("webhook_id")
            and stored.get("verified") is True
            and set(stored.get("events") or []) == set(WEBHOOK_EVENTS)
        ):
            return stored

    prior = (
        box.read_json(WEBHOOK_STATE_FILE)
        if WEBHOOK_STATE_FILE.exists()
        else {}
    )
    prior_secret = str(prior.get("secret") or "")
    secret = (
        prior_secret
        if prior.get("url") == endpoint_url and prior_secret
        else secrets.token_hex()
    )

    existing = await client().get_webhooks()
    remote = next(
        (
            item
            for item in existing
            if object_id(item) == str(prior.get("webhook_id") or "")
            or (
                item.get("url") == endpoint_url
                and item.get("name") == WEBHOOK_NAME
            )
        ),
        None,
    )

    if remote and object_id(remote):
        webhook_id = str(object_id(remote))
        await client().update_webhook(
            webhook_id,
            name=WEBHOOK_NAME,
            url=endpoint_url,
            events=WEBHOOK_EVENTS,
            secret=secret,
            is_active=True,
        )
    else:
        created = await client().create_webhook(
            {
                "name": WEBHOOK_NAME,
                "url": endpoint_url,
                "secret": secret,
                "events": WEBHOOK_EVENTS,
                "isActive": True,
            }
        )
        webhook = created.get("webhook") if isinstance(created.get("webhook"), dict) else created
        webhook_id = object_id(webhook)
        if not webhook_id:
            raise RuntimeError("Zernio webhook creation returned no id")
    stored = {
        "webhook_id": webhook_id,
        "url": endpoint_url,
        "secret": secret,
        "events": WEBHOOK_EVENTS,
        "verified": False,
    }
    box.write_json(WEBHOOK_STATE_FILE, stored)
    await client().test_webhook(webhook_id)
    stored["verified"] = True
    stored["verified_at"] = utcnow()
    box.write_json(WEBHOOK_STATE_FILE, stored)
    return stored


def media_from_post(post: dict[str, Any]) -> dict[str, Any]:
    media_items = post.get("mediaItems") if isinstance(post.get("mediaItems"), list) else []
    first = media_items[0] if media_items and isinstance(media_items[0], dict) else {}
    analytics = post.get("analytics") if isinstance(post.get("analytics"), dict) else {}
    return {
        "thumbnail_url": post.get("thumbnailUrl") or first.get("thumbnail") or first.get("url"),
        "media_url": first.get("url"),
        "permalink": post.get("platformPostUrl"),
        "media_product_type": post.get("mediaProductType") or post.get("mediaType") or first.get("type"),
        "media_type": post.get("mediaType") or first.get("type"),
        "like_count": analytics.get("likes"),
        "comments_count": analytics.get("comments"),
    }


async def connected_snapshot(account: dict[str, Any]) -> dict[str, Any]:
    account_id = object_id(account) or ""
    metadata = account.get("metadata") if isinstance(account.get("metadata"), dict) else {}
    profile_data = metadata.get("profileData") if isinstance(metadata.get("profileData"), dict) else {}
    analytics: dict[str, Any] = {}
    publishing: dict[str, Any] = {}
    try:
        analytics = await client().analytics(
            account_id=account_id,
            limit=RECENT_CONTENT_PREVIEW_ITEMS,
        )
    except ZernioError:
        analytics = {}
    try:
        publishing = await client().instagram_publishing_limit(account_id)
    except ZernioError:
        publishing = {}

    overview = analytics.get("overview") if isinstance(analytics.get("overview"), dict) else {}
    posts = analytics.get("posts") if isinstance(analytics.get("posts"), list) else []
    profile = {
        "id": account.get("platformUserId"),
        "username": account.get("username"),
        "name": profile_data.get("displayName") or account.get("displayName") or account.get("username"),
        "biography": profile_data.get("bio"),
        "website": profile_data.get("website"),
        "profile_picture_url": account.get("profilePicture") or profile_data.get("profilePicture"),
        "followers_count": profile_data.get("followersCount", account.get("followersCount")),
        "follows_count": profile_data.get("followsCount"),
        "media_count": overview.get("totalPosts"),
    }
    quota_usage = (
        publishing.get("quotaUsage")
        if "quotaUsage" in publishing
        else publishing.get("quota_usage")
    )
    quota_total = (
        publishing.get("quotaTotal")
        if "quotaTotal" in publishing
        else publishing.get("quota_total")
    )
    return {
        "status": "connected",
        "workspace": {"name": account.get("username"), "used": 1},
        "profile": profile,
        "media": [media_from_post(p) for p in posts[:8] if isinstance(p, dict)],
        "capabilities": customer_capabilities(),
        "automationCapabilities": automation_capabilities(),
        "publishingLimit": {
            "quota_usage": quota_usage,
            "quota_total": quota_total,
        }
        if quota_usage is not None or quota_total is not None
        else None,
        "webhookReady": webhook_ready(),
    }


HOLDING_HTML = """<!doctype html><html lang="en"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>Vitreum · Connect Instagram</title>
<style>body{margin:0;min-height:100vh;display:grid;place-items:center;background:#f7f7f8;font-family:Inter,system-ui;color:#17181c}
.card{width:min(420px,calc(100% - 32px));background:#fff;border:1px solid #e7e7ea;border-radius:18px;padding:30px;text-align:center}
.mark{width:52px;height:52px;border-radius:15px;margin:0 auto 15px;background:linear-gradient(145deg,#635bff,#b145d6,#f05673,#f2a544);display:grid;place-items:center;color:#fff;font-weight:900}
h1{font-size:20px;margin:0 0 8px}p{font-size:13px;color:#747982;line-height:1.55;margin:0}</style></head>
<body><div class="card"><div class="mark">V</div><h1>Preparing Instagram</h1><p>Vitreum is preparing a secure Instagram authorization window.</p></div></body></html>"""


def callback_page(title: str, detail: str, status: str) -> HTMLResponse:
    payload = json.dumps({"type": "vitreum:instagram-connect", "status": status})
    return HTMLResponse(
        f"""<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Vitreum · Instagram</title><style>body{{font-family:Inter,system-ui;margin:0;display:grid;place-items:center;min-height:100vh;background:#f7f7f8;color:#17181c}}
.c{{background:#fff;border:1px solid #e7e7ea;border-radius:18px;padding:28px;max-width:420px;text-align:center}}h1{{font-size:20px;margin:0 0 8px}}p{{font-size:13px;color:#747982;line-height:1.55}}</style></head>
<body><div class="c"><h1>{title}</h1><p>{detail}</p></div>
<script>try{{if(window.opener)window.opener.postMessage({payload},window.location.origin);}}catch(_e){{}}
try{{window.close();}}catch(_e){{}}</script></body></html>""",
        headers={"Cache-Control": "no-store"},
    )


@app.get("/", response_class=HTMLResponse)
async def home(vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME)) -> HTMLResponse:
    session_id, _, created = browser_session(vitreum_zernio_session)
    dashboard_html = VITREUM_ADMIN_HTML.replace(
        "</body>", INSTAGRAM_RECOVERY_INJECTION + COMMUNITY_BROWSER_INJECTION + "</body>"
    )
    response = HTMLResponse(dashboard_html, headers={"Cache-Control": "no-store"})
    if created or vitreum_zernio_session:
        set_session_cookie(response, session_id)
    return response



@app.get("/api/auth/session")
async def auth_session(
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    session_id, state, created = browser_session(vitreum_zernio_session)
    user = authenticated_user(state)
    payload: dict[str, Any] = {"authenticated": bool(user)}
    if user:
        payload["user"] = {
            "id": user.get("userId"),
            "username": user.get("username"),
            "loginUsername": user.get("loginUsername"),
            "hasPassword": bool(user.get("passwordHash")),
            "connectionState": (
                "connected" if user.get("connected") else "disconnected"
            ),
        }
        payload["authMethod"] = state.get("authMethod")
    response = JSONResponse(payload, headers={"Cache-Control": "no-store"})
    if created or not vitreum_zernio_session:
        set_session_cookie(response, session_id)
    return response


@app.post("/api/auth/logout")
async def auth_logout(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    if vitreum_zernio_session and valid_id(vitreum_zernio_session):
        revoke_session(vitreum_zernio_session)
    response = JSONResponse({"ok": True})
    response.delete_cookie(
        COOKIE_NAME,
        path="/",
        secure=urlsplit(PUBLIC_BASE).scheme == "https",
        httponly=True,
        samesite="lax",
    )
    return response


@app.post("/api/auth/password/setup")
async def password_setup(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    state, current_user = require_authenticated_session(vitreum_zernio_session)
    user_id = str(state["userId"])
    body = await request.json()
    if not isinstance(body, dict):
        raise HTTPException(400, "Invalid password setup request")
    login_username = str(body.get("username") or "").strip()
    username_key = normalize_login_username(login_username)
    password = body.get("password")
    if not username_key or not isinstance(password, str) or not password:
        raise HTTPException(400, "Username and password are required")
    if current_user.get("passwordHash"):
        raise HTTPException(409, "Password login is already configured")

    password_hash = await asyncio.to_thread(hash_password, password)
    async with identity_lock:
        user = read_user(user_id)
        if not user:
            raise HTTPException(401, "Vitreum user not found")
        if user.get("passwordHash"):
            raise HTTPException(409, "Password login is already configured")
        index = read_login_index()
        owner = index.get(username_key)
        if owner and owner != user_id:
            raise HTTPException(409, "That Vitreum username is already in use")
        previous = dict(index)
        index[username_key] = user_id
        save_login_index(index)
        try:
            user = {
                **user,
                "loginUsername": login_username,
                "passwordHash": password_hash,
                "passwordConfiguredAt": utcnow(),
            }
            save_user(user_id, user)
        except Exception:
            save_login_index(previous)
            raise
    return JSONResponse({"ok": True, "loginUsername": login_username})


@app.post("/api/auth/password/login")
async def password_login(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    body = await request.json()
    if not isinstance(body, dict):
        raise HTTPException(400, "Invalid login request")
    username_key = normalize_login_username(str(body.get("username") or ""))
    password = body.get("password")
    if not username_key or not isinstance(password, str) or not password:
        raise HTTPException(401, "Invalid username or password")

    user_id = read_login_index().get(username_key)
    user = read_user(user_id) if user_id else {}
    password_hash = str(user.get("passwordHash") or "") or None
    if not await asyncio.to_thread(verify_password, password_hash, password):
        raise HTTPException(401, "Invalid username or password")
    if not user_id or not user or not password_hash:
        raise HTTPException(401, "Invalid username or password")

    if password_needs_rehash(password_hash):
        refreshed_hash = await asyncio.to_thread(hash_password, password)
        async with identity_lock:
            current = read_user(user_id)
            if current and str(current.get("passwordHash") or "") == password_hash:
                current["passwordHash"] = refreshed_hash
                current["passwordRehashedAt"] = utcnow()
                save_user(user_id, current)
                user = current

    new_session_id, _ = rotate_authenticated_session(
        vitreum_zernio_session, user_id, "password"
    )
    response = JSONResponse({
        "ok": True,
        "user": {
            "id": user_id,
            "username": user.get("username"),
            "loginUsername": user.get("loginUsername"),
            "connectionState": (
                "connected" if user.get("connected") else "disconnected"
            ),
        },
    })
    set_session_cookie(response, new_session_id)
    return response


def _community_public_status(payload: dict[str, Any]) -> dict[str, Any]:
    return {key: value for key, value in payload.items() if key != "keyMode"}


@app.get("/api/admin/community-browser/status")
async def community_browser_status(
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    state, _ = require_authenticated_session(vitreum_zernio_session)
    user_id = str(state["userId"])
    try:
        payload = await asyncio.to_thread(community_browser.status, user_id)
    except CommunityBrowserError as exc:
        raise HTTPException(
            status_code=exc.status,
            detail={"code": exc.code, "message": exc.message},
        ) from exc
    return JSONResponse(_community_public_status(payload), headers={"Cache-Control": "no-store"})


@app.post("/api/admin/community-browser/start")
async def community_browser_start(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    state, _ = require_authenticated_session(vitreum_zernio_session)
    user_id = str(state["userId"])
    try:
        payload = await asyncio.to_thread(community_browser.start, user_id)
    except CommunityBrowserError as exc:
        raise HTTPException(
            status_code=exc.status,
            detail={"code": exc.code, "message": exc.message},
        ) from exc
    return JSONResponse(_community_public_status(payload), headers={"Cache-Control": "no-store"})


@app.post("/api/admin/community-browser/login")
async def community_browser_login(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    state, _ = require_authenticated_session(vitreum_zernio_session)
    user_id = str(state["userId"])
    body = await request.json()
    if not isinstance(body, dict):
        raise HTTPException(400, "Invalid Instagram login request")
    username = str(body.get("username") or "").strip()
    password = str(body.get("password") or "")
    try:
        payload = await asyncio.to_thread(
            community_browser.submit_credentials,
            user_id,
            username,
            password,
        )
    except CommunityBrowserError as exc:
        raise HTTPException(
            status_code=exc.status,
            detail={"code": exc.code, "message": exc.message},
        ) from exc
    finally:
        username = ""
        password = ""
        body.clear()
    return JSONResponse(_community_public_status(payload), headers={"Cache-Control": "no-store"})


@app.post("/api/admin/community-browser/verify")
async def community_browser_verify(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    state, _ = require_authenticated_session(vitreum_zernio_session)
    user_id = str(state["userId"])
    body = await request.json()
    if not isinstance(body, dict):
        raise HTTPException(400, "Invalid Instagram verification request")
    code = str(body.get("code") or "").strip()
    try:
        payload = await asyncio.to_thread(
            community_browser.submit_verification_code,
            user_id,
            code,
        )
    except CommunityBrowserError as exc:
        raise HTTPException(
            status_code=exc.status,
            detail={"code": exc.code, "message": exc.message},
        ) from exc
    finally:
        code = ""
        body.clear()
    return JSONResponse(_community_public_status(payload), headers={"Cache-Control": "no-store"})


@app.post("/api/admin/community-browser/save")
async def community_browser_save(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    state, _ = require_authenticated_session(vitreum_zernio_session)
    user_id = str(state["userId"])
    try:
        payload = await asyncio.to_thread(community_browser.save_and_stop, user_id)
    except CommunityBrowserError as exc:
        raise HTTPException(
            status_code=exc.status,
            detail={"code": exc.code, "message": exc.message},
        ) from exc
    return JSONResponse(_community_public_status(payload), headers={"Cache-Control": "no-store"})


@app.post("/api/admin/community-browser/cancel")
async def community_browser_cancel(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    state, _ = require_authenticated_session(vitreum_zernio_session)
    user_id = str(state["userId"])
    try:
        payload = await asyncio.to_thread(community_browser.cancel, user_id)
    except CommunityBrowserError as exc:
        raise HTTPException(
            status_code=exc.status,
            detail={"code": exc.code, "message": exc.message},
        ) from exc
    return JSONResponse(_community_public_status(payload), headers={"Cache-Control": "no-store"})


@app.post("/api/admin/community-browser/disconnect")
async def community_browser_disconnect(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    state, _ = require_authenticated_session(vitreum_zernio_session)
    user_id = str(state["userId"])
    try:
        payload = await asyncio.to_thread(community_browser.disconnect, user_id)
    except CommunityBrowserError as exc:
        raise HTTPException(
            status_code=exc.status,
            detail={"code": exc.code, "message": exc.message},
        ) from exc
    return JSONResponse(_community_public_status(payload), headers={"Cache-Control": "no-store"})


@app.get("/api/admin/instagram/status")
async def instagram_status(
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    session_id, state, created = browser_session(vitreum_zernio_session)
    user = authenticated_user(state)
    try:
        status, account = await resolve_status(state)
    except ZernioError as exc:
        raise HTTPException(502, f"Unable to verify Instagram connection ({exc.code})") from exc
    response = JSONResponse(
        {
            "authenticated": bool(user),
            "status": status,
            "workspaceBound": bool(user),
            "channelAuthorized": bool(account),
            "connectionIntent": state.get("connectionIntent"),
            "attemptId": state.get("connectionAttemptId"),
            "failureReason": state.get("connectionFailureReason"),
        },
        headers={"Cache-Control": "no-store"},
    )
    if created or vitreum_zernio_session:
        set_session_cookie(response, session_id)
    return response


@app.get("/api/admin/instagram/overview")
async def instagram_overview(
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    state, user = require_authenticated_session(vitreum_zernio_session)
    try:
        status, account = await resolve_status(state)
        if status == "connected" and account:
            if REGISTER_WEBHOOK:
                try:
                    await ensure_webhook()
                except (ZernioError, RuntimeError):
                    pass
            payload = await connected_snapshot(account)
        else:
            payload = {
                "status": status,
                "workspace": None,
                "profile": None,
                "media": [],
                "capabilities": [],
                "webhookReady": webhook_ready(),
            }
    except ZernioError as exc:
        raise HTTPException(502, f"Unable to load Instagram account ({exc.code})") from exc

    return JSONResponse(payload, headers={"Cache-Control": "no-store"})


@app.post("/api/admin/instagram/connect/prepare")
async def instagram_connect_prepare(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    session_id, state, created = browser_session(vitreum_zernio_session)

    if state.get("connectionIntent") == "authorizing" and state.get("connectionAttemptId"):
        response = JSONResponse(
            {
                "status": "in_progress",
                "attemptId": state.get("connectionAttemptId"),
            }
        )
        set_session_cookie(response, session_id)
        return response

    try:
        current_status, _ = await resolve_status(state)
        if current_status == "connected":
            response = JSONResponse({"status": "connected"})
            set_session_cookie(response, session_id)
            return response

        state, profile_id = await ensure_provisional_profile(session_id, state)
        user_id = str(state.get("userId") or "")
        reconnect_account_id: str | None = None
        expected_platform_user_id: str | None = None
        expected_username: str | None = None
        if valid_id(user_id):
            user = read_user(user_id)
            value = str(user.get("accountId") or "")
            reconnect_account_id = value or None
            expected_platform_user_id = str(user.get("instagramId") or "") or None
            expected_username = str(user.get("username") or "") or None

        attempt_id = secrets.token_urlsafe()
        try:
            auth_url = await client().instagram_connect_url(
                profile_id=profile_id,
                redirect_url=f"{PUBLIC_BASE}/instagram/connect/success",
                reconnect_account_id=reconnect_account_id,
                brand_name=ZERNIO_CONNECT_BRAND_NAME if ZERNIO_CONNECT_WELCOME else None,
                language=None,
            )
        except ZernioError as exc:
            # A cancelled anonymous signup can leave a local provisional-profile
            # reference after the provider has already removed that empty profile.
            # Recover only from the provider's explicit not-found signal; this is
            # resource reconciliation, not a generic retry policy.
            if exc.code != "profile_not_found" or valid_id(user_id):
                raise
            state.pop("provisionalProfileId", None)
            state.pop("profileCreatedAt", None)
            state.pop("profileCreateIdempotencyKey", None)
            save_session(session_id, state)
            state, profile_id = await ensure_provisional_profile(session_id, state)
            auth_url = await client().instagram_connect_url(
                profile_id=profile_id,
                redirect_url=f"{PUBLIC_BASE}/instagram/connect/success",
                reconnect_account_id=None,
                brand_name=ZERNIO_CONNECT_BRAND_NAME if ZERNIO_CONNECT_WELCOME else None,
                language=None,
            )
        if not oauth_host_allowed(auth_url):
            raise HTTPException(502, "Provider returned an unexpected OAuth host")

        state.update(
            {
                "connectionIntent": "authorizing",
                "connectionAttemptId": attempt_id,
                "connectionFailureReason": None,
                "connectProfileId": profile_id,
                "connectAuthUrl": auth_url,
                "connectStartedAt": utcnow(),
                "connectExpectedAccountId": reconnect_account_id,
                "connectExpectedPlatformUserId": expected_platform_user_id,
                "connectExpectedUsername": expected_username,
            }
        )
        save_session(session_id, state)
    except ZernioError as exc:
        detail = exc.message if exc.status == 402 else f"Instagram connection could not start ({exc.code})"
        raise HTTPException(502 if exc.status != 402 else 402, detail) from exc

    response = JSONResponse(
        {
            "status": "ready",
            "attemptId": attempt_id,
            "launchUrl": f"/instagram/connect/launch/{attempt_id}",
        }
    )
    if created or vitreum_zernio_session:
        set_session_cookie(response, session_id)
    return response


@app.post("/api/admin/instagram/connect/recover")
async def instagram_connect_recover(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    session_id, state, created = browser_session(vitreum_zernio_session)
    if authenticated_user(state):
        raise HTTPException(409, "Vitreum is already signed in")

    if state.get("connectionIntent") == "authorizing" and state.get("connectionAttemptId"):
        response = JSONResponse(
            {
                "status": "in_progress",
                "attemptId": state.get("connectionAttemptId"),
            }
        )
        set_session_cookie(response, session_id)
        return response

    body = await request.json()
    if not isinstance(body, dict):
        raise HTTPException(400, "Invalid Instagram recovery request")
    username = str(body.get("username") or "").strip()
    if not username:
        raise HTTPException(400, "Instagram username is required")

    try:
        match = await find_bound_account_by_username(username)
        if not match:
            raise HTTPException(
                404,
                "Unable to recover this Instagram connection. Check the username or use Connect Instagram.",
            )
        account, user = match
        account_id = str(user.get("accountId") or "")
        profile_id = str(user.get("profileId") or "")
        expected_platform_user_id = (
            str(account.get("platformUserId") or "")
            or str(user.get("instagramId") or "")
            or None
        )
        expected_username = str(account.get("username") or "") or None
        if not account_id or not profile_id or not expected_username:
            raise HTTPException(409, "Existing Instagram connection is incomplete")

        attempt_id = secrets.token_urlsafe()
        auth_url = await client().instagram_connect_url(
            profile_id=profile_id,
            redirect_url=f"{PUBLIC_BASE}/instagram/connect/success",
            reconnect_account_id=account_id,
            brand_name=ZERNIO_CONNECT_BRAND_NAME if ZERNIO_CONNECT_WELCOME else None,
            language=None,
        )
        if not oauth_host_allowed(auth_url):
            raise HTTPException(502, "Provider returned an unexpected OAuth host")

        state.update(
            {
                "connectionIntent": "authorizing",
                "connectionAttemptId": attempt_id,
                "connectionFailureReason": None,
                "connectProfileId": profile_id,
                "connectAuthUrl": auth_url,
                "connectStartedAt": utcnow(),
                "connectExpectedAccountId": account_id,
                "connectExpectedPlatformUserId": expected_platform_user_id,
                "connectExpectedUsername": expected_username,
            }
        )
        save_session(session_id, state)
    except ZernioError as exc:
        raise HTTPException(
            502,
            f"Instagram reconnection could not start ({exc.code})",
        ) from exc
    finally:
        username = ""
        if isinstance(body, dict):
            body.clear()

    response = JSONResponse(
        {
            "status": "ready",
            "attemptId": attempt_id,
            "launchUrl": f"/instagram/connect/launch/{attempt_id}",
        }
    )
    if created or vitreum_zernio_session:
        set_session_cookie(response, session_id)
    return response


@app.post("/api/admin/instagram/connect/cancel")
async def instagram_connect_cancel(
    request: Request,
    attempt: str | None = None,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    if not vitreum_zernio_session:
        return JSONResponse({"ok": True})
    state = read_session(vitreum_zernio_session)
    current_attempt = str(state.get("connectionAttemptId") or "")
    if attempt and current_attempt and attempt != current_attempt:
        raise HTTPException(409, "A newer Instagram connection attempt is active")
    profile_id = str(state.get("provisionalProfileId") or "")
    state["connectionIntent"] = None
    state["connectionFailureReason"] = "customer_cancelled"
    state.pop("connectionAttemptId", None)
    state.pop("connectAuthUrl", None)
    state.pop("connectProfileId", None)
    state.pop("connectExpectedAccountId", None)
    state.pop("connectExpectedPlatformUserId", None)
    state.pop("connectExpectedUsername", None)
    save_session(vitreum_zernio_session, state)
    if profile_id and not state.get("userId"):
        await cleanup_empty_profile(profile_id)
        state.pop("provisionalProfileId", None)
        save_session(vitreum_zernio_session, state)
    return JSONResponse({"ok": True})


@app.get("/instagram/connect/holding", response_class=HTMLResponse)
async def instagram_connect_holding() -> HTMLResponse:
    return HTMLResponse(HOLDING_HTML, headers={"Cache-Control": "no-store"})


@app.get("/instagram/connect/launch/{attempt_id}")
async def instagram_connect_launch(
    attempt_id: str,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> RedirectResponse:
    if not vitreum_zernio_session:
        raise HTTPException(401, "Vitreum session missing")
    state = read_session(vitreum_zernio_session)
    if state.get("connectionIntent") != "authorizing":
        raise HTTPException(409, "No Instagram authorization is active")
    if str(state.get("connectionAttemptId") or "") != attempt_id:
        raise HTTPException(409, "Instagram authorization attempt is stale")
    auth_url = str(state.get("connectAuthUrl") or "")
    if not auth_url or not oauth_host_allowed(auth_url):
        raise HTTPException(502, "Instagram authorization URL is unavailable")
    return RedirectResponse(auth_url, status_code=302, headers={"Cache-Control": "no-store"})


@app.get("/instagram/connect/success", response_class=HTMLResponse)
async def instagram_connect_success(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> HTMLResponse:
    if not vitreum_zernio_session:
        raise HTTPException(401, "Vitreum session missing after OAuth")
    state = read_session(vitreum_zernio_session)
    qp = request.query_params

    if qp.get("error"):
        error = str(qp.get("error") or "")
        platform_error = str(qp.get("platform_error") or "")
        reason = "customer_cancelled" if "denied" in platform_error.lower() else "permission_denied"
        state["connectionIntent"] = None
        state["connectionFailureReason"] = reason
        state["lastProviderError"] = {
            "error": error,
            "error_reason": qp.get("error_reason"),
            "request_id": qp.get("request_id"),
            "stage": qp.get("stage"),
        }
        state.pop("connectionAttemptId", None)
        state.pop("connectAuthUrl", None)
        state.pop("connectExpectedAccountId", None)
        state.pop("connectExpectedPlatformUserId", None)
        state.pop("connectExpectedUsername", None)
        save_session(vitreum_zernio_session, state)
        return callback_page(
            "Instagram connection not completed",
            "Return to Vitreum and try again when you are ready.",
            "not_connected",
        )

    expected_profile = str(state.get("connectProfileId") or "")
    expected_account_id = str(state.get("connectExpectedAccountId") or "")
    expected_platform_user_id = str(state.get("connectExpectedPlatformUserId") or "")
    expected_username = str(state.get("connectExpectedUsername") or "")
    returned_profile = str(qp.get("profileId") or "")
    account_id = str(qp.get("accountId") or "")
    if not expected_profile or returned_profile != expected_profile or not account_id:
        raise HTTPException(400, "OAuth result did not match the expected Vitreum connection")
    if expected_account_id and account_id != expected_account_id:
        raise HTTPException(409, "OAuth returned a different Instagram account than expected")

    try:
        account = await exact_account(expected_profile, account_id)
        if not account:
            raise HTTPException(409, "Connected account is not present in the expected Zernio profile")
        actual_platform_user_id = str(account.get("platformUserId") or "")
        actual_username = str(account.get("username") or "")
        if expected_platform_user_id and actual_platform_user_id != expected_platform_user_id:
            raise HTTPException(409, "OAuth returned a different Instagram identity than expected")
        if (
            expected_username
            and normalize_instagram_username(actual_username)
            != normalize_instagram_username(expected_username)
        ):
            raise HTTPException(409, "OAuth returned a different Instagram username than expected")
        health = await client().account_health(account_id)
        if health.get("status") != "healthy":
            raise HTTPException(409, "Instagram connection is not healthy")
        state, account = await bind_identity_after_oauth(
            vitreum_zernio_session,
            state,
            account,
        )
        state["connectionIntent"] = None
        state["connectionFailureReason"] = None
        state.pop("connectionAttemptId", None)
        state.pop("connectAuthUrl", None)
        state.pop("connectProfileId", None)
        state.pop("connectExpectedAccountId", None)
        state.pop("connectExpectedPlatformUserId", None)
        state.pop("connectExpectedUsername", None)
        save_session(vitreum_zernio_session, state)
        user_id = str(state.get("userId") or "")
        new_session_id, _ = rotate_authenticated_session(
            vitreum_zernio_session, user_id, "instagram_oauth"
        )
        if REGISTER_WEBHOOK:
            try:
                await ensure_webhook()
            except (ZernioError, RuntimeError):
                pass
    except ZernioError as exc:
        raise HTTPException(502, f"Server verification failed ({exc.code})") from exc

    response = callback_page(
        "Instagram connected",
        "Vitreum verified the Instagram account and signed you in.",
        "connected",
    )
    set_session_cookie(response, new_session_id)
    return response


@app.get("/instagram/connect/failure", response_class=HTMLResponse)
async def instagram_connect_failure() -> HTMLResponse:
    return callback_page(
        "Instagram connection not completed",
        "Return to Vitreum and try again.",
        "not_connected",
    )


@app.post("/api/admin/actions/mark-conversation-read")
async def mark_conversation_read_action(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    state, user = require_authenticated_session(vitreum_zernio_session)
    if user.get("connected") is not True:
        raise HTTPException(409, "Instagram is not connected")
    body = await request.json()
    if not isinstance(body, dict):
        raise HTTPException(400, "Invalid action request")
    conversation_id = str(body.get("conversationId") or "").strip()
    account_id = str(user.get("accountId") or "")
    if not conversation_id or not account_id:
        raise HTTPException(400, "conversationId is required")
    dispatcher = ActionDispatcher(ZernioActionTransport(client()))
    try:
        executed = await dispatcher.dispatch(
            ActorRef(kind="human", actor_id=str(state["userId"])),
            ActionIntent(
                kind="conversation.mark_read",
                connection_id=account_id,
                resource_id=conversation_id,
            ),
        )
    except ZernioError as exc:
        raise HTTPException(exc.status, exc.code) from exc
    return JSONResponse({"ok": True, "action": executed["intent"]})


@app.post("/api/admin/instagram/disconnect")
async def instagram_disconnect(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> JSONResponse:
    ensure_same_origin(request)
    _state, user = require_authenticated_session(vitreum_zernio_session)
    account_id = str(user.get("accountId") or "")
    if not account_id or user.get("connected") is not True:
        return JSONResponse({"ok": True, "status": "not_connected"})
    try:
        await client().disconnect(account_id)
    except ZernioError as exc:
        if exc.status == 404:
            # Recovery is explicit: provider says the account is already gone. The
            # signed lifecycle projection remains authoritative during normal flow.
            raise HTTPException(409, "Provider account is already disconnected; reconcile before retrying") from exc
        raise HTTPException(502, f"Disconnect failed ({exc.code})") from exc
    return JSONResponse({"ok": True, "status": "disconnect_requested"})


@app.post("/api/zernio/webhook")
async def zernio_webhook(request: Request) -> JSONResponse:
    if not WEBHOOK_STATE_FILE.exists():
        raise HTTPException(503, "Webhook is not configured")
    raw = await request.body()
    signature = request.headers.get("X-Zernio-Signature")
    stored = box.read_json(WEBHOOK_STATE_FILE)
    secret = str(stored.get("secret") or "")
    if not signature or not secret:
        raise HTTPException(401, "Missing webhook signature")
    expected = hmac.new(secret.encode(), raw, hashlib.sha256).hexdigest()
    if not hmac.compare_digest(expected, signature.lower()):
        raise HTTPException(401, "Invalid webhook signature")

    try:
        payload = json.loads(raw)
    except json.JSONDecodeError as exc:
        raise HTTPException(400, "Invalid JSON") from exc

    event_id = str(payload.get("id") or request.headers.get("X-Zernio-Event-Id") or "")
    event_type = str(payload.get("event") or request.headers.get("X-Zernio-Event") or "")
    account = payload.get("account") if isinstance(payload.get("account"), dict) else {}
    account_id = str(account.get("accountId") or account.get("id") or payload.get("accountId") or "") or None
    index = read_account_index()
    route_entry = index.get("accounts", {}).get(account_id) if account_id else None
    routed = isinstance(route_entry, dict)
    tenant_id = str(route_entry.get("user_id") or "") if routed else ""
    digest = hashlib.sha256(raw).hexdigest()
    resource_id = event_resource_id(payload, event_type)
    payload_ciphertext = box.seal_bytes(raw)

    inserted = False
    if event_id:
        with sqlite3.connect(EVENT_DB) as db:
            cursor = db.execute(
                "INSERT OR IGNORE INTO events(event_id,event_type,account_id,resource_id,routed,payload_sha256,payload_ciphertext,received_at) VALUES(?,?,?,?,?,?,?,?)",
                (
                    event_id,
                    event_type,
                    account_id,
                    resource_id,
                    1 if routed else 0,
                    digest,
                    payload_ciphertext,
                    utcnow(),
                ),
            )
            inserted = cursor.rowcount == 1
    if inserted:
        if routed and account_id:
            project_account_lifecycle_event(event_type, account_id)
        await notify_event_waiters()
    if ADMIN_LIVE and routed and event_type == "message.received":
        runtime = admin_runtime
        if runtime is None:
            raise HTTPException(503, "Admin DM worker is unavailable")
        if not tenant_id:
            raise HTTPException(500, "Routed Instagram account has no tenant mapping")
        try:
            runtime.ingest_zernio(payload, tenant_id=tenant_id)
        except ZernioContractError as exc:
            raise HTTPException(400, str(exc)) from exc
    return JSONResponse({"ok": True})


@app.get("/api/events/stream")
async def event_stream(
    request: Request,
    vitreum_zernio_session: str | None = Cookie(default=None, alias=COOKIE_NAME),
) -> StreamingResponse:
    state, user = require_authenticated_session(vitreum_zernio_session)

    last_event_id = request.headers.get("Last-Event-ID", "").strip()
    if last_event_id.isdigit():
        initial_cursor = int(last_event_id)
    else:
        with sqlite3.connect(EVENT_DB) as db:
            row = db.execute("SELECT COALESCE(MAX(rowid), 0) FROM events").fetchone()
            initial_cursor = int(row[0] if row else 0)

    async def stream():
        cursor = initial_cursor
        yield "event: ready\ndata: {}\n\n"
        while True:
            async with event_condition:
                observed_generation = event_generation

            try:
                state, user = require_authenticated_session(vitreum_zernio_session)
            except HTTPException:
                return
            account_id = str(user.get("accountId") or "")
            delivered = False

            if account_id:
                with sqlite3.connect(EVENT_DB) as db:
                    db.row_factory = sqlite3.Row
                    rows = db.execute(
                        """
                        SELECT rowid AS sequence,event_id,event_type,account_id,resource_id,received_at
                        FROM events
                        WHERE rowid>? AND account_id=? AND routed=1
                        ORDER BY rowid ASC
                        """,
                        (cursor, account_id),
                    )
                    for row in rows:
                        cursor = int(row["sequence"])
                        payload = {
                            "id": row["event_id"],
                            "event": row["event_type"],
                            "accountId": row["account_id"],
                            "resourceId": row["resource_id"],
                            "receivedAt": row["received_at"],
                        }
                        yield (
                            f"id: {cursor}\n"
                            "event: zernio\n"
                            f"data: {json.dumps(payload, separators=(',', ':'))}\n\n"
                        )
                        delivered = True

            if delivered:
                continue

            async with event_condition:
                await event_condition.wait_for(
                    lambda: event_generation != observed_generation
                )

    return StreamingResponse(
        stream(),
        media_type="text/event-stream",
        headers={
            "Cache-Control": "no-cache, no-transform",
            "X-Accel-Buffering": "no",
        },
    )
