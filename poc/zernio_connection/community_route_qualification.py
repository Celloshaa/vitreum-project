from __future__ import annotations

import argparse
import contextlib
import http.server
import json
import os
import secrets
import tempfile
import threading
import urllib.parse
import urllib.request
from dataclasses import dataclass
from collections.abc import Mapping, Sequence
from pathlib import Path
from typing import Any, cast

from community_browser import CommunityBrowserError, CommunityBrowserManager
from community_browser_cdp import CdpError, ChromeDevTools


DEFAULT_IPV4_URL = "https://api.ipify.org?format=json"
DEFAULT_IPV6_URL = "https://api6.ipify.org?format=json"
DEFAULT_GEO_URL = "https://ipwho.is/"
DNS_ID_URL = "https://bash.ws/id"
DNS_RESULT_URL = "https://bash.ws/dnsleak/test/{test_id}?json"
PROFILE_MARKER_KEY = "vitreum_wp1_profile_marker"


@dataclass(frozen=True)
class ProxyRoute:
    provider: str
    plan: str
    endpoint_type: str
    scheme: str
    host: str
    port: int
    username: str | None = None
    password: str | None = None
    advertised_location: str = ""
    dedicated_or_shared: str = ""
    current_cost: str = ""
    future_monthly_cost: str = ""

    @classmethod
    def from_env(cls) -> "ProxyRoute":
        raw_server = os.getenv("VITREUM_WP1_PROXY_SERVER", "").strip()
        if not raw_server:
            raise ValueError("VITREUM_WP1_PROXY_SERVER is required")
        if "://" not in raw_server:
            raw_server = "http://" + raw_server
        parsed = urllib.parse.urlparse(raw_server)
        if parsed.username or parsed.password:
            raise ValueError(
                "Proxy credentials must not be embedded in VITREUM_WP1_PROXY_SERVER; "
                "use VITREUM_WP1_PROXY_USERNAME/PASSWORD"
            )
        scheme = (parsed.scheme or "http").lower()
        if scheme not in {"http", "https", "socks5"}:
            raise ValueError(f"Unsupported proxy scheme: {scheme}")
        if not parsed.hostname or not parsed.port:
            raise ValueError("Proxy server must include host and port")

        username = os.getenv("VITREUM_WP1_PROXY_USERNAME", "").strip() or None
        password = os.getenv("VITREUM_WP1_PROXY_PASSWORD", "").strip() or None
        if bool(username) != bool(password):
            raise ValueError("Proxy username and password must be provided together")
        if username and scheme == "socks5":
            raise ValueError(
                "Authenticated SOCKS5 is not enabled for WP1; use the provider HTTP(S) "
                "endpoint or IP whitelist"
            )
        return cls(
            provider=os.getenv("VITREUM_WP1_PROVIDER", "unknown").strip() or "unknown",
            plan=os.getenv("VITREUM_WP1_PLAN", "unknown").strip() or "unknown",
            endpoint_type=os.getenv("VITREUM_WP1_ENDPOINT_TYPE", "static_isp").strip()
            or "static_isp",
            scheme=scheme,
            host=parsed.hostname,
            port=int(parsed.port),
            username=username,
            password=password,
            advertised_location=os.getenv(
                "VITREUM_WP1_ADVERTISED_LOCATION", ""
            ).strip(),
            dedicated_or_shared=os.getenv(
                "VITREUM_WP1_DEDICATED_OR_SHARED", ""
            ).strip(),
            current_cost=os.getenv("VITREUM_WP1_CURRENT_COST", "").strip(),
            future_monthly_cost=os.getenv(
                "VITREUM_WP1_FUTURE_MONTHLY_COST", ""
            ).strip(),
        )

    @property
    def proxy_server(self) -> str:
        return f"{self.scheme}://{self.host}:{self.port}"

    @property
    def authentication_mode(self) -> str:
        return "username_password" if self.username else "ip_whitelist"

    def safe_dict(self) -> dict[str, Any]:
        return {
            "provider": self.provider,
            "plan": self.plan,
            "endpointType": self.endpoint_type,
            "scheme": self.scheme,
            "host": self.host,
            "port": self.port,
            "authenticationMode": self.authentication_mode,
            "advertisedLocation": self.advertised_location,
            "dedicatedOrShared": self.dedicated_or_shared,
            "currentCost": self.current_cost,
            "futureMonthlyCost": self.future_monthly_cost,
        }


