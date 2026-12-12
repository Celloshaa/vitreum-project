# Vitreum Growth Coach — R9B E2E Test-Bed and Proof Plan

**Date:** 2026-12-12
**Branch:** `task/p1-07-1-growth-coach`
**Task:** `P1-07.1-R9B — Define E2E requirements and proof plan for every accepted Coach action`
**Task ID:** `9d9c16ed-8a65-41c0-8482-07f7a1f10543`
**Status:** **PLANNING FROZEN / ACTION RECORDS TO BE EXECUTED IN NEXT CHATS**

---

## 1. Objective

For every one of the 65 accepted Coach actions, R9B must answer: exact inputs/evidence, source of truth, acquisition, durable state, deterministic computation, AI use if justified, decision/proposal, authorization, exact execution/handoff plane, result capture, measurement, learning/revision, failure/NO_ACTION behavior, current Vitreum capability status, highest proven level, exact gaps/dependencies and exact proof procedure to reach real E2E.

R9B does **not** implement missing capabilities and does **not** start R10.

---

## 2. Frozen semantic input

Canonical semantic authority:

- `VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md`
- `VITREUM_GROWTH_COACH_ACTION_COMPLETENESS_AUDIT_2026-12-11.md`
- `VITREUM_GROWTH_COACH_ACTIONS_VIEW_2026-12-11.html`

R9A2 certified:

- **65 positive canonical actions**: A01–A20, B01–B19, C01–C14, D01–D12;
- **15 rejected/default-negative patterns**: R01–R15.

R9B maps feasibility/proof to this contract; it does not rewrite the contract to fit implementation.

---

## 3. Current dependency reality at R9B start

### Zernio provider contract

`P1-04.5` is **COMPLETED**.

Accepted authority:

- dev source `2c0fe7d9ec772ef930125a357fbe64b454497cc6`;
- live OpenAPI `2.20261212.171027`;
- SHA-256 `c9b96ade33cbe288dcb49810ccf218468a407a3315add3a19b5ad7394019bea0`;
- 1262 provider operations / 897 paths;
- 136 included Instagram Social operations / 65 explicit exclusions;
- full typed/lossless projection and capability/prerequisite artifacts accepted;
- hosted Zernio verification succeeded.

Consume:

- `research/p1-04-5-zernio-completeness/ZERNIO_OPENAPI_AUTHORITY.md`
- `research/p1-04-5-zernio-completeness/zernio_instagram_operation_manifest.json`
- `research/p1-04-5-zernio-completeness/ZERNIO_FULL_PROJECTION_COVERAGE.json`
- `research/p1-04-5-zernio-completeness/ZERNIO_GROWTH_COACH_CAPABILITY_MATRIX.json`
- `research/p1-04-5-zernio-completeness/ZERNIO_GROWTH_COACH_HANDOFF.md`

Provider contract/component proof is authoritative, but must not be upgraded to live-account proof without runtime evidence.

### Zernio runtime/live acceptance

`P1-04.6` is **IN_PROGRESS**.

The verified Zernio baseline is integrated/deployed to Development and Development is healthy, but broader live acceptance/runtime handoff is not complete. Any action needing real live Zernio behavior stays at the exact achieved proof level until P1-04.6 evidence exists.

### Advanced Interaction

`P1-02.14` read-only live qualification is **PENDING**.

`P1-02.14A` deterministic Advanced actuator is **PENDING / PLANNED**.

Authorities:

- `VITREUM_GROWTH_COACH_ADVANCED_INTERACTION_EXECUTION_PLAN_2026-12-12.md`
- `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md`

Therefore external Advanced write actions are not implemented/live-proven. R9B defines requirements/proof and records dependencies; it must not pretend the actuator exists.

---

## 4. Shared test-bed topology

Use one stable topology for the whole program.

### QA Instagram identities

Current authorized identities:

- `vitreum_1`
- `vitreum_2`
- `vitreum_customer`

No older aliases.

### Assigned roles

#### `vitreum_1` — primary customer / actor

- subject of Business Truth and strategy;
- primary official Zernio-connected identity when live proof is authorized;
- primary Advanced durable-profile identity after required read-only qualification;
- actor for controlled writes only when the owning task explicitly authorizes them.

#### `vitreum_2` — controlled external target / peer

- controlled peer/competitor/creator-like target;
- owner of known target profile/post/Reel when needed;
- controlled source/recipient for comment/message/mention/relationship scenarios when explicitly authorized.

#### `vitreum_customer` — isolation/control identity

- tenant/account isolation;
- wrong-account negative tests;
- control evidence where an independent identity is needed;
- proof of no cross-customer leakage.

### Human roles

