from __future__ import annotations

import fcntl
import json
import os
import re
import signal
import socket
import subprocess
import tempfile
import urllib.parse
import urllib.request
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import BinaryIO, Protocol, Sequence

import websocket

from .profile_store import PortableProfileStore, ProfileArtifactError


_PROFILE_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]*$")
_ARTIFACT_DIGEST = re.compile(r"^[0-9a-f]{64}$")
_PROFILE_STATE_SUFFIX = ".profile-state.json"
_LEGACY_AUTH_MARKER = ".vitreum-browser-auth.json"
_DEFAULT_BYPASS = ("localhost", "127.0.0.1", "[::1]")
_WEBRTC_IP_HANDLING_VALUE = "disable_non_proxied_udp"
_PROXIED_WEBRTC_POLICY = (
    f"--force-webrtc-ip-handling-policy={_WEBRTC_IP_HANDLING_VALUE}"
)
# Bounded resource-safety limits for native browser shutdown. These bound
# transport/process cleanup only; product lifecycle is driven by CDP
# ``Browser.close`` and the Chrome process exiting.
_CDP_VERSION_TIMEOUT_SECONDS = 2.0
_CDP_CLOSE_TIMEOUT_SECONDS = 2.0
_GRACEFUL_CLOSE_TIMEOUT_SECONDS = 10.0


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

    def graceful_close(self, handle: object, debugging_port: int) -> bool:
        """Ask Chrome to close through CDP ``Browser.close`` and await exit."""
        process = _as_process(handle)
        if process.poll() is not None:
            return True
        port = int(debugging_port)
        try:
            with urllib.request.urlopen(
                f"http://127.0.0.1:{port}/json/version",
                timeout=_CDP_VERSION_TIMEOUT_SECONDS,
            ) as response:
                version = json.loads(response.read().decode("utf-8"))
            ws_url = str(version.get("webSocketDebuggerUrl") or "").strip()
            parsed = urllib.parse.urlsplit(ws_url)
            if (
                parsed.scheme != "ws"
                or parsed.hostname not in ("127.0.0.1", "localhost", "::1")
                or parsed.port != port
            ):
                return False
            connection = websocket.create_connection(
                ws_url,
                timeout=_CDP_CLOSE_TIMEOUT_SECONDS,
            )
            try:
                connection.send(json.dumps({"id": 1, "method": "Browser.close"}))
                try:
                    connection.recv()
                except Exception:
                    pass
            finally:
                try:
                    connection.close()
                except Exception:
                    pass
        except Exception:
            return False
        try:
            process.wait(timeout=_GRACEFUL_CLOSE_TIMEOUT_SECONDS)
        except subprocess.TimeoutExpired:
            return False
        return process.poll() is not None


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


