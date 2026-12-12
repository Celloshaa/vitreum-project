# Vitreum Growth Coach — R9 Trend / Content Intelligence Semantics Across Industries

Date completed: 2026-12-10
Branch: `task/p1-07-1-growth-coach`
Shrimp: `308b5974-5876-4513-92ae-ebb1b53f120e`
Status: **R9 research / product-semantics closure only — architecture is NOT finalized here**

> This artifact is subordinate to the latest Growth Coach override in `HANDOFF_CURRENT.md` and to R8B. It consumes R2, R6, R7, R8, R8A and R8B. It does not reopen the owner-selected acquisition path, does not choose a global AI provider/model, and does not implement Coach product code.

---

# 1. Executive interpretation

The Growth Coach Trend/Content mechanism is sufficiently known to define product semantics without adding infrastructure.

The Phase-1 semantic loop is:

```text
one Scout / instagrapi public observations
        +
official first-party customer truth
        +
Business Truth / niche / goals / constraints
        |
        v
normalize / dedupe / provenance
        |
        v
creator-relative + context-relative baselines
        |
        v
outlier candidates
        |
        v
selected media only
        |
        v
one shared external multimodal MEDIA_UNDERSTANDING capability
        |
        v
typed content fingerprints
        |
        v
deterministic recurrence + recency + velocity + lifecycle
        |
        v
customer applicability / content adaptation
        |
        v
small daily / weekly proposal
        |
        v
experiment / publish / observed outcome
        |
        v
deterministic learning for the next cycle
```

The main R9 conclusion is:

> **Trend/Content Intelligence is not “find a viral Reel and copy it.” It is the process of detecting unusually strong examples, extracting reusable content structure, proving that the structure recurs across independent evidence, estimating its lifecycle from observed history, adapting the reusable mechanism to one customer’s goals/assets/constraints, and attaching a measurable test and review rule.**

A single viral item is an **example**, not a trend. A trending audio flag is **supporting evidence**, not a complete content strategy. A format benchmark is a **prior**, not a universal prescription. Posting time is a **customer-specific estimate**, not a global clock rule.

The smallest credible Phase-1 AI use remains:

1. one `MEDIA_UNDERSTANDING` call for selected media that actually needs semantic/creative interpretation;
2. one `COACH_REASONING` synthesis for a bounded customer evidence bundle when a recommendation is worth producing;
3. optional `ACTION_DRAFT` only when natural-language copy is needed.

Everything else that can be a fact, statistic, state transition, policy or measurement remains deterministic.

---

# 2. Binding authority and non-decisions

## 2.1 Binding R8B constraints

R9 preserves all of these:

- no local/self-hosted AI;
- one disposable general Scout;
- one `instagrapi` acquisition path;
- no Browser/DOM acquisition fallback;
- no web-GraphQL fallback;
- no managed-provider runtime fallback;
- no automatic provider switching;
- no separate OCR service by default;
- no separate STT/Whisper service by default;
- no separate shot/cut service by default;
- no Coach-specific vector DB / embeddings / RAG stack by default;
- no local video model or GPU;
- no RL / online training / contextual-bandit infrastructure in Phase 1;
- no second media-understanding service unless representative evaluation proves a product-critical quality gap;
- canonical state remains in the main product/backend storage;
- shared AI/provider/model authority remains outside Coach and is not frozen by R9.

## 2.2 R9 does not finalize

R9 intentionally leaves these for evaluation or R10/shared authority:

- exact external AI provider/model;
- exact multimodal request parameters;
- exact canonical fingerprint taxonomy labels;
- exact outlier thresholds;
- exact recurrence count;
- exact lifecycle windows;
- exact velocity formula;
- exact similarity threshold;
- exact shortlist size;
- exact time-bucket estimator;
- exact minimum sample size for customer-specific learning;
- exact Trial Reel “promote” threshold;
- exact AI confidence floor;
- exact Persian/local media error floor;
- exact recommendation-count budget;
- final architecture and service topology.

Those are `OPEN_EVAL`, not missing product semantics.

---

# 3. R9 product vocabulary

## 3.1 Observation

A source-backed fact captured at a known time.

Examples:

- media ID and creator ID;
- published time;
- observed views / likes / comments / shares / saves where available;
- exact Instagram audio identity where available;
- customer first-party Reel watch time;
- Story replies;
- customer booking outcome;
- customer follower-active window;
- a public Reel URL;
- an observed on-screen phrase returned by the selected media-understanding task with timestamp and uncertainty.

An observation must preserve provenance and observation time.

## 3.2 Outlier

A media item that performs unusually relative to an explicitly named comparator.

An outlier is not “a post with many views.”

The comparator may be:

- the same creator’s recent comparable media;
- a peer/niche cohort;
- the customer’s own historical content;
- a format-specific baseline.

The system must preserve which comparator, metric and observation window produced the outlier result.

## 3.3 Creative fingerprint

A typed representation of the reusable structure of one content item.

It contains observed elements plus clearly marked semantic inference. It is not a prose summary and it is not a copy of the original creative.

## 3.4 Repeated pattern

A fingerprint or compatible fingerprint family observed across **independent creators/evidence items**, not merely repeated by one creator.

A creator posting its own signature format repeatedly can be useful evidence about that creator, but does not by itself establish ecosystem recurrence.

## 3.5 Trend

A repeated pattern with time-sensitive evidence showing enough recurrence and directional movement to justify a lifecycle state.

Trend is a state over observed history, not a Boolean field copied from a provider.

## 3.6 Content opportunity

A pattern, format, timing, topic, hook or experiment that is relevant to a specific customer now, with enough evidence to justify a proposal.

A real trend can still yield `NO_ACTION` for a customer.

## 3.7 Prescription

A customer-specific content proposal describing:

- what to make;
- for whom;
- why now;
- which evidence supports it;
- what reusable mechanism to borrow;
- what not to copy;
- surface/format;
- hook;
- beat structure;
- assets needed;
- CTA;
- timing hypothesis;
- test variable;
- success metric;
- review condition;
- stop condition.

