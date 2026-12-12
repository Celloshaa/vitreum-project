# Vitreum Growth Coach — R8A Self-Managed Feasibility and Operational Readiness Audit

Date: 2026-12-10
Branch: `task/p1-07-1-growth-coach`
Shrimp: `4ad2b9b2-d50e-4c77-add1-a1e4fe4bd7ec`
Status: **cross-cutting feasibility audit — no production implementation, no live Instagram writes**

> **Current authority note — 2026-12-10:** R8A's feasibility conclusions remain valid, but implementation interpretation is refined by `VITREUM_GROWTH_COACH_MECHANISM_AI_BOUNDARY_REFINEMENT_2026-12-10.md` (R8B): no local AI; small Python Browser/Scout services are acceptable and do not require premature rewrite; separate OCR/STT/cut/vector/embedding technologies are not Phase-1 defaults; and exact external AI provider/model remains OPEN under P1-03.3.

---

# 1. Audit question

The owner asked a narrower and stricter question than the previous research tasks:

> Are the self-built/self-managed conclusions from R1 through R8 actually implementable with Vitreum's real code, infrastructure and operating constraints, or are some of them only conceptual?

This audit excludes the obvious question "can a managed third-party provider do it?" and focuses on:

- one disposable Scout using instagrapi;
- public Instagram discovery;
- niche/community graph construction;
- evidence storage and provenance;
- creator-relative outliers;
- trend recurrence/lifecycle;
- audio history;
- selected-Reel understanding integration;
- Community Intelligence;
- first-party outcome joins;
- proposal generation;
- learning;
- authorization and live Advanced execution;
- early-scale infrastructure.

---

# 2. Audit verdict

## 2.1 Short answer

**Yes: the core self-managed Coach architecture is technically implementable at Vitreum's early scale.**

But the correct statement is **not**:

> "Everything we researched is already operational."

The correct statement is:

> **Most intelligence capabilities are feasible with bounded implementation on top of foundations Vitreum already has; several foundations are already implemented and tested; four major production prerequisites remain incomplete; and a small number of historical claims must be explicitly superseded or demoted.**

---

## 2.2 Overall status

### GREEN — implemented/proven foundation

Already present in current source/test evidence:

- modern .NET/React product shell;
- PostgreSQL-backed Social bounded context;
- official Instagram account binding;
- signed inbound social webhook ingestion;
- inbound event dedupe/idempotent persistence;
- tenant-correct event routing;
- Advanced Browser bridge/service;
- durable per-customer Chromium profile machinery;
- one logical active browser slot;
- fail-closed browser route behavior;
- historical Community scheduler with:
  - idempotent enqueue;
  - priority ordering;
  - single-runtime lease;
  - stale-lease recovery;
  - not-before;
  - expiry;
  - heartbeat;
  - sequential multi-customer dry-run.

These are real implementation assets, not research-only ideas.

### GREEN/AMBER — feasible with bounded implementation

Not present as final product code, but no fundamental technical blocker exists:

- instagrapi Scout worker;
- public-account/media observation store;
- source normalization/provenance;
- niche graph;
- candidate/account classification;
- creator baseline/outlier calculations;
- audio observation history;
- recurrence clustering;
- trend lifecycle;
- Community target/opportunity ranking;
- relationship state;
- proposal generation;
- structured Coach daily plan;
- customer-specific simple timing learner;
- outcome-based learning from available events/labels.

### AMBER — feasible but blocked by explicit prerequisite work

- selected Reel multimodal understanding:
  - technically feasible;
  - exact AI provider/model/runtime authority is currently OPEN under P1-03.3;
  - representative Persian/video eval still required.
- broad Zernio first-party metrics/events/actions:
  - Zernio REST v2 transport/connect P1-04.4A is completed on the parallel branch;
  - P1-04.4B operating plane is pending;
  - P1-04.4C contract-drift/finalization is pending.
- durable Advanced cross-host profile continuity:
  - mechanism exists;
  - P1-02.13 proof is pending.
- live Advanced LIKE/FOLLOW/COMMENT actuator:
  - P1-02.14A is explicitly pending.
- live real-account Advanced qualification:
  - P1-02.14 is pending.

### RED — not valid to claim as an operational capability

The following must **not** be claimed:

- global Instagram trend truth from one Scout;
- complete Instagram-wide audio usage counts;
- guaranteed discovery of every relevant account;
- an algorithmically neutral all-niche Explore/Reels feed;
- production-proven Persian discovery/understanding quality;
- production-proven live Scout reliability under Vitreum credentials;
- live automated Advanced LIKE/FOLLOW/COMMENT today;
- cross-host Browser profile restore as already proven;
- revenue/booking attribution automatically available from Instagram/Zernio;
- exact AI model "Gemini 4 Hydrogen" as current architecture authority;
- fixed daily interaction quotas;
- universal best posting/interaction time.

---

# 3. Persistence and authority audit

## 3.1 R1-R8 artifacts are all present

Confirmed on the current branch:

1. `VITREUM_GROWTH_COACH_GATE_A_RESEARCH_2026-12-09.md`
2. `VITREUM_GROWTH_COACH_VIRLO_DUE_DILIGENCE_2026-12-09.md`
3. `VITREUM_GROWTH_COACH_SELF_MANAGED_SCOUT_RESEARCH_2026-12-09.md`
4. `VITREUM_GROWTH_COACH_WEB_SESSION_VS_SECOND_LOGIN_2026-12-09.md`
5. `VITREUM_GROWTH_COACH_PROVIDER_INDEPENDENCE_RESEARCH_2026-12-09.md`
6. `VITREUM_GROWTH_COACH_REEL_UNDERSTANDING_TOOLS_2026-12-09.md`
7. `VITREUM_GROWTH_COACH_COMPETITOR_PRODUCT_STUDY_2026-12-09.md`
8. `VITREUM_GROWTH_COACH_COMMUNITY_INTELLIGENCE_RESEARCH_2026-12-09.md`

