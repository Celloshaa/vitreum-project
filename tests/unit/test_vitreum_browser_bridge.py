from __future__ import annotations

import contextlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock
from types import SimpleNamespace

ROOT = Path(__file__).resolve().parents[2]
POC = ROOT / "poc" / "instagram_connection"
sys.path.insert(0, str(POC))

import vitreum_browser_bridge as browser_bridge  # noqa: E402
from vitreum_browser_bridge import CdpViewer, ViewerError, VitreumBrowserViewerManager  # noqa: E402


class FakeController:
    def __init__(self, root: Path) -> None:
        self.root = root
        self.checkpoint_calls: list[str] = []

    def profile_dir(self, profile_id: str) -> Path:
        path = self.root / profile_id
        path.mkdir(parents=True, exist_ok=True)
        return path

    def checkpoint_active(self, profile_id: str) -> bool:
        self.checkpoint_calls.append(profile_id)
        return True


class FakeSession:
    def __init__(self) -> None:
        self.active = False
        self.activations: list[tuple[str, object, str]] = []

    def activate(self, profile_id: str, *, route: object, start_url: str):
        self.active = True
        self.activations.append((profile_id, route, start_url))
        return SimpleNamespace(browser=SimpleNamespace(debugging_port=9222))

    def state(self):
        if not self.active:
            return None
        return SimpleNamespace(browser=SimpleNamespace(debugging_port=9222))


class FakeRuntime:
    def __init__(self, root: Path) -> None:
        self.controller = FakeController(root)
        self.session = FakeSession()
        self.stop_calls = 0

    def stop(self) -> None:
        self.stop_calls += 1
        self.session.active = False


class FakeProjectionGateway:
    def __init__(self) -> None:
        self.start_calls: list[tuple[int, str]] = []
        self.viewports: list[tuple[int, int]] = []
        self.correlation_ids: list[str] = []
        self.stop_calls = 0
        self.stop_paths: list[str | None] = []

    def start(
        self,
        debugging_port: int,
        target_id: str,
        *,
        viewport_width: int,
        viewport_height: int,
        correlation_id: str = "",
    ) -> str:
        self.start_calls.append((debugging_port, target_id))
        self.viewports.append((viewport_width, viewport_height))
        self.correlation_ids.append(correlation_id)
        index = len(self.start_calls)
        return "/vitreum-browser-projection/test-lease" if index == 1 else f"/vitreum-browser-projection/test-lease-{index}"

    def stop(self, projection_path: str | None = None) -> None:
        self.stop_calls += 1
        self.stop_paths.append(projection_path)


class FakeCdp:
    def __init__(
        self,
        *,
        url: str = "https://www.instagram.com/",
        session: bool = False,
        username: str | None = None,
        authenticated_username: str | None = None,
        login_form: bool = False,
        challenge: bool = False,
        navigate_result_url: str | None = None,
    ) -> None:
        self.url = url
        self.session = session
        self.username = username
        self.login_form = login_form
        self.authenticated_username = authenticated_username
        self.challenge = challenge
        self.navigate_result_url = navigate_result_url
        self.ready_calls = 0
        self.navigate_calls: list[str] = []
        self.clear_calls = 0
        self.identity_calls = 0

    def wait_ready(self) -> None:
        self.ready_calls += 1

    def navigate(self, url: str) -> None:
        self.navigate_calls.append(url)
        self.url = self.navigate_result_url or url

    def current_url(self) -> str:
        return self.url

    def target_id(self) -> str:
        return "target-1"

    def has_instagram_session_cookie(self) -> bool:
        return self.session

    def visible_login_form(self) -> bool:
        return self.login_form

    def visible_challenge(self) -> bool:
        return self.challenge

    def profile_username(self) -> str | None:
        return self.username

    def authenticated_identity(self) -> dict[str, str] | None:
        self.identity_calls += 1
        if not self.authenticated_username:
            return None
        return {
            "instagramUserId": "23634762195",
            "username": self.authenticated_username,
            "metaUserId": "17841423585864345",
        }

    def clear_instagram_auth(self, *, strict: bool = False) -> None:
        self.clear_calls += 1
        self.session = False


