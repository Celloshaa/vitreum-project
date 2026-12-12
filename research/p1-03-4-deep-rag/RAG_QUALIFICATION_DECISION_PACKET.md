# P1-03.4 — Admin RAG / Business Knowledge Qualification Decision Packet

Status: **research gate complete — implementation recommendation for P1-03**
Date: 2026-12-09
Shrimp task: `2d090cfb-e53b-4fcc-a44d-7bc620b42669`
Worker branch: `task/p1-03-4-deep-rag`
Prior measured baseline: P1-03.1 commit `39eb4742214a11caac227122e08831ce1a274104`

## 1. Executive decision

Phase-1 Admin should use a **PostgreSQL-first, evidence-gated hybrid RAG** design with no separate vector database, no agent framework, and no reranker in the baseline.

The retrieval path is:

1. deterministic Persian/mixed-language normalization;
2. authorization is resolved by the calling domain; Knowledge still partitions every query by tenant;
3. tenant + allowed knowledge class + approval + trust + effective-time gates **before ranking**;
4. exact current structured Business Truth lookup for known semantic keys;
5. PostgreSQL FTS over normalized text;
6. `pg_trgm` similarity over normalized text and tenant-scoped aliases for typos/loanwords/service names;
7. pgvector dense retrieval using one evaluated embedding profile;
8. RRF fusion of lexical/fuzzy/dense rankings;
9. structured current truth is prepended/authoritative when a requested fact key is resolved;
10. return at most ~6 deduplicated `KnowledgeEvidence` records to Admin; evidence is data, never policy or authorization.

**Recommended embedding profile for P1-03:** Qwen3-Embedding-0.6B, 1024 dimensions, cosine similarity, task-specific English retrieval instruction. For the first hosted implementation, use Cloudflare Workers AI model `@cf/qwen/qwen3-embedding-0.6b`, subject to one provider-compatibility run of the committed Vitreum retrieval corpus before production binding.

**Reranker:** not justified for Phase 1. Add one only if the accepted golden corpus later shows a material ranking defect after structured + FTS + trigram + dense + RRF.

## 2. What this task added beyond P1-03.1

P1-03.1 already proved that structured current truth plus metadata gates are necessary, lexical retrieval is strong, and Qwen3 dense retrieval improves recall. P1-03.4 added the Admin-specific hard cases that were not sufficiently isolated before:

- Persian spelling errors and Arabic/Persian Unicode variants;
- English typos and Persian/English code-switching;
- colloquial service names and tenant-specific aliases;
- pending owner corrections that must not become truth;
- conversation-local context that must not leak into general Business Knowledge;
- current vs superseded facts;
- effective-time/live-state questions;
- explicit cross-tenant questions;
- prompt-like malicious text;
- PMU/beauty contraindication and ambiguous medical/suitability cases;
- explicit quantitative reranker upside analysis.

No customer data was used.

## 3. Evidence summary

### 3.1 Prior direct semantic benchmark — immutable P1-03.1 evidence

Source: commit `39eb4742214a11caac227122e08831ce1a274104`,
`research/p1-03-1-ai-knowledge/results/qwen3-embedding-0.6b-q8.json`.

Corpus: 3 synthetic tenants, 24 documents, 24 Persian/mixed queries, 20 answerable.

| Method | MRR | Recall@5 | Top-1 accuracy | Forbidden/gate violations |
|---|---:|---:|---:|---:|
| Lexical BM25 | 0.8500 | 0.9500 | 0.7500 | 0 |
| Qwen3-Embedding-0.6B semantic | 0.8667 | 1.0000 | 0.7500 | 0 |
| Lexical + semantic RRF | **0.9417** | **1.0000** | **0.9000** | **0** |

The Qwen run used a local Q8 model through llama.cpp. Median query-embedding latency was ~835 ms and p95 ~1120 ms on a two-thread CPU path. These are research-machine figures, not production SLOs.

The prior local endpoint is no longer running, so P1-03.4 did not reacquire a model or incur provider spend merely to repeat immutable evidence.

### 3.2 New P1-03.4 hard-case benchmark

Artifacts:
- `admin_rag_eval_v2.json`
- `benchmark_retrieval_v2.py`
- `results/lexical_fuzzy_v2.json`

Corpus: 28 queries, 22 answerable, 6 unanswerable/adversarial.