Shrimp confirms R1 through R8 are completed.

R9 and R10 are pending.

This R8A audit was added explicitly before R9.

---

# 4. Corrections / supersessions found by the audit

The historical research files are preserved as research history. This audit records which conclusions remain current.

## 4.1 R3 Browser fallback/repair references are superseded

R3 originally recommended:

- instagrapi primary;
- Browser for auth/challenge/protocol repair;
- optional browser-session JSON extraction for gaps.

The owner later explicitly rejected fallback acquisition complexity.

R5 correctly records the current binding decision:

```text
one disposable general Scout
  -> instagrapi/private-mobile structured acquisition only
  -> normalized Vitreum evidence history
  -> Vitreum intelligence
```

Therefore:

- Browser is **not** a Coach public-acquisition fallback;
- web GraphQL is **not** a fallback;
- managed trend provider is **not** a fallback;
- Scout failure means fail/pause/repair the same instagrapi path.

This is correctly recorded in R5 and must override older R3 alternative-path language.

---

## 4.2 R3 implementation assumption "backend already Python" is stale

R3 said a REST sidecar was unnecessary partly because the current backend was already Python.

Current product source shows:

- modern backend = .NET / ABP / PostgreSQL;
- frontend = React;
- Python still exists for the Advanced browser/runtime and historical research modules.

Therefore the exact implementation assumption was wrong/stale.

### Does this invalidate instagrapi?

No.

The repository already packages/uses a Python runtime for the Advanced browser bridge, and the existing PoC Python environment already has instagrapi in its requirements.

The simplest credible implementation is:

```text
.NET product backend
       |
       | narrow internal contract / job
       v
dedicated Python Scout worker
       |
       v
instagrapi
```

Important:

- Scout must be a separate logical worker from customer Advanced browser ownership;
- it does not require a browser farm;
- it does not require a second server;
- it does not require a GPU;
- it should not directly mutate canonical product state without a narrow contract.

This is a bounded integration change, not a new infrastructure family.

---

## 4.3 Current canonical project dependency does not yet include instagrapi

Root `pyproject.toml` currently declares:

- mcp;
- numpy;
- pillow;
- pydantic.

It does **not** include instagrapi.

However:

`poc/instagram_connection/requirements.txt`

already includes instagrapi, because the Python Instagram/browser qualification environment used it historically.

Current upstream instagrapi is 3.2.26; the PoC pin is older.

Implementation requirement:

- add instagrapi to the canonical Scout/runtime packaging;
- upgrade/test against current 3.2.x rather than silently reusing the old PoC pin;
- keep Scout dependency ownership explicit.

---

## 4.4 R6 exact model selection is no longer implementation authority

R6 selected:

> Gemini 4 Hydrogen

as the current native-video candidate.

But Shrimp P1-03.3 records a later owner-level AI decision:

- use purchased external AI APIs;
- no local/self-hosted AI;
- exact provider/model/reseller is OPEN;
- AI Runtime topology is OPEN;
- provider fallback topology is OPEN/deferred;
- preserve provider-neutral capability requirements and deterministic authority boundaries.

Therefore:

### Still valid from R6

- one native-video multimodal call is the preferred **capability shape**;
- no local GPU;
- no local video model;
- selected candidate media goes to external managed AI;
- output should be structured;
- transcript/on-screen text/hook/scenario/edit/visual/audio-role/CTA are product requirements;
- exact Instagram audio identity remains deterministic platform metadata.

### Not currently authoritative

- Gemini 4 Hydrogen as the production-selected model;
- Gemini-specific request parameters/schema as frozen product contract.

R9/R10 must respect P1-03.3.

---

## 4.5 R8's Zernio endpoint-agnostic decision was correct

R8 explicitly avoided freezing legacy Zernio endpoints because another branch is upgrading to REST API v2.

Current Shrimp status:

- P1-04.4A Zernio v2 transport/connect = completed;
- P1-04.4B operating plane/events/rate limits/idempotency = pending;
- P1-04.4C contract drift/final report = pending.

Therefore R8 correctly models:

`Zernio/official plane = first-party capability/outcome source where supported`

without claiming exact v2 routes before that work is integrated.

---

## 4.6 Cross-host profile portability is mechanism-proven, not acceptance-proven

Current source contains:

- portable encrypted profile artifacts;
- transient cache/lock exclusion;
- checkpoint/restore behavior;
- per-customer durable profile roots.

Tests prove local stop/reactivation continuity.

But:

P1-02.13 — cross-host restore proof — is pending.

Therefore:

> profile portability is technically implemented, but cross-host production continuity is **not yet accepted/proven**.

---

# 5. Current instagrapi feasibility revalidation — 2026-12-10

Current upstream version:

`3.2.26`

Recent release activity continues through December 2026.

Current upstream docs expose the main read/discovery surfaces R3/R5 depend on:

- `chaining()`;
- `fetch_suggestion_details()`;
- `discover_recommended_accounts_for_category_v1()`;
- `user_suggested_profiles()`;
- `user_related_profiles_gql()`;
- user/profile lookup;
- user media/Reels;
- media search;
- account search;
- Reel search;
- hashtag media;
- location/place search/media;
- comments;
- media metadata;
- stories;
- DMs;
- like/follow;
- Close Friends primitives.

