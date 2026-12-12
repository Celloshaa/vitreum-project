# ADR — Phase-1 Admin RAG: PostgreSQL Hybrid Retrieval with Qwen3 Embeddings

Status: **Recommended by P1-03.4; implementation acceptance required**
Date: 2026-12-09
Task: `P1-03.4`

## Context

Vitreum Admin needs grounded answers over tenant Business Knowledge in Persian, English and mixed language while preserving:
- current approved Business Truth;
- tenant isolation;
- effective-time/version semantics;
- explicit owner governance;
- prompt-injection resistance at the product boundary;
- low operating cost and low infrastructure complexity.

P1-03.1 directly measured lexical, Qwen3 semantic and lexical+dense RRF retrieval. P1-03.4 added typo/fuzzy, conversation-local, pending-change, effective-time and high-risk Admin cases.

## Decision

Use PostgreSQL as the single durable Knowledge authority.

The Phase-1 retrieval pipeline is:

```
normalize
 -> tenant/class/approval/trust/effective-time gate
 -> exact current structured truth
 -> PostgreSQL FTS
 -> pg_trgm fuzzy retrieval
 -> pgvector dense retrieval
 -> RRF
 -> structured-truth precedence/dedup
 -> <= ~6 KnowledgeEvidence
```

Use:
- `Qwen3-Embedding-0.6B`;
- 1024 dimensions;
- cosine similarity;
- first hosted route: Cloudflare Workers AI `@cf/qwen/qwen3-embedding-0.6b`;
- one provider-level golden compatibility run before production binding.

Do not add a reranker in the Phase-1 baseline.

Start pgvector with exact filtered vector search for correctness/simplicity; enable ANN/HNSW only when representative scale evidence requires it.

## Evidence

Prior direct P1-03.1 benchmark:
- lexical MRR 0.8500 / Recall@5 0.9500;
- Qwen3 semantic MRR 0.8667 / Recall@5 1.0000;
- lexical+dense RRF MRR 0.9417 / Recall@5 1.0000;
- zero forbidden/gate violations.

P1-03.4 hard-case benchmark:
- lexical MRR 0.7424 / Recall@5 0.8182;
- trigram fuzzy MRR 0.9697 / Recall@5 1.0000;
- structured+lexical/fuzzy MRR 0.9773 / Recall@5 1.0000;
- zero forbidden/gate violations.

The fuzzy path still misranks a pregnancy/contraindication semantic query, while prior dense retrieval handled that class. Therefore fuzzy and dense retrieval are complementary.

The prior dense+RRF corpus already has Recall@5 1.0 with only two top-1 misses. A reranker cannot improve recall there and has at most 0.0583 MRR headroom, which does not justify another model/runtime surface today.

## Consequences

Positive:
- one database/backup/isolation authority;
- deterministic truth precedence;
- strong Persian typo handling without requiring an LLM rewrite;
- semantic retrieval for paraphrase/high-risk meaning;
- negligible embedding inference cost at expected Admin scale;
- provider remains replaceable.

Tradeoffs:
- PostgreSQL search/index tuning must be measured in the hosted environment;
- exact Cloudflare serving behavior must pass the committed corpus once;
- very large future corpora may eventually justify HNSW or a dedicated retrieval service.

## Rejected alternatives

### Dedicated vector database now

Rejected because no current recall/latency/scale evidence requires another data lifecycle, backup plane or tenant-isolation surface.

### FTS/fuzzy only

Rejected because the high-risk semantic pregnancy case demonstrates a real meaning-retrieval failure.

### Dense only

Rejected because deterministic structured truth, lexical exact matches and typo robustness are independently valuable and cheaper.

### Reranker now

Rejected because measured Recall@5 is already 1.0 and ranking headroom is small.

### Model-managed memory / embedding all conversations

Rejected because Conversation State and Business Truth are separate product authorities. Conversation-derived information becomes permanent knowledge only through `KnowledgeChangeProposal` and approval.

## Revisit triggers

Reopen this ADR only if:
- accepted golden Recall@5 falls below 0.98;
- high-risk expected evidence is repeatedly absent from top 5;
- PostgreSQL filtered vector latency exceeds the accepted SLO at representative scale;
- exact vector scans no longer meet scale needs;
- a reranker shows material answer-quality gain on the same accepted corpus;
- production privacy/provider policy disqualifies the selected embedding route.
