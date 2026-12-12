# CURRENT R9B CONTINUATION CHECKPOINT — 2026-12-12

> This is the current continuation authority for Growth Coach. Older checkpoints/historical handoff below are preserved for provenance. If they conflict, use this section plus live Shrimp/Git/source evidence.

**Branch:** `task/p1-07-1-growth-coach`
**Current workflow:** `P1-07.1-R9B` E2E requirements/proof planning
**R10:** do not start yet.

## Read first

1. `VITREUM_GROWTH_COACH_R9B_TEST_BED_PLAN_2026-12-12.md`
2. `VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md`
3. `VITREUM_GROWTH_COACH_ACTION_COMPLETENESS_AUDIT_2026-12-11.md`
4. `VITREUM_GROWTH_COACH_ADVANCED_INTERACTION_EXECUTION_PLAN_2026-12-12.md`
5. `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md`
6. `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`
7. live Shrimp state for R9B, P1-04.6, P1-02.14 and P1-02.14A.

## Frozen contract

- 65 positive actions: A01–A20, B01–B19, C01–C14, D01–D12.
- 15 rejected/default-negative patterns: R01–R15.
- Do not alter semantics during R9B.

## Current dependency truth

- P1-04.5 Zernio completeness: **COMPLETED**; accepted provider artifacts are under `research/p1-04-5-zernio-completeness/`.
- P1-04.6 Zernio runtime/live acceptance: **IN_PROGRESS**. Integration/deployment is healthy, but broader live/runtime handoff is incomplete; do not upgrade provider component proof to live proof without evidence.
- P1-02.14 Advanced read-only qualification: **PENDING**.
- P1-02.14A deterministic Advanced actuator: **PENDING / PLANNED**.
- First controlled real Advanced write: P1-02.15 + fresh owner authorization.

## Shared QA topology

- `vitreum_1`: primary customer/actor.
- `vitreum_2`: controlled external target/peer.
- `vitreum_customer`: isolation/control identity.

Do not create new QA identities or re-request available credentials.

## R9B execution program

- Pass 0: Capability Reality Ledger + fixtures/test bed.
- Pass 1: A01–A20.
- Pass 2: B01–B19.
- Pass 3: C01–C14.
- Pass 4: D01–D12 + R01–R15.
- Pass 5: completeness/reconciliation/dependency/backlog audit.

All passes update one canonical E2E requirements artifact. Shared capabilities are investigated once in the Reality Ledger and referenced by action records.

## Proof vocabulary

`SOURCE_CONTRACT` -> `UNIT_COMPONENT` -> `HOSTED_INTEGRATION` -> `LIVE_READ_ONLY` -> `LIVE_CONTROLLED_WRITE` -> `TRUE_VITREUM_E2E`

Statuses:

`IMPLEMENTED_AND_LIVE_PROVEN`
`IMPLEMENTED_COMPONENT_PROVEN_ONLY`
`EXISTS_BUT_UNPROVEN`
`NEEDS_BOUNDED_IMPLEMENTATION`
`BLOCKED_BY_CONNECTION_METHOD`
`BLOCKED_BY_ACCOUNT_STATE`
`DEPENDS_ON_OTHER_TASK`
`PROVIDER_UNAVAILABLE_BY_PRODUCT_POLICY`
`PROVIDER_UNAVAILABLE`
`NOT_CURRENTLY_PRACTICAL`
`NOT_TESTED`

Never overstate proof.

## Static routing

Every side-effect subtype gets exactly one execution plane and `noFallback=true`.

No official-provider/browser runtime fallback. Preserve owned-media vs external-target comment distinction.

## Immediate next action

Start Pass 0:

1. verify live branch/Shrimp state;
2. inspect current source/proof for Business Truth, Social/Zernio, Browser/Advanced, Content Studio, Admin/CRM/Conversation, Measurement/Attribution and AI/Knowledge;
3. build Capability Reality Ledger;
4. lock shared fixtures/account roles from the plan;
5. create `VITREUM_GROWTH_COACH_E2E_REQUIREMENTS_2026-12-11.md` with global sections + 65-action index;
6. then execute A01–A20 if Pass 0 is complete and context remains manageable;
7. do not implement missing capabilities and do not start R10.

---

# CURRENT CHECKPOINT OVERRIDE — 2026-12-12

> This section is the current continuation authority for this branch. The historical handoff below is intentionally preserved verbatim for provenance and may describe earlier task states (for example, R9A as pending). Where it conflicts with this checkpoint, use this checkpoint plus live Shrimp/Git evidence.

**Branch:** `task/p1-07-1-growth-coach`
**Checkpoint status:** documentation preserved; no push; no merge to `dev`; implementation not started.

## Current state

- R9A is complete.
- R9A2 is complete and certifies the defined evidence corpus at **65 positive canonical actions + 15 rejected/default-negative patterns**.
- R9B is pending: `9d9c16ed-8a65-41c0-8482-07f7a1f10543`.
- R10 remains pending and must not start before R9B.
- Frozen action-contract artifacts must remain intact:
  - `VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md`
  - `VITREUM_GROWTH_COACH_ACTION_COMPLETENESS_AUDIT_2026-12-11.md`
  - `VITREUM_GROWTH_COACH_ACTIONS_VIEW_2026-12-11.html`
- R9A2 pre-checkpoint commit: `db10810ddfb24822dece18228177169de8efb1c7`.

## Advanced Interaction plan frozen here

Read:

`VITREUM_GROWTH_COACH_ADVANCED_INTERACTION_EXECUTION_PLAN_2026-12-12.md`

Current Phase-1 path:

`authorized typed action`
-> `per-customer queue`
-> `fixed-order customer due batch`
-> `one global Advanced runtime slot`
-> `existing Dedicated Vitreum Browser / durable customer profile`
-> `Playwright-over-CDP first implementation candidate`
-> `versioned deterministic UI playbook`
-> `semantic read-back / idempotent result / audit`

Binding decisions preserved by that document:

- no AI inside execution;
- no private/reverse-engineered Instagram API;
- no second browser runtime;
- no external automation extension dependency in the primary path;
- Playwright attaches to the existing Vitreum Browser and must pass a bounded compatibility qualification;
- if that qualification fails, a minimal Vitreum-owned extension is a separate Plan-B implementation decision, not runtime fallback;
- direct canonical target navigation is preferred for exact known targets;
- use normal visible UI controls and semantic/actionability checks;
- scroll only when functionally required;
- no random sleeps, fake browsing/scrolling, mouse jitter, fingerprint spoofing, stealth, CAPTCHA bypass or proxy rotation for evasion;
- one customer is processed at a time;
- execute all currently-due eligible commands for that customer as one deterministic batch, checkpoint/release, then move to the next customer;
- no mid-batch customer interleaving for fairness;
- never hold the browser slot while waiting for that customer's future command;
- stop that customer's batch on challenge/restriction/re-auth/wrong identity/route mismatch/ambiguous target/UI drift/unknown write outcome;
- no blind side-effect retry;
- first controlled real Advanced write remains a later P1-02.15 owner-authorized gate.

