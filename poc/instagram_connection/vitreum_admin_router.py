from __future__ import annotations

import asyncio
import hashlib
import hmac
import json
import os
import re
import secrets
from datetime import datetime, timezone
from pathlib import Path
from typing import Any
from urllib.error import HTTPError, URLError
from urllib.parse import quote, urlencode, urlsplit
from urllib.request import Request as UrlRequest, urlopen

from fastapi import APIRouter, HTTPException, Request
from fastapi.responses import HTMLResponse, JSONResponse, PlainTextResponse, RedirectResponse

from secure_state import SecretBox


BASE = Path(__file__).resolve().parent
STATE = BASE / ".state"
HMA_STATE = STATE / "hookmyapp"
HMA_STATE.mkdir(parents=True, exist_ok=True, mode=0o700)

PUBLIC_BASE = os.getenv(
    "HOOKMYAPP_PUBLIC_BASE",
    os.getenv("MODE_B_PUBLIC_BASE", "https://insta-test.7x0.ir"),
).rstrip("/")
PUBLIC_ORIGIN = f"{urlsplit(PUBLIC_BASE).scheme}://{urlsplit(PUBLIC_BASE).netloc}"
API_BASE = "https://api.hookmyapp.com"

PROFILE_FIELDS = (
    "id,username,name,biography,website,profile_picture_url,"
    "followers_count,follows_count,media_count"
)
MEDIA_FIELDS = (
    "id,caption,media_type,media_product_type,media_url,permalink,"
    "thumbnail_url,timestamp,like_count,comments_count"
)

router = APIRouter(tags=["vitreum-admin-mvp"])
SECRET_BOX = SecretBox(STATE)
BACKEND_CREDENTIAL = HMA_STATE / "backend-credential.enc"
TENANT_STATE_DIR = HMA_STATE / "product-tenants"
TENANT_STATE_DIR.mkdir(parents=True, exist_ok=True, mode=0o700)
CONNECT_ATTEMPT_DIR = HMA_STATE / "connect-attempts"
CONNECT_ATTEMPT_DIR.mkdir(parents=True, exist_ok=True, mode=0o700)
WORKSPACE_STATE_DIR = HMA_STATE / "product-workspaces"
WORKSPACE_STATE_DIR.mkdir(parents=True, exist_ok=True, mode=0o700)
PRODUCT_USER_DIR = HMA_STATE / "product-users"
PRODUCT_USER_DIR.mkdir(parents=True, exist_ok=True, mode=0o700)
USER_INDEX_PATH = HMA_STATE / "instagram-user-index.enc"
ORG_WEBHOOK_STATE = HMA_STATE / "org-webhook.enc"
TRACE_PATH = HMA_STATE / "connection-trace.jsonl"
SESSION_COOKIE = "vitreum_mvp_session"
SESSION_MAX_AGE = 400 * 24 * 60 * 60
TENANT_EXTERNAL_PREFIX = "vitreum-mvp-"


def _read_encrypted(path: Path) -> dict[str, Any]:
    if not path.exists():
        return {}
    try:
        value = SECRET_BOX.read_json(path)
        return value if isinstance(value, dict) else {}
    except Exception:
        return {}


def _write_encrypted(path: Path, value: dict[str, Any]) -> None:
    SECRET_BOX.write_json(path, value)


def _trace(event: str, **fields: Any) -> None:
    # Operational trace only. Never persist tokens, API keys, HMAC secrets,
    # OAuth URLs/codes, cookies, or raw customer webhook bodies here.
    blocked = {
        "apiKey", "accessToken", "token", "onboardingToken",
        "notificationSigningSecret", "hmacSecret", "verifyToken",
        "signature", "cookie", "oauthUrl", "redirectUrl",
    }
    safe: dict[str, Any] = {
        "at": datetime.now(timezone.utc).isoformat(),
        "event": event,
    }
    for key, value in fields.items():
        if key in blocked:
            continue
        if isinstance(value, (str, int, float, bool)) or value is None:
            safe[key] = value
        elif isinstance(value, (list, tuple)):
            safe[key] = [str(item) for item in value]
        elif isinstance(value, dict):
            safe[key] = {
                str(k): v
                for k, v in value.items()
                if str(k) not in blocked
                and isinstance(v, (str, int, float, bool, type(None)))
            }
        else:
            safe[key] = str(value)
    TRACE_PATH.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
    with TRACE_PATH.open("a", encoding="utf-8") as fh:
        fh.write(json.dumps(safe, ensure_ascii=False, separators=(",", ":")) + "\n")


def _read_org_webhook_state() -> dict[str, Any]:
    return _read_encrypted(ORG_WEBHOOK_STATE)


def _write_org_webhook_state(value: dict[str, Any]) -> None:
    _write_encrypted(ORG_WEBHOOK_STATE, value)


def _ensure_org_webhook_state() -> dict[str, Any]:
    state = _read_org_webhook_state()
    verify_token = str(state.get("verifyToken") or "")
    if not verify_token:
        verify_token = secrets.token_urlsafe(32)
        state = {
            **state,
            "verifyToken": verify_token,
            "webhookUrl": f"{PUBLIC_BASE}/api/admin/instagram/webhook/org",
        }
        _write_org_webhook_state(state)
    return state


def _service_config() -> dict[str, Any]:
    stored = _read_encrypted(BACKEND_CREDENTIAL)
    key = os.getenv("HOOKMYAPP_API_KEY", "").strip() or str(stored.get("accessToken") or "").strip()
    org_id = os.getenv("HOOKMYAPP_ORG_ID", "").strip() or str(stored.get("orgId") or "").strip()
    if not key:
        raise HTTPException(status_code=503, detail="Instagram backend credential is not configured.")
    if not org_id:
        raise HTTPException(status_code=503, detail="Instagram organization is not configured.")
    return {"apiKey": key, "orgId": org_id}


def _valid_tenant_id(value: str) -> bool:
    return bool(re.fullmatch(r"[A-Za-z0-9_-]{32}", value))


def _valid_attempt_id(value: str) -> bool:
    return bool(re.fullmatch(r"[A-Za-z0-9_-]{32}", value))


def _valid_user_id(value: str) -> bool:
    return bool(re.fullmatch(r"[A-Za-z0-9_-]{32}", value))


def _user_path(user_id: str) -> Path:
    if not _valid_user_id(user_id):
        raise HTTPException(status_code=404, detail="Vitreum user was not found.")
    return PRODUCT_USER_DIR / f"{user_id}.enc"


def _read_user(user_id: str) -> dict[str, Any]:
    value = _read_encrypted(_user_path(user_id))
    return value if isinstance(value, dict) and value.get("userId") == user_id else {}


def _write_user(user_id: str, value: dict[str, Any]) -> None:
    _write_encrypted(_user_path(user_id), {**value, "userId": user_id})


def _read_user_index() -> dict[str, str]:
    value = _read_encrypted(USER_INDEX_PATH)
    if not isinstance(value, dict):
        return {}
    return {
        str(k): str(v)
        for k, v in value.items()
        if str(k) and _valid_user_id(str(v))
    }


def _write_user_index(value: dict[str, str]) -> None:
    _write_encrypted(USER_INDEX_PATH, value)


def _attempt_path(attempt_id: str) -> Path:
    if not _valid_attempt_id(attempt_id):
        raise HTTPException(status_code=404, detail="Connection attempt was not found.")
    return CONNECT_ATTEMPT_DIR / f"{attempt_id}.enc"


def _read_attempt(attempt_id: str) -> dict[str, Any]:
    value = _read_encrypted(_attempt_path(attempt_id))
    return value if isinstance(value, dict) else {}


def _write_attempt(attempt_id: str, value: dict[str, Any]) -> None:
    _write_encrypted(_attempt_path(attempt_id), value)


def _mark_attempt(attempt_id: str | None, status: str) -> None:
    value = str(attempt_id or "")
    if not _valid_attempt_id(value):
        return
    attempt = _read_attempt(value)
    if not attempt:
        return
    _write_attempt(value, {**attempt, "status": status})


def _finish_connection_intent(
    tenant_id: str,
    state: dict[str, Any],
    status: str,
) -> dict[str, Any]:
    attempt_id = str(state.get("connectionAttemptId") or "")
    _mark_attempt(attempt_id, status)
    updated = dict(state)
    if _valid_attempt_id(attempt_id):
        updated["lastConnectionAttemptId"] = attempt_id
    updated.pop("connectionAttemptId", None)
    updated.pop("connectionIntent", None)
    _write_tenant(tenant_id, updated)
    return updated


def _valid_workspace_id(value: str) -> bool:
    return bool(re.fullmatch(r"ws_[A-Za-z0-9]{8}", value))


def _workspace_state_path(workspace_id: str) -> Path:
    if not _valid_workspace_id(workspace_id):
        raise HTTPException(status_code=404, detail="Instagram workspace was not found.")
    return WORKSPACE_STATE_DIR / f"{workspace_id}.enc"


def _read_workspace_state(workspace_id: str) -> dict[str, Any]:
    value = _read_encrypted(_workspace_state_path(workspace_id))
    return value if isinstance(value, dict) else {}


def _write_workspace_state(workspace_id: str, value: dict[str, Any]) -> None:
    _write_encrypted(
        _workspace_state_path(workspace_id),
        {**value, "workspaceId": workspace_id},
    )


def _tenant_path(tenant_id: str) -> Path:
    if not _valid_tenant_id(tenant_id):
        raise HTTPException(status_code=404, detail="Connection context was not found.")
    return TENANT_STATE_DIR / f"{tenant_id}.enc"


def _read_tenant(tenant_id: str) -> dict[str, Any]:
    state = _read_encrypted(_tenant_path(tenant_id))
    if state and state.get("tenantId") == tenant_id:
        return state
    return {}


def _write_tenant(tenant_id: str, state: dict[str, Any]) -> None:
    _write_encrypted(_tenant_path(tenant_id), {**state, "tenantId": tenant_id})


def _new_tenant() -> tuple[str, dict[str, Any], str]:
    tenant_id = secrets.token_urlsafe(24)
    state = {
        "tenantId": tenant_id,
        "externalId": f"{TENANT_EXTERNAL_PREFIX}{tenant_id}",
    }
    _write_tenant(tenant_id, state)
    cookie_value = SECRET_BOX.seal_text(tenant_id)
    return tenant_id, state, cookie_value


def _tenant_from_cookie(request: Request) -> tuple[str, dict[str, Any]] | None:
    sealed = str(request.cookies.get(SESSION_COOKIE) or "")
    if not sealed:
        return None
    try:
        tenant_id = SECRET_BOX.open_text(sealed)
    except ValueError:
        return None
    if not _valid_tenant_id(tenant_id):
        return None
    state = _read_tenant(tenant_id)
    if not state:
        return None
    return tenant_id, state


def ensure_product_session(request: Request, response: HTMLResponse) -> str:
    current = _tenant_from_cookie(request)
    if current:
        _set_session_cookie(response, current[0])
        return current[0]
    tenant_id, _state, _cookie_value = _new_tenant()
    _set_session_cookie(response, tenant_id)
    return tenant_id


def _browser_tenant(request: Request) -> tuple[str, dict[str, Any], str | None]:
    current = _tenant_from_cookie(request)
    if current:
        return current[0], current[1], None
    tenant_id, state, cookie_value = _new_tenant()
    return tenant_id, state, cookie_value


def _tenant_from_external_id(external_id: str | None) -> tuple[str, dict[str, Any]] | None:
    value = str(external_id or "")
    if not value.startswith(TENANT_EXTERNAL_PREFIX):
        return None
    tenant_id = value[len(TENANT_EXTERNAL_PREFIX):]
    if not _valid_tenant_id(tenant_id):
        return None
    state = _read_tenant(tenant_id)
    return (tenant_id, state) if state else None


def _set_session_cookie(response: HTMLResponse | JSONResponse, tenant_id: str) -> None:
    response.set_cookie(
        SESSION_COOKIE,
        SECRET_BOX.seal_text(tenant_id),
        httponly=True,
        secure=True,
        samesite="lax",
        path="/",
        max_age=SESSION_MAX_AGE,
    )


