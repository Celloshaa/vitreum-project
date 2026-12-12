from __future__ import annotations

import json
import os
import shutil
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from cryptography.fernet import Fernet

ROOT = Path(__file__).resolve().parents[2]
POC = ROOT / "poc" / "zernio_connection"
sys.path.insert(0, str(POC))

from community_browser import ActiveBrowser, CommunityBrowserError, CommunityBrowserManager, ProfileVault  # noqa: E402
from community_browser_ui import COMMUNITY_BROWSER_INJECTION  # noqa: E402
from community_route_qualification import (  # noqa: E402
    ProxyRoute,
    dns_route_safe,
    geometry_plausible,
    ipv6_host_ip_safe,
    route_launch_material,
    webrtc_host_ip_safe,
)


class FakeRunningProcess:
    def poll(self):
        return None


def make_profile(root: Path, marker: str) -> Path:
    profile = root / "profile"
    cookies = profile / "Default" / "Cookies"
    cookies.parent.mkdir(parents=True, exist_ok=True)
    cookies.write_text(marker, encoding="utf-8")
    local = profile / "Default" / "Local Storage" / "leveldb" / "000001.log"
    local.parent.mkdir(parents=True, exist_ok=True)
    local.write_text(f"local-{marker}", encoding="utf-8")
    cache = profile / "Default" / "Cache" / "cache.bin"
    cache.parent.mkdir(parents=True, exist_ok=True)
    cache.write_text("transient-cache", encoding="utf-8")
    return profile


