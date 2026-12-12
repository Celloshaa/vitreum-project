# P1-03.1 — AI Capability Requirements by Product Area

Status: **Gate-A product requirement; provider/model/API selection intentionally OPEN**
Owner direction: **Do not research or recommend local/self-hosted AI. Vitreum will consume AI through purchased external APIs (for example via an API marketplace/reseller or direct provider).**
Date: 2026-12-09

## 1. Decision this document makes

This document answers only one question:

> **What AI capability does each part of Vitreum actually need?**

It does **not** select a model, provider, reseller, deployment topology or final AI architecture. One purchased API may satisfy several capability classes; Vitreum does not need one separate model per row.

The important thing to freeze at Gate B is the **product requirement and quality contract**, not a brand/model name.

## 2. Minimal AI capability classes

### A. Fast structured text understanding

Use for:
- intent classification,
- routing,
- extracting service/product/date/price references,
- detecting whether a message needs knowledge lookup, follow-up or escalation,
- lightweight safety/policy classification.

Required qualities:
- strong Persian and Persian/English mixed text,
- reliable JSON/schema output,
- low latency,
- low unit cost,
- deterministic enough for classification/extraction,
- no authority to execute business actions.

This is the cheapest/highest-volume AI class.

### B. Grounded interactive conversation

Use for:
- Admin/DM replies,
- FAQ/service/product/policy answers,
- clarifying questions,
- owner escalation when knowledge is insufficient.

Required qualities:
- excellent natural Persian,
- follows supplied Business Knowledge rather than inventing facts,
- understands colloquial Persian and mixed English terms,
- produces concise customer-facing text,
- structured output alongside text,
- citation/provenance support,
- explicit uncertainty / insufficient-knowledge behavior,
- strong prompt-injection resistance,
- interactive latency suitable for messaging.

This is the core **Admin AI** requirement.

### C. Strong batch reasoning / strategy

Use for:
- Coach analysis,
- diagnosis of performance/history,
- strategy proposals,
- campaign/community recommendations,
- comparing evidence and producing structured plans.

Required qualities:
- materially stronger reasoning than the fast routing model,
- long-context handling,
- Persian + English evidence,
- structured plans/diagnoses,
- citations to supplied evidence,
- unsupported-claim control,
- batch latency is acceptable; quality matters more than sub-second response time.

This is the core **Coach AI** requirement.

### D. Multilingual embeddings

Use for:
- semantic retrieval of Business Knowledge,
- matching colloquial customer wording to approved knowledge,
- finding semantically similar policies/examples/procedures.

Required qualities:
- strong Persian semantic similarity,
- mixed Persian/English support,
- stable vector behavior/version identity,
- reasonable embedding dimensions/storage cost,
- API batching,
- low cost because indexing and query volume can be high.

This is **not** a generative model and must not become a source of truth.

### E. Reranking — optional

Use only if lexical + embedding retrieval does not order the right evidence well enough.

Required qualities:
- Persian/multilingual relevance ranking,
- accepts query + candidate passages,
- returns deterministic relevance ordering/scores,
- latency/cost acceptable for top-N candidate sets.

Gate-A position: **do not require a reranker by default**. Add it only if evaluation demonstrates a meaningful gain.

### F. Vision / multimodal understanding

Use for:
- Content understanding of uploaded images/screenshots,
- interpreting visual creatives,
- extracting useful information from customer/content media,
- producing content briefs or descriptions from visual inputs.

Required qualities:
- image understanding,
- text + image context together,
- Persian output,
- structured observations,
- good OCR-like understanding where needed without treating visual inference as authoritative business truth.

This is primarily a **Content AI** capability and may also support Admin when customers send images.

### G. Speech transcription

Use for:
- Persian voice messages,
- content/audio transcription,
- subtitle/caption source text.

Required qualities:
- Persian ASR,
- colloquial speech,
- mixed Persian/English names/terms,
- timestamps when Content needs them,
- confidence/error signals.

This is needed only where voice/audio is part of the product flow.

### H. Media generation — optional product capability

Use for:
- image generation/editing,
- possibly video generation,
- possibly speech/TTS if Content requirements justify it.

Required qualities depend on Content Gate A:
- editability,
- brand consistency,
- rights/commercial-use suitability,
- predictable dimensions/formats,
- controllability,
- cost and latency appropriate for batch content creation.

This is **not** required for the shared AI core until Content proves a concrete product need.

## 3. Product-area mapping