## Zernio boundary

The Zernio specialist owns Zernio provider completeness/truth only. It does not own Advanced Interaction, second-login browser implementation, browser automation, fallback or alternate-route decisions.

R9B later consumes final Zernio provider evidence plus Advanced capability evidence and maintains one static execution route per typed side-effecting action. There is no runtime provider/browser fallback.

## Future branch lifecycle requested by owner

Do not push or merge as part of this checkpoint.

Later, under explicit owner control:

1. allow current parallel Zernio/dev integration to finish;
2. merge this preserved Growth Coach branch into the then-current `dev`;
3. clean up obsolete feature branches so `dev` and `main` are the long-lived branches;
4. cut a fresh feature branch from updated `dev` for the next Growth Coach workflow;
5. do not continue new implementation work on this historical branch after merge.

When work resumes from the fresh branch: verify live `dev` SHA/Shrimp state, consume final Zernio handoff/runtime evidence, reread the frozen action contract and Advanced plan, then continue the next authorized workflow (normally R9B unless owner changes task order).

---

# HISTORICAL HANDOFF PRESERVED BELOW

# HANDOFF_CURRENT — Vitreum Growth Coach
Date: 2026-12-11
Branch scope: `task/p1-07-1-growth-coach`
Status: canonical continuation for the next Growth Coach chat
Repository authority note: Shrimp is the task/dependency/status authority; Git/source is implementation truth; this Handoff records continuity and must not override newer live evidence.

---

# 0. Mandatory first action in the next chat

Open **this exact branch**:

`task/p1-07-1-growth-coach`

Do not switch to `dev`, `main`, the Zernio branch, Admin branch, Content branch, or any other worker branch.

Before doing substantive work:

1. read `.developer/PROJECT_POLICY.md` as injected by Developer;
2. read `VITREUM_PROJECT_REFERENCE.md` for product meaning;
3. read this `HANDOFF_CURRENT.md`;
4. inspect live Shrimp state;
5. inspect live Git status and HEAD;
6. verify that the next Growth Coach task is R9A below;
7. do not trust this document over newer live Shrimp/Git evidence if they conflict.

Current worker-branch HEAD **before this handoff rewrite** was:

`abfc4314d5f1749f97524050b3dd5c29905158df`

That commit contains the completed R7E real-world manual coaching sample corpus. This handoff will be committed after it, so live Git must be used for the final handoff commit SHA.

---

# 1. Owner intent — binding interpretation

The owner does **not** want another open-ended research/architecture loop.

The owner also does **not** want a shallow feature list.

The required product-definition sequence is now:

`complete Coach action universe → source/recurrence ranking → freeze semantic v1 → end-to-end feasibility for every frozen action → final architecture synthesis`

The core question is no longer:

> “What features could an AI Coach have?”

It is:

> “What are the complete actions/behaviors a real growth Coach performs or instructs, which of those recur across successful products/research/real manual coaching, what evidence supports each action, which values are actually fixed vs learned/experimental, and can Vitreum perform each action end-to-end with the smallest quality-preserving system?”

The next chat must produce a **complete action checklist**, not a loose brainstorm.

Then a second task must prove, action by action, whether Vitreum can actually perform it end-to-end and with which existing/missing capability.

Only after that should R10 finalize the architecture.

---

# 2. Correct task order — do not start R10 yet

Shrimp has been updated so the owner request and task authority agree.

## R9A — NEXT

**Task:** `P1-07.1-R9A — Freeze exhaustive sourced Coach action inventory`

ID:

`8891eafd-08ef-4386-8b13-4086904d443c`

Status at handoff: **pending / next Growth Coach task**

Purpose:

- extract every distinct Coach action/behavior/instruction from all completed evidence;
- canonicalize duplicates/synonyms;
- preserve exact source references;
- measure recurrence across independent sources/products;
- distinguish manual-sample recurrence from independent market recurrence;
- classify evidence strength and tactic status;
- classify all fixed numbers/times/cadences instead of blindly adopting them;
- rank actions from highest shared recurrence to lowest;
- freeze the **semantic action universe v1**;
- do **not** implement anything.

Expected artifact:

`VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md`

## R9B — AFTER R9A

**Task:** `P1-07.1-R9B — Validate end-to-end feasibility of frozen Coach actions`

ID:

`9d9c16ed-8a65-41c0-8482-07f7a1f10543`

Depends on R9A.

Purpose:

- take the frozen R9A action list;
- evaluate every action end-to-end;
- identify required inputs and source authorities;
- identify reasoning/decision logic;
- identify Coach vs Content vs Admin vs execution ownership;
- identify authorization/approval/platform dependency;
- identify current capability existence vs missing pieces;
- identify measurement/outcome and failure behavior;
- choose the **simplest quality-preserving** gap path;
- do **not** implement.

Expected artifact:

`VITREUM_GROWTH_COACH_ACTION_E2E_FEASIBILITY_2026-12-11.md`

## R10 — ONLY AFTER R9B

**Task:** `P1-07.1-R10 — Synthesize final Growth Coach Gate-B architecture`

ID:

`bf1dc2ba-f14d-444f-84e0-da9e01879260`

Status: **pending**

R10 now preserves its completed R9 prerequisite and also depends on R9B.

R10 remains the final architecture/technology synthesis. It must synthesize around the frozen, operational action set rather than inventing behavior from architecture.

---

# 3. Why R9A/R9B come before R10

This is not scope drift.

It closes a missing bridge between the completed research and the final architecture.

R1–R9/R8A/R8B answered:

- what the market does;
- what mechanisms are evidence-supported;
- what trend/community intelligence means;
- what technology is feasible;
- what AI should/should not own;
- what architecture patterns should be avoided.

R7B/R7C/R7D added direct competitor product mastery.

R7E added one real human/manual Coach operating sample.

What was still missing before final architecture:

> a frozen, sourced list of **exact Coach actions**, followed by a per-action **operational feasibility contract**.

Without those two layers, R10 could prematurely optimize architecture around an incomplete behavior model.

Therefore the correct sequence is:

`research evidence → action contract → E2E capability contract → R10 architecture`

---

# 4. Anti-loop / anti-overengineering rules

These rules are binding for R9A/R9B.

## R9A stop condition

R9A ends after:

1. one full extraction pass across the mandatory evidence corpus;
2. one conceptual dedupe/canonicalization pass;
3. one source/recurrence audit;
4. one completeness audit proving every mandatory source family was checked.

Do not continue browsing indefinitely for “one more competitor.”

Fresh web research is allowed only if:

- a concrete action cannot be classified from current evidence;
- a current platform/product fact materially affects the action;
- or one source claim needs current verification.

Do not expand the market merely to increase confidence after the checklist is complete.

## R9B stop condition

R9B ends when every frozen action has:

- inputs;
- source authority;
- reasoning owner;
- bounded-context owner;
- execution path;
- approval/auth dependency;
- measurement/outcome;
- failure/NO_ACTION behavior;
- current capability status;
- simplest gap decision.

Do not implement missing capabilities in R9B.

