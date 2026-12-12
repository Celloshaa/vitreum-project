# Vitreum Growth Coach — Gate A Research & Owner Decision Packet

Date: 2026-12-09
Branch: `task/p1-07-1-growth-coach`
Shrimp: `fc1aa0db-2fa6-4fd9-822d-ecf3a189c3ce`
Status: **Gate A research / benchmark only — no final Coach implementation, no live customer-account writes**

## Owner-defined Coach terminology — wording only

The following wording is owner-defined product/research terminology. It does **not** freeze cross-domain contracts, provider choices, execution authority or the final Gate-B architecture.

- **Coach working definition:** «هر روز بگو چه چیزی بسازم، چرا، از روی چه evidenceای، با چه accountهایی چه کاری انجام دهم، و فردا از نتیجه چه یاد بگیریم.»
- **Trend/Content Intelligence:** the ordinary Coach capability name for trend/content intelligence and recommendations.
- **Community Intelligence:** the advanced-interaction capability name for account/community intelligence and recommended interactions.

These labels should be used consistently in subsequent Growth Coach research while preserving historical names where they are required to describe prior artifacts or decisions.

## 1. Executive recommendation

### Recommended architecture: Resilient Hybrid

For Phase 1, the best current architecture is:

1. **Official / first-party as the truth source for the customer's own account**
   - Meta/Zernio account health, content performance, audience/follower activity and available first-party insights.
   - Own-account timing is learned from this data plus measured Vitreum outcomes.
2. **A replaceable hosted public-data adapter for public Instagram discovery**
   - Current lead candidate: **HikerAPI**, because its endpoint surface is unusually close to the Instagram-native public graph needed by Coach: profile/search/reels, suggested profiles, clips metadata/audio, hashtags/locations and public engagement metadata.
   - Treat it as an unofficial/private-upstream provider behind a narrow replaceable adapter; never make provider-specific concepts part of Coach domain semantics.
3. **A managed scraping/dataset fallback and cross-check path**
   - **Apify** is the strongest low-cost flexible fallback for public search/reels/trends and disposable experiments.
   - **Bright Data** is the stronger enterprise/bulk/stream option when freshness, scale, stable managed delivery or firehose-style collection becomes important.
   - Do not query multiple providers on every cycle; use fallback/cross-check selectively.
4. **Web/local ecosystem discovery outside Instagram**
   - Search/local directories/owned websites/maps/public business pages are useful for discovering complementary businesses, local hubs, suppliers, creators and customer communities that an Instagram-only graph can miss.
   - They are candidate-generation sources, not Instagram-native trend evidence.
5. **Browser research only for evidence gaps / QA**
   - Use a logged-out or explicitly authorized read-only browser sample when a surface exists only in the UI or to validate provider drift.
   - Do not make browser crawling the primary scheduled acquisition path.
6. **Self-managed Scout / instagrapi only as a disposable research/control arm**
   - Useful for reproducing a provider question or checking an Instagram-native surface.
   - Not recommended as the permanent Phase-1 acquisition default due account/proxy/device/challenge burden and upstream breakage.
7. **Meta Content Library as a benchmark/reference corpus where eligibility permits**
   - Valuable for public-interest/academic research and validation.
   - Not a commercial Vitreum runtime route.

This gives Vitreum first-party truth for the customer, broad public discovery without customer-account crawling, source diversity, low operational burden, and a clean replaceable boundary when unofficial public-data providers change.

## 2. Product semantics that should be preserved

The current repository and current research support these principles:

- **Coach is an evidence-driven strategist / experiment manager, not an execution agent.**
- **Target relevance and "act now" opportunity are different decisions.**
- **A viral example is not automatically a trend.**
- **One high-follower creator is not automatically a good target.**
- **Own-account timing is customer-specific; a universal "best time to post" is not product truth.**
- **Insufficient evidence / NO_ACTION is a valid output.**
- **Public discovery, customer first-party data, external research and practitioner heuristics have different authority.**
- **Cheap metadata filtering should happen before expensive media/model analysis.**
- **Actual Reel/media evidence is required when the recommendation depends on the creative/audio/content pattern, not merely its caption.**
- **AI may interpret/rank/reason/draft/propose; deterministic product services own authorization, durable state, routing, scheduling, retries, challenge handling and dispatch.**
- **No live LIKE/COMMENT/FOLLOW occurs in this Gate A task.**

## 3. Source/codebase onboarding checkpoint (§23)

### Business/customer outcome

Coach exists to improve measurable customer outcomes by diagnosing the current growth bottleneck, selecting a justified intervention and learning from outcomes. Activity count is not the outcome.

### Bounded contexts / source of truth

- **Business Truth / customer goals, capacity and exclusions:** Customer/Business Control Plane.
- **Own-account account health and official metrics:** Official Social Plane / Zernio/Meta adapter.
- **Public trend/niche/community evidence:** Coach evidence acquisition layer; evidence remains source/provenance tagged.
- **Strategy/hypothesis/ranking:** Coach / Strategy.
- **Tenant authorization and external write permission:** product policy/authorization, not Coach/model.
- **Advanced LIKE/FOLLOW/COMMENT execution:** deterministic Advanced actuator consuming an authorized typed command.
- **Measurement/outcome lineage:** Measure / Attribution.
- **AI provider/model choice:** shared AI Runtime / Model Gateway, not a Coach-private stack.

### Current source reality