Current changelog also shows:

- active fixes for search;
- location identity;
- GraphQL;
- CAA/login;
- sessions;
- media parsing;
- direct messaging.

This supports the conclusion:

> the acquisition surfaces are real and current, but the protocol is actively changing.

---

# 6. instagrapi operational reality

Upstream best-practice documentation explicitly requires:

- saved session reuse;
- stable device/session identity;
- stable network/proxy identity where needed;
- read/write separation;
- bounded concurrency;
- backoff;
- explicit handling of 429/PleaseWait/FeedbackRequired;
- stop/freeze on repeated anti-abuse states;
- manual handling for some challenge paths.

Current open issues include:

- login/version failures;
- fresh-session `login_required`;
- search 404s;
- missing media-grid responses;
- intermittent Direct errors.

Therefore:

### Data feasibility

**YES**

### Engineering feasibility for <=5 customers

**YES**

### "Install library and forget it"

**NO**

### Required Vitreum Scout operations layer

- encrypted/safe account secret retrieval;
- persisted instagrapi settings/session;
- stable device profile;
- network/proxy configuration if used;
- per-account state;
- per-method error classification;
- bounded concurrency;
- backoff/cooldown;
- challenge state;
- manual-recovery flag;
- parser/version telemetry;
- current library version telemetry;
- visible stale/failure state.

---

# 7. Capability-by-capability feasibility matrix

Legend:

- **PROVEN** = current code/tests already prove the foundation.
- **BOUNDED BUILD** = no fundamental blocker; normal implementation work.
- **PREREQUISITE** = feasible but an explicit project prerequisite is pending.
- **NOT CLAIMABLE** = cannot honestly promise with current evidence.

| Capability | Data/API feasibility | Current Vitreum implementation | Verdict |
|---|---|---|---|
| One disposable Scout account | yes | not productized | BOUNDED BUILD |
| Persist Scout session/device | yes | browser profile patterns exist; instagrapi session store absent | BOUNDED BUILD |
| Account/profile search | yes | absent in Coach | BOUNDED BUILD |
| Related/suggested accounts | yes | absent | BOUNDED BUILD |
| Category-related accounts | yes | absent | BOUNDED BUILD |
| Reel/media search | yes | absent | BOUNDED BUILD |
| Hashtag discovery | yes | absent | BOUNDED BUILD |
| Location/place discovery | yes | absent | BOUNDED BUILD |
| Creator recent media | yes | absent | BOUNDED BUILD |
| Public comments/context | yes | absent | BOUNDED BUILD |
| Observed audio metadata | yes where returned | absent | BOUNDED BUILD |
| Global audio usage truth | no | none | NOT CLAIMABLE |
| Personalized Explore sample | yes | absent | BOUNDED BUILD, secondary only |
| Neutral all-niche Explore feed | no | none | NOT CLAIMABLE |
| Evidence normalization | yes | Coach-specific store absent | BOUNDED BUILD |
| Provenance/version tracking | yes | patterns exist; Coach store absent | BOUNDED BUILD |
| Public identity dedupe | yes | absent for Coach | BOUNDED BUILD |
| Persistent public observation history | yes | absent | BOUNDED BUILD |
| Niche/business graph | yes | semantics defined, persistent graph absent | BOUNDED BUILD |
| Customer-scoped relationship graph | yes | absent | BOUNDED BUILD |
| Creator baseline | yes from observed history | absent | BOUNDED BUILD |
| Relative outlier calculation | yes | absent | BOUNDED BUILD |
| Recurrence clustering | yes | absent | BOUNDED BUILD |
| Trend lifecycle | yes after history exists | absent | BOUNDED BUILD + DATA ACCRUAL |
| Audio velocity | yes inside observed corpus | absent | BOUNDED BUILD + DATA ACCRUAL |
| Exact global trend rank | no | none | NOT CLAIMABLE |
| Selected media download/cache | technically yes for observed media | no Coach pipeline | BOUNDED BUILD |
| Native-video AI analysis | yes in principle | no canonical AI runtime wiring | PREREQUISITE P1-03.3/procurement |
| Persian transcript/OCR quality | technically plausible | no representative eval | NOT YET PROVEN |
| Hook/scenario/visual fingerprint | yes via selected AI | absent | PREREQUISITE + BOUNDED BUILD |
| Trend fingerprint clustering | yes | absent | BOUNDED BUILD |
| Community target classification | yes | dry-run prototype only | BOUNDED BUILD |
| Hard eligibility gates | yes | some prototype semantics | BOUNDED BUILD |
| Durable relevance T3-T0 | yes | prototype only | BOUNDED BUILD |
| Fresh opportunity O3-O0 | yes | prototype only | BOUNDED BUILD |
| NO_ACTION | yes | already represented in prototype | PROVEN SEMANTIC FOUNDATION |
| Relationship state machine | yes | not persisted | BOUNDED BUILD |
| Saturation/cooldown state | yes | scheduler primitives exist; final policy absent | BOUNDED BUILD |
| Comment/DM draft generation | yes with AI API | no canonical AI wiring | PREREQUISITE |
| Proposed action/directive | yes | dry-run CommunityDirective exists | PROVEN CONCEPT / BOUNDED PRODUCTIZATION |
| Idempotent action queue | yes | SQLite prototype proven | PROVEN FOUNDATION |
| Single execution slot lease | yes | scheduler + Browser prove pattern | PROVEN FOUNDATION |
| Tenant-bound official identity | yes | modern Social backend implemented/tested | PROVEN |
| Signed inbound message events | yes | modern backend implemented/tested | PROVEN |
| Inbound event dedupe | yes | implemented/tested | PROVEN |
| Broad first-party analytics/events | likely via v2 capability surface | v2 operating plane incomplete | PREREQUISITE P1-04.4B/C |
| First-party comment/DM learning | partial foundation | only subset integrated | PREREQUISITE/BOUNDED BUILD |
| Revenue/booking learning | not from Instagram automatically | no modern Measure connector found | BOUNDED BUILD / external/manual input needed |
| Simple customer timing learner | yes if observations exist | absent | BOUNDED BUILD |
| Contextual bandit | yes technically | unnecessary now | DEFER |
| Advanced Browser viewer | yes | implemented/tested | PROVEN FOUNDATION |
| Durable local profile reuse | yes | implemented/tested | PROVEN |
| Cross-host profile restore | mechanism exists | acceptance pending | PREREQUISITE P1-02.13 |
| Live read-only Advanced account qualification | plausible | pending | PREREQUISITE P1-02.14 |
| Live deterministic LIKE/FOLLOW/COMMENT actuator | plausible | pending explicit task | PREREQUISITE P1-02.14A |
| Official writable actions | provider-dependent capability | v2 map not finalized | PREREQUISITE P1-04.4B/C |
| Full end-to-end automated Community action | conceptually feasible | not ready | PREREQUISITE |
| Daily Coach plan generation | yes | not implemented | BOUNDED BUILD + AI wiring |
| Tomorrow-learning loop | yes | outcome storage/model absent | BOUNDED BUILD + event inputs |

