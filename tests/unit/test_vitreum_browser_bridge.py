from __future__ import annotations

import contextlib
import io
import json
import sys
import tempfile
import time
import unittest
from pathlib import Path
from types import SimpleNamespace

ROOT = Path(__file__).resolve().parents[2]
POC = ROOT / "poc" / "instagram_connection"
sys.path.insert(0, str(POC))

from vitreum_browser_bridge import CdpViewer, ViewerError, VitreumBrowserViewerManager  # noqa: E402


class FakeController:
    def __init__(self, root: Path) -> None:
        self.root = root
        self.checkpoint_calls: list[str] = []
        self.storage_root = root / "profile-artifacts"
        self.storage_root.mkdir(parents=True, exist_ok=True)

    def profile_dir(self, profile_id: str) -> Path:
        path = self.root / profile_id
        path.mkdir(parents=True, exist_ok=True)
        return path

    def profile_exists(self, profile_id: str) -> bool:
        artifact = self.artifact_path(profile_id)
        profile = self.root / profile_id
        return artifact.is_file() or (profile.is_dir() and any(profile.iterdir()))

    def artifact_path(self, profile_id: str) -> Path:
        return self.storage_root / f"{profile_id}.profile.enc"

    def auth_marker_path(self, profile_id: str) -> Path:
        return self.storage_root / f"{profile_id}.profile.auth.json"

    def _artifact_digest(self, profile_id: str) -> str | None:
        try:
            return self.artifact_path(profile_id).read_text(encoding="utf-8").strip() or None
        except OSError:
            return None

    def on_runtime_stopped(self, profile_id: str) -> None:
        self.checkpoint_calls.append(profile_id)
        digest = f"digest-{len(self.checkpoint_calls)}-{time.monotonic_ns()}"
        self.artifact_path(profile_id).write_text(digest, encoding="utf-8")
        profile = self.profile_dir(profile_id)
        cookies = profile / "Default" / "Cookies"
        cookies.parent.mkdir(exist_ok=True)
        cookies.write_text("stub-session", encoding="utf-8")

    def record_verified_auth(self, profile_id: str, platform_user_id: str) -> str:
        digest = self._artifact_digest(profile_id)
        if digest is None:
            raise RuntimeError("artifact unavailable")
        payload = {
            "version": 1,
            "profileId": profile_id,
            "platformUserId": platform_user_id,
            "artifactDigest": digest,
            "verifiedAt": int(time.time()),
        }
        self.auth_marker_path(profile_id).write_text(
            json.dumps(payload, separators=(",", ":")),
            encoding="utf-8",
        )
        return digest

    def verified_auth_valid(self, profile_id: str, expected_platform_user_id: str) -> bool:
        marker = self._read_marker(profile_id)
        if marker is None or marker.get("platformUserId") != expected_platform_user_id:
            return False
        digest = self._artifact_digest(profile_id)
        return digest is not None and marker.get("artifactDigest") == digest

    def clear_verified_auth(self, profile_id: str) -> None:
        self.auth_marker_path(profile_id).unlink(missing_ok=True)

    def auth_platform_user_id(self, profile_id: str) -> str | None:
        marker = self._read_marker(profile_id)
        if marker is None:
            return None
        platform = marker.get("platformUserId")
        return str(platform) if platform else None

    def _read_marker(self, profile_id: str) -> dict[str, object] | None:
        try:
            payload = json.loads(self.auth_marker_path(profile_id).read_text(encoding="utf-8"))
        except (OSError, ValueError):
            return None
        return payload if isinstance(payload, dict) else None


class FakeSession:
    def __init__(self) -> None:
        self.active = False
        self.profile_id: str | None = None
        self.activations: list[tuple[str, object, str]] = []

    def activate(self, profile_id: str, *, route: object, start_url: str):
        self.active = True
        self.profile_id = profile_id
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
        was_active = self.session.active
        profile_id = self.session.profile_id
        self.session.active = False
        if was_active and profile_id:
            self.controller.on_runtime_stopped(profile_id)


