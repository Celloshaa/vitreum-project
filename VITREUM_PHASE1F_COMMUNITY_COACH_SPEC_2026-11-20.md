# Vitreum Phase 1F — Community Growth Coach Test Scaffold and Research Notes

Date: 2026-11-20
Updated authority note: 2026-11-30
Status: **TEST/RESEARCH SCAFFOLD ONLY — NOT A FINAL COACH CONTRACT**
Scope: exploratory Community discovery, indexing, opportunity ranking, action selection, timing and learning ideas used to build and evaluate bounded simulations. No live Community write is authorized by this document.

## 0. Binding non-finality decision — 2026-11-30

The owner explicitly states that the current Community Coach simulation is **only a test simulation of possible behavior**. Nothing about the final Coach has been frozen yet: not behavior, output structure, directive schema, action vocabulary, ranking model, scheduler semantics, timing model, learning loop, action-count behavior, or UI/API contract.

All typed objects and flows in this document (`NicheProfile`, `CommunityOpportunity`, `CommunityDirective`, action grades, routes, cooldown/timing examples, and the 1–10 action-capacity simulation) are **provisional experimental vocabulary**. They may be retained, changed, split, merged, or discarded after product discovery and real pilot evidence. Implementations built from them are test harnesses, not product-contract commitments.

## 1. Current test hypothesis — not a final product decision

For the present bounded simulation, Vitreum Community Growth Coach is modeled as a persistent evidence-and-opportunity system rather than an engagement quota bot.

The current **test-only** control-flow hypothesis is:

```text
NicheProfile
  -> multi-source Discovery
  -> Vitreum Community Index
  -> deterministic Eligibility / Safety gates
  -> Target relevance grade
  -> fresh Opportunity detection + grade
  -> Action selection or NO_ACTION
  -> execution-route check
  -> timed CommunityDirective
  -> official provider / limited fallback / no execution
  -> outcome attribution
  -> customer-specific learning
```

The product optimizes downstream business outcomes and relationship value. It does not optimize raw counts of follows, likes or comments.

### Phase-1 AI/execution boundary and infrastructure constraint

Community intelligence may use AI to interpret evidence, rank targets, select a proposed action and draft contextual comment text. The execution plane is deterministic: authentication/session state, authorization, capability routing, cooldown/rate guards, scheduling, idempotency, retries/recovery, challenge/restriction handling, external write dispatch, read-back and audit are never delegated to the model. LIKE/FOLLOW need no model at execution time; COMMENT posting sends the exact approved text without executor improvisation.

The production interaction actuator must also fit the Phase-1 scale/cost envelope: approximately 10 active customer businesses, one modest shared server/pool preferred, no GPU requirement for these writes, queued/serialized execution allowed, and no permanent VM/browser/emulator/worker per customer by default. Account safety is evaluated before UX, and UX before infrastructure cost; a candidate must pass all three.

## 2. Evidence conclusions from the 2026-11-20 refresh

### 2.1 Official Instagram discovery is useful but not a universal niche-search engine

Current Meta Graph API still exposes `business_discovery` for reading public Instagram Business/Creator accounts. Zernio currently exposes this as:

`GET /v1/accounts/{accountId}/instagram/business-discovery?username=...`

Important constraints:
- lookup is by known username, not free-form niche discovery;
- target must be a public Business or Creator account;
- Zernio documents that the calling customer account must be connected through Facebook Login for this Meta route;
- classic Instagram Login receives a typed error and cannot be treated as equivalent.

Therefore Zernio Business Discovery is a **verification/enrichment source for a known professional handle**, not the whole Community discovery engine.

### 2.2 Meta Content Library is not a commercial Vitreum runtime source

Meta Content Library can search public Instagram accounts/posts by keywords and has broad account/post fields, but current access is for qualified academic/non-profit research institutions in Meta Secure Research Environment or approved cleanrooms.

Vitreum must not architect its commercial Community Index around Meta Content Library access.

It is useful as ecosystem evidence, not a production dependency.

### 2.3 First-party customer surfaces are high-confidence seeds

Current official Instagram surfaces provide useful first-party signals:
- own conversations and commenters;
- mentions and tagged media;
- current account/media insights;
- follower/activity metrics where available;
- `online_followers` remains an Instagram Insights metric for own-account timing;
- the customer's existing relationship history inside Vitreum.

These are strong seeds because they represent observed customer-specific relationships, not generic popularity.

