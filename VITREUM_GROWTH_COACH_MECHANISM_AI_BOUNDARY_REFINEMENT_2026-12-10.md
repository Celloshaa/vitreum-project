# Vitreum Growth Coach — R8B Minimal Mechanism and AI Boundary Refinement

Date: 2026-12-10
Branch: `task/p1-07-1-growth-coach`
Shrimp: `1ea093f3-4ae1-41fb-afc8-db584087501c`
Status: **owner-authority refinement before R9 — no product implementation**

---

# 1. Why this refinement exists

The owner clarified the engineering standard for Growth Coach:

1. **No local/self-hosted AI.**
2. A small separate Python service is acceptable when it is the lowest-complexity way to use a mature capability.
3. Do not rewrite a working service merely to make every process use the same language.
4. Prefer the smallest architecture that preserves product quality.
5. Do not introduce a specialist technology merely because a sub-problem has a specialist name.
6. In particular, do not create separate OCR, STT, shot-detection, vector, embedding, or similar pipelines when a modern external multimodal model plus ordinary deterministic code already satisfies the actual product requirement.
7. Do not aggressively delete useful concepts. Add complexity only when measured quality, reliability, cost, or scale requires it.

This document refines how R1-R8A should be interpreted. It does not erase the historical research.

---

# 2. Executive decision

## 2.1 The previous research was less overengineered than it sounded

R6 already selected:

> one external native-video multimodal call

and explicitly rejected separate production OCR, STT, cut-detection, local Whisper, GPU, MCP, and video-indexer services.

The terms "OCR", "transcript", and "shot detection" often appeared in R6 because they are **capabilities being evaluated**, not technologies selected for the product.

That distinction is now binding.

### Example

Required capability:

`read Persian/English text visible inside a Reel`

Default implementation:

`the same native-video multimodal AI call reads it`

Not default implementation:

`video -> frame extraction -> OCR service -> merge`

The second path is allowed only if a representative acceptance benchmark proves the first path cannot meet a product-critical quality floor.

---

## 2.2 Minimal Coach technology shape

The minimal credible Phase-1 shape is:

```text
Instagram public evidence
  -> one Scout acquisition path
  -> relational evidence/history
  -> deterministic filters/statistics/lifecycle
  -> external AI only where semantic understanding is actually needed
  -> deterministic policy/authorization/execution
  -> first-party outcomes
  -> deterministic learning/statistics
```

No local AI.

No dedicated OCR service.

No dedicated STT service.

No dedicated shot-detection service.

No Coach-specific vector database.

No Coach-specific embedding pipeline.

No music-fingerprinting provider by default.

No second media-understanding service.

No automatic acquisition fallback.

---

# 3. Browser/Python runtime decision

## 3.1 The current Browser shape is already acceptable

Current source/deployment proves that Advanced Browser is already packaged as a small Python loopback service:

`poc/instagram_connection/advanced_browser_bridge.py`

Development activation starts it separately and exposes it on loopback port 1811.

The .NET backend connects through:

`VITREUM_BROWSER_BRIDGE_BASE_URL=http://127.0.0.1:1811`

and a narrow internal HTTP contract.

Therefore the actual architecture is already:

```text
.NET product backend
       |
       | loopback HTTP
       v
small Python Browser bridge
       |
       v
Vitreum Browser / Chromium
```

This is not an unacceptable fragmented architecture.

It is a bounded internal service boundary around a browser-control capability.

---

## 3.2 No rewrite requirement

There is currently no product-quality reason to rewrite the Browser bridge in .NET.

A rewrite would:

- reproduce already-working CDP/browser lifecycle code;
- create migration risk;
- consume engineering time;
- not improve the user-facing capability by itself.

Owner decision:

> **Keep the small Browser Python service while it remains the simplest reliable implementation. Do not make language unification a Phase-1 requirement.**

Later integration/rewrite is only justified if measured operations, packaging, performance, maintenance, or deployment evidence shows a real problem.

---

## 3.3 Scout follows the same principle

