from __future__ import annotations

import base64
import json
import os
import secrets
import threading
import time
import urllib.request
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Callable, Iterator

import uvicorn
import websocket
from fastapi import FastAPI, Header, HTTPException
from fastapi.responses import Response, StreamingResponse
from pydantic import BaseModel, Field

from flame_route_runtime import FlameRouteAdapter
from goose_video_studio.vitreum_browser import VitreumBrowserRuntime


INSTAGRAM_URL = "https://www.instagram.com/"
DEFAULT_HOST = "127.0.0.1"
DEFAULT_PORT = 1811
STATE = Path(__file__).resolve().parent / ".state"


class ViewerError(RuntimeError):
    def __init__(self, code: str, message: str, *, status: int = 409) -> None:
        super().__init__(message)
        self.code = code
        self.message = message
        self.status = status


class ProjectionGateway:
    """Loopback client for the short-lived semantic projection helper."""

    def __init__(self, base_url: str, secret: str, *, timeout: float = 12.0) -> None:
        self.base_url = base_url.rstrip("/")
        self.secret = secret
        self.timeout = float(timeout)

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

    def start(self, debugging_port: int, target_id: str) -> str:
        response = self._request(
            "/internal/start",
            {"debuggingPort": int(debugging_port), "targetId": str(target_id)},
        )
        projection_path = str(response.get("projectionPath") or "").strip()
        if not projection_path.startswith("/advanced-projection/"):
            raise ViewerError("projection_unavailable", "Invalid projection lease", status=503)
        return projection_path

    def stop(self) -> None:
        self._request("/internal/stop", {})


