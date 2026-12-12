#!/usr/bin/env python3
"""Build a sanitized Zernio API-v2 infrastructure catalog from official artifacts.

Inputs are public artifacts only:
- the live OpenAPI v2 JSON from https://zernio.com/openapi-v2.json
- optionally the official @zernio/cli dist/index.js bundle

No API keys, browser state, customer/account identifiers, or live write calls are used.
"""
from __future__ import annotations

import argparse
import collections
import hashlib
import json
import re
from pathlib import Path
from typing import Any

HTTP_METHODS = {"get", "post", "put", "patch", "delete"}

GROUP_DESCRIPTIONS = {
    "API keys": "Create, list, inspect and revoke API credentials for a team/workspace.",
    "Account groups": "Organize connected accounts into reusable groups for targeting and operations.",
    "Accounts": "Manage connected channel accounts, platform settings, capabilities, limits, health and account-level resources.",
    "Address book": "Search people and groups live from connected Google or Microsoft address books.",
    "Ads": "Full ad infrastructure: managed businesses, ad accounts, campaigns, ad sets, creatives, assets, targeting, budgets, recommendations, billing setup and platform-specific controls.",
    "Auth": "Inspect the current API key/OAuth token, its owner/team, access restrictions and rate-limit context.",
    "Automations": "Create and operate automation templates and automation logic including workflow, sequence and comment/engagement automation capabilities.",
    "Balance": "Read and fund the prepaid balance, preview charges and manage top-up lifecycle.",
    "Blogs": "Manage blogs and articles on connected commerce/CMS platforms, including drafts, publishing and scheduling.",
    "Branded calling": "Register businesses and branded caller identities so supported calls can display verified brand information.",
    "Broadcasts": "Create, schedule, send, cancel and measure bulk message broadcasts and recipient delivery.",
    "Business agent": "Configure Meta/WhatsApp Business Agent onboarding, business knowledge, settings, handoff, audiences and AI budgets.",
    "CRM records": "Read and modify contacts/leads/deals in connected CRMs and log CRM activities.",
    "Calendar events": "Create, read, update and delete connected-calendar events, recurring instances and RSVPs.",
    "Calendars": "List connected calendars, query free/busy time and find multi-participant availability.",
    "Calls": "Place and inspect phone/WhatsApp calls, estimate cost, manage WebRTC browser calling and call permissions.",
    "Comments": "Read social comments, post/reply, send private replies and perform supported moderation actions.",
    "Commerce": "Operate connected stores: products, variants, inventory, collections, orders, fulfillment, returns, locations and sales channels.",
    "Connected apps": "List and revoke authorized OAuth/AI applications that still hold access to the Zernio account.",
    "Connections": "Connect channels and mailboxes, configure hosted connect, custom OAuth apps and platform-specific authorization flows.",
    "Contacts": "Maintain Zernio-native contacts, channels, tags and custom fields, including bulk/contact-enrichment workflows.",
    "Conversations": "Unified inbox infrastructure for conversations, messages, attachments, sending, editing, read/archive state and channel-specific messaging.",
    "Creator portal": "Creator-facing portal flows for campaign joining, account connection, submissions, drafts, samples, earnings and payout setup.",
    "Creators": "Run creator/influencer campaigns, invitations, participants, submissions, approvals, earnings and campaign lifecycle.",
    "Discord": "Operate Discord server resources such as members, roles, channels and supported community/message actions.",
    "Email": "Operate connected email inboxes: threads/messages, labels, attachments, sending and mailbox state.",
    "External posts": "Read and synchronize posts that were published outside Zernio.",
    "Feedback": "Submit structured product feedback or bug reports to Zernio support infrastructure.",
    "Files": "Upload, inspect, retrieve and manage files used by other Zernio capabilities.",
    "Google Business": "Operate Google Business locations and related profile data, media, reviews, menus/services and place actions.",
    "Jobs": "Poll and retrieve results of asynchronous long-running API operations.",
    "Logs": "Read developer/request execution logs exposed by Zernio.",
    "Media": "Validate media and run upload/complete-upload workflows for publishable files.",
    "Mentions": "Read supported social mentions and mention-related resources.",
    "Metrics": "Read normalized and platform-specific analytics for accounts, posts, ads, audiences and reporting catalogs.",
    "Operations": "Search/discover the current API operation catalog itself.",
    "Payouts": "Manage creator-campaign payout ledgers, balances, payables, batch previews and payout batches.",
    "Phone numbers": "Search, purchase, port, inspect, configure and release phone numbers and regulatory/carrier state.",
    "Posts": "Create, validate, schedule, publish, update, retry, inspect and delete supported social posts.",
    "Profiles": "Group accounts and resources into profiles and move profile-owned resources across workspaces.",
    "Queues": "Create recurring publishing queues and inspect/manage their schedule slots.",
    "RCS": "Register RCS brands/agents, configure agents and submit carrier launch requests.",
    "Reviews": "Read and reply to supported Google Business/Facebook reviews.",
    "SMS": "Manage SMS sender identities, carrier lookups, opt-outs, registrations and messaging compliance infrastructure.",
    "Support": "Run and inspect Zernio's support-assistant jobs.",
    "Team": "Manage members, roles, invitations, join requests and team-management audit history.",
    "Tracking": "Server-side conversion/event infrastructure: event ingestion, forwarding rules/destinations, attribution, consent, tracking sites and custom endpoint tests.",
    "Usage and billing": "Read usage/billing and manage billing/payment-method/plan operations where credential type permits.",
    "Verify": "Send and verify one-time codes over supported SMS or WhatsApp channels.",
    "Webhooks": "Create event subscriptions, manage signing credentials, test delivery, inspect logs/events and redeliver where supported.",
    "WhatsApp": "WhatsApp infrastructure including sandbox, templates, account setup, flows, calling and related platform controls.",
    "Workspaces": "Create and manage workspaces and workspace-scoped API credentials.",
    "X": "Use supported X/Twitter read and engagement actions such as search, retweet, bookmark and follow.",
    "iMessage": "Provision and manage iMessage senders, registration, opt-in links, branding/contact-card and sender lifecycle.",
}


