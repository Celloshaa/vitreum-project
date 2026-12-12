from __future__ import annotations

import subprocess
import threading
from pathlib import Path

import pytest

from goose_video_studio.errors import ExternalToolFailed, ModelOutputInvalid, ProviderUnavailable
from goose_video_studio.remote.colab import ColabController, parse_result, unload_state_source


def _completed(
    args: list[str],
    *,
    returncode: int = 0,
    stdout: str = "",
    stderr: str = "",
) -> subprocess.CompletedProcess[str]:
    return subprocess.CompletedProcess(
        args=args,
        returncode=returncode,
        stdout=stdout,
        stderr=stderr,
    )


def test_controller_reuses_existing_named_session(monkeypatch) -> None:
    calls: list[tuple[list[str], str | None]] = []

    def fake_run(command, *, input, capture_output, text, check):
        del capture_output, text, check
        calls.append((command, input))
        if command[1] == "status":
            return _completed(command, stdout="active")
        return _completed(command, stdout="ok")

    monkeypatch.setattr("goose_video_studio.remote.colab.subprocess.run", fake_run)
    controller = ColabController()
    result = controller.exec("print(1)")

    assert result.stdout == "ok"
    assert calls == [
        (["colab", "status", "-s", "video-studio-gpu"], None),
        (
            [
                "colab",
                "exec",
                "-s",
                "video-studio-gpu",
                "--timeout",
                str(threading.TIMEOUT_MAX),
            ],
            "print(1)",
        ),
    ]


def test_controller_allocates_t4_only_when_named_session_is_absent(monkeypatch) -> None:
    calls: list[list[str]] = []

    def fake_run(command, *, input, capture_output, text, check):
        del input, capture_output, text, check
        calls.append(command)
        if command[1] == "status":
            return _completed(
                command,
                stdout="[colab] Session 'video-studio-gpu' not found.\n",
            )
        return _completed(command)

    monkeypatch.setattr("goose_video_studio.remote.colab.subprocess.run", fake_run)
    controller = ColabController()
    controller.ensure_session()

    assert calls == [
        ["colab", "status", "-s", "video-studio-gpu"],
        ["colab", "new", "-s", "video-studio-gpu", "--gpu", "T4"],
    ]


def test_allocation_failure_is_provider_unavailable(monkeypatch) -> None:
    def fake_run(command, *, input, capture_output, text, check):
        del input, capture_output, text, check
        if command[1] == "status":
            return _completed(command, returncode=1)
        return _completed(command, returncode=1, stderr="no T4 quota")

    monkeypatch.setattr("goose_video_studio.remote.colab.subprocess.run", fake_run)
    with pytest.raises(ProviderUnavailable, match="no T4 quota"):
        ColabController().ensure_session()


def test_session_loss_during_exec_is_provider_unavailable(monkeypatch) -> None:
    responses = iter(
        [
            _completed(["status"]),
            _completed(["exec"], returncode=1, stderr="session disappeared"),
            _completed(
                ["status"],
                stdout="[colab] Session 'video-studio-gpu' not found.\n",
            ),
        ]
    )

    def fake_run(command, *, input, capture_output, text, check):
        del command, input, capture_output, text, check
        return next(responses)

    monkeypatch.setattr("goose_video_studio.remote.colab.subprocess.run", fake_run)
    with pytest.raises(ProviderUnavailable, match="session disappeared"):
        ColabController().exec("print(1)")


def test_live_session_command_failure_stays_external_tool_failure(monkeypatch) -> None:
    responses = iter(
        [
            _completed(["status"]),
            _completed(["exec"], returncode=1, stderr="remote python failed"),
            _completed(["status"]),
        ]
    )

    def fake_run(command, *, input, capture_output, text, check):
        del command, input, capture_output, text, check
        return next(responses)

    monkeypatch.setattr("goose_video_studio.remote.colab.subprocess.run", fake_run)
    with pytest.raises(ExternalToolFailed, match="remote python failed"):
        ColabController().exec("raise RuntimeError")


def test_missing_colab_binary_is_explicit(monkeypatch) -> None:
    def fake_run(*args, **kwargs):
        del args, kwargs
        raise FileNotFoundError("colab")

    monkeypatch.setattr("goose_video_studio.remote.colab.subprocess.run", fake_run)
    with pytest.raises(ExternalToolFailed, match="official Colab CLI"):
        ColabController().ensure_session()


def test_upload_and_download_use_named_session(monkeypatch, tmp_path: Path) -> None:
    local = tmp_path / "candidate.mp4"
    local.write_bytes(b"video")
    calls: list[list[str]] = []

    def fake_run(command, *, input, capture_output, text, check):
        del input, capture_output, text, check
        calls.append(command)
        return _completed(command)

    monkeypatch.setattr("goose_video_studio.remote.colab.subprocess.run", fake_run)
    controller = ColabController()
    controller.upload(local, "/content/candidate.mp4")
    controller.download("/content/out.json", tmp_path / "out.json")

    assert calls == [
        ["colab", "status", "-s", "video-studio-gpu"],
        ["colab", "upload", "-s", "video-studio-gpu", str(local), "/content/candidate.mp4"],
        [
            "colab",
            "download",
            "-s",
            "video-studio-gpu",
            "/content/out.json",
            str(tmp_path / "out.json"),
        ],
    ]


def test_unload_state_source_drops_persistent_state_and_aliases() -> None:
    source = unload_state_source("_model_state", ("model", "processor", "inputs"))

    compile(source, "<remote-unload>", "exec")
    assert "globals().pop(\"_model_state\", None)" in source
    assert '["model", "processor", "inputs"]' in source
    assert "torch.cuda.empty_cache()" in source


def test_parse_result_uses_last_structured_marker() -> None:
    stdout = 'noise\nGVS_RESULT={"old":1}\nmore\nGVS_RESULT={"ok":true}\n'
    assert parse_result(stdout) == {"ok": True}


@pytest.mark.parametrize(
    "stdout",
    [
        "no marker",
        "GVS_RESULT=not-json",
        "GVS_RESULT=[1,2]",
    ],
)
def test_parse_result_rejects_invalid_remote_output(stdout: str) -> None:
    with pytest.raises(ModelOutputInvalid):
        parse_result(stdout)