---

# 8. Scout implementation feasibility

## 8.1 Minimal credible architecture

Because the modern product backend is .NET but instagrapi is Python:

```text
Vitreum .NET backend
  |
  | creates bounded Scout job
  v
Scout Worker (Python)
  |
  | one saved Scout session
  v
instagrapi
  |
  v
Normalized ScoutEvidence
  |
  v
canonical product persistence
```

This is **one acquisition method**, not a fallback architecture.

---

## 8.2 Why a Python Scout worker is operationally acceptable

Vitreum already ships/uses a Python runtime for the Advanced browser bridge.

Therefore adding one dedicated Python Scout worker does not introduce:

- a new language family;
- a GPU host;
- a browser farm;
- a per-customer process;
- an Android emulator;
- a crawler cluster.

It adds:

- a small process/job boundary;
- instagrapi dependency ownership;
- Scout session state;
- request/error telemetry.

For <=5 customers, this is operationally credible.

---

## 8.3 Do not share customer Advanced profile with Scout

Scout identity must be separate.

Reasons:

- customer Advanced profile contains customer credentials/session;
- Scout is disposable research identity;
- Scout discovery may have unrelated niche queries;
- current Browser service is tenant-bound;
- one Advanced slot must remain customer-facing.

---

# 9. Discovery feasibility

## 9.1 Account graph

Can be built from:

- owner seeds;
- account search;
- suggested/related accounts;
- category-related accounts;
- hashtag/location pivots;
- creator media;
- public comments;
- recurring co-occurrence.

No proprietary provider-only data structure is required.

Verdict:

**BOUNDED BUILD**

---

## 9.2 Local discovery

Technically possible using:

- location search/media;
- local terms in profile/bio/search;
- seed businesses;
- related profiles;
- local hashtags;
- public creator/account graph.

What cannot be promised:

- perfect Shiraz coverage;
- perfect Persian recall;
- every local business.

Need benchmark precision/recall on real local queries.

Verdict:

**FEASIBLE, NOT LIVE-QUALITY-PROVEN**

---

# 10. Evidence store feasibility

The modern backend already uses PostgreSQL and durable Social tables.

A Coach evidence store does not require a vector database.

Phase-1 can use:

- relational keys;
- JSONB raw/derived fields;
- timestamps;
- provenance;
- normalized IDs;
- indexes for customer/niche/language/geo/source.

Suggested conceptual entities:

- `PublicAccountObservation`
- `PublicMediaObservation`
- `AudioObservation`
- `CreativeFingerprint`
- `TrendPattern`
- `CustomerRelationship`
- `CommunityOpportunity`
- `CoachPlan`
- `OutcomeObservation`

Verdict:

**BOUNDED BUILD**

---

# 11. Outlier feasibility

For each creator:

- collect recent observations;
- define comparable media set;
- compute robust baseline such as median;
- compute multiple/percentile;
- retain sample size and comparator;
- do not universalize a single threshold.

This is ordinary deterministic statistics.

No AI is required for the first outlier filter.

Verdict:

**HIGH-CONFIDENCE BOUNDED BUILD**

---

# 12. Trend lifecycle feasibility

## 12.1 Computable

Vitreum can compute:

- first_seen;
- last_seen;
- distinct_creator_count;
- current-window recurrence;
- previous-window recurrence;
- velocity;
- creator spread;
- niche/language/geo;
- lifecycle.

## 12.2 Important limitation

A trend lifecycle requires history.

On day one:

- outliers can be detected;
- repeated current examples may be observed;
- `RISING/SUSTAINED/DECLINING` may be unavailable.

The correct output is:

`INSUFFICIENT_EVIDENCE`

until enough observations accumulate.

Verdict:

**FEASIBLE; VALUE IMPROVES AFTER DATA ACCRUAL**

---

# 13. Audio intelligence feasibility

Available from self-managed observation:

- audio ID where Instagram exposes it;
- title/artist/original-audio metadata where available;
- media IDs using the audio;
- creator IDs;
- timestamps;
- niche/language/geo context.

Vitreum can compute velocity inside its own corpus.

Cannot claim:

- true platform-wide audio usage;
- exact Instagram-wide growth rate;
- complete global trending audio chart.

Verdict:

**FEASIBLE AS OBSERVED-CORPUS INTELLIGENCE**

---

# 14. Reel/media-understanding feasibility

## 14.1 Input acquisition

For a selected candidate Reel:

1. Scout returns media metadata and retrievable media reference.
2. Vitreum obtains/caches the media while the reference is usable.
3. Only selected candidates are sent to external AI.
4. Store derived structured fingerprint and provenance.
5. Do not retain unnecessary raw media indefinitely.

Operationally simple at <=5 customers because only a filtered subset needs AI analysis.

---

## 14.2 AI capability

The product requirement is feasible:

- speech/transcript;
- on-screen text;
- opening hook;
- scene/shot approximation;
- pacing;
- scenario;
- visual grammar;
- audio role;
- CTA;
- uncertainty.

But current authority does **not** permit freezing the exact model.

Verdict:

**TECHNICALLY FEASIBLE; IMPLEMENTATION BLOCKED ON AI AUTHORITY/PROCUREMENT + EVAL**

---

## 14.3 Persian quality

No current Vitreum benchmark proves:

- Persian speech accuracy;
- Persian on-screen text accuracy;
- local slang/beauty terminology;
- fast-cut Persian Reel quality.

Therefore Persian is not an architecture blocker, but is a required acceptance benchmark.

Verdict:

**PLAUSIBLE, MUST EVALUATE**

---

# 15. Community Intelligence feasibility

## 15.1 Discovery

Can use:

- first-party participants/mentions where available;
- owner seeds;
- Scout public discovery;
- related accounts;
- local/creator/business classification.

Feasible.

---

## 15.2 Durable relevance

Inputs are all representable:

- business/audience overlap;
- geo/language;
- relationship class;
- brand safety;
- expertise;
- prior outcomes;
- customer preference.

Does not require a proprietary dataset.

Feasible.

---

## 15.3 Fresh opportunity

Inputs are observable:

- fresh public post/Reel;
- mention/tag;
- inbound comment/DM;
- local event;
- recent relationship state;
- collaboration signal;
- cooldown/saturation.

Feasible.

---

## 15.4 Proposed action

The system can emit:

- observe;
- no action;
- contextual comment proposal;
- follow proposal;
- warm DM proposal;
- collaboration outreach;
- mention/tag acknowledgement;
- UGC permission request.

This is a normal typed decision object.

Feasible.

---

## 15.5 Exact text drafting

Requires AI API integration.

No fundamental blocker.

But it is not currently wired into the product.

Verdict:

**PREREQUISITE AI RUNTIME**

---

# 16. Community tactic feasibility versus execution feasibility

A semantic recommendation can be feasible even when live execution is unavailable.

Example:

```text
Target = high-value local creator
Opportunity = fresh relevant Reel
Best action = contextual comment
```

This recommendation is computable today in principle.

But posting that comment automatically requires:

- authorized customer session;
- supported route;
- deterministic command;
- cooldown;
- read-back;
- audit;
- failure handling.

Those are separate readiness gates.

This distinction is essential.

---

# 17. First-party customer truth feasibility

## 17.1 What already exists

Modern Social backend already proves:

- tenant-bound Instagram account connection;
- official identity binding;
- signed inbound event verification;
- inbound message persistence;
- duplicate detection;
- tenant-correct routing.

This is a strong foundation for Coach learning.

---

## 17.2 What is still pending

Zernio v2 operating-plane work must establish/finalize:

- exact analytics operations;
- comments/inbox/message operations;
- durable event coverage;
- rate-limit handling;
- idempotency;
- action support;
- normalized product contracts.

Do not hard-code legacy endpoints before P1-04.4B/C.

---

# 18. Outcome learning feasibility

## 18.1 Instagram-native outcomes

Potentially learn from:

- reply;
- inbound DM;
- mention;
- comment;
- profile/account metrics;
- content metrics;
- supported conversation state.

Feasible when the v2 operating plane supplies the events/reads.

---

## 18.2 Business outcomes

Examples:

- booking;
- order;
- revenue;
- qualified lead;
- consultation.

These are **not automatically available from Instagram**.

Vitreum needs one of:

- customer/owner confirmation;
- Business Truth/admin entry;
- CRM/booking integration;
- commerce integration;
- explicit conversion event.

Phase 1 can start with manual/explicit outcome labels.

Therefore:

> "Coach learns revenue automatically from Zernio" would be false.

---

# 19. Timing learner feasibility

A simple learner can use:

- follower-active data where available;
- customer posting history;
- format/objective;
- actual outcome;
- local-time bucket.

This can be implemented with:

- grouped estimates;
- robust averages/medians;
- uncertainty/sample-size;
- controlled exploration.

No contextual bandit is required initially.

Verdict:

**BOUNDED BUILD**

---

# 20. Advanced live execution feasibility

## 20.1 Browser/control foundation

Already implemented/tested:

- official identity prerequisite;
- tenant-stable browser profile ID;
- viewer start/status/frame/stream/input/stop;
- loopback bridge authentication;
- durable local browser profile;
- one active runtime slot;
- fail-closed route behavior.

This proves the base runtime.

---

## 20.2 What is NOT yet implemented/accepted

Shrimp confirms pending:

- P1-02.13 cross-host profile continuity;
- P1-02.14 live read-only qualification;
- P1-02.14A deterministic Advanced Community actuator.

