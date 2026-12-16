from __future__ import annotations

import os
import shutil
import sys
from pathlib import Path
from typing import Mapping, Sequence

from .controller import ChromeController, NativeChromeBackend
from .session import AdvancedBrowserSession
from .profile_store import PortableProfileStore


_DEFAULT_BROWSER_EXECUTABLES = (
    "google-chrome-stable",
    "google-chrome",
    "chromium",
    "chromium-browser",
    "chrome",
)


class VitreumBrowserRuntimeError(RuntimeError):
    """Raised when the dedicated Vitreum Browser runtime cannot be configured."""


def resolve_chromium_executable(
    executable: str | Path | None = None,
    *,
    environment: Mapping[str, str] | None = None,
) -> Path:
    """Resolve the normal Chromium-compatible executable used by Vitreum.

    An explicit argument wins, followed by VITREUM_CHROME_EXECUTABLE, then the
    standard Chrome/Chromium executable names available on PATH. The exact
    distribution remains replaceable behind the existing RuntimeBackend
    boundary.
    """

    env = os.environ if environment is None else environment
    configured = str(executable).strip() if executable is not None else ""
    if not configured:
        configured = env.get("VITREUM_CHROME_EXECUTABLE", "").strip()

    if configured:
        path = Path(configured).expanduser()
        if path.is_file():
            return path.resolve()
        raise VitreumBrowserRuntimeError(
            f"configured Chromium-compatible executable does not exist: {path}"
        )

    for command in _DEFAULT_BROWSER_EXECUTABLES:
        found = shutil.which(command)
        if found:
            return Path(found).resolve()

    raise VitreumBrowserRuntimeError(
        "no Chromium-compatible browser executable was found; "
        "set VITREUM_CHROME_EXECUTABLE"
    )


class VitreumBrowserRuntime:
    """One managed dedicated browser runtime slot for Advanced sessions.

    The runtime owns one normal Chromium-compatible process backend, one
    ChromeController and one AdvancedBrowserSession. Customer continuity lives
    in durable profile directories under profiles_root. Switching customers
    reuses the single logical runtime slot while preserving inactive profiles.
    """

    def __init__(
        self,
        profiles_root: str | Path,
        *,
        executable: str | Path | None = None,
        command_prefix: Sequence[str] = (),
        extra_args: Sequence[str] = (),
        environment: Mapping[str, str] | None = None,
        profile_artifacts_root: str | Path | None = None,
        profile_key: str | bytes | None = None,
    ) -> None:
        browser_executable = resolve_chromium_executable(
            executable,
            environment=environment,
        )
        backend_extra_args = [str(value) for value in extra_args]
        if os.name != "nt" and "--ignore-gpu-blocklist" not in backend_extra_args:
            backend_extra_args.insert(0, "--ignore-gpu-blocklist")
        if sys.platform.startswith("linux"):
            # Chrome's own Ozone headless backend keeps the normal Chrome binary,
            # sandbox and client identity without Xvfb, X11, or --headless mode.
            for platform_arg in (
                "--ozone-platform=headless",
                "--ozone-override-screen-size=1440,900",
                "--window-size=1365,855",
                "--window-position=0,0",
            ):
                option, _, _ = platform_arg.partition("=")
                if not any(value.startswith(f"{option}=") for value in backend_extra_args):
                    backend_extra_args.append(platform_arg)
        backend_environment = dict(environment) if environment is not None else None
        self.backend = NativeChromeBackend(
            browser_executable,
            command_prefix=command_prefix,
            extra_args=backend_extra_args,
            environment=backend_environment,
        )
        profile_store = (
            PortableProfileStore(profile_artifacts_root, key=profile_key)
            if profile_artifacts_root is not None
            else None
        )
        self.controller = ChromeController(
            profiles_root,
            self.backend,
            profile_store=profile_store,
        )
        self.session = AdvancedBrowserSession(self.controller)

    @property
    def profiles_root(self) -> Path:
        return self.controller.profiles_root

    def stop(self) -> None:
        self.session.stop()