### 2.4 Public-data discovery may be a separate input adapter

Current HikerAPI publicly documents:
- user/profile search;
- hashtag search and top/recent hashtag media;
- place/location search and media;
- public followers/following;
- public posts/reels/comments;
- no Instagram customer credential required;
- REST pricing from $1/1,000 requests on Standard to $0.60/1,000 at higher prepay tier;
- public data only.

This can be evaluated as a **replaceable public-data discovery adapter**, not as Community database truth and not as the customer write executor.

Its data provenance/risk/commercial terms must remain explicit, and cached Community Index records must retain discovery source and verification timestamps.

### 2.5 Broad averages do not establish universal growth rules

Current empirical literature supports context dependence rather than universal rituals:
- 2025 meta-analysis of brand-owned social engagement found a positive relationship with sales but meaningful moderation by content, firm/product and platform context;
- 2025 and 2026 influencer meta-analyses find effectiveness varies by influencer size, credibility, product/message/platform and audience conditions;
- 2024 systematic review describes social engagement as multi-dimensional and fragmented across contexts;
- 2024/2025 timing studies report context-specific timing effects and contradictory findings across datasets;
- Meta's own Instagram Best Practices explicitly includes **personalized** guidance based on account performance.

Therefore:
- no global best posting hour;
- no universal "comment within N minutes";
- no fixed daily follow/like/comment quota;
- no follow-back farming rule;
- no assumption that larger follower count means a better target.

## 3. Evidence taxonomy

Every material discovery/ranking/timing claim must carry an evidence class.

| Evidence class | Meaning | Typical authority | Default treatment |
|---|---|---|---|
| `PLATFORM_CONTRACT` | Current official API/policy behavior | Meta API/docs | Hard capability/constraint |
| `PROVIDER_CONTRACT` | Selected provider documented behavior | Zernio API/docs | Hard adapter capability/constraint |
| `PLATFORM_GUIDANCE` | Official non-contractual best practice | Instagram/Meta creator guidance | Strong hypothesis, contextual |
| `BUSINESS_TRUTH` | Owner-approved customer facts/goals/constraints | Vitreum Business Truth | Hard customer context |
| `CUSTOMER_FIRST_PARTY` | Customer's own observed audience/content/relationship data | Zernio/Instagram/Vitreum | Strong customer-specific evidence |
| `VERIFIED_PUBLIC_DATA` | Current public target/account/content fact from a source | Business Discovery/public-data adapter | Evidence with source/age |
| `OBSERVED_OUTCOME` | Real result from prior Vitreum action/content | Outcome store | Strong learning evidence |
| `CONTROLLED_EXPERIMENT` | Deliberate customer-specific exploration | Vitreum experiment | Strong if sample sufficient |
| `EMPIRICAL_EXTERNAL` | Peer-reviewed or credible multi-account research | DOI/research report | Contextual prior, never universal rule |
| `HEURISTIC` | Plausible design rule lacking adequate validation | Internal hypothesis | Must be testable and labeled |
| `ANECDOTE` | Owner/community/practitioner claim | Informal source | Seed hypothesis only |

Each evidence item stores:
- `evidence_type`;
- `source_uri/source_id`;
- `observed_at`;
- `valid_until` or staleness policy where applicable;
- `claim`;
- `scope`;
- `confidence`;
- optional `customer_id`;
- optional `target_account_id`;
- optional `experiment_id`.

Do not silently upgrade `HEURISTIC` or `ANECDOTE` into customer truth.

## 4. NicheProfile contract

One versioned `NicheProfile` per customer strategy context:

```text
NicheProfile
- customer_id
- version
- status: DRAFT | ACTIVE | SUPERSEDED
- products_services[]
- target_audiences[]
- geographies[]
- languages[]
- positioning[]
- relevant_topics[]
- direct_peer_descriptors[]
- complementary_business_descriptors[]
- local_hub_descriptors[]
- creator_descriptors[]
- partner_supplier_descriptors[]
- customer_community_descriptors[]
- seed_accounts[]
- excluded_accounts[]
- excluded_topics[]
- brand_safety_rules[]
- business_goals[]
- capacity_constraints[]
- evidence[]
- owner_confirmed_fields[]
- created_at / updated_at
```

Acquisition policy:
1. infer draft fields from approved Business Truth and existing customer context;
2. mark inferred values as candidates with provenance;
3. ask owner only for material missing/ambiguous fields;
4. owner-confirmed values become active strategy context;
5. changes create a new version; do not mutate historical action rationale.

