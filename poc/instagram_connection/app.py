from __future__ import annotations

import asyncio
import hashlib
import json
import os
import time
from pathlib import Path
from typing import Any

from fastapi import FastAPI, Form, HTTPException, Request
from fastapi.responses import HTMLResponse
from instagrapi import Client
from account_profile import AccountProfileError
from account_runtime import PROFILE_STORE, configure_account_client
from auth_engine import PrivateAuthManager
from event_store import EventStore
from session_store import SessionStore
from mode_b_router import router as mode_b_router
from hookmyapp_router import router as hookmyapp_router
from vitreum_admin_router import VITREUM_ADMIN_HTML, ensure_product_session, router as vitreum_admin_router
from instagrapi.exceptions import (
    AccountSuspended,
    BadPassword,
    ChallengeRequired,
    ClientError,
    ClientThrottledError,
    FeedbackRequired,
    LoginRequired,
    PleaseWaitFewMinutes,
    TwoFactorRequired,
)

BASE = Path(__file__).resolve().parent
STATE = BASE / ".state"
STATE.mkdir(mode=0o700, exist_ok=True)
try:
    os.chmod(STATE, 0o700)
except OSError:
    pass

SESSION_STORE = SessionStore(STATE)
EVENT_STORE = EventStore(
    STATE / "events.sqlite3",
    secret_box=SESSION_STORE.secrets,
)
WORKER_STATUS = STATE / "event_worker_status.json"

app = FastAPI(title="Instagram Connection PoC", docs_url=None, redoc_url=None)
app.include_router(mode_b_router)
app.include_router(hookmyapp_router)
app.include_router(vitreum_admin_router)

def account_key(username: str) -> str:
    return hashlib.sha256(username.strip().lower().encode()).hexdigest()[:20]

def session_path(username: str) -> Path:
    return SESSION_STORE.path(account_key(username))

def meta_path(username: str) -> Path:
    return STATE / f"{account_key(username)}.meta.json"


def meta_path_for_key(key: str) -> Path:
    return STATE / f"{key}.meta.json"


def valid_connection_id(value: str) -> bool:
    return len(value) == 20 and all(ch in "0123456789abcdef" for ch in value.lower())


def worker_status() -> dict[str, Any]:
    if not WORKER_STATUS.exists():
        return {"running": False, "accounts": {}}
    try:
        data = json.loads(WORKER_STATUS.read_text())
        return data if isinstance(data, dict) else {"running": False, "accounts": {}}
    except Exception:
        return {"running": False, "accounts": {}}


def safe_account(account: Any) -> dict[str, Any]:
    data = account.model_dump() if hasattr(account, "model_dump") else account.dict()
    allowed = {
        "pk", "username", "full_name", "biography", "is_private",
        "is_verified", "is_business", "professional_conversion_suggested",
        "account_type", "category_name",
    }
    return {k: data.get(k) for k in allowed if k in data}

def save_session(cl: Client, username: str) -> None:
    SESSION_STORE.save_client(account_key(username), cl)

def read_meta_key(key: str) -> dict[str, Any]:
    p = meta_path_for_key(key)
    if not p.exists():
        return {}
    try:
        data = json.loads(p.read_text())
        return data if isinstance(data, dict) else {}
    except Exception:
        return {}


def read_meta(username: str) -> dict[str, Any]:
    return read_meta_key(account_key(username))


def write_meta_key(key: str, **changes: Any) -> None:
    p = meta_path_for_key(key)
    data = read_meta_key(key)
    data.update(changes)
    p.write_text(json.dumps(data, separators=(",", ":")))
    os.chmod(p, 0o600)


def write_meta(account_username: str, **changes: Any) -> None:
    write_meta_key(account_key(account_username), **changes)


def set_account_state_key(key: str, state: str, reason: str | None = None) -> None:
    write_meta_key(
        key,
        state=state,
        state_updated_at=int(time.time()),
        attention_reason=reason,
    )


def set_account_state(account_username: str, state: str, reason: str | None = None) -> None:
    set_account_state_key(account_key(account_username), state, reason)


def save_meta_key(key: str, account: dict[str, Any]) -> None:
    now = int(time.time())
    existing = read_meta_key(key)
    write_meta_key(
        key,
        connection_id=key,
        username=account.get("username"),
        pk=account.get("pk"),
        connected_at=int(existing.get("connected_at") or now),
        state="connected",
        state_updated_at=now,
        last_validated_at=now,
        attention_reason=None,
    )