class CommunityBrowserTests(unittest.TestCase):
    def test_profile_vault_encrypts_and_restores_without_cache(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            source = make_profile(root / "source", "tenant-a-secret-marker")
            vault = ProfileVault(root / "vault")

            encrypted = vault.save("tenant_a", source)

            sealed = encrypted.read_bytes()
            self.assertNotIn(b"tenant-a-secret-marker", sealed)
            self.assertNotIn(b"local-tenant-a-secret-marker", sealed)

            restored = root / "restored"
            restored.mkdir()
            self.assertTrue(vault.restore("tenant_a", restored))
            self.assertEqual(
                (restored / "Default" / "Cookies").read_text(encoding="utf-8"),
                "tenant-a-secret-marker",
            )
            self.assertEqual(
                (
                    restored
                    / "Default"
                    / "Local Storage"
                    / "leveldb"
                    / "000001.log"
                ).read_text(encoding="utf-8"),
                "local-tenant-a-secret-marker",
            )
            self.assertFalse(
                (restored / "Default" / "Cache" / "cache.bin").exists()
            )

    def test_profile_vault_keeps_tenants_isolated(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            vault = ProfileVault(root / "vault")
            vault.save("tenant_a", make_profile(root / "a", "A"))
            vault.save("tenant_b", make_profile(root / "b", "B"))

            restored_a = root / "restored-a"
            restored_b = root / "restored-b"
            restored_a.mkdir()
            restored_b.mkdir()
            vault.restore("tenant_a", restored_a)
            vault.restore("tenant_b", restored_b)

            self.assertEqual(
                (restored_a / "Default" / "Cookies").read_text(encoding="utf-8"),
                "A",
            )
            self.assertEqual(
                (restored_b / "Default" / "Cookies").read_text(encoding="utf-8"),
                "B",
            )
            self.assertNotEqual(
                vault.encrypted_profile_path("tenant_a"),
                vault.encrypted_profile_path("tenant_b"),
            )


    def test_external_profile_key_allows_controlled_server_migration(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            key = Fernet.generate_key().decode("ascii")
            with patch.dict(
                os.environ,
                {"VITREUM_COMMUNITY_PROFILE_KEY": key},
                clear=False,
            ):
                first = ProfileVault(root / "server-a")
                encrypted = first.save(
                    "tenant_a",
                    make_profile(root / "source", "portable-session"),
                )
                first.write_metadata(
                    "tenant_a",
                    {
                        "connected": True,
                        "connectedAt": "2026-11-29T00:00:00+00:00",
                        "activity": {"likes": 1, "follows": 2, "comments": 3, "total": 6},
                    },
                )

                second_root = root / "server-b"
                second = ProfileVault(second_root)
                shutil.copy2(encrypted, second.encrypted_profile_path("tenant_a"))
                shutil.copy2(
                    first.metadata_path("tenant_a"),
                    second.metadata_path("tenant_a"),
                )

                restored = root / "restored-portable"
                restored.mkdir()
                self.assertTrue(second.restore("tenant_a", restored))
                self.assertEqual(
                    (restored / "Default" / "Cookies").read_text(encoding="utf-8"),
                    "portable-session",
                )
                self.assertEqual(second.key_mode, "external_key")
                self.assertTrue(second.read_metadata("tenant_a")["connected"])
    def test_manager_reports_single_slot_busy_without_starting_chrome(self):
        with tempfile.TemporaryDirectory() as tmp:
            manager = CommunityBrowserManager(Path(tmp) / "state")
            active_dir = manager.vault.new_runtime_dir("tenant_a")
            manager._active = ActiveBrowser(
                user_id="tenant_a",
                profile_dir=active_dir,
                process=FakeRunningProcess(),  # type: ignore[arg-type]
                started_at="2026-11-27T00:00:00+00:00",
                chrome_path=Path("chrome"),
                devtools_port=9229,
            )

            own = manager.status("tenant_a")
            other = manager.status("tenant_b")

            self.assertEqual(own["status"], "active")
            self.assertTrue(own["runtimeActive"])
            self.assertEqual(other["status"], "not_connected")
            self.assertTrue(other["runtimeBusy"])

    def test_existing_start_flow_remains_unproxied_instagram_login(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            chrome = root / "chrome"
            chrome.write_text("", encoding="utf-8")
            manager = CommunityBrowserManager(
                root / "state",
                chrome_executable=chrome,
            )
            manager.timezone_id = "Europe/Helsinki"
            auth = {
                "authState": "login_required",
                "instagramText": "",
                "feedbackText": "",
                "hasSession": False,
            }
            with (
                patch("community_browser.subprocess.Popen") as popen,
                patch("community_browser.ChromeDevTools.wait_ready"),
                patch("community_browser.ChromeDevTools.configure"),
                patch("community_browser.wait_for_state", return_value=auth),
                patch.object(
                    manager,
                    "_find_xvfb_run",
                    return_value=Path("/usr/bin/xvfb-run"),
                ),
                patch.object(manager, "_terminate_process_tree"),
            ):
                popen.return_value.poll.return_value = None
                result = manager.start("tenant_a")
                command = popen.call_args.args[0]
                self.assertIn(manager.login_url, command)
                if os.name != "nt":
                    self.assertEqual(command[0], "/usr/bin/xvfb-run")
                    self.assertIn(
                        "-screen 0 1365x768x24 -nolisten tcp",
                        command,
                    )
                    self.assertIn("--ignore-gpu-blocklist", command)
                    self.assertNotIn("--ozone-platform=headless", command)
                process_env = popen.call_args.kwargs["env"]
                self.assertIsNotNone(process_env)
                self.assertEqual(process_env["TZ"], "Europe/Helsinki")
                self.assertFalse(
                    any(str(value).startswith("--proxy-server=") for value in command)
                )
                self.assertEqual(result["authState"], "login_required")
                manager._persist_and_clear_locked(save=False)

    def test_proxy_route_env_is_secret_safe(self):
        values = {
            "VITREUM_WP1_PROXY_SERVER": "http://proxy.example:8080",
            "VITREUM_WP1_PROXY_USERNAME": "route-user",
            "VITREUM_WP1_PROXY_PASSWORD": "route-secret",
            "VITREUM_WP1_PROVIDER": "Example",
            "VITREUM_WP1_PLAN": "Static ISP trial",
            "VITREUM_WP1_ENDPOINT_TYPE": "static_residential",
            "VITREUM_WP1_ADVERTISED_LOCATION": "US",
            "VITREUM_WP1_DEDICATED_OR_SHARED": "dedicated",
            "VITREUM_WP1_CURRENT_COST": "$0",
            "VITREUM_WP1_FUTURE_MONTHLY_COST": "$1.40",
        }
        with patch.dict(os.environ, values, clear=False):
            route = ProxyRoute.from_env()

        self.assertEqual(route.proxy_server, "http://proxy.example:8080")
        self.assertEqual(route.authentication_mode, "username_password")
        rendered = json.dumps(route.safe_dict(), sort_keys=True)
        self.assertNotIn("route-user", rendered)
        self.assertNotIn("route-secret", rendered)

    def test_proxy_route_rejects_credentials_in_server_url(self):
        with patch.dict(
            os.environ,
            {
                "VITREUM_WP1_PROXY_SERVER": "http://user:secret@proxy.example:8080",
                "VITREUM_WP1_PROXY_USERNAME": "",
                "VITREUM_WP1_PROXY_PASSWORD": "",
            },
            clear=False,
        ):
            with self.assertRaises(ValueError):
                ProxyRoute.from_env()

    def test_neutral_chrome_command_is_profile_local_and_secret_free(self):
        with tempfile.TemporaryDirectory() as tmp:
            manager = CommunityBrowserManager(Path(tmp) / "state")
            with patch.object(
                manager,
                "_find_xvfb_run",
                return_value=Path("/usr/bin/xvfb-run"),
            ):
                command = manager._build_chrome_command(
                    chrome=Path("/opt/google/chrome"),
                    runtime_dir=Path(tmp) / "runtime-profile",
                    port=9222,
                    start_url="http://127.0.0.1:8765/neutral",
                    proxy_server="http://proxy.example:8080",
                )
            rendered = "\n".join(command)
            if os.name != "nt":
                self.assertEqual(command[0], "/usr/bin/xvfb-run")
                self.assertIn("-screen 0 1365x768x24 -nolisten tcp", command)
                self.assertIn("--ignore-gpu-blocklist", command)
                self.assertNotIn("--ozone-platform=headless", command)
            self.assertIn("--user-data-dir=", rendered)
            self.assertIn("--proxy-server=http://proxy.example:8080", rendered)
            self.assertIn(
                "--proxy-bypass-list=localhost;127.0.0.1;[::1]",
                rendered,
            )
            self.assertNotIn("instagram.com", rendered.lower())
            self.assertNotIn("route-secret", rendered)

    def test_geometry_plausibility_rejects_native_1x1_screen(self):
        healthy = {
            "screen": {"width": 1365, "height": 768},
            "viewport": {
                "innerWidth": 1365,
                "innerHeight": 681,
                "devicePixelRatio": 1,
            },
        }
        self.assertTrue(geometry_plausible(healthy))

        broken = json.loads(json.dumps(healthy))
        broken["screen"]["width"] = 1
        broken["screen"]["height"] = 1
        self.assertFalse(geometry_plausible(broken))

    def test_webrtc_host_ip_rule_is_strict_only_when_proxy_is_active(self):
        host_ip = "13.140.199.254"
        route = ProxyRoute(
            provider="Example",
            plan="trial",
            endpoint_type="static_isp",
            scheme="http",
            host="proxy.example",
            port=8080,
        )
        self.assertTrue(webrtc_host_ip_safe(None, host_ip, [host_ip]))
        self.assertFalse(webrtc_host_ip_safe(route, host_ip, [host_ip]))
        self.assertTrue(webrtc_host_ip_safe(route, host_ip, ["203.0.113.7"]))

    def test_ipv6_host_ip_rule_is_strict_only_when_proxy_is_active(self):
        host_ipv6 = "2001:db8::10"
        route = ProxyRoute(
            provider="Example",
            plan="trial",
            endpoint_type="static_isp",
            scheme="http",
            host="proxy.example",
            port=8080,
        )
        self.assertTrue(
            ipv6_host_ip_safe(
                None,
                host_ipv6,
                [{"available": True, "ip": host_ipv6}],
            )
        )
        self.assertFalse(
            ipv6_host_ip_safe(
                route,
                host_ipv6,
                [{"available": True, "ip": host_ipv6}],
            )
        )
        self.assertTrue(
            ipv6_host_ip_safe(
                route,
                host_ipv6,
                [
                    {"available": False, "error": "URLError"},
                    {"available": True, "ip": "2001:db8::20"},
                ],
            )
        )

    def test_dns_route_rule_is_fail_closed_only_for_proxy_runs(self):
        route = ProxyRoute(
            provider="Example",
            plan="trial",
            endpoint_type="static_isp",
            scheme="http",
            host="proxy.example",
            port=8080,
        )
        safe = {
            "dnsServers": [{"ip": "203.0.113.53"}],
            "conclusions": [{"content": "DNS doesn't seem to be leaking."}],
        }
        safe_current = {
            "dnsServers": [{"ip": "24.93.71.196"}],
            "conclusions": [{"ip": "DNS is not leaking."}],
        }
        unsafe = {
            "dnsServers": [{"ip": "203.0.113.54"}],
            "conclusions": [{"content": "DNS may be leaking."}],
        }
        unknown = {
            "dnsServers": [{"ip": "203.0.113.55"}],
            "conclusions": [],
        }
        self.assertTrue(dns_route_safe(None, [unsafe]))
        self.assertTrue(dns_route_safe(route, [safe]))
        self.assertTrue(dns_route_safe(route, [safe_current]))
        self.assertFalse(dns_route_safe(route, [unsafe]))
        self.assertFalse(dns_route_safe(route, [unknown]))

    def test_neutral_start_rejects_instagram_before_launch(self):
        with tempfile.TemporaryDirectory() as tmp:
            manager = CommunityBrowserManager(Path(tmp) / "state")
            with self.assertRaises(CommunityBrowserError) as caught:
                manager.start_neutral(
                    "tenant_a",
                    start_url="https://www.instagram.com/",
                )
            self.assertEqual(caught.exception.code, "neutral_url_invalid")

    def test_authenticated_proxy_extension_is_ephemeral_and_not_in_process_args(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            manager = CommunityBrowserManager(root / "state")
            route = ProxyRoute(
                provider="Example",
                plan="trial",
                endpoint_type="static_isp",
                scheme="http",
                host="proxy.example",
                port=8080,
                username="route-user",
                password="route-secret",
            )
            proxy_server, extra_args, cleanup_paths = route_launch_material(
                route,
                manager.vault.runtime_dir,
            )
            self.assertIsNone(proxy_server)
            self.assertEqual(len(cleanup_paths), 1)
            rendered_args = "\n".join(extra_args)
            self.assertNotIn("route-user", rendered_args)
            self.assertNotIn("route-secret", rendered_args)
            background = (cleanup_paths[0] / "background.js").read_text(
                encoding="utf-8"
            )
            self.assertIn("route-user", background)
            self.assertIn("route-secret", background)

            active_dir = manager.vault.new_runtime_dir("tenant_a")
            manager._active = ActiveBrowser(
                user_id="tenant_a",
                profile_dir=active_dir,
                process=FakeRunningProcess(),  # type: ignore[arg-type]
                started_at="2026-11-30T00:00:00+00:00",
                chrome_path=Path("chrome"),
                devtools_port=9229,
                cleanup_paths=cleanup_paths,
            )
            with patch.object(manager, "_terminate_process_tree"):
                manager._persist_and_clear_locked(save=False)
            self.assertFalse(cleanup_paths[0].exists())

    def test_route_qualification_source_never_targets_instagram(self):
        source = (POC / "community_route_qualification.py").read_text(
            encoding="utf-8"
        )
        self.assertNotIn("instagram.com", source.lower())

    def test_dashboard_wires_customer_social_engagement_without_raw_session_surface(self):
        app_source = (POC / "app.py").read_text(encoding="utf-8")

        for route in (
            "/api/admin/community-browser/status",
            "/api/admin/community-browser/start",
            "/api/admin/community-browser/login",
            "/api/admin/community-browser/verify",
            "/api/admin/community-browser/save",
            "/api/admin/community-browser/cancel",
            "/api/admin/community-browser/disconnect",
        ):
            self.assertIn(route, app_source)

        self.assertIn('COMMUNITY_BROWSER_INJECTION + "</body>"', app_source)
        self.assertIn("instagram_connect_url(", app_source)
        self.assertIn("VITREUM_COMMUNITY_STATE_DIR", app_source)
        self.assertIn("Social engagement", COMMUNITY_BROWSER_INJECTION)
        self.assertIn("Instagram username", COMMUNITY_BROWSER_INJECTION)
        self.assertIn("Verification code", COMMUNITY_BROWSER_INJECTION)
        self.assertIn("are not stored", COMMUNITY_BROWSER_INJECTION)
        self.assertIn("Total actions", COMMUNITY_BROWSER_INJECTION)
        self.assertNotIn("Open secure Instagram login", COMMUNITY_BROWSER_INJECTION)
        self.assertNotIn("Save session", COMMUNITY_BROWSER_INJECTION)
        self.assertNotIn("cookie", COMMUNITY_BROWSER_INJECTION.lower())


if __name__ == "__main__":
    unittest.main()
