# Vitreum Phase-1 Gate B — Technology and Cross-Domain Contract Freeze

Date: 2026-12-09
Task: P1-03.2 — a8058d86-de89-4716-b915-a7163b7d4ab3
Status: Gate-B decision packet for owner/coordinator acceptance — AI/Knowledge authority amended 2026-12-19 by coordinator correction P1-03.3
Scope: minimum Phase-1 technology and semantic-contract freeze; no production implementation, merge, or deployment

> **Revision 2026-12-19 — owner supersession of Gate-B AI procurement/architecture portions (P1-03.3).**
>
> The owner superseded the AI portions of P1-03.1/P1-03.2 after Gate B: Vitreum will consume **purchased external AI APIs** (potentially Plati.Market, another marketplace/reseller, or a direct provider); local/self-hosted AI research is out of scope; overall AI provider/model/reseller/Runtime topology/vector-store topology/embedding provider-dimension/cross-provider fallback architecture is **OPEN/deferred** until actual purchasable APIs are evaluated.
>
> - Authoritative AI/Knowledge Gate-A SHA: `7b2af66dd32153e4943d40bfa6bb1b92887adcf1` (replaces the earlier `39eb474...` input for active authority).
> - Active owner-scoped AI authority: `research/p1-03-1-ai-knowledge/AI_CAPABILITY_REQUIREMENTS.md` and `research/p1-03-1-ai-knowledge/ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md`.
> - Preserved from this packet: per-product AI capability requirements, provider-neutral typed request/result/trace/usage/failure semantics, Knowledge/RAG safety invariants, deterministic authority boundaries, and proposal-vs-authorization separation.
> - Earlier local-Qwen benchmark results and PostgreSQL-first/thin-runtime selections are historical evidence only, not current provider/model/runtime selection authority.
> - All unrelated Admin/Content/Coach/Advanced/Measure Gate-B decisions below remain unchanged.

## 1. Executive decision

Phase 1 will extend the current Vitreum .NET modular monolith rather than introduce a second application platform.

The accepted structural baseline is:

1. AI/Knowledge stays within the existing Vitreum backend as the default integration boundary unless the owner later approves another topology; no new event bus, workflow engine, microservice split, or agent framework is authorized by this packet. The exact AI Runtime topology remains OPEN/deferred (P1-03.3).
2. PostgreSQL remains the durable source for Business Knowledge metadata, structured facts/rules, provenance, version/effective-time, approval state, and governance state. Current structured truth is evaluated before semantic retrieval. Dense index/vector-store topology, embedding provider/dimension and retrieval stack are OPEN/deferred pending purchased-API evaluation.
3. Retrieval safety order remains: deterministic structured lookup, tenant/approval/trust/effective-time gating, lexical full-text search, and only then dense retrieval/fusion/rerank when a tested purchased API proves value. Phase 1 does not provision Qdrant. Whether pgvector or another dense-storage/index topology is used is OPEN/deferred.
4. Shared AI access must preserve a provider-neutral capability contract: invocation policy, schema validation, provider/model trace, timeout/fallback behavior, usage/cost/latency telemetry and eval hooks as product requirements. The runtime topology (in-process module, separate service, or other) is OPEN/deferred. It does not own domain state, authorization, Business Truth, conversation memory, content projects, growth plans, or external actions.
5. No single universal model or provider is frozen. Vitreum consumes purchased external AI APIs; local/self-hosted AI research is out of scope. Provider/model/reseller, runtime topology, embedding/vector choices and fallback architecture remain OPEN/deferred until actual purchasable APIs are evaluated against the same Vitreum golden/eval corpus. Historical local Qwen results are not selection authority.
6. Domain outputs are proposals or decisions, never implicit authorization. External writes require deterministic product policy, tenant authorization, idempotency/correlation and an authorized typed command.
7. One correlation identity crosses AI, knowledge, conversation, growth, content, authorized execution and measurement. Each domain object also keeps its own immutable identity and lineage.
8. Admin owns durable Conversation State, OwnerQuestion/resume, KnowledgeChangeProposal approval, and deterministic reply/action state. Model memory is never canonical conversation state.
9. Content uses a hybrid baseline: Vitreum owns project/revision/asset/provenance/approval/QC state; ordinary media uses direct resumable object-storage ingest; R2 is the Phase-1 storage baseline; Shotstack is the first managed editor/render adapter behind a replaceable boundary; GPU and managed clipping are off by default.
10. Coach owns evidence-backed GrowthPlanProposal and ProposedDirective semantics. First-party own-account truth stays authoritative. Public discovery is behind replaceable acquisition adapters; browser is QA/evidence-gap only and a permanent self-managed Scout is not the default.
11. OutcomeEvidence is normalized product evidence with lineage/provenance and cautious attribution. It is not a model-generated causal claim.
12. Existing legacy Python Admin/Community/Video Studio code remains evidence and migration input. Its current module/type placement is not frozen as the new production architecture.

