from __future__ import annotations

import io
import json
import os
import shutil
import signal
import socket
import subprocess
import threading
import time
import zipfile
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Sequence

from cryptography.fernet import Fernet, InvalidToken

from community_browser_cdp import (
    CdpError,
    ChromeDevTools,
    classify_instagram_state,
    submit_code,
    submit_login,
    wait_for_state,
)


DEFAULT_LOGIN_URL = "https://www.instagram.com/accounts/login/"
STARTUP_TIMEOUT_SECONDS = 8.0

_EXCLUDED_NAMES = {
    "DevToolsActivePort",
    "SingletonCookie",
    "SingletonLock",
    "SingletonSocket",
}
_EXCLUDED_DIRS = {
    "Cache",
    "Code Cache",
    "GPUCache",
    "GrShaderCache",
    "GraphiteDawnCache",
    "ShaderCache",
    "Crashpad",
}


class CommunityBrowserError(RuntimeError):
    def __init__(self, code: str, message: str, *, status: int = 409) -> None:
        super().__init__(message)
        self.code = code
        self.message = message
        self.status = status


@dataclass
class ActiveBrowser:
    user_id: str
    profile_dir: Path
    process: subprocess.Popen[Any]
    started_at: str
    chrome_path: Path
    devtools_port: int
    cleanup_paths: tuple[Path, ...] = ()