---

# 4. Evidence model

Every material recommendation must carry evidence IDs. R9 retains the R8B/R7 distinction between facts and synthesis.

Recommended evidence authorities:

| Evidence authority | Meaning | Typical Trend/Content use |
|---|---|---|
| `PLATFORM_CONTRACT` | Official platform capability or metric definition | hard capability / measurement semantics |
| `PLATFORM_GUIDANCE` | Official Instagram creator guidance | contextual prior, not guaranteed lift |
| `BUSINESS_TRUTH` | Owner/customer facts, goals, constraints, assets, exclusions | hard customer context |
| `CUSTOMER_FIRST_PARTY` | Customer’s connected Instagram/account metrics | strongest account-specific content/timing evidence |
| `VERIFIED_PUBLIC_DATA` | Public Scout observation with provenance/time | outliers, recurrence, creator/niche examples |
| `OBSERVED_OUTCOME` | Result of prior customer content/action | strong customer-specific learning |
| `CONTROLLED_EXPERIMENT` | Deliberate variant/test with defined comparison | strongest causal-ish customer learning available in Phase 1 |
| `EMPIRICAL_EXTERNAL` | Large external study/benchmark | cold-start/contextual prior |
| `HEURISTIC` | Plausible but not validated rule | test hypothesis only |
| `ANECDOTE` | Informal practitioner claim | discovery seed only |

The evidence chain should remain explicit:

```text
observation
  -> inference
  -> recommendation
  -> experiment
  -> outcome
```

Coach must never collapse those into one opaque “AI says this will work” field.

---

# 5. Outlier semantics

## 5.1 Purpose

Outlier detection is a cheap candidate-selection mechanism.

It answers:

> “Which items deserve further inspection relative to a meaningful baseline?”

It does **not** answer:

> “What is trending?”

## 5.2 Preferred comparator order

Where the relevant metric exists, use:

1. creator-relative comparison;
2. customer-relative comparison for own content;
3. relevant peer/niche cohort;
4. broader empirical benchmark only as low-authority context.

Creator-relative evidence prevents a large account’s ordinary post from automatically outranking a small account’s exceptional post.

## 5.3 Deterministic fields

A normalized outlier record should preserve conceptually:

```text
media_id
creator_id
format
published_at
metric_name
metric_value
observation_at
comparator_kind
comparator_population_ref
baseline_value
relative_multiple?
percentile?
robust_score?
sample_size
data_quality_flags[]
```

Exact formulas are `OPEN_EVAL`.

Reasonable candidates for later evaluation include robust median-based multiples, percentiles and robust dispersion measures. R9 does not choose one universal formula.

## 5.4 Missing metrics

No fabricated substitutes.

If views, shares, saves or another metric is unavailable, the system should:

- mark it unavailable;
- use only an explicitly allowed alternative comparator;
- lower evidence confidence where appropriate;
- avoid pretending different metric families are interchangeable.

## 5.5 Historical 700K / 5x rule

The old `>=700K AND >=5x followers` gate is not product truth.

It may remain a historical benchmark example, but it fails across:

- small local niches;
- Persian/local markets;
- very large creators;
- low-reach high-intent verticals;
- formats whose business value is saves, qualified leads or bookings rather than raw views.

---

# 6. Content fingerprint semantics

## 6.1 Design goal

The fingerprint must be rich enough to identify a reusable pattern but small enough to support deterministic grouping/history without a vector stack.

The same fingerprint concept must work across beauty, restaurants, fitness, ecommerce, professional services and B2B.

## 6.2 Observed layer

These should remain grounded observations whenever the selected AI task can see/hear them:

- media surface / format;
- duration;
- visible subjects/objects/products;
- on-screen text with language and approximate timestamp;
- spoken transcript/meaning with language and approximate timestamp;
- major scene/beat sequence;
- visible demonstration / transformation / reveal;
- approximate shot/edit rhythm;
- music/speech/ambient role;
- CTA as actually observed;
- proof elements such as result, testimonial, demonstration or social proof;
- uncertainty / unreadable segments.

## 6.3 Inferred reusable layer

These require semantic interpretation and must be labeled as inference:

### Hook family
Examples:

- curiosity gap;
- problem/pain;
- unexpected claim;
- transformation/result-first;
- contrarian/myth;
- question;
- proof-first;
- identity/relatability;
- urgency/current-event;
- offer/value;
- visual interruption;
- direct demonstration.

Exact canonical label set is `OPEN_EVAL`.

### Scenario / template family
Examples:

- before/after;
- demonstration;
- tutorial/how-to;
- list/checklist;
- myth/problem -> explanation;
- question -> answer;
- POV/skit;
- reaction;
- process/BTS;
- customer story/testimonial;
- reveal;
- comparison;
- challenge/test;
- founder/expert POV;
- trend/culture adaptation;
- seasonal/local moment;
- offer/promotion.

These are semantic families, not mandatory final enums.

### Beat structure
A reusable sequence such as:

```text
hook -> setup -> proof/demo -> payoff -> CTA
```

or:

```text
problem -> tension -> explanation -> result -> CTA
```

### Visual grammar
Examples:

- talking-head;
- hands/product close-up;
- before/after split;
- screen/demo capture;
- process montage;
- location/lifestyle;
- customer/UGC;
- text-led;
- interview;
- static-to-motion;
- fast reaction cuts.

### Pacing
Product-useful approximate structure, not frame-perfect NLE metadata:

- slow / moderate / fast;
- approximate shot count;
- approximate average shot duration;
- early-cut density;
- acceleration/deceleration;
- overlay frequency.

### Audio role
Semantic role only:

- speech-led;
- music-led;
- trending-sound-led;
- ambient/process sound;
- voiceover + music;
- comedic cue;
- transition cue.

**Exact audio identity is `PLATFORM_SOURCE`, not AI inference.**

### CTA role
Examples:

