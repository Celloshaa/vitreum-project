from __future__ import annotations

import fcntl
import json
import os
import re
import signal
import socket
import subprocess
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import BinaryIO, Protocol, Sequence

from .profile_store import PortableProfileStore, ProfileArtifactError


_PROFILE_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
_DEFAULT_BYPASS = ("localhost", "127.0.0.1", "[::1]")
_WEBRTC_IP_HANDLING_VALUE = "disable_non_proxied_udp"
_PROXIED_WEBRTC_POLICY = (
    f"--force-webrtc-ip-handling-policy={_WEBRTC_IP_HANDLING_VALUE}"
)


class BrowserControlError(RuntimeError):
    """Raised when the Chrome runtime cannot honor the requested binding."""


@dataclass(frozen=True)
class ProxyBinding:
    """A Chrome-native proxy binding.

    ``server`` is passed to Chrome's ``--proxy-server`` unchanged after basic
    secret-safety validation. Vitreum intentionally does not enumerate proxy
    protocols here: the supported syntax is whatever the selected Chrome build
    supports. Authenticated or otherwise complex upstream routes can be exposed
    to Chrome through a local adapter such as Xray.
    """

    server: str
    bypass: tuple[str, ...] = _DEFAULT_BYPASS

    def __post_init__(self) -> None:
        server = self.server.strip()
        if not server:
            raise ValueError("proxy server must not be empty")
        if any(char in server for char in ("\n", "\r", "\x00")):
            raise ValueError("proxy server contains invalid control characters")
        if "@" in server:
            raise ValueError("proxy credentials must not be embedded in Chrome arguments")
        object.__setattr__(self, "server", server)

    def chrome_args(self) -> tuple[str, ...]:
        args = [f"--proxy-server={self.server}"]
        if self.bypass:
            args.append(f"--proxy-bypass-list={';'.join(self.bypass)}")
        # Keep WebRTC on the configured proxy path. Chromium otherwise allows
        # non-proxied UDP, which can expose the host's direct network address.
        args.append(_PROXIED_WEBRTC_POLICY)
        return tuple(args)


@dataclass(frozen=True)
class ChromeLaunchRequest:
    profile_id: str
    user_data_dir: Path
    debugging_port: int
    proxy: ProxyBinding | None = None
    start_url: str = "about:blank"


@dataclass(frozen=True)
class BrowserState:
    profile_id: str
    user_data_dir: Path
    debugging_port: int
    proxy_enabled: bool
    proxy_server: str | None
    started_at: str


class RuntimeBackend(Protocol):
    """Runtime boundary for a normal Chrome-compatible browser.

    A later adapter may launch Chrome through a service manager or another
    execution environment. The controller itself does not know about product-domain
    policy, route providers, credentials, or any particular host topology.
    """

    def start(self, request: ChromeLaunchRequest) -> object: ...

    def stop(self, handle: object) -> None: ...

    def is_alive(self, handle: object) -> bool: ...


def _configure_profile_network_preferences(
    user_data_dir: Path,
    *,
    proxied: bool,
) -> None:
    """Persist Vitreum-owned WebRTC route safety in Chrome's profile prefs."""

    preferences_path = user_data_dir / "Default" / "Preferences"
    if not preferences_path.exists() and not proxied:
        return

    preferences: dict[str, object] = {}
    if preferences_path.exists():
        try:
            loaded = json.loads(preferences_path.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError) as exc:
            raise BrowserControlError("Chrome profile Preferences are unreadable") from exc
        if not isinstance(loaded, dict):
            raise BrowserControlError("Chrome profile Preferences must be a JSON object")
        preferences = loaded

    webrtc_value = preferences.get("webrtc")
    if webrtc_value is None:
        webrtc: dict[str, object] = {}
    elif isinstance(webrtc_value, dict):
        webrtc = dict(webrtc_value)
    else:
        raise BrowserControlError("Chrome profile WebRTC preferences are malformed")

    if proxied:
        webrtc["ip_handling_policy"] = _WEBRTC_IP_HANDLING_VALUE
        preferences["webrtc"] = webrtc
    else:
        webrtc.pop("ip_handling_policy", None)
        if webrtc:
            preferences["webrtc"] = webrtc
        else:
            preferences.pop("webrtc", None)

    preferences_path.parent.mkdir(parents=True, exist_ok=True)
    temporary = preferences_path.with_name("Preferences.vitreum.tmp")
    temporary.write_text(
        json.dumps(preferences, separators=(",", ":"), sort_keys=True),
        encoding="utf-8",
    )
    os.replace(temporary, preferences_path)


