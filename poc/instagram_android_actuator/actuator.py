from __future__ import annotations

import argparse
import hashlib
import json
import re
import subprocess
import sys
import time
import urllib.error
import urllib.request
from dataclasses import dataclass
from pathlib import Path
from typing import Any

INSTAGRAM_PACKAGE = "com.instagram.android"
AUTHORIZED_QA = {"vitreum_1", "vitreum_2"}

STOP_SIGNALS: dict[str, tuple[str, ...]] = {
    "LOGIN_REQUIRED": (
        "forgot password",
        "create new account",
        "log into instagram",
        "log in to instagram",
        "login_activity",
    ),
    "CHALLENGE": (
        "challenge",
        "checkpoint",
        "confirm it's you",
        "confirm your identity",
        "security code",
        "unusual activity",
        "suspicious login",
    ),
    "RESTRICTION": (
        "we restrict certain activity",
        "try again later",
        "please wait a few minutes",
        "feedback_required",
        "account suspended",
        "account disabled",
    ),
}

OWN_PROFILE_MARKERS = (
    "Edit profile",
    "Edit Profile",
    "Share profile",
    "Share Profile",
)


@dataclass
class QAError(Exception):
    code: str
    message: str

    def __str__(self) -> str:
        return f"{self.code}: {self.message}"


class AppiumHTTP:
    def __init__(self, base_url: str, timeout: float = 12.0) -> None:
        self.base_url = base_url.rstrip("/")
        self.timeout = timeout
        self.session_id: str | None = None

    def _request(self, method: str, path: str, payload: dict[str, Any] | None = None) -> Any:
        body = None if payload is None else json.dumps(payload).encode("utf-8")
        req = urllib.request.Request(
            f"{self.base_url}{path}",
            data=body,
            method=method,
            headers={"Content-Type": "application/json"},
        )
        try:
            with urllib.request.urlopen(req, timeout=self.timeout) as resp:
                data = resp.read()
        except urllib.error.HTTPError as exc:
            detail = exc.read().decode("utf-8", errors="replace")
            raise QAError("APPIUM_HTTP_ERROR", f"{exc.code} {detail[:800]}") from exc
        except (urllib.error.URLError, TimeoutError) as exc:
            raise QAError("APPIUM_UNAVAILABLE", str(exc)) from exc

        if not data:
            return None
        parsed = json.loads(data.decode("utf-8"))
        if isinstance(parsed, dict) and parsed.get("value") is not None:
            return parsed["value"]
        return parsed

    def start(self, device: str) -> None:
        caps = {
            "platformName": "Android",
            "appium:automationName": "UiAutomator2",
            "appium:udid": device,
            "appium:deviceName": device,
            "appium:appPackage": INSTAGRAM_PACKAGE,
            "appium:noReset": True,
            "appium:autoGrantPermissions": False,
            "appium:newCommandTimeout": 120,
        }
        value = self._request(
            "POST",
            "/session",
            {"capabilities": {"alwaysMatch": caps, "firstMatch": [{}]}},
        )
        if not isinstance(value, dict):
            raise QAError("APPIUM_SESSION_FAILED", f"Unexpected session response: {value!r}")
        sid = value.get("sessionId")
        if not sid:
            raise QAError("APPIUM_SESSION_FAILED", f"Missing sessionId: {value!r}")
        self.session_id = str(sid)

    def close(self) -> None:
        if not self.session_id:
            return
        try:
            self._request("DELETE", f"/session/{self.session_id}")
        finally:
            self.session_id = None

    def source(self) -> str:
        sid = self._sid()
        value = self._request("GET", f"/session/{sid}/source")
        return str(value or "")

    def find_elements(self, using: str, value: str) -> list[dict[str, Any]]:
        sid = self._sid()
        found = self._request(
            "POST",
            f"/session/{sid}/elements",
            {"using": using, "value": value},
        )
        return found if isinstance(found, list) else []

    def click(self, element: dict[str, Any]) -> None:
        sid = self._sid()
        eid = element_id(element)
        self._request("POST", f"/session/{sid}/element/{eid}/click", {})

    def send_keys(self, element: dict[str, Any], text: str) -> None:
        sid = self._sid()
        eid = element_id(element)
        self._request(
            "POST",
            f"/session/{sid}/element/{eid}/value",
            {"text": text, "value": list(text)},
        )

    def execute(self, script: str, args: list[Any]) -> Any:
        sid = self._sid()
        return self._request(
            "POST",
            f"/session/{sid}/execute/sync",
            {"script": script, "args": args},
        )

    def _sid(self) -> str:
        if not self.session_id:
            raise QAError("APPIUM_SESSION_MISSING", "No active Appium session")
        return self.session_id