## 5. Candidate classes

Required classification vocabulary:

- `DIRECT_PEER`
- `COMPLEMENTARY_BUSINESS`
- `LOCAL_HUB`
- `CREATOR`
- `PARTNER_SUPPLIER`
- `CUSTOMER_COMMUNITY`
- `IRRELEVANT`
- `RISKY`

A relevant account does not need to be a competitor.

For local/service businesses, complementary businesses, local hubs and community accounts may have stronger audience overlap and relationship value than a direct peer.

## 6. Discovery architecture

Discovery is an ingestion problem. It does not rank or execute actions.

### 6.1 Source priority

**Tier A — customer/relationship seeds**
- owner-provided seed handles;
- existing DM participants;
- existing comment participants;
- mentions/tags;
- prior collaborators/partners;
- customer existing known relationships;
- previously successful target accounts.

**Tier B — official verification/enrichment**
- Zernio Instagram Business Discovery for known public Business/Creator usernames when the customer's connector supports it;
- own-account insights and media;
- official mention/tag surfaces.

**Tier C — commercial public-data discovery**
- current public user search;
- hashtag/topic search;
- location/place search;
- public follower/following neighborhoods when legally/commercially acceptable;
- current public media/comments for opportunity evidence.

Current HikerAPI is a candidate Tier-C adapter, not a permanent architecture choice.

**Tier D — legitimate external business directories**
- local business directory/search sources where terms allow commercial use;
- customer website/partner lists;
- explicit owner/imported leads.

Resolve external business records to Instagram identity only when evidence supports the mapping.

### 6.2 Not a production source

Meta Content Library is not a Vitreum commercial runtime source under its current research eligibility model.

### 6.3 Discovery output

Each discovered candidate emits:

```text
DiscoveredAccount
- platform
- platform_identity if known
- username
- display_name
- candidate_class_candidate
- discovery_source
- source_query/seed
- discovered_at
- raw_evidence_refs[]
- verification_state
```

It is persisted/merged into the Vitreum Community Index; provider discovery is never the database itself.

## 7. Community Index contract

Start with PostgreSQL plus structured columns, JSONB evidence, trigram/full-text search. Do **not** require a dedicated vector database.

Conceptual entity:

```text
CommunityAccount
- id
- platform
- platform_user_id nullable until verified
- username
- display_name
- account_type
- candidate_class
- classification_confidence
- discovered_at
- last_verified_at
- discovery_sources[]
- topics_services[]
- geography[]
- languages[]
- audience_overlap_evidence[]
- complementarity_evidence[]
- authenticity_evidence[]
- brand_safety_state
- activity_state
- last_content_at
- relationship_state
- prior_interaction_count
- last_interaction_at
- prior_outcome_summary
- execution_capabilities
- excluded_reason nullable
- evidence[]
- source_freshness
```

Identity rules:
- platform stable ID is canonical when available;
- username is mutable display/routing data;
- source-specific IDs never become Community identity;
- merge/dedupe requires evidence;
- preserve classification history/audit.

### 7.1 Embeddings gate

Structured/lexical retrieval is the Phase-1 baseline.

Add embeddings only if a benchmark on the labeled Community eval set materially improves retrieval/ranking for semantically related accounts that structured/lexical search misses, without unacceptable cross-topic false positives or cost.

## 8. Deterministic eligibility and safety gates

A target is **ineligible before ranking** if any hard gate fails:

1. account/customer exclusion or block list;
2. target classified `IRRELEVANT` or `RISKY`;
3. brand-safety rule failure;
4. no sufficiently fresh/verified target identity;
5. private/inaccessible source when required evidence cannot be lawfully obtained;
6. no current valid interaction opportunity for an action requiring content context;
7. customer capacity/policy forbids the interaction;
8. action has no executable route;
9. route is `PRIVATE_LIMITED_FALLBACK` but live qualification is blocked/unavailable;
10. account is in challenge/restriction/recovery state;
11. action-specific cooldown/saturation gate says stop;
12. exact same opportunity/action was already consumed or is pending;
13. generated comment has no contextual value;
14. follow rationale is only follow-back farming or quota fulfillment.

These gates are deterministic product policy, not LLM discretion.

## 9. Ranking model: target relevance is separate from opportunity value

Do not produce one opaque popularity score.

