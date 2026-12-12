# Vitreum Whole Product Architecture

> **Authority note (2026-12-04):** supporting architecture/detail document. `VITREUM_PROJECT_REFERENCE.md` is canonical for product intent, capability semantics and OPEN/DECIDED state. This file may refine architecture but must not silently redefine the product.


Status: DISCOVERY AUTHORITY
Date: 2026-10-02

This is the product-wide architecture snapshot after the Zernio/Admin provider decision. It is broader than Instagram/Admin, Video Studio, or Trend Coach individually.

Repository development tools such as Shrimp, Developer, GitNexus and LSP are **outside this product architecture**. They help the engineering agent plan/inspect/implement the codebase; they are not Vitreum services, bounded contexts, runtime dependencies or customer features.

The founder is technical but is building a first commercial product. Product completeness must not depend on the founder already knowing which infrastructure concepts to ask about. Hidden needs such as RAG, embeddings, queueing, calendar truth, object storage, evaluation, security, and failure recovery must be derived from requirements by the architecture process.

## 0. Founder's original intent — why three products, why Admin first

**Owner decision — preserve as the north star for discovery and implementation.**

Vitreum is meant to help real customer businesses grow and operate their Instagram/social presence through AI-assisted but accountable workflows, not simply manufacture content, increase post counts or inflate vanity engagement metrics. The intended value includes meaningful relationships, responses to potential customers, qualified leads, bookings and business outcomes. The salon conversation is an illustrative business workflow, not a sector-specific product definition.

The decision to organize the offering into **three coordinated, independently valuable customer-facing products** is deliberate:

1. **Admin Core — required, Phase 1 priority.** Admin is the base operational product for managing customer-owned social accounts, inbound conversations, authorized actions, business knowledge, owner escalation, booking/business operations where configured, and publishing/measurement. Zernio is the chosen external provider for the social transport boundary only. Passing the Zernio PoC is not proof that all Admin product features are already production-ready.
2. **Growth Coach — optional.** Coach specializes in understanding business goals, studying evidence, forming growth hypotheses, and creating plans and experiments. It can supply scoped/approved operational directives to Admin or briefs to Content, but must remain useful even without Content. It must not secretly overwrite the owner's permanent business knowledge or independently bypass authorization.
3. **Content Studio — optional.** Content creates publishable creative material from many kinds of inputs (raw footage, photos, audio, existing/stock assets, generated media or text-only briefs) and produces the format justified by the task—Reel, Story, static creative, carousel, copy or other media. It can be commissioned by Coach **or used directly without Coach**. Video Studio is an important production substrate, not the whole commercial Content product.

**Reasoning behind the three-product composition:** separate the operational ability to serve customers and take authorized action (**Admin**) from evidence-based growth planning (**Coach**) and creative asset production (**Content**). This avoids turning every customer into a mandatory Coach → Content → Admin journey and keeps the product affordable and useful for customers with different needs, existing assets, and budgets.

The currently intended valid product configurations are **Admin**, **Admin + Coach**, **Admin + Content**, and **Full Growth (all three)**. Admin is the required anchor for Phase 1. Coach and Content are optional customer-facing capabilities rather than separate, isolated products; together they share identity/tenancy, permission, knowledge governance, AI/model selection, audit, event/action contracts and measurement infrastructure. Shared infrastructure is **not** a fourth product, and these modules need not be separate network services.

**Integration intent:** Coach recommendations become versioned, explicit plans; accepted plans can request human-approved Admin actions or Content briefs; Content outputs reviewed, rights-aware publishable packages; Admin executes permitted actions through the selected social provider and reports outcomes. Admin remains useful without Coach or Content; Coach can recommend non-content actions; Content can operate from a direct owner brief. AI should reason over current customer-specific knowledge and ask the owner when uncertain; authoritative business facts, booking slots, permissions and state are kept in deterministic systems.

**Decision boundary:** this is an owner-level product and Phase 1 priority decision. Precise scope, subscriptions/pricing, model and storage choices, reliability budgets, actual platform-enabled engagement operations and broader rollout details remain subject to the existing discovery and evidence process; they are not silently inferred from the three-product choice. See section 14 and `VITREUM_WHOLE_PRODUCT_OPERATING_CONCEPT_RESEARCH.md` for the supported configurations and interface details.

## 1. Product thesis

Vitreum is not one AI bot and not a pile of independent agents.

Its core operating loop is:

~~~text
Observe
  ↓
Understand
  ↓
Decide
  ↓
Plan
  ↓
Execute
  ↓
Measure
  ↓
Learn
  ↺
~~~

Main roles in this loop:

- Coach: understand + decide.
- Plan Compiler / Orchestrator: turn strategy into executable work.
- Content System: create assets required by the plan.
- Admin / Social Execution: perform actions on customer accounts.
- Conversation Engine: manage inbound customer journeys.
- Knowledge Studio: capture customer-specific expertise, facts, rules, examples.
- Booking / Commerce Operations: own deterministic appointment/transaction truth.
- Measure / Attribution: connect actions to outcomes.
- Human Escalation: let the owner/expert resolve uncertainty.
- AI Runtime / Model Gateway: replaceable reasoning infrastructure, never durable source of truth.

Zernio is the final selected social transport/control-plane under Admin. It is not the product itself.

## 2. Architecture methods

Use complementary methods rather than one agent framework:

- ISO/IEC/IEEE 42010:2022 for architecture descriptions, stakeholders, concerns, viewpoints.
- BPMN 2.0.2 semantics for tasks, branches, waits, human intervention, timers, and continuation.
- Domain-Driven Design bounded-context discipline for ownership/source-of-truth boundaries; this does not imply microservices.
- ISO/IEC 25010:2023 for measurable quality requirements beyond "works".
- NIST AI RMF 1.0 + GenAI Profile for GOVERN / MAP / MEASURE / MANAGE of AI risk.
- SEI ATAM-style review for architecture risks, sensitivity points, and trade-offs before expensive implementation.
- OWASP GenAI/LLM guidance for prompt injection, sensitive-data disclosure, data poisoning, tool/output risks.
- CloudEvents concepts for provider-neutral event envelopes where useful; this does not imply Kafka.
- RFC 5545/iCalendar concepts for booking/calendar interoperability.
- tus/resumable-upload concepts as a candidate for large browser uploads.

These are evaluation/description methods, not mandates to install specific technology.

## 3. Bounded contexts

### 3.1 Customer / Business Control Plane

Owns tenant/workspace identity, product users/roles, subscription/entitlements, connected social accounts, business settings, permissions, customer timezone/locale, and provider mappings.

No external provider or AI model owns Vitreum identity.

### 3.2 Knowledge Studio

Allows the business owner/expert to teach Vitreum how that business works.

Inputs may include:

- typed text;
- voice notes;
- PDFs/documents;
- images;
- annotated image sets;
- FAQs;
- services/products;
- prices;
- policies/rules;
- good/bad response examples;
- tone guidance;
- exceptions;
- escalation instructions;
- preparation/after-care instructions.

Do not collapse all knowledge into one vector store.