class _NeutralHandler(http.server.BaseHTTPRequestHandler):
    PAGE = b"""<!doctype html><html><head><meta charset="utf-8"><title>Vitreum WP1 Neutral</title></head><body><main id="wp1-neutral">Vitreum WP1 neutral qualification origin</main></body></html>"""

    def do_GET(self) -> None:  # noqa: N802
        if self.path.split("?", 1)[0] not in {"/", "/neutral"}:
            self.send_response(404)
            self.end_headers()
            return
        self.send_response(200)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(self.PAGE)))
        self.end_headers()
        self.wfile.write(self.PAGE)

    def log_message(self, format: str, *args: Any) -> None:
        _ = (format, args)
        return


class NeutralOrigin:
    def __init__(self) -> None:
        self.server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), _NeutralHandler)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)

    @property
    def url(self) -> str:
        return f"http://127.0.0.1:{self.server.server_port}/neutral"

    def __enter__(self) -> "NeutralOrigin":
        self.thread.start()
        return self

    def __exit__(self, *_exc: Any) -> None:
        self.server.shutdown()
        self.server.server_close()
        self.thread.join(timeout=2)


def _chmod(path: Path, mode: int) -> None:
    try:
        os.chmod(path, mode)
    except OSError:
        pass


def build_proxy_auth_extension(route: ProxyRoute, runtime_root: Path) -> Path:
    if not route.username or not route.password:
        raise ValueError("Proxy authentication extension requires username/password")
    if route.scheme not in {"http", "https"}:
        raise ValueError("Authenticated proxy extension supports HTTP(S) endpoints only")

    runtime_root.mkdir(parents=True, exist_ok=True)
    _chmod(runtime_root, 0o700)
    directory = Path(tempfile.mkdtemp(prefix="wp1-proxy-auth-", dir=runtime_root))
    _chmod(directory, 0o700)

    manifest = {
        "manifest_version": 3,
        "name": "Vitreum WP1 Proxy Auth",
        "version": "1.0.0",
        "permissions": ["proxy", "storage", "webRequest", "webRequestAuthProvider"],
        "host_permissions": ["<all_urls>"],
        "background": {"service_worker": "background.js"},
    }
    background = f"""
const proxyConfig = {{
  mode: "fixed_servers",
  rules: {{
    singleProxy: {{
      scheme: {json.dumps(route.scheme)},
      host: {json.dumps(route.host)},
      port: {route.port}
    }},
    bypassList: ["localhost", "127.0.0.1", "[::1]"]
  }}
}};
chrome.proxy.settings.set({{value: proxyConfig, scope: "regular"}});
chrome.webRequest.onAuthRequired.addListener(
  (_details, callback) => callback({{
    authCredentials: {{
      username: {json.dumps(route.username)},
      password: {json.dumps(route.password)}
    }}
  }}),
  {{urls: ["<all_urls>"]}},
  ["asyncBlocking"]
);
""".strip()

    manifest_path = directory / "manifest.json"
    background_path = directory / "background.js"
    manifest_path.write_text(json.dumps(manifest, separators=(",", ":")), encoding="utf-8")
    background_path.write_text(background, encoding="utf-8")
    _chmod(manifest_path, 0o600)
    _chmod(background_path, 0o600)
    return directory


def route_launch_material(
    route: ProxyRoute,
    runtime_root: Path,
) -> tuple[str | None, tuple[str, ...], tuple[Path, ...]]:
    if not route.username:
        return route.proxy_server, (), ()
    extension = build_proxy_auth_extension(route, runtime_root)
    return None, (f"--load-extension={extension}",), (extension,)


def _direct_json(url: str, timeout: float = 10.0) -> dict[str, Any]:
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
    request = urllib.request.Request(url, headers={"User-Agent": "Vitreum-WP1/1.0"})
    with opener.open(request, timeout=timeout) as response:
        return json.loads(response.read().decode("utf-8"))


