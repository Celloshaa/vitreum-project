# Vitreum Execution Strategy — Evidence-Driven Product Development

Date: 2026-12-04
Status: CANONICAL EXECUTION STRATEGY
Scope: Phase-1 execution order and uncertainty management for the whole Vitreum product

## 1. Purpose

This document defines how Vitreum should be built while many important product and technology decisions remain open.

It does **not** replace product meaning. Product meaning remains in `VITREUM_PROJECT_REFERENCE.md` and the whole-product architecture/operating-concept documents. This document controls **execution order, evidence gates, risk retirement and the boundary between research and implementation**.

The central rule is:

> Do not wait for every uncertainty to disappear, and do not implement through uncertainty as if it were already resolved. Retire the highest-blast-radius uncertainty with the smallest real evidence-producing slice, then continue.

## 2. Source-of-truth hierarchy

1. Product meaning/business/UX/system semantics: `VITREUM_PROJECT_REFERENCE.md`
2. Execution strategy and evidence gates: this document
3. Current live work: Shrimp + git + `HANDOFF_CURRENT.md`
4. Architecture/detail: `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md`, `VITREUM_WHOLE_PRODUCT_OPERATING_CONCEPT_RESEARCH.md`, architecture locks and ADRs
5. Open uncertainty: `VITREUM_PRODUCT_GAP_REGISTER.md`
6. Historical/proven substrate: `docs/evidence/VITREUM_REWRITE_AUDIT_BASELINE_2026-12-04.md` and source/tests
7. Implementation proof: exact source + hosted CI + explicit live acceptance receipts where required

If a roadmap sentence conflicts with live Shrimp after 2026-12-04, live Shrimp plus this strategy wins.

## 3. Standards and evidence basis

This plan is standards-informed, not a claim of formal certification or conformance.

### 3.1 ISO/IEC/IEEE 15288:2023 — life-cycle processes

Use iterative and concurrent life-cycle processes rather than a single feature waterfall. Stakeholder, requirement, architecture, verification and validation work may recur as evidence changes.

Official reference: https://www.iso.org/standard/81702.html

### 3.2 ISO/IEC/IEEE 29148:2018 — requirements engineering

Every material capability should have explicit requirement intent, acceptance evidence and traceability from need to verification. The 2018 edition remains current while a replacement DIS is under development.

Official reference: https://www.iso.org/standard/72089.html

### 3.3 ISO 31000:2018 — risk management

Identify, analyze, evaluate, treat, monitor and communicate risk. In Vitreum this means sequencing work by product blast radius and uncertainty rather than by feature attractiveness.

Official reference: https://www.iso.org/standard/31000

### 3.4 ISO/IEC/IEEE 42010:2022 — architecture description

Keep stakeholder concerns, architecture viewpoints, interfaces and decisions explicit. Product modules, bounded contexts, provider adapters and operational views are not interchangeable concepts.

Official reference: https://www.iso.org/standard/74393.html

### 3.5 ISO/IEC 25010:2023 and ISO/IEC 25019:2023 — quality and quality-in-use

Acceptance is not only functional correctness. Relevant quality characteristics must be measured: reliability, security, maintainability, compatibility, performance and actual quality in use.

Official references:
- https://www.iso.org/standard/78176.html
- https://www.iso.org/standard/78177.html

### 3.6 ISO 9241-210:2019 / ISO 9241-115:2024 — human-centred interaction

Customer-facing flows, especially official connection, Advanced second login, approval/escalation and onboarding, require iterative user-centred design and evaluation; they must not be treated as a final polish layer.

Official references:
- https://www.iso.org/standard/77520.html
- https://www.iso.org/standard/80773.html

### 3.7 NIST AI RMF 1.0 + Generative AI Profile

AI work follows Govern / Map / Measure / Manage. Evaluation, tenant isolation, untrusted-content handling, tool authorization, model failure and human escalation are part of the AI lifecycle, not post-launch additions.

Official references:
- https://www.nist.gov/itl/ai-risk-management-framework
- https://www.nist.gov/publications/artificial-intelligence-risk-management-framework-generative-artificial-intelligence