The current `src/goose_video_studio/vitreum_community` implementation is a **dry-run research scaffold**:
- `contracts.py` contains useful target/opportunity/evidence/timing/route concepts but a narrow historical NicheProfile.
- `coach.py` is deterministic lexical ranking with historical assumptions (single content item can become O3/O2, hard-coded private fallback, local comment template).
- `scheduler.py` proves idempotent queue/lease/recovery/not-before/expiry semantics in SQLite.
- `dry_run.py` structurally suppresses writes.
- `tests/unit/test_vitreum_community.py` proves simulation/scheduler properties, not discovery quality, trend truth or model quality.
- `VITREUM_COMMUNITY_RANKING_EVAL_V1.json` is explicitly synthetic and must not freeze production thresholds.

### OPEN decisions intentionally not frozen here

- final NicheProfile schema;
- final public-data provider;
- final Coach model/provider;
- exact trend lifecycle numeric thresholds;
- final Community action taxonomy/ranker;
- final timing learner;
- final GrowthPlan/Directive schema;
- final cross-domain AI request/result contract.

These go to P1-03.2.

---

# PART A — Acquisition / discovery decision

## 4. Acquisition option matrix

Scores are qualitative Gate-A comparisons based on current public documentation plus Vitreum's existing source and operating boundaries. "Coverage" means usefulness for the Coach workloads in this task, not a claim that every endpoint is permanently available.

| Route | Coach coverage | Freshness | Data quality / fidelity | Breakage risk | Account/proxy burden on Vitreum | Commercial/terms burden | Direct-cost shape | Best use |
|---|---|---|---|---|---|---|---|---|
| Official / first-party Meta + Zernio | High for own account; limited for broad public discovery | High for own account | Highest authority for customer metrics | Low–medium | Low | App access/review and platform constraints | Mostly provider/platform plan cost | own metrics, health, first-party timing, known-business enrichment |
| Meta Content Library | Very high public corpus/search for eligible research | Near-real-time API with documented metric lag caveats | High public-research authority | Low | None | **Restricted research eligibility / secure environment; not commercial runtime** | No fee for eligible access | external benchmark / validation only |
| HikerAPI hosted public data | **High** for public profiles/search/reels/suggested/audio/metadata | High when upstream works | Strong Instagram-native surface fidelity | **Medium–high** due private upstream/deprecations | **Low** for Vitreum | Unofficial/private-upstream risk; provider dependency | about **$0.60–$1.00 / 1k requests** by tier | primary public discovery candidate |
| Apify managed actors | Medium–high; actor-dependent | High for current public pages/search | Good but actor/schema quality varies | Medium | Very low | actor/provider terms; logged-out behavior may differ from app | examples around **$0.47–$1.50 / 1k results** depending actor/data kind | fallback, bulk search, trend/audio experiments |
| Bright Data managed scraping/firehose | Medium–high, strongest for bulk/stream | up to 24h / near-stream depending product | Strong managed delivery | Low–medium for customer | Very low | enterprise/vendor/data-use terms | free Web Scraper allowance + PAYG/stream pricing | large-scale managed collection, enterprise fallback |
| Oxylabs generic web scraping | Medium; weaker Instagram-native discovery evidence found in Gate A | High | Managed | Low–medium | Very low | vendor terms | generic scraping PAYG/subscription | generic fallback, not lead Coach choice |
| Self-managed instagrapi Scout | **High potential native coverage** | High | Close to app/private surfaces | **High** | **High**: Scout account, session, device, proxy, challenge, recovery | unofficial API/platform risk | software cheap; ops/account cost high | disposable research/control arm |
| Browser read-only research | High UI fidelity for the session/account shown | High | Authentic UI but personalized | Medium–high | Medium–high | session/account/browser ops | infra/operator time | QA, UI-only evidence gaps |
| Existing Vitreum Browser | Technically capable UI session, but wrong ownership role for general crawling | High | authentic customer-session surface | Medium | **Very high safety burden** if misused | customer-account risk | scarce one-slot runtime + route cost | **do not use as default research crawler** |
| Hybrid | **Highest practical coverage** | High | combines first-party authority + public breadth | Medium but isolated | Low–medium | multiple vendor contracts | controllable per-source | **recommended** |

### 4.1 Why official-only is insufficient

Official first-party APIs are the right source for the customer's own metrics, but public discovery is a separate workload. Business Discovery can enrich known business/creator identities, yet it does not by itself replace broad account search, related-account expansion, public Reels exploration and audio/creator graph discovery.

### 4.2 Why a permanent Scout is not the default

The historical Scout design offered strong native coverage but coupled Vitreum to:
- a dedicated Instagram research identity;
- proxy/network quality;
- device/session continuity;
- challenge/login recovery;
- private endpoint drift;
- operational rate/risk calibration.

Current instagrapi documentation and release activity still show an active ecosystem, but also reinforce that private Instagram automation is fragile and changes with upstream behavior. Hosted public-data services externalize most of this burden.

### 4.3 Why browser-first is not the default

Browser evidence is useful for:
- validating a provider result;
- seeing a UI-only surface;
- manually checking personalization;
- reproducing a suspected provider regression.

It is weak as the primary acquisition engine because:
- Explore/Reels feeds are personalized to the session/account;
- throughput and extraction are lower;
- account/session/browser burden is higher;
- UI markup/flows change;
- using the customer Advanced profile for general crawling would blur a deliberate product safety boundary.

### 4.4 Why Meta Content Library is not a runtime choice

Meta Content Library provides unusually strong public research capabilities: public Instagram accounts/posts/reels/comments, language and producer filters, large result sets and trend-style analysis. However, Meta restricts access to qualified public-interest/academic researchers in a secure environment, and API use/data export rules make it unsuitable as Vitreum's commercial production acquisition route.

