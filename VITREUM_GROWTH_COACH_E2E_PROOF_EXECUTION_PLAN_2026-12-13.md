# Vitreum Growth Coach — E2E Proof Execution Plan

**Date:** 2026-12-13
**Branch:** `task/p1-07-1-growth-coach`
**Purpose:** Post-R10 operational feasibility proof for the frozen 65 Growth Coach actions
**Scope:** proof-first validation only; no architecture reopening, no AI-provider selection, no unauthorized live social writes
**Current source authorities:** R9B E2E contract + R10 Gate-B architecture

**Task-granularity amendment (2026-12-13):** Shrimp is now consolidated to five execution tasks. The E0-E7 sections below remain conceptual proof gates, not separate Shrimp tasks. Canonical execution is: `P0 test bed + real inputs -> P1 A01-A20 -> P2 B01-B19 + Content -> P3 C01-C14 execution -> P4 D01-D12 + final 65/15 certification`. This five-task grouping supersedes the earlier eight-task/chunk scheduling language wherever the document discusses task granularity; the underlying proof requirements, route ownership and authorization rules are unchanged.

---

## 1. Owner objective

The next Growth Coach phase is not another research or architecture phase.

The only question is:

> For every frozen Coach action, do we actually have the required real inputs, processing capability, exact execution route, read-back/result and outcome path end-to-end? If not, what exact primitive is missing?

The 65 accepted actions remain frozen:

- A01-A20: intelligence/input/evidence and decision foundation
- B01-B19: recommendation/prescription/typed intent
- C01-C14: concrete execution/action
- D01-D12: outcome/attribution/learning

The 15 R9B negative guardrails remain mandatory.

---

## 2. AI rule for this proof phase

AI provider/model procurement is **not** on the critical path.

Assume that a capable purchased model/API can be obtained.

During feasibility proof, the assistant may act as a semantic stand-in for steps such as:

- selected-media interpretation;
- customer-specific adaptation;
- diagnosis;
- concise recommendation synthesis;
- contextual draft generation.

But this is only allowed when all source facts given to the semantic step are real, traceable inputs.

Every run must record:

- `semantic_mode = ASSISTANT_STANDIN` or `REAL_RUNTIME`.

A semantic stand-in can prove that the **overall action is technically feasible given a capable model**, but it must never be used to claim:

- production AI integration;
- live model/runtime proof;
- source facts that were not actually collected;
- execution that did not happen;
- outcome evidence that was not actually observed.

Production proof level and feasibility verdict stay separate.

---

## 3. Two independent result axes

### 3.1 Feasibility verdict

Every frozen action must end with exactly one of:

- `E2E_FEASIBILITY_PROVEN`
- `FEASIBLE_MISSING_PRIMITIVE`
- `PROVIDER_OR_PRODUCT_UNSUPPORTED`
- `ACCOUNT_STATE_BLOCKED`
- `NOT_FEASIBLE_WITH_CURRENT_ROUTE`

### 3.2 Production proof level

Keep the existing R9B proof hierarchy unchanged:

`SOURCE_CONTRACT -> UNIT_COMPONENT -> HOSTED_INTEGRATION -> LIVE_READ_ONLY -> LIVE_CONTROLLED_WRITE -> TRUE_VITREUM_E2E`

An action can therefore be:

> `E2E_FEASIBILITY_PROVEN` with `ASSISTANT_STANDIN`, while still **not** being `TRUE_VITREUM_E2E`.

This separation prevents overclaiming.

---

## 4. What counts as end-to-end for one action

For each action we must prove or explicitly block all of these links:

1. Required customer/business context exists.
2. Required public/first-party/raw input can really be acquired.
3. Identity, tenant and provenance are known.
4. Required deterministic transforms really run.
5. If semantic reasoning is needed, the exact real evidence can be supplied to the semantic layer.
6. Coach produces the correct typed recommendation/proposal.
7. Proposal does not bypass authorization.
8. Exact static execution plane exists for that subtype.
9. If execution is in scope and authorized, result/read-back can be observed.
10. Outcome can be captured or its absence represented explicitly.
11. Recommendation -> action -> result -> outcome lineage can be reconstructed.
12. Failure/NO_ACTION behavior works without hidden fallback.

If any link is missing, stop at that link and name the exact missing primitive.

---

## 5. Do not wait blindly for full productization

The existing tasks P1-04, P1-05, P1-06 and P1-07 are broader productization tasks.

They remain the authoritative owners of product code.