**Business Owner / Customer** owns business facts, objectives, permissions, approvals, corrections, explicit write authorization and missing real-world assets.

**Operator / Test Controller** owns fixture setup, QA sequencing, stop decisions, evidence capture and cleanup verification. The operator may not silently repair product state during proof.

### Service roles

- Business Truth / Knowledge authority;
- Growth Coach;
- Zernio Official Social plane;
- Advanced Interaction plane;
- Content Studio;
- Admin/CRM/Conversation plane;
- Measurement/Attribution spine;
- managed external AI provider;
- human approval/policy plane.

---

## 5. Shared deterministic fixtures

Wave 0 identifies or creates reusable fixtures. Reuse existing fixtures when equivalent.

### `BT_FIXTURE_001`

Stable non-secret Business Truth: objective, offer/service, audience, geography/language, capacity, exclusions, conversion goal and brand/content constraints.

### `PUBLIC_EVIDENCE_FIXTURE_001`

Frozen public evidence bundle: candidate accounts, posts/Reels, timestamps, legitimate visible metrics, audio/format/context references and provenance URLs.

### `FIRST_PARTY_FIXTURE_001`

Controlled first-party account/content/metric history for `vitreum_1` with known expected values for baseline/outlier/timing/learning tests.

### `CONTENT_ASSET_FIXTURE_001`

Representative image/video/caption/Story/Reel input package for Content Studio handoff tests.

### `RELATIONSHIP_FIXTURE_001`

Controlled target classes, prior interactions, relationship stage, cooldown/saturation, pending/recent actions and expiry.

### `OUTCOME_FIXTURE_001`

Known controlled content metrics, relationship progression, qualified lead/booking/business outcome and explicit user feedback. It proves mechanics, not tactic efficacy.

### `AI_FIXTURE_001`

- deterministic mocked/recorded response for component proof;
- managed external AI call with bounded contract for integration/E2E where AI is genuinely required.

AI output never becomes Business Truth automatically.

### Clock/freshness fixture

Controllable timestamps for freshness, cooldown, expiry, experiment review and stale-recommendation tests.

---

## 6. Static route ownership

Every side-effect subtype gets exactly one execution plane and `noFallback=true`.

Never implement `official -> browser fallback` or `browser -> official fallback`.

Known current distinctions:

- customer-owned media comment/reply/moderation/private-reply: Official Social only when current provider evidence supports the exact subtype;
- external-target comment/reply: Advanced Interaction under current architecture;
- external media like/unlike: Advanced Interaction;
- strategic follow/unfollow: Advanced Interaction;
- publishing: Official Social when supported by current Zernio product path;
- Content Studio asset generation/editing is not an Instagram execution route;
- internal Scout/research curation is not customer engagement.

For other C-layer actions, assign the route only from current evidence. Unsupported provider capability is not automatically reassigned to Advanced.

Conflicting new evidence becomes `ROUTE_DECISION_CONFLICT`, not a silent route change.

---

## 7. Proof levels

Every action records current highest proof and required acceptance proof.

- `SOURCE_CONTRACT` — authoritative requirement/provider contract only.
- `UNIT_COMPONENT` — deterministic local/component proof.
- `HOSTED_INTEGRATION` — real Vitreum components integrated in hosted environment without required live external side effect.
- `LIVE_READ_ONLY` — exact owner-authorized live identity/state read with zero write.
- `LIVE_CONTROLLED_WRITE` — fresh owner-authorized controlled external mutation with exact target, read-back, audit/idempotency and known cleanup/result state.
- `TRUE_VITREUM_E2E` — complete required product chain through actual Vitreum boundaries: input/evidence -> acquisition -> state -> computation/reasoning -> decision/proposal -> authorization -> execution/handoff where required -> result -> measurement -> learning/failure semantics.

Not every action requires a write for TRUE_VITREUM_E2E. A side-effect action cannot skip controlled-write proof and still be called true E2E.

Product-mechanics proof is not proof of causal growth efficacy.

---

## 8. Capability status vocabulary

Use exactly:

- `IMPLEMENTED_AND_LIVE_PROVEN`
- `IMPLEMENTED_COMPONENT_PROVEN_ONLY`
- `EXISTS_BUT_UNPROVEN`
- `NEEDS_BOUNDED_IMPLEMENTATION`
- `BLOCKED_BY_CONNECTION_METHOD`
- `BLOCKED_BY_ACCOUNT_STATE`
- `DEPENDS_ON_OTHER_TASK`
- `PROVIDER_UNAVAILABLE_BY_PRODUCT_POLICY`
- `PROVIDER_UNAVAILABLE`
- `NOT_CURRENTLY_PRACTICAL`
- `NOT_TESTED`

