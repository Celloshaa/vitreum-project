from __future__ import annotations

from pathlib import Path

import pytest

import vitreum.browser.runtime as runtime_module
from vitreum.browser import (
    ChromeLaunchRequest,
    VitreumBrowserRuntime,
    VitreumBrowserRuntimeError,
    resolve_chromium_executable,
)


def _fake_browser(tmp_path: Path, name: str = "chromium") -> Path:
    executable = tmp_path / name
    executable.write_text("")
    return executable


def test_resolve_chromium_executable_prefers_explicit_path(tmp_path: Path) -> None:
    executable = _fake_browser(tmp_path)

    resolved = resolve_chromium_executable(executable)

    assert resolved == executable.resolve()


def test_resolve_chromium_executable_uses_vitreum_environment_override(tmp_path: Path) -> None:
    executable = _fake_browser(tmp_path, "chrome")
    environment = {"VITREUM_CHROME_EXECUTABLE": str(executable)}

    resolved = resolve_chromium_executable(environment=environment)

    assert resolved == executable.resolve()


def test_resolve_chromium_executable_falls_back_to_standard_browser_names(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    executable = _fake_browser(tmp_path, "google-chrome-stable")
    checked: list[str] = []

    def fake_which(command: str) -> str | None:
        checked.append(command)
        return str(executable) if command == "google-chrome-stable" else None

    monkeypatch.setattr(runtime_module.shutil, "which", fake_which)

    resolved = resolve_chromium_executable(environment={})

    assert resolved == executable.resolve()
    assert checked == ["google-chrome-stable"]


def test_resolve_chromium_executable_rejects_missing_configured_path(tmp_path: Path) -> None:
    missing = tmp_path / "missing-chromium"

    with pytest.raises(VitreumBrowserRuntimeError, match="does not exist"):
        resolve_chromium_executable(missing)


def test_runtime_owns_one_controller_session_chain_and_durable_profile_root(
    tmp_path: Path,
) -> None:
    executable = _fake_browser(tmp_path)
    profiles_root = tmp_path / "profiles"

    runtime = VitreumBrowserRuntime(profiles_root, executable=executable)

    assert runtime.profiles_root == profiles_root
    assert runtime.controller.backend is runtime.backend
    assert runtime.session.controller is runtime.controller
    assert runtime.controller.profile_dir("customer-a") == profiles_root / "customer-a"
    assert runtime.controller.profile_dir("customer-b") == profiles_root / "customer-b"
    assert runtime.controller.profile_dir("customer-a") != runtime.controller.profile_dir(
        "customer-b"
    )


def test_runtime_defaults_to_ordinary_chromium_command_without_evasion_flags(
    tmp_path: Path,
) -> None:
    executable = _fake_browser(tmp_path)
    runtime = VitreumBrowserRuntime(tmp_path / "profiles", executable=executable)
    request = ChromeLaunchRequest(
        profile_id="customer-a",
        user_data_dir=runtime.controller.profile_dir("customer-a"),
        debugging_port=9222,
    )

    command = runtime.backend.command(request)

    assert command[0] == str(executable.resolve())
    assert f"--user-data-dir={tmp_path / 'profiles' / 'customer-a'}" in command
    assert "--profile-directory=Default" in command
    assert "--remote-debugging-address=127.0.0.1" in command
    assert "--remote-debugging-port=9222" in command
    if runtime_module.os.name != "nt":
        assert "--ignore-gpu-blocklist" in command
    if runtime_module.sys.platform.startswith("linux"):
        assert "--ozone-platform=headless" in command
        assert "--ozone-override-screen-size=1440,900" in command
        assert "--window-size=1365,855" in command
        assert "--window-position=0,0" in command
        assert not any(
            argument == "--headless" or argument.startswith("--headless=")
            for argument in command
        )
    assert not any(
        marker in argument.lower()
        for argument in command
        for marker in ("stealth", "fingerprint", "anti-detect", "captcha", "--no-sandbox")
    )