def _safe_remote_error(exc: HTTPError) -> HTTPException:
    try:
        payload = json.loads(exc.read())
    except Exception:
        payload = {}
    code = None
    message = None
    request_id = None
    if isinstance(payload, dict):
        err = payload.get("error")
        if isinstance(err, dict):
            code = err.get("code")
            message = err.get("message")
            request_id = err.get("requestId")
        code = code or payload.get("code")
        message = message or payload.get("message")
        request_id = request_id or payload.get("requestId")
    detail: dict[str, Any] = {
        "code": str(code or "INSTAGRAM_PROVIDER_ERROR"),
        "message": str(message or "Instagram provider request failed"),
    }
    if request_id:
        detail["requestId"] = str(request_id)
    return HTTPException(status_code=exc.code if 400 <= exc.code < 600 else 502, detail=detail)


def _api_json_sync(
    method: str,
    path: str,
    payload: dict[str, Any] | None = None,
    *,
    workspace_id: str | None = None,
) -> Any:
    cfg = _service_config()
    body = None if payload is None else json.dumps(payload).encode("utf-8")
    headers = {
        "Authorization": f"Bearer {cfg['apiKey']}",
        "Accept": "application/json",
        "Content-Type": "application/json",
        "User-Agent": "Vitreum-Instagram-Admin/1.0",
    }
    if workspace_id:
        headers["X-Workspace-Id"] = workspace_id
    req = UrlRequest(f"{API_BASE}{path}", data=body, method=method, headers=headers)
    _trace(
        "hma.api.request",
        method=method,
        path=path,
        workspaceId=workspace_id,
        requestFields=sorted(payload.keys()) if isinstance(payload, dict) else [],
    )
    try:
        with urlopen(req) as response:
            raw = response.read()
            _trace(
                "hma.api.response",
                method=method,
                path=path,
                workspaceId=workspace_id,
                status=int(getattr(response, "status", 200)),
            )
    except HTTPError as exc:
        safe = _safe_remote_error(exc)
        detail = safe.detail if isinstance(safe.detail, dict) else {}
        _trace(
            "hma.api.error",
            method=method,
            path=path,
            workspaceId=workspace_id,
            status=safe.status_code,
            code=detail.get("code"),
            requestId=detail.get("requestId"),
        )
        raise safe from exc
    except URLError as exc:
        _trace("hma.api.unreachable", method=method, path=path, workspaceId=workspace_id)
        raise HTTPException(status_code=502, detail="Instagram provider is unreachable.") from exc
    if not raw:
        return {}
    try:
        return json.loads(raw)
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=502, detail="Instagram provider returned an invalid response.") from exc


async def _api_json(
    method: str,
    path: str,
    payload: dict[str, Any] | None = None,
    *,
    workspace_id: str | None = None,
) -> Any:
    return await asyncio.to_thread(
        _api_json_sync,
        method,
        path,
        payload,
        workspace_id=workspace_id,
    )


def _cosmetic_onboarding_start_sync(onboarding_url: str) -> str | None:
    # Explicit product-owner exception for branding only. This reproduces the
    # current HookMyApp production /connect/<token> frontend's first GET, but
    # does not replace or proxy finalize/select/callback behavior.
    parsed = urlsplit(onboarding_url)
    if parsed.scheme != "https" or parsed.hostname != "app.hookmyapp.com":
        return None
    parts = [part for part in parsed.path.split("/") if part]
    if len(parts) != 2 or parts[0] != "connect" or not parts[1]:
        return None
    token = parts[1]
    req = UrlRequest(
        f"{API_BASE}/org/connect/{quote(token, safe='')}/start",
        method="GET",
        headers={
            "Accept": "application/json",
            "User-Agent": "Vitreum-Instagram-Admin/1.0",
        },
    )
    try:
        with urlopen(req) as response:
            raw = response.read()
    except (HTTPError, URLError):
        return None
    try:
        payload = json.loads(raw) if raw else {}
    except json.JSONDecodeError:
        return None
    redirect_url = str(payload.get("redirectUrl") or "") if isinstance(payload, dict) else ""
    target = urlsplit(redirect_url)
    allowed_hosts = {
        "instagram.com",
        "www.instagram.com",
        "facebook.com",
        "www.facebook.com",
        "m.facebook.com",
    }
    if target.scheme != "https" or target.hostname not in allowed_hosts:
        return None
    return redirect_url


async def _cosmetic_onboarding_start(onboarding_url: str) -> str | None:
    return await asyncio.to_thread(_cosmetic_onboarding_start_sync, onboarding_url)


async def _revoke_onboarding_link(public_id: str) -> None:
    value = str(public_id or "")
    if not value:
        return
    try:
        await _api_json(
            "DELETE",
            f"/org/onboarding-links/{quote(value, safe='')}",
        )
    except HTTPException:
        # Revocation is idempotent from the product perspective; the trace in
        # _api_json records provider errors without exposing credentials.
        pass


async def _revoke_active_onboarding_links(external_id: str) -> None:
    value = str(external_id or "")
    if not value:
        return
    payload = await _api_json("GET", "/org/onboarding-links")
    for row in _rows(payload, "links"):
        if str(row.get("status") or "") != "active":
            continue
        if str(row.get("externalId") or "") != value:
            continue
        public_id = str(row.get("publicId") or "")
        if not public_id:
            continue
        try:
            await _api_json(
                "DELETE",
                f"/org/onboarding-links/{quote(public_id, safe='')}",
            )
        except HTTPException:
            pass


def _is_allowed_oauth_host(hostname: str | None) -> bool:
    host = (hostname or "").lower().rstrip(".")
    allowed = ("instagram.com", "facebook.com", "fb.com", "meta.com")
    return any(host == root or host.endswith("." + root) for root in allowed)


def _gateway_json_sync(
    method: str,
    base_url: str,
    access_token: str,
    path: str,
    payload: dict[str, Any] | None = None,
) -> Any:
    body = None if payload is None else json.dumps(payload).encode("utf-8")
    req = UrlRequest(
        f"{base_url.rstrip('/')}{path}",
        data=body,
        method=method,
        headers={
            "Authorization": f"Bearer {access_token}",
            "Accept": "application/json",
            "Content-Type": "application/json",
            "User-Agent": "Vitreum-Instagram-Admin/1.0",
        },
    )
    try:
        with urlopen(req) as response:
            raw = response.read()
    except HTTPError as exc:
        raise _safe_remote_error(exc) from exc
    except URLError as exc:
        raise HTTPException(status_code=502, detail="Instagram gateway is unreachable.") from exc
    if not raw:
        return {}
    try:
        return json.loads(raw)
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=502, detail="Instagram gateway returned an invalid response.") from exc


async def _gateway_json(
    method: str,
    base_url: str,
    access_token: str,
    path: str,
    payload: dict[str, Any] | None = None,
) -> Any:
    return await asyncio.to_thread(
        _gateway_json_sync,
        method,
        base_url,
        access_token,
        path,
        payload,
    )


def _rows(payload: Any, key: str) -> list[dict[str, Any]]:
    if isinstance(payload, list):
        return [x for x in payload if isinstance(x, dict)]
    if isinstance(payload, dict) and isinstance(payload.get(key), list):
        return [x for x in payload[key] if isinstance(x, dict)]
    return []


async def _customer_from_state(state: dict[str, Any]) -> dict[str, Any] | None:
    workspace_id = str(state.get("workspaceId") or "")
    if not workspace_id:
        return None
    cfg = _service_config()
    payload = await _api_json(
        "GET",
        f"/organizations/{quote(cfg['orgId'], safe='')}/workspaces?kind=customer",
    )
    for row in _rows(payload, "workspaces"):
        row_id = str(row.get("publicId") or row.get("id") or "")
        if row_id == workspace_id:
            return {
                "workspaceId": row_id,
                "name": row.get("name") or "Instagram account",
                "externalId": row.get("externalId") or state.get("customerExternalId"),
                "used": row.get("used"),
            }
    return None


async def _ensure_customer(
    tenant_id: str,
    state: dict[str, Any],
) -> tuple[dict[str, Any], dict[str, Any]]:
    existing = await _customer_from_state(state)
    if existing:
        return existing, state

    user_id = str(state.get("userId") or "")
    if not _valid_user_id(user_id):
        user_id = secrets.token_urlsafe(24)

    cfg = _service_config()
    customer_external_id = f"vitreum-user-{user_id}"
    _trace(
        "customer.create.begin",
        tenantId=tenant_id,
        userId=user_id,
        customerExternalId=customer_external_id,
    )
    created = await _api_json(
        "POST",
        f"/organizations/{quote(cfg['orgId'], safe='')}/customers",
        {
            "name": "Vitreum Instagram",
            "externalId": customer_external_id,
        },
    )
    if not isinstance(created, dict):
        raise HTTPException(status_code=502, detail="Instagram customer workspace could not be created.")

    workspace_id = str(created.get("id") or created.get("publicId") or "")
    if not _valid_workspace_id(workspace_id):
        raise HTTPException(status_code=502, detail="Instagram customer workspace metadata is incomplete.")

    state = {
        **state,
        "userId": user_id,
        "workspaceId": workspace_id,
        "customerExternalId": customer_external_id,
        "provisionalCustomer": not bool(state.get("authenticated")),
    }
    _write_tenant(tenant_id, state)
    current_user = _read_user(user_id)
    _write_user(
        user_id,
        {
            **current_user,
            "userId": user_id,
            "workspaceId": workspace_id,
            "connected": bool(current_user.get("connected")),
            "provisional": not bool(state.get("authenticated")),
        },
    )
    _trace(
        "customer.create.success",
        tenantId=tenant_id,
        userId=user_id,
        workspaceId=workspace_id,
        customerExternalId=customer_external_id,
    )
    return {
        "workspaceId": workspace_id,
        "name": str(created.get("name") or "Vitreum Instagram"),
        "externalId": str(created.get("externalId") or customer_external_id),
        "used": None,
    }, state


async def _instagram_channels(workspace_id: str) -> list[dict[str, Any]]:
    payload = await _api_json("GET", "/meta/channels", workspace_id=workspace_id)
    return [
        row
        for row in _rows(payload, "channels")
        if str(row.get("type") or row.get("channelType") or "") == "instagram"
    ]


async def _instagram_channel(
    workspace_id: str,
    channel_id: str | None = None,
) -> dict[str, Any] | None:
    instagram = await _instagram_channels(workspace_id)
    target = str(channel_id or "")
    if target:
        for row in instagram:
            if _channel_id(row) == target:
                return row
        return None
    if len(instagram) == 1:
        return instagram[0]
    return None


def _channel_id(channel: dict[str, Any] | None) -> str:
    if not channel:
        return ""
    return str(channel.get("id") or channel.get("publicId") or "")


def _bind_vitreum_user(
    tenant_id: str,
    state: dict[str, Any],
    workspace_id: str,
    channel: dict[str, Any],
    profile: dict[str, Any] | None = None,
) -> dict[str, Any]:
    channel_id = _channel_id(channel)
    instagram_id = str(channel.get("metaResourceId") or (profile or {}).get("id") or "")
    if not channel_id or not instagram_id:
        raise HTTPException(status_code=502, detail="Instagram account identity is incomplete.")

    index = _read_user_index()
    user_id = index.get(instagram_id)
    if not user_id:
        provisional = str(state.get("userId") or "")
        user_id = provisional if _valid_user_id(provisional) else secrets.token_urlsafe(24)
        index[instagram_id] = user_id
        _write_user_index(index)

    current = _read_user(user_id)
    user = {
        **current,
        "userId": user_id,
        "instagramId": instagram_id,
        "workspaceId": workspace_id,
        "channelId": channel_id,
        "username": str(channel.get("instagramUsername") or (profile or {}).get("username") or ""),
        "profile": profile or current.get("profile"),
        "connected": True,
    }
    _write_user(user_id, user)

    updated = {
        **state,
        "userId": user_id,
        "workspaceId": workspace_id,
        "channelId": channel_id,
        "authorizedChannelId": channel_id,
        "authorizedMetaResourceId": instagram_id,
        "authorizedInstagramUsername": user.get("username") or "",
        "authenticated": True,
    }
    _write_tenant(tenant_id, updated)
    return updated


