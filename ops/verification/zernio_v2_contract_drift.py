#!/usr/bin/env python3
"""Verify Vitreum's curated Zernio v2 contract against the live OpenAPI.

The committed manifest is intentionally curated: this verifier does not mirror the
provider-wide specification. It records provider version/hash revision drift and
flags reviewed contract changes. It is not part of blocking CI: manual provider
update runs use --advisory with --markdown to publish a document of changes to
consider without failing verification.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any
from urllib.parse import urlparse

DEFAULT_MANIFEST = Path(
    "research/p1-04-4-zernio-instagram-v2/instagram_v2_operation_manifest.json"
)
INVENTORY_ROOT = DEFAULT_MANIFEST.parent


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", type=Path, default=DEFAULT_MANIFEST)
    parser.add_argument("--report", type=Path)
    parser.add_argument("--markdown", type=Path)
    parser.add_argument("--advisory", action="store_true",
                        help="Always exit 0 after writing reports for manual review")
    parser.add_argument("--timeout", type=float, default=20.0)
    parser.add_argument("--instagram-inventory", action="store_true")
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


DOCUMENTATION_ONLY_KEYS = {"description", "example", "examples", "title", "summary"}


def semantic(value: Any) -> Any:
    if isinstance(value, dict):
        return {
            key: semantic(child)
            for key, child in value.items()
            if key not in DOCUMENTATION_ONLY_KEYS
        }
    if isinstance(value, list):
        return [semantic(child) for child in value]
    return value


def request_fingerprint(spec: dict[str, Any], operation: dict[str, Any]) -> str:
    """Include referenced request schemas without expanding recursive definitions.

    Documentation-only prose/examples are excluded so provider wording updates do not
    masquerade as request contract drift.
    """
    roots = {key: operation[key] for key in ("parameters", "requestBody") if key in operation}
    definitions: dict[str, Any] = {}

    def collect(value: Any) -> None:
        if isinstance(value, dict):
            reference = value.get("$ref")
            if isinstance(reference, str) and reference.startswith("#/") and reference not in definitions:
                target: Any = spec
                for part in reference[2:].split("/"):
                    target = target[part.replace("~1", "/").replace("~0", "~")]
                definitions[reference] = target
                collect(target)
            for child in value.values():
                collect(child)
        if isinstance(value, list):
            for child in value:
                collect(child)

    collect(roots)
    request = json.dumps(
        semantic([roots, definitions]),
        sort_keys=True,
        separators=(",", ":"),
        ensure_ascii=False,
    )
    return hashlib.sha256(request.encode()).hexdigest()


def subscription_events(spec: dict[str, Any], path: str) -> set[str]:
    schema = spec["paths"][path]["post"]["requestBody"]["content"]["application/json"]["schema"]
    return set(schema["properties"]["events"]["items"]["enum"])


def check_customer_capability_rows(matrix: dict[str, Any]) -> tuple[set[str], list[str], dict[str, int]]:
    inventory_ids = set()
    for source in matrix["inventorySources"]:
        inventory = load_json(INVENTORY_ROOT / source)
        inventory_ids.update(row["operationId"] for row in inventory["operations"])
        inventory_ids.update(row["operationId"] for row in inventory.get("excludedOperations", []))
    exclusions = {"provider_restricted", "provider_operator_not_customer", "not_instagram",
                  "unsupported_by_current_account", "provider_gap", "deferred_outside_instagram_plan"}
    resolved = {"implemented", "implemented_equivalent"}
    statuses = exclusions | resolved | {"missing_must_implement"}
    counts: dict[str, int] = {}
    invalid = []
    adapter_sources: dict[str, list[str]] = {}
    for row in matrix["operations"]:
        key, status = row["operationId"], row["status"]
        counts[status] = counts.get(status, 0) + 1
        fields = row.get("payload", [])
        if status not in statuses or not row.get("reason") or len(fields) != len({field["field"] for field in fields}):
            invalid.append(key)
        if status in resolved and (not row.get("productReachability") or not row.get("tests") or
                                   any(field["status"] == "missing_must_implement" for field in fields)):
            invalid.append(key)
        for field in fields:
            if field["status"] not in statuses or not field.get("reason") or (
                field["status"] in resolved and not field.get("vitreumField")
            ):
                invalid.append(f'{key}:{field["field"]}')
        for mapping in row["adapterMappings"]:
            file, entry = mapping["file"], mapping.get("entryPoint")
            if file not in adapter_sources:
                adapter_sources[file] = (Path("backend/src/Vitreum.Social") / file).read_text().splitlines()
            if not any(f'"{key}"' in line and (entry is None or re.match(rf"\s*{re.escape(entry)}\b", line))
                       for line in adapter_sources[file]):
                invalid.append(f"{key}:{file}:{entry}")
    return inventory_ids, sorted(set(invalid)), counts


def verify_instagram_inventory(v2: dict[str, Any], timeout: float) -> dict[str, Any]:
    matrix = load_json(INVENTORY_ROOT / "instagram_customer_capability_matrix.json")
    webhooks = load_json(INVENTORY_ROOT / "instagram_v2_webhook_event_manifest.json")
    _, v1 = fetch_openapi(webhooks["v1OpenApi"], timeout)
    live_v1 = subscription_events(v1, "/v1/webhooks/settings")
    live_v2 = subscription_events(v2, "/webhooks")
    catalog = set(v1["webhooks"]) | set(v2["webhooks"]) | live_v1 | live_v2
    expected_events = {row["event"]: row for row in webhooks["events"]}
    registry_path = Path("backend/src/Vitreum.Social/ZernioWebhookContractRegistry.cs")
    source = registry_path.read_text()
    dispatch_source, _, quarantine_source = source.partition("QuarantineContracts")
    registry = set(re.findall(r'\["([a-z_.]+)"\]\s*=', dispatch_source))
    quarantine_registry = set(re.findall(r'\["([a-z_.]+)"\]\s*=', quarantine_source))
    expected_typed = {name for name, row in expected_events.items() if row["classification"] == "typed"}
    expected_quarantine = {name for name, row in expected_events.items()
                           if row["classification"] in {"quarantine_unbound", "transport_only"}}
    operations: dict[str, tuple[str, str, dict[str, Any]]] = {}
    for path, methods in v2["paths"].items():
        for method, operation in methods.items():
            if isinstance(operation, dict) and "operationId" in operation:
                operations[operation["operationId"]] = (method.upper(), path, operation)
    expected_operations = {row["operationId"]: row for row in matrix["operations"]}
    inventory_ids, invalid_rows, status_counts = check_customer_capability_rows(matrix)
    direct_instagram = {
        key for key, (_, path, operation) in operations.items()
        if path.startswith(("/profiles/{profileId}/queues", "/post-jobs")) or
        re.search("instagram", f'{path} {operation.get("summary", "")} {operation.get("description", "")}', re.I)
    }

    changed = []
    for key in expected_operations.keys() & operations.keys():
        method, path, operation = operations[key]
        row = expected_operations[key]
        if (row["method"], row["path"], row["requestSha256"]) != (method, path, request_fingerprint(v2, operation)):
            changed.append(key)

    issues = {
        "unreviewedOperations": sorted(direct_instagram - expected_operations.keys()),
        "removedInventoryOperations": sorted(inventory_ids - expected_operations.keys()),
        "invalidCapabilityRows": invalid_rows,
        "missingOperations": sorted(expected_operations.keys() - operations.keys()),
        "changedRequests": sorted(changed),
        "unreviewedWebhookEvents": sorted(catalog - expected_events.keys()),
        "removedWebhookEvents": sorted(expected_events.keys() - catalog),
        "v1SubscriptionDrift": sorted(live_v1 ^ {key for key, row in expected_events.items() if row["v1Subscription"]}),
        "v2SubscriptionDrift": sorted(live_v2 ^ {key for key, row in expected_events.items() if row["v2Subscription"]}),
        "registryDrift": sorted(registry ^ expected_typed),
        "quarantineRegistryDrift": sorted(quarantine_registry ^ expected_quarantine),
        "typedEventsOutsideV1Subscription": sorted(registry - live_v1),
    }
    return {
        "blocking": any(issues.values()) or len(matrix["operations"]) != len(expected_operations)
        or len(webhooks["events"]) != len(expected_events),
        "operations": len(expected_operations),
        "operationStatuses": status_counts,
        "webhookCatalog": len(catalog),
        "typedWebhookEvents": len(registry),
        "quarantinedWebhookEvents": len(quarantine_registry),
        "drift": issues,
    }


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


def render_markdown(report: dict[str, Any]) -> str:
    lines = ["# Zernio provider updates to consider", ""]
    status = report.get("status", "unknown")
    lines.append(f"- Status: `{status}`")
    if report.get("error"):
        lines.append(f"- Check error: `{report['error']}`")
    manifest = report.get("manifest")
    live = report.get("live")
    if isinstance(manifest, dict):
        lines.append(
            f"- Pinned OpenAPI: `{manifest.get('apiVersion')}` "
            f"(`{manifest.get('sha256')}`)"
        )
    if isinstance(live, dict):
        lines.append(
            f"- Live OpenAPI: `{live.get('apiVersion')}` "
            f"(`{live.get('sha256')}`)"
        )
    inventory = report.get("instagramInventory")
    if isinstance(inventory, dict):
        lines.append(
            f"- Reviewed Instagram operations: `{inventory.get('operations')}`; "
            f"webhook catalog: `{inventory.get('webhookCatalog')}`"
        )

    details: list[tuple[str, Any]] = []
    drift = report.get("drift")
    if isinstance(drift, dict):
        for key, title in (
            ("metadata", "OpenAPI revision metadata"),
            ("contractMetadata", "OpenAPI server metadata"),
            ("missingOperations", "Missing operations"),
            ("changedOperations", "Changed operation paths or methods"),
            ("liveDuplicateOperationIds", "Duplicate live operation IDs"),
            ("manifestDuplicateOperationIds", "Duplicate manifest operation IDs"),
            ("malformedManifestEntries", "Malformed manifest entries"),
        ):
            value = drift.get(key)
            if value:
                details.append((title, value))
    inventory_drift = inventory.get("drift") if isinstance(inventory, dict) else None
    if isinstance(inventory_drift, dict):
        for key, title in (
            ("changedRequests", "Changed Instagram request contracts"),
            ("unreviewedOperations", "Unreviewed Instagram operations"),
            ("removedInventoryOperations", "Removed inventory operations"),
            ("invalidCapabilityRows", "Invalid capability rows"),
            ("missingOperations", "Missing Instagram operations"),
            ("unreviewedWebhookEvents", "Unreviewed webhook events"),
            ("removedWebhookEvents", "Removed webhook events"),
            ("v1SubscriptionDrift", "v1 subscription event drift"),
            ("v2SubscriptionDrift", "v2 subscription event drift"),
            ("registryDrift", "Webhook registry drift"),
            ("quarantineRegistryDrift", "Webhook quarantine registry drift"),
            ("typedEventsOutsideV1Subscription", "Typed events outside v1 subscription"),
        ):
            value = inventory_drift.get(key)
            if value:
                details.append((title, value))

    if details:
        for title, value in details:
            lines.extend(["", f"## {title}", ""])
            if isinstance(value, list):
                for item in value:
                    if isinstance(item, dict):
                        rendered = ", ".join(
                            f"`{name}`={json.dumps(field, sort_keys=True)}"
                            for name, field in item.items()
                        )
                        lines.append(f"- {rendered}")
                    else:
                        lines.append(f"- `{item}`")
            else:
                lines.append(f"- `{json.dumps(value, sort_keys=True)}`")
    elif status == "ok":
        lines.extend(["", "No provider updates to consider."])
    else:
        lines.extend(["", f"Provider status is `{status}`; see the JSON report for details."])

    lines.extend(["", "This document is advisory and does not fail verification.", ""])
    return "\n".join(lines)


def write_markdown(path: Path | None, report: dict[str, Any]) -> None:
    if path is None:
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(render_markdown(report), encoding="utf-8")


def main() -> int:
    args = parse_args()
    try:
        manifest = load_json(args.manifest)
        openapi = manifest.get("openapi")
        if not isinstance(openapi, dict) or not isinstance(openapi.get("url"), str):
            raise ValueError("operation manifest openapi.url is required")
        raw, spec = fetch_openapi(openapi["url"], args.timeout)
        report = verify(manifest, raw, spec)
        if args.instagram_inventory:
            inventory = verify_instagram_inventory(spec, args.timeout)
            report["instagramInventory"] = inventory
            if inventory["blocking"]:
                report["status"] = "contract_drift"
                report["blocking"] = True
    except (OSError, ValueError, json.JSONDecodeError, urllib.error.URLError) as exc:
        report = {
            "status": "error",
            "error": f"{type(exc).__name__}: {exc}",
            "manifest": str(args.manifest),
        }
        write_report(args.report, report)
        write_markdown(args.markdown, report)
        return 0 if args.advisory else 2

    write_report(args.report, report)
    write_markdown(args.markdown, report)
    if args.advisory:
        return 0
    return 1 if report["status"] == "contract_drift" else 0


if __name__ == "__main__":
    sys.exit(main())