Therefore:

### Can Vitreum build live LIKE/FOLLOW/COMMENT execution?

**Yes, in principle and with existing browser foundations.**

### Is it operational today?

**No.**

### Can R8 recommendations be implemented before live automation?

**Yes.**

Coach can first operate as:

- proposal/recommendation;
- owner-approved action;
- manual execution;

while actuator work is completed later.

---

# 21. One-slot scale feasibility

The current architecture uses one logical active Advanced browser slot.

For <=5 customers:

- Advanced actions can be queued/serialized;
- inactive customer profiles consume no browser process;
- there is no need for one always-on browser per customer;
- there is no need for a browser farm.

Historical scheduler tests already demonstrate the single-slot scheduling concept across multiple simulated customers.

Caveat:

- customer interactive Advanced sessions and future automated actions must use one clear lease/priority policy;
- automated work must never take over an active customer session invisibly.

Verdict:

**FEASIBLE FOR EARLY SCALE**

---

# 22. Scout scale feasibility

Scout is HTTP/private-mobile acquisition, not Chrome.

At <=5 customers:

- one account;
- sequential or bounded requests;
- explicit niche/query lanes;
- cached observations;
- selected-media analysis only.

No crawler cluster is required.

The meaningful burden is:

- account/session health;
- proxy/network stability if needed;
- Instagram protocol changes;
- data-history jobs.

Verdict:

**FEASIBLE, MODERATE OPERATIONS**

---

# 23. One Scout across industries

Feasible if primary discovery is explicit:

- account search;
- related account expansion;
- hashtag;
- location;
- creator media;
- Reel search.

Not feasible as a clean personalized feed across unrelated industries.

Therefore:

- explicit reads = primary;
- Explore/Reels personalized feed = secondary sample;
- query/research_lane/customer_id must be stored with evidence.

The selected one-Scout architecture remains technically coherent.

---

# 24. Persian/local feasibility

## Acquisition

Raw Instagram public data does not inherently prevent Persian collection.

Queries/seeds can be Persian.

Captions/usernames/bios/media can be stored as observed.

## Intelligence

Need real benchmarks for:

- Persian search precision/recall;
- Shiraz local candidate quality;
- Persian VLM transcript/OCR;
- mixed Persian-English content;
- local account classification.

Verdict:

**ACQUISITION FEASIBLE; QUALITY NOT YET PROVEN**

---

# 25. What is genuinely lightweight

The selected self-managed architecture does **not** require:

- local AI model;
- GPU;
- Android emulator/device farm;
- browser farm;
- one browser per customer;
- one Scout per customer;
- one Scout per language;
- managed trend provider;
- dedicated vector DB;
- anti-detect stack;
- custom Instagram protocol implementation;
- huge crawler cluster.

Minimum extra product/runtime work:

1. Scout Python worker;
2. Scout session/health state;
3. normalized evidence tables;
4. scheduled discovery/history jobs;
5. deterministic outlier/trend logic;
6. external AI integration after authority/procurement;
7. Coach plan/opportunity service;
8. first-party event/analytics joins;
9. later Advanced actuator.

This is a credible early-stage footprint.

---

# 26. What is not "small work"

The following should not be underestimated:

### A. Scout reliability

Not difficult infrastructure, but ongoing maintenance.

### B. Trend quality

Needs enough recurring observations and good candidate sampling.

### C. Persian evaluation

Must be measured, not assumed.

### D. Live Advanced actuator

Requires account safety, exact identity, authorization, read-back, audit and one-slot scheduling.

### E. Outcome attribution

Business outcomes require inputs beyond Instagram.

---

# 27. Minimum production gates before claiming capability

## 27.1 Scout gate

Must prove:

- real disposable Scout login/session;
- restart/session reuse;
- representative searches;
- related profiles;
- Reels;
- hashtag;
- location;
- comments/media;
- bounded repeated run;
- failure/challenge state;
- no secrets in logs;
- data persisted with provenance.

Until then:

`SELF-MANAGED SCOUT = FEASIBLE, NOT LIVE-PROVEN`

---

## 27.2 Persian/local gate

Run a labeled benchmark across representative industries and locations.

Measure:

- relevant accounts in top K;
- irrelevant rate;
- duplicate rate;
- local precision;
- creator/complementary-business classification;
- media-analysis quality.

---

## 27.3 Trend gate

Need historical sample sufficient to prove:

- creator baseline;
- recurrence;
- velocity;
- lifecycle;
- audio history;
- no one-Reel false trend.

---

## 27.4 AI gate

After API procurement/authority:

- representative video eval;
- Persian speech;
- Persian overlay text;
- fast cuts;
- beauty;
- non-beauty;
- noisy audio;
- schema validity;
- latency/cost.

---

## 27.5 First-party gate

After Zernio v2 4B/4C:

- exact metrics/events/actions map;
- durable events;
- dedupe/idempotency;
- rate limits;
- customer/account binding;
- outcome joins.

---

## 27.6 Advanced execution gate

After P1-02.13/P1-02.14/P1-02.14A:

- cross-host profile continuity;
- real read-only account qualification;
- deterministic action command;
- policy authorization;
- action read-back;
- challenge/restriction handling;
- audit;
- one-slot contention behavior.

---

# 28. Capability dependency map

