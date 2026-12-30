#!/usr/bin/env python3
"""Seed Development fixtures through validated storage/real embeddings, without LLM teaching.

Personalization is applied explicitly here; scenario execution never changes it.
Uses the existing authenticated simulation endpoint. No social platform I/O.
"""
import argparse
import importlib.util
import json
import sys
from pathlib import Path


spec = importlib.util.spec_from_file_location(
    "conversation_scenarios", Path(__file__).with_name("run-conversation-scenarios.py"))
scenarios = importlib.util.module_from_spec(spec)
spec.loader.exec_module(scenarios)


def run(args):
    origin = scenarios.urllib.parse.urlparse(args.base_url)
    if origin.scheme not in ("http", "https") or not origin.netloc:
        raise scenarios.ScenarioError("--base-url must be an absolute http(s) origin")
    fixture = json.loads(Path(args.fixture).read_text(encoding="utf-8"))
    statements = fixture.get("knowledgeBase")
    personalization = fixture.get("personalization")
    if not isinstance(statements, list) or not statements or any(
            not isinstance(item, str) or not item.strip() for item in statements):
        raise scenarios.ScenarioError("fixture requires nonempty knowledgeBase statements")
    if not isinstance(personalization, dict):
        raise scenarios.ScenarioError("fixture requires personalization")
    client = scenarios.ApiClient(args.base_url, scenarios.read_session_token(Path(args.session_file)))
    if not client.request_json("GET", "/api/auth/session").get("authenticated"):
        raise scenarios.ScenarioError("session is not authenticated")
    result = client.request_json("POST", "/api/internal/simulation/turn", json_body={
        "mode": "seed_knowledge", "knowledgeStatements": statements,
    })
    client.request_json("PATCH", "/api/personalization", json_body=personalization)
    print(f"fixture ready: created={result.get('created')} ready={result.get('ready')}", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base-url", default="http://127.0.0.1:5056")
    parser.add_argument("--session-file", required=True)
    parser.add_argument("--fixture", default=str(scenarios.DEFAULT_FIXTURE))
    try:
        run(parser.parse_args())
    except (scenarios.ScenarioError, scenarios.ApiError, OSError, ValueError) as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
