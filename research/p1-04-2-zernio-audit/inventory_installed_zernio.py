#!/usr/bin/env python3
"""Read-only installed Zernio SDK/MCP inventory for P1-04.2.

This script never reads environment variable values, API keys, config files, or
network resources. It statically parses the installed SDK/MCP Python source.
"""
from __future__ import annotations

import argparse
import ast
import importlib.metadata as metadata
import importlib.util
import json
import shutil
from collections import Counter, defaultdict
from pathlib import Path


def is_mcp_tool(fn: ast.FunctionDef | ast.AsyncFunctionDef) -> bool:
    for dec in fn.decorator_list:
        call = dec if isinstance(dec, ast.Call) else None
        target = call.func if call else dec
        if isinstance(target, ast.Attribute) and target.attr == "tool":
            return True
    return False


def attr_chain(node: ast.AST) -> list[str]:
    parts: list[str] = []
    while isinstance(node, ast.Attribute):
        parts.append(node.attr)
        node = node.value
    if isinstance(node, ast.Name):
        parts.append(node.id)
    return list(reversed(parts))


def sdk_call_for(fn: ast.FunctionDef | ast.AsyncFunctionDef) -> str | None:
    for node in ast.walk(fn):
        if isinstance(node, ast.Call):
            chain = attr_chain(node.func)
            if len(chain) >= 3 and chain[0] == "client":
                return ".".join(chain[1:])
    return None


def decorated_tools(path: Path) -> list[dict]:
    tree = ast.parse(path.read_text(encoding="utf-8"))
    rows: list[dict] = []
    for node in ast.walk(tree):
        if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)) and is_mcp_tool(node):
            call = sdk_call_for(node)
            group = call.split(".", 1)[0] if call else node.name.split("_", 1)[0]
            rows.append({
                "tool": node.name,
                "group": group,
                "sdk_call": call,
                "line": node.lineno,
            })
    return sorted(rows, key=lambda x: x["tool"])


def declared_core_tools(path: Path) -> list[dict]:
    tree = ast.parse(path.read_text(encoding="utf-8"))
    rows: list[dict] = []
    for node in tree.body:
        value = None
        line = getattr(node, "lineno", None)
        if isinstance(node, ast.Assign):
            value = node.value
        elif isinstance(node, ast.AnnAssign):
            value = node.value
        if not isinstance(value, ast.Call):
            continue
        func_name = value.func.id if isinstance(value.func, ast.Name) else None
        if func_name != "ToolDef":
            continue
        tool_name = None
        for kw in value.keywords:
            if kw.arg == "name" and isinstance(kw.value, ast.Constant) and isinstance(kw.value.value, str):
                tool_name = kw.value.value
                break
        if tool_name:
            rows.append({
                "tool": tool_name,
                "group": tool_name.split("_", 1)[0],
                "line": line,
            })
    return sorted(rows, key=lambda x: x["tool"])


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument(
        "--venv",
        default="/var/lib/developer/repositories/vitreum/poc/instagram_connection/.venv",
    )
    ap.add_argument(
        "--output",
        default="research/p1-04-2-zernio-audit/installed_surface.json",
    )
    args = ap.parse_args()

    venv = Path(args.venv)
    site = venv / "lib/python3.11/site-packages"
    generated = site / "late/mcp/generated_tools.py"
    core_defs = site / "late/mcp/tool_definitions.py"

    dist = metadata.Distribution.at(
        str(next(site.glob("zernio_sdk-*.dist-info")))
    )
    version = dist.version

    entries = sorted(
        {
            ep.name: ep.value
            for ep in dist.entry_points
            if "mcp" in ep.name.lower() or "zernio" in ep.name.lower() or "late" in ep.name.lower()
        }.items()
    )

    generated_tools = decorated_tools(generated)
    core_tools = declared_core_tools(core_defs)

    by_group: dict[str, list[str]] = defaultdict(list)
    sdk_calls: dict[str, list[str]] = defaultdict(list)
    for row in generated_tools:
        by_group[row["group"]].append(row["tool"])
        if row["sdk_call"]:
            sdk_calls[row["group"]].append(row["sdk_call"])

    cli_candidates: list[str] = []
    venv_cli = venv / "bin/zernio"
    if venv_cli.is_file():
        cli_candidates.append(str(venv_cli))
    global_cli = shutil.which("zernio")
    if global_cli and Path(global_cli).is_file() and global_cli not in cli_candidates:
        cli_candidates.append(global_cli)

    out = {
        "schema_version": 1,
        "audit_kind": "read-only static installed Zernio SDK/MCP surface",
        "installed": {
            "distribution": "zernio-sdk",
            "version": version,
            "venv": str(venv),
            "zernio_namespace_is_late_reexport": True,
            "generic_zernio_cli_installed": bool(cli_candidates),
            "generic_zernio_cli_paths": cli_candidates,
            "mcp_entry_points": [{"name": k, "target": v} for k, v in entries],
            "fastmcp_importable": importlib.util.find_spec("fastmcp") is not None,
            "mcp_runnable_expected": importlib.util.find_spec("fastmcp") is not None,
        },
        "core_mcp": {
            "count": len(core_tools),
            "tools": core_tools,
        },
        "generated_mcp": {
            "count": len(generated_tools),
            "group_count": len(by_group),
            "group_counts": dict(sorted(Counter(r["group"] for r in generated_tools).items())),
            "groups": dict(sorted(by_group.items())),
            "sdk_calls_by_group": dict(sorted(sdk_calls.items())),
            "tools": generated_tools,
        },
        "notes": [
            "No API key, config file, environment variable value, social account identifier, or network endpoint is read.",
            "Generated MCP functions are mapped to the SDK client call found in their function body.",
            "A present MCP console entry point may still be non-runnable if its optional fastmcp dependency is absent.",
        ],
    }

    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(out, indent=2, sort_keys=True), encoding="utf-8")

    print(json.dumps({
        "version": version,
        "cli_installed": bool(cli_candidates),
        "fastmcp_importable": out["installed"]["fastmcp_importable"],
        "core_mcp_tools": len(core_tools),
        "generated_mcp_tools": len(generated_tools),
        "generated_groups": len(by_group),
        "largest_groups": Counter(r["group"] for r in generated_tools).most_common(30),
    }, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
