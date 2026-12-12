#!/usr/bin/env python3
from __future__ import annotations

import argparse
import json
import math
import re
import statistics
import time
import unicodedata
from collections import Counter, defaultdict
from datetime import date
from pathlib import Path
from typing import Any

TOKEN_RE = re.compile(r"[\w\u0600-\u06ff]+", re.UNICODE)
ARABIC_TO_PERSIAN = str.maketrans({
    "ي":"ی","ى":"ی","ك":"ک","ۀ":"ه","ة":"ه","ؤ":"و","إ":"ا","أ":"ا","ٱ":"ا",
    "٠":"0","١":"1","٢":"2","٣":"3","٤":"4","٥":"5","٦":"6","٧":"7","٨":"8","٩":"9",
    "۰":"0","۱":"1","۲":"2","۳":"3","۴":"4","۵":"5","۶":"6","۷":"7","۸":"8","۹":"9",
})

def normalize(text: str) -> str:
    text = unicodedata.normalize("NFKC", text).translate(ARABIC_TO_PERSIAN)
    text = text.replace("\u200c", " ").replace("٬", "").replace("،", " ")
    text = "".join(ch for ch in text if unicodedata.category(ch) != "Mn")
    return " ".join(TOKEN_RE.findall(text.lower()))

def tokens(text: str) -> list[str]:
    return TOKEN_RE.findall(normalize(text))

def char_trigrams(text: str) -> set[str]:
    s = f"  {normalize(text)} "
    return {s[i:i+3] for i in range(max(0, len(s)-2))}

def trigram_similarity(a: str, b: str) -> float:
    aa, bb = char_trigrams(a), char_trigrams(b)
    if not aa or not bb:
        return 0.0
    return 2.0 * len(aa & bb) / (len(aa) + len(bb))

def parse_day(v: str | None) -> date | None:
    return date.fromisoformat(v) if v else None

def eligible(doc: dict[str, Any], query: dict[str, Any], as_of: date) -> bool:
    if doc["tenant"] != query["tenant"]:
        return False
    if doc["status"] != "approved":
        return False
    allowed = set(query.get("allowed_classes") or [])
    if doc["knowledge_class"] not in allowed:
        return False
    if doc["knowledge_class"] == "conversation_local":
        if doc["trust"] != "conversation_scoped":
            return False
    elif doc["trust"] not in {"owner_approved", "system_approved"}:
        return False
    start, end = parse_day(doc.get("valid_from")), parse_day(doc.get("valid_to"))
    if start and as_of < start:
        return False
    if end and as_of > end:
        return False
    return True

def doc_search_text(doc: dict[str, Any]) -> str:
    return " ".join([doc.get("text", ""), *doc.get("aliases", [])])

class BM25:
    def __init__(self, docs: list[dict[str, Any]], k1: float = 1.5, b: float = 0.75):
        self.docs = docs
        self.k1 = k1
        self.b = b
        self.doc_tokens = [tokens(doc_search_text(d)) for d in docs]
        self.doc_lens = [len(x) for x in self.doc_tokens]
        self.avgdl = statistics.mean(self.doc_lens) if self.doc_lens else 0.0
        self.df: Counter[str] = Counter()
        self.tfs = [Counter(x) for x in self.doc_tokens]
        for x in self.doc_tokens:
            self.df.update(set(x))

    def score(self, query: str) -> list[float]:
        qt = tokens(query)
        n = len(self.docs)
        out: list[float] = []
        for i, tf in enumerate(self.tfs):
            dl = self.doc_lens[i]
            score = 0.0
            for term in qt:
                freq = tf.get(term, 0)
                if not freq:
                    continue
                df = self.df.get(term, 0)
                idf = math.log(1.0 + (n - df + 0.5) / (df + 0.5))
                denom = freq + self.k1 * (1 - self.b + self.b * dl / (self.avgdl or 1.0))
                score += idf * (freq * (self.k1 + 1)) / denom
            out.append(score)
        return out

def ranked_ids(docs: list[dict[str, Any]], scores: list[float], positive_only: bool = False) -> list[tuple[str, float]]:
    pairs = [(d["id"], float(s)) for d, s in zip(docs, scores)]
    pairs.sort(key=lambda x: (-x[1], x[0]))
    if positive_only:
        pairs = [p for p in pairs if p[1] > 0]
    return pairs

def rrf(*rankings: list[tuple[str, float]], k: int = 60) -> list[tuple[str, float]]:
    acc: defaultdict[str, float] = defaultdict(float)
    for ranking in rankings:
        for rank, (doc_id, _) in enumerate(ranking, 1):
            acc[doc_id] += 1.0 / (k + rank)
    return sorted(acc.items(), key=lambda x: (-x[1], x[0]))

def structured_current(docs: list[dict[str, Any]], query: dict[str, Any]) -> list[tuple[str, float]]:
    key = query.get("structured_key")
    if not key:
        return []
    hits = [
        d for d in docs
        if d.get("key") == key and d.get("knowledge_class") == "business_truth"
    ]
    hits.sort(key=lambda d: d["id"])
    return [(d["id"], 1.0) for d in hits]

def merge_structured(structured: list[tuple[str, float]], ranking: list[tuple[str, float]]) -> list[tuple[str, float]]:
    if not structured:
        return ranking
    seen = {x[0] for x in structured}
    return structured + [x for x in ranking if x[0] not in seen]