def _browser_json(cdp: ChromeDevTools, url: str) -> dict[str, Any]:
    cdp.navigate(url, timeout=12.0)
    body = cdp.body_text().strip()
    try:
        value = json.loads(body)
    except json.JSONDecodeError as exc:
        raise CdpError(f"Expected JSON from {url}; got {body[:160]!r}") from exc
    if not isinstance(value, dict):
        raise CdpError(f"Expected an object from {url}")
    return value


_FINGERPRINT_JS = r"""
(async () => {
  const webglInfo = (kind) => {
    const canvas = document.createElement('canvas');
    const gl = canvas.getContext(kind);
    if (!gl) return {supported:false};
    const ext = gl.getExtension('WEBGL_debug_renderer_info');
    return {
      supported: true,
      vendor: ext ? gl.getParameter(ext.UNMASKED_VENDOR_WEBGL) : gl.getParameter(gl.VENDOR),
      renderer: ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER),
      version: gl.getParameter(gl.VERSION)
    };
  };
  const canvas = document.createElement('canvas');
  canvas.width = 220;
  canvas.height = 60;
  const ctx = canvas.getContext('2d');
  ctx.textBaseline = 'top';
  ctx.font = '16px Arial';
  ctx.fillText('Vitreum WP1 fingerprint', 4, 4);
  ctx.fillRect(8, 28, 80, 12);
  const bytes = new TextEncoder().encode(canvas.toDataURL());
  const digest = await crypto.subtle.digest('SHA-256', bytes);
  const canvasHash = [...new Uint8Array(digest)].map(x => x.toString(16).padStart(2, '0')).join('');
  const uaData = navigator.userAgentData && navigator.userAgentData.toJSON
    ? navigator.userAgentData.toJSON()
    : null;
  return {
    userAgent: navigator.userAgent,
    uaData,
    webdriver: navigator.webdriver,
    platform: navigator.platform,
    language: navigator.language,
    languages: Array.from(navigator.languages || []),
    timezone: Intl.DateTimeFormat().resolvedOptions().timeZone,
    screen: {
      width: screen.width,
      height: screen.height,
      availWidth: screen.availWidth,
      availHeight: screen.availHeight,
      colorDepth: screen.colorDepth,
      pixelDepth: screen.pixelDepth
    },
    viewport: {
      innerWidth,
      innerHeight,
      outerWidth,
      outerHeight,
      devicePixelRatio
    },
    hardwareConcurrency: navigator.hardwareConcurrency || null,
    deviceMemory: navigator.deviceMemory || null,
    canvasHash,
    webgl: webglInfo('webgl'),
    webgl2: webglInfo('webgl2')
  };
})()
"""


_WEBRTC_JS = r"""
(async () => {
  if (typeof RTCPeerConnection === 'undefined') return {supported:false,candidates:[]};
  const pc = new RTCPeerConnection({iceServers:[{urls:'stun:stun.l.google.com:19302'}]});
  const candidates = [];
  pc.onicecandidate = event => {
    if (event.candidate && event.candidate.candidate) candidates.push(event.candidate.candidate);
  };
  pc.createDataChannel('wp1');
  const offer = await pc.createOffer();
  await pc.setLocalDescription(offer);
  await new Promise(resolve => {
    if (pc.iceGatheringState === 'complete') return resolve();
    const timer = setTimeout(resolve, 3500);
    pc.addEventListener('icegatheringstatechange', () => {
      if (pc.iceGatheringState === 'complete') {
        clearTimeout(timer);
        resolve();
      }
    });
  });
  pc.close();
  return {supported:true,candidates};
})()
"""


def fingerprint(cdp: ChromeDevTools) -> dict[str, Any]:
    value = cdp.evaluate(_FINGERPRINT_JS)
    if not isinstance(value, dict):
        raise CdpError("Browser fingerprint result was not an object")
    return value


def profile_marker(cdp: ChromeDevTools, marker: str) -> str:
    expression = f"""
(() => {{
  const key = {json.dumps(PROFILE_MARKER_KEY)};
  const expected = {json.dumps(marker)};
  let current = localStorage.getItem(key);
  if (!current) {{
    localStorage.setItem(key, expected);
    current = expected;
  }}
  return current;
}})()
"""
    return str(cdp.evaluate(expression) or "")


