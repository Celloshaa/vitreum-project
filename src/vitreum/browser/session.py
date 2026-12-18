from __future__ import annotations

import ipaddress
import math
import socket
from dataclasses import dataclass
from typing import Protocol
from urllib.parse import urlsplit

from .controller import BrowserControlError, BrowserState, ChromeController, ProxyBinding


class RouteAdapter(Protocol):
    """Lifecycle boundary for one local, session-scoped browser route."""

    def start(self) -> str: ...

    def stop(self) -> None: ...

    def is_alive(self) -> bool: ...


class LoopbackSocks5Route:
    """Use a supervisor-owned SOCKS5 listener for one Chromium session."""

    def __init__(self, port: int, *, probe_timeout: float = 1.0) -> None:
        if not 1 <= port <= 65535:
            raise ValueError("Invalid SOCKS5 listener port")
        probe_timeout = float(probe_timeout)
        if not math.isfinite(probe_timeout) or probe_timeout <= 0:
            raise ValueError("probe_timeout must be positive")
        self._port = port
        self._probe_timeout = probe_timeout
        self._active = False

    def _available(self) -> bool:
        try:
            with socket.create_connection(
                ("127.0.0.1", self._port),
                timeout=self._probe_timeout,
            ) as listener:
                # SOCKS5 greeting with no authentication, as required by Chromium.
                listener.sendall(b"\x05\x01\x00")
                with listener.makefile("rb") as response:
                    return response.read(2) == b"\x05\x00"
        except OSError:
            return False

    def start(self) -> str:
        if not self._available():
            raise BrowserControlError("Required loopback SOCKS5 listener is unavailable")
        self._active = True
        return f"socks5://127.0.0.1:{self._port}"

    def stop(self) -> None:
        self._active = False

    def is_alive(self) -> bool:
        return self._active and self._available()


@dataclass(frozen=True)
class VitreumBrowserState:
    browser: BrowserState
    route_endpoint: str | None


class VitreumBrowserSession:
    """Bind one browser runtime slot to at most one local Vitreum Browser route.

    The controller remains the profile/runtime authority. This composition owns
    only route lifecycle. A required route is started before Chrome is allowed
    to run, and any route failure tears the browser slot down rather than
    silently falling back to native networking.
    """

    def __init__(self, controller: ChromeController) -> None:
        self.controller = controller
        self._route: RouteAdapter | None = None
        self._route_endpoint: str | None = None

    @staticmethod
    def _local_proxy_binding(endpoint: str) -> ProxyBinding:
        parsed = urlsplit(endpoint)
        host = parsed.hostname
        if parsed.scheme == "" or host is None or parsed.port is None:
            raise BrowserControlError("route adapter must expose a complete local proxy URL")

        is_loopback = host.lower() == "localhost"
        if not is_loopback:
            try:
                is_loopback = ipaddress.ip_address(host).is_loopback
            except ValueError:
                is_loopback = False
        if not is_loopback:
            raise BrowserControlError("route adapter must listen on a loopback address")

        return ProxyBinding(endpoint)

    def state(self) -> VitreumBrowserState | None:
        browser = self.controller.state()
        if browser is None:
            self._stop_route()
            return None

        if self._route is not None and not self._route.is_alive():
            self.controller.stop()
            self._stop_route()
            raise BrowserControlError("required browser route exited; browser stopped fail-closed")

        return VitreumBrowserState(browser=browser, route_endpoint=self._route_endpoint)

    def activate(
        self,
        profile_id: str,
        *,
        route: RouteAdapter | None = None,
        start_url: str = "about:blank",
    ) -> VitreumBrowserState:
        current = self.state()

        if route is None:
            if self._route is not None:
                self.stop()
            browser = self.controller.activate(profile_id, start_url=start_url)
            return VitreumBrowserState(browser=browser, route_endpoint=None)

        if self._route is route and route.is_alive() and current is not None:
            browser = self.controller.activate(
                profile_id,
                proxy=self._local_proxy_binding(self._route_endpoint or route.start()),
                start_url=start_url,
            )
            return VitreumBrowserState(browser=browser, route_endpoint=self._route_endpoint)

        # Never leave an already-running browser on native/old networking while
        # a required Vitreum Browser route is being established.
        self.stop()
        endpoint: str | None = None
        try:
            endpoint = route.start()
            binding = self._local_proxy_binding(endpoint)
            browser = self.controller.activate(profile_id, proxy=binding, start_url=start_url)
        except Exception as exc:
            self.controller.stop()
            try:
                route.stop()
            finally:
                self._route = None
                self._route_endpoint = None
            if isinstance(exc, BrowserControlError):
                raise
            raise BrowserControlError("failed to establish required browser route") from exc

        self._route = route
        self._route_endpoint = endpoint
        return VitreumBrowserState(browser=browser, route_endpoint=endpoint)

    def stop(self) -> None:
        try:
            self.controller.stop()
        finally:
            self._stop_route()

    def _stop_route(self) -> None:
        route = self._route
        self._route = None
        self._route_endpoint = None
        if route is not None:
            route.stop()
