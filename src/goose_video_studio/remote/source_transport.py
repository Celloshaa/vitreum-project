"""Official Colab-SSH reverse forwarding for loopback source access."""

from __future__ import annotations

import json
import shlex
import shutil
import subprocess
import tempfile
from pathlib import Path

from goose_video_studio import config
from goose_video_studio.errors import ExternalToolFailed, SourceTransportUnavailable
from goose_video_studio.remote.colab import RESULT_PREFIX, ColabController, parse_result

_SSH_HOST = "root@colab-runtime"


def ensure_ssh_identity(path: str | Path | None = None) -> Path:
    """Return a dedicated Ed25519 identity, creating it once when absent."""
    identity = Path(path) if path is not None else config.DATA_DIR / "colab_ssh_ed25519"
    identity = identity.expanduser()
    public = Path(f"{identity}.pub")
    identity.parent.mkdir(parents=True, exist_ok=True)

    if identity.is_file():
        if not public.is_file():
            try:
                completed = subprocess.run(
                    ["ssh-keygen", "-y", "-f", str(identity)],
                    check=True,
                    capture_output=True,
                    text=True,
                )
            except (FileNotFoundError, subprocess.CalledProcessError) as exc:
                raise ExternalToolFailed("failed to derive Colab SSH public key") from exc
            public.write_text(f"{completed.stdout.strip()}\n")
        return identity

    try:
        subprocess.run(
            [
                "ssh-keygen",
                "-q",
                "-t",
                "ed25519",
                "-N",
                "",
                "-f",
                str(identity),
            ],
            check=True,
            capture_output=True,
            text=True,
        )
    except (FileNotFoundError, subprocess.CalledProcessError) as exc:
        raise ExternalToolFailed("failed to create Colab SSH identity") from exc
    if not identity.is_file() or not public.is_file():
        raise ExternalToolFailed("ssh-keygen did not create the expected identity files")
    return identity


class SourceTransport:
    """Own one reverse-forwarding SSH master for one active Reel job."""

    def __init__(
        self,
        controller: ColabController,
        gateway_port: int,
        *,
        ssh: str = "ssh",
        identity: str | Path | None = None,
    ) -> None:
        if gateway_port <= 0 or gateway_port > 65535:
            raise ValueError("gateway_port must be a valid TCP port")
        self.controller = controller
        self.gateway_port = gateway_port
        self.ssh = ssh
        self.identity = Path(identity) if identity is not None else None
        self.remote_port: int | None = None
        self._control_dir: Path | None = None
        self._control_path: Path | None = None

    @property
    def source_base_url(self) -> str:
        if self.remote_port is None or self._control_path is None:
            raise RuntimeError("source transport is not running")
        return f"http://127.0.0.1:{self.remote_port}"

    def start(self) -> None:
        if self.remote_port is not None and self._control_path is not None:
            return
        remote_port = self.remote_port
        if remote_port is None:
            remote_port = _choose_remote_loopback_port(self.controller, self.gateway_port)
        self._open_master(remote_port)

    def ensure_alive(self) -> None:
        """Preserve the same reverse-forward endpoint across transport reconnects."""
        if self.remote_port is None or self._control_path is None:
            self.start()
            return
        completed = subprocess.run(
            [self.ssh, "-S", str(self._control_path), "-O", "check", _SSH_HOST],
            check=False,
            capture_output=True,
            text=True,
        )
        if completed.returncode == 0:
            return

        remote_port = self.remote_port
        stale_dir = self._control_dir
        self._control_dir = None
        self._control_path = None
        if stale_dir is not None:
            shutil.rmtree(stale_dir, ignore_errors=True)
        self._open_master(remote_port)

    def _open_master(self, remote_port: int) -> None:
        identity = ensure_ssh_identity(self.identity)
        control_dir = Path(tempfile.mkdtemp(prefix="gvs-colab-ssh-"))
        control_path = control_dir / "control.sock"
        command = _start_command(
            ssh=self.ssh,
            cli=self.controller.cli,
            session=self.controller.session,
            identity=identity,
            control_path=control_path,
            remote_port=remote_port,
            gateway_port=self.gateway_port,
        )
        error_log = control_dir / "ssh.stderr.log"
        try:
            with error_log.open("w+", encoding="utf-8") as stderr:
                completed = subprocess.run(
                    command,
                    check=False,
                    stdin=subprocess.DEVNULL,
                    stdout=subprocess.DEVNULL,
                    stderr=stderr,
                    text=True,
                )
                stderr.flush()
                stderr.seek(0)
                logged_stderr = stderr.read().strip()
        except FileNotFoundError as exc:
            shutil.rmtree(control_dir, ignore_errors=True)
            raise SourceTransportUnavailable("OpenSSH client is required for source transport") from exc
        if completed.returncode != 0:
            detail = (
                completed.stderr.strip()
                if isinstance(completed.stderr, str) and completed.stderr.strip()
                else logged_stderr or "SSH forward failed"
            )
            shutil.rmtree(control_dir, ignore_errors=True)
            raise SourceTransportUnavailable(detail)
        self.remote_port = remote_port
        self._control_dir = control_dir
        self._control_path = control_path

    def stop(self) -> None:
        control_path = self._control_path
        control_dir = self._control_dir
        self.remote_port = None
        self._control_path = None
        self._control_dir = None
        if control_path is None:
            return
        try:
            subprocess.run(
                [
                    self.ssh,
                    "-S",
                    str(control_path),
                    "-O",
                    "exit",
                    _SSH_HOST,
                ],
                check=False,
                capture_output=True,
                text=True,
            )
        finally:
            if control_dir is not None:
                shutil.rmtree(control_dir, ignore_errors=True)


def _choose_remote_loopback_port(controller: ColabController, preferred_port: int) -> int:
    source = f"""\
import json
import socket

preferred = {preferred_port}
selected = None
for candidate in (preferred, 0):
    sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    try:
        sock.bind(("127.0.0.1", candidate))
        selected = sock.getsockname()[1]
        break
    except OSError:
        pass
    finally:
        sock.close()
if selected is None:
    raise RuntimeError("no loopback TCP port available")
print({json.dumps(RESULT_PREFIX)} + json.dumps({{"port": selected}}))
"""
    payload = parse_result(controller.exec(source).stdout)
    port = payload.get("port")
    if not isinstance(port, int) or not (1 <= port <= 65535):
        raise SourceTransportUnavailable("Colab returned an invalid source-forward port")
    return port


def _start_command(
    *,
    ssh: str,
    cli: str,
    session: str,
    identity: Path,
    control_path: Path,
    remote_port: int,
    gateway_port: int,
) -> list[str]:
    proxy_command = shlex.join(
        [cli, "ssh", "--proxy-mode", "-s", session, "--identity", str(identity)]
    )
    return [
        ssh,
        "-M",
        "-S",
        str(control_path),
        "-f",
        "-N",
        "-i",
        str(identity),
        "-o",
        f"ProxyCommand={proxy_command}",
        "-o",
        "StrictHostKeyChecking=no",
        "-o",
        "UserKnownHostsFile=/dev/null",
        "-o",
        "LogLevel=ERROR",
        "-o",
        "ExitOnForwardFailure=yes",
        "-R",
        f"127.0.0.1:{remote_port}:127.0.0.1:{gateway_port}",
        _SSH_HOST,
    ]
