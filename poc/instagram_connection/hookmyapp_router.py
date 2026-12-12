from __future__ import annotations

import asyncio
import hashlib
import hmac
import json
import os
import subprocess
import time
from pathlib import Path
from typing import Any
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import Request as UrlRequest, urlopen

from fastapi import APIRouter, HTTPException, Request
from fastapi.responses import HTMLResponse, RedirectResponse

from secure_state import SecretBox


BASE = Path(__file__).resolve().parent
STATE = BASE / ".state"
HMA_STATE = STATE / "hookmyapp"
HMA_STATE.mkdir(parents=True, exist_ok=True, mode=0o700)

PUBLIC_BASE = os.getenv(
    "HOOKMYAPP_PUBLIC_BASE",
    os.getenv("MODE_B_PUBLIC_BASE", "https://insta-test.7x0.ir"),
).rstrip("/")
_public_parts = urlsplit(PUBLIC_BASE)
PUBLIC_ORIGIN = f"{_public_parts.scheme}://{_public_parts.netloc}"
API_BASE = "https://api.hookmyapp.com"

SLOT_EXTERNAL_IDS = {
    "a": "ig-viability-a",
    "b": "ig-viability-b",
}

router = APIRouter(prefix="/hookmyapp", tags=["hookmyapp-test-harness"])
SECRET_BOX = SecretBox(STATE)


def _safe_cli_error(stderr: str) -> str:
    try:
        payload = json.loads(stderr)
        err = payload.get("error") if isinstance(payload, dict) else None
        if isinstance(err, dict):
            code = str(err.get("code") or "CLI_ERROR")
            message = str(err.get("message") or "HookMyApp CLI request failed")
            return f"{code}: {message}"
    except Exception:
        pass
    return "HookMyApp CLI request failed"


def _run_cli_json(args: list[str], *, workspace: str | None = None) -> Any:
    cmd = ["hookmyapp"]
    if workspace:
        cmd += ["--workspace", workspace]
    cmd += args
    result = subprocess.run(
        cmd,
        capture_output=True,
        text=True,
        timeout=30,
        check=False,
    )
    if result.returncode != 0:
        raise RuntimeError(_safe_cli_error(result.stderr))
    try:
        return json.loads(result.stdout)
    except json.JSONDecodeError as exc:
        raise RuntimeError("HookMyApp CLI returned invalid JSON") from exc


async def cli_json(args: list[str], *, workspace: str | None = None) -> Any:
    return await asyncio.to_thread(_run_cli_json, args, workspace=workspace)


def _customer_list(payload: Any) -> list[dict[str, Any]]:
    if isinstance(payload, list):
        return [x for x in payload if isinstance(x, dict)]
    if isinstance(payload, dict) and isinstance(payload.get("customers"), list):
        return [x for x in payload["customers"] if isinstance(x, dict)]
    return []


def _channel_list(payload: Any) -> list[dict[str, Any]]:
    if isinstance(payload, list):
        return [x for x in payload if isinstance(x, dict)]
    if isinstance(payload, dict) and isinstance(payload.get("channels"), list):
        return [x for x in payload["channels"] if isinstance(x, dict)]
    return []


async def resolve_customer(slot: str) -> dict[str, Any]:
    slot = slot.lower()
    external_id = SLOT_EXTERNAL_IDS.get(slot)
    if not external_id:
        raise HTTPException(status_code=404, detail="Unknown test customer slot")
    customers = _customer_list(await cli_json(["customers", "list", "--json"]))
    for customer in customers:
        if customer.get("externalId") == external_id:
            return customer
    raise HTTPException(status_code=404, detail=f"HookMyApp customer slot {slot.upper()} is missing")


def _safe_channel(channel: dict[str, Any]) -> dict[str, Any]:
    return {
        "id": channel.get("id") or channel.get("publicId"),
        "type": channel.get("type") or channel.get("channelType"),
        "metaConnected": bool(channel.get("metaConnected")),
        "forwardingEnabled": bool(channel.get("forwardingEnabled")),
        "enabled": channel.get("enabled"),
        "status": channel.get("status"),
    }


