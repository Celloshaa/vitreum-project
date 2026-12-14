from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path
from socketserver import BaseRequestHandler, TCPServer
from threading import Thread

import pytest

from vitreum.browser.session import LoopbackSocks5Route

from vitreum.browser import (
    AdvancedBrowserSession,
    BrowserControlError,
    ChromeController,
    ChromeLaunchRequest,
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


class FakeRoute:
    def __init__(self, endpoint: str = "http://127.0.0.1:1807") -> None:
        self.endpoint = endpoint
        self.alive = False
        self.starts = 0
        self.stops = 0

    def start(self) -> str:
        self.starts += 1
        self.alive = True
        return self.endpoint

    def stop(self) -> None:
        self.stops += 1
        self.alive = False

    def is_alive(self) -> bool:
        return self.alive


class FailingRoute(FakeRoute):
    def start(self) -> str:
        self.starts += 1
        raise RuntimeError("route unavailable")


def test_profile_storage_survives_stop_and_reactivation(tmp_path: Path) -> None:
    backend = FakeBackend()
    session = AdvancedBrowserSession(ChromeController(tmp_path / "profiles", backend))
    route = FakeRoute()

    first = session.activate("customer-a", route=route)
    marker = first.browser.user_data_dir / "Default" / "session-marker"
    marker.parent.mkdir(parents=True, exist_ok=True)
    marker.write_text("persisted")

    session.stop()
    second = session.activate("customer-a", route=route)

    assert second.browser.user_data_dir == first.browser.user_data_dir
    assert marker.read_text() == "persisted"
    assert route.starts == 2
    assert route.stops == 1


def test_switching_customer_profile_keeps_route_scoped_and_preserves_old_profile(tmp_path: Path) -> None:
    backend = FakeBackend()
    session = AdvancedBrowserSession(ChromeController(tmp_path / "profiles", backend))
    route = FakeRoute()

    first = session.activate("customer-a", route=route)
    marker = first.browser.user_data_dir / "customer-a-state"
    marker.write_text("keep")
    second = session.activate("customer-b", route=route)

    assert first.browser.user_data_dir != second.browser.user_data_dir
    assert marker.read_text() == "keep"
    assert second.browser.profile_id == "customer-b"
    assert second.browser.proxy_enabled is True
    assert second.route_endpoint == "http://127.0.0.1:1807"
    assert len(backend.stopped) == 1
    assert route.starts == 1
    assert route.stops == 0


def test_unrelated_browser_controller_remains_native(tmp_path: Path) -> None:
    advanced_backend = FakeBackend()
    unrelated_backend = FakeBackend()
    advanced = AdvancedBrowserSession(
        ChromeController(tmp_path / "advanced-profiles", advanced_backend)
    )
    unrelated = ChromeController(tmp_path / "unrelated-profiles", unrelated_backend)

    advanced_state = advanced.activate("customer-a", route=FakeRoute())
    unrelated_state = unrelated.activate("developer-native")

    assert advanced_state.browser.proxy_enabled is True
    assert unrelated_state.proxy_enabled is False
    assert unrelated_state.proxy_server is None


def test_configured_socks5_listener_is_bound_to_chromium_and_loss_stops_session(
    tmp_path: Path,
) -> None:
    class SocksGreeting(BaseRequestHandler):
        def handle(self) -> None:
            with self.request.makefile("rb") as request:
                if request.read(3) == b"\x05\x01\x00":
                    self.request.sendall(b"\x05\x00")

    backend = FakeBackend()
    session = AdvancedBrowserSession(ChromeController(tmp_path / "profiles", backend))
    with TCPServer(("127.0.0.1", 0), SocksGreeting) as listener:
        thread = Thread(target=listener.serve_forever, daemon=True)
        thread.start()
        route = LoopbackSocks5Route(listener.server_address[1])
        try:
            active = session.activate("customer-a", route=route)
            assert active.route_endpoint == f"socks5://127.0.0.1:{listener.server_address[1]}"
            assert backend.requests[0].proxy is not None
            assert backend.requests[0].proxy.server == active.route_endpoint
        finally:
            listener.shutdown()
            thread.join()

    with pytest.raises(BrowserControlError, match="fail-closed"):
        session.state()
    with pytest.raises(BrowserControlError, match="listener is unavailable"):
        session.activate("customer-a", route=route)
    assert len(backend.requests) == 1


def test_required_route_start_failure_stops_existing_browser_fail_closed(tmp_path: Path) -> None:
    backend = FakeBackend()
    controller = ChromeController(tmp_path / "profiles", backend)
    session = AdvancedBrowserSession(controller)

    session.activate("customer-a")

    with pytest.raises(BrowserControlError, match="required browser route"):
        session.activate("customer-a", route=FailingRoute())

    assert controller.state() is None
    assert len(backend.stopped) == 1


def test_route_liveness_loss_stops_browser_fail_closed(tmp_path: Path) -> None:
    backend = FakeBackend()
    controller = ChromeController(tmp_path / "profiles", backend)
    route = FakeRoute()
    session = AdvancedBrowserSession(controller)

    session.activate("customer-a", route=route)
    route.alive = False

    with pytest.raises(BrowserControlError, match="fail-closed"):
        session.state()

    assert controller.state() is None


def test_non_loopback_route_endpoint_is_rejected_before_browser_start(tmp_path: Path) -> None:
    backend = FakeBackend()
    route = FakeRoute("http://proxy.example:1807")
    session = AdvancedBrowserSession(ChromeController(tmp_path / "profiles", backend))

    with pytest.raises(BrowserControlError, match="loopback"):
        session.activate("customer-a", route=route)

    assert backend.requests == []
    assert route.stops == 1