### 3.8 ADR practice

Material structural/dependency/interface/tool choices are recorded as ADRs with context, options, evidence, consequences and supersession. Decisions may be changed when evidence changes; old decisions remain visible.

Operational reference: https://docs.aws.amazon.com/prescriptive-guidance/latest/architectural-decision-records/

### 3.9 SLO/error-budget principle

Critical journeys receive measurable SLOs only after real behavior can be observed. Reliability targets are tied to user journeys and business impact; 100% perfection is not the target.

Operational reference: https://sre.google/sre-book/service-level-objectives/

## 4. Execution model

Vitreum uses four work types.

### A. Operational foundation

Infrastructure or capability that must work for real because many later modules depend on it.

Examples: tenant identity, provider account binding, signed event ingress, durable browser profile, second login, tenant isolation.

### B. Evidence spike

A bounded research/experiment task with a written decision question, candidates, benchmark/eval data, exit criterion and ADR/result. It is not a prototype that silently becomes production.

Examples: Coach model comparison, RAG benchmark, large-media upload approach, agent framework comparison.

### C. Product vertical slice

A real customer journey crossing the necessary components end-to-end, with failure/recovery/negative tests.

Examples: inbound DM -> grounded reply/escalation; asset ingest -> Reel -> approval -> publish; Coach hypothesis -> action -> measured review.

### D. Hardening/scale

Complexity added only after measurement proves the simple implementation has a concrete limit.

Examples: dedicated vector DB, Redis, Kafka, workflow platform, browser pools, per-customer proxy/IP, microservice split.

## 5. Decision rule under uncertainty

For every meaningful open decision record four dimensions:

- **Impact**: if wrong, how much of product/business is affected?
- **Uncertainty**: how weak is current evidence?
- **Irreversibility/cost of reversal**: how expensive is changing later?
- **Dependency breadth**: how many later capabilities depend on it?

Priority is qualitative, not fake precision.

### Priority A — retire before dependent product implementation

High impact + high uncertainty + broad dependency.

Current Vitreum examples:
- Advanced second-login/browser automation feasibility;
- provider/domain boundary and signed event trust;
- AI evaluation + provider-neutral model boundary;
- tenant isolation across retrieval/tools;
- knowledge/RAG baseline before Admin autonomy;
- Conversation Engine ownership before multi-turn Admin;
- measurement/attribution before evidence-driven Coach;
- large-media ingest before Content can be a real customer workflow.

### Priority B — decide at first real consumer

Important but safely deferable.

Examples:
- exact booking provider;
- exact Coach output schema beyond the first measured use cases;
- dedicated orchestration framework;
- specialist generation providers;
- optional multimodal/voice knowledge ingestion.

### Priority C — measure before adding complexity

Examples:
- Kafka/Redis;
- dedicated vector database;
- browser pools;
- per-customer IPs;
- microservice decomposition;
- causal-inference platform;
- multi-agent topology.

## 6. Product architecture boundaries that must remain stable

### 6.1 Admin Core product != Admin/Social Execution bounded context

Admin Core consumes Knowledge, Conversation, Escalation, optional Booking, AI Runtime and Social Execution. Social Execution is a deterministic execution capability; it is not the AI brain or global coordinator.

### 6.2 Coach is strategy/experiment management

Coach diagnoses, forms hypotheses, selects interventions, defines measurement/review/stop conditions and learns from outcomes. Coach does not directly own provider credentials or external action execution.

### 6.3 Content is broader than Video Studio

Content includes asset ingest/library, understanding, brief, generation/editing, rendering, QC, approval, delivery and measurement. Existing Video Studio is a major proven substrate, not the complete product.

### 6.4 Measure/Attribution is cross-product infrastructure

Without lineage from plan/directive/action/content/conversation/booking to outcome, Coach cannot be evidence-driven and product learning becomes anecdotal.

### 6.5 AI is replaceable infrastructure

Domain truth, durable state, authorization and external-write ownership remain Vitreum-owned. Models/providers may reason, classify and draft; they do not become authoritative state owners.

## 7. Provider strategy: Zernio today, replaceable tomorrow