class NativeChromeBackend:
    """Launch an ordinary local Chrome/Chromium process."""

    def __init__(
        self,
        executable: str | Path,
        *,
        command_prefix: Sequence[str] = (),
        extra_args: Sequence[str] = (),
        environment: dict[str, str] | None = None,
    ) -> None:
        self.executable = Path(executable)
        self.command_prefix = tuple(str(value) for value in command_prefix)
        self.extra_args = tuple(str(value) for value in extra_args)
        self.environment = dict(environment) if environment is not None else None

    def command(self, request: ChromeLaunchRequest) -> list[str]:
        command = [
            *self.command_prefix,
            str(self.executable),
            f"--user-data-dir={request.user_data_dir}",
            "--profile-directory=Default",
            "--remote-debugging-address=127.0.0.1",
            f"--remote-debugging-port={request.debugging_port}",
            "--no-first-run",
            "--no-default-browser-check",
        ]
        if request.proxy is not None:
            command.extend(request.proxy.chrome_args())
        command.extend(self.extra_args)
        command.append(request.start_url)
        return command

    def start(self, request: ChromeLaunchRequest) -> object:
        request.user_data_dir.mkdir(parents=True, exist_ok=True)
        _configure_profile_network_preferences(
            request.user_data_dir,
            proxied=request.proxy is not None,
        )
        env = os.environ.copy()
        if self.environment:
            env.update(self.environment)
        return subprocess.Popen(
            self.command(request),
            stdin=subprocess.DEVNULL,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            env=env,
            start_new_session=os.name != "nt",
        )

    def stop(self, handle: object) -> None:
        process = _as_process(handle)
        if process.poll() is not None:
            return
        if os.name == "nt":
            process.terminate()
        else:
            try:
                os.killpg(process.pid, signal.SIGTERM)
            except ProcessLookupError:
                return
        try:
            process.wait(timeout=5)
        except subprocess.TimeoutExpired:
            if os.name == "nt":
                process.kill()
            else:
                try:
                    os.killpg(process.pid, signal.SIGKILL)
                except ProcessLookupError:
                    return
            process.wait(timeout=5)

    def is_alive(self, handle: object) -> bool:
        return _as_process(handle).poll() is None


def _as_process(handle: object) -> subprocess.Popen[bytes]:
    if not isinstance(handle, subprocess.Popen):
        raise TypeError("native Chrome backend received an unknown runtime handle")
    return handle


@dataclass
class _ActiveRuntime:
    request: ChromeLaunchRequest
    handle: object
    started_at: str
    profile_lock: BinaryIO | None