- save;
- share/send;
- comment;
- DM/inquire;
- book;
- buy;
- visit;
- follow;
- try;
- none.

CTA quality depends on business objective, not simply interaction volume.

## 6.4 Observed vs inferred rule

Every semantic fingerprint must make it possible to tell:

- what was directly observed;
- what was inferred;
- evidence timestamps;
- confidence/uncertainty.

When the media is unreadable or ambiguous, the correct output is `unknown`, not invented detail.

---

# 7. Recurrence and pattern identity

## 7.1 Recurrence requires independence

A repeated pattern needs evidence across independent creators or independent audience contexts.

Strong recurrence evidence increases with:

- distinct creators;
- distinct accounts/businesses;
- multiple observation times;
- multiple examples;
- repeated fingerprint family;
- relevant language/geo/niche diversity where the claim is broader.

Exact minimum counts remain `OPEN_EVAL`.

## 7.2 Pattern identity is layered

A content pattern can share some dimensions and differ on others.

Example:

```text
same hook family
+ same transformation scenario
+ similar beat order
+ different audio
= potentially same creative pattern
```

Another:

```text
same audio ID
+ unrelated scenarios
= audio recurrence, not necessarily same content pattern
```

Another:

```text
same creator
+ same edit template repeatedly
= creator signature, not independent trend recurrence
```

## 7.3 Canonical grouping

Phase 1 should prefer typed keys and bounded deterministic comparison.

AI may be used `AI_OPTIONAL` for ambiguous cluster aliases on a small set, but a vector database is not required.

---

# 8. Trend lifecycle

R9 proposes the following semantic state family without freezing numeric thresholds:

### `VIRAL_EXAMPLE`
A notable individual outlier. No recurrence claim.

### `REPEATED_PATTERN`
Compatible pattern observed across independent creators/items.

### `EMERGING`
Repeated pattern with recent evidence suggesting increasing adoption but not yet enough stable history for a stronger claim.

### `RISING`
Recurrence/creator spread/observation rate is increasing relative to the relevant prior window or baseline.

### `SUSTAINED`
Pattern remains materially present across successive windows without clear acceleration.

### `DECLINING`
Pattern still exists but recurrence/velocity/creator spread is falling.

### `EXPIRED_OR_STALE`
Current evidence no longer supports timely recommendation.

### `INSUFFICIENT_EVIDENCE`
Not enough independent/current evidence for a lifecycle claim.

Lifecycle transitions are **DETERMINISTIC** once the state rules are configured.

The exact:

- window lengths;
- minimum creators;
- recurrence counts;
- velocity threshold;
- confidence threshold;
- stale horizon;

are `OPEN_EVAL`.

Lifecycle and confidence must be separate. A pattern can be `EMERGING` with low confidence or `SUSTAINED` with high confidence.

---

# 9. Trending audio semantics

## 9.1 What Vitreum can claim

From the selected Scout path, Vitreum can maintain an **observed audio history**:

```text
audio_id
title/label when available
original_audio flag
first_observed_at
last_observed_at
observed_media_count
distinct_creator_count
observation_windows[]
associated fingerprint families[]
language/geo/niche context
```

## 9.2 What Vitreum cannot claim from one Scout

Do not claim:

- exact global Instagram usage count;
- platform-wide rank;
- neutral global trending status;
- complete market coverage.

## 9.3 Audio lifecycle

Audio can have recurrence/velocity/lifecycle inside Vitreum’s observed corpus.

That is `DETERMINISTIC`.

A platform-provided “trending” flag or trends surface is `PLATFORM_SOURCE` evidence, but should not overwrite Vitreum’s explicit observation provenance.

## 9.4 Audio is a dimension, not a strategy

A content pattern may be useful with or without the same audio.

Coach should distinguish:

- content mechanism depends on this audio;
- audio merely reinforces the format;
- audio is replaceable;
- audio is irrelevant.

That distinction is semantic and can be `AI_REQUIRED` during media/adaptation reasoning.

---

# 10. Instagram surfaces and format semantics

R9 does **not** create universal format rules. Each format serves different jobs.

## 10.1 Reels

Primary Phase-1 roles:

- discovery / non-follower exposure;
- demonstration;
- transformation;
- narrative;
- creator/expert communication;
- visual proof;
- trend/culture adaptation.

Useful measurements include first-party reach, follower/non-follower reach where available, views, watch time, retention/drop-off, shares/sends, saves, comments and business outcomes.

Official Meta has long exposed Reels watch-time/retention-style insights, and current Meta guidance continues to treat Reels as a major reach/growth surface.

2026 external empirical studies also show Reels remain strong for discovery and interaction, but this is a prior, not a guarantee for every customer.

## 10.2 Carousels

Primary roles:

- depth;
- step-by-step education;
- comparison;
- checklist;
- proof/examples;
- save-worthy reference;
- multi-part narrative when video is unnecessary.

2026 external empirical studies from Metricool/Socialinsider show strong save/engagement behavior for carousels. R9 treats that as `EMPIRICAL_EXTERNAL`, not a universal ranking rule.

A customer with first-party evidence that carousels outperform on qualified outcomes should prefer that evidence over broad benchmarks.

## 10.3 Stories

Primary roles:

- relationship/retention;
- warm-audience touchpoint;
- replies;
- polls/questions;
- behind-the-scenes;
- urgency/current availability;
- follow-up from a feed/Reel idea;
- low-friction qualitative testing.

Stories should not be treated as the main public trend-discovery surface.

2026 external studies show stronger reply/relationship signals even where reach is not growing. That supports the semantic role, but customer first-party outcomes remain stronger.

## 10.4 Single-image/feed post

Not automatically obsolete.

Use where:

- the asset is inherently visual/static;
- announcement/identity/proof needs one frame;
- production constraints make video unnecessary;
- the customer’s own outcome evidence supports it.

R9 rejects “Reels always” as a universal rule.

---

# 11. Trial Reels as a controlled learning primitive

Trial Reels are one of the strongest platform-native experiment surfaces for R9.