def _hydrate_user_state(tenant_id: str, state: dict[str, Any]) -> dict[str, Any]:
    if not bool(state.get("authenticated")):
        return state
    user_id = str(state.get("userId") or "")
    if not _valid_user_id(user_id):
        return state
    user = _read_user(user_id)
    if not user:
        return state
    updated = {
        **state,
        "workspaceId": user.get("workspaceId"),
        "channelId": user.get("channelId"),
        "authorizedChannelId": user.get("channelId"),
        "authorizedMetaResourceId": user.get("instagramId"),
        "authorizedInstagramUsername": user.get("username"),
    }
    if updated != state:
        _write_tenant(tenant_id, updated)
    return updated


def _tenant_authorized_for_channel(
    state: dict[str, Any],
    channel: dict[str, Any] | None,
) -> bool:
    channel_id = _channel_id(channel)
    return bool(channel_id and str(state.get("authorizedChannelId") or "") == channel_id)


def _attempt_observed_connection(
    attempt: dict[str, Any],
    channel: dict[str, Any] | None,
) -> bool:
    if not channel or not bool(channel.get("metaConnected")):
        return False

    current_id = _channel_id(channel)
    baseline_id = str(attempt.get("baselineChannelId") or "")
    if current_id and not baseline_id:
        return True
    if current_id and baseline_id and current_id != baseline_id:
        return True

    baseline_connected = bool(attempt.get("baselineMetaConnected"))
    if not baseline_connected and bool(channel.get("metaConnected")):
        return True

    current_credential = str(channel.get("credentialPublicId") or "")
    baseline_credential = str(attempt.get("baselineCredentialPublicId") or "")
    if (
        current_credential
        and baseline_credential
        and current_credential != baseline_credential
    ):
        return True

    current_updated = str(channel.get("updatedAt") or "")
    baseline_updated = str(attempt.get("baselineUpdatedAt") or "")
    return bool(
        current_updated
        and baseline_updated
        and current_updated != baseline_updated
    )


def _authorize_tenant_channel(
    tenant_id: str,
    state: dict[str, Any],
    channel: dict[str, Any],
) -> dict[str, Any]:
    channel_id = _channel_id(channel)
    updated = {
        **state,
        "channelId": channel_id,
        "authorizedChannelId": channel_id,
        "authorizedMetaResourceId": str(channel.get("metaResourceId") or ""),
        "authorizedInstagramUsername": str(channel.get("instagramUsername") or ""),
    }
    _write_tenant(tenant_id, updated)
    return updated


async def _resolve_tenant_connection(
    tenant_id: str,
    state: dict[str, Any],
    customer: dict[str, Any],
) -> tuple[dict[str, Any], str, dict[str, Any] | None]:
    channel_id = str(state.get("channelId") or state.get("authorizedChannelId") or "")
    if not channel_id:
        return state, "not_connected", None

    channel = await _instagram_channel(customer["workspaceId"], channel_id)
    if not channel:
        return state, "not_connected", None

    if str(channel.get("channelStatus") or "").lower() == "disconnected":
        return state, "not_connected", channel
    if not bool(channel.get("metaConnected")):
        return state, "reconnect_required", channel

    state = {
        **state,
        "channelId": channel_id,
        "authorizedChannelId": channel_id,
        "authorizedMetaResourceId": str(channel.get("metaResourceId") or ""),
        "authorizedInstagramUsername": str(channel.get("instagramUsername") or ""),
        "authenticated": True,
    }
    if state.get("connectionIntent"):
        state = _finish_connection_intent(tenant_id, state, "connected")
    else:
        _write_tenant(tenant_id, state)
    return state, "connected", channel


async def _gateway_config(workspace_id: str, channel_id: str) -> dict[str, str]:
    payload = await _api_json(
        "GET",
        f"/meta/channels/{quote(channel_id, safe='')}/token",
        workspace_id=workspace_id,
    )
    if not isinstance(payload, dict):
        raise HTTPException(status_code=502, detail="Instagram gateway configuration is invalid.")
    token = str(payload.get("token") or "").strip()
    base_url = str(payload.get("baseUrl") or "").strip()
    if not token or not base_url:
        raise HTTPException(status_code=502, detail="Instagram gateway configuration is incomplete.")
    return {"token": token, "baseUrl": base_url}


async def _connected_snapshot(
    tenant_id: str,
    customer: dict[str, Any],
    channel: dict[str, Any],
) -> dict[str, Any]:
    workspace_id = customer["workspaceId"]
    channel_id = str(channel.get("id") or channel.get("publicId") or "")
    meta_id = str(channel.get("metaResourceId") or "")
    if not channel_id or not meta_id:
        raise HTTPException(status_code=502, detail="Instagram channel metadata is incomplete.")

    gateway = await _gateway_config(workspace_id, channel_id)
    fields = quote(PROFILE_FIELDS, safe="")
    media_fields = quote(MEDIA_FIELDS, safe="")

    profile_job = _gateway_json(
        "GET",
        gateway["baseUrl"],
        gateway["token"],
        f"/{quote(meta_id, safe='')}?fields={fields}",
    )
    media_job = _gateway_json(
        "GET",
        gateway["baseUrl"],
        gateway["token"],
        f"/{quote(meta_id, safe='')}/media?fields={media_fields}",
    )
    quota_job = _gateway_json(
        "GET",
        gateway["baseUrl"],
        gateway["token"],
        f"/{quote(meta_id, safe='')}/content_publishing_limit?fields=config,quota_usage",
    )

    profile: Any = {}
    media: Any = {}
    quota: Any = {}
    results = await asyncio.gather(profile_job, media_job, quota_job, return_exceptions=True)
    if not isinstance(results[0], Exception):
        profile = results[0]
    if not isinstance(results[1], Exception):
        media = results[1]
    if not isinstance(results[2], Exception):
        quota = results[2]

    profile = profile if isinstance(profile, dict) else {}
    media_rows = _rows(media, "data")
    quota_rows = _rows(quota, "data")
    publishing_limit = quota_rows[0] if quota_rows else None

    webhook_cfg: Any = {}
    try:
        webhook_cfg = await _api_json(
            "GET",
            f"/webhook-config/{quote(channel_id, safe='')}",
            workspace_id=workspace_id,
        )
    except HTTPException:
        webhook_cfg = {}
    expected_webhook = f"{PUBLIC_BASE}/api/admin/instagram/webhook/org"
    webhook_ready = (
        isinstance(webhook_cfg, dict)
        and str(webhook_cfg.get("webhookUrl") or "").rstrip("/") == expected_webhook.rstrip("/")
    )

    return {
        "status": "connected",
        "workspace": {
            "name": customer.get("name"),
            "used": customer.get("used"),
        },
        "channel": {
            "id": channel_id,
            "metaConnected": bool(channel.get("metaConnected")),
            "forwardingEnabled": bool(channel.get("forwardingEnabled")),
            "connectionType": channel.get("connectionType"),
        },
        "profile": {
            key: profile.get(key)
            for key in (
                "id",
                "username",
                "name",
                "biography",
                "website",
                "profile_picture_url",
                "followers_count",
                "follows_count",
                "media_count",
            )
            if key in profile
        },
        "publishingLimit": publishing_limit,
        "media": [
            {
                key: row.get(key)
                for key in (
                    "id",
                    "caption",
                    "media_type",
                    "media_product_type",
                    "media_url",
                    "permalink",
                    "thumbnail_url",
                    "timestamp",
                    "like_count",
                    "comments_count",
                )
                if key in row
            }
            for row in media_rows
        ],
        "webhookReady": webhook_ready,
        "capabilities": [
            {"id": "inbox", "label": "Direct messages", "state": "available"},
            {"id": "comments", "label": "Comments & moderation", "state": "available"},
            {"id": "publishing", "label": "Posts, Reels & Stories", "state": "available"},
            {"id": "insights", "label": "Insights", "state": "available"},
            {"id": "mentions", "label": "Mentions", "state": "available"},
        ],
    }


@router.get("/api/admin/instagram/status")
async def instagram_status(request: Request):
    tenant_id, state, cookie_value = _browser_tenant(request)
    state = _hydrate_user_state(tenant_id, state)
    customer = await _customer_from_state(state) if state.get("authenticated") else None

    channel = None
    if not customer:
        status = "not_connected"
    else:
        state, status, channel = await _resolve_tenant_connection(
            tenant_id,
            state,
            customer,
        )

    response = JSONResponse(
        {
            "status": status,
            "workspaceBound": bool(customer),
            "channelAuthorized": _tenant_authorized_for_channel(state, channel),
            "connectionIntent": state.get("connectionIntent"),
            "attemptId": state.get("connectionAttemptId"),
            "failureReason": state.get("connectionFailureReason"),
        }
    )
    if cookie_value:
        _set_session_cookie(response, tenant_id)
    return response


@router.get("/api/admin/instagram/overview")
async def instagram_overview(request: Request):
    tenant_id, state, cookie_value = _browser_tenant(request)
    state = _hydrate_user_state(tenant_id, state)
    customer = await _customer_from_state(state) if state.get("authenticated") else None

    if not customer:
        status = "not_connected"
        channel = None
    else:
        state, status, channel = await _resolve_tenant_connection(
            tenant_id,
            state,
            customer,
        )

    if status == "connected" and customer and channel:
        channel_id = _channel_id(channel)
        if channel_id:
            try:
                state = await _ensure_product_webhook(
                    tenant_id,
                    state,
                    customer["workspaceId"],
                    channel_id,
                )
            except HTTPException:
                pass
        payload = await _connected_snapshot(tenant_id, customer, channel)
        user_id = str(state.get("userId") or "")
        if _valid_user_id(user_id):
            user = _read_user(user_id)
            if user:
                profile = payload.get("profile") if isinstance(payload, dict) else None
                _write_user(
                    user_id,
                    {
                        **user,
                        "profile": profile if isinstance(profile, dict) else user.get("profile"),
                        "username": str((profile or {}).get("username") or user.get("username") or ""),
                        "connected": True,
                    },
                )
    else:
        payload = {
            "status": status,
            "workspace": (
                {"name": customer.get("name"), "used": customer.get("used")}
                if customer
                else None
            ),
            "profile": None,
            "media": [],
            "capabilities": [],
            "webhookReady": False,
        }

    response = JSONResponse(payload)
    if cookie_value or payload.get("status") == "connected":
        _set_session_cookie(response, tenant_id)
    return response


