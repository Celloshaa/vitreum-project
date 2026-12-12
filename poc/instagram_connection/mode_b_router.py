from __future__ import annotations

import hashlib
import hmac
import json
import os
import secrets
import time
from pathlib import Path
from typing import Any
from urllib.parse import urlencode

import httpx
from fastapi import APIRouter, HTTPException, Request
from fastapi.responses import HTMLResponse, RedirectResponse

from event_store import EventStore
from secure_state import SecretBox

BASE = Path(__file__).resolve().parent
STATE = BASE / ".state"
MODE_B_STATE = STATE / "mode_b"
MODE_B_STATE.mkdir(parents=True, exist_ok=True, mode=0o700)

PUBLIC_BASE = os.getenv("MODE_B_PUBLIC_BASE", "https://insta-test.7x0.ir").rstrip("/")
SCOPES = (
    "instagram_business_basic",
    "instagram_business_content_publish",
    "instagram_business_manage_comments",
    "instagram_business_manage_messages",
    "instagram_business_manage_insights",
)

router = APIRouter(prefix="/mode-b", tags=["mode-b"])
SECRET_BOX = SecretBox(STATE)
EVENT_STORE = EventStore(STATE / "events.sqlite3", secret_box=SECRET_BOX)


class ModeBStore:
    def path(self, connection_id: str) -> Path:
        return MODE_B_STATE / f"{connection_id}.enc"

    def load(self, connection_id: str) -> dict[str, Any]:
        p = self.path(connection_id)
        if not p.exists():
            raise KeyError(connection_id)
        return SECRET_BOX.read_json(p)

    def save(self, connection_id: str, data: dict[str, Any]) -> None:
        SECRET_BOX.write_json(self.path(connection_id), data)

    def create(self, *, label: str) -> tuple[str, dict[str, Any]]:
        connection_id = secrets.token_hex(10)
        now = int(time.time())
        data: dict[str, Any] = {
            "version": 1,
            "label": label,
            "created_at": now,
            "updated_at": now,
            "state": "awaiting_meta_app",
            "webhook_verify_token": secrets.token_urlsafe(32),
            "oauth_state": None,
            "app_id": None,
            "app_secret": None,
            "access_token": None,
            "token_issued_at": None,
            "token_expires_at": None,
            "ig_user_id": None,
            "ig_username": None,
            "account_type": None,
            "webhook_subscribed": False,
        }
        self.save(connection_id, data)
        return connection_id, data

    def update(self, connection_id: str, **changes: Any) -> dict[str, Any]:
        data = self.load(connection_id)
        data.update(changes)
        data["updated_at"] = int(time.time())
        self.save(connection_id, data)
        return data

    def set_app_credentials(self, connection_id: str, *, app_id: str, app_secret: str) -> dict[str, Any]:
        return self.update(
            connection_id,
            app_id=app_id.strip(),
            app_secret=app_secret.strip(),
            state="meta_app_configured",
        )


STORE = ModeBStore()


def callback_url(connection_id: str) -> str:
    return f"{PUBLIC_BASE}/mode-b/oauth/callback/{connection_id}"


def webhook_url(connection_id: str) -> str:
    return f"{PUBLIC_BASE}/mode-b/webhook/{connection_id}"


def safe_status(connection_id: str, data: dict[str, Any]) -> dict[str, Any]:
    return {
        "connection_id": connection_id,
        "label": data.get("label"),
        "state": data.get("state"),
        "app_configured": bool(data.get("app_id") and data.get("app_secret")),
        "connected": bool(data.get("access_token") and data.get("ig_user_id")),
        "ig_username": data.get("ig_username"),
        "account_type": data.get("account_type"),
        "token_expires_at": data.get("token_expires_at"),
        "webhook_subscribed": bool(data.get("webhook_subscribed")),
        "callback_url": callback_url(connection_id),
        "webhook_url": webhook_url(connection_id),
    }


async def graph_get(path: str, token: str, *, params: dict[str, str] | None = None) -> dict[str, Any]:
    query = dict(params or {})
    query["access_token"] = token
    async with httpx.AsyncClient(timeout=30.0) as client:
        r = await client.get(f"https://graph.instagram.com/{path.lstrip('/')}", params=query)
    try:
        payload = r.json()
    except Exception:
        payload = {"error": {"message": "Non-JSON response from Instagram"}}
    if r.status_code >= 400:
        message = ((payload.get("error") or {}).get("message") if isinstance(payload, dict) else None)
        raise HTTPException(status_code=502, detail=message or "Instagram Graph request failed")
    return payload if isinstance(payload, dict) else {}


