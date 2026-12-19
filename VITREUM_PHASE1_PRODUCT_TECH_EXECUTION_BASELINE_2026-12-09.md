# Vitreum Phase 1 — Integrated Product, Technology, Execution and Parallel-Work Baseline

Date: 2026-12-09  
Status: CURRENT SUPPORTING BASELINE — subordinate to VITREUM_PROJECT_REFERENCE.md and live Shrimp; not a second product authority  
Purpose: consolidate the product model, Phase-1 scope, historical technology decisions/candidates, current re-evaluation, implementation boundaries, remaining gaps, and the new parallel-work operating model in one place.

> **Reconciliation 2026-12-19 (Stage 1 onboarding/knowledge consolidation and P1-03.3):**
> - **Workflow supersession:** the task-branch/worker-isolation model in §1.2–§1.4 and Part VIII is **HISTORICAL/SUPERSEDED** by the current direct-to-dev workflow (`CLAUDE.md`, `.claude/rules/workflow.md`, `VITREUM_ENVIRONMENTS_AND_BRANCHING_2026-12-03.md`). `dev` is the single active routine development branch in the persistent canonical checkout; preserve existing feature branches/worktrees untouched; do not create task branches by default. Hosted verification/build/deploy remain authoritative.
> - **AI authority supersession (P1-03.3):** authoritative P1-03.1 Gate-A SHA is `7b2af66dd32153e4943d40bfa6bb1b92887adcf1`; active AI authority is `research/p1-03-1-ai-knowledge/AI_CAPABILITY_REQUIREMENTS.md` and `ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md`. Vitreum consumes purchased external AI APIs; local/self-hosted AI is out of scope. Provider/model/reseller, AI Runtime topology, vector-store topology, embedding provider/dimension and cross-provider fallback architecture are **OPEN/deferred**. Historical local Qwen results and PostgreSQL-first/thin-runtime selections are not current selection authority; provider-neutral typed contracts and deterministic AI/RAG safety boundaries remain valid. Unrelated Admin/Content/Coach decisions are unchanged.
> - **Current state:** use `HANDOFF_CURRENT.md`, live Shrimp, and exact Git/CI/runtime evidence for current implementation/deployment state. §2's 2026-12-09 checkpoint below is historical.

---

## 0. Authority and reading rules

Use this order when this document conflicts with another source:

1. VITREUM_PROJECT_REFERENCE.md — canonical product intent and semantics.
2. HANDOFF_CURRENT.md latest override — current implementation continuity only.
3. Live Shrimp task graph/dependencies/acceptance — current work authority.
4. Accepted ADRs and architecture locks.
5. Exact current Git/source/hosted/live evidence.
6. This document — integrated supporting baseline and coordination map.
7. Historical research/roadmaps/plans — evidence, not current authority when superseded.

The historical execution order in VITREUM_PHASE1_FIRST_RELEASE_ROADMAP_2026-12-02.md is no longer an authority for a strictly linear implementation chain. Its release-definition semantics remain useful, but live Shrimp and the current branch policy govern execution order.

This document deliberately labels four kinds of information:

- CURRENT PRODUCT DECISION — accepted product semantics.
- CURRENT TECHNICAL DECISION — accepted current architecture/runtime boundary.
- HISTORICAL EVIDENCE/CANDIDATE — previously selected/researched; must not be inherited blindly.
- OPEN / RE-BENCHMARK — must be decided with current evidence, Vitreum-specific evaluation, cost and production constraints.

No historical model/provider/tool name becomes a requirement merely because it appeared in a previous “final” or “frozen” implementation plan.

---

## 1. Current repository / delivery operating model

### 1.1 Permanent branches

- dev — permanent Development coordination/integration branch.
- main — permanent Production source branch.
- Current Development/Test URL: https://vitreum-dev.7x0.ir
- `7x0.ir` is Development/Test infrastructure only; it is not the permanent Production product domain.
- Production public domain is not assigned yet and will be different from the current test domain space; public/OAuth/provider URLs must be supplied by environment/provider configuration.
- There is no staging environment.

### 1.2 Worker isolation — HISTORICAL / SUPERSEDED by direct-to-dev (2026-12-18)

> Do not follow this subsection for new work. Current policy: work directly in the persistent canonical `dev` checkout; create short-lived branches only for the documented high-risk exception; preserve all existing feature branches/worktrees untouched. See `CLAUDE.md`, `.claude/rules/workflow.md`, and `VITREUM_ENVIRONMENTS_AND_BRANCHING_2026-12-03.md`.

Historical text:

Normal implementation/research work that changes repository source belongs on a task branch:

task/<task-key>-<slug>

A worker:

- owns exactly one branch/workspace;
- may commit and publish only that branch;
- may not merge into dev/main;
- may not deploy the shared Development environment;
- may not mutate another worker branch;
- finishes by reporting exact branch HEAD SHA, evidence, blockers/risks and Shrimp state.

A coordinating parent/epic normally has no branch.

### 1.3 Integration — HISTORICAL / SUPERSEDED

> Current direct-to-dev pushes coherent verified work on `dev`; a successful `dev` push runs hosted verification/build and deploys Development only after gates pass. The worker-branch merge flow below is historical.

Historical text:

Integration is a separate explicit coordinator Turn on dev:

accepted dev
→ worker task branches
→ coordinator reviews one exact worker SHA at a time
→ merge accepted work to dev
→ hosted verify/build
→ deploy same accepted artifact to Development
→ live acceptance

Production promotion is a separate explicit main Turn.

### 1.4 Resource rule for parallel work — HISTORICAL

> The no-deployment-per-branch rule still holds, but current workflow uses direct-to-dev and preserves existing feature branches/worktrees without new per-task branches. `workflow_dispatch` scope names below are historical; current scopes are documented in `.github/workflows/verify.yml` and `CLAUDE.md`.

Do not run one permanent Vitreum deployment per branch.

Worker correctness uses the existing GitHub-hosted Verify Vitreum workflow on the worker branch/ref.

Current workflow_dispatch scopes:

- backend
- frontend
- product
- zernio
- community
- full

Worker branch pushes do not trigger the shared dev/main push pipeline. A worker dispatches only the smallest invalidated hosted verification scope during iteration.

For manual UI review only:

1. worker may start one temporary Runner-local app process in its own Workspace;
2. Developer get_preview exposes that live localhost app through a temporary public preview URL;
3. owner/model inspects it;
4. managed process is stopped immediately after review;
5. no permanent service, DNS, systemd unit, database clone or deployment environment is created per branch.

For static HTML/report artifacts, get_preview(path) can publish the file directly without a separate hosting stack.

This is the default parallel-preview architecture because it consumes resources only while a review is actively needed.

---

## 2. Current Phase-1 implementation checkpoint — HISTORICAL (2026-12-09)

> Superseded as a current-state source. As of 2026-12-19 the deployed Development baseline is `dev` @ `f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0`; current operational state is in `HANDOFF_CURRENT.md`, task/status authority is live Shrimp, and the verified onboarding map is `VITREUM_PRODUCT_ONBOARDING.md`. Historical text below is retained for provenance only.