Logical knowledge types:

~~~text
Facts
Rules / Policies
Examples / Exemplars
Procedures
Services / Products
Prices
Constraints / Contraindications
Tone / Response Guidance
Escalation Rules
~~~

Every knowledge object needs tenant ownership, provenance, version, effective/update time, approval state, source references, visibility/policy, and optional relationships.

### 3.3 Conversation & Relationship Engine

Owns durable multi-turn conversation state outside model memory.

Example flow:

~~~text
incoming message
→ understand intent
→ retrieve required knowledge
→ identify required operation
→ request missing information
→ receive image if needed
→ specialist reasoning if needed
→ query booking/commerce tools
→ propose response/action
→ policy/authorization
→ send
→ continue / close / escalate
~~~

Durable states can include WAITING_FOR_CUSTOMER, WAITING_FOR_IMAGE, WAITING_FOR_OWNER, WAITING_FOR_BOOKING_CONFIRMATION, READY_TO_REPLY, ESCALATED, COMPLETED.

A process restart or model change must not lose state.

### 3.4 Booking / Commerce Operations

Booking is a deterministic source of truth.

AI may interpret "Tuesday after 4" in the business timezone. Only Booking may assert actual availability.

~~~text
LLM interprets request
  ↓
Booking queries real availability
  ↓
LLM communicates exact choices
  ↓
customer confirms
  ↓
Booking commits reservation
  ↓
Conversation sends confirmation/instructions
~~~

The AI must never invent a slot.

Future source may be Vitreum-native booking, Google Calendar, Cal.com/another provider, or hybrid. That choice is an explicit gap.

### 3.5 Coach / Strategy

Coach is an **evidence-driven growth strategist and experiment manager**, not merely a chat interface and not merely a content-calendar generator. Its product purpose is to improve the customer's business outcomes through Instagram/social channels, while treating follower count, reach, views and engagement as intermediate signals rather than the final objective.

The Coach works from the Phase-0 outcome hierarchy: business outcome -> conversion -> relationship -> qualified audience -> content/distribution -> activities. It must diagnose the current bottleneck, form explicit hypotheses, select context-appropriate interventions, measure results and revise strategy.

Inputs can include business goals, offer/economics, target audience/geography, business capacity, knowledge, account analytics, historical content performance, conversation/booking outcomes, trend/Scout evidence, campaigns, available media, competitor/market evidence and historical plan outcomes.

A **current design hypothesis**, not a frozen output contract, is that Coach may produce a versioned typed Growth Plan containing goals, hypotheses, interventions, evidence/provenance, indicators, measurement instructions, review/stop conditions and dependencies. The final Coach output shape, schema and UX remain open and may differ materially from this example.

Example:

~~~text
Goal: increase qualified consultation inquiries

Plan:
- Tue 11:00 publish educational Story A
- Tue 18:30 publish Reel B
- Wed perform approved community engagement
- next 7 days prioritize DM conversion to consultation
- CTA ...
- review / stop conditions ...
~~~

### 3.6 Plan Compiler / Orchestrator

Coach does not directly call Instagram tools.

~~~text
Coach strategy
  ↓
candidate typed Growth Plan (test hypothesis)
  ↓
Plan Compiler
  ↓
Executable DAG / workflow
  ↓
Scheduler / Orchestrator
  ↓
Admin / Content / Booking / Measurement
~~~

Example:

~~~text
Task 1: content brief
Task 2: obtain/select assets       depends on 1
Task 3: produce Reel               depends on 1,2
Task 4: quality review             depends on 3
Task 5: publish at 19:00           depends on 4
Task 6: collect outcome metrics    depends on 5
~~~

Reuse the repository's existing typed-DAG/job discipline before adding a heavy workflow platform.

### 3.7 Admin / Social Execution

Admin is an execution capability set, not an AI identity.

Possible actors: human, Coach plan, Conversation Engine, automation, AI.

All should converge to a provider-neutral action contract:

~~~text
Decision
  ↓
ActionIntent
  ↓
policy + authorization
  ↓
Admin transport
  ↓
Zernio
  ↓
Instagram
~~~

Current Zernio boundary is selected and accepted.

### 3.8 Community Growth / Outbound Engagement — current test scaffold, not final contract

Community Growth is currently being explored as a Vitreum-owned evidence, discovery, ranking and decision capability. The present implementation and Phase 1F material are **test/research scaffolding only**. They do not freeze final Coach behavior, output structure, action vocabulary, ranking, timing, scheduler semantics, execution policy, or product UX.

The current simulation uses this working flow:

~~~text
NicheProfile
→ multi-source Discovery
→ Vitreum Community Index
→ deterministic eligibility/safety gates
→ Target relevance grade
→ fresh Opportunity grade
→ CommunityDirective or NO_ACTION
→ execution-route check
→ official provider / limited fallback / no execution
→ outcome attribution + customer-specific learning
~~~

Working assumptions used by the test harness, all subject to replacement after discovery/pilot evidence:
- discovery, ranking and execution are separated in the current scaffold;
- public/global evidence may be reusable while relationship/outcome/private evidence stays customer-scoped;
- the current fixture uses candidate classes such as DIRECT_PEER, COMPLEMENTARY_BUSINESS, LOCAL_HUB, CREATOR, PARTNER_SUPPLIER, CUSTOMER_COMMUNITY, IRRELEVANT and RISKY;
- PostgreSQL + structured/JSONB/full-text/trigram is the current lightweight index hypothesis, not a final storage contract;
- hard safety/eligibility checks precede ranking in the current tests;
- target relevance and current opportunity are separate experimental grades;
- the current action vocabulary includes LIKE, COMMENT, FOLLOW, explicit-policy UNFOLLOW, COLLABORATION_OUTREACH, OBSERVE and NO_ACTION, but this list is **not** a final product commitment;
- current comments are drafted for contextual value and current Follow examples require a durable relationship rationale;
- there is no accepted universal quota, timing ritual, action-count target or finalized cooldown model;
- the current route vocabulary (`OFFICIAL_PROVIDER`, `PRIVATE_LIMITED_FALLBACK`, `UNSUPPORTED`) is test scaffolding for fail-closed evaluation, not a frozen public API;
- unsupported or unqualified execution must fail closed during testing rather than silently inventing a route;
- the current reward-priority hypothesis emphasizes downstream business outcomes over raw action count.

Current research/discovery inputs may include owner/customer seeds, first-party signals, Zernio Business Discovery where officially supported, and replaceable public-data research sources. Meta Content Library remains research-only under its current eligibility model.

Detailed **research/test** references:
- `VITREUM_PHASE1F_COMMUNITY_COACH_SPEC_2026-11-20.md` — explicit non-final test scaffold;
- `VITREUM_COMMUNITY_RANKING_EVAL_V1.json` — representative test/evaluation fixture, not final product behavior.

Private/mobile/browser automation must not silently become a production dependency. Any future live execution route remains separately qualified and explicitly authorized.

Private/mobile or browser automation must never silently become the primary social architecture.

### 3.9 Content System