`instagrapi` is a mature Python library and the selected single acquisition path.

The simplest integration remains:

```text
.NET backend
  -> bounded Scout job/internal contract
  -> small Python Scout worker/service
  -> instagrapi
  -> normalized evidence back to product storage
```

This adds one small process, not a second product architecture.

Do not rewrite Instagram private-mobile acquisition in .NET merely for language consistency.

---

# 4. Strong current evidence for one multimodal media path

Current official Gemini API documentation is useful as capability evidence even though the final AI provider/model remains OPEN under P1-03.3.

It currently documents that Gemini video understanding:

- accepts video directly;
- processes both audio and visual streams;
- can describe/extract information from video;
- can refer to timestamps;
- supports short inline video and uploaded files;
- in static mode includes frames and audio by default;
- exposes a timestamped transcript content layer;
- supports custom FPS;
- supports media-resolution controls;
- explicitly notes that higher media resolution improves ability to read fine text.

Current official audio-understanding documentation also lists:

- transcription;
- translation;
- speaker diarization;
- segment analysis with timestamps.

Current structured-output documentation supports JSON Schema-constrained output.

Capability evidence:

- https://aistudio.google.com/docs/video-understanding
- https://aistudio.google.com/docs/audio
- https://aistudio.google.com/docs/structured-output
- https://aistudio.google.com/docs/image-understanding

Conclusion:

> A current external native-video multimodal API can already cover the actual Coach media requirements in one inference path. A separate OCR/STT/video-indexing chain is not justified by missing modality support.

This is a capability conclusion, not a freeze of Gemini or any specific model.

---

# 5. Why "OCR" should not become a technology in Coach

## 5.1 Product need

Coach needs to know:

- visible hook text;
- captions burned into the video;
- labels;
- prices/offers where relevant;
- CTA text;
- before/after labels;
- Persian/English mixed overlays.

That is **visual text understanding**.

It is not inherently a requirement for a separate OCR engine.

---

## 5.2 Default path

```text
Reel
  -> native-video multimodal AI
  -> observed_on_screen_text[]
  -> timestamps / uncertainty
```

The AI should return unknown/uncertain when text is unreadable.

---

## 5.3 When a separate OCR technology would become justified

Only if a representative evaluation shows a product-critical failure such as:

- small Persian text repeatedly missed;
- exact price/number extraction is insufficient;
- low-resolution overlays are materially important;
- the failure rate changes Coach recommendations enough to matter.

Even then, the first optimization should be:

- better provider/model;
- higher media resolution;
- better prompt/schema;
- better selected frame/FPS settings;

before adding a second service.

---

# 6. Why separate STT is not default

## 6.1 Product need

Coach usually needs:

- what the creator says;
- the spoken hook;
- promise/claim;
- CTA;
- narrative beats;
- rough timestamps.

It does not need legal-grade verbatim transcription of hours of speech.

---

## 6.2 Default path

```text
short Reel
  -> same native-video multimodal AI
  -> transcript/spoken_hook/CTA/scenario
```

No separate Whisper/transcription service.

---

## 6.3 When specialist STT becomes justified

Only if measured Reel evaluation proves:

- Persian speech accuracy is materially below the product requirement;
- noisy salon/restaurant/street audio causes systematic errors;
- exact transcript wording is itself a product-critical output.

Until then, specialist STT is unnecessary complexity.

---

# 7. Why separate shot/cut detection is not default

## 7.1 Product need

Growth Coach needs:

- fast vs slow pacing;
- approximate shot count;
- reveal structure;
- before/after rhythm;
- transitions that matter to the content pattern;
- edit grammar.

It does not need frame-perfect NLE edit decision lists.

---

## 7.2 Default path

The same video-understanding call returns approximate temporal structure.

Deterministic code can then calculate:

- approximate shot count;
- average shot duration;
- cut density;
- hook duration;
- beat count.

---

## 7.3 Escalation gate

A specialist cut detector is justified only if frame-level accuracy becomes product-critical and the selected AI path fails an eval.

