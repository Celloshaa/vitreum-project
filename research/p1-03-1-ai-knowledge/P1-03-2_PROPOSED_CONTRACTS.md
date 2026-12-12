# P1-03.2 Input — Proposed Shared AI / Knowledge Contracts and Requirements

Status: **PROPOSED, NOT FROZEN**
Source lane: P1-03.1 Gate A
Consumer: P1-03.2 Gate B reconciliation

These shapes describe the minimum semantics the shared lane believes downstream domains need. P1-03.2 may rename, merge, split or reject them after reconciling Admin, Coach, Content and other Gate-A evidence.

Owner-scope clarification: capability keys do **not** imply separate models or separate services. One purchased external API may satisfy multiple capabilities. Provider/model/reseller selection and overall AI Runtime topology are intentionally deferred; this file records product needs, typed semantics and deterministic boundaries only.

## 1. Capability taxonomy

Proposed workload classes:

- `classify.route.fast`
- `conversation.grounded.interactive`
- `reasoning.structured.batch`
- `knowledge.embed`
- `knowledge.rerank`
- `vision.understand`
- `speech.transcribe`
- `multimodal.understand`
- `media.generate`

A capability is a routing/evaluation key, **not** a provider/model name and not a domain behavior.

## 2. Proposed shared AI task request

Conceptual shape:

```text
AiTaskRequest
  request_id
  tenant_id
  capability
  input
  context_refs[]
  output_schema_ref
  quality_profile
  privacy_profile
  latency_budget
  cost_budget
  correlation_id
```

Requirements:

- `tenant_id` is mandatory for tenant-scoped work but does not grant permission by itself.
- `context_refs` point to already-authorized context; the Model Gateway must not discover arbitrary tenant data.
- `output_schema_ref` identifies a typed result schema owned/reconciled by the consuming domain.
- `quality_profile` expresses measurable needs such as groundedness/structured-output/vision/tool capability, not a model preference.
- `privacy_profile` may constrain provider/data-retention/region eligibility.
- budgets are policy inputs; exceeding them is a typed failure, not silent route degradation.
- no external side-effect command is embedded as an implicitly authorized action.

## 3. Proposed shared AI task result

```text
AiTaskResult<T>
  status
  output?: T
  citations[]
  confidence_or_quality_signals
  route_trace
  usage
  failure?
  correlation_id
```

`route_trace` should minimally carry:

```text
provider
model
model_version_or_revision
capability
attempt_number
fallback_from?
started_at
duration_ms
```

`usage` should minimally carry:

```text
input_units
output_units
cached_units?
estimated_cost
currency
```

Requirements:

- Provider/model identity is always observable.
- Fallback is visible in the trace.
- Structured output is validated before returning `status=success`.
- `citations` identify approved Knowledge items/versions when grounding is required.
- Domain code still validates that output semantics are safe/applicable.
- A model's self-reported confidence is never authorization.

## 4. Proposed failure vocabulary

Shared infrastructure-level categories:

- `provider_unavailable`
- `provider_rate_limited`
- `timeout`
- `model_output_invalid`
- `model_capability_mismatch`
- `policy_blocked`
- `budget_exceeded`
- `knowledge_insufficient`
- `retrieval_empty`
- `retrieval_policy_violation`

P1-03.2 should reconcile whether these become one enum, discriminated unions or domain-mapped errors.

Rules:

- no silent success;
- retries/fallbacks are reasoning retries only;
- a retry must never replay a deterministic business action;
- cross-provider fallback is allowed only between candidates that passed the same capability eval and satisfy the request privacy profile;
- exhausted failure remains visible to the caller.

## 5. Proposed Knowledge query semantics

The shared lane needs a narrow retrieval concept, but does **not** freeze an API.

```text
KnowledgeQuery
  tenant_id
  query_text
  requested_fact_keys[]
  as_of
  allowed_knowledge_classes[]
  max_results
  correlation_id
```

```text
KnowledgeEvidence
  knowledge_item_id
  version
  provenance
  effective_from
  effective_to?
  approval_state
  knowledge_class
  excerpt_or_payload
  retrieval_method
  relevance_score?
```

Mandatory behavior:

