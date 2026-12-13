from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace

ROOT = Path(__file__).resolve().parents[2]
POC = ROOT / "poc" / "instagram_connection"
sys.path.insert(0, str(POC))

from advanced_browser_bridge import (  # noqa: E402
    AdvancedBrowserViewerManager,
    InputRequest,
    ViewerError,
)


class FakeController:
    def __init__(self, root: Path) -> None:
        self.root = root

    def profile_dir(self, profile_id: str) -> Path:
        path = self.root / profile_id
        path.mkdir(parents=True, exist_ok=True)
        return path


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
        self.stop_calls = 0

    def start(self, debugging_port: int, target_id: str) -> str:
        self.start_calls.append((debugging_port, target_id))
        return "/advanced-projection/test-lease"

    def stop(self) -> None:
        self.stop_calls += 1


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
        self.prepare_calls = 0
        self.clear_calls = 0
        self.inputs: list[dict[str, object]] = []

    def wait_ready(self) -> None:
        self.ready_calls += 1

    def navigate(self, url: str) -> None:
        self.navigate_calls.append(url)
        self.url = self.navigate_result_url or url

    def prepare_mobile_view(self) -> None:
        self.prepare_calls += 1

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
        if not self.authenticated_username:
            return None
        return {
            "instagramUserId": "private-instagram-pk",
            "username": self.authenticated_username,
            "metaUserId": "platform-expected",
        }

    def clear_instagram_auth(self) -> None:
        self.clear_calls += 1

    def capture_frame(self) -> bytes:
        return b"jpeg-frame"

    def stream_frames(self):
        yield b"stream-frame"

    def dispatch_input(self, event: dict[str, object]) -> None:
        self.inputs.append(dict(event))


