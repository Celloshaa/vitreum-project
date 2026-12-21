from __future__ import annotations

import json
import math
import os
import secrets
import threading
import time
import urllib.request
import uuid
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Callable

import uvicorn
import websocket
from fastapi import FastAPI, Header, HTTPException
from pydantic import BaseModel, Field

from flame_route_runtime import FlameRouteAdapter
from transient_device_profile import (
    DESKTOP,
    MOBILE_SECOND_LOGIN,
    DeviceProfileError,
    normalize_device_descriptor,
    validate_launch_mode,
)
from vitreum.browser import VitreumBrowserRuntime
from vitreum.browser.session import LoopbackSocks5Route


INSTAGRAM_URL = "https://www.instagram.com/accounts/login/"
LOGIN_SURFACE_SCRIPT = r"""
(() => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== "hidden" && style.display !== "none" &&
      rect.width > 0 && rect.height > 0;
  };
  const username = [...document.querySelectorAll(
    'input[name="username"],input[name="email"],input[autocomplete~="username"]'
  )].find(visible);
  const password = [...document.querySelectorAll('input[type="password"]')].find(visible);
  const code = [...document.querySelectorAll(
    'input[autocomplete="one-time-code"],input[name="verificationCode"],' +
    'input[name="security_code"],input[inputmode="numeric"]'
  )].find(visible);
  const entry = [...document.querySelectorAll('button, [role="button"]')].find((el) => {
    if (!visible(el)) return false;
    const label = (el.innerText || el.getAttribute("aria-label") || "")
      .replace(/\s+/g, " ").trim().toLowerCase();
    return label === "log in";
  });
  return {
    href: location.href,
    ready: document.readyState,
    login: Boolean(username && password),
    code: Boolean(code),
    entry: Boolean(entry),
  };
})()
"""
LANDING_LOGIN_BUTTON_SCRIPT = r"""
(() => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== "hidden" && style.display !== "none" &&
      rect.width > 0 && rect.height > 0;
  };
  const button = [...document.querySelectorAll('button, [role="button"]')].find((el) => {
    if (!visible(el)) return false;
    const label = (el.innerText || el.getAttribute("aria-label") || "")
      .replace(/\s+/g, " ").trim().toLowerCase();
    return label === "log in";
  });
  if (!button) return null;
  const rect = button.getBoundingClientRect();
  return { x: rect.left + rect.width / 2, y: rect.top + rect.height / 2 };
})()
"""
LOGIN_FORM_WAIT_SCRIPT = r"""
(() => new Promise((resolve) => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== "hidden" && style.display !== "none" &&
      rect.width > 0 && rect.height > 0;
  };
  const inspect = () => {
    const username = [...document.querySelectorAll(
      'input[name="username"],input[name="email"],input[autocomplete~="username"]'
    )].find(visible);
    const password = [...document.querySelectorAll('input[type="password"]')].find(visible);
    const code = [...document.querySelectorAll(
      'input[autocomplete="one-time-code"],input[name="verificationCode"],' +
      'input[name="security_code"],input[inputmode="numeric"]'
    )].find(visible);
    return { login: Boolean(username && password), code: Boolean(code) };
  };
  let observer = null;
  const settle = () => {
    const state = inspect();
    if (!state.login && !state.code) return false;
    if (observer) observer.disconnect();
    resolve(state);
    return true;
  };
  observer = new MutationObserver(settle);
  if (!settle()) {
    observer.observe(document.documentElement, {
      childList: true,
      subtree: true,
      attributes: true,
    });
  }
}))()
"""
DEFAULT_HOST = "127.0.0.1"
DEFAULT_PORT = 1811
DEFAULT_PROJECTION_TIMEOUT_SECONDS = 12.0
DEFAULT_CDP_TIMEOUT_SECONDS = 6.0
DEFAULT_CDP_READY_TIMEOUT_SECONDS = 12.0
DEFAULT_CDP_NAVIGATION_TIMEOUT_SECONDS = 24.0
DEFAULT_CDP_READY_RETRY_SECONDS = 0.08
DEFAULT_IDLE_TIMEOUT_SECONDS = 300.0
STATE = Path(__file__).resolve().parent / ".state"


def _new_correlation_id() -> str:
    return uuid.uuid4().hex


def _elapsed_ms(started: float) -> float:
    return round((time.monotonic() - started) * 1000, 1)


def _error_reason(exc: BaseException) -> str:
    if isinstance(exc, ViewerError):
        return exc.code
    message = str(exc)
    if message and len(message) <= 64 and all(ch.isalnum() or ch in "_.-" for ch in message):
        return message
    return type(exc).__name__


def _log_event(event: str, correlation_id: str, **fields: Any) -> None:
    record = {
        "ts": datetime.now(timezone.utc).isoformat(timespec="milliseconds").replace("+00:00", "Z"),
        "event": event,
        "correlationId": correlation_id,
        **fields,
    }
    print(json.dumps(record, separators=(",", ":"), ensure_ascii=True), flush=True)


class ViewerError(RuntimeError):
    def __init__(self, code: str, message: str, *, status: int = 409) -> None:
        super().__init__(message)
        self.code = code
        self.message = message
        self.status = status


class ProjectionGateway:
    """Loopback client for the short-lived Chromium surface relay."""

    def __init__(
        self,
        base_url: str,
        secret: str,
        *,
        timeout: float = DEFAULT_PROJECTION_TIMEOUT_SECONDS,
    ) -> None:
        self.base_url = base_url.rstrip("/")
        self.secret = secret
        self.timeout = float(timeout)
        if not math.isfinite(self.timeout) or self.timeout <= 0:
            raise ValueError("timeout must be positive")

    def _request(self, path: str, payload: dict[str, Any]) -> dict[str, Any]:
        body = json.dumps(payload, separators=(",", ":")).encode("utf-8")
        request = urllib.request.Request(
            f"{self.base_url}{path}",
            data=body,
            method="POST",
            headers={
                "Content-Type": "application/json",
                "X-Vitreum-Browser-Bridge-Secret": self.secret,
            },
        )
        try:
            with urllib.request.urlopen(request, timeout=self.timeout) as response:
                parsed = json.loads(response.read().decode("utf-8"))
        except Exception as exc:
            raise ViewerError(
                "projection_unavailable",
                "The Instagram projection is unavailable",
                status=503,
            ) from exc
        if not isinstance(parsed, dict):
            raise ViewerError("projection_unavailable", "Invalid projection response", status=503)
        return parsed

    def start(
        self,
        debugging_port: int,
        target_id: str,
        *,
        profile_id: str,
        mode: str,
        device_profile: dict[str, Any] | None = None,
        correlation_id: str = "",
    ) -> str:
        payload: dict[str, Any] = {
            "debuggingPort": int(debugging_port),
            "targetId": str(target_id),
            "profileId": str(profile_id),
            "mode": str(mode),
        }
        if device_profile is not None:
            payload["deviceProfile"] = device_profile
        if correlation_id:
            payload["correlationId"] = correlation_id
        response = self._request("/internal/start", payload)
        projection_path = str(response.get("projectionPath") or "").strip()
        if not projection_path.startswith("/vitreum-browser-projection/"):
            raise ViewerError("projection_unavailable", "Invalid projection lease", status=503)
        return projection_path

    def stop(self, projection_path: str | None = None) -> None:
        payload: dict[str, Any] = {}
        if projection_path:
            payload["projectionPath"] = str(projection_path)
        self._request("/internal/stop", payload)


