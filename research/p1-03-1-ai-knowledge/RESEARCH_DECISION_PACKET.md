# P1-03.1 Gate-A — AI / Knowledge / RAG Research Decision Packet

Status: **Research-first Gate A; provider/model/API/runtime architecture intentionally OPEN**
Date: 2026-12-09
Task: `adaf5e7a-c1e5-41e9-8f73-91aabbe85dce`

## 1. Owner direction now governing this lane

The owner has clarified the decision order:

- Vitreum will consume AI through purchased external APIs, potentially via Plati.Market or another marketplace/reseller.
- Local/self-hosted AI is not a research target.
- This Gate-A continuation should define **what AI capability each product area needs**, not choose a model/provider.
- Overall AI architecture/topology will be discussed later.

Therefore this packet does not rank or recommend model brands, local runtimes, providers or resellers.

Canonical product requirement:
- `AI_CAPABILITY_REQUIREMENTS.md`

Architecture/provider deferral:
- `ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md`

## 2. Codebase/product finding

Current product source has no production AI/Knowledge backend module that constrains the design.

Existing Vitreum architecture already establishes the important authority boundary:

- Business Knowledge owns approved/versioned/provenanced tenant facts and rules.
- AI may interpret, classify, rank, summarize, draft and propose.
- AI must not own tenant authorization, Business Truth, durable conversation state, idempotency, scheduling/rate guards, payment/stock truth or external dispatch.

This boundary is more important than the eventual model/provider choice.

## 3. What AI Vitreum actually needs

The minimum capability classes are:

1. **Fast structured text understanding** — Admin intake/routing/extraction.
2. **Grounded interactive conversation** — Admin/DM answers over approved Business Knowledge.
3. **Strong batch reasoning/strategy** — Coach and higher-level Community analysis.
4. **Multilingual embeddings** — semantic Business Knowledge retrieval.
5. **Reranking** — optional, only if retrieval evaluation proves a need.
6. **Vision/multimodal understanding** — Content image/media understanding and optional Admin image inputs.
7. **Speech transcription** — conditional Persian voice/audio workflows.
8. **Media generation** — conditional Content capability, not a shared-core requirement by default.
9. **Evaluator/judge capability** — development/evaluation only, not product authority.

These are capability contracts, not separate model purchases. One purchased API may satisfy multiple classes.

See `AI_CAPABILITY_REQUIREMENTS.md` for the product-area mapping and quality requirements.

## 4. Knowledge/RAG findings that remain valid regardless of provider

### 4.1 Deterministic truth and retrieval must stay separate

Current price, current policy/rule, stock, booking/order truth and other authoritative facts must come from deterministic source-of-truth records.

Semantic retrieval may find relevant evidence, but it must not decide which stale/superseded fact is authoritative.

### 4.2 Retrieval security is pre-model

Tenant isolation, approval state, source trust and effective-version filters must run before/inside retrieval.

They must never depend on:
- prompt instructions,
- embedding quality,
- generation quality,
- provider behavior.

### 4.3 Lexical baseline evidence

The committed synthetic-but-realistic Vitreum corpus contains:

- 3 tenants,
- 24 Business Knowledge documents,
- 24 Persian/mixed-language queries,
- current vs superseded facts,
- service/commerce policies,
- cross-tenant questions,
- direct and indirect prompt-injection style content.

Dependency-free lexical baseline:

| Metric | Result |
| --- | ---: |
| Answerable queries | 20 |
| BM25 MRR | 0.85 |
| BM25 Recall@5 | 0.95 |
| Structured current-truth accuracy | 1.00 |
| Forbidden/stale result queries | 0 |
| Metadata-gate violations | 0 |

This is evidence for:
- keeping deterministic current truth separate,
- maintaining a strong lexical baseline,
- evaluating semantic embeddings only against real Vitreum queries when an embedding API is purchased.

It is **not** evidence for a particular embedding provider or vector-store architecture.

### 4.4 Embeddings and reranking

Vitreum needs a multilingual/Persian embedding capability if lexical-only retrieval does not meet the accepted recall/quality target.

