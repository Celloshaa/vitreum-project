#!/usr/bin/env python3
"""Verify Vitreum's curated Zernio v2 contract against the live OpenAPI.

The committed manifest is intentionally curated: this verifier does not mirror the
provider-wide specification. It records provider version/hash revision drift, while
blocking CI only when Vitreum's reviewed server or operationId + method + path
contract changes, or when the manifest/live operation index is structurally invalid.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import sys
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any
from urllib.parse import urlparse

DEFAULT_MANIFEST = Path(
    "research/p1-04-4-zernio-instagram-v2/instagram_v2_operation_manifest.json"
)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", type=Path, default=DEFAULT_MANIFEST)
    parser.add_argument("--report", type=Path)
    parser.add_argument("--timeout", type=float, default=20.0)
    return parser.parse_args()


def load_json(path: Path) -> dict[str, Any]:
    with path.open("r", encoding="utf-8") as handle:
        value = json.load(handle)
    if not isinstance(value, dict):
        raise ValueError(f"{path} must contain a JSON object")
    return value


def fetch_openapi(url: str, timeout: float) -> tuple[bytes, dict[str, Any]]:
    parsed = urlparse(url)
    if parsed.scheme != "https" or not parsed.netloc:
        raise ValueError("OpenAPI URL must be absolute HTTPS")

    request = urllib.request.Request(
        url,
        headers={"User-Agent": "Vitreum-Zernio-v2-contract-drift/1.0"},
    )
    with urllib.request.urlopen(request, timeout=timeout) as response:
        raw = response.read()
    value = json.loads(raw)
    if not isinstance(value, dict):
        raise ValueError("live OpenAPI must contain a JSON object")
    return raw, value


def live_operations(spec: dict[str, Any]) -> tuple[dict[str, tuple[str, str]], list[str]]:
    operations: dict[str, tuple[str, str]] = {}
    duplicates: list[str] = []
    paths = spec.get("paths")
    if not isinstance(paths, dict):
        raise ValueError("live OpenAPI has no paths object")

    for path, path_item in paths.items():
        if not isinstance(path, str) or not isinstance(path_item, dict):
            continue
        for method, operation in path_item.items():
            if not isinstance(operation, dict):
                continue
            operation_id = operation.get("operationId")
            if not isinstance(operation_id, str) or not operation_id:
                continue
            if operation_id in operations:
                duplicates.append(operation_id)
                continue
            operations[operation_id] = (method.upper(), path)
    return operations, sorted(set(duplicates))


def verify(manifest: dict[str, Any], raw: bytes, spec: dict[str, Any]) -> dict[str, Any]:
    if manifest.get("schemaVersion") != 1:
        raise ValueError("unsupported operation manifest schemaVersion")

    pinned = manifest.get("openapi")
    entries = manifest.get("operations")
    if not isinstance(pinned, dict) or not isinstance(entries, list):
        raise ValueError("operation manifest must contain openapi and operations")

    live_by_id, live_duplicate_ids = live_operations(spec)
    manifest_by_id: dict[str, tuple[str, str]] = {}
    manifest_duplicate_ids: list[str] = []
    malformed_entries: list[int] = []

    for index, entry in enumerate(entries):
        if not isinstance(entry, dict):
            malformed_entries.append(index)
            continue
        operation_id = entry.get("operationId")
        method = entry.get("method")
        path = entry.get("path")
        if not all(isinstance(value, str) and value for value in (operation_id, method, path)):
            malformed_entries.append(index)
            continue
        if operation_id in manifest_by_id:
            manifest_duplicate_ids.append(operation_id)
            continue
        manifest_by_id[operation_id] = (method.upper(), path)

    live_version = spec.get("info", {}).get("version") if isinstance(spec.get("info"), dict) else None
    live_servers = [
        server.get("url")
        for server in spec.get("servers", [])
        if isinstance(server, dict) and isinstance(server.get("url"), str)
    ]
    live_sha256 = hashlib.sha256(raw).hexdigest()

    revision_drift: list[dict[str, Any]] = []
    if pinned.get("apiVersion") != live_version:
        revision_drift.append(
            {"field": "apiVersion", "expected": pinned.get("apiVersion"), "actual": live_version}
        )
    if pinned.get("sha256") != live_sha256:
        revision_drift.append(
            {"field": "sha256", "expected": pinned.get("sha256"), "actual": live_sha256}
        )

    contract_metadata_drift: list[dict[str, Any]] = []
    if pinned.get("server") not in live_servers:
        contract_metadata_drift.append(
            {"field": "server", "expected": pinned.get("server"), "actual": live_servers}
        )

    missing_operations: list[str] = []
    changed_operations: list[dict[str, Any]] = []
    for operation_id, expected in sorted(manifest_by_id.items()):
        actual = live_by_id.get(operation_id)
        if actual is None:
            missing_operations.append(operation_id)
        elif actual != expected:
            changed_operations.append(
                {
                    "operationId": operation_id,
                    "expected": {"method": expected[0], "path": expected[1]},
                    "actual": {"method": actual[0], "path": actual[1]},
                }
            )

    contract_drift = bool(
        contract_metadata_drift
        or missing_operations
        or changed_operations
        or live_duplicate_ids
        or manifest_duplicate_ids
        or malformed_entries
    )
    status = (
        "contract_drift"
        if contract_drift
        else "metadata_drift"
        if revision_drift
        else "ok"
    )
    return {
        "status": status,
        "blocking": contract_drift,
        "manifest": {
            "schemaVersion": manifest.get("schemaVersion"),
            "operationCount": len(entries),
            "apiVersion": pinned.get("apiVersion"),
            "server": pinned.get("server"),
            "sha256": pinned.get("sha256"),
        },
        "live": {
            "operationCount": len(live_by_id),
            "apiVersion": live_version,
            "servers": live_servers,
            "sha256": live_sha256,
        },
        "drift": {
            "metadata": revision_drift,
            "contractMetadata": contract_metadata_drift,
            "missingOperations": missing_operations,
            "changedOperations": changed_operations,
            "liveDuplicateOperationIds": live_duplicate_ids,
            "manifestDuplicateOperationIds": sorted(set(manifest_duplicate_ids)),
            "malformedManifestEntries": malformed_entries,
        },
    }


def write_report(path: Path | None, report: dict[str, Any]) -> None:
    encoded = json.dumps(report, indent=2, sort_keys=True) + "\n"
    if path is not None:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(encoded, encoding="utf-8")
    print(encoded, end="")


def main() -> int:
    args = parse_args()
    manifest: dict[str, Any] | None = None
    try:
        manifest = load_json(args.manifest)
        openapi = manifest.get("openapi")
        if not isinstance(openapi, dict) or not isinstance(openapi.get("url"), str):
            raise ValueError("operation manifest openapi.url is required")
        raw, spec = fetch_openapi(openapi["url"], args.timeout)
        report = verify(manifest, raw, spec)
    except (OSError, ValueError, json.JSONDecodeError, urllib.error.URLError) as exc:
        report = {
            "status": "error",
            "error": f"{type(exc).__name__}: {exc}",
            "manifest": str(args.manifest),
        }
        write_report(args.report, report)
        return 2

    write_report(args.report, report)
    return 1 if report["status"] == "contract_drift" else 0


if __name__ == "__main__":
    sys.exit(main())