class ProfileVault:
    """Encrypted-at-rest archive for a tenant-isolated Chrome user-data directory.

    Chrome itself needs a normal filesystem profile while running. The profile is
    decrypted only into the active runtime directory, then encrypted again after
    Chrome exits. Raw cookies/session tokens are never returned by this class or
    exposed through the HTTP API.
    """

    def __init__(self, state_dir: Path) -> None:
        self.state_dir = Path(state_dir)
        self.profiles_dir = self.state_dir / "profiles"
        self.runtime_dir = self.state_dir / "runtime"
        self.metadata_dir = self.state_dir / "metadata"
        self.state_dir.mkdir(parents=True, exist_ok=True)
        self.profiles_dir.mkdir(parents=True, exist_ok=True)
        self.runtime_dir.mkdir(parents=True, exist_ok=True)
        self.metadata_dir.mkdir(parents=True, exist_ok=True)

        self.key_path = self.state_dir / "profile_master.key"
        external = os.getenv("VITREUM_COMMUNITY_PROFILE_KEY", "").strip()
        require_external = os.getenv(
            "VITREUM_COMMUNITY_REQUIRE_EXTERNAL_KEY", ""
        ).strip() == "1"
        if external:
            key = external.encode("ascii")
            self.key_mode = "external_key"
        elif require_external:
            raise RuntimeError(
                "VITREUM_COMMUNITY_PROFILE_KEY is required when "
                "VITREUM_COMMUNITY_REQUIRE_EXTERNAL_KEY=1"
            )
        else:
            if self.key_path.exists():
                key = self.key_path.read_bytes().strip()
            else:
                key = Fernet.generate_key()
                tmp = self.key_path.with_suffix(".tmp")
                tmp.write_bytes(key)
                try:
                    os.chmod(tmp, 0o600)
                except OSError:
                    pass
                tmp.replace(self.key_path)
            try:
                os.chmod(self.key_path, 0o600)
            except OSError:
                pass
            self.key_mode = "local_poc_key"
        self.fernet = Fernet(key)

    @staticmethod
    def _validate_user_id(user_id: str) -> str:
        value = str(user_id or "")
        if not value or not all(ch.isalnum() or ch in "_-" for ch in value):
            raise CommunityBrowserError(
                "invalid_user_id", "Community browser user identity is invalid", status=400
            )
        return value

    def encrypted_profile_path(self, user_id: str) -> Path:
        safe = self._validate_user_id(user_id)
        return self.profiles_dir / f"{safe}.profile.enc"

    def profile_exists(self, user_id: str) -> bool:
        return self.encrypted_profile_path(user_id).exists()

    def metadata_path(self, user_id: str) -> Path:
        safe = self._validate_user_id(user_id)
        return self.metadata_dir / f"{safe}.json"

    def read_metadata(self, user_id: str) -> dict[str, Any]:
        path = self.metadata_path(user_id)
        if not path.exists():
            return {}
        try:
            payload = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, ValueError):
            return {}
        return payload if isinstance(payload, dict) else {}

    def write_metadata(self, user_id: str, payload: dict[str, Any]) -> None:
        path = self.metadata_path(user_id)
        tmp = path.with_suffix(".tmp")
        tmp.write_text(json.dumps(payload, separators=(",", ":"), sort_keys=True), encoding="utf-8")
        try:
            os.chmod(tmp, 0o600)
        except OSError:
            pass
        tmp.replace(path)

    def delete_metadata(self, user_id: str) -> None:
        path = self.metadata_path(user_id)
        if path.exists():
            path.unlink()

    def new_runtime_dir(self, user_id: str) -> Path:
        safe = self._validate_user_id(user_id)
        stamp = f"{int(time.time() * 1000)}-{os.getpid()}"
        path = self.runtime_dir / f"{safe}-{stamp}"
        path.mkdir(parents=True, exist_ok=False)
        return path

    @staticmethod
    def _safe_extract(blob: bytes, destination: Path) -> None:
        with zipfile.ZipFile(io.BytesIO(blob), "r") as archive:
            root = destination.resolve()
            for info in archive.infolist():
                candidate = (destination / info.filename).resolve()
                if root != candidate and root not in candidate.parents:
                    raise CommunityBrowserError(
                        "profile_archive_invalid",
                        "Stored Community browser profile is invalid",
                        status=500,
                    )
            archive.extractall(destination)

    def restore(self, user_id: str, destination: Path) -> bool:
        encrypted = self.encrypted_profile_path(user_id)
        if not encrypted.exists():
            return False
        try:
            plain = self.fernet.decrypt(encrypted.read_bytes())
        except InvalidToken as exc:
            raise CommunityBrowserError(
                "profile_decrypt_failed",
                "Stored Community browser profile could not be decrypted",
                status=500,
            ) from exc
        self._safe_extract(plain, destination)
        return True

    @staticmethod
    def _should_archive(relative: Path) -> bool:
        if relative.name in _EXCLUDED_NAMES:
            return False
        return not any(part in _EXCLUDED_DIRS for part in relative.parts)

    def save(self, user_id: str, source: Path) -> Path:
        source = Path(source)
        if not source.exists():
            raise CommunityBrowserError(
                "runtime_profile_missing",
                "Community browser runtime profile is unavailable",
                status=500,
            )

        buffer = io.BytesIO()
        with zipfile.ZipFile(
            buffer, mode="w", compression=zipfile.ZIP_DEFLATED, compresslevel=3
        ) as archive:
            for path in source.rglob("*"):
                if not path.is_file():
                    continue
                relative = path.relative_to(source)
                if not self._should_archive(relative):
                    continue
                try:
                    archive.write(path, relative.as_posix())
                except (PermissionError, OSError):
                    continue

        sealed = self.fernet.encrypt(buffer.getvalue())
        destination = self.encrypted_profile_path(user_id)
        tmp = destination.with_suffix(destination.suffix + ".tmp")
        tmp.write_bytes(sealed)
        try:
            os.chmod(tmp, 0o600)
        except OSError:
            pass
        tmp.replace(destination)
        return destination

    def delete(self, user_id: str) -> None:
        path = self.encrypted_profile_path(user_id)
        if path.exists():
            path.unlink()
        self.delete_metadata(user_id)

    def remove_runtime(self, path: Path) -> None:
        shutil.rmtree(path, ignore_errors=True)