Content is broader than current Video Studio.

Input classes:

- customer-provided assets;
- AI-generated assets;
- hybrid.

Subdomains:

~~~text
Asset Ingest
Asset Library
Media Understanding
Creative Brief
Generation
Editing
Rendering
Quality Control
Publishing Delivery
Measurement
~~~

Existing Video Studio remains a major editing/rendering foundation.

### 3.10 Human / Owner Escalation

Uncertainty is a first-class workflow state.

~~~text
DM
 ↓
insufficient knowledge / confidence
 ↓
create Owner Question
 ↓
owner inbox / selected channel
 ↓
owner responds
 ↓
resume conversation
 ↓
optionally propose knowledge update
 ↓
owner approves
 ↓
versioned knowledge updated
~~~

An owner answer must not automatically become permanent knowledge unless policy/approval allows it.

### 3.11 Measure / Attribution

The system must connect strategy to business results.

~~~text
Growth Plan P23
  → Content C51
  → Instagram Post I98
  → 42 DMs
  → 11 consultations
  → 6 bookings
~~~

Without attribution, Coach generates new text but cannot learn what works.

### 3.12 AI Runtime / Model Gateway

AI is replaceable infrastructure.

No domain should know whether inference comes from OpenRouter, a direct provider, a local model, Colab, or another runtime.

~~~text
domain request
  ↓
Model Gateway
  ↓
capability requirement
  ↓
selected model/runtime
~~~

Different roles may use different models: classification/routing, text reasoning, vision, embeddings, ASR, content generation, video.

One universal model is not a product requirement.

## 4. Knowledge architecture: RAG, embeddings, graph

### 4.1 RAG is likely required

Tenant-specific professional answers should be grounded in current customer-owned knowledge rather than only model pretraining.

RAG is a retrieval pattern, not a database.

### 4.2 Separate data by semantics

| Data | Canonical source |
|---|---|
| users/tenants/roles | relational DB |
| services/prices | structured relational data |
| booking availability/reservations | booking DB/calendar |
| rules/policies | structured/versioned knowledge |
| long FAQ/docs | document knowledge store |
| images/audio/PDF/video | object/media storage |
| conversations | domain store |
| semantic similarity | vector index |
| exact keyword/entity match | lexical/full-text index |
| annotated visual examples | object storage + multimodal index + expert metadata |

Operational truth must never come from stale vector chunks when a deterministic source exists.

### 4.3 Likely V1 storage hypothesis

A strong minimal candidate to benchmark is:

~~~text
PostgreSQL
+ JSON/relations where useful
+ PostgreSQL full-text search
+ pgvector/vector capability
+ object storage for binaries
~~~

This may avoid an early dedicated graph/vector DB.

It is a hypothesis, not a frozen technology decision.

A dedicated graph DB is justified only if real multi-hop product queries make the relational representation measurably inadequate.

### 4.4 Logical graph can exist without Graph DB

Example:

~~~text
Service
  ├─ suitable_for → HairCondition
  ├─ contraindicated_for → HairCondition
  ├─ requires → Preparation
  └─ performed_by → Staff

HairCondition
  ├─ has_example → Image
  └─ recommends → Treatment
~~~

Logical knowledge representation and physical storage are separate decisions.

### 4.5 Hybrid retrieval

Likely high-quality retrieval combines:

- structured lookup;
- lexical/full-text;
- vector semantic retrieval;
- metadata/tenant filters;
- version/recency filters;
- optionally reranking.

Tenant isolation must be enforced before/inside retrieval, not merely described in a prompt.

### 4.6 Multimodal expert examples

For owner-annotated visual expertise:

~~~text
new customer image
  ↓
visual/multimodal representation
  ↓
retrieve relevant expert examples
  ↓
vision reasoning sees:
  new image
  + selected examples
  + annotations
  + business rules
  ↓
assessment / recommendation / escalation
~~~

This is a multimodal-RAG hypothesis. Benchmark against simpler alternatives before committing to embedding infrastructure.

### 4.7 Voice knowledge ingestion

Candidate:

~~~text
voice note
  ↓
speech-to-text
  ↓
extract candidate facts/rules/services/prices/procedures/exceptions
  ↓
show proposed knowledge changes
  ↓
owner confirmation
  ↓
versioned active knowledge
~~~

Raw transcription must not silently become permanent policy.

## 5. Large media architecture

Large customer footage is a first-class gap.

Example: 10 × 1 GB source files.

Do not default to destructive compression merely to simplify upload.

Candidate A — Web SaaS:

~~~text
customer browser
  ↓
resumable direct upload
  ↓
low-cost object storage
  ↓
processing compute
~~~

Research multipart/resumable upload, checksums, direct-to-object-storage, retry/resume, lifecycle, and storage/egress cost.

Candidate B — Local connector/source gateway:

~~~text
customer files stay local
  ↓
read-only local connector
  ↓
range/stream access
  ↓
compute reads needed media
~~~

Potentially avoids full duplicate upload but requires customer machine availability, secure connector UX, bandwidth/recovery design.

Candidate C — Hybrid: normal assets upload; very large libraries use local/staged ingest.

Decision must be based on UX, reliability, privacy and total $/GB/job.

## 6. Colab and compute hypothesis

Do not ask "Can Vitreum run on Colab?" globally.

Characterize workloads:

| Workload | Nature |
|---|---|
| live Admin/DM | event-driven, latency-sensitive, 24/7 expectation |
| booking/control state | transactional, durable, always available |
| Coach analysis | periodic/batch, latency-tolerant |
| content generation/render | bursty, GPU/media-heavy, potentially restartable |

Current hypothesis:

- core state/API/webhook/booking belongs on cheap reliable always-on infrastructure;
- Colab may be useful for batch, GPU-heavy, restartable work;
- Coach and Content are stronger Colab candidates than live DM;
- exact feasibility depends on current Colab terms, session lifetime, idle termination, GPU availability, automation restrictions, persistence, networking, cold start, commercial suitability;
- this must be researched and benchmarked.

Possible minimal-cost topology hypothesis:

~~~text
cheap always-on control plane
  ├─ DB / API / events / scheduler / knowledge
  ├─ cheap hosted AI for latency-sensitive reasoning
  └─ dispatch heavy restartable jobs
          ↓
     Colab / burst GPU / other compute
~~~

Not a final infrastructure decision.

## 7. Reliability principle for AI actions

Every meaningful AI-driven business action should be reconstructible as:

~~~text
Evidence
Decision
Authorization
Execution Result
Audit
~~~

Example:

~~~text
Evidence:
DM + image + retrieved expert knowledge + booking availability

Decision:
offer service X and Tue 18:00

Authorization:
policy permits offer; customer explicitly confirms

Execution:
booking B193 committed

Audit:
model/version + knowledge revisions + tool results
~~~

Model memory is never the only audit trail.

## 8. Security concerns

Mandatory concerns include:

- prompt injection;
- tool misuse/excessive agency;
- cross-tenant retrieval/data leakage;
- sensitive information disclosure;
- poisoned/incorrect knowledge;
- malicious file/media ingestion;
- unsafe model output becoming executable tool input;
- provider credential isolation;
- owner/employee permissions;
- auditability;
- data deletion/retention;
- approval for high-impact/unknown actions.

AI output is untrusted input to deterministic services unless schema/policy validated.

## 9. End-to-end acceptance journeys

Architecture should ultimately prove complete journeys:

1. DM → consultation → image → knowledge retrieval → recommendation → booking → preparation instructions.
2. Unknown question → owner escalation → answer → resume → optional approved knowledge update.
3. Coach → Growth Plan → content brief → asset selection/generation → QC → scheduled publish → metrics → attribution.
4. Large footage ingest → understanding → editing/rendering → delivery/publish at acceptable quality/cost.
5. Community discovery → Coach recommendation → allowed interaction → outcome measurement.
6. Provider/model/worker outage → durable resume without duplicate external action.
7. Cross-tenant adversarial test → no knowledge/message/media/provider leakage.
8. Price/knowledge update → future answer uses current structured truth, not stale retrieval.

## 10. Product implementation principle

Intended:

~~~text
Durable Product State
+ Business Knowledge
+ Deterministic Domain Services
+ Explicit Plans / Workflows
+ Replaceable AI Reasoning
+ Typed Actions
+ Event-Driven Execution
+ Measurement / Evaluation
~~~

Rejected anti-pattern:

~~~text
one large LLM
→ remembers everything in prompt
→ freely calls every tool
→ owns business state
~~~

## 11. Solved vs open

Already selected/proven:

- Zernio as final social transport/control-plane.
- Admin provider/action/event boundary.
- substantial Video Studio editing/media architecture.
- existing Trend Coach plan/research foundation.

Not yet architecture-closed:

- product-wide knowledge/RAG;
- booking backend;
- Conversation Engine;
- owner escalation;
- Coach typed plan → execution contract;
- product-wide orchestration;
- community growth/third-party interaction feasibility;
- AI model/runtime selection;
- Colab role;
- large-media ingest/storage;
- model evaluation;
- cost model;
- attribution;
- product-wide security/privacy beyond already-closed Zernio boundary.

These are explicit discovery work, not invisible omissions.

## 12. Phase A whole-product closure candidate — 2026-10-05

> **Status correction:** this was an interim architecture-shaped checkpoint. Sections 13-14 and `FOUNDATION-GAP-001/002` discovered prerequisites that must close before Phase A can be declared frozen. Preserve this section as evidence/history; do not treat its former “closed enough to proceed” wording as permission to skip Phase 0A/0B.

This section records the current Phase A whole-product model. It does **not** select provider-specific infrastructure prematurely; unresolved implementation choices remain gaps for Phase B.

### 12.1 Owner decisions and scale envelope

Classify these as `OWNER_DECISION` unless superseded explicitly:

- Phase 1 target: **10 active customer businesses**.
- Phase 2 target: **50 active customer businesses**.
- Cost priority: **minimum sustainable cost is preferred; free is preferred when it is operationally suitable for the workload**.
- A free service is not acceptable merely because it costs $0. It must satisfy the workload's availability, privacy, policy, recovery and quality requirements.
- Do not force all workloads onto one provider. Cheap/free interruptible compute may coexist with paid always-on inference when that is the simplest complete architecture.
- Infrastructure must remain replaceable behind product-owned contracts; no AI/model/compute provider becomes a durable product source of truth.

Traffic volume per customer is deliberately **not invented**. DM volume, content jobs, Coach cycles, media GB and AI tokens remain measured variables in the cost model.

### 12.2 Product operating model

The product-wide control loop remains:

~~~text
Observe
  -> Understand
  -> Decide
  -> Plan
  -> Execute
  -> Measure
  -> Learn
  -> repeat
~~~

The architecture is a **modular monolith / bounded-context product with provider adapters**, not a required microservice mesh and not an agent swarm. Contexts may initially share one deployment and one relational store while retaining explicit ownership boundaries.

The system separates four kinds of responsibility:

1. **Durable product truth** — Vitreum-owned state that must survive model/provider/process loss.
2. **Deterministic domain operations** — booking, authorization, scheduling, entitlements, idempotent external actions and other facts AI must not invent.
3. **Replaceable reasoning** — classification, interpretation, planning, drafting, vision, retrieval ranking and generation.
4. **Provider transport / execution** — Zernio/social APIs, model APIs, object storage, calendar APIs and other external mechanisms.

### 12.3 Context ownership / source-of-truth matrix

| Context | Product-owned source of truth | Execution owner | AI role | Failure / recovery invariant | Primary cost drivers | Phase-A status |
| --- | --- | --- | --- | --- | --- | --- |
| Customer / Business Control Plane | Vitreum tenant, user, role, entitlement, provider-binding and locale records | deterministic application service | none required for identity/authorization | provider/model loss cannot delete product identity or bindings | DB reads/writes, auth/provider fees | boundary closed; concrete store open |
| Knowledge Studio | versioned tenant-scoped knowledge objects with provenance/approval | deterministic knowledge service | extraction, structuring, tagging, optional summarization | original/provenance retained; failed AI enrichment is retryable | object storage, parsing/ASR/vision, embeddings | logical model closed; retrieval implementation open |
| Conversation & Relationship Engine | durable conversation/workflow state and message/action audit | conversation state machine | intent, grounded answer drafting, ambiguity handling | restart/model swap resumes without losing state or duplicating action | inference, retrieval, DB/event writes | boundary closed; engine implementation open |
| Booking / Commerce | booking/transaction system of record | deterministic booking service/provider | interpret natural language and explain options | AI never asserts availability; commits are idempotent/reconciled | calendar/booking provider, DB, inference | boundary closed; provider choice open |
| Coach / Strategy | versioned typed Growth Plan and evidence links | Coach domain service | strategy synthesis/evaluation | model failure cannot corrupt prior plan; plan is reviewable/versioned | model tokens, analytics reads, research | output contract open |
| Plan Compiler / Orchestrator | executable plan/DAG state and action outcomes | deterministic compiler/orchestrator | optional task decomposition bounded by typed plan | durable resume; no duplicate external side effect | job/event operations, DB writes | existing typed-DAG discipline preferred; product-wide contract open |
| Admin / Social Execution | Vitreum action intent + execution audit; provider owns external platform state | deterministic admin transport via Zernio | may propose action, never own transport | signed events/reconciliation repair uncertain delivery; idempotency at external boundary | Zernio/provider actions | provider boundary already proven |
| Community Growth | Vitreum strategy/evidence/approved action records | strategy + allowed provider execution | discovery/ranking/recommendation | unsupported/private automation must not become hidden dependency | research/inference/provider calls | feasibility open |
| Content System | asset metadata, creative brief, job/QC/publish lineage; binaries in object storage | content/media services | generation/edit suggestions/vision | long jobs checkpoint/restart; source assets retained per policy | media storage, GPU, generation/rendering | major existing Video Studio foundation; product integration open |
| Human / Owner Escalation | owner-question state, answer and approval/audit | escalation workflow | detect low confidence, summarize context | waiting state durable; owner answer does not silently mutate permanent knowledge | notifications, DB, optional model | contract open |
| Measure / Attribution | normalized metrics + links from plan/action/content/conversation to outcomes | measurement service | analysis/explanation, not metric ownership | provider metric gaps are explicit; raw/normalized lineage retained | provider reads, DB/analytics | model open |
| AI Runtime / Model Gateway | routing/evaluation/audit policy; **not model memory** | gateway/router | model execution itself | provider failure can reroute only where policy/eval permits; domain state remains safe | inference, embeddings, ASR, vision, GPU | contract required; provider selection remains open |

