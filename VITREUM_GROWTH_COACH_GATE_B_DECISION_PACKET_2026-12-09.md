# Vitreum Growth Coach — Gate-B Final Architecture Decision Packet

**Date:** 2026-12-13
**Task:** P1-07.1-R10 — Synthesize final Growth Coach Gate-B architecture
**Shrimp:** `bf1dc2ba-f14d-444f-84e0-da9e01879260`
**Branch:** `task/p1-07-1-growth-coach`
**Status:** **FINAL GATE-B SYNTHESIS — architecture/product decision only; no implementation or live social write**

---

# 1. Executive decision

## 1.1 Final Phase-1 Growth Coach architecture

Vitreum should build the smallest system that can repeatedly answer the owner's product promise:

> «هر روز بگو چه چیزی بسازم، چرا، از روی چه evidenceای، با چه accountهایی چه کاری انجام دهم، و فردا از نتیجه چه یاد بگیریم.»

The final Coach-specific architecture is:

```text
CUSTOMER / BUSINESS TRUTH
        |
        +-------------------------------+
        |                               |
        v                               v
ONE PUBLIC SCOUT PATH             OFFICIAL FIRST-PARTY
small Python worker               Vitreum.Social / Zernio
instagrapi                         connected customer truth
        |                               |
        v                               v
PUBLIC OBSERVATIONS                OWN ACCOUNT / CONTENT / OUTCOMES
        +---------------+---------------+
                        |
                        v
           CANONICAL RELATIONAL EVIDENCE / HISTORY
           product-owned IDs, timestamps, provenance
                        |
                        v
              DETERMINISTIC INTELLIGENCE
        normalize / dedupe / eligibility / baselines
        outliers / recurrence / lifecycle / timing
        target-state / opportunity / cooldown / confidence
                        |
                shortlist only
                        |
          +-------------+----------------+
          |                              |
          v                              v
SHARED EXTERNAL AI CAPABILITY      DETERMINISTIC STATE
selected media + reasoning         metrics / policy / lifecycle
          |                              |
          +--------------+---------------+
                         |
                         v
                 GROWTH COACH DECISION
       small evidence-backed action / experiment / NO_ACTION
                         |
                         v
                  PROPOSED TYPED INTENT
                    authorization=PROPOSED_ONLY
                         |
                         v
             POLICY / HUMAN AUTHORIZATION
                         |
          +--------------+-----------------------------+
          |              |              |             |
          v              v              v             v
     CONTENT          OFFICIAL       ADVANCED       ADMIN/CRM
     STUDIO           SOCIAL         BROWSER        / HUMAN
          |              |              |             |
          +--------------+--------------+-------------+
                         |
                         v
                    RESULT / OUTCOME
                         |
                         v
              MEASURE / ATTRIBUTION / LEARNING
                         |
                         v
                     NEXT CYCLE
```

This is the Gate-B recommendation.

It intentionally does **not** add:

- a managed-provider fallback mesh;
- a second public acquisition path;
- a second Browser runtime;
- local/self-hosted AI;
- a Coach-specific AI provider stack;
- separate OCR, STT, shot-detection or video-indexing services;
- a Coach-specific vector database or embedding pipeline;
- online model training, RL or contextual-bandit infrastructure;
- one Scout per customer or language;
- a dashboard-first product surface;
- autonomous public writes from Coach.

---

# 2. What is decided vs what remains OPEN

## 2.1 DECIDED for the Coach architecture

1. **Product promise:** daily/weekly business-specific decisions grounded in evidence and outcomes.
2. **Public Instagram acquisition:** one self-managed Scout path.
3. **Scout implementation shape:** small Python worker/service using `instagrapi`.
4. **Scout identity:** internal/disposable research identity, separate from customer Advanced accounts.
5. **No automatic acquisition fallback.**
6. **First-party customer truth:** Official Social / Zernio where supported.
7. **Canonical state:** product-owned relational data/history, not provider-defined product state.
8. **Evidence facts and IDs:** deterministic/platform-owned.
9. **Numeric/statistical intelligence:** deterministic first.
10. **Selected-media understanding:** one shared external multimodal AI capability.
11. **Customer-specific strategy/adaptation:** bounded shared AI.
12. **AI never owns facts, authorization, routing, execution or outcome truth.**
13. **NO_ACTION / INSUFFICIENT_EVIDENCE are first-class.**
14. **One viral item is not a trend.**
15. **Trend recurrence/lifecycle/velocity/confidence are history-driven and deterministic after parameters are selected.**
16. **Customer timing comes primarily from first-party activity/outcomes, not universal posting-hour folklore.**
17. **Community semantics:** hard eligibility -> durable relevance -> fresh opportunity -> action feasibility.
18. **Proposal is not authorization.**
19. **Every side-effecting action has one static execution plane and `noFallback=true`.**
20. **Advanced execution is deterministic and contains no AI.**
21. **Phase-1 learning is persisted data/statistics, not model training.**
22. **Browser and Scout may remain small Python processes when that is the lowest-complexity implementation.**
23. **Normal Coach UX is proactive and decision-first, with evidence expandable on demand.**
24. **The product should automate intelligence and review, not weaken approval for irreversible external actions.**

## 2.2 OPEN / deferred

These must not be frozen by R10:

- exact external AI provider;
- exact model SKU(s);
- reseller/marketplace vs direct AI purchase;
- shared AI Runtime topology beyond provider-neutral capability requirements;
- cross-provider fallback architecture;
- shared Knowledge/RAG/vector-store topology;
- embedding provider/model/dimension;
- exact Coach AI prompts/schema tuning after evaluation;
- exact outlier thresholds;
- exact recurrence minimum;
- exact lifecycle windows/transition thresholds;
- exact confidence formula;
- exact freshness decay;
- exact candidate shortlist budget;
- exact daily decision count;
- exact weekly evidence horizon;
- exact timing estimator/minimum sample;
- exact Community cooldown values except hard platform/safety rules;
- exact experiment pass/stop thresholds;
- exact alert/notification thresholds;
- final cross-module workflow/coordinator authority;
- final approval UX/policy;
- final subscription/pricing.

These are evaluation/configuration or shared-platform decisions, not reasons to add Coach architecture now.

---

# 3. Authority and supersession map

R10 reconciles the research chronologically but uses later owner decisions and accepted product contracts when historical recommendations conflict.