class ChromeController:
    """One-slot Vitreum controller for persistent Chrome profiles and routes.

    A profile is a durable ``user-data-dir``. Calling :meth:`activate` with a
    different profile or proxy binding cleanly stops the current runtime and
    starts the requested binding. Re-activating the same live binding is a
    no-op. Chrome owns cookies/session persistence inside the profile directory.
    """

    def __init__(
        self,
        profiles_root: str | Path,
        backend: RuntimeBackend,
        *,
        profile_store: PortableProfileStore | None = None,
    ) -> None:
        self.profiles_root = Path(profiles_root)
        self.profiles_root.mkdir(parents=True, exist_ok=True)
        self.backend = backend
        self.profile_store = profile_store
        self._active: _ActiveRuntime | None = None

    @staticmethod
    def _validate_profile_id(profile_id: str) -> str:
        value = str(profile_id).strip()
        if not _PROFILE_ID.fullmatch(value):
            raise ValueError("profile_id must contain only letters, digits, '.', '_' or '-'")
        return value

    def profile_dir(self, profile_id: str) -> Path:
        safe = self._validate_profile_id(profile_id)
        return self.profiles_root / safe

    def profile_exists(self, profile_id: str) -> bool:
        profile_dir = self.profile_dir(profile_id)
        local_state = profile_dir.is_dir() and any(profile_dir.iterdir())
        artifact_state = self.profile_store is not None and self.profile_store.exists(profile_id)
        return local_state or artifact_state

    @staticmethod
    def _free_loopback_port() -> int:
        with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as sock:
            sock.bind(("127.0.0.1", 0))
            return int(sock.getsockname()[1])

    def _reap(self) -> None:
        active = self._active
        if active is not None and not self.backend.is_alive(active.handle):
            try:
                self.backend.stop(active.handle)
                if self.profile_store is not None and not self.profile_store.exists(active.request.profile_id):
                    self.profile_store.checkpoint(active.request.profile_id, active.request.user_data_dir)
            except (OSError, ProfileArtifactError) as exc:
                raise BrowserControlError("Interrupted Chrome profile could not be recovered") from exc
            finally:
                self._active = None
                if active.profile_lock is not None:
                    active.profile_lock.close()

    def state(self) -> BrowserState | None:
        self._reap()
        if self._active is None:
            return None
        request = self._active.request
        return BrowserState(
            profile_id=request.profile_id,
            user_data_dir=request.user_data_dir,
            debugging_port=request.debugging_port,
            proxy_enabled=request.proxy is not None,
            proxy_server=request.proxy.server if request.proxy else None,
            started_at=self._active.started_at,
        )

    def activate(
        self,
        profile_id: str,
        *,
        proxy: ProxyBinding | None = None,
        start_url: str = "about:blank",
    ) -> BrowserState:
        safe = self._validate_profile_id(profile_id)
        self._reap()
        if self._active is not None:
            current = self._active.request
            if current.profile_id == safe and current.proxy == proxy:
                state = self.state()
                if state is None:
                    raise BrowserControlError("browser runtime exited during activation")
                return state
            self.stop()

        profile_dir = self.profile_dir(safe)
        profile_lock = None
        try:
            if self.profile_store is not None:
                lock_path = self.profile_store.artifacts_root / f"{safe}.profile.lock"
                descriptor = os.open(lock_path, os.O_CREAT | os.O_RDWR, 0o600)
                profile_lock = os.fdopen(descriptor, "r+b")
                fcntl.flock(profile_lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
                self.profile_store.restore(safe, profile_dir, replace_existing=True)
            profile_dir.mkdir(parents=True, exist_ok=True)
            request = ChromeLaunchRequest(
                profile_id=safe,
                user_data_dir=profile_dir,
                debugging_port=self._free_loopback_port(),
                proxy=proxy,
                start_url=start_url,
            )
            handle = self.backend.start(request)
        except Exception as exc:
            if profile_lock is not None:
                profile_lock.close()
            raise BrowserControlError(f"failed to activate Chrome profile {safe!r}") from exc

        self._active = _ActiveRuntime(
            request=request,
            handle=handle,
            started_at=datetime.now(timezone.utc).isoformat(),
            profile_lock=profile_lock,
        )
        state = self.state()
        if state is None:
            raise BrowserControlError("browser runtime exited during startup")
        return state

    def checkpoint_active(self, profile_id: str) -> bool:
        """Seal the live profile into the encrypted checkpoint without stopping Chrome."""
        safe = self._validate_profile_id(profile_id)
        self._reap()
        active = self._active
        if active is None or active.request.profile_id != safe or self.profile_store is None:
            return False
        try:
            self.profile_store.checkpoint(safe, active.request.user_data_dir)
        except ProfileArtifactError as exc:
            raise BrowserControlError(
                f"failed to checkpoint Chrome profile {safe!r}"
            ) from exc
        return True

    def set_proxy(self, proxy: ProxyBinding | None) -> BrowserState:
        """Rebind the active profile and restart Chrome only when required."""

        self._reap()
        if self._active is None:
            raise BrowserControlError("no active Chrome profile")
        current = self._active.request
        return self.activate(
            current.profile_id,
            proxy=proxy,
            start_url=current.start_url,
        )

    def stop(self) -> None:
        self._reap()
        active = self._active
        if active is None:
            return
        try:
            self.backend.stop(active.handle)
            if self.profile_store is not None:
                try:
                    self.profile_store.checkpoint(
                        active.request.profile_id,
                        active.request.user_data_dir,
                    )
                except ProfileArtifactError as exc:
                    raise BrowserControlError(
                        f"failed to checkpoint Chrome profile {active.request.profile_id!r}"
                    ) from exc
        finally:
            self._active = None
            if active.profile_lock is not None:
                active.profile_lock.close()