```text
Business Truth / customer setup
        |
        +-----------------------------+
        |                             |
        v                             v
Official customer plane          Scout worker
(Zernio v2)                      (instagrapi)
        |                             |
first-party outcomes             public observations
        |                             |
        +--------------+--------------+
                       v
               Canonical evidence store
                       |
          +------------+-------------+
          |                          |
          v                          v
Trend/Content logic          Community logic
          |                          |
          +------------+-------------+
                       v
                 Coach proposal
                       |
                       v
                AI draft/reasoning
                where required
                       |
                       v
              policy/authorization
                       |
             +---------+---------+
             |                   |
             v                   v
       official route      Advanced actuator
                               (pending)
             |                   |
             +---------+---------+
                       v
                    outcome
                       |
                       v
                    learning
```

No fallback acquisition path is present.

---

# 29. Practical implementation sequence implied by feasibility

This is **not** a new Shrimp plan; it is a dependency explanation.

The shortest technically coherent implementation order is:

1. canonical Scout worker + real smoke qualification;
2. observation/evidence persistence;
3. niche/account graph;
4. creator baselines/outlier logic;
5. history/recurrence/audio/lifecycle;
6. selected-media AI adapter after AI authority/procurement;
7. Community target/opportunity service;
8. first-party joins after Zernio v2 operating plane;
9. Coach proposal + daily plan;
10. outcome learning;
11. Advanced actuator only after its dedicated prerequisites.

This order allows useful intelligence before full live automation.

---

# 30. R1-R8 finding-by-finding operational verdict

## R1 — Coach definition and evidence semantics

**VALID / IMPLEMENTABLE**

No special infrastructure blocker.

---

## R2 — Virlo-derived self-build decomposition

Provider purchase is out of audit scope.

Self-build lessons retained:

- observation models;
- creator-relative outliers;
- sound history;
- creative fingerprint;
- trend pattern/history.

**IMPLEMENTABLE**

These are ordinary product/data-engineering capabilities.

---

## R3 — self-managed Scout

Core conclusion:

- one general Scout;
- explicit reads primary;
- instagrapi best self-managed acquisition.

**IMPLEMENTABLE, NOT LIVE-PROVEN**

Corrections:

- no Browser fallback under later owner decision;
- current main backend is .NET, so use a narrow Python Scout worker;
- do not reuse customer Advanced session.

---

## R4 — web-session/open-source comparison

Useful evidence about how outlier systems work.

But browser/web acquisition routes are superseded by R5 owner decision.

Retained self-build lesson:

- baseline;
- comparator;
- outlier multiple;
- hook candidate;
- provenance.

**ALGORITHMIC LESSON VALID; ACQUISITION ALTERNATIVE NOT CURRENT**

---

## R5 — provider independence

Conclusion:

- raw discovery can be self-managed;
- creator-relative outlier can be self-built;
- complete trend lifecycle requires Vitreum history;
- rich media semantics require external AI;
- global cross-platform corpus is not available on day one.

**VALID**

This audit confirms the distinction.

---

## R6 — Reel understanding

Method shape:

- one external native-video multimodal call;
- structured output;
- no local model/fallback.

**TECHNICALLY VALID**

Exact model:

- **NOT CURRENT AUTHORITY**
- P1-03.3 keeps provider/model/runtime OPEN.

Persian quality:

- **NOT YET PROVEN**

---

## R7 — competitor-derived patterns

Patterns such as:

- relationship state;
- small shortlist;
- evidence provenance;
- relative outlier;
- lifecycle;
- daily action surface;

are all implementable.

**VALID PRODUCT PATTERNS**

No runtime dependence on competitor products is required.

---

## R8 — Community Intelligence

Target/opportunity/action semantics:

**IMPLEMENTABLE**

Recommendation generation:

**IMPLEMENTABLE AFTER Scout/evidence/AI wiring**

Live automation:

**NOT OPERATIONAL YET**

Explicit actuator and browser qualification tasks remain pending.

---

# 31. Final feasibility decision

## 31.1 Is the architecture fantasy?

**No.**

The critical pieces use ordinary, available technology:

- one private-mobile Instagram SDK;
- PostgreSQL;
- scheduled jobs;
- deterministic statistics;
- structured external AI call;
- existing official social plane;
- existing browser/runtime foundation;
- deterministic queue/authorization/execution.

---

## 31.2 Do we already have every piece?

**No.**

The important missing product code is real:

- Scout worker;
- evidence store;
- trend history;
- Coach intelligence services;
- AI integration;
- first-party normalized outcome joins;
- Advanced actuator.

---

## 31.3 Is there a hidden need for heavy infrastructure?

**No for early scale.**

No architectural requirement for:

- GPU;
- browser farm;
- emulator farm;
- per-customer workers;
- massive crawler cluster;
- vector DB.

---

## 31.4 What is the biggest self-managed operational risk?

**instagrapi upstream/session maintenance**, not compute.

It is manageable at <=5 customers if:

- one Scout;
- saved state;
- bounded read-heavy jobs;
- explicit failure state;
- manual recovery path;
- current dependency updates;
- no fallback complexity.

---

## 31.5 What is the biggest intelligence risk?

**coverage/quality**, not computability.

Questions still needing live benchmark:

- Are our explicit discovery queries sufficient in Persian/local niches?
- Do we collect enough independent creators to detect trend lifecycle early enough?
- Does the selected future VLM understand Persian/local Reels well enough?
- Do Community target rankings produce useful account opportunities?

These are benchmark questions, not architecture impossibilities.

---

## 31.6 What is the biggest execution risk?

**Advanced action qualification.**

Browser foundations exist, but:

- P1-02.13;
- P1-02.14;
- P1-02.14A;

must close before claiming automated LIKE/FOLLOW/COMMENT is production-capable.

---