Current live task authority remains the P1-02 Advanced foundation lane.

Important current facts:

- official Instagram connection uses Zernio;
- Instagram Coaching uses a separate Vitreum Browser plane;
- current P1-02.11 is the active live-view authentication task;
- P1-02.12 has current accepted evidence per latest authority;
- P1-02.13 cross-host durable profile restore remains a separate pending gate;
- later account-read/write/calibration gates remain evidence-gated;
- P1-02 must continue independently of the new future-domain research branches.

The new parallel work created from this baseline must avoid changing the same Advanced-auth/runtime source while P1-02.11 is active unless an explicit integration decision is made.

---

# PART I — PRODUCT MODEL

## 3. Product thesis

Vitreum is a commercial Instagram/social operating system for customer businesses.

It is not:

- only a scheduler;
- only a DM bot;
- only a content generator;
- only a growth bot;
- a bag of independent AI agents;
- an engagement-volume bot.

North-star loop:

~~~text
Business intent / Business Truth
        ↓
Observe account + audience + market + conversations + assets + outcomes
        ↓
Diagnose bottleneck / opportunity
        ↓
Form evidence-backed hypothesis
        ↓
Produce scoped proposed work
        ↓
Authorize
        ↓
Execute through deterministic product boundaries
        ↓
Measure platform + conversion + business outcomes
        ↓
Learn / stop / revise / scale
        ↺
~~~

Business outcomes can include:

- qualified audience;
- meaningful conversations;
- qualified leads;
- consultation requests;
- bookings;
- orders/sales/revenue;
- repeat business;
- website conversion;
- customer-specific manually recorded outcomes.

Reach, views, likes, saves, shares, comments and follows are intermediate evidence, not automatically the product objective.

---

## 4. Customer-facing product composition

CURRENT PRODUCT DECISION:

Vitreum has three coordinated customer-facing product areas.

### 4.1 Admin Core — required

Admin operates the customer relationship/social presence.

Responsibilities include:

- official social account lifecycle;
- inbound DM/comment/event handling;
- tenant/account routing;
- durable conversation state;
- Business Knowledge retrieval;
- grounded reply-or-escalate behavior;
- owner/human escalation;
- booking/commerce boundary where configured;
- deterministic authorized social writes;
- publishing/measurement hooks;
- audit and recovery.

Admin is not:

- the universal Vitreum coordinator;
- a single LLM;
- the source of permanent strategy;
- the source of Business Truth.

Admin must work when Coach and Content are disabled.

### 4.2 Growth Coach — optional

Coach is an evidence-driven strategist / experiment manager.

It should be able to:

- understand the business goal, offer, capacity and exclusions;
- understand niche, audience, geography and language;
- analyze own-account performance;
- observe current niche/trend/community evidence;
- diagnose the current bottleneck;
- form a hypothesis;
- choose a justified intervention;
- recommend content, community, profile, offer, CTA, conversation, collaboration or other work;
- identify timing where evidence supports it;
- emit evidence/provenance;
- define success/review/stop conditions;
- learn from measured outcomes.

Coach does not own external credentials or execute Instagram writes.

### 4.3 Content Studio — optional

Content turns briefs/assets into publishable creative packages.

Inputs may be:

- no customer media;
- raw video;
- photos;
- audio/voice;
- previous assets/posts;
- stock/licensed assets;
- AI-generated media;
- creator/partner assets;
- any hybrid.

Outputs may be:

- Reel/video;
- Story/Story sequence;
- static image;
- carousel;
- caption/copy package;
- infographic/design;
- creator/UGC collaboration brief;
- CaptureBrief / shot list;
- no content when another intervention is better.

Content can be invoked directly by the customer and must not require Coach.

### 4.4 Valid product configurations

Current product hypothesis:

| Configuration | Admin | Coach | Content |
|---|---:|---:|---:|
| Admin Core | required | off | off |
| Admin + Coach | required | on | off |
| Admin + Content | required | off | on |
| Full Growth | required | on | on |

This is a product operating model, not a microservice topology or final commercial packaging.

---

## 5. Internal bounded contexts / ownership seams

The customer-facing three-module model is not the source-ownership model.

Important semantic ownership areas:

1. Customer / Business Control Plane
2. Business Knowledge / Knowledge Studio
3. Conversation & Relationship Engine
4. Booking / Commerce Operations
5. Coach / Strategy
6. Plan Compiler / Orchestrator
7. Admin / Social Execution
8. Community Growth / Outbound Decision
9. Content System
10. Human / Owner Escalation
11. Measure / Attribution
12. AI Runtime / Model Gateway

Shared product substrate also includes:

- identity/tenancy;
- permissions/authorization;
- policy/approval;
- audit;
- event/action identities;
- cost/usage accounting;
- data governance;
- asset lifecycle when assets exist.

---

## 6. Critical information-authority separation

Do not collapse these layers:

1. Business Knowledge
   - services
   - prices
   - policies
   - facts
   - constraints
   - baseline tone
   - owner-approved rules

2. Growth Strategy / Experiment
   - hypothesis
   - goals
   - target segment
   - campaign priority
   - evidence
   - review/stop logic

3. Scoped Operational Directive
   - temporary/context-specific instruction
   - campaign CTA
   - target/action recommendation
   - approved response emphasis

4. Conversation State
   - what one end customer said/did
   - pending data
   - waiting states
   - current thread state

5. Action Authorization
   - whether Vitreum may actually send/publish/book/follow/comment/etc.

6. Asset / Content State

7. Outcome / Measurement Truth

Coach may propose layers 2 and 3. It must not silently overwrite layer 1.

---

## 7. Semantic cross-domain contracts

Names are provisional until accepted, but the ownership direction is current.

### Admin → Coach

Normalized evidence:

- conversation outcomes;
- recurring objections;
- qualified leads;
- booking/business outcomes;
- execution feasibility.

Raw private conversations are not automatically global Coach evidence.

### Coach → Admin

Approved/scoped directives such as:

- CampaignDirective;
- ResponsePolicyProposal;
- ActionPlan;
- target/CTA intent.

Never hidden prompt mutation of permanent Admin truth.

### Coach → Content

Typed ContentBrief:

- objective;
- audience;
- hypothesis;
- format options;
- CTA;
- evidence;
- constraints;
- source requirements;
- measurement intent.

### Content → Admin

PublishableContentPackage:

- asset(s);
- caption/copy;
- format;
- provenance/rights;
- QC result;
- approval state;
- scheduling hints.

### Content → Coach

- stable content identity;
- production result/status;
- cost;
- later outcome linkage.

### Measure → Coach

Normalized OutcomeEvidence with lineage and provenance.

---

# PART II — AI / DETERMINISTIC EXECUTION BOUNDARY

## 8. Binding Phase-1 AI tool boundary

CURRENT PRODUCT/SECURITY DECISION from GAP-020:

AI/model layers may:

- classify;
- interpret evidence;
- rank;
- reason;
- plan;
- draft language/content;
- emit typed proposed directives.

AI/model layers do not own:

- authentication;
- provider/session credentials;
- tenant authorization;
- capability routing;
- idempotency;
- scheduling;
- cooldown/rate guards;
- retries/backoff;
- challenge/restriction handling;
- durable state transitions;
- external action dispatch.

Every external write is executed by a deterministic application service/adapter from an authorized typed command.

### Community actions

- LIKE: no AI needed at execution time.
- FOLLOW: no AI needed at execution time.
- COMMENT: AI may draft exact text upstream, but executor posts exact approved text and must not improvise/rewrite it.
- Login/session/challenge/recovery: deterministic state-machine behavior, not agent improvisation.

This directly governs the owner’s requirement that post-login Advanced automation be script/application execution rather than an AI “driving” the account.

---

## 9. Naturalness vs deception

The product goal is not to “hide a bot” through anti-detect/evasion.

Account-safety architecture:

- ordinary Chromium-compatible behavior;
- durable customer profile continuity;
- exact account verification;
- exact route/profile verification;
- stable normal session state;
- deterministic UI/action semantics;
- conservative pacing based on measured evidence;
- stop/pause on challenge/restriction/ambiguity;
- no repeated fresh-login loops;
- no silent route rotation during a challenge;
- no CAPTCHA bypass;
- no stealth/anti-detect/fingerprint randomization as a default;
- no arbitrary folklore quotas;
- contextual value and business rationale before Community actions;
- read-back/audit where feasible.

“Natural” means respecting normal product/browser interaction and customer-specific context, not fabricating human randomness or evading platform controls.

Zero-ban / zero-restriction guarantees are invalid.

---

# PART III — OFFICIAL SOCIAL VS ADVANCED

## 10. Official social plane

CURRENT TECHNICAL DECISION:

Zernio is the official social transport/control provider.

Use the official plane for supported:

- account connect/reconnect/disconnect/health;
- signed events/webhooks;
- DM/inbox/history/reply;
- comments/moderation;
- publishing/scheduling/Story;
- analytics/insights;
- provider health/rate/delivery evidence;
- supported engagement actions.

Vitreum owns:

- Business Truth;
- RAG;
- conversation state;
- strategy;
- policy;
- authorization;
- action intent;
- audit;
- business attribution.

Do not move Vitreum intelligence into Zernio Workflows simply because the provider exposes workflow primitives.

---

## 11. Vitreum Browser plane

CURRENT TECHNICAL DECISION:

- dedicated Vitreum Browser;
- normal Chromium-compatible runtime;
- one logical active runtime slot in Phase 1;
- one durable profile per customer;
- inactive profiles are stored artifacts, not running browser processes;
- runtime binary is replaceable behind RuntimeBackend;
- route/network binding is separate from profile identity;
- route applies only to the active Vitreum Browser login, not the host;
- no anti-detect/fingerprint spoofing/randomization.

Customer flow:

1. official Zernio connection;
2. optional separate Instagram login only when Instagram Coaching is enabled;
3. real instagram.com page inside the customer’s durable profile;
4. customer types credentials/OTP/challenge directly into Instagram;
5. Vitreum verifies expected identity;
6. profile persists;
7. routine automation later runs without reopening customer viewer unless real re-auth/recovery is needed.

The customer viewer is login/recovery-only. Normal Advanced execution has no customer-visible projection.

P1-02.13 must still prove durable cross-host restore before that property is claimed production-ready.

---

# PART IV — COACH / TREND / COMMUNITY INTELLIGENCE

## 12. Historical Trend Coach architecture

HISTORICAL EVIDENCE from TREND_COACH_PLAN.md:

~~~text
scheduled systemd monitor
→ one Scout account per monitored language
→ instagrapi private API
→ Explore/Reels/search
→ language filter
→ viral-outlier gate
→ actual MP4 + frames + transcript + caption + on-screen text
→ Qwen3.5-9B ScenarioFingerprint
→ deterministic repeated-pattern grouping
→ TrendRadar history/lifecycle
→ TrendPackage
→ Video Studio / Coach
~~~

Own-account timing used first-party insights + MABWiser LinUCB.

Historical technologies/methods:

- subzeroid/instagrapi
- w-avw/instagram-viral-reels-research-claude-skill
- >=700K views AND >=5x creator followers historical viral gate
- faster-whisper evidence transcription
- Qwen/Qwen3.5-9B
- sansan0/TrendRadar
- flack0x/trendspyg / Google Trends context
- fidelity/mabwiser LinUCB
- systemd timer
- SQLite history
- separate trend-coach-gpu free T4/Colab lifecycle

Historical exclusions included paid trend providers, browser crawling as primary acquisition, TikTok, custom TrendScore and provider fallback mazes.

These exclusions are not permanent product decisions.

---

## 13. Trend/Coach principles worth preserving

- real evidence before recommendation;
- actual Reel understanding, not caption-only inference;
- cheap filtering before expensive deep analysis;
- one viral Reel is not automatically a repeated trend;
- customer business account is not the default public-crawling identity;
- output contains evidence/provenance;
- insufficient evidence is a valid result;
- own-account timing should be customer-specific rather than universal folklore.

---

## 14. Current Coach acquisition re-evaluation

RE-BENCHMARK:

A permanent private Scout is no longer the only plausible acquisition architecture.

Candidate classes:

A. disposable research Scout + instagrapi  
B. hosted public Instagram data API (HikerAPI-style)  
C. managed structured scraping/dataset provider (Bright Data-style)  
D. first-party/official seeds + public-data expansion  
E. hybrid

Historical/current Community research already identifies HikerAPI as a replaceable public-data discovery adapter rather than database truth or write executor.

Future evaluation must measure:

- Persian/English niche discovery;
- related-account discovery;
- search recall;
- freshness;
- Reel/media coverage;
- audio/music identifiers;
- creator metadata;
- public engagement metrics;
- video evidence accessibility;
- operational breakage;
- account/proxy burden;
- commercial/legal terms;
- cost per Coach cycle.

Do not decide based on one provider’s endpoint catalog.

---

## 15. Niche / related-account model

Historical provisional NicheProfile included:

- products/services;
- target audiences;
- geographies;
- languages;
- positioning;
- relevant topics;
- direct peers;
- complementary businesses;
- local hubs;
- creators;
- partners/suppliers;
- customer communities;
- seed accounts;
- exclusions;
- brand-safety rules;
- business goals;
- capacity constraints;
- evidence and owner-confirmed fields.

This is a useful test vocabulary, not a frozen schema.

A relevant account does not have to be a competitor.

For local/service businesses, complementary businesses/local hubs/community accounts may be more strategically valuable than direct peers.

---

## 16. Community discovery/decision separation

Historical test flow:

~~~text
NicheProfile
→ multi-source Discovery
→ Community Index
→ deterministic eligibility/safety gates
→ target relevance
→ fresh opportunity
→ proposed action or NO_ACTION
→ route check
→ CommunityDirective
→ deterministic executor
→ outcome attribution
~~~

Discovery does not execute.

Ranking does not execute.

The customer-account actuator does not reinterpret strategy.

---

## 17. Community Index historical hypothesis

Historical baseline:

- PostgreSQL;
- structured columns;
- JSONB evidence;
- trigram/full-text;
- no dedicated vector DB unless a labeled benchmark proves meaningful gain.

Global reusable public facts can be shared safely when lawful.

Customer-specific relevance/relationship/outcomes/exclusions/private context remain tenant-scoped.

---

## 18. Community safety / ranking principles

Hard gates before ranking include:

- customer/target exclusion;
- risky/irrelevant classification;
- brand-safety failure;
- stale/unverified identity;
- unavailable evidence;
- no valid opportunity;
- customer policy/capacity block;
- no executable route;
- route not qualified;
- challenge/restriction/recovery state;
- cooldown/saturation;
- duplicate/pending action;
- generic/no-value comment;
- follow rationale based only on follow-back/quota.

Target relevance and “act now” opportunity are different variables.

Follower count is metadata, not the target grade.

No global fixed “best engagement time”.

No global fixed daily action quota.

No follow/unfollow farming.

---

## 19. Coach model/runtime re-evaluation

HISTORICAL: Qwen3.5-9B was a specific implementation choice.

OPEN / RE-BENCHMARK (owner direction 2026-12-09, reaffirmed P1-03.3):

Vitreum consumes purchased external AI APIs; local/self-hosted models are out of scope. The worker must compare purchasable external API capability candidates using the same Vitreum strategy corpus; provider/model/reseller, Coach model binding and shared AI Runtime topology remain OPEN/deferred until actual APIs are evaluated.

Prior 2026 re-research identified newer Qwen-family multimodal models and current managed/direct providers as options that invalidate a frozen Qwen3.5 assumption; these are historical candidate observations, not selection authority.

Evaluation must score:

- business diagnosis;
- evidence use;
- unsupported-claim rate;
- niche adaptation;
- Persian quality;
- English quality;
- structured output validity;
- directive specificity;
- measurement/review/stop logic;
- cost;
- latency;
- privacy/production terms.

The final Coach may be one strong model + deterministic orchestration. Multi-agent architecture is not a requirement.

---

## 20. Trend lifecycle / TrendRadar re-evaluation

TrendRadar remains useful as general web/trend context and historical signal.

But do not automatically treat it as the only authority for Instagram-native trend lifecycle.

Future Coach worker should determine which lifecycle claims can be derived from:

- Instagram-native repeated evidence;
- first-party account evidence;
- web/search/news context;
- historical observations.

External trend context is not the same as Instagram-native causal evidence.

---

## 21. Timing / MABWiser re-evaluation

Historical MABWiser LinUCB is a candidate, not a requirement.

Order of evidence:

1. customer’s own historical outcomes by content purpose/type;
2. current first-party follower activity/online evidence when available;
3. business urgency/capacity;
4. controlled exploration.

If evidence is insufficient, return insufficient_account_data.

Bandits/learned timing are justified only when arm-level customer data is sufficient and evaluation proves improvement.

---

# PART V — ADMIN / KNOWLEDGE / CONVERSATION

## 22. Knowledge architecture baseline

Strong historical minimal hypothesis:

~~~text
PostgreSQL
+ structured relational/JSON data
+ PostgreSQL full-text search
+ vector capability (pgvector baseline)
+ object storage for binaries
~~~

Do not collapse all customer knowledge into one vector store.

Knowledge semantics include:

- facts;
- services/products;
- current prices;
- rules/policies;
- procedures;
- examples/exemplars;
- constraints/contraindications;
- tone guidance;
- escalation rules;
- provenance;
- version/effective time;
- approval state;
- tenant ownership.

Operational truth must not come from stale embeddings if a deterministic current source exists.

---

## 23. Retrieval baseline

Historical high-quality retrieval hypothesis:

- structured lookup;
- lexical/full-text;
- semantic retrieval;
- metadata filters;
- tenant filters;
- recency/effective-version filters;
- optional reranking.

Tenant isolation must be enforced before/inside retrieval, not merely in the model prompt.

---

## 24. Current RAG re-evaluation

OPEN/deferred (P1-03.3, 2026-12-19):

PostgreSQL durable structured truth + lexical baseline remain accepted product/security requirements. Dense-index/vector-store topology (including whether pgvector or another store is used), embedding provider/dimension, fusion/rerank and cross-provider fallback are OPEN/deferred until purchased external AI APIs are evaluated; local/self-hosted AI is out of scope. The historical hypothesis below is provenance, not a current selection:

Historical text:

Postgres + full-text + pgvector has aged well and remains the simplest strong baseline.

Prior 2026 re-research also identified:

- current pgvector 1.0 improvements;
- Qdrant dense+sparse/BM25/hybrid as a serious challenger;
- Persian-specific retrieval/embedding research such as MatinaSRoberta;
- need for Persian/mixed-language benchmark rather than English leaderboard selection.

The shared-AI worker must benchmark with Vitreum-shaped tenant corpora:

- current prices;
- old/stale prices;
- services;
- policies;
- FAQ;
- owner examples;
- contradictory docs;
- mixed Persian/English;
- colloquial Persian;
- typos;
- cross-tenant adversarial queries;
- malicious retrieved content.

Measure retrieval separately from answer generation.

---

## 25. Conversation Engine

Conversation state is not model memory.

Durable states may include:

- WAITING_FOR_CUSTOMER;
- WAITING_FOR_IMAGE;
- WAITING_FOR_OWNER;
- WAITING_FOR_BOOKING_CONFIRMATION;
- READY_TO_REPLY;
- ESCALATED;
- COMPLETED.

Must survive:

- restart;
- duplicate social event;
- provider/model failure;
- owner delay;
- recovery/replay.

Admin must be able to operate without Coach.

The Admin worker can build/close this deterministic state/action contract independently of the final chosen model by injecting provider-neutral knowledge/model ports and testing them with fakes.

---

## 26. Human escalation

Required semantics:

~~~text
insufficient knowledge / policy uncertainty
→ durable Owner Question
→ owner/authorized operator response
→ resume original conversation
→ optional KnowledgeChangeProposal
→ explicit approval
→ new knowledge version
~~~

Owner response does not silently become permanent knowledge.

---

## 27. Voice knowledge / Persian ASR re-evaluation

Historical:

- BuzzASR Persian;
- faster-whisper large-v3-turbo;
- WhisperX alignment.

Prior 2026 re-research identified Taraneh-ASR as a new Persian candidate.

Future benchmark must use real Vitreum audio:

- mobile speech;
- slang;
- business vocabulary;
- music/noise;
- multiple speakers;
- Persian-English code-switching;
- punctuation;
- word timing/caption segmentation.

ASR choice can differ between Admin voice-ingestion and Content captioning if workloads differ.

---

## 28. AI Runtime / Model Gateway

OPEN/deferred (owner direction 2026-12-09; P1-03.3 reconciliation 2026-12-19):

Product requirement: preserve a narrow provider-neutral AI capability contract with typed request/result/trace/usage/failure semantics and evaluation. Do not build a generic agent platform.

