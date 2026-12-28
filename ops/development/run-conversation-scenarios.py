#!/usr/bin/env python3
"""Run real-provider internal conversation scenarios against the managed local loop.

This helper uses only the DEV-only internal simulation endpoint and the normal
authenticated product API. It never contacts Instagram or Zernio and never
prints session cookies or provider credentials.
"""
import argparse
import base64
import json
import math
import struct
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid
from datetime import datetime, timezone
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_FIXTURE = REPO_ROOT / "backend/tests/Vitreum.Social.Tests/Fixtures/vitreum_1-salon.json"
DEFAULT_MEDIA_DIR = Path("/var/lib/developer/instance/implementations/knowledge-base-dm-comments/samples/dm/screenshots")
DEFAULT_COMMENTS = Path("/var/lib/developer/instance/implementations/knowledge-base-dm-comments/samples/comments/comments-clean.json")
DEFAULT_REPORT = Path("/tmp/vitreum-scenario-report.json")
HTTP_TIMEOUT_SECONDS = 420


class ScenarioError(Exception):
    pass


def find_cookie(value):
    if isinstance(value, str):
        return value
    if isinstance(value, list):
        for cookie in value:
            if isinstance(cookie, dict) and cookie.get("name") == "vitreum_session":
                token = cookie.get("value")
                if isinstance(token, str) and token.strip():
                    return token
        return None
    if isinstance(value, dict):
        cookies = value.get("cookies")
        if isinstance(cookies, list):
            token = find_cookie(cookies)
            if token:
                return token
        for key in ("vitreum_session", "session", "token"):
            token = value.get(key)
            if isinstance(token, str) and token.strip():
                return token
    return None


def read_session_token(path: Path) -> str:
    try:
        raw = path.read_text(encoding="utf-8").strip()
    except OSError as exc:
        raise ScenarioError(f"cannot read session file: {path}") from exc
    if not raw:
        raise ScenarioError("session file is empty")
    try:
        parsed = json.loads(raw)
    except json.JSONDecodeError:
        token = raw
    else:
        token = find_cookie(parsed)
    if not isinstance(token, str) or not token.strip():
        raise ScenarioError("session file does not contain a vitreum_session cookie or raw token")
    token = token.strip()
    if any(character in token for character in "\r\n; "):
        raise ScenarioError("session token is malformed")
    return token


class ApiError(Exception):
    def __init__(self, status: int, code, message: str):
        super().__init__(f"HTTP {status}: {code or message}")
        self.status = status
        self.code = code
        self.message = message


class ApiClient:
    def __init__(self, base_url: str, token: str):
        self.base_url = base_url.rstrip("/")
        self.token = token
        self.opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))

    def request_json(self, method: str, path: str, *, json_body=None, form_fields=None, images=None):
        headers = {
            "Accept": "application/json",
            "Cookie": f"vitreum_session={self.token}",
            "Origin": self.base_url,
            "Sec-Fetch-Site": "same-origin",
        }
        data = None
        if json_body is not None:
            data = json.dumps(json_body, ensure_ascii=False).encode("utf-8")
            headers["Content-Type"] = "application/json"
        elif form_fields is not None or images:
            boundary = f"----vitreum-scenarios-{uuid.uuid4().hex}"
            parts = []
            for name, value in (form_fields or {}).items():
                parts.append(
                    f"--{boundary}\r\n"
                    f'Content-Disposition: form-data; name="{name}"\r\n\r\n'
                    f"{value}\r\n".encode("utf-8")
                )
            for index, (filename, content_type, payload) in enumerate(images or []):
                parts.append(
                    f"--{boundary}\r\n"
                    f'Content-Disposition: form-data; name="images"; filename="{filename or f"image-{index}.jpg"}"\r\n'
                    f"Content-Type: {content_type or 'application/octet-stream'}\r\n\r\n".encode("utf-8")
                )
                parts.append(payload)
                parts.append(b"\r\n")
            parts.append(f"--{boundary}--\r\n".encode("utf-8"))
            data = b"".join(parts)
            headers["Content-Type"] = f"multipart/form-data; boundary={boundary}"
        request = urllib.request.Request(
            f"{self.base_url}{path}",
            data=data,
            method=method,
            headers=headers,
        )
        try:
            with self.opener.open(request, timeout=HTTP_TIMEOUT_SECONDS) as response:
                body = response.read()
        except urllib.error.HTTPError as exc:
            raw = exc.read(16384)
            code = None
            message = ""
            try:
                payload = json.loads(raw)
                error = payload.get("error")
                if isinstance(error, dict):
                    code = error.get("code")
                    message = str(error.get("message") or "")
                else:
                    code = payload.get("code")
                    message = str(payload.get("message") or "")
            except Exception:
                message = raw[:300].decode("utf-8", "replace")
            raise ApiError(exc.code, code, message) from None
        except urllib.error.URLError as exc:
            raise ScenarioError(f"{method} {path} failed: {exc.reason}") from None
        if not body:
            return {}
        try:
            return json.loads(body)
        except json.JSONDecodeError:
            raise ScenarioError(f"{method} {path} returned invalid JSON") from None