def _safe_billing(payload: Any) -> dict[str, Any]:
    if not isinstance(payload, dict):
        return {}
    subscription = payload.get("subscription") if isinstance(payload.get("subscription"), dict) else {}
    usage = payload.get("usage") if isinstance(payload.get("usage"), dict) else {}
    trial = payload.get("trial") if isinstance(payload.get("trial"), dict) else {}
    return {
        "plan": payload.get("plan") or subscription.get("plan"),
        "actionsUsed": payload.get("actionsUsed", subscription.get("actionsUsed")),
        "actionsQuota": payload.get("actionsQuota", subscription.get("actionsQuota")),
        "usageUnit": subscription.get("usageUnit") or usage.get("usageUnit"),
        "usagePercent": usage.get("percentage"),
        "overflowMode": subscription.get("overflowMode") or usage.get("overflowMode"),
        "trialDaysLeft": trial.get("daysLeft"),
    }


def _safe_tickets(payload: Any) -> list[dict[str, Any]]:
    if isinstance(payload, list):
        rows = payload
    elif isinstance(payload, dict) and isinstance(payload.get("tickets"), list):
        rows = payload["tickets"]
    else:
        rows = []
    return [
        {
            "id": row.get("id"),
            "subject": row.get("subject"),
            "status": row.get("status"),
        }
        for row in rows
        if isinstance(row, dict)
    ]


def _api_key() -> str:
    key = os.getenv("HOOKMYAPP_API_KEY", "").strip()
    if not key:
        raise HTTPException(
            status_code=503,
            detail="HookMyApp REST credential is not configured on the server yet.",
        )
    return key


def _api_json_sync(method: str, path: str, payload: dict[str, Any] | None = None) -> Any:
    key = _api_key()
    data = None if payload is None else json.dumps(payload).encode("utf-8")
    req = UrlRequest(
        f"{API_BASE}{path}",
        data=data,
        method=method,
        headers={
            "Authorization": f"Bearer {key}",
            "Accept": "application/json",
            "Content-Type": "application/json",
            "User-Agent": "Vitreum-HookMyApp-Test-Harness/1.0",
        },
    )
    try:
        with urlopen(req, timeout=30) as response:
            body = response.read()
    except HTTPError as exc:
        body = exc.read()
        try:
            parsed = json.loads(body)
            err = parsed.get("error") if isinstance(parsed, dict) else None
            if isinstance(err, dict):
                raise HTTPException(
                    status_code=exc.code,
                    detail={
                        "code": err.get("code"),
                        "message": err.get("message") or "HookMyApp API request failed",
                    },
                )
        except HTTPException:
            raise
        except Exception:
            pass
        raise HTTPException(status_code=502, detail="HookMyApp API request failed")
    except URLError as exc:
        raise HTTPException(status_code=502, detail="HookMyApp API is unreachable") from exc

    if not body:
        return {}
    try:
        return json.loads(body)
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=502, detail="HookMyApp API returned invalid JSON") from exc


async def api_json(method: str, path: str, payload: dict[str, Any] | None = None) -> Any:
    return await asyncio.to_thread(_api_json_sync, method, path, payload)


def _slot_state_path(slot: str) -> Path:
    return HMA_STATE / f"connect-{slot}.enc"


def _event_state_path(slot: str) -> Path:
    return HMA_STATE / f"events-{slot}.enc"


def _save_connect_state(slot: str, data: dict[str, Any]) -> None:
    SECRET_BOX.write_json(_slot_state_path(slot), data)


def _load_connect_state(slot: str) -> dict[str, Any]:
    path = _slot_state_path(slot)
    if not path.exists():
        return {}
    try:
        value = SECRET_BOX.read_json(path)
        return value if isinstance(value, dict) else {}
    except Exception:
        return {}


def _save_event_state(slot: str, kind: str, payload: dict[str, Any]) -> None:
    existing: dict[str, Any] = {}
    path = _event_state_path(slot)
    if path.exists():
        try:
            loaded = SECRET_BOX.read_json(path)
            if isinstance(loaded, dict):
                existing = loaded
        except Exception:
            existing = {}
    existing[kind] = {
        "receivedAt": int(time.time()),
        **payload,
    }
    SECRET_BOX.write_json(path, existing)


def _load_event_state(slot: str) -> dict[str, Any]:
    path = _event_state_path(slot)
    if not path.exists():
        return {}
    try:
        loaded = SECRET_BOX.read_json(path)
        return loaded if isinstance(loaded, dict) else {}
    except Exception:
        return {}