| Research | Retained conclusion | Superseded / demoted |
|---|---|---|
| **R1** | Owner product wording; Trend/Content and Community labels | labels do not freeze architecture |
| **R2 — Virlo** | managed intelligence can be economically viable; preserve adapter/cost/provenance lessons | Virlo/hybrid is not current Phase-1 primary or automatic fallback |
| **R3 — Scout** | self-managed structured acquisition; one general Scout default; Python is practical | optional multi-path/browser companion language is not current architecture |
| **R4 — web session** | keep Vitreum browser/profile identity; reuse security/repair lessons | web-session acquisition alternative/fallback superseded by R5 |
| **R5 — provider independence** | single public acquisition path; fail/pause/repair; explicit migration decision | automatic fallback mesh rejected |
| **R6 — Reel understanding** | one native-video multimodal method; selected media only; specialist stacks rejected | exact Gemini/model choice demoted to capability evidence |
| **R7/R7B/C/D** | proactive decision-first product, evidence gating, automatic refresh, explicit learning | competitor feature breadth is not an architecture requirement |
| **R8 — Community** | relationship graph, eligibility/relevance/opportunity split, quality-based actions, NO_ACTION | quotas/follow-back/bulk outreach/generic comments rejected |
| **R8A** | stack is buildable at <=5 customers without heavy infrastructure | feasibility is not production proof; old Browser-fallback wording superseded |
| **R8B** | binding minimal mechanism and AI boundary | no local AI; no specialist/service proliferation |
| **R9** | outlier->fingerprint->recurrence->lifecycle->adaptation semantics; deterministic learning | thresholds/models remain OPEN_EVAL |
| **R9A/A2** | 65 positive actions + 15 negative guardrails are exhaustive for the defined corpus | no architecture may delete/merge actions to fit implementation |
| **R9B** | E2E source/owner/route/proof requirements for all 65 actions | component evidence is not operational proof |
| **P1-03.3** | AI capability boundaries remain; topology/provider/model/vector/fallback stay OPEN | prior local-Qwen or frozen AI topology authority is superseded |

### Important Gate-A reconciliation

The early Gate-A “resilient hybrid” public-data recommendation—hosted public data plus managed fallback/browser QA—was useful evidence before the owner later chose a **single public acquisition path**.

For Phase 1, R5/R8B/R9 are the later binding authority:

> **Scout / instagrapi is the one selected public acquisition path.**

HikerAPI, Apify, Bright Data, Virlo and web-session techniques remain:

- comparison evidence;
- migration candidates;
- repair/reference knowledge;

not active runtime fallbacks.

---

# 4. Final component inventory

The Coach-specific architecture needs only the following logical components.

## 4.1 Existing / shared product components

### A. Business Truth / Admin

Owns:

- customer/business identity;
- objective;
- offer/service;
- audience;
- geography/language;
- capacity;
- exclusions;
- approved claims;
- assets/permissions;
- contact/booking/CRM routes.

Coach consumes this truth; AI does not invent it.

### B. Official Social / Zernio

Owns where supported:

- connected Instagram identity;
- own profile/content facts;
- own performance/insights;
- inbox/comment/mention/message operations;
- publish/schedule;
- provider capability/read-back;
- durable social command identity/results.

It is the first-party plane, not the public discovery engine.

### C. Content Studio

Owns:

- raw asset intake;
- content generation/edit/render;
- final asset/package identity;
- content QC;
- downstream publication package.

Coach prescribes content; it does not become a duplicate editor/generator.

### D. Measure / Attribution / Learning

Owns:

- platform outcome evidence;
- relationship outcomes;
- business outcomes;
- recommendation-execution-outcome lineage;
- experiment review evidence;
- empirical timing/tactic/context estimates;
- learning state.

### E. Existing Advanced Browser service

Retain the existing durable Vitreum Browser identity/session boundary.

Advanced Phase-1 side-effect family is limited to:

- LIKE_MEDIA / UNLIKE_MEDIA;
- FOLLOW_PROFILE / UNFOLLOW_PROFILE;
- COMMENT_ON_EXTERNAL_MEDIA;
- REPLY_TO_EXTERNAL_COMMENT.

Execution is deterministic and statically routed.

## 4.2 New bounded Coach-specific components

### F. Scout worker

Small Python worker/service:

```text
canonical backend
  -> bounded Scout job
  -> Python worker
  -> instagrapi
  -> normalized observations back to canonical storage
```

Responsibilities:

- public search;
- related profiles;
- Reels/media;
- hashtags/locations where supported;
- creator/public metadata;
- audio/public metadata where available;
- research-lane provenance;
- account/session health.

It should **not**:

- act as customer Advanced;
- perform customer growth writes;
- become a second product state store;
- silently switch transports/providers;
- claim its personalized feed is global Instagram truth.

### G. Growth Coach domain module

Owns semantic decisions, not infrastructure:

- evidence gating;
- diagnosis;
- content/community opportunity semantics;
- prioritization;
- experiment semantics;
- customer applicability;
- proposed actions;
- proposal lifecycle/expiry;
- daily/weekly decision synthesis input/output state.

### H. Deterministic intelligence jobs/modules

Ordinary product modules/jobs, not separate services:

- normalization/dedupe;
- provenance;
- creator baselines;
- outlier features;
- candidate reduction;
- recurrence;
- trend velocity/lifecycle/confidence;
- timing statistics;
- relationship state;
- cooldown/saturation;
- experiment state;
- lifecycle/expiry;
- empirical learning.

### I. Shared external AI capability

Coach uses the shared AI authority only.

Minimum Coach task surface:

1. `MEDIA_UNDERSTANDING`
2. `COACH_REASONING`
3. contextual drafting, which may use the same provider/model family and is a call timing, not another technology stack.

No private Coach model client/provider router.

---

# 5. Stage-by-stage authority map

This table is the final answer to “what should be platform, deterministic code, AI, or OPEN_EVAL?”