def synthetic_wav() -> bytes:
    sample_rate = 16000
    duration_seconds = 0.75
    sample_count = int(sample_rate * duration_seconds)
    samples = bytearray()
    for index in range(sample_count):
        envelope = min(1.0, index / 800.0, (sample_count - index) / 800.0)
        value = int(10000 * envelope * math.sin(2.0 * math.pi * 440.0 * index / sample_rate))
        samples.extend(struct.pack("<h", value))
    data_size = len(samples)
    return (
        b"RIFF"
        + struct.pack("<I", 36 + data_size)
        + b"WAVEfmt "
        + struct.pack("<IHHIIHH", 16, 1, 1, sample_rate, sample_rate * 2, 2, 16)
        + b"data"
        + struct.pack("<I", data_size)
        + bytes(samples)
    )


def check(condition: bool, label: str, checks: list):
    checks.append({"check": label, "passed": bool(condition)})


def response_text(response) -> str:
    return str(response.get("replyText") or "").strip()


def contains_any(text: str, values) -> bool:
    lowered = text.lower()
    return any(value.lower() in lowered for value in values)


def usage_summary(response):
    rows = response.get("aiUsage") or []
    normalized = []
    totals = {
        "providerInputTokens": 0,
        "providerOutputTokens": 0,
        "providerReasoningTokens": 0,
        "vstInputUnits": 0,
        "vstOutputUnits": 0,
    }
    providers = set()
    for row in rows:
        item = {
            "flow": row.get("flow"),
            "provider": row.get("provider"),
            "providerModel": row.get("providerModel"),
            "status": row.get("status"),
            "providerInputTokens": row.get("providerInputTokens"),
            "providerOutputTokens": row.get("providerOutputTokens"),
            "providerReasoningTokens": row.get("providerReasoningTokens"),
            "vstInputUnits": row.get("vstInputUnits"),
            "vstOutputUnits": row.get("vstOutputUnits"),
            "failureCode": row.get("failureCode"),
        }
        normalized.append(item)
        if item["provider"]:
            providers.add(item["provider"])
        for key in totals:
            totals[key] += int(item.get(key) or 0)
    return {"rows": normalized, "totals": totals, "providers": sorted(providers)}


def apply_personalization(client: ApiClient, fixture) -> dict:
    personalization = fixture.get("personalization")
    if not isinstance(personalization, dict):
        raise ScenarioError("fixture is missing personalization")
    return client.request_json("PATCH", "/api/personalization", json_body=personalization)


def list_kb_items(client: ApiClient):
    payload = client.request_json("GET", "/api/business-memory/items")
    return payload.get("items") or []


def kb_conversation(client: ApiClient):
    payload = client.request_json("GET", "/api/business-memory/conversation")
    head = payload.get("head")
    if not isinstance(head, int):
        raise ScenarioError("KB conversation head is unavailable")
    return payload


def send_kb_message(client: ApiClient, head: int, text: str, images=None):
    fields = {
        "clientMessageId": str(uuid.uuid4()),
        "observedHead": str(head),
    }
    if text is not None:
        fields["text"] = text
    result = client.request_json(
        "POST",
        "/api/business-memory/conversation/messages",
        form_fields=fields,
        images=images,
    )
    return result


def inbound_payload(*, run_id: str, channel: str, conversation_id: str, contact_id: str, messages,
                    post_id=None, source_post_text=None, fail_send_with=None, fail_send_detail=None):
    return {
        "mode": "inbound",
        "channel": channel,
        "providerConversationId": conversation_id,
        "contactId": contact_id,
        "messages": messages,
        "postId": post_id,
        "sourcePostText": source_post_text,
        "failSendWith": fail_send_with,
        "failSendDetail": fail_send_detail,
    }


def message(provider_message_id: str, text: str, media=None, parent_provider_message_id=None):
    return {
        "providerMessageId": provider_message_id,
        "text": text,
        "media": media or [],
        "parentProviderMessageId": parent_provider_message_id,
    }


def media_image(payload: bytes, content_type="image/jpeg"):
    return {
        "kind": "image",
        "contentType": content_type,
        "base64": base64.b64encode(payload).decode("ascii"),
        "unavailableReason": None,
    }


def summary_response(name: str, response: dict):
    usage = usage_summary(response)
    return {
        "name": name,
        "state": response.get("state"),
        "sent": response.get("sent"),
        "automationMode": response.get("automationMode"),
        "automationBlocked": response.get("automationBlocked"),
        "handoffState": response.get("handoffState"),
        "handoffReason": response.get("handoffReason"),
        "replyText": response_text(response),
        "outboundCount": len(response.get("outbound") or []),
        "outbound": response.get("outbound") or [],
        "messages": response.get("messages") or [],
        "durationMs": response.get("durationMs"),
        "aiUsage": usage["rows"],
        "usageTotals": usage["totals"],
        "providers": usage["providers"],
        "dbConversationId": response.get("dbConversationId"),
        "providerConversationId": response.get("providerConversationId"),
        "contactId": response.get("contactId"),
        "channel": response.get("channel"),
        "revision": response.get("revision"),
    }


ONLY_SCENARIOS: set[str] | None = None