### 12.4 Cross-domain contracts that must stay stable

The exact schemas remain Phase B work, but the architecture fixes these semantic contracts so contexts cannot diverge independently:

~~~text
InboundEvent
  -> ConversationState transition
  -> Knowledge/Booking lookup(s)
  -> DecisionEvidence
  -> ActionIntent
  -> Policy/Authorization
  -> ProviderExecution
  -> ExecutionResult/Event
  -> Attribution link
~~~

~~~text
BusinessGoal + Evidence
  -> GrowthPlan(versioned, typed)
  -> ExecutablePlan/DAG
  -> WorkItem(s)
  -> Action/Content/Booking execution
  -> OutcomeMetric(s)
  -> Attribution
  -> next Coach cycle
~~~

Cross-cutting identifiers must support tenant isolation and traceability across these flows. No provider ID alone is the Vitreum identity.

### 12.5 Runtime classes — do not force one compute path

#### Class A — synchronous customer-facing control path

Examples: inbound DM handling, knowledge lookup needed for a reply, authorization, booking availability/commit, owner escalation creation, provider webhook handling.

Requirements:

- always reachable enough for the agreed product SLO;
- durable state outside model/runtime memory;
- bounded latency;
- provider failure visible and recoverable;
- customer data handled under an acceptable privacy contract.

**Free Colab managed runtimes are rejected for this class.** Google's current Colab FAQ says resources are not guaranteed, free runtimes have dynamic unpublished limits and generally at most 12-hour notebook runtime, and free managed runtimes restrict remote-control / web-service-like use patterns. Colab therefore cannot own an always-on customer-serving path.

#### Class B — asynchronous durable product work

Examples: content generation, media analysis, embedding backfill, batch transcription, Coach analysis, eval runs, large ingest transforms.

Requirements:

- request/job state is durable outside compute;
- work can resume/retry from a known checkpoint;
- provider loss does not lose the job definition or source assets;
- expensive work has measurable unit cost.

Colab may be evaluated here when interruption is acceptable and the actual CLI/service contract permits the specific use. It is an **opportunistic compute candidate**, never the durable job authority.

#### Class C — development / experiment / evaluation compute

Examples: model benchmarking, one-off embedding experiments, media experiments, offline eval set runs.

Colab Free is a preferred candidate when it provides the required hardware because availability is not a customer-facing SLO. Other free developer tiers are also valid experimental candidates.

### 12.6 Low-cost infrastructure hypothesis for Phase B validation

This is a **candidate architecture**, not an adopted technology decision:

~~~text
Cloudflare edge/control plane candidate
  Workers / HTTP edge
  + relational durable state candidate (D1 or existing simpler store)
  + R2 object storage candidate
  + queue/workflow primitive only where durability/decoupling is proven necessary
  + AI Gateway / Model Gateway observability and provider routing candidate

AI Model Gateway
  -> production-capable low-cost API when synchronous
  -> free/provider developer capacity when policy + workload allow
  -> Colab for interruptible batch/experiment workloads
  -> direct provider / OpenRouter / other provider when eval + cost wins
~~~

Reasons this candidate deserves measurement at 10/50 customers:

- Workers Free currently includes 100,000 requests/day, but only 10 ms CPU per invocation; it is therefore most credible as a thin control/orchestration edge, not CPU-heavy media processing.
- D1 Free currently includes 5M row reads/day, 100k row writes/day and 5 GB total account storage, with a 500 MB maximum database size on Free. Query shape and real measured row scans matter more than customer count alone.
- R2 Standard currently includes 10 GB-month storage, 1M Class A and 10M Class B operations/month free, with zero R2 egress charge. Large customer video libraries will probably cross free storage before ordinary control-plane traffic crosses its free request allowance; this is acceptable because paid Standard storage is usage-priced rather than requiring a large fixed server.
- Queues Free currently includes 10k operations/day and 24-hour retention. Because a normal delivery commonly consumes write+read+delete operations, it must not be assumed free at arbitrary event volume and must never be the sole durable source of long-lived workflow state.
- Workers Paid currently starts at a $5 monthly account minimum and materially raises included usage. That makes a $0 -> low-single-digit fixed-cost transition plausible if Cloudflare fits the measured workload.

No queue, vector database, Durable Object, workflow engine or cache is mandatory merely because Cloudflare offers one. Each still passes the Necessity Gate.

### 12.7 AI/runtime candidate findings — current external evidence

These are research facts/candidates, **not model selections**. Vitreum-specific Persian/tool/grounding/eval results decide selection.

- **Colab Free** — free GPU/TPU access is valuable for experiments and interruptible batch work, but resources are explicitly not guaranteed and free sessions are dynamically limited; not an always-on inference service.
- **Cloudflare Workers AI** — currently provides 10,000 Neurons/day free and usage-priced inference above the free allocation on Workers Paid. Candidate for classification, embeddings and possibly low-cost synchronous models, subject to Vitreum eval quality/capacity.
- **OpenRouter Free** — currently 50 requests/day. Useful for development/evaluation but too small to assume as the customer-facing production inference plane at 10 or 50 businesses. Paid OpenRouter remains a routing candidate if its provider diversity/controls justify its fee.
- **Groq Free** — current model-specific free limits include up to 1,000 requests/day and 200k tokens/day for several large text models. This can be a meaningful pilot candidate, but it is still a free-plan capacity boundary and must be evaluated for Persian quality, privacy and production reliability before adoption.
- **Gemini Developer API Free** — some current Flash-family models are free on the free tier, but Google's pricing page states free-tier content may be used to improve Google products while paid-tier content is not. That privacy distinction makes free-tier Gemini unsuitable for sensitive customer production data unless product/privacy policy explicitly accepts it. It remains useful for non-sensitive evaluation and synthetic test data.
- **Cerebras Developer** — current official pricing explicitly describes the Developer tier as exploration/evaluation and “not intended for production use”; keep it out of the production SLO path unless its product terms change.
- **Hugging Face Inference Providers Free** — current free-user credit is only $0.10/month, useful for experimentation but not a meaningful production subsidy.

### 12.8 Parametric cost model for 10 -> 50 customers