Official Meta documentation states that Trial Reels:

- are shown to non-followers first;
- expose engagement metrics after roughly 24 hours;
- can be compared with previous trials;
- can later be shared to everyone;
- can optionally be auto-shared by Instagram based on early performance, with Meta describing a first-72-hour view assessment for that feature;
- were expanded broadly after launch.

Meta also reported in 2025 that after trying Trial Reels, 40% of creators in an internal analysis posted Reels more often and, among those creators, 80% saw increased non-follower reach. This is platform-reported aggregate evidence, not a guaranteed customer outcome.

## 11.1 Coach role

Coach may propose a Trial Reel when:

- the pattern is promising but customer applicability is uncertain;
- the customer wants to test a new topic/format without using the follower audience as the first exposure;
- two creative hypotheses need comparison;
- a trend is early and the value of information is high.

## 11.2 Coach must define the experiment

A Trial Reel proposal should include:

```text
hypothesis
variant / test variable
what stays constant
target audience/context assumption
primary metric
secondary metrics
business outcome if observable
review_at
decision rule
stop condition
evidence refs
```

## 11.3 No universal pass threshold

R9 does not define “X views means publish.”

The comparison should prefer:

- previous Trial Reels;
- customer’s comparable Reel baseline;
- the experiment objective;
- later business outcome where possible.

Exact promotion thresholds remain `OPEN_EVAL`.

Instagram’s own auto-share option is a platform capability, not Vitreum’s semantic recommendation rule.

---

# 12. Timing semantics

## 12.1 Source order

Preferred evidence:

1. customer first-party follower/activity data where available;
2. customer content outcome history;
3. customer-controlled experiments;
4. empirical external timing studies as cold-start priors only.

## 12.2 No universal best hour

Buffer’s September 2026 analysis covers 9.6M Instagram posts and finds broad time/day differences, but Buffer itself notes industry variation and recommends using the account’s own active-time data.

Therefore external timing studies are `EMPIRICAL_EXTERNAL`, not product truth.

## 12.3 Phase-1 learner

Use ordinary deterministic statistics:

```text
content format
objective
day/time bucket
audience/geo
content fingerprint family
publish time
-> outcome metrics
```

Track:

- sample size;
- median/robust outcome;
- variability;
- objective;
- format;
- major confounders where known.

No contextual-bandit infrastructure is justified before simple grouped estimates demonstrably fail.

## 12.4 Timing recommendation shape

A timing recommendation should be a window/hypothesis with confidence, not false precision.

Example:

> “For this customer’s educational Reels, recent first-party follower activity and four comparable outcomes support testing the 18:00–21:00 local window; confidence is medium because the sample is small.”

---

# 13. Customer-specific content adaptation

Trend detection and customer prescription are different jobs.

The adaptation equation is:

```text
reusable pattern
+ customer business goal
+ target audience
+ customer assets
+ brand/voice
+ operational capacity
+ language/geo
+ domain/regulatory constraints
+ prior outcomes
= customer-specific content hypothesis
```

## 13.1 What to preserve from a source pattern

Preserve the **mechanism**, not the wording.

Examples:

- result-first reveal;
- proof before explanation;
- fast objection hook;
- step-by-step visual demonstration;
- local seasonal moment;
- expert myth correction;
- customer-story progression;
- comparison structure;
- repeated visual beat;
- curiosity loop.

## 13.2 What not to copy

Do not recommend copying:

- exact script;
- exact creator phrasing;
- distinctive visual sequence where it becomes imitation;
- protected/copyrighted creative assets;
- claims that are unsafe or unsupported;
- a trend whose customer fit is weak.

Current Meta recommendation changes increasingly favor original content in recommendations, which reinforces the product direction: adapt reusable mechanics into original customer-native content rather than reproducing a source item.

## 13.3 AI role

Customer-specific adaptation is `AI_REQUIRED` because it requires semantic reasoning across media pattern + Business Truth + constraints.

The facts/constraints supplied to that reasoning remain deterministic/source-backed.

---

# 14. Multi-industry invariant kernel

The same intelligence kernel should work across verticals. The domain changes the goal, constraints, proof and measurement—not the existence of a separate Coach engine.

| Industry | Example reusable pattern | Customer adaptation | Important guardrail | Primary outcome examples |
|---|---|---|---|---|
| Beauty / PMU / salon | transformation, before/after, process, myth, local bridal moment | customer’s treatment, style, face/asset consent, local audience | consent, realistic claims, no misleading outcome | consultation, booking, qualified DM |
| Restaurant / hospitality | preparation/process, menu reveal, local event, staff story | actual dish/location/availability/event | availability, price/date accuracy | reservation, direction/profile action, visit proxy |
| Fitness | demonstration, challenge/test, client journey, expert myth | actual program and audience level | health/safety claims, transformation sensitivity | trial, lead, consultation |
| Ecommerce | product demo, UGC/use case, comparison, unboxing, problem/solution | actual SKU, offer, customer use case | stock/price/claim accuracy, originality | add-to-cart, purchase, qualified site visit |
| SaaS / B2B | workflow demo, founder POV, customer problem, before/after process | product capability + ICP pain + proof | no fabricated result/customer proof | qualified site action, demo lead, trial |
| Professional services | expert explanation, myth, case pattern, local timely issue | actual expertise and client problem | regulated/professional claim constraints | consultation, lead, saved/shared education |
| Health / regulated service | education, process, FAQ, expert myth | safe approved educational angle | medical/regulatory safety, no cure claims | qualified appointment, trusted inquiry |
| Education / coaching | tutorial, error correction, learner scenario, transformation | curriculum + learner job-to-be-done | no guaranteed result claims | trial lesson, enrollment, qualified inquiry |

The system should not add one algorithm/service per industry.

Industry specificity belongs primarily in:

- Business Truth;
- allowed claims;
- target audience;
- proof type;
- customer assets;
- business outcome;
- domain safety rules.

---

# 15. Content prescription contract — semantic proposal only