def _verify_signature(raw: bytes, signature: str | None, secret: str) -> bool:
    if not signature or not secret:
        return False
    expected = "sha256=" + hmac.new(secret.encode("utf-8"), raw, hashlib.sha256).hexdigest()
    return hmac.compare_digest(expected, signature)


@router.get("", response_class=HTMLResponse)
@router.get("/", response_class=HTMLResponse)
async def dashboard():
    return HTML


@router.get("/api/summary")
async def summary():
    customer_payload, billing_payload, support_payload = await asyncio.gather(
        cli_json(["customers", "list", "--json"]),
        cli_json(["billing", "status", "--json"]),
        cli_json(["support", "list", "--json"]),
    )
    customers = _customer_list(customer_payload)
    by_external = {str(c.get("externalId")): c for c in customers if c.get("externalId")}

    slot_inputs: list[tuple[str, str, dict[str, Any] | None]] = [
        (slot, external_id, by_external.get(external_id))
        for slot, external_id in SLOT_EXTERNAL_IDS.items()
    ]
    channel_jobs = [
        cli_json(["channels", "list", "--json"], workspace=str(customer.get("id") or ""))
        for _slot, _external_id, customer in slot_inputs
        if customer
    ]
    channel_results = iter(await asyncio.gather(*channel_jobs)) if channel_jobs else iter(())

    slots: list[dict[str, Any]] = []
    for slot, external_id, customer in slot_inputs:
        if not customer:
            slots.append({
                "slot": slot,
                "externalId": external_id,
                "missing": True,
                "channels": [],
            })
            continue
        workspace_id = str(customer.get("id") or "")
        channels = _channel_list(next(channel_results))
        slots.append({
            "slot": slot,
            "externalId": external_id,
            "workspaceId": workspace_id,
            "name": customer.get("name"),
            "missing": False,
            "channels": [_safe_channel(c) for c in channels],
            "events": _load_event_state(slot),
        })

    return {
        "publicBase": PUBLIC_BASE,
        "restConfigured": bool(os.getenv("HOOKMYAPP_API_KEY", "").strip()),
        "mutationsEnabled": os.getenv("HOOKMYAPP_ENABLE_MUTATIONS", "").strip() == "1",
        "slots": slots,
        "billing": _safe_billing(billing_payload),
        "support": _safe_tickets(support_payload),
    }


@router.post("/api/connect/{slot}")
async def connect(slot: str):
    if os.getenv("HOOKMYAPP_ENABLE_MUTATIONS", "").strip() != "1":
        raise HTTPException(status_code=503, detail="HookMyApp harness mutations are disabled on this server.")
    slot = slot.lower()
    customer = await resolve_customer(slot)
    workspace_id = str(customer.get("id") or "")
    external_id = str(customer.get("externalId") or SLOT_EXTERNAL_IDS[slot])
    label = f"Vitreum Instagram {slot.upper()}"

    payload = {
        "channelType": "instagram",
        "label": label,
        "targetWorkspaceId": workspace_id,
        "externalId": external_id,
        "connectedNotificationUrl": f"{PUBLIC_BASE}/hookmyapp/connection-event/{slot}",
        "successRedirectUrl": f"{PUBLIC_BASE}/hookmyapp/callback/success/{slot}",
        "failureRedirectUrl": f"{PUBLIC_BASE}/hookmyapp/callback/failure/{slot}",
    }
    created = await api_json("POST", "/org/onboarding-links", payload)
    if not isinstance(created, dict) or not created.get("url"):
        raise HTTPException(status_code=502, detail="HookMyApp did not return an onboarding URL")

    _save_connect_state(
        slot,
        {
            "createdAt": int(time.time()),
            "publicId": created.get("publicId"),
            "workspaceId": workspace_id,
            "externalId": external_id,
            "notificationSigningSecret": created.get("notificationSigningSecret"),
        },
    )
    return {"launchUrl": str(created["url"])}