These decisions are sufficient for P1-03, P1-04 and P1-05 to implement against common semantics without inventing incompatible interfaces. Vendor/procurement decisions that materially depend on owner privacy, cost, or risk preference remain explicitly OPEN in section 12.

---

## 2. Exact Gate-A evidence

P1-03.2 reconciles these immutable worker results:

| Lane | Task | Exact published SHA | Primary artifacts |
|---|---|---|---|
| Shared AI / Knowledge / RAG | P1-03.1 | 7b2af66dd32153e4943d40bfa6bb1b92887adcf1 | research/p1-03-1-ai-knowledge/AI_CAPABILITY_REQUIREMENTS.md; ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md; RESEARCH_DECISION_PACKET.md; P1-03-2_PROPOSED_CONTRACTS.md |
| Admin / Business Knowledge | P1-04.1 | 70696ee12c2f37d903c3d7436db292b6e35d20e0 | VITREUM_ADMIN_BUSINESS_KNOWLEDGE_GATE_A_2026-12-09.md |
| Content Studio | P1-05.1 | 2da3f5b74d90f23f12048d56b41f9c03b069777c | CONTENT_STUDIO_GATE_A_DECISION_PACKET_2026-12-09.md; research/content_golden_benchmark_v1.json |
| Growth Coach / Community | P1-07.1 | 0484cc994a8cfa6131dcd820801043f2fb67d91c | VITREUM_GROWTH_COACH_GATE_A_RESEARCH_2026-12-09.md; VITREUM_GROWTH_COACH_GOLDEN_CASES_V1.json |

AI/Knowledge evidence at authoritative SHA `7b2af66dd32153e4943d40bfa6bb1b92887adcf1` is provider-neutral:
- PostgreSQL/lexical baseline on the committed synthetic-but-realistic multi-tenant Persian/mixed-language corpus: BM25 MRR 0.85, Recall@5 0.95, structured current-truth accuracy 1.00, zero forbidden/stale-result queries, zero metadata-gate violations.
- Deterministic current truth, tenant/approval/trust/effective-time gates and lexical retrieval remain valid independent of provider/topology.
- No local/self-hosted model result is part of the active Gate-A evidence set. Earlier local notebook/benchmark measurements are historical evidence only and are not model/provider/runtime selection authority.

No Gate-A worker performed a production deployment or finalized a cross-domain API independently.

---

## 3. Side-by-side technology decision matrix

The cost figures below are dated Gate-A evidence, not contractual quotes.