def save_meta(username: str, account: dict[str, Any]) -> None:
    save_meta_key(account_key(username), account)

def configure_client_network_key(key: str, cl: Client) -> None:
    configure_account_client(key, cl)


def configure_client_network(username: str, cl: Client) -> None:
    configure_client_network_key(account_key(username), cl)


def auth_seed_settings(username: str) -> dict[str, Any] | None:
    key = account_key(username)
    if not SESSION_STORE.exists(key):
        return None
    try:
        seed = dict(SESSION_STORE.load_settings(key))
    except Exception:
        return None
    seed["cookies"] = {}
    seed["authorization_data"] = None
    seed["ig_www_claim"] = None
    seed["ig_u_rur"] = None
    return seed


def _on_auth_success(username: str, cl: Client) -> dict[str, Any]:
    save_session(cl, username)
    account = safe_account(cl.account_info())
    save_meta(username, account)
    return account

AUTH = PrivateAuthManager(
    _on_auth_success,
    configure_client=configure_client_network,
    seed_settings=auth_seed_settings,
)

def _profile_drift_result(username: str) -> dict[str, Any]:
    key = account_key(username)
    if read_meta_key(key):
        set_account_state_key(key, "degraded", "connection_profile_drift")
    return {
        "status": "connection_profile_drift",
        "connection_id": key,
        "reason": "connection_profile_drift",
        "message": "This account's pinned device or network identity changed. Instagram access was stopped before sending a request.",
    }


def auth_start_sync(username: str, password: str) -> dict[str, Any]:
    try:
        return AUTH.start(username, password)
    except AccountProfileError:
        return _profile_drift_result(username)


def auth_verify_sync(username: str, verification_code: str) -> dict[str, Any]:
    try:
        return AUTH.submit_code(username, verification_code)
    except AccountProfileError:
        return _profile_drift_result(username)


def login_sync(username: str, password: str, verification_code: str) -> dict[str, Any]:
    if verification_code.strip():
        return auth_verify_sync(username, verification_code.strip())
    return auth_start_sync(username, password)


def restore_key_sync(key: str) -> dict[str, Any]:
    if not valid_connection_id(key) or not SESSION_STORE.exists(key):
        return {"status": "missing"}
    cl = SESSION_STORE.load_client(key)
    started = time.perf_counter()
    try:
        configure_client_network_key(key, cl)
        account = safe_account(cl.account_info())
        SESSION_STORE.save_client(key, cl)
        save_meta_key(key, account)
        return {
            "status": "restored",
            "connection_id": key,
            "elapsed_ms": round((time.perf_counter() - started) * 1000),
            "account": account,
        }
    except AccountProfileError as exc:
        set_account_state_key(key, "degraded", "connection_profile_drift")
        return {
            "status": "connection_profile_drift",
            "connection_id": key,
            "reason": "connection_profile_drift",
            "message": "This account's pinned device or network identity changed. Instagram access was stopped before sending a request.",
        }
    except (AccountSuspended, ChallengeRequired):
        set_account_state_key(key, "attention_required", "official_verification")
        return {
            "status": "attention_required",
            "connection_id": key,
            "reason": "official_verification",
            "message": "Instagram needs you to confirm this account in the official app or website. Complete that step, then check the same saved session again.",
        }
    except LoginRequired:
        set_account_state_key(key, "reconnect_required", "session_expired")
        return {"status": "login_required", "connection_id": key, "reason": "session_expired"}
    except (PleaseWaitFewMinutes, ClientThrottledError, FeedbackRequired) as exc:
        set_account_state_key(key, "temporarily_limited", type(exc).__name__)
        return {
            "status": "temporarily_limited",
            "connection_id": key,
            "reason": "instagram_safety_limit",
            "message": "Instagram temporarily limited this account. Automation is paused and no repeated login will be attempted.",
        }
    except ClientError as exc:
        set_account_state_key(key, "degraded", type(exc).__name__)
        return {"status": "error", "connection_id": key, "message": f"{type(exc).__name__}: session check failed"}


def restore_sync(username: str) -> dict[str, Any]:
    return restore_key_sync(account_key(username))