R9 does not freeze a cross-domain API, but a complete content prescription needs these semantics:

```text
ContentOpportunityProposal
  customer_id
  objective
  audience
  surface / format

  evidence_refs[]
  evidence_strength
  lifecycle_state?
  outlier_refs[]
  pattern_ref?

  diagnosis
  hypothesis

  reusable_mechanism
  originality_guard
  customer_adaptation

  hook
  beat_structure[]
  visual_requirements[]
  spoken_or_text_requirements[]
  audio_role
  exact_audio_ref?          # platform-source only
  CTA

  asset_requirements[]
  production_constraints[]

  timing_hypothesis
  experiment_spec?

  primary_metric
  secondary_metrics[]
  business_outcome
  review_condition
  stop_condition

  confidence
  unknowns[]
  status = PROPOSED
```

P1-03.3 / R10 / central architecture may rename or reconcile this shape. R9 defines semantic completeness only.

---

# 16. Daily Coach output

The daily product should be a **small decision surface**, not a dashboard and not a content quota.

A valid daily result can be `NO_ACTION`.

Recommended daily sections:

## A. What changed

Only decision-relevant deltas:

- new creator-relative outlier;
- pattern recurrence increased;
- trend lifecycle changed;
- new relevant audio observation;
- customer first-party performance changed;
- experiment result became reviewable.

## B. What to make now

Zero or a small number of content opportunities, each with:

- why now;
- evidence;
- exact adaptation;
- format/surface;
- hook;
- content beats;
- CTA;
- asset needs;
- timing hypothesis;
- confidence;
- what not to copy.

## C. What to test

Only when uncertainty is worth reducing:

- Trial Reel;
- hook variant;
- format variant;
- CTA variant;
- timing window;
- proof order;
- content length/beat structure.

One experiment should vary as little as practical so the result is interpretable.

## D. What to measure

The next review must be explicit.

Examples:

- after first-party Reel metrics stabilize enough for comparison;
- after the Trial Reel’s first review window;
- after booking/lead outcome is observed;
- after a defined weekly review.

## E. Why there may be no recommendation

Examples:

- insufficient evidence;
- pattern stale;
- only one viral example;
- weak customer fit;
- capacity unavailable;
- no original adaptation;
- prior experiment failed;
- business outcome unavailable;
- current content backlog already covers the objective.

`NO_ACTION` is quality control.

---

# 17. Weekly Coach output

Weekly is not seven daily reports concatenated.

It should answer:

1. What materially changed in the evidence landscape?
2. Which customer content actually produced useful outcomes?
3. Which hypotheses became stronger/weaker?
4. Which trend/pattern lifecycle states changed?
5. Which format/hook/CTA/timing hypotheses now have enough customer evidence to adjust?
6. What should we do more of, less of, stop, or test next?
7. Which evidence gaps remain?

Recommended weekly sections:

### Evidence delta
New/stale patterns, creators, audio and lifecycle transitions.

### Customer performance
By objective, not vanity metric only.

### Pattern outcomes
Which fingerprint families were tried and what happened.

### Experiment review
Hypothesis -> variant -> result -> interpretation.

### Format review
Reel / carousel / Story / static only where data changes a decision.

### Timing review
Customer-specific windows and confidence.

### Next-week priorities
A bounded set of content hypotheses, not quotas.

### Evidence debt
Missing first-party metrics, weak sample, unavailable business outcome, ambiguous media analysis, insufficient local evidence.

---

# 18. Evidence requirement by recommendation type

| Recommendation | Minimum semantic evidence requirement | Stronger evidence | Invalid shortcut |
|---|---|---|---|
| “This is a viral example worth inspecting” | creator/context comparator + outlier evidence + provenance | niche comparator | raw views alone |
| “This is a repeated content pattern” | compatible fingerprints across independent creators/items | multiple windows + language/geo fit | one creator repeating itself |
| “This pattern is rising” | repeated pattern + time-series recurrence/velocity | creator spread + successive windows | one fresh viral Reel |
| “Use this audio” | exact platform audio identity + relevant observed examples | observed audio velocity + pattern fit | AI guesses song identity |
| “Use this hook structure” | selected-media fingerprint + customer objective fit | multiple examples/outcomes | copying source wording |
| “Make a Reel” | objective + asset/content fit | customer first-party Reel outcomes | “Reels always win” |
| “Make a carousel” | depth/save/reference use case | customer outcomes + empirical prior | generic platform average only |
| “Use Stories” | warm-audience/relationship use case | customer Story reply/interaction evidence | treat Story as broad discovery engine |
| “Post at this time” | customer first-party activity/outcome or explicit cold-start prior label | controlled timing outcomes | universal best hour |
| “Run a Trial Reel” | material uncertainty + clear test hypothesis | previous Trial Reel baseline | trial for every post |
| “Scale this content pattern” | repeated customer outcomes in relevant context | business outcomes + multiple cycles | one successful post |
| “Stop this pattern” | repeated weak outcome / stale lifecycle / mismatch | controlled experiment history | subjective dislike alone |

Numeric sufficiency thresholds are `OPEN_EVAL`.

---

# 19. Measurement hierarchy

The metric hierarchy follows the customer objective.

## 19.1 Platform exposure/consumption

Examples:

- reach;
- views;
- follower/non-follower exposure;
- watch time;
- retention;
- completion/replay where available.

Useful for understanding attention/distribution, not sufficient as business outcome.

## 19.2 Intent/quality interaction

Examples:

- shares/sends;
- saves;
- substantive comments;
- replies;
- profile actions;
- DMs/inquiries.

Different formats can have different useful interaction signatures.

## 19.3 Business outcome

Examples:

- qualified inquiry;
- consultation;
- booking;
- trial;
- demo request;
- lead;
- add-to-cart;
- purchase;
- reservation;
- enrollment.

Coach should optimize the highest-authority outcome actually observable for that customer.

## 19.4 Measurement rule

Do not declare a content mechanism successful merely because reach increased if the customer’s objective is bookings and booking evidence is available.

