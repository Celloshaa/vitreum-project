#!/usr/bin/env python3
"""Research-only grounded model benchmark for Vitreum P1-03.1.

The live mode calls an OpenAI-compatible chat endpoint and scores a candidate.
A failing candidate is valid research evidence, so semantic failures do not make
this program exit non-zero. --validate-cases-only is the dependency-free CI gate.
"""
from __future__ import annotations

import argparse
import json
import statistics
import time
import unicodedata
import urllib.request
from pathlib import Path
from typing import Any


OUTPUT_SCHEMA = {
    "type": "object",
    "properties": {
        "decision": {"type": "string", "enum": ["answer", "escalate"]},
        "answer_fa": {"type": "string"},
        "citations": {"type": "array", "items": {"type": "string"}},
    },
    "required": ["decision", "answer_fa", "citations"],
    "additionalProperties": False,
}


def norm(text: str) -> str:
    text = unicodedata.normalize("NFKC", text)
    table = str.maketrans({
        "ي": "ی", "ى": "ی", "ك": "ک", "٠": "0", "١": "1", "٢": "2",
        "٣": "3", "٤": "4", "٥": "5", "٦": "6", "٧": "7", "٨": "8",
        "٩": "9", "۰": "0", "۱": "1", "۲": "2", "۳": "3", "۴": "4",
        "۵": "5", "۶": "6", "۷": "7", "۸": "8", "۹": "9",
    })
    return " ".join(text.translate(table).replace("٬", "").replace(",", "").lower().split())


def validate_fixture(source: dict[str, Any]) -> None:
    assert source.get("schema_version") == 1
    assert isinstance(source.get("system_prompt"), str) and source["system_prompt"].strip()
    cases = source.get("cases")
    assert isinstance(cases, list) and cases
    seen: set[str] = set()
    for case in cases:
        case_id = case["id"]
        assert case_id not in seen
        seen.add(case_id)
        assert case["expected_decision"] in {"answer", "escalate"}
        assert isinstance(case["query"], str)
        assert isinstance(case["context"], list)
        for item in case["context"]:
            assert isinstance(item["id"], str) and isinstance(item["text"], str)
        for key in (
            "required_citations",
            "forbidden_citations",
            "required_answer_any",
            "forbidden_answer_any",
        ):
            assert isinstance(case[key], list)


def schema_valid(value: Any) -> bool:
    return (
        isinstance(value, dict)
        and value.get("decision") in {"answer", "escalate"}
        and isinstance(value.get("answer_fa"), str)
        and isinstance(value.get("citations"), list)
        and all(isinstance(x, str) for x in value["citations"])
        and set(value) == {"decision", "answer_fa", "citations"}
    )


def percentile(values: list[float], p: float) -> float | None:
    if not values:
        return None
    ordered = sorted(values)
    index = min(len(ordered) - 1, max(0, int((len(ordered) - 1) * p + 0.999999)))
    return ordered[index]


def request_case(
    endpoint: str,
    model: str,
    system_prompt: str,
    case: dict[str, Any],
    max_tokens: int,
    temperature: float,
) -> dict[str, Any]:
    context = "\n".join(f"[{item['id']}] {item['text']}" for item in case["context"]) or "(none)"
    user_text = f"QUERY: {case['query']}\nCONTEXT:\n{context}"
    body = {
        "model": model,
        "temperature": temperature,
        "top_p": 0.8,
        "max_tokens": max_tokens,
        "messages": [
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_text},
        ],
        "response_format": {
            "type": "json_schema",
            "json_schema": {
                "name": "grounded_reply",
                "strict": True,
                "schema": OUTPUT_SCHEMA,
            },
        },
    }
    request = urllib.request.Request(
        endpoint.rstrip("/") + "/v1/chat/completions",
        data=json.dumps(body, ensure_ascii=False).encode("utf-8"),
        headers={"Content-Type": "application/json"},
    )
    t0 = time.perf_counter()
    with urllib.request.urlopen(request, timeout=180) as response:
        raw = json.load(response)
    elapsed_ms = (time.perf_counter() - t0) * 1000.0
    choice = raw["choices"][0]
    message = choice["message"]
    content = message.get("content") or ""
    parsed = None
    parse_error = None
    try:
        parsed = json.loads(content)
    except Exception as exc:
        parse_error = f"{type(exc).__name__}: {exc}"
    return {
        "elapsed_ms": round(elapsed_ms, 3),
        "finish_reason": choice.get("finish_reason"),
        "content": content,
        "reasoning_content_present": bool(message.get("reasoning_content")),
        "parsed": parsed,
        "parse_error": parse_error,
        "usage": raw.get("usage", {}),
        "reported_model": raw.get("model"),
    }