def webrtc_probe(cdp: ChromeDevTools) -> dict[str, Any]:
    value = cdp.evaluate(_WEBRTC_JS)
    return value if isinstance(value, dict) else {"supported": False, "candidates": []}


def dns_leak_probe(cdp: ChromeDevTools, neutral_url: str, probes: int = 6) -> dict[str, Any]:
    cdp.navigate(DNS_ID_URL, timeout=12.0)
    test_id = cdp.body_text().strip()
    if not test_id or len(test_id) > 128:
        raise CdpError("bash.ws did not return a valid DNS leak test id")
    expression = f"""
(async () => {{
  const id = {json.dumps(test_id)};
  const count = {int(probes)};
  await Promise.all(Array.from({{length: count}}, (_, index) => new Promise(resolve => {{
    const image = new Image();
    const done = () => resolve(true);
    image.onload = done;
    image.onerror = done;
    image.src = 'https://' + (index + 1) + '.' + id + '.bash.ws/favicon.ico?wp1=' + Date.now() + '-' + index;
    setTimeout(done, 2500);
  }})));
  return true;
}})()
"""
    cdp.evaluate(expression)
    cdp.navigate(DNS_RESULT_URL.format(test_id=urllib.parse.quote(test_id)), timeout=12.0)
    body = cdp.body_text().strip()
    try:
        payload = json.loads(body)
    except json.JSONDecodeError as exc:
        raise CdpError(f"Invalid DNS leak JSON: {body[:160]!r}") from exc
    cdp.navigate(neutral_url, timeout=8.0)
    if not isinstance(payload, list):
        raise CdpError("DNS leak result was not a list")
    servers = [
        item
        for item in payload
        if isinstance(item, dict) and str(item.get("type") or "") == "dns"
    ]
    conclusions = [
        item
        for item in payload
        if isinstance(item, dict) and str(item.get("type") or "") == "conclusion"
    ]
    return {"testId": test_id, "dnsServers": servers, "conclusions": conclusions}


def _extract_ip(payload: dict[str, Any]) -> str:
    return str(payload.get("ip") or payload.get("query") or "")


def _stable_fingerprint(value: dict[str, Any]) -> dict[str, Any]:
    return {
        "userAgent": value.get("userAgent"),
        "uaData": value.get("uaData"),
        "webdriver": value.get("webdriver"),
        "platform": value.get("platform"),
        "language": value.get("language"),
        "languages": value.get("languages"),
        "timezone": value.get("timezone"),
        "screen": value.get("screen"),
        "viewport": value.get("viewport"),
        "canvasHash": value.get("canvasHash"),
        "webgl": value.get("webgl"),
        "webgl2": value.get("webgl2"),
    }


def _public_candidates(webrtc: dict[str, Any]) -> list[str]:
    values: list[str] = []
    for candidate in webrtc.get("candidates") or []:
        parts = str(candidate).split()
        if len(parts) >= 5:
            values.append(parts[4])
    return values


def geometry_plausible(fingerprint_value: dict[str, Any]) -> bool:
    screen = fingerprint_value.get("screen")
    viewport = fingerprint_value.get("viewport")
    if not isinstance(screen, dict) or not isinstance(viewport, dict):
        return False
    try:
        return (
            int(screen.get("width") or 0) >= 800
            and int(screen.get("height") or 0) >= 600
            and int(viewport.get("innerWidth") or 0) >= 800
            and int(viewport.get("innerHeight") or 0) >= 500
            and float(viewport.get("devicePixelRatio") or 0) > 0
        )
    except (TypeError, ValueError):
        return False


def webrtc_host_ip_safe(
    route: ProxyRoute | None,
    host_ipv4: str,
    candidates: list[str],
) -> bool:
    if route is None:
        return True
    return not host_ipv4 or host_ipv4 not in candidates


def ipv6_host_ip_safe(
    route: ProxyRoute | None,
    host_ipv6: str,
    browser_ipv6: Sequence[Mapping[str, Any]],
) -> bool:
    if route is None or not host_ipv6:
        return True
    for item in browser_ipv6:
        if bool(item.get("available")) and str(item.get("ip") or "") == host_ipv6:
            return False
    return True