def element_id(element: dict[str, Any]) -> str:
    for key in ("element-6066-11e4-a52e-4f735466cecf", "ELEMENT"):
        value = element.get(key)
        if value:
            return str(value)
    raise QAError("ELEMENT_ID_MISSING", repr(element))


def run_adb(device: str | None, *args: str, timeout: float = 10.0) -> str:
    cmd = ["adb"]
    if device:
        cmd += ["-s", device]
    cmd += list(args)
    try:
        cp = subprocess.run(
            cmd,
            text=True,
            capture_output=True,
            timeout=timeout,
            check=False,
        )
    except subprocess.TimeoutExpired as exc:
        raise QAError("ADB_TIMEOUT", " ".join(cmd)) from exc
    if cp.returncode != 0:
        detail = (cp.stderr or cp.stdout).strip()
        raise QAError("ADB_ERROR", detail[:800] or f"exit={cp.returncode}")
    return cp.stdout


def require_authorized_device(device: str) -> None:
    output = run_adb(None, "devices", "-l", timeout=8)
    line = next((line for line in output.splitlines() if line.startswith(device)), None)
    if not line:
        raise QAError("DEVICE_MISSING", f"{device} not present in adb devices")
    if "\tdevice" not in line and " device " not in f" {line} ":
        if "unauthorized" in line:
            raise QAError("DEVICE_UNAUTHORIZED", "Approve the standard USB debugging dialog on the device.")
        raise QAError("DEVICE_NOT_READY", line.strip())
    package = run_adb(device, "shell", "pm", "path", INSTAGRAM_PACKAGE, timeout=8).strip()
    if not package.startswith("package:"):
        raise QAError("INSTAGRAM_NOT_INSTALLED", INSTAGRAM_PACKAGE)


def open_instagram_url(device: str, url: str) -> None:
    if not is_instagram_url(url):
        raise QAError("URL_REJECTED", "Only https://www.instagram.com/... QA URLs are allowed")
    run_adb(
        device,
        "shell",
        "am",
        "start",
        "-W",
        "-a",
        "android.intent.action.VIEW",
        "-d",
        url,
        INSTAGRAM_PACKAGE,
        timeout=12,
    )
    time.sleep(2.0)


def is_instagram_url(url: str) -> bool:
    return bool(re.match(r"^https://(www\.)?instagram\.com/", url, re.IGNORECASE))


def scan_stop_signals(source: str) -> None:
    lowered = source.lower()
    for code, phrases in STOP_SIGNALS.items():
        for phrase in phrases:
            if phrase.lower() in lowered:
                raise QAError(f"STOP_{code}", f"Detected hard-stop signal: {phrase}")


def verify_actor(client: AppiumHTTP, device: str, actor: str) -> str:
    if actor not in AUTHORIZED_QA:
        raise QAError("ACTOR_NOT_AUTHORIZED", actor)
    open_instagram_url(device, f"https://www.instagram.com/{actor}/")
    source = client.source()
    scan_stop_signals(source)
    if actor.lower() not in source.lower():
        raise QAError("ACTOR_PROFILE_NOT_VISIBLE", actor)
    if not any(marker.lower() in source.lower() for marker in OWN_PROFILE_MARKERS):
        raise QAError(
            "ACTOR_NOT_CONFIRMED",
            "Own-profile markers are absent; refuse to act because the active QA identity is not proven.",
        )
    return source


def find_exact(client: AppiumHTTP, label: str) -> dict[str, Any] | None:
    strategies = [
        ("accessibility id", label),
        ("-android uiautomator", f'new UiSelector().text("{uia_escape(label)}")'),
        ("xpath", f'//*[@text={xpath_literal(label)} or @content-desc={xpath_literal(label)}]'),
    ]
    for using, value in strategies:
        found = client.find_elements(using, value)
        if found:
            return found[0]
    return None


def find_first_edit_text(client: AppiumHTTP) -> dict[str, Any] | None:
    found = client.find_elements("class name", "android.widget.EditText")
    return found[0] if found else None


def find_text_contains(client: AppiumHTTP, text: str) -> dict[str, Any] | None:
    found = client.find_elements("xpath", f'//*[contains(@text, {xpath_literal(text)})]')
    return found[0] if found else None


def uia_escape(text: str) -> str:
    return text.replace("\\", "\\\\").replace('"', '\\"')