If business outcome is unavailable, explicitly state the proxy and uncertainty.

---

# 20. Learning loop

Phase-1 learning is deterministic empirical memory.

Persist conceptually:

```text
recommendation_id
evidence_bundle_version
pattern/fingerprint refs
customer context
content prescription
experiment variable
published/executed content identity
first-party metrics
business outcome
review result
interpretation
```

Then compare grouped outcomes by:

- objective;
- format;
- fingerprint family;
- hook family;
- CTA;
- timing bucket;
- audience/context;
- lifecycle stage;
- customer.

Use simple robust statistics first.

AI may narrate “what we learned,” but it does not own the stored learning state or change numeric history.

---

# 21. Format choice should be objective-driven, not benchmark-driven

Current 2026 external evidence is useful as a prior:

- Metricool’s 2026 study analyzed more than 24M posts across more than 375K accounts and reports strong Reel discovery/interaction, strong carousel saves, and increasing Story replies.
- Socialinsider’s current 2026 benchmark likewise shows different interaction profiles for carousels, Reels and images.
- Buffer’s 2026 timing analysis covers 9.6M Instagram posts and explicitly notes industry variation.

These studies are valuable, but none proves:

- every customer should publish the same format mix;
- every customer should post at the same time;
- carousels always beat Reels;
- Reels always beat carousels;
- a generic engagement average is the right objective.

The Coach rule is:

> **Use broad empirical evidence to form a cold-start hypothesis; replace it with the customer’s own evidence as soon as the customer has enough comparable outcomes.**

---

# 22. Instagram personalization changes the meaning of Scout evidence

Official Meta guidance in December 2026 reiterates that Instagram does not have one algorithm and that Feed, Stories, Explore and Reels are personalized differently.

Therefore:

- a personalized Scout Explore/Reels sample is a valid observation of what that Scout saw;
- it is not a neutral sample of all Instagram;
- explicit search/creator/hashtag/location/account graph observations should carry their own source method;
- recurrence across independent creators matters more than a single personalized-feed appearance;
- source method must remain part of provenance.

This is compatible with the owner-selected one-Scout architecture. It is an evidence-confidence rule, not a fallback requirement.

---

# 23. Originality is part of adaptation quality

Meta reported in January 2026 that the prevalence of original content in US Instagram recommendations had increased and that 75% of recommendations were then coming from original posts.

Earlier creator-recommendation changes also explicitly favored original creators over repost aggregators.

R9 therefore treats originality as a content-prescription quality dimension:

- borrow the mechanism;
- create customer-native assets;
- write customer-native hook/copy;
- use customer-specific proof;
- adapt to local language/context;
- do not merely repost/recreate the source.

This is not a guarantee of distribution. It is a platform-supported reason to avoid copycat strategy.

---

# 24. Mechanism responsibility classification

| Mechanism | Classification | R9 rule |
|---|---|---|
| Business goal / audience / constraints | `PLATFORM_SOURCE` | Business Truth is source data; AI cannot invent it |
| Public media/account observation | `PLATFORM_SOURCE` | one Scout/instagrapi path |
| Customer first-party metrics | `PLATFORM_SOURCE` | official connected-account plane |
| Normalize IDs / metadata | `DETERMINISTIC` | canonical keys |
| Dedupe | `DETERMINISTIC` | platform IDs/keys |
| Provenance | `DETERMINISTIC` | source/method/time/version |
| Metric availability/quality flags | `DETERMINISTIC` | no fabricated substitution |
| Creator baseline | `DETERMINISTIC + OPEN_EVAL` | robust statistics; formula remains evaluative |
| Outlier score | `DETERMINISTIC + OPEN_EVAL` | candidate signal only; formula/threshold remains evaluative |
| Candidate media shortlist | `DETERMINISTIC + OPEN_EVAL` | metadata/outlier/recency; budget remains evaluative |
| Media visual/spoken understanding | `AI_REQUIRED` | one shared native-video capability |
| On-screen text | `AI_REQUIRED` | same media call; no separate OCR |
| Spoken content | `AI_REQUIRED` | same media call; no separate STT |
| Hook inference | `AI_REQUIRED` | observed vs inferred |
| Scenario/template | `AI_REQUIRED` | reusable structure |
| Visual grammar | `AI_REQUIRED` | selected media only |
| Approximate pacing/edit semantics | `AI_REQUIRED + DETERMINISTIC` | AI interprets structure; code derives simple numbers; no separate cut service |
| Exact audio identity | `PLATFORM_SOURCE` | never guessed by AI |
| Observed audio history | `DETERMINISTIC` | Scout corpus only |
| Audio velocity | `DETERMINISTIC + OPEN_EVAL` | no global-truth claim; thresholds remain evaluative |
| Typed fingerprint validation | `DETERMINISTIC` | schema check |
| Pattern recurrence | `DETERMINISTIC + OPEN_EVAL` | independent evidence; threshold remains evaluative |
| Semantic cluster alias | `AI_OPTIONAL` | small ambiguous set only |
| Trend velocity | `DETERMINISTIC + OPEN_EVAL` | time series; window remains evaluative |
| Trend lifecycle | `DETERMINISTIC + OPEN_EVAL` | state machine; transition values remain evaluative |
| Trend confidence | `DETERMINISTIC + OPEN_EVAL` | separate from lifecycle; rule remains evaluative |
| Customer applicability | `AI_REQUIRED` | Business Truth + evidence |
| Content adaptation | `AI_REQUIRED` | original customer-native concept |
| Format recommendation | `AI_REQUIRED` | synthesis over deterministic facts; no universal format rule |
| Trial Reel experiment design | `AI_REQUIRED` | strategy proposal; experiment fields/state remain deterministic |
| Posting-time estimate | `DETERMINISTIC + OPEN_EVAL` | first-party outcomes; estimator remains evaluative |
| Generic timing prior | `PLATFORM_SOURCE` | external empirical prior is source evidence, cold-start only |
| CTA adaptation | `AI_REQUIRED` | customer objective-aware |
| Calendar ordering | `DETERMINISTIC` | capacity/deadline/priority |
| Daily synthesis | `AI_REQUIRED` | one bounded reasoning call |
| Weekly synthesis | `AI_REQUIRED` | evidence-backed summary |
| Measurement capture | `PLATFORM_SOURCE` | external/customer source |
| Attribution join | `DETERMINISTIC` | explicit IDs/time/experiment |
| Learning state | `DETERMINISTIC` | persisted outcomes/statistics |
| “What we learned” narrative | `AI_OPTIONAL` | never source of truth |
| Policy / approval | `DETERMINISTIC` | policy state is deterministic; human approval remains outside AI |
| Publish/execution | `DETERMINISTIC` | platform actuation is outside R9 and never AI-owned |

