from __future__ import annotations

import os
import re
import signal
import socket
import subprocess
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Protocol, Sequence


_PROFILE_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
_DEFAULT_BYPASS = ("localhost", "127.0.0.1", "[::1]")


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


class ChromeController:
    """One-slot Vitreum controller for persistent Chrome profiles and routes.

    A profile is a durable ``user-data-dir``. Calling :meth:`activate` with a
    different profile or proxy binding cleanly stops the current runtime and
    starts the requested binding. Re-activating the same live binding is a
    no-op. Chrome owns cookies/session persistence inside the profile directory.
    """

    def __init__(self, profiles_root: str | Path, backend: RuntimeBackend) -> None:
        self.profiles_root = Path(profiles_root)
        self.profiles_root.mkdir(parents=True, exist_ok=True)
        self.backend = backend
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

    @staticmethod
    def _free_loopback_port() -> int:
        with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as sock:
            sock.bind(("127.0.0.1", 0))
            return int(sock.getsockname()[1])

    def _reap(self) -> None:
        if self._active is not None and not self.backend.is_alive(self._active.handle):
            self._active = None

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
        profile_dir.mkdir(parents=True, exist_ok=True)
        request = ChromeLaunchRequest(
            profile_id=safe,
            user_data_dir=profile_dir,
            debugging_port=self._free_loopback_port(),
            proxy=proxy,
            start_url=start_url,
        )
        try:
            handle = self.backend.start(request)
        except Exception as exc:
            raise BrowserControlError(f"failed to start Chrome profile {safe!r}") from exc

        self._active = _ActiveRuntime(
            request=request,
            handle=handle,
            started_at=datetime.now(timezone.utc).isoformat(),
        )
        state = self.state()
        if state is None:
            raise BrowserControlError("browser runtime exited during startup")
        return state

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
        finally:
            self._active = None