@router.get("/callback/success/{slot}", response_class=HTMLResponse)
async def callback_success(slot: str):
    slot = slot.lower()
    customer = await resolve_customer(slot)
    workspace_id = str(customer.get("id") or "")
    channels = _channel_list(
        await cli_json(["channels", "list", "--json"], workspace=workspace_id)
    )
    healthy = any(
        (c.get("type") == "instagram" or c.get("channelType") == "instagram")
        and bool(c.get("metaConnected"))
        for c in channels
    )
    if not healthy:
        raise HTTPException(
            status_code=409,
            detail="Browser returned successfully but backend channel verification is not healthy yet.",
        )
    _save_event_state(slot, "connection", {"status": "verified_connected"})
    return HTMLResponse(_callback_html(slot, "completed", "Instagram connected"))


@router.get("/callback/failure/{slot}", response_class=HTMLResponse)
async def callback_failure(slot: str, reason: str | None = None):
    slot = slot.lower()
    safe_reason = reason if reason in {
        "customer_cancelled",
        "permission_denied",
        "already_connected",
        "no_number_available",
        "link_inactive",
        "temporary_failure",
        "service_error",
    } else "connection_failed"
    _save_event_state(slot, "connection", {"status": "failed", "reason": safe_reason})
    return HTMLResponse(_callback_html(slot, "failed", safe_reason.replace("_", " ").title()))


@router.post("/connection-event/{slot}")
async def connection_event(slot: str, request: Request):
    slot = slot.lower()
    if slot not in SLOT_EXTERNAL_IDS:
        raise HTTPException(status_code=404, detail="Unknown test customer slot")
    state = _load_connect_state(slot)
    secret = str(state.get("notificationSigningSecret") or "")
    raw = await request.body()
    signature = request.headers.get("x-hookmyapp-signature-256")
    if not _verify_signature(raw, signature, secret):
        raise HTTPException(status_code=401, detail="Invalid HookMyApp connection-event signature")
    try:
        payload = json.loads(raw)
    except json.JSONDecodeError:
        raise HTTPException(status_code=400, detail="Invalid JSON")
    event_type = str(payload.get("type") or payload.get("event") or "connection.event")
    _save_event_state(slot, "connectionNotification", {"type": event_type})
    return {"ok": True}


@router.post("/webhook/{slot}")
async def inbound_webhook(slot: str, request: Request):
    slot = slot.lower()
    if slot not in SLOT_EXTERNAL_IDS:
        raise HTTPException(status_code=404, detail="Unknown test customer slot")
    secret = os.getenv(f"HOOKMYAPP_WEBHOOK_HMAC_{slot.upper()}", "").strip()
    if not secret:
        raise HTTPException(
            status_code=503,
            detail="This test receiver is scaffolded but its channel/event-subscription HMAC is not configured.",
        )
    raw = await request.body()
    signature = request.headers.get("x-hookmyapp-signature-256")
    if not _verify_signature(raw, signature, secret):
        raise HTTPException(status_code=401, detail="Invalid HookMyApp webhook signature")
    try:
        payload = json.loads(raw)
    except json.JSONDecodeError:
        raise HTTPException(status_code=400, detail="Invalid JSON")

    event_id = payload.get("id") or payload.get("eventId")
    event_type = payload.get("type") or payload.get("event")
    _save_event_state(
        slot,
        "inbound",
        {
            "eventId": event_id,
            "type": event_type,
        },
    )
    return {"ok": True}


def _callback_html(slot: str, status: str, message: str) -> str:
    payload = json.dumps({
        "type": "vitreum:instagram-connect",
        "slot": slot,
        "status": status,
    })
    origin = json.dumps(PUBLIC_ORIGIN)
    message_text = json.dumps(message)
    return f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Instagram connection</title>