class FakeProjectionGateway:
    def __init__(self, cdp: "FakeCdp | None" = None) -> None:
        self.cdp = cdp
        self.start_calls: list[tuple[int, str]] = []
        self.profile_ids: list[str] = []
        self.correlation_ids: list[str] = []
        self.modes: list[str] = []
        self.device_profiles: list[dict[str, object] | None] = []
        self.navigate_calls: list[tuple[str, str]] = []
        self.stop_calls = 0
        self.stop_paths: list[str | None] = []

    def start(
        self,
        debugging_port: int,
        target_id: str,
        *,
        profile_id: str,
        mode: str,
        device_profile: dict[str, object] | None = None,
        correlation_id: str = "",
    ) -> str:
        self.start_calls.append((debugging_port, target_id))
        self.profile_ids.append(profile_id)
        self.correlation_ids.append(correlation_id)
        self.modes.append(mode)
        self.device_profiles.append(device_profile)
        index = len(self.start_calls)
        return "/vitreum-browser-projection/test-lease" if index == 1 else f"/vitreum-browser-projection/test-lease-{index}"

    def navigate(self, projection_path: str, url: str) -> None:
        self.navigate_calls.append((projection_path, url))
        if self.cdp is not None:
            self.cdp.url = self.cdp.navigate_result_url or url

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
        login_in_progress: bool = False,
        navigate_result_url: str | None = None,
    ) -> None:
        self.url = url
        self.session = session
        self.username = username
        self.login_form = login_form
        self.authenticated_username = authenticated_username
        self.challenge = challenge
        self.login_progress = login_in_progress
        self.navigate_result_url = navigate_result_url
        self.ready_calls = 0
        self.clear_calls = 0
        self.identity_calls = 0

    def wait_ready(self) -> None:
        self.ready_calls += 1

    def await_login_surface(self) -> None:
        return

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

    def login_in_progress(self) -> bool:
        return self.login_progress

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


class FakeCdpConnection:
    def __init__(self) -> None:
        self.frame_id = "frame-main"
        self.loader_id = "loader-current"
        self.sent: list[tuple[str, dict[str, object]]] = []
        self.incoming: list[dict[str, object]] = []
        self.closed = False

    def send(self, payload: str) -> None:
        message = json.loads(payload)
        message_id = int(message["id"])
        method = str(message["method"])
        params = dict(message.get("params") or {})
        self.sent.append((method, params))
        if method == "Page.navigate":
            self.incoming.extend(
                [
                    {
                        "id": message_id,
                        "result": {"frameId": self.frame_id, "loaderId": self.loader_id},
                    },
                    {
                        "method": "Page.lifecycleEvent",
                        "params": {
                            "name": "networkIdle",
                            "frameId": self.frame_id,
                            "loaderId": "loader-previous",
                        },
                    },
                    {
                        "method": "Page.lifecycleEvent",
                        "params": {
                            "name": "networkIdle",
                            "frameId": "frame-other",
                            "loaderId": self.loader_id,
                        },
                    },
                    {
                        "method": "Page.lifecycleEvent",
                        "params": {
                            "name": "load",
                            "frameId": self.frame_id,
                            "loaderId": self.loader_id,
                        },
                    },
                    {
                        "method": "Page.lifecycleEvent",
                        "params": {
                            "name": "networkIdle",
                            "frameId": self.frame_id,
                            "loaderId": self.loader_id,
                        },
                    },
                ]
            )
        else:
            self.incoming.append({"id": message_id, "result": {}})

    def recv(self) -> str:
        return json.dumps(self.incoming.pop(0))

    def close(self) -> None:
        self.closed = True


class StubCdpViewer(CdpViewer):
    def __init__(self, responses: list[object]) -> None:
        super().__init__(9222, timeout=1.0)
        self._responses = list(responses)
        self.commands: list[tuple[str, dict[str, object]]] = []
        self.evaluate_calls: list[str] = []
        self.connection = FakeCdpConnection()
        self._connection = self.connection

    def _connection_locked(self) -> FakeCdpConnection:
        return self.connection

    def command(self, method: str, params: dict[str, object] | None = None) -> dict[str, object]:
        self.commands.append((method, params or {}))
        return {}

    def evaluate(self, expression: str) -> object:
        self.evaluate_calls.append(expression)
        return self._responses.pop(0)