def iter_operations(spec: dict[str, Any]):
    for path, item in spec.get("paths", {}).items():
        if not isinstance(item, dict):
            continue
        for method, operation in item.items():
            if method.lower() not in HTTP_METHODS or not isinstance(operation, dict):
                continue
            yield path, method.upper(), operation


def parse_cli_commands(bundle: Path | None) -> dict[str, dict[str, str]]:
    if bundle is None:
        return {}
    text = bundle.read_text(errors="ignore")
    # Official 1.0.0 generated table uses stable compact fields in this order.
    pattern = re.compile(
        r'\{ "operationId": "([^"]+)", "route": "([^"]+)", "ns": "([^"]+)", '
        r'"describe": .*?"command": "([^"]+)" \}'
    )
    result: dict[str, dict[str, str]] = {}
    for operation_id, route, namespace, command in pattern.findall(text):
        result[operation_id] = {
            "command": command,
            "route": route,
            "namespace": namespace,
        }
    return result


def operation_record(path: str, method: str, op: dict[str, Any], cli: dict[str, dict[str, str]]) -> dict[str, Any]:
    operation_id = op.get("operationId")
    tags = op.get("tags") or ["Untagged"]
    request_body = op.get("requestBody") or {}
    parameters = []
    for parameter in op.get("parameters") or []:
        if isinstance(parameter, dict) and parameter.get("in"):
            parameters.append({
                "name": parameter.get("name"),
                "in": parameter.get("in"),
                "required": bool(parameter.get("required")),
            })
    return {
        "operation_id": operation_id,
        "method": method,
        "path": path,
        "group": tags[0],
        "summary": op.get("summary", ""),
        "deprecated": bool(op.get("deprecated")),
        "cost_class": op.get("x-cost-class", ""),
        "pagination": op.get("x-pagination", "none"),
        "idempotency": op.get("x-idempotency", "none"),
        "replaces_v1": op.get("x-replaces-v1") or [],
        "oauth_scopes": op.get("x-oauth-scopes") or [],
        "resource_group": op.get("x-resource-group"),
        "api_key_only": op.get("x-api-key-only") is True,
        "request_body_required": bool(request_body.get("required")),
        "parameters": parameters,
        "access": {
            "rest_live_v2": True,
            "node_sdk_0_3_146": True,
            "python_sdk_1_5_112": True,
            "hosted_mcp_v2_dispatch": True,
            "cli_1_0_0": cli.get(operation_id, {}).get("command"),
        },
    }