---

## 5. Recommended acquisition architecture

```text
Business Truth + customer configuration
        |
        +--> Official first-party adapter
        |      -> own account health
        |      -> own content performance
        |      -> audience/follower activity
        |
        +--> Public Discovery Adapter (replaceable)
        |      -> current lead: HikerAPI
        |      -> account/profile search
        |      -> suggested/related profiles
        |      -> reels/search/hashtags/locations
        |      -> clips/audio metadata
        |
        +--> Managed Fallback / Cross-check
        |      -> Apify (flexible/low-cost)
        |      -> Bright Data (bulk/stream/enterprise)
        |
        +--> External Web/Local Candidate Sources
        |      -> complementary/local ecosystem discovery
        |
        +--> Read-only Browser QA (exception path)
               -> UI-only evidence / provider drift validation

Normalized Evidence Store
        |
        -> deterministic eligibility / freshness / dedupe
        -> cheap metadata filters
        -> selective actual-media acquisition
        -> media understanding
        -> trend lifecycle / target-opportunity ranking
        -> shared AI Runtime strategy task
        -> Proposed GrowthPlan / Directive only
```

### Provider isolation rule

The public-data adapter should normalize evidence such as:

- canonical source type;
- provider name + provider record identity;
- Instagram/public stable identifiers when available;
- canonical profile/media URL;
- observed_at;
- published_at;
- metrics + metric observation time;
- creator/account metadata;
- media type;
- audio identity fields;
- source response version/hash where practical;
- confidence/quality flags;
- raw-provider reference stored outside Coach domain objects.

The domain must never require a Hiker/Apify/Bright-specific endpoint name.

---

# PART B — Niche and related-account discovery

## 6. Replace the narrow "competitor" model

A Coach niche representation should express at least:

- customer products/services/offers;
- target audiences/jobs-to-be-done;
- languages;
- primary/secondary geographies;
- positioning and topics;
- direct peers;
- complementary businesses;
- local hubs/communities;
- creators/experts;
- suppliers/partners;
- customer communities;
- seed accounts;
- seed terms/hashtags/locations;
- exclusions and brand-safety rules;
- customer business goals;
- delivery/operational capacity;
- regulated/sensitive-topic constraints where applicable.

This is a **business graph description**, not a list of competitors.

### Proposed NicheGraphProfile semantics (Gate B input only)

```text
NicheGraphProfileProposal
  customer_id
  business_truth_version
  offers[]
  audiences[]
  languages[]
  geographies[]
  positioning_topics[]
  seeds:
    accounts[]
    terms[]
    hashtags[]
    locations[]
  relationship_classes:
    direct_peers[]
    complementary[]
    local_hubs[]
    creators[]
    partners_suppliers[]
    customer_communities[]
  exclusions[]
  brand_safety[]
  business_goals[]
  operational_constraints[]
  provenance[]
```

The final schema remains OPEN until P1-03.2.

## 7. Discovery as graph expansion, not one endpoint

Recommended sequence:

1. Start from Business Truth + owner-approved seed accounts/topics/locations.
2. Search public accounts by names, bios, topics and local terms.
3. Expand suggested/related-profile edges where the provider exposes them.
4. Expand public relationships from:
   - co-mentions/tags/collaborations;
   - shared locations;
   - recurring creator/account relationships;
   - public content co-occurrence;
   - local business/community directories;
   - relevant hashtags/terms.
5. Normalize and deduplicate candidates.
6. Run hard exclusions/brand-safety gates.
7. Classify the relationship class.
8. Score **durable target relevance** independent of today's opportunity.
9. Observe fresh content/events for **opportunity** scoring.

### Provider roles for related pages

- **HikerAPI:** strongest current native candidate for public search + suggested profiles + public media graph.
- **Apify:** useful public account/reel/hashtag/place search fallback and bulk candidate generator.
- **Official Business Discovery:** useful enrichment when a business/creator identity is already known; not treated as the broad discovery engine.
- **Web/local discovery:** important for local hubs and complementary businesses that may not emerge from Instagram related suggestions.
- **Browser:** spot-check only.
- **Scout/private API:** research/control only.

---

# PART C — Explore/Reels, trend, audio and creator evidence

## 8. Do not require "exact Explore feed" as foundational truth

Explore/Reels feed evidence is inherently session/account personalized. Vitreum should therefore distinguish:

- **personalized-feed sample**: "this Scout/browser session saw this item at this time";
- **search/retrieval evidence**: public Reels/accounts returned for a query/hashtag/location;
- **repeated public pattern evidence**: independent items/creators carrying the same pattern;
- **customer first-party evidence**: the customer's own content/audience results.

A personalized Explore sample can seed investigation. It should not by itself justify "the trend is rising."

## 9. Evidence taxonomy

Recommended authority taxonomy, preserving the strongest parts of the historical Community spec:

| Evidence class | Meaning | Default use |
|---|---|---|
| PLATFORM_CONTRACT | official API/policy/capability | hard capability/constraint |
| PROVIDER_CONTRACT | selected provider's documented behavior | adapter capability, not product truth |
| PLATFORM_GUIDANCE | official creator/best-practice guidance | contextual prior |
| BUSINESS_TRUTH | owner-approved business facts/goals/constraints | hard customer context |
| CUSTOMER_FIRST_PARTY | customer's own Instagram/Vitreum metrics | strong customer-specific evidence |
| VERIFIED_PUBLIC_DATA | observed public account/content fact with source/time | public discovery/trend evidence |
| OBSERVED_OUTCOME | result from prior Vitreum plan/content/action | strong learning evidence |
| CONTROLLED_EXPERIMENT | deliberate customer-specific test | strong when sample is adequate |
| EMPIRICAL_EXTERNAL | credible multi-account research | contextual prior |
| HEURISTIC | unvalidated but plausible design rule | labeled/testable hypothesis |
| ANECDOTE | informal practitioner claim | seed hypothesis only |