| Product area | AI required | Priority | Why |
| --- | --- | --- | --- |
| **Admin / DM conversation** | Grounded interactive conversation | Required | Natural Persian reply grounded in approved Business Knowledge |
| **Admin message intake** | Fast structured text understanding | Required | Intent, entity extraction, route/follow-up/escalation classification |
| **Business Knowledge retrieval** | Multilingual embeddings | Required if lexical-only quality is insufficient | Semantic match for colloquial Persian/mixed-language queries |
| **Business Knowledge retrieval** | Reranking | Optional | Only if measured hybrid retrieval ordering is not good enough |
| **Coach** | Strong batch reasoning / strategy | Required | Diagnosis, evidence synthesis, recommendations, structured plans |
| **Community analysis** | Fast classification + batch reasoning | Likely required | Topic/sentiment/issue grouping plus higher-level recommendation |
| **Content text** | Strong text generation | Required | Captions, variants, brand voice, campaign copy, structured briefs |
| **Content image understanding** | Vision / multimodal | Required when image workflows are in scope | Understand source media and produce structured creative/context observations |
| **Voice messages / audio content** | Speech transcription | Conditional | Persian ASR for messages, transcripts and captions |
| **Image/video generation** | Media generation | Conditional | Only if Content Gate A proves generation is part of the product |
| **Commerce/service DMs** | Same Admin stack: fast understanding + grounded conversation | Required | Price/service/policy questions are Admin + Knowledge use cases, not a separate AI stack |
| **Evaluation** | Strong evaluator/judge model + deterministic assertions | Required for development/eval, not runtime | Compare candidate APIs and catch grounding/format/safety regressions |

## 4. What does NOT need AI authority

The following must stay deterministic even if AI helps interpret inputs:

- tenant identity and authorization,
- authentication/credentials,
- current price as system-of-record truth,
- stock/inventory truth,
- approved policy/version/effective dates,
- knowledge approval,
- conversation durable state,
- booking/order state,
- payment/billing truth,
- idempotency,
- rate/cooldown enforcement,
- scheduling,
- retry ownership for business actions,
- external message/post dispatch,
- final permission to execute a tool/action.

AI can **propose** or **extract**; deterministic code validates and acts.

## 5. Shared quality requirements for every purchased AI API

Whatever marketplace/provider supplies the API, Vitreum should be able to evaluate it against the same capability contract.

Minimum observable requirements:
- exact provider/model identity returned or configured,
- stable API/model version semantics,
- structured-output support where the workload needs it,
- explicit timeout/rate-limit/unavailable failures,
- usage accounting sufficient to estimate cost,
- no silent model substitution unless Vitreum explicitly allows it,
- privacy/data-retention terms known before tenant content is sent,
- ability to revoke/rotate credentials,
- request correlation/trace support on Vitreum's side.

A reseller/marketplace API is acceptable only if Vitreum can still know **what capability/model is being called and under what data-handling terms**. Marketplace convenience must not erase model identity, failure semantics or privacy accountability.

## 6. How many AI APIs are actually needed?

Vitreum does **not** need to buy every capability separately on day one.

A practical procurement target is:

1. **One fast/cheap text API** for classification/extraction/routing.
2. **One strong text API** for grounded Admin conversation and possibly Content text.
3. **One stronger reasoning API** for Coach/batch analysis — this may be the same as #2 if quality/cost is acceptable.
4. **One embedding API** for Knowledge retrieval.
5. **One multimodal/vision API** only when Content/image workflows require it.
6. **One speech-to-text API** only when voice/audio workflows require it.
7. Media-generation APIs only when Content product decisions require them.

The same underlying model/provider may satisfy #1–#3 or #2/#5. Gate B should optimize for the smallest number of purchased APIs that pass Vitreum's workload tests.

## 7. Evaluation that should happen when APIs are purchased

The existing Gate-A corpus/harnesses should be used against purchased APIs rather than local models.

Evaluate separately:

### Admin / grounded conversation
- Persian naturalness,
- factual grounding,
- correct answer vs follow-up vs escalation,
- citation/provenance compliance,
- hallucination rate,
- indirect prompt injection,
- structured-output reliability,
- latency,
- unit cost.

### Fast routing/classification
- intent accuracy,
- entity extraction accuracy,
- schema validity,
- latency,
- unit cost.

### Coach
- evidence coverage,
- unsupported claims,
- plan/diagnosis quality,
- structured-output reliability,
- long-context behavior,
- cost per batch analysis.

### Embeddings/retrieval
- MRR / Recall@K,
- Persian colloquial queries,
- mixed Persian/English,
- stale/current fact handling,
- cross-tenant isolation enforced outside the model,
- embedding cost and indexing/query latency.

### Vision / speech / media
Use product-specific golden cases from Content Gate A rather than generic public benchmarks.

## 8. Decisions intentionally deferred

The following are **not** decisions for this Gate-A update:

- OpenAI vs Gemini vs Claude vs Qwen vs any other model family,
- direct provider vs Plati.Market vs another reseller/marketplace,
- exact model names,
- local/self-hosted inference,
- exact central AI Runtime topology,
- number of deployable services,
- cross-provider fallback architecture,
- final embedding dimensions/provider,
- final vector-store topology.

Those decisions should be made later from the capability requirements above plus the actual APIs the owner can procure.