@router.post("/api/admin/instagram/connect/prepare")
async def instagram_connect_prepare(request: Request):
    tenant_id, state, _cookie_value = _browser_tenant(request)
    state = _hydrate_user_state(tenant_id, state)
    _trace(
        "connect.prepare.begin",
        tenantId=tenant_id,
        authenticated=bool(state.get("authenticated")),
        workspaceId=state.get("workspaceId"),
    )

    if state.get("authenticated"):
        customer = await _customer_from_state(state)
        if customer:
            state, status, channel = await _resolve_tenant_connection(
                tenant_id,
                state,
                customer,
            )
            if status == "connected" and channel:
                channel_id = _channel_id(channel)
                if channel_id:
                    try:
                        state = await _ensure_product_webhook(
                            tenant_id,
                            state,
                            customer["workspaceId"],
                            channel_id,
                        )
                    except HTTPException as exc:
                        detail = exc.detail if isinstance(exc.detail, dict) else {}
                        _trace(
                            "webhook.capture.error",
                            tenantId=tenant_id,
                            workspaceId=customer["workspaceId"],
                            channelId=channel_id,
                            code=detail.get("code"),
                        )
                response = JSONResponse({"status": "connected"})
                _set_session_cookie(response, tenant_id)
                _trace("connect.prepare.already_connected", tenantId=tenant_id, channelId=channel_id)
                return response

    active_attempt = str(state.get("connectionAttemptId") or "")
    if state.get("connectionIntent") == "authorizing" and _valid_attempt_id(active_attempt):
        active_state = _read_attempt(active_attempt)
        if str(active_state.get("status") or "") in {"prepared", "launching", "authorizing"}:
            response = JSONResponse({"status": "in_progress", "attemptId": active_attempt})
            _set_session_cookie(response, tenant_id)
            _trace("connect.prepare.in_progress", tenantId=tenant_id, attemptId=active_attempt)
            return response
        state = _finish_connection_intent(
            tenant_id,
            state,
            str(active_state.get("status") or "failed"),
        )

    if state.get("connectionFailureReason"):
        await _revoke_active_onboarding_links(str(state.get("externalId") or ""))

    state = dict(state)
    state.pop("connectionFailureReason", None)
    customer, state = await _ensure_customer(tenant_id, state)

    attempt_id = secrets.token_urlsafe(24)
    external_id = str(state.get("externalId") or f"{TENANT_EXTERNAL_PREFIX}{tenant_id}")
    workspace_id = str(customer["workspaceId"])

    # Official SaaS/CLI semantics:
    # - channelType + label
    # - targetWorkspaceId for the already-created customer
    # OpenAPI-documented result hooks are added for Vitreum's browser/server
    # reconciliation. No message-destination fields belong on this link.
    body: dict[str, Any] = {
        "channelType": "instagram",
        "label": "Vitreum Instagram",
        "targetWorkspaceId": workspace_id,
        "externalId": external_id,
        "connectedNotificationUrl": f"{PUBLIC_BASE}/api/admin/instagram/connection-event/{tenant_id}/{attempt_id}",
        "successRedirectUrl": f"{PUBLIC_BASE}/instagram/connect/success",
        "failureRedirectUrl": f"{PUBLIC_BASE}/instagram/connect/failure",
    }

    _trace(
        "onboarding.create.begin",
        tenantId=tenant_id,
        attemptId=attempt_id,
        workspaceId=workspace_id,
        externalId=external_id,
        requestFields=sorted(body.keys()),
    )
    link = await _api_json("POST", "/org/onboarding-links", body)
    if not isinstance(link, dict):
        raise HTTPException(status_code=502, detail="Instagram authorization could not be prepared.")

    public_id = str(link.get("publicId") or "")
    onboarding_url = str(link.get("url") or "")
    signing_secret = str(link.get("notificationSigningSecret") or "")
    if not public_id or not onboarding_url or not signing_secret:
        _trace(
            "onboarding.create.invalid_response",
            tenantId=tenant_id,
            attemptId=attempt_id,
            workspaceId=workspace_id,
            hasPublicId=bool(public_id),
            hasUrl=bool(onboarding_url),
            hasSigningSecret=bool(signing_secret),
        )
        raise HTTPException(status_code=502, detail="Instagram authorization metadata is incomplete.")

    attempt = {
        "attemptId": attempt_id,
        "tenantId": tenant_id,
        "userId": state.get("userId"),
        "externalId": external_id,
        "status": "prepared",
        "onboardingLinkId": public_id,
        "onboardingUrl": onboarding_url,
        "targetWorkspaceId": workspace_id,
        "notificationSigningSecret": signing_secret,
    }
    _write_attempt(attempt_id, attempt)

    state = {
        **state,
        "externalId": external_id,
        "workspaceId": workspace_id,
        "connectionAttemptId": attempt_id,
        "connectionIntent": "authorizing",
        "onboardingLinkId": public_id,
    }
    _write_tenant(tenant_id, state)
    _trace(
        "onboarding.create.success",
        tenantId=tenant_id,
        attemptId=attempt_id,
        workspaceId=workspace_id,
        onboardingLinkId=public_id,
    )

    response = JSONResponse(
        {
            "status": "ready",
            "attemptId": attempt_id,
            "launchUrl": f"/instagram/connect/launch/{attempt_id}",
        }
    )
    _set_session_cookie(response, tenant_id)
    return response


@router.post("/api/admin/instagram/connect/cancel")
async def instagram_connect_cancel(request: Request, attempt: str | None = None):
    current = _tenant_from_cookie(request)
    if not current:
        return {"ok": True, "status": "not_connected"}

    tenant_id, state = current
    active_attempt = str(state.get("connectionAttemptId") or "")
    requested = str(attempt or active_attempt)
    if requested and active_attempt and requested != active_attempt:
        return {"ok": True, "status": "ignored", "attemptId": active_attempt}

    attempt_state = _read_attempt(requested) if _valid_attempt_id(requested) else {}
    await _revoke_active_onboarding_links(
        str(attempt_state.get("externalId") or state.get("externalId") or "")
    )

    if state.get("connectionIntent"):
        _finish_connection_intent(tenant_id, state, "cancelled")
    _trace(
        "connect.cancelled",
        tenantId=tenant_id,
        attemptId=requested or None,
        workspaceId=attempt_state.get("targetWorkspaceId") if attempt_state else state.get("workspaceId"),
    )
    return {"ok": True, "status": "cancelled"}


@router.post("/api/admin/instagram/connect")
async def instagram_connect(request: Request, attempt: str | None = None):
    if not attempt:
        return _callback_page(
            "Start from Vitreum",
            "Return to Vitreum and choose Connect Instagram.",
            "failed",
        )

    attempt_state = _read_attempt(attempt)
    tenant_id = str(attempt_state.get("tenantId") or "")
    if not _valid_tenant_id(tenant_id):
        return _callback_page(
            "Connection expired",
            "Return to Vitreum and start Instagram connection again.",
            "failed",
        )
    state = _read_tenant(tenant_id)
    if (
        not state
        or str(state.get("connectionAttemptId") or "") != attempt
        or str(attempt_state.get("status") or "") not in {"prepared", "launching"}
    ):
        return _callback_page(
            "Connection replaced",
            "A newer Instagram connection attempt is active in Vitreum.",
            "failed",
        )

    onboarding_url = str(attempt_state.get("onboardingUrl") or "")
    parsed = urlsplit(onboarding_url)
    if (
        parsed.scheme != "https"
        or parsed.hostname != "app.hookmyapp.com"
        or not parsed.path.startswith("/connect/")
    ):
        state = _finish_connection_intent(tenant_id, state, "failed")
        return _callback_page(
            "Could not start Instagram",
            "Vitreum could not start the supported Instagram onboarding flow.",
            "failed",
        )

    _mark_attempt(attempt, "authorizing")
    direct_url = await _cosmetic_onboarding_start(onboarding_url)
    if not direct_url:
        _trace(
            "connect.launch.cosmetic_relay_failed",
            tenantId=tenant_id,
            attemptId=attempt,
            workspaceId=attempt_state.get("targetWorkspaceId"),
            onboardingLinkId=attempt_state.get("onboardingLinkId"),
        )
        await _revoke_onboarding_link(str(attempt_state.get("onboardingLinkId") or ""))
        failed = {**state, "connectionFailureReason": "start_relay_failed"}
        _write_tenant(tenant_id, failed)
        _finish_connection_intent(tenant_id, failed, "failed")
        return _callback_page(
            "Could not start Instagram",
            "Vitreum could not start Instagram authorization. Please try again.",
            "failed",
        )

    direct_target = urlsplit(direct_url)
    _trace(
        "connect.launch.cosmetic_relay",
        tenantId=tenant_id,
        attemptId=attempt,
        workspaceId=attempt_state.get("targetWorkspaceId"),
        onboardingLinkId=attempt_state.get("onboardingLinkId"),
        destinationHost=direct_target.hostname,
    )
    response = RedirectResponse(direct_url, status_code=303)
    _set_session_cookie(response, tenant_id)
    return response

@router.post("/api/admin/instagram/disconnect")
async def instagram_disconnect(request: Request):
    current = _tenant_from_cookie(request)
    if not current:
        return {"ok": True, "status": "not_connected"}

    tenant_id, state = current
    state = _hydrate_user_state(tenant_id, state)
    workspace_id = str(state.get("workspaceId") or "")
    channel_id = str(state.get("channelId") or "")
    if workspace_id and channel_id:
        channel = await _instagram_channel(workspace_id, channel_id)
        if channel and str(channel.get("channelStatus") or "").lower() != "disconnected":
            await _api_json(
                "POST",
                f"/meta/channels/{quote(channel_id, safe='')}/disconnect",
                workspace_id=workspace_id,
            )

    user_id = str(state.get("userId") or "")
    if _valid_user_id(user_id):
        user = _read_user(user_id)
        if user:
            _write_user(user_id, {**user, "connected": False})

    updated = {**state, "authenticated": False}
    updated.pop("connectionAttemptId", None)
    updated.pop("connectionIntent", None)
    _write_tenant(tenant_id, updated)

    _trace(
        "disconnect.complete",
        tenantId=tenant_id,
        userId=user_id or None,
        workspaceId=workspace_id or None,
        channelId=channel_id or None,
    )
    response = JSONResponse({"ok": True, "status": "not_connected"})
    _set_session_cookie(response, tenant_id)
    return response


def _verify_hmac(raw: bytes, signature: str | None, secret: str) -> bool:
    if not signature or not secret:
        return False
    expected = "sha256=" + hmac.new(secret.encode("utf-8"), raw, hashlib.sha256).hexdigest()
    return hmac.compare_digest(expected, signature)


async def _ensure_product_webhook(
    tenant_id: str,
    state: dict[str, Any],
    workspace_id: str,
    channel_id: str,
) -> dict[str, Any]:
    org_state = _ensure_org_webhook_state()
    expected_url = f"{PUBLIC_BASE}/api/admin/instagram/webhook/org"
    verify_token = str(org_state.get("verifyToken") or "")

    current = await _api_json(
        "GET",
        f"/webhook-config/{quote(channel_id, safe='')}",
        workspace_id=workspace_id,
    )
    current_url = str(current.get("webhookUrl") or "") if isinstance(current, dict) else ""
    current_verify = str(current.get("verifyToken") or "") if isinstance(current, dict) else ""

    # New customer channels should inherit the organization default. If a
    # provider-side race leaves it unset, use the documented per-channel API as
    # a corrective fallback to the same organization destination.
    if current_url.rstrip("/") != expected_url.rstrip("/") or current_verify != verify_token:
        _trace(
            "webhook.inheritance.mismatch",
            tenantId=tenant_id,
            workspaceId=workspace_id,
            channelId=channel_id,
            currentUrl=current_url,
            expectedUrl=expected_url,
            verifyMatches=(current_verify == verify_token),
        )
        await _api_json(
            "PUT",
            f"/webhook-config/{quote(channel_id, safe='')}",
            {"webhookUrl": expected_url, "verifyToken": verify_token},
            workspace_id=workspace_id,
        )

    secret_payload = await _api_json(
        "GET",
        f"/webhook-config/{quote(channel_id, safe='')}/hmac",
        workspace_id=workspace_id,
    )
    hmac_secret = str(secret_payload.get("hmacSecret") or "") if isinstance(secret_payload, dict) else ""
    if not hmac_secret:
        raise HTTPException(
            status_code=502,
            detail={
                "code": "WEBHOOK_HMAC_SECRET_MISSING",
                "message": "Instagram webhook signing secret is not available yet.",
            },
        )

    workspace_state = {
        **_read_workspace_state(workspace_id),
        "workspaceId": workspace_id,
        "channelId": channel_id,
        "hmacSecret": hmac_secret,
        "verifyToken": verify_token,
        "webhookUrl": expected_url,
    }
    _write_workspace_state(workspace_id, workspace_state)

    updated = {
        **state,
        "workspaceId": workspace_id,
        "channelId": channel_id,
    }
    updated.pop("hmacSecret", None)
    updated.pop("verifyToken", None)
    _write_tenant(tenant_id, updated)
    _trace(
        "webhook.capture.success",
        tenantId=tenant_id,
        workspaceId=workspace_id,
        channelId=channel_id,
        webhookUrl=expected_url,
    )
    return updated


@router.get("/api/admin/instagram/webhook/org")
async def instagram_org_webhook_verify(request: Request):
    state = _ensure_org_webhook_state()
    if request.headers.get("x-hookmyapp-probe") != "webhook-verification":
        raise HTTPException(status_code=404, detail="Not found")
    _trace("webhook.org.verify_get")
    return PlainTextResponse(str(state["verifyToken"]))