| Stage | Final owner | AI role | Status |
|---|---|---|---|
| business/customer facts | PLATFORM_SOURCE | none | DECIDED |
| business constraints/capacity | PLATFORM_SOURCE | none | DECIDED |
| free-text onboarding normalization | AI_OPTIONAL | optional | DECIDED shape |
| public Instagram acquisition | PLATFORM_SOURCE | none | DECIDED: Scout/instagrapi |
| Scout account/session health | DETERMINISTIC/PLATFORM | none | DECIDED |
| own-account identity/data | PLATFORM_SOURCE | none | DECIDED: Official Social |
| normalize IDs/metadata | DETERMINISTIC | none | DECIDED |
| dedupe | DETERMINISTIC | none | DECIDED |
| provenance | DETERMINISTIC | none | DECIDED |
| evidence freshness | DETERMINISTIC | none | threshold OPEN_EVAL |
| hard target eligibility | DETERMINISTIC | none | DECIDED |
| coarse account relevance | DETERMINISTIC | none | DECIDED |
| ambiguous semantic relevance | AI_REQUIRED selectively | shortlist only | DECIDED shape |
| creator baseline | DETERMINISTIC | none | formula OPEN_EVAL |
| outlier features | DETERMINISTIC | none | thresholds OPEN_EVAL |
| candidate shortlist | DETERMINISTIC | none | budget OPEN_EVAL |
| selected Reel understanding | AI_REQUIRED | one multimodal call | DECIDED shape |
| on-screen text | AI_REQUIRED in same media call | no separate OCR | DECIDED |
| speech/spoken hook | AI_REQUIRED in same media call | no separate STT | DECIDED |
| visual grammar/scenario | AI_REQUIRED | same media call | DECIDED |
| approximate pacing | AI + DETERMINISTIC | same call + simple math | DECIDED |
| exact audio identity | PLATFORM_SOURCE | none | DECIDED |
| audio observation history | DETERMINISTIC | none | DECIDED |
| audio velocity | DETERMINISTIC | none | thresholds OPEN_EVAL |
| typed creative fingerprint | AI_REQUIRED | selected media | taxonomy OPEN_EVAL |
| fingerprint schema validation | DETERMINISTIC | none | DECIDED |
| pattern recurrence | DETERMINISTIC | none | minimum OPEN_EVAL |
| cluster alias ambiguity | AI_OPTIONAL | small set | DECIDED shape |
| trend velocity | DETERMINISTIC | none | window OPEN_EVAL |
| trend lifecycle | DETERMINISTIC | none | transitions OPEN_EVAL |
| trend confidence | DETERMINISTIC | none | formula OPEN_EVAL |
| customer applicability | AI_REQUIRED | evidence + Business Truth | DECIDED |
| content adaptation | AI_REQUIRED | original synthesis | DECIDED |
| format/surface recommendation | AI_REQUIRED over hard constraints | none for eligibility | DECIDED |
| CTA adaptation | AI_REQUIRED | customer-specific | DECIDED |
| posting-time estimate | DETERMINISTIC | none | estimator OPEN_EVAL |
| generic timing prior | PLATFORM_SOURCE | none | weak cold-start prior |
| calendar ordering | DETERMINISTIC | none | DECIDED |
| community candidate discovery | PLATFORM_SOURCE | none | Scout + first-party |
| community hard eligibility | DETERMINISTIC | none | DECIDED |
| durable target relevance | DETERMINISTIC + selective AI | ambiguity only | DECIDED shape |
| fresh opportunity detection | DETERMINISTIC | none | DECIDED |
| relationship state | DETERMINISTIC | none | DECIDED |
| cooldown/saturation | DETERMINISTIC | none | values OPEN_EVAL |
| action feasibility | DETERMINISTIC | none | DECIDED |
| action priority | DETERMINISTIC first | none | formula OPEN_EVAL |
| contextual comment/DM draft | AI_REQUIRED for quality | draft only | DECIDED |
| daily Coach brief | AI_REQUIRED | grounded synthesis | DECIDED |
| weekly Coach review | DETERMINISTIC metrics + AI synthesis | summary/strategy | DECIDED |
| proposed directive packaging | DETERMINISTIC | none | DECIDED |
| authorization | DETERMINISTIC/HUMAN | forbidden | DECIDED |
| route selection | DETERMINISTIC/static | forbidden | DECIDED |
| execution | PLATFORM/DETERMINISTIC | forbidden | DECIDED |
| read-back/audit | DETERMINISTIC/PLATFORM | forbidden | DECIDED |
| platform outcome capture | PLATFORM_SOURCE | none | DECIDED |
| business outcome capture | PLATFORM_SOURCE/HUMAN | none | DECIDED |
| attribution join | DETERMINISTIC | none | DECIDED |
| timing learning | DETERMINISTIC | none | parameters OPEN_EVAL |
| tactic/target/content learning | DETERMINISTIC | none | parameters OPEN_EVAL |
| “what we learned” narrative | AI_OPTIONAL | explanation only | DECIDED |
| next recommendation revision | deterministic evidence + bounded AI | semantic revision | DECIDED shape |

---

# 6. Final public acquisition decision

## 6.1 Selected Phase-1 path

```text
one dedicated internal/disposable Scout identity
    -> saved session/state
    -> small Python Scout worker
    -> instagrapi
    -> explicit searches / related graph / public media
    -> normalized evidence/history
```

### Why this is selected

At <=5 customers:

- direct request billing is effectively zero for the library path;
- one account can serve explicit query/seed discovery across industries;
- no browser process is required per public read;
- Python is the natural mature ecosystem for the selected client;
- rewriting to .NET buys architecture aesthetics, not product quality;
- multiple acquisition vendors create more route, provenance and operational complexity than current evidence justifies.

### What one Scout does not mean

A single Scout's Explore/Reels recommendations are personalized.

Therefore:

- explicit search/seed/related-account discovery is primary;
- personalized feed is a secondary sampled signal;
- every observation carries research lane/customer/query provenance;
- one Scout must not be presented as neutral global Instagram truth.

## 6.2 Current blocker

R9B C14 correctly records that the present QA inventory has no dedicated Scout identity.

The existing:

- `vitreum_1`;
- `vitreum_2`;
- `vitreum_customer`

must not be repurposed silently.

Before Scout can be live-proven, a separate owner-approved account/identity task must provision the research identity.

## 6.3 Failure behavior

If Scout acquisition breaks:

1. mark the job failed/paused visibly;
2. preserve last-known evidence with freshness state;
3. stop using stale evidence for claims that require freshness;
4. inspect account/session/upstream breakage;
5. repair/re-authenticate/update the same selected path;
6. rerun bounded qualification.

Do **not** automatically switch to:

- HikerAPI;
- Apify;
- Bright Data;
- Virlo;
- browser DOM scraping;
- web-session GraphQL;
- a second private API client.

## 6.4 Public-acquisition migration gate

A different public acquisition path requires a new explicit architecture decision when measured evidence shows one or more of:

- repeated upstream/session incidents materially interrupt product value;
- operator minutes/maintenance TCO exceed the value of self-management;
- required public surfaces cannot be obtained at acceptable quality;
- Persian/local discovery recall fails the product floor;
- account-state burden is operationally unacceptable;
- a managed provider demonstrably improves coverage/quality/TCO enough to justify migration.

Migration means **replace the selected path after evaluation**, not run a permanent fallback mesh.

---

# 7. Official first-party decision

Official Social / Zernio remains the connected-customer truth plane.

Use it where supported for:

- connected Instagram identity;
- own profile/content;
- first-party analytics/metrics;
- follower/activity evidence;
- owned comments/inbox/mentions/messages;
- publish/schedule;
- provider read-back/results.

Current Gate-B truth:

- P1-04.5 provider completeness is accepted component evidence.
- P1-04.6 live/runtime account acceptance remains a prerequisite for live proof.
- A provider endpoint existing in the catalog does not make an entire canonical action operational.

No public Scout or Advanced Browser fallback replaces missing official first-party truth.

If required first-party data is unavailable:

- degrade confidence;
- use a clearly labeled cold-start prior when semantically valid;
- run a bounded experiment;
- or return NO_ACTION/INSUFFICIENT_EVIDENCE.

---

# 8. AI architecture decision

## 8.1 What Coach needs from shared AI

