# Vitreum Architecture Discovery & Risk-Closure Method

Status: METHOD AUTHORITY
Date: 2026-10-02

## 1. Why this exists

The founder is technical but is building a first commercial product. Architecture cannot depend on the founder knowing which hidden concerns to ask about.

For example, the founder may know to ask about RAG but not know to ask about reranking, vector isolation, prompt injection, outbox recovery, multimodal exemplars, storage egress, evaluation datasets, booking race conditions, or agent-tool authorization.

The process must discover these needs itself.

The founder should approve business behavior/constraints. Technology choices should be justified by evidence, benchmark, cost, and risk.

## 2. Core rule

Technology is derived from requirements.

Example requirement:

> The owner uploads hundreds of annotated example photos and AI should find relevant examples for a new customer photo.

Derived needs:

- binary storage;
- tenant ownership;
- metadata;
- visual understanding;
- similarity retrieval;
- indexing;
- expert annotations;
- versioning;
- evaluation dataset.

Only then do multimodal embeddings/vector indexes become candidate technologies.

Example requirement:

> AI must know the current price and actual available appointment slots.

Derived needs:

- transactional structured data;
- booking/calendar source of truth;
- typed query/tool.

This should not become RAG.

Example requirement:

> If AI does not know, ask the business owner and continue later.

Derived needs:

- durable escalation object;
- owner notification/inbox;
- pause/resume workflow;
- conversation state;
- optional knowledge-update proposal/approval.

Example requirement:

> Customer may provide 10 × 1 GB footage.

Derived needs:

- media ingest;
- resumability;
- object/local storage;
- bandwidth/egress;
- source immutability;
- compute locality;
- failure/restart semantics.

## 3. Mandatory capability template

Every bounded context/capability must answer:

- Purpose
- Actors/stakeholders
- Inputs
- Outputs
- Commands
- Events
- Source of truth
- Durable state
- External dependencies
- AI role
- Human role
- Authorization/policy
- Failure states
- Recovery
- Security/privacy
- Retention
- Latency/availability
- Scale/workload
- Cost drivers
- Acceptance criteria
- Evaluation method
- Known gaps

No implementation plan is complete while these are missing.

## 4. Five mandatory exit criteria before implementation

For every capability, discovery is not complete until it has:

1. Source of truth
2. Execution owner
3. Failure/recovery model
4. Acceptance/evaluation method
5. Cost model

This prevents implementation around vague AI behavior.

## 5. Standards stack

### 5.1 Architecture description

Use ISO/IEC/IEEE 42010:2022 concepts for stakeholders, concerns, architecture views/viewpoints, and decision consistency.

### 5.2 Workflow/process

Use BPMN 2.0.2 semantics where useful for tasks, branches, events, waits, timers, human intervention, failure and continuation.

Do not adopt a heavyweight BPM engine merely because BPMN concepts are useful.

### 5.3 Quality

Use ISO/IEC 25010:2023 to define measurable quality scenarios: functional suitability, reliability, performance efficiency, compatibility/interoperability, security, maintainability, and other relevant qualities.

### 5.4 AI risk/evaluation

Use NIST AI RMF / GenAI Profile:

~~~text
GOVERN
MAP
MEASURE
MANAGE
~~~

Every AI capability must be evaluated in the real Vitreum context.

### 5.5 Architecture risk

Use ATAM-style quality scenarios/tradeoff analysis before expensive implementation.

Examples:

- one tenant has 10,000 knowledge objects;
- two tenants have semantically similar private knowledge;
- LLM misreads a tool result;
- Zernio sends duplicate event;
- AI response attempts cross-tenant retrieval;
- model provider is unavailable;
- Colab dies during render;
- 40 GB media transfer;
- a user DM contains prompt injection.

### 5.6 AI security

Use OWASP GenAI/LLM threat categories as mandatory review input: prompt injection, sensitive-data disclosure, improper output handling, excessive agency/tool misuse, data/model poisoning, unsafe external/tool interactions.