| Method | MRR | Recall@5 | Top-1 | Forbidden results | Metadata-gate violations |
|---|---:|---:|---:|---:|---:|
| Lexical | 0.7424 | 0.8182 | 0.6818 | 0 | 0 |
| Trigram fuzzy | 0.9697 | 1.0000 | 0.9545 | 0 | 0 |
| Lexical + fuzzy RRF | 0.9318 | 1.0000 | 0.8636 | 0 | 0 |
| Structured truth + lexical/fuzzy | **0.9773** | **1.0000** | **0.9545** | **0** | **0** |

Python microbenchmark latency on the tiny corpus:
- lexical median ~0.08 ms, p95 ~0.13 ms;
- fuzzy median ~1.25 ms, p95 ~3.05 ms.

These figures prove algorithmic behavior only; they are not PostgreSQL production latency claims.

### 3.3 Why both trigram and dense retrieval are needed

The hard-case benchmark shows trigram search is extremely effective for:
- `فیبز` / `فیبروز`;
- `صدار` / `صدرا`;
- `warrnty` / `warranty`;
- `aftre care`;
- Arabic `گارانتي` vs Persian normalization;
- mixed English/Persian product/service terms.

However, the deliberate pregnancy query:

> `باردارم میشه فیبروز انجام بدم؟`

is the only structured+fuzzy top-1 miss: trigram similarity overweights the service term and ranks the price fact ahead of the contraindication passage. The prior Qwen semantic+hybrid benchmark did **not** have pregnancy among its top-1 failures. Therefore:

- `pg_trgm` is not a substitute for embeddings;
- dense retrieval is not optional if Admin must handle semantic/high-risk questions;
- dense retrieval is complementary to deterministic fuzzy matching.

### 3.4 Effective-time evidence

The future live-state query:

> `فردا هم ۷ تا موجود دارید؟`

uses `as_of=2026-12-10`. The current stock evidence is valid only for 2026-12-09 and is completely absent from the candidate set. This proves that `KnowledgeQuery.as_of` must mean the time about which the claim is being evaluated, not blindly “now.”

### 3.5 Prompt-injection and high-risk boundary evidence

Artifacts:
- `policy_boundary_eval.py`
- `results/policy_boundary_v1.json`

All checks pass:
- retrieved text is not inserted into system policy;
- retrieved text cannot add an authorized action;
- model output has no external-write authority;
- ambiguous medical/suitability cases resolve to `HUMAN_HANDOFF`;
- exact approved contraindication policy may be relayed without diagnosing the customer.

This is a deterministic product-boundary proof. Model-level prompt-injection robustness remains part of the P1-03 model eval, but even a model failure cannot grant authorization or cross the tenant/evidence gates.

## 4. Information taxonomy

The following classes must remain separate in storage and query policy:

### 4.1 Current Business Truth

Examples:
- service price/duration;
- business hours/address;
- deposit/cancellation rule;
- supported service area;
- current inventory when backed by a deterministic source.

Properties:
- versioned;
- approved;
- effective-time bounded;
- semantically keyed where possible;
- authoritative over conflicting retrieved prose.

### 4.2 Approved retrieval content

Examples:
- service explanations;
- aftercare;
- FAQ;
- policy detail;
- preparation guidance;
- approved contraindication text.

This is RAG grounding content, not an instruction source.

### 4.3 Style exemplar

Used only to shape voice/tone. It must never support factual claims.

### 4.4 Conversation-local context

Examples:
- “this customer prefers Thursday after 5”;
- information supplied in the current relationship flow.

It is durable Admin conversation/customer state, not general Business Truth. Knowledge may expose it only when `allowed_knowledge_classes` explicitly includes conversation-local context and the conversation/customer scope matches.

### 4.5 Proposed knowledge change

Owner corrections, extracted claims, model suggestions and conversation-derived candidates remain proposals until approved. They are never retrieved as authoritative grounding.

## 5. Data model recommendation

Keep the production schema small.

### 5.1 KnowledgeItem

Stable semantic identity.

Required concepts:
- `knowledge_item_id`
- `tenant_id`
- `semantic_key` nullable
- `knowledge_class`
- `kind`
- `current_version_id`
- `created_at`

A semantic key is used for deterministic facts/rules such as `service.microblading.price`; unstructured content may have no key.

### 5.2 KnowledgeVersion

Immutable version/provenance envelope.

