from __future__ import annotations

import argparse
import math
import os
import signal
import sys
import threading
from pathlib import Path

from vitreum.browser.proxy_adapter import (
    AuthenticatedHttpProxyAdapter,
    UpstreamHttpProxy,
)
from route_vault import DEFAULT_BUNDLE, load_proxy_route
from secure_state import SecretBox


STATE = Path(__file__).resolve().parent / ".state"
DEFAULT_ROUTE_ID = "flame_trial_premium"
DEFAULT_CONNECT_TIMEOUT_SECONDS = 20.0


class FlameRouteAdapter:
    """Reusable local route lifecycle for the qualified Flame route."""

    def __init__(
        self,
        *,
        route_id: str = DEFAULT_ROUTE_ID,
        bundle: Path | None = None,
        state: Path = STATE,
        listen_host: str = "127.0.0.1",
        listen_port: int = 1807,
        connect_timeout: float | None = None,
    ) -> None:
        self.route_id = route_id
        if bundle is None:
            configured_bundle = os.getenv("VITREUM_BROWSER_ROUTE_BUNDLE", "").strip()
            bundle = Path(configured_bundle).expanduser() if configured_bundle else DEFAULT_BUNDLE
        self.bundle = Path(bundle)
        self.state = state
        self.listen_host = listen_host
        self.listen_port = listen_port
        if connect_timeout is None:
            configured_timeout = os.getenv(
                "VITREUM_BROWSER_ROUTE_CONNECT_TIMEOUT_SECONDS",
                "",
            ).strip()
            if configured_timeout:
                try:
                    connect_timeout = float(configured_timeout)
                except ValueError as exc:
                    raise ValueError(
                        "VITREUM_BROWSER_ROUTE_CONNECT_TIMEOUT_SECONDS must be a positive number"
                    ) from exc
            else:
                connect_timeout = DEFAULT_CONNECT_TIMEOUT_SECONDS
        self.connect_timeout = float(connect_timeout)
        if not math.isfinite(self.connect_timeout) or self.connect_timeout <= 0:
            raise ValueError("connect_timeout must be positive")
        self._adapter: AuthenticatedHttpProxyAdapter | None = None

    def start(self) -> str:
        if self._adapter is not None:
            return self._adapter.start()

        box = SecretBox(self.state)
        route = load_proxy_route(box, self.route_id, path=self.bundle)
        adapter = AuthenticatedHttpProxyAdapter(
            UpstreamHttpProxy(route.host, route.port, route.username, route.password),
            listen_host=self.listen_host,
            listen_port=self.listen_port,
            connect_timeout=self.connect_timeout,
        )
        try:
            endpoint = adapter.start()
        except Exception:
            adapter.stop()
            raise
        self._adapter = adapter
        return endpoint

    def stop(self) -> None:
        adapter = self._adapter
        self._adapter = None
        if adapter is not None:
            adapter.stop()

    def is_alive(self) -> bool:
        return self._adapter is not None and self._adapter.is_alive()


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--route-id", default=DEFAULT_ROUTE_ID)
    parser.add_argument("--bundle", type=Path, default=DEFAULT_BUNDLE)
    parser.add_argument("--listen-host", default="127.0.0.1")
    parser.add_argument("--listen-port", type=int, default=1807)
    args = parser.parse_args()

    adapter = FlameRouteAdapter(
        route_id=args.route_id,
        bundle=args.bundle,
        listen_host=args.listen_host,
        listen_port=args.listen_port,
    )
    endpoint = adapter.start()
    print(endpoint, flush=True)

    stop_requested = threading.Event()

    def stop(*_args: object) -> None:
        stop_requested.set()

    signal.signal(signal.SIGINT, stop)
    signal.signal(signal.SIGTERM, stop)
    try:
        stop_requested.wait()
    finally:
        adapter.stop()
    return 0


if __name__ == "__main__":
    sys.exit(main())