This proof program must **not** duplicate them and must **not** require their entire scope to finish before learning whether a Coach action is feasible.

Instead, for each shared domain we request/test only the minimum slice needed by the frozen actions.

Examples:

- Business Truth: prove approved/versioned facts and conversion path, not the whole Admin UX.
- Content: prove typed intent -> asset/package, not every future Content Studio feature.
- Measure: prove one replayable recommendation -> result -> outcome chain, not a complete analytics product.
- Coach: prove evidence/state/proposal lifecycle, not every future orchestration feature.

If the minimum slice does not exist, the proof result names the exact owning task/primitive required.

---

# 6. Shared proof gates

## E0 — Proof harness and verdict ledger

Create one machine-checkable result ledger for all 65 actions and 15 guardrails.

Every action run records:

- action ID;
- exact R9B definition;
- tenant/account role;
- fixture IDs;
- real input evidence references;
- source timestamps/IDs;
- semantic mode;
- deterministic steps;
- static execution route;
- authorization state;
- execution/read-back evidence;
- outcome evidence;
- production proof level;
- feasibility verdict;
- missing primitive/blocker if any.

No product capability is implemented in E0.

### Exit condition

65/65 action rows and 15/15 negative rows are representable before any action testing starts.

---

## E1 — Real public Scout acquisition

Purpose: prove the public Instagram input chain required by A02 and downstream trend/community actions.

Test:

- dedicated Scout identity availability;
- session/login reuse;
- explicit keyword/seed search;
- related-profile expansion;
- Reel/public-media reads;
- Persian/local discovery where relevant;
- stable account/media IDs;
- observed timestamps;
- public metadata;
- provenance/research lane;
- dedupe;
- restart;
- rate/challenge failure behavior;
- zero customer writes.

### Current known blocker

No dedicated Scout identity was present in the R9B QA inventory.

Never repurpose:

- `vitreum_1`
- `vitreum_2`
- `vitreum_customer`

If still absent, E1 finishes truthfully as an account-state blocker and identifies the owner-approved Scout-account prerequisite.

No fallback provider/browser mesh.

---

## E2 — First-party/Zernio live reads

Consume, do not duplicate, P1-04.6.

Materialize `FIRST_PARTY_FIXTURE_001` from accepted live read-only evidence:

- exact `vitreum_1` identity;
- account/profile/content reads;
- metrics/insights available to the current login/account type;
- stable IDs/timestamps;
- representative inbox/comment/mention reads where supported;
- `vitreum_customer` isolation;
- zero writes.

### Exit condition

Either the first-party fixture is real and traceable, or the exact unavailable source/subtype is recorded.

Do not infer support from OpenAPI existence alone.

---

## E3 — Minimum Business Truth / lead-handoff slice

Materialize `BT_FIXTURE_001` with real product-owned state:

- objective;
- offer/service;
- audience;
- geography/language;
- capacity;
- constraints/exclusions;
- approved claims;
- conversion path;
- contact/consent where applicable.

For C13/D03 also prove, if currently available:

- sandbox lead/booking destination;
- idempotent handoff;
- accepted/rejected result;
- business outcome reference.

If missing, name the exact P1-04-owned primitive.

Assistant semantic reasoning may interpret approved facts but cannot invent them, consent or availability.

---

## E4 — Minimum Content intent-to-asset slice

Use `CONTENT_ASSET_FIXTURE_001`.

Prove:

`typed authorized content intent -> source/raw asset -> generation/edit/render/QC -> stable asset/package identity`

Required:

- real asset identity/hash;
- provenance/rights;
- deterministic package identity;
- actual render/package output;
- no implicit publish.

Semantic/media interpretation can use the assistant stand-in.

Render/package evidence must come from real code/files.

If this chain cannot run, identify the exact P1-05 primitive instead of implementing the whole Content product inside the proof task.

---

## E5 — Minimum Coach state/proposal slice

Use real available BT/public/first-party fixtures.

Prove product-owned:

- normalized evidence refs;
- relationship/cooldown/saturation state;
- hypothesis;
- experiment identity;
- review condition;
- stop condition;
- recommendation version;
- expiry;
- NO_ACTION / insufficient-evidence path;
- B19 typed `PROPOSED_ONLY` intent;
- tenant isolation.

Assistant stand-in is allowed for semantic diagnosis/adaptation.

Required invariant:

> nothing proposed by Coach executes merely because the semantic layer suggested it.

If persistence/compilation is missing, name the exact P1-07 primitive.

---

## E6 — Minimum outcome / lineage / learning slice