class CdpViewer:
    """Small, page-scoped CDP client for the active Vitreum Browser slot."""

    def __init__(self, port: int, *, timeout: float = 6.0) -> None:
        self.port = int(port)
        self.timeout = float(timeout)
        self._seq = 0
        self._page_websocket_url: str | None = None
        self._page_target_id: str | None = None

    def _json(self, path: str) -> Any:
        with urllib.request.urlopen(
            f"http://127.0.0.1:{self.port}{path}",
            timeout=self.timeout,
        ) as response:
            return json.loads(response.read().decode("utf-8"))

    def wait_ready(self, timeout: float = 12.0) -> None:
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            try:
                self._json("/json/version")
                self.page_websocket_url()
                return
            except Exception:
                time.sleep(0.08)
        raise ViewerError("cdp_not_ready", "Browser viewer did not become ready", status=503)

    def prepare_mobile_view(self, width: int = 390, height: int = 844) -> None:
        self.command(
            "Emulation.setDeviceMetricsOverride",
            {
                "width": int(width),
                "height": int(height),
                "screenWidth": int(width),
                "screenHeight": int(height),
                "deviceScaleFactor": 1,
                "mobile": True,
            },
        )
        self.command(
            "Emulation.setTouchEmulationEnabled",
            {"enabled": True, "maxTouchPoints": 5},
        )

    def page_websocket_url(self) -> str:
        if self._page_websocket_url:
            return self._page_websocket_url

        targets = self._json("/json/list")
        for target in targets:
            if target.get("type") == "page" and "instagram.com" in str(target.get("url") or ""):
                value = str(target.get("webSocketDebuggerUrl") or "")
                target_id = str(target.get("id") or "")
                if value and target_id:
                    self._page_websocket_url = value
                    self._page_target_id = target_id
                    return value
        for target in targets:
            if target.get("type") == "page":
                value = str(target.get("webSocketDebuggerUrl") or "")
                target_id = str(target.get("id") or "")
                if value and target_id:
                    self._page_websocket_url = value
                    self._page_target_id = target_id
                    return value
        raise ViewerError("page_missing", "No browser page target is available", status=503)

    def target_id(self) -> str:
        self.page_websocket_url()
        if not self._page_target_id:
            raise ViewerError("page_missing", "Browser page target identity is unavailable", status=503)
        return self._page_target_id

    def navigate(self, url: str) -> None:
        self.command("Page.enable")
        self.command("Page.navigate", {"url": url})
        deadline = time.monotonic() + self.timeout
        while time.monotonic() < deadline:
            current = str(self.current_url() or "")
            if (
                current.startswith("https://www.instagram.com/")
                and "zernio.com" not in current
                and "/oauth/" not in current
            ):
                return
            time.sleep(0.05)
        raise ViewerError("navigation_timeout", "Instagram page did not become ready", status=503)

    def command(self, method: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
        self._seq += 1
        message_id = self._seq
        connection = websocket.create_connection(
            self.page_websocket_url(),
            timeout=self.timeout,
            suppress_origin=True,
        )
        try:
            connection.send(
                json.dumps({"id": message_id, "method": method, "params": params or {}})
            )
            deadline = time.monotonic() + self.timeout
            while time.monotonic() < deadline:
                reply = json.loads(connection.recv())
                if reply.get("id") != message_id:
                    continue
                if "error" in reply:
                    error = reply["error"]
                    message = error.get("message") if isinstance(error, dict) else error
                    raise ViewerError("cdp_error", str(message), status=503)
                return dict(reply.get("result") or {})
        finally:
            connection.close()
        raise ViewerError("cdp_timeout", f"Timed out waiting for CDP command {method}", status=503)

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

    def visible_login_form(self) -> bool:
        expression = r"""
(() => {
  const visible = (el) => {
    if (!el) return false;
    const style = getComputedStyle(el);
    const rect = el.getBoundingClientRect();
    return style.visibility !== 'hidden' && style.display !== 'none' &&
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
  return {login: !!username && !!password, code: !!code};
})()
"""
        result = self.evaluate(expression) or {}
        return bool(result.get("login") or result.get("code"))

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
    'help us confirm'
  ];
  return !!code || challengePhrases.some((phrase) => text.includes(phrase));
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

    def capture_frame(self) -> bytes:
        self.command("Page.enable")
        result = self.command(
            "Page.captureScreenshot",
            {"format": "jpeg", "quality": 72, "fromSurface": True},
        )
        data = str(result.get("data") or "")
        if not data:
            raise ViewerError("frame_unavailable", "Browser frame is unavailable", status=503)
        return base64.b64decode(data)

    def stream_frames(
        self,
        *,
        max_width: int = 430,
        max_height: int = 932,
        quality: int = 78,
    ) -> Iterator[bytes]:
        connection = websocket.create_connection(
            self.page_websocket_url(),
            timeout=self.timeout,
            suppress_origin=True,
        )
        sequence = 0

        def send_command(method: str, params: dict[str, Any] | None = None) -> dict[str, Any]:
            nonlocal sequence
            sequence += 1
            message_id = sequence
            connection.send(
                json.dumps({"id": message_id, "method": method, "params": params or {}})
            )
            deadline = time.monotonic() + self.timeout
            while time.monotonic() < deadline:
                reply = json.loads(connection.recv())
                if reply.get("id") != message_id:
                    continue
                if "error" in reply:
                    error = reply["error"]
                    message = error.get("message") if isinstance(error, dict) else error
                    raise ViewerError("cdp_error", str(message), status=503)
                return dict(reply.get("result") or {})
            raise ViewerError("cdp_timeout", f"Timed out waiting for CDP command {method}", status=503)

        try:
            send_command("Page.enable")
            send_command(
                "Page.startScreencast",
                {
                    "format": "jpeg",
                    "quality": int(quality),
                    "maxWidth": int(max_width),
                    "maxHeight": int(max_height),
                    "everyNthFrame": 1,
                },
            )
            connection.settimeout(1.0)
            while True:
                try:
                    message = json.loads(connection.recv())
                except websocket.WebSocketTimeoutException:
                    continue
                if message.get("method") != "Page.screencastFrame":
                    continue
                params = message.get("params") or {}
                data = str(params.get("data") or "")
                session_id = params.get("sessionId")
                if session_id is not None:
                    sequence += 1
                    connection.send(
                        json.dumps(
                            {
                                "id": sequence,
                                "method": "Page.screencastFrameAck",
                                "params": {"sessionId": session_id},
                            }
                        )
                    )
                if data:
                    yield base64.b64decode(data)
        except (OSError, ValueError, websocket.WebSocketException) as exc:
            raise ViewerError("frame_unavailable", "Browser frame stream is unavailable", status=503) from exc
        finally:
            try:
                connection.close()
            except Exception:
                pass

    def dispatch_input(self, event: dict[str, Any]) -> None:
        kind = str(event.get("kind") or "")
        phase = str(event.get("phase") or "")

        if kind == "mouse":
            event_type = {
                "move": "mouseMoved",
                "down": "mousePressed",
                "up": "mouseReleased",
                "wheel": "mouseWheel",
            }.get(phase)
            if event_type is None:
                raise ViewerError("input_invalid", "Unsupported mouse event", status=400)
            params: dict[str, Any] = {
                "type": event_type,
                "x": float(event.get("x") or 0),
                "y": float(event.get("y") or 0),
                "modifiers": int(event.get("modifiers") or 0),
            }
            if event_type in {"mousePressed", "mouseReleased"}:
                params["button"] = str(event.get("button") or "left")
                params["clickCount"] = 1
            if event_type == "mouseWheel":
                params["deltaX"] = float(event.get("deltaX") or 0)
                params["deltaY"] = float(event.get("deltaY") or 0)
            self.command("Input.dispatchMouseEvent", params)
            return

        if kind == "touch":
            event_type = {
                "down": "touchStart",
                "move": "touchMove",
                "up": "touchEnd",
                "cancel": "touchCancel",
            }.get(phase)
            if event_type is None:
                raise ViewerError("input_invalid", "Unsupported touch event", status=400)
            touch_points: list[dict[str, Any]] = []
            if event_type not in {"touchEnd", "touchCancel"}:
                touch_points.append(
                    {
                        "x": float(event.get("x") or 0),
                        "y": float(event.get("y") or 0),
                        "radiusX": 1,
                        "radiusY": 1,
                    }
                )
            self.command(
                "Input.dispatchTouchEvent",
                {
                    "type": event_type,
                    "touchPoints": touch_points,
                    "modifiers": int(event.get("modifiers") or 0),
                },
            )
            return

        if kind == "text":
            text = str(event.get("text") or "")
            if phase != "insert" or not text or len(text) > 8:
                raise ViewerError("input_invalid", "Unsupported text input", status=400)
            self.command("Input.insertText", {"text": text})
            return
        if kind == "key":
            if phase not in {"down", "up"}:
                raise ViewerError("input_invalid", "Unsupported key event", status=400)
            key = str(event.get("key") or "")
            code = str(event.get("code") or "")
            text = str(event.get("text") or "")
            if len(key) > 64 or len(code) > 64 or len(text) > 8:
                raise ViewerError("input_invalid", "Key event is too large", status=400)
            params = {
                "type": "keyDown" if phase == "down" else "keyUp",
                "key": key,
                "code": code,
                "modifiers": int(event.get("modifiers") or 0),
            }
            if phase == "down" and text:
                params["text"] = text
            self.command("Input.dispatchKeyEvent", params)
            return

        raise ViewerError("input_invalid", "Unsupported viewer input kind", status=400)

    def clear_instagram_auth(self) -> None:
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
            self.command(
                "Storage.clearDataForOrigin",
                {"origin": "https://www.instagram.com", "storageTypes": "all"},
            )
        except Exception:
            pass