def dns_route_safe(
    route: ProxyRoute | None,
    dns_results: Sequence[Mapping[str, Any]],
) -> bool:
    if route is None:
        return True
    if not dns_results:
        return False
    for result in dns_results:
        servers = result.get("dnsServers")
        conclusions = result.get("conclusions")
        if not isinstance(servers, list) or not servers:
            return False
        if not isinstance(conclusions, list) or not conclusions:
            return False
        texts = [
            str(item.get("content") or item.get("ip") or "").strip().lower()
            for item in conclusions
            if isinstance(item, dict)
        ]
        if not texts:
            return False
        safe = any(
            "doesn't seem to be leaking" in text
            or "does not seem to be leaking" in text
            or "no dns leak" in text
            or "dns is not leaking" in text
            for text in texts
        )
        if not safe:
            return False
    return True


def _direct_ip_or_empty(url: str) -> str:
    try:
        return _extract_ip(_direct_json(url))
    except Exception:
        return ""


class RouteQualificationRunner:
    def __init__(
        self,
        *,
        manager: CommunityBrowserManager,
        profile_id: str,
        route: ProxyRoute | None,
        cycles: int = 3,
        expected_timezone: str = "",
        expected_country: str = "",
    ) -> None:
        if cycles < 1:
            raise ValueError("cycles must be at least 1")
        self.manager = manager
        self.profile_id = profile_id
        self.route = route
        self.cycles = cycles
        self.expected_timezone = expected_timezone
        self.expected_country = expected_country.upper()

    def _launch(self, neutral_url: str) -> None:
        if self.route is None:
            proxy_server, extra_args, cleanup_paths = None, (), ()
        else:
            proxy_server, extra_args, cleanup_paths = route_launch_material(
                self.route,
                self.manager.vault.runtime_dir,
            )
        self.manager.start_neutral(
            self.profile_id,
            start_url=neutral_url,
            proxy_server=proxy_server,
            extra_args=extra_args,
            cleanup_paths=cleanup_paths,
        )

    def run(self) -> dict[str, Any]:
        marker = secrets.token_hex(16)
        host_before = _direct_json(DEFAULT_IPV4_URL)
        host_before_ip = _extract_ip(host_before)
        host_before_ipv6 = _direct_ip_or_empty(DEFAULT_IPV6_URL)
        cycles: list[dict[str, Any]] = []

        with NeutralOrigin() as neutral:
            for index in range(self.cycles):
                self._launch(neutral.url)
                try:
                    cdp = self.manager.active_devtools(self.profile_id)
                    cdp.navigate(neutral.url, timeout=8.0)
                    marker_value = profile_marker(cdp, marker)
                    fp = fingerprint(cdp)
                    ipv4 = _browser_json(cdp, DEFAULT_IPV4_URL)
                    ipv4_value = _extract_ip(ipv4)

                    try:
                        ipv6_payload = _browser_json(cdp, DEFAULT_IPV6_URL)
                        ipv6 = {"available": True, "ip": _extract_ip(ipv6_payload)}
                    except Exception as exc:
                        ipv6 = {"available": False, "error": type(exc).__name__}

                    geo = _browser_json(cdp, DEFAULT_GEO_URL)
                    cdp.navigate(neutral.url, timeout=8.0)
                    rtc = webrtc_probe(cdp)
                    dns = dns_leak_probe(cdp, neutral.url)
                    marker_after = profile_marker(cdp, marker)

                    cycles.append(
                        {
                            "cycle": index + 1,
                            "marker": marker_value,
                            "markerAfterDiagnostics": marker_after,
                            "ipv4": ipv4_value,
                            "ipv6": ipv6,
                            "geo": geo,
                            "fingerprint": fp,
                            "webrtc": rtc,
                            "dns": dns,
                        }
                    )
                finally:
                    self.manager.stop_neutral(self.profile_id, save=True)

        host_after = _direct_json(DEFAULT_IPV4_URL)
        host_after_ip = _extract_ip(host_after)
        host_after_ipv6 = _direct_ip_or_empty(DEFAULT_IPV6_URL)
        ips = [str(item.get("ipv4") or "") for item in cycles]
        markers = [str(item.get("marker") or "") for item in cycles]
        marker_after = [str(item.get("markerAfterDiagnostics") or "") for item in cycles]
        fingerprints = [_stable_fingerprint(item["fingerprint"]) for item in cycles]
        browser_ipv6: list[Mapping[str, Any]] = []
        dns_results: list[Mapping[str, Any]] = []
        for item in cycles:
            ipv6_value = item.get("ipv6")
            dns_value = item.get("dns")
            browser_ipv6.append(
                cast(Mapping[str, Any], ipv6_value) if isinstance(ipv6_value, dict) else {}
            )
            dns_results.append(
                cast(Mapping[str, Any], dns_value) if isinstance(dns_value, dict) else {}
            )

        first_geo = cycles[0]["geo"] if cycles else {}
        connection = first_geo.get("connection") if isinstance(first_geo, dict) else {}
        connection = connection if isinstance(connection, dict) else {}
        timezone = first_geo.get("timezone") if isinstance(first_geo, dict) else {}
        timezone = timezone if isinstance(timezone, dict) else {}

        rtc_candidates = [
            candidate
            for item in cycles
            for candidate in _public_candidates(item.get("webrtc") or {})
        ]
        checks = {
            "profileMarkerPersistent": bool(markers)
            and all(value == marker for value in markers + marker_after),
            "exitIpv4Persistent": bool(ips) and len(set(ips)) == 1 and bool(ips[0]),
            "hostDirectRouteStable": bool(host_before_ip) and host_before_ip == host_after_ip,
            "hostDirectIpv6Stable": host_before_ipv6 == host_after_ipv6,
            "browserIpv6DoesNotExposeHost": ipv6_host_ip_safe(
                self.route,
                host_before_ipv6,
                browser_ipv6,
            ),
            "browserRouteSeparatedFromHost": (
                True
                if self.route is None
                else bool(ips) and bool(host_before_ip) and ips[0] != host_before_ip
            ),
            "webdriverFalse": all(
                item["fingerprint"].get("webdriver") is False for item in cycles
            ),
            "geometryPlausible": all(
                geometry_plausible(item["fingerprint"]) for item in cycles
            ),
            "webglAvailable": all(
                bool(item["fingerprint"].get("webgl", {}).get("supported"))
                for item in cycles
            ),
            "webgl2Available": all(
                bool(item["fingerprint"].get("webgl2", {}).get("supported"))
                for item in cycles
            ),
            "fingerprintStable": bool(fingerprints)
            and all(value == fingerprints[0] for value in fingerprints),
            "expectedTimezone": (
                True
                if not self.expected_timezone
                else all(
                    str(item["fingerprint"].get("timezone") or "")
                    == self.expected_timezone
                    for item in cycles
                )
            ),
            "expectedCountry": (
                True
                if not self.expected_country
                else str(first_geo.get("country_code") or "").upper()
                == self.expected_country
            ),
            "webrtcDoesNotExposeHostIpv4": webrtc_host_ip_safe(
                self.route,
                host_before_ip,
                rtc_candidates,
            ),
            "dnsProbeCompleted": all(
                isinstance(item.get("dns", {}).get("dnsServers"), list)
                for item in cycles
            ),
            "dnsRouteSafe": dns_route_safe(self.route, dns_results),
        }
        passed = all(checks.values())

        route = self.route
        receipt = {
            "provider": route.provider if route else "direct-control",
            "plan": route.plan if route else "none",
            "endpointType": route.endpoint_type if route else "direct",
            "exitIp": ips[0] if ips else "",
            "asn": connection.get("asn") or "",
            "networkProvider": connection.get("isp") or connection.get("org") or "",
            "geo": {
                "country": first_geo.get("country") or "",
                "countryCode": first_geo.get("country_code") or "",
                "region": first_geo.get("region") or "",
                "city": first_geo.get("city") or "",
            },
            "timezone": timezone.get("id")
            or (cycles[0]["fingerprint"].get("timezone") if cycles else ""),
            "dedicatedOrShared": route.dedicated_or_shared if route else "n/a",
            "persistence": (
                f"stable_across_{self.cycles}_cycles"
                if checks["exitIpv4Persistent"]
                else "failed"
            ),
            "protocol": route.scheme if route else "direct",
            "currentCost": route.current_cost if route else "$0",
            "laterMonthlyCost": route.future_monthly_cost if route else "$0",
        }
        receipt_line = " / ".join(
            [
                str(receipt["provider"]),
                str(receipt["plan"]),
                str(receipt["endpointType"]),
                str(receipt["exitIp"]),
                str(receipt["asn"]),
                ",".join(
                    filter(
                        None,
                        [
                            str(receipt["geo"]["city"]),
                            str(receipt["geo"]["region"]),
                            str(receipt["geo"]["countryCode"]),
                        ],
                    )
                ),
                str(receipt["timezone"]),
                str(receipt["dedicatedOrShared"]),
                str(receipt["persistence"]),
                str(receipt["protocol"]),
                str(receipt["currentCost"]),
                str(receipt["laterMonthlyCost"]),
            ]
        )

        return {
            "passed": passed,
            "checks": checks,
            "profileId": self.profile_id,
            "route": route.safe_dict() if route else None,
            "hostDirect": {
                "ipv4Before": host_before_ip,
                "ipv4After": host_after_ip,
                "ipv6Before": host_before_ipv6,
                "ipv6After": host_after_ipv6,
            },
            "cycles": cycles,
            "routeReceipt": receipt,
            "routeReceiptLine": receipt_line,
        }


