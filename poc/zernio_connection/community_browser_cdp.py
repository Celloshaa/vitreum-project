from __future__ import annotations

import json
import time
import urllib.request
from typing import Any

import websocket


class CdpError(RuntimeError):
    pass


class ChromeDevTools:
    def __init__(self, port: int, *, timeout: float = 6.0) -> None:
        self.port = int(port)
        self.timeout = float(timeout)
        self._seq = 0

    def _json(self, path: str) -> Any:
        with urllib.request.urlopen(
            f"http://127.0.0.1:{self.port}{path}",
            timeout=self.timeout,
        ) as response:
            return json.loads(response.read().decode("utf-8"))

    def wait_ready(self, process: Any, timeout: float) -> None:
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            if process.poll() is not None:
                raise CdpError("Chrome exited before DevTools became ready")
            try:
                self._json("/json/version")
                return
            except Exception:
                time.sleep(0.08)
        raise CdpError("Chrome DevTools did not become ready in time")

    def page_websocket_url(self) -> str:
        targets = self._json("/json/list")
        for target in targets:
            if target.get("type") == "page" and "instagram.com" in str(target.get("url") or ""):
                value = str(target.get("webSocketDebuggerUrl") or "")
                if value:
                    return value
        for target in targets:
            if target.get("type") == "page":
                value = str(target.get("webSocketDebuggerUrl") or "")
                if value:
                    return value
        raise CdpError("No Chrome page target is available")

    def command(self, method: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
        self._seq += 1
        message_id = self._seq
        ws = websocket.create_connection(
            self.page_websocket_url(),
            timeout=self.timeout,
            origin=f"http://127.0.0.1:{self.port}",
        )
        try:
            ws.send(json.dumps({"id": message_id, "method": method, "params": params or {}}))
            deadline = time.monotonic() + self.timeout
            while time.monotonic() < deadline:
                reply = json.loads(ws.recv())
                if reply.get("id") != message_id:
                    continue
                if "error" in reply:
                    error = reply["error"]
                    raise CdpError(str(error.get("message") if isinstance(error, dict) else error))
                return dict(reply.get("result") or {})
        finally:
            ws.close()
        raise CdpError(f"Timed out waiting for CDP command {method}")

    def evaluate(self, expression: str) -> Any:
        result = self.command(
            "Runtime.evaluate",
            {
                "expression": expression,
                "returnByValue": True,
                "awaitPromise": True,
            },
        )
        remote = result.get("result") or {}
        if remote.get("subtype") == "error":
            raise CdpError(str(remote.get("description") or "JavaScript evaluation failed"))
        return remote.get("value")

    def navigate(self, url: str, *, timeout: float | None = None) -> None:
        wait_seconds = self.timeout if timeout is None else float(timeout)
        self.command("Page.enable")
        result = self.command("Page.navigate", {"url": str(url)})
        if result.get("errorText"):
            raise CdpError(str(result["errorText"]))
        deadline = time.monotonic() + wait_seconds
        while time.monotonic() < deadline:
            try:
                state = self.evaluate("document.readyState")
                if state in {"interactive", "complete"}:
                    return
            except CdpError:
                pass
            time.sleep(0.08)
        raise CdpError(f"Timed out waiting for page navigation to {url}")

    def current_url(self) -> str:
        return str(self.evaluate("location.href") or "")

    def body_text(self) -> str:
        return str(self.evaluate("document.body ? document.body.innerText : ''") or "")

    def configure(
        self,
        *,
        width: int,
        height: int,
        device_scale_factor: float,
        timezone_id: str | None,
        locale: str | None,
    ) -> None:
        self.command(
            "Emulation.setDeviceMetricsOverride",
            {
                "width": width,
                "height": height,
                "screenWidth": width,
                "screenHeight": height,
                "deviceScaleFactor": device_scale_factor,
                "mobile": False,
            },
        )
        if timezone_id:
            self.command("Emulation.setTimezoneOverride", {"timezoneId": timezone_id})
        if locale:
            try:
                self.command("Emulation.setLocaleOverride", {"locale": locale})
            except CdpError:
                pass

    def has_instagram_session_cookie(self) -> bool:
        try:
            cookies = self.command("Network.getAllCookies").get("cookies") or []
        except CdpError:
            cookies = self.command("Storage.getCookies").get("cookies") or []
        for cookie in cookies:
            if (
                str(cookie.get("name") or "") == "sessionid"
                and "instagram.com" in str(cookie.get("domain") or "")
                and bool(cookie.get("value"))
            ):
                return True
        return False


_STATE_EXPRESSION = r"""
(() => {
  const visible = (el) => {
    if (!el) return false;
    const s = getComputedStyle(el);
    const r = el.getBoundingClientRect();
    return s.visibility !== 'hidden' && s.display !== 'none' && r.width > 0 && r.height > 0;
  };
  const firstVisible = (selectors) => {
    for (const selector of selectors) {
      const element = [...document.querySelectorAll(selector)].find(visible);
      if (element) return element;
    }
    return null;
  };
  const username = firstVisible([
    'input[name="email"]',
    'input[name="username"]',
    'input[autocomplete~="username"]'
  ]);
  const password = firstVisible([
    'input[name="pass"]',
    'input[type="password"][autocomplete="current-password"]',
    'input[type="password"]'
  ]);
  const code = firstVisible([
    'input[autocomplete="one-time-code"]',
    'input[name="verificationCode"]',
    'input[name="security_code"]',
    'input[inputmode="numeric"]'
  ]);
  const submit = firstVisible([
    'input[type="submit"]',
    'button[type="submit"]'
  ]);
  const textFor = (element) => {
    if (!element) return '';
    let node = element;
    for (let i = 0; i < 5 && node; i++, node = node.parentElement) {
      const text = (node.innerText || '').trim();
      if (text.length >= 8 && text.length <= 900) return text;
    }
    return '';
  };
  const alerts = [...document.querySelectorAll('[role="alert"],[aria-live="assertive"],[aria-live="polite"]')]
    .filter(visible)
    .map(x => (x.innerText || '').trim())
    .filter(Boolean);
  return {
    url: location.href,
    path: location.pathname,
    title: document.title,
    hasUsername: !!username,
    hasPassword: !!password,
    hasCode: !!code,
    hasSubmit: !!submit,
    instagramText: textFor(code),
    feedbackText: alerts.slice(0, 3).join('\n')
  };
})()
"""


def classify_instagram_state(cdp: ChromeDevTools) -> dict[str, Any]:
    dom = cdp.evaluate(_STATE_EXPRESSION) or {}
    url = str(dom.get("url") or "")
    path = str(dom.get("path") or "")
    has_session = cdp.has_instagram_session_cookie()

    if has_session and "instagram.com" in url:
        state = "connected"
    elif dom.get("hasCode"):
        state = "code_required"
    elif "/challenge/" in path or "/checkpoint/" in path:
        state = "challenge_required"
    elif dom.get("hasUsername") and dom.get("hasPassword"):
        state = "login_required"
    elif "/accounts/login" in path:
        state = "login_required"
    else:
        state = "unknown"

    return {
        "authState": state,
        "url": url,
        "title": dom.get("title") or "",
        "instagramText": dom.get("instagramText") or "",
        "feedbackText": dom.get("feedbackText") or "",
        "hasSession": has_session,
    }


def _js_string(value: str) -> str:
    return json.dumps(value)


def submit_login(cdp: ChromeDevTools, username: str, password: str) -> None:
    expression = f"""
(() => {{
  const username = document.querySelector('input[name="email"],input[name="username"],input[autocomplete~="username"]');
  const password = document.querySelector('input[name="pass"],input[type="password"][autocomplete="current-password"],input[type="password"]');
  const submit = document.querySelector('input[type="submit"],button[type="submit"]');
  if (!username || !password || !submit) return {{ok:false,reason:'login_form_missing'}};
  const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
  const setValue = (el, value) => {{
    setter.call(el, value);
    el.dispatchEvent(new Event('input', {{bubbles:true}}));
    el.dispatchEvent(new Event('change', {{bubbles:true}}));
  }};
  setValue(username, {_js_string(username)});
  setValue(password, {_js_string(password)});
  submit.click();
  return {{ok:true}};
}})()
"""
    result = cdp.evaluate(expression) or {}
    if not result.get("ok"):
        raise CdpError(str(result.get("reason") or "Instagram login form is unavailable"))


def submit_code(cdp: ChromeDevTools, code: str) -> None:
    expression = f"""
(() => {{
  const input = document.querySelector('input[autocomplete="one-time-code"],input[name="verificationCode"],input[name="security_code"],input[inputmode="numeric"]');
  const submit = document.querySelector('input[type="submit"],button[type="submit"]');
  if (!input || !submit) return {{ok:false,reason:'verification_form_missing'}};
  const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set;
  setter.call(input, {_js_string(code)});
  input.dispatchEvent(new Event('input', {{bubbles:true}}));
  input.dispatchEvent(new Event('change', {{bubbles:true}}));
  submit.click();
  return {{ok:true}};
}})()
"""
    result = cdp.evaluate(expression) or {}
    if not result.get("ok"):
        raise CdpError(str(result.get("reason") or "Instagram verification form is unavailable"))


def wait_for_state(
    cdp: ChromeDevTools,
    *,
    previous: str | None = None,
    timeout: float = 18.0,
) -> dict[str, Any]:
    deadline = time.monotonic() + timeout
    last: dict[str, Any] | None = None
    while time.monotonic() < deadline:
        try:
            current = classify_instagram_state(cdp)
            last = current
            if current["authState"] == "connected":
                return current
            if previous is None or current["authState"] != previous:
                return current
            if current.get("feedbackText"):
                return current
        except Exception:
            pass
        time.sleep(0.35)
    if last is not None:
        return last
    raise CdpError("Instagram did not reach a readable authentication state")