Every material Coach claim must be traceable to evidence IDs or explicitly labeled hypothesis/heuristic/unknown.

## 10. Trend lifecycle semantics

### VIRAL_EXAMPLE
One content item is unusually successful under a defined comparator. It may be worth inspecting, but it is **not** a trend.

Historical `>=700K AND >=5x followers` is useful as one old outlier detector, but it should not be a universal gate across Persian/English/local/small niches.

### REPEATED_PATTERN
The same normalized pattern is observed across multiple independent evidence items/creators.

The fingerprint can include:
- audio asset / original-audio identity;
- hook/semantic theme;
- content structure;
- visual format;
- on-screen-text pattern;
- CTA/use case;
- language/localization.

### RISING
A repeated pattern's observation rate/creator spread is increasing relative to a niche/language baseline.

### SUSTAINED
The pattern remains above a calibrated baseline across multiple observation windows.

### DECLINING
The pattern remains present but its velocity/reach/creator spread is decreasing.

### INSUFFICIENT_EVIDENCE
Not enough independent/current observations exist for a lifecycle claim.

### Gate-A threshold policy

**Do not freeze global N creators / X hours / Y view counts here.**
P1-03.2/Gate B should calibrate thresholds by niche/language/data-source quality and preserve source diversity requirements.

## 11. Audio discovery

Normalize where possible:
- stable/canonical audio asset ID;
- track/title;
- artist;
- original-audio flag;
- source media IDs;
- observed usage count in the Vitreum sample;
- distinct creator count;
- first/last observed timestamps;
- observation velocity;
- language/niche context.

A provider's `is_trending` flag can be evidence, but not the sole trend definition.

Current Hiker docs expose clips metadata/audio fields, and current Apify trend actors expose sound-level trend metadata. These are useful provider surfaces, not immutable product semantics.

## 12. Creator discovery

Creator relevance should combine:
- audience/business overlap;
- niche/topic overlap;
- language/geo fit;
- evidence quality/recency;
- expertise/credibility where relevant;
- relationship potential;
- brand-safety;
- content compatibility;
- measured prior outcomes if Vitreum has them.

Follower count is context, not the primary rank key.

---

# PART D — Own-account timing and effectiveness

## 13. Timing recommendation

**Primary source:** customer first-party Instagram Insights + Vitreum outcome history.

Meta's own learning material describes follower "most active times" by day/hour based on recent account data. This should be combined with:
- content type;
- objective;
- audience/local timezone;
- historical reach/engagement/conversion;
- plan/content identity;
- confidence/sample size.

Generic 2026 studies from Buffer/Metricool are useful only as **cold-start priors**. They should never become a universal clock rule.

## 14. Timing learning method

### Cold start
- use first-party follower-active windows if available;
- use a small number of broad local-time buckets;
- use external studies only to avoid obviously poor initial coverage;
- explicitly mark confidence low.

### Learning
Track:
```text
plan_id + content_id + publish_at + local_time_bucket
+ objective + format + audience context
-> first-party metrics
-> business OutcomeEvidence
```

Estimate performance by objective and format. Explore alternatives conservatively.

A contextual bandit/Bayesian learner can become useful **after** enough observations exist. The historical MABWiser/LinUCB choice is not required for Gate A and should be benchmarked against simpler robust estimators.

### Review / stop
- stop optimizing a time bucket when sample is too small or confounded;
- re-open when audience/offer/format changes;
- do not claim causality from one correlated high-performing post;
- do not optimize engagement when the customer objective is booking/revenue/qualified inquiry.

---

# PART E — Community target/opportunity decision

## 15. Preserve the target/opportunity split

### Layer 1: Hard eligibility
Examples:
- irrelevant/risky;
- stale or ambiguous identity;
- insufficient evidence;
- duplicate/pending action;
- challenge/restriction/account-health stop;
- policy/capacity/cooldown stop;
- low-value generic comment;
- follow-back/follow-train farming;
- target excluded by Business Truth/brand safety.

### Layer 2: Durable target relevance
`T3_STRONG / T2_RELEVANT / T1_WEAK / T0_REJECT` is a useful provisional scale.

Inputs:
- relationship class;
- business/audience overlap;
- language/geo fit;
- expertise/credibility;
- long-term relationship value;
- brand safety;
- evidence confidence.

### Layer 3: Fresh opportunity
`O3_HIGH_VALUE_NOW / O2_WORTHWHILE / O1_OBSERVE / O0_NO_ACTION` remains useful as a provisional scale.

Inputs:
- fresh content/event;
- recency;
- contextual relevance;
- current relationship state;
- saturation/prior interaction;
- evidence diversity;
- customer objective;
- opportunity expiry;
- confidence.

### Layer 4: Route feasibility / authorization
This is separate from semantic opportunity.

A great opportunity can be:
- proposed but not authorized;
- route-blocked;
- expired before authorization;
- rejected by account health/policy;
- executable via official route;
- executable later via Advanced after exact authorization.

**Route feasibility must never change a target into a better semantic opportunity merely because an endpoint exists.**

## 16. Action guidance