def _normalized_username(value: str) -> str:
    return value.strip().lstrip("@").casefold()


@dataclass
class ActiveViewer:
    profile_id: str
    expected_username: str
    expected_platform_user_id: str
    cdp: Any
    projection_path: str
    started_at: float


class AdvancedBrowserViewerManager:
    """Own one short-lived interactive viewer over the accepted browser slot."""

    def __init__(
        self,
        runtime: Any,
        *,
        route_factory: Callable[[], Any],
        cdp_factory: Callable[[int], Any] = CdpViewer,
        projection_gateway: Any | None = None,
    ) -> None:
        self.runtime = runtime
        self.route_factory = route_factory
        self.cdp_factory = cdp_factory
        self.projection_gateway = projection_gateway
        self._lock = threading.RLock()
        self._active: ActiveViewer | None = None
        self._terminal: dict[str, dict[str, Any]] = {}

    def _profile_stored(self, profile_id: str) -> bool:
        try:
            profile_exists = getattr(self.runtime.controller, "profile_exists", None)
            if callable(profile_exists):
                return bool(profile_exists(profile_id))
            return self.runtime.controller.profile_dir(profile_id).exists()
        except Exception:
            return False

    def _auth_state_path(self, profile_id: str) -> Path:
        return self.runtime.controller.profile_dir(profile_id) / ".vitreum-advanced-auth.json"

    def _read_verified_platform_user_id(self, profile_id: str) -> str | None:
        path = self._auth_state_path(profile_id)
        try:
            payload = json.loads(path.read_text(encoding="utf-8"))
        except (FileNotFoundError, OSError, json.JSONDecodeError):
            return None
        if not isinstance(payload, dict) or payload.get("version") != 1:
            return None
        platform_user_id = str(payload.get("platformUserId") or "").strip()
        return platform_user_id or None

    def _persist_verified_auth(self, profile_id: str, platform_user_id: str) -> None:
        path = self._auth_state_path(profile_id)
        path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
        temporary = path.with_name(f"{path.name}.{secrets.token_hex(8)}.tmp")
        payload = {
            "version": 1,
            "platformUserId": str(platform_user_id).strip(),
            "verifiedAt": int(time.time()),
        }
        try:
            temporary.write_text(
                json.dumps(payload, separators=(",", ":")),
                encoding="utf-8",
            )
            os.chmod(temporary, 0o600)
            os.replace(temporary, path)
        except OSError as exc:
            temporary.unlink(missing_ok=True)
            raise ViewerError(
                "profile_state_unavailable",
                "Verified Instagram session state could not be stored",
                status=503,
            ) from exc

    def _clear_verified_auth(self, profile_id: str) -> None:
        try:
            self._auth_state_path(profile_id).unlink(missing_ok=True)
        except OSError:
            pass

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

    def _active_for(self, profile_id: str) -> ActiveViewer:
        active = self._active
        if active is None or active.profile_id != profile_id:
            raise ViewerError("viewer_not_active", "Viewer is not active", status=404)
        return active

    def _inspect_locked(self, active: ActiveViewer) -> dict[str, Any]:
        try:
            browser_state = self.runtime.session.state()
        except Exception as exc:
            self._stop_locked(active.profile_id, "unavailable")
            raise ViewerError("runtime_unavailable", "Browser runtime is unavailable", status=503) from exc

        if browser_state is None:
            self._active = None
            payload = self._status_payload(
                active.profile_id,
                active.expected_username,
                "closed",
                viewer_active=False,
            )
            self._terminal[active.profile_id] = payload
            return payload

        url = str(active.cdp.current_url() or "")
        path = url.split("instagram.com", 1)[-1] if "instagram.com" in url else url
        has_session = bool(active.cdp.has_instagram_session_cookie())

        visible_challenge = bool(active.cdp.visible_challenge()) if hasattr(active.cdp, "visible_challenge") else False
        if "/challenge/" in path or "/checkpoint/" in path or visible_challenge:
            return self._status_payload(
                active.profile_id,
                active.expected_username,
                "challenge_required",
                viewer_active=True,
                projection_path=active.projection_path,
            )

        identity_probe = getattr(active.cdp, "authenticated_identity", None)
        observed_identity = identity_probe() if callable(identity_probe) else None
        if has_session and observed_identity:
            observed_username = str(observed_identity.get("username") or "").strip()
            if _normalized_username(observed_username) != _normalized_username(active.expected_username):
                self._clear_verified_auth(active.profile_id)
                try:
                    active.cdp.clear_instagram_auth()
                finally:
                    return self._stop_locked(active.profile_id, "wrong_account")
            self._persist_verified_auth(active.profile_id, active.expected_platform_user_id)
            return self._stop_locked(active.profile_id, "authenticated")

        if active.cdp.visible_login_form() and not has_session:
            return self._status_payload(
                active.profile_id,
                active.expected_username,
                "reauth_required",
                viewer_active=True,
                projection_path=active.projection_path,
            )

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
    ) -> dict[str, Any]:
        profile_id = str(profile_id).strip()
        expected_username = str(expected_username).strip()
        expected_platform_user_id = str(expected_platform_user_id).strip()
        if not profile_id or not expected_username or not expected_platform_user_id:
            raise ViewerError("start_invalid", "Profile, expected username and platform user ID are required", status=400)

        with self._lock:
            if self._active is not None and self._active.profile_id != profile_id:
                raise ViewerError(
                    "runtime_busy",
                    "The Advanced browser runtime is busy with another customer",
                    status=409,
                )
            if self._active is not None:
                return self._inspect_locked(self._active)

            restored_user_id = self._read_verified_platform_user_id(profile_id)
            if restored_user_id == expected_platform_user_id:
                payload = self._status_payload(
                    profile_id,
                    expected_username,
                    "authenticated",
                    viewer_active=False,
                )
                self._terminal[profile_id] = payload
                return payload
            if restored_user_id is not None:
                self._clear_verified_auth(profile_id)

            self._terminal.pop(profile_id, None)
            route = self.route_factory()
            state = self.runtime.session.activate(
                profile_id,
                route=route,
                start_url="about:blank",
            )
            cdp = self.cdp_factory(state.browser.debugging_port)
            projection_path = ""
            try:
                cdp.wait_ready()
                prepare_mobile_view = getattr(cdp, "prepare_mobile_view", None)
                if callable(prepare_mobile_view):
                    prepare_mobile_view()
                if self.projection_gateway is None:
                    raise ViewerError(
                        "projection_unconfigured",
                        "The Instagram projection is not configured",
                        status=503,
                    )
                projection_path = self.projection_gateway.start(
                    state.browser.debugging_port,
                    cdp.target_id(),
                )
                navigate = getattr(cdp, "navigate", None)
                if callable(navigate):
                    navigate(INSTAGRAM_URL)
            except Exception:
                if projection_path and self.projection_gateway is not None:
                    try:
                        self.projection_gateway.stop()
                    except Exception:
                        pass
                self.runtime.stop()
                raise

            active = ActiveViewer(
                profile_id,
                expected_username,
                expected_platform_user_id,
                cdp,
                projection_path,
                time.time(),
            )
            self._active = active
            return self._inspect_locked(active)

    def status(self, profile_id: str, expected_platform_user_id: str) -> dict[str, Any]:
        profile_id = str(profile_id).strip()
        expected_platform_user_id = str(expected_platform_user_id).strip()
        if not profile_id or not expected_platform_user_id:
            raise ViewerError(
                "status_invalid",
                "Profile and expected platform user ID are required",
                status=400,
            )

        with self._lock:
            if self._active is not None:
                if self._active.profile_id != profile_id:
                    return self._status_payload(
                        profile_id,
                        "",
                        "runtime_busy",
                        viewer_active=False,
                    )
                if self._active.expected_platform_user_id != expected_platform_user_id:
                    self._clear_verified_auth(profile_id)
                    try:
                        self._active.cdp.clear_instagram_auth()
                    finally:
                        return self._stop_locked(profile_id, "wrong_account")
                return self._inspect_locked(self._active)

            restored_user_id = self._read_verified_platform_user_id(profile_id)
            if restored_user_id == expected_platform_user_id:
                payload = self._status_payload(
                    profile_id,
                    "",
                    "authenticated",
                    viewer_active=False,
                )
                self._terminal[profile_id] = payload
                return payload
            if restored_user_id is not None:
                self._clear_verified_auth(profile_id)
                self._terminal.pop(profile_id, None)

            terminal = self._terminal.get(profile_id)
            if terminal is not None and terminal.get("state") != "authenticated":
                return terminal
            return self._status_payload(
                profile_id,
                "",
                "not_started",
                viewer_active=False,
            )

    def frame(self, profile_id: str) -> bytes:
        with self._lock:
            active = self._active_for(profile_id)
            status = self._inspect_locked(active)
            if not status["viewerActive"]:
                raise ViewerError("viewer_not_active", "Viewer is not active", status=409)
            return active.cdp.capture_frame()


    def stream(self, profile_id: str) -> Iterator[bytes]:
        with self._lock:
            active = self._active_for(profile_id)
            status = self._inspect_locked(active)
            if not status["viewerActive"]:
                raise ViewerError("viewer_not_active", "Viewer is not active", status=409)
            cdp = active.cdp

        def chunks() -> Iterator[bytes]:
            for frame in cdp.stream_frames():
                with self._lock:
                    if self._active is not active:
                        break
                yield (
                    b"--frame\r\n"
                    b"Content-Type: image/jpeg\r\n"
                    + f"Content-Length: {len(frame)}\r\n\r\n".encode("ascii")
                    + frame
                    + b"\r\n"
                )

        return chunks()
    def input(self, profile_id: str, event: dict[str, Any]) -> dict[str, Any]:
        with self._lock:
            active = self._active_for(profile_id)
            active.cdp.dispatch_input(event)
            return self._inspect_locked(active)

    def _stop_locked(self, profile_id: str, state: str) -> dict[str, Any]:
        active = self._active
        expected_username = active.expected_username if active and active.profile_id == profile_id else ""
        if active is not None and active.profile_id == profile_id:
            try:
                if self.projection_gateway is not None:
                    try:
                        self.projection_gateway.stop()
                    except Exception:
                        pass
                self.runtime.stop()
            finally:
                self._active = None
        payload = self._status_payload(
            profile_id,
            expected_username,
            state,
            viewer_active=False,
        )
        self._terminal[profile_id] = payload
        return payload

    def stop(self, profile_id: str) -> dict[str, Any]:
        with self._lock:
            if self._active is None:
                return self._terminal.get(
                    profile_id,
                    self._status_payload(profile_id, "", "closed", viewer_active=False),
                )
            if self._active.profile_id != profile_id:
                raise ViewerError("runtime_busy", "Another customer owns the active runtime", status=409)
            return self._stop_locked(profile_id, "closed")

    def shutdown(self) -> None:
        with self._lock:
            active = self._active
            if active is not None:
                self._stop_locked(active.profile_id, "closed")