class CdpViewerNavigationTests(unittest.TestCase):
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
                {"login": True, "code": False},
            ]
        )

        viewer.await_login_surface()

        self.assertEqual([], viewer.connection.sent)
        self.assertFalse(viewer.connection.closed)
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
        self.assertEqual(3, len(viewer.evaluate_calls))
        self.assertIn("entry", viewer.evaluate_calls[0])
        self.assertIn("getBoundingClientRect", viewer.evaluate_calls[1])
        self.assertIn("MutationObserver", viewer.evaluate_calls[2])
        self.assertIn("login", viewer.evaluate_calls[2])

    def test_navigate_accepts_direct_login_form_after_matching_network_idle(self) -> None:
        viewer = StubCdpViewer(
            [
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "complete",
                    "login": True,
                    "code": False,
                    "entry": False,
                }
            ]
        )

        viewer.await_login_surface()

        self.assertEqual(1, len(viewer.evaluate_calls))
        self.assertEqual([], viewer.commands)

    def test_navigate_fails_when_document_is_not_complete_at_network_idle(self) -> None:
        viewer = StubCdpViewer(
            [
                {
                    "href": "https://www.instagram.com/accounts/login/",
                    "ready": "loading",
                    "login": True,
                    "code": False,
                    "entry": True,
                }
            ]
        )

        with self.assertRaises(ViewerError) as raised:
            viewer.await_login_surface()

        self.assertEqual("navigation_timeout", raised.exception.code)
        self.assertEqual([], viewer.commands)

    def test_navigate_fails_when_landing_login_form_never_appears(self) -> None:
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
                {"login": False, "code": False},
            ]
        )

        with self.assertRaises(ViewerError) as raised:
            viewer.await_login_surface()

        self.assertEqual("navigation_timeout", raised.exception.code)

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

        viewer.await_login_surface()

        self.assertEqual(1, len(viewer.evaluate_calls))
        self.assertEqual([], viewer.commands)
        self.assertFalse(viewer.connection.closed)


DEFAULT_PRESENCE_EPOCH = "0123456789abcdef0123456789abcdef"