Use `OUTCOME_FIXTURE_001`.

Prove at least one replayable chain:

`recommendation -> proposal -> authorization/handoff -> execution/result -> outcome -> review`

Required:

- platform outcome when available;
- relationship outcome when applicable;
- business outcome when available;
- observation window;
- raw provider metric separate from derived metric;
- `unknown` / `confounded` states;
- no false causality;
- experiment review;
- timing/tactic/target estimate update;
- stale recommendation suppression;
- explicit user feedback stored separately from business truth/outcome.

If missing, name the exact P1-06 primitive.

---

## E7 — Advanced proof chain

Do not duplicate existing tasks.

Consume:

1. P1-02.14 — read-only qualification;
2. P1-02.14A — deterministic actuator/playbooks;
3. P1-02.15 — controlled write only if separately started with fresh owner authorization.

Prove for the accepted Advanced family:

- exact actor/target;
- durable profile identity;
- one global runtime slot;
- direct canonical navigation;
- versioned deterministic playbook;
- semantic pre/post read-back;
- idempotency;
- challenge/re-auth/wrong-account fail closed;
- `UNKNOWN_OUTCOME` for ambiguous writes;
- no blind retry;
- no AI in execution;
- no private API;
- no Official/Browser fallback.

R9B mapping:

- P1-02.14: B15-B19, C06, C07, C11
- P1-02.14A: B15-B19, C06, C07, C10
- P1-02.15: B15-B19, C06, C07

A controlled live write is never automatically triggered by this proof plan.

---

# 7. Special blockers — truthful resolution, not forced implementation

## C04 — Story reply/reaction

Current category: provider/product-policy blocked.

Valid final results:

- exact supported Official route proven, or
- `PROVIDER_OR_PRODUCT_UNSUPPORTED`.

Do not convert it into an Advanced Browser action.

## C05 — Mention/tag / UGC permission/reshare

Test subtypes separately.

Mention reply/message support does not prove UGC reshare.

Unsupported reshare may remain `PROVIDER_OR_PRODUCT_UNSUPPORTED`.

No Browser fallback.

## C09 — Profile/content/audience mutation

Test the frozen subtypes separately:

- Instagram profile fields;
- existing-post metadata/pin;
- Close Friends/audience membership.

Do not treat generic provider connection-profile operations as proof.

Unsupported subtype remains unsupported.

## C14 — Scout feed/reference curation

Requires a dedicated internal Scout identity.

If none exists:

`ACCOUNT_STATE_BLOCKED`.

Do not repurpose customer/QA identities.

---

# 8. Action proof tranches

We will not attempt 65 actions in one giant run.

The stable family-level plan is A -> B -> C -> D, but actual execution turns are intentionally smaller.

## Tranche A — intelligence/input

### A1: A01-A10

- A01 business context/objective
- A02 public evidence refresh
- A03 first-party evidence refresh
- A04 normalization/dedupe/provenance
- A05 baselines/outliers
- A06 evidence sufficiency
- A07 media selection
- A08 media/mechanism understanding
- A09 pattern fingerprint/lifecycle
- A10 bottleneck diagnosis

Why first:

These establish whether we actually have the inputs needed by everything later.

### A2: A11-A20

- benchmark/gap analysis
- community target discovery
- eligibility/relevance/opportunity
- relationship/cooldown
- prioritization
- public-pattern adaptation
- controlled experiment
- daily/weekly decision
- NO_ACTION
- evidence/rationale explanation

Exit condition for A:

20/20 have terminal feasibility verdicts and traceable inputs. No later tranche may pretend missing A inputs exist.

---

## Tranche B — recommendations / typed intents

### B1: B01-B10

Content prescription through timing:

- concept;
- pillars/mix;
- hook/script/shot;
- Story sequence;
- format;
- interactive mechanic;
- proof/testimonial;
- CTA;
- offer/education angle;
- timing.

### B2: B11-B19

- original trend adaptation;
- repeat/repurpose;
- conversion/discoverability;
- collaboration;
- contextual interaction;
- follow;
- warm DM/mention/UGC permission;
- controlled relationship/content experiment;
- typed proposed execution/content intent.

Assistant semantic stand-in is particularly useful here.

But B proof is successful only if:

- all facts/evidence inputs are real;
- proposed intents are typed/versioned;
- `PROPOSED_ONLY` remains true;
- no recommendation self-executes.

Exit condition for B:

19/19 terminal feasibility verdicts.

---

## Tranche C — execution/actions

### C1: C01-C07