Do not redesign Admin, Content, Zernio, Browser, or shared AI infrastructure in R9B.

## R10 stop condition

R10 can start only after R9B is verified.

R10 chooses the minimal architecture that supports the frozen action/capability contract.

---

# 5. Product anchor

Vitreum Growth Coach is **not**:

- a dashboard-first analytics product;
- a generic AI chat wrapper;
- a trend browser;
- a content generator;
- an autonomous mass-engagement bot;
- a duplicate Admin;
- a duplicate Content system;
- a private orchestration framework.

The desired product mental model remains:

> **“What is worth doing now for this business, why, what can Vitreum do about it, and how will we know if it worked?”**

The target closed loop remains:

`business objective → automatic relevant evidence → meaningful-change detection → business-specific action/experiment → controlled execution handoff → first-party/business outcome → persisted learning → revised next decision`

Automation target:

**L5 intelligence/learning with conservative L4 external action.**

Meaning:

- research automatic;
- first-party refresh automatic;
- candidate reduction automatic;
- lifecycle/trend state automatic;
- decision synthesis automatic;
- experiment review automatic;
- learning state automatic;
- irreversible/public writes controlled by policy/authorization.

---

# 6. Cross-workstream boundary — critical

Growth Coach is one bounded context in a larger product.

Other workers are handling Admin, Content, Zernio and shared architecture.

The Growth Coach worker must not duplicate their implementation.

## Coach owns semantically

- business-objective interpretation;
- evidence interpretation;
- relevance/applicability;
- prioritization;
- recommendation/decision;
- experiment definition;
- measurement expectation;
- outcome interpretation;
- learning update;
- typed execution intent/handoff.

## Coach does not privately own

- a full scheduler/publisher;
- a social inbox/customer-care suite;
- content rendering/editing pipeline;
- generic image/video generation system;
- account/browser platform infrastructure;
- Zernio provider implementation;
- central product coordinator;
- shared AI provider authority;
- CRM;
- billing;
- general approval engine.

The final product may coordinate these capabilities centrally, but Coach should express what must happen through typed contracts rather than reimplementing every executor.

---

# 7. Current shared/parallel project state

Live repository open on 2026-12-11 reported the global project critical path as:

`P1-04.4 — Implement latest Zernio REST API v2 for Instagram`

This is a **parallel Zernio workstream**.

Do not take it over on this Growth Coach branch.

Other important cross-domain gates still visible in the shared plan include:

- `P1-03.3 — Amend Gate-B AI authority after owner procurement/architecture supersession`
- `P1-02.13 — Prove durable profile continuity and cross-host restore`
- R10 after R9B.

R9A can proceed on this branch because its direct dependencies are completed and it is research/product-definition work.

When R9B later checks execution feasibility, it must re-read the then-current accepted Zernio capability surface instead of relying on old endpoint assumptions.

---

# 8. Binding simplicity / architecture constraints from R8B

Primary artifact:

`VITREUM_GROWTH_COACH_MECHANISM_AI_BOUNDARY_REFINEMENT_2026-12-10.md`

Current Coach-specific constraints:

1. no local/self-hosted AI;
2. small Python sidecars/services are acceptable when they are the simplest wrapper around a mature capability;
3. do not rewrite a working Python capability only for language uniformity;
4. prefer the fewest components/calls that preserve required quality;
5. no separate OCR stack by default;
6. no separate STT/Whisper stack by default;
7. no separate shot/cut-detection stack by default;
8. no Coach-specific vector DB/embedding/RAG stack by default;
9. no local video model/GPU;
10. no video-indexer service by default;
11. no music-fingerprinting service by default;
12. no RL/model-training/contextual-bandit infrastructure in Phase 1;
13. no automatic public-acquisition fallback mesh;
14. no second media-understanding provider unless evaluation proves a product-critical quality gap;
15. no Coach-private provider/model framework;
16. no agent framework/MCP layer merely because the word “agent” appears in the product.

Before adding specialist technology, require measured evidence that the simpler path fails a current product-critical requirement.

---

# 9. Current evidence/data mechanism

## Public evidence

Current selected Phase-1 direction:

`one disposable general Scout → instagrapi/private-mobile structured acquisition → normalized evidence/history`

No Browser/DOM acquisition fallback mesh.

Scout observations are **personalized-source observations**, not neutral global Instagram truth.

## First-party customer truth

Use official/Zernio plane where supported for:

- connected account identity;
- account/media truth;
- analytics;
- official events;
- publishing/actions;
- inbox/comment/outcome data.

Vitreum owns:

- Business Truth;
- canonical evidence state;
- interpretation;
- ranking;
- recommendations;
- policy;
- experiment state;
- learning state.

## Selected-media understanding

Use one external native-video multimodal capability if evaluation passes.

Observed and inferred fields must stay separate.

Exact audio identity comes from platform provenance/metadata, not AI inference.

---

# 10. AI vs deterministic authority

Use these labels:

- `PLATFORM_SOURCE`
- `DETERMINISTIC`
- `AI_REQUIRED`
- `AI_OPTIONAL`
- `OPEN_EVAL`

## AI is appropriate for

- selected-media semantic understanding;
- visible/spoken text understanding;
- hook/scenario/format/tone interpretation;
- reusable content-mechanism interpretation;
- ambiguous relevance on a small shortlist;
- customer-specific adaptation;
- business-specific prescription;
- natural-language drafting when needed;
- concise daily/weekly synthesis.

## AI does not own

- source facts;
- IDs/identity;
- normalization/dedupe/provenance;
- creator baselines;
- outlier math;
- recurrence;
- recency;
- velocity;
- lifecycle state;
- exact audio identity/history;
- timing statistics;
- relationship/cooldown state;
- authorization;
- policy;
- execution;
- read-back/audit;
- outcome persistence;
- attribution joins;
- Phase-1 learning state.

---

# 11. Trend / Content Intelligence — current semantic authority

Primary artifact:

`VITREUM_GROWTH_COACH_TREND_CONTENT_INTELLIGENCE_RESEARCH_2026-12-09.md`

Core mechanism:

`Scout observations → normalize/dedupe/provenance → creator-relative baseline/outlier → candidate selection → selected-media fingerprint → recurrence across independent evidence → recency/velocity/lifecycle/confidence → customer applicability → action/experiment → outcome → learning`

Important rules:

- one viral item is `VIRAL_EXAMPLE`, not a trend;
- recurrence requires independent creators/items;
- repeated use by one creator may be creator signature, not ecosystem recurrence;
- lifecycle and confidence are separate concepts;
- a real trend can still produce `NO_ACTION` for a specific customer.

Lifecycle vocabulary:

- `VIRAL_EXAMPLE`
- `REPEATED_PATTERN`
- `EMERGING`
- `RISING`
- `SUSTAINED`
- `DECLINING`
- `EXPIRED_OR_STALE`
- `INSUFFICIENT_EVIDENCE`

Format semantics:

- Reels: discovery/proof/story where appropriate;
- carousels: depth/save/reference where appropriate;
- Stories: relationship/retention/testing;
- static feed post: valid when objective/data supports it;
- reject “Reels always win.”