class CommunityBrowserManager:
    """Single-slot persistent Chrome manager for customer Community sessions."""

    def __init__(
        self,
        state_dir: Path,
        *,
        chrome_executable: str | Path | None = None,
        login_url: str = DEFAULT_LOGIN_URL,
    ) -> None:
        self.vault = ProfileVault(Path(state_dir))
        self._chrome_executable = Path(chrome_executable) if chrome_executable else None
        self.login_url = login_url
        self._lock = threading.RLock()
        self._active: ActiveBrowser | None = None
        self.viewport_width = int(os.getenv("VITREUM_COMMUNITY_VIEWPORT_WIDTH", "1365"))
        self.viewport_height = int(os.getenv("VITREUM_COMMUNITY_VIEWPORT_HEIGHT", "768"))
        self.device_scale_factor = float(os.getenv("VITREUM_COMMUNITY_DEVICE_SCALE_FACTOR", "1"))
        self.timezone_id = os.getenv("VITREUM_COMMUNITY_TIMEZONE", "").strip() or None
        self.locale = os.getenv("VITREUM_COMMUNITY_LOCALE", "en-US").strip() or None

    @staticmethod
    def _now() -> str:
        return datetime.now(timezone.utc).isoformat()

    @staticmethod
    def _empty_activity() -> dict[str, Any]:
        return {
            "likes": 0,
            "follows": 0,
            "comments": 0,
            "total": 0,
            "lastActivityAt": None,
        }

    def _metadata(self, user_id: str) -> dict[str, Any]:
        payload = self.vault.read_metadata(user_id)
        activity = payload.get("activity")
        if not isinstance(activity, dict):
            activity = self._empty_activity()
        else:
            base = self._empty_activity()
            base.update({key: activity.get(key, base[key]) for key in base})
            activity = base
        payload["activity"] = activity
        return payload

    def _find_chrome(self) -> Path:
        configured = os.getenv("VITREUM_CHROME_EXECUTABLE", "").strip()
        if configured:
            path = Path(configured)
            if path.exists():
                return path
            raise CommunityBrowserError(
                "chrome_not_found",
                "Configured Chrome executable does not exist",
                status=500,
            )

        if self._chrome_executable:
            if self._chrome_executable.exists():
                return self._chrome_executable
            raise CommunityBrowserError(
                "chrome_not_found",
                "Configured Chrome executable does not exist",
                status=500,
            )

        for command in (
            "google-chrome-stable",
            "google-chrome",
            "chromium",
            "chromium-browser",
            "chrome",
        ):
            found = shutil.which(command)
            if found:
                return Path(found)

        candidates: list[Path] = []
        for env_name in ("PROGRAMFILES", "PROGRAMFILES(X86)", "LOCALAPPDATA"):
            base = os.getenv(env_name, "").strip()
            if not base:
                continue
            candidates.append(
                Path(base) / "Google" / "Chrome" / "Application" / "chrome.exe"
            )
        for candidate in candidates:
            if candidate.exists():
                return candidate
        raise CommunityBrowserError(
            "chrome_not_found",
            "Google Chrome/Chromium is not installed on this Vitreum host",
            status=503,
        )

    @staticmethod
    def _free_loopback_port() -> int:
        with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as sock:
            sock.bind(("127.0.0.1", 0))
            return int(sock.getsockname()[1])

    @staticmethod
    def _terminate_process_tree(process: subprocess.Popen[Any]) -> None:
        if process.poll() is not None:
            return
        if os.name == "nt":
            subprocess.run(
                ["taskkill", "/PID", str(process.pid), "/T", "/F"],
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
                check=False,
            )
        else:
            try:
                os.killpg(process.pid, signal.SIGTERM)
            except ProcessLookupError:
                return
            try:
                process.wait(timeout=5)
            except subprocess.TimeoutExpired:
                try:
                    os.killpg(process.pid, signal.SIGKILL)
                except ProcessLookupError:
                    pass
        try:
            process.wait(timeout=5)
        except subprocess.TimeoutExpired:
            pass

    def _persist_and_clear_locked(self, *, save: bool) -> None:
        active = self._active
        if active is None:
            return
        self._terminate_process_tree(active.process)
        if save:
            self.vault.save(active.user_id, active.profile_dir)
        self.vault.remove_runtime(active.profile_dir)
        for cleanup_path in active.cleanup_paths:
            if cleanup_path.is_dir():
                shutil.rmtree(cleanup_path, ignore_errors=True)
            else:
                try:
                    cleanup_path.unlink()
                except FileNotFoundError:
                    pass
        self._active = None

    def _reap_if_exited_locked(self) -> None:
        active = self._active
        if active is not None and active.process.poll() is not None:
            self._persist_and_clear_locked(save=True)

    @staticmethod
    def _busy_error() -> CommunityBrowserError:
        return CommunityBrowserError(
            "runtime_busy",
            "The Social interactions browser is busy with another queued customer",
            status=409,
        )

    def _owned_active_locked(self, user_id: str) -> ActiveBrowser | None:
        active = self._active
        if active is None:
            return None
        if active.user_id != user_id:
            raise self._busy_error()
        return active

    @staticmethod
    def _cdp(active: ActiveBrowser) -> ChromeDevTools:
        return ChromeDevTools(active.devtools_port)

    def _auth_state_locked(self, user_id: str) -> dict[str, Any]:
        active = self._owned_active_locked(user_id)
        if active is None:
            metadata = self._metadata(user_id)
            if self.vault.profile_exists(user_id) and metadata.get("connected"):
                return {
                    "authState": "connected",
                    "instagramText": "",
                    "feedbackText": "",
                    "hasSession": True,
                }
            return {
                "authState": "login_required",
                "instagramText": "",
                "feedbackText": "",
                "hasSession": False,
            }
        try:
            return classify_instagram_state(self._cdp(active))
        except Exception:
            return {
                "authState": "unknown",
                "instagramText": "",
                "feedbackText": "",
                "hasSession": False,
            }

    def _status_locked(
        self,
        user_id: str,
        *,
        auth: dict[str, Any] | None = None,
    ) -> dict[str, Any]:
        self._reap_if_exited_locked()
        active = self._active
        own_active = bool(active and active.user_id == user_id)
        busy = bool(active and active.user_id != user_id)
        profile_stored = self.vault.profile_exists(user_id)
        metadata = self._metadata(user_id)

        if auth is None:
            if own_active:
                auth = self._auth_state_locked(user_id)
            elif profile_stored and metadata.get("connected"):
                auth = {
                    "authState": "connected",
                    "instagramText": "",
                    "feedbackText": "",
                    "hasSession": True,
                }
            else:
                auth = {
                    "authState": "login_required",
                    "instagramText": "",
                    "feedbackText": "",
                    "hasSession": False,
                }

        auth_state = str(auth.get("authState") or "unknown")
        if own_active:
            status = "active"
        elif profile_stored and metadata.get("connected"):
            status = "connected"
        elif profile_stored:
            status = "stored"
        else:
            status = "not_connected"

        return {
            "status": status,
            "authState": auth_state,
            "profileStored": profile_stored,
            "runtimeActive": own_active,
            "runtimeBusy": busy,
            "startedAt": active.started_at if own_active and active else None,
            "connectedAt": metadata.get("connectedAt"),
            "lastVerifiedAt": metadata.get("lastVerifiedAt"),
            "activity": metadata.get("activity") or self._empty_activity(),
            "instagramText": str(auth.get("instagramText") or ""),
            "feedbackText": str(auth.get("feedbackText") or ""),
            "keyMode": self.vault.key_mode,
        }

    def status(self, user_id: str) -> dict[str, Any]:
        with self._lock:
            return self._status_locked(user_id)

    def _mark_connected_locked(self, user_id: str) -> dict[str, Any]:
        metadata = self._metadata(user_id)
        now = self._now()
        metadata["connected"] = True
        metadata["connectedAt"] = metadata.get("connectedAt") or now
        metadata["lastVerifiedAt"] = now
        metadata["activity"] = metadata.get("activity") or self._empty_activity()
        self.vault.write_metadata(user_id, metadata)
        self._persist_and_clear_locked(save=True)
        return self._status_locked(user_id)

    def _find_xvfb_run(self) -> Path:
        configured = os.getenv("VITREUM_XVFB_RUN", "").strip()
        if configured:
            path = Path(configured)
            if path.exists():
                return path
            raise CommunityBrowserError(
                "xvfb_not_found",
                "Configured xvfb-run executable does not exist",
                status=503,
            )
        found = shutil.which("xvfb-run")
        if found:
            return Path(found)
        raise CommunityBrowserError(
            "xvfb_not_found",
            "xvfb-run is required for the Linux Community browser runtime",
            status=503,
        )

    def _build_chrome_command(
        self,
        *,
        chrome: Path,
        runtime_dir: Path,
        port: int,
        start_url: str,
        proxy_server: str | None = None,
        extra_args: Sequence[str] = (),
    ) -> list[str]:
        command = [
            str(chrome),
            f"--user-data-dir={runtime_dir}",
            "--profile-directory=Default",
            "--remote-debugging-address=127.0.0.1",
            f"--remote-debugging-port={port}",
            f"--remote-allow-origins=http://127.0.0.1:{port}",
            "--no-first-run",
            "--no-default-browser-check",
            "--disable-sync",
            "--disable-component-update",
            "--disable-background-mode",
        ]
        if proxy_server and "@" in proxy_server:
            raise CommunityBrowserError(
                "proxy_credentials_in_argument",
                "Proxy credentials must not be embedded in the Chrome proxy argument",
                status=400,
            )
        if proxy_server:
            command.extend(
                [
                    f"--proxy-server={proxy_server}",
                    "--proxy-bypass-list=localhost;127.0.0.1;[::1]",
                ]
            )
        xvfb_run: Path | None = None
        if os.name != "nt":
            xvfb_run = self._find_xvfb_run()
            command.extend(
                [
                    "--ignore-gpu-blocklist",
                    f"--window-size={self.viewport_width},{self.viewport_height}",
                    f"--force-device-scale-factor={self.device_scale_factor}",
                ]
            )
            if self.locale:
                command.append(f"--lang={self.locale}")
        command.extend(str(value) for value in extra_args if str(value).strip())
        command.append(start_url)
        if xvfb_run is not None:
            command = [
                str(xvfb_run),
                "-a",
                "-s",
                (
                    f"-screen 0 {self.viewport_width}x{self.viewport_height}x24 "
                    "-nolisten tcp"
                ),
                *command,
            ]
        return command

    def _launch_locked(
        self,
        user_id: str,
        *,
        start_url: str,
        proxy_server: str | None = None,
        extra_args: Sequence[str] = (),
        cleanup_paths: Sequence[Path] = (),
    ) -> tuple[ActiveBrowser, bool]:
        chrome = self._find_chrome()
        runtime_dir = self.vault.new_runtime_dir(user_id)
        restored = self.vault.restore(user_id, runtime_dir)
        port = self._free_loopback_port()
        cleanup = tuple(Path(path) for path in cleanup_paths)
        try:
            command = self._build_chrome_command(
                chrome=chrome,
                runtime_dir=runtime_dir,
                port=port,
                start_url=start_url,
                proxy_server=proxy_server,
                extra_args=extra_args,
            )
            creationflags = (
                getattr(subprocess, "CREATE_NEW_PROCESS_GROUP", 0)
                if os.name == "nt"
                else 0
            )
            process_env = None
            if self.timezone_id:
                process_env = os.environ.copy()
                process_env["TZ"] = self.timezone_id
            process = subprocess.Popen(
                command,
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
                creationflags=creationflags,
                start_new_session=os.name != "nt",
                env=process_env,
            )
            cdp = ChromeDevTools(port)
            try:
                cdp.wait_ready(process, STARTUP_TIMEOUT_SECONDS)
            except CdpError as exc:
                self._terminate_process_tree(process)
                raise CommunityBrowserError(
                    "chrome_start_timeout",
                    str(exc),
                    status=504,
                ) from exc

            active = ActiveBrowser(
                user_id=user_id,
                profile_dir=runtime_dir,
                process=process,
                started_at=self._now(),
                chrome_path=chrome,
                devtools_port=port,
                cleanup_paths=cleanup,
            )
            self._active = active
            try:
                cdp.configure(
                    width=self.viewport_width,
                    height=self.viewport_height,
                    device_scale_factor=self.device_scale_factor,
                    timezone_id=self.timezone_id,
                    locale=self.locale,
                )
            except CdpError:
                pass
            return active, restored
        except Exception:
            if self._active is not None and self._active.user_id == user_id:
                self._persist_and_clear_locked(save=False)
            else:
                self.vault.remove_runtime(runtime_dir)
                for cleanup_path in cleanup:
                    if cleanup_path.is_dir():
                        shutil.rmtree(cleanup_path, ignore_errors=True)
                    else:
                        try:
                            cleanup_path.unlink()
                        except FileNotFoundError:
                            pass
            raise

    def _start_locked(self, user_id: str) -> dict[str, Any]:
        self._reap_if_exited_locked()
        if self._active is not None:
            if self._active.user_id == user_id:
                return self._status_locked(user_id)
            raise self._busy_error()

        start_url = (
            "https://www.instagram.com/"
            if self.vault.profile_exists(user_id)
            else self.login_url
        )
        active, _ = self._launch_locked(user_id, start_url=start_url)
        try:
            cdp = self._cdp(active)
            auth = wait_for_state(cdp, previous="unknown", timeout=8.0)
            if auth.get("authState") == "connected":
                return self._mark_connected_locked(user_id)
            return self._status_locked(user_id, auth=auth)
        except Exception:
            if self._active is not None and self._active.user_id == user_id:
                self._persist_and_clear_locked(save=False)
            raise

    def start(self, user_id: str) -> dict[str, Any]:
        with self._lock:
            return self._start_locked(user_id)

    def start_neutral(
        self,
        user_id: str,
        *,
        start_url: str,
        proxy_server: str | None = None,
        extra_args: Sequence[str] = (),
        cleanup_paths: Sequence[Path] = (),
    ) -> dict[str, Any]:
        if "instagram.com" in start_url.lower():
            raise CommunityBrowserError(
                "neutral_url_invalid",
                "Neutral qualification cannot start on Instagram",
                status=400,
            )
        with self._lock:
            self._reap_if_exited_locked()
            if self._active is not None:
                if self._active.user_id != user_id:
                    raise self._busy_error()
                return {
                    "status": "active",
                    "runtimeActive": True,
                    "profileRestored": self.vault.profile_exists(user_id),
                    "startedAt": self._active.started_at,
                    "proxyEnabled": bool(proxy_server or extra_args),
                }
            active, restored = self._launch_locked(
                user_id,
                start_url=start_url,
                proxy_server=proxy_server,
                extra_args=extra_args,
                cleanup_paths=cleanup_paths,
            )
            return {
                "status": "active",
                "runtimeActive": True,
                "profileRestored": restored,
                "startedAt": active.started_at,
                "proxyEnabled": bool(proxy_server or extra_args),
            }

    def active_devtools(self, user_id: str) -> ChromeDevTools:
        with self._lock:
            self._reap_if_exited_locked()
            active = self._owned_active_locked(user_id)
            if active is None:
                raise CommunityBrowserError(
                    "runtime_not_active",
                    "No Community browser runtime is active for this profile",
                    status=409,
                )
            return self._cdp(active)

    def stop_neutral(self, user_id: str, *, save: bool = True) -> dict[str, Any]:
        with self._lock:
            self._reap_if_exited_locked()
            active = self._owned_active_locked(user_id)
            if active is not None:
                self._persist_and_clear_locked(save=save)
            return {
                "status": "stored" if self.vault.profile_exists(user_id) else "not_stored",
                "runtimeActive": False,
                "profileStored": self.vault.profile_exists(user_id),
            }

    def submit_credentials(
        self,
        user_id: str,
        username: str,
        password: str,
    ) -> dict[str, Any]:
        if not username or not password:
            raise CommunityBrowserError(
                "credentials_required",
                "Instagram username and password are required",
                status=400,
            )
        with self._lock:
            self._reap_if_exited_locked()
            if self._active is None:
                started = self._start_locked(user_id)
                if started.get("status") == "connected":
                    return started
            active = self._owned_active_locked(user_id)
            if active is None:
                return self._status_locked(user_id)

            current = self._auth_state_locked(user_id)
            if current.get("authState") == "connected":
                return self._mark_connected_locked(user_id)
            if current.get("authState") != "login_required":
                return self._status_locked(user_id, auth=current)

            try:
                submit_login(self._cdp(active), username, password)
            except CdpError as exc:
                raise CommunityBrowserError(
                    "instagram_login_unavailable",
                    str(exc),
                    status=409,
                ) from exc
            finally:
                username = ""
                password = ""

            result = wait_for_state(
                self._cdp(active),
                previous="login_required",
                timeout=18.0,
            )
            if result.get("authState") == "connected":
                return self._mark_connected_locked(user_id)
            return self._status_locked(user_id, auth=result)

    def submit_verification_code(self, user_id: str, code: str) -> dict[str, Any]:
        value = str(code or "").strip()
        if not value:
            raise CommunityBrowserError(
                "verification_code_required",
                "Instagram verification code is required",
                status=400,
            )
        with self._lock:
            self._reap_if_exited_locked()
            active = self._owned_active_locked(user_id)
            if active is None:
                raise CommunityBrowserError(
                    "runtime_not_active",
                    "Instagram verification session is no longer active",
                    status=409,
                )
            current = self._auth_state_locked(user_id)
            if current.get("authState") != "code_required":
                return self._status_locked(user_id, auth=current)

            try:
                submit_code(self._cdp(active), value)
            except CdpError as exc:
                raise CommunityBrowserError(
                    "instagram_verification_unavailable",
                    str(exc),
                    status=409,
                ) from exc
            finally:
                value = ""

            result = wait_for_state(
                self._cdp(active),
                previous="code_required",
                timeout=18.0,
            )
            if result.get("authState") == "connected":
                return self._mark_connected_locked(user_id)
            return self._status_locked(user_id, auth=result)

    def save_and_stop(self, user_id: str) -> dict[str, Any]:
        with self._lock:
            self._reap_if_exited_locked()
            active = self._owned_active_locked(user_id)
            if active is None:
                if self.vault.profile_exists(user_id):
                    return self._status_locked(user_id)
                raise CommunityBrowserError(
                    "runtime_not_active",
                    "No Social interactions browser session is active",
                    status=409,
                )
            self._persist_and_clear_locked(save=True)
            return self._status_locked(user_id)

    def cancel(self, user_id: str) -> dict[str, Any]:
        with self._lock:
            self._reap_if_exited_locked()
            active = self._owned_active_locked(user_id)
            if active is not None:
                self._persist_and_clear_locked(save=False)
            return self._status_locked(user_id)

    def disconnect(self, user_id: str) -> dict[str, Any]:
        with self._lock:
            self._reap_if_exited_locked()
            active = self._owned_active_locked(user_id)
            if active is not None:
                self._persist_and_clear_locked(save=False)
            self.vault.delete(user_id)
            return self._status_locked(user_id)

    def shutdown(self) -> None:
        with self._lock:
            if self._active is not None:
                self._persist_and_clear_locked(save=True)
