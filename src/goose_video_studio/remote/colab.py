"""Official Colab CLI controller for the Video Studio product runtime."""

from __future__ import annotations

import json
import subprocess
import threading
from collections.abc import Sequence
from pathlib import Path
from typing import Any

from goose_video_studio import config
from goose_video_studio.errors import ExternalToolFailed, ModelOutputInvalid, ProviderUnavailable

RESULT_PREFIX = "GVS_RESULT="
# The CLI requires a finite float and its default is only 30 seconds. Use the
# platform's largest supported threading wait so this client-side budget cannot
# become an independent product limit before provider/session termination.
_EXECUTION_WAIT_TIMEOUT = str(threading.TIMEOUT_MAX)


class ColabController:
    """Direct controller for the single named Video Studio Colab session."""

    def __init__(
        self,
        *,
        cli: str = "colab",
        session: str = config.VIDEO_GPU_SESSION,
        gpu: str = "T4",
    ) -> None:
        self.cli = cli
        self.session = session
        self.gpu = gpu
        self._session_ready = False

    def _run(
        self,
        args: Sequence[str],
        *,
        input_text: str | None = None,
        check: bool = True,
    ) -> subprocess.CompletedProcess[str]:
        command = [self.cli, *args]
        try:
            completed = subprocess.run(
                command,
                input=input_text,
                capture_output=True,
                text=True,
                check=False,
            )
        except FileNotFoundError as exc:
            raise ExternalToolFailed(
                "official Colab CLI executable 'colab' is required but was not found"
            ) from exc
        if check and completed.returncode != 0:
            detail = completed.stderr.strip() or completed.stdout.strip() or "Colab CLI failed"
            raise ExternalToolFailed(detail)
        return completed

    def _session_exists(self) -> bool:
        status = self._run(["status", "-s", self.session], check=False)
        missing = f"Session '{self.session}' not found."
        output = f"{status.stdout}\n{status.stderr}"
        return status.returncode == 0 and missing not in output

    def ensure_session(self) -> None:
        if self._session_ready:
            return

        if self._session_exists():
            self._session_ready = True
            return

        allocation = self._run(
            ["new", "-s", self.session, "--gpu", self.gpu],
            check=False,
        )
        if allocation.returncode != 0:
            detail = (
                allocation.stderr.strip()
                or allocation.stdout.strip()
                or f"Colab could not allocate {self.gpu}"
            )
            raise ProviderUnavailable(detail)
        self._session_ready = True

    def _session_command(
        self,
        args: Sequence[str],
        *,
        input_text: str | None = None,
    ) -> subprocess.CompletedProcess[str]:
        self.ensure_session()
        completed = self._run(args, input_text=input_text, check=False)
        if completed.returncode == 0:
            return completed

        detail = completed.stderr.strip() or completed.stdout.strip() or "Colab CLI failed"
        if not self._session_exists():
            self._session_ready = False
            raise ProviderUnavailable(detail)
        raise ExternalToolFailed(detail)

    def exec(self, source: str) -> subprocess.CompletedProcess[str]:
        return self._session_command(
            [
                "exec",
                "-s",
                self.session,
                "--timeout",
                _EXECUTION_WAIT_TIMEOUT,
            ],
            input_text=source,
        )

    def exec_file(self, path: str | Path) -> subprocess.CompletedProcess[str]:
        local_path = Path(path)
        if not local_path.is_file():
            raise FileNotFoundError(local_path)
        return self._session_command(
            [
                "exec",
                "-s",
                self.session,
                "--timeout",
                _EXECUTION_WAIT_TIMEOUT,
                "-f",
                str(local_path),
            ]
        )

    def install(self, packages: Sequence[str]) -> None:
        if not packages:
            return
        self._session_command(["install", "-s", self.session, *packages])

    def upload(self, local_path: str | Path, remote_path: str) -> None:
        local = Path(local_path)
        if not local.is_file():
            raise FileNotFoundError(local)
        self._session_command(["upload", "-s", self.session, str(local), remote_path])

    def download(self, remote_path: str, local_path: str | Path) -> None:
        self._session_command(["download", "-s", self.session, remote_path, str(Path(local_path))])

    def stop(self) -> None:
        if not self._session_ready:
            status = self._run(["status", "-s", self.session], check=False)
            if status.returncode != 0:
                return
        self._run(["stop", "-s", self.session])
        self._session_ready = False


def unload_state_source(state_key: str, aliases: Sequence[str] = ()) -> str:
    """Build remote cleanup code that drops persistent model state and top-level aliases."""
    return f"""\
import gc
import json
import torch

def _gvs_unload_state():
    state = globals().pop({json.dumps(state_key)}, None)
    if isinstance(state, dict):
        state.clear()
    for name in {json.dumps(list(aliases))}:
        globals().pop(name, None)
    gc.collect()
    if torch.cuda.is_available():
        torch.cuda.empty_cache()

_gvs_unload_state()
del _gvs_unload_state
print({json.dumps(RESULT_PREFIX)} + json.dumps({{"unloaded": True}}))
"""


def parse_result(stdout: str) -> dict[str, Any]:
    """Extract the last structured result emitted by remote code."""
    for line in reversed(stdout.splitlines()):
        if line.startswith(RESULT_PREFIX):
            payload = line.removeprefix(RESULT_PREFIX)
            try:
                value = json.loads(payload)
            except json.JSONDecodeError as exc:
                raise ModelOutputInvalid("remote result marker contained invalid JSON") from exc
            if not isinstance(value, dict):
                raise ModelOutputInvalid("remote result must be a JSON object")
            return value
    raise ModelOutputInvalid("remote execution emitted no structured result marker")