def xpath_literal(text: str) -> str:
    if "'" not in text:
        return f"'{text}'"
    if '"' not in text:
        return f'"{text}"'
    parts = text.split("'")
    return "concat(" + ", \"'\", ".join(f"'{part}'" for part in parts) + ")"


def page_hash(source: str) -> str:
    return hashlib.sha256(source.encode("utf-8", errors="replace")).hexdigest()


def resource_snapshot(device: str) -> dict[str, Any]:
    pid = run_adb(device, "shell", "pidof", INSTAGRAM_PACKAGE, timeout=8).strip()
    mem = run_adb(device, "shell", "dumpsys", "meminfo", INSTAGRAM_PACKAGE, timeout=10)
    total_pss_kb = None
    for line in mem.splitlines():
        match = re.search(r"TOTAL PSS:\s*(\d+)", line)
        if match:
            total_pss_kb = int(match.group(1))
            break
    cpu_line = ""
    if pid:
        try:
            top = run_adb(device, "shell", "top", "-b", "-n", "1", "-p", pid, timeout=10)
            cpu_line = next((line.strip() for line in top.splitlines() if INSTAGRAM_PACKAGE in line), "")
        except QAError:
            cpu_line = ""
    return {
        "instagram_pid": pid or None,
        "instagram_total_pss_kb": total_pss_kb,
        "instagram_top_line": cpu_line or None,
    }


def emit_result(result: dict[str, Any], result_file: str | None) -> None:
    payload = json.dumps(result, ensure_ascii=False, indent=2, sort_keys=True)
    print(payload)
    if result_file:
        path = Path(result_file).resolve()
        state_root = (Path(__file__).parent / ".state").resolve()
        if state_root not in path.parents:
            raise QAError("RESULT_PATH_REJECTED", "Result file must be under .state/")
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(payload + "\n", encoding="utf-8")


def command_probe(client: AppiumHTTP, args: argparse.Namespace) -> dict[str, Any]:
    source = verify_actor(client, args.device, args.actor)
    return {
        "ok": True,
        "action": "probe",
        "actor": args.actor,
        "page_sha256": page_hash(source),
        "resources": resource_snapshot(args.device),
    }


def command_follow(client: AppiumHTTP, args: argparse.Namespace) -> dict[str, Any]:
    if args.target not in AUTHORIZED_QA or args.target == args.actor:
        raise QAError("TARGET_NOT_AUTHORIZED", args.target)
    verify_actor(client, args.device, args.actor)
    open_instagram_url(args.device, f"https://www.instagram.com/{args.target}/")
    source = client.source()
    scan_stop_signals(source)

    for state in ("Following", "Requested"):
        if find_exact(client, state):
            return {"ok": True, "action": "follow", "state": state.lower(), "idempotent_noop": True}

    button = find_exact(client, "Follow")
    if not button:
        raise QAError("FOLLOW_CONTROL_NOT_FOUND", args.target)
    client.click(button)
    time.sleep(2.0)
    source = client.source()
    scan_stop_signals(source)
    for state in ("Following", "Requested"):
        if find_exact(client, state):
            return {"ok": True, "action": "follow", "state": state.lower(), "idempotent_noop": False}
    raise QAError("FOLLOW_READBACK_FAILED", args.target)


def command_like(client: AppiumHTTP, args: argparse.Namespace) -> dict[str, Any]:
    verify_actor(client, args.device, args.actor)
    open_instagram_url(args.device, args.media_url)
    source = client.source()
    scan_stop_signals(source)

    if find_exact(client, "Unlike"):
        return {"ok": True, "action": "like", "state": "liked", "idempotent_noop": True}

    button = find_exact(client, "Like")
    if not button:
        raise QAError("LIKE_CONTROL_NOT_FOUND", args.media_url)
    client.click(button)
    time.sleep(1.5)
    source = client.source()
    scan_stop_signals(source)
    if find_exact(client, "Unlike"):
        return {"ok": True, "action": "like", "state": "liked", "idempotent_noop": False}
    raise QAError("LIKE_READBACK_FAILED", args.media_url)


def command_unlike(client: AppiumHTTP, args: argparse.Namespace) -> dict[str, Any]:
    verify_actor(client, args.device, args.actor)
    open_instagram_url(args.device, args.media_url)
    source = client.source()
    scan_stop_signals(source)

    if find_exact(client, "Like"):
        return {"ok": True, "action": "unlike", "state": "not_liked", "idempotent_noop": True}

    button = find_exact(client, "Unlike")
    if not button:
        raise QAError("UNLIKE_CONTROL_NOT_FOUND", args.media_url)
    client.click(button)
    time.sleep(1.5)
    source = client.source()
    scan_stop_signals(source)
    if find_exact(client, "Like"):
        return {"ok": True, "action": "unlike", "state": "not_liked", "idempotent_noop": False}
    raise QAError("UNLIKE_READBACK_FAILED", args.media_url)