**Binding Phase-1 infrastructure principle:** the initial production target is approximately 10 active customer businesses and should be supportable with the lowest practical fixed infrastructure cost. Prefer one modest general-purpose application/worker server plus usage-priced external services and pooled/on-demand workers. Community interaction execution does not require GPU compute. Expensive/stateful jobs may be queued and serialized; simultaneous heavy execution for all 10 customers is not a requirement. Do not adopt an architecture that requires a permanently running VM, browser, Android emulator, or dedicated worker process per customer unless measured safety/recovery evidence proves the extra fixed cost is necessary. Per-account isolation should use tenant-scoped durable state, encrypted credentials/sessions where applicable, execution leases and stable network identity rather than permanent compute allocation. Any Community actuator candidate must demonstrate acceptable account safety **and** practical 10-customer capacity/cost on this envelope before production selection.

Do not invent average usage. Measure these variables during pilot:

- `C` = active customer businesses (`10` Phase 1, `50` Phase 2)
- `D` = AI-handled conversation turns / business / day
- `A` = model calls / handled turn
- `Tin`, `Tout` = average input/output tokens / model call
- `K` = Coach cycles / business / month
- `J` = content/media jobs / business / month
- `S` = stored media GB / business
- `E` = internal durable event/work-item operations / external interaction
- `R`, `W` = DB row reads/writes per product operation after indexing

Derived monthly units:

~~~text
conversation_model_calls = C * D * 30 * A
input_tokens             = conversation_model_calls * Tin
output_tokens            = conversation_model_calls * Tout
stored_media_gb          = C * S
~~~

Then compute:

~~~text
monthly_product_cost =
    fixed_control_plane
  + database/storage/backup
  + object_storage/operations
  + event/workflow operations actually required
  + conversation inference
  + Coach inference/research
  + embeddings/reranking
  + ASR/vision
  + content/image/video generation
  + Zernio/social-provider cost
  + booking/calendar/payment provider cost where applicable
  + observability/support operations
~~~

Report both total and product units:

- cost / active business / month
- cost / 1,000 DMs
- cost / Coach cycle
- cost / content job and Reel
- cost / GB stored/processed

#### Useful free-tier envelope checks, not product requirements

- OpenRouter Free's 50 requests/day means `C * D * A <= 50` if every handled turn uses it. At 10 customers that is only 5 model calls/customer/day; at 50 it is 1. Therefore it is not a credible sole production inference source for ordinary DM automation.
- A Groq free model with a 1,000 RPD boundary gives `C * D * A <= 1000` before its token limits are considered: 100 calls/customer/day at 10 customers or 20 at 50. This is potentially useful for a pilot but not a guaranteed SLO.
- Workers Free's 100k HTTP requests/day corresponds arithmetically to 10k requests/customer/day at 10 customers or 2k at 50 if usage were evenly distributed. The 10 ms CPU/invocation limit and downstream service limits still govern fit.
- D1 Free's 100k row writes/day corresponds to 10k writes/customer/day at 10 customers or 2k at 50 if evenly distributed; inefficient queries can hit the row-read limit much sooner than request count suggests.
- R2's 10 GB-month free storage corresponds to only 1 GB/customer at 10 customers or 0.2 GB/customer at 50 if evenly divided. Therefore media storage should be modeled as a likely early variable cost rather than distorted to stay artificially free.

### 12.9 Phase A exit state

Phase A is **architecture-shaped but explicitly NOT FROZEN**. The following items remain useful established hypotheses/evidence, but Phase B technology closure must not outrun `FOUNDATION-GAP-001` and `FOUNDATION-GAP-002`.

Established so far:

- product operating loop and 12 bounded contexts;
- product-vs-provider ownership principle;
- AI/deterministic/human separation;
- stable semantic cross-domain flow;
- 10-customer then 50-customer scale envelope;
- free-first-but-operational cost principle;
- separation of synchronous production compute from interruptible batch/experimental compute;
- Colab role narrowed accordingly;
- parametric cost model defined without invented traffic.

Still requires Phase B evidence before binding implementation:

1. Conversation/DM workload measurement and Vitreum-specific model eval (Persian, grounding, tools, latency, cost).
2. Knowledge/RAG experiment: structured truth vs lexical/vector/multimodal retrieval by data type.
3. Booking backend/provider decision and failure/reconciliation experiment.
4. Growth Plan typed contract and compiler/orchestrator contract.
5. Community engagement official feasibility/policy.
6. Control-plane storage/runtime comparison using the actual 10/50 load envelope; Cloudflare candidate vs simplest credible alternative.
7. Media ingest/storage/processing benchmark and unit cost.
8. Tenant-isolation/security/privacy/data-retention contract.
9. Attribution event/identity model.
10. Measured cost sheet populated from pilot traffic and provider invoices/usage telemetry.

### 12.10 Official external evidence register for this Phase A update

Accessed 2026-10-05 unless noted otherwise:

- Google Colab FAQ: https://research.google.com/colaboratory/faq.html
- Google Colab Terms: https://research.google.com/colaboratory/tos_v5.html
- Cloudflare Workers pricing: https://developers.cloudflare.com/workers/platform/pricing/
- Cloudflare D1 pricing/limits: https://developers.cloudflare.com/d1/platform/pricing/ and https://developers.cloudflare.com/d1/platform/limits/
- Cloudflare R2 pricing: https://developers.cloudflare.com/r2/pricing/
- Cloudflare Queues pricing: https://developers.cloudflare.com/queues/platform/pricing/
- Cloudflare Workers AI pricing: https://developers.cloudflare.com/workers-ai/platform/pricing/
- Cloudflare AI Gateway pricing: https://developers.cloudflare.com/ai-gateway/reference/pricing/
- OpenRouter pricing: https://openrouter.ai/pricing/
- Groq rate limits: https://console.groq.com/docs/rate-limits
- Gemini Developer API pricing: https://ai.google.dev/gemini-api/docs/pricing
- Cerebras Inference pricing: https://www.cerebras.ai/pricing
- Hugging Face Inference Providers pricing: https://huggingface.co/docs/inference-providers/main/pricing


## 13. Foundational growth-effectiveness correction — 2026-10-05

### 13.1 Why this precedes architecture

A product cannot correctly automate an “Instagram Coach” until the outcome and intervention model has been independently researched. The supplied human-coach schedule is retained only as an `ANECDOTE` / hypothesis source; it is not evidence that the prescribed tactics are correct, optimal or policy-safe.

Current external evidence supports a broader professional social-media role than “post more and engage before posting”:

- Meta's current Social Media Marketing professional curriculum covers target audience, brand presence, content, campaigns/paid media, analytics and interpretation of business results, not only posting cadence. Source: https://www.coursera.org/professional-certificates/facebook-social-media-marketing (updated June 2026).
- Instagram's official Best Practices hub is organized around creation, engagement, reach, monetization and guidelines, and includes **personalized** account guidance rather than one universal schedule. Source: https://about.fb.com/news/2024/10/best-practices-education-hub-creators-instagram/
- Instagram explicitly provides retention/watch-time/follower-attribution and other performance insights to help creators change hooks/content from observed data. Source: https://about.fb.com/news/2023/04/instagram-reels-trending-audio-and-gifts-updates/
- Instagram Trial Reels explicitly supports testing content on non-followers to reduce guesswork before wider distribution. Source: https://about.fb.com/news/2024/12/trial-reels-try-content-non-followers-first-see-what-perfoms-best
- A 2025 systematic review of social-media marketing performance measurement concludes that KPIs must align with social-media objectives and overall business goals; there is no single universal social-media dashboard/metric set. Source: https://link.springer.com/article/10.1007/s11846-025-00891-0
- A 2026 meta-analysis of social-media content strategies finds that content effectiveness varies by content strategy and cultural context rather than supporting one universal content recipe. Source: https://link.springer.com/article/10.1057/s41267-026-00870-x
- A 2025 influencer-marketing meta-analysis covering 1,531 effects from 251 papers finds effectiveness depends on post, follower and influencer characteristics and differs by outcome type. Source: https://link.springer.com/article/10.1007/s11747-024-01052-7

### 13.2 Provisional Coach operating loop

~~~text
Business objective + constraints
        ↓
Baseline / diagnosis
        ↓
Find current bottleneck
        ↓
Growth hypothesis
        ↓
Choose intervention(s)
  content / collaboration / community / conversation / paid / profile / offer
        ↓
Typed Growth Plan + experiment
        ↓
Execute through approved capabilities
        ↓
Measure platform + conversion + business outcomes
        ↓
Learn / stop / scale / revise
        ↺
~~~

This loop means Vitreum's core advantage should not be “AI generates a weekly Instagram checklist.” It should become a closed-loop system that can explain **why** it recommends an action, what evidence class supports it, what outcome it targets, how success will be measured and what it learned afterward.

### 13.3 Assessment of the owner-provided human-coach example

The supplied schedule is useful as practitioner input but not a validated playbook. Current assessment:

| Example tactic | Current assessment | Vitreum treatment |
| --- | --- | --- |
| Before/after, educational myths, process clips, testimonials | Plausible content patterns for demonstrating expertise, proof and education; effectiveness is business/audience/creative specific. | Candidate content archetypes; benchmark from actual account outcomes. |
| Questions, polls and interactive Story stickers | Instagram itself provides prompts/polls and engagement metrics, so interaction mechanisms are legitimate. No evidence supports a universal “80% of Stories” prescription. | Use when aligned to a hypothesis; optimize from observed response quality, not a fixed percentage. |
| Fixed weekly Reel/carousel schedule | Content planning is legitimate, but fixed universal cadence is not established here. Instagram's own Best Practices provides personalized guidance on posting frequency. | Generate cadence from capacity, account data, content supply and experiments. |
| “20 minutes before Stories, react to following Stories” | No authoritative or strong empirical evidence found for the timing ritual as a reach/growth mechanism. Genuine relationship activity may still have value. | `PRACTITIONER_HEURISTIC`; do not encode as product rule without experiment. |
| Explore cleanup using Interested/Not Interested | Instagram confirms these controls reshape **the user's own recommendations**. No official evidence found that doing this directly boosts distribution of that account's content. | Useful for research/feed curation if needed; reject as an algorithm-growth hack absent evidence. |
| Follow 15–70 targeted accounts/day, repeated follow/unfollow, “1500 technique” | Exact quotas have no validated basis found. Instagram/Meta policy emphasizes genuine interaction and prohibits artificial collection of followers and spam-like high-frequency/repetitive behavior. | Reject as default/core growth method. Any legitimate relationship discovery/outreach must be relevance-, consent- and policy-aware, not quota-driven. |
| Commenting thoughtfully on relevant local/professional accounts | Plausible relationship/discovery tactic when comments are genuine and useful; repetitive templated comments would be spam-like. | Candidate community tactic; measure qualified profile visits/conversations, not comment count. |
| Collaborating with adjacent local businesses/creators | Stronger basis: Meta runs Creator Marketplace/partnership infrastructure, and influencer-marketing meta-analyses support meaningful effects moderated by fit/message/audience. | High-value hypothesis class; choose partners by audience/brand/local fit and downstream outcomes, not follower count alone. |
| Targeting blue-check accounts for “social proof” | No convincing evidence found that merely appearing in verified-account comments creates dependable business growth. | `ANECDOTE/PRACTITIONER_HEURISTIC`; low priority unless customer data proves it. |
| Micro-influencer collaborations | Broad influencer evidence supports influencer effects, but “5K followers” is not a universal optimal threshold; fit, credibility, audience and message characteristics matter. | Candidate acquisition/collaboration strategy selected by fit and measured conversion economics. |
| Sending fresh posts to a fixed number of people | Fixed quota is unsupported and repeated unsolicited commercial contact can conflict with genuine-interaction/spam principles. | Only contextual, consent/relevance-aware sharing; never a blind quota. |

### 13.4 Coach truth model

Every recommendation should carry:

- target business outcome;
- target intermediate metric(s);
- business/context assumptions;
- evidence class and sources;
- expected mechanism;
- confidence;
- cost/effort;
- platform/policy risk;
- measurement window determined by the actual hypothesis/provider behavior, not an arbitrary global TTL;
- observed result;
- next decision.

This turns the Coach from a prompt-based adviser into an auditable learning system.

### 13.5 Current research boundary

There is no evidence of one standardized, universally certified profession called “Instagram Coach” with a single accepted playbook. A closer defensible professional model is the combination of social-media strategist/marketer, content strategist, community/relationship manager, analytics/experimentation function and business-growth advisor. Vitreum should therefore define its Coach by required outcomes and evidence-backed capabilities rather than imitate any individual coach's job description.


## 14. Whole-Product Operating Concept correction — 2026-10-05

Detailed evidence is retained in `VITREUM_WHOLE_PRODUCT_OPERATING_CONCEPT_RESEARCH.md`. This section records only the product-level conclusions that belong in the architecture authority.

### 14.1 Product modules are not the same thing as bounded contexts

The 12 bounded contexts remain useful internal ownership boundaries. Above them, Vitreum needs a customer-facing **product composition layer**. Current owner decision and strongest product hypothesis:

~~~text
Shared Vitreum Product Platform
  identity / tenancy / policy / knowledge governance
  AI/model gateway / audit / measurement identities / cost accounting
              │
      ┌───────┼────────┐
      │       │        │
 Admin Core  Growth   Content
 REQUIRED    Coach    Studio
             OPTIONAL OPTIONAL
      │       │        │
      └── typed/scoped contracts ──┘
              │
       Measure / Attribution
              │
       business outcomes
~~~

This is a product-operating model, not a microservice topology and not final pricing/packaging.

### 14.2 Supported composition hypothesis

| Configuration | Admin | Coach | Content | Useful product behavior |
| --- | ---: | ---: | ---: | --- |
| Admin Core | required | off | off | inbound customer operations, knowledge-grounded responses, escalation, booking/commerce where configured, provider execution and outcome capture |
| Admin + Coach | required | on | off | diagnosis, strategy and experiments can still produce manual/external content tasks, profile/offer/conversation/booking/collaboration interventions and scoped Admin directives |
| Admin + Content | required | off | on | direct customer/campaign briefs can create/edit/export/publish content without an autonomous growth-planning cycle |
| Full Growth | required | on | on | Coach may commission Content and approved Admin execution; Measure closes the learning loop |

