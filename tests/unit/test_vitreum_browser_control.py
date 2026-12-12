from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path


from goose_video_studio.vitreum_browser import (
    BrowserControlError,
    ChromeController,
    ChromeLaunchRequest,
    NativeChromeBackend,
    ProxyBinding,
)


@dataclass
class FakeHandle:
    alive: bool = True


class FakeBackend:
    def __init__(self) -> None:
        self.requests: list[ChromeLaunchRequest] = []
        self.handles: list[FakeHandle] = []
        self.stopped: list[FakeHandle] = []

    def start(self, request: ChromeLaunchRequest) -> object:
        handle = FakeHandle()
        self.requests.append(request)
        self.handles.append(handle)
        return handle

    def stop(self, handle: object) -> None:
        assert isinstance(handle, FakeHandle)
        handle.alive = False
        self.stopped.append(handle)

    def is_alive(self, handle: object) -> bool:
        assert isinstance(handle, FakeHandle)
        return handle.alive


def test_proxy_binding_keeps_chrome_native_syntax_generic() -> None:
    binding = ProxyBinding("http=127.0.0.1:1807;https=127.0.0.1:1807;socks5=127.0.0.1:1080")

    args = binding.chrome_args()

    assert args[0] == (
        "--proxy-server=http=127.0.0.1:1807;https=127.0.0.1:1807;"
        "socks5=127.0.0.1:1080"
    )
    assert args[1] == "--proxy-bypass-list=localhost;127.0.0.1;[::1]"


def test_proxy_binding_rejects_credentials_in_chrome_argument() -> None:
    try:
        ProxyBinding("http://user:secret@proxy.example:8080")
    except ValueError as exc:
        assert "credentials" in str(exc)
    else:
        raise AssertionError("ProxyBinding accepted credentials in a Chrome argument")


def test_native_backend_builds_ordinary_chrome_command(tmp_path: Path) -> None:
    backend = NativeChromeBackend(
        "/opt/google/chrome",
        command_prefix=("/usr/bin/env", "LANG=en-US"),
        extra_args=("--window-size=1365,855",),
    )
    request = ChromeLaunchRequest(
        profile_id="customer-a",
        user_data_dir=tmp_path / "customer-a",
        debugging_port=9222,
        proxy=ProxyBinding("http://127.0.0.1:1807"),
        start_url="https://example.com/",
    )

    command = backend.command(request)

    assert command[:3] == ["/usr/bin/env", "LANG=en-US", "/opt/google/chrome"]
    assert f"--user-data-dir={tmp_path / 'customer-a'}" in command
    assert "--profile-directory=Default" in command
    assert "--remote-debugging-address=127.0.0.1" in command
    assert "--remote-debugging-port=9222" in command
    assert "--proxy-server=http://127.0.0.1:1807" in command
    assert "--proxy-bypass-list=localhost;127.0.0.1;[::1]" in command
    assert "--window-size=1365,855" in command
    assert command[-1] == "https://example.com/"


def test_activate_reuses_same_live_profile_and_binding(tmp_path: Path) -> None:
    backend = FakeBackend()
    controller = ChromeController(tmp_path / "profiles", backend)
    proxy = ProxyBinding("http://127.0.0.1:1807")

    first = controller.activate("vitreum_1", proxy=proxy)
    second = controller.activate("vitreum_1", proxy=proxy)

    assert first.profile_id == "vitreum_1"
    assert second.user_data_dir == first.user_data_dir
    assert len(backend.requests) == 1
    assert backend.stopped == []


def test_switch_profile_stops_previous_and_reuses_stable_profile_dir(tmp_path: Path) -> None:
    backend = FakeBackend()
    controller = ChromeController(tmp_path / "profiles", backend)

    first = controller.activate("vitreum_1")
    controller.activate("vitreum_2")
    again = controller.activate("vitreum_1")

    assert first.user_data_dir == again.user_data_dir
    assert first.user_data_dir.exists()
    assert len(backend.requests) == 3
    assert len(backend.stopped) == 2
    state = controller.state()
    assert state is not None
    assert state.profile_id == "vitreum_1"


def test_set_proxy_restarts_same_profile_and_clear_proxy_returns_direct(tmp_path: Path) -> None:
    backend = FakeBackend()
    controller = ChromeController(tmp_path / "profiles", backend)

    direct = controller.activate("vitreum_1")
    proxied = controller.set_proxy(ProxyBinding("http://127.0.0.1:1807"))
    restored = controller.set_proxy(None)

    assert direct.user_data_dir == proxied.user_data_dir == restored.user_data_dir
    assert proxied.proxy_enabled is True
    assert proxied.proxy_server == "http://127.0.0.1:1807"
    assert restored.proxy_enabled is False
    assert restored.proxy_server is None
    assert len(backend.requests) == 3
    assert len(backend.stopped) == 2


def test_controller_reaps_exited_runtime(tmp_path: Path) -> None:
    backend = FakeBackend()
    controller = ChromeController(tmp_path / "profiles", backend)

    controller.activate("vitreum_1")
    backend.handles[-1].alive = False

    assert controller.state() is None
    try:
        controller.set_proxy(ProxyBinding("http://127.0.0.1:1807"))
    except BrowserControlError as exc:
        assert "no active" in str(exc)
    else:
        raise AssertionError("set_proxy succeeded without an active Chrome profile")


def test_profile_id_cannot_escape_profile_root(tmp_path: Path) -> None:
    controller = ChromeController(tmp_path / "profiles", FakeBackend())

    try:
        controller.activate("../outside")
    except ValueError as exc:
        assert "profile_id" in str(exc)
    else:
        raise AssertionError("unsafe profile_id escaped the profile root")