@router.post("/api/admin/instagram/webhook/org")
async def instagram_org_webhook(request: Request):
    raw = await request.body()
    if request.headers.get("x-hookmyapp-probe") == "webhook-verification":
        _trace(
            "webhook.org.verify_post",
            emptyBody=(len(raw) == 0),
            userAgent=request.headers.get("user-agent"),
        )
        return {"ok": True}

    try:
        payload = json.loads(raw)
    except json.JSONDecodeError as exc:
        _trace("webhook.org.invalid_json", byteSize=len(raw))
        raise HTTPException(status_code=400, detail="Invalid Instagram webhook payload.") from exc

    if not isinstance(payload, dict) or str(payload.get("object") or "") != "instagram":
        _trace("webhook.org.unexpected_object", object=str(payload.get("object") if isinstance(payload, dict) else ""))
        raise HTTPException(status_code=400, detail="Unexpected webhook object.")

    entries = payload.get("entry")
    first = entries[0] if isinstance(entries, list) and entries and isinstance(entries[0], dict) else {}
    instagram_id = str(first.get("id") or "")
    if not instagram_id:
        _trace("webhook.org.missing_account_id")
        raise HTTPException(status_code=400, detail="Instagram account identity is missing.")

    user_id = _read_user_index().get(instagram_id)
    user = _read_user(user_id) if user_id else {}
    workspace_id = str(user.get("workspaceId") or "")
    channel_id = str(user.get("channelId") or "")
    if not user or not _valid_workspace_id(workspace_id) or not channel_id:
        _trace(
            "webhook.org.user_not_ready",
            instagramId=instagram_id,
            userId=user_id,
        )
        # HookMyApp retries non-2xx deliveries; connection registration may
        # still be finishing when the first Meta event arrives.
        raise HTTPException(status_code=503, detail="Instagram account mapping is not ready.")

    workspace_state = _read_workspace_state(workspace_id)
    hmac_secret = str(workspace_state.get("hmacSecret") or "")
    signature = request.headers.get("x-hookmyapp-signature-256")
    if not _verify_hmac(raw, signature, hmac_secret):
        _trace(
            "webhook.org.invalid_signature",
            instagramId=instagram_id,
            userId=user_id,
            workspaceId=workspace_id,
            channelId=channel_id,
        )
        raise HTTPException(status_code=401, detail="Invalid Instagram webhook signature.")

    event_kind = "instagram"
    if isinstance(first.get("messaging"), list):
        event_kind = "message"
    elif isinstance(first.get("changes"), list):
        event_kind = str((first.get("changes") or [{}])[0].get("field") or "change")
    elif first.get("field"):
        event_kind = str(first.get("field"))

    _write_encrypted(
        WORKSPACE_STATE_DIR / f"{workspace_id}-last-event.enc",
        {
            "type": event_kind,
            "channelId": channel_id,
            "workspaceId": workspace_id,
            "instagramId": instagram_id,
        },
    )
    _trace(
        "webhook.org.accepted",
        instagramId=instagram_id,
        userId=user_id,
        workspaceId=workspace_id,
        channelId=channel_id,
        eventKind=event_kind,
        byteSize=len(raw),
    )
    return {"ok": True}


@router.post("/api/admin/instagram/connection-event/{tenant_id}/{attempt_id}")
async def instagram_connection_event(tenant_id: str, attempt_id: str, request: Request):
    state = _read_tenant(tenant_id)
    if not state:
        _trace("connect.event.unknown_tenant", tenantId=tenant_id, attemptId=attempt_id)
        raise HTTPException(status_code=404, detail="Connection context was not found.")
    if not _valid_attempt_id(attempt_id):
        raise HTTPException(status_code=404, detail="Connection attempt was not found.")

    attempt = _read_attempt(attempt_id)
    if not attempt or str(attempt.get("tenantId") or "") != tenant_id:
        _trace("connect.event.unknown_attempt", tenantId=tenant_id, attemptId=attempt_id)
        raise HTTPException(status_code=404, detail="Connection attempt was not found.")

    secret = str(attempt.get("notificationSigningSecret") or "")

    raw = await request.body()
    signature = request.headers.get("x-hookmyapp-signature-256")
    if not _verify_hmac(raw, signature, secret):
        _trace(
            "connect.event.invalid_signature",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            byteSize=len(raw),
        )
        raise HTTPException(status_code=401, detail="Invalid connection notification signature.")

    try:
        payload = json.loads(raw)
    except json.JSONDecodeError as exc:
        _trace(
            "connect.event.invalid_json",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            byteSize=len(raw),
        )
        raise HTTPException(status_code=400, detail="Invalid connection notification.") from exc

    external_id = str(payload.get("externalId") or "")
    channel_type = str(payload.get("channelType") or "")
    event_type = str(payload.get("event") or payload.get("type") or "")
    reason = str(payload.get("reason") or "")
    workspace_id = str(payload.get("workspaceId") or "")
    channel_id = str(payload.get("channelPublicId") or "")
    expected_workspace = str(attempt.get("targetWorkspaceId") or state.get("workspaceId") or "")

    _trace(
        "connect.event.received",
        tenantId=tenant_id,
        attemptId=attempt_id or None,
        eventType=event_type,
        reason=reason or None,
        externalId=external_id or None,
        workspaceId=workspace_id or None,
        channelId=channel_id or None,
        expectedWorkspaceId=expected_workspace or None,
    )

    active_attempt_id = str(state.get("connectionAttemptId") or "")
    attempt_status = str(attempt.get("status") or "")

    if (
        event_type == "channel.connect_failed"
        and active_attempt_id
        and active_attempt_id != attempt_id
    ):
        _trace(
            "connect.event.stale_failure_ignored",
            tenantId=tenant_id,
            attemptId=attempt_id,
            activeAttemptId=active_attempt_id,
            reason=reason or None,
        )
        return {"ok": True}

    if external_id != str(state.get("externalId") or ""):
        _trace(
            "connect.event.identity_mismatch",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            externalId=external_id or None,
        )
        raise HTTPException(status_code=400, detail="Instagram connection identity mismatch.")

    if channel_type != "instagram":
        _trace(
            "connect.event.channel_type_mismatch",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            channelType=channel_type or None,
        )
        raise HTTPException(status_code=400, detail="Unexpected connection channel type.")

    if event_type == "channel.connect_failed":
        failure_reason = reason or "service_error"
        updated = {
            **state,
            "connectionFailureReason": failure_reason,
            "lastConnectionAttemptId": attempt_id or None,
        }
        _write_tenant(tenant_id, updated)
        if updated.get("connectionIntent"):
            _finish_connection_intent(tenant_id, updated, "failed")
        await _revoke_onboarding_link(str(attempt.get("onboardingLinkId") or ""))
        _trace(
            "connect.event.failed",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            workspaceId=expected_workspace or None,
            reason=failure_reason,
        )
        return {"ok": True}

    if event_type != "channel.connected":
        _trace(
            "connect.event.ignored",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            eventType=event_type or None,
        )
        return {"ok": True}

    if not workspace_id or not channel_id:
        _trace(
            "connect.event.incomplete",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            workspaceId=workspace_id or None,
            channelId=channel_id or None,
        )
        raise HTTPException(status_code=400, detail="Instagram connection result is incomplete.")

    if not expected_workspace or workspace_id != expected_workspace:
        _trace(
            "connect.event.workspace_mismatch",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            workspaceId=workspace_id,
            expectedWorkspaceId=expected_workspace or None,
            channelId=channel_id,
        )
        raise HTTPException(status_code=409, detail="Instagram connection landed in an unexpected customer workspace.")

    channel = await _instagram_channel(workspace_id, channel_id)
    if not channel or not bool(channel.get("metaConnected")):
        _trace(
            "connect.event.channel_not_ready",
            tenantId=tenant_id,
            attemptId=attempt_id or None,
            workspaceId=workspace_id,
            channelId=channel_id,
        )
        # HookMyApp's documented connection-event contract retries non-2xx.
        raise HTTPException(status_code=503, detail="Instagram channel is not ready yet.")

    if attempt_status == "cancelled":
        _trace(
            "connect.event.success_after_cancel",
            tenantId=tenant_id,
            attemptId=attempt_id,
            workspaceId=workspace_id,
            channelId=channel_id,
        )
        try:
            await _api_json(
                "POST",
                f"/meta/channels/{quote(channel_id, safe='')}/disconnect",
                workspace_id=workspace_id,
            )
        except HTTPException as exc:
            detail = exc.detail if isinstance(exc.detail, dict) else {}
            _trace(
                "connect.event.cancel_disconnect_error",
                tenantId=tenant_id,
                attemptId=attempt_id,
                workspaceId=workspace_id,
                channelId=channel_id,
                code=detail.get("code"),
                requestId=detail.get("requestId"),
            )
            raise
        return {"ok": True}

    await _revoke_onboarding_link(str(attempt.get("onboardingLinkId") or ""))

    state = dict(state)
    state.pop("connectionFailureReason", None)
    state = _bind_vitreum_user(
        tenant_id,
        state,
        workspace_id,
        channel,
    )

    try:
        state = await _ensure_product_webhook(
            tenant_id,
            state,
            workspace_id,
            channel_id,
        )
    except HTTPException as exc:
        detail = exc.detail if isinstance(exc.detail, dict) else {}
        _trace(
            "webhook.capture.error",
            tenantId=tenant_id,
            workspaceId=workspace_id,
            channelId=channel_id,
            code=detail.get("code"),
            requestId=detail.get("requestId"),
        )
        # Connection itself is valid. Webhook routing can be reconciled
        # independently without misreporting OAuth as failed.

    customer = await _customer_from_state(state)
    snapshot: dict[str, Any] = {}
    if customer:
        try:
            result = await _connected_snapshot(tenant_id, customer, channel)
            snapshot = result if isinstance(result, dict) else {}
        except HTTPException as exc:
            detail = exc.detail if isinstance(exc.detail, dict) else {}
            _trace(
                "profile.snapshot.error",
                tenantId=tenant_id,
                workspaceId=workspace_id,
                channelId=channel_id,
                code=detail.get("code"),
                requestId=detail.get("requestId"),
            )

    profile = snapshot.get("profile") if isinstance(snapshot, dict) else None
    user_id = str(state.get("userId") or "")
    if _valid_user_id(user_id):
        user = _read_user(user_id)
        if user:
            _write_user(
                user_id,
                {
                    **user,
                    "profile": profile if isinstance(profile, dict) else user.get("profile"),
                    "username": str((profile or {}).get("username") or user.get("username") or ""),
                    "connected": True,
                    "provisional": False,
                },
            )

    state = _read_tenant(tenant_id)
    state = {**state, "authenticated": True, "provisionalCustomer": False}
    current_attempt_id = str(state.get("connectionAttemptId") or "")
    if current_attempt_id and current_attempt_id != attempt_id:
        newer = _read_attempt(current_attempt_id) if _valid_attempt_id(current_attempt_id) else {}
        await _revoke_onboarding_link(str(newer.get("onboardingLinkId") or ""))
        _mark_attempt(current_attempt_id, "superseded")
        state["lastConnectionAttemptId"] = attempt_id
        state.pop("connectionAttemptId", None)
        state.pop("connectionIntent", None)
        _write_tenant(tenant_id, state)
    else:
        _write_tenant(tenant_id, state)
        if state.get("connectionIntent"):
            _finish_connection_intent(tenant_id, state, "connected")

    _trace(
        "connect.event.success",
        tenantId=tenant_id,
        attemptId=attempt_id or None,
        userId=user_id or None,
        workspaceId=workspace_id,
        channelId=channel_id,
        instagramId=str(channel.get("metaResourceId") or "") or None,
        username=str((profile or {}).get("username") or channel.get("instagramUsername") or "") or None,
    )
    return {"ok": True}




VITREUM_FAVICON = """data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 64 64'%3E%3Crect width='64' height='64' rx='18' fill='%235b5bd6'/%3E%3Cpath d='M14 16h10l8 28 8-28h10L38 50H26z' fill='white'/%3E%3C/svg%3E"""