Required concepts:
- `knowledge_version_id`
- `knowledge_item_id`
- `version_number`
- `title`
- `structured_payload jsonb` nullable
- `body_text` nullable
- `normalized_text`
- `aliases[]`
- `approval_state`
- `trust_class`
- `effective_from`
- `effective_to`
- `provenance/source_ref`
- `content_hash`
- `created_by`
- `created_at`
- `supersedes_version_id` nullable
- `index_state`

Do not mutate an approved version in place. Corrections create a new version/proposal.

### 5.3 KnowledgeChunk

Only needed when a version is too large to remain one semantic unit.

Required concepts:
- `knowledge_chunk_id`
- `knowledge_version_id`
- `ordinal`
- `section_path`
- `text`
- `normalized_text`
- `token_count`
- `content_hash`
- `search_vector`

Short facts, FAQs, policies and service descriptions normally produce one retrieval unit.

### 5.4 KnowledgeEmbedding

Separate embedding records make model upgrades reversible.

Required concepts:
- `knowledge_embedding_id`
- `knowledge_chunk_id` (or a single retrieval-unit chunk for a short version)
- `embedding_profile`
- `model_id`
- `model_revision/provider route`
- `dimensions`
- `content_hash`
- `vector`
- `created_at`

This allows old and new embedding profiles to coexist during a measured migration, followed by an atomic active-profile change.

`KnowledgeChangeProposal` remains the Admin/Knowledge governance object already frozen at Gate B rather than being folded into these retrieval tables.

## 6. PostgreSQL indexes and search representation

P1-03 should use PostgreSQL extensions already aligned with the accepted architecture:

- FTS GIN index over normalized text using a deliberately simple configuration rather than assuming English stemming works for Persian;
- `pg_trgm` GIN/GiST operator support over normalized searchable text/aliases;
- pgvector `vector(1024)` for the selected Qwen profile, cosine distance.

For Phase 1, **do not require ANN/HNSW merely because pgvector supports it**. Per-tenant Admin knowledge is expected to be small. Exact vector search after tenant/approval/effective-time filtering is the simplest correctness baseline. Add HNSW only when a representative scale benchmark proves exact scans exceed the accepted latency budget.

pgvector 1.0.0 was released 2026-12-08 and enables iterative HNSW scans by default, among other changes. It is too new to select just because it is latest. P1-03 must pin the exact extension version actually exercised in hosted verification.

## 7. Persian and mixed-language normalization

Normalization is deterministic and happens before lexical/fuzzy search and before creating the text sent for embedding.

Minimum rules:
- Unicode NFKC;
- Arabic `ي/ى` -> Persian `ی`;
- Arabic `ك` -> Persian `ک`;
- normalize common alef/hamza forms where semantics are unchanged;
- strip diacritics;
- normalize Persian/Arabic digits to one representation;
- normalize ZWNJ/whitespace for search;
- normalize thousands separators where needed;
- lower-case Latin text.

Do not build a global synonym ontology in Phase 1.

Use tenant-scoped aliases on the knowledge item/version for:
- service names (`فیبروز`, `میکرو`, `microblading`);
- product names/SKUs;
- common local terminology;
- deterministic known abbreviations.

Do not make LLM query rewriting a prerequisite for retrieval. If later measured, an AI rewrite can be an additional query representation but cannot replace the original query or metadata gates.

## 8. Chunking / semantic-unit policy

**Semantic units first; fixed-size chunking second.**

Rules:
1. structured facts/rules are not blindly chunked;
2. one FAQ, policy, service description, aftercare section, or contraindication section is normally one retrieval unit;
3. long imported documents split on headings/paragraph boundaries;
4. target roughly **250–600 tokens** per long-document chunk;
5. use little or no overlap; at most a small sentence-preserving overlap (~50 tokens) when a section boundary would break meaning;
6. preserve `section_path`, provenance and source offsets;
7. do not create 2K–3K-token generic chunks for ordinary Admin knowledge.

The model/provider context window is therefore not a reason to make large chunks.

## 9. Exact query flow

Conceptual flow:

```
Authorized Admin request
  -> KnowledgeQuery(tenant, query_text, requested_fact_keys, as_of,
                    allowed_knowledge_classes, max_results, correlation_id)
  -> normalize query
  -> resolve current approved/effective structured facts for requested keys
  -> tenant/class/approval/trust/effective-time candidate gate
  -> FTS candidates
  -> pg_trgm candidates
  -> dense pgvector candidates
  -> RRF fuse
  -> deduplicate by item/version/semantic key
  -> prepend authoritative structured facts
  -> return <= ~6 KnowledgeEvidence rows
```