def command_comment(client: AppiumHTTP, args: argparse.Namespace) -> dict[str, Any]:
    text = args.text.strip()
    if not text or len(text) > 500:
        raise QAError("COMMENT_TEXT_REJECTED", "Comment must be 1..500 characters for QA")
    verify_actor(client, args.device, args.actor)
    open_instagram_url(args.device, args.media_url)
    source = client.source()
    scan_stop_signals(source)

    if text in source:
        return {"ok": True, "action": "comment", "state": "present", "idempotent_noop": True}

    button = find_exact(client, "Comment")
    if not button:
        raise QAError("COMMENT_CONTROL_NOT_FOUND", args.media_url)
    client.click(button)
    time.sleep(1.0)
    source = client.source()
    scan_stop_signals(source)

    editor = find_first_edit_text(client)
    if not editor:
        raise QAError("COMMENT_EDITOR_NOT_FOUND", args.media_url)
    client.send_keys(editor, text)

    post = find_exact(client, "Post")
    if not post:
        raise QAError("COMMENT_POST_CONTROL_NOT_FOUND", args.media_url)
    client.click(post)
    time.sleep(2.0)
    source = client.source()
    scan_stop_signals(source)
    if text not in source:
        raise QAError("COMMENT_READBACK_FAILED", args.media_url)

    cleaned = False
    if args.cleanup:
        target = find_text_contains(client, text)
        if not target:
            raise QAError("COMMENT_CLEANUP_TARGET_NOT_FOUND", text)
        client.execute("mobile: longClickGesture", [{"elementId": element_id(target), "duration": 800}])
        time.sleep(0.8)
        delete = find_exact(client, "Delete")
        if not delete:
            raise QAError("COMMENT_DELETE_CONTROL_NOT_FOUND", text)
        client.click(delete)
        time.sleep(1.5)
        source = client.source()
        scan_stop_signals(source)
        cleaned = text not in source
        if not cleaned:
            raise QAError("COMMENT_CLEANUP_READBACK_FAILED", text)

    return {
        "ok": True,
        "action": "comment",
        "state": "deleted_after_readback" if cleaned else "present",
        "idempotent_noop": False,
        "cleanup": cleaned,
    }


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="Authorized QA-only Instagram official-app actuator")
    parser.add_argument("--device", required=True)
    parser.add_argument("--actor", required=True, choices=sorted(AUTHORIZED_QA))
    parser.add_argument("--appium", default="http://127.0.0.1:4723")
    parser.add_argument("--result-file")
    sub = parser.add_subparsers(dest="command", required=True)

    sub.add_parser("probe")

    follow = sub.add_parser("follow")
    follow.add_argument("--target", required=True, choices=sorted(AUTHORIZED_QA))

    for name in ("like", "unlike"):
        p = sub.add_parser(name)
        p.add_argument("--media-url", required=True)

    comment = sub.add_parser("comment")
    comment.add_argument("--media-url", required=True)
    comment.add_argument("--text", required=True)
    comment.add_argument("--cleanup", action="store_true")
    return parser


def main() -> int:
    args = build_parser().parse_args()
    if getattr(args, "media_url", None) and not is_instagram_url(args.media_url):
        raise QAError("URL_REJECTED", args.media_url)

    require_authorized_device(args.device)
    client = AppiumHTTP(args.appium)
    client.start(args.device)
    try:
        source = client.source()
        scan_stop_signals(source)
        if args.command == "probe":
            result = command_probe(client, args)
        elif args.command == "follow":
            result = command_follow(client, args)
        elif args.command == "like":
            result = command_like(client, args)
        elif args.command == "unlike":
            result = command_unlike(client, args)
        elif args.command == "comment":
            result = command_comment(client, args)
        else:
            raise QAError("COMMAND_UNSUPPORTED", args.command)
        result["resources_after"] = resource_snapshot(args.device)
        emit_result(result, args.result_file)
        return 0
    finally:
        client.close()


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except QAError as exc:
        payload = {"ok": False, "code": exc.code, "message": exc.message}
        print(json.dumps(payload, ensure_ascii=False, sort_keys=True), file=sys.stderr)
        raise SystemExit(2)