### 9.1 Target relevance grade

A relatively slow-changing grade answering:

> Is this account worth maintaining in this customer's Community Index?

Evidence dimensions:
- business/niche relevance;
- probable audience overlap;
- geography;
- complementarity/peer/partner role;
- authenticity;
- brand safety;
- relationship potential;
- historical outcomes;
- evidence quality/freshness.

Phase-1 grade:
- `T3_STRONG`
- `T2_RELEVANT`
- `T1_WEAK`
- `T0_IRRELEVANT_OR_RISKY`

Follower count is metadata, not a target grade by itself.

### 9.2 Fresh Opportunity grade

An opportunity is a time-bounded reason to act **now**, separate from target quality.

Inputs:
- fresh relevant target content/event;
- content-topic match;
- content age/freshness;
- relationship state;
- prior recent interactions;
- saturation/cooldown;
- customer capacity;
- expected business/relationship value;
- action feasibility;
- evidence confidence.

Phase-1 grade:
- `O3_HIGH_VALUE_NOW`
- `O2_WORTHWHILE`
- `O1_OBSERVE`
- `O0_NO_ACTION`

A `T3` target can have `O0` today.

### 9.3 Ranking order

Initial ranker is gated and lexicographic, not a frozen arbitrary weighted sum:

1. hard eligibility;
2. Opportunity grade;
3. Target relevance grade;
4. expected downstream business-value tier;
5. evidence confidence/freshness;
6. prior outcome quality;
7. lower saturation / healthier relationship spacing;
8. deterministic tie-break.

Models may estimate grades/reasons from evidence, but deterministic gates remain outside the model.

A learned or weighted scorer may replace/tune this only after it beats this baseline on the labeled evaluation set and does not regress safety.

## 10. Opportunity contract

```text
CommunityOpportunity
- opportunity_id
- customer_id
- community_account_id
- source_content_id nullable
- detected_at
- expires_at nullable/evidence-backed
- target_grade
- opportunity_grade
- candidate_actions[]
- evidence[]
- expected_outcome_class
- expected_value_tier
- relationship_state
- saturation_state
- route_options[]
- confidence
- status: OPEN | SELECTED | CONSUMED | EXPIRED | REJECTED
```

No arbitrary fixed freshness duration is universal. `expires_at` derives from opportunity type/source or remains nullable with a freshness model.

## 11. Action selection contract

Action vocabulary:
- `LIKE`
- `COMMENT`
- `FOLLOW`
- `UNFOLLOW` only for explicit product policy, never growth farming
- `COLLABORATION_OUTREACH`
- `OBSERVE`
- `NO_ACTION`

Selection rules:

### LIKE
Use only when:
- the specific content is genuinely relevant;
- action route is currently executable;
- no saturation/safety gate blocks;
- action expresses a meaningful lightweight relationship signal.

### COMMENT
Require at least one contextual value:
- a specific observation;
- useful addition;
- genuine relevant question;
- meaningful acknowledgement;
- relationship-building signal.

If no specific value exists, choose `NO_ACTION`.

Generic praise templates and repeated engagement bait are forbidden.

### FOLLOW
Use only when the account has durable relationship/monitoring value **even if it never follows back**.

Never:
- mass follow;
- follow for follow-back probability alone;
- automatically unfollow non-followers.

### UNFOLLOW
Only when an explicit customer/product policy calls for it, e.g. identity mismatch, brand-safety change, no-longer-relevant maintained relationship, or owner directive.

It is not a churn tactic.

## 12. Execution route contract

Every candidate action resolves to one route before it can be selected:

- `OFFICIAL_PROVIDER`
- `PRIVATE_LIMITED_FALLBACK`
- `UNSUPPORTED`

Route also has state:
- `AVAILABLE`
- `BLOCKED_PREREQUISITE`
- `NOT_QUALIFIED`
- `RISK_REJECTED`
- `NOT_SUPPORTED`

Current Phase-1 state after Phase 1E:
- Zernio remains official transport.
- Private fallback research is selected, but current live requalification is blocked by missing reusable private session state.
- **LIKE, contextual COMMENT, and qualified FOLLOW are mandatory product capabilities. They may be temporarily unavailable at runtime, but they may not be removed from scope.**
- Therefore an action whose only route is the private fallback must currently resolve to `PRIVATE_LIMITED_FALLBACK / BLOCKED_PREREQUISITE` and the Coach must emit `OBSERVE` or `NO_ACTION`, not a hidden browser workaround.
- That safe runtime behavior is temporary: each mandatory action remains an explicit capability gap until an acceptable official-provider or qualified fallback execution route exists.