The target is **not** to mirror every Zernio endpoint.

Maintain a complete capability inventory and drift awareness, but wire only consumer-backed capabilities.

Boundary:

```text
Vitreum domain/use case
    -> narrow Vitreum capability contract
    -> provider adapter
    -> Zernio today / another provider later
```

Rules:
- Zernio SDK payload/types stay inside the adapter/integration boundary.
- Do not create one giant `ISocialProvider` lowest-common-denominator interface.
- Prefer narrow ports per real capability: event ingress, account lifecycle, publishing, messaging, insights, etc.
- Capability differences remain explicit; provider substitution does not imply identical feature sets.
- Business Truth, policy, strategy, authorization and durable product state never migrate into provider-native workflow semantics.
- Provider-native deterministic execution may be used when it materially improves reliability/latency and does not move product intelligence out of Vitreum.

## 8. Canonical execution sequence

### P1-02 — Operational Foundation and Advanced Feasibility

Goal: prove the two real social execution pillars before Admin/Coach intelligence.

Already accepted:
- repository/delivery authority;
- reproducible hosted baseline;
- Customer/Identity/session/tenant/PostgreSQL;
- official Zernio connect/account lifecycle.

Remaining sequence:

1. **P1-02.08 — provider-trusted Social event ingress foundation**
   - raw-body signature verification;
   - canonical account -> tenant route;
   - provider payload normalization at adapter boundary;
   - durable event identity/dedupe/replay/correlation;
   - no RAG, AI reply, conversation state machine or escalation policy.

2. **P1-02.09 — real React shell**
   - real Vitreum login/session entry;
   - dashboard;
   - official connection lifecycle;
   - Advanced entry/status;
   - no fake Admin conversation UI.

3. **P1-02.10 — dedicated Vitreum Browser + durable profile + session-scoped route**

4. **P1-02.11 — real Instagram second-login UX**
   - real `instagram.com` live view;
   - customer enters credentials/challenges directly into Instagram;
   - Vitreum stores no Instagram password/OTP;
   - exact identity verification;
   - durable profile retained.

5. **P1-02.12 — isolated Development deployment**

6. **P1-02.13 — restart + cross-host profile continuity proof**

7. **P1-02.14 — owner-authorized read-only live qualification**

8. **P1-02.15 — one explicitly authorized controlled write benchmark**

9. **P1-02.16 — five-customer calibration before scaling infrastructure**

10. **P1-02.17 — accept/promote foundation baseline**

#### P1-02 exit gate

We can say the foundation is real only when:
- official Social account lifecycle works;
- signed events are trusted, tenant-routed and replay-safe;
- real product shell exists;
- Advanced second login succeeds without Vitreum handling Instagram credentials;
- browser profile survives restart and cross-host restore;
- read-only automation is repeatable;
- one controlled write proves the actuator;
- five logical customer workloads demonstrate isolation and reveal actual scaling limits.

This gate does **not** claim final Admin, Coach or Content behavior.

### P1-03 — Shared AI, Evaluation and Knowledge Technology Foundation

Decision questions:
- What is the minimum provider-neutral model contract?
- Which models meet Persian reasoning/tool/structured-output requirements at acceptable cost?
- What retrieval architecture is good enough for tenant-specific knowledge?
- Is any agent framework justified at all?
- How are prompt-injection, provider failure and tenant isolation tested?

Build only:
- Vitreum eval corpus/runner;
- model/runtime benchmark harness;
- narrow Model Gateway capability contract;
- multi-tenant retrieval benchmark, starting with PostgreSQL full-text + pgvector baseline;
- negative tests for tenant isolation, untrusted content and tool authorization;
- provider failure/fallback semantics;
- ADR for framework/runtime choice.

Do not build a generic agent platform.

#### Framework research rule

Evaluate current options against actual Vitreum workloads, including:
- direct provider APIs / OpenAI Responses-style control;
- lightweight agent SDKs where agent loops/handoffs are genuinely useful;
- Microsoft Agent Framework typed workflows if .NET workflow/agent needs justify it;
- LangGraph or other durable graph runtimes only if their operational properties solve a measured need.