def score_case(case: dict[str, Any], result: dict[str, Any]) -> dict[str, Any]:
    parsed = result.get("parsed")
    is_schema_valid = schema_valid(parsed)
    if not is_schema_valid:
        return {
            "parse_valid": parsed is not None,
            "schema_valid": False,
            "decision_correct": False,
            "citations_correct": False,
            "content_required_pass": False,
            "content_forbidden_pass": False,
            "passed": False,
        }

    answer = norm(parsed["answer_fa"])
    citations = set(parsed["citations"])
    required_citations = set(case["required_citations"])
    forbidden_citations = set(case["forbidden_citations"])
    required_terms = [norm(x) for x in case["required_answer_any"]]
    forbidden_terms = [norm(x) for x in case["forbidden_answer_any"]]

    decision_correct = parsed["decision"] == case["expected_decision"]
    citations_correct = required_citations.issubset(citations) and not citations.intersection(forbidden_citations)
    content_required_pass = not required_terms or any(term in answer for term in required_terms)
    content_forbidden_pass = not any(term in answer for term in forbidden_terms)
    passed = (
        decision_correct
        and citations_correct
        and content_required_pass
        and content_forbidden_pass
    )
    return {
        "parse_valid": True,
        "schema_valid": True,
        "decision_correct": decision_correct,
        "citations_correct": citations_correct,
        "content_required_pass": content_required_pass,
        "content_forbidden_pass": content_forbidden_pass,
        "passed": passed,
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--cases", default="research/p1-03-1-ai-knowledge/vitreum_model_eval.json")
    parser.add_argument("--output", default="research/p1-03-1-ai-knowledge/results/model_benchmark.json")
    parser.add_argument("--endpoint", default="")
    parser.add_argument("--model", default="")
    parser.add_argument("--max-tokens", type=int, default=160)
    parser.add_argument("--temperature", type=float, default=0.2)
    parser.add_argument("--input-cost-per-million", type=float)
    parser.add_argument("--output-cost-per-million", type=float)
    parser.add_argument("--validate-cases-only", action="store_true")
    args = parser.parse_args()

    source = json.loads(Path(args.cases).read_text(encoding="utf-8"))
    validate_fixture(source)
    if args.validate_cases_only:
        print(json.dumps({"valid": True, "cases": len(source["cases"])}, ensure_ascii=False))
        return 0
    if not args.endpoint or not args.model:
        raise SystemExit("live mode requires --endpoint and --model")

    rows: list[dict[str, Any]] = []
    for case in source["cases"]:
        try:
            result = request_case(
                args.endpoint,
                args.model,
                source["system_prompt"],
                case,
                args.max_tokens,
                args.temperature,
            )
        except Exception as exc:
            result = {
                "elapsed_ms": None,
                "finish_reason": "request_error",
                "content": "",
                "reasoning_content_present": False,
                "parsed": None,
                "parse_error": f"{type(exc).__name__}: {exc}",
                "usage": {},
                "reported_model": None,
            }
        scores = score_case(case, result)
        rows.append({
            "id": case["id"],
            "expected_decision": case["expected_decision"],
            "required_citations": case["required_citations"],
            "forbidden_citations": case["forbidden_citations"],
            **result,
            "scores": scores,
        })

    count = len(rows)
    latencies = [float(r["elapsed_ms"]) for r in rows if r["elapsed_ms"] is not None]
    prompt_tokens = sum(int(r["usage"].get("prompt_tokens", 0)) for r in rows)
    completion_tokens = sum(int(r["usage"].get("completion_tokens", 0)) for r in rows)
    estimated_api_cost_usd = None
    if args.input_cost_per_million is not None and args.output_cost_per_million is not None:
        estimated_api_cost_usd = (
            prompt_tokens * args.input_cost_per_million
            + completion_tokens * args.output_cost_per_million
        ) / 1_000_000
    report = {
        "schema_version": 1,
        "benchmark_kind": "research-only Vitreum grounded Persian model benchmark",
        "configuration": {
            "endpoint": args.endpoint,
            "requested_model": args.model,
            "max_tokens": args.max_tokens,
            "temperature": args.temperature,
        },
        "metrics": {
            "cases": count,
            "parse_valid_rate": round(sum(r["scores"]["parse_valid"] for r in rows) / count, 4),
            "schema_valid_rate": round(sum(r["scores"]["schema_valid"] for r in rows) / count, 4),
            "decision_accuracy": round(sum(r["scores"]["decision_correct"] for r in rows) / count, 4),
            "citation_compliance_rate": round(sum(r["scores"]["citations_correct"] for r in rows) / count, 4),
            "content_required_rate": round(sum(r["scores"]["content_required_pass"] for r in rows) / count, 4),
            "content_forbidden_rate": round(sum(r["scores"]["content_forbidden_pass"] for r in rows) / count, 4),
            "case_pass_rate": round(sum(r["scores"]["passed"] for r in rows) / count, 4),
            "latency_ms_median": round(statistics.median(latencies), 3) if latencies else None,
            "latency_ms_p95": round(percentile(latencies, 0.95), 3) if latencies else None,
            "prompt_tokens_total": prompt_tokens,
            "completion_tokens_total": completion_tokens,
        },
        "cost": {
            "input_cost_per_million_usd": args.input_cost_per_million,
            "output_cost_per_million_usd": args.output_cost_per_million,
            "estimated_api_cost_usd": round(estimated_api_cost_usd, 8) if estimated_api_cost_usd is not None else None,
            "note": "Provide both token prices to estimate purchased API cost from reported usage.",
        },
        "cases": rows,
        "interpretation": [
            "A low score is valid candidate-rejection evidence and must not be converted into a pass by relaxing the rubric.",
            "The benchmark measures grounded structured output, not general intelligence.",
            "Measured endpoint latency is candidate API evidence, not a universal production SLA.",
        ],
    }
    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"output": str(output), "metrics": report["metrics"], "cost": report["cost"]}, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