class VitreumBrowserBridgeTests(unittest.TestCase):
    def viewer_state(
        self,
        manager: VitreumBrowserViewerManager,
        profile_id: str,
        viewer_count: int,
        revision: int,
        *,
        epoch: str = DEFAULT_PRESENCE_EPOCH,
        projection_path: str | None = None,
    ) -> dict[str, object]:
        if projection_path is None:
            active = manager._sessions.get(profile_id)
            projection_path = (
                active.projection_path
                if active is not None
                else f"/vitreum-browser-projection/{'x' * 43}"
            )
        return manager.set_viewer_state(
            profile_id,
            viewer_count,
            revision=revision,
            epoch=epoch,
            projection_path=projection_path,
        )

    def assert_viewer_state(
        self,
        result: dict[str, object],
        *,
        count: int,
        active: bool,
        timer: bool,
        revision: int,
        epoch: str = DEFAULT_PRESENCE_EPOCH,
    ) -> None:
        self.assertEqual(
            {
                "applied": True,
                "active": active,
                "viewerCount": count,
                "timerActive": timer,
                "revision": revision,
                "epoch": epoch,
            },
            result,
        )

    def manager(
        self,
        cdp: FakeCdp,
        *,
        idle_timeout_seconds: float = 300.0,
    ):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        runtime = FakeRuntime(Path(temp.name))
        route = object()
        projection = FakeProjectionGateway(cdp)
        manager = VitreumBrowserViewerManager(
            runtime,
            route_factory=lambda: route,
            cdp_factory=lambda _port: cdp,
            projection_gateway=projection,
            idle_timeout_seconds=idle_timeout_seconds,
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

        state = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        self.assertEqual("reauth_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(2, len(runtimes))
        probe, runtime_a = runtimes
        self.assertEqual(0, len(probe.session.activations))
        self.assertEqual(
            [("tenant-a", routes[0], "about:blank")],
            runtime_a.session.activations,
        )
        self.assertEqual(1, cdp_a.ready_calls)
        self.assertEqual([(9222, "target-1")], projection.start_calls)
        self.assertEqual("/vitreum-browser-projection/test-lease", state["projectionPath"])
        self.assertEqual(
            [
                (
                    "/vitreum-browser-projection/test-lease",
                    "https://www.instagram.com/accounts/login/",
                )
            ],
            projection.navigate_calls,
        )
        self.assertEqual(1, len(projection.correlation_ids))
        self.assertRegex(projection.correlation_ids[0], r"^[0-9a-f]{32}$")

        second = manager.start(
            "tenant-b",
            "other_account",
            "platform-other",
            mode="mobile_second_login",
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
        manager, _runtime, _route, projection = self.manager(cdp)

        state = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        self.assertEqual(
            [
                (
                    "/vitreum-browser-projection/test-lease",
                    "https://www.instagram.com/accounts/login/",
                )
            ],
            projection.navigate_calls,
        )
        self.assertEqual("https://www.instagram.com/accounts/login/", cdp.current_url())
        self.assertEqual("reauth_required", state["state"])

    def test_authenticated_current_user_closes_browser_after_checkpointing_session(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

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
            "tenant-a", "@expected.account", "28416625661330921",
            mode="mobile_second_login",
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

        first = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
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
            mode="mobile_second_login",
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

        restored = restarted_manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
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

        state = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        self.assertEqual("wrong_account", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertEqual(1, cdp.clear_calls)
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

    def test_dom_username_alone_cannot_authenticate_without_authenticated_current_user(self) -> None:
        cdp = FakeCdp(session=True, username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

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

        state = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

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

        state = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        self.assertEqual("challenge_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(0, projection.stop_calls)
        self.assertEqual(0, runtime.stop_calls)
        self.assertEqual(0, cdp.clear_calls)

    def test_visible_verification_challenge_is_classified_without_challenge_url(self) -> None:
        cdp = FakeCdp(challenge=True)
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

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
                mode="mobile_second_login",
            )
            manager.stop("tenant-a")

        events = [json.loads(line) for line in output.getvalue().splitlines() if line.strip()]
        names = [entry["event"] for entry in events]
        self.assertEqual(
            [
                "browser.activation.start",
                "browser.device_profile.derived",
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
        navigation = next(entry for entry in events if entry["event"] == "browser.navigation.completed")
        self.assertTrue(navigation["loginFormVisible"])
        self.assertNotIn("Expected.Account", output.getvalue())
        self.assertNotIn("platform-secret-id", output.getvalue())
        self.assertNotIn("instagram.com", output.getvalue())

    def test_stop_closes_viewer_and_releases_browser_for_unverified_session(self) -> None:
        cdp = FakeCdp()
        manager, runtime, route, projection = self.manager(cdp)
        manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        state = manager.stop("tenant-a")

        self.assertEqual("closed", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

        reopened = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        self.assertEqual("viewer_active", reopened["state"])
        self.assertEqual(route, runtime.session.activations[1][1])
        self.assertEqual(1, runtime.stop_calls)
        self.assertEqual(2, len(projection.start_calls))

    def test_verified_identity_closes_browser_and_reuses_session_without_launch(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)
        started = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        self.assertEqual("authenticated", started["state"])
        self.assertFalse(started["viewerActive"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

        restarted = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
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
        started = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        self.assertEqual("authenticated", started["state"])
        profile_dir = runtime.controller.profile_dir("tenant-a")
        marker = runtime.controller.auth_marker_path("tenant-a")
        legacy_marker = profile_dir / ".vitreum-browser-auth.json"
        self.assertTrue(marker.is_file())
        self.assertFalse(legacy_marker.exists())
        activations_before = len(runtime.session.activations)

        disconnected = manager.disconnect("tenant-a", "platform-expected")

        self.assertEqual("not_started", disconnected["state"])
        self.assertFalse(disconnected["viewerActive"])
        self.assertTrue(disconnected["profileStored"])
        self.assertEqual(1, cdp.clear_calls)
        self.assertFalse(cdp.session)
        self.assertFalse(marker.exists())
        self.assertFalse(legacy_marker.exists())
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
        manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        disconnected = manager.disconnect("tenant-a", "platform-expected")

        self.assertEqual("not_started", disconnected["state"])
        self.assertFalse(disconnected["viewerActive"])
        self.assertTrue(disconnected["profileStored"])
        self.assertEqual(1, cdp.clear_calls)
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)

    def test_disconnect_keeps_profile_available_for_a_new_login(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        profile_dir = runtime.controller.profile_dir("tenant-a")
        manager.disconnect("tenant-a", "platform-expected")

        cdp.login_form = True
        cdp.authenticated_username = None
        restarted = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        self.assertEqual("reauth_required", restarted["state"])
        self.assertTrue(restarted["viewerActive"])
        self.assertTrue(restarted["profileStored"])
        self.assertTrue(profile_dir.is_dir())
        self.assertEqual("tenant-a", runtime.session.activations[-1][0])
        self.assertEqual(
            (
                "/vitreum-browser-projection/test-lease-2",
                "https://www.instagram.com/accounts/login/",
            ),
            projection.navigate_calls[-1],
        )
        self.assertTrue(restarted["viewerActive"])

    def test_disconnect_does_not_touch_a_mismatched_bound_profile(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        result = manager.disconnect("tenant-a", "platform-other")

        self.assertEqual("not_started", result["state"])
        self.assertEqual(0, cdp.clear_calls)
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        still_authenticated = manager.status("tenant-a", "platform-expected")
        self.assertEqual("authenticated", still_authenticated["state"])

    def test_start_without_viewer_starts_one_grace_timer_and_reuse_keeps_it(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, _route, projection = self.manager(cdp)
        started = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        active = manager._sessions["tenant-a"]
        timer = active.grace_timer
        self.assertIsNotNone(timer)
        self.assertEqual(0, active.viewer_count)

        reused = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        self.assertEqual(started["projectionPath"], reused["projectionPath"])
        self.assertIs(manager._sessions["tenant-a"].grace_timer, timer)
        manager.status("tenant-a", "platform-expected")
        self.assertIs(manager._sessions["tenant-a"].grace_timer, timer)

        two_viewers = self.viewer_state(manager, "tenant-a", 2, 1)
        self.assert_viewer_state(two_viewers, count=2, active=True, timer=False, revision=1)
        self.assertIsNone(manager._sessions["tenant-a"].grace_timer)

        one_viewer = self.viewer_state(manager, "tenant-a", 1, 2)
        self.assert_viewer_state(one_viewer, count=1, active=True, timer=False, revision=2)
        self.assertIsNone(manager._sessions["tenant-a"].grace_timer)

        no_viewers = self.viewer_state(manager, "tenant-a", 0, 3)
        self.assert_viewer_state(no_viewers, count=0, active=True, timer=True, revision=3)
        restarted_timer = manager._sessions["tenant-a"].grace_timer
        self.assertIsNotNone(restarted_timer)
        self.assertIsNot(restarted_timer, timer)

        duplicate = self.viewer_state(manager, "tenant-a", 0, 3)
        self.assert_viewer_state(duplicate, count=0, active=True, timer=True, revision=3)
        self.assertIs(manager._sessions["tenant-a"].grace_timer, restarted_timer)

        three_viewers = self.viewer_state(manager, "tenant-a", 3, 4)
        self.assert_viewer_state(three_viewers, count=3, active=True, timer=False, revision=4)
        self.assertIsNone(manager._sessions["tenant-a"].grace_timer)
        self.assertEqual(1, len(projection.start_calls))
        self.assertEqual(1, len(runtime.session.activations))
        self.assertEqual(0, runtime.stop_calls)
        self.assertEqual(0, projection.stop_calls)
        manager.shutdown()

    def test_grace_timeout_with_zero_viewers_stops_runtime_and_projection(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, _route, projection = self.manager(cdp, idle_timeout_seconds=0.05)
        started = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        self.assertTrue(started["viewerActive"])
        deadline = time.monotonic() + 2.0
        while time.monotonic() < deadline and manager._sessions.get("tenant-a") is not None:
            time.sleep(0.01)

        self.assertIsNone(manager._sessions.get("tenant-a"))
        self.assertEqual(1, runtime.stop_calls)
        self.assertEqual(1, projection.stop_calls)
        status = manager.status("tenant-a", "platform-expected")
        self.assertEqual("closed", status["state"])
        self.assertFalse(status["viewerActive"])
        inactive = self.viewer_state(manager, "tenant-a", 1, 1)
        self.assert_viewer_state(inactive, count=1, active=False, timer=False, revision=1)

    def test_viewer_count_keeps_session_alive_and_last_disconnect_restarts_grace(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, _route, projection = self.manager(cdp, idle_timeout_seconds=0.08)
        manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        self.viewer_state(manager, "tenant-a", 1, 1)
        time.sleep(0.14)
        self.assertIsNotNone(manager._sessions.get("tenant-a"))
        self.assertEqual(0, runtime.stop_calls)
        self.assertEqual(0, projection.stop_calls)

        self.viewer_state(manager, "tenant-a", 2, 2)
        self.viewer_state(manager, "tenant-a", 1, 3)
        self.assertIsNone(manager._sessions["tenant-a"].grace_timer)

        self.viewer_state(manager, "tenant-a", 0, 4)
        self.viewer_state(manager, "tenant-a", 1, 5)
        time.sleep(0.14)
        self.assertIsNotNone(manager._sessions.get("tenant-a"))
        self.assertEqual(0, runtime.stop_calls)

        self.viewer_state(manager, "tenant-a", 0, 6)
        deadline = time.monotonic() + 2.0
        while time.monotonic() < deadline and manager._sessions.get("tenant-a") is not None:
            time.sleep(0.01)
        self.assertIsNone(manager._sessions.get("tenant-a"))
        self.assertEqual(1, runtime.stop_calls)
        self.assertEqual(1, projection.stop_calls)

    def test_challenge_stays_alive_while_viewer_connected_then_expires_after_disconnect(self) -> None:
        cdp = FakeCdp(login_form=True, challenge=True)
        manager, runtime, _route, projection = self.manager(cdp, idle_timeout_seconds=0.05)
        started = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        self.assertEqual("challenge_required", started["state"])

        self.viewer_state(manager, "tenant-a", 1, 1)
        time.sleep(0.12)
        self.assertIsNotNone(manager._sessions.get("tenant-a"))
        self.assertEqual(0, runtime.stop_calls)
        self.assertEqual(0, projection.stop_calls)
        self.assertEqual(started["projectionPath"], manager._sessions["tenant-a"].projection_path)

        self.viewer_state(manager, "tenant-a", 0, 2)
        deadline = time.monotonic() + 2.0
        while time.monotonic() < deadline and manager._sessions.get("tenant-a") is not None:
            time.sleep(0.01)
        self.assertIsNone(manager._sessions.get("tenant-a"))
        self.assertEqual(1, runtime.stop_calls)
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual("closed", manager.status("tenant-a", "platform-expected")["state"])
        self.assertEqual(1, len(projection.start_calls))
        self.assertEqual(1, len(runtime.session.activations))

    def test_explicit_stop_and_disconnect_cancel_grace_timer_immediately(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        timer = manager._sessions["tenant-a"].grace_timer
        self.assertIsNotNone(timer)

        stopped = manager.stop("tenant-a")

        self.assertEqual("closed", stopped["state"])
        self.assertTrue(timer.finished.is_set())
        self.assertIsNone(manager._sessions.get("tenant-a"))
        self.assertEqual(1, runtime.stop_calls)
        self.assertEqual(1, projection.stop_calls)

        manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        disconnect_timer = manager._sessions["tenant-a"].grace_timer
        self.assertIsNotNone(disconnect_timer)

        disconnected = manager.disconnect("tenant-a", "platform-expected")

        self.assertEqual("not_started", disconnected["state"])
        self.assertTrue(disconnect_timer.finished.is_set())
        self.assertIsNone(manager._sessions.get("tenant-a"))
        self.assertEqual(2, runtime.stop_calls)
        self.assertEqual(2, projection.stop_calls)

    def test_viewer_state_rejects_stale_epoch_revision_projection_and_conflicts(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, _route, projection = self.manager(cdp)
        started = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        projection_path = str(started["projectionPath"])
        other_epoch = "fedcba9876543210fedcba9876543210"
        current = self.viewer_state(manager, "tenant-a", 1, 2, projection_path=projection_path)
        self.assert_viewer_state(current, count=1, active=True, timer=False, revision=2)

        with self.assertRaises(ViewerError) as raised:
            self.viewer_state(manager, "tenant-a", 0, 1, projection_path=projection_path)
        self.assertEqual(("stale_viewer_state", 409), (raised.exception.code, raised.exception.status))

        with self.assertRaises(ViewerError) as raised:
            self.viewer_state(manager, "tenant-a", 0, 2, projection_path=projection_path)
        self.assertEqual(("conflicting_viewer_state", 409), (raised.exception.code, raised.exception.status))

        with self.assertRaises(ViewerError) as raised:
            self.viewer_state(manager, "tenant-a", 2, 3, epoch=other_epoch, projection_path=projection_path)
        self.assertEqual(("stale_viewer_state", 409), (raised.exception.code, raised.exception.status))

        with self.assertRaises(ViewerError) as raised:
            self.viewer_state(
                manager,
                "tenant-a",
                2,
                3,
                projection_path=f"/vitreum-browser-projection/{'y' * 43}",
            )
        self.assertEqual(("stale_projection_state", 409), (raised.exception.code, raised.exception.status))

        active = manager._sessions["tenant-a"]
        self.assertEqual(1, active.viewer_count)
        self.assertEqual(2, active.presence_revision)
        self.assertIsNone(active.grace_timer)
        self.assertEqual(0, runtime.stop_calls)
        self.assertEqual(0, projection.stop_calls)
        manager.shutdown()

    def test_viewer_state_rejects_invalid_fields_without_touching_viewer(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, _route, projection = self.manager(cdp)
        started = manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )
        projection_path = str(started["projectionPath"])

        for invalid in (-1, True, False, "1", None, 1.5):
            with self.assertRaises(ViewerError) as raised:
                manager.set_viewer_state(
                    "tenant-a",
                    invalid,  # type: ignore[arg-type]
                    revision=1,
                    epoch=DEFAULT_PRESENCE_EPOCH,
                    projection_path=projection_path,
                )
            self.assertEqual("viewer_state_invalid", raised.exception.code)
            self.assertEqual(400, raised.exception.status)
        for invalid_revision in (0, -1, True, False, "1", None, 1.5):
            with self.assertRaises(ViewerError) as raised:
                manager.set_viewer_state(
                    "tenant-a",
                    0,
                    revision=invalid_revision,  # type: ignore[arg-type]
                    epoch=DEFAULT_PRESENCE_EPOCH,
                    projection_path=projection_path,
                )
            self.assertEqual("viewer_state_invalid", raised.exception.code)
            self.assertEqual(400, raised.exception.status)
        for invalid_epoch in ("", "short", "g" * 32, "0" * 12, None, 123):
            with self.assertRaises(ViewerError) as raised:
                manager.set_viewer_state(
                    "tenant-a",
                    0,
                    revision=1,
                    epoch=invalid_epoch,  # type: ignore[arg-type]
                    projection_path=projection_path,
                )
            self.assertEqual("viewer_state_invalid", raised.exception.code)
            self.assertEqual(400, raised.exception.status)
        for invalid_path in ("", "/elsewhere", "/vitreum-browser-projection/" + "a" * 300, None):
            with self.assertRaises(ViewerError) as raised:
                manager.set_viewer_state(
                    "tenant-a",
                    0,
                    revision=1,
                    epoch=DEFAULT_PRESENCE_EPOCH,
                    projection_path=invalid_path,  # type: ignore[arg-type]
                )
            self.assertEqual("viewer_state_invalid", raised.exception.code)
            self.assertEqual(400, raised.exception.status)
        with self.assertRaises(ViewerError) as raised:
            manager.set_viewer_state(
                "",
                0,
                revision=1,
                epoch=DEFAULT_PRESENCE_EPOCH,
                projection_path=projection_path,
            )
        self.assertEqual("viewer_state_invalid", raised.exception.code)

        self.assertEqual(0, runtime.stop_calls)
        self.assertEqual(0, projection.stop_calls)
        self.assertIsNotNone(manager._sessions["tenant-a"].grace_timer)
        manager.shutdown()

    def test_shutdown_releases_active_runtime_once(self) -> None:
        cdp = FakeCdp()
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
            mode="mobile_second_login",
        )

        manager.shutdown()
        manager.shutdown()

        self.assertFalse(runtime.session.active)
        self.assertEqual(1, runtime.stop_calls)


if __name__ == "__main__":
    unittest.main()