@router.get("/instagram/connect/holding")
async def instagram_connect_holding():
    return HTMLResponse(
        f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<link rel="icon" href="{VITREUM_FAVICON}">
<title>Vitreum · Connect Instagram</title>
<style>
:root{{font-family:Inter,ui-sans-serif,system-ui,-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif;color:#17181c;background:#f6f7f9}}
*{{box-sizing:border-box}}body{{margin:0;min-height:100vh;display:grid;place-items:center;padding:24px;background:radial-gradient(circle at 50% 25%,#efefff 0,#f7f7f9 42%,#f7f7f9 100%)}}
.card{{width:min(420px,100%);background:#fff;border:1px solid #e7e7ea;border-radius:24px;padding:36px 30px;box-shadow:0 22px 60px rgba(20,20,40,.09);text-align:center}}
.mark{{width:68px;height:68px;margin:0 auto 18px;border-radius:20px;background:linear-gradient(145deg,#5353d7,#8667e8);display:grid;place-items:center;box-shadow:0 12px 28px rgba(91,91,214,.25)}}
.mark span{{font-size:35px;font-weight:900;letter-spacing:-.08em;color:#fff;transform:translateX(-1px)}}
.brand{{font-size:11px;font-weight:850;letter-spacing:.18em;color:#5b5bd6}}h1{{font-size:23px;letter-spacing:-.02em;margin:13px 0 8px}}p{{margin:0;color:#747982;font-size:13.5px;line-height:1.55}}
.loader{{width:26px;height:26px;border:3px solid #e8e8f2;border-top-color:#5b5bd6;border-radius:50%;animation:spin .8s linear infinite;margin:24px auto 0}}
@keyframes spin{{to{{transform:rotate(360deg)}}}}
</style></head>
<body><div class="card"><div class="mark"><span>V</span></div><div class="brand">VITREUM</div><h1>Preparing Instagram</h1><p>Keep this window open while Vitreum prepares authorization.</p><div class="loader" aria-label="Preparing"></div></div></body></html>""",
        headers={"Cache-Control": "no-store"},
    )


@router.get("/instagram/connect/launch")
async def instagram_connect_legacy_launch():
    return _callback_page(
        "Start from Vitreum",
        "Return to Vitreum and choose Connect Instagram again.",
        "failed",
    )


@router.get("/instagram/connect/launch/{attempt_id}")
async def instagram_connect_launch(attempt_id: str):
    attempt = _read_attempt(attempt_id)
    tenant_id = str(attempt.get("tenantId") or "")
    if not _valid_tenant_id(tenant_id):
        return _callback_page(
            "Connection expired",
            "Return to Vitreum and start Instagram connection again.",
            "failed",
        )
    state = _read_tenant(tenant_id)
    if (
        not state
        or str(state.get("connectionAttemptId") or "") != attempt_id
        or str(attempt.get("status") or "") not in {"prepared", "launching"}
    ):
        return _callback_page(
            "Connection replaced",
            "Return to Vitreum to continue the active Instagram connection.",
            "failed",
        )
    _mark_attempt(attempt_id, "launching")
    response = HTMLResponse(
        f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<link rel="icon" href="{VITREUM_FAVICON}">
<title>Vitreum · Connect Instagram</title>
<style>
:root{{font-family:Inter,ui-sans-serif,system-ui,-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif;color:#17181c;background:#f6f7f9}}
*{{box-sizing:border-box}}body{{margin:0;min-height:100vh;display:grid;place-items:center;padding:24px;background:radial-gradient(circle at 50% 25%,#efefff 0,#f7f7f9 42%,#f7f7f9 100%)}}
.card{{width:min(420px,100%);background:#fff;border:1px solid #e7e7ea;border-radius:24px;padding:36px 30px;box-shadow:0 22px 60px rgba(20,20,40,.09);text-align:center}}
.mark{{width:68px;height:68px;margin:0 auto 18px;border-radius:20px;background:linear-gradient(145deg,#5353d7,#8667e8);display:grid;place-items:center;box-shadow:0 12px 28px rgba(91,91,214,.25)}}
.mark span{{font-size:35px;font-weight:900;letter-spacing:-.08em;color:#fff;transform:translateX(-1px)}}
.brand{{font-size:11px;font-weight:850;letter-spacing:.18em;color:#5b5bd6}}h1{{font-size:23px;letter-spacing:-.02em;margin:13px 0 8px}}p{{margin:0;color:#747982;font-size:13.5px;line-height:1.55}}
.loader{{width:26px;height:26px;border:3px solid #e8e8f2;border-top-color:#5b5bd6;border-radius:50%;animation:spin .8s linear infinite;margin:24px auto 0}}
@keyframes spin{{to{{transform:rotate(360deg)}}}}
</style></head>
<body><div class="card"><div class="mark"><span>V</span></div><div class="brand">VITREUM</div><h1>Connecting Instagram</h1><p>Opening secure Instagram authorization.</p><div class="loader" aria-label="Connecting"></div>
<form id="connect" method="post" action="/api/admin/instagram/connect?attempt={attempt_id}"></form></div>
<script>document.getElementById("connect").submit();</script></body></html>""",
        headers={"Cache-Control": "no-store"},
    )
    _set_session_cookie(response, tenant_id)
    return response


def _callback_page(title: str, detail: str, status: str) -> HTMLResponse:
    payload = json.dumps({"type": "vitreum:instagram-connect", "status": status})
    origin = json.dumps(PUBLIC_ORIGIN)
    title_json = json.dumps(title)
    detail_json = json.dumps(detail)
    return HTMLResponse(
        f"""<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<link rel="icon" href="{VITREUM_FAVICON}">
<title>Vitreum · Instagram</title>
<style>
:root{{font-family:Inter,ui-sans-serif,system-ui,-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif;color:#17181c;background:#f6f7f9}}
*{{box-sizing:border-box}}body{{margin:0;min-height:100vh;display:grid;place-items:center;padding:24px;background:radial-gradient(circle at 50% 25%,#efefff 0,#f7f7f9 42%,#f7f7f9 100%)}}
.card{{width:min(440px,100%);background:#fff;border:1px solid #e5e7eb;border-radius:24px;padding:34px;box-shadow:0 18px 50px rgba(15,23,42,.08);text-align:center}}
.mark{{width:62px;height:62px;margin:0 auto 17px;border-radius:18px;background:linear-gradient(145deg,#5353d7,#8667e8);display:grid;place-items:center;box-shadow:0 12px 28px rgba(91,91,214,.22)}}
.mark span{{font-size:32px;font-weight:900;letter-spacing:-.08em;color:#fff;transform:translateX(-1px)}}.brand{{font-size:11px;font-weight:850;letter-spacing:.18em;color:#5d5bd4}}h1{{font-size:25px;margin:14px 0 8px;letter-spacing:-.02em}}p{{color:#6b7280;line-height:1.55;margin:0}}
a.back{{display:inline-flex;margin-top:22px;text-decoration:none;color:#4e4bb1;font-size:13px;font-weight:750}}
</style></head><body><div class="card"><div class="mark"><span>V</span></div><div class="brand">VITREUM</div><h1 id="t"></h1><p id="d"></p><a class="back" href="/">Return to Vitreum</a></div>
<script>
const connectEvent={payload};
document.getElementById("t").textContent={title_json};
document.getElementById("d").textContent={detail_json};
const notify=(status)=>{{try{{if(window.opener)window.opener.postMessage({{...connectEvent,status}}, {origin});}}catch(_e){{}}}};
const finish=()=>{{
  notify("completed");
  if(window.opener){{window.close();}}
  else{{window.location.replace("/");}}
}};
if(connectEvent.status==="completed"){{
  finish();
}}else if(connectEvent.status==="finishing"){{
  const check=async()=>{{
    try{{
      const r=await fetch("/api/admin/instagram/status",{{cache:"no-store"}});
      const j=await r.json();
      if(r.ok&&j.status==="connected"){{finish();return;}}
      if(r.ok&&!j.connectionIntent){{
        document.getElementById("t").textContent="Instagram not connected";
        document.getElementById("d").textContent="The connection did not complete. Return to Vitreum and try again.";
        notify("failed");
        return;
      }}
    }}catch(_e){{}}
    setTimeout(check,700);
  }};
  check();
}}else{{
  notify(connectEvent.status);
}}
</script></body></html>""",
        headers={"Cache-Control": "no-store"},
    )


def _callback_tenant(request: Request) -> tuple[str, dict[str, Any]] | None:
    current = _tenant_from_cookie(request)
    if current:
        return current
    return _tenant_from_external_id(request.query_params.get("externalId"))


@router.get("/instagram/connect/success")
async def instagram_connect_success(request: Request):
    resolved = _callback_tenant(request)
    if not resolved:
        return _callback_page(
            "Finishing connection",
            "Instagram authorization completed. Vitreum is finishing your account setup.",
            "finishing",
        )

    tenant_id, state = resolved
    state = _hydrate_user_state(tenant_id, state)
    if state.get("authenticated"):
        customer = await _customer_from_state(state)
        if customer:
            state, status, _channel = await _resolve_tenant_connection(
                tenant_id,
                state,
                customer,
            )
            if status == "connected":
                response = _callback_page(
                    "Instagram connected",
                    "Your Instagram account is now your Vitreum account.",
                    "completed",
                )
                _set_session_cookie(response, tenant_id)
                return response

    response = _callback_page(
        "Finishing connection",
        "Instagram authorization completed. Vitreum is waiting for the signed connection confirmation.",
        "finishing",
    )
    _set_session_cookie(response, tenant_id)
    return response


@router.get("/instagram/connect/failure")
async def instagram_connect_failure(request: Request, reason: str | None = None):
    resolved = _callback_tenant(request)
    reason_value = str(reason or "temporary_failure")

    # Only an already-authenticated user's exact saved channel may override a
    # contradictory browser failure. Never scan or adopt another workspace.
    if resolved:
        tenant_id, state = resolved
        state = _hydrate_user_state(tenant_id, state)
        if state.get("authenticated"):
            customer = await _customer_from_state(state)
            if customer:
                state, status, _channel = await _resolve_tenant_connection(
                    tenant_id,
                    state,
                    customer,
                )
                if status == "connected":
                    response = _callback_page(
                        "Instagram connected",
                        "Your Instagram account is connected to Vitreum.",
                        "completed",
                    )
                    _set_session_cookie(response, tenant_id)
                    return response

        updated = {**state, "connectionFailureReason": reason_value}
        _write_tenant(tenant_id, updated)
        if updated.get("connectionIntent"):
            _finish_connection_intent(tenant_id, updated, "failed")
        await _revoke_active_onboarding_links(str(updated.get("externalId") or ""))

    allowed = {
        "customer_cancelled": "Connection was cancelled.",
        "permission_denied": "The requested Instagram permissions were not granted.",
        "already_connected": "This Instagram account is already connected to Vitreum elsewhere. Disconnect that session before connecting it here.",
        "no_number_available": "No eligible Instagram account was available.",
        "link_inactive": "This connection attempt is no longer active.",
        "temporary_failure": "Instagram could not complete the connection.",
        "service_error": "The connection service could not complete the request.",
    }
    response = _callback_page(
        "Instagram not connected",
        allowed.get(reason_value, "Instagram connection was not completed."),
        "failed",
    )
    if resolved:
        _set_session_cookie(response, resolved[0])
    return response


VITREUM_ADMIN_HTML = r"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<link rel="icon" href="data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 64 64'%3E%3Crect width='64' height='64' rx='18' fill='%235b5bd6'/%3E%3Cpath d='M14 16h10l8 28 8-28h10L38 50H26z' fill='white'/%3E%3C/svg%3E">
<title>Vitreum · Instagram Admin</title>
<style>
:root{
  font-family:Inter,ui-sans-serif,system-ui,-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif;
  color:#17181c;background:#f7f7f8;--ink:#17181c;--muted:#747982;--line:#e7e7ea;
  --card:#fff;--accent:#5b5bd6;--accent2:#8b5cf6;--ok:#287a48;--okbg:#edf8f1;
}
*{box-sizing:border-box}body{margin:0;background:#f7f7f8;min-height:100vh}
.app{display:grid;grid-template-columns:224px minmax(0,1fr);min-height:100vh}
.sidebar{background:#fff;border-right:1px solid var(--line);padding:24px 16px;display:flex;flex-direction:column;position:sticky;top:0;height:100vh}
.wordmark{font-size:14px;font-weight:850;letter-spacing:.18em;padding:3px 10px 24px;color:#25252b}
.workspace{padding:11px 10px;border:1px solid var(--line);border-radius:12px;margin-bottom:20px}
.workspace b{display:block;font-size:13px}.workspace span{display:block;font-size:11.5px;color:var(--muted);margin-top:3px}
.nav{display:grid;gap:5px}.navItem{padding:10px 11px;border-radius:10px;font-size:13px;font-weight:650;color:#62666e;display:flex;gap:10px;align-items:center}
.navItem.active{background:#f0efff;color:#343187}.navItem.muted{color:#a0a3aa}.navIcon{width:18px;text-align:center}
.sidebarFoot{margin-top:auto;padding:10px;font-size:11.5px;color:#9a9da4}
.main{min-width:0}.topbar{height:68px;background:#fff;border-bottom:1px solid var(--line);display:flex;align-items:center;justify-content:space-between;padding:0 34px;position:sticky;top:0;z-index:5}
.topTitle{display:flex;align-items:center;gap:9px}.topMark{width:27px;height:27px;border-radius:8px;background:linear-gradient(145deg,#5353d7,#8667e8);display:grid;place-items:center;color:#fff;font-size:15px;font-weight:900;line-height:1}.topbar h1{font-size:16px;margin:0}.connectBtn,.primaryBtn{border:0;border-radius:10px;padding:10px 14px;font-weight:750;font-size:13px;cursor:pointer;background:#1d1d22;color:#fff}
.connectBtn:hover,.primaryBtn:hover{background:#0f0f12}.secondaryBtn{border:1px solid var(--line);border-radius:10px;padding:9px 13px;font-weight:720;font-size:12.5px;cursor:pointer;background:#fff;color:#555a63}.secondaryBtn:hover{background:#f7f7f8}.secondaryBtn:disabled{opacity:.55;cursor:default}.content{width:min(1080px,100%);margin:0 auto;padding:34px}
.hero{display:flex;justify-content:space-between;align-items:flex-start;gap:24px;margin-bottom:22px}.hero h2{font-size:27px;letter-spacing:-.025em;margin:0 0 7px}.hero p{margin:0;color:var(--muted);font-size:14px;line-height:1.55}
.card{background:var(--card);border:1px solid var(--line);border-radius:17px;padding:22px}
.loading{color:var(--muted);font-size:13px}.statusLine{display:flex;align-items:center;gap:8px;font-size:12px;font-weight:700;color:var(--ok)}
.dot{width:8px;height:8px;border-radius:999px;background:#36a462;box-shadow:0 0 0 4px #eaf7ef}
.profileCard{display:grid;grid-template-columns:auto minmax(0,1fr);gap:18px;align-items:center}
.avatar{width:76px;height:76px;border-radius:50%;object-fit:cover;background:linear-gradient(145deg,#f3c,#85f);border:1px solid #e4e4e7}
.profileTop{display:flex;align-items:center;gap:10px;flex-wrap:wrap}.profileTop h3{font-size:19px;margin:0}.handle{color:var(--muted);font-size:13px}
.bio{font-size:13px;color:#555a63;margin-top:8px;line-height:1.5}.website{font-size:12px;color:#4d4aa7;margin-top:5px;word-break:break-all}
.metrics{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px;margin-top:18px}.metric{background:#f8f8f9;border-radius:12px;padding:13px}
.metric b{font-size:18px;display:block}.metric span{font-size:11px;color:var(--muted)}
.section{margin-top:24px}.sectionHead{display:flex;justify-content:space-between;align-items:end;margin-bottom:11px}.sectionHead h3{font-size:15px;margin:0}.sectionHead span{font-size:11.5px;color:var(--muted)}
.tools{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:10px}.tool{background:#fff;border:1px solid var(--line);border-radius:14px;padding:15px;min-height:94px}
.toolIcon{width:31px;height:31px;border-radius:9px;background:#f0efff;color:#5450b6;display:grid;place-items:center;font-size:14px;margin-bottom:13px}.tool b{display:block;font-size:12.5px}.tool span{font-size:11px;color:var(--muted);display:block;margin-top:4px}
.mediaGrid{display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:11px}.media{border:1px solid var(--line);border-radius:13px;overflow:hidden;background:#fff;text-decoration:none;color:inherit}
.media img{width:100%;aspect-ratio:1/1;object-fit:cover;background:#f0f0f2;display:block}.mediaBody{padding:10px}.mediaType{font-size:10.5px;font-weight:750;color:#6a67b7;text-transform:uppercase}.mediaMeta{font-size:11px;color:var(--muted);margin-top:5px}
.empty{padding:38px 24px;text-align:center}.igMark{width:54px;height:54px;border-radius:16px;margin:0 auto 16px;background:linear-gradient(145deg,#635bff,#b145d6,#f05673,#f2a544);display:grid;place-items:center;color:#fff;font-size:24px}
.empty h3{font-size:20px;margin:0 0 8px}.empty p{max-width:510px;margin:0 auto 18px;color:var(--muted);font-size:13.5px;line-height:1.55}.empty .primaryBtn{padding:11px 17px}
.connectingSpinner{width:26px;height:26px;margin:20px auto 0;border:3px solid #e7e7ee;border-top-color:var(--accent);border-radius:50%;animation:vitreumSpin .8s linear infinite}
@keyframes vitreumSpin{to{transform:rotate(360deg)}}
.notice{margin-top:13px;padding:12px 13px;background:#fff8e9;border:1px solid #f0dfb2;border-radius:11px;color:#6d5a25;font-size:12px;line-height:1.45}
.error{margin-top:14px;padding:13px;border-radius:11px;background:#fff1f1;border:1px solid #eed2d2;color:#7c3939;font-size:12.5px}
.connectionMeta{margin-top:18px;padding-top:16px;border-top:1px solid var(--line);display:flex;gap:16px;flex-wrap:wrap;font-size:11.5px;color:var(--muted)}
.connectionActions{margin-top:14px;display:flex;gap:10px;align-items:center;flex-wrap:wrap}
.hidden{display:none!important}
@media(max-width:900px){.tools{grid-template-columns:repeat(3,minmax(0,1fr))}.app{grid-template-columns:76px minmax(0,1fr)}.sidebar{padding:20px 10px}.wordmark{font-size:0;padding:3px 8px 22px}.wordmark:after{content:"V";font-size:17px;font-weight:900}.workspace,.navItem span:not(.navIcon),.sidebarFoot{display:none}.navItem{justify-content:center}.topbar{padding:0 20px}.content{padding:26px 20px}}
@media(max-width:620px){.app{display:block}.sidebar{display:none}.topbar{height:60px;padding:0 15px}.content{padding:20px 14px}.hero{display:block}.hero h2{font-size:23px}.hero .connectBtn{display:none}.profileCard{grid-template-columns:1fr;text-align:center}.avatar{margin:auto}.profileTop{justify-content:center}.metrics{grid-template-columns:repeat(3,1fr)}.tools{grid-template-columns:repeat(2,minmax(0,1fr))}.card{padding:17px}}
</style>
</head>
<body>
<div class="app">
  <aside class="sidebar">
    <div class="wordmark">VITREUM</div>
    <div class="workspace"><b id="workspaceName">Instagram workspace</b><span>Instagram workspace</span></div>
    <nav class="nav">
      <div class="navItem active"><span class="navIcon">◎</span><span>Admin</span></div>
      <div class="navItem muted"><span class="navIcon">◇</span><span>Coach</span></div>
      <div class="navItem muted"><span class="navIcon">▣</span><span>Content</span></div>
    </nav>
    <div class="sidebarFoot">Vitreum customer workspace</div>
  </aside>
  <main class="main">
    <header class="topbar">
      <div class="topTitle"><span class="topMark">V</span><h1>Instagram Admin</h1></div>
      <button id="topConnect" class="connectBtn hidden" type="button" onclick="startConnect()">Reconnect Instagram</button>
    </header>
    <div class="content">
      <div class="hero">
        <div><h2>Your Instagram workspace</h2><p>Connect your professional account, manage conversations and comments, publish content, and monitor account activity.</p></div>
      </div>
      <div id="view" class="card"><div class="loading">Loading Instagram account…</div></div>
      <div id="errorBox" class="error hidden"></div>
    </div>
  </main>
</div>
<script>
const ORIGIN=window.location.origin;
function esc(v){return String(v??"").replace(/&/g,"&amp;").replace(/</g,"&lt;").replace(/>/g,"&gt;").replace(/"/g,"&quot;").replace(/'/g,"&#39;");}
function number(v){return (v===null||v===undefined||v==="")?"—":new Intl.NumberFormat().format(v);}
let connectWindow=null;
let connectPending=sessionStorage.getItem("vitreumInstagramConnectPending")==="1";
let connectAttempt=sessionStorage.getItem("vitreumInstagramConnectAttempt")||null;
let connectBusy=false;
let connectCancelling=false;
let connectWatchFrame=null;
let connectPollTimer=null;
const connectionBroadcast=("BroadcastChannel" in window)?new BroadcastChannel("vitreum-instagram-connection"):null;

function publishConnectionState(status){
  try{if(connectionBroadcast)connectionBroadcast.postMessage({type:"connection-state",status});}catch(_e){}
  try{localStorage.setItem("vitreumInstagramConnectionSignal",JSON.stringify({status,at:Date.now()}));}catch(_e){}
}
function renderConnecting(message){
  document.getElementById("workspaceName").textContent="Instagram workspace";
  return '<div class="empty"><div class="igMark">V</div><h3>Connecting Instagram</h3>'+
    '<p>'+esc(message||"Complete authorization in the Instagram window. Vitreum will verify the connection when you return.")+'</p>'+
    '<div class="connectingSpinner" aria-label="Connecting"></div>'+
    '<div class="connectionActions" style="justify-content:center;margin-top:18px"><button class="primaryBtn" type="button" onclick="reconcileConnection(true)">Check connection</button><button class="secondaryBtn" type="button" onclick="cancelConnectUi()">Cancel</button></div></div>';
}
function setConnecting(message){
  const top=document.getElementById("topConnect");
  top.classList.add("hidden");
  document.getElementById("view").innerHTML=renderConnecting(message);
}
function clearPending(){
  connectPending=false;
  connectAttempt=null;
  sessionStorage.removeItem("vitreumInstagramConnectPending");
  sessionStorage.removeItem("vitreumInstagramConnectAttempt");
  if(connectWatchFrame!==null){
    cancelAnimationFrame(connectWatchFrame);
    connectWatchFrame=null;
  }
  if(connectPollTimer!==null){
    clearTimeout(connectPollTimer);
    connectPollTimer=null;
  }
}
function closeConnectWindow(){
  if(!connectWindow)return;
  try{connectWindow.location=ORIGIN+"/";}catch(_e){}
  try{connectWindow.close();}catch(_e){}
  connectWindow=null;
}
function scheduleConnectionPoll(){
  if(connectCancelling||!connectPending||connectPollTimer!==null)return;
  connectPollTimer=setTimeout(async()=>{
    connectPollTimer=null;
    if(!connectPending)return;
    await reconcileConnection(false,false);
    if(connectPending&&(!connectWindow||connectWindow.closed))scheduleConnectionPoll();
  },700);
}
function watchConnectWindow(){
  if(connectWatchFrame!==null){
    cancelAnimationFrame(connectWatchFrame);
    connectWatchFrame=null;
  }
  const observe=()=>{
    if(connectCancelling||!connectPending){
      connectWatchFrame=null;
      return;
    }
    if(connectWindow&&connectWindow.closed){
      connectWindow=null;
      connectWatchFrame=null;
      reconcileConnection(true,false);
      scheduleConnectionPoll();
      return;
    }
    connectWatchFrame=requestAnimationFrame(observe);
  };
  connectWatchFrame=requestAnimationFrame(observe);
}
async function connectionStatus(){
  const r=await fetch("/api/admin/instagram/status",{cache:"no-store"});
  const j=await r.json();
  if(!r.ok)throw new Error(typeof j.detail==="string"?j.detail:(j.detail?.message||"Unable to verify Instagram connection."));
  return j;
}
function connectionFailureMessage(reason){
  const messages={
    customer_cancelled:"Instagram connection was cancelled.",
    permission_denied:"Instagram permissions were not approved. Please try again and approve the requested access.",
    already_connected:"This Instagram account is already connected elsewhere. Disconnect it there, then try again.",
    link_inactive:"This connection link is no longer active. Please try again.",
    temporary_failure:"Instagram could not complete the connection. Please try again.",
    service_error:"Instagram connection could not be finalized. Please try again."
  };
  return messages[reason]||"Instagram connection was not completed. You can try again.";
}
async function cancelServerAttempt(){
  const suffix=connectAttempt?"?attempt="+encodeURIComponent(connectAttempt):"";
  const r=await fetch("/api/admin/instagram/connect/cancel"+suffix,{
    method:"POST",
    headers:{"Accept":"application/json"}
  });
  const j=await r.json();
  if(!r.ok)throw new Error(typeof j.detail==="string"?j.detail:(j.detail?.message||"Unable to cancel Instagram connection."));
  return j;
}
async function reconcileConnection(fromReturn,childClosed=false){
  if(connectCancelling||connectBusy)return null;
  connectBusy=true;
  try{
    let meta=null;
    try{
      meta=await connectionStatus();
    }catch(_e){
      const fallback=await load();
      meta={status:fallback&&fallback.status,connectionIntent:null,attemptId:null};
    }

    if(meta&&meta.status==="connected"){
      clearPending();
      closeConnectWindow();
      const j=await load();
      publishConnectionState("connected");
      return j;
    }

    const serverIntent=meta&&meta.connectionIntent;
    const serverAttempt=meta&&meta.attemptId;

    if(connectPending){
      if(connectAttempt&&serverAttempt&&connectAttempt!==serverAttempt){
        clearPending();
        closeConnectWindow();
        await load();
        showError("A newer Instagram connection attempt is active. Continue from the latest Vitreum tab.");
        return meta;
      }

      if(serverIntent==="authorizing"){
        if(serverAttempt&&!connectAttempt){
          connectAttempt=serverAttempt;
          sessionStorage.setItem("vitreumInstagramConnectAttempt",serverAttempt);
        }
        const childStillOpen=!!(connectWindow&&!connectWindow.closed);
        setConnecting(
          childStillOpen
            ?"Complete authorization in the Instagram window. Vitreum will verify the account when you return."
            :"Vitreum is waiting for Instagram to confirm the connection. You can keep this page open or choose Check connection."
        );
        if(!childStillOpen)scheduleConnectionPoll();
        return meta;
      }

      clearPending();
      closeConnectWindow();
      const j=await load();
      if(meta&&meta.status==="reconnect_required"){
        showError("Instagram authorization finished, but the account still requires reconnection.");
      }else if(fromReturn){
        showError(connectionFailureMessage(meta&&meta.failureReason));
      }
      return j;
    }
    return meta;
  }finally{
    connectBusy=false;
  }
}

async function startConnect(){
  connectCancelling=false;
  clearError();
  if(connectPending){
    if(connectWindow&&!connectWindow.closed){
      try{connectWindow.focus();}catch(_e){}
    }else{
      reconcileConnection(true);
    }
    return;
  }
  const name="vitreumInstagramConnect";
  const w=window.open("/instagram/connect/holding",name,"popup,width=560,height=760");
  if(!w){
    showError("Instagram authorization could not open. Allow this site to open the authorization tab and try again.");
    return;
  }
  connectWindow=w;
  connectPending=true;
  sessionStorage.setItem("vitreumInstagramConnectPending","1");
  watchConnectWindow();
  setConnecting("Preparing a secure Instagram connection.");

  try{
    const r=await fetch("/api/admin/instagram/connect/prepare",{
      method:"POST",
      headers:{"Accept":"application/json"}
    });
    const j=await r.json();
    if(!r.ok)throw new Error(typeof j.detail==="string"?j.detail:(j.detail?.message||"Unable to prepare Instagram connection."));

    if(j.status==="connected"){
      clearPending();
      closeConnectWindow();
      await load();
      publishConnectionState("connected");
      return;
    }
    if(j.attemptId){
      connectAttempt=j.attemptId;
      sessionStorage.setItem("vitreumInstagramConnectAttempt",j.attemptId);
    }
    if(j.status==="in_progress"){
      closeConnectWindow();
      setConnecting("Instagram authorization is already in progress in another Vitreum tab. Complete it there, then choose Check connection.");
      return;
    }
    if(j.status!=="ready"||!j.launchUrl)throw new Error("Instagram authorization could not be prepared.");

    w.location.assign(j.launchUrl);
    setConnecting("Complete authorization in the Instagram window. Vitreum will update when you return.");
  }catch(e){
    clearPending();
    closeConnectWindow();
    await load();
    showError(e.message||"Unable to start Instagram connection.");
  }
}
async function cancelConnectUi(){
  if(connectCancelling)return;
  connectCancelling=true;
  clearError();
  if(connectWatchFrame!==null){
    cancelAnimationFrame(connectWatchFrame);
    connectWatchFrame=null;
  }
  if(connectPollTimer!==null){
    clearTimeout(connectPollTimer);
    connectPollTimer=null;
  }
  setConnecting("Cancelling Instagram connection…");
  try{
    await cancelServerAttempt();
    clearPending();
    closeConnectWindow();
    await load();
    publishConnectionState("not_connected");
  }catch(e){
    showError(e.message||"Unable to cancel Instagram connection.");
    if(connectPending){
      watchConnectWindow();
      if(!connectWindow||connectWindow.closed)scheduleConnectionPoll();
    }
  }finally{
    connectCancelling=false;
  }
}
async function disconnectInstagram(username){
  const who=username?(" @"+username):"";
  if(!window.confirm("Disconnect Instagram"+who+" from Vitreum?"))return;
  clearError();
  const btn=document.getElementById("disconnectInstagramBtn");
  if(btn){btn.disabled=true;btn.textContent="Disconnecting…";}
  try{
    const r=await fetch("/api/admin/instagram/disconnect",{method:"POST",headers:{"Accept":"application/json"}});
    const j=await r.json();
    if(!r.ok)throw new Error(typeof j.detail==="string"?j.detail:(j.detail?.message||"Unable to disconnect Instagram."));
    clearPending();
    await load();
    publishConnectionState("not_connected");
  }catch(e){
    if(btn){btn.disabled=false;btn.textContent="Disconnect Instagram";}
    showError(e.message||"Unable to disconnect Instagram.");
  }
}
document.addEventListener("click",ev=>{
  const btn=ev.target&&ev.target.closest?ev.target.closest("#disconnectInstagramBtn"):null;
  if(!btn)return;
  disconnectInstagram(btn.dataset.username||"");
});
function showError(msg){const box=document.getElementById("errorBox");box.textContent=msg;box.classList.remove("hidden");}
function clearError(){document.getElementById("errorBox").classList.add("hidden");}
function tool(icon,label){return '<div class="tool"><div class="toolIcon">'+icon+'</div><b>'+esc(label)+'</b><span>Available on this connection</span></div>';}
function mediaCard(m){
  const img=m.thumbnail_url||m.media_url||"";
  const target=m.permalink||"#";
  const type=m.media_product_type||m.media_type||"Media";
  return '<a class="media" href="'+esc(target)+'" target="_blank" rel="noreferrer">'+
    (img?'<img src="'+esc(img)+'" alt="">':'<div style="aspect-ratio:1;background:#f0f0f2"></div>')+
    '<div class="mediaBody"><div class="mediaType">'+esc(type)+'</div><div class="mediaMeta">'+number(m.like_count)+' likes · '+number(m.comments_count)+' comments</div></div></a>';
}
function renderDisconnected(j){
  document.getElementById("workspaceName").textContent="Instagram workspace";
  return '<div class="empty"><div class="igMark">◎</div><h3>Connect Instagram</h3>'+
    '<p>Connect a professional Instagram account to bring messages, comments, publishing and account data into Vitreum.</p>'+
    '<button class="primaryBtn" type="button" onclick="startConnect()">Connect Instagram</button></div>';
}
function renderConnected(j){
  const p=j.profile||{};
  document.getElementById("workspaceName").textContent=p.username||p.name||"Instagram workspace";
  const avatar=p.profile_picture_url?'<img class="avatar" src="'+esc(p.profile_picture_url)+'" alt="">':'<div class="avatar"></div>';
  const bio=p.biography?'<div class="bio">'+esc(p.biography)+'</div>':'';
  const site=p.website?'<div class="website">'+esc(p.website)+'</div>':'';
  const tools=(j.capabilities||[]).map((x,i)=>tool(["✉","◌","＋","↗","@"][i]||"•",x.label)).join("");
  const media=(j.media||[]).map(mediaCard).join("");
  const quota=j.publishingLimit;
  const quotaText=quota&&quota.quota_usage!==undefined?'<span>Publishing quota usage: '+esc(quota.quota_usage)+'</span>':'';
  return '<div class="profileCard">'+avatar+'<div><div class="statusLine"><span class="dot"></span>Instagram connected</div>'+
    '<div class="profileTop"><h3>'+esc(p.name||p.username||"Instagram account")+'</h3><span class="handle">@'+esc(p.username||"")+'</span></div>'+bio+site+
    '<div class="metrics"><div class="metric"><b>'+number(p.followers_count)+'</b><span>Followers</span></div><div class="metric"><b>'+number(p.follows_count)+'</b><span>Following</span></div><div class="metric"><b>'+number(p.media_count)+'</b><span>Posts</span></div></div>'+
    '<div class="connectionMeta"><span>Official Instagram connection</span>'+quotaText+(j.webhookReady?'<span>Admin events connected</span>':'<span>Connection setup needs attention</span>')+'</div>'+
    '<div class="connectionActions"><button id="disconnectInstagramBtn" class="secondaryBtn" type="button" data-username="'+esc(p.username||"")+'">Disconnect Instagram</button></div></div></div>'+
    '<div class="section"><div class="sectionHead"><h3>Admin capabilities</h3><span>Connection-level capabilities</span></div><div class="tools">'+tools+'</div></div>'+
    '<div class="section"><div class="sectionHead"><h3>Recent content</h3><span>From the connected Instagram account</span></div>'+
    (media?'<div class="mediaGrid">'+media+'</div>':'<div class="loading">No published media returned for this account.</div>')+'</div>';
}
async function load(){
  clearError();
  try{
    const r=await fetch("/api/admin/instagram/overview",{cache:"no-store"});
    const j=await r.json();
    if(!r.ok)throw new Error(typeof j.detail==="string"?j.detail:(j.detail?.message||"Unable to load Instagram account."));
    const top=document.getElementById("topConnect");
    if(j.status==="connected"&&connectPending){
      clearPending();
      closeConnectWindow();
    }
    top.classList.toggle("hidden",j.status!=="reconnect_required"||connectPending);
    top.textContent="Reconnect Instagram";
    document.getElementById("view").innerHTML=
      (connectPending&&j.status!=="connected")
        ?renderConnecting("Instagram authorization is in progress. Vitreum will verify the account when you return.")
        :(j.status==="connected"?renderConnected(j):renderDisconnected(j));
    if(j.status==="reconnect_required")showError("Instagram needs to be reconnected. Use Reconnect Instagram to authorize the account again.");
    return j;
  }catch(e){
    document.getElementById("view").innerHTML=renderDisconnected({workspace:{}});
    showError(e.message||"Unable to load Instagram account.");
    return null;
  }
}
if(connectionBroadcast){
  connectionBroadcast.addEventListener("message",ev=>{
    if(ev.data&&ev.data.type==="connection-state"){
      if(connectPending)reconcileConnection(true);else load();
    }
  });
}
window.addEventListener("storage",ev=>{
  if(ev.key==="vitreumInstagramConnectionSignal"){
    if(connectPending)reconcileConnection(true);else load();
  }
});
window.addEventListener("message",async ev=>{
  if(ev.origin!==ORIGIN||!ev.data||ev.data.type!=="vitreum:instagram-connect")return;
  await reconcileConnection(true);
});
window.addEventListener("focus",()=>{if(connectCancelling)return;if(connectPending)reconcileConnection(true);else load();});
window.addEventListener("pageshow",()=>{if(connectCancelling)return;if(connectPending)reconcileConnection(true);else load();});
document.addEventListener("visibilitychange",()=>{
  if(document.visibilityState==="visible"&&!connectCancelling){
    if(connectPending)reconcileConnection(true);else load();
  }
});
async function bootstrapConnection(){
  try{
    const meta=await connectionStatus();
    if(meta.status==="connected"){
      clearPending();
      await load();
      return;
    }
    if(meta.connectionIntent==="authorizing"&&meta.attemptId){
      connectPending=true;
      connectAttempt=meta.attemptId;
      sessionStorage.setItem("vitreumInstagramConnectPending","1");
      sessionStorage.setItem("vitreumInstagramConnectAttempt",meta.attemptId);
      setConnecting("Instagram authorization is in progress. Return to the authorization tab, or choose Check connection.");
      scheduleConnectionPoll();
      return;
    }
  }catch(_e){}
  if(connectPending)await reconcileConnection(false);else await load();
}
bootstrapConnection();
</script>
</body>
</html>"""
