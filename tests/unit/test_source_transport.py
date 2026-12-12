from __future__ import annotations

import subprocess
from pathlib import Path

import pytest

from goose_video_studio.errors import SourceTransportUnavailable
from goose_video_studio.remote.colab import RESULT_PREFIX
from goose_video_studio.remote.source_transport import SourceTransport, _start_command


class FakeController:
    cli = "/opt/colab"
    session = "video-studio-gpu"

    def __init__(self, port: int = 43210) -> None:
        self.port = port
        self.exec_calls: list[str] = []

    def exec(self, source: str) -> subprocess.CompletedProcess[str]:
        self.exec_calls.append(source)
        return subprocess.CompletedProcess(
            args=["colab", "exec"],
            returncode=0,
            stdout=f'{RESULT_PREFIX}{{"port": {self.port}}}\n',
            stderr="",
        )


def _identity(tmp_path: Path) -> Path:
    identity = tmp_path / "id_ed25519"
    identity.write_text("private")
    Path(f"{identity}.pub").write_text("ssh-ed25519 public\n")
    return identity


def test_start_command_uses_official_proxy_bridge_and_loopback_only(tmp_path: Path) -> None:
    command = _start_command(
        ssh="ssh",
        cli="/opt/colab",
        session="video-studio-gpu",
        identity=tmp_path / "id_ed25519",
        control_path=tmp_path / "control.sock",
        remote_port=43210,
        gateway_port=34567,
    )
    proxy = next(value for value in command if value.startswith("ProxyCommand="))
    assert proxy == (
        "ProxyCommand=/opt/colab ssh --proxy-mode -s video-studio-gpu "
        f"--identity {tmp_path / 'id_ed25519'}"
    )
    assert "ExitOnForwardFailure=yes" in command
    assert command[command.index("-R") + 1] == "127.0.0.1:43210:127.0.0.1:34567"
    assert "0.0.0.0" not in " ".join(command)


def test_transport_start_and_stop_own_one_ssh_master(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    calls: list[list[str]] = []

    def fake_run(command: list[str], **_: object) -> subprocess.CompletedProcess[str]:
        calls.append(command)
        return subprocess.CompletedProcess(command, 0, "", "")

    monkeypatch.setattr(subprocess, "run", fake_run)
    controller = FakeController()
    transport = SourceTransport(
        controller,  # type: ignore[arg-type]
        34567,
        identity=_identity(tmp_path),
    )
    transport.start()
    assert transport.source_base_url == "http://127.0.0.1:43210"
    assert len(controller.exec_calls) == 1
    assert calls[0][0] == "ssh"
    assert calls[0][calls[0].index("-R") + 1] == "127.0.0.1:43210:127.0.0.1:34567"

    transport.stop()
    assert transport.remote_port is None
    assert calls[1][0] == "ssh"
    assert calls[1][-3:] == ["-O", "exit", "root@colab-runtime"]



def test_transport_ensure_alive_keeps_live_master(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    calls: list[list[str]] = []

    def fake_run(command: list[str], **_: object) -> subprocess.CompletedProcess[str]:
        calls.append(command)
        return subprocess.CompletedProcess(command, 0, "", "")

    monkeypatch.setattr(subprocess, "run", fake_run)
    controller = FakeController()
    transport = SourceTransport(
        controller,  # type: ignore[arg-type]
        34567,
        identity=_identity(tmp_path),
    )
    transport.start()
    transport.ensure_alive()

    assert len(controller.exec_calls) == 1
    assert len(calls) == 2
    assert calls[1][-3:] == ["-O", "check", "root@colab-runtime"]


def test_transport_ensure_alive_reopens_dead_master_on_same_remote_port(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    calls: list[list[str]] = []
    results = iter((0, 255, 0))

    def fake_run(command: list[str], **_: object) -> subprocess.CompletedProcess[str]:
        calls.append(command)
        return subprocess.CompletedProcess(command, next(results), "", "")

    monkeypatch.setattr(subprocess, "run", fake_run)
    controller = FakeController(port=43210)
    transport = SourceTransport(
        controller,  # type: ignore[arg-type]
        34567,
        identity=_identity(tmp_path),
    )
    transport.start()
    first_control = transport._control_path
    transport.ensure_alive()

    assert len(controller.exec_calls) == 1
    assert transport.source_base_url == "http://127.0.0.1:43210"
    assert transport._control_path != first_control
    assert calls[0][calls[0].index("-R") + 1] == "127.0.0.1:43210:127.0.0.1:34567"
    assert calls[2][calls[2].index("-R") + 1] == "127.0.0.1:43210:127.0.0.1:34567"

def test_transport_start_fails_explicitly_when_ssh_forward_fails(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    def fake_run(command: list[str], **_: object) -> subprocess.CompletedProcess[str]:
        return subprocess.CompletedProcess(command, 255, "", "remote port forwarding failed")

    monkeypatch.setattr(subprocess, "run", fake_run)
    transport = SourceTransport(
        FakeController(),  # type: ignore[arg-type]
        34567,
        identity=_identity(tmp_path),
    )
    with pytest.raises(SourceTransportUnavailable, match="remote port forwarding failed"):
        transport.start()
    assert transport.remote_port is None


def test_transport_rejects_invalid_remote_port(tmp_path: Path) -> None:
    transport = SourceTransport(
        FakeController(port=0),  # type: ignore[arg-type]
        34567,
        identity=_identity(tmp_path),
    )
    with pytest.raises(SourceTransportUnavailable, match="invalid source-forward port"):
        transport.start()