Current Coach requirements do not justify it.

---

# 8. Why no Coach-specific vector DB or embeddings are required in Phase 1

At <=5 customers, the important Coach data is structured:

- customer/business truth;
- account IDs;
- media IDs;
- creator IDs;
- language;
- geo;
- topics;
- typed media fingerprint;
- timestamps;
- lifecycle;
- relationship state;
- outcomes.

These fit normal relational/PostgreSQL storage and indexed JSON/columns.

Semantic interpretation can happen on **small filtered candidate sets** through the same external AI capability.

Therefore Phase 1 does not require:

```text
all data
  -> embedding service
  -> vector database
  -> retrieval framework
```

A vector/embedding layer becomes justified only if measured scale/latency/cost proves direct relational filtering + bounded AI semantic classification is insufficient.

This Coach-specific decision does not override P1-03.3's global statement that shared AI/Knowledge vector topology remains OPEN.

---

# 9. Correct interpretation of "AI Runtime"

"Central AI Runtime" must not be interpreted as a large new platform.

For Coach, the minimum responsibility is simply a shared internal adapter that owns:

- purchased external AI credentials;
- task name;
- selected provider/model after authority is finalized;
- request/response validation;
- cost/latency telemetry;
- evidence IDs;
- retry policy for the same selected path;
- model/prompt/schema version.

It does **not** require:

- model hosting;
- GPU;
- local inference;
- multi-provider router;
- automatic fallback;
- vector store;
- agent framework;
- MCP layer.

A small typed service/module is enough for Phase 1.

---

# 10. Responsibility labels

This refinement uses five labels:

### PLATFORM_SOURCE

Data comes from Instagram/Zernio/customer input. AI must not invent it.

### DETERMINISTIC

Ordinary code/statistics/policy owns the result.

### AI_REQUIRED

Quality depends on interpreting unstructured language/media or creating a contextual recommendation.

### AI_OPTIONAL

AI can reduce manual work or improve phrasing but the mechanism does not depend on it.

### OPEN_EVAL

The capability shape is known but exact provider/model/threshold/formula requires representative evaluation.

---

# 11. End-to-end Coach responsibility map