class StubCdpViewer(CdpViewer):
    def __init__(self, responses: list[object]) -> None:
        super().__init__(9222, timeout=1.0)
        self._responses = list(responses)
        self.commands: list[tuple[str, dict[str, object]]] = []
        self.evaluate_calls: list[str] = []

    def command(self, method: str, params: dict[str, object] | None = None) -> dict[str, object]:
        self.commands.append((method, params or {}))
        return {}

    def evaluate(self, expression: str) -> object:
        self.evaluate_calls.append(expression)
        return self._responses.pop(0)


class CdpViewerNavigationTests(unittest.TestCase):
    @mock.patch.object(browser_bridge, "LOGIN_FORM_STABLE_POLLS", 3)
    def test_navigate_reveals_login_form_when_mobile_landing_appears(self) -> None:
        viewer = StubCdpViewer(
            [
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": False,
                    "code": False,
                    "entry": True,
                },
                {"x": 159.0, "y": 490.0},
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
            ]
        )

        viewer.navigate("https://www.instagram.com/accounts/login/")

        self.assertEqual(
            [
                ("Page.enable", {}),
                ("Page.navigate", {"url": "https://www.instagram.com/accounts/login/"}),
            ],
            viewer.commands[:2],
        )
        mouse_commands = [
            (method, params)
            for method, params in viewer.commands
            if method == "Input.dispatchMouseEvent"
        ]
        self.assertEqual(2, len(mouse_commands))
        for event_type in ("mousePressed", "mouseReleased"):
            matches = [
                params
                for _, params in mouse_commands
                if params.get("type") == event_type
            ]
            self.assertEqual(
                [
                    {
                        "type": event_type,
                        "x": 159.0,
                        "y": 490.0,
                        "button": "left",
                        "clickCount": 1,
                    }
                ],
                matches,
            )
        self.assertEqual(5, len(viewer.evaluate_calls))
        self.assertIn("entry", viewer.evaluate_calls[0])
        self.assertIn("getBoundingClientRect", viewer.evaluate_calls[1])
        for expression in viewer.evaluate_calls[2:]:
            self.assertIn("login", expression)

    @mock.patch.object(browser_bridge, "LOGIN_FORM_STABLE_POLLS", 3)
    def test_navigate_treats_transient_login_form_as_unstable_and_opens_landing_entry(self) -> None:
        viewer = StubCdpViewer(
            [
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": False,
                    "code": False,
                    "entry": True,
                },
                {"x": 159.0, "y": 490.0},
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
            ]
        )

        viewer.navigate("https://www.instagram.com/accounts/login/")

        self.assertEqual(7, len(viewer.evaluate_calls))
        self.assertIn("getBoundingClientRect", viewer.evaluate_calls[3])
        mouse_commands = [
            params
            for method, params in viewer.commands
            if method == "Input.dispatchMouseEvent"
        ]
        self.assertEqual(
            [
                {"type": "mousePressed", "x": 159.0, "y": 490.0, "button": "left", "clickCount": 1},
                {"type": "mouseReleased", "x": 159.0, "y": 490.0, "button": "left", "clickCount": 1},
            ],
            mouse_commands,
        )

    @mock.patch.object(browser_bridge, "LOGIN_FORM_STABLE_POLLS", 3)
    def test_navigate_waits_for_complete_document_before_returning_or_clicking(self) -> None:
        viewer = StubCdpViewer(
            [
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "loading",
                    "login": True,
                    "code": False,
                    "entry": True,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "loading",
                    "login": False,
                    "code": False,
                    "entry": True,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": False,
                    "code": False,
                    "entry": True,
                },
                {"x": 159.0, "y": 490.0},
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                },
            ]
        )

        viewer.navigate("https://www.instagram.com/accounts/login/")

        self.assertEqual(7, len(viewer.evaluate_calls))
        self.assertIn("getBoundingClientRect", viewer.evaluate_calls[3])
        mouse_commands = [
            params
            for method, params in viewer.commands
            if method == "Input.dispatchMouseEvent"
        ]
        self.assertEqual(2, len(mouse_commands))

    @mock.patch.object(browser_bridge, "LOGIN_FORM_STABLE_POLLS", 3)
    def test_navigate_keeps_existing_instagram_session_without_clicking_login_entry(self) -> None:
        viewer = StubCdpViewer(
            [
                {
                    "href": "https://www.instagram.com/",
                    "ready": "complete",
                    "login": False,
                    "code": False,
                    "entry": True,
                }
            ]
        )

        viewer.navigate("https://www.instagram.com/accounts/login/")

        self.assertEqual(1, len(viewer.evaluate_calls))
        self.assertEqual(
            [
                ("Page.enable", {}),
                ("Page.navigate", {"url": "https://www.instagram.com/accounts/login/"}),
            ],
            viewer.commands,
        )