## 6. Gap Register method

Unknowns must not be buried in prose.

Every significant unresolved item becomes a GAP with:

- GAP ID
- Question
- Why it matters
- Current evidence
- Hard requirements
- Candidate approaches
- Cost drivers
- Risks
- Experiment/research
- Acceptance criterion
- Decision state
- Final decision/rejection reasons

Gap states:

- RESEARCH
- EXPERIMENT
- BUSINESS_DECISION
- PLATFORM_FEASIBILITY
- ARCHITECTURE_DECISION
- CLOSED

## 7. Decision record method

Every major technology decision uses an ADR-like structure:

~~~text
Problem
Requirements
Candidates
Evidence
Experiment
Measured results
Cost
Failure modes
Security/privacy
Tradeoffs
Decision
Rejected alternatives
Acceptance tests
~~~

Example future ADR: Knowledge Retrieval.

Candidates may include prompt-only, PostgreSQL full-text, PostgreSQL + pgvector, dedicated vector DB, graph DB, hybrid.

Evaluation corpus must contain real Persian business knowledge, current price facts, policy conflicts, visual examples, and tenant-isolation cases.

The founder is not asked to intuitively choose the database.

## 8. Workload characterization before infrastructure selection

Every AI/compute workload records:

- latency requirement;
- availability requirement;
- request frequency;
- concurrency;
- context size;
- image/video size;
- CPU/GPU requirement;
- Persian quality requirement;
- tool calling;
- structured output;
- privacy;
- failure tolerance;
- interruptibility/restartability;
- cost ceiling.

Only then compare hosted API, OpenRouter, provider-direct API, local CPU model, cheap VPS, GPU server, Colab, serverless/batch GPU, or hybrid.

## 9. Model evaluation method

Do not select models by generic leaderboard alone.

Build Vitreum-specific eval sets.

Conversation/Booking examples:

- "فردا بعدازظهر وقت داری؟"
- relative date across business timezone;
- "سه شنبه از ۴ به بعد";
- user rejects first slot;
- service price changed yesterday;
- ambiguous request;
- missing owner knowledge;
- customer image;
- prompt injection in DM;
- angry/spam customer;
- multi-turn booking.

Measure:

- factual correctness;
- grounding;
- retrieval;
- hallucination;
- tool-call correctness;
- booking correctness;
- escalation correctness;
- policy adherence;
- Persian tone/quality;
- latency;
- cost.

For visual knowledge, build business-specific annotated-image test sets.

## 10. RAG decision method

Do not ask globally "Should we have RAG?"

For each data/question type:

1. Dynamic operational truth? Use system-of-record/tool.
2. Structured fact/rule? Structured DB/policy lookup.
3. Unstructured business knowledge? Retrieval candidate.
4. Semantic similarity required? Embedding/vector candidate.
5. Exact wording/entity required? Lexical/full-text.
6. Visual evidence? Multimodal retrieval/vision candidate.
7. Multi-hop relationships dominate? Graph representation/query candidate.
8. Can simpler architecture meet quality/cost? Prove before adding infrastructure.

Likely Vitreum outcome is hybrid retrieval, not "vectorize everything".

## 11. Necessity Gate

Any new service/model/database/queue/agent must pass:

1. a current requirement consumes its output;
2. no existing authority already owns the responsibility;
3. its output changes a downstream decision/action;
4. failure/recovery is explicit;
5. cost/operations are justified.

No architecture-by-fashion.

## 11A. Technology Radar / Automation Spectrum Gate

Before binding any significant tool, model, provider, editor, agent framework, database or compute service, compare the **capability outcome**, not the marketing category. A new AI-native product does not automatically beat mature deterministic software, and a manual-looking tool is not disqualified when a capable model can operate it precisely through MCP/API/CLI or another supported automation surface.

For each capability, consider the realistic automation spectrum:

1. deterministic code / native provider operation;
2. mature conventional software controlled through a supported API, MCP, CLI or other automation interface;
3. small structured-decision model for bounded classification/routing/scoring;
4. specialist local/open model;
5. hosted generative model/API;
6. human approval or manual expert step where it materially improves correctness;
7. hybrid composition of the above.

Do not keep every class when clearly irrelevant. The purpose is to prevent category bias, not create a mandatory seven-way benchmark.

### Current-market evidence requirement

For fast-moving AI/media/model/provider decisions, refresh current official sources and credible recent ecosystem signals before a binding architecture decision. A new tool, model or workflow discovered through community channels is a **candidate signal**, not evidence of production fit. It earns adoption only after authoritative verification and a Vitreum-specific test.

Do not freeze a permanent vendor shortlist. Refresh only when a decision is being made, when a previous decision is materially challenged, or when a new candidate plausibly changes quality/cost/operability. This is not a polling/watchdog requirement.

### Outcome benchmark

When two paradigms can solve the same capability, compare them on the same representative Vitreum task set. Where relevant, explicitly test:

- mature software + strong model/operator control;
- AI-native generation/automation;
- specialist small/local model;
- deterministic/provider-native implementation.

Measure at least the decision-relevant subset of:

- output quality / task success;
- precision and controllability;
- reproducibility;
- failure/recovery behavior;
- latency;
- human correction time;
- unit cost and fixed cost;
- infrastructure/operations burden;
- privacy/data handling;
- licensing/terms and production eligibility;
- integration surface and automation reliability;
- vendor lock-in / exportability;
- hardware requirements.

A cheaper option that repeatedly requires correction can be more expensive in product units. A paid option that materially improves a rare high-value output may be cheaper than building/operating an inferior free stack. Conversely, do not pay for AI generation when deterministic editing or a small decision model produces equal or better output.

### Free-first rule

The owner preference is minimum sustainable cost: free is preferred, then very low cost, **provided the measured output and operating contract are acceptable**. “Free” never overrides quality, correctness, provider terms, privacy, recoverability or the customer-facing SLO. Free notebook/GPU capacity is especially treated as opportunistic compute unless the provider contract explicitly supports the required production behavior.

### Adoption states

Do not create another registry. Record candidate state in the existing gap/decision authority only when it matters:

- `SIGNAL` — worth awareness, not yet verified;
- `CANDIDATE` — authoritative capability/terms verified;
- `BENCHMARK` — Vitreum-specific comparison required/in progress;
- `SELECTED` — evidence-backed current choice;
- `REJECTED` — current evidence shows worse fit;
- `SUPERSEDED` — a later option wins on the same decision criteria.

Selection is revisable when materially better evidence appears. Avoid sunk-cost defense.

## 12. Multi-agent gate

Default is not a swarm.

Prefer:

~~~text
one orchestration/director layer
+ deterministic domain services
+ specialist model calls only where useful
~~~

A separate agent exists only with distinct responsibility, tools/policies, context/state needs, measurable value, and failure boundary.

Booking is likely a deterministic service, not a Booking Agent.

Vision-specialist reasoning may justify specialist model capability.

## 13. AI action assurance

For every business-impacting action retain:

- evidence;
- decision;
- authorization;
- execution result;
- model/knowledge/tool audit.

This supports debugging, evaluation, compliance and trust.

## 14. Cost modeling

Measure cost in product units:

- $ / active customer / month
- $ / 1,000 DMs
- $ / Coach cycle
- $ / Reel/content job
- $ / GB ingest/store/egress
- fixed control-plane cost
- peak GPU cost

Include inference, embeddings, ASR, vision, storage, egress, DB/backups, Zernio, GPU/batch compute, observability, calendar/booking provider where applicable.

"Free" is acceptable only if reliability/terms/operations satisfy the workload.

## 15. Founder decision boundary

Ask business/product questions:

- Can AI confirm booking without explicit customer confirmation?
- When confidence is low, ask customer or owner?
- What response latency is acceptable?
- What cost per active customer is acceptable?
- Which actions require owner approval?
- How long should customer data remain?
- Is exact Vitreum branding on external consent mandatory?