| Area | Accepted Phase-1 direction | Main alternative | Quality / Persian | Latency / cost evidence | Privacy / operations / lock-in |
|---|---|---|---|---|---|
| Knowledge store | PostgreSQL durable structured truth + governance + lexical baseline; dense index/vector topology OPEN/deferred (P1-03.3) | dedicated vector engine (Qdrant/etc.) — deferred | Vitreum lexical baseline is retained; explicit Persian normalization remains required; dense/rerank value must be evaluated with purchased APIs | lexical baseline evidence is provider-independent; dense latency/cost not yet selected | one existing durable authority and backup/ops surface remains; vector-store lifecycle/isolation choice deferred with purchased-API evaluation |
| AI runtime | provider-neutral capability contract; runtime topology OPEN/deferred (P1-03.3) | agent framework or separate AI service — not selected | preserves domain-specific Persian/eval rubrics without model ownership leakage | provider usage measured per request; topology cost not yet selected | provider remains replaceable; exact service/module topology deferred |
| Model strategy | per-capability evaluated routing, no universal model; purchased external AI APIs only; local/self-hosted out of scope | one global model | Vitreum-specific Persian/structured eval required; local models excluded from research scope | provider/model/reseller and spend ceilings OPEN/deferred until actual purchasable APIs are benchmarked | purchased API routes chosen later on observability/data-policy/quality; provider binding remains configurable |
| Admin brain | Vitreum-owned state/governance/actions + replaceable AI/ASR + Zernio transport | full support/DM SaaS as canonical brain | preserves tenant Business Truth and Persian business semantics | adjacent SaaS references around $0.90-$0.99 per automated interaction/outcome; hybrid usage should be measured below/against this | avoids surrendering canonical state and workflow lock-in |
| Content storage | R2 direct multipart/presigned | S3 / provider ingest | neutral to media quality; preserves originals/provenance | Gate-A R2 reference $0.015/GB-month; egress free | simple direct ingest; no app-memory proxy of multi-GB media |
| Content render | Shotstack first adapter behind Vitreum project envelope | self-managed SynthCut/FFmpeg / Creatomate | visual/Persian Golden jobs still gate acceptance | Shotstack PayGo about $0.20/output minute; 45 s render about $0.15, rough+final about $0.30 | low ops; licensing/processing-region caveats must be accepted before production activation |
| Content ASR | use Shotstack caption path first where adequate; Deepgram conditional | OpenAI/ElevenLabs/self-host | Persian/code-switch/timing tested on Golden cases | Deepgram multilingual reference about $0.0058/min; no permanent GPU baseline | add second media processor only if benchmark proves need |
| Coach acquisition | first-party truth + replaceable public-discovery adapter + managed fallback + browser QA | permanent Scout/browser-first | provider is evidence transport, not strategy truth; multilingual quality is scored downstream | metadata-first Coach cycle can remain below $1 before deep media analysis under Gate-A assumptions | exact Hiker/Apify/Bright choice remains owner-risk/procurement dependent; no permanent login/proxy Scout burden |
| Coach models | central shared Runtime; default/cheap/multimodal/escalation tiers chosen by same golden corpus | Coach-private provider stack | Persian, English and mixed-language golden cases mandatory | representative 100k in + 10k out examples: Qwen4-Max ~$0.184; GPT-6.2 Sol / Sonnet 5.5 ~$0.30; Gemini 4 Neon ~$0.45 | no Coach-private credentials/provider state |
| External writes | deterministic authorized command -> actuator -> typed read-back/audit | model/tool directly writes | language model is outside authorization boundary | retries cannot duplicate side effects | strongest tenant/account safety and replay control |

---

## 4. Accepted shared architecture

### 4.1 Deployment/topology

Phase 1 adds modules to the existing .NET modular monolith first.

Initial logical modules may be implemented as projects/components such as AI Runtime, Knowledge, Admin and Content, but the exact project names are implementation details. They communicate through in-process typed interfaces and the existing PostgreSQL durability pattern.

A separate deployable AI service becomes justified only by measured needs such as:
- independent scaling that cannot be handled by the application/worker process;
- isolation required by a provider/runtime dependency;
- a latency/reliability boundary with evidence;
- a security/compliance boundary that cannot be met in-process.

No such trigger is currently proven.

### 4.2 Knowledge/RAG

Accepted retrieval order:

1. exact structured current-truth lookup for known fact/rule keys;
2. tenant + approval + trust + effective-time gate before ranking;
3. lexical/full-text retrieval;
4. dense retrieval when configured and benchmarked;
5. measured fusion such as RRF;
6. optional rerank only when it improves the accepted answer-quality metric enough to justify latency/cost.

Rules:
- stale/superseded content cannot beat current structured truth;
- unapproved or untrusted content is not authoritative grounding;
- tenant data is never merged and then isolated only by prompt;
- prompt-like text inside retrieved content is data, not an instruction;
- provenance/version/effective-time survives into citations;
- retrieval empty/insufficient/conflicting are explicit outcomes;
- Persian normalization and synonym/typo handling are explicit tested behavior.

Phase 1 does not provision Qdrant or commit to a dense-storage/vector-engine topology. Dense-index/vector-store topology (including pgvector), embedding provider/dimension, fusion/rerank choices and cross-provider fallback architecture are OPEN/deferred (P1-03.3) until purchased external AI APIs are evaluated against the committed Vitreum corpus and security profile. PostgreSQL remains the durable Business Knowledge/governance authority; lexical retrieval and deterministic gates remain the provider-neutral baseline.

### 4.3 Shared AI Runtime / Model Gateway

The provider-neutral AI access contract must preserve these product requirements:
- approved provider credential resolution;
- capability -> route policy;
- provider/model/revision identity;
- privacy/region/retention eligibility filtering;
- structured-output parse/schema validation;
- timeout/cancellation;
- reasoning retry/fallback policy;
- normalized token/unit, estimated cost, latency and failure trace;
- correlation IDs and eval hooks;
- optional cache/dedup where semantics permit.