Coach needs a purchased external AI capability with enough quality for:

- native short-video understanding;
- audio + visual semantics;
- Persian;
- English;
- mixed Persian/English;
- structured typed output;
- text reasoning;
- customer-specific strategy/adaptation;
- natural contextual drafting.

## 8.2 What R10 does not select

R10 does **not** select:

- OpenAI vs Anthropic vs Gemini vs Qwen or another provider;
- direct provider vs marketplace/reseller;
- model name;
- reasoning effort;
- AI Runtime deployment topology;
- vector store;
- embedding provider/dimension;
- cross-provider fallback.

P1-03.3 explicitly leaves these OPEN/deferred.

## 8.3 Phase-1 preference, if evaluation permits

The preferred Coach consumption shape is:

> **one purchased external multimodal provider, as few model SKUs as practical, behind the shared provider-neutral authority.**

This is an optimization target, not a provider freeze.

## 8.4 Minimum Coach AI task surface

### MEDIA_UNDERSTANDING

Input:

- one selected Reel/video;
- public platform metadata;
- immutable evidence IDs;
- extraction schema.

Output:

- visible text;
- spoken content;
- hook;
- scenario/narrative;
- visual grammar;
- approximate temporal structure;
- CTA;
- audio role;
- uncertainty;
- typed fingerprint.

### COACH_REASONING

Input:

- Business Truth;
- deterministic evidence bundle;
- typed trends/patterns;
- first-party results;
- Community opportunities;
- constraints/capacity;
- recent outcomes;
- open experiments.

Output:

- diagnosed bottleneck;
- customer applicability;
- hypothesis;
- small prioritized recommendation set;
- content/community prescription;
- experiment;
- rationale/evidence refs;
- uncertainty;
- measurement/review/stop conditions.

### CONTEXTUAL_DRAFT

Only after the action is semantically eligible.

May produce:

- contextual comment draft;
- warm DM/outreach draft;
- permission-request wording;
- CTA/caption copy.

It does not authorize or dispatch.

## 8.5 Same-path repair

Allowed:

- schema validation;
- bounded retry to the same selected provider/path;
- prompt/schema/config correction;
- model/SKU change only under shared AI authority.

Not owned or introduced by Coach:

- silent/Coach-private cross-provider fallback;
- local-model emergency fallback;
- specialist service swarm.

The **shared AI** cross-provider fallback topology remains explicitly **OPEN/deferred under P1-03.3**. If that shared authority later adopts a fallback policy, Coach may consume it through the shared interface without owning provider routing.

---

# 9. Why no local AI / OCR / STT / vector stack

## 9.1 No local AI

At <=5 customers, local GPU/model operations add:

- deployment;
- model serving;
- hardware/host cost;
- observability;
- updates;
- quality benchmarking;
- operational ownership;

without evidence that they improve the Coach job enough to justify the burden.

Explicit owner decision: no local/self-hosted AI.

## 9.2 No separate OCR

The requirement is “understand visible text in selected media,” not “operate an OCR product.”

Default:

```text
selected Reel -> shared multimodal call -> visible_text[] + timestamps + uncertainty
```

Add specialist OCR only after a representative benchmark proves a product-critical failure, simpler prompt/model/resolution adjustments fail, and the new component materially changes recommendation quality.

## 9.3 No separate STT

Default:

```text
selected Reel -> same multimodal call -> spoken_hook/transcript/CTA/narrative
```

Specialist STT requires measured product-critical failure, not the existence of a transcription subproblem.

## 9.4 No separate shot detector/video indexer

Coach needs reusable creative structure, not frame-perfect NLE edit decisions.

Default:

- AI interprets approximate temporal/edit structure;
- ordinary code calculates simple derived metrics.

## 9.5 No Coach-specific vector database/embedding pipeline

At <=5 customers, the primary state is structured and bounded:

- accounts;
- content IDs;
- evidence;
- metrics;
- fingerprints;
- target relationships;
- experiments;
- outcomes.

Relational filtering + indexed structured data + AI on small filtered sets is sufficient until measured scale/latency/cost says otherwise.

If the shared Knowledge system later exposes retrieval, Coach may consume it through that shared authority.

---

# 10. Canonical data model principle

R10 does not freeze cross-domain schemas, but the architectural data families are clear.

The canonical product must persist stable, versioned identities for:

1. Business Truth.
2. Public Observation / evidence.
3. First-party Observation.
4. Creator/account/content identity.
5. Media fingerprint.
6. Pattern/cluster and lifecycle state.
7. Target relevance and opportunity state.
8. Relationship state.
9. Experiment/hypothesis.
10. Growth Plan / recommendation version.
11. Proposed Directive / content intent.
12. Authorization decision.
13. Execution command/result.
14. Platform outcome.
15. Relationship outcome.
16. Business outcome.
17. Attribution/lineage.
18. Empirical estimate/learning state.
19. Explicit user feedback.

### Invariants

- provider raw fields never become product semantics by accident;
- observed and inferred fields stay separate;
- every material factual claim carries evidence IDs;
- source/method/observed time/version are retained;
- historical decisions are immutable/versioned;
- one recommendation can expire/supersede without deleting history;
- AI output is never the source of platform facts.

---

# 11. Trend / Content Intelligence final mechanism

```text
public observations
 -> canonical identity + provenance
 -> creator/customer/niche baseline
 -> deterministic outlier candidate
 -> cheap shortlist
 -> selected-media understanding
 -> typed fingerprint
 -> independent recurrence
 -> recency / velocity / lifecycle / confidence
 -> customer applicability
 -> original adaptation
 -> experiment / content prescription
 -> outcome
 -> learning
```

## Required distinctions

### Outlier is not trend

One unusually successful item is evidence of a possible mechanism, not a trend.

### Recurrence before trend claim

Trend confidence requires repeated independent evidence across relevant creators/accounts/time.

### Lifecycle is not “trending=true”

The system needs versioned states such as:

- REPEATED_PATTERN;
- EMERGING/RISING;
- SUSTAINED;
- DECLINING;
- EXPIRED_OR_STALE;
- INSUFFICIENT_EVIDENCE.

Exact names/thresholds remain evaluative, but the stateful concept is decided.

### Audio

AI may interpret an audio's role.

AI does not own:

- exact audio ID;
- title/artist when platform data exists;
- observed usage history;
- velocity calculations.

### Originality

Coach adapts the mechanism to the customer's:

- objective;
- audience;
- offer;
- assets;
- geography/language;
- constraints.

It does not copy viral creative wording/assets.

---

# 12. Community Intelligence final mechanism

```text
Business Truth + owner seeds + public discovery
 -> canonical target
 -> hard eligibility
 -> durable relevance
 -> fresh opportunity
 -> relationship/cooldown/saturation state
 -> semantic value
 -> action feasibility
 -> priority
 -> proposed action or NO_ACTION
 -> authorization
 -> static executor
 -> result
 -> relationship/business learning
```