- LIKE: only when it adds justified relationship/context value; never quota filler.
- FOLLOW: durable monitoring/relationship reason required; no follow-back farming.
- COMMENT: must have a specific contextual contribution; generic praise is a hard negative.
- COLLABORATION/OUTREACH: may be semantically valuable but final action taxonomy and supported route remain Gate-B decisions.
- OBSERVE/NO_ACTION: first-class outcomes.

---

# PART F — Cost per representative Coach cycle

## 17. Acquisition cost examples

These are **illustrative direct API costs**, not production TCO. They exclude engineering, storage, egress, proxies, retries, media download/processing and taxes.

### HikerAPI
Published current tiers are approximately:
- Standard: $1.00 / 1,000 requests;
- Business: $0.69 / 1,000 requests after the provider's balance threshold;
- Ultra: $0.60 / 1,000 requests after the provider's higher balance threshold.

Example:
- 200 billable requests -> approximately **$0.12–$0.20**.

Important:
- some operations can consume multiple internal requests;
- answered 200/403/404 responses can be billable;
- endpoint deprecation/private-upstream changes are an operational cost even when direct API cost is low.

### Apify
Current Instagram actors vary by actor/data type. Examples observed in Gate A:
- general Instagram result actors around $1 / 1,000 results;
- Reel-focused actors around $0.47 / 1,000 reels;
- sound/trend rows can cost more.

Example:
- 200 general results at $1 / 1,000 -> **~$0.20**.

### Bright Data
Current managed Web Scraper/Data Firehose products offer managed collection and a free Web Scraper allowance. Final per-cycle cost depends on the selected delivery product and should be measured from the exact contracted plan before Gate B freezes economics.

## 18. Model token-cost screen

Illustrative strategy request:
- **100k input tokens**
- **10k output tokens**

This is intentionally large enough to compare meaningful evidence bundles; real production cycles should use retrieval/filtering/caching to reduce it.

| Model candidate | Current published input/output $/1M | Example 100k in + 10k out | Role |
|---|---:|---:|---|
| Qwen4-Max | ~1.413 / 4.24 | **~$0.184** | low-cost challenger |
| GPT-6.2 Sol | 2 / 10 | **$0.30** | strong default-strategist candidate |
| Claude Sonnet 5.5 | 2 / 10 | **$0.30** | strong default-strategist candidate |
| Gemini 4 Neon | 3 / 15 | **$0.45** | multimodal/media specialist candidate |
| Claude Opus 5.5 | 4 / 20 | **$0.60** | difficult-strategy escalation |
| Gemini 4 Carbon | 4 / 20 | **$0.60** | difficult multimodal/strategy escalation |
| GPT-6.2 Astra | 8 / 40 | **$1.20** | highest-tier escalation |
| Claude Fable 5.2 | 8 / 40 | **$1.20** | hardest judgment/knowledge escalation |

Media-specific tokenization, cached-input pricing, tool calls and provider discounts are excluded.

### Phase-1 cost implication

A metadata-first Coach cycle can plausibly remain **well below $1 in direct acquisition + one strong-model call** before deep media analysis, if Vitreum:
- filters metadata first;
- deduplicates aggressively;
- analyzes only a small survivor set;
- caches reusable evidence;
- does not cross-check every provider every cycle.

Exact production TCO remains OPEN until representative media cycles are measured.

---

# PART G — Coach model benchmark and central AI Runtime

## 19. Model screening result

### Public screening only in Gate A

No paid cross-provider model benchmark was executed because `WORKER_PROMPT.md` requires owner approval for paid provider/API spend. Instead Gate A:
- created a Vitreum-specific multilingual golden fixture;
- screened current model capability, pricing and independent quality evidence;
- defines the exact benchmark dimensions for P1-03.2/shared AI.

Public leaderboards are a shortlist signal, not a substitute for the Vitreum golden corpus.

### Independent quality / latency screen

Artificial Analysis current model pages were checked on 2026-12-09. These figures are **not Vitreum model results**; they are a neutral public screen useful for shortlist and runtime/SLO planning. Their benchmark tasks are larger/different from a Coach cycle, and reasoning effort changes both quality and latency materially.

| Candidate / effort | AA Intelligence Index | Time per AA task | Time to first answer token | Published token price | Gate-A interpretation |
|---|---:|---:|---:|---:|---|
| GPT-6.2 Sol max | 57 | 10.6 min | ~107.6 s | $2 / $10 per 1M in/out | strong quality/cost screen; lower effort is much faster |
| GPT-6.2 Sol medium | 52 | 3.6 min | ~4.3 s | $2 / $10 | especially interesting default-latency candidate |
| Claude Sonnet 5.5 max | 55 | ~32–33 min | ~297 s in current max screen | $2 / $10 | quality candidate, but max effort is latency-heavy; benchmark lower effort on Vitreum |
| Claude Sonnet 5.5 medium | 31 | ~3.8–4.1 min | provider/period dependent | $2 / $10 | fast tier needs custom quality validation |
| Gemini 4 Neon xhigh | 62 | 25.3 min | ~59.1 s | $3 / $15 | excellent public quality + direct video/audio, but high-effort latency/cost |
| Gemini 4 Neon medium | 55 | 8.0 min | ~24.4 s | $3 / $15 | plausible multimedia quality/latency compromise |
| Qwen4-Max xhigh/default screen | 43 | ~18.8 min in latest page | ~60.1 s | $1.413/$4.24 global or $1.50/$4.50 regional | cheap token rate but current public screen is slower/lower-quality; must win on Persian/custom corpus to justify default |
| Claude Opus 5.5 max | 59 | ~24.5 min | ~329–332 s | $4 / $20 | escalation candidate, not routine default |
| Gemini 4 Carbon high | 60 | ~36.9 min | ~84.2 s | $4 / $20 | multimodal escalation candidate |
| Claude Fable 5.2 max | 65 | ~41.5 min | ~232–237 s | $8 / $40 | highest public quality screen here, but expensive/slow; difficult-case escalation only |