Trial Reels are a strong controlled experiment primitive.

Timing evidence order:

1. customer first-party follower/activity data;
2. customer historical outcomes;
3. controlled timing tests;
4. external timing studies as cold-start prior only.

Do not invent a universal “best hour.”

A timing recommendation should be a hypothesis/window with confidence, not false precision.

---

# 12. Community Intelligence — current semantic authority

Primary artifact:

`VITREUM_GROWTH_COACH_COMMUNITY_INTELLIGENCE_RESEARCH_2026-12-09.md`

Community Intelligence asks:

> Which accounts matter to this customer, why, is there a fresh reason to interact, which action creates real relationship/business value, what evidence supports it, and what should be learned?

It is **not**:

- follow/unfollow farming;
- follower-count maximization;
- mass DM;
- mass likes/comments;
- generic engagement pods;
- mechanical quota activity.

Current tactic dispositions:

## Strong/supported

- reply to meaningful comments on the customer's own content;
- respond to inbound/warm conversations;
- high-fit creator collaboration;
- local micro-creator collaboration;
- complementary-business collaboration;
- contextual relationship continuation;
- first-party known relationships;
- user-initiated comment-to-DM flows where supported.

## Useful / contextual

- warm outbound DM after meaningful prior interaction;
- story replies;
- mentions/tags follow-up;
- selective contextual external comments;
- strategic follow when durable relationship value exists.

## Experiment

- high-fit cold collaboration outreach;
- Close Friends as a VIP/relationship primitive;
- selected cold outreach where business-development logic is explicit.

## Weak/rejected as defaults

- generic comments for visibility;
- random likes;
- follow-back farming;
- fixed daily follow quotas;
- unfollow because target did not follow back;
- bulk cold DMs;
- mass interaction quotas;
- bought engagement;
- engagement pods;
- mechanical send-to-N.

Technique “1500” preserves:

- audience segmentation;
- source logic;
- target classes;
- outcome logic;

but **not** literal 1500, fixed quotas or mechanical pacing.

---

# 13. Evidence hierarchy

Use this order when sources disagree:

1. customer business objective + constraints;
2. first-party business outcome;
3. first-party social/content performance;
4. controlled experiment result;
5. relevant public niche/competitor evidence;
6. customer/creator-relative baselines;
7. recurrent external pattern;
8. industry priors;
9. generic best practice.

Lower-authority generic advice must not override contradictory first-party or business-outcome evidence.

Weak but promising evidence should often produce a bounded low-cost experiment rather than endless abstention.

---

# 14. Phase-1 learning model

“Learning” does not mean model training.

Phase 1:

`persist recommendation → persist execution → persist observed outcome → compare by context/segment/action/time → update empirical estimates → feed next evidence bundle`

Examples:

- result by content format;
- reply rate by Community action/context;
- content result by timing bucket;
- CTA result by objective;
- trend-adaptation result by lifecycle stage.

No RL, online fine-tuning or contextual bandit until simple statistics demonstrably fail.

---

# 15. Core research artifact index

The next chat must not rely on memory alone.

## Compact competitor authority

`VITREUM_GROWTH_COACH_COMPETITOR_KNOWLEDGE_BASE_2026-12-11.md`

Purpose:

- normalized 10-product comparison;
- capability matrices;
- journey/UX/automation/evidence matrices;
- operational feasibility;
- Borrow/Adapt/Avoid/Open-Eval register;
- screenshot index;
- current strategic conclusion.

Use this as the **fast index**.

## Deep competitor evidence

`VITREUM_GROWTH_COACH_HANDS_ON_COMPETITOR_MASTERY_2026-12-10.md`

R7B hands-on benchmark.

`VITREUM_GROWTH_COACH_DEEP_COMPETITOR_MASTERY_REFRESH_2026-12-10.md`

R7C deep authenticated refresh.

These remain the deeper evidence trail.

## Original broad competitor study

`VITREUM_GROWTH_COACH_COMPETITOR_PRODUCT_STUDY_2026-12-09.md`

## Trend / content

`VITREUM_GROWTH_COACH_TREND_CONTENT_INTELLIGENCE_RESEARCH_2026-12-09.md`

## Community

`VITREUM_GROWTH_COACH_COMMUNITY_INTELLIGENCE_RESEARCH_2026-12-09.md`

## AI/mechanism/simplicity

`VITREUM_GROWTH_COACH_MECHANISM_AI_BOUNDARY_REFINEMENT_2026-12-10.md`

## Current feasibility

`VITREUM_GROWTH_COACH_SELF_MANAGED_FEASIBILITY_AUDIT_2026-12-10.md`

## Reel/media understanding research

`VITREUM_GROWTH_COACH_REEL_UNDERSTANDING_TOOLS_2026-12-09.md`

## Scout / acquisition research

`VITREUM_GROWTH_COACH_SELF_MANAGED_SCOUT_RESEARCH_2026-12-09.md`

`VITREUM_GROWTH_COACH_PROVIDER_INDEPENDENCE_RESEARCH_2026-12-09.md`

`VITREUM_GROWTH_COACH_WEB_SESSION_VS_SECOND_LOGIN_2026-12-09.md`

## Virlo due diligence

`VITREUM_GROWTH_COACH_VIRLO_DUE_DILIGENCE_2026-12-09.md`

## Gate-A anchor

`VITREUM_GROWTH_COACH_GATE_A_RESEARCH_2026-12-09.md`

## Golden cases

`VITREUM_GROWTH_COACH_GOLDEN_CASES_V1.json`

These should be treated as an existing corpus, not an invitation to redo all research from scratch.

---

# 16. Standardized competitor dossiers

Directory:

`competitors/growth-coach/`

Files:

- `competitors/growth-coach/virlo.md`
- `competitors/growth-coach/vidiq.md`
- `competitors/growth-coach/socialinsider.md`
- `competitors/growth-coach/sprout-social.md`
- `competitors/growth-coach/hootsuite.md`
- `competitors/growth-coach/buffer.md`
- `competitors/growth-coach/metricool.md`
- `competitors/growth-coach/later.md`
- `competitors/growth-coach/flick-iris.md`
- `competitors/growth-coach/predis-ai.md`

Each dossier standardizes:

1. product card;
2. ICP/JTBD/positioning;
3. access/evidence confidence;
4. activation;
5. canonical user flow;
6. UI/screen inventory;
7. capabilities;
8. automation model;
9. evidence/data/AI model;
10. action/approval boundary;
11. integrations;
12. commercial model;
13. strengths;
14. weaknesses;
15. Vitreum relevance;
16. Borrow/Adapt/Avoid/Open Eval;
17. unknowns;
18. sources.

For R9A recurrence counting, do **not** count R7B/R7C/R7D/dossier mentions as separate independent products. They are multiple evidence representations of the same product.

---

# 17. Screenshot evidence

Directory:

`competitors/growth-coach/screenshots/`

Important files:

- `virlo-onboarding-content-research-agent.png`
- `vidiq-ai-coach-job-first-entry.png`
- `vidiq-research-outliers-rising-keywords.png`
- `metricool-analytics-first-empty-state.png`
- `buffer-insights-first-party-empty-state.png`

Use these when UX/flow claims matter.

No auth/OAuth screenshot containing personal identity was stored.

---

# 18. Deep competitor research — actual access depth

The 2026-12-10/11 research set contains ten products.

## LIVE_APP authenticated / directly used

### Virlo

Observed real Content Research Agent onboarding.

Key product mechanism:

- one-sentence research intent;
- always-on/recurring public short-form research;
- TikTok/YouTube/Instagram scouting;
- creator-relative virality rather than raw-view-only ranking;
- selected-media Data Intelligence attributes;
- smart/adaptive refresh economics.

Lesson:

- hide research infrastructure behind the user job;
- use relative performance;
- collect broadly/cheaply, understand selected media deeply;
- do not make Vitreum merely a research tool.

### vidIQ

Observed real AI Coach and Research/Explore.

Coach jobs included audit/channel/niche/thumbnail/video ideas/clips/scheduled jobs/Shorts/B-roll/voice workflows.

Research showed:

- rising keywords;
- outlier multipliers;
- breakout channels;
- public evidence separate from conversation.

Instagram-specific official behavior includes Reel analysis across frames/on-screen text/voice/background audio/engagement context and bottleneck-style diagnosis.

Lesson:

- job-shaped Coach entry;
- separate evidence substrate from Coach conversation;
- relative outliers;
- diagnosis should produce next action;
- Vitreum must connect this to business outcomes.

### Metricool

Observed onboarding through:

- role;
- team size;
- job-to-be-done;
- optional social connection boundary;
- analytics-first workspace.

Strong for:

- first-party analytics;
- deterministic Flows;
- planning/automation;
- permissions.

Anti-model for Coach:

- dashboard density;
- user is still asked to interpret too much.

### Buffer

Observed authenticated workspace and Insights surface.

Live IA included:

- Home;
- Create;
- Publish;
- Community;
- Insights;
- Connect Channels.

Insights empty state exposed Summary / Top Posts / Metrics.

Official docs showed AI Takeaways and a performance-insight → “Start with AI” draft bridge.

Lesson:

- simplicity;
- compact IA;
- performance → action bridge;
- platform-specific capability honesty.

## LIVE_AUTH only

### Hootsuite

Real login/auth boundary inspected.

Interior not claimed as LIVE_APP.

Official product evidence used for Wisdom/Lumen and operating-system intelligence.

Lesson:

- “AI agent” itself is not differentiation;
- one shared intelligence layer with cited source-backed context is increasingly table stakes.

### Sprout Social

Real auth/SSO boundary inspected.

Interior not claimed as LIVE_APP.

Official docs used for Trellis/Listening Topic Highlights.

Key mechanisms:

- daily anomaly detection;
- significance vs prior baseline;
- small capped number of highlights;
- Volume/Sentiment/Keyword/Entity shifts;
- follow-up through Trellis;
- evidence drill-down.

Lesson:

- automatic meaningful-change detection;
- small attention budget;
- significance gating;
- evidence-backed follow-up;
- governance.

## Deep current official-doc evidence

### Socialinsider

Insights Hub:

- automatic project insights;
- Today / This week / Earlier;
- Opportunity / Risk / Top Performer / Milestone;
- what happened + why + evidence;
- AI follow-up attached to card;
- insight generated only when enough evidence exists.

Strong reference for a decision/attention inbox.

### Later

Important mechanisms:

- Ideas / content pillars;
- first-party Best Time hierarchy;
- Future Insights and trend lifecycle;
- Trial Reels;
- approvals/collaboration.

Lesson:

- first-party before generic prior;
- explicit Not Enough Data state;
- bounded experiments;
- static monthly calendar must not outrank new evidence.

### Flick / Iris

Important mechanisms:

- persistent Brand Hub;
- business/voice/audience/products/goals/media context;
- strategy state;
- Viral Trends;
- business-specific adaptation;
- approval before posting.

Lesson:

- persistent business truth;
- strategy as state, not repeated prompt;
- adapt mechanism, not copy wording.

### Predis.ai

Important adjacent alternative:

- competitor analysis;
- creation;
- scheduling;
- brand assets;
- approvals;
- content calendar.

Lesson:

- generation is commoditized;
- Vitreum value should be deciding what is worth creating/testing and learning from outcome.

---

# 19. Competitor research safety boundary

The deep research intentionally did **not**:

- purchase plans;
- enter payment cards;
- consume paid AI credits just for research;
- connect the owner's real social accounts;
- perform public writes;
- publish content.

Claims remain labeled:

- LIVE_APP;
- LIVE_AUTH;
- LIVE_PUBLIC;
- OFFICIAL_DOC;
- INDEPENDENT_COMMUNITY;
- COMPANY_CLAIM;
- TECH_SIGNAL;
- INFERENCE;
- NOT_VERIFIED.

Do not silently upgrade OFFICIAL_DOC to LIVE_APP.

---

# 20. Current competitor synthesis

Best references by job:

- public research mechanism: **Virlo**;
- explicit Coach + research split: **vidIQ**;
- proactive insight feed: **Socialinsider**;
- significance-gated automatic highlights: **Sprout**;
- shared enterprise intelligence layer: **Hootsuite**;
- simplicity: **Buffer**;
- deterministic operations/automation: **Metricool**;
- predictive trends + experiment workflow: **Later**;
- persistent brand/business context: **Flick/Iris**;
- analysis → generation → publish SMB alternative: **Predis**.

Current market conclusion:

The market already has strong individual slices for:

- trend discovery;
- creator diagnosis;
- insight feeds;
- anomaly detection;
- AI social agents;
- planning;
- generation;
- publishing;
- governance;
- analytics;
- listening.

Therefore Vitreum cannot differentiate merely as:

“AI Coach that finds trends and suggests content.”

The stronger whitespace remains:

`business objective → evidence → decision → smallest useful action/experiment → controlled execution → measurable business outcome → persisted learning → revised next decision`

---

# 21. Real-world manual Coach sample — authority level

Directory:

`research-samples/growth-coach/manual-coach/`

Status:

**REAL_WORLD_SAMPLE / NON_AUTHORITY**

This is one real human Coach → real customer operating program.

It proves that this type of very detailed operational coaching is actually sold/delivered.

It does **not** prove that every tactic, quota, time or causal claim is effective.

When this sample conflicts with stronger first-party, controlled-experiment, platform or benchmark evidence, stronger evidence wins.

---

# 22. Exact owner-provided manual source files

The raw original attachments remain on the conversation/Project attachment surface.

Developer workspace could not directly mount the conversation `/mnt/data`, so exact provenance and repository-readable extracts were preserved.

## 1. TXT

Original:

`2.txt`

Attachment id:

`file_0000000018008212a48b6231c7124177`

Size:

61,899 bytes

Extent:

1,481 lines

SHA-256:

`6477720a3c327674eccfb803986ec56d631d379274a2ead6e88f6bb84b91cfa2`

Repository extract:

`research-samples/growth-coach/manual-coach/source-extracts/01-2.txt`

## 2. PDF

Original:

`شنبه (1).pdf`

Attachment id:

`file_00000000924882128b77c801191a7ab1`

Size:

85,071 bytes

Extent:

4 pages

SHA-256:

`18411c28b865e5a9f0b214375b0068c8bd45a1ba3dac18c8085064685b96788e`

Repository extract:

`research-samples/growth-coach/manual-coach/source-extracts/02-sample-pdf-1.txt`

## 3. PDF

Original:

`شنبه- (2).pdf`

Attachment id:

`file_0000000063008212b17833e77a3280a1`

Size:

633,378 bytes

Extent:

4 pages

SHA-256:

`49f0631904ff4e517a02cb5a3bc568e86ec020be5e050cc7f0752888911663ba`

Repository extract:

`research-samples/growth-coach/manual-coach/source-extracts/03-sample-pdf-2.txt`

## 4. PDF

Original:

`شنبه- (3).pdf`

Attachment id:

`file_000000002e1c8212bd8a697337de27f7`

Size:

191,411 bytes

Extent:

5 pages

SHA-256:

`18e0ed52276f4bae15bb0f611cbf8e6f26371e1f1d600ced56013e5d8b87e93a`

Repository extract:

`research-samples/growth-coach/manual-coach/source-extracts/04-sample-pdf-3.txt`

## 5. PDF

Original:

`شنبه-.pdf`

Attachment id:

`file_000000005fd482128ec4e67074740398`

Size:

210,013 bytes

Extent:

4 pages

SHA-256:

`3ba2db3b13863b339cb82ebb1f75a47c3c36f6e18eb744860a9fcfdf43a09a48`

Repository extract:

`research-samples/growth-coach/manual-coach/source-extracts/05-sample-pdf-4.txt`

## 6. PDF

Original:

`شنبه.pdf`

Attachment id:

`file_0000000025208212879dc0e9aba28a60`

Size:

162,736 bytes

Extent:

4 pages

SHA-256:

`611b19017397c9c72626e3032242c0c4d0742525a8c389f94c32e5646a6e5f1f`

Repository extract:

`research-samples/growth-coach/manual-coach/source-extracts/06-sample-pdf-5.txt`

PDF RTL parser extraction can contain glyph artifacts.

For exact ambiguous typography/text, the original PDF/rendered page is authoritative.

---

# 23. Manual sample analysis files

Read these before extracting manual Coach actions:

`research-samples/growth-coach/manual-coach/README.md`

Defines authority/non-authority rules.

`research-samples/growth-coach/manual-coach/SOURCE_MANIFEST.md`

Exact source provenance.

`research-samples/growth-coach/manual-coach/NORMALIZED_DOSSIER.md`

Normalized manual operating model.

`research-samples/growth-coach/manual-coach/AUTOMATION_MAP.md`

Existing first-pass manual-action → Vitreum boundary mapping.

`research-samples/growth-coach/manual-coach/EVIDENCE_COMPARISON.md`

Manual sample vs stronger R7D evidence.

These are inputs to R9A, not replacements for reading the source extracts.

---

# 24. What the real manual Coach actually does

The sample is not merely a content calendar.

It includes:

## Content programming

- weekly Story plan;
- day-by-day Story sequence;
- post schedule;
- Reels;
- carousels;
- before/after;
- process content;
- testimonial/proof;
- personal/lifestyle content;
- education;
- objection handling.

## Story scripting

- exact order;
- hook;
- copy;
- poll;
- question box;
- slider/sticker;
- reveal;
- proof;
- CTA.

Typical pattern:

`hook → interaction → proof/process → explanation → result → CTA`

## Conversion

- ask for customer photo;
- ask for reference image;
- DM keyword/number;
- consultation;
- price inquiry;
- booking/reservation;
- contact/consultation Highlights.

## Engagement work

- Home/Explore activity;
- comments;
- likes;
- Story reactions/replies;
- saves;
- Collections;
- Message Requests;
- Interested / Not Interested;
- hashtag interaction;
- follow/unfollow;
- sending new posts to selected people.

## Audience/network growth

- local women;
- complementary local businesses;
- same-specialty peers;
- credible/verified accounts;
- local/micro creators/models;
- collaboration targets.

## Collaboration/outreach

- complementary business outreach;
- creator/model outreach;
- joint Reel/content;
- cross-promotion;
- follow-up after collaboration.

## Profile optimization

- username;
- Name;
- Bio;
- profile image;
- location;
- contact;
- Highlights;
- pinned content/comment;
- hashtags;
- Alt Text.

## Security/account hygiene

- account-owner selfie verification;
- 2FA;
- recovery email/phone;
- backup-code retention.

The sample transfers most execution burden to the customer.

Vitreum's target is to perform supported work itself and surface only required raw asset / approval / genuinely human decisions.

---

# 25. Important distinction for R9A: action layers

Do not mix all “actions” into one flat conceptual bucket.

Every canonical action should be tagged as one or more of:

## A. Coach internal intelligence action

Examples:

- observe;
- collect evidence;
- baseline;
- diagnose;
- detect change;
- identify opportunity;
- rank;
- decide;
- define experiment;
- learn.

## B. Customer-facing prescription

Examples:

- make this Reel;
- use this Story sequence;
- use this CTA;
- contact this collaborator;
- change this profile surface;
- run this test.

## C. Execution action

Examples:

- generate/edit asset;
- publish;
- reply;
- DM;
- comment;
- follow;
- update profile;
- schedule.

## D. Measurement/learning action

Examples:

- read result;
- map reply → lead → booking;
- review experiment;
- update empirical estimate;
- change next recommendation.

This prevents architecture mechanics from being confused with the actual Coach product behavior.

---

# 26. R9A recurrence counting — critical rule

The owner wants actions ranked by **shared recurrence**.

Do not inflate recurrence by double-counting the same product across R7B/R7C/R7D/dossier.

Use independent evidence units.

At minimum record:

- `distinct_product_count` — how many of the 10 commercial products expose/support the action/mechanism;
- `manual_sample_presence` — 0/1 for this one real human Coach;
- `manual_sample_internal_frequency` — how often this Coach repeats it across the six files/weeks;
- `independent_research_corroboration` — R8/R9/platform/external evidence;
- `evidence_authority`;
- `contradicting_or_caution_evidence`.

The six manual files are **not six independent coaches**.

R7B, R7C, R7D and one product dossier are **not four independent products**.

Primary ranking should favor independent recurrence, then evidence authority/business relevance.

Recurrence is a prioritization signal, not proof of causality.

---

# 27. R9A action record schema

Each action should have at least:

- Action ID;
- canonical action name;
- short operational definition;
- action layer;
- actor;
- trigger/context;
- intended outcome;
- exact source references;
- distinct products mentioning/supporting;
- manual sample presence;
- manual sample internal frequency;
- independent research support;
- evidence class;
- evidence strength;
- recurrence count;
- source-specific variants;
- contradictory/caution evidence;
- status:
  - SUPPORTED;
  - USEFUL/CONTEXTUAL;
  - EXPERIMENT;
  - OPEN_EVAL;
  - REJECT_DEFAULT;
  - NOT_COACH_OWNED;