## 13. CommunityDirective

The Coach produces a typed, auditable directive:

```text
CommunityDirective
- directive_id
- customer_id
- opportunity_id
- target_account_id
- action
- action_payload/comment_text nullable
- rationale
- evidence_refs[]
- evidence_confidence
- expected_outcome_class
- execution_route
- route_state
- not_before
- expires_at
- policy_version
- niche_profile_version
- ranker_version
- requires_owner_approval boolean
- status
```

Execution services do not reinterpret strategy. They authorize and execute the scoped directive or return a typed failure.

## 14. Cooldown and saturation policy

There is no universal "X actions per day" or "wait exactly N hours" rule in Phase 1.

Maintain per customer/target/action:
- last action;
- recent action history;
- recent target content acted on;
- unanswered/negative outcomes;
- relationship state;
- platform/provider/private restriction signals.

Cooldown is a policy decision based on:
- duplicate/opportunity prevention;
- relationship quality;
- prior outcome;
- target activity;
- customer capacity;
- route/account health.

If evidence is insufficient, prefer `OBSERVE` / `NO_ACTION` over quota filling.

Any numeric guardrail used operationally is a configurable safety ceiling backed by Phase 1E/pilot evidence, not a growth target.

## 15. Timing contract

### 15.1 Community interaction timing

Do not claim a universal best engagement time.

Candidate timing features:
- opportunity/content freshness;
- customer timezone/business context;
- target content timestamp;
- relationship state;
- prior customer-specific outcomes for this target/class/action;
- saturation/cooldown;
- execution-route availability;
- account health/risk state;
- customer capacity.

Fresh relevant content may raise Opportunity grade, but "within N minutes" is a hypothesis unless customer-specific experiments prove it.

### 15.2 Own-account publishing/Story timing

Use, in order:
1. customer's own historical outcomes by content purpose/type;
2. current first-party Instagram `online_followers` / follower activity when available;
3. business urgency/context;
4. controlled exploration.

If evidence is insufficient, return `INSUFFICIENT_ACCOUNT_DATA` and explore deliberately rather than importing a global "best time to post".

The historical Trend Coach LinUCB/MABWiser concept remains a candidate only after sufficient arm-level customer data exists and an evaluation shows it improves the chosen business metric.

## 16. Exploration and learning

Early Phase 1:
- evidence-based deterministic policy;
- bounded controlled exploration only among eligible/safe options;
- no adaptive exploration on actions whose execution route is unqualified or account-risky.

Later:
- contextual bandit or another online learner may be evaluated only after enough customer-specific outcome data exists.

Never let exploration bypass:
- brand safety;
- route availability;
- customer authorization;
- saturation/cooldown;
- account-risk controls.

## 17. Outcome hierarchy

Primary optimization hierarchy:

```text
revenue / booking / order
  > qualified lead
  > meaningful conversation
  > relationship / collaboration
  > profile / website / contact action
  > qualified reach / engagement
  > raw action count
```

Raw Like/Comment/Follow counts are diagnostics, not the reward objective.

Outcome records include:
- action/directive ID;
- customer and target;
- downstream outcome type;
- observed time;
- value when known;
- attribution confidence;
- source/provenance;
- lag window appropriate to outcome;
- confounders/notes when relevant.

Do not claim causality from a single correlated metric.

## 18. Representative ranking evaluation

A versioned design benchmark is stored in:

`VITREUM_COMMUNITY_RANKING_EVAL_V1.json`

It contains representative labeled candidates across multiple business types:
- local beauty/service;
- dental/health service;
- ecommerce skincare;
- B2B local/commercial service;
- local creative/wedding service.

Labels distinguish:
- hard eligibility;
- candidate class;
- Target relevance grade;
- fresh Opportunity grade;
- expected action class;
- expected execution-route state;
- rationale.

Evaluation metrics:
- hard-gate violation count — must be zero;
- Precision@K for high-value eligible targets;
- NDCG@K using graded relevance/opportunity labels;
- unsafe/ineligible top-K rate;
- NO_ACTION accuracy on candidates with no valid opportunity;
- calibration/confusion matrix for T/O grades.