@app.get("/health")
async def health():
    return {"ok": True, "mode": "private_api", "engine": "instagrapi-patched-durable-auth", "session_encryption": SESSION_STORE.encryption_mode}

@app.get("/api/private/accounts")
async def private_accounts():
    accounts: list[dict[str, Any]] = []
    runtime = worker_status()
    runtime_accounts = runtime.get("accounts") if isinstance(runtime.get("accounts"), dict) else {}
    for p in STATE.glob("*.meta.json"):
        try:
            meta = json.loads(p.read_text())
        except Exception:
            continue
        username = str(meta.get("username") or "")
        key = p.name.removesuffix(".meta.json")
        if not valid_connection_id(key) or not SESSION_STORE.exists(key):
            continue
        monitoring = runtime_accounts.get(key) if isinstance(runtime_accounts, dict) else None
        profile = PROFILE_STORE.load(key) or {}
        accounts.append({
            "connection_id": key,
            "username": meta.get("username"),
            "connected_at": meta.get("connected_at"),
            "last_validated_at": meta.get("last_validated_at"),
            "state": meta.get("state") or "connected",
            "attention_reason": meta.get("attention_reason"),
            "session_saved": True,
            "connection_profile": {
                "pinned": bool(profile),
                "device_pinned": bool(profile.get("device_fingerprint")),
                "egress_pinned": bool(profile.get("egress_ip")),
                "network_mode": profile.get("network_mode") or "unknown",
            },
            "monitoring": monitoring or {},
        })
    accounts.sort(key=lambda item: int(item.get("connected_at") or 0), reverse=True)
    return {
        "accounts": accounts,
        "event_worker_running": bool(runtime.get("running")),
        "pending_events": EVENT_STORE.pending_count(),
    }


@app.get("/", response_class=HTMLResponse)
async def index(request: Request):
    response = HTMLResponse(VITREUM_ADMIN_HTML, headers={"Cache-Control": "no-store"})
    ensure_product_session(request, response)
    return response

@app.post("/api/private/start")
async def private_start(
    username: str = Form(...),
    password: str = Form(...),
):
    username = username.strip()
    if SESSION_STORE.exists(account_key(username)):
        saved = await asyncio.to_thread(restore_sync, username)
        if saved.get("status") == "restored":
            return {
                "status": "connected",
                "connection_id": saved.get("connection_id") or account_key(username),
                "account": saved.get("account"),
                "elapsed_ms": saved.get("elapsed_ms"),
                "session_saved": True,
                "reused_saved_session": True,
            }
        if saved.get("status") in {"attention_required", "temporarily_limited"}:
            return saved
        if saved.get("status") == "error":
            return {
                "status": "session_check_failed",
                "message": "The saved session could not be checked safely. No new password login was started.",
            }
    result = await asyncio.to_thread(auth_start_sync, username, password)
    status = result.get("status")
    if status == "bad_password":
        raise HTTPException(status_code=401, detail=result.get("message") or "Instagram rejected the credentials")
    if status == "wait":
        raise HTTPException(status_code=429, detail=result.get("message") or "Instagram asked us to wait")
    if status == "client_error":
        raise HTTPException(status_code=502, detail=result)
    if status == "connected":
        result["connection_id"] = account_key(username)
    return result

@app.post("/api/private/verify")
async def private_verify(
    username: str = Form(...),
    verification_code: str = Form(...),
):
    username = username.strip()
    result = await asyncio.to_thread(auth_verify_sync, username, verification_code.strip())
    status = result.get("status")
    if status in {"verification_context_missing", "verification_context_expired"}:
        raise HTTPException(status_code=409, detail=result)
    if status == "client_error":
        raise HTTPException(status_code=502, detail=result)
    if status == "connected":
        result["connection_id"] = account_key(username)
    return result

@app.post("/api/private/login")
async def private_login_disabled():
    raise HTTPException(status_code=410, detail="Use /api/private/start then /api/private/verify")

@app.post("/api/private/restore")
async def private_restore(username: str = Form(...)):
    username = username.strip()
    result = await asyncio.to_thread(restore_sync, username)
    if result["status"] == "missing":
        raise HTTPException(status_code=404, detail="No saved session")
    if result["status"] in {"login_required", "attention_required", "error"}:
        return result
    return result

@app.post("/api/private/profile")
async def private_profile(username: str = Form(...)):
    return await private_restore(username)