class CdpViewer:
    """Small, page-scoped CDP client for the active Vitreum Browser slot."""

    def __init__(
        self,
        port: int,
        *,
        timeout: float = DEFAULT_CDP_TIMEOUT_SECONDS,
        navigation_timeout: float = DEFAULT_CDP_NAVIGATION_TIMEOUT_SECONDS,
        ready_timeout: float = DEFAULT_CDP_READY_TIMEOUT_SECONDS,
        ready_retry: float = DEFAULT_CDP_READY_RETRY_SECONDS,
    ) -> None:
        self.port = int(port)
        self.timeout = float(timeout)
        self.navigation_timeout = float(navigation_timeout)
        self.ready_timeout = float(ready_timeout)
        self.ready_retry = float(ready_retry)
        for name, value in (
            ("timeout", self.timeout),
            ("navigation_timeout", self.navigation_timeout),
            ("ready_timeout", self.ready_timeout),
            ("ready_retry", self.ready_retry),
        ):
            if not math.isfinite(value) or value <= 0:
                raise ValueError(f"{name} must be positive")
        self._seq = 0
        self._browser_ws_url: str | None = None
        self._page_target_id: str | None = None
        self._session_id: str | None = None
        self._command_lock = threading.RLock()
        self._connection: Any | None = None

    def _json(self, path: str) -> Any:
        with urllib.request.urlopen(
            f"http://127.0.0.1:{self.port}{path}",
            timeout=self.timeout,
        ) as response:
            return json.loads(response.read().decode("utf-8"))

    def wait_ready(self, timeout: float | None = None) -> None:
        wait_timeout = self.ready_timeout if timeout is None else float(timeout)
        if not math.isfinite(wait_timeout) or wait_timeout <= 0:
            raise ValueError("timeout must be positive")
        deadline = time.monotonic() + wait_timeout
        while time.monotonic() < deadline:
            try:
                self._discover_browser_ws_url()
                self._discover_page_target()
                return
            except Exception:
                if time.monotonic() >= deadline:
                    break
                time.sleep(self.ready_retry)
        raise ViewerError("cdp_not_ready", "Browser viewer did not become ready", status=503)

    def _discover_browser_ws_url(self) -> str:
        if self._browser_ws_url:
            return self._browser_ws_url
        version = self._json("/json/version")
        value = str(version.get("webSocketDebuggerUrl") or "")
        if not value:
            raise ViewerError("cdp_not_ready", "Browser viewer did not become ready", status=503)
        self._browser_ws_url = value
        return value

    def _discover_page_target(self) -> str:
        if self._page_target_id:
            return self._page_target_id

        targets = self._json("/json/list")
        for target in targets:
            if target.get("type") != "page":
                continue
            target_id = str(target.get("id") or "")
            if not target_id:
                continue
            if "instagram.com" in str(target.get("url") or ""):
                self._page_target_id = target_id
                return target_id
        for target in targets:
            if target.get("type") == "page" and str(target.get("id") or ""):
                self._page_target_id = str(target["id"])
                return self._page_target_id
        raise ViewerError("page_missing", "No browser page target is available", status=503)

    def target_id(self) -> str:
        return self._discover_page_target()

    def _connection_locked(self) -> Any:
        connection = self._connection
        if connection is not None and getattr(connection, "connected", True):
            return connection
        if connection is not None:
            try:
                connection.close()
            except Exception:
                pass
        self._connection = None
        self._session_id = None

        target_id = self._discover_page_target()
        ws_url = self._discover_browser_ws_url()
        try:
            connection = websocket.create_connection(
                ws_url,
                timeout=self.timeout,
                suppress_origin=True,
            )
        except ViewerError:
            raise
        except (OSError, websocket.WebSocketException) as exc:
            raise ViewerError(
                "cdp_unavailable",
                "Browser viewer is unavailable",
                status=503,
            ) from exc

        try:
            self._seq += 1
            message_id = self._seq
            connection.send(
                json.dumps(
                    {
                        "id": message_id,
                        "method": "Target.attachToTarget",
                        "params": {"targetId": target_id, "flatten": True},
                    }
                )
            )
            deadline = time.monotonic() + self.timeout
            session_id = ""
            while time.monotonic() < deadline:
                try:
                    raw = connection.recv()
                except websocket.WebSocketTimeoutException:
                    continue
                if not raw:
                    continue
                reply = json.loads(raw)
                if not isinstance(reply, dict) or reply.get("id") != message_id:
                    continue
                if "error" in reply:
                    error = reply["error"]
                    message = error.get("message") if isinstance(error, dict) else error
                    raise ViewerError("cdp_error", str(message), status=503)
                result = reply.get("result") or {}
                session_id = str(result.get("sessionId") or "").strip()
                break
            if not session_id:
                raise ViewerError(
                    "cdp_unavailable",
                    "Browser page target session is unavailable",
                    status=503,
                )
        except ViewerError:
            try:
                connection.close()
            except Exception:
                pass
            raise
        except websocket.WebSocketTimeoutException as exc:
            try:
                connection.close()
            except Exception:
                pass
            raise ViewerError("cdp_timeout", "Browser viewer did not become ready", status=503) from exc
        except (OSError, websocket.WebSocketException) as exc:
            try:
                connection.close()
            except Exception:
                pass
            raise ViewerError(
                "cdp_unavailable",
                "Browser viewer is unavailable",
                status=503,
            ) from exc
        except json.JSONDecodeError as exc:
            try:
                connection.close()
            except Exception:
                pass
            raise ViewerError("cdp_error", "Invalid browser response", status=503) from exc

        self._connection = connection
        self._session_id = session_id
        return connection

    def _drop_connection_locked(self) -> None:
        connection = self._connection
        self._connection = None
        self._session_id = None
        if connection is not None:
            try:
                connection.close()
            except Exception:
                pass

    def close(self) -> None:
        with self._command_lock:
            self._drop_connection_locked()

    def navigate(self, url: str) -> None:
        try:
            with self._command_lock:
                connection = self._connection_locked()
                events: list[dict[str, Any]] = []
                replies: dict[int, dict[str, Any]] = {}
                deadline = time.monotonic() + self.navigation_timeout

                def receive_one() -> None:
                    while time.monotonic() < deadline:
                        try:
                            raw = connection.recv()
                        except websocket.WebSocketTimeoutException:
                            continue
                        if not raw:
                            continue
                        message = json.loads(raw)
                        if not isinstance(message, dict):
                            continue
                        if "id" in message:
                            replies[int(message["id"])] = message
                        elif "method" in message:
                            events.append(message)
                        return
                    raise ViewerError(
                        "navigation_timeout",
                        "Instagram login page did not become ready",
                        status=503,
                    )

                def send_command(method: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
                    self._seq += 1
                    message_id = self._seq
                    payload: dict[str, Any] = {
                        "id": message_id,
                        "method": method,
                        "params": params or {},
                    }
                    if self._session_id:
                        payload["sessionId"] = self._session_id
                    connection.send(json.dumps(payload))
                    while message_id not in replies:
                        receive_one()
                    reply = replies.pop(message_id)
                    if "error" in reply:
                        error = reply["error"]
                        message = error.get("message") if isinstance(error, dict) else error
                        raise ViewerError("cdp_error", str(message), status=503)
                    return dict(reply.get("result") or {})

                def wait_lifecycle(name: str, frame_id: str, loader_id: str) -> None:
                    while True:
                        for index, event in enumerate(events):
                            if event.get("method") != "Page.lifecycleEvent":
                                continue
                            params = event.get("params") or {}
                            if params.get("name") != name:
                                continue
                            if frame_id and str(params.get("frameId") or "") != frame_id:
                                continue
                            if loader_id and str(params.get("loaderId") or "") != loader_id:
                                continue
                            events.pop(index)
                            return
                        receive_one()

                send_command("Page.enable")
                send_command("Page.setLifecycleEventsEnabled", {"enabled": True})
                navigation = send_command("Page.navigate", {"url": url})
                frame_id = str(navigation.get("frameId") or "")
                loader_id = str(navigation.get("loaderId") or "")
                wait_lifecycle("networkIdle", frame_id, loader_id)
        except ViewerError:
            with self._command_lock:
                self._drop_connection_locked()
            raise
        except websocket.WebSocketTimeoutException as exc:
            with self._command_lock:
                self._drop_connection_locked()
            raise ViewerError(
                "navigation_timeout",
                "Instagram login page did not become ready",
                status=503,
            ) from exc
        except (OSError, websocket.WebSocketException) as exc:
            with self._command_lock:
                self._drop_connection_locked()
            raise ViewerError(
                "cdp_unavailable",
                "Browser viewer is unavailable",
                status=503,
            ) from exc
        except json.JSONDecodeError as exc:
            with self._command_lock:
                self._drop_connection_locked()
            raise ViewerError(
                "cdp_error",
                "Invalid browser response",
                status=503,
            ) from exc

        surface = self._login_surface()
        current = str(surface.get("href") or "")
        if not (
            current.startswith("https://www.instagram.com/")
            and "zernio.com" not in current
            and "/oauth/" not in current
            and surface.get("ready") == "complete"
        ):
            raise ViewerError(
                "navigation_timeout",
                "Instagram login page did not become ready",
                status=503,
            )
        if bool(surface.get("login") or surface.get("code")):
            return
        if current.startswith("https://www.instagram.com/accounts/login"):
            if bool(surface.get("entry")) and self._click_landing_login_entry():
                observed = self.evaluate(LOGIN_FORM_WAIT_SCRIPT)
                if isinstance(observed, dict) and bool(observed.get("login") or observed.get("code")):
                    return
            raise ViewerError(
                "navigation_timeout",
                "Instagram login page did not become ready",
                status=503,
            )

    def command(self, method: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
        with self._command_lock:
            self._seq += 1
            message_id = self._seq
            deadline = time.monotonic() + self.timeout
            try:
                connection = self._connection_locked()
                payload: dict[str, Any] = {
                    "id": message_id,
                    "method": method,
                    "params": params or {},
                }
                if self._session_id:
                    payload["sessionId"] = self._session_id
                connection.send(json.dumps(payload))
                while time.monotonic() < deadline:
                    try:
                        raw = connection.recv()
                    except websocket.WebSocketTimeoutException:
                        continue
                    if not raw:
                        continue
                    reply = json.loads(raw)
                    if not isinstance(reply, dict) or reply.get("id") != message_id:
                        continue
                    if "error" in reply:
                        error = reply["error"]
                        message = error.get("message") if isinstance(error, dict) else error
                        raise ViewerError("cdp_error", str(message), status=503)
                    return dict(reply.get("result") or {})
                self._drop_connection_locked()
                raise ViewerError(
                    "cdp_timeout",
                    f"Timed out waiting for CDP command {method}",
                    status=503,
                )
            except ViewerError:
                raise
            except websocket.WebSocketTimeoutException as exc:
                self._drop_connection_locked()
                raise ViewerError(
                    "cdp_timeout",
                    f"Timed out waiting for CDP command {method}",
                    status=503,
                ) from exc
            except (OSError, websocket.WebSocketException) as exc:
                self._drop_connection_locked()
                raise ViewerError(
                    "cdp_unavailable",
                    "Browser viewer is unavailable",
                    status=503,
                ) from exc
            except json.JSONDecodeError as exc:
                self._drop_connection_locked()
                raise ViewerError(
                    "cdp_error",
                    "Invalid browser response",
                    status=503,
                ) from exc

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
        return remote.get("value")

    def current_url(self) -> str:
        return str(self.evaluate("location.href") or "")

    def has_instagram_session_cookie(self) -> bool:
        try:
            cookies = self.command("Network.getAllCookies").get("cookies") or []
        except ViewerError:
            cookies = self.command("Storage.getCookies").get("cookies") or []
        return any(
            str(cookie.get("name") or "") == "sessionid"
            and "instagram.com" in str(cookie.get("domain") or "")
            and bool(cookie.get("value"))
            for cookie in cookies
        )

    def _click_landing_login_entry(self) -> bool:
        point = self.evaluate(LANDING_LOGIN_BUTTON_SCRIPT)
        if not isinstance(point, dict):
            return False
        x = point.get("x")
        y = point.get("y")
        if not isinstance(x, (int, float)) or not isinstance(y, (int, float)):
            return False
        position = {"x": float(x), "y": float(y)}
        self.command(
            "Input.dispatchMouseEvent",
            {"type": "mousePressed", **position, "button": "left", "clickCount": 1},
        )
        self.command(
            "Input.dispatchMouseEvent",
            {"type": "mouseReleased", **position, "button": "left", "clickCount": 1},
        )
        return True

    def _login_surface(self) -> dict[str, Any]:
        result = self.evaluate(LOGIN_SURFACE_SCRIPT)
        return dict(result) if isinstance(result, dict) else {}

    def visible_login_form(self) -> bool:
        surface = self._login_surface()
        return bool(surface.get("login") or surface.get("code"))

    def visible_challenge(self) -> bool:
        expression = r"""
(() => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== 'hidden' && style.display !== 'none' &&
      rect.width > 0 && rect.height > 0;
  };
  const code = [...document.querySelectorAll(
    'input[autocomplete="one-time-code"],input[name="verificationCode"],' +
    'input[name="security_code"],input[inputmode="numeric"]'
  )].find(visible);
  const captchaFrame = [...document.querySelectorAll(
    'iframe[src*="recaptcha" i],iframe[src*="hcaptcha" i],iframe[src*="arkose" i],' +
    'iframe[src*="funcaptcha" i],iframe[src*="challenges.cloudflare.com" i],' +
    'iframe[title*="captcha" i],iframe[title*="challenge" i]'
  )].some(visible);
  const captchaElement = [...document.querySelectorAll(
    '[class*="captcha" i],[id*="captcha" i],[data-testid*="captcha" i]'
  )].some(visible);
  const text = (document.body?.innerText || '').toLowerCase();
  const challengePhrases = [
    'check your whatsapp',
    'enter the code',
    'verification code',
    'security code',
    'confirmation code',
    'we sent a code',
    'confirm it’s you',
    "confirm it's you",
    'help us confirm',
    'captcha',
    'verify you are human',
    'verify that you are human',
    "i'm not a robot",
    'i’m not a robot',
    'complete the captcha',
    'enter the characters you see',
    'security check'
  ];
  return !!code || captchaFrame || captchaElement ||
    challengePhrases.some((phrase) => text.includes(phrase));
})()
"""
        return bool(self.evaluate(expression))

    def login_in_progress(self) -> bool:
        if self.visible_challenge():
            return True
        expression = r"""
(() => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== 'hidden' && style.display !== 'none' &&
      rect.width > 0 && rect.height > 0;
  };
  const populated = (el) => visible(el) && typeof el.value === 'string' &&
    el.value.trim().length > 0;
  const username = [...document.querySelectorAll(
    'input[name="username"],input[name="email"],input[autocomplete~="username"]'
  )].some(populated);
  const password = [...document.querySelectorAll('input[type="password"]')].some(populated);
  const code = [...document.querySelectorAll(
    'input[autocomplete="one-time-code"],input[name="verificationCode"],' +
    'input[name="security_code"],input[inputmode="numeric"]'
  )].some(populated);
  return username || password || code;
})()
"""
        return bool(self.evaluate(expression))

    def authenticated_identity(self) -> dict[str, str] | None:
        try:
            cookies = self.command("Network.getAllCookies").get("cookies") or []
        except ViewerError:
            cookies = self.command("Storage.getCookies").get("cookies") or []

        instagram = [
            cookie
            for cookie in cookies
            if "instagram.com" in str(cookie.get("domain") or "")
        ]
        session = next(
            (str(cookie.get("value") or "").strip() for cookie in instagram
             if str(cookie.get("name") or "") == "sessionid"),
            "",
        )
        cookie_user_id = next(
            (str(cookie.get("value") or "").strip() for cookie in instagram
             if str(cookie.get("name") or "") == "ds_user_id"),
            "",
        )
        if not session or not cookie_user_id:
            return None

        expression = f"""
(async () => {{
  try {{
    const response = await fetch('/api/v1/users/{cookie_user_id}/info/', {{
      credentials: 'include',
      cache: 'no-store',
      headers: {{ 'X-Requested-With': 'XMLHttpRequest' }}
    }});
    if (!response.ok) return null;
    const payload = await response.json();
    const user = payload?.user || payload;
    const instagramUserId = user?.pk ?? user?.id;
    const username = user?.username;
    if (instagramUserId == null || username == null) return null;
    return {{
      instagramUserId: String(instagramUserId),
      username: String(username),
      metaUserId: user?.fbid_v2 == null ? '' : String(user.fbid_v2)
    }};
  }} catch {{
    return null;
  }}
}})()
"""
        try:
            value = self.evaluate(expression) or {}
        except ViewerError:
            return None
        if not isinstance(value, dict):
            return None
        instagram_user_id = str(value.get("instagramUserId") or "").strip()
        username = str(value.get("username") or "").strip()
        meta_user_id = str(value.get("metaUserId") or "").strip()
        if instagram_user_id != cookie_user_id or not username:
            return None
        return {
            "instagramUserId": instagram_user_id,
            "username": username,
            "metaUserId": meta_user_id,
        }

    def clear_instagram_auth(self, *, strict: bool = False) -> None:
        try:
            cookies = self.command("Network.getAllCookies").get("cookies") or []
            for cookie in cookies:
                domain = str(cookie.get("domain") or "")
                if "instagram.com" not in domain:
                    continue
                self.command(
                    "Network.deleteCookies",
                    {
                        "name": str(cookie.get("name") or ""),
                        "domain": domain,
                        "path": str(cookie.get("path") or "/"),
                    },
                )
            for origin in ("https://www.instagram.com", "https://instagram.com"):
                self.command(
                    "Storage.clearDataForOrigin",
                    {"origin": origin, "storageTypes": "all"},
                )
        except Exception as exc:
            if strict:
                raise ViewerError(
                    "auth_clear_failed",
                    "Instagram login state could not be cleared",
                    status=503,
                ) from exc

def _normalized_username(value: str) -> str:
    return value.strip().lstrip("@").casefold()


@dataclass
class ActiveViewer:
    profile_id: str
    expected_username: str
    expected_platform_user_id: str
    cdp: Any
    projection_path: str
    runtime: Any
    route: Any
    verified_username: str | None = None
    correlation_id: str = ""
    started_monotonic: float = 0.0
    last_observed_state: str | None = None
    viewer_count: int = 0
    grace_timer: threading.Timer | None = None
    presence_epoch: str | None = None
    presence_revision: int = 0
    mode: str = MOBILE_SECOND_LOGIN
    device_profile: dict[str, Any] | None = None


class VitreumBrowserViewerManager:
    """Own independent short-lived viewers per customer browser profile.

    Each active Vitreum Browser login gets its own on-demand browser runtime, route
    adapter and projection lease. Different customer profiles can start and
    stop concurrently without an application-level queue or single-slot cap;
    only operations on the same profile are serialized by a per-profile lock.
    Verified sessions are checkpointed and the browser/projection are stopped
    immediately.
    """

    def __init__(
        self,
        runtime: Any | None = None,
        *,
        runtime_factory: Callable[[], Any] | None = None,
        route_factory: Callable[[], Any],
        cdp_factory: Callable[[int], Any] = CdpViewer,
        projection_gateway: Any | None = None,
        idle_timeout_seconds: float = DEFAULT_IDLE_TIMEOUT_SECONDS,
    ) -> None:
        if not math.isfinite(float(idle_timeout_seconds)) or float(idle_timeout_seconds) <= 0:
            raise ValueError("idle_timeout_seconds must be positive")
        if runtime_factory is None:
            if runtime is None:
                raise ValueError("runtime or runtime_factory is required")
            runtime_factory = lambda: runtime
        if runtime is None:
            runtime = runtime_factory()
        self.runtime = runtime
        self._runtime_factory = runtime_factory
        self.route_factory = route_factory
        self.cdp_factory = cdp_factory
        self.projection_gateway = projection_gateway
        self.idle_timeout_seconds = float(idle_timeout_seconds)
        self._lock = threading.RLock()
        self._profile_locks: dict[str, threading.Lock] = {}
        self._sessions: dict[str, ActiveViewer] = {}
        self._terminal: dict[str, dict[str, Any]] = {}

    def _profile_lock(self, profile_id: str) -> threading.Lock:
        with self._lock:
            return self._profile_locks.setdefault(profile_id, threading.Lock())

    def _record_state(self, active: ActiveViewer, state: str) -> None:
        if active.last_observed_state == state:
            return
        active.last_observed_state = state
        _log_event(
            "browser.viewer.state",
            active.correlation_id,
            profileId=active.profile_id,
            state=state,
            sinceStartMs=_elapsed_ms(active.started_monotonic),
        )

    def _profile_stored(self, profile_id: str) -> bool:
        try:
            profile_exists = getattr(self.runtime.controller, "profile_exists", None)
            if callable(profile_exists):
                return bool(profile_exists(profile_id))
            return self.runtime.controller.profile_dir(profile_id).exists()
        except Exception:
            return False

    def _controller_for(self, runtime: Any | None = None) -> Any | None:
        target = runtime if runtime is not None else self.runtime
        return getattr(target, "controller", None)

    def _read_verified_platform_user_id(
        self,
        profile_id: str,
        *,
        runtime: Any | None = None,
    ) -> str | None:
        controller = self._controller_for(runtime)
        reader = getattr(controller, "auth_platform_user_id", None)
        if not callable(reader):
            return None
        try:
            platform_user_id = reader(profile_id)
        except Exception:
            return None
        if not isinstance(platform_user_id, str) or not platform_user_id.strip():
            return None
        return platform_user_id.strip()

    def _verified_auth_valid(
        self,
        profile_id: str,
        expected_platform_user_id: str,
        *,
        runtime: Any | None = None,
    ) -> bool:
        controller = self._controller_for(runtime)
        validator = getattr(controller, "verified_auth_valid", None)
        if not callable(validator):
            return False
        try:
            return bool(validator(profile_id, expected_platform_user_id))
        except Exception:
            return False

    def _record_verified_auth(
        self,
        profile_id: str,
        platform_user_id: str,
        *,
        runtime: Any | None = None,
    ) -> None:
        controller = self._controller_for(runtime)
        recorder = getattr(controller, "record_verified_auth", None)
        if not callable(recorder):
            raise ViewerError(
                "profile_state_unavailable",
                "Verified Instagram session state could not be stored",
                status=503,
            )
        try:
            recorder(profile_id, platform_user_id)
        except Exception as exc:
            raise ViewerError(
                "profile_state_unavailable",
                "Verified Instagram session state could not be stored",
                status=503,
            ) from exc

    def _clear_verified_auth(
        self,
        profile_id: str,
        *,
        runtime: Any | None = None,
        strict: bool = False,
        correlation_id: str = "",
    ) -> None:
        controller = self._controller_for(runtime)
        clearer = getattr(controller, "clear_verified_auth", None)
        if not callable(clearer):
            return
        try:
            clearer(profile_id)
        except Exception as exc:
            _log_event(
                "browser.auth_marker.clear_failed",
                correlation_id or _new_correlation_id(),
                profileId=profile_id,
                reason=_error_reason(exc),
            )
            if strict:
                raise ViewerError(
                    "profile_state_unavailable",
                    "Instagram login state could not be cleared",
                    status=503,
                ) from exc

    def _status_payload(
        self,
        profile_id: str,
        expected_username: str,
        state: str,
        *,
        viewer_active: bool,
        projection_path: str | None = None,
    ) -> dict[str, Any]:
        return {
            "state": state,
            "viewerActive": viewer_active,
            "profileStored": self._profile_stored(profile_id),
            "expectedUsername": expected_username,
            "projectionPath": projection_path if viewer_active else None,
        }

    def _close_cdp(self, active: ActiveViewer) -> None:
        close = getattr(active.cdp, "close", None)
        if callable(close):
            try:
                close()
            except Exception:
                pass

    def _cancel_grace_timer(self, active: ActiveViewer) -> None:
        with self._lock:
            timer = active.grace_timer
            active.grace_timer = None
        if timer is not None:
            timer.cancel()

    def _start_grace_timer(self, active: ActiveViewer) -> bool:
        with self._lock:
            if self._sessions.get(active.profile_id) is not active:
                return False
            if active.viewer_count > 0:
                return False
            if active.grace_timer is not None:
                return True
            holder: dict[str, threading.Timer] = {}

            def expire() -> None:
                timer = holder.get("timer")
                with self._profile_lock(active.profile_id):
                    with self._lock:
                        current = self._sessions.get(active.profile_id)
                        current_timer = active.grace_timer
                        if current is not active or timer is None or current_timer is not timer:
                            return
                        active.grace_timer = None
                    _log_event(
                        "browser.viewer.idle_timeout.expired",
                        active.correlation_id,
                        profileId=active.profile_id,
                    )
                    try:
                        self._finish(active, "closed")
                    except Exception as exc:
                        _log_event(
                            "browser.viewer.idle_timeout.failed",
                            active.correlation_id,
                            profileId=active.profile_id,
                            reason=_error_reason(exc),
                        )

            timer = threading.Timer(self.idle_timeout_seconds, expire)
            timer.daemon = True
            holder["timer"] = timer
            active.grace_timer = timer
            timer.start()
            return True

    def _finish(self, active: ActiveViewer, state: str) -> dict[str, Any]:
        self._cancel_grace_timer(active)
        finish_started = time.monotonic()
        with self._lock:
            if self._sessions.get(active.profile_id) is active:
                self._sessions.pop(active.profile_id, None)
        # The launch device profile exists only for this live attempt.
        active.device_profile = None
        _log_event(
            "browser.session.closing",
            active.correlation_id,
            profileId=active.profile_id,
            state=state,
        )
        if self.projection_gateway is not None:
            projection_started = time.monotonic()
            try:
                self.projection_gateway.stop(active.projection_path)
                _log_event(
                    "browser.projection.stopped",
                    active.correlation_id,
                    profileId=active.profile_id,
                    durationMs=_elapsed_ms(projection_started),
                )
            except Exception as exc:
                _log_event(
                    "browser.projection.stop_failed",
                    active.correlation_id,
                    profileId=active.profile_id,
                    reason=_error_reason(exc),
                    durationMs=_elapsed_ms(projection_started),
                )
        runtime_started = time.monotonic()
        try:
            active.runtime.stop()
        except Exception as exc:
            _log_event(
                "browser.runtime.stop_failed",
                active.correlation_id,
                profileId=active.profile_id,
                reason=_error_reason(exc),
                durationMs=_elapsed_ms(runtime_started),
                totalDurationMs=_elapsed_ms(finish_started),
            )
            self._close_cdp(active)
            with self._lock:
                self._terminal.pop(active.profile_id, None)
            raise ViewerError(
                "profile_state_unavailable",
                "Browser profile state could not be stored. Please try again.",
                status=503,
            ) from exc
        self._close_cdp(active)
        _log_event(
            "browser.runtime.stopped",
            active.correlation_id,
            profileId=active.profile_id,
            durationMs=_elapsed_ms(runtime_started),
        )
        if state == "authenticated":
            _log_event(
                "browser.checkpoint.completed",
                active.correlation_id,
                profileId=active.profile_id,
                durationMs=_elapsed_ms(runtime_started),
            )
            try:
                self._record_verified_auth(
                    active.profile_id,
                    active.expected_platform_user_id,
                    runtime=active.runtime,
                )
            except ViewerError as exc:
                _log_event(
                    "browser.auth_marker.failed",
                    active.correlation_id,
                    profileId=active.profile_id,
                    reason=exc.code,
                    durationMs=_elapsed_ms(finish_started),
                )
                with self._lock:
                    self._terminal.pop(active.profile_id, None)
                raise
        payload = self._status_payload(
            active.profile_id,
            active.expected_username,
            state,
            viewer_active=False,
        )
        _log_event(
            "browser.session.closed",
            active.correlation_id,
            profileId=active.profile_id,
            state=state,
            profileStored=payload["profileStored"],
            durationMs=_elapsed_ms(finish_started),
            totalDurationMs=_elapsed_ms(active.started_monotonic),
        )
        with self._lock:
            self._terminal[active.profile_id] = payload
        return payload

    def _inspect(self, active: ActiveViewer) -> dict[str, Any]:
        try:
            browser_state = active.runtime.session.state()
        except Exception as exc:
            self._finish(active, "unavailable")
            raise ViewerError("runtime_unavailable", "Browser runtime is unavailable", status=503) from exc

        if browser_state is None:
            return self._finish(active, "closed")

        url = str(active.cdp.current_url() or "")
        path = url.split("instagram.com", 1)[-1] if "instagram.com" in url else url
        has_session = bool(active.cdp.has_instagram_session_cookie())

        visible_challenge = bool(active.cdp.visible_challenge()) if hasattr(active.cdp, "visible_challenge") else False
        if (
            "/challenge/" in path
            or "/checkpoint/" in path
            or "/two_factor" in path
            or visible_challenge
        ):
            self._record_state(active, "challenge_required")
            return self._status_payload(
                active.profile_id,
                active.expected_username,
                "challenge_required",
                viewer_active=True,
                projection_path=active.projection_path,
            )

        if active.verified_username and not has_session:
            self._clear_verified_auth(
                active.profile_id,
                runtime=active.runtime,
                correlation_id=active.correlation_id,
            )
            active.verified_username = None
        if active.verified_username and has_session:
            return self._finish(active, "authenticated")

        identity_probe = getattr(active.cdp, "authenticated_identity", None)
        observed_identity = identity_probe() if callable(identity_probe) else None
        if has_session and observed_identity:
            observed_username = str(observed_identity.get("username") or "").strip()
            # Zernio's provider platform user ID and Instagram web's internal
            # account IDs live in different ID spaces. Account binding is proven
            # by the authenticated current-user API matching the session cookie
            # and the exact Instagram username connected through Zernio.
            if _normalized_username(observed_username) != _normalized_username(active.expected_username):
                self._clear_verified_auth(
                    active.profile_id,
                    runtime=active.runtime,
                    correlation_id=active.correlation_id,
                )
                active.verified_username = None
                try:
                    active.cdp.clear_instagram_auth()
                finally:
                    return self._finish(active, "wrong_account")
            active.verified_username = observed_username
            # The session is verified. _finish stops the projection first, then
            # closes Chrome gracefully and checkpoints the stopped profile before
            # writing the durable auth marker and closing the session.
            return self._finish(active, "authenticated")

        if active.cdp.visible_login_form() and not has_session:
            self._record_state(active, "reauth_required")
            return self._status_payload(
                active.profile_id,
                active.expected_username,
                "reauth_required",
                viewer_active=True,
                projection_path=active.projection_path,
            )

        self._record_state(active, "viewer_active")
        return self._status_payload(
            active.profile_id,
            active.expected_username,
            "viewer_active",
            viewer_active=True,
            projection_path=active.projection_path,
        )

    def start(
        self,
        profile_id: str,
        expected_username: str,
        expected_platform_user_id: str,
        *,
        mode: str | None = None,
        device_descriptor: Any = None,
    ) -> dict[str, Any]:
        try:
            launch_mode = validate_launch_mode(mode)
        except DeviceProfileError as exc:
            raise ViewerError(
                "mode_invalid",
                "A valid browser launch mode is required",
                status=400,
            ) from exc
        profile_id = str(profile_id).strip()
        expected_username = str(expected_username).strip()
        expected_platform_user_id = str(expected_platform_user_id).strip()
        if not profile_id or not expected_username or not expected_platform_user_id:
            raise ViewerError("start_invalid", "Profile, expected username and platform user ID are required", status=400)

        started_monotonic = time.monotonic()
        correlation_id = _new_correlation_id()
        with self._profile_lock(profile_id):
            with self._lock:
                active = self._sessions.get(profile_id)
            if active is not None:
                if active.mode != launch_mode:
                    raise ViewerError(
                        "mode_conflict",
                        "Stop the current browser session before switching launch modes",
                        status=409,
                    )
                correlation_id = active.correlation_id or correlation_id
                _log_event(
                    "browser.activation.reused",
                    correlation_id,
                    profileId=profile_id,
                )
                if active.expected_platform_user_id != expected_platform_user_id:
                    self._clear_verified_auth(
                        profile_id,
                        runtime=active.runtime,
                        correlation_id=correlation_id,
                    )
                    try:
                        active.cdp.clear_instagram_auth()
                    finally:
                        return self._finish(active, "wrong_account")
                if active.viewer_count == 0:
                    self._start_grace_timer(active)
                return self._inspect(active)

            _log_event(
                "browser.activation.start",
                correlation_id,
                profileId=profile_id,
            )
            if launch_mode == MOBILE_SECOND_LOGIN and self._verified_auth_valid(
                profile_id,
                expected_platform_user_id,
            ):
                payload = self._status_payload(
                    profile_id,
                    expected_username,
                    "authenticated",
                    viewer_active=False,
                )
                with self._lock:
                    self._terminal[profile_id] = payload
                _log_event(
                    "browser.activation.verified",
                    correlation_id,
                    profileId=profile_id,
                    state="authenticated",
                    viewerActive=False,
                    durationMs=_elapsed_ms(started_monotonic),
                )
                return payload

            transient_profile: dict[str, Any] | None = None
            if launch_mode == MOBILE_SECOND_LOGIN:
                try:
                    transient_profile, derivation = normalize_device_descriptor(device_descriptor)
                except DeviceProfileError as exc:
                    raise ViewerError(
                        "device_descriptor_invalid",
                        "Browser device details are invalid",
                        status=400,
                    ) from exc
                _log_event(
                    "browser.device_profile.derived",
                    correlation_id,
                    profileId=profile_id,
                    derivation=derivation,
                )
            elif device_descriptor not in (None, {}):
                raise ViewerError(
                    "device_descriptor_invalid",
                    "Browser device details are not accepted for desktop mode",
                    status=400,
                )

            with self._lock:
                self._terminal.pop(profile_id, None)
            route: Any | None = None
            runtime: Any | None = None
            cdp: Any | None = None
            projection_path = ""
            stage = "runtime_start"
            stage_started = started_monotonic
            try:
                route = self.route_factory()
                runtime = self._runtime_factory()
                state = runtime.session.activate(
                    profile_id,
                    route=route,
                    start_url="about:blank",
                )
                _log_event(
                    "browser.runtime.ready",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(stage_started),
                )
                stage = "browser_readiness"
                stage_started = time.monotonic()
                cdp = self.cdp_factory(state.browser.debugging_port)
                cdp.wait_ready()
                _log_event(
                    "browser.readiness.ready",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(stage_started),
                )
                stage = "target_discovery"
                stage_started = time.monotonic()
                target_id = cdp.target_id()
                _log_event(
                    "browser.target.discovered",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(stage_started),
                )
                stage = "projection_start"
                stage_started = time.monotonic()
                if self.projection_gateway is None:
                    raise ViewerError(
                        "projection_unconfigured",
                        "The Instagram projection is not configured",
                        status=503,
                    )
                projection_path = self.projection_gateway.start(
                    state.browser.debugging_port,
                    target_id,
                    profile_id=profile_id,
                    mode=launch_mode,
                    device_profile=transient_profile,
                    correlation_id=correlation_id,
                )
                _log_event(
                    "browser.projection.started",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(stage_started),
                )
                stage = "navigation"
                stage_started = time.monotonic()
                navigate = getattr(cdp, "navigate", None)
                if callable(navigate):
                    navigate(INSTAGRAM_URL)
                login_probe = getattr(cdp, "visible_login_form", None)
                try:
                    login_form_visible = bool(login_probe()) if callable(login_probe) else False
                except ViewerError:
                    login_form_visible = False
                _log_event(
                    "browser.navigation.completed",
                    correlation_id,
                    profileId=profile_id,
                    destination="instagram_login",
                    loginFormVisible=login_form_visible,
                    durationMs=_elapsed_ms(stage_started),
                )
            except Exception as exc:
                _log_event(
                    "browser.activation.failed",
                    correlation_id,
                    profileId=profile_id,
                    stage=stage,
                    reason=_error_reason(exc),
                    durationMs=_elapsed_ms(started_monotonic),
                )
                if projection_path and self.projection_gateway is not None:
                    try:
                        self.projection_gateway.stop(projection_path)
                    except Exception:
                        pass
                if runtime is not None:
                    try:
                        runtime.stop()
                    except Exception:
                        pass
                elif route is not None:
                    try:
                        route.stop()
                    except Exception:
                        pass
                close_cdp = getattr(cdp, "close", None)
                if callable(close_cdp):
                    try:
                        close_cdp()
                    except Exception:
                        pass
                raise

            active = ActiveViewer(
                profile_id,
                expected_username,
                expected_platform_user_id,
                cdp,
                projection_path,
                runtime,
                route,
                correlation_id=correlation_id,
                started_monotonic=started_monotonic,
                mode=launch_mode,
                device_profile=transient_profile,
            )
            with self._lock:
                self._sessions[profile_id] = active
            self._start_grace_timer(active)
            stage = "inspect"
            stage_started = time.monotonic()
            try:
                payload = self._inspect(active)
            except Exception as exc:
                _log_event(
                    "browser.activation.failed",
                    correlation_id,
                    profileId=profile_id,
                    stage=stage,
                    reason=_error_reason(exc),
                    durationMs=_elapsed_ms(started_monotonic),
                )
                raise
            _log_event(
                "browser.activation.completed",
                correlation_id,
                profileId=profile_id,
                state=payload.get("state"),
                viewerActive=bool(payload.get("viewerActive")),
                inspectDurationMs=_elapsed_ms(stage_started),
                durationMs=_elapsed_ms(started_monotonic),
            )
            return payload

    def status(self, profile_id: str, expected_platform_user_id: str) -> dict[str, Any]:
        profile_id = str(profile_id).strip()
        expected_platform_user_id = str(expected_platform_user_id).strip()
        if not profile_id or not expected_platform_user_id:
            raise ViewerError(
                "status_invalid",
                "Profile and expected platform user ID are required",
                status=400,
            )

        with self._profile_lock(profile_id):
            return self._status_locked(profile_id, expected_platform_user_id)

    def _status_locked(self, profile_id: str, expected_platform_user_id: str) -> dict[str, Any]:
        with self._lock:
            active = self._sessions.get(profile_id)
        if active is not None:
            if active.expected_platform_user_id != expected_platform_user_id:
                self._clear_verified_auth(
                    profile_id,
                    runtime=active.runtime,
                    correlation_id=active.correlation_id,
                )
                try:
                    active.cdp.clear_instagram_auth()
                finally:
                    return self._finish(active, "wrong_account")
            if active.viewer_count == 0:
                self._start_grace_timer(active)
            return self._inspect(active)

        with self._lock:
            terminal = self._terminal.get(profile_id)
        if terminal is not None:
            if terminal.get("state") != "authenticated":
                return terminal
            if self._verified_auth_valid(profile_id, expected_platform_user_id):
                return terminal
            with self._lock:
                if self._terminal.get(profile_id) is terminal:
                    self._terminal.pop(profile_id, None)
        if self._verified_auth_valid(profile_id, expected_platform_user_id):
            return self._status_payload(
                profile_id,
                "",
                "authenticated",
                viewer_active=False,
            )
        return self._status_payload(
            profile_id,
            "",
            "not_started",
            viewer_active=False,
        )

    def set_viewer_state(
        self,
        profile_id: str,
        viewer_count: int,
        *,
        revision: int,
        epoch: str,
        projection_path: str,
    ) -> dict[str, Any]:
        profile_id = str(profile_id).strip()
        if not profile_id:
            raise ViewerError(
                "viewer_state_invalid",
                "Profile is required",
                status=400,
            )
        if isinstance(viewer_count, bool) or not isinstance(viewer_count, int) or viewer_count < 0:
            raise ViewerError(
                "viewer_state_invalid",
                "Viewer count must be a non-negative integer",
                status=400,
            )
        if isinstance(revision, bool) or not isinstance(revision, int) or revision < 1:
            raise ViewerError(
                "viewer_state_invalid",
                "Revision must be a positive integer",
                status=400,
            )
        if (
            not isinstance(epoch, str)
            or not 16 <= len(epoch) <= 64
            or any(ch not in "0123456789abcdef" for ch in epoch)
        ):
            raise ViewerError(
                "viewer_state_invalid",
                "Epoch is invalid",
                status=400,
            )
        if (
            not isinstance(projection_path, str)
            or not projection_path.startswith("/vitreum-browser-projection/")
            or len(projection_path) > 256
        ):
            raise ViewerError(
                "viewer_state_invalid",
                "Projection path is invalid",
                status=400,
            )

        with self._profile_lock(profile_id):
            with self._lock:
                active = self._sessions.get(profile_id)
            if active is None:
                return {
                    "applied": True,
                    "active": False,
                    "viewerCount": viewer_count,
                    "timerActive": False,
                    "revision": revision,
                    "epoch": epoch,
                }
            if active.projection_path != projection_path:
                raise ViewerError(
                    "stale_projection_state",
                    "Viewer state targets a different projection",
                    status=409,
                )
            with self._lock:
                if active.presence_epoch is None:
                    active.presence_epoch = epoch
                    active.presence_revision = 0
                if active.presence_epoch != epoch:
                    raise ViewerError(
                        "stale_viewer_state",
                        "Viewer state epoch is stale",
                        status=409,
                    )
                if revision < active.presence_revision:
                    raise ViewerError(
                        "stale_viewer_state",
                        "Viewer state revision is stale",
                        status=409,
                    )
                if revision == active.presence_revision:
                    if active.viewer_count != viewer_count:
                        raise ViewerError(
                            "conflicting_viewer_state",
                            "Viewer state revision conflicts with the acknowledged state",
                            status=409,
                        )
                    timer_active = active.grace_timer is not None
                    resolved_count = active.viewer_count
                    accepted_epoch = active.presence_epoch
                    return {
                        "applied": True,
                        "active": True,
                        "viewerCount": resolved_count,
                        "timerActive": timer_active,
                        "revision": revision,
                        "epoch": accepted_epoch,
                    }
                active.presence_revision = revision
                active.viewer_count = viewer_count
            if viewer_count > 0:
                self._cancel_grace_timer(active)
            else:
                self._start_grace_timer(active)
            with self._lock:
                timer_active = active.grace_timer is not None
                resolved_count = active.viewer_count
            _log_event(
                "browser.viewer.state_applied",
                active.correlation_id,
                profileId=profile_id,
                viewerCount=resolved_count,
                revision=revision,
                timerActive=timer_active,
            )
            return {
                "applied": True,
                "active": True,
                "viewerCount": resolved_count,
                "timerActive": timer_active,
                "revision": revision,
                "epoch": epoch,
            }

    def stop(self, profile_id: str) -> dict[str, Any]:
        profile_id = str(profile_id).strip()
        correlation_id = _new_correlation_id()
        with self._profile_lock(profile_id):
            with self._lock:
                active = self._sessions.get(profile_id)
            if active is None:
                _log_event("browser.stop.noop", correlation_id, profileId=profile_id)
                with self._lock:
                    terminal = self._terminal.get(profile_id)
                if terminal is not None:
                    if terminal.get("state") != "authenticated":
                        return terminal
                    marker_platform_user_id = self._read_verified_platform_user_id(profile_id)
                    if marker_platform_user_id and self._verified_auth_valid(
                        profile_id,
                        marker_platform_user_id,
                    ):
                        return terminal
                    with self._lock:
                        if self._terminal.get(profile_id) is terminal:
                            self._terminal.pop(profile_id, None)
                return self._status_payload(profile_id, "", "closed", viewer_active=False)
            correlation_id = active.correlation_id or correlation_id
            _log_event("browser.stop.start", correlation_id, profileId=profile_id)
            if active.verified_username:
                if active.cdp.has_instagram_session_cookie():
                    return self._finish(active, "authenticated")
                self._clear_verified_auth(
                    profile_id,
                    runtime=active.runtime,
                    correlation_id=correlation_id,
                )
                active.verified_username = None
            return self._finish(active, "closed")

    def disconnect(self, profile_id: str, expected_platform_user_id: str) -> dict[str, Any]:
        """Sign the bound Instagram account out while preserving its browser profile.

        Only Instagram authentication data is removed from the profile. Browser
        preferences and other profile state remain so the same profile can be
        reused on a later Instagram login.
        """
        profile_id = str(profile_id).strip()
        expected_platform_user_id = str(expected_platform_user_id).strip()
        if not profile_id or not expected_platform_user_id:
            raise ViewerError(
                "disconnect_invalid",
                "Profile and expected platform user ID are required",
                status=400,
            )

        started_monotonic = time.monotonic()
        with self._profile_lock(profile_id):
            with self._lock:
                active = self._sessions.get(profile_id)
            if active is not None:
                correlation_id = active.correlation_id or _new_correlation_id()
                if active.expected_platform_user_id != expected_platform_user_id:
                    _log_event(
                        "browser.deactivation.failed",
                        correlation_id,
                        profileId=profile_id,
                        stage="validate",
                        reason="wrong_account",
                    )
                    raise ViewerError(
                        "wrong_account",
                        "The active browser profile belongs to a different Instagram account",
                        status=409,
                    )
                _log_event(
                    "browser.deactivation.start",
                    correlation_id,
                    profileId=profile_id,
                )
                clear_started = time.monotonic()
                active.cdp.clear_instagram_auth(strict=True)
                _log_event(
                    "browser.auth.cleared",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(clear_started),
                )
                active.verified_username = None
                self._clear_verified_auth(
                    profile_id,
                    runtime=active.runtime,
                    strict=True,
                    correlation_id=correlation_id,
                )
                payload = self._finish(active, "not_started")
                _log_event(
                    "browser.profile.preserved",
                    correlation_id,
                    profileId=profile_id,
                    profileStored=self._profile_stored(profile_id),
                )
                return payload

            correlation_id = _new_correlation_id()
            if self._read_verified_platform_user_id(profile_id) != expected_platform_user_id:
                _log_event(
                    "browser.deactivation.noop",
                    correlation_id,
                    profileId=profile_id,
                    reason="account_mismatch",
                )
                return self._status_payload(
                    profile_id,
                    "",
                    "not_started",
                    viewer_active=False,
                )

            if not self._profile_stored(profile_id):
                _log_event(
                    "browser.deactivation.noop",
                    correlation_id,
                    profileId=profile_id,
                    reason="profile_missing",
                )
                self._clear_verified_auth(
                    profile_id,
                    strict=True,
                    correlation_id=correlation_id,
                )
                payload = self._status_payload(
                    profile_id,
                    "",
                    "not_started",
                    viewer_active=False,
                )
                with self._lock:
                    self._terminal[profile_id] = payload
                return payload

            _log_event(
                "browser.deactivation.start",
                correlation_id,
                profileId=profile_id,
            )
            with self._lock:
                self._terminal.pop(profile_id, None)
            route: Any | None = None
            runtime: Any | None = None
            stage = "runtime_start"
            stage_started = started_monotonic
            try:
                route = self.route_factory()
                runtime = self._runtime_factory()
                state = runtime.session.activate(
                    profile_id,
                    route=route,
                    start_url="about:blank",
                )
                _log_event(
                    "browser.runtime.ready",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(stage_started),
                )
                stage = "browser_readiness"
                stage_started = time.monotonic()
                cdp = self.cdp_factory(state.browser.debugging_port)
                cdp.wait_ready()
                _log_event(
                    "browser.readiness.ready",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(stage_started),
                )
                stage = "clear_auth"
                stage_started = time.monotonic()
                cdp.clear_instagram_auth(strict=True)
                _log_event(
                    "browser.auth.cleared",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(stage_started),
                )
                stage = "auth_marker"
                self._clear_verified_auth(
                    profile_id,
                    runtime=runtime,
                    strict=True,
                    correlation_id=correlation_id,
                )
                stage = "runtime_stop"
                stage_started = time.monotonic()
                try:
                    runtime.stop()
                except Exception as exc:
                    runtime = None
                    raise ViewerError(
                        "profile_state_unavailable",
                        "Browser profile state could not be stored",
                        status=503,
                    ) from exc
                runtime = None
                _log_event(
                    "browser.runtime.stopped",
                    correlation_id,
                    profileId=profile_id,
                    durationMs=_elapsed_ms(stage_started),
                )
                _log_event(
                    "browser.profile.preserved",
                    correlation_id,
                    profileId=profile_id,
                    profileStored=self._profile_stored(profile_id),
                )
            except ViewerError as exc:
                _log_event(
                    "browser.deactivation.failed",
                    correlation_id,
                    profileId=profile_id,
                    stage=stage,
                    reason=_error_reason(exc),
                    durationMs=_elapsed_ms(started_monotonic),
                )
                if runtime is not None:
                    try:
                        runtime.stop()
                    except Exception:
                        pass
                raise
            except Exception as exc:
                _log_event(
                    "browser.deactivation.failed",
                    correlation_id,
                    profileId=profile_id,
                    stage=stage,
                    reason=_error_reason(exc),
                    durationMs=_elapsed_ms(started_monotonic),
                )
                if runtime is not None:
                    try:
                        runtime.stop()
                    except Exception:
                        pass
                elif route is not None:
                    try:
                        route.stop()
                    except Exception:
                        pass
                raise ViewerError(
                    "disconnect_failed",
                    "Instagram login state could not be cleared",
                    status=503,
                ) from exc

            payload = self._status_payload(
                profile_id,
                "",
                "not_started",
                viewer_active=False,
            )
            with self._lock:
                self._terminal[profile_id] = payload
            return payload

    def shutdown(self) -> None:
        with self._lock:
            active_list = list(self._sessions.values())
        for active in active_list:
            with self._profile_lock(active.profile_id):
                with self._lock:
                    current = self._sessions.get(active.profile_id)
                if current is not active:
                    continue
                try:
                    if active.verified_username and active.cdp.has_instagram_session_cookie():
                        self._finish(active, "authenticated")
                    else:
                        self._finish(active, "closed")
                except Exception as exc:
                    _log_event(
                        "browser.shutdown.failed",
                        active.correlation_id,
                        profileId=active.profile_id,
                        reason=_error_reason(exc),
                    )
                    with self._lock:
                        self._terminal.pop(active.profile_id, None)
        live = False
        try:
            live = self.runtime.session.state() is not None
        except Exception:
            live = False
        if live:
            try:
                self.runtime.stop()
            except Exception as exc:
                _log_event(
                    "browser.shutdown.runtime_stop_failed",
                    _new_correlation_id(),
                    reason=_error_reason(exc),
                )
                return
            _log_event("browser.shutdown.runtime_stopped", _new_correlation_id())


class StartRequest(BaseModel):
    profileId: str = Field(min_length=1, max_length=96)
    expectedUsername: str = Field(min_length=1, max_length=128)
    expectedPlatformUserId: str = Field(min_length=1, max_length=256)
    mode: Any = None
    deviceDescriptor: Any = None


class DisconnectRequest(BaseModel):
    expectedPlatformUserId: str = Field(min_length=1, max_length=256)


class ViewerStateRequest(BaseModel):
    viewerCount: int = Field(ge=0, strict=True)
    revision: int = Field(ge=1, strict=True)
    epoch: str = Field(min_length=16, max_length=64, pattern=r"^[0-9a-f]{16,64}$")
    projectionPath: str = Field(
        min_length=1,
        max_length=256,
        pattern=r"^/vitreum-browser-projection/[A-Za-z0-9_-]{32,128}$",
    )


app = FastAPI(title="Vitreum Browser Bridge", docs_url=None, redoc_url=None)
_manager: VitreumBrowserViewerManager | None = None


@app.on_event("shutdown")
def _shutdown_bridge_runtime() -> None:
    global _manager
    manager = _manager
    _manager = None
    if manager is not None:
        manager.shutdown()


def _bridge_secret() -> str:
    value = os.getenv("VITREUM_BROWSER_BRIDGE_SECRET", "").strip()
    if not value:
        raise HTTPException(status_code=503, detail={"code": "bridge_unconfigured"})
    return value


def _authorize(value: str | None) -> None:
    if value is None or not secrets.compare_digest(value, _bridge_secret()):
        raise HTTPException(status_code=401, detail={"code": "bridge_unauthorized"})


def _env_positive_seconds(name: str, default: float) -> float:
    configured = os.getenv(name, "").strip()
    if not configured:
        return default
    try:
        value = float(configured)
    except ValueError as exc:
        raise RuntimeError(f"{name} must be a positive number of seconds") from exc
    if not math.isfinite(value) or value <= 0:
        raise RuntimeError(f"{name} must be a positive number of seconds")
    return value


def _manager_instance() -> VitreumBrowserViewerManager:
    global _manager
    if _manager is not None:
        return _manager

    profiles_root_config = os.getenv("VITREUM_BROWSER_PROFILES_ROOT", "").strip()
    if profiles_root_config:
        profiles_root = Path(profiles_root_config).expanduser()
    else:
        profiles_root = STATE / "vitreum-browser-profiles"

    profile_artifacts_config = os.getenv("VITREUM_BROWSER_PROFILE_ARTIFACTS_ROOT", "").strip()
    if profile_artifacts_config:
        profile_artifacts_root = Path(profile_artifacts_config).expanduser()
    else:
        profile_artifacts_root = profiles_root.parent / "vitreum-browser-profile-artifacts"

    profile_key = os.getenv("VITREUM_BROWSER_PROFILE_KEY", "").strip() or None
    def runtime_factory() -> VitreumBrowserRuntime:
        return VitreumBrowserRuntime(
            profiles_root,
            profile_artifacts_root=profile_artifacts_root,
            profile_key=profile_key,
        )

    runtime = runtime_factory()
    route_id = os.getenv("VITREUM_BROWSER_ROUTE_ID", "flame_trial_premium").strip()
    route_port = int(os.getenv("VITREUM_BROWSER_ROUTE_PORT", "0"))
    socks5_port = os.getenv("VITREUM_BROWSER_SOCKS5_PORT")
    socks5_probe_timeout = _env_positive_seconds(
        "VITREUM_BROWSER_SOCKS5_PROBE_TIMEOUT_SECONDS",
        1.0,
    )

    def route_factory() -> FlameRouteAdapter | LoopbackSocks5Route:
        if socks5_port is not None:
            return LoopbackSocks5Route(
                int(socks5_port),
                probe_timeout=socks5_probe_timeout,
            )
        return FlameRouteAdapter(route_id=route_id, listen_port=route_port)

    projection_base_url = os.getenv(
        "VITREUM_PROJECTION_BASE_URL",
        "http://127.0.0.1:1812",
    ).strip()
    projection_timeout = _env_positive_seconds(
        "VITREUM_BROWSER_PROJECTION_TIMEOUT_SECONDS",
        DEFAULT_PROJECTION_TIMEOUT_SECONDS,
    )
    cdp_timeout = _env_positive_seconds(
        "VITREUM_BROWSER_CDP_TIMEOUT_SECONDS",
        DEFAULT_CDP_TIMEOUT_SECONDS,
    )
    cdp_ready_timeout = _env_positive_seconds(
        "VITREUM_BROWSER_CDP_READY_TIMEOUT_SECONDS",
        DEFAULT_CDP_READY_TIMEOUT_SECONDS,
    )
    cdp_navigation_timeout = _env_positive_seconds(
        "VITREUM_BROWSER_CDP_NAVIGATION_TIMEOUT_SECONDS",
        DEFAULT_CDP_NAVIGATION_TIMEOUT_SECONDS,
    )
    cdp_ready_retry = _env_positive_seconds(
        "VITREUM_BROWSER_CDP_READY_RETRY_SECONDS",
        DEFAULT_CDP_READY_RETRY_SECONDS,
    )

    def cdp_factory(port: int) -> CdpViewer:
        return CdpViewer(
            port,
            timeout=cdp_timeout,
            ready_timeout=cdp_ready_timeout,
            navigation_timeout=cdp_navigation_timeout,
            ready_retry=cdp_ready_retry,
        )

    projection_gateway = ProjectionGateway(
        projection_base_url,
        _bridge_secret(),
        timeout=projection_timeout,
    )
    idle_timeout_seconds = _env_positive_seconds(
        "VITREUM_BROWSER_IDLE_TIMEOUT_SECONDS",
        DEFAULT_IDLE_TIMEOUT_SECONDS,
    )
    _manager = VitreumBrowserViewerManager(
        runtime,
        runtime_factory=runtime_factory,
        route_factory=route_factory,
        cdp_factory=cdp_factory,
        projection_gateway=projection_gateway,
        idle_timeout_seconds=idle_timeout_seconds,
    )
    return _manager


def _call(action: Callable[[], Any]) -> Any:
    try:
        return action()
    except ViewerError as exc:
        raise HTTPException(
            status_code=exc.status,
            detail={"code": exc.code, "message": exc.message},
        ) from exc


@app.post("/v1/browser/start")
def start_viewer(
    request: StartRequest,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    return _call(
        lambda: _manager_instance().start(
            request.profileId,
            request.expectedUsername,
            request.expectedPlatformUserId,
            mode=request.mode,
            device_descriptor=request.deviceDescriptor,
        )
    )


@app.get("/v1/browser/{profile_id}/status")
def viewer_status(
    profile_id: str,
    expectedPlatformUserId: str,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    return _call(
        lambda: _manager_instance().status(profile_id, expectedPlatformUserId)
    )


@app.post("/v1/browser/{profile_id}/stop")
def stop_viewer(
    profile_id: str,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    return _call(lambda: _manager_instance().stop(profile_id))


@app.post("/v1/browser/{profile_id}/viewer-state")
def viewer_state(
    profile_id: str,
    request: ViewerStateRequest,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    return _call(
        lambda: _manager_instance().set_viewer_state(
            profile_id,
            request.viewerCount,
            revision=request.revision,
            epoch=request.epoch,
            projection_path=request.projectionPath,
        )
    )


@app.post("/v1/browser/{profile_id}/disconnect")
def disconnect_viewer(
    profile_id: str,
    request: DisconnectRequest,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    return _call(
        lambda: _manager_instance().disconnect(
            profile_id,
            request.expectedPlatformUserId,
        )
    )


def main() -> None:
    host = os.getenv("VITREUM_BROWSER_BRIDGE_HOST", DEFAULT_HOST).strip() or DEFAULT_HOST
    if host not in {"127.0.0.1", "::1", "localhost"}:
        raise RuntimeError("VITREUM_BROWSER_BRIDGE_HOST must be loopback")
    port = int(os.getenv("VITREUM_BROWSER_BRIDGE_PORT", str(DEFAULT_PORT)))
    uvicorn.run(app, host=host, port=port, access_log=False)


if __name__ == "__main__":
    main()
