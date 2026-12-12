from __future__ import annotations

import argparse
import signal
import sys
import time
from pathlib import Path

from goose_video_studio.vitreum_browser.proxy_adapter import (
    AuthenticatedHttpProxyAdapter,
    UpstreamHttpProxy,
)
from route_vault import DEFAULT_BUNDLE, load_proxy_route
from secure_state import SecretBox


STATE = Path(__file__).resolve().parent / ".state"
DEFAULT_ROUTE_ID = "flame_trial_premium"


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--route-id", default=DEFAULT_ROUTE_ID)
    parser.add_argument("--bundle", type=Path, default=DEFAULT_BUNDLE)
    parser.add_argument("--listen-host", default="127.0.0.1")
    parser.add_argument("--listen-port", type=int, default=1807)
    args = parser.parse_args()

    box = SecretBox(STATE)
    route = load_proxy_route(box, args.route_id, path=args.bundle)
    adapter = AuthenticatedHttpProxyAdapter(
        UpstreamHttpProxy(route.host, route.port, route.username, route.password),
        listen_host=args.listen_host,
        listen_port=args.listen_port,
    )
    endpoint = adapter.start()
    print(endpoint, flush=True)

    stopped = False

    def stop(*_args: object) -> None:
        nonlocal stopped
        stopped = True

    signal.signal(signal.SIGINT, stop)
    signal.signal(signal.SIGTERM, stop)
    try:
        while not stopped:
            time.sleep(0.25)
    finally:
        adapter.stop()
    return 0


if __name__ == "__main__":
    sys.exit(main())