Owner procurement/architecture direction:
- Vitreum consumes **purchased external AI APIs** (potentially Plati.Market, another marketplace/reseller, or direct provider);
- local/self-hosted AI is out of scope;
- provider/model/reseller, AI Runtime topology (in-process/separate service/other), vector-store topology, embedding provider/dimension, and cross-provider fallback architecture are **OPEN/deferred** until actual purchasable APIs are evaluated;
- active authority: `research/p1-03-1-ai-knowledge/AI_CAPABILITY_REQUIREMENTS.md` and `ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md` (P1-03.1 SHA `7b2af66dd32153e4943d40bfa6bb1b92887adcf1`);
- deterministic AI boundaries and Knowledge/RAG safety invariants remain mandatory; historical local-Qwen/topology selections are not authority.

Workload classes differ:

- fast classification/routing;
- live Persian conversation;
- structured/tool reasoning;
- embeddings;
- reranking;
- vision;
- ASR;
- multimodal strategy;
- video/media generation.

Each capability must meet accepted quality, privacy, latency and reliability requirements through a replaceable external API provider.

Model/provider conversation state is never authoritative product memory.

---

## 29. Evaluation before model selection

Binding process:

~~~text
Vitreum golden corpus / workload
→ expected behavior + metrics
→ candidate models/providers/tools
→ repeatable evaluation
→ quality + latency + cost + failure behavior
→ selection / ADR
~~~

Prior 2026 research identified Promptfoo as a serious candidate for:

- multi-provider evaluation;
- RAG relevance/faithfulness;
- prompt injection;
- indirect injection;
- RAG poisoning/exfiltration;
- RBAC/tenant tests;
- PII leakage;
- CI regression.

Langfuse/self-hosted observability is not automatically required; current self-host infrastructure is comparatively heavy for a 10-customer Phase 1. Prove observability need first.

---

# PART VI — CONTENT / MEDIA

## 30. Historical Video Studio technology inventory

Historical technology decisions/candidates included:

| Capability | Historical backend |
|---|---|
| exact media/timebase | FFmpeg / ffprobe |
| shot/cut structure | TransNetV2 |
| semantic retrieval | SigLIP2 SO400M/16-384 |
| face evidence | YuNet |
| repeated-take quality | DOVER full |
| Persian ASR | BuzzASR |
| multilingual ASR | faster-whisper |
| word alignment | WhisperX |
| music structure | all-in-one-infer |
| editorial multimodal reasoning | Qwen3.5-9B |
| temporal grounding | TimeLens2-4B |
| subject tracking/mask | SAM2 |
| restoration/upscale | NAFNet + Real-ESRGAN |
| interpolation | Practical-RIFE |
| dialogue denoise | DeepFilterNet |
| stem separation | Demucs |
| voice conversion | Seed-VC |
| generative edit | VACE 1.3B |
| canonical timeline/editor | SynthCut |
| optional social finishing | CapCut MCP ecosystem |
| professional finishing candidate | DaVinci Resolve |
| alternatives researched | Premiere / After Effects / Final Cut |
| historical neural compute | Google Colab Free T4 |
| large-source transport | local Source Gateway + Colab reverse-forward |

These are historical technology choices, not permanent requirements.

---

## 31. Content methodology worth preserving

Strong methodology:

~~~text
requested outcome
→ coarse evidence-needs plan
→ inspect only evidence actually required
→ refine the same plan from observed footage
→ editorial actions
→ rough cut
→ critique
→ targeted correction only
→ final deterministic QC/export
~~~

Important rules:

- one evolving plan, not three permanent planner/editor/critic agents;
- capability-first, tool-second;
- installed tool does not imply selected tool;
- specialist only when a downstream consumer needs its evidence;
- preserve useful alternatives until evidence justifies choosing;
- no arbitrary global FPS/top-N/cut cadence/effect cadence;
- one canonical editorial state/timeline;
- source PTS/provenance remain authoritative;
- rerun only invalidated DAG branches after a local correction.

These principles survive even if every model/provider changes.

---

## 32. Historical SynthCut / NLE decision

Historical architecture selected SynthCut as the canonical writable timeline because of headless/agent-oriented editing, deterministic timeline control and OTIO export.

CapCut was kept optional because of:

- proprietary draft mutation;
- no stable official automation API for the chosen path;
- local desktop dependency;
- paid/credit AI features;
- second writable timeline risk.

Resolve was considered an optional professional finishing environment.

Premiere/After Effects/Final Cut were researched but not justified as mandatory runtime dependencies.

These choices must now compete with current managed/hybrid options.

---

## 33. Content build-vs-buy-vs-hybrid re-evaluation

The correct 2026 question is not “which self-hosted models do we run?”

Benchmark at least:

### A. Self-managed

Vitreum intelligence
→ deterministic edit plan
→ selected specialists
→ SynthCut/FFmpeg or successor
→ serverless/dedicated GPU
→ QC

### B. Hybrid intelligence + managed renderer

Vitreum chooses exact edit decisions
→ managed rendering API executes timeline
→ Vitreum QC

Shotstack-style cloud rendering is a concrete benchmark category from prior re-research.

### C. Managed short-form candidate generation

Long source
→ Klap-style service proposes candidate shorts
→ Vitreum evaluates against brief/evidence
→ accept/modify/reject
→ canonical final package

Managed generation does not become editorial authority automatically.

Measure:

- output quality;
- editability;
- deterministic repeatability;
- cost/job;
- time;
- failure/retry behavior;
- data/privacy;
- integration complexity;
- provenance;
- vendor lock-in.

---

## 34. Compute re-evaluation

Historical “Colab Free is sole production compute” is no longer a defensible production assumption.

Colab remains useful for:

- research;
- development;
- experiments;
- interruptible benchmarks.

Production heavy compute must benchmark legitimate production-capable options such as:

- serverless GPU (Runpod-style);
- serverless containers/GPU (Modal-style);
- managed model APIs;
- pooled/dedicated GPU only if measured utilization justifies it.

Do not keep an idle GPU per customer.

---

## 35. Large media ingest

Historical candidates:

A. direct resumable browser upload to object storage  
B. local read-only Source Gateway / range reads  
C. cloud-source import when justified  
D. hybrid

Current baseline:

Direct resumable object-storage upload is the default benchmark for ordinary customer UX.

Candidate protocols/storage:

- S3 multipart;
- Cloudflare R2 multipart/presigned/temporary credentials;
- tus.

Application/control API must not proxy multi-GB payloads through application memory.

Local Source Gateway remains a candidate for extremely large/privacy-sensitive libraries, not the automatic default customer path.

---

## 36. Asset lifecycle

Distinguish:

- original source;
- analysis proxy/derivative;
- transcript/index/shot evidence;
- editable project/timeline;
- generated/derived asset;
- approved final asset;
- published platform identity;
- provenance;
- rights/license/likeness/music/partner consent;
- retention/archive/delete/revocation.

Storage technology does not define rights/retention policy.

---

## 37. Phase-1 Content scope

Content does not need full CapCut/Premiere feature parity.

It does need a credible professional path:

~~~text
customer media/brief
→ reliable ingest
→ understand/select source
→ edit/assemble
→ captions/audio/basic professional finishing as needed
→ QC
→ customer approval
→ Reel or Story publishable package
~~~