- fixed/variable treatment;
- dedupe/merge rationale;
- candidate priority.

The output must be sortable from highest recurrence to lowest.

---

# 28. Fixed numbers, times, quotas and cadence — required classification

The owner explicitly does not want every observed value hardcoded.

For every numeric/timing/cadence value, classify it as exactly one of:

## TRUE_INVARIANT

A real platform/business/policy invariant.

Example: an API limit actually enforced by provider.

## POLICY_OR_SAFETY_BOUND

A conservative operational bound defined by policy/risk.

Must still have rationale/evidence.

## BUSINESS_INPUT

Comes from the customer's real business.

Example: working hours, location, service duration.

## FIRST_PARTY_LEARNED

Derived from the customer's own historical data.

Example: timing window, CTA response estimate.

## CONTROLLED_EXPERIMENT_VARIABLE

Unknown until tested.

Example: Trial Reel hypothesis, Story sequence test.

## COLD_START_PRIOR

External/industry prior used only until stronger customer evidence exists.

## SAMPLE_HEURISTIC

Observed in the manual Coach sample but not proven as product truth.

Examples:

- “20 minutes before Story”;
- “80% of Stories use interactive sticker”;
- “increase activity 20% on posting day”;
- fixed follow/unfollow counts;
- fixed 30–45 minute spacing;
- target 1500 following.

## OPEN_EVAL

Not enough evidence to set/derive yet.

The final Coach should prefer derivation rules over arbitrary constants.

---

# 29. R9A completeness audit

Before R9A is considered complete, explicitly prove that these were checked:

## Competitor products — all ten

- Virlo
- vidIQ
- Socialinsider
- Sprout Social
- Hootsuite
- Buffer
- Metricool
- Later
- Flick/Iris
- Predis.ai

## Manual sample — all six source representations

- 01-2.txt
- 02-sample-pdf-1.txt
- 03-sample-pdf-2.txt
- 04-sample-pdf-3.txt
- 05-sample-pdf-4.txt
- 06-sample-pdf-5.txt

## Behavior research

- R8 Community Intelligence
- R9 Trend/Content Intelligence

## Architecture/feasibility constraints

- R8A Self-Managed Feasibility
- R8B Mechanism/AI Boundary

Do not declare completeness from R7D matrices alone.

---

# 30. R9A freeze meaning

At the end of R9A, freeze:

> **the semantic Coach action universe v1**

This does **not** mean:

- every action is implementable;
- every action will ship;
- every action is safe to automate;
- every action is a default;
- every numeric value is fixed.

It means:

> “These are the complete action concepts that our evidence says a serious Coach may need to consider.”

R9B then determines operational support.

Do not reopen broad action discovery in R9B unless a concrete semantic omission blocks feasibility.

---

# 31. R9B end-to-end schema

For every frozen action, map:

1. Action ID/name
2. business objective
3. trigger
4. required inputs
5. source authority
6. public vs first-party vs business truth vs raw asset
7. deterministic preprocessing
8. AI reasoning requirement
9. exact decision rule or OPEN_EVAL
10. Coach semantic responsibility
11. Content/Admin/execution responsibility
12. provider/platform path
13. authorization
14. approval/consent
15. current platform capability
16. output/action contract
17. execution receipt/read-back
18. outcome signal
19. measurement window
20. learning update
21. NO_ACTION/failure state
22. current capability:
    - EXISTS
    - PARTIAL
    - MISSING
    - NOT_SUPPORTED
    - OPEN_EVAL
23. simplest missing primitive
24. user/customer burden
25. risk
26. cost/ops complexity at <=5 customers
27. evidence required before implementation.

R9B must answer:

> “Could Vitreum actually perform this action for one representative customer from beginning to end?”

---

# 32. Data/source authority options for R9B

For each action, select the real source(s), not vague “AI knows.”

Possible sources:

## Business Truth

- business goal;
- service/product;
- location;
- audience;
- constraints;
- brand voice;
- assets;
- offers;
- operating hours;
- claims/permissions.

## Official/Zernio first-party

- account identity;
- own content;
- analytics;
- comments/inbox;
- publish state;
- supported account actions;
- first-party outcomes.

## Scout/public evidence

- public creators;
- competitors;
- niche examples;
- public outliers;
- recurrence;
- public content/audio observations.

## Raw customer assets

- before/after;
- real service footage;
- selfie/personal presence;
- testimonial;
- local/business footage;
- factual product/service visuals.

## Historical Vitreum state

- prior recommendations;
- prior executions;
- outcomes;
- experiment results;
- relationship/cooldown;
- prior timing/CTA estimates.

## External prior

Use only as cold-start evidence.

---

# 33. Representative E2E walkthrough required in R9B

R9B must include one coherent local-service / beauty-business walkthrough.

The purpose is not to create a fake perfect customer.

The purpose is to prove the system can turn real available inputs into the high-priority action set without a giant manual checklist.

For the representative customer, show:

- what the business provides once;
- what raw assets are requested only when necessary;
- what official first-party data is read;
- what public evidence is read;
- what Coach decides;
- what Content prepares;
- what Admin/interaction handles;
- what is auto-executed;
- what requires approval;
- what is measured;
- how the next recommendation changes.

This walkthrough should expose missing capabilities immediately.

---

# 34. Manual sample vs Vitreum — key product distinction

Manual human Coach model:

`coach decides → coach sends detailed checklist → customer finds assets → customer creates/edits → customer posts → customer engages → customer follows up`

Vitreum target:

`business truth + evidence → Coach decides → supported work is prepared/executed by Vitreum → customer supplies irreducible raw reality/approval → result is measured → next decision changes`

The customer should not be forced to perform repetitive marketing chores merely because a human Coach traditionally assigns them.

---

# 35. Product specificity benchmark

The manual Coach is valuable as a **specificity benchmark**.

A weak Vitreum recommendation such as:

> “Post more Reels.”

is operationally worse than a human Coach who specifies:

- which asset;
- which sequence;
- which hook;
- which CTA;
- which audience;
- what happens before/after;
- what result to watch.

Vitreum should be at least as concrete at the decision level while requiring **less customer labor** and using stronger evidence.

Do not claim Vitreum is already better until real product/outcome evidence proves it.

---

# 36. Useful competitor UX/product patterns already accepted

BORROW/ADAPT candidates:

- natural-language one-job setup — Virlo;
- relative performance — Virlo/vidIQ;
- automatic insight delivery — Socialinsider/Sprout;
- evidence threshold / suppress noise — Socialinsider/Sprout;
- small daily attention budget — Sprout;
- what + why + evidence + follow-up — Socialinsider/Sprout;
- persistent business truth — Flick;
- business-specific trend adaptation — Flick;
- first-party before generic priors — Later;
- bounded experiment primitive — Later;
- approval at irreversible boundary — Later/Flick/Sprout/Hootsuite;
- platform-specific honesty — Buffer;
- source traceability — Hootsuite;
- insight → action bridge — Buffer, adapted to typed Content handoff;
- deterministic workflow state — Metricool, outside Coach execution core.