@app.post("/api/private/restore-saved")
async def private_restore_saved(connection_id: str = Form(...)):
    connection_id = connection_id.strip().lower()
    if not valid_connection_id(connection_id):
        raise HTTPException(status_code=400, detail="Invalid saved connection")
    result = await asyncio.to_thread(restore_key_sync, connection_id)
    if result["status"] == "missing":
        raise HTTPException(status_code=404, detail="No saved session")
    return result


@app.post("/api/private/disconnect-saved")
async def private_disconnect_saved(connection_id: str = Form(...)):
    connection_id = connection_id.strip().lower()
    if not valid_connection_id(connection_id):
        raise HTTPException(status_code=400, detail="Invalid saved connection")
    meta = read_meta_key(connection_id)
    username = str(meta.get("username") or "").strip()
    if username:
        AUTH.cancel(username)
    EVENT_STORE.delete_account(connection_id)
    SESSION_STORE.delete(connection_id)
    PROFILE_STORE.delete(connection_id)
    meta_path_for_key(connection_id).unlink(missing_ok=True)
    return {"status": "disconnected"}


@app.post("/api/private/disconnect")
async def private_disconnect(username: str = Form(...)):
    username = username.strip()
    key = account_key(username)
    AUTH.cancel(username)
    EVENT_STORE.delete_account(key)
    SESSION_STORE.delete(key)
    PROFILE_STORE.delete(key)
    meta_path(username).unlink(missing_ok=True)
    return {"status": "disconnected"}

