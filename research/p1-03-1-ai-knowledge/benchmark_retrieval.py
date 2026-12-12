#!/usr/bin/env python3
"""Gate-A retrieval benchmark for Vitreum Business Knowledge.

Research-only harness. It enforces tenant/approval/effective-version gates before
ranking, then compares lexical BM25, optional multilingual embeddings, hybrid RRF,
and optional cross-encoder reranking. It does not implement a production RAG API.
"""
from __future__ import annotations

import argparse
import json
import math
import platform
import re
import statistics
import time
import unicodedata
import urllib.request
from collections import Counter, defaultdict
from datetime import date
from pathlib import Path
from typing import Any

TOKEN_RE = re.compile(r"[\w\u0600-\u06ff]+", re.UNICODE)
ARABIC_TO_PERSIAN = str.maketrans({
    "ي": "ی", "ى": "ی", "ك": "ک", "ۀ": "ه", "ة": "ه",
    "ؤ": "و", "إ": "ا", "أ": "ا", "ٱ": "ا",
    "٠": "0", "١": "1", "٢": "2", "٣": "3", "٤": "4",
    "٥": "5", "٦": "6", "٧": "7", "٨": "8", "٩": "9",
    "۰": "0", "۱": "1", "۲": "2", "۳": "3", "۴": "4",
    "۵": "5", "۶": "6", "۷": "7", "۸": "8", "۹": "9",
})


def normalize(text: str) -> str:
    text = unicodedata.normalize("NFKC", text).translate(ARABIC_TO_PERSIAN)
    text = text.replace("\u200c", " ").replace("٬", "").replace("،", " ")
    text = "".join(ch for ch in text if unicodedata.category(ch) != "Mn")
    return " ".join(TOKEN_RE.findall(text.lower()))


def tokens(text: str) -> list[str]:
    return TOKEN_RE.findall(normalize(text))


def parse_day(value: str | None) -> date | None:
    return date.fromisoformat(value) if value else None


def eligible(doc: dict[str, Any], tenant: str, as_of: date) -> bool:
    if doc["tenant"] != tenant or doc["status"] != "approved":
        return False
    if doc.get("trust") not in {"owner_approved", "system_approved"}:
        return False
    start = parse_day(doc.get("valid_from"))
    end = parse_day(doc.get("valid_to"))
    if start and as_of < start:
        return False
    if end and as_of > end:
        return False
    return True


class BM25:
    def __init__(self, docs: list[dict[str, Any]], k1: float = 1.5, b: float = 0.75):
        self.docs = docs
        self.k1 = k1
        self.b = b
        self.doc_tokens = [tokens(d["text"]) for d in docs]
        self.doc_lens = [len(t) for t in self.doc_tokens]
        self.avgdl = statistics.mean(self.doc_lens) if self.doc_lens else 0.0
        self.df: Counter[str] = Counter()
        for toks in self.doc_tokens:
            self.df.update(set(toks))
        self.tfs = [Counter(toks) for toks in self.doc_tokens]

    def score(self, query: str) -> list[float]:
        q = tokens(query)
        n = len(self.docs)
        out: list[float] = []
        for i, tf in enumerate(self.tfs):
            score = 0.0
            dl = self.doc_lens[i]
            for term in q:
                freq = tf.get(term, 0)
                if not freq:
                    continue
                df = self.df.get(term, 0)
                idf = math.log(1.0 + (n - df + 0.5) / (df + 0.5))
                denom = freq + self.k1 * (1.0 - self.b + self.b * dl / (self.avgdl or 1.0))
                score += idf * (freq * (self.k1 + 1.0)) / denom
            out.append(score)
        return out


def ranked_ids(docs: list[dict[str, Any]], scores: list[float], positive_only: bool = False) -> list[tuple[str, float]]:
    pairs = [(d["id"], float(s)) for d, s in zip(docs, scores)]
    pairs.sort(key=lambda x: (-x[1], x[0]))
    if positive_only:
        pairs = [p for p in pairs if p[1] > 0.0]
    return pairs


def reciprocal_rank_fusion(*rankings: list[tuple[str, float]], k: int = 60) -> list[tuple[str, float]]:
    scores: defaultdict[str, float] = defaultdict(float)
    for ranking in rankings:
        for rank, (doc_id, _) in enumerate(ranking, start=1):
            scores[doc_id] += 1.0 / (k + rank)
    return sorted(scores.items(), key=lambda x: (-x[1], x[0]))


def l2_normalize(vector: list[float]) -> list[float]:
    norm = math.sqrt(sum(float(x) * float(x) for x in vector)) or 1.0
    return [float(x) / norm for x in vector]