| Stage | Owner | AI? | Phase-1 mechanism |
|---|---|---|---|
| Customer/business truth | PLATFORM_SOURCE | no | owner/customer/connected systems |
| Basic business fields | DETERMINISTIC | no | typed fields |
| Free-text onboarding normalization | AI_OPTIONAL | optional | same external text AI if useful |
| Niche seed set | PLATFORM_SOURCE + DETERMINISTIC | no by default | owner facts + typed mappings |
| Search-query expansion | AI_OPTIONAL | optional | only if explicit seeds are insufficient |
| Public Instagram acquisition | PLATFORM_SOURCE | no | one Scout / instagrapi |
| Own-account truth | PLATFORM_SOURCE | no | official/Zernio plane |
| Normalize IDs/metadata | DETERMINISTIC | no | code |
| Dedupe | DETERMINISTIC | no | platform IDs / canonical keys |
| Provenance | DETERMINISTIC | no | source/method/time/version |
| Hard eligibility | DETERMINISTIC | no | geo/language/exclusion/safety rules |
| Coarse relevance filter | DETERMINISTIC | no | typed metadata / obvious rules |
| Ambiguous semantic account relevance | AI_REQUIRED selectively | yes on shortlist | batch profile/bio/recent-content interpretation |
| Creator baseline | DETERMINISTIC | no | robust statistics |
| Outlier multiple/percentile | DETERMINISTIC | no | code |
| Cheap media prefilter | DETERMINISTIC | no | metadata/outlier/recency |
| Reel visual/spoken understanding | AI_REQUIRED | yes | one native-video multimodal call |
| Visible text | AI_REQUIRED within same media call | yes | no separate OCR |
| Speech/transcript | AI_REQUIRED within same media call | yes | no separate STT |
| Hook | AI_REQUIRED within same media call | yes | multimodal |
| Scenario/template | AI_REQUIRED within same media call | yes | multimodal |
| Visual grammar | AI_REQUIRED within same media call | yes | multimodal |
| Approximate pacing/edit structure | AI_REQUIRED + DETERMINISTIC derived metrics | yes | same media call + code |
| Audio role | AI_REQUIRED within same media call | yes | same call |
| Exact audio identity | PLATFORM_SOURCE | no | Instagram metadata |
| Audio observation history | DETERMINISTIC | no | own observed corpus |
| Audio velocity | DETERMINISTIC | no | time-series code |
| Typed creative fingerprint | AI_REQUIRED | yes | returned by same media call |
| Fingerprint schema validation | DETERMINISTIC | no | code |
| Pattern recurrence | DETERMINISTIC | no | grouping/counting typed fingerprints |
| Cluster alias/semantic ambiguity | AI_OPTIONAL | optional | same external AI only if needed |
| Trend velocity | DETERMINISTIC | no | current vs previous windows |
| Trend lifecycle | DETERMINISTIC | no | evidence thresholds/state machine |
| Trend confidence | DETERMINISTIC | no | evidence/sample rules |
| Customer applicability | AI_REQUIRED | yes | interpret pattern against customer facts/assets/goals |
| Reel/content adaptation | AI_REQUIRED | yes | creative strategy synthesis |
| CTA adaptation | AI_REQUIRED | yes | customer/context-aware copy |
| Exact posting time estimate | DETERMINISTIC | no | customer first-party + outcomes |
| Generic timing prior | PLATFORM_SOURCE / prior | no | optional weak prior |
| Content calendar ordering | DETERMINISTIC first | no | priority/capacity/deadline |
| Final content prescription | AI_REQUIRED | yes | evidence bundle -> actionable brief |
| Community candidate discovery | PLATFORM_SOURCE | no | Scout + official first-party |
| Community hard eligibility | DETERMINISTIC | no | exclusions/geo/safety |
| Community durable relevance | DETERMINISTIC + selective AI | sometimes | obvious facts first; semantic ambiguity via AI |
| Fresh opportunity detection | DETERMINISTIC | no | recency/event/relationship state |
| Relationship state | DETERMINISTIC | no | state machine |
| Cooldown/saturation | DETERMINISTIC | no | state/time/outcome rules |
| Action eligibility | DETERMINISTIC | no | policy/capability/authorization |
| Action priority | DETERMINISTIC first | no | evidence/relevance/urgency/capacity |
| Natural-language comment/DM draft | AI_REQUIRED for quality | yes | one text reasoning/draft call when needed |
| Approval/authorization | DETERMINISTIC/HUMAN | no | AI never authorizes |
| Route selection | DETERMINISTIC | no | official vs Advanced capability |
| Browser/session lifecycle | DETERMINISTIC | no | existing Browser service |
| Like/follow/comment execution | DETERMINISTIC + PLATFORM | no | actuator/platform call |
| Read-back/audit | DETERMINISTIC | no | execution receipt/state |
| Instagram outcome capture | PLATFORM_SOURCE | no | events/analytics |
| Booking/revenue outcome | PLATFORM_SOURCE | no | manual/CRM/booking/commerce input |
| Attribution join | DETERMINISTIC | no | IDs/time/experiment relation |
| Timing learning | DETERMINISTIC | no | grouped outcome statistics |
| Tactic learning | DETERMINISTIC first | no | success rates by context |
| Narrative "what we learned" | AI_OPTIONAL | optional | summarize deterministic evidence |
| Daily Coach brief | AI_REQUIRED for high-quality synthesis | yes | one evidence-grounded strategy call |
| Weekly Coach review | AI_REQUIRED for synthesis, DETERMINISTIC for metrics | yes | metrics + strategy call |

---

# 12. Minimal AI task surface

The Coach does not need one AI service per feature.

A minimum useful task surface is:

## 12.1 `MEDIA_UNDERSTANDING`

Input:

- one selected Reel/video;
- platform metadata;
- customer-independent extraction schema.