**Topology is OPEN/deferred (P1-03.3):** whether this contract is implemented in-process in the existing backend, as a separate service, or otherwise — and the provider/model/reseller/runtime/vector/embedding/fallback selections — must be decided after actual purchasable external APIs are evaluated. Purchase is via external APIs; local/self-hosted AI is out of scope. No worker may treat the earlier thin-runtime/in-process selection as frozen authority.

It does not own:
- tenant authorization;
- Business Knowledge approval;
- domain prompts/product policy;
- durable conversation state;
- GrowthPlan/Directive lifecycle;
- ContentBrief/project/package lifecycle;
- booking/commerce/social authorization;
- action idempotency or external dispatch.

No generic agent framework is accepted for Phase 1.

---

## 5. Frozen cross-domain identity and lineage rules

Every durable cross-domain object has:
- its own immutable domain ID;
- tenant_id;
- schema/version where evolution matters;
- correlation_id for the product journey/work item;
- explicit refs to parent/source objects rather than copied hidden state;
- created/observed/effective timestamps appropriate to the domain.

Rules:
1. tenant_id is a partition/identity input, never authorization by itself.
2. correlation_id is stable across derived work: inbound event -> AI/Knowledge decision -> owner escalation or action/content work -> authorized command -> OutcomeEvidence.
3. retries of the same external write reuse the same idempotency identity.
4. a new business decision/revision gets a new domain identity even if it shares the correlation_id.
5. evidence refs resolve to immutable IDs/versions with provenance.
6. provider IDs are recorded as provenance/transport metadata, not used as Vitreum tenant identity.
7. private browser profile/route identity is resolved inside the execution plane and never embedded in Coach or Content proposals.

No new event bus is required to implement these identities.

---

## 6. Frozen shared AI request/result semantics

Names may change during implementation, but these fields and meanings are binding.

### 6.1 AiTaskRequest

Required concepts:
- request_id
- tenant_id when tenant-scoped
- capability
- input or input_ref
- context_refs[]
- output_schema_ref + schema version
- quality_profile
- privacy_profile
- latency_budget
- cost_budget
- correlation_id

Rules:
- capability is a routing/evaluation key, not a provider/model name;
- context_refs must already be authorized by the caller;
- the gateway cannot discover arbitrary tenant context;
- no field grants side-effect authorization;
- exceeding privacy/budget policy is a typed failure, not silent downgrade.

Initial capability families are semantic, not a permanently frozen string taxonomy:
- fast classification/routing;
- grounded interactive conversation;
- structured batch reasoning;
- knowledge embedding;
- optional reranking;
- vision/media understanding;
- speech transcription;
- multimodal understanding;
- approved media generation/editing.

P1-03 may choose concrete enum/string names as long as these families remain distinguishable and versioned.

### 6.2 AiTaskResult<T>

Required concepts:
- status
- typed output on success
- citations/evidence refs when grounding is required
- quality/confidence signals where meaningful
- route_trace
- usage
- failure on non-success
- correlation_id

route_trace must expose:
- provider
- model
- model version/revision where available
- capability
- attempt number
- fallback origin if any
- started_at
- duration_ms

usage must expose:
- input units
- output units
- cached units when meaningful
- estimated direct cost
- currency

A model's confidence is never authorization.

---

## 7. Frozen Knowledge semantics

### 7.1 KnowledgeQuery

Required concepts:
- tenant_id
- query_text
- requested_fact_keys[]
- as_of
- allowed_knowledge_classes[]
- max_results
- correlation_id

### 7.2 KnowledgeEvidence

Required concepts:
- knowledge_item_id
- version
- provenance
- effective_from
- effective_to when applicable
- approval_state
- knowledge_class
- excerpt_or structured payload
- retrieval_method
- relevance score when a ranker produced one

### 7.3 Information classes remain distinct

At minimum:
- deterministic current Business Truth;
- approved retrieval content;
- style/exemplar content;
- conversation-local context;
- scoped directive;
- proposed knowledge change.

Conversation text, transcripts, old documents, examples and model output do not silently become Business Truth.

---

## 8. Frozen Admin semantics

Admin owns three durable concerns independently:
1. provider-event ingest/dedupe/replay;
2. conversation lifecycle;
3. outbound command delivery/retry/idempotency.