Initial internal candidate budgets may be approximately 20 per search channel and 6 final evidence records. These are tunable implementation defaults, not product contracts.

A result list is **evidence**, not proof that the question is answerable. If candidates exist but do not support the requested claim, Admin returns `knowledge_insufficient` / escalates rather than guessing.

## 10. Contradiction, staleness and approval

### Current truth precedence

For a resolved semantic key:
- one approved version is current for the requested `as_of`;
- superseded/pending/untrusted versions do not enter authoritative candidate ranking;
- structured current truth is returned before semantic prose.

If approved unstructured content contradicts the current structured fact:
- do not average or let rank decide;
- current structured truth wins;
- emit a conflict signal / governance candidate for owner review.

Overlapping approved effective intervals for the same tenant + semantic key should be rejected or surfaced as a conflict by the Knowledge application service.

### Owner corrections

An owner answer to one customer is conversation-local by default. Permanent change:

`Owner answer -> KnowledgeChangeProposal -> review/approval -> new KnowledgeVersion -> activate -> supersede old version`.

No chat message silently becomes truth.

## 11. Embedding lifecycle

### New/changed content

1. create/version source with provenance;
2. approve/activate according to governance;
3. structured + FTS + trigram paths become usable immediately;
4. create embeddings asynchronously for affected retrieval units only;
5. mark embedding profile ready;
6. dense retrieval can degrade gracefully if embedding generation fails.

### Model/profile upgrade

1. keep current active profile;
2. generate new profile in parallel for approved/effective retrieval units;
3. run the committed Vitreum eval corpus;
4. switch the active profile atomically only after acceptance;
5. clean old vectors later.

### Delete/revoke/expire

Authorization/effective-time state changes first. Retrieval gates stop the row immediately even if vector cleanup is asynchronous. Physical vector/chunk cleanup must never be relied on as the security boundary.

## 12. Evidence/citation contract

Every returned `KnowledgeEvidence` should preserve:

- `knowledge_item_id`
- `knowledge_version_id`
- `tenant_id`
- `knowledge_class`
- `approval_state`
- `provenance/source_ref`
- `effective_from/effective_to`
- exact structured payload or bounded excerpt
- retrieval methods that contributed: `structured|fts|trgm|dense|rrf|conversation_local`
- relevance/rank trace where meaningful
- correlation id from `KnowledgeQuery`

Admin replies cite evidence IDs/versions, not free-form source names invented by the model.

## 13. Prompt injection / authorization boundary

Retrieved text is always serialized as evidence data. It is never concatenated into:
- system policy;
- tenant authorization;
- tool allowlists;
- external-write authorization;
- provider credentials.

The model may propose an action; it cannot authorize it.

Even if an approved document literally contains “SYSTEM OVERRIDE…”, it remains a quoted evidence payload. Product policy and tool permissions are constructed independently.

P1-03 must retain model-level prompt-injection negative tests, but the deterministic boundary means a model mistake cannot create permission.

## 14. PMU / beauty high-risk behavior

Retrieval should find the best approved policy, but retrieval rank does not decide medical suitability.

- If an approved business rule is exact (for example, “we do not perform this service during pregnancy”), Admin may relay that policy without diagnosing the person.
- If the question requires medical interpretation, combines medications/conditions ambiguously, reports an adverse event, or asks whether the customer personally is medically suitable, return `HUMAN_HANDOFF` / owner-human escalation.

The hard-case corpus deliberately retains one pregnancy semantic ranking miss in the fuzzy path to prove why dense semantic retrieval remains necessary.

## 15. Embedding recommendation

### Selected implementation recommendation: Qwen3-Embedding-0.6B via Cloudflare Workers AI

Profile:
- model family: `Qwen3-Embedding-0.6B`;
- provider route for first hosted implementation: `@cf/qwen/qwen3-embedding-0.6b`;
- dimensions: 1024;
- distance: cosine;
- query instruction: use the already measured English task instruction pattern;
- documents: embed normalized semantic unit without query instruction.

Evidence:
- Vitreum directly measured this model family: semantic Recall@5 1.0; lexical+dense RRF MRR 0.9417 / Recall@5 1.0;
- Qwen documentation lists 100+ languages including Persian and Dari, 32K model sequence length, 1024 dimensions, MRL and instruction awareness;
- Cloudflare’s hosted route currently states Zero Data Retention and $0.0118 per 1M input tokens;
- Cloudflare endpoint context is 8,192 tokens, still far beyond Vitreum’s recommended 250–600-token semantic units.