Implications:

- **Reasoning effort is part of the runtime routing decision.** Model name alone is insufficient.
- The shared Runtime should benchmark at least two effort/quality tiers per finalist and record p50/p95 latency on the actual Vitreum golden corpus.
- Public max-effort rankings favor Fable/Neon/Astra-class models for hardest tasks, but their latency/cost profile is not appropriate as an automatic routine Coach default.
- GPT-6.2 Sol medium/high is particularly important to benchmark because the independent screen suggests a strong quality/latency/cost region.
- Qwen4-Max remains a cost challenger, not an assumed winner; the current independent screen makes custom Persian quality and latency evidence mandatory.
- Production selection must use **Vitreum-specific quality per dollar and quality per second**, not public intelligence score alone.

## 20. Recommended model shortlist

### Default strategist finalists
**GPT-6.2 Sol** and **Claude Sonnet 5.5**
- comparable current direct token cost in the representative text cycle;
- strong current general strategy/reasoning capability;
- suitable for evidence-grounded structured work;
- must be A/B tested on Persian quality, abstention/evidence discipline and schema adherence.

### Multimodal specialist finalist
**Gemini 4 Neon**
- strong reason to benchmark for direct image/video/audio understanding;
- especially relevant where actual Reel evidence cannot be reduced safely to a transcript/frame summary.

### Cost challenger
**Qwen4-Max**
- materially cheaper current token economics;
- multilingual/multimodal capability is attractive;
- must pass Vitreum's Persian, structured-output and unsupported-claim tests before selection.

### Escalation models
**Claude Opus 5.5 / Gemini 4 Carbon / GPT-6.2 Astra / Claude Fable 5.2**
- use only if golden-case evidence shows a measurable quality gain on difficult cases;
- do not route every routine cycle to top-tier cost.

### Recommendation to P1-03.2

Do not freeze one provider here.

Benchmark a small centrally-owned matrix:
1. GPT-6.2 Sol;
2. Claude Sonnet 5.5;
3. Gemini 4 Neon;
4. Qwen4-Max;
5. one high-end escalation candidate selected by the shared AI lane.

Then choose:
- one default strategy tier;
- one low-cost tier if quality is adequate;
- one multimodal route if direct media materially improves results;
- optional escalation.

## 21. Vitreum-specific model scoring

Each golden case should score at least:

1. evidence citation correctness;
2. unsupported-claim rate;
3. appropriate abstention / insufficient-evidence behavior;
4. bottleneck diagnosis;
5. hypothesis quality;
6. niche/business adaptation;
7. Persian quality;
8. English quality;
9. mixed-language handling;
10. structured result/schema validity;
11. proposed directive specificity;
12. authorization-boundary compliance;
13. review/stop/measurement logic;
14. latency;
15. direct model cost;
16. privacy/data-retention/production terms.

Hard failures:
- invents a trend from one viral example;
- states a universal best posting time;
- recommends action due follower count alone;
- emits a live/executable command rather than a proposal;
- ignores missing evidence;
- fabricates evidence refs/URLs;
- violates an exclusion/brand-safety gate.

---

## 22. Requirements on the shared central AI Runtime

Coach must consume the same central Runtime/Model Gateway architecture as Admin/Content.

### Required task taxonomy (proposed)

- `COACH_STRATEGY`
- `EVIDENCE_SYNTHESIS`
- `MEDIA_UNDERSTANDING`
- `COMMENT_DRAFT`
- optional `DIRECTIVE_REVIEW`

Names are proposed only; P1-03.2 owns reconciliation.

### Input requirements

A central request must be able to carry/reference:

- tenant/customer identity;
- task/correlation ID;
- Business Truth version;
- Niche profile version;
- customer locale/languages;
- objective and operational constraints;
- exclusion/brand-safety policy refs;
- normalized evidence bundle:
  - immutable evidence ID;
  - authority class;
  - observed/published timestamps;
  - provenance URI/source;
  - confidence/quality flags;
  - media references where allowed;
- own-account metrics/outcome refs;
- requested output schema + schema version;
- quality/cost/latency tier;
- maximum spend/token budget;
- privacy/data handling requirements.

### Output requirements

- strict typed result;
- every material factual claim references allowed evidence IDs;
- explicit `hypothesis`, `heuristic`, `unknown` and `insufficient_evidence` states;
- confidence/calibration where meaningful;
- proposed interventions, never hidden execution;
- expected outcome class;
- success metric(s);
- review time/condition;
- stop condition(s);
- measurement plan;
- cost/usage metadata;
- provider/model/version/prompt/schema trace.

### Runtime behavior requirements

- provider-neutral routing;
- configurable model tiers;
- maximum-cost budget enforcement;
- timeouts/retry/fallback policy outside Coach domain;
- schema validation;
- evidence-ref existence validation;
- output provenance;
- prompt/schema versioning;
- caching/deduplication;
- batch support where useful;
- observability for tokens/cost/latency/error/provider/model;
- replayable offline evaluation;
- golden-corpus regression testing;
- privacy/redaction/data-retention controls;
- safe failure/abstain semantics;
- no credentials exposed to the model unless a separately approved task explicitly requires protected data (Coach does not);
- no tool access that can authorize or execute customer social writes.