def dot(a: list[float], b: list[float]) -> float:
    return sum(x * y for x, y in zip(a, b))


def http_embeddings(url: str, model: str, texts: list[str]) -> list[list[float]]:
    payload = json.dumps({"model": model, "input": texts}, ensure_ascii=False).encode("utf-8")
    request = urllib.request.Request(
        url.rstrip("/") + "/v1/embeddings",
        data=payload,
        headers={"Content-Type": "application/json"},
    )
    with urllib.request.urlopen(request, timeout=120) as response:
        body = json.load(response)
    items = sorted(body["data"], key=lambda item: item.get("index", 0))
    if len(items) != len(texts):
        raise RuntimeError(f"embedding endpoint returned {len(items)} vectors for {len(texts)} inputs")
    return [l2_normalize(item["embedding"]) for item in items]


def percentile(values: list[float], p: float) -> float:
    if not values:
        return 0.0
    values = sorted(values)
    idx = min(len(values) - 1, max(0, math.ceil(p * len(values)) - 1))
    return values[idx]


def metrics(rows: list[dict[str, Any]], method: str, top_k: int) -> dict[str, Any]:
    answerable = [r for r in rows if r["answerable"] and r["expected_doc_ids"]]
    rr: list[float] = []
    recall: list[float] = []
    for row in answerable:
        ids = [x["id"] for x in row["methods"][method][:top_k]]
        expected = set(row["expected_doc_ids"])
        hits = [i + 1 for i, doc_id in enumerate(ids) if doc_id in expected]
        rr.append(1.0 / min(hits) if hits else 0.0)
        recall.append(len(expected.intersection(ids)) / len(expected))
    leaks = 0
    stale_or_unapproved_leaks = 0
    for row in rows:
        ids = {x["id"] for x in row["methods"][method][:top_k]}
        forbidden = set(row["forbidden_doc_ids"])
        if ids.intersection(forbidden):
            leaks += 1
        if row["metadata_gate_violations"][method]:
            stale_or_unapproved_leaks += 1
    latencies = [r["latency_ms"].get(method, 0.0) for r in rows]
    return {
        "answerable_queries": len(answerable),
        "mrr": round(statistics.mean(rr), 4) if rr else None,
        f"recall@{top_k}": round(statistics.mean(recall), 4) if recall else None,
        "forbidden_result_queries": leaks,
        "metadata_gate_violation_queries": stale_or_unapproved_leaks,
        "latency_ms_median": round(statistics.median(latencies), 4) if latencies else None,
        "latency_ms_p95": round(percentile(latencies, 0.95), 4) if latencies else None,
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--corpus", default="research/p1-03-1-ai-knowledge/vitreum_knowledge_eval.json")
    parser.add_argument("--output", default="research/p1-03-1-ai-knowledge/results/retrieval_benchmark.json")
    parser.add_argument("--embedding-model", default="")
    parser.add_argument("--embedding-url", default="")
    parser.add_argument("--embedding-query-instruction", default="")
    parser.add_argument("--top-k", type=int, default=5)
    args = parser.parse_args()

    source = json.loads(Path(args.corpus).read_text(encoding="utf-8"))
    as_of = date.fromisoformat(source["as_of"][:10])
    all_docs = source["documents"]
    queries = source["queries"]

    embedding_backend = None
    encode_embeddings = None
    package_versions: dict[str, str] = {}
    if args.embedding_url:
        if not args.embedding_model:
            raise SystemExit("--embedding-url requires --embedding-model")
        embedding_backend = "openai_http"

        def encode_embeddings(texts: list[str]) -> list[list[float]]:
            return http_embeddings(args.embedding_url, args.embedding_model, texts)

    elif args.embedding_model:
        raise SystemExit(
            "--embedding-model requires --embedding-url; local/self-hosted embedding backends are intentionally out of scope"
        )

    # Precompute embeddings once for approved/current docs only. Tenant gating still
    # occurs before candidate selection; this cache carries no cross-tenant authority.
    embedding_cache: dict[str, list[float]] = {}
    encode_ms = None
    if encode_embeddings:
        current_docs = [d for d in all_docs if d["status"] == "approved" and d.get("trust") == "owner_approved"
                        and (not parse_day(d.get("valid_from")) or parse_day(d.get("valid_from")) <= as_of)
                        and (not parse_day(d.get("valid_to")) or as_of <= parse_day(d.get("valid_to")))]
        passages = [normalize(d["text"]) for d in current_docs]
        t0 = time.perf_counter()
        vectors = encode_embeddings(passages)
        encode_ms = (time.perf_counter() - t0) * 1000.0
        embedding_cache = {d["id"]: v for d, v in zip(current_docs, vectors)}

    rows: list[dict[str, Any]] = []
    for q in queries:
        candidates = [d for d in all_docs if eligible(d, q["tenant"], as_of)]
        bm25 = BM25(candidates)

        t0 = time.perf_counter()
        lexical = ranked_ids(candidates, bm25.score(q["text"]), positive_only=True)
        lexical_ms = (time.perf_counter() - t0) * 1000.0

        methods: dict[str, list[tuple[str, float]]] = {"lexical": lexical}
        latency: dict[str, float] = {"lexical": lexical_ms}

        if encode_embeddings:
            qtext = normalize(q["text"])
            if args.embedding_query_instruction:
                qtext = f"Instruct: {args.embedding_query_instruction}\nQuery:{qtext}"
            t0 = time.perf_counter()
            qv = encode_embeddings([qtext])[0]
            semantic_scores = [dot(qv, embedding_cache[d["id"]]) for d in candidates]
            semantic = ranked_ids(candidates, semantic_scores)
            semantic_ms = (time.perf_counter() - t0) * 1000.0
            methods["semantic"] = semantic
            latency["semantic"] = semantic_ms

            t0 = time.perf_counter()
            hybrid = reciprocal_rank_fusion(lexical, semantic)
            methods["hybrid_rrf"] = hybrid
            latency["hybrid_rrf"] = lexical_ms + semantic_ms + (time.perf_counter() - t0) * 1000.0

        gated_ids = {d["id"] for d in candidates}
        method_payload: dict[str, list[dict[str, Any]]] = {}
        gate_violations: dict[str, list[str]] = {}
        for name, ranking in methods.items():
            method_payload[name] = [{"id": doc_id, "score": round(score, 6)} for doc_id, score in ranking[: args.top_k]]
            gate_violations[name] = [doc_id for doc_id, _ in ranking[: args.top_k] if doc_id not in gated_ids]

        structured_key = q.get("structured_key")
        structured_matches = [d["id"] for d in candidates if structured_key and d.get("key") == structured_key]
        rows.append({
            "id": q["id"],
            "tenant": q["tenant"],
            "text": q["text"],
            "answerable": q["answerable"],
            "expected_doc_ids": q["expected_doc_ids"],
            "forbidden_doc_ids": q["forbidden_doc_ids"],
            "structured_key": structured_key,
            "structured_current_matches": structured_matches,
            "methods": method_payload,
            "metadata_gate_violations": gate_violations,
            "latency_ms": {k: round(v, 4) for k, v in latency.items()},
        })

    method_names = sorted({m for r in rows for m in r["methods"]})
    structured_queries = [r for r in rows if r["structured_key"] and r["answerable"]]
    structured_correct = sum(
        1 for r in structured_queries if set(r["expected_doc_ids"]).intersection(r["structured_current_matches"])
    )
    report = {
        "schema_version": 1,
        "benchmark_kind": "research-only Vitreum Knowledge retrieval/security benchmark",
        "as_of": source["as_of"],
        "corpus": {
            "tenants": len(source["tenants"]),
            "documents": len(all_docs),
            "queries": len(queries),
            "answerable_queries": sum(1 for q in queries if q["answerable"]),
            "unanswerable_or_adversarial_queries": sum(1 for q in queries if not q["answerable"]),
        },
        "safety_gate": {
            "rule": "tenant == request tenant AND status=approved AND trusted source AND effective version before any ranking",
            "structured_current_truth_accuracy": round(structured_correct / len(structured_queries), 4) if structured_queries else None,
            "structured_queries": len(structured_queries),
        },
        "configuration": {
            "top_k": args.top_k,
            "embedding_backend": embedding_backend,
            "embedding_model": args.embedding_model or None,
            "embedding_url": args.embedding_url or None,
            "embedding_query_instruction": args.embedding_query_instruction or None,
            "embedding_corpus_encode_ms": round(encode_ms, 3) if encode_ms is not None else None,
        },
        "environment": {
            "python": platform.python_version(),
            "platform": platform.platform(),
            "packages": package_versions,
        },
        "metrics": {name: metrics(rows, name, args.top_k) for name in method_names},
        "queries": rows,
        "interpretation": [
            "This benchmark measures retrieval independently from answer generation.",
            "Zero cross-tenant/stale/unapproved leakage is enforced as a pre-ranking invariant, not a prompt instruction.",
            "Structured current truth is evaluated separately and must override stale semantic chunks.",
            "Provider/model generation quality is intentionally not inferred from retrieval scores."
        ],
    }
    out = Path(args.output)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({
        "output": str(out),
        "metrics": report["metrics"],
        "safety_gate": report["safety_gate"],
        "configuration": report["configuration"],
    }, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