class StartRequest(BaseModel):
    profileId: str = Field(min_length=1, max_length=96)
    expectedUsername: str = Field(min_length=1, max_length=128)
    expectedPlatformUserId: str = Field(min_length=1, max_length=256)


class InputRequest(BaseModel):
    kind: str = Field(max_length=16)
    phase: str = Field(max_length=16)
    x: float | None = None
    y: float | None = None
    deltaX: float | None = None
    deltaY: float | None = None
    button: str | None = Field(default=None, max_length=16)
    key: str | None = Field(default=None, max_length=64)
    code: str | None = Field(default=None, max_length=64)
    text: str | None = Field(default=None, max_length=8)
    modifiers: int = 0


app = FastAPI(title="Vitreum Advanced Browser Bridge", docs_url=None, redoc_url=None)
_manager: AdvancedBrowserViewerManager | None = None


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


def _manager_instance() -> AdvancedBrowserViewerManager:
    global _manager
    if _manager is not None:
        return _manager

    profiles_root = Path(
        os.getenv(
            "VITREUM_BROWSER_PROFILES_ROOT",
            str(STATE / "advanced-browser-profiles"),
        )
    ).expanduser()
    profile_artifacts_root = Path(
        os.getenv(
            "VITREUM_BROWSER_PROFILE_ARTIFACTS_ROOT",
            str(profiles_root.parent / "advanced-browser-profile-artifacts"),
        )
    ).expanduser()
    profile_key = os.getenv("VITREUM_BROWSER_PROFILE_KEY", "").strip() or None
    runtime = VitreumBrowserRuntime(
        profiles_root,
        profile_artifacts_root=profile_artifacts_root,
        profile_key=profile_key,
    )
    route_id = os.getenv("VITREUM_ADVANCED_ROUTE_ID", "flame_trial_premium").strip()
    route_port = int(os.getenv("VITREUM_ADVANCED_ROUTE_PORT", "1807"))
    projection_base_url = os.getenv(
        "VITREUM_PROJECTION_BASE_URL",
        "http://127.0.0.1:1812",
    ).strip()
    projection_gateway = ProjectionGateway(projection_base_url, _bridge_secret())
    _manager = AdvancedBrowserViewerManager(
        runtime,
        route_factory=lambda: FlameRouteAdapter(route_id=route_id, listen_port=route_port),
        projection_gateway=projection_gateway,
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


@app.post("/v1/viewer/start")
def start_viewer(
    request: StartRequest,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    return _call(
        lambda: _manager_instance().start(
            request.profileId, request.expectedUsername, request.expectedPlatformUserId
        )
    )


@app.get("/v1/viewer/{profile_id}/status")
def viewer_status(
    profile_id: str,
    expectedPlatformUserId: str,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    return _call(
        lambda: _manager_instance().status(profile_id, expectedPlatformUserId)
    )


@app.get("/v1/viewer/{profile_id}/frame")
def viewer_frame(
    profile_id: str,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> Response:
    _authorize(x_vitreum_browser_bridge_secret)
    frame = _call(lambda: _manager_instance().frame(profile_id))
    return Response(
        content=frame,
        media_type="image/jpeg",
        headers={"Cache-Control": "no-store"},
    )



@app.get("/v1/viewer/{profile_id}/stream")
def viewer_stream(
    profile_id: str,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> StreamingResponse:
    _authorize(x_vitreum_browser_bridge_secret)
    stream = _call(lambda: _manager_instance().stream(profile_id))
    return StreamingResponse(
        stream,
        media_type="multipart/x-mixed-replace; boundary=frame",
        headers={
            "Cache-Control": "no-store",
            "X-Accel-Buffering": "no",
        },
    )

@app.post("/v1/viewer/{profile_id}/input")
def viewer_input(
    profile_id: str,
    request: InputRequest,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    event = request.model_dump(exclude_none=True)
    return _call(lambda: _manager_instance().input(profile_id, event))


@app.post("/v1/viewer/{profile_id}/stop")
def stop_viewer(
    profile_id: str,
    x_vitreum_browser_bridge_secret: str | None = Header(default=None),
) -> dict[str, Any]:
    _authorize(x_vitreum_browser_bridge_secret)
    return _call(lambda: _manager_instance().stop(profile_id))


def main() -> None:
    host = os.getenv("VITREUM_BROWSER_BRIDGE_HOST", DEFAULT_HOST).strip() or DEFAULT_HOST
    if host not in {"127.0.0.1", "::1", "localhost"}:
        raise RuntimeError("VITREUM_BROWSER_BRIDGE_HOST must be loopback")
    port = int(os.getenv("VITREUM_BROWSER_BRIDGE_PORT", str(DEFAULT_PORT)))
    uvicorn.run(app, host=host, port=port, access_log=False)


if __name__ == "__main__":
    main()