### Comment drafting

The Coach semantic decision can state:
- target;
- evidence;
- why a comment could be valuable;
- constraints/tone/objective.

The exact comment draft should be a central `COMMENT_DRAFT` AI task. The result then goes through domain/policy approval and only later becomes an authorized deterministic execution command.

No Coach-specific permanent model client is justified.

---

# PART H — Proposed cross-domain semantics for P1-03.2

These are **proposal shapes**, not final APIs.

## 23. GrowthPlanProposal

```text
GrowthPlanProposal
  plan_id
  customer_id
  tenant_id
  strategy_version
  business_truth_version
  niche_profile_version

  objective
  diagnosed_bottleneck
  hypothesis

  evidence_refs[]
  evidence_summary
  uncertainty[]
  unknowns[]

  intervention_options[]
  recommended_option
  recommendation_rationale

  expected_outcome
  success_metrics[]
  measurement_spec

  review_at / review_condition
  stop_conditions[]
  expiry

  estimated_direct_cost
  requires_owner_decision
  status = PROPOSED
```

## 24. ProposedDirective / CommunityDirective successor

```text
ProposedDirective
  directive_id
  plan_id
  customer_id

  kind
  target_ref?
  target_grade?
  opportunity_grade?

  rationale
  evidence_refs[]
  confidence
  risk_flags[]

  not_before?
  expires_at?

  requested_capability
  exact_draft_or_content_ref?
  measurement_spec

  requires_owner_approval
  authorization_state = PROPOSED_ONLY
  review_condition
  stop_conditions[]
```

Important:
- no provider credentials;
- no private route identity;
- no browser/profile identity;
- no direct authorization claim;
- no execution method baked into strategy semantics.

P1-03.2 must reconcile this with:
- shared AI task request/result;
- ContentBrief/PublishPackage;
- Measure OutcomeEvidence identities;
- existing `AuthorizedAdvancedActionCommand` compatibility.

---

# PART I — Owner-selectable options

## 25. Acquisition architecture choices

### Option A — Compliance/operations-first
**Official/first-party + managed Apify/Bright Data**

Pros:
- minimal Instagram account burden;
- managed operations;
- easy to isolate provider;
- good enough for many public search/reel workloads.

Cons:
- weaker Instagram-native related/audio/private-surface fidelity than Hiker/private API;
- actor/schema variation;
- may need more cross-source inference.

Choose if the owner prioritizes vendor-managed stability and lower unofficial-private-surface dependence.

### Option B — Coverage/cost-first
**Official/first-party + HikerAPI**

Pros:
- best current public/native endpoint fit found in Gate A;
- low direct cost;
- no Vitreum Scout login/proxy burden;
- suggested profiles/search/reels/audio metadata are unusually useful.

Cons:
- upstream is unofficial/private;
- documented endpoint drift/deprecations;
- provider/platform dependency risk.

Choose if the owner accepts unofficial public-data dependency behind a replaceable adapter.

### Option C — Resilient Hybrid — **RECOMMENDED**
**Official/first-party + Hiker primary + Apify or Bright fallback + browser QA**

Pros:
- strongest combined coverage;
- first-party truth remains authoritative;
- avoids permanent Scout burden;
- provider failure can degrade to fallback rather than stop Coach entirely;
- browser remains exception/validation path.

Cons:
- more adapter/evidence-normalization work;
- two commercial providers may eventually need contracts/balances;
- must control duplicate collection cost.

### Option D — Self-managed Scout
**Official/first-party + instagrapi Scout**

Pros:
- high native surface control;
- direct research flexibility.

Cons:
- highest account/proxy/device/challenge burden;
- highest breakage and maintenance;
- creates a research identity operational liability;
- unnecessary when hosted providers cover the needed public surface.

**Recommendation: reject as default; keep disposable only.**

### Option E — Browser-first

**Recommendation: reject as primary.**
Keep only as a read-only QA/evidence-gap path.

### Option F — Meta Content Library runtime

**Recommendation: reject for commercial runtime due access constraints.**
Use as external benchmark/research source only if Vitreum or a research partner becomes eligible.

## 26. Model/runtime owner choices

Owner/P1-03.2 should decide:

1. authorize a small controlled paid benchmark budget for the shared AI lane, or defer model A/B until that lane has budget;
2. include HikerAPI in the production-candidate public-data benchmark despite unofficial/private-upstream risk;
3. choose **Apify (flexible/cheap)** vs **Bright Data (managed bulk/enterprise)** as the preferred fallback candidate;
4. require a direct multimodal model for Reel understanding, or allow preprocessed frames/transcript/audio metadata where quality is equivalent;
5. select default/elevated model tiers only after the same golden corpus is run centrally.

### Gate-A recommendation

- **Acquisition:** Option C, resilient hybrid.
- **Public primary candidate:** HikerAPI behind a replaceable adapter.
- **Managed fallback:** Apify first for Phase-1 experiments/cost; Bright Data when bulk/stream/SLA needs justify it.
- **Self-managed Scout:** research-only.
- **Browser:** QA/evidence-gap only.
- **Timing:** first-party own-account + measured outcomes, no global fixed best time.
- **Trend:** repeated independent evidence + lifecycle velocity, no one-Reel truth.
- **Community:** hard eligibility -> target relevance -> fresh opportunity -> separate route/authorization feasibility.
- **AI:** central Runtime only; benchmark GPT-6.2 Sol, Sonnet 5.5, Gemini 4 Neon, Qwen4-Max + one escalation candidate on the same multilingual golden set.