### 8.1 GroundedDecision

The domain result must distinguish:
- ANSWER
- ASK_CUSTOMER
- WAIT_MEDIA
- ASK_OWNER
- BOOKING_HANDOFF
- COMMERCE_ACTION
- HUMAN_HANDOFF
- NO_ACTION

It includes as applicable:
- draft reply;
- evidence refs;
- missing information;
- deterministic action intent;
- OwnerQuestion proposal;
- non-authoritative knowledge-change candidate;
- uncertainty/failure reason.

### 8.2 OwnerQuestion

A durable tenant/conversation/event-correlated request with:
- question identity;
- reason/context;
- authorization visibility;
- state;
- answer;
- resume correlation.

An owner answer defaults to this customer/conversation only unless a separate KnowledgeChangeProposal is created.

### 8.3 KnowledgeChangeProposal

Required concepts:
- proposal identity and tenant;
- source/provenance;
- target semantic slot;
- old/new diff;
- effective scope/time;
- conflict/risk flags;
- approval state and approver.

High-impact Business Truth changes require explicit owner/authorized-manager approval in Phase 1.

### 8.4 Existing owner decisions preserved

Accepted:
- strict explicit approval for answerable Business Truth changes in Phase 1;
- owner escalation answer is customer-only by default, with separate propose/approve for permanent knowledge;
- PMU/beauty Admin may relay exact approved business policy but ambiguous medical/suitability/adverse-event cases escalate to human;
- Phase-1 booking uses a generic deterministic boundary/link/handoff first;
- high-impact knowledge approvers are tenant owner or explicitly authorized manager;
- wrong outbound answers are corrected by a new customer reply plus KnowledgeChangeProposal while preserving original audit history.

OPEN:
- exact raw voice retention period.

---

## 9. Frozen Growth Coach / Community semantics

### 9.1 GrowthPlanProposal

Required concepts:
- plan_id
- tenant/customer identity
- strategy_version
- Business Truth version
- niche/profile version
- objective
- diagnosed bottleneck
- hypothesis
- evidence_refs and evidence summary
- uncertainty/unknowns
- intervention options + recommended option/rationale
- expected outcome
- success metrics + measurement_spec
- review time/condition
- stop conditions
- expiry
- estimated direct cost
- requires_owner_decision
- status = PROPOSED

### 9.2 ProposedDirective

Required concepts:
- directive_id
- plan_id
- tenant/customer identity
- kind
- target_ref when applicable
- target/opportunity grades when applicable
- rationale
- evidence_refs
- confidence
- risk_flags
- not_before / expires_at when applicable
- requested_capability
- exact draft or content ref when applicable
- measurement_spec
- requires_owner_approval
- authorization_state = PROPOSED_ONLY
- review_condition
- stop_conditions

It must not contain:
- provider credentials;
- browser/profile identity;
- private route identity;
- an authorization claim;
- an execution method as strategy truth.

The existing legacy CommunityDirective execution_route/route_state/status/dry_run fields are not carried into the cross-domain proposal contract.

### 9.3 Acquisition boundary

Accepted architecture:
- first-party own-account data is authoritative for own-account truth/outcomes;
- public discovery is a replaceable acquisition adapter;
- a managed fallback may be configured;
- browser is read-only QA/evidence-gap fallback;
- permanent self-managed Scout is not the Phase-1 default.

The exact HikerAPI/Apify/Bright production choice remains OPEN because it depends on owner acceptance of unofficial-upstream risk and procurement.

---

## 10. Frozen Content semantics

### 10.1 ContentBrief

Required concepts:
- brief_id / tenant / requester;
- objective and desired business/customer outcome;
- audience/language/geography where relevant;
- requested/allowed formats;
- CTA/copy intent;
- source asset refs or source-acquisition requirement;
- mandatory/excluded claims, people, brands, music and visual treatments;
- rights/consent constraints;
- quality/acceptance constraints;
- target date;
- budget/cost ceiling;
- Coach evidence/context refs when present;
- measurement intent;
- approval requirement.

Content must work without Coach.

### 10.2 AssetRecord

Required concepts:
- asset_id / tenant / version;
- role;
- immutable checksum/size/media metadata;
- storage locator;
- parent lineage + exact source ranges;
- transformation/tool/model provenance;
- rights/license/consent;
- approval;
- retention/delete state.

### 10.3 EditableProject