class VitreumBrowserBridgeTests(unittest.TestCase):
    def manager(self, cdp: FakeCdp):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        runtime = FakeRuntime(Path(temp.name))
        route = object()
        projection = FakeProjectionGateway()
        manager = VitreumBrowserViewerManager(
            runtime,
            route_factory=lambda: route,
            cdp_factory=lambda _port: cdp,
            projection_gateway=projection,
        )
        return manager, runtime, route, projection

    def test_start_uses_independent_runtime_per_profile_and_real_instagram_url(self) -> None:
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)
        cdp_a = FakeCdp(login_form=True)
        cdp_b = FakeCdp(login_form=True)
        cdp_by_start = [cdp_a, cdp_b]
        runtimes: list[FakeRuntime] = []
        routes: list[object] = []
        projection = FakeProjectionGateway()

        def runtime_factory() -> FakeRuntime:
            runtime = FakeRuntime(root)
            runtimes.append(runtime)
            return runtime

        def route_factory() -> object:
            route = object()
            routes.append(route)
            return route

        manager = VitreumBrowserViewerManager(
            runtime_factory=runtime_factory,
            route_factory=route_factory,
            cdp_factory=lambda _port: cdp_by_start.pop(0),
            projection_gateway=projection,
        )

        state = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("reauth_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(2, len(runtimes))
        probe, runtime_a = runtimes
        self.assertEqual(0, len(probe.session.activations))
        self.assertEqual(
            [("tenant-a", routes[0], "about:blank")],
            runtime_a.session.activations,
        )
        self.assertEqual(1, len(cdp_a.navigate_calls))
        self.assertEqual(1, cdp_a.ready_calls)
        self.assertEqual([(9222, "target-1")], projection.start_calls)
        self.assertEqual([(390, 844)], projection.viewports)
        self.assertEqual("/vitreum-browser-projection/test-lease", state["projectionPath"])
        self.assertEqual(["https://www.instagram.com/accounts/login/"], cdp_a.navigate_calls)
        self.assertEqual(1, len(projection.correlation_ids))
        self.assertRegex(projection.correlation_ids[0], r"^[0-9a-f]{32}$")

        second = manager.start(
            "tenant-b", "other_account", "platform-other", viewport_width=1024, viewport_height=768
        )

        self.assertEqual("reauth_required", second["state"])
        self.assertTrue(second["viewerActive"])
        self.assertEqual(3, len(runtimes))
        runtime_b = runtimes[2]
        self.assertEqual(
            [("tenant-b", routes[1], "about:blank")],
            runtime_b.session.activations,
        )
        self.assertEqual(
            [(9222, "target-1"), (9222, "target-1")],
            projection.start_calls,
        )
        self.assertEqual([(390, 844), (1024, 768)], projection.viewports)
        self.assertEqual("/vitreum-browser-projection/test-lease-2", second["projectionPath"])
        self.assertEqual(0, runtime_a.stop_calls)
        self.assertEqual(0, runtime_b.stop_calls)

        stopped_a = manager.stop("tenant-a")
        self.assertEqual("closed", stopped_a["state"])
        self.assertEqual(1, runtime_a.stop_calls)
        self.assertEqual(0, runtime_b.stop_calls)
        self.assertEqual(["/vitreum-browser-projection/test-lease"], projection.stop_paths)
        active_b = manager.status("tenant-b", "platform-other")
        self.assertEqual("reauth_required", active_b["state"])
        self.assertTrue(active_b["viewerActive"])

        stopped_b = manager.stop("tenant-b")
        self.assertEqual("closed", stopped_b["state"])
        self.assertEqual(1, runtime_b.stop_calls)
        self.assertEqual(
            ["/vitreum-browser-projection/test-lease", "/vitreum-browser-projection/test-lease-2"],
            projection.stop_paths,
        )

    def test_start_normalizes_restored_oauth_tab_to_instagram_login(self) -> None:
        cdp = FakeCdp(
            url=(
                "https://www.instagram.com/accounts/login/?next="
                "%2Foauth%2Fauthorize%2Fthird_party%2F%3Fredirect_uri%3Dhttps%253A%252F%252Fzernio.com%252Fcallback"
            ),
            login_form=True,
        )
        manager, _runtime, _route, _projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual(["https://www.instagram.com/accounts/login/"], cdp.navigate_calls)
        self.assertEqual("https://www.instagram.com/accounts/login/", cdp.current_url())
        self.assertEqual("reauth_required", state["state"])

    def test_authenticated_current_user_closes_browser_after_checkpointing_session(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("authenticated", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertIsNone(state["projectionPath"])
        self.assertTrue(state["profileStored"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(["/vitreum-browser-projection/test-lease"], projection.stop_paths)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)
        self.assertEqual(["tenant-a"], runtime.controller.checkpoint_calls)

    def test_correct_identity_accepts_provider_and_web_id_spaces_and_preserves_runtime(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="Expected.Account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start(
            "tenant-a", "@expected.account", "28416625661330921", viewport_width=390, viewport_height=844
        )

        self.assertEqual("authenticated", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertIsNone(state["projectionPath"])
        self.assertTrue(state["profileStored"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

    def test_verified_authenticated_viewer_reuses_verification_without_repolling(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, _runtime, _route, _projection = self.manager(cdp)

        first = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)
        second = manager.status("tenant-a", "platform-expected")

        self.assertEqual("authenticated", first["state"])
        self.assertFalse(first["viewerActive"])
        self.assertEqual("authenticated", second["state"])
        self.assertFalse(second["viewerActive"])
        self.assertEqual(1, cdp.identity_calls)

    def test_verified_identity_survives_manager_restart_and_stays_account_bound(self) -> None:
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)

        first_cdp = FakeCdp(session=True, authenticated_username="expected_account")
        first_runtime = FakeRuntime(root)
        first_projection = FakeProjectionGateway()
        first_manager = VitreumBrowserViewerManager(
            first_runtime,
            route_factory=object,
            cdp_factory=lambda _port: first_cdp,
            projection_gateway=first_projection,
        )

        authenticated = first_manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            viewport_width=390,
            viewport_height=844,
        )
        self.assertEqual("authenticated", authenticated["state"])
        self.assertFalse(authenticated["viewerActive"])

        restarted_projection = FakeProjectionGateway()
        restarted_runtime = FakeRuntime(root)
        restarted_manager = VitreumBrowserViewerManager(
            restarted_runtime,
            route_factory=lambda: object(),
            cdp_factory=lambda _port: FakeCdp(session=True, authenticated_username="expected_account"),
            projection_gateway=restarted_projection,
        )

        durably_authenticated = restarted_manager.status("tenant-a", "platform-expected")
        self.assertEqual("authenticated", durably_authenticated["state"])
        self.assertFalse(durably_authenticated["viewerActive"])
        self.assertTrue(durably_authenticated["profileStored"])

        changed_account = restarted_manager.status("tenant-a", "platform-other")
        self.assertEqual("not_started", changed_account["state"])
        self.assertFalse(changed_account["viewerActive"])

        restored = restarted_manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)
        self.assertEqual("authenticated", restored["state"])
        self.assertFalse(restored["viewerActive"])
        self.assertIsNone(restored["projectionPath"])
        self.assertTrue(restored["profileStored"])
        self.assertEqual(0, len(restarted_runtime.session.activations))
        self.assertEqual(0, len(restarted_projection.start_calls))
        self.assertEqual(0, restarted_runtime.stop_calls)

    def test_wrong_identity_fails_closed_clears_auth_and_preserves_source_tab(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="wrong_account", username="wrong_account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("wrong_account", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertEqual(1, cdp.clear_calls)
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

    def test_dom_username_alone_cannot_authenticate_without_authenticated_current_user(self) -> None:
        cdp = FakeCdp(session=True, username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("viewer_active", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(0, projection.stop_calls)
        self.assertEqual(0, runtime.stop_calls)

    def test_challenge_stays_inside_interactive_viewer(self) -> None:
        cdp = FakeCdp(
            url="https://www.instagram.com/challenge/abc/",
            navigate_result_url="https://www.instagram.com/challenge/abc/",
        )
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("challenge_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(0, projection.stop_calls)
        self.assertEqual(0, runtime.stop_calls)


    def test_challenge_precedes_matching_session_identity(self) -> None:
        cdp = FakeCdp(
            url="https://www.instagram.com/challenge/abc/",
            session=True,
            authenticated_username="expected_account",
            challenge=True,
        )
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("challenge_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(0, projection.stop_calls)
        self.assertEqual(0, runtime.stop_calls)
        self.assertEqual(0, cdp.clear_calls)

    def test_visible_verification_challenge_is_classified_without_challenge_url(self) -> None:
        cdp = FakeCdp(challenge=True)
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("challenge_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(0, projection.stop_calls)
        self.assertEqual(0, runtime.stop_calls)
    def test_start_and_stop_emit_correlated_safe_lifecycle_logs(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, _runtime, _route, projection = self.manager(cdp)
        output = io.StringIO()

        with contextlib.redirect_stdout(output):
            manager.start(
                "tenant-a",
                "Expected.Account",
                "platform-secret-id",
                viewport_width=390,
                viewport_height=844,
            )
            manager.stop("tenant-a")

        events = [json.loads(line) for line in output.getvalue().splitlines() if line.strip()]
        names = [entry["event"] for entry in events]
        self.assertEqual(
            [
                "browser.activation.start",
                "browser.runtime.ready",
                "browser.readiness.ready",
                "browser.target.discovered",
                "browser.projection.started",
                "browser.navigation.completed",
                "browser.viewer.state",
                "browser.activation.completed",
                "browser.stop.start",
                "browser.session.closing",
                "browser.projection.stopped",
                "browser.runtime.stopped",
                "browser.session.closed",
            ],
            names,
        )
        activation_ids = {entry["correlationId"] for entry in events if entry["event"].startswith("browser.activation")}
        self.assertEqual(1, len(activation_ids))
        self.assertEqual([next(iter(activation_ids))], projection.correlation_ids)
        for entry in events:
            if entry["event"] != "browser.stop.start":
                self.assertEqual(next(iter(activation_ids)), entry["correlationId"])
        self.assertEqual(390, events[0]["viewportWidth"])
        self.assertEqual(844, events[0]["viewportHeight"])
        navigation = next(entry for entry in events if entry["event"] == "browser.navigation.completed")
        self.assertTrue(navigation["loginFormVisible"])
        self.assertNotIn("Expected.Account", output.getvalue())
        self.assertNotIn("platform-secret-id", output.getvalue())
        self.assertNotIn("instagram.com", output.getvalue())

    def test_start_rejects_invalid_customer_viewport_before_activation(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, _route, projection = self.manager(cdp)

        for width, height in ((0, 844), (390, 8193), (390, -1)):
            with self.assertRaises(ViewerError) as caught:
                manager.start(
                    "tenant-a", "expected_account", "platform-expected",
                    viewport_width=width, viewport_height=height,
                )
            self.assertEqual("viewport_invalid", caught.exception.code)
            self.assertEqual(400, caught.exception.status)
        self.assertEqual(0, len(projection.start_calls))
        self.assertEqual(0, len(runtime.session.activations))

    def test_stop_closes_viewer_and_releases_browser_for_unverified_session(self) -> None:
        cdp = FakeCdp()
        manager, runtime, route, projection = self.manager(cdp)
        manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        state = manager.stop("tenant-a")

        self.assertEqual("closed", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

        reopened = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)
        self.assertEqual("viewer_active", reopened["state"])
        self.assertEqual(route, runtime.session.activations[1][1])
        self.assertEqual(1, runtime.stop_calls)
        self.assertEqual(2, len(projection.start_calls))

    def test_verified_identity_closes_browser_and_reuses_session_without_launch(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)
        started = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("authenticated", started["state"])
        self.assertFalse(started["viewerActive"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

        restarted = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)
        self.assertEqual("authenticated", restarted["state"])
        self.assertFalse(restarted["viewerActive"])
        self.assertTrue(restarted["profileStored"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertEqual(1, len(runtime.session.activations))
        self.assertEqual(1, cdp.identity_calls)

        stopped = manager.stop("tenant-a")
        self.assertEqual("authenticated", stopped["state"])
        self.assertFalse(stopped["viewerActive"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)

    def test_disconnect_clears_instagram_login_but_keeps_the_browser_profile(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)
        started = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)
        self.assertEqual("authenticated", started["state"])
        profile_dir = runtime.controller.profile_dir("tenant-a")
        marker = profile_dir / ".vitreum-browser-auth.json"
        self.assertTrue(marker.is_file())
        activations_before = len(runtime.session.activations)

        disconnected = manager.disconnect("tenant-a", "platform-expected")

        self.assertEqual("not_started", disconnected["state"])
        self.assertFalse(disconnected["viewerActive"])
        self.assertTrue(disconnected["profileStored"])
        self.assertEqual(1, cdp.clear_calls)
        self.assertFalse(cdp.session)
        self.assertFalse(marker.exists())
        self.assertTrue(profile_dir.is_dir())
        self.assertEqual(activations_before + 1, len(runtime.session.activations))
        self.assertEqual(2, runtime.stop_calls)
        self.assertEqual(1, projection.stop_calls)
        status = manager.status("tenant-a", "platform-expected")
        self.assertEqual("not_started", status["state"])
        self.assertFalse(status["viewerActive"])
        self.assertTrue(status["profileStored"])

    def test_disconnect_closes_an_active_prelogin_viewer_and_clears_auth(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        disconnected = manager.disconnect("tenant-a", "platform-expected")

        self.assertEqual("not_started", disconnected["state"])
        self.assertFalse(disconnected["viewerActive"])
        self.assertTrue(disconnected["profileStored"])
        self.assertEqual(1, cdp.clear_calls)
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)

    def test_disconnect_keeps_profile_available_for_a_new_login(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, _projection = self.manager(cdp)
        manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)
        profile_dir = runtime.controller.profile_dir("tenant-a")
        manager.disconnect("tenant-a", "platform-expected")

        cdp.login_form = True
        cdp.authenticated_username = None
        restarted = manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        self.assertEqual("reauth_required", restarted["state"])
        self.assertTrue(restarted["viewerActive"])
        self.assertTrue(restarted["profileStored"])
        self.assertTrue(profile_dir.is_dir())
        self.assertEqual("tenant-a", runtime.session.activations[-1][0])
        self.assertEqual("https://www.instagram.com/accounts/login/", cdp.navigate_calls[-1])
        self.assertTrue(restarted["viewerActive"])

    def test_disconnect_does_not_touch_a_mismatched_bound_profile(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        result = manager.disconnect("tenant-a", "platform-other")

        self.assertEqual("not_started", result["state"])
        self.assertEqual(0, cdp.clear_calls)
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        still_authenticated = manager.status("tenant-a", "platform-expected")
        self.assertEqual("authenticated", still_authenticated["state"])

    def test_shutdown_releases_active_runtime_once(self) -> None:
        cdp = FakeCdp()
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start("tenant-a", "expected_account", "platform-expected", viewport_width=390, viewport_height=844)

        manager.shutdown()
        manager.shutdown()

        self.assertFalse(runtime.session.active)
        self.assertEqual(1, runtime.stop_calls)


if __name__ == "__main__":
    unittest.main()