def build_group_stats(records: list[dict[str, Any]]) -> list[dict[str, Any]]:
    grouped: dict[str, list[dict[str, Any]]] = collections.defaultdict(list)
    for row in records:
        grouped[row["group"]].append(row)
    missing = sorted(set(grouped) - set(GROUP_DESCRIPTIONS))
    extra = sorted(set(GROUP_DESCRIPTIONS) - set(grouped))
    if missing or extra:
        raise RuntimeError(f"group description mismatch: missing={missing}, extra={extra}")

    result = []
    for name in sorted(grouped):
        rows = grouped[name]
        method_counts = collections.Counter(r["method"] for r in rows)
        examples = [
            {
                "operation_id": r["operation_id"],
                "method": r["method"],
                "path": r["path"],
                "summary": r["summary"],
            }
            for r in rows[:8]
        ]
        result.append({
            "group": name,
            "description": GROUP_DESCRIPTIONS[name],
            "operation_count": len(rows),
            "read_get_count": method_counts.get("GET", 0),
            "write_or_action_count": len(rows) - method_counts.get("GET", 0),
            "method_counts": dict(sorted(method_counts.items())),
            "cursor_paginated_count": sum(r["pagination"] == "cursor" for r in rows),
            "job_count": sum(r["cost_class"] == "job" for r in rows),
            "idempotency_required_count": sum(r["idempotency"] == "required" for r in rows),
            "api_key_only_count": sum(r["api_key_only"] for r in rows),
            "cli_1_0_0_coverage_count": sum(bool(r["access"]["cli_1_0_0"]) for r in rows),
            "examples": examples,
        })
    return result


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--openapi", required=True)
    ap.add_argument("--cli-bundle")
    ap.add_argument("--output-dir", required=True)
    args = ap.parse_args()

    openapi_path = Path(args.openapi)
    spec = json.loads(openapi_path.read_text())
    cli = parse_cli_commands(Path(args.cli_bundle) if args.cli_bundle else None)
    records = [
        operation_record(path, method, op, cli)
        for path, method, op in iter_operations(spec)
    ]
    groups = build_group_stats(records)

    out = Path(args.output_dir)
    out.mkdir(parents=True, exist_ok=True)

    methods = collections.Counter(r["method"] for r in records)
    costs = collections.Counter(r["cost_class"] or "none" for r in records)
    pagination = collections.Counter(r["pagination"] for r in records)
    idempotency = collections.Counter(r["idempotency"] for r in records)

    meta = {
        "schema_version": 1,
        "audit_date": "2026-12-10",
        "source": {
            "live_openapi_url": "https://zernio.com/openapi-v2.json",
            "openapi_version": spec.get("openapi"),
            "api_version": spec.get("info", {}).get("version"),
            "server": (spec.get("servers") or [{}])[0].get("url"),
            "sha256": hashlib.sha256(openapi_path.read_bytes()).hexdigest(),
        },
        "totals": {
            "paths": len(spec.get("paths", {})),
            "operations": len(records),
            "groups": len(groups),
            "method_counts": dict(sorted(methods.items())),
            "cost_class_counts": dict(sorted(costs.items())),
            "pagination_counts": dict(sorted(pagination.items())),
            "idempotency_counts": dict(sorted(idempotency.items())),
            "api_key_only_operations": sum(r["api_key_only"] for r in records),
            "operations_replacing_v1": sum(bool(r["replaces_v1"]) for r in records),
        },
        "access_surface_coverage": {
            "rest_live_v2": len(records),
            "node_sdk_0_3_146": len(records),
            "python_sdk_1_5_112": len(records),
            "hosted_mcp_v2_dispatch": len(records),
            "cli_1_0_0": sum(bool(r["access"]["cli_1_0_0"]) for r in records),
            "cli_1_0_0_missing_from_live": sum(not r["access"]["cli_1_0_0"] for r in records),
            "dotnet_nuget_0_0_1597": "not current-complete for API v2; cataloged globally, not per-operation",
        },
    }

    (out / "catalog_metadata.json").write_text(
        json.dumps(meta, indent=2, sort_keys=True), encoding="utf-8"
    )
    (out / "openapi_v2_live_endpoints.json").write_text(
        json.dumps(records, indent=2, sort_keys=True), encoding="utf-8"
    )
    (out / "capability_groups.json").write_text(
        json.dumps(groups, indent=2, sort_keys=True), encoding="utf-8"
    )

    lines = [
        "# Zernio Infrastructure Capability Groups — 2026-12-10",
        "",
        f"Live API v2: **{len(records)} operations / {len(spec.get('paths', {}))} paths / {len(groups)} groups**.",
        "",
        "| Capability group | Ops | What it provides |",
        "|---|---:|---|",
    ]
    for g in groups:
        lines.append(f"| {g['group']} | {g['operation_count']} | {g['description']} |")
    lines += [
        "",
        "This catalog is intentionally unfiltered. It describes provider capability, not Vitreum product priority.",
    ]
    (out / "CAPABILITY_GROUPS.md").write_text("\n".join(lines) + "\n", encoding="utf-8")

    print(json.dumps(meta["totals"], indent=2))
    print(json.dumps(meta["access_surface_coverage"], indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
