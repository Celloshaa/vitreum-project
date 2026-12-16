from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path

import pytest
from cryptography.fernet import Fernet


from vitreum.browser import (
    BrowserControlError,
    ChromeController,
    ChromeLaunchRequest,
    NativeChromeBackend,
    ProxyBinding,
    PortableProfileStore,
)
from vitreum.browser.controller import (
    _configure_profile_network_preferences,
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
    assert args[2] == "--force-webrtc-ip-handling-policy=disable_non_proxied_udp"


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
    assert "--force-webrtc-ip-handling-policy=disable_non_proxied_udp" in command
    assert "--window-size=1365,855" in command
    assert command[-1] == "https://example.com/"


def test_native_backend_direct_launch_does_not_force_proxy_webrtc_policy(tmp_path: Path) -> None:
    backend = NativeChromeBackend("/opt/google/chrome")
    request = ChromeLaunchRequest(
        profile_id="customer-direct",
        user_data_dir=tmp_path / "customer-direct",
        debugging_port=9333,
        proxy=None,
        start_url="https://example.com/",
    )

    command = backend.command(request)

    assert "--force-webrtc-ip-handling-policy=disable_non_proxied_udp" not in command


def test_profile_network_preferences_follow_proxy_binding_and_preserve_other_values(
    tmp_path: Path,
) -> None:
    user_data_dir = tmp_path / "customer-a"
    preferences = user_data_dir / "Default" / "Preferences"
    preferences.parent.mkdir(parents=True)
    preferences.write_text(
        json.dumps({"profile": {"marker": "keep"}, "webrtc": {"other": "keep"}}),
        encoding="utf-8",
    )

    _configure_profile_network_preferences(user_data_dir, proxied=True)
    proxied = json.loads(preferences.read_text(encoding="utf-8"))
    assert proxied["webrtc"]["ip_handling_policy"] == "disable_non_proxied_udp"
    assert proxied["webrtc"]["other"] == "keep"
    assert proxied["profile"]["marker"] == "keep"

    _configure_profile_network_preferences(user_data_dir, proxied=False)
    direct = json.loads(preferences.read_text(encoding="utf-8"))
    assert direct["webrtc"] == {"other": "keep"}
    assert direct["profile"]["marker"] == "keep"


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



def test_portable_profile_store_encrypts_restores_and_excludes_transient_files(
    tmp_path: Path,
) -> None:
    key = Fernet.generate_key()
    store = PortableProfileStore(tmp_path / "artifacts-a", key=key)
    source = tmp_path / "source"
    cookies = source / "Default" / "Cookies"
    cookies.parent.mkdir(parents=True)
    cookies.write_text("portable-session-marker", encoding="utf-8")
    local = source / "Default" / "Local Storage" / "leveldb" / "000001.log"
    local.parent.mkdir(parents=True)
    local.write_text("local-state-marker", encoding="utf-8")
    cache = source / "Default" / "Cache" / "cache.bin"
    cache.parent.mkdir(parents=True)
    cache.write_text("transient-cache", encoding="utf-8")
    (source / "SingletonLock").write_text("lock", encoding="utf-8")

    artifact = store.checkpoint("tenant-a", source)

    sealed = artifact.read_bytes()
    assert b"portable-session-marker" not in sealed
    assert b"local-state-marker" not in sealed

    server_b_artifacts = tmp_path / "artifacts-b"
    second = PortableProfileStore(server_b_artifacts, key=key)
    second.artifact_path("tenant-a").write_bytes(sealed)
    restored = tmp_path / "clean-target" / "profile"

    assert second.restore("tenant-a", restored) is True
    assert (restored / "Default" / "Cookies").read_text(encoding="utf-8") == "portable-session-marker"
    assert (restored / "Default" / "Local Storage" / "leveldb" / "000001.log").read_text(encoding="utf-8") == "local-state-marker"
    assert not (restored / "Default" / "Cache" / "cache.bin").exists()
    assert not (restored / "SingletonLock").exists()


def test_controller_restores_portable_profile_on_clean_target_and_checkpoints_on_stop(
    tmp_path: Path,
) -> None:
    key = Fernet.generate_key()
    first_store = PortableProfileStore(tmp_path / "server-a-artifacts", key=key)
    source = tmp_path / "server-a-profile"
    marker = source / "Default" / "Local Storage" / "leveldb" / "marker.log"
    marker.parent.mkdir(parents=True)
    marker.write_text("before-migration", encoding="utf-8")
    first_artifact = first_store.checkpoint("tenant-a", source)

    second_store = PortableProfileStore(tmp_path / "server-b-artifacts", key=key)
    second_store.artifact_path("tenant-a").write_bytes(first_artifact.read_bytes())
    backend = FakeBackend()
    controller = ChromeController(
        tmp_path / "server-b-profiles",
        backend,
        profile_store=second_store,
    )

    state = controller.activate("tenant-a")
    restored_marker = state.user_data_dir / "Default" / "Local Storage" / "leveldb" / "marker.log"
    assert restored_marker.read_text(encoding="utf-8") == "before-migration"
    assert controller.profile_exists("tenant-a") is True

    restored_marker.write_text("after-migration", encoding="utf-8")
    controller.stop()

    clean_restore = tmp_path / "server-c-profile"
    assert second_store.restore("tenant-a", clean_restore) is True
    assert (
        clean_restore / "Default" / "Local Storage" / "leveldb" / "marker.log"
    ).read_text(encoding="utf-8") == "after-migration"
    assert controller.state() is None

def test_workers_exclude_other_writers_and_restore_the_latest_checkpoint(tmp_path: Path) -> None:
    key = Fernet.generate_key()
    shared = tmp_path / "shared"
    first_backend = FakeBackend()
    first = ChromeController(tmp_path / "worker-a", first_backend, profile_store=PortableProfileStore(shared, key=key))
    second = ChromeController(tmp_path / "worker-b", FakeBackend(), profile_store=PortableProfileStore(shared, key=key))

    relative_marker = Path("Default") / "Cookies"
    first_marker = first.activate("tenant-a").user_data_dir / relative_marker
    first_marker.parent.mkdir()
    first_marker.write_text("first checkpoint", encoding="utf-8")
    with pytest.raises(BrowserControlError, match="failed to activate"):
        second.activate("tenant-a")
    first.stop()

    second_marker = second.activate("tenant-a").user_data_dir / relative_marker
    assert second_marker.read_text(encoding="utf-8") == "first checkpoint"
    second_marker.write_text("second checkpoint", encoding="utf-8")
    second.stop()

    first.activate("tenant-a")
    assert first_marker.read_text(encoding="utf-8") == "second checkpoint"
    first_marker.write_text("interrupted state", encoding="utf-8")
    first_backend.handles[-1].alive = False
    assert first.state() is None
    second.activate("tenant-a")
    assert second_marker.read_text(encoding="utf-8") == "second checkpoint"
    second.stop()


def test_checkpoint_active_snapshots_live_profile_without_stopping_runtime(tmp_path: Path) -> None:
    key = Fernet.generate_key()
    store = PortableProfileStore(tmp_path / "artifacts", key=key)
    backend = FakeBackend()
    controller = ChromeController(tmp_path / "profiles", backend, profile_store=store)

    state = controller.activate("tenant-a")
    marker = state.user_data_dir / "Default" / "Cookies"
    marker.parent.mkdir()
    marker.write_text("live-session", encoding="utf-8")

    assert controller.checkpoint_active("tenant-a") is True
    assert controller.checkpoint_active("other-profile") is False
    assert controller.state() is not None

    restored = tmp_path / "clean-target" / "profile"
    assert store.restore("tenant-a", restored) is True
    assert (restored / "Default" / "Cookies").read_text(encoding="utf-8") == "live-session"


def test_profile_id_cannot_escape_profile_root(tmp_path: Path) -> None:
    controller = ChromeController(tmp_path / "profiles", FakeBackend())

    try:
        controller.activate("../outside")
    except ValueError as exc:
        assert "profile_id" in str(exc)
    else:
        raise AssertionError("unsafe profile_id escaped the profile root")