Do not ask the founder to approve unexplained infrastructure choices such as pgvector vs a dedicated vector DB.

Bring evidence and a recommendation.

## 16. Phase sequence

### Phase 0A — Outcome / Domain Effectiveness Discovery

Before deciding what Vitreum's Coach, Content, Community, Admin or Measure capabilities should implement, independently establish the **growth-effectiveness model** for the customer problem. This phase asks what actually tends to improve the target business outcome, what is platform guidance versus empirical evidence versus practitioner folklore, what varies by business type/context, and what must be learned experimentally from each customer's own account.

For Vitreum, “grow an Instagram page” is not a sufficient product objective. Growth must be decomposed into a causal/measurement hierarchy such as:

~~~text
Business outcome
  revenue / bookings / qualified leads / purchases / retention
        ↑
Conversion outcome
  DM -> qualified conversation -> booking/checkout/contact
        ↑
Relationship outcome
  trust / repeat engagement / community / referrals
        ↑
Audience outcome
  qualified reach / relevant follower growth / non-follower discovery
        ↑
Content / distribution outcome
  attention / watch-retention / saves / shares / replies / profile actions
        ↑
Activities
  create / publish / collaborate / engage / test / promote / respond
~~~

The Coach must optimize the upper outcomes, not maximize lower-level activity or follower count in isolation. The mapping is business-specific: a local beauty salon, ecommerce store, professional service and creator can require different conversion paths, audience geography, content mix and economics.

#### Phase-0 research obligations

Before a growth tactic becomes product logic, classify its evidence:

- `PLATFORM_CONTRACT/GUIDANCE` — current official Instagram/Meta behavior, tools, policies or personalized guidance;
- `EMPIRICAL_RESEARCH` — credible peer-reviewed evidence, preferably systematic review/meta-analysis when available;
- `CUSTOMER_EVIDENCE` — measured results from the customer's own account/business;
- `CONTROLLED_EXPERIMENT` — Vitreum/customer test with an explicit hypothesis and outcome measure;
- `PRACTITIONER_HEURISTIC` — plausible field practice without strong independent validation;
- `ANECDOTE` — one coach/creator/case; useful only to generate hypotheses.

Never promote `PRACTITIONER_HEURISTIC` or `ANECDOTE` into a universal rule. Exact posting frequencies, interaction percentages, timing rituals, follow/unfollow quotas, hashtag counts or similar numeric prescriptions require platform/empirical/customer evidence; otherwise they remain testable hypotheses.

#### Effective Coach definition

The Vitreum Coach is an **evidence-driven growth strategist and experiment manager**, not a calendar generator. At minimum it must be able to:

1. establish the customer's business objective, offer, target audience/geography, capacity and constraints;
2. diagnose the account/brand/content/conversion baseline;
3. identify the highest-leverage bottleneck in the outcome hierarchy;
4. form explicit growth hypotheses and choose interventions suited to the customer's context;
5. translate hypotheses into a typed Growth Plan and measurable experiments;
6. coordinate content, community, conversation, collaboration, paid/organic distribution and booking/commerce where relevant;
7. respect current platform policy/recommendation constraints and avoid spam/inauthentic-growth tactics;
8. measure platform outcomes **and** downstream business outcomes;
9. attribute results cautiously, distinguish correlation from causal evidence, and update strategy from observed results;
10. stop, modify or escalate tactics that do not produce acceptable business value.

Phase 0 does not require proving a universal scientific recipe for Instagram growth; current research explicitly shows context, content characteristics, audience, culture and measurement goals matter. It requires a defensible evidence hierarchy, a business-outcome model, a tested baseline playbook, and a mechanism for customer-specific learning.

### Phase 0B — Product Operating Concept / Capability Composition Discovery