## Target graph

The graph is broader than competitors:

- direct peers;
- complementary businesses;
- local hubs/community pages;
- creators/experts;
- partners/suppliers;
- customer communities;
- existing advocates/customers;
- prospects/leads when policy permits.

## Key invariant

A high-value durable target can have no worthwhile action today.

```text
strong target != action now
```

## Rejected default behavior

The architecture must mechanically prevent:

- generic comments for visibility;
- random/mass likes;
- fixed follow quotas;
- follow-back farming;
- retaliatory unfollow;
- bulk cold DM;
- engagement pods;
- bought engagement;
- mass platform-sensitive interaction quotas;
- recipient-agnostic “send/share to N people” engagement bait.

---

# 13. Proposal, authorization and execution

## 13.1 Coach ends at proposed intent

The final Coach boundary is:

```text
evidence-backed semantic decision
 -> typed proposal
 -> authorization_state = PROPOSED_ONLY
```

A proposal carries:

- what;
- why;
- target/reference;
- evidence IDs;
- confidence/uncertainty;
- requested capability;
- timing/expiry;
- measurement;
- review condition;
- stop condition.

It does not contain implicit authority.

## 13.2 Authorization remains separate

AI cannot set:

- authorized=true;
- approval state;
- runtime route;
- customer permission;
- side-effect retries.

## 13.3 Static execution ownership

| Action family | Static plane |
|---|---|
| generate/edit/render content | Content Studio |
| publish/schedule | Official Social |
| owned-media comment/inbox response | Official Social |
| supported mention/message operations | Official Social |
| outbound DM/outreach | Official Social |
| external target like/unlike | Advanced |
| external target contextual comment/reply | Advanced |
| follow/unfollow | Advanced |
| security/account ownership chores | Human/Admin |
| real-world raw input | Human/business + Content/Admin intake |
| booking/lead handoff | Admin/CRM/human |
| Scout feed/reference tuning | internal Scout only |

No runtime fallback exists between these planes.

---

# 14. Current blocked action families

R10 does not erase R9B blockers.

## C04 — Story reply/reaction

Status:

**provider/product-policy blocked**

Reason:

- Story read/message primitives do not prove exact Story-linked reply/reaction semantics;
- Advanced has no Story playbook;
- generic `sendMessage` is not sufficient proof.

Decision:

leave unsupported until an exact Official/product operation with Story-linked read-back is accepted.

## C05 — full mention/tag/UGC permission/reshare family

Supported subparts such as mention reply/message may use Official Social.

The full canonical family remains blocked because exact UGC reshare semantics are not accepted/proven.

No Browser fallback.

## C09 — profile/content/audience mutation family

Do not treat:

- generic provider `updateProfile`;
- Facebook pin/edit operations;
- unrelated provider resources

as proof of Instagram bio/name/category/post-pin/Close Friends operations.

Each subtype needs explicit product/provider support and one static route.

## C14 — Scout curation

Status:

**account-state blocked**

A dedicated internal Scout identity is required.

No existing QA/customer identity is silently repurposed.

---

# 15. Advanced execution decision

Advanced is a deterministic actuator, not an AI agent.

## 15.1 Final chain

```text
authorized typed command
 -> per-customer queue
 -> fixed-order due customer batch
 -> one global runtime slot
 -> existing Dedicated Vitreum Browser
 -> Playwright-over-CDP
 -> versioned deterministic playbook
 -> semantic read-back
 -> audit/result
```

## 15.2 Phase-1 playbooks

Only:

- FOLLOW_PROFILE;
- UNFOLLOW_PROFILE;
- LIKE_MEDIA;
- UNLIKE_MEDIA;
- COMMENT_ON_EXTERNAL_MEDIA;
- REPLY_TO_EXTERNAL_COMMENT.

## 15.3 Operational rules

- one customer at a time;
- one logical Advanced slot;
- no browser farm;
- no customer interleaving mid-batch;
- release slot rather than waiting for future work;
- direct canonical target navigation;
- visible normal UI;
- no stealth/evasion;
- challenge/restriction/wrong-account/UI drift stops the batch;
- ambiguous write -> UNKNOWN_OUTCOME;
- no blind retry;
- no AI inside execution;
- no private API;
- no Official-to-Browser fallback.

First controlled real write still belongs to P1-02.15 + fresh owner authorization.

---

# 16. Scheduling / automatic-by-default product behavior

The Coach should be proactive without becoming autonomous at the write boundary.

## Automatically refresh

- public evidence;
- first-party evidence;
- candidate baselines/outliers;
- trend lifecycle/confidence;
- customer applicability;
- relationship/opportunity state;
- experiment review;
- outcome/learning state.

## Automatically synthesize

- daily decision brief;
- weekly learning review;
- meaningful alerts.

## Do not require the user to press “Analyze”

Normal state is:

> the system has already prepared what materially changed and what is worth doing.

## Do not generate activity to fill a quota

A valid day can contain:

```text
NO_ACTION
```

## User-facing daily surface

Target:

- 0–3 material decisions/opportunities, not a frozen numerical product guarantee;
- active experiment(s);
- why each item matters;
- evidence summary;
- what Vitreum can do;
- required owner decision/approval;
- next review point.

The exact count remains OPEN_EVAL.

## Weekly surface

Answer:

- what worked;
- what failed;
- what changed;
- which hypothesis strengthened/weakened;
- which trend changed lifecycle;
- what should stop;
- what should be repeated;
- what should be tested next;
- what evidence is missing;
- what business outcome moved.

Not seven daily summaries pasted together.

---

# 17. UX decision

The default front door should be a **decision/attention inbox**, not analytics charts.

## Default card

Show:

1. what changed / what is worth doing;
2. why;
3. evidence summary;
4. confidence/unknowns;
5. proposed next action/experiment;
6. whether owner approval/input is required;
7. when it will be reviewed.

## Drill-down

Expandable:

- source posts/accounts;
- first-party metrics;
- trend history;
- outcome lineage;
- model interpretation;
- uncertainty;
- raw evidence refs where appropriate.

## Conversation

Conversation is secondary and useful for:

- “why?”;
- “show evidence”;
- “give me lower-effort version”;
- “what did we learn?”;
- “what if we target X?”;
- “draft the comment/caption.”

The customer should not have to ask the product every morning what to do.

---

# 18. Phase-1 learning architecture

“Learn tomorrow” means persisted empirical state.

## Persist

- recommendation/version;
- hypothesis;
- evidence;
- action actually authorized/executed;
- content/action identity;
- observed platform result;
- relationship result;
- business result;
- context/segment;
- experiment review;
- explicit user feedback.

## Compute deterministically

- timing estimates;
- tactic success by context;
- target/relationship outcomes;
- content-pattern outcomes;
- format/surface comparison;
- experiment criterion result.

## AI role

AI may summarize:

> what we learned and what should change.

It does not own the underlying learned state.

## Explicitly excluded

- online model training;
- RL;
- contextual bandits;
- local fine-tuning;
- “Coach memory model” as a separate subsystem.

These may be reconsidered only if simple empirical state proves inadequate.

---

# 19. Evidence hierarchy

When evidence conflicts, use this order:

1. customer business objective and constraints;
2. verified business outcome;
3. first-party social/content performance;
4. controlled experiment result;
5. relevant fresh public niche/competitor evidence;
6. creator/customer-relative baseline;
7. recurrent external pattern;
8. industry prior;
9. generic best practice.

Generic advice must not override customer-specific first-party/business evidence.

---

# 20. Failure / abstention architecture

R10 chooses visible failure over hidden fallback.

## Evidence failure

If evidence is weak:

- NO_ACTION;
- INSUFFICIENT_EVIDENCE;
- low-confidence bounded experiment;
- request one concrete missing input.

## Scout failure

- pause;
- mark health;
- preserve freshness;
- repair same path;
- no automatic alternate provider.

## Official Social failure

- preserve provider/connection error;
- do not route to Advanced;
- Coach may reduce confidence or abstain.

## AI failure

- validate schema/evidence refs;
- bounded same-path repair/retry;
- fail task if still invalid;
- no hidden second provider.

## Advanced failure

- stop affected customer batch;
- persist typed failure/UNKNOWN_OUTCOME;
- no blind side-effect retry;
- no Official fallback.

## Blocked subtype

Return explicit unsupported/provider-policy state.

Do not turn unsupported behavior into a Browser task just to make the feature exist.

---

# 21. Repair and migration rules

## 21.1 Same-path repair before architecture growth

For Scout/AI/Browser/provider problems, attempt in this order where applicable:

1. verify source facts/identity;
2. repair credential/session/account state;
3. update selected library/provider integration;
4. improve prompt/schema/configuration;
5. improve media resolution/FPS/selection;
6. correct deterministic data quality;
7. rerun representative qualification.

## 21.2 Add or replace a component only after measured failure

Before adding a new technology, require all:

1. current product-critical requirement;
2. measured failure of the simpler selected path;
3. simpler config/model/prompt/data fixes have failed;
4. new component materially closes the gap;
5. cost/maintenance is acceptable;
6. no simpler replacement produces equivalent improvement.

## 21.3 Migration is not runtime fallback

Examples:

- move Scout from instagrapi to a managed public-data provider;
- replace external AI provider/model;
- add specialist OCR/STT;
- add a vector retrieval layer;
- replace Playwright-over-CDP implementation.

Each is a deliberate versioned architecture migration after benchmark/owner decision.

The old and new implementation may coexist during controlled migration/verification if needed, but the product does not operate them as a permanent automatic fallback mesh.

---

# 22. <=5-customer economics

R10 uses economics to reject unnecessary infrastructure, not to pretend exact future costs are frozen.

## 22.1 Public Scout acquisition

Selected self-managed path:

- library/request fee: effectively $0;
- incremental runtime: one small bounded worker;
- no browser farm;
- no per-customer always-on process.

Unpriced/OPEN operational costs:

- disposable Scout account provisioning;
- phone/email/SMS if applicable;
- proxy/network if needed;
- operator maintenance;
- upstream breakage incidents.

The main cost risk is **maintenance/operator time**, not compute.

## 22.2 Managed public-data alternative as migration benchmark

Historical R2 planning showed a disciplined managed service could be in the **tens of dollars per month** for <=5 customers; one lean Virlo scenario was roughly **$70–$80/month**.

That evidence means:

> do not preserve self-managed acquisition out of ideology if measured maintenance TCO becomes worse.

It does **not** justify paying for a managed provider now or creating an automatic fallback.

## 22.3 Selected-media AI

Historical R6 planning estimated a typical shortlisted ~30-second Reel around **$0.04** on the then-evaluated native-video model profile.

Illustrative legacy planning:

- 5 analyzed Reels/day/customer × 5 customers -> ~750 Reels/month -> **~$30/month**;
- 10/day/customer -> ~1,500 Reels/month -> **~$60/month**.

These are planning references, not current provider commitments.

The final provider/model price remains OPEN under P1-03.3.

## 22.4 Strategy/reasoning AI

Latest Coach research benchmark used a representative 100k-input + 10k-output strategy workload.

Illustrative published-screen prices at research time ranged roughly:

- low-cost challenger: ~**$0.18/cycle**;
- mid candidates: ~**$0.30–$0.45/cycle**;
- high-end escalation: ~**$0.60–$1.20/cycle**.

If five customers each receive one full strategy synthesis daily:

```text
~150 cycles / month
```

Illustrative inference-only range:

```text
~$27–$180/month
```

A mid-tier ~$0.30/cycle planning point would be:

```text
~$45/month
```

Again: this is not a provider freeze, and actual token/media usage should be measured.

## 22.5 Practical base planning envelope

A simple illustrative startup case:

- one daily strategy synthesis/customer: ~$45/month at a mid benchmark point;
- five selected media/day/customer: ~$30/month historical media planning point;
- Scout request billing: $0 library fee;
- existing Browser: no browser farm;
- normal product hosting/storage: shared infrastructure, not Coach-exclusive.

Illustrative external AI subtotal:

```text
~$75/month for five customers
```

This excludes:

- reseller markup;
- changed provider pricing;
- Zernio/service commercial costs;
- account/proxy/network costs;
- operator time;
- ordinary Vitreum hosting.

The correct Phase-1 cost control is not “build local AI.”

It is:

1. shortlist before AI;
2. cache immutable media understanding;
3. avoid re-analyzing unchanged media;
4. batch semantic classification;
5. call drafting only for eligible actions;
6. use the smallest model/SKU that passes quality evaluation;
7. record per-task tokens/cost/latency.

---

# 23. Why this architecture is appropriate at <=5 customers

It avoids scaling infrastructure before the product has scaling demand.

Not required:

- per-customer Scout;
- per-customer Browser process;
- browser farm;
- crawler cluster;
- GPU fleet;
- local inference;
- vector database;
- Kafka/event mesh solely for Coach;
- autonomous agent framework;
- multiple public acquisition vendors;
- multiple media intelligence services.

The main Phase-1 operational workloads can be:

- one shared Scout identity/worker;
- scheduled bounded research jobs;
- relational persistence;
- normal product background jobs;
- one logical Advanced Browser slot;
- selective shared AI calls.

This is enough to prove the product loop before optimizing for larger scale.

---

# 24. Current implementation/proof reality from R9B

Gate-B architecture is selected, but operational readiness is not complete.

Final R9B action verdicts:

| Current verdict | Count |
|---|---:|
| dependency-blocked | 61 |
| provider/product-policy blocked | 3 |
| account-state blocked | 1 |
| operational now at full E2E proof | 0 |