Output:

- transcript/spoken content;
- visible text;
- hook;
- scenario;
- visual grammar;
- approximate temporal/edit structure;
- audio role;
- CTA;
- uncertainty;
- typed fingerprint.

This one task replaces the need for separate:

- OCR;
- STT;
- shot detector;
- visual classifier;
- audio semantic analyzer.

---

## 12.2 `COACH_REASONING`

Input:

- structured customer/business truth;
- filtered evidence;
- typed trends;
- first-party outcomes;
- Community opportunities;
- constraints/capacity.

Output:

- which evidence matters;
- customer applicability;
- adaptation;
- content prescription;
- Community semantic relevance where needed;
- daily/weekly prioritization;
- explanation;
- experiment proposal.

This can also classify small ambiguous account shortlists in a batch.

It should **not** calculate source metrics or authorize actions.

---

## 12.3 `ACTION_DRAFT` — on demand

Only when natural-language copy is actually needed:

- comment;
- warm DM;
- collaboration outreach;
- UGC permission request;
- CTA/caption copy.

This can use the same provider/model family as `COACH_REASONING`.

It is a separate call timing, not a separate technology stack.

Reason to keep it on demand:

- do not generate copy for actions that will never be approved/executed;
- allow latest post/context to be included;
- reduce wasted AI cost.

---

# 13. Can one external AI provider cover all Coach AI work?

## Architecture preference

Yes, if a provider passes the required evaluations.

The Phase-1 preference is:

> **one purchased external multimodal AI provider, as few model SKUs as practical, direct API through a thin typed adapter.**

The provider must support the product requirements, especially:

- short native-video understanding;
- audio + visual semantics;
- readable on-screen text;
- multilingual/Persian quality;
- structured output;
- text reasoning/drafting;
- acceptable cost/latency.

If one provider satisfies these, adding another AI provider has no default justification.

Exact provider/model remains OPEN until P1-03.3/procurement/evaluation.

---

# 14. What AI must never own

AI is not the source of truth for:

- Instagram view/like/comment/share counts;
- creator/account IDs;
- timestamps;
- audio IDs;
- follower counts;
- own-account analytics;
- first-party events;
- booking/revenue facts;
- trend recurrence counts;
- trend velocity;
- lifecycle state;
- rate limits;
- cooldown;
- action authorization;
- account identity;
- execution route;
- whether an action actually succeeded.

AI may interpret evidence.

It must not fabricate platform facts or replace deterministic control.

---

# 15. Trend mechanism — what is already known

The core mechanism is **not missing**.

Known architecture:

```text
Scout observations
  -> normalize/dedupe
  -> creator-relative performance
  -> select candidates
  -> one multimodal fingerprint
  -> repeated typed pattern across independent creators
  -> recurrence + recency + velocity
  -> lifecycle
  -> customer applicability
  -> prescription
  -> outcome
  -> learning
```

The mechanism is sufficiently known to implement after the remaining semantic work.

R9 is not searching for a completely different algorithm.

R9 should refine:

- which content surfaces matter by industry;
- exact evidence semantics;
- fingerprint taxonomy;
- recurrence semantics;
- lifecycle evidence windows;
- daily/weekly Coach output;
- adaptation and testing logic.

---

# 16. Trend mechanism — what remains OPEN_EVAL

The following are parameters/evaluation questions, not missing architecture:

- how many observations are enough for a lifecycle state;
- observation window lengths;
- creator-relative metric combination;
- whether views or engagement has priority in each context;
- how to treat unavailable metrics;
- audio velocity thresholds;
- pattern similarity/canonical taxonomy;
- exact freshness decay;
- Persian/local discovery recall;
- ideal number of candidates sent to AI;
- model/provider/prompt/schema;
- acceptable media-analysis error floor.

Do not freeze arbitrary numeric constants before data exists.

---

# 17. Community mechanism — what is already known

Known structure:

```text
candidate
  -> hard eligibility
  -> durable target relevance
  -> fresh opportunity
  -> relationship/cooldown state
  -> action eligibility
  -> priority
  -> NO_ACTION or proposal
  -> authorization
  -> execution
  -> outcome
  -> learning
```

This is not a missing algorithm.

The complexity is primarily:

- good evidence;
- correct state;
- calibrated relevance;
- safe execution.

---

# 18. Community mechanism — where AI is actually useful

AI is useful for:

- interpreting ambiguous profile/business semantics;
- interpreting recent post context;
- recognizing collaboration opportunity meaning;
- writing a natural contextual comment/DM;
- explaining why a target/action fits the customer.

AI is not needed for:

- eligibility;
- recent/not recent;
- relationship state;
- cooldown;
- repeated-contact saturation;
- authorization;
- routing;
- execution;
- outcome capture.

---

# 19. Content prescription — where AI is genuinely necessary

A useful Coach must do more than rank numbers.

Example:

```text
Pattern:
before/after reveal + short negative-command hook + proof close

Customer:
Shiraz PMU artist
goal:
consultation bookings
available assets:
healed-results photos + procedure clips
```

Turning this into:

- exact Reel idea;
- opening;
- shot sequence;
- customer-specific scenario;
- CTA;
- experiment;

is semantic/creative adaptation.

That is a legitimate AI job.

Trying to implement it with hundreds of rules would be more complex and lower quality than one evidence-grounded model call.

---

# 20. Daily Coach output — minimal mechanism

Deterministic system prepares:

```text
objective
evidence bundle
trend candidates
community opportunities
customer constraints
recent outcomes
capacity
```

Then one `COACH_REASONING` call can produce:

```text
what to create
why
which evidence supports it
exact adaptation
CTA
what to test
success metric
which Community actions matter
what to learn next
```

After that:

- validation is deterministic;
- authorization is deterministic/human;
- execution is deterministic;
- outcome learning is deterministic.

This is a clean AI boundary.

---

# 21. Learning — avoid an unnecessary ML system

"Coach learns tomorrow" does not mean Vitreum needs to train a model.

Phase 1 learning can be:

- persist what was recommended;
- persist what was executed;
- persist observed outcomes;
- compare by context;
- update empirical estimates;
- feed those estimates back into the next evidence bundle.

Examples:

- median outcome by format;
- reply rate by Community action/context;
- content result by time bucket;
- CTA result by objective;
- trend adaptation result by lifecycle stage.

This is ordinary data/statistics.

No online model training.

No reinforcement-learning infrastructure.

No local fine-tuning.

No contextual bandit until simple evidence proves inadequate.

AI can summarize the learned facts but does not own the learning state.

---

# 22. Retrieval — avoid premature RAG complexity

At Phase-1 customer scale, Coach context can be assembled directly from canonical storage:

- customer/business truth;
- latest plans;
- recent content outcomes;
- current trends;
- Community relationship state;
- recent first-party events.

A bounded SQL/query layer can assemble the evidence bundle.

Coach does not need its own RAG stack merely to retrieve a small customer's current facts.

If the shared Knowledge system later provides retrieval, Coach may consume it through the shared authority.

Do not build a second Coach-only retrieval/vector layer.

---

# 23. Where the previous wording sounded more complex than the selected design

## 23.1 OCR

**Capability name, not selected service.**

Default: same multimodal media call.

---

## 23.2 STT/transcription

**Capability name, not selected service.**

Default: same multimodal media call.

---

## 23.3 Shot detection

Specialist tools were researched as alternatives.

Default: same media call + deterministic derived metrics.

---

## 23.4 Vector DB / embeddings

Mentioned in broader AI/Knowledge architecture discussions.

Not required for Phase-1 Coach.

---

## 23.5 AI Runtime

Should not be read as a large platform.

Minimum: thin purchased-API adapter + typed tasks + telemetry.

---

## 23.6 Python runtime

Not automatically architectural debt.

A small internal service around a Python-only/mature library is acceptable when the boundary is narrow and deployment is already supported.

---

# 24. What should remain separate services/processes