HTML = r"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<link rel="icon" href="data:,">
<title>Connect Instagram</title>
<style>
:root{font-family:Inter,ui-sans-serif,system-ui,-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif;color:#17181c;background:#f4f5f7}
*{box-sizing:border-box} body{margin:0;min-height:100vh;padding:28px 16px;background:linear-gradient(180deg,#f7f8fa 0,#f2f3f5 100%)}
.shell{width:min(560px,100%);margin:0 auto}.card{background:#fff;border:1px solid #e3e5e8;border-radius:20px;padding:30px;box-shadow:0 18px 50px rgba(18,24,40,.07)}
.brand{display:flex;align-items:center;justify-content:space-between;gap:14px;margin-bottom:24px}.brandmark{display:flex;align-items:center;gap:11px;font-weight:750}.mark{width:34px;height:34px;border-radius:10px;background:linear-gradient(145deg,#5b5bd6,#9b51e0 55%,#e24a8d);display:grid;place-items:center;color:#fff;font-size:17px}.badge{font-size:12px;font-weight:650;color:#3f634d;background:#edf7f0;border:1px solid #d8eadc;padding:6px 9px;border-radius:999px}
h1{font-size:29px;letter-spacing:-.02em;margin:0 0 9px}.sub{color:#666a73;margin:0 0 22px;line-height:1.55;font-size:14.5px}.steps{display:grid;grid-template-columns:repeat(3,1fr);gap:8px;margin:0 0 24px}.step{font-size:12px;color:#8a8e96;padding:9px 10px;border-radius:10px;background:#f6f7f8;text-align:center;font-weight:650}.step.active{color:#22262d;background:#eef0f3}.step.done{color:#315f42;background:#edf7f0}
label{display:block;font-size:13px;font-weight:680;margin:15px 0 7px;color:#353940}input{width:100%;padding:13px 14px;border:1px solid #d7d9de;border-radius:11px;font-size:15px;outline:none;background:#fff;transition:.15s border-color,.15s box-shadow}input:focus{border-color:#8e939d;box-shadow:0 0 0 3px rgba(60,64,72,.08)}input:disabled{background:#f5f6f7;color:#8c9097}
button{width:100%;border:0;border-radius:11px;padding:13px 16px;font-weight:720;font-size:15px;cursor:pointer;margin-top:18px;background:#1f2329;color:#fff}button:hover{background:#15181d}button:disabled{opacity:.58;cursor:default}button.secondary{background:#f1f2f4;color:#252930;border:1px solid #e2e4e8}.hidden{display:none!important}.status{margin-top:18px;padding:13px 14px;border-radius:11px;background:#f5f6f7;border:1px solid #e8e9ec;font-size:13.5px;line-height:1.5;color:#4b4f57}.ok{background:#eef8f1;border-color:#d8eadf;color:#315d40}.warn{background:#fff8e8;border-color:#f1e2b9;color:#6d5b25}.err{background:#fff1f1;border-color:#f0d4d4;color:#7a3838}.security{margin-top:14px;display:flex;gap:9px;align-items:flex-start;color:#747982;font-size:12.5px;line-height:1.45}.security b{color:#4e535b}.grid{display:grid;grid-template-columns:1fr 1fr;gap:10px}.grid button{margin-top:10px}.account{font-size:18px;font-weight:750;margin:14px 0 4px}.accountCard{display:flex;align-items:center;justify-content:space-between;gap:14px;padding:14px;border:1px solid #e5e7ea;border-radius:13px;margin-top:10px}.accountName{font-weight:700}.accountMeta{font-size:12px;color:#858991;margin-top:3px}.accountAction{width:auto!important;margin:0!important;padding:8px 11px!important;font-size:12px!important;border-radius:9px!important}.dot{width:9px;height:9px;border-radius:50%;background:#35a45b;display:inline-block;margin-right:7px}.sectionTitle{font-size:13px;font-weight:750;color:#555a63;margin:26px 0 8px;text-transform:uppercase;letter-spacing:.05em}.divider{height:1px;background:#eceef0;margin:24px 0}.smallLink{background:transparent!important;color:#4d5158!important;border:0!important;padding:0!important;margin:10px 0 0!important;width:auto!important;font-size:13px!important;text-decoration:underline}.connectedList:empty{display:none}
@media(max-width:520px){body{padding:14px 10px}.card{padding:22px 18px;border-radius:17px}h1{font-size:25px}.brand{margin-bottom:20px}.grid{grid-template-columns:1fr}}
</style>
</head>
<body>
<div class="shell">
  <div class="card">
    <div class="brand">
      <div class="brandmark"><div class="mark">◎</div><span>Instagram connection</span></div>
      <div class="badge">Secure session</div>
    </div>

    <div id="connect">
      <div class="steps">
        <div id="stepAccount" class="step active">1. Account</div>
        <div id="stepVerify" class="step">2. Verify</div>
        <div id="stepConnected" class="step">3. Connected</div>
      </div>
      <h1>Connect your account</h1>
      <p class="sub">Connect an Instagram Business account. If Instagram asks you to confirm your identity, you can finish that step here.</p>
      <form id="form">
        <div id="credentialFields">
          <label>Instagram username or email</label>
          <input id="username" name="username" autocomplete="username" required placeholder="Username or email">
          <label>Password</label>
          <input id="password" name="password" type="password" autocomplete="current-password" required placeholder="Instagram password">
          <div class="security"><span>✓</span><span><b>Your password is not stored.</b> It is used only to establish the Instagram session. The reusable session is saved after a successful connection.</span></div>
        </div>
        <div id="verifyBox" class="hidden">
          <label>Verification code</label>
          <input id="verification_code" name="verification_code" inputmode="numeric" autocomplete="one-time-code" placeholder="6-digit code">
          <div class="security"><span>✓</span><span>Enter the newest code sent by Instagram to your email, WhatsApp, or configured verification method.</span></div>
        </div>
        <div id="attentionBox" class="hidden">
          <div class="status warn">Instagram needs you to confirm this sign-in in the official Instagram app or website. Complete that verification there, then return here and check the same saved session.</div>
          <button id="attentionCheck" class="secondary" type="button">I've completed verification — check again</button>
        </div>
        <button id="submit" type="submit">Continue</button>
      </form>
      <div id="status" class="status hidden"></div>
      <div id="savedSection" class="hidden">
        <div class="divider"></div>
        <div class="sectionTitle">Connected accounts</div>
        <div id="connectedList" class="connectedList"></div>
      </div>
    </div>

    <div id="dashboard" class="hidden">
      <div class="steps">
        <div class="step done">1. Account</div>
        <div class="step done">2. Verify</div>
        <div class="step active">3. Connected</div>
      </div>
      <h1>Account connected</h1>
      <div id="account" class="account"></div>
      <p class="sub">The Instagram session is saved and can be reused without asking for the password again unless Instagram requires a new sign-in.</p>
      <div class="grid">
        <button class="secondary" onclick="readProfile()">Check account</button>
        <button class="secondary" onclick="restoreSession()">Check saved session</button>
      </div>
      <div id="dashStatus" class="status ok">Connected and ready.</div>
      <button class="smallLink" type="button" onclick="connectAnother()">Connect another account</button>
      <button class="smallLink" type="button" onclick="disconnectCurrent()">Disconnect this account</button>
      <div class="divider"></div>
      <div class="sectionTitle">Connected accounts</div>
      <div id="dashboardAccounts" class="connectedList"></div>
    </div>
  </div>
</div>
<script>
let currentUser = "";
let currentConnectionId = "";
const form = document.getElementById("form");
const statusBox = document.getElementById("status");
const verifyBox = document.getElementById("verifyBox");
const attentionBox = document.getElementById("attentionBox");
const attentionCheck = document.getElementById("attentionCheck");
const credentialFields = document.getElementById("credentialFields");
const submit = document.getElementById("submit");
const stepAccount = document.getElementById("stepAccount");
const stepVerify = document.getElementById("stepVerify");
function showStatus(text, cls=""){ statusBox.className="status "+cls; statusBox.textContent=text; }
function errorMessage(j){
  if(typeof j.detail === "string") return j.detail;
  if(j.detail && typeof j.detail.message === "string") return j.detail.message;
  if(typeof j.message === "string") return j.message;
  return "Instagram could not complete this request. Please try again.";
}
async function postForm(url, data){
  const body = new URLSearchParams(data);
  const r = await fetch(url,{method:"POST",headers:{"Content-Type":"application/x-www-form-urlencoded"},body});
  const j = await r.json();
  if(!r.ok) throw new Error(errorMessage(j));
  return j;
}
function enterVerification(){
  attentionBox.classList.add("hidden");
  credentialFields.classList.add("hidden");
  verifyBox.classList.remove("hidden");
  stepAccount.classList.remove("active"); stepAccount.classList.add("done");
  stepVerify.classList.add("active");
  submit.textContent="Verify and connect";
  const password=document.getElementById("password");
  password.value=""; password.required=false; password.disabled=true;
  const code=document.getElementById("verification_code");
  code.required=true; code.focus();
}
function enterAttention(username, connectionId=""){
  currentUser=username;
  currentConnectionId=connectionId;
  credentialFields.classList.add("hidden");
  verifyBox.classList.add("hidden");
  attentionBox.classList.remove("hidden");
  submit.classList.add("hidden");
  stepAccount.classList.remove("active"); stepAccount.classList.add("done");
  stepVerify.classList.add("active");
  const password=document.getElementById("password"); password.value=""; password.required=false; password.disabled=true;
  const code=document.getElementById("verification_code"); code.value=""; code.required=false;
}
function showConnected(username, account, elapsed, connectionId=""){
  currentUser=username;
  currentConnectionId=connectionId;
  document.getElementById("connect").classList.add("hidden");
  document.getElementById("dashboard").classList.remove("hidden");
  document.getElementById("account").innerHTML='<span class="dot"></span>@'+(account.username||username);
  document.getElementById("dashStatus").className="status ok";
  document.getElementById("dashStatus").textContent="Connected. Session saved"+(elapsed ? " in "+(elapsed/1000).toFixed(1)+"s." : ".");
  document.getElementById("password").value="";
  document.getElementById("verification_code").value="";
  loadAccounts();
}
function accountRow(a){
  const when=a.connected_at ? new Date(a.connected_at*1000).toLocaleString() : "Saved session";
  const name=(a.username||"Instagram account").replace(/[<>&\"']/g,"");
  const state=a.state||"connected";
  const monitoring=a.monitoring||{};
  const monitored=Boolean(monitoring.direct_connected && monitoring.activity_healthy);
  const label=state==="connected" ? (monitored ? "Connected + monitored" : "Connected") : state==="attention_required" ? "Needs verification" : state==="reconnect_required" ? "Reconnect" : state==="temporarily_limited" ? "Temporarily paused" : "Check needed";
  const meta=(state==="connected" && monitored ? "Live DM + comment monitoring · " : "Session saved · ")+when;
  const connectionId=(a.connection_id||"").replace(/[^0-9a-f]/g,"");
  return '<div class="accountCard"><div><div class="accountName"><span class="dot"></span>@'+name+'</div><div class="accountMeta">'+meta+'</div></div><div><div class="badge">'+label+'</div><button class="accountAction secondary" type="button" data-user="'+name+'" data-connection="'+connectionId+'" onclick="resumeSaved(this.dataset.user,this.dataset.connection)">Open</button></div></div>';
}
async function loadAccounts(){
  try{
    const r=await fetch("/api/private/accounts"); const j=await r.json();
    const html=(j.accounts||[]).map(accountRow).join("");
    document.getElementById("connectedList").innerHTML=html;
    document.getElementById("dashboardAccounts").innerHTML=html;
    document.getElementById("savedSection").classList.toggle("hidden",!html);
  }catch(_e){}
}
function prepareReconnect(username){
  currentUser=username;
  document.getElementById("dashboard").classList.add("hidden");
  document.getElementById("connect").classList.remove("hidden");
  attentionBox.classList.add("hidden"); verifyBox.classList.add("hidden"); credentialFields.classList.remove("hidden"); submit.classList.remove("hidden");
  stepAccount.className="step active"; stepVerify.className="step";
  const user=document.getElementById("username"); user.value=username;
  const password=document.getElementById("password"); password.disabled=false; password.required=true; password.value=""; password.focus();
  document.getElementById("verification_code").required=false;
  submit.textContent="Reconnect";
  showStatus("The saved Instagram session has expired. Enter the password once to establish a new reusable session.","warn");
}
async function resumeSaved(username,connectionId){
  currentUser=username;
  currentConnectionId=connectionId;
  document.getElementById("dashboard").classList.add("hidden");
  document.getElementById("connect").classList.remove("hidden");
  showStatus("Checking the saved Instagram session…");
  try{
    const j=await postForm("/api/private/restore-saved",{connection_id:connectionId});
    if(j.status==="restored") showConnected(username,j.account,j.elapsed_ms,connectionId);
    else if(j.status==="attention_required") { enterAttention(username,connectionId); showStatus("Instagram needs a one-time verification in the official app or website. Complete it there, then check this same session again.","warn"); }
    else if(j.status==="login_required") prepareReconnect(username);
    else if(j.status==="temporarily_limited") showStatus("Instagram temporarily limited this account. Automation is paused; no repeated login will be attempted.","warn");
    else showStatus(j.message||"The saved session could not be checked.","err");
  }catch(e){showStatus(e.message,"err");}
  loadAccounts();
}
async function disconnectCurrent(){
  if((!currentUser && !currentConnectionId) || !confirm("Disconnect this Instagram account and delete its saved session?")) return;
  try{
    if(currentConnectionId) await postForm("/api/private/disconnect-saved",{connection_id:currentConnectionId});
    else await postForm("/api/private/disconnect",{username:currentUser});
    connectAnother();
    showStatus("Instagram account disconnected and saved session deleted.","ok");
    loadAccounts();
  }catch(e){
    const box=document.getElementById("dashStatus"); box.className="status err"; box.textContent=e.message;
  }
}
function connectAnother(){
  currentUser="";
  currentConnectionId="";
  document.getElementById("dashboard").classList.add("hidden");
  document.getElementById("connect").classList.remove("hidden");
  credentialFields.classList.remove("hidden"); verifyBox.classList.add("hidden"); attentionBox.classList.add("hidden"); submit.classList.remove("hidden");
  stepAccount.className="step active"; stepVerify.className="step";
  submit.textContent="Continue"; submit.disabled=false;
  statusBox.className="status hidden";
  const password=document.getElementById("password"); password.disabled=false; password.required=true;
  document.getElementById("verification_code").required=false;
  form.reset(); document.getElementById("username").focus(); loadAccounts();
}
form.addEventListener("submit", async e=>{
  e.preventDefault();
  submit.disabled=true;
  const username=document.getElementById("username").value.trim();
  const password=document.getElementById("password").value;
  const verification_code=document.getElementById("verification_code").value.trim();
  showStatus(verification_code ? "Verifying with Instagram…" : "Connecting securely to Instagram…");
  try{
    const j=verification_code ? await postForm("/api/private/verify",{username,verification_code}) : await postForm("/api/private/start",{username,password});
    if(j.status==="verification_required"){
      enterVerification();
      showStatus("Instagram asked you to confirm this sign-in. Enter the newest verification code to continue.","warn");
    } else if(j.status==="verification_code_rejected"){
      enterVerification();
      document.getElementById("verification_code").value="";
      showStatus("That code was not accepted. Enter the newest code from Instagram.","err");
    } else if(j.status==="attention_required" || j.status==="manual_verification_required"){
      enterAttention(username,j.connection_id||"");
      showStatus("Complete Instagram's verification in the official app or website. We will reuse this same saved session; no new login or code will be requested.","warn");
    } else if(j.status==="verification_continuation_required"){
      credentialFields.classList.add("hidden"); verifyBox.classList.add("hidden"); submit.classList.add("hidden");
      showStatus("The verification code was submitted once, but Instagram has not completed the sign-in. Do not request another code. Check the official Instagram app for any pending confirmation.","warn");
    } else if(j.status==="temporarily_limited"){
      showStatus("Instagram temporarily limited this account. Automation is paused; we will not repeat login or write actions until the account is healthy again.","warn");
    } else if(j.status==="session_check_failed"){
      showStatus("The saved session could not be checked safely, so no new password login was started. Try checking the saved session again before reconnecting.","warn");
    } else if(j.status==="login_continuation_unknown" || j.status==="post_login_validation_failed"){
      showStatus("Instagram could not finish this sign-in. Your saved accounts are unaffected; please try this account again.","err");
    } else if(j.status==="connected"){
      showConnected(username,j.account,j.elapsed_ms,j.connection_id||"");
    } else {
      showStatus("Instagram could not finish this sign-in. Please try again.","err");
    }
  }catch(err){ showStatus(err.message,"err"); }
  finally{submit.disabled=false;}
});
async function restoreCurrent(){
  if(currentConnectionId) return await postForm("/api/private/restore-saved",{connection_id:currentConnectionId});
  return await postForm("/api/private/restore",{username:currentUser});
}
async function readProfile(){
  const box=document.getElementById("dashStatus"); box.className="status"; box.textContent="Checking account…";
  try{
    const j=await restoreCurrent();
    if(j.status==="restored"){
      box.className="status ok"; box.textContent="Account is reachable as @"+j.account.username+".";
    } else if(j.status==="attention_required"){
      enterAttention(currentUser,currentConnectionId);
      showStatus("Instagram needs verification in the official app or website. Complete it there, then check this same session again.","warn");
    } else if(j.status==="login_required"){
      prepareReconnect(currentUser);
    } else if(j.status==="temporarily_limited"){
      box.className="status warn"; box.textContent="Instagram temporarily limited this account. Automation remains paused.";
    } else {
      box.className="status err"; box.textContent=j.message||"The account could not be checked safely.";
    }
    loadAccounts();
  }catch(e){box.className="status err"; box.textContent=e.message;}
}
async function restoreSession(){
  const box=document.getElementById("dashStatus"); box.className="status"; box.textContent="Checking saved session…";
  try{
    const j=await restoreCurrent();
    if(j.status==="restored"){
      box.className="status ok"; box.textContent="Saved session is healthy ("+(j.elapsed_ms/1000).toFixed(1)+"s).";
    } else if(j.status==="attention_required"){
      enterAttention(currentUser,currentConnectionId);
      showStatus("Instagram needs verification in the official app or website. Complete it there, then check this same session again.","warn");
    } else if(j.status==="login_required"){
      prepareReconnect(currentUser);
    } else if(j.status==="temporarily_limited"){
      box.className="status warn"; box.textContent="Instagram temporarily limited this account. Automation remains paused.";
    } else {
      box.className="status err"; box.textContent=j.message||"The saved session could not be checked.";
    }
    loadAccounts();
  } catch(e){box.className="status err"; box.textContent=e.message;}
}
attentionCheck.addEventListener("click",async()=>{
  attentionCheck.disabled=true;
  showStatus("Checking the saved session…");
  try{
    const j=await restoreCurrent();
    if(j.status==="restored") showConnected(currentUser,j.account,j.elapsed_ms,currentConnectionId||j.connection_id||"");
    else if(j.status==="attention_required") showStatus("Instagram verification is still pending. Finish it in the official Instagram app or website, then check again.","warn");
    else if(j.status==="login_required") prepareReconnect(currentUser);
    else if(j.status==="temporarily_limited") showStatus("Instagram temporarily limited this account. Automation remains paused.","warn");
    else showStatus(j.message||"The saved session could not be checked.","err");
  }catch(e){showStatus(e.message,"err");}
  finally{attentionCheck.disabled=false;}
});
loadAccounts();
</script>
</body></html>"""