- generate/edit/render;
- schedule/publish;
- owned comment/inbound response;
- Story reply/reaction;
- mention/UGC family;
- external like/comment;
- follow/unfollow.

### C2: C08-C14

- outbound DM;
- profile/content/audience mutation;
- deterministic workflow;
- security/account chores;
- real-world raw input;
- booking/lead handoff;
- Scout curation.

For every C action:

- exact subtype;
- exact static route;
- authorization;
- idempotency;
- read-back;
- failure semantics.

Blocked actions are not failures of the proof program.

A truthful `PROVIDER_OR_PRODUCT_UNSUPPORTED` or `ACCOUNT_STATE_BLOCKED` is an acceptable completed proof result.

No hidden fallback.

Exit condition for C:

14/14 terminal feasibility verdicts.

---

## Tranche D — outcomes / learning

### D1: D01-D06

- first-party result;
- relationship result;
- business result;
- lineage/no false causality;
- experiment review;
- contextual performance comparison.

### D2: D07-D12

- timing estimates;
- tactic/target/content estimates;
- daily/weekly learning;
- next recommendation revision;
- stale suppression;
- explicit user feedback.

Exit condition for D:

12/12 terminal feasibility verdicts with replayable lineage where the action requires an outcome.

---

# 9. Final certification

After A/B/C/D:

## Coverage

- 65/65 frozen actions have terminal feasibility verdicts.
- 15/15 guardrails have negative proof.
- No action was omitted because its dependency was inconvenient.

## Truthfulness

For every `E2E_FEASIBILITY_PROVEN` action:

- required input sources are real;
- IDs/timestamps/provenance are traceable;
- deterministic processing actually ran;
- semantic stand-in use is explicit;
- static route is real;
- execution/read-back evidence is real where execution is required and authorized;
- outcome evidence is real/sandbox product evidence where outcome is required.

## Isolation

- `vitreum_1` / `vitreum_customer` cross-tenant negative proof where relevant.
- `vitreum_2` only as controlled external target where explicitly authorized.
- no Scout/customer identity substitution.

## Control

- no runtime route fallback;
- no provider/browser fallback;
- no semantic layer authorization;
- no blind side-effect retry;
- no unauthorized live write.

## Final output

One 65-row certification table:

`Action | Real inputs | Processing | Route | Execution/read-back | Outcome | Semantic mode | Production proof | Feasibility verdict | Exact blocker/evidence`

This table is the answer to the owner's original question:

> “Can Vitreum really perform this complete Coach job end-to-end, and exactly where can it not?”

---

# 10. Practical execution order from here

The recommended next turns are:

1. **E0** — create the proof harness/ledger.
2. **E1** — immediately check Scout/public-data reality and account-state.
3. **E2** — consume P1-04.6 when its live-read acceptance is actually green.
4. **E3 + E4** — inspect minimum Business Truth and Content slices; record exact missing primitives instead of building unrelated product scope.
5. **E5** — prove Coach state/proposal lifecycle using assistant semantic stand-in.
6. **E6** — prove minimum outcome/lineage loop.
7. **E7** — consume Advanced read-only/actuator evidence; controlled write remains separately authorized.
8. Run **A01-A10**.
9. Run **A11-A20**.
10. Run **B01-B10**.
11. Run **B11-B19**.
12. Run **C01-C07**.
13. Run **C08-C14**.
14. Run **D01-D06**.
15. Run **D07-D12**.
16. Final 65/65 + 15/15 certification.

A tranche does not need every broad product task to be complete.

It needs only the exact primitive that its frozen action requires.

---

# 11. Stop rules

Stop a specific action proof immediately when:

- required source data cannot be obtained;
- identity/tenant cannot be established;
- required subtype has no accepted route;
- execution would need unauthorized live write;
- result/read-back cannot be observed;
- outcome source does not exist;
- only a hidden fallback would make the action appear to work.

Record the blocker and continue with unrelated actions.

Do not “fix” a failed proof by silently expanding architecture.

---

# 12. Shrimp synchronization status

The plan was derived from current live Shrimp tasks and R9B/R10 authority.

During this planning turn, Shrimp task-creation helpers failed internally and later the Shrimp provider timed out.

Therefore:

- this document is the version-controlled proof plan;
- it does **not** replace Shrimp as task-state authority;
- the E0-E7 foundation tasks and A/B/C/D proof tranches must be synchronized into Shrimp when the provider is available;
- no task-creation success is claimed from the failed helper calls.

No implementation or live social write was started while creating this plan.