Do not infer stronger status from source presence.

---

## 9. Capability Reality Ledger

Pass 0 builds one reusable ledger before action scoring. Each row records:

- capability ID/name;
- bounded-context owner;
- source files/interfaces;
- implementation presence;
- hosted/component proof;
- live read-only proof;
- controlled-write proof;
- account/login/provider prerequisites;
- authorization prerequisite;
- relevant action IDs;
- status vocabulary value;
- evidence pointers;
- blocking task IDs;
- next proof required.

Minimum families:

1. tenant/session/identity;
2. Business Truth/Knowledge persistence/version/approval;
3. public research acquisition;
4. first-party Instagram reads/metrics;
5. evidence normalization/provenance/dedupe;
6. deterministic analytics/baselines/outliers/freshness;
7. media semantic understanding;
8. pattern/trend lifecycle;
9. community discovery/classification/relationship state;
10. prioritization/experiment state;
11. managed external AI reasoning/drafting;
12. typed proposed directive/intent;
13. human/policy authorization;
14. Content Studio handoff/generation/edit/render;
15. Zernio publishing;
16. Zernio owned comments/inbox/messages/mentions as actually supported;
17. Advanced browser profile/session/route substrate;
18. Advanced deterministic actuator/playbooks;
19. profile/audience-surface mutation;
20. booking/lead/CRM handoff;
21. content/account/relationship/business outcome capture;
22. attribution lineage;
23. learning state/recommendation revision;
24. explicit user feedback;
25. audit/observability/idempotency/failure state.

Action records reference ledger capabilities instead of re-investigating subsystems 65 times.

---

## 10. Per-action E2E record schema

Every A01–D12 record uses the same schema.

### Identity
- action ID/title;
- frozen semantic definition;
- layer/actor/status/priority.

### Trigger/completion
- trigger;
- desired product outcome;
- exact completion condition.

### Preconditions
- tenant/account/profile state;
- connections/logins;
- permissions/approval;
- source freshness;
- prior relationship/content/experiment state.

### Inputs/authority
For every input: name, source of truth, acquisition method, freshness and provenance.

### State
- durable state;
- bounded-context owner;
- identity/correlation keys.

### Deterministic computation
- normalization/filtering/ranking/formulas/state machine;
- invariants;
- explicit model-prohibited work.

### AI reasoning
If justified: why needed, bounded input, typed output, validation/evaluation and failure semantics. Otherwise: `AI: NONE`.

### Decision/proposal
- output;
- evidence refs;
- uncertainty;
- NO_ACTION branch.

### Authorization
- owner;
- approval level;
- policy gates;
- idempotency source.

### Execution/handoff
- execution yes/no;
- typed action kind;
- assigned plane exactly one;
- `noFallback=true`;
- exact target/reference contract;
- downstream interface/task dependency.

### Result capture
- success/read-back;
- typed failure/unknown outcome;
- audit record.

### Measurement/learning
- metric/outcome source;
- attribution lineage;
- review condition;
- state update/revision.

### Failure/recovery
- missing/stale evidence;
- provider/account/browser failure;
- AI failure;
- authorization denial;
- ambiguous outcome;
- retry/no-retry rule.

### Current capability reality
- ledger capability IDs;
- status per required capability;
- highest current proof;
- blockers/tasks.

### Exact proof procedure
- fixture/accounts;
- setup;
- procedure;
- expected observable result;
- negative/failure tests;
- cleanup;
- evidence persisted;
- proof level achieved if green.

### Acceptance verdict
One of:
- operational now at required proof level;
- operational after proof only;
- feasible after bounded implementation;
- dependency-blocked;
- provider/product-policy blocked;
- account-state blocked;
- not currently practical.

No vague `possible`/`probably` verdicts.

---

## 11. Guardrail records R01–R15

For each rejected/default-negative pattern record:

- prohibited/default-negative behavior;
- reason rejected;
- positive actions it can contaminate;
- deterministic guard/policy;
- fixture;
- negative proof procedure;
- expected blocked/NO_ACTION outcome;
- audit evidence.

Handle these in Pass 4.

---

## 12. Multi-chat execution program

Do **not** attempt all 65 records in one huge chat. Do **not** use 65 separate chats.

### Pass 0 — Test bed + Capability Reality Ledger

- verify live branch/task state;
- build/refresh Reality Ledger;
- lock fixtures/accounts/roles;
- consume P1-04.5 provider packet;
- consume P1-04.6 runtime packet if available, otherwise mark live-dependent capabilities blocked;
- inspect Browser/Advanced, Content, Admin/CRM, Measurement and AI/Knowledge source/proof;
- create canonical `VITREUM_GROWTH_COACH_E2E_REQUIREMENTS_2026-12-11.md` global sections + 65-record index.

