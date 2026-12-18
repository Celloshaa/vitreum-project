import importlib.util
import json
from pathlib import Path
import sys


def load_drift():
    path = Path(__file__).resolve().parents[2] / "ops/verification/zernio_v2_contract_drift.py"
    spec = importlib.util.spec_from_file_location("zernio_v2_contract_drift", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def test_markdown_document_lists_provider_updates_as_advisory():
    report = {
        "status": "contract_drift",
        "blocking": True,
        "manifest": {"apiVersion": "1", "sha256": "a" * 64},
        "live": {"apiVersion": "2", "sha256": "b" * 64},
        "drift": {
            "metadata": [{"field": "apiVersion", "expected": "1", "actual": "2"}],
            "changedOperations": [
                {
                    "operationId": "updateWebhook",
                    "expected": {"method": "PATCH", "path": "/webhooks/{id}"},
                    "actual": {"method": "POST", "path": "/webhooks/{id}"},
                }
            ],
        },
        "instagramInventory": {
            "operations": 170,
            "webhookCatalog": 80,
            "drift": {
                "changedRequests": ["createWebhook", "updateWebhook"],
                "unreviewedWebhookEvents": ["comment.deleted", "comment.updated"],
            },
        },
    }
    document = load_drift().render_markdown(report)
    assert document.startswith("# Zernio provider updates to consider")
    assert "updateWebhook" in document
    assert "comment.deleted" in document
    assert "advisory" in document.lower()


def test_advisory_mode_writes_reports_and_exits_zero_on_drift(tmp_path, monkeypatch):
    module = load_drift()
    manifest_path = tmp_path / "manifest.json"
    manifest_path.write_text(
        json.dumps(
            {
                "schemaVersion": 1,
                "openapi": {"url": "https://example.test/openapi.json"},
                "operations": [],
            }
        ),
        encoding="utf-8",
    )
    report_path = tmp_path / "report.json"
    markdown_path = tmp_path / "updates.md"
    monkeypatch.setattr(module, "fetch_openapi", lambda *_args: (b"{}", {}))
    monkeypatch.setattr(
        module,
        "verify",
        lambda *_args: {
            "status": "contract_drift",
            "blocking": True,
            "manifest": {},
            "live": {},
            "drift": {"missingOperations": ["removedOperation"]},
        },
    )
    monkeypatch.setattr(
        sys,
        "argv",
        [
            "zernio_v2_contract_drift.py",
            "--manifest",
            str(manifest_path),
            "--advisory",
            "--report",
            str(report_path),
            "--markdown",
            str(markdown_path),
        ],
    )
    assert module.main() == 0
    assert json.loads(report_path.read_text(encoding="utf-8"))["status"] == "contract_drift"
    document = markdown_path.read_text(encoding="utf-8")
    assert "removedOperation" in document