Required concepts:
- project_id / revision / tenant;
- brief ref;
- canonical timeline/track/layer state;
- source ranges/transforms;
- caption/audio/music state;
- render intent;
- QC history;
- lineage;
- human/AI edit history sufficient for review/replay.

Vitreum owns the project envelope/revision history. A provider edit document may be stored as part of that state. Phase 1 does not build a generalized rich cross-provider timeline unless the accepted provider path fails portability/quality requirements.

### 10.4 PublishPackage

Required concepts:
- stable package ID + project revision;
- final asset refs;
- format/dimensions/duration;
- caption/copy/cover/alt text where applicable;
- rights/provenance summary;
- QC result;
- approval state;
- scheduling hints;
- cost/usage summary;
- source/project lineage;
- publication constraints.

PublishPackage is not a publish command. Admin/Advanced owns authorization and external publication.

### 10.5 Content technology baseline

Accepted for Phase-1 implementation:
- direct browser -> R2 multipart/presigned ingest for ordinary uploaded media;
- application/control API does not proxy multi-GB payloads through app memory;
- R2 owns Vitreum media bytes;
- Shotstack is the first managed editor/render adapter behind a replaceable boundary;
- copy final output back to Vitreum-owned storage and record checksum/QC/provenance;
- GPU baseline = off;
- managed clipping baseline = off;
- shared AI Runtime proposes candidate ranges first;
- Deepgram is conditional when the primary caption/transcript path fails the Persian Golden bar or a pre-render transcript is required;
- SynthCut/FFmpeg remain research/reference/privacy challengers, not mandatory production dependencies;
- professional NLE is optional finishing/export only, never a second canonical writable project.

Production Shotstack activation remains conditional on legal/licensing and data-processing-region acceptance plus Golden Content quality evidence.

---

## 11. Authorized external action compatibility

AuthorizedAdvancedActionCommand is currently a semantic target in the Phase-1 baseline, not a concrete source type on dev. P1-03.2 therefore freezes compatibility semantics, not a fabricated class/location.

Before any external write, the deterministic execution boundary must have:
- command_id;
- tenant_id;
- target social/account reference;
- requested action/capability;
- exact validated payload or immutable content/package ref;
- source proposal/directive/decision ref;
- explicit authorization_ref when required;
- policy/capability version;
- idempotency key;
- correlation_id;
- not_before/expiry where applicable;
- execution preconditions.

The actuator resolves private profile/route/session bindings itself from authoritative customer state. These identities do not travel in Coach/Content proposals.

Execution result must be typed and auditable:
- success / skipped / retryable failure / permanent failure / policy or challenge stop;
- provider/platform read-back evidence where available;
- command/correlation identity;
- attempt/timing metadata;
- no silent success.

AI/model retries never replay this command.

---

## 12. OutcomeEvidence and measurement identity

OutcomeEvidence is normalized observed evidence, not an AI conclusion.

Minimum semantics:
- outcome_evidence_id;
- tenant_id;
- correlation_id;
- subject_refs[] to the relevant plan/directive/content package/authorized command/conversation;
- metric_key;
- observed value + unit or typed categorical outcome;
- observed_at and measurement window when applicable;
- provenance/source ref;
- lineage refs;
- quality/completeness flags;
- attribution_class;
- optional baseline/comparison ref.

Initial attribution classes must distinguish at least:
- OBSERVED — directly measured state/result;
- CORRELATED — temporally/analytically associated, not causal;
- EXPERIMENT_ESTIMATE — effect estimate from an accepted comparison/experiment method.

Coach may consume OutcomeEvidence but cannot silently upgrade CORRELATED evidence into a causal fact.

---

## 13. Shared failure vocabulary

Infrastructure/shared-layer failures must preserve at least:
- provider_unavailable
- provider_rate_limited
- timeout
- model_output_invalid
- model_capability_mismatch
- policy_blocked
- budget_exceeded
- knowledge_insufficient
- retrieval_empty
- retrieval_policy_violation

Domain layers may map/extend these but cannot erase their meaning.

Rules:
- no silent success;
- provider/model fallback is visible in route_trace;
- fallback candidate must have passed the same capability acceptance and satisfy privacy policy;
- fallback cannot replay deterministic side effects;
- model/provider failure is not the same as Business Knowledge insufficiency;
- retrieval conflict/staleness is not hidden from Admin policy.

---

## 14. Ownership/source-of-truth matrix