Future booking/commerce, paid-growth, community-discovery, social-listening or partner capabilities should be composed explicitly rather than silently becoming dependencies of every customer.

### 14.3 Admin / Coach / Content semantic interface matrix

No cell implies a network service. These are semantic ownership contracts.

| Producer -> Consumer | Admin | Coach | Content |
| --- | --- | --- | --- |
| **Admin** | conversation/action lifecycle | normalized conversation, lead, booking and outcome evidence; recurring objections/questions; execution feasibility | optional customer-approved content-opportunity signals/material; private conversation data is not automatically a content source |
| **Coach** | approved/scoped `CampaignDirective`, `ResponsePolicyProposal`, `ActionPlan`, target/CTA intent | strategy/experiment lifecycle | typed `ContentBrief`: objective, audience, hypothesis, format options, CTA, evidence, constraints, source requirements |
| **Content** | `PublishableContentPackage`: assets, copy/caption, format, provenance/rights, QC, approval state and schedule hints | production result/cost/status + stable content identity for later attribution | asset/project/edit lifecycle |

Every material pairwise relationship must ultimately be classified as REQUIRED / OPTIONAL / PROHIBITED / NONE in the Product Operating Concept; absence of a link must be intentional rather than forgotten.

### 14.4 Coach must not silently become Admin knowledge

Separate these authorities:

1. **Business Knowledge** — facts, services, prices, policies, constraints, base tone and owner-approved truth.
2. **Growth Strategy / Experiment** — hypotheses, goals, target segments and current campaign priorities.
3. **Scoped Operational Directive** — temporary/context-specific instruction such as a campaign CTA or qualification emphasis.
4. **Conversation State** — what an individual end customer said/did and what is pending.
5. **Action Authorization** — whether Admin may actually send, publish, book, spend or otherwise execute.

Coach may propose/update layers 2 and 3 through explicit versioned/approved contracts. It must not overwrite layer 1 merely because a strategy changes. Admin may consume an active layer-3 directive only when its scope and authorization apply.

Thus “Coach tells Admin how to answer” is **possible but not intrinsically required**. If evidence shows value, implement it as a scoped operational policy contract, not hidden prompt mutation or shared-agent memory.

### 14.5 Content source and deliverable are independent dimensions

Content is not synonymous with uploaded raw video. A job may begin from:

- no customer media — idea/offer/knowledge only;
- raw customer video;
- customer photos/images;
- audio/voice;
- prior asset library or published content;
- licensed/stock assets;
- AI-generated media;
- creator/partner material;
- any hybrid of these.

Possible outputs include Reel/video, static image, carousel, Story sequence, copy/caption package, infographic/design, creator/UGC collaboration brief, customer `CaptureBrief`/shot list, ad creative when in scope, or **no content** when another intervention is more valuable.

There is no product rule `photos -> video`. Format must follow the growth hypothesis, evidence, source quality, effort/cost and current platform capability.

### 14.6 No-media mode is a valid Coach mode

Lack of raw footage does not disable Coach. Coach can still diagnose the funnel/account, recommend profile/offer/CTA/conversation/booking changes, propose collaboration/community/manual experiments, create static/text/AI-generated content where truthful and appropriate, analyze historical results, or issue a structured `CaptureBrief` for media the owner needs to record.

Only an intervention that genuinely requires missing evidence/media becomes `BLOCKED_ON_ASSET`. Vitreum must never fabricate before/after evidence, testimonials or business proof to avoid that state.

### 14.7 Large-media ingestion modes

Multi-GB customer media is operationally feasible, but ingestion must be a product workflow rather than a hidden infrastructure assumption. Phase B should compare:

1. **Direct browser/mobile -> object storage** using resumable/multipart upload and scoped upload authorization; the thin application/control API must not proxy gigabytes.
2. **Cloud-source import** where customer evidence justifies Drive/Dropbox/another source; do not build connectors speculatively.
3. **Local connector/source gateway** — reuse/evolve the existing Video Studio read-only range-source concept for giant/privacy-sensitive libraries where customer-device availability and UX are acceptable.
4. **Hybrid** — ordinary assets upload; very large libraries use local/staged/cloud-import paths.

Current protocols/providers demonstrate that resumable multi-GB upload is technically mature (S3 multipart, R2 multipart/presigned/temporary credentials, tus). Selection still depends on customer UX, mobile/desktop behavior, failure recovery, privacy and total $/GB/job.

### 14.8 Asset lifecycle and provenance

Distinguish at minimum:

- authoritative/original source where needed;
- analysis proxy/derivative;
- metadata/transcript/shot/index evidence;
- editable project/timeline state;
- generated/derived assets;
- approved final deliverables;
- published platform identifiers;
- provenance, rights and consent state;
- retention/archive/delete/revocation state.

Storage technology does not decide retention or rights. C2PA/Content Credentials may help technical provenance but do not replace ownership/license/likeness/music/partner-consent policy.

### 14.9 Existing Video Studio remains a substrate, not the whole Content product

The existing Video Studio's evidence-driven raw-video workflow remains valuable: goal-first review, shot structure, semantic indexing, typed evidence DAG, alternative-preserving editorial selection, rough-cut critique, targeted correction, canonical timeline and original-media final render.

Content Studio sits **above** that substrate and decides whether a request should enter the video pipeline at all. Static/carousel/design/copy/generated/collaboration/no-content interventions must not be forced through a Reel DAG. The Technology Radar applies independently to each content capability.

### 14.10 Business-outcome truth is broader than Instagram analytics

If Coach's objective is actual business growth, social metrics alone are insufficient for many customers. Attribution may require downstream truth such as booking, qualified lead, sale/order, revenue, repeat customer, website conversion, inventory/capacity constraint or a manually recorded outcome.

This does **not** mandate Shopify, Stripe, QuickBooks or other connectors in V1. It requires an outcome contract that can accept Vitreum-native, provider, imported or human-recorded business results. Current 2026 market direction (including Meta Muse / Business Agent) is supporting evidence that cross-system business context materially changes a growth assistant's usefulness.

### 14.11 Mandatory operating scenarios before architecture freeze

At minimum, whole-product discovery must cover:

- Admin only; Admin+Coach; Admin+Content; Full Growth;
- no raw media; only photos; only old published content; giant multi-GB media library;
- interrupted upload/import; source revoked/deleted;
- Coach disabled/paused; Content disabled; Admin AI disabled while human operation remains;
- AI/GPU provider unavailable; Zernio/social provider unavailable; booking provider unavailable;
- Coach requests an unsupported platform action;
- owner rejects content or strategy directive;
- analytics/business outcome missing or delayed;
- contradictory/outdated business knowledge;
- external/manual execution and later result capture;
- cross-tenant adversarial access attempt;
- customer export/deletion/exit.

A scenario that exposes missing ownership, input, interface, authorization, recovery or measurement creates/expands a GAP; it must not be silently solved by assumption.