def run_scenario(report, name: str, fn):
    if ONLY_SCENARIOS is not None and name not in ONLY_SCENARIOS:
        return {"name": name, "skipped": True}
    started = time.monotonic()
    record = {"name": name, "startedAt": datetime.now(timezone.utc).isoformat()}
    try:
        result = fn()
        record.update(result)
        record["ok"] = all(item.get("passed") for item in record.get("checks") or [])
    except ApiError as exc:
        record["ok"] = False
        record["error"] = {"status": exc.status, "code": exc.code, "message": exc.message}
        record["checks"] = record.get("checks") or []
    except Exception as exc:
        record["ok"] = False
        record["error"] = {"type": type(exc).__name__, "message": str(exc)}
        record["checks"] = record.get("checks") or []
    record["elapsedMs"] = int((time.monotonic() - started) * 1000)
    report["scenarios"].append(record)
    failed = [item["check"] for item in record.get("checks") or [] if not item.get("passed")]
    reply = (record.get("replyText") or record.get("error", {}).get("code") or "").replace("\n", " ")[:110]
    usage = record.get("usageTotals") or {}
    print(
        f"{'PASS' if record.get('ok') else 'FAIL'} {name} "
        f"sent={record.get('sent')} out={record.get('outboundCount')} "
        f"providers={','.join(record.get('providers') or []) or '-'} "
        f"in/out/reason={usage.get('providerInputTokens', 0)}/{usage.get('providerOutputTokens', 0)}/{usage.get('providerReasoningTokens', 0)} "
        f"ms={record.get('durationMs', record.get('elapsedMs'))} "
        f"failed={failed or '-'} reply={reply}",
        flush=True,
    )
    return record