async def exchange_code(data: dict[str, Any], code: str, redirect_uri: str) -> tuple[str, int | None]:
    app_id = str(data.get("app_id") or "")
    app_secret = str(data.get("app_secret") or "")
    if not app_id or not app_secret:
        raise HTTPException(status_code=409, detail="Customer Meta app is not configured")

    async with httpx.AsyncClient(timeout=30.0) as client:
        short = await client.post(
            "https://api.instagram.com/oauth/access_token",
            data={
                "client_id": app_id,
                "client_secret": app_secret,
                "grant_type": "authorization_code",
                "redirect_uri": redirect_uri,
                "code": code,
            },
        )
    try:
        short_payload = short.json()
    except Exception:
        short_payload = {}
    if short.status_code >= 400 or not short_payload.get("access_token"):
        raise HTTPException(status_code=502, detail="Instagram authorization-code exchange failed")

    short_token = str(short_payload["access_token"])
    async with httpx.AsyncClient(timeout=30.0) as client:
        long_r = await client.get(
            "https://graph.instagram.com/access_token",
            params={
                "grant_type": "ig_exchange_token",
                "client_secret": app_secret,
                "access_token": short_token,
            },
        )
    try:
        long_payload = long_r.json()
    except Exception:
        long_payload = {}
    if long_r.status_code >= 400 or not long_payload.get("access_token"):
        raise HTTPException(status_code=502, detail="Instagram long-lived token exchange failed")

    expires_in = long_payload.get("expires_in")
    try:
        expires = int(expires_in) if expires_in is not None else None
    except (TypeError, ValueError):
        expires = None
    return str(long_payload["access_token"]), expires


async def subscribe_webhooks(ig_user_id: str, token: str) -> bool:
    # Account-level subscription is separate from the App Dashboard callback setup.
    fields = "messages,messaging_postbacks,messaging_seen,message_reactions,comments,live_comments,mentions"
    async with httpx.AsyncClient(timeout=30.0) as client:
        r = await client.post(
            f"https://graph.instagram.com/{ig_user_id}/subscribed_apps",
            params={"subscribed_fields": fields, "access_token": token},
        )
    try:
        payload = r.json()
    except Exception:
        payload = {}
    return r.status_code < 400 and bool(payload.get("success"))


@router.get("/status/{connection_id}")
async def mode_b_status(connection_id: str):
    try:
        data = STORE.load(connection_id)
    except KeyError:
        raise HTTPException(status_code=404, detail="Unknown Mode B connection")
    return safe_status(connection_id, data)


@router.get("/connect/{connection_id}")
async def mode_b_connect(connection_id: str):
    try:
        data = STORE.load(connection_id)
    except KeyError:
        raise HTTPException(status_code=404, detail="Unknown Mode B connection")

    app_id = str(data.get("app_id") or "")
    if not app_id:
        raise HTTPException(status_code=409, detail="Customer Meta app setup is not complete")

    state = secrets.token_urlsafe(32)
    STORE.update(connection_id, oauth_state=state, state="awaiting_instagram_authorization")
    params = {
        "client_id": app_id,
        "redirect_uri": callback_url(connection_id),
        "response_type": "code",
        "scope": ",".join(SCOPES),
        "state": state,
        "enable_fb_login": "0",
        "force_authentication": "1",
    }
    return RedirectResponse("https://www.instagram.com/oauth/authorize?" + urlencode(params))


@router.get("/oauth/callback/{connection_id}", response_class=HTMLResponse)
async def mode_b_oauth_callback(
    connection_id: str,
    request: Request,
    code: str | None = None,
    state: str | None = None,
    error: str | None = None,
    error_reason: str | None = None,
):
    try:
        data = STORE.load(connection_id)
    except KeyError:
        raise HTTPException(status_code=404, detail="Unknown Mode B connection")

    if error:
        STORE.update(connection_id, state="authorization_failed")
        raise HTTPException(status_code=400, detail=error_reason or error)
    if not code or not state or not hmac.compare_digest(str(data.get("oauth_state") or ""), state):
        raise HTTPException(status_code=400, detail="Invalid Instagram OAuth callback state")

    token, expires_in = await exchange_code(data, code, callback_url(connection_id))
    now = int(time.time())
    profile = await graph_get("me", token, params={"fields": "id,username,account_type"})
    ig_user_id = str(profile.get("id") or "")
    if not ig_user_id:
        raise HTTPException(status_code=502, detail="Instagram did not return the connected account id")

    subscribed = await subscribe_webhooks(ig_user_id, token)
    STORE.update(
        connection_id,
        state="connected",
        oauth_state=None,
        access_token=token,
        token_issued_at=now,
        token_expires_at=(now + expires_in) if expires_in else None,
        ig_user_id=ig_user_id,
        ig_username=profile.get("username"),
        account_type=profile.get("account_type"),
        webhook_subscribed=subscribed,
    )
    return HTMLResponse(
        "<!doctype html><meta name=viewport content='width=device-width,initial-scale=1'>"
        "<title>Instagram connected</title>"
        "<body style='font-family:system-ui;max-width:620px;margin:12vh auto;padding:24px'>"
        "<h1>Instagram connected</h1><p>The official connection is ready.</p>"
        "<p>You can close this window.</p></body>"
    )