Before freezing bounded contexts or assuming that product capabilities form one linear pipeline, define **how the whole product is intended to operate**. This is the lightweight Vitreum equivalent of a systems-engineering Concept of Operations (ConOps): business mission and measures of effectiveness first, then actors, product capabilities/configurations, operating modes, interfaces, customer-visible journeys and degraded/off-nominal scenarios.

This phase exists so completeness does not depend on the founder already knowing every question to ask. It uses recognized systems/service-engineering lenses as analysis techniques, not as new planning authorities or runtimes:

- ISO/IEC/IEEE 15288 concept-definition / business-or-mission analysis;
- ISO/IEC/IEEE 29148 Concept of Operations / stakeholder-needs discipline;
- ISO/IEC 26550 variability/product-line concepts for required vs optional capabilities;
- OMG BACM capability/process/product/outcome distinctions;
- N²-style pairwise interface analysis;
- Service Blueprinting for customer/frontstage/backstage/support dependencies;
- nominal, degraded and off-nominal scenarios;
- BPMN semantics only after capabilities/interfaces are known, for behavior that actually needs explicit flow modeling.

#### Phase-0B mandatory completeness pack

Before Phase A can be frozen, the existing product authority must contain or reference:

1. mission / customer-business outcomes / measures of effectiveness;
2. actors, roles and relevant external systems;
3. customer-facing product capability/module map distinct from internal bounded contexts;
4. required/optional capability variability and supported configurations;
5. operating modes: active, disabled, paused, degraded, human/manual/external execution;
6. pairwise N²-style interface matrix for material capability pairs, including explicit `NONE` where no interaction should exist;
7. key service blueprints for user-visible journeys whose backstage/support dependencies matter;
8. nominal and off-nominal scenario catalogue;
9. information-authority map separating business facts, strategy/experiments, conversation state, assets, outcomes and authorization;
10. input/source model including knowledge, media, business outcomes and external providers;
11. approval/authorization map;
12. retention/export/revocation/recovery concepts;
13. traceability from every unresolved cell/scenario to an existing GAP or a new foundational GAP.

#### Capability composition rule

Do not assume that Coach, Content and Admin are one mandatory chain. For each product capability establish independently:

- whether it is required or optional in a supported product configuration;
- what value it provides when other optional capabilities are absent;
- inputs it requires vs inputs it merely benefits from;
- semantic contracts it may emit/consume;
- whether an interaction is required, optional, prohibited or currently `NONE`;
- behavior when a dependency/provider/input is missing;
- manual/external handoff when automation is unavailable or deliberately not selected.

A customer-facing module is not automatically one bounded context or one service. Product composition and software decomposition are separate decisions.

### Phase A — Whole-product architecture discovery

Freeze bounded contexts, sources of truth, cross-domain contracts, AI/human boundaries, end-to-end journeys, and gap register.

### Phase B — Gap research / experiments

Resolve knowledge retrieval, booking, media ingest, community engagement, model/runtime, Colab, evals, cost, and other gaps.

### Phase C — Architecture decisions

Write evidence-backed ADRs.

### Phase D — Integrated implementation plan

After key gaps close, create cross-context Shrimp tasks with dependencies and acceptance journeys.

### Phase E — Incremental implementation

Implement vertical slices with real acceptance tests rather than all infrastructure first.

## 17. Definition of "we did not miss an obvious thing"

No method can mathematically eliminate unknown unknowns.

Risk is reduced by:

- business/mission and measures-of-effectiveness definition;
- Product Operating Concept / ConOps;
- actor/external-system and product-configuration matrices;
- N² pairwise interface completeness with explicit NONE cells;
- service blueprints plus nominal/degraded/off-nominal scenarios;
- systematic domain decomposition;
- quality-attribute scenarios;
- security threat modeling;
- ATAM-style review;
- explicit gap register;
- real end-to-end journeys;
- workload characterization;
- benchmark/eval suites;
- cost model;
- external/platform contract research;
- failure pre-mortems;
- independent architecture review before major spend.

This is how product completeness stops depending on the founder already knowing which questions to ask.