Highest proof distribution:

| Proof | Count |
|---|---:|
| SOURCE_CONTRACT | 37 |
| UNIT_COMPONENT | 21 |
| HOSTED_INTEGRATION | 7 |
| LIVE_READ_ONLY | 0 |
| LIVE_CONTROLLED_WRITE | 0 |
| TRUE_VITREUM_E2E | 0 |

This is not a contradiction.

R10 answers **what architecture to build around the frozen action contract**.

R9B answers **what is actually proven right now**.

The selected architecture must consume these blockers rather than relabel them.

---

# 25. Dependency order implied by Gate-B

R10 does not implement these tasks, but the shortest coherent dependency order is clear.

## P0 — shared AI authority correction

**P1-03.3**

Keep provider/model/runtime/vector/fallback topology OPEN until actual purchased APIs are evaluated.

## P1 — Business Truth / shared AI capability foundation

**P1-03 / P1-04**

Needed for:

- versioned Business Truth;
- provider-neutral AI requests/results;
- business routes/CRM;
- approved facts.

## P2 — Scout identity and worker

Separate owner-approved Scout identity task + Growth Coach implementation.

Prove:

- login/session reuse;
- account health;
- search;
- related profiles;
- Reels/media;
- stable evidence provenance;
- failure/repair.

## P3 — canonical evidence + deterministic Coach intelligence

**P1-07**

Implement:

- public evidence persistence;
- identity/dedupe;
- baselines/outliers;
- pattern history/lifecycle;
- target/relationship/opportunity state;
- proposal lifecycle.

## P4 — Official first-party acceptance

**P1-04.6**

Prove live safe reads for `vitreum_1`.

## P5 — shared AI evaluation/integration

Evaluate:

- Persian;
- English;
- mixed Persian/English;
- video understanding;
- strategy reasoning;
- evidence citation;
- abstention;
- structured output;
- cost/latency.

## P6 — Content Studio

**P1-05**

Complete content intent -> asset/package handoff.

## P7 — Measure / Attribution / Learning

**P1-06**

Complete the closed loop.

## P8 — Advanced qualification/actuator

In order:

1. P1-02.14 read-only qualification;
2. P1-02.14A deterministic playbooks;
3. P1-02.15 first controlled owner-authorized write.

## P9 — blocked subtype decisions

C04/C05/C09 receive explicit product/provider decisions.

A supported result or an explicit “unsupported in Phase 1” result are both valid architecture outcomes.

---

# 26. What should not be built for Growth Coach Phase 1

Do not build:

- Virlo/Hiker/Apify/Bright as active backup paths;
- generic provider-routing engine for public discovery;
- second/private acquisition fallback;
- Scout browser crawler beside instagrapi;
- local LLM/VLM;
- local Whisper;
- Tesseract/OCR microservice;
- dedicated shot-detection service;
- cloud transcription+OCR+vision composition;
- video-indexing database;
- music-fingerprinting provider;
- Coach vector DB;
- Coach embedding jobs;
- Coach RAG framework separate from shared Knowledge;
- Coach-private model-router/fallback mesh (shared-AI fallback topology remains OPEN under P1-03.3);
- AI web agent for Instagram execution;
- one “AI agent” per Coach feature;
- separate timing AI;
- separate trend AI;
- separate comment AI service;
- RL/bandits/model training;
- browser farm;
- one Browser per customer;
- one Scout per customer;
- one Scout per language;
- autonomous mass engagement;
- giant analytics dashboard as the primary Coach UX;
- generic workflow builder inside Coach;
- duplicate inbox/scheduler/editor owned by Coach.

---

# 27. Owner-facing choices after Gate-B

Most architecture is decided. The remaining owner/coordinator decisions are narrow.

## Decision 1 — provision Scout identity

Required before A02/C14 live proof.

Recommended:

> approve one dedicated disposable/internal Scout identity, separate from the three existing QA/customer-role accounts.

## Decision 2 — complete P1-03.3 AI authority

Evaluate actual purchasable external APIs and select shared provider/model/runtime policy.

R10 recommends the smallest provider/model set that passes quality, but does not select it.

## Decision 3 — blocked Instagram subtypes

Choose whether Phase 1 should support:

- C04 exact Story reply/reaction;
- C05 UGC reshare;
- C09 profile/content/audience mutation subtypes.

If not product-critical, leave them explicitly unsupported rather than adding Browser automation.

## Decision 4 — proof before autonomy

Keep Advanced public writes gated until:

- read-only qualification;
- deterministic actuator;
- fresh owner authorization;
- controlled `vitreum_2` proof.

No architecture decision in R10 weakens that gate.

---

# 28. Gate-B acceptance criteria

The architecture is accepted if implementation preserves all of these.

### Simplicity

- one public Scout path;
- one official first-party plane;
- one shared AI authority;
- as few model SKUs as quality allows;
- existing Browser reused;
- no specialist-service proliferation.

### Truth

- Business Truth is product-owned;
- platform facts come from platform/provider;
- provenance is durable;
- observed/inferred separated;
- AI cannot invent source facts.

### Intelligence

- deterministic candidate reduction before AI;
- selected-media AI only when it can change a decision;
- recurrence before trend;
- customer-specific adaptation;
- first-party evidence outranks generic advice.

### Control

- proposed != authorized;
- one static execution plane/action;
- no fallback;
- no AI in execution;
- no blind retry after ambiguous write.

### Learning

- outcome identity and lineage persisted;
- customer-specific empirical state updated;
- stale recommendations suppressed;
- next decision changes from observed evidence.

### Product UX

- proactive decision-first surface;
- small attention budget;
- evidence expandable;
- NO_ACTION understandable;
- conversation helpful but not required;
- approval concentrated near irreversible writes.

---

# 29. Final Gate-B architecture diagram