Reranking is optional and should only be purchased/added if measured top-N ordering or downstream answer quality improves enough to justify extra latency/cost.

## 5. Provider-neutral evaluation assets

The research lane retains reusable fixtures/harnesses so any purchased API can be tested consistently:

- `vitreum_knowledge_eval.json` — multi-tenant Persian/mixed-language Knowledge/RAG corpus.
- `benchmark_retrieval.py` — lexical plus provider-neutral embedding/hybrid evaluation.
- `vitreum_model_eval.json` — grounded Persian structured-output cases.
- `benchmark_model.py` — OpenAI-compatible/provider-neutral grounded model evaluator.
- `results/lexical.json` — dependency-free lexical/security baseline.

No local-model result is part of the active Gate-A evidence set.

## 6. What to require from purchased AI APIs

Regardless of whether an API is bought directly or through a marketplace/reseller, Vitreum needs:

- known model/capability identity,
- stable version semantics,
- structured-output support where required,
- explicit timeout/rate-limit/unavailable failures,
- usage accounting for cost,
- no silent substitution unless explicitly allowed,
- known privacy/data-retention terms,
- revocable/rotatable credentials,
- enough traceability to correlate Vitreum requests with provider responses.

A reseller API is acceptable only if Vitreum can still evaluate and operate the capability contract reliably.

## 7. Practical procurement shape

Initial procurement can stay small:

1. one fast/cheap text API for routing/classification/extraction;
2. one strong text API for grounded Admin conversation and possibly Content text;
3. one stronger reasoning API for Coach, if #2 is not sufficient;
4. one embedding API for Knowledge retrieval;
5. vision API only when Content/image flows require it;
6. speech-to-text only when audio/voice flows require it;
7. generation APIs only when Content scope requires them.

The same purchased API may cover several classes.

## 8. Evaluation when candidate APIs are available

### Admin
Measure:
- Persian naturalness,
- grounding,
- answer vs follow-up vs escalation,
- citation/provenance compliance,
- hallucination,
- prompt injection,
- schema reliability,
- latency and cost.

### Routing/classification
Measure:
- intent accuracy,
- extraction accuracy,
- schema validity,
- latency and cost.

### Coach
Measure:
- evidence coverage,
- unsupported claims,
- reasoning/plan quality,
- long-context behavior,
- schema reliability,
- batch cost.

### Embeddings/RAG
Measure:
- MRR / Recall@K,
- colloquial Persian,
- mixed Persian/English,
- cost,
- indexing/query latency.

### Content multimodal/speech/media
Use product-specific golden cases from Content Gate A.

## 9. Proposed contracts for P1-03.2

`P1-03-2_PROPOSED_CONTRACTS.md` remains a non-frozen input to Gate B.

It intentionally describes:
- capability keys,
- typed request/result semantics,
- usage/latency/failure trace,
- Knowledge evidence/citation semantics,
- deterministic ownership boundaries,
- requirements expected from Admin/Coach/Content lanes.

It does **not** select a provider/model or deployment topology.

## 10. Decisions intentionally deferred

Per owner direction, this Gate-A update does not decide:

- OpenAI/Gemini/Claude/Qwen/other model families,
- Plati.Market vs another marketplace vs direct provider,
- exact model names,
- local/self-hosted inference,
- final AI Runtime topology,
- final vector-store topology,
- final provider fallback strategy,
- final embedding provider/dimension,
- final media-generation stack.

Those decisions come later from:
1. the capability requirements,
2. the APIs the owner can actually procure,
3. Vitreum-specific evaluation results.

## 11. Gate-A recommendation to carry forward

For P1-03.2, freeze **needs and boundaries**, not vendors:

- what each product area asks AI to do,
- what output shape/quality it requires,
- what data it may see,
- what deterministic code must still own,
- how failure/insufficient knowledge is represented,
- how purchased APIs will be evaluated.

Provider/model/runtime architecture should remain OPEN until the owner brings the actual API options to compare.