Avoid:

- dashboard-first Coach;
- generic chat-only wrapper;
- static monthly calendar as strategy authority;
- viral-copy behavior;
- one specialist AI service per feature;
- user-configured Scout internals;
- autonomous public writes from Coach;
- full social-care inbox inside Coach;
- generation volume as primary value.

---

# 37. Normal daily/weekly Coach product direction

Normal user should not press “Analyze.”

A daily surface should generally be small:

- 0–3 decisions / meaningful changes;
- active experiments;
- required asset/approval;
- or `NO_ACTION`.

Decision card shape:

- Do this
- Why now
- Exact prescription
- Objective
- Evidence
- Confidence
- Freshness/expiry
- Required asset
- Test
- Measure
- Execution/handoff status

Conversation is a secondary follow-up surface:

- Why?
- Show examples.
- What changed?
- Give a lower-effort version.
- Give a no-face version.
- What did we learn from last test?
- What evidence matters?
- What would change this recommendation?

Weekly review should synthesize:

- what changed;
- what was tested;
- outcomes;
- hypotheses strengthened/weakened;
- lifecycle changes;
- do more / stop / test next;
- missing evidence;
- business-outcome movement.

Do not merely aggregate seven daily cards.

---

# 38. Measurement hierarchy

Measure the highest-authority observable objective.

## Exposure / consumption

Examples:

- reach;
- impressions;
- watch time;
- completion/retention.

## Intent / quality

Examples:

- saves;
- shares;
- replies;
- qualified comments;
- profile actions;
- DM starts.

## Business outcome

Examples:

- qualified lead;
- consultation;
- booking;
- purchase;
- repeat business;
- revenue where observable.

Do not optimize reach when the real objective and observable truth are booking/lead quality.

---

# 39. OPEN_EVAL items that should not block R9A

Do not turn these into a new research loop during action extraction:

- exact outlier formula;
- exact recurrence count;
- exact lifecycle windows;
- exact confidence formula;
- exact daily decision limit;
- exact recommendation expiry;
- exact experiment thresholds;
- exact timing policy parameters;
- exact multimodal provider/model;
- exact pricing;
- final coordinator ownership.

R9A should record which actions depend on these without solving all parameters.

R9B can map how they would be derived/evaluated.

R10 can decide the architecture once action/capability needs are clear.

---

# 40. What can be credibly claimed from completed research

The team can credibly say:

1. major late-2026 social intelligence / creator coaching / social management archetypes were researched;
2. multiple important competitor interiors were directly used, not only landing pages;
3. activation, evidence, recommendation, planning, approval, automation and business-model patterns are understood;
4. the market shift from dashboards toward proactive intelligence/agent follow-up is understood;
5. relative/account-context evidence is increasingly normal;
6. persistent business/brand context is increasingly normal;
7. automatic intelligence and approval-controlled execution coexist;
8. SMB simplicity and enterprise governance are commercially distinct strategies;
9. recurring user concerns include price, dashboard complexity, generic AI and execution reliability;
10. there is now one real human/manual Coach sample showing the specificity and labor burden of real-world service delivery.

Do **not** claim:

- every paid competitor feature was tested;
- all social accounts were connected;
- paid listening datasets were run;
- long-term recommendation quality was empirically compared;
- competitor private backend architecture is known;
- manual sample tactics are proven causal;
- Vitreum is already better before product/outcome evidence;
- R10 is complete.

---

# 41. Current product decision standard

The next model should repeatedly ask:

> “Does this action exist because independent evidence says a serious Coach needs it, or because one source happened to mention it?”

Then:

> “If it exists, is the value fixed, customer-derived, learned, experimental, prior-based, safety-based or still open?”

Then in R9B:

> “Can we actually do it end-to-end with current capabilities, and if not, what is the smallest missing primitive?”

This is the main defense against both shallow design and overengineering.

---

# 42. Repository workflow

Repository workflow authority:

- `.developer/PROJECT_POLICY.md`
- injected Developer GitRules
- live Shrimp

This Handoff is continuity, not a second task tracker.

Normal worker rules:

- stay on assigned branch/workspace;
- do not switch branches;
- do not mutate `dev`/`main`;
- commit/publish only this branch;
- do not integrate/deploy shared environments from this worker;
- preserve unrelated work;
- do not claim implementation/runtime state without current evidence.

For R9A/R9B, documentation/research artifacts are the intended output.

---

# 43. Exact new-chat start sequence

The next chat should:

1. open repository `vitreum`;
2. use branch `task/p1-07-1-growth-coach`;
3. read `HANDOFF_CURRENT.md`;
4. inspect live Shrimp;
5. confirm R9A `8891eafd-08ef-4386-8b13-4086904d443c` is next;
6. inspect current Git state;
7. read the mandatory R9A evidence corpus:
   - competitor KB;
   - 10 dossiers;
   - R7B/R7C as needed for deep evidence;
   - R8 Community;
   - R9 Trend/Content;
   - manual sample README/manifest/dossier/automation/evidence comparison;
   - all six manual source extracts;
8. execute R9A only;
9. create `VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md`;
10. verify completeness and recurrence counting;
11. stop and report before R9B unless the owner explicitly asks to continue.

Do not start R10.

---

# 44. R9A success condition

R9A is good enough when the owner can look at one document and answer:

- What are all the things a Coach actually does?
- Which actions are internal Coach reasoning vs customer prescription vs execution vs learning?
- Which successful products show each action/mechanism?
- Does the real manual Coach do it?
- Which external research supports or weakens it?
- How many **independent** sources repeat it?
- What exact source proves each occurrence?
- Which action variants were merged?
- Which numbers/times are real constants vs learned/experimental/prior/sample heuristic?
- Which actions are supported, contextual, experiment, open, rejected-default or not Coach-owned?
- Which actions are highest-priority because they recur most strongly?

If any mandatory source family was not checked, R9A is not complete.

---

# 45. R9B success condition

R9B is good enough when, for every frozen action, the owner can answer:

- What information does this action need?
- Where exactly does the information come from?
- Can Vitreum obtain it now?
- What reasoning is deterministic vs AI?
- Which bounded context owns execution?
- Can it be executed now?
- Does it require raw customer asset?
- Does it require approval/consent?
- Is it platform-sensitive?
- How is the result measured?
- What happens on failure or weak evidence?
- What capability is missing?
- What is the simplest quality-preserving way to close the gap?
- Is it worth supporting at <=5 customers?

When those answers exist for every action, R10 has the right input to finalize architecture.

---

# 46. Final strategic constraint

Do not optimize for “maximum features.”

Do not optimize for “maximum automation” regardless of risk.

Do not optimize for “minimum components” if quality becomes materially worse.

The goal is:

> **the smallest operational system that can perform the complete evidence-supported Coach job with high specificity, low customer labor, controlled external action, measurable outcomes and a real learning loop.**

That is the standard R9A → R9B → R10 must preserve.