@router.get("/webhook/{connection_id}")
async def mode_b_webhook_verify(
    connection_id: str,
    request: Request,
):
    try:
        data = STORE.load(connection_id)
    except KeyError:
        raise HTTPException(status_code=404, detail="Unknown Mode B connection")

    qp = request.query_params
    mode = qp.get("hub.mode")
    token = qp.get("hub.verify_token")
    challenge = qp.get("hub.challenge")
    expected = str(data.get("webhook_verify_token") or "")
    if mode == "subscribe" and token and expected and hmac.compare_digest(token, expected):
        return HTMLResponse(content=challenge or "", status_code=200)
    raise HTTPException(status_code=403, detail="Webhook verification failed")


@router.post("/webhook/{connection_id}")
async def mode_b_webhook_receive(connection_id: str, request: Request):
    try:
        data = STORE.load(connection_id)
    except KeyError:
        raise HTTPException(status_code=404, detail="Unknown Mode B connection")

    body = await request.body()
    signature = request.headers.get("x-hub-signature-256", "")
    app_secret = str(data.get("app_secret") or "")
    if not app_secret:
        raise HTTPException(status_code=409, detail="Customer Meta app secret is not configured")

    expected = "sha256=" + hmac.new(app_secret.encode(), body, hashlib.sha256).hexdigest()
    if not signature or not hmac.compare_digest(signature, expected):
        raise HTTPException(status_code=403, detail="Invalid webhook signature")

    try:
        payload = json.loads(body)
    except json.JSONDecodeError:
        raise HTTPException(status_code=400, detail="Invalid webhook JSON")

    provider_key = hashlib.sha256(body).hexdigest()
    EVENT_STORE.emit(
        account_key=connection_id,
        event_type="mode_b.webhook",
        provider_key=provider_key,
        payload=payload,
        source="meta_webhook",
    )
    STORE.update(connection_id, last_webhook_at=int(time.time()))
    return {"received": True}


@router.post("/refresh/{connection_id}")
async def mode_b_refresh(connection_id: str):
    try:
        data = STORE.load(connection_id)
    except KeyError:
        raise HTTPException(status_code=404, detail="Unknown Mode B connection")
    token = str(data.get("access_token") or "")
    if not token:
        raise HTTPException(status_code=409, detail="Instagram is not connected")

    async with httpx.AsyncClient(timeout=30.0) as client:
        r = await client.get(
            "https://graph.instagram.com/refresh_access_token",
            params={"grant_type": "ig_refresh_token", "access_token": token},
        )
    try:
        payload = r.json()
    except Exception:
        payload = {}
    if r.status_code >= 400 or not payload.get("access_token"):
        raise HTTPException(status_code=502, detail="Instagram token refresh failed")

    now = int(time.time())
    try:
        expires_in = int(payload.get("expires_in")) if payload.get("expires_in") is not None else None
    except (TypeError, ValueError):
        expires_in = None
    STORE.update(
        connection_id,
        access_token=str(payload["access_token"]),
        token_issued_at=now,
        token_expires_at=(now + expires_in) if expires_in else None,
    )
    return {"refreshed": True, "token_expires_at": (now + expires_in) if expires_in else None}


@router.get("/capabilities/{connection_id}")
async def mode_b_capabilities(connection_id: str):
    try:
        data = STORE.load(connection_id)
    except KeyError:
        raise HTTPException(status_code=404, detail="Unknown Mode B connection")
    token = str(data.get("access_token") or "")
    if not token:
        raise HTTPException(status_code=409, detail="Instagram is not connected")

    profile = await graph_get("me", token, params={"fields": "id,username,account_type"})
    media = await graph_get("me/media", token, params={"fields": "id,media_type,permalink,timestamp", "limit": "5"})
    return {
        "profile_read": bool(profile.get("id")),
        "media_read": isinstance(media.get("data"), list),
        "username": profile.get("username"),
        "account_type": profile.get("account_type"),
        "webhook_subscribed": bool(data.get("webhook_subscribed")),
    }