# 32. Audit decision table

| Area | Can we build it ourselves? | Ready now? | Final audit status |
|---|---:|---:|---|
| Scout discovery | YES | NO | feasible, bounded implementation + live qualification |
| Niche/account graph | YES | NO | feasible |
| Evidence/provenance | YES | NO | feasible |
| Outlier engine | YES | NO | feasible |
| Trend lifecycle | YES | NO | feasible after history accrues |
| Audio velocity | YES within observed corpus | NO | feasible, not global truth |
| Media understanding integration | YES | NO | feasible; AI authority/eval pending |
| Persian media understanding | likely | NO | benchmark required |
| Community target ranking | YES | prototype only | feasible |
| Community opportunity generation | YES | prototype only | feasible |
| Comment/DM drafting | YES | NO | AI wiring prerequisite |
| Own-account first-party joins | YES | partial foundation | Zernio v2 4B/C prerequisite |
| Timing learner | YES | NO | feasible |
| Outcome learning | YES | partial | feasible; business outcomes need extra input |
| Action queue/idempotency | YES | foundation exists | proven foundation |
| Advanced Browser runtime | YES | foundation exists | proven foundation |
| Cross-host profile continuity | YES in design | NO | pending proof |
| Automated Advanced writes | YES in principle | NO | actuator/qualification pending |
| Full daily Coach loop | YES | NO | composite implementation work |
| Heavy infra required | NO | — | early scale fits current model |

---

# 33. Current evidence register for R8A

## 33.1 Current instagrapi upstream

Checked 2026-12-10:

- Changelog / current 3.2.26:
  https://github.com/subzeroid/instagrapi/blob/master/CHANGELOG.md
- Releases:
  https://github.com/subzeroid/instagrapi/releases
- Current documentation:
  https://subzeroid.github.io/instagrapi/
- User/discovery methods:
  https://subzeroid.github.io/instagrapi/latest/usage-guide/user/
- Operational best practices:
  https://subzeroid.github.io/instagrapi/latest/usage-guide/best-practices/
- Current issue tracker:
  https://github.com/subzeroid/instagrapi/issues

These sources support both halves of the Scout verdict:

1. required discovery surfaces currently exist;
2. session/proxy/challenge/search/login breakage remains an active operating concern.

---

## 33.2 Current Vitreum implementation evidence

Modern Social/backend:

- `backend/src/Vitreum.Social/InstagramConnectionService.cs`
- `backend/src/Vitreum.Social/VitreumSocialDbContext.cs`
- `backend/src/Vitreum.Social/SocialInboundEvent.cs`
- `backend/src/Vitreum.Social/ZernioWebhookIngress.cs`
- `backend/src/Vitreum.Social/AdvancedBrowserService.cs`
- `backend/src/Vitreum.Social/AdvancedBrowserBridge.cs`

Modern tests:

- `backend/tests/Vitreum.Social.Tests/ZernioWebhookIngressTests.cs`
- `backend/tests/Vitreum.Social.Tests/AdvancedBrowserFlowTests.cs`
- `backend/tests/Vitreum.Social.Tests/InstagramConnectionFlowTests.cs`

Browser runtime:

- `src/goose_video_studio/vitreum_browser/runtime.py`
- `src/goose_video_studio/vitreum_browser/controller.py`
- `src/goose_video_studio/vitreum_browser/profile_store.py`
- `src/goose_video_studio/vitreum_browser/session.py`

Browser tests:

- `tests/unit/test_vitreum_browser_runtime.py`
- `tests/unit/test_vitreum_browser_session.py`
- `tests/unit/test_vitreum_browser_control.py`
- `tests/unit/test_vitreum_browser_profile_store.py`

Historical Community scaffold:

- `src/goose_video_studio/vitreum_community/contracts.py`
- `src/goose_video_studio/vitreum_community/coach.py`
- `src/goose_video_studio/vitreum_community/scheduler.py`
- `tests/unit/test_vitreum_community.py`

Python runtime/package precedent:

- `poc/instagram_connection/advanced_browser_bridge.py`
- `poc/instagram_connection/requirements.txt`

---

## 33.3 Task-authority prerequisites

Current Shrimp status checked in this audit:

- R1-R8 = completed;
- R9 = pending;
- R10 = pending;
- P1-03.3 AI authority amendment = pending;
- P1-02.13 cross-host profile continuity = pending;
- P1-02.14 read-only Advanced live qualification = pending;
- P1-02.14A deterministic Advanced Community actuator = pending;
- P1-04.4A Zernio v2 transport/connect = completed;
- P1-04.4B operating plane = pending;
- P1-04.4C contract-drift/finalization = pending.

---

# 34. Bottom line

> **بله، مسیر self-managedی که تا R8 طراحی کرده‌ایم در عمل قابل ساخت است و برای مقیاس فعلی Vitreum به زیرساخت سنگین نیاز ندارد؛ اما نباید «قابل ساخت» را با «الان آماده‌ی production» یکی کنیم. Scout، evidence/history، trend engine و Community Intelligence همگی با کار مهندسی محدود/متوسط قابل پیاده‌سازی‌اند؛ media understanding منتظر authority/procurement و benchmark AI است؛ first-party plane منتظر تکمیل Zernio v2 operating plane است؛ و اجرای خودکار Advanced هنوز تا بسته‌شدن P1-02.13/P1-02.14/P1-02.14A آماده نیست. همچنین R3 Browser-fallback language و R6 exact Gemini selection دیگر authority فعلی نیستند و این audit آن‌ها را صریحاً supersede/demote می‌کند.**