def _write_receipt(path: Path, payload: dict[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, indent=2, sort_keys=True), encoding="utf-8")
    _chmod(path, 0o600)


def _doctor(manager: CommunityBrowserManager, route: ProxyRoute | None) -> dict[str, Any]:
    chrome = manager._find_chrome()
    host_ipv4 = _extract_ip(_direct_json(DEFAULT_IPV4_URL))
    return {
        "chrome": str(chrome),
        "stateDir": str(manager.vault.state_dir),
        "profileKeyMode": manager.vault.key_mode,
        "hostDirectIpv4": host_ipv4,
        "route": route.safe_dict() if route else None,
        "readyForRoute": route is not None,
    }


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Neutral Vitreum WP1 persistent-profile/static-ISP qualification tool"
    )
    parser.add_argument("command", choices=("doctor", "direct-smoke", "run"))
    parser.add_argument("--profile-id", default="wp1_route_qa")
    parser.add_argument(
        "--state-dir",
        type=Path,
        default=Path(__file__).resolve().parent
        / ".state"
        / "wp1_route_qualification",
    )
    parser.add_argument("--cycles", type=int, default=3)
    parser.add_argument("--expected-timezone", default="")
    parser.add_argument("--expected-country", default="")
    parser.add_argument("--output", type=Path)
    return parser