<style>
body{{margin:0;font-family:Inter,system-ui,sans-serif;background:#f5f6f8;color:#17181c;display:grid;place-items:center;min-height:100vh}}
.card{{width:min(420px,calc(100% - 32px));background:#fff;border:1px solid #e4e6ea;border-radius:18px;padding:28px;box-shadow:0 18px 50px rgba(18,24,40,.08);text-align:center}}
.badge{{display:inline-block;padding:6px 10px;border-radius:999px;background:#edf7f0;color:#315d40;font-size:12px;font-weight:700}}
h1{{font-size:24px;margin:18px 0 8px}}p{{color:#666a73;line-height:1.5}}
</style>
</head>
<body>
<div class="card"><div class="badge">Vitreum</div><h1 id="title"></h1><p>This window will close automatically.</p></div>
<script>
document.getElementById("title").textContent={message_text};
try {{
  if (window.opener) window.opener.postMessage({payload}, {origin});
}} catch (_) {{}}
setTimeout(() => window.close(), 650);
</script>
</body>
</html>"""


HTML = r"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<link rel="icon" href="data:,">
<title>Vitreum · Instagram integration</title>
<style>
:root{font-family:Inter,ui-sans-serif,system-ui,-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif;color:#17181c;background:#f4f5f7}
*{box-sizing:border-box}body{margin:0;min-height:100vh;padding:28px 16px;background:linear-gradient(180deg,#f7f8fa 0,#f2f3f5 100%)}
.shell{width:min(760px,100%);margin:0 auto}.card{background:#fff;border:1px solid #e3e5e8;border-radius:20px;padding:30px;box-shadow:0 18px 50px rgba(18,24,40,.07)}
.brand{display:flex;align-items:center;justify-content:space-between;gap:14px;margin-bottom:24px}.brandmark{display:flex;align-items:center;gap:11px;font-weight:750}.mark{width:34px;height:34px;border-radius:10px;background:linear-gradient(145deg,#5b5bd6,#9b51e0 55%,#e24a8d);display:grid;place-items:center;color:#fff;font-size:17px}.badge{font-size:12px;font-weight:650;color:#3f634d;background:#edf7f0;border:1px solid #d8eadc;padding:6px 9px;border-radius:999px}
h1{font-size:29px;letter-spacing:-.02em;margin:0 0 9px}.sub{color:#666a73;margin:0 0 22px;line-height:1.55;font-size:14.5px}.grid{display:grid;grid-template-columns:1fr 1fr;gap:12px}.tenant{border:1px solid #e5e7ea;border-radius:15px;padding:16px}.tenant h2{font-size:16px;margin:0 0 5px}.meta{font-size:12.5px;color:#7b8088;line-height:1.5}.status{margin-top:12px;padding:11px 12px;border-radius:10px;background:#f5f6f7;border:1px solid #e8e9ec;font-size:13px}.ok{background:#eef8f1;border-color:#d8eadf;color:#315d40}.warn{background:#fff8e8;border-color:#f1e2b9;color:#6d5b25}.err{background:#fff1f1;border-color:#f0d4d4;color:#7a3838}
button{width:100%;border:0;border-radius:11px;padding:12px 15px;font-weight:720;font-size:14px;cursor:pointer;margin-top:14px;background:#1f2329;color:#fff}button:hover{background:#15181d}button.secondary{background:#f1f2f4;color:#252930;border:1px solid #e2e4e8}.section{margin-top:22px;padding-top:20px;border-top:1px solid #eceef0}.sectionTitle{font-size:13px;font-weight:750;color:#555a63;margin:0 0 10px;text-transform:uppercase;letter-spacing:.05em}.kv{display:grid;grid-template-columns:repeat(4,1fr);gap:8px}.k{background:#f7f8f9;border-radius:11px;padding:11px}.k b{display:block;font-size:16px}.k span{font-size:11.5px;color:#7b8088}.small{font-size:12px;color:#7b8088;line-height:1.5}.dot{width:9px;height:9px;border-radius:50%;display:inline-block;margin-right:7px;background:#35a45b}.dot.bad{background:#d09232}
@media(max-width:620px){.grid{grid-template-columns:1fr}.kv{grid-template-columns:1fr 1fr}.card{padding:22px 18px}h1{font-size:25px}}
</style>
</head>
<body>
<div class="shell"><div class="card">
  <div class="brand"><div class="brandmark"><div class="mark">V</div><span>Vitreum · Instagram</span></div><div id="restBadge" class="badge">Loading</div></div>
  <h1>Instagram integration test</h1>
  <p class="sub">Permanent pre-purchase harness for customer onboarding, channel health, event delivery and Action economics. Instagram credentials are never collected by this page.</p>
  <div id="tenants" class="grid"></div>
  <div class="section">
    <div class="sectionTitle">Action usage</div>
    <div id="billing" class="kv"></div>
  </div>
  <div class="section">
    <div class="sectionTitle">Vendor support</div>
    <div id="support" class="small">Loading…</div>
  </div>
  <div class="section">
    <button class="secondary" onclick="load()">Refresh health and usage</button>
    <div id="globalStatus" class="status">Loading current HookMyApp state…</div>
  </div>
</div></div>
<script>
const origin=window.location.origin;
function esc(v){return String(v??"").replace(/[&<>"']/g,c=>({"&":"&amp;","<":"&lt;",">":"&gt;","\"":"&quot;","'":"&#39;"}[c]));}
function tenantCard(t,restConfigured){
  const ch=(t.channels||[])[0];
  const healthy=Boolean(ch&&ch.metaConnected&&ch.forwardingEnabled);
  const event=t.events||{};
  const last=event.connectionNotification||event.connection||event.inbound||null;
  const lastText=last ? (last.type||last.status||"event")+" · "+new Date((last.receivedAt||0)*1000).toLocaleString() : "No new harness event recorded";
  return '<div class="tenant"><h2>Customer '+esc((t.slot||"").toUpperCase())+'</h2>'+
    '<div class="meta">'+esc(t.name||t.externalId||"Missing customer")+'<br>'+esc(t.workspaceId||"")+'</div>'+
    '<div class="status '+(healthy?"ok":"warn")+'"><span class="dot '+(healthy?"":"bad")+'"></span>'+(healthy?"Connected + forwarding":"Connection needs review")+'</div>'+
    '<div class="meta" style="margin-top:10px">'+esc(lastText)+'</div>'+
    '<button '+((restConfigured&&window.__hmaMutations)?"":"disabled")+' onclick="connectSlot(\''+esc(t.slot)+'\')">Connect Instagram</button>'+
    (!restConfigured?'<div class="meta" style="margin-top:8px">Server-side REST credential not configured yet.</div>':(!window.__hmaMutations?'<div class="meta" style="margin-top:8px">Mutation gate is off; health view is read-only.</div>':''))+
  '</div>';
}
async function connectSlot(slot){
  const w=window.open('about:blank','vitreumInstagram','popup,width=560,height=760');
  try{
    const r=await fetch('/hookmyapp/api/connect/'+encodeURIComponent(slot),{method:'POST',headers:{'Content-Type':'application/json'}});
    const j=await r.json();
    if(!r.ok) throw new Error(typeof j.detail==='string'?j.detail:(j.detail?.message||'Unable to start Instagram connection'));
    if(w) w.location.href=j.launchUrl; else window.location.href=j.launchUrl;
  }catch(e){
    if(w) w.close();
    const box=document.getElementById('globalStatus'); box.className='status err'; box.textContent=e.message;
  }
}
async function load(){
  const box=document.getElementById('globalStatus');
  box.className='status'; box.textContent='Refreshing…';
  try{
    const r=await fetch('/hookmyapp/api/summary',{cache:'no-store'});
    const j=await r.json();
    if(!r.ok) throw new Error(j.detail||'Unable to read HookMyApp state');
    window.__hmaMutations=Boolean(j.mutationsEnabled);
    document.getElementById('restBadge').textContent=j.restConfigured?(j.mutationsEnabled?'REST + test writes ready':'REST ready · read-only'):'REST key needed';
    document.getElementById('tenants').innerHTML=(j.slots||[]).map(t=>tenantCard(t,j.restConfigured)).join('');
    const b=j.billing||{};
    document.getElementById('billing').innerHTML=
      '<div class="k"><b>'+esc(b.plan||'—')+'</b><span>Plan</span></div>'+
      '<div class="k"><b>'+esc(b.actionsUsed??'—')+'</b><span>Actions used</span></div>'+
      '<div class="k"><b>'+esc(b.actionsQuota??'—')+'</b><span>Action quota</span></div>'+
      '<div class="k"><b>'+esc(b.usagePercent??'—')+'</b><span>Usage %</span></div>';
    const tickets=j.support||[];
    document.getElementById('support').innerHTML=tickets.length?tickets.map(t=>'• '+esc(t.subject)+' — '+esc(t.status)).join('<br>'):'No recent tickets.';
    box.className='status ok'; box.textContent='HookMyApp state refreshed.';
  }catch(e){
    box.className='status err'; box.textContent=e.message;
  }
}
window.addEventListener('message',ev=>{
  if(ev.origin!==origin||!ev.data||ev.data.type!=='vitreum:instagram-connect') return;
  load();
});
load();
</script>
</body>
</html>"""