The goal is not "one process at any cost."

Good small boundaries include:

### Browser bridge

Already justified by browser/CDP lifecycle.

### Scout worker

Justified because instagrapi is Python and public acquisition is an isolated job.

These should communicate with the canonical backend through narrow internal contracts.

The product/backend remains the source of canonical state.

This is simpler than rewriting stable ecosystem-specific components.

---

# 25. What should NOT become separate services

Do not create separate Phase-1 services for:

- OCR;
- speech transcription;
- shot detection;
- embeddings;
- vector retrieval;
- trend scoring;
- audio velocity;
- timing optimizer;
- relationship-state engine;
- action policy;
- outcome learner.

The deterministic pieces can live as ordinary product modules/jobs.

The semantic pieces use the shared external AI adapter.

---

# 26. Quality-preserving simplicity rule

Before adding a new technology/component, require all of:

1. a current product-critical requirement;
2. measured failure of the existing simpler path;
3. evidence that configuration/model/prompt/data quality cannot fix it sufficiently;
4. evidence the new component materially closes the gap;
5. operational cost/maintenance is acceptable;
6. no simpler provider/model replacement gives the same quality improvement.

Without those six conditions, keep the simpler path.

---

# 27. What "optimal" can honestly mean

It is impossible to prove that no better technology will ever exist.

The defensible Phase-1 claim is narrower:

> **Given the current product requirements, <=5-customer scale, current Vitreum infrastructure, current external multimodal API capabilities, and the owner's simplicity requirement, we found no simpler architecture with equivalent functional coverage than one Scout acquisition path + relational evidence/history + deterministic intelligence/control + one external multimodal AI capability for semantic/creative work.**

Specialist pipelines can improve narrow metrics, but currently add components without evidence that those narrow improvements change Coach product quality.

That is the standard R9/R10 must use.

---

# 28. Current mechanism certainty map

## DECIDED / sufficiently known

- no local AI;
- one disposable general Scout;
- one instagrapi acquisition path;
- Browser is separate from Scout;
- small Python internal services are acceptable;
- canonical state remains in main product storage;
- provider-origin facts are deterministic;
- creator-relative outlier logic is deterministic;
- repeated independent pattern != one viral example;
- trend lifecycle requires history;
- observed audio history is deterministic;
- one multimodal call is the default selected-media understanding shape;
- no separate OCR/STT/cut pipeline by default;
- Community = eligibility -> relevance -> opportunity -> action feasibility;
- NO_ACTION is first class;
- AI proposes/interprets/drafts;
- deterministic policy/human authorizes;
- deterministic code executes;
- outcomes are persisted;
- Phase-1 learning is data/statistics, not model training.

---

## OPEN but bounded

- external AI provider/model;
- AI request schema/prompt after evaluation;
- exact Trend fingerprint taxonomy;
- exact lifecycle windows/thresholds;
- exact outlier metric policy by context;
- exact Community relevance weighting;
- exact shortlist size;
- exact timing estimation formula;
- exact Zernio v2 operation/event map after P1-04.4B/C;
- exact Advanced actuator after P1-02.14A;
- exact business-outcome connectors.

---

## MUST BENCHMARK

- Persian speech in Reels;
- Persian on-screen text;
- mixed Persian/English;
- fast-cut video;
- local/Shiraz discovery;
- non-beauty verticals;
- candidate relevance precision;
- trend false-positive rate;
- Community opportunity quality;
- end-to-end cost/latency.

---

# 29. R9 constraints

R9 must not:

- introduce a new acquisition transport;
- introduce fallback acquisition;
- introduce separate OCR/STT/cut services;
- introduce a Coach vector DB/embedding stack without measured need;
- introduce local AI;
- treat a specialist technology as required merely because it can improve one narrow metric;
- treat AI as owner of metrics/lifecycle/authorization.

R9 must:

- refine product semantics;
- define evidence requirements;
- define deterministic calculations/state transitions;
- identify where one shared AI call is needed for semantics;
- distinguish AI output from source facts;
- leave exact provider/model to shared AI authority;
- optimize for few calls and few components.