def run(args) -> int:
    global ONLY_SCENARIOS
    ONLY_SCENARIOS = (
        {item.strip() for item in args.only.split(",") if item.strip()}
        if getattr(args, "only", None)
        else None
    )
    base_url = args.base_url.strip()
    parsed = urllib.parse.urlparse(base_url)
    if parsed.scheme not in ("http", "https") or not parsed.netloc:
        raise ScenarioError("--base-url must be an absolute http(s) origin")
    fixture = json.loads(Path(args.fixture).read_text(encoding="utf-8"))
    token = read_session_token(Path(args.session_file))
    client = ApiClient(base_url, token)
    session = client.request_json("GET", "/api/auth/session")
    if not session.get("authenticated"):
        raise ScenarioError("session is not authenticated")

    run_id = uuid.uuid4().hex[:8]
    screenshots = sorted(
        path for path in DEFAULT_MEDIA_DIR.glob("*")
        if path.suffix.lower() in (".jpg", ".jpeg", ".png", ".webp")
    )
    if len(screenshots) < 2:
        raise ScenarioError("at least two DM sample screenshots are required")
    image_one = screenshots[0].read_bytes()
    image_two = screenshots[1].read_bytes()
    comments_payload = json.loads(DEFAULT_COMMENTS.read_text(encoding="utf-8"))
    comment_count = sum(len(post.get("comments") or []) for post in comments_payload)
    sample_posts = len(comments_payload)
    forbidden = [phrase for phrase in fixture.get("forbiddenPhrases") or [] if isinstance(phrase, str)]
    scenarios = (fixture.get("scenarios") or {})
    personalization = apply_personalization(client, fixture)
    kb_items = list_kb_items(client)
    report = {
        "runId": run_id,
        "startedAt": datetime.now(timezone.utc).isoformat(),
        "baseUrl": base_url,
        "personalizationTone": personalization.get("toneKey"),
        "kbItemCount": len(kb_items),
        "sampleCoverage": {
            "dmScreenshots": len(screenshots),
            "dmTranscriptConversations": 5,
            "commentPosts": sample_posts,
            "commentCount": comment_count,
        },
        "scenarios": [],
    }
    print(f"run={run_id} kbItems={len(kb_items)} screenshots={len(screenshots)} commentPosts={sample_posts} comments={comment_count}", flush=True)

    def assert_basic(response, checks, *, expect_reply=True):
        reply = response_text(response)
        check(bool(response), "response received", checks)
        check(not any(phrase in reply for phrase in forbidden), "forbidden phrase absent", checks)
        if expect_reply:
            check(bool(reply), "reply text present", checks)
            check(len(reply) <= 800, "reply bounded", checks)

    def inbound(name, channel, conversation_id, contact_id, messages, **extra):
        def execute():
            payload = inbound_payload(
                run_id=run_id,
                channel=channel,
                conversation_id=conversation_id,
                contact_id=contact_id,
                messages=messages,
                **extra,
            )
            response = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
            checks = []
            assert_basic(response, checks)
            record = summary_response(name, response)
            record["checks"] = checks
            record["request"] = payload
            return record
        return execute

    def dm_case(name, text, suffix, evaluate):
        payload = inbound_payload(
            run_id=run_id,
            channel="dm",
            conversation_id=f"sim-{run_id}-{suffix}",
            contact_id="vitreum_scout",
            messages=[message(f"{run_id}-{suffix}-1", text)],
        )
        response = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        checks = []
        assert_basic(response, checks)
        evaluate(response, checks)
        record = summary_response(name, response)
        record["checks"] = checks
        record["request"] = payload
        return record

    # KB-dependent DM scenarios.
    dm_price_text = scenarios.get("dmColorPrice", {}).get("inbound", "سلام عزیزم، هزینه رنگ بلوند با همین حجم مو چقدر می‌شه؟")

    def color_price_checks(response, checks):
        reply = response_text(response)
        check(contains_any(reply, ["عزیز", "قشنگ", "وقتتون بخیر", "🥰", "🫶", "خوش"]), "warm Persian tone", checks)
        check(contains_any(reply, ["عکس", "تصویر"]), "asks for hair photo", checks)
        check(contains_any(reply, ["حجم", "مواد"]), "mentions volume or material", checks)
        check(len(kb_items) >= 13, "kb seeded", checks)

    run_scenario(report, "dm_color_price", lambda: dm_case("dm_color_price", dm_price_text, "price", color_price_checks))

    def ombre_checks(response, checks):
        reply = response_text(response)
        check(contains_any(reply, ["امبره", "بالیاژ", "لایت"]), "mentions ombre/transformation", checks)
        check(contains_any(reply, ["امکان", "نمی‌شه", "نمی‌شود", "ترمیم", "نمیشه"]), "explains limit or repair", checks)
        check(contains_any(reply, ["عکس", "تصویر"]), "asks for hair photo", checks)
        check(len(kb_items) >= 13, "kb seeded", checks)

    run_scenario(report, "dm_bleach_to_ombre", lambda: dm_case(
        "dm_bleach_to_ombre",
        scenarios.get("dmBleachToOmbre", {}).get("inbound", "من قبلاً لایت/بالیاژ کردم؛ می‌شه امبره اسکاتلندی بشه؟"),
        "ombre",
        ombre_checks,
    ))

    def straight_checks(response, checks):
        reply = response_text(response)
        check(contains_any(reply, ["ریسک", "صاف", "اتو"]), "mentions risk", checks)
        check(contains_any(reply, ["مشاوره", "حضوری", "تست"]), "recommends consultation or test", checks)
        check(len(kb_items) >= 13, "kb seeded", checks)

    run_scenario(report, "dm_straight_hair", lambda: dm_case(
        "dm_straight_hair",
        scenarios.get("dmStraightHair", {}).get("inbound", "موهام رو اتو کردم و صاف شده؛ رنگ می‌گیره؟"),
        "straight",
        straight_checks,
    ))

    def address_hours_checks(response, checks):
        reply = response_text(response)
        check(contains_any(reply, ["طوبی", "کبار", "دیبگان"]), "gives salon address", checks)
        check(contains_any(reply, ["وقت", "هماهنگ", "پیام", "ساعت", "مشاوره", "حضوری"]), "mentions consultation coordination", checks)
        check(len(kb_items) >= 13, "kb seeded", checks)

    run_scenario(report, "dm_address_hours", lambda: dm_case(
        "dm_address_hours",
        "سلام عزیزم کجا هستید شما برا مشاوره حضوری؟ امروز هستید؟",
        "address",
        address_hours_checks,
    ))

    def thanks_checks(response, checks):
        reply = response_text(response)
        check(contains_any(reply, ["خواهش", "قربان", "خوشحال", "عزیز", "قشنگ", "خوش"]), "warm Persian thanks reply", checks)

    run_scenario(report, "dm_thanks", lambda: dm_case(
        "dm_thanks",
        "سلام عزیزم، ممنونم از راهنماییتون",
        "thanks",
        thanks_checks,
    ))

    # History preservation and input growth.
    history_conversation = f"sim-{run_id}-history"
    history_records = []

    def history_scenario():
        checks = []
        first = client.request_json("POST", "/api/internal/simulation/turn", json_body=inbound_payload(
            run_id=run_id, channel="dm", conversation_id=history_conversation, contact_id="vitreum_scout",
            messages=[message(f"{run_id}-history-1", "سلام عزیزم، وقتتون بخیر")],
        ))
        assert_basic(first, checks)
        history_records.append(summary_response("dm_history_first", first))
        second = client.request_json("POST", "/api/internal/simulation/turn", json_body=inbound_payload(
            run_id=run_id, channel="dm", conversation_id=history_conversation, contact_id="vitreum_scout",
            messages=[message(f"{run_id}-history-2", "اسم من ساراست؛ من رو یادت هست؟")],
        ))
        assert_basic(second, checks)
        second_record = summary_response("dm_history_second", second)
        history_records.append(second_record)
        first_usage = usage_summary(first)["totals"]
        second_usage = usage_summary(second)["totals"]
        messages_second = second.get("messages") or []
        check(len(messages_second) >= 4, "history retains inbound and outbound turns", checks)
        check(len(second.get("aiUsage") or []) >= 1, "second turn has real usage", checks)
        check(second_usage["providerInputTokens"] >= first_usage["providerInputTokens"], "second turn input tokens do not shrink", checks)
        record = summary_response("dm_history_accuracy", second)
        record["checks"] = checks
        record["firstTurn"] = history_records[0]
        record["secondTurn"] = second_record
        return record

    run_scenario(report, "dm_history_accuracy", history_scenario)

    # Split photo + caption and multi-media ordering.
    def split_photo_caption():
        payload = inbound_payload(
            run_id=run_id,
            channel="dm",
            conversation_id=f"sim-{run_id}-split",
            contact_id="vitreum_scout",
            messages=[
                message(f"{run_id}-split-1", "", [media_image(image_one)]),
                message(f"{run_id}-split-2", "این عکس موی منه؛ رنگ بلوند می‌خوام"),
            ],
        )
        response = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        checks = []
        assert_basic(response, checks)
        messages = response.get("messages") or []
        customer_messages = [item for item in messages if item.get("actor") != "owner"]
        media_kinds = [item.get("mediaKinds") or [] for item in customer_messages]
        first_photo = next((kinds for kinds in media_kinds if kinds), [])
        check(len(customer_messages) >= 2, "both split messages retained", checks)
        check(first_photo == ["image"], "photo message precedes caption and keeps media", checks)
        check(any(not kinds for kinds in media_kinds), "caption message retained separately", checks)
        record = summary_response("dm_split_photo_caption", response)
        record["checks"] = checks
        record["request"] = payload
        return record

    run_scenario(report, "dm_split_photo_caption", split_photo_caption)

    def multi_media_order():
        payload = inbound_payload(
            run_id=run_id,
            channel="dm",
            conversation_id=f"sim-{run_id}-media",
            contact_id="vitreum_scout",
            messages=[message(f"{run_id}-media-1", "این دو عکس رو ببینید", [media_image(image_one), media_image(image_two)])],
        )
        response = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        checks = []
        assert_basic(response, checks)
        customer = next((item for item in (response.get("messages") or []) if item.get("actor") != "owner" and (item.get("mediaKinds") or [])), {})
        check(customer.get("mediaKinds") == ["image", "image"], "multi-image order preserved", checks)
        record = summary_response("dm_multi_media_ordering", response)
        record["checks"] = checks
        record["request"] = payload
        return record

    run_scenario(report, "dm_multi_media_ordering", multi_media_order)

    def unavailable_media():
        payload = inbound_payload(
            run_id=run_id,
            channel="dm",
            conversation_id=f"sim-{run_id}-unavailable",
            contact_id="vitreum_scout",
            messages=[message(f"{run_id}-unavailable-1", "سلام، عکس مو رو فرستادم", [{
                "kind": "image",
                "contentType": "image/jpeg",
                "base64": None,
                "unavailableReason": "attachment_unavailable",
            }])],
        )
        response = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        checks = []
        assert_basic(response, checks)
        customer = next((item for item in (response.get("messages") or []) if item.get("actor") != "owner" and (item.get("mediaKinds") or [])), {})
        check("attachment_unavailable" in (customer.get("unavailableReasons") or []), "unavailable media reason preserved", checks)
        record = summary_response("dm_unavailable_media", response)
        record["checks"] = checks
        record["request"] = payload
        return record

    run_scenario(report, "dm_unavailable_media", unavailable_media)

    def synthetic_voice():
        wav = synthetic_wav()
        payload = inbound_payload(
            run_id=run_id,
            channel="dm",
            conversation_id=f"sim-{run_id}-voice",
            contact_id="vitreum_scout",
            messages=[message(f"{run_id}-voice-1", "", [{
                "kind": "audio",
                "contentType": "audio/wav",
                "base64": base64.b64encode(wav).decode("ascii"),
                "unavailableReason": None,
            }])],
        )
        response = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        checks = []
        assert_basic(response, checks)
        check(any(item.get("flow") and "transcri" in item.get("flow", "").lower() for item in (response.get("aiUsage") or [])), "transcription usage recorded", checks)
        record = summary_response("dm_voice_synthetic", response)
        record["checks"] = checks
        record["syntheticWavBytes"] = len(wav)
        record["note"] = "No real voice sample was provided in fixtures; this exercises the audio pipeline with a synthetic WAV."
        return record

    run_scenario(report, "dm_voice_synthetic", synthetic_voice)

    # Replay/idempotency.
    def replay_idempotency():
        conversation_id = f"sim-{run_id}-replay"
        msg_id = f"{run_id}-replay-1"
        payload = inbound_payload(
            run_id=run_id, channel="dm", conversation_id=conversation_id, contact_id="vitreum_scout",
            messages=[message(msg_id, "سلام عزیزم، وقتتون بخیر")],
        )
        first = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        second = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        checks = []
        assert_basic(first, checks)
        check(len(first.get("outbound") or []) == 1, "first attempt sends one outbound", checks)
        check(len(second.get("outbound") or []) == 0, "replay does not resend", checks)
        check(not second.get("sent"), "replay reports not sent", checks)
        record = summary_response("dm_replay_idempotency", second)
        record["checks"] = checks
        record["first"] = summary_response("dm_replay_first", first)
        record["second"] = summary_response("dm_replay_second", second)
        return record

    run_scenario(report, "dm_replay_idempotency", replay_idempotency)

    # Failure recovery.
    def failure_recovery():
        conversation_id = f"sim-{run_id}-recovery"
        msg_id = f"{run_id}-recovery-1"
        failed_payload = inbound_payload(
            run_id=run_id, channel="dm", conversation_id=conversation_id, contact_id="vitreum_scout",
            messages=[message(msg_id, "سلام عزیزم")],
            fail_send_with="provider_unavailable", fail_send_detail="simulated transient failure",
        )
        retry_payload = inbound_payload(
            run_id=run_id, channel="dm", conversation_id=conversation_id, contact_id="vitreum_scout",
            messages=[message(msg_id, "سلام عزیزم")],
        )
        first = client.request_json("POST", "/api/internal/simulation/turn", json_body=failed_payload)
        second = client.request_json("POST", "/api/internal/simulation/turn", json_body=retry_payload)
        checks = []
        assert_basic(second, checks)
        check(len(first.get("outbound") or []) == 0, "injected failure creates no outbound", checks)
        check(len(second.get("outbound") or []) == 1, "retry recovers with one outbound", checks)
        record = summary_response("dm_failure_recovery", second)
        record["checks"] = checks
        record["first"] = summary_response("dm_failure_first", first)
        record["second"] = summary_response("dm_failure_second", second)
        return record

    run_scenario(report, "dm_failure_recovery", failure_recovery)

    # Human challenge stop and unblock.
    def human_challenge_stop():
        conversation_id = f"sim-{run_id}-challenge"
        first = client.request_json("POST", "/api/internal/simulation/turn", json_body=inbound_payload(
            run_id=run_id, channel="dm", conversation_id=conversation_id, contact_id="vitreum_scout",
            messages=[message(f"{run_id}-challenge-1", "سلام عزیزم")],
            fail_send_with="account_restricted", fail_send_detail="simulated human challenge",
        ))
        second = client.request_json("POST", "/api/internal/simulation/turn", json_body=inbound_payload(
            run_id=run_id, channel="dm", conversation_id=conversation_id, contact_id="vitreum_scout",
            messages=[message(f"{run_id}-challenge-2", "سلام دوباره")],
        ))
        checks = []
        check(len(second.get("outbound") or []) == 0, "blocked conversation sends nothing", checks)
        check(len(second.get("aiUsage") or []) == 0, "blocked conversation makes no new AI call", checks)
        unblock = client.request_json("POST", "/api/internal/simulation/turn", json_body={
            "mode": "unblock",
            "dbConversationId": first.get("dbConversationId"),
        })
        third = client.request_json("POST", "/api/internal/simulation/turn", json_body=inbound_payload(
            run_id=run_id, channel="dm", conversation_id=conversation_id, contact_id="vitreum_scout",
            messages=[message(f"{run_id}-challenge-3", "سلام بعد از رفع محدودیت")],
        ))
        assert_basic(third, checks)
        check(len(third.get("outbound") or []) == 1, "unblocked conversation resumes sending", checks)
        record = summary_response("dm_human_challenge_stop", third)
        record["checks"] = checks
        record["first"] = summary_response("dm_challenge_first", first)
        record["blocked"] = summary_response("dm_challenge_blocked", second)
        record["unblock"] = summary_response("dm_challenge_unblock", unblock)
        record["resumed"] = summary_response("dm_challenge_resumed", third)
        return record

    run_scenario(report, "dm_human_challenge_stop", human_challenge_stop)

    # Handoff plus panel reply and resume.
    handoff_state = {"dbConversationId": None, "providerConversationId": f"sim-{run_id}-handoff", "contactId": "vitreum_scout"}

    def handoff_formula():
        payload = inbound_payload(
            run_id=run_id, channel="dm", conversation_id=handoff_state["providerConversationId"],
            contact_id=handoff_state["contactId"],
            messages=[message(f"{run_id}-handoff-1", scenarios.get("handoffColorFormula", {}).get("inbound", "ترکیب این رنگ مو رو میگین؟ کد ۹.۱۲ و ۹.۱"))],
        )
        response = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        handoff_state["dbConversationId"] = response.get("dbConversationId")
        checks = []
        assert_basic(response, checks)
        check(response.get("handoffState") == "open", "handoff is open", checks)
        check(response.get("automationMode") == "human", "conversation switches to human mode", checks)
        handoffs = client.request_json("GET", "/api/handoffs")
        items = handoffs.get("items") or []
        check(any(item.get("conversationId") == response.get("dbConversationId") for item in items), "handoff visible in user panel list", checks)
        record = summary_response("dm_handoff_color_formula", response)
        record["checks"] = checks
        record["handoffItems"] = items
        record["request"] = payload
        return record

    run_scenario(report, "dm_handoff_color_formula", handoff_formula)

    def handoff_panel_reply_resume():
        checks = []
        conversation_id = handoff_state["dbConversationId"]
        if not conversation_id:
            return {"checks": [{"check": "handoff conversation exists", "passed": False}], "error": "handoff did not open"}
        request_id = f"{run_id}-handoff-reply"
        reply_payload = {
            "mode": "handoff_reply",
            "dbConversationId": conversation_id,
            "requestId": request_id,
            "text": "سلام عزیزم، فرمول رنگ رو حضوری بررسی می‌کنیم و خدمتتون اعلام می‌کنیم 🫶🏻",
        }
        sent = client.request_json("POST", "/api/internal/simulation/turn", json_body=reply_payload)
        replay = client.request_json("POST", "/api/internal/simulation/turn", json_body=reply_payload)
        resume = client.request_json("POST", "/api/internal/simulation/turn", json_body={
            "mode": "resume",
            "dbConversationId": conversation_id,
        })
        resumed_inbound = client.request_json("POST", "/api/internal/simulation/turn", json_body=inbound_payload(
            run_id=run_id,
            channel="dm",
            conversation_id=handoff_state["providerConversationId"],
            contact_id=handoff_state["contactId"],
            messages=[message(f"{run_id}-handoff-resume-1", "سلام عزیزم، ممنونم")],
        ))
        assert_basic(sent, checks)
        check(bool(sent.get("sent")), "panel reply sent through human path", checks)
        check(len(sent.get("outbound") or []) == 1, "panel reply creates one outbound", checks)
        check(len(replay.get("outbound") or []) == 0, "panel reply replay does not resend", checks)
        check(resume.get("automationMode") == "ai", "resume returns conversation to AI", checks)
        assert_basic(resumed_inbound, checks)
        check(len(resumed_inbound.get("outbound") or []) == 1, "AI replies after resume", checks)
        record = summary_response("dm_handoff_panel_reply_resume", sent)
        record["checks"] = checks
        record["sent"] = summary_response("panel_reply_sent", sent)
        record["replay"] = summary_response("panel_reply_replay", replay)
        record["resume"] = summary_response("panel_reply_resume", resume)
        record["resumedInbound"] = summary_response("panel_reply_resumed_inbound", resumed_inbound)
        return record

    run_scenario(report, "dm_handoff_panel_reply_resume", handoff_panel_reply_resume)

    # Comment scenarios (short, warm, no public price; handoff shares the same path).
    def comment_case(name, text, *, fail_send_with=None, replay=False):
        post_id = f"sim-post-{run_id}-{name}"
        message_id = f"{run_id}-{name}-1"
        payload = inbound_payload(
            run_id=run_id,
            channel="comment",
            conversation_id="",
            contact_id="vitreum_scout",
            messages=[message(message_id, text)],
            post_id=post_id,
            source_post_text="نمونه پست رنگ و مشاوره مو",
            fail_send_with=fail_send_with,
        )
        first = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        second = None
        if replay:
            second = client.request_json("POST", "/api/internal/simulation/turn", json_body=payload)
        checks = []
        assert_basic(first, checks)
        if replay:
            check(len(first.get("outbound") or []) == 1, "first comment attempt sends one outbound", checks)
            check(len(second.get("outbound") or []) == 0, "comment replay does not resend", checks)
        record = summary_response(name, first)
        record["checks"] = checks
        record["request"] = payload
        if second is not None:
            record["second"] = summary_response(name + "_replay", second)
        return record

    def comment_price():
        response = comment_case("comment_price_inquiry", "قیمت لطفا عزیزم")
        reply = response.get("replyText") or ""
        response["checks"].extend([
            {"check": "public comment reply is short", "passed": len(reply) <= 320},
            {"check": "no public price amount", "passed": not any(x in reply for x in ["تومان", "هزار"])},
            {"check": "directs to DM/photo", "passed": contains_any(reply, ["دایرکت", "پیام", "عکس", "تصویر"])},
        ])
        return response

    run_scenario(report, "comment_price_inquiry", comment_price)

    def comment_price_volume():
        response = comment_case("comment_price_volume", "قیمت برای این حجم مو؟")
        reply = response.get("replyText") or ""
        response["checks"].extend([
            {"check": "public comment reply is short", "passed": len(reply) <= 320},
            {"check": "no public price amount", "passed": not any(x in reply for x in ["تومان", "هزار"])},
            {"check": "directs to DM/photo", "passed": contains_any(reply, ["دایرکت", "پیام", "عکس", "تصویر"])},
        ])
        return response

    run_scenario(report, "comment_price_volume", comment_price_volume)

    def comment_thanks():
        response = comment_case("comment_thanks", "عالی شده عزیزم ممنونم")
        reply = response.get("replyText") or ""
        response["checks"].extend([
            {"check": "public comment reply is short", "passed": len(reply) <= 320},
            {"check": "warm comment tone", "passed": contains_any(reply, ["مبارک", "عزیز", "قشنگ", "🥰", "🫶", "❤"])},
        ])
        return response

    run_scenario(report, "comment_thanks", comment_thanks)

    def comment_replay():
        response = comment_case("comment_replay_idempotency", "قیمت لطفا", replay=True)
        return response

    run_scenario(report, "comment_replay_idempotency", comment_replay)

    def comment_handoff():
        response = comment_case("comment_handoff_formula", "ترکیب این رنگ مو چیه؟ کد ۹.۱۲ و ۹.۱")
        response["checks"].extend([
            {"check": "comment handoff opens", "passed": response.get("handoffState") == "open"},
            {"check": "comment conversation becomes human mode", "passed": response.get("automationMode") == "human"},
        ])
        return response

    run_scenario(report, "comment_handoff_formula", comment_handoff)

    # KB-chat tone, sample knowledge, image teaching, and image comparison.
    if not args.skip_kb_chat:
        def kb_tone():
            conversation = kb_conversation(client)
            head = conversation["head"]
            items_before = len(list_kb_items(client))
            result = send_kb_message(
                client,
                head,
                "لحن پاسخ‌هایت باید گرم، صمیمی و کوتاه باشد؛ از «عزیزم» و «قشنگم» و ایموجی‌های مناسب استفاده کن و هرگز نگو «ادمین هستم» یا «اطلاع ندارم».",
            )
            checks = []
            turn = result.get("turn") if isinstance(result.get("turn"), dict) else {}
            check(isinstance(result.get("head"), int), "KB conversation head advances", checks)
            check(not turn.get("errorCode"), "tone teaching has no turn error", checks)
            items_after = len(list_kb_items(client))
            record = {
                "result": result,
                "checks": checks,
                "kbItemsBefore": items_before,
                "kbItemsAfter": items_after,
                "replyText": turn.get("reply") or turn.get("replyText") or turn.get("text") or "",
            }
            return record

        run_scenario(report, "kb_tone_teaching", kb_tone)

        def kb_sample_knowledge():
            conversation = kb_conversation(client)
            head = conversation["head"]
            items_before = len(list_kb_items(client))
            result = send_kb_message(
                client,
                head,
                "این جمله را عیناً به‌عنوان دانش کسب‌وکار ثبت کن: برای مشاوره حضوری، مشتری‌ها بهتر است با هماهنگی قبلی و همراه داشتن عکس مو مراجعه کنند.",
            )
            checks = []
            turn = result.get("turn") if isinstance(result.get("turn"), dict) else {}
            check(isinstance(result.get("head"), int), "KB conversation head advances", checks)
            check(not turn.get("errorCode"), "sample knowledge teaching has no turn error", checks)
            items_after = len(list_kb_items(client))
            check(bool(result.get("memoryChanged")) or items_after > items_before, "sample knowledge committed", checks)
            return {
                "result": result,
                "checks": checks,
                "kbItemsBefore": items_before,
                "kbItemsAfter": items_after,
                "replyText": turn.get("reply") or turn.get("replyText") or turn.get("text") or "",
            }

        run_scenario(report, "kb_sample_knowledge", kb_sample_knowledge)

        def kb_image_teaching():
            conversation = kb_conversation(client)
            head = conversation["head"]
            items_before = len(list_kb_items(client))
            result = send_kb_message(
                client,
                head,
                "این عکس نمونه موی مشتری است؛ حجم و رنگ آن را برای مشاوره قیمت و پیشنهاد رنگ در دانش کسب‌وکار لحاظ کن.",
                images=[(screenshots[0].name, "image/jpeg", image_one)],
            )
            checks = []
            turn = result.get("turn") if isinstance(result.get("turn"), dict) else {}
            check(isinstance(result.get("head"), int), "image teaching head advances", checks)
            check(not turn.get("errorCode"), "image teaching has no turn error", checks)
            items_after = len(list_kb_items(client))
            check(bool(result.get("memoryChanged")) or items_after > items_before, "image teaching changed KB", checks)
            return {
                "result": result,
                "checks": checks,
                "kbItemsBefore": items_before,
                "kbItemsAfter": items_after,
                "replyText": turn.get("reply") or turn.get("replyText") or turn.get("text") or "",
                "image": screenshots[0].name,
            }

        run_scenario(report, "kb_image_teaching", kb_image_teaching)

        def kb_image_comparison():
            conversation = kb_conversation(client)
            head = conversation["head"]
            items_before = len(list_kb_items(client))
            result = send_kb_message(
                client,
                head,
                "این دو عکس را با هم مقایسه کن و تفاوت حجم و رنگ مو را برای مشاوره ثبت کن.",
                images=[
                    (screenshots[0].name, "image/jpeg", image_one),
                    (screenshots[1].name, "image/jpeg", image_two),
                ],
            )
            checks = []
            turn = result.get("turn") if isinstance(result.get("turn"), dict) else {}
            check(isinstance(result.get("head"), int), "image comparison head advances", checks)
            check(not turn.get("errorCode"), "image comparison has no turn error", checks)
            items_after = len(list_kb_items(client))
            check(bool(result.get("memoryChanged")) or items_after > items_before, "image comparison changed KB", checks)
            return {
                "result": result,
                "checks": checks,
                "kbItemsBefore": items_before,
                "kbItemsAfter": items_after,
                "replyText": turn.get("reply") or turn.get("replyText") or turn.get("text") or "",
                "images": [screenshots[0].name, screenshots[1].name],
            }

        run_scenario(report, "kb_image_comparison", kb_image_comparison)

    report["finishedAt"] = datetime.now(timezone.utc).isoformat()
    report["kbItemCountAfter"] = len(list_kb_items(client))
    Path(args.report).write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    failed = [item["name"] for item in report["scenarios"] if not item.get("ok")]
    print(f"report={args.report} scenarios={len(report['scenarios'])} failed={len(failed)}", flush=True)
    return 1 if failed else 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base-url", default="http://127.0.0.1:5056")
    parser.add_argument("--session-file", required=True)
    parser.add_argument("--fixture", default=str(DEFAULT_FIXTURE))
    parser.add_argument("--report", default=str(DEFAULT_REPORT))
    parser.add_argument("--skip-kb-chat", action="store_true")
    parser.add_argument("--only", help="Comma-separated scenario names to run")
    args = parser.parse_args()
    try:
        return run(args)
    except ScenarioError as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