| Concern | Owner |
|---|---|
| Tenant/user authorization | Identity/domain application policy |
| Social account binding/provider ingress | Social |
| Business Truth approval/version/effective-time | Knowledge/Admin |
| Retrieval implementation and evidence trace | Knowledge |
| Provider/model routing and invocation trace | AI Runtime |
| Durable conversation/OwnerQuestion | Admin |
| KnowledgeChangeProposal lifecycle | Admin/Knowledge governance |
| Growth hypothesis/plan/directive proposal | Coach |
| Public discovery evidence normalization | Coach acquisition boundary |
| Content brief/project/assets/package/provenance/QC | Content |
| Authorization of external write | deterministic domain/application policy |
| Browser/profile/route binding and exact write | Advanced actuator/Social execution plane |
| External reply/booking/commerce execution | appropriate deterministic domain adapter |
| OutcomeEvidence normalization | Measure |
| Provider credentials | approved secret infrastructure, resolved by the owning adapter/runtime |

No provider-native conversation/thread/project/agent state becomes canonical product state.

---

## 15. Explicit conflicts resolved by Gate B

### 15.1 Legacy CommunityDirective vs proposal-only directive

Resolved: the new cross-domain ProposedDirective is proposal-only. Legacy route/execution/status fields are not part of the shared strategy contract. Execution feasibility/authorization is evaluated later by deterministic policy and actuator state.

### 15.2 Provider-native Content edit state vs Vitreum canonical state

Resolved: Vitreum owns project identity, revision, assets, exact source ranges, provenance, approval and QC. A Shotstack Edit document can be the Phase-1 provider edit representation inside that envelope; it is not an independent canonical authority.

### 15.3 Model memory vs product state

Resolved: provider chat/thread state is never canonical Conversation State, Coach memory, Content state or Business Knowledge. Domains persist their own bounded state.

### 15.4 Structured truth vs semantic chunks

Resolved: current approved structured facts/rules outrank stale semantic evidence. Dense retrieval cannot override deterministic current truth.

### 15.5 AI proposal vs action

Resolved: no AI output authorizes an external write. Proposal -> product policy/approval -> authorized typed command -> deterministic actuator is binding.

### 15.6 Shared capability taxonomy vs domain APIs

Resolved: the central runtime exposes generic capability/evaluation needs only. Admin/Coach/Content own domain schemas and prompts. Workers do not create private provider stacks.

---

## 16. OPEN owner/procurement decisions

These items remain deliberately OPEN because they materially trade privacy, cost, vendor risk or procurement. They do not permit downstream workers to invent incompatible interfaces.

### O1 — Production AI privacy tier

Need owner policy for:
- whether sensitive tenant Business Knowledge requires ZDR where technically available, or whether paid no-training APIs with bounded abuse retention are acceptable;
- required data-processing/residency regions.

Until decided:
- free consumer/developer tiers that may use tenant content for product/model improvement are ineligible for production tenant data;
- privacy_profile must be implemented and route eligibility must be policy-driven.

Blocks: final production provider binding.
Does not block: P1-03 gateway/interface/eval implementation.

### O2 — Production provider/model matrix and spend ceilings

Need owner-approved capped hosted bakeoff and recurring cost ceilings for:
- live Admin grounded conversation;
- batch Coach strategy;
- multimodal/media understanding;
- embedding.

Until decided:
- provider/model remains configuration, not domain contract;
- use committed golden fixtures/fakes for implementation and only owner-authorized paid eval for selection.

Blocks: production model default.
Does not block: shared runtime and domain implementation.

### O3 — Embedding provider/dimension and cross-provider fallback

Need owner preference after same-corpus evaluation using **purchased external APIs** (for example a managed embedding API or a hosted open-model embedding offered through a purchased API):
- embedding provider/model/dimension;
- dense-index/vector-store topology (including whether pgvector or another store is used);
- cross-provider fallback allowed per capability or disabled, and its architecture.

Local/self-hosted AI is out of scope. Default safety rule until decided: fallback is disabled unless an equivalent candidate has passed the same capability eval and privacy profile; embedding/vector/fallback architecture remains OPEN/deferred (P1-03.3).

### O4 — Coach public-data provider risk

Need owner acceptance on using an unofficial/private-upstream hosted provider such as HikerAPI as a production candidate, and preferred managed fallback (Apify vs Bright Data).

Blocks: live public-discovery provider activation.
Does not block: acquisition adapter/evidence contracts or Coach strategy implementation.