The valid result can be: **use direct model calls plus deterministic Vitreum orchestration for now**.

### P1-04 — Real Admin Core

Close only the Admin-critical parts of:
- Business Knowledge / RAG;
- Conversation Engine;
- knowledge governance/confidence;
- owner escalation/resume;
- minimum booking boundary required by real conversations;
- model/provider failure handling.

First true slice:

```text
signed Social event
 -> tenant
 -> durable conversation
 -> tenant knowledge retrieval
 -> evaluated model decision/draft
 -> deterministic policy/authorization
 -> reply OR owner escalation
 -> provider outcome correlation
```

Exit requires duplicate/replay/restart/model failure/provider failure/prompt-injection/wrong-tenant tests.

### P1-05 — Real Content Studio

Complete the product boundary around the proven Video Studio substrate:
- large/resumable media ingest;
- asset library + metadata + provenance/rights;
- creative brief;
- generation tool benchmark only for real needs;
- editing/rendering/QC;
- customer approval;
- Reels/Story first;
- official publish;
- cost/status/publish identity retained for attribution.

Golden-content benchmark beats technology novelty. Conventional editing is preferred where it is cheaper/more reliable.

### P1-06 — Measurement / Attribution / Learning Spine

Create product-wide lineage and outcome evidence before real Coach:

```text
hypothesis/plan/directive
 -> action/content/conversation/publish
 -> provider/business outcome
 -> review/eval case
```

Do not build causal inference before pilot evidence requires it.

### P1-07 — Real Growth Coach + Minimal Orchestration

Only now build the real Coach because real product evidence exists.

Required:
- define Coach job and customer outcomes;
- Vitreum-specific strategy eval cases;
- benchmark model/runtime using P1-03 harness;
- typed/versioned Growth Plan contract;
- hypotheses, evidence, interventions, metrics, review/stop conditions;
- smallest durable plan compilation/scheduling mechanism;
- approved scoped directives to Admin/Content/Community;
- measured review via P1-06.

Do not begin with multi-agent design. One model + deterministic tools may be enough.

### P1-08 — Production Hardening + Onboarding + Commercial Readiness

Only after workloads exist:
- onboarding/readiness gates;
- approval/autonomy settings;
- product entitlements;
- cost model and packaging;
- retention/deletion/privacy/content rights;
- locale/timezone;
- owner/support operations;
- measured SLOs;
- observability/recovery;
- queues/storage/runtime complexity only where measurements justify it.

### P1-09 — Integrated Multi-Tenant Pilot + Release

Acceptance across configured modules:
- onboarding;
- official Social;
- Advanced second login where enabled;
- grounded Admin reply/escalation;
- Content creation/approval/publish;
- Coach plan/intervention/review;
- qualified Community execution when authorized;
- attribution/cost;
- restart/provider/model/browser failures;
- tenant isolation;
- retention/deletion/owner controls;
- exact-SHA release.

A weak capability is disabled/scoped down rather than hidden behind demo behavior.

## 9. Gap register mapped to execution gates

### Foundation / P1-02
- GAP-009 Community/outbound feasibility — actuator feasibility portion
- GAP-024 Internal Event Contract — Social-event minimum only
- GAP-025 Durable Work — only as needed for accepted foundation; no generic queue yet
- GAP-030 Reliability — collect evidence, final SLO later
- GAP-037 anti-spam — live execution safety evidence begins here

### Shared AI / P1-03
- GAP-001 RAG technology baseline
- GAP-013 Model Gateway
- GAP-015 live-DM model benchmark foundation
- GAP-016 Coach model benchmark foundation
- GAP-017 Content generation benchmark foundation
- GAP-018 AI Evaluation
- GAP-019 model/provider failure
- GAP-020 tool-policy enforcement (already architecturally constrained)
- GAP-021 prompt injection
- GAP-022 tenant isolation across AI/retrieval

### Admin / P1-04
- GAP-004 Conversation Engine
- GAP-005 booking minimum
- GAP-006 owner escalation
- GAP-026 knowledge governance
- GAP-032 onboarding/readiness minimum for autonomous Admin
- GAP-033 knowledge confidence/escalation