### Pass 1 — A01–A20

20 intelligence/decision records: Business Truth, evidence, provenance, baselines, media understanding, trend lifecycle, community discovery/state, prioritization, experiment definition, brief/NO_ACTION/rationale.

### Pass 2 — B01–B19

19 prescription records: content/Story/CTA/offer/profile/collaboration/community prescriptions, warm relationship continuation, experiments and typed proposed intent. Verify AI-vs-deterministic boundaries and handoff contracts, not external mutation.

### Pass 3 — C01–C14

14 execution/downstream records: Content Studio, publish, owned comments/inbox, Story/mention/UGC, external Advanced interaction, DM/outreach, profile/audience mutation, triggers, security chores, raw assets, booking/lead handoff and internal Scout curation. Freeze static route ownership per subtype.

Dependency-blocked rows are valid if P1-04.6 / P1-02.14 / P1-02.14A / P1-02.15 are incomplete; state the exact gap rather than waiting.

### Pass 4 — D01–D12 + R01–R15

12 measurement/learning records + 15 guardrails: result capture, relationship/business outcomes, attribution, experiment review, estimates, timing/tactic learning, recommendation revision/expiry, feedback and rejected-default blocking.

### Pass 5 — Final reconciliation

- exactly 65 positive records;
- exactly 15 guardrail records;
- no missing capability refs;
- no contradictory routes/fallback;
- no component proof mislabeled live;
- no blocked dependency mislabeled operational;
- full dependency/gap matrix;
- prioritized proof/implementation backlog;
- counts by verdict/status/proof level;
- R9B completion recommendation.

Do not start R10 in this same completion turn under current authority.

---

## 13. Why this order

`A intelligence -> B prescription -> C execution -> D measurement/learning`

A establishes shared evidence/state primitives. B reuses A to prove decision/proposal contracts. C reuses typed intents and freezes execution ownership. D reuses action/result identities to close the loop. The Reality Ledger avoids repeated subsystem investigation.

---

## 14. Live-write policy

R9B is requirements/proof planning, not blanket authorization for live writes.

- source/component/hosted tests: within task scope;
- live read-only: only where the owning task already authorizes it and prerequisites are green;
- live write: never solely because R9B wants proof.

For write actions, specify the exact controlled-write proof and record `DEPENDS_ON_OTHER_TASK` until the designated qualification task and fresh owner authorization allow it.

First real controlled Advanced write belongs to P1-02.15.

---

## 15. Isolation and cleanup

Every proof procedure states cleanup.

- no duplicate provider connection creation;
- no silent account switching;
- no silent route switching;
- no browser/runtime fallback;
- no external write on uncontrolled third parties;
- prefer `vitreum_2` as controlled external target;
- use `vitreum_customer` for isolation/negative checks;
- preserve durable session state unless testing recovery;
- unique correlation IDs for generated fixtures;
- created content/messages/comments/relationship state gets explicit cleanup or expected persisted-state record;
- unknown write outcome is never blindly retried;
- secrets never enter Markdown/test evidence.

---

## 16. Evidence per action/pass

Minimum pointers:

- source file/interface/task;
- hosted CI/test evidence;
- provider capability row if relevant;
- runtime/live evidence if present;
- blocking task ID if absent;
- fixture/correlation IDs for performed proof.

A plan is not proof of implementation.

---

## 17. R9B completion gate

R9B completes only when:

1. 65/65 accepted action records exist.
2. 15/15 guardrail records exist.
3. Every action maps input -> evidence -> state -> computation/AI -> decision -> authorization -> execution/handoff -> result -> measurement -> learning -> failure -> proof.
4. Reality Ledger covers every referenced capability.
5. Every side-effect subtype has exactly one plane and `noFallback=true`.
6. Owned-media comments and external-target comments are not conflated.
7. Provider/login/account prerequisites are explicit.
8. Capability/proof status is evidence-backed.
9. Missing capabilities use exact status vocabulary.
10. Dependency/gap matrix is complete.
11. Prioritized implementation/proof backlog exists.
12. No implementation is smuggled into R9B merely to make a row green.
13. No live write is claimed without controlled-write evidence.
14. R9A2 semantics remain unchanged.
15. R10 is not started in the same completion turn.

---

## 18. Immediate next-chat instruction

Execute **Pass 0 first**. If Pass 0 is complete and context remains manageable, continue directly into **Pass 1 A01–A20**.

Do not jump to C-layer live interaction. Do not wait for every external dependency; record dependency-blocked proof honestly and continue independent rows.