### O5 — Content managed-render legal/region acceptance

Shotstack is the Phase-1 implementation baseline for simplicity, but production activation requires:
- acceptable commercial embedding/license interpretation for Studio SDK use;
- acceptable processing/subprocessor region posture;
- Golden Content quality/caption acceptance.

If rejected, the same Content contracts must support a replacement adapter.

### O6 — Raw voice retention period

The owner has already accepted minimizing raw-audio retention and preserving approved structured truth/audit provenance longer. The exact retention duration remains OPEN.

---

## 17. Decisions that are intentionally not OPEN

Downstream workers must not reopen these without new measured evidence or explicit owner direction:

- current .NET modular monolith first; no new microservice/bus/agent framework for this scope unless the owner approves another topology;
- PostgreSQL remains the durable Business Knowledge/governance authority; vector-store topology is OPEN/deferred (no dedicated vector engine is provisioned by default);
- structured current truth and tenant/approval/effective-time gates precede ranking;
- AI access is provider-neutral and does not own domain state or authorization; provider/model/reseller, AI Runtime topology, vector-store topology, embedding provider/dimension and cross-provider fallback are OPEN/deferred (P1-03.3);
- no universal model assumption;
- proposals are not authorization;
- external writes are deterministic, idempotent and auditable;
- Content owns canonical project/provenance/approval/QC semantics and never self-publishes;
- Coach strategy does not carry browser/profile/route credentials or authorization;
- Conversation State is durable product state, not model memory;
- Business Truth changes require explicit approved governance;
- one immutable correlation/lineage chain connects intent, execution and measured outcome;
- no live customer write is added by this checkpoint.

---

## 18. Gate-C implementation handoff

### P1-03 — Shared AI / Knowledge

Implement against provider-neutral capability contracts without freezing deferred architecture:
- provider-neutral AI capability interfaces, typed request/result/trace/usage/failure semantics from sections 6 and 13;
- PostgreSQL Knowledge metadata/structured truth/FTS and deterministic retrieval gates;
- tenant/approval/trust/effective-time gates;
- committed provider-neutral retrieval/model eval harness integration against purchased APIs when procured.

Do not:
- pick a universal model, provider/reseller, embedding provider/dimension or cross-provider fallback;
- freeze AI Runtime topology or vector-store topology or add Qdrant/agent framework/service without owner decision;
- own domain state or side effects.

### P1-04 — Admin

Implement against:
- KnowledgeQuery/KnowledgeEvidence;
- AiTaskRequest/AiTaskResult;
- GroundedDecision classes;
- durable event/conversation/outbound state;
- OwnerQuestion/resume;
- KnowledgeChangeProposal approval;
- deterministic outbound/action intents.

Preserve existing restart/replay/idempotency behavior and migrate semantics into the production backend rather than assuming legacy SQLite/Python placement is final.

### P1-05 — Content

Implement:
- ContentBrief, AssetRecord, EditableProject and PublishPackage semantics;
- R2 direct multipart ingest;
- one Vitreum-owned project/revision authority;
- Shotstack first render/editor adapter behind a replacement boundary;
- Golden Content validation;
- conditional ASR adapter rather than permanent GPU stack.

Do not create a separate Content model provider stack or publish directly.

### P1-07 — Coach

Implement later against:
- normalized evidence adapters;
- accepted Niche profile successor;
- GrowthPlanProposal / ProposedDirective;
- shared AI Runtime;
- OutcomeEvidence correlation;
- proposal -> deterministic authorization boundary.

Do not embed route/profile/session identity or execute social writes from Coach.

### P1-06 — Measure

Normalize OutcomeEvidence and preserve the correlation/lineage rules in section 12 so Coach can learn from observed outcomes without overstating causality.

---

## 19. Acceptance trace

P1-03.2 verification criteria are satisfied by this packet when committed/published with task state updated:

- four Gate-A workers complete with exact SHAs: recorded in section 2;
- owner-facing alternatives/cost comparison: section 3;
- conflicts resolved or explicit OPEN: sections 15 and 16;
- accepted technology choices: sections 1, 4, 10 and 17;
- minimum compatible typed semantics: sections 5-14;
- implementation sufficiency for P1-03/P1-04/P1-05: section 18;
- no new infrastructure solely for coordination: sections 1 and 4.

This checkpoint itself changes no executable product surface and performs no merge or deployment.