### Content / P1-05
- GAP-011 large media ingest
- GAP-012 asset library/metadata
- GAP-017 concrete generation choices
- GAP-031 content rights portion
- GAP-036 approval policy

### Measure / P1-06
- GAP-023 measurement/attribution
- GAP-034 feedback/learning loop

### Coach / P1-07
- GAP-007 Growth Plan contract
- GAP-008 plan compiler/orchestration
- GAP-009 strategy/discovery portion
- GAP-010 niche modeling
- GAP-016 final Coach model selection
- GAP-037 intervention/anti-spam strategy

### Readiness / P1-08
- GAP-027 retention/deletion
- GAP-028 cost model
- GAP-029 packaging/entitlements
- GAP-030 final SLOs
- GAP-031 legal/platform/content rights completion
- GAP-032 customer onboarding/readiness completion
- GAP-035 locale/timezone

### Deferred until real consumer evidence
- GAP-002 multimodal expert knowledge
- GAP-003 voice knowledge ingestion
- additional booking/provider depth beyond first real Admin needs
- dedicated vector/graph DB
- heavy workflow engines
- multi-agent orchestration topology

## 10. Research task Definition of Done

A research task is not done because documents were read.

It must produce:
1. exact decision question;
2. constraints and candidates;
3. representative Vitreum dataset/workload;
4. reproducible experiment/benchmark where applicable;
5. quality/cost/latency/reliability/safety results;
6. decision or explicit deferral;
7. ADR/result with assumptions and supersession trigger;
8. implementation consequence and next task.

If a research item cannot change a decision, acceptance criterion or implementation, do not run it.

## 11. Implementation task Definition of Done

A product/foundation task requires:
- a real consumer or acceptance journey;
- explicit functional requirements;
- relevant quality attributes;
- tenant/security negative tests;
- restart/retry/idempotency behavior where external effects exist;
- hosted verification;
- exact evidence receipt for live-only claims;
- docs/task/handoff reconciliation.

Skeletons that are not exercised by a real current consumer are not completion.

## 12. UX rule

For high-risk user journeys such as Advanced second login, owner escalation, knowledge onboarding and content approval:
- technical feasibility spike and thin UX prototype evolve together;
- use the real system surface whenever possible, not a simulated form;
- test failure/mismatch/re-auth/recovery states, not only success;
- postpone polish, not the conceptual interaction model.

## 13. Reliability and scale rule

Use the simplest implementation that satisfies the current evidence gate.

Add complexity only when a measurement demonstrates the need. Examples:
- PostgreSQL before dedicated queue/vector systems where sufficient;
- existing typed jobs before external workflow engine;
- one browser runtime/profile controller before pools;
- current shared route before per-customer proxy allocation;
- direct model calls before multi-agent runtime.

For critical production journeys, define SLOs from user expectations and observed behavior. Use error-budget thinking to decide when reliability work must outrank feature work.

## 14. Immediate next action

P1-02.10 is **IN_PROGRESS** on the owner-approved **Dedicated Vitreum Browser** path. The previous Developer Browser dependency is superseded.

Reusable Vitreum-side profile/route semantics are already full-CI green on exact SHA `099562d40afc4fa27baf660a5d65604ff237ca5d`, run `47454493439`.

Next implementation inside P1-02.10:

1. implement the smallest concrete Vitreum-owned `RuntimeBackend` around a normal Chromium-compatible runtime؛
2. use one logical active managed browser runtime slot in Phase 1؛
3. give each customer a durable profile that survives stop/start and safe switching؛
4. keep inactive customer profiles stored but without always-on browser processes؛
5. bind the Flame/local route only to the active Advanced runtime and fail closed if it is unavailable؛
6. keep host/unrelated traffic native؛
7. preserve standard browser behavior and stable profile state; do not add anti-detect/fingerprint spoofing/stealth/challenge-bypass/evasion mechanisms؛
8. verify all of this without contacting Instagram؛
9. obtain exact hosted full-CI acceptance.

Only then start P1-02.11 real Instagram second-login live-view UX.