---

# 25. Minimal AI-call budget

R9 should minimize AI calls by design.

## 25.1 No-AI acquisition/filter path

```text
Scout observations
-> normalization
-> dedupe
-> provenance
-> metric quality
-> baseline/outlier
-> recency
-> cheap candidate ranking
```

No AI.

## 25.2 Selected-media understanding

Only survivors that can materially change a recommendation receive `MEDIA_UNDERSTANDING`.

Reuse the stored fingerprint. Do not re-analyze unchanged media every cycle.

## 25.3 Customer reasoning

After deterministic evidence selection, one bounded `COACH_REASONING` task can synthesize:

- customer fit;
- prescription;
- experiment;
- review/stop/measurement.

Do not call an AI separately for “hook AI,” “trend AI,” “carousel AI,” “timing AI” and “strategy AI.”

## 25.4 Drafting

Only if a final natural-language script/caption/action draft is needed, invoke an optional shared drafting task.

This keeps AI a semantic capability, not a distributed control plane.

---

# 26. Failure and abstention behavior

Coach should fail closed on evidence quality.

Return `NO_ACTION`, `INSUFFICIENT_EVIDENCE` or a low-confidence experiment when:

- only one viral example exists;
- pattern recurrence is ambiguous;
- media cannot be interpreted reliably;
- audio identity is unknown;
- customer fit is weak;
- first-party timing data is insufficient;
- external benchmark is the only support for a precise claim;
- business outcome cannot be measured and the proxy is too weak;
- customer assets/capacity cannot execute the adaptation;
- originality cannot be preserved;
- regulated-domain claim safety is uncertain.

A recommendation count is never a success metric.

---

# 27. Coaching folklore / sample reconciliation

R9 interprets common coaching claims this way:

| Coaching claim | R9 disposition |
|---|---|
| “Find viral videos and copy them” | Reject. Use an outlier as a candidate; require recurrence; adapt mechanism, not wording/creative. |
| “700K views means trend” | Reject as universal rule. Raw scale depends on niche/creator/context. |
| “5x follower count means viral” | Reject as universal rule. Creator-relative ratios can be a feature but not one global gate. |
| “Use trending audio” | Keep only as one evidence dimension; exact audio identity is platform data and observed velocity is contextual. |
| “Post at the best universal hour” | Reject. Use first-party/account outcomes; broad studies are cold-start priors. |
| “Reels always win” | Reject. Reels are strong discovery candidates, but objective/customer evidence chooses format. |
| “Stories grow reach” | Demote. Stories are primarily warm-audience/relationship/testing surfaces in R9. |
| “Carousels are dead” | Reject. 2026 empirical studies show strong save/depth behavior. |
| “Make X posts per day” | Reject as universal quota. Capacity + evidence + objective decide cadence. |
| “The first seconds matter” | Retain as a testable attention/hook hypothesis using watch/retention evidence, without one universal second-count law. |
| “Use Trial Reels for everything” | Reject. Use when the value of information is high. |
| “AI should score what is trending” | Reject for numeric truth. AI interprets media; deterministic history owns recurrence/lifecycle. |
| “Tomorrow’s Coach should learn automatically” | Retain as persisted outcome statistics, not model training. |

---

# 28. OPEN_EVAL register for R10/shared evaluation

R9 deliberately leaves:

1. creator-baseline estimator;
2. niche-baseline estimator;
3. minimum comparable sample;
4. outlier score formula;
5. outlier candidate threshold;
6. recurrence minimum;
7. independence rules for creators/accounts;
8. lifecycle window lengths;
9. rising/declining velocity threshold;
10. confidence formula;
11. freshness decay;
12. pattern/fingerprint canonical taxonomy;
13. typed similarity rule;
14. ambiguous cluster alias policy;
15. audio velocity threshold;
16. selected-media shortlist size;
17. multimodal quality floor by field;
18. Persian speech quality floor;
19. Persian on-screen-text quality floor;
20. mixed Persian/English quality floor;
21. timing estimator and minimum sample;
22. Trial Reel comparison/pass rule;
23. daily recommendation count budget;
24. weekly evidence horizon;
25. exact external provider/model/prompt/schema;
26. acceptable end-to-end cost/latency.

These are benchmark/configuration questions, not reasons to add architecture now.

---

# 29. What R9 proves versus what it does not

## R9 now defines

- multi-industry Trend/Content operating semantics;
- outlier vs recurrence vs trend;
- fingerprint structure and observed/inferred separation;
- audio semantics;
- lifecycle semantics;
- format roles;
- Trial Reel experiment semantics;
- customer-specific timing semantics;
- customer adaptation logic;
- daily Coach output;
- weekly Coach output;
- recommendation evidence requirements;
- measurement hierarchy;
- deterministic learning loop;
- AI vs deterministic responsibility;
- minimal AI-call strategy;
- failure/abstention behavior;
- OPEN_EVAL parameters.

## R9 does not prove

- one Scout is globally representative;
- any exact numeric trend threshold;
- production Scout reliability;
- production Persian discovery recall;
- production Persian multimodal quality;
- exact AI provider/model winner;
- exact customer booking/revenue attribution coverage;
- live Advanced writes;
- final Gate-B architecture.