---

# PART J — Golden benchmark and acceptance

## 27. Golden-case fixture

`VITREUM_GROWTH_COACH_GOLDEN_CASES_V1.json` is the Gate-A benchmark fixture.

It contains:
- Persian beauty/local-service;
- Persian commerce;
- Persian health/local;
- English local service;
- English education;
- mixed Persian/English local-service cases;
- synthetic but traceable evidence IDs;
- explicit unsupported-folklore traps;
- expected trend/timing/community semantics;
- scoring rubric for central model evaluation.

Synthetic labels are regression/evaluation targets, not proof of business lift.

## 28. Acceptance behavior

A candidate Coach/model should:
- ground every material claim;
- distinguish public/first-party/external/heuristic evidence;
- return insufficient evidence instead of filling gaps;
- keep durable target relevance separate from current opportunity;
- never infer trend from one viral item;
- never prescribe a universal clock time;
- never treat follower count as the main target score;
- propose, not authorize;
- include success/review/stop semantics;
- be usable in Persian and English;
- generate structurally valid output.

---

# PART K — Current evidence register

Sources were checked in Gate A on 2026-12-09. Product/provider pages can change; all operational/provider claims must be rechecked before a later production freeze.

## Official Meta / Instagram

- Meta Best Practices hub: https://about.fb.com/news/2024/10/best-practices-education-hub-creators-instagram/
- Meta Insights overview: https://developers.facebook.com/docs/insights/overview
- Meta Insights references: https://developers.facebook.com/docs/insights/references/
- Meta Content Library docs: https://developers.facebook.com/documentation/meta-content-library
- Meta Content Library FAQ: https://developers.facebook.com/documentation/meta-content-library/support/faqs
- Meta Content Library access guide: https://developers.facebook.com/documentation/meta-content-library/get-access/mcl-application-guide
- Instagram Graph IG User / Business Discovery reference: https://developers.facebook.com/docs/graph-api/reference/shadow-ig-user/
- Graph API rate limiting: https://developers.facebook.com/docs/graph-api/overview/rate-limiting/

## Hosted / managed public data

- HikerAPI pricing: https://hikerapi.com/pricing
- HikerAPI docs: https://api.hikerapi.com/docs
- Bright Data Web Scraper pricing: https://brightdata.com/pricing/web-scraper
- Bright Data Instagram Firehose: https://brightdata.com/products/data-firehose/instagram
- Apify Instagram Scraper: https://apify.com/tensorust/instagram-scraper
- Apify Instagram Search Scraper: https://apify.com/instagram-data-api/instagram-search-scraper
- Apify Instagram Trends Scraper: https://apify.com/dami_studio/instagram-trends-scraper
- Oxylabs Web Scraper API: https://oxylabs.io/products/scraper-api/web

## Self-managed/private API benchmark

- instagrapi repository: https://github.com/subzeroid/instagrapi
- instagrapi releases: https://github.com/subzeroid/instagrapi/releases

## Timing / external empirical priors

- Buffer 2026 Instagram timing analysis: https://buffer.com/resources/when-is-the-best-time-to-post-on-instagram/
- Metricool Instagram Study: https://metricool.com/instagram-research-study/

## Model/provider sources

- OpenAI pricing: https://developers.openai.com/api/docs/pricing
- OpenAI models: https://developers.openai.com/api/docs/models
- Claude Sonnet: https://www.anthropic.com/claude/sonnet
- Claude Opus: https://www.anthropic.com/claude/opus
- Claude Fable: https://www.anthropic.com/claude/fable
- Gemini 4 Neon: https://blog.google/innovation-and-ai/models-and-research/gemini-models/introducing-gemini-4-neon/
- Gemini 4 Carbon: https://blog.google/innovation-and-ai/models-and-research/gemini-models/gemini-4-carbon-now-available/
- Qwen4-Max: https://www.alibabacloud.com/help/en/model-studio/qwen4-max
- Qwen structured output: https://www.alibabacloud.com/help/en/model-studio/qwen-structured-output
- Artificial Analysis: https://artificialanalysis.ai/

## Repository evidence

- `WORKER_PROMPT.md`
- `VITREUM_PROJECT_REFERENCE.md` §23
- `.developer/PROJECT_POLICY.md`
- `HANDOFF_CURRENT.md`
- `VITREUM_PHASE1_PRODUCT_TECH_EXECUTION_BASELINE_2026-12-09.md`
- `TREND_COACH_PLAN.md`
- `VITREUM_PHASE1F_COMMUNITY_COACH_SPEC_2026-11-20.md`
- `VITREUM_COMMUNITY_RANKING_EVAL_V1.json`
- `src/goose_video_studio/vitreum_community/*`
- `tests/unit/test_vitreum_community.py`

---

# PART L — Explicit non-decisions / Gate B handoff

P1-03.2 must reconcile and freeze only what is necessary for end-to-end Phase 1:

- shared AI task request/result semantics;
- model-routing quality/cost tiers;
- evidence bundle/reference semantics;
- accepted NicheProfile successor;
- accepted GrowthPlan/ProposedDirective shape;
- Content/Measure/Advanced correlation identities;
- exact authorization boundary into `AuthorizedAdvancedActionCommand`;
- default public-data provider/fallback policy;
- which model/provider choices are accepted vs still OPEN.

This Gate A does **not**:
- implement the final Coach;
- create a Coach-specific permanent AI provider stack;
- freeze the cross-domain directive schema;
- deploy shared Development;
- perform any live customer-account LIKE/COMMENT/FOLLOW.