Also support direct customer use when Coach is off.

The Phase-1 worker must determine the smallest high-quality technology stack that achieves this without a toy output standard.

---

# PART VII — MEASURE / ORCHESTRATION / DURABLE WORK

## 38. Measurement / attribution

Vitreum must link:

~~~text
strategy/hypothesis
→ directive/content brief
→ content/action/publish
→ platform identity
→ social metrics
→ conversation/lead
→ booking/sale/manual business outcome
~~~

Provider metrics answer “what happened on Instagram”.

Vitreum must answer “which plan/content/action/customer hypothesis is this result associated with?”

Do not claim causal certainty from a single correlation.

Measurement contract can be designed before every domain is implemented, but end-to-end acceptance waits for real Admin/Content/Coach identities.

---

## 39. Orchestration

Historical principle:

Start with existing typed DAG/job/outbox discipline before adding heavy infrastructure.

Still valid.

But prior 2026 re-research identified Temporal Standalone Activities as a serious current benchmark candidate for durable jobs:

- delayed publish;
- owner waits;
- media processing;
- periodic Coach work;
- restart recovery;
- retries;
- later measurement collection.

Benchmark:

A. PostgreSQL + outbox + typed jobs/scheduler  
B. Temporal Standalone Activities  
C. full Temporal Workflow only where a real multi-step durable wait/recovery flow needs it.

Do not introduce Kafka/message-bus infrastructure without measured need.

---

# PART VIII — CURRENT PARALLEL WORK DECOMPOSITION

> **HISTORICAL / SUPERSEDED (2026-12-18 direct-to-dev; 2026-12-19 Stage 1):** The worker-branch/parallel-lane model below is preserved as provenance. Current branch/delivery policy is direct-to-dev in `CLAUDE.md`, `.claude/rules/workflow.md`, and `VITREUM_ENVIRONMENTS_AND_BRANCHING_2026-12-03.md`; task/dependency/acceptance authority is live Shrimp. Do not use this section to create task branches or parallel trackers.

## 40. Why the old task graph must change

The old future sequence was effectively:

P1-03 → P1-04 → P1-05 → P1-06 → P1-07 → P1-08 → P1-09

This serialized independent research/product work.

It conflicts with the product operating model:

- Content does not require Admin.
- Coach research does not require Content.
- AI/RAG evaluation does not require Vitreum Browser completion.
- Admin deterministic conversation design can proceed while model selection is still being evaluated.
- Measurement contract design can begin before full Content implementation.

The new task graph should preserve only true integration dependencies.

### 40.1 Research-first three-gate model

Parallelism does **not** mean four workers are allowed to finalize four incompatible products. Phase-1 work now uses three explicit gates:

**Gate A — independent research / benchmark / decision packet**

Each branch-owning worker first re-researches its domain from current evidence, benchmarks historical vs current options, studies a small set of directly relevant successful products/providers, quantifies cost/quality/operations, and produces an owner-facing decision packet plus **proposed** typed contracts. Product implementation is out of scope at this gate except benchmark/eval fixtures or disposable prototypes needed to produce evidence.

A worker may finalize facts and decisions that are wholly inside its semantic boundary. It may **not** unilaterally freeze a cross-domain interface, shared AI task taxonomy, orchestration contract or another domain's required output.

**Gate B — owner/coordinator technology + contract freeze**

After lanes A-D finish, coordinating task **P1-03.2** compares their outputs side-by-side, surfaces real owner choices, resolves conflicting assumptions, and freezes the minimum end-to-end wiring needed for Phase 1. It owns reconciliation, not a new implementation platform.

At minimum it must reconcile:

- domain ownership and source-of-truth boundaries;
- shared AI task request/result semantics and model-routing requirements;
- Knowledge/Conversation requirements from Admin;
- Coach ProposedDirective/GrowthPlan requirements;
- ContentBrief/PublishPackage requirements;
- AuthorizedAdvancedActionCommand compatibility with the existing Advanced actuator contract;
- OutcomeEvidence / correlation identities needed by measurement;
- which decisions are accepted vs deliberately still OPEN.

No generic event bus, workflow platform, microservice split or agent framework is implied by this gate. A document/ADR + accepted typed contracts are sufficient.

**Gate-B result — 2026-12-09; AI portions amended 2026-12-19 (P1-03.3):** P1-03.2 reconciliation is recorded in `VITREUM_PHASE1_GATE_B_DECISION_PACKET_2026-12-09.md`. That packet remains the Phase-1 shared technology/semantic-contract freeze for Gate-C implementation, with AI procurement/architecture portions superseded by owner direction: authoritative AI/Knowledge Gate-A SHA `7b2af66dd32153e4943d40bfa6bb1b92887adcf1`, purchased external AI APIs only, local/self-hosted out of scope, and provider/model/reseller/AI Runtime topology/vector-store topology/embedding provider-dimension/cross-provider fallback OPEN/deferred. Preserved: PostgreSQL durable Knowledge authority and lexical baseline, provider-neutral typed AI contracts, proposal/authorization separation, deterministic authority boundaries, shared correlation/lineage rules, and reconciled Admin/Coach/Content/Advanced/Measure semantics. Vendor/privacy/procurement choices explicitly marked OPEN in that packet are not silently delegated to implementation workers.

**Gate C — implementation against frozen contracts**

Only after Gate B acceptance do P1-03/P1-04/P1-05/P1-06/P1-07 implement the accepted technology choices and shared wiring. If a later benchmark disproves a frozen choice, reopen it explicitly; do not let a worker silently drift the interface.

---

## 41. Coordinator-owned lane — P1-02 Advanced foundation

Do not create another competing worker on active Advanced auth source now.

Coordinator/dev continues the current P1-02 critical path:

- P1-02.11 live-view auth;
- P1-02.13 durable profile/cross-host restore;
- P1-02.14 exact-account read-only qualification after both auth + portability are accepted;
- **P1-02.14A — deterministic Instagram Coaching actuator**: reusable post-login execution service for unsupported LIKE/FOLLOW/COMMENT actions; it consumes only already-authorized typed commands, never Coach/model prose, and performs exact account/profile/route verification, deterministic execution, semantic read-back, idempotency/correlation/audit, profile checkpoint and fail-closed challenge/restriction handling;
- P1-02.15 one fresh-owner-authorized live write benchmark validates that actuator;
- P1-02.16 five-customer calibration measures its operating envelope;
- P1-02.17 accepts/promotes the operational foundation.

The integration contract is:

~~~text
Coach / Community proposal
→ deterministic product policy + tenant approval/authorization
→ AuthorizedAdvancedActionCommand
→ P1-02.14A Advanced actuator
→ existing one-slot Vitreum Browser + durable customer profile + session route
→ exact action
→ semantic read-back / typed result / audit
→ measurement
~~~

LIKE/FOLLOW use no model at execution time. COMMENT posts exact approved text without rewriting. Normal execution has no customer viewer; the viewer is only for first auth or genuine re-auth/recovery. The actuator does not reinterpret strategy and does not implement anti-detect/evasion or artificial human-randomization.