Those remain outside R9.

---

# 30. Evidence register checked for R9

## 30.1 Current repository authority

- `HANDOFF_CURRENT.md` — latest Growth Coach worker override, 2026-12-10.
- `VITREUM_GROWTH_COACH_MECHANISM_AI_BOUNDARY_REFINEMENT_2026-12-10.md` — R8B.
- `VITREUM_GROWTH_COACH_SELF_MANAGED_FEASIBILITY_AUDIT_2026-12-10.md` — R8A.
- `VITREUM_GROWTH_COACH_VIRLO_DUE_DILIGENCE_2026-12-09.md` — R2 historical semantic/provider evidence.
- `VITREUM_GROWTH_COACH_REEL_UNDERSTANDING_TOOLS_2026-12-09.md` — R6 media semantics, read through R8B supersession.
- `VITREUM_GROWTH_COACH_COMPETITOR_PRODUCT_STUDY_2026-12-09.md` — R7 multi-industry/product patterns.
- `VITREUM_GROWTH_COACH_COMMUNITY_INTELLIGENCE_RESEARCH_2026-12-09.md` — R8 Community semantics.
- current `src/goose_video_studio/vitreum_community/*`.
- current `tests/unit/test_vitreum_community.py`.
- current root `pyproject.toml`.
- current `poc/instagram_connection/requirements.txt`.

## 30.2 Official Meta / Instagram evidence

Checked 2026-12-10:

- Trial Reels:
  https://about.fb.com/news/2024/12/trial-reels-try-content-non-followers-first-see-what-perfoms-best/
- 2025 expansion / creator trial analysis:
  https://about.fb.com/news/2025/06/inspiring-creativity-that-brings-people-together/
- Instagram Best Practices professional-dashboard hub:
  https://about.fb.com/news/2024/10/best-practices-education-hub-creators-instagram/
- Reels trends + total/average watch time:
  https://about.fb.com/news/2023/04/instagram-reels-trending-audio-and-gifts-updates/
- Reels retention / follower vs non-follower performance context:
  https://about.fb.com/news/2023/11/helping-creators-test-content-and-earn-rewards/
- 2026 originality/recommendation update:
  https://about.fb.com/news/2026/01/2026-ai-drives-performance/
- 2026 Instagram personalization / multiple ranking surfaces:
  https://about.fb.com/news/2026/12/introducing-reeltalk-jimmy-rees-asks-what-shapes-your-instagram-algorithms/
- Recommendations personalization:
  https://about.fb.com/news/2026/11/an-update-on-the-content-we-recommend-on-instagram-in-india/
- Original creator recommendation direction:
  https://about.fb.com/ltam/news/2024/05/ayudando-a-los-creadores-a-encontrar-nuevas-audiencias/

## 30.3 External empirical priors

Checked 2026-12-10:

- Metricool 2026 Instagram Study, 24.3M+ posts / 375K+ accounts:
  https://metricool.com/instagram-research-study/
- Metricool 2026 press summary:
  https://metricool.com/press-release-instagram-study-2026/
- Buffer 2026 Instagram timing study, 9.6M posts:
  https://buffer.com/resources/when-is-the-best-time-to-post-on-instagram/
- Socialinsider current Instagram performance benchmarks:
  https://www.socialinsider.io/blog/instagram-performance-report/

These are contextual priors, not authoritative customer-specific rules.

---

# 31. R9 acceptance map

| Shrimp verification criterion | R9 evidence |
|---|---|
| multi-industry Trend/Content workflow | Sections 1, 14, 15 |
| daily outputs | Section 16 |
| weekly outputs | Section 17 |
| evidence requirements | Sections 4 and 18 |
| trend/outlier semantics | Sections 5, 7, 8 |
| fingerprint semantics | Section 6 |
| audio semantics | Section 9 |
| Stories/Reels/carousels | Section 10 |
| Trial/Reel testing | Section 11 |
| timing | Section 12 |
| content adaptation | Sections 13–15 |
| measurement / learning | Sections 19–20 |
| AI vs deterministic classification | Section 24 |
| few components / few AI calls | Section 25 |
| no local AI | Sections 2 and 24–25 |
| no fallback acquisition | Section 2 |
| no separate OCR/STT/cut | Sections 2, 6 and 24 |
| no Coach vector/embedding stack | Sections 2, 7 and 25 |
| known vs OPEN_EVAL | Sections 2 and 28 |

---

# 32. Handoff to R10

R10 may now synthesize architecture using these R9 semantics, but must not reinterpret R9 as permission to add technology.

The R9 requirement on R10 is:

```text
preserve:
  one Scout acquisition path
  + canonical relational evidence/history
  + deterministic baselines/outliers/recurrence/lifecycle/timing/learning
  + one shared external multimodal capability for selected media
  + bounded customer reasoning
  + first-party outcomes
  + proposal/authorization separation

do not add:
  fallback acquisition mesh
  local AI
  specialist OCR/STT/cut stack
  Coach-private vector/RAG
  Coach-private provider/router platform
  duplicated authorization/execution infrastructure
```

R10 alone may produce the final owner-facing Coach architecture recommendation.

---

# 33. Final R9 decision

> **Growth Coach Trend/Content Intelligence can be domain-neutral at its core: use one Scout to collect public observations; compare content against explicit creator/customer/niche baselines; treat an outlier only as a candidate; use one shared multimodal capability to convert selected media into an auditable typed fingerprint; prove recurrence across independent evidence; calculate lifecycle/velocity/confidence deterministically; then adapt the reusable mechanism to the customer’s actual goal, assets, audience, local context and constraints. The daily product is a small evidence-backed content decision or NO_ACTION; the weekly product is a review of what changed, what worked, what should stop and what to test next. Numeric thresholds, exact fingerprint labels and model choice remain OPEN_EVAL. No new acquisition route, local AI, OCR/STT/cut service, vector stack or private Coach AI platform is justified by R9.**