def main(argv: list[str] | None = None) -> int:
    args = build_parser().parse_args(argv)
    route: ProxyRoute | None = None
    if args.command in {"doctor", "run"} and os.getenv(
        "VITREUM_WP1_PROXY_SERVER", ""
    ).strip():
        route = ProxyRoute.from_env()
    if args.command == "run" and route is None:
        raise SystemExit("VITREUM_WP1_PROXY_SERVER is required for run")

    manager = CommunityBrowserManager(args.state_dir)
    try:
        if args.command == "doctor":
            payload = _doctor(manager, route)
        else:
            runner = RouteQualificationRunner(
                manager=manager,
                profile_id=args.profile_id,
                route=route if args.command == "run" else None,
                cycles=args.cycles,
                expected_timezone=args.expected_timezone,
                expected_country=args.expected_country,
            )
            payload = runner.run()
        if args.output:
            _write_receipt(args.output, payload)
        print(json.dumps(payload, indent=2, sort_keys=True))
        if args.command in {"run", "direct-smoke"}:
            return 0 if bool(payload.get("passed")) else 2
        return 0
    except (CommunityBrowserError, CdpError, ValueError) as exc:
        print(
            json.dumps(
                {"passed": False, "error": type(exc).__name__, "message": str(exc)},
                sort_keys=True,
            )
        )
        return 2
    finally:
        with contextlib.suppress(Exception):
            manager.shutdown()


if __name__ == "__main__":
    raise SystemExit(main())