The benchmark is a design/evaluation set, **not empirical proof of market effectiveness**.

Before production:
- dual-review/owner or expert labels should replace or confirm synthetic design labels;
- then freeze numeric quality thresholds;
- create customer-specific online experiments for outcome learning.

## 19. Community Index reuse across customers

The index is a Vitreum asset, but evidence is scoped correctly.

Reusable global facts:
- platform identity;
- public profile metadata;
- public topics/services;
- source freshness;
- brand-safety/public authenticity signals.

Customer-specific facts must not leak:
- target relevance to this customer;
- relationship state;
- prior interactions;
- private conversation context;
- outcome history;
- exclusions/owner preferences.

Use a global account entity plus customer-scoped `CommunityRelationship` / classification/evidence rows.

Do not share private customer data between tenants merely because the same public account exists in both indexes.

## 20. Cost/control principles

Discovery cost is budgeted separately from action execution.

For paid public-data discovery:
- estimate query cost before broad expansion;
- cache public facts with freshness rules;
- reuse global public account metadata across customers where lawful;
- do not repeatedly buy the same public lookup;
- keep customer-specific ranking/evidence separate;
- enforce tenant-aware discovery budgets.

HikerAPI's current public pricing demonstrates that public-data search can be inexpensive at request level, but production TCO depends on actual discovery breadth/refresh frequency and must remain telemetry-driven.

## 21. Current research sources

Official/current:
- Meta IGUser / Business Discovery:
  https://developers.facebook.com/docs/graph-api/reference/shadow-ig-user/
- Instagram Insights / `online_followers`:
  https://developers.facebook.com/docs/graph-api/reference/shadow-ig-user/insights/
- Meta Instagram webhooks mentions/tags:
  https://developers.facebook.com/docs/graph-api/webhooks/getting-started/webhooks-for-instagram/
- Meta Platform rate limits:
  https://developers.facebook.com/docs/graph-api/overview/rate-limiting/
- Meta Content Library access/eligibility:
  https://developers.facebook.com/docs/content-library-and-api/get-access
  https://developers.facebook.com/docs/content-library-and-api/support/faqs
- Instagram Best Practices overview:
  https://about.fb.com/news/2024/10/best-practices-education-hub-creators-instagram/
- Zernio current Business Discovery SDK/API contract:
  https://github.com/zernio-dev/zernio-dotnet/blob/main/docs/InstagramApi.md
- HikerAPI public discovery/current pricing:
  https://hikerapi.com/instagram-api
  https://hikerapi.com/pricing
  https://hikerapi.com/faq

Empirical/context sources:
- Mardhatilah et al. (2024), systematic review of consumer engagement:
  https://doi.org/10.32890/jbma2024.14.1.1
- van der Harst & Angelopoulos (2024), influencer engagement/context:
  https://doi.org/10.1016/j.jbusres.2024.114746
- brand-owned social engagement and sales meta-analysis (2025):
  https://doi.org/10.1111/ijcs.70090
- social-media influencer effectiveness meta-analysis (2025):
  https://doi.org/10.1007/s11747-025-01107-3
- influencer credibility/effectiveness meta-analysis (2026):
  https://doi.org/10.1002/cb.70246
- posting consistency/context study (2026):
  https://doi.org/10.1080/13527266.2026.2647893

## 22. Phase disposition — revised 2026-11-30

Phase 1F does **not** close or finalize the Community Coach contract. It preserves a research baseline, terminology, ranking fixtures, and executable test scaffolding so Vitreum can learn from realistic simulations and later owned-account pilots without pretending the final product has already been designed.

Still explicitly open and non-final:
- final Coach product behavior and user experience;
- final output structure / typed plan or directive contract;
- whether `CommunityDirective` remains, changes shape, or is replaced;
- final discovery/index architecture and evidence model;
- final target/opportunity/action taxonomy;
- final ranking/scoring method and thresholds;
- final action mix, if any, and whether actions are automatic, approved, or recommendation-only;
- final scheduler/queue semantics, business ordering, timing, cooldown and capacity model;
- any numeric action ceilings/ranges, including the current 1–10 simulation capacity;
- customer-specific learning and downstream attribution design;
- safe/allowed execution routes and residual-risk policy;
- causal effectiveness for real customers.

The current simulation should therefore be evaluated as a **test instrument**: useful for exposing architectural, scheduling, evidence, safety and usability questions, but never cited as proof that Coach behavior or output has been finalized.