---

## 42. Worker lane A — Shared AI / Knowledge / Evaluation closure

Scope:

- GAP-001 Knowledge/RAG;
- GAP-013 Model Gateway;
- GAP-015 live Admin model;
- shared part of GAP-016/017 model routing;
- GAP-018 evaluation;
- GAP-019 provider failure;
- GAP-021 prompt injection;
- GAP-022 tenant isolation;
- Persian ASR/embedding/retrieval evidence where shared.

Deliverables:

- Vitreum golden eval corpus/harness;
- RAG benchmark;
- provider/model benchmark;
- shared AI capability/task taxonomy requirements;
- **proposed** narrow Model Gateway contract for Gate B reconciliation;
- failure/fallback semantics;
- security/adversarial tests;
- owner-facing option matrix with quality/cost/privacy/operations tradeoffs;
- ADR candidates;
- cost/latency data.

Gate A may implement eval/benchmark fixtures and disposable comparison harnesses. It must not ship the final shared AI runtime/provider wiring before P1-03.2 reconciles Admin/Coach/Content requirements.

Non-goals:

- final Admin conversation product;
- final Coach behavior;
- final Content editor;
- external Instagram writes.

This lane can run immediately and independently of P1-02.

---

## 43. Worker lane B — Admin Conversation / Escalation contract and deterministic core

Scope:

- GAP-004 Conversation Engine;
- GAP-006 escalation;
- GAP-026 knowledge governance semantics;
- GAP-032 Admin readiness;
- GAP-033 confidence/escalation;
- minimum booking boundary semantics;
- existing official Zernio event/action spine.

Gate A for Admin is **research/product-contract closure**, not production implementation. The worker must study real small-business conversation workflows and a bounded set of successful adjacent products, then determine what Vitreum actually needs before coding the final Conversation Engine.

It must cover at least:

- representative customer businesses such as permanent-makeup/beauty services, local services and product commerce;
- how owners enter/update Business Knowledge by text, structured fields and voice;
- how conflicting, stale, ambiguous or superseded owner instructions are detected and reconciled before becoming answerable truth;
- what belongs in deterministic structured truth versus retrieval/RAG versus examples/style guidance;
- answer / ask-follow-up / escalate / booking-boundary behavior;
- owner correction and KnowledgeChangeProposal lifecycle;
- restart/replay/idempotency requirements;
- latency/cost expectations for real DM volume;
- 3–5 directly relevant successful product patterns (for example current support/DM automation products), without turning competitor feature lists into requirements.

Deliverables:

- Admin customer-journey/problem evidence;
- knowledge-ingestion and contradiction-resolution requirements;
- voice-knowledge requirements and benchmark cases;
- durable conversation-state **proposal**;
- reply-or-escalate **proposed** contract;
- owner question/resume and knowledge-change **proposed** contracts;
- requirements the shared AI/RAG lane must satisfy;
- owner-facing build/buy/hybrid option matrix with cost/quality/operations tradeoffs;
- benchmark/eval fixtures or disposable prototypes where needed for evidence.

The worker must not ship the final Conversation Engine, freeze shared KnowledgeQuery/ModelDecision APIs, or bind a production model/RAG stack before P1-03.2. Final Admin implementation belongs to P1-04 after Gate B.

Non-goals:

- Coach strategy;
- Content;
- Advanced Community browser writes.

---

## 44. Worker lane C — Growth Coach / Trend / Niche / Community intelligence closure

Scope:

- FOUNDATION-GAP-001;
- GAP-007 Growth Plan contract research;
- GAP-009 discovery/strategy side only;
- GAP-010 niche model;
- GAP-016 Coach model;
- GAP-037 anti-spam/relationship policy;
- public evidence acquisition;
- timing/effectiveness hypotheses;
- CommunityDirective or successor contract.

Gate A for Coach is research/decision closure. It must compare the main architectural routes rather than assuming the historical Scout/private-API stack is still best:

- official/first-party data and insights where sufficient;
- hosted Instagram/public-data APIs;
- managed dataset/scraping providers;
- disposable research Scout/browser approaches where justified;
- the existing Vitreum Browser only where its product role and account-safety boundary make it a legitimate research option;
- hybrid acquisition architectures.

It should study a bounded set of successful adjacent products/patterns (social listening/strategy, Instagram automation and content intelligence), but only to extract transferable workflows—not to copy feature breadth.

Deliverables:

- current 2026 acquisition/provider benchmark with real price/coverage/operational evidence;
- self-managed vs managed vs hybrid decision matrix;
- niche/related-page discovery benchmark;
- evidence taxonomy and definition of what counts as a trend/opportunity;
- Coach golden strategy cases;
- model/runtime benchmark and requirements for the shared AI Runtime;
- **proposed** GrowthPlan / ProposedDirective / CommunityDirective semantics for Gate B;
- community target/opportunity evaluation;
- timing/effectiveness evidence and insufficient-data behavior;
- owner-facing recommended options, tradeoffs and explicit decisions required;
- ADR candidates and cost per representative Coach cycle.

The worker may build research adapters, fixtures or disposable benchmark prototypes. It must not freeze the final cross-domain directive schema, implement final orchestration, create its own permanent AI/provider stack, or perform live customer-account writes before P1-03.2. Execution remains deterministic and owned by P1-02/Advanced integration.

---

## 45. Worker lane D — Content Studio / Media / Production closure

Scope:

- GAP-011 large media ingest;
- GAP-012 asset library;
- GAP-017 Content stack;
- GAP-031 content rights/provenance aspects;
- GAP-036 approval;
- historical Video Studio substrate re-evaluation;
- ASR/media understanding/edit/render/GPU;
- Story/Reel Phase-1 product boundary.

Gate A for Content is research/benchmark/decision closure. It must compare the strongest current 2026 routes rather than assume the historical self-hosted Video Studio remains optimal:

- self-managed editing/intelligence/rendering;
- managed render APIs;
- managed candidate-generation/clipping APIs;
- professional NLE/finishing integrations where automation is credible;
- hybrid architectures that preserve Vitreum editorial authority while outsourcing expensive commodity work.

Study a bounded set of successful adjacent products/tools to understand professional UX and output quality, but benchmark them on Vitreum jobs rather than copying their feature lists.

Deliverables:

- Golden Content benchmark;
- self-managed vs managed vs hybrid comparison using the same jobs;
- current provider/tool/API matrix with price, limits, rights/privacy and operational burden;
- ingest/storage benchmark;
- compute benchmark;
- Persian ASR/caption benchmark;
- editor/timeline/rendering decision options;
- **proposed** ContentBrief / asset / provenance / approval / PublishPackage semantics for Gate B;
- Phase-1 Reel/Story quality bar and cost per representative job;
- owner-facing decisions required, recommended options and rejected alternatives;
- benchmark fixtures or disposable prototypes needed to prove quality/latency/cost.

The worker must not ship the final Content product, freeze cross-domain ContentBrief/PublishPackage contracts, create a permanent production GPU/render stack, or bind shared AI infrastructure before P1-03.2. Final Content implementation belongs to P1-05 after Gate B.