class AdvancedBrowserBridgeTests(unittest.TestCase):
    def manager(self, cdp: FakeCdp):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        runtime = FakeRuntime(Path(temp.name))
        route = object()
        projection = FakeProjectionGateway()
        manager = AdvancedBrowserViewerManager(
            runtime,
            route_factory=lambda: route,
            cdp_factory=lambda _port: cdp,
            projection_gateway=projection,
        )
        return manager, runtime, route, projection

    def test_start_uses_same_runtime_slot_and_real_instagram_url(self) -> None:
        cdp = FakeCdp(login_form=True)
        manager, runtime, route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected")

        self.assertEqual("reauth_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(
            [("tenant-a", route, "about:blank")],
            runtime.session.activations,
        )
        self.assertEqual(1, cdp.ready_calls)
        self.assertEqual(1, cdp.prepare_calls)
        self.assertEqual([(9222, "target-1")], projection.start_calls)
        self.assertEqual("/advanced-projection/test-lease", state["projectionPath"])
        self.assertEqual(["https://www.instagram.com/"], cdp.navigate_calls)

        with self.assertRaises(ViewerError) as exc:
            manager.start("tenant-b", "other_account", "platform-other")

        self.assertEqual("runtime_busy", exc.exception.code)
        self.assertEqual(1, len(runtime.session.activations))

    def test_start_normalizes_restored_oauth_tab_to_instagram_root(self) -> None:
        cdp = FakeCdp(
            url=(
                "https://www.instagram.com/accounts/login/?next="
                "%2Foauth%2Fauthorize%2Fthird_party%2F%3Fredirect_uri%3Dhttps%253A%252F%252Fzernio.com%252Fcallback"
            ),
            login_form=True,
        )
        manager, _runtime, _route, _projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected")

        self.assertEqual(["https://www.instagram.com/"], cdp.navigate_calls)
        self.assertEqual("https://www.instagram.com/", cdp.current_url())
        self.assertEqual("reauth_required", state["state"])

    def test_authenticated_current_user_closes_viewer_even_without_profile_anchor(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected")

        self.assertEqual("authenticated", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertTrue(state["profileStored"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

    def test_correct_identity_persists_profile_and_releases_runtime(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="Expected.Account", username="Expected.Account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "@expected.account", "platform-expected")

        self.assertEqual("authenticated", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertTrue(state["profileStored"])
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)
        self.assertFalse(runtime.session.active)

    def test_verified_identity_survives_manager_restart_and_stays_account_bound(self) -> None:
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)

        first_cdp = FakeCdp(session=True, authenticated_username="expected_account")
        first_runtime = FakeRuntime(root)
        first_projection = FakeProjectionGateway()
        first_manager = AdvancedBrowserViewerManager(
            first_runtime,
            route_factory=object,
            cdp_factory=lambda _port: first_cdp,
            projection_gateway=first_projection,
        )

        authenticated = first_manager.start(
            "tenant-a",
            "expected_account",
            "platform-expected",
        )
        self.assertEqual("authenticated", authenticated["state"])

        restarted_runtime = FakeRuntime(root)
        restarted_projection = FakeProjectionGateway()
        restarted_manager = AdvancedBrowserViewerManager(
            restarted_runtime,
            route_factory=object,
            cdp_factory=lambda _port: FakeCdp(session=True, authenticated_username="expected_account"),
            projection_gateway=restarted_projection,
        )

        restored = restarted_manager.start("tenant-a", "expected_account", "platform-expected")
        self.assertEqual("authenticated", restored["state"])
        self.assertFalse(restored["viewerActive"])
        self.assertTrue(restored["profileStored"])
        self.assertEqual(1, len(restarted_runtime.session.activations))
        self.assertEqual(1, len(restarted_projection.start_calls))

        changed_account = restarted_manager.status("tenant-a", "platform-other")
        self.assertEqual("not_started", changed_account["state"])
        self.assertFalse(changed_account["viewerActive"])

    def test_wrong_identity_fails_closed_clears_auth_and_releases_runtime(self) -> None:
        cdp = FakeCdp(session=True, authenticated_username="wrong_account", username="wrong_account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected")

        self.assertEqual("wrong_account", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertEqual(1, cdp.clear_calls)
        self.assertEqual(1, projection.stop_calls)
        self.assertEqual(1, runtime.stop_calls)

    def test_dom_username_alone_cannot_authenticate_without_authenticated_current_user(self) -> None:
        cdp = FakeCdp(session=True, username="expected_account")
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected")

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

        state = manager.start("tenant-a", "expected_account", "platform-expected")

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

        state = manager.start("tenant-a", "expected_account", "platform-expected")

        self.assertEqual("challenge_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(0, projection.stop_calls)
        self.assertEqual(0, runtime.stop_calls)
        self.assertEqual(0, cdp.clear_calls)

    def test_visible_verification_challenge_is_classified_without_challenge_url(self) -> None:
        cdp = FakeCdp(challenge=True)
        manager, runtime, _route, projection = self.manager(cdp)

        state = manager.start("tenant-a", "expected_account", "platform-expected")

        self.assertEqual("challenge_required", state["state"])
        self.assertTrue(state["viewerActive"])
        self.assertEqual(0, projection.stop_calls)
        self.assertEqual(0, runtime.stop_calls)
    def test_frame_and_low_level_input_do_not_create_credential_contract(self) -> None:
        cdp = FakeCdp()
        manager, _runtime, _route, _projection = self.manager(cdp)
        manager.start("tenant-a", "expected_account", "platform-expected")

        self.assertEqual(b"jpeg-frame", manager.frame("tenant-a"))
        streamed = next(manager.stream("tenant-a"))
        self.assertIn(b"Content-Type: image/jpeg", streamed)
        self.assertIn(b"stream-frame", streamed)
        state = manager.input(
            "tenant-a",
            {
                "kind": "key",
                "phase": "down",
                "key": "a",
                "code": "KeyA",
                "text": "a",
                "modifiers": 0,
            },
        )

        self.assertEqual("viewer_active", state["state"])
        self.assertEqual("key", cdp.inputs[-1]["kind"])
        self.assertNotIn("username", InputRequest.model_fields)
        self.assertNotIn("password", InputRequest.model_fields)
        self.assertNotIn("otp", InputRequest.model_fields)
        self.assertNotIn("challenge", InputRequest.model_fields)

    def test_stop_releases_the_active_runtime(self) -> None:
        cdp = FakeCdp()
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start("tenant-a", "expected_account", "platform-expected")

        state = manager.stop("tenant-a")

        self.assertEqual("closed", state["state"])
        self.assertFalse(state["viewerActive"])
        self.assertEqual(1, runtime.stop_calls)

    def test_shutdown_releases_active_runtime_once(self) -> None:
        cdp = FakeCdp()
        manager, runtime, _route, projection = self.manager(cdp)
        manager.start("tenant-a", "expected_account", "platform-expected")

        manager.shutdown()
        manager.shutdown()

        self.assertFalse(runtime.session.active)
        self.assertEqual(1, runtime.stop_calls)


if __name__ == "__main__":
    unittest.main()