---

# 30. R10 constraints

R10 is the final architecture synthesis and must apply this simplicity gate.

The final recommended architecture should prefer:

- one public acquisition method;
- one official first-party plane;
- one external multimodal AI provider if evaluation allows;
- minimal model SKUs;
- relational canonical storage;
- deterministic computation/control;
- existing small Browser service;
- small Scout Python service;
- no unnecessary specialist services.

R10 must not recreate an automatic fallback plan that the owner already rejected.

It may document:

- failure behavior;
- repair path;
- provider replacement/migration criteria;

but not prebuild parallel active paths.

---

# 31. Final refined Coach mechanism

```text
CUSTOMER / BUSINESS TRUTH
        |
        v
NICHE + GOALS + CONSTRAINTS
        |
        +------------------------------------------+
        |                                          |
        v                                          v
ONE SCOUT PATH                               OFFICIAL FIRST-PARTY
instagrapi                                  Zernio / platform truth
        |                                          |
        v                                          v
PUBLIC OBSERVATIONS                         CUSTOMER OUTCOMES
        |                                          |
        +--------------------+---------------------+
                             |
                             v
                  RELATIONAL EVIDENCE STORE
                             |
                    deterministic filters
                    baselines / outliers
                             |
                             v
                    SELECTED MEDIA ONLY
                             |
                             v
                 ONE MULTIMODAL AI CALL
                 MEDIA_UNDERSTANDING
                             |
                             v
                    typed fingerprints
                             |
                    deterministic recurrence
                    velocity / lifecycle
                             |
             +---------------+----------------+
             |                                |
             v                                v
       TREND EVIDENCE                  COMMUNITY EVIDENCE
             |                                |
             +---------------+----------------+
                             |
                             v
                  COACH_REASONING CALL
                  customer-specific synthesis
                             |
                             v
                       PROPOSALS
                             |
                   deterministic policy
                    / human approval
                             |
             +---------------+----------------+
             |                                |
             v                                v
        OFFICIAL ACTION                  ADVANCED ACTION
                                           when qualified
             |                                |
             +---------------+----------------+
                             |
                             v
                          OUTCOME
                             |
                   deterministic learning
                             |
                             v
                       NEXT CYCLE
```

Optional `ACTION_DRAFT` happens only when natural-language copy is needed.

---

# 32. Final answer to the owner's core questions

## Is the Browser as a small separate Python service practical?

**Yes. It is already implemented and packaged in essentially that shape. Do not rewrite it merely for stack uniformity.**

## Is a small Python Scout service practical?

**Yes. It is the simplest way to use instagrapi from the modern .NET product without rewriting the acquisition technology.**

## Did Coach actually require separate OCR?

**No. R6 researched OCR as a capability/alternative but selected one native-video multimodal path. Separate OCR is now explicitly non-default.**

## Separate STT?

**No by default.**

## Separate shot detector?

**No by default.**

## Vector DB / embeddings?

**No Coach-specific requirement in Phase 1.**

## Local AI?

**No. Explicitly excluded.**

## Where is AI genuinely needed?

Primarily:

1. understanding selected unstructured media;
2. interpreting ambiguous semantic relevance on small shortlists;
3. adapting evidence into customer-specific content/community strategy;
4. writing natural contextual copy.

## Where is AI not needed?

Metrics, identity, provenance, dedupe, baselines, outliers, recurrence, velocity, lifecycle, audio history, timing statistics, relationship state, cooldown, policy, authorization, execution, measurement, attribution joins, and Phase-1 learning.

## Is the real mechanism still undiscovered?

**No. The high-level operating mechanism is sufficiently known.**

What remains is:

- R9 semantic refinement;
- numeric thresholds/windows learned from data;
- provider/model evaluation;
- Persian/local quality benchmarks;
- completion of Zernio/Advanced execution prerequisites.

Those are bounded implementation/evaluation decisions, not a missing core mechanism.