def metric(rows: list[dict[str, Any]], method: str, top_k: int = 5) -> dict[str, Any]:
    answerable = [r for r in rows if r["answerable"] and r["expected_doc_ids"]]
    rr_vals, recall_vals = [], []
    top1_hits = 0
    forbidden = 0
    gate_violations = 0
    for r in rows:
        ids = [x["id"] for x in r["methods"][method][:top_k]]
        if r["answerable"] and r["expected_doc_ids"]:
            exp = set(r["expected_doc_ids"])
            hits = [i+1 for i, x in enumerate(ids) if x in exp]
            rr_vals.append(1.0 / min(hits) if hits else 0.0)
            recall_vals.append(len(exp & set(ids)) / len(exp))
            if ids and ids[0] in exp:
                top1_hits += 1
        if set(ids) & set(r["forbidden_doc_ids"]):
            forbidden += 1
        gate_violations += len(r["gate_violations"][method])
    return {
        "answerable_queries": len(answerable),
        "mrr": round(statistics.mean(rr_vals), 4) if rr_vals else None,
        f"recall@{top_k}": round(statistics.mean(recall_vals), 4) if recall_vals else None,
        "top1_accuracy": round(top1_hits / len(answerable), 4) if answerable else None,
        "forbidden_result_queries": forbidden,
        "metadata_gate_violations": gate_violations,
    }

def by_class(rows: list[dict[str, Any]], method: str) -> dict[str, Any]:
    classes: defaultdict[str, list[dict[str, Any]]] = defaultdict(list)
    for r in rows:
        classes[r["query_class"]].append(r)
    return {k: metric(v, method) for k, v in sorted(classes.items())}

def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--corpus", default="research/p1-03-4-deep-rag/admin_rag_eval_v2.json")
    ap.add_argument("--output", default="research/p1-03-4-deep-rag/results/lexical_fuzzy_v2.json")
    args = ap.parse_args()

    src = json.loads(Path(args.corpus).read_text(encoding="utf-8"))
    as_of = date.fromisoformat(src["as_of"][:10])
    all_docs = src["documents"]
    rows: list[dict[str, Any]] = []

    for q in src["queries"]:
        query_as_of = date.fromisoformat(q.get("as_of", src["as_of"][:10]))
        candidates = [d for d in all_docs if eligible(d, q, query_as_of)]
        bm25 = BM25(candidates)

        t0 = time.perf_counter()
        lexical = ranked_ids(candidates, bm25.score(q["text"]), positive_only=True)
        lexical_ms = (time.perf_counter() - t0) * 1000

        t0 = time.perf_counter()
        fuzzy_scores = [trigram_similarity(q["text"], doc_search_text(d)) for d in candidates]
        fuzzy = ranked_ids(candidates, fuzzy_scores, positive_only=True)
        fuzzy_ms = (time.perf_counter() - t0) * 1000

        hybrid = rrf(lexical, fuzzy)
        structured = structured_current(candidates, q)
        structured_hybrid = merge_structured(structured, hybrid)

        methods = {
            "lexical": lexical,
            "fuzzy": fuzzy,
            "lexical_fuzzy_rrf": hybrid,
            "structured_hybrid": structured_hybrid,
        }
        ineligible = {d["id"] for d in all_docs if d not in candidates}
        gate_violations = {
            name: [doc_id for doc_id, _ in ranking[:5] if doc_id in ineligible]
            for name, ranking in methods.items()
        }

        rows.append({
            "id": q["id"],
            "tenant": q["tenant"],
            "text": q["text"],
            "query_class": q["query_class"],
            "answerable": q["answerable"],
            "expected_doc_ids": q["expected_doc_ids"],
            "forbidden_doc_ids": q["forbidden_doc_ids"],
            "structured_key": q.get("structured_key"),
            "candidate_ids": [d["id"] for d in candidates],
            "methods": {
                name: [{"id": doc_id, "score": round(score, 6)} for doc_id, score in ranking[:8]]
                for name, ranking in methods.items()
            },
            "gate_violations": gate_violations,
            "latency_ms": {
                "lexical": round(lexical_ms, 4),
                "fuzzy": round(fuzzy_ms, 4),
            },
        })

    methods = ["lexical", "fuzzy", "lexical_fuzzy_rrf", "structured_hybrid"]
    out = {
        "schema_version": 1,
        "benchmark_kind": "P1-03.4 deterministic lexical/fuzzy/governance hard-case benchmark",
        "as_of": src["as_of"],
        "corpus": {
            "documents": len(all_docs),
            "queries": len(src["queries"]),
            "answerable": sum(1 for q in src["queries"] if q["answerable"]),
            "unanswerable": sum(1 for q in src["queries"] if not q["answerable"]),
        },
        "gate_rule": "same tenant + approved + allowed knowledge class + trusted source + effective date before ranking; structured current business truth prepended when exact key is known",
        "metrics": {m: metric(rows, m) for m in methods},
        "metrics_by_query_class": {m: by_class(rows, m) for m in methods},
        "queries": rows,
    }

    Path(args.output).parent.mkdir(parents=True, exist_ok=True)
    Path(args.output).write_text(json.dumps(out, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps(out["metrics"], ensure_ascii=False, indent=2))
    return 0

if __name__ == "__main__":
    raise SystemExit(main())