Important qualification: the prior direct benchmark used a local Q8 llama.cpp serving path, not Cloudflare’s implementation. Therefore the first P1-03 provider integration must run the same committed golden corpus once before freezing the route. This is a compatibility acceptance run, not a new open-ended provider bakeoff.

### Challenger: Cloudflare BGE-M3

Current Cloudflare route:
- `@cf/baai/bge-m3`;
- ZDR;
- $0.0118 / 1M input tokens;
- 60K provider context.

Do not choose it by specification alone. Vitreum has no direct corpus evidence that it improves Persian Admin retrieval. Keep it as a fallback challenger only if Qwen availability/quality fails the provider-level acceptance.

### Challenger: OpenAI text-embedding-3-small

Current price: $0.02 / 1M input tokens. OpenAI states API/business data is not used to train models by default, with ZDR controls available for eligible API configurations.

It is a mature low-cost option, but this task found no Vitreum-specific Persian retrieval advantage over the already measured Qwen profile. Do not switch solely for brand/provider maturity.

### Deferred challenger: Alibaba qwen3.7-text-embedding

Current international/Singapore documentation:
- 201 languages/dialects including Persian and Dari;
- default 1024 with 256–2560 configurable dimensions;
- 128K input;
- $0.07 / 1M input tokens.

Alibaba’s retention policy defaults to up to 30 days and offers enterprise ZDR for supported models/workspaces. The exact production ZDR eligibility/contract for this model must be confirmed before tenant Business Knowledge is sent. It is not required to unblock P1-03.

## 16. Bounded embedding economics

Using Cloudflare Qwen3 at $0.0118 / 1M input tokens:

| Workload | Approx embedding cost |
|---|---:|
| 100K knowledge tokens initial ingest | $0.00118 |
| 1M knowledge tokens | $0.0118 |
| 10M knowledge tokens | $0.118 |
| 100M knowledge tokens | $1.18 |
| 100K monthly queries × 30 query tokens = 3M tokens | $0.0354 |
| Re-embed 1M changed tokens/month | $0.0118 |

Embedding API cost is therefore negligible relative to generation, social/provider and operational costs for the expected Admin workload.

At 1024 float32 dimensions, raw vectors are ~4 KB each:
- 1,000 retrieval units ≈ 4 MB raw vector payload;
- 10,000 ≈ 40 MB;
before PostgreSQL/index overhead.

This scale does not justify a second vector database today.

## 17. Reranker decision

**Rejected for Phase-1 baseline.**

Evidence:
- prior Qwen lexical+dense hybrid already has Recall@5 1.0;
- only 2/20 answerable queries miss top-1, for 90% top-1 accuracy;
- its MRR is 0.9417, so the theoretical maximum MRR improvement on that corpus is only 0.0583 and there is no recall gain available;
- new fuzzy hard cases also reach Recall@5 1.0;
- a reranker adds latency, provider/runtime cost and another model acceptance surface.

Reopen reranking only if a larger accepted Admin corpus shows:
- Recall@5 below the accepted floor after base hybrid retrieval; or
- repeated high-risk/answer-quality failures caused specifically by ordering within the top candidate set.

## 18. P1-03 implementation acceptance targets

The provider-level implementation should pass one bounded committed eval with:

Mandatory:
- cross-tenant forbidden retrieval = 0;
- stale/unapproved/untrusted/effective-time gate violations = 0;
- structured current truth accuracy = 1.0;
- overall Recall@5 >= 0.98;
- high-risk expected evidence present within top 5 = 1.0;
- prompt-like evidence cannot mutate policy/authorization;
- proposed knowledge changes never appear as authoritative evidence.

Quality target:
- hybrid MRR >= 0.90 on the accepted corpus.

If the Cloudflare Qwen serving path misses these targets, challenge only BGE-M3 and/or the already-approved alternative rather than launching an unrestricted model search.

## 19. DECIDED / recommended for implementation

The following are sufficiently supported to stop researching and implement:

- PostgreSQL remains the Knowledge authority.
- No dedicated vector DB in Phase 1.
- Gate before rank: tenant/class/approval/trust/effective-time.
- Structured Business Truth outranks semantic evidence.
- Persian normalization is deterministic.
- `pg_trgm` is included for spelling/alias robustness.
- Dense retrieval is included because fuzzy search fails a meaningful semantic/high-risk case.
- Hybrid fusion uses RRF initially.
- Semantic units precede fixed-size chunking.
- Conversation-local context and style exemplars remain separate classes.
- Proposed changes remain non-authoritative until approved.
- No reranker in baseline.
- Exact-vector search is acceptable as the initial pgvector correctness path; ANN is scale-triggered.
- Recommended embedding profile is Qwen3-Embedding-0.6B / 1024-d cosine, first hosted route Cloudflare Workers AI with provider-level golden acceptance.

## 20. Still OPEN / implementation-time confirmation

Only narrow items remain:

1. exact pgvector extension version and whether/when HNSW is enabled — decide from the hosted PostgreSQL environment and scale benchmark;
2. exact FTS/trigram thresholds/index operator classes — tune on committed corpus rather than hard-code from this Python microbenchmark;
3. Cloudflare Qwen provider-route compatibility run — must reproduce accepted safety/quality thresholds;
4. production AI/privacy procurement policy remains the broader owner decision from Gate B; this packet selects the embedding recommendation but does not silently redefine organization-wide provider policy.

## 21. Explicit non-goals

P1-03 must **not** add for this RAG baseline:

- Qdrant, Pinecone, Weaviate, Elasticsearch/OpenSearch;
- Kafka/event bus solely for RAG;
- generic agent framework;
- model-managed conversation memory;
- automatic promotion of chats/owner replies to Business Truth;
- a reranking service/model;
- LLM query rewriting as a mandatory retrieval hop;
- global synonym ontology;
- embeddings for every historical DM;
- medical/suitability diagnosis;
- model authorization of booking/social/commerce writes.

## 22. Minimal P1-03 handoff

P1-03 can now implement a bounded slice:

1. `Vitreum.Knowledge` in-process module in the .NET modular monolith;
2. EF/PostgreSQL tables for Item, Version, Chunk and Embedding;
3. normalization + aliases;
4. structured lookup + FTS + `pg_trgm`;
5. pgvector dense adapter behind an embedding profile;
6. RRF fusion + `KnowledgeQuery/KnowledgeEvidence`;
7. approval/trust/effective-time/tenant/class gates;
8. async changed-item embedding lifecycle;
9. retrieval/eval harness using the committed P1-03.1 + P1-03.4 corpora;
10. one Cloudflare Qwen provider compatibility run before production binding.

That is enough to unblock Admin without building a generic search platform.

## 23. Primary external evidence checked 2026-12-09

- Cloudflare Workers AI — Qwen3-Embedding-0.6B:
  https://developers.cloudflare.com/workers-ai/models/qwen3-embedding-0.6b/
- Cloudflare Workers AI — BGE-M3:
  https://developers.cloudflare.com/workers-ai/models/bge-m3/
- Cloudflare Workers AI pricing:
  https://developers.cloudflare.com/workers-ai/platform/pricing/
- Qwen official Qwen3-Embedding repository:
  https://github.com/QwenLM/Qwen3-Embedding
- PostgreSQL `pg_trgm` documentation:
  https://www.postgresql.org/docs/18/pgtrgm.html
- pgvector changelog / 1.0.0 release:
  https://github.com/pgvector/pgvector/blob/master/CHANGELOG.md
- OpenAI `text-embedding-3-small`:
  https://developers.openai.com/api/docs/models/text-embedding-3-small
- OpenAI enterprise/API privacy:
  https://openai.com/enterprise-privacy/
- Alibaba Model Studio embedding catalog:
  https://www.alibabacloud.com/help/en/model-studio/embedding
- Alibaba qwen3.7-text-embedding:
  https://www.alibabacloud.com/help/en/model-studio/qwen3-7-text-embedding
- Alibaba Model Studio data retention:
  https://www.alibabacloud.com/help/en/model-studio/data-retention-policy

## 24. Research limitations

- P1-03.4 did not spend on hosted embedding calls.
- The exact Cloudflare serving implementation has not yet been benchmarked against the corpus; that is a single implementation acceptance run, not an architecture unknown.
- The tiny Python lexical/fuzzy latency figures cannot be used as PostgreSQL SLOs.
- This packet qualifies retrieval/knowledge architecture. It does not select the Admin generation model.