@dataclass(frozen=True)
class _ProfileCheckpointState:
    state: str
    artifact_digest: str | None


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

    def _state_path(self, profile_id: str) -> Path:
        safe = self._validate_profile_id(profile_id)
        return self.profiles_root / f".{safe}{_PROFILE_STATE_SUFFIX}"

    def _read_checkpoint_state(self, profile_id: str) -> _ProfileCheckpointState | None:
        path = self._state_path(profile_id)
        if not path.exists():
            return None
        try:
            payload = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, ValueError) as exc:
            raise BrowserControlError("Chrome profile checkpoint metadata is invalid") from exc
        safe = self._validate_profile_id(profile_id)
        if not isinstance(payload, dict) or payload.get("version") != 1 or payload.get("profileId") != safe:
            raise BrowserControlError("Chrome profile checkpoint metadata is invalid")
        state = payload.get("state")
        digest = payload.get("artifactDigest")
        if state == "clean":
            if not isinstance(digest, str) or not _ARTIFACT_DIGEST.fullmatch(digest):
                raise BrowserControlError("Chrome profile checkpoint metadata is invalid")
            return _ProfileCheckpointState("clean", digest)
        if state == "dirty":
            if digest is not None and (not isinstance(digest, str) or not _ARTIFACT_DIGEST.fullmatch(digest)):
                raise BrowserControlError("Chrome profile checkpoint metadata is invalid")
            return _ProfileCheckpointState("dirty", digest)
        raise BrowserControlError("Chrome profile checkpoint metadata is invalid")

    def _write_checkpoint_state(
        self,
        profile_id: str,
        state: str,
        artifact_digest: str | None,
    ) -> None:
        safe = self._validate_profile_id(profile_id)
        payload = {
            "version": 1,
            "profileId": safe,
            "state": state,
            "artifactDigest": artifact_digest,
        }
        path = self._state_path(safe)
        temporary: Path | None = None
        try:
            with tempfile.NamedTemporaryFile(dir=self.profiles_root, delete=False) as output:
                temporary = Path(output.name)
                output.write(json.dumps(payload, separators=(",", ":")).encode("utf-8"))
                output.flush()
                os.fsync(output.fileno())
            os.chmod(temporary, 0o600)
            temporary.replace(path)
            directory = os.open(self.profiles_root, os.O_RDONLY | os.O_DIRECTORY)
            try:
                os.fsync(directory)
            finally:
                os.close(directory)
        except OSError as exc:
            raise BrowserControlError("Chrome profile checkpoint metadata could not be stored") from exc
        finally:
            if temporary is not None:
                temporary.unlink(missing_ok=True)

    def _remove_legacy_auth_marker(self, profile_id: str) -> None:
        try:
            (self.profile_dir(profile_id) / _LEGACY_AUTH_MARKER).unlink(missing_ok=True)
        except OSError:
            pass

    @staticmethod
    def _local_profile_usable(profile_dir: Path) -> bool:
        if profile_dir.is_symlink() or not profile_dir.is_dir():
            return False
        try:
            return any(True for _ in profile_dir.iterdir())
        except OSError:
            return False

    def _close_process(self, active: _ActiveRuntime) -> None:
        handle = active.handle
        profile_id = active.request.profile_id
        try:
            if not self.backend.is_alive(handle):
                return
            closed = False
            graceful = getattr(self.backend, "graceful_close", None)
            if callable(graceful):
                try:
                    closed = bool(graceful(handle, active.request.debugging_port))
                except Exception:
                    closed = False
            if not closed or self.backend.is_alive(handle):
                self.backend.stop(handle)
            if self.backend.is_alive(handle):
                raise BrowserControlError(
                    f"Chrome profile {profile_id!r} did not stop before checkpoint"
                )
        except BrowserControlError:
            raise
        except Exception as exc:
            raise BrowserControlError(f"failed to stop Chrome profile {profile_id!r}") from exc

    def _checkpoint_stopped_profile(self, profile_id: str, user_data_dir: Path) -> str | None:
        store = self.profile_store
        if store is None:
            return None
        try:
            store.checkpoint(profile_id, user_data_dir)
            digest = store.verify_artifact(profile_id)
        except ProfileArtifactError as exc:
            raise BrowserControlError(
                f"failed to checkpoint Chrome profile {profile_id!r}"
            ) from exc
        self._write_checkpoint_state(profile_id, "clean", digest)
        return digest

    def _reap(self) -> None:
        active = self._active
        if active is not None and not self.backend.is_alive(active.handle):
            try:
                try:
                    self.backend.stop(active.handle)
                except Exception as exc:
                    raise BrowserControlError("Interrupted Chrome profile could not be recovered") from exc
                if self.profile_store is not None and not self.profile_store.exists(active.request.profile_id):
                    self._checkpoint_stopped_profile(
                        active.request.profile_id,
                        active.request.user_data_dir,
                    )
            except BrowserControlError:
                raise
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
                store = self.profile_store
                self._remove_legacy_auth_marker(safe)
                artifact_exists = store.exists(safe)
                artifact_digest: str | None = None
                if artifact_exists:
                    artifact_digest = store.verify_artifact(safe)
                local_usable = self._local_profile_usable(profile_dir)
                checkpoint_state = self._read_checkpoint_state(safe)
                if not local_usable:
                    if artifact_exists:
                        store.restore(safe, profile_dir, replace_existing=False)
                        selected_base = artifact_digest
                    else:
                        profile_dir.mkdir(parents=True, exist_ok=True)
                        selected_base = None
                    self._write_checkpoint_state(safe, "dirty", selected_base)
                elif checkpoint_state is not None and checkpoint_state.state == "clean":
                    if not artifact_exists:
                        selected_base = None
                    elif artifact_digest == checkpoint_state.artifact_digest:
                        selected_base = artifact_digest
                    else:
                        store.restore(safe, profile_dir, replace_existing=True)
                        selected_base = artifact_digest
                    self._write_checkpoint_state(safe, "dirty", selected_base)
                elif checkpoint_state is not None and checkpoint_state.state == "dirty":
                    if not artifact_exists:
                        selected_base = None
                    elif checkpoint_state.artifact_digest == artifact_digest:
                        selected_base = artifact_digest
                    else:
                        raise BrowserControlError(
                            "local Chrome profile differs from the durable checkpoint"
                        )
                    self._write_checkpoint_state(safe, "dirty", selected_base)
                else:
                    # Legacy local profiles predate checkpoint metadata. Preserve
                    # the local raw profile instead of clobbering it with an
                    # artifact, and fail closed if a later checkpoint diverges.
                    selected_base = artifact_digest if artifact_exists else None
                    self._write_checkpoint_state(safe, "dirty", selected_base)
            else:
                self._remove_legacy_auth_marker(safe)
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
            self._close_process(active)
            if self.profile_store is not None:
                self._checkpoint_stopped_profile(
                    active.request.profile_id,
                    active.request.user_data_dir,
                )
        finally:
            self._active = None
            if active.profile_lock is not None:
                active.profile_lock.close()

    def verified_auth_valid(self, profile_id: str, expected_platform_user_id: str) -> bool:
        safe = self._validate_profile_id(profile_id)
        self._remove_legacy_auth_marker(safe)
        store = self.profile_store
        if store is None:
            return False
        try:
            check = store.check_auth_marker(safe, expected_platform_user_id)
        except Exception:
            return False
        if check.status != "valid" or check.artifact_digest is None:
            return False
        try:
            checkpoint_state = self._read_checkpoint_state(safe)
        except BrowserControlError:
            return False
        profile_dir = self.profile_dir(safe)
        if not self._local_profile_usable(profile_dir):
            return True
        if checkpoint_state is None or checkpoint_state.state != "clean":
            return False
        return checkpoint_state.artifact_digest == check.artifact_digest

    def record_verified_auth(self, profile_id: str, platform_user_id: str) -> str:
        safe = self._validate_profile_id(profile_id)
        store = self.profile_store
        if store is None:
            raise BrowserControlError("durable browser profile store is unavailable")
        try:
            return store.write_auth_marker(safe, platform_user_id)
        except ProfileArtifactError as exc:
            raise BrowserControlError("verified browser profile auth state could not be stored") from exc

    def clear_verified_auth(self, profile_id: str) -> None:
        safe = self._validate_profile_id(profile_id)
        self._remove_legacy_auth_marker(safe)
        store = self.profile_store
        if store is None:
            return
        try:
            store.clear_auth_marker(safe)
        except ProfileArtifactError as exc:
            raise BrowserControlError("browser profile auth state could not be cleared") from exc

    def auth_platform_user_id(self, profile_id: str) -> str | None:
        safe = self._validate_profile_id(profile_id)
        self._remove_legacy_auth_marker(safe)
        store = self.profile_store
        if store is None:
            return None
        try:
            return store.auth_platform_user_id(safe)
        except Exception:
            return None