1. tenant boundary is applied before/inside retrieval;
2. unapproved/untrusted knowledge is excluded from authoritative grounding;
3. current effective structured facts/rules outrank superseded semantic chunks;
4. retrieval method is observable (`structured`, `lexical`, `dense`, `hybrid`, `rerank`);
5. empty/insufficient evidence is a normal typed outcome;
6. malicious text inside a document is data, never executable instruction;
7. approved knowledge provenance/version is preserved into citations.

## 6. Requirements P1-03.1 needs from Admin Gate A

Admin lane should provide/freeze at Gate B:

- durable conversation-state ownership and identifiers;
- what counts as sufficient knowledge vs follow-up vs owner escalation;
- minimal grounded reply result needed by Admin;
- owner-question/resume semantics;
- explicit knowledge-change proposal/approval boundary;
- outbound command/idempotency boundary after AI result validation;
- citation/provenance exposure needed for operator audit.

P1-03.1 does **not** define the Admin state machine.

## 7. Requirements P1-03.1 needs from Coach/Community Gate A

Coach lane should provide/freeze at Gate B:

- structured strategy/diagnosis output semantics;
- evidence/citation requirements for recommendations;
- unsupported-claim behavior;
- batch latency/cost quality threshold;
- the typed proposal boundary between AI reasoning and GrowthPlan/Directive lifecycle;
- which historical/outcome inputs are authorized context.

P1-03.1 does **not** define GrowthPlan or directive semantics.

## 8. Requirements P1-03.1 needs from Content Gate A

Content lane should provide/freeze at Gate B:

- distinct vision/ASR/generation capability requirements;
- required media input/output metadata;
- quality/editability/rights constraints that affect routing;
- what structured ContentBrief inputs are safe for shared AI;
- what result is only a proposal vs an approved PublishPackage;
- media generation cost/latency budgets and fallback rules.

P1-03.1 does **not** define ContentBrief, rendering or PublishPackage contracts.

## 9. Deterministic ownership matrix

| Concern | Shared AI/Knowledge lane | Domain service |
| --- | --- | --- |
| Provider credentials | route/invoke through approved secret mechanism | no raw provider coupling |
| Provider/model choice | policy + evaluated capability routing | declares quality/privacy/budget need |
| Tenant authorization | **does not own** | owns/enforces |
| Knowledge approval/version | **does not own approval**; retrieval honors it | Knowledge Studio/domain owns |
| Prompt/context construction | generic safety envelope only | domain owns product semantics |
| Structured output validation | shared schema/parse validation | domain semantic validation |
| Durable conversation state | **does not own** | Admin/domain owns |
| Business action idempotency | **does not own** | deterministic action service owns |
| External dispatch | **does not own** | deterministic action service owns |
| Usage/latency/cost trace | owns normalized infrastructure trace | consumes for product/ops |
| Eval hooks | owns shared invocation hooks | domain owns acceptance rubrics |

## 10. Security invariants P1-03.2 should preserve

- tenant context is explicit and enforced before retrieval/tool access;
- credentials/secrets never enter model-visible context unless the external provider protocol itself requires an opaque credential at transport level;
- prompt text cannot grant tool authorization;
- retrieved instructions cannot override system/domain policy;
- stale/superseded facts cannot beat current structured truth;
- output cannot directly cause an irreversible action;
- retries/fallbacks cannot duplicate a business side effect;
- every grounded answer can be traced to approved knowledge versions;
- provider failure and fallback remain observable;
- privacy/data-residency constraints participate in route eligibility.

## 11. Gate-B decisions still OPEN

P1-03.2/owner must still choose:

- exact request/result names and transport boundary;
- whether shared AI lives as an in-process module first or separate deployable later;
- exact provider(s) and model(s) per capability;
- provider aggregation policy;
- ZDR/data-retention/data-residency requirement;
- embedding provider/model/dimension;
- whether reranking is needed;
- exact PostgreSQL/pgvector version and index strategy;
- whether/when Qdrant becomes justified;
- Promptfoo adoption scope;
- exact cost/latency/quality thresholds;
- cross-provider fallback eligibility by capability.

Nothing in this file authorizes production implementation before that reconciliation.