Non-goals:

- Coach strategy;
- Admin conversation;
- shared dev deployment.

---

## 46. Later shared integration lane — Measurement / orchestration

Do not assign as a start-now independent code worker until the domain contract outputs are available.

Parallel research may continue, but integration is clearer after lanes A-D publish accepted contracts.

P1-06 should own:

- stable lineage identities;
- outcome model;
- provider vs Vitreum metrics;
- correction/eval feedback;
- missing/late evidence behavior.

Orchestration finalization consumes:

- Coach plan/directive contract;
- Content brief/package contract;
- Admin command/state contract;
- Advanced execution command contract.

---

## 47. Production readiness / final pilot

P1-08 remains a downstream hardening/integration gate.

P1-09 remains final multi-tenant Phase-1 release acceptance.

These tasks should not be weakened merely to gain parallelism.

---

# PART IX — BRANCH REVIEW / PREVIEW / TEST MODEL

## 48. Worker code verification

During iteration:

1. worker changes only its branch/workspace;
2. cheap local sanitation only;
3. publish worker branch when hosted verification is needed;
4. dispatch the smallest matching verify.yml scope on that exact branch ref;
5. inspect failure evidence;
6. patch only the failure cause;
7. rerun only invalidated scope;
8. when worker result is ready, publish exact HEAD SHA and verification evidence.

No branch deployment is required.

## 49. UI/manual preview

Only when the work has visual/runtime behavior that cannot be judged from hosted tests:

- run a temporary local app inside that branch Workspace;
- bind to an unused localhost port;
- expose with Developer get_preview;
- send the Preview URL to the owner;
- review;
- stop managed process;
- preview disappears when target dies.

Do not create:

- per-branch systemd service;
- per-branch permanent database;
- per-branch reverse proxy route;
- per-branch DNS;
- permanent container stack;
- automatic shared Dev deployment.

If isolated writable state is needed for a temporary preview, use disposable temp state inside the Workspace and remove/stop it after review. Never point a worker preview at shared Development writable state.

## 50. Coordinator integration

Before merge:

- worker Turn must be closed/stopped;
- coordinator records branch HEAD SHA;
- coordinator reviews exact same SHA;
- if branch moved, review again;
- merge accepted branch into current dev one at a time;
- resolve conflicts against current dev explicitly;
- shared Development verify/build/deploy only after integration.

---

# PART X — OPEN QUESTIONS / DO-NOT-FREEZE LIST

## 51. Still open

Do not claim these as final until worker evidence closes them:

- final Admin RAG architecture;
- final vector/lexical/reranker stack; dense/vector-store topology and embedding provider/dimension;
- final Admin live model/provider and cross-provider fallback architecture;
- AI Runtime topology (in-process vs separate service vs other) and Model Gateway implementation;
- final Persian ASR;
- final eval platform;
- final Coach model;
- final trend/public acquisition route;
- final trend definition/lifecycle;
- final NicheProfile schema;
- final Community action taxonomy;
- final ranking model;
- final numeric cooldown/action safety ceilings;
- final customer-specific timing learner;
- final Growth Plan schema;
- final Content editor/timeline runtime;
- final managed-vs-self-hosted Content split;
- final GPU provider;
- final media ingest/storage provider;
- final asset retention;
- Postgres jobs vs Temporal;
- final attribution schema;
- final approval defaults;
- final packaging/pricing;
- final SLOs.

---

# PART XI — SOURCE / RESEARCH REGISTER

## 52. Repository product/architecture sources

- VITREUM_PROJECT_REFERENCE.md
- HANDOFF_CURRENT.md
- VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md
- VITREUM_WHOLE_PRODUCT_OPERATING_CONCEPT_RESEARCH.md
- VITREUM_PRODUCT_GAP_REGISTER.md
- VITREUM_PHASE1_FIRST_RELEASE_ROADMAP_2026-12-02.md
- VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md

## 53. Coach / Community sources

- TREND_COACH_PLAN.md
- VITREUM_PHASE1F_COMMUNITY_COACH_SPEC_2026-11-20.md
- VITREUM_COMMUNITY_RANKING_EVAL_V1.json
- current Meta/Instagram Best Practices and API references listed in those documents
- instagrapi upstream
- HikerAPI public-data research
- managed public-data/scraping candidates from the 2026 re-baseline

## 54. Content sources

- PLAN.md
- RESEARCH.md
- EDITORIAL_TOOLING_AUDIT_FINDINGS.md
- ARCHITECTURE_QUALIFICATION.md
- existing goose-video-studio source/tests/skills
- professional editing research listed in those documents
- current managed-render/short-generation/serverless-GPU candidates from the 2026 re-baseline

## 55. Official / Advanced sources

- ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md
- ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md
- VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md
- docs/architecture/ADR-0001-DEDICATED-VITREUM-BROWSER.md
- VITREUM_ADVANCED_INTERACTIVE_BROWSER_STREAMING_RESEARCH_2026-12-07.md
- current P1-02 Shrimp tasks and hosted/live receipts

---

# PART XII — COORDINATION DECISION

## 56. Immediate parallelization decision

Start four independent worker chats/branches:

1. Shared AI / Knowledge / Evaluation closure
2. Admin Conversation / Escalation deterministic core
3. Growth Coach / Trend / Niche / Community intelligence closure
4. Content Studio / Media / Production closure

Keep Advanced P1-02 on coordinator/dev lane.

Do not create a fifth implementation worker for Measurement/Orchestration yet because the stable domain identities/contracts are the useful dependency input. Research can continue, but code integration should wait for the four worker outputs.

This is the best current balance between:

- real parallelism;
- low merge-conflict probability;
- semantic ownership;
- production quality;
- avoiding premature cross-domain APIs;
- avoiding duplicate infrastructure;
- keeping active Advanced auth work isolated.

## 57. Completion rule for these workers

The four current workers are **Gate-A research/decision workers**. Their completion target is not product implementation.

Each should progress through:

- deep current research;
- representative Vitreum benchmark/eval cases;
- historical-vs-current option comparison;
- bounded competitor/product-pattern study;
- cost/quality/privacy/operations matrix;
- owner-facing decision packet;
- proposed domain contracts and explicit requirements on other domains;
- ADR candidates;
- benchmark fixtures, research adapters or disposable prototypes only where necessary to create evidence.

They must stop before shipping final product behavior, final cross-domain APIs, final shared AI/provider wiring, final orchestration or shared deployment.

P1-03.2 then reconciles all four outputs, records owner choices and freezes the minimum compatible wiring. Only afterward do the implementation epics consume those accepted contracts.

---

## 58. Final principle

The objective is not to maximize the number of parallel branches.

The objective is to maximize independent useful progress while keeping one coherent product.

Parallelism is valid only when:

- semantic authority is clear;
- source ownership is bounded;
- dependencies are explicit;
- workers cannot silently redefine shared contracts;
- no branch deploys shared Development;
- integration remains an explicit coordinator responsibility;
- evidence, not historical familiarity, determines technology closure.
