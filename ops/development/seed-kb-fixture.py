#!/usr/bin/env python3
"""Teach the sample Vitreum-user salon KB and personalization through the product API.

The fixture mirrors the owner-provided Instagram DM/comment samples. This helper
uses only the normal authenticated HTTP API (personalization PATCH and KB-chat
teaching messages) and never prints session cookies or tokens.
"""
import argparse
import json
import sys
import urllib.error
import urllib.parse
import urllib.request
import uuid
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_FIXTURE = REPO_ROOT / "backend/tests/Vitreum.Social.Tests/Fixtures/vitreum_1-salon.json"
HTTP_TIMEOUT_SECONDS = 420


class SeedError(Exception):
    pass


def normalize_statement(value: str) -> str:
    return " ".join(value.split())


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
        raise SeedError(f"cannot read session file: {path}") from exc
    if not raw:
        raise SeedError("session file is empty")
    try:
        parsed = json.loads(raw)
    except json.JSONDecodeError:
        token = raw
    else:
        token = find_cookie(parsed)
    if not isinstance(token, str) or not token.strip():
        raise SeedError("session file does not contain a vitreum_session cookie or raw token")
    token = token.strip()
    if any(character in token for character in "\r\n; "):
        raise SeedError("session token is malformed")
    return token


class ApiClient:
    def __init__(self, base_url: str, token: str):
        self.base_url = base_url.rstrip("/")
        self.token = token
        self.opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))

    def request_json(self, method: str, path: str, *, json_body=None, form_fields=None):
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
        elif form_fields is not None:
            boundary = f"----vitreum-fixture-{uuid.uuid4().hex}"
            parts = []
            for name, value in form_fields.items():
                parts.append(
                    f"--{boundary}\r\n"
                    f'Content-Disposition: form-data; name="{name}"\r\n\r\n'
                    f"{value}\r\n".encode("utf-8")
                )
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
            code = None
            try:
                payload = json.loads(exc.read(8192))
                error = payload.get("error")
                if isinstance(error, dict):
                    code = error.get("code")
                code = code or payload.get("code") or payload.get("title")
            except Exception:
                code = None
            suffix = f" ({code})" if code else ""
            raise SeedError(f"{method} {path} failed with HTTP {exc.code}{suffix}") from None
        except urllib.error.URLError as exc:
            raise SeedError(f"{method} {path} failed: {exc.reason}") from None
        if not body:
            return {}
        try:
            return json.loads(body)
        except json.JSONDecodeError:
            raise SeedError(f"{method} {path} returned invalid JSON") from None


def run(args) -> None:
    base_url = args.base_url.strip()
    parsed = urllib.parse.urlparse(base_url)
    if parsed.scheme not in ("http", "https") or not parsed.netloc:
        raise SeedError("--base-url must be an absolute http(s) origin")
    fixture_path = Path(args.fixture)
    try:
        fixture = json.loads(fixture_path.read_text(encoding="utf-8"))
    except OSError as exc:
        raise SeedError(f"cannot read fixture: {fixture_path}") from exc
    except json.JSONDecodeError:
        raise SeedError(f"fixture is not valid JSON: {fixture_path}") from None

    token = read_session_token(Path(args.session_file))
    client = ApiClient(base_url, token)
    session = client.request_json("GET", "/api/auth/session")
    if not session.get("authenticated"):
        raise SeedError("session is not authenticated")

    personalization = fixture.get("personalization")
    if not isinstance(personalization, dict):
        raise SeedError("fixture is missing personalization")
    updated = client.request_json("PATCH", "/api/personalization", json_body=personalization)
    channels = updated.get("channels") if isinstance(updated, dict) else None
    print(
        "personalization: applied "
        f"tone={updated.get('toneKey') if isinstance(updated, dict) else '?'} "
        f"channels={len(channels) if isinstance(channels, list) else 0}"
    )

    statements = [
        statement
        for statement in fixture.get("knowledgeBase", [])
        if isinstance(statement, str) and statement.strip()
    ]
    if not statements:
        raise SeedError("fixture has no knowledgeBase statements")

    items_payload = client.request_json("GET", "/api/business-memory/items")
    existing = {
        normalize_statement(item.get("text", ""))
        for item in (items_payload.get("items") or [])
        if isinstance(item, dict)
    }
    conversation = client.request_json("GET", "/api/business-memory/conversation")
    head = conversation.get("head")
    if not isinstance(head, int):
        raise SeedError("conversation head is unavailable")

    taught = 0
    skipped = 0
    for index, statement in enumerate(statements, start=1):
        if normalize_statement(statement) in existing:
            skipped += 1
            continue
        message = f"این جمله را عیناً و بدون تغییر به‌عنوان دانش کسب‌وکار ثبت کن: {statement}"
        print(f"teaching item {index}/{len(statements)}", flush=True)
        result = client.request_json(
            "POST",
            "/api/business-memory/conversation/messages",
            form_fields={
                "clientMessageId": str(uuid.uuid4()),
                "observedHead": str(head),
                "text": message,
            },
        )
        new_head = result.get("head")
        if not isinstance(new_head, int):
            raise SeedError(f"teaching item {index} did not return a conversation head")
        head = new_head
        turn = result.get("turn") if isinstance(result.get("turn"), dict) else {}
        error_code = turn.get("errorCode")
        if error_code:
            raise SeedError(f"teaching item {index} failed with {error_code}")
        if not result.get("memoryChanged"):
            raise SeedError(f"teaching item {index} did not commit a knowledge change")
        taught += 1

    items_after = client.request_json("GET", "/api/business-memory/items")
    after = {
        normalize_statement(item.get("text", ""))
        for item in (items_after.get("items") or [])
        if isinstance(item, dict)
    }
    missing = [
        str(index)
        for index, statement in enumerate(statements, start=1)
        if normalize_statement(statement) not in after
    ]
    if missing:
        raise SeedError("knowledge items missing after teaching: " + ", ".join(missing))
    print(f"knowledgeBase: {len(statements)} items ready (taught={taught}, skipped={skipped})")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base-url", required=True, help="Product origin, e.g. https://vitreum-dev.example")
    parser.add_argument("--session-file", required=True, help="Private file with raw session token or Playwright cookie JSON")
    parser.add_argument("--fixture", default=str(DEFAULT_FIXTURE), help="Path to the vitreum_1 salon fixture JSON")
    try:
        run(parser.parse_args())
    except SeedError as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