```text
                     VITREUM GROWTH COACH — PHASE 1

        +------------------------------------------------------+
        | BUSINESS TRUTH / ADMIN                               |
        | objective, offer, audience, geo, language, capacity  |
        | exclusions, approved claims, assets, conversion path |
        +---------------------------+--------------------------+
                                    |
                         canonical customer context
                                    |
              +---------------------+----------------------+
              |                                            |
              v                                            v
+-------------------------------+             +-----------------------------+
| INTERNAL SCOUT                |             | OFFICIAL SOCIAL / ZERNIO    |
| dedicated disposable identity |             | connected customer account  |
| Python + instagrapi           |             | first-party truth/outcomes  |
| one selected public path      |             | owned social operations     |
+---------------+---------------+             +--------------+--------------+
                |                                            |
                | normalized public observations             | first-party facts
                +---------------------+----------------------+
                                      |
                                      v
                    +-----------------------------------+
                    | CANONICAL RELATIONAL EVIDENCE     |
                    | IDs / history / provenance / time |
                    +----------------+------------------+
                                     |
                                     v
                    +-----------------------------------+
                    | DETERMINISTIC INTELLIGENCE        |
                    | eligibility / baselines/outliers  |
                    | recurrence/lifecycle/timing       |
                    | relationship/opportunity/state    |
                    +----------------+------------------+
                                     |
                      shortlist / typed evidence
                                     |
                 +-------------------+------------------+
                 |                                      |
                 v                                      v
      +---------------------------+         +---------------------------+
      | SHARED EXTERNAL AI        |         | DETERMINISTIC STATE       |
      | MEDIA_UNDERSTANDING       |         | metrics/policy/lifecycle  |
      | COACH_REASONING           |         | experiment/learning state |
      | CONTEXTUAL_DRAFT          |         +-------------+-------------+
      +-------------+-------------+                       |
                    |                                     |
                    +-------------------+-----------------+
                                        |
                                        v
                          +---------------------------+
                          | GROWTH COACH               |
                          | evidence-backed decision   |
                          | action/experiment/NO_ACTION|
                          +-------------+-------------+
                                        |
                                        v
                          +---------------------------+
                          | PROPOSED TYPED INTENT      |
                          | PROPOSED_ONLY              |
                          +-------------+-------------+
                                        |
                                        v
                          +---------------------------+
                          | AUTHORIZATION / POLICY     |
                          | deterministic / human      |
                          +-------------+-------------+
                                        |
             +--------------------------+---------------------------+
             |                          |                           |
             v                          v                           v
     +---------------+         +------------------+        +----------------+
     | CONTENT STUDIO|         | OFFICIAL SOCIAL  |        | ADVANCED       |
     | assets/render |         | publish/inbox/DM |        | external UI    |
     +-------+-------+         +---------+--------+        +--------+-------+
             |                           |                          |
             +---------------------------+--------------------------+
                                         |
                                         v
                               +--------------------+
                               | RESULT / OUTCOME   |
                               +---------+----------+
                                         |
                                         v
                           +-----------------------------+
                           | MEASURE / ATTRIBUTION       |
                           | EMPIRICAL LEARNING          |
                           +--------------+--------------+
                                          |
                                          +-----> NEXT CYCLE
```

Admin/CRM/human execution paths plug into the authorization/result boundary where the canonical action requires them.

---

# 30. Final Gate-B verdict

## Architecture verdict

**APPROVE the minimal R8B/R9/R9A/R9B-derived architecture for Phase 1.**

The selected architecture is:

> **one public Scout/instagrapi path + one official first-party plane + canonical relational evidence/history + deterministic intelligence/control + one shared purchased external multimodal AI capability for semantic/creative work + typed proposed intents + statically routed downstream executors + persisted outcome learning.**

## Why

It covers the complete frozen Coach job without adding technology that current product requirements do not justify.

It is appropriate for <=5 customers because:

- public acquisition can run through one bounded Scout;
- first-party truth reuses the official Social plane;
- current Browser can serialize Advanced actions through one slot;
- only shortlisted media consumes multimodal AI;
- relational state is sufficient at current scale;
- learning is ordinary data/statistics;
- product UX can be automatic without making execution autonomous.

## Operational readiness verdict

**NOT READY AS A COMPLETE LIVE PRODUCT YET.**

That remains governed by R9B:

- 61 dependency-blocked actions;
- 3 provider/product-policy blocked action families;
- 1 account-state blocked action;
- zero TRUE_VITREUM_E2E action proofs at R9B close.

Gate-B selects the architecture.

It does not rewrite proof status.

---

# 31. Primary source artifacts consumed

R10 directly reconciles:

- `VITREUM_GROWTH_COACH_GATE_A_RESEARCH_2026-12-09.md` — R1 terminology + Gate-A evidence.
- `VITREUM_GROWTH_COACH_VIRLO_DUE_DILIGENCE_2026-12-09.md` — R2.
- `VITREUM_GROWTH_COACH_SELF_MANAGED_SCOUT_RESEARCH_2026-12-09.md` — R3.
- `VITREUM_GROWTH_COACH_WEB_SESSION_VS_SECOND_LOGIN_2026-12-09.md` — R4.
- `VITREUM_GROWTH_COACH_PROVIDER_INDEPENDENCE_RESEARCH_2026-12-09.md` — R5.
- `VITREUM_GROWTH_COACH_REEL_UNDERSTANDING_TOOLS_2026-12-09.md` — R6.
- `VITREUM_GROWTH_COACH_COMPETITOR_PRODUCT_STUDY_2026-12-09.md` — R7.
- `VITREUM_GROWTH_COACH_HANDS_ON_COMPETITOR_MASTERY_2026-12-10.md` — R7B.
- `VITREUM_GROWTH_COACH_DEEP_COMPETITOR_MASTERY_REFRESH_2026-12-10.md` — R7C.
- `VITREUM_GROWTH_COACH_COMPETITOR_KNOWLEDGE_BASE_2026-12-11.md` — R7D.
- manual Coach sample corpus / R7E.
- `VITREUM_GROWTH_COACH_COMMUNITY_INTELLIGENCE_RESEARCH_2026-12-09.md` — R8.
- `VITREUM_GROWTH_COACH_SELF_MANAGED_FEASIBILITY_AUDIT_2026-12-10.md` — R8A.
- `VITREUM_GROWTH_COACH_MECHANISM_AI_BOUNDARY_REFINEMENT_2026-12-10.md` — R8B.
- `VITREUM_GROWTH_COACH_TREND_CONTENT_INTELLIGENCE_RESEARCH_2026-12-09.md` — R9.
- `VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md` — R9A.
- `VITREUM_GROWTH_COACH_ACTION_COMPLETENESS_AUDIT_2026-12-11.md` — R9A2.
- `VITREUM_GROWTH_COACH_E2E_REQUIREMENTS_2026-12-11.md` — R9B.
- `VITREUM_GROWTH_COACH_ADVANCED_INTERACTION_EXECUTION_PLAN_2026-12-12.md`.
- accepted Zernio capability/handoff artifacts under `research/p1-04-5-zernio-completeness/`.
- current Growth Coach/Community source/tests.
- current Vitreum.Social source.
- current P1-03.3 Shrimp authority.

---

# 32. Final owner summary

The final Coach should feel simpler than the architecture behind it.

The customer should experience:

```text
Vitreum already watched.
Vitreum noticed what matters.
Vitreum knows my business context.
Vitreum gives me the smallest useful next move.
Vitreum can show me why.
Vitreum asks approval only where needed.
Vitreum remembers what happened.
Tomorrow's advice changes because of the result.
```

The system underneath should remain:

```text
few components
few AI calls
strong provenance
deterministic control
explicit failure
no hidden fallback
measurable outcomes
versioned learning
```

**R10 Gate-B architecture status: FINALIZED.**

**Implementation and live-proof status: governed by R9B and owning downstream tasks; not upgraded by this document.**
