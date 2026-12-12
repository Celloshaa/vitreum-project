# Vitreum Growth Coach — R2 Exhaustive Virlo Due Diligence

Date researched: 2026-12-09 to 2026-12-10  
Branch: `task/p1-07-1-growth-coach`  
Shrimp task: `5306b438-b0a6-49df-927f-88b22b1d4486`  
Artifact status: **research / due diligence only**  
Purchase status: **no purchase made**  
Live paid API status: **not exercised because fresh accounts receive 0 API credits and API-key generation is purchase-gated**

---

## 1. Question this document answers

Virlo is one of the few 2026 products that visibly combines:

- short-form video trend discovery;
- content-research agents;
- creator and video outlier analysis;
- sound and hook intelligence;
- tracked creator/video time series;
- raw TikTok / YouTube Shorts / Instagram Reels reads;
- an API;
- MCP tooling;
- scheduled research;
- Content Trends and Topic Trends;
- audience / creator intelligence;
- webhooks and data export.

This task asks whether Virlo could be a low-risk, low-infrastructure data/intelligence dependency for Vitreum Growth Coach at startup scale, especially at **five or fewer customers**, and what Vitreum would need to reproduce if it did not depend on Virlo.

The task is not to advocate for or against Virlo. The task is to establish exact current capability, cost, protocol, tested behavior, missing evidence and self-build equivalence.

---

## 2. Evidence labels used throughout

Every consequential claim in this document is classified as one of:

### `BROWSER-TESTED`

Observed directly in Developer Browser during this task against current Virlo surfaces.

Examples:

- free account receives zero developer API credits;
- API-key creation is disabled at zero credits;
- minimum top-up shown is $10;
- public playground fetches recorded sample JSON instead of calling the live API;
- current public playground shows 129 selectable endpoint examples;
- current OpenAPI exposes 171 operations across 155 paths.

### `OPENAPI-PROVEN`

Read from the live official OpenAPI document:

https://api.virlo.ai/openapi.json

### `DOC-PROVEN`

Read from current official Virlo developer/product/legal documentation.

### `PLAYGROUND-SAMPLE`

Observed from the public playground, which replays recorded JSON rather than issuing a live paid API request.

### `PLANNING-ESTIMATE`

Calculated by Vitreum from documented prices and assumed schedule. These are not invoices and are not vendor promises.

### `UNKNOWN`

A point not proven by the accessible product/docs and therefore not safe to assume.

This separation is important. Virlo's public playground is useful for schemas and examples, but it is **not a live free API trial**.

---

## 3. Executive conclusion

### Short answer

Virlo is currently a **credible managed intelligence/data option** for Growth Coach, particularly for:

- cross-platform short-form trend coverage;
- creator-relative outlier analysis;
- Content Research Agent collection;
- Content Trends;
- Topic Trends;
- trending / breakout sounds;
- hooks;
- creator and video tracking;
- raw public-platform reads;
- a broad API + MCP surface.

It is **not** a drop-in source of product truth for Vitreum, and it does **not** eliminate the need for Vitreum-owned normalization, provenance, customer relevance, first-party Instagram outcomes, local/Persian validation, or learning loops.

For a startup with <=5 customers, the raw dollar cost can be modest if usage is disciplined. The bigger risks are:

1. semantic dependence on vendor-defined metrics;
2. variable provider coverage by platform and geography;
3. insufficient evidence for Persian/Iran-local recall;
4. vendor API/feature evolution;
5. some expensive deep/intelligence jobs when used frequently;
6. legal restriction against simply republishing/reselling Virlo's own analytics as a substitute service;
7. no zero-cost live developer API trial on a fresh account.

### R2 recommendation

Do **not** make Virlo the only Growth Coach acquisition plane.

The strongest architecture if Virlo is later selected is:

```
Virlo managed intelligence
    +
Vitreum Scout / self-managed public acquisition
    +
Zernio / official own-account outcomes
    ↓
Vitreum normalized evidence layer
    ↓
Vitreum trend/outlier semantics
    ↓
customer-specific Coach reasoning
```

Virlo is strongest as:

- a managed enrichment / benchmark source;
- a cross-platform trend sensor;
- a source for surfaces expensive to build early, such as trend curation, sounds, hook corpus, creator deep dive and tracking.

R5 should decide whether this incremental value justifies an external provider after comparing against the self-managed path documented in R3/R4.

---

## 4. What was actually tested in this task

### 4.1 Free account creation

Status: `BROWSER-TESTED`

A new Virlo account was authenticated through Google OAuth.

Observed OAuth scope was limited to ordinary sign-in identity:

- name/profile picture;
- email.

No billing authorization was requested during OAuth.

No subscription or paid trial was started.

### 4.2 Main-app onboarding

Status: `BROWSER-TESTED`

The onboarding page described a Content Research Agent that:

- scouts TikTok, YouTube and Instagram;
- scores videos for virality;
- keeps collecting on a schedule.

The current onboarding wording describes virality as performance relative to audience size rather than raw views.

This is vendor product language, not a guarantee that every Virlo endpoint uses exactly the same comparator.

### 4.3 Developer team and credit state

Status: `BROWSER-TESTED`

Fresh account behavior:

- exactly one developer team was created;
- developer credit balance = 0;
- spendable team credits = 0;
- shared credits = 0;
- total spendable credits = 0;
- usage count = 0.

### 4.4 API-key page

Status: `BROWSER-TESTED`

At zero credits:

- API key generation is disabled;
- the page explicitly states credits are required;
- the team has a limit of 10 API keys;
- keys belong to the team;
- usage is deducted from shared team credits;
- full key is shown only at creation, then masked.

No key was created.

### 4.5 Billing page

Status: `BROWSER-TESTED`

Observed:

- 1 credit = $0.01;
- balance = 0 credits;
- minimum custom top-up = $10;
- quick purchase choices include $10, $25, $50, $100, $250, $500;
- newly purchased credits last three months;
- Starter is advertised in the developer billing surface as $49/month with $60 of monthly credits plus main-app features;
- plan credits end if the plan is cancelled.

No purchase was made.

### 4.6 Why no real team-key API call was made

Status: `BROWSER-TESTED`

A real team API key cannot be generated on the fresh zero-credit account.

The cheapest visible path to enable it is a $10 top-up.

The task explicitly prohibits purchasing without owner approval.

Therefore:

> No paid live Virlo API response is claimed anywhere in this document.

This is a legitimate test result, not a missing step.

### 4.7 Public API playground behavior

Status: `BROWSER-TESTED`

The public playground says:

- free;
- no API key needed;
- sample replies recorded from the real API.

The default example was:

`GET /v1/videos/digest`

The UI displayed the endpoint's normal paid price: 25 credits.

When **Send request** was clicked, the browser did **not** call `api.virlo.ai/v1/videos/digest`.

It fetched:

`/playground-samples/get-v1-videos-digest.json`

Therefore the public playground is a **recorded sample replay surface**, not a free live API execution surface.

Classification:

`PLAYGROUND-SAMPLE`

This distinction must be preserved in future evaluations.

---

## 5. Current API size

Status: `OPENAPI-PROVEN` + `BROWSER-TESTED`

Official live OpenAPI on 2026-12-10:

- **155 paths**
- **171 HTTP operations**

The public playground currently displays:

- **129 selectable endpoint examples**

These numbers are not contradictory.

The OpenAPI includes:

- active routes;
- management routes;
- aliases;
- deprecated compatibility routes;
- routes not surfaced as a normal public playground choice.

Do not use a single endpoint-count number as a stable architectural assumption.

---

## 6. Current API topology

The current OpenAPI tag counts observed directly were:

| Tag | Operations |
|---|---:|
| Health | 1 |
| Hashtags | 2 |
| Videos | 1 |
| Topic Trends | 4 |
| Deprecated Trends | 4 |
| YouTube | 2 |
| TikTok | 2 |
| Instagram | 2 |
| Deprecated Orbit | 12 |
| Deprecated Comet | 18 |
| Content Research Agents | 29 |
| Satellite / deep lookups | 22 |
| Tracking | 24 |
| Account | 3 |
| Webhooks | 9 |
| Sounds | 10 |
| Audience | 1 |
| Hooks | 6 |
| Content Trends | 2 |
| Raw Meta Ads | 5 |
| Raw public platform reads | 7 |
| Search | 2 |
| Places | 2 |
| Feedback | 1 |

Status: `OPENAPI-PROVEN`

Important:

- Orbit and Comet are retained but marked deprecated.
- Content Research Agents are the replacement family.
- Old Trend routes are retained but Topic Trends is the replacement.

---

## 7. Authentication and protocol

### Base API

Status: `DOC-PROVEN`

Base:

`https://api.virlo.ai/v1`

Primary API requests use a Virlo API key / bearer credential according to current docs.

### JSON

Normal API payloads are JSON.

### Response envelope

Most documented responses use a data envelope or documented typed object.

Do not assume webhooks follow the same envelope.

### Cost telemetry

Status: `DOC-PROVEN`

Virlo documents response cost headers including:

- `X-Credits-Used`
- `X-Cost`

Vitreum should log these on every call if Virlo is integrated.

### Slow jobs

Status: `DOC-PROVEN`

Deep lookups and analysis can be asynchronous.

Docs instruct clients to:

- start job;
- read job/status ID;
- poll status;
- respect retry hints;
- avoid aggressive polling.

A conservative adapter should have:

```
submit()
poll_after
poll()
terminal success | terminal failure
```

rather than hiding asynchronous jobs behind long synchronous HTTP timeouts.

---

## 8. Billing model

### Credit denomination

`1 credit = $0.01`

Status: `BROWSER-TESTED`

### PAYG

PAYG credit top-ups are available without requiring a subscription.

Minimum observed top-up:

`$10 = 1,000 credits`

Status: `BROWSER-TESTED`

### Credit expiry

New purchased credits last three months.

Status: `BROWSER-TESTED` and `DOC-PROVEN`

### Subscription plans

Current official pricing observed/researched in this R2 investigation:

| Plan | Monthly | Included API/app credits | Seats / notes |
|---|---:|---:|---|
| Starter | $49 | 6,000 | 1 seat |
| Pro | $199 | 25,000 | up to 10 seats; top-up discount advertised |
| Enterprise | $499 | 66,000 | unlimited seats; larger top-up discount |

Status: `DOC-PROVEN`

Pricing can change; always re-read pricing before purchase.

### Startup interpretation

For <=5 Vitreum customers, PAYG is likely the economically safer starting mode unless the monthly workload clearly exceeds the included-value crossover.

Subscription should be chosen for:

- recurring heavy usage;
- app features;
- research agents/Copilot/Content Trends workflow access;
- predictable monthly balance;

not merely because an API integration exists.

---

## 9. Legal / commercial rights

Status: `DOC-PROVEN`

Current Virlo Terms were updated 2026-12-07.

Relevant API license interpretation:

A paying API customer may incorporate Virlo API responses into:

- its own application;
- internal analytics;
- dashboards;
- customer-facing/end-user products;
- products sold to customers.

But the terms restrict:

- resale of raw API access;
- resale of a standalone Virlo dataset/feed;
- a substitute service whose main purpose is repackaging/reselling Virlo's own analytics;
- use of the API to train ML specifically to replicate Virlo analytics.

### Vitreum implication

Vitreum should consume Virlo as an evidence/input supplier and create its own:

- normalization;
- relevance;
- customer-specific reasoning;
- workflow;
- learning layer;
- product UX.

Do not position Virlo-derived data as a raw resold feed.

### Third-party platform data

The terms also make clear that third-party platform content/data can:

- change;
- disappear;
- become inaccessible.

This must be represented in provenance and evidence timestamps.

---

# PART I — DISCOVERY AND TREND SURFACES

## 10. Top-video digests

Relevant routes include:

- `GET /v1/videos/digest`
- `GET /v1/tiktok/videos/digest`
- `GET /v1/youtube/videos/digest`
- `GET /v1/instagram/videos/digest`

Status: `OPENAPI-PROVEN`

Purpose:

- recent top videos;
- 24–48 hour window according to current summaries;
- useful for broad cross-platform "what is large now".

### Limitation

The digest is not the same thing as a creator-relative trend detector.

Docs describe top-video digest ranking around recent view magnitude.

Use it as broad discovery, not the only trend signal.

### Current example price

Default top-video digest playground showed:

`25 credits = $0.25`

Status: `BROWSER-TESTED UI price`

---

## 11. Topic Trends

Current routes:

- `GET /v1/topic-trends/regions`
- `GET /v1/topic-trends/today`
- `GET /v1/topic-trends/emerging`
- `GET /v1/topic-trends`

Status: `OPENAPI-PROVEN`

Deprecated equivalents remain under:

- `/v1/trends/regions`
- `/v1/trends`
- `/v1/trends/emerging`
- `/v1/trends/digest`

Do not build new code against the deprecated family.

### What Topic Trends means

Topic Trends are **topics people are talking about**, e.g.:

- entertainment;
- memes;
- sports;
- fashion/beauty;
- gaming/tech;
- lifestyle;
- politics;
- news.

This is different from Content Trends.

### Emerging

Current OpenAPI says emerging topics are:

- `new` or `rising`;
- ranked by live momentum;
- refreshed about every two hours.

### Regions currently documented

- global
- US
- Canada
- Brazil
- UK
- France
- Australia
- Singapore

Iran is not present in the current supported list.

### Persian/local implication

Virlo Topic Trends cannot currently be treated as a Shiraz/Iran trend oracle.

At most it provides:

- global;
- selected-market context;
- cross-niche generic trend candidates.

A local Persian Scout remains necessary.

---

## 12. Content Trends

Routes:

- `GET /v1/content-trends`
- `GET /v1/content-trends/{id}`

Status: `OPENAPI-PROVEN`

### What Content Trends means

Content Trends are closer to:

- repeatable video formats;
- templates;
- scenarios;
- structures creators are copying.

This is closer to the Growth Coach need:

> what scenario / visual grammar / format is actually recurring?

### Current documented curation model

Virlo describes Content Trends as:

- machine-detected candidates;
- human-reviewed;
- small curated catalog;
- updated on an hourly schedule;
- cached briefly.

Status: `DOC-PROVEN`

### Product implication

This is high-value managed intelligence that would be costly to reproduce perfectly at startup.

However, human curation introduces:

- opaque selection criteria;
- potential geography/language bias;
- vendor-specific trend semantics.

Vitreum should store:

`source = VIRLO_CONTENT_TREND`

not:

`trend_truth = true`.

---

## 13. Content Research Agents

Current main family includes:

- `POST /v1/agents/suggest-keywords`
- `POST /v1/agents`
- `GET /v1/agents`
- `GET /v1/agents/{id}`
- `PUT /v1/agents/{id}`
- `DELETE /v1/agents/{id}`
- `GET /v1/agents/{id}/summary`
- `GET /v1/agents/{id}/videos`
- `GET /v1/agents/{id}/slideshows`
- `GET /v1/agents/{id}/ads`
- `GET /v1/agents/{id}/creators/outliers`
- `GET /v1/agents/{id}/hashtags`
- `GET /v1/agents/{id}/benchmarks`
- `GET /v1/agents/{id}/affinity`
- `GET /v1/agents/{id}/creators/{creator_id}/similar`
- `GET /v1/agents/{id}/trends/latest`
- `GET /v1/agents/{id}/trends`
- `GET /v1/agents/{id}/analysis/latest`
- `GET /v1/agents/{id}/analysis`
- `GET /v1/agents/{id}/runs`
- `GET /v1/agents/{id}/runs/{run_id}`
- `GET /v1/agents/{id}/activity`
- `GET /v1/agents/{id}/events`
- `PUT /v1/agents/{id}/autonomy`

There are also deprecated proposal-management routes.

Status: `OPENAPI-PROVEN`

### What this buys

A managed niche-research loop can provide:

- collected videos;
- repeated trends;
- outlier creators;
- hashtags;
- sounds;
- hooks;
- benchmarks;
- adjacent/similar creators;
- AI analyses;
- breaking events;
- run history;
- autonomy/scheduling.

This is the closest Virlo abstraction to a managed Trend Radar.

### Base run price

Current research found a base agent run at approximately:

`50 credits = $0.50`

Status: `DOC-PROVEN`

Data Intelligence adds extra cost, discussed later.

---

## 14. Deprecated Orbit and Comet

OpenAPI still contains:

- 12 Orbit operations;
- 18 Comet operations.

They are marked deprecated.

Content Research Agents are the active replacement.

### R2 rule

Do not build a new Vitreum integration on Orbit/Comet even if sample code still appears in search results.

Use Agents.

---

# PART II — SEARCH / NICHE GRAPH

## 15. Virlo library search

Routes:

- `POST /v1/search/videos`
- `POST /v1/search/creators`

Status: `OPENAPI-PROVEN`

Current docs describe:

- semantic search over Virlo's collected library;
- video and creator filters;
- platform filters;
- date filters;
- followers/views/engagement;
- Virality Score;
- language/region/account-type style filters;
- result paging.

### Price

Current docs:

`5 credits per page`

for normal library search.

Empty result behavior can be free in documented cases.

### Search quality caveat

Current documentation states English wording matches best.

This is a major risk for Vitreum's Persian-first customers.

### R2 conclusion

Virlo search can be a useful:

- broad candidate generator;
- competitor/niche graph seed;
- cross-platform discovery source.

It is **not proven** as sufficient for:

- Persian semantic recall;
- Shiraz-local discovery;
- Iranian beauty-business adjacency.

Those must be separately benchmarked.

---

## 16. Similar creators / affinity

Agent routes include:

- `GET /v1/agents/{id}/affinity`
- `GET /v1/agents/{id}/creators/{creator_id}/similar`

Status: `OPENAPI-PROVEN`

Both are currently marked beta-like in summaries.

Useful for:

- adjacent creators;
- niche expansion;
- audience overlap;
- discovery fan-out.

### Product caution

Do not build niche identity exclusively from a black-box similar-creator score.

Keep:

- why this creator is relevant;
- which seed produced it;
- platform;
- observed date;
- vendor score;
- Vitreum relevance score.

---

## 17. Places

Routes:

- `GET /v1/places`
- `GET /v1/places/{id}/videos`

Status: `OPENAPI-PROVEN`

Current label: beta.

Potential value:

- local discovery;
- posts tagged at a place;
- local creator/business seed building.

### Unknown

R2 did not prove useful place coverage for Shiraz/Iran.

Treat as experimental until a live paid benchmark can be run.

---

# PART III — OUTLIERS / CREATOR INTELLIGENCE

## 18. Video outlier analysis

Routes:

- `POST /v1/satellite/video-outlier`
- `GET /v1/satellite/video-outlier/status/{job_id}`

Status: `OPENAPI-PROVEN`

Current docs describe:

- async analysis;
- comparison to creator's own recent video behavior;
- up to approximately 100 recent videos;
- median/average-based reference statistics;
- percentile/z-score style output;
- outlier score.

### Current documented buckets

Approximate current classifications:

- `>=10`: mega viral
- `3–10`: viral
- `1.5–3`: above average
- `<1.5`: average

Status: `DOC-PROVEN`

### Current price

`10 credits = $0.10`

Status: `DOC-PROVEN`

Same-video cache behavior is documented for a limited window.

### Important semantic distinction

This is **not** the same as:

- Virality Score in library search;
- tracking >3x median signal;
- Growth Coach's future Vitreum trend score.

Persist comparator semantics explicitly.

---

## 19. Virality Score

Virlo search uses a creator/audience-relative Virality Score.

Current docs describe it as roughly:

> how far a video's reach outran the creator's normal audience size.

Current documented guidance thresholds include:

- ~10: promising
- ~18: strong
- ~25: very strong
- ~35: exceptional

Status: `DOC-PROVEN`

### Why this matters

Virlo has multiple "viral/outlier" concepts.

Vitreum must never normalize them into a naked field such as:

`viral_score: 23`

without recording:

```
vendor = virlo
metric = virality_score
comparator = creator_audience_size
version = observed vendor semantics
```

---

## 20. Tracking outlier signal

Creator tracking docs include a signal around posts exceeding approximately:

`3x creator median views`

Status: `DOC-PROVEN`

Again, this is not the same as Satellite's video-outlier score.

### Vitreum domain rule

Use something like:

```
RelativePerformanceEvidence:
  subject
  metric
  numerator
  comparator_type
  comparator_value
  multiple
  window
  sample_size
  source
  observed_at
```

Never collapse all vendor outlier semantics.

---

## 21. Creator deep lookup / Satellite

Current OpenAPI includes creator operations such as:

- `GET /v1/satellite/creator/{platform}/{username}`
- `POST /v1/satellite/creator`
- `GET /v1/satellite/creator/status/{job_id}`
- `POST /v1/satellite/creators/batch`
- batch status;
- video-outlier start/status;
- sound lookup/status;
- hashtag lookup/status;
- saved lookup/run reads;
- saved run videos/posts;
- compare runs;
- refresh run.

Status: `OPENAPI-PROVEN`

### Pricing

Current docs describe a base creator lookup around:

`50 credits = $0.50`

Possible enrichments add credits.

Research found combinations such as:

- base profile/posts;
- trend extension;
- audience;
- Data Intelligence.

A fully enriched creator lookup can reach materially above the base cost.

### Caching

Current docs describe limited same-creator cache/reuse windows in which equivalent existing data may not be billed again.

Integrations should exploit this instead of blindly refreshing.

---

# PART IV — SOUNDS

## 22. Sound API surface

Current routes include:

- `GET /v1/sounds/trending`
- `GET /v1/sounds/breakout`
- `GET /v1/sounds/search`
- `GET /v1/sounds/by-creator/{platform}/{handle}`
- `GET /v1/sounds/{sound_id}/usage-history`
- `GET /v1/sounds/{sound_id}/videos`
- `GET /v1/sounds/{sound_id}`
- `GET /v1/agents/{id}/sounds`

Plus deprecated Orbit/Comet sound routes.

Status: `OPENAPI-PROVEN`

### Growth Coach value

This can answer:

- what sounds are broadly trending;
- what sounds are breaking out;
- whether use is accelerating;
- which videos use a sound;
- what a specific creator uses;
- which sounds are appearing in a niche agent.

### Pricing

Current docs generally put sound calls in a low tens-of-credits range, with many important calls in approximately:

`5–25 credits`

A real-song matching/enrichment step can add cost.

Status: `DOC-PROVEN`

### Product design

Do not choose audio solely by a vendor rank.

Rank against:

- niche compatibility;
- language;
- target audience;
- recency;
- adoption velocity;
- number of independent creators;
- customer's ability to use the audio;
- rights/availability on the actual destination account.

---

# PART V — HOOKS

## 23. Hook API surface

Routes:

- `GET /v1/hooks/types`
- `GET /v1/hooks/trending`
- `GET /v1/hooks/search`
- `GET /v1/hooks/library/categories`
- `GET /v1/hooks/library`
- `GET /v1/agents/{id}/hooks`

Status: `OPENAPI-PROVEN`

### Current corpus

Current docs describe a large hook corpus, on the order of:

- hundreds of thousands of video hooks;
- hundreds of thousands of slideshow hooks.

The exact count changes.

### Hook meaning

Virlo describes hooks as the opening moments/lines of short-form content.

This is closer to a real content-intelligence surface than the simple caption-first-line heuristic examined in R4's open-source project.

### Taxonomies

Current docs expose:

- hook types;
- visual-hook types;
- template categories;
- effectiveness statistics.

### Pricing

Current docs include:

- free hook taxonomy/stat endpoints;
- low-cost template library;
- ~25-credit query/search/trending class endpoints.

Status: `DOC-PROVEN`

### Persian risk

R2 did not prove:

- Persian transcription quality;
- Persian hook semantic quality;
- Persian visual-text OCR recall.

This must be benchmarked before product dependence.

---

# PART VI — RAW PLATFORM READS

## 24. Raw public read API

Current routes:

- `GET /v1/raw/{platform}/search`
- `GET /v1/raw/{platform}/hashtag/{hashtag}`
- `GET /v1/raw/{platform}/video`
- `GET /v1/raw/{platform}/video/comments`
- `GET /v1/raw/{platform}/video/transcript`
- `GET /v1/raw/{platform}/creator/{handle}`
- `GET /v1/raw/{platform}/creator/{handle}/videos`

Status: `OPENAPI-PROVEN`

Supported short-form sources in current documentation include:

- TikTok;
- YouTube Shorts;
- Instagram Reels.

### Price

Current docs:

`1 credit per successful page/call`

including successful empty pages in documented cases.

That is:

`$0.01`

per raw call.

### Latency

Current docs describe:

- many calls in roughly 1–6 seconds;
- Instagram search/hashtag can take around 10 seconds;
- callers should use timeout >=30 seconds for slower Instagram reads.

### Paging

Raw paging uses cursors.

Important operational rules:

- cursor can be short-lived;
- every page is another call/cost;
- no assumption that cursor remains valid indefinitely.

### Normalized fields

Current raw docs expose common fields along the lines of:

```
id
platform
url
caption
hashtags
published_at
duration
thumbnail
author
stats
sound
platform_data
```

Missing platform-native values can be null.

### Instagram limitation

Current documentation says Instagram transcript is unsupported through this raw route and can return a 400.

### Strategic implication

This is potentially the cheapest managed alternative to building/maintaining every platform protocol.

At $0.01 per raw page, Virlo can be useful as:

- fallback;
- fan-out;
- selective enrichment;
- benchmark source.

---

## 25. Raw Meta Ad Library surface

Routes include:

- `GET /v1/raw/meta/ads/search`
- `GET /v1/raw/meta/ads/{ad_id}`
- `GET /v1/raw/meta/advertisers/search`
- `GET /v1/raw/meta/advertisers/ads`
- `GET /v1/raw/meta/advertisers/{page_id}/ads`

Status: `OPENAPI-PROVEN`

This is not core to initial Growth Coach organic trend detection, but it may later support:

- competitor creative research;
- offer/angle research;
- advertiser creative patterns.

Keep it out of Phase-1 core unless validated by owner need.

---

# PART VII — TRACKING / TIME SERIES

## 26. Creator tracking surface

Routes include:

- `POST /v1/tracking/creators`
- `GET /v1/tracking/creators`
- `GET /v1/tracking/creators/{id}`
- `PATCH /v1/tracking/creators/{id}`
- `DELETE /v1/tracking/creators/{id}`
- `GET /v1/tracking/creators/{id}/report`
- `GET /v1/tracking/creators/{id}/snapshots`
- `GET /v1/tracking/creators/{id}/signals`
- `GET /v1/tracking/creators/{id}/posts`
- `GET /v1/tracking/creators/{id}/posts/{post_id}`
- `POST /v1/tracking/creators/{id}/posts/collect`
- collection status;
- posting cadence;
- audience demographics;
- audience geography;
- audience refresh/status.

Status: `OPENAPI-PROVEN`

### Current prices

Current docs describe:

- creator tracking/check around 15 credits;
- deeper historical collection:
  - ~50 credits for smaller history;
  - ~100 credits medium;
  - ~200 credits larger history;
- audience snapshot ~50 credits.

Status: `DOC-PROVEN`

### Important billing behavior

Scheduled/repeat tracking can consume credits automatically.

Low balance can pause tracking.

Do not enable broad tracking by default.

---

## 27. Video tracking surface

Routes:

- `POST /v1/tracking/videos`
- `GET /v1/tracking/videos`
- `GET /v1/tracking/videos/{id}`
- `PATCH /v1/tracking/videos/{id}`
- `DELETE /v1/tracking/videos/{id}`
- `GET /v1/tracking/videos/{id}/report`
- `GET /v1/tracking/videos/{id}/snapshots`

Status: `OPENAPI-PROVEN`

Current start/check cost is documented around:

`10 credits`

### Use case

Useful for:

- velocity;
- lifecycle;
- growth curve;
- detecting whether an apparent hit is rising or plateauing.

This is much stronger trend evidence than a one-time view count.

---

# PART VIII — AUDIENCE / CREATOR OUTCOMES

## 28. Audience data

Current OpenAPI contains an Audience job poll endpoint and tracking audience refresh routes.

Tracking surfaces expose:

- age/gender inference;
- geography;
- refresh jobs.

Status: `OPENAPI-PROVEN`

### Caution

This is inferred third-party audience data.

It is not equivalent to a customer's official Instagram Insights.

Use Zernio/official data for own-account truth wherever available.

---

## 29. Own-account timing

Virlo can contribute public creator posting behavior and tracking cadence.

It should **not** replace:

- customer-specific follower active-hours;
- own historical reach;
- own saves/sends;
- own watch time/retention;
- first-party outcome history.

Those should come from Zernio/official Insights and Vitreum outcomes.

---

# PART IX — DATA INTELLIGENCE / AI ENRICHMENT

## 30. Data Intelligence

Current Virlo docs describe an optional deeper analysis layer.

For Content Research Agents, research found:

`+100 credits per agent run`

on top of the base run.

Status: `DOC-PROVEN`

### Output breadth

Current docs describe a large field set, approximately:

- 79 details per video;
- about 70 for slideshow-like content.

Examples can include:

- hook;
- content format;
- visual characteristics;
- tone;
- structure;
- semantic traits;
- additional media-intelligence attributes.

### Critical unknown

Virlo does not publicly disclose enough internal implementation detail to reproduce the exact:

- models;
- prompts;
- frame sampling;
- OCR;
- transcription;
- classifier thresholds;
- quality controls.

Therefore Data Intelligence is a managed black-box enrichment.

### Architecture rule

If used:

- keep original media/evidence reference;
- store vendor output separately;
- store analysis version/observed time;
- never make vendor-generated semantic labels irreversible product truth.

---

# PART X — MCP

## 31. Virlo MCP

Virlo exposes an MCP server/tools layer over many of the same API capabilities.

Current docs researched around **45 MCP tools**.

Status: `DOC-PROVEN`

### Value

MCP is useful for:

- research workflows;
- ChatGPT/agent experimentation;
- human analyst workflows;
- quickly testing data access.

### Production rule

Do not make Vitreum's domain contracts depend on MCP tool names.

Production integration should depend on:

- provider-neutral Vitreum interfaces;
- stable normalized evidence;
- the underlying HTTP/API semantics.

MCP can be a development/research adapter.

---

# PART XI — WEBHOOKS AND EXPORT

## 32. Webhook routes

Current routes:

- `POST /v1/webhooks`
- `GET /v1/webhooks`
- `GET /v1/webhooks/{id}`
- `PATCH /v1/webhooks/{id}`
- `DELETE /v1/webhooks/{id}`
- `POST /v1/webhooks/{id}/reenable`
- `POST /v1/webhooks/{id}/test`
- `GET /v1/webhooks/{id}/deliveries`
- `POST /v1/webhooks/deliveries/{deliveryId}/retry`

Status: `OPENAPI-PROVEN`

### Security limitation

Current docs state webhook messages are not cryptographically signed by Virlo.

They support using a custom secret header.

### Delivery semantics

Current docs warn:

- duplicate delivery can happen;
- order is not guaranteed;
- retry behavior exists;
- consumers should dedupe by event/delivery ID.

### Vitreum rule

If used:

```
HTTPS only
custom random secret header
dedupe by stable delivery/event id
idempotent consumer
accept out-of-order
do not trust source IP alone
```

---

## 33. Supabase Sync

Virlo also documents a Supabase Sync/export workflow.

Useful tables include data categories such as:

- creators;
- video statistics;
- agent runs;
- collected content.

Status: `DOC-PROVEN`

### Important data-ownership rule

Virlo sync can overwrite/update rows it owns.

Keep Vitreum annotations/decisions in separate tables keyed by stable vendor IDs.

Do not put Vitreum product state into columns controlled by a sync process.

---

# PART XII — ERRORS / LIMITS / RESILIENCE

## 34. Common error categories

Current docs/OpenAPI include common responses such as:

- 400 invalid input;
- 401 missing/invalid key;
- 402 insufficient credits;
- 404 not found;
- 429 rate limit;
- 502/503/504 upstream/provider failures for raw surfaces.

Status: `DOC-PROVEN` / `OPENAPI-PROVEN`

### Adapter rule

Classify errors into:

```
INVALID_REQUEST
AUTH_REQUIRED
INSUFFICIENT_CREDITS
NOT_FOUND
RATE_LIMITED
UPSTREAM_TEMPORARY
PROVIDER_TIMEOUT
UNEXPECTED_SCHEMA
```

Do not retry every error generically.

---

## 35. Rate limits

Different endpoint families have different limits.

Example documented video-outlier launch bounds include limits at minute/hour/day scales.

Status: `DOC-PROVEN`

Do not hard-code one global Virlo RPS.

Use:

- endpoint-family rate policy;
- `Retry-After`;
- bounded concurrency;
- central cost/rate budget.

---

## 36. Freshness is surface-specific

There is no single Virlo freshness guarantee.

Examples:

### Topic emerging trends

About every two hours according to current OpenAPI description.

### Content Trends

Current docs describe hourly update cadence.

### Raw reads

Live source query at request time, subject to underlying provider freshness.

### Search library

Depends on Virlo's collected library.

### Agent runs

Freshness depends on schedule/run.

### Tracking

Freshness depends on tracking schedule/check execution.

### R2 rule

Every normalized evidence item must store:

`observed_at`

and, when known:

`source_published_at`

---

# PART XIII — PERSIAN / IRAN RISK

## 37. What is proven

Virlo has:

- Instagram Reels coverage;
- beauty/fashion Topic Trend category;
- cross-platform raw/search/agent surfaces.

## 38. What is not proven

R2 found no sufficient evidence for:

- Persian semantic search recall;
- Persian caption/hook extraction quality;
- Persian speech transcription quality;
- Iran Topic Trends region;
- Shiraz local creator coverage;
- Iranian local-business graph completeness;
- Iranian Instagram audio availability parity.

Status: `UNKNOWN`

### Owner implication

Do not purchase Virlo because global examples look impressive and then assume Persian beauty works equally well.

A paid benchmark, if owner later approves a small top-up, should specifically test:

- Persian hair-color keywords;
- Persian beauty hooks;
- Shiraz/Iran creators;
- local place search;
- Instagram audio;
- raw Instagram creator videos;
- cross-niche Persian trend adaptation.

---

# PART XIV — COST MODEL FOR <=5 CUSTOMERS

## 39. Cost assumptions

Planning assumptions below use:

- 5 active customers;
- 4.33 weeks/month;
- 30 days/month for daily schedules;
- base Content Research Agent run = 50 credits;
- Data Intelligence adds 100 credits/run;
- 1 credit = $0.01.

Status: `PLANNING-ESTIMATE`

Actual invoices depend on exact endpoints, caching, empty results, retries and future prices.

---

## 40. Model A — weekly base agent per customer

```
5 customers
× 4.33 runs/month
× 50 credits
= 1,082.5 credits
≈ $10.83/month
```

This is extremely affordable as a managed niche snapshot if a weekly cadence is enough.

---

## 41. Model B — weekly agent + Data Intelligence per customer

```
5
× 4.33
× 150 credits
= 3,247.5 credits
≈ $32.48/month
```

Still inexpensive at startup scale.

---

## 42. Model C — daily base agent per customer

```
5
× 30
× 50
= 7,500 credits
= $75/month
```

This crosses Starter's $49/month cash price, although subscription/app-value comparison is not purely equivalent.

---

## 43. Model D — daily agent + Data Intelligence

```
5
× 30
× 150
= 22,500 credits
= $225/month
```

This is materially more expensive but still not infrastructure-heavy.

It should only be used if daily semantic media analysis demonstrably improves customer outcomes.

---

## 44. Model E — lean shared radar

A better startup architecture does not need one expensive daily agent per customer.

Illustrative monthly budget:

- weekly base agent for each customer;
- one shared daily Content Trends check;
- one shared daily Trending/Breakout Sounds check;
- weekly hook check per customer;
- one creator deep lookup per customer/month.

Using current approximate documented prices, this lands around:

`~3,374 credits ≈ $33.74/month`

Status: `PLANNING-ESTIMATE`

This is likely closer to a sensible <=5-customer workload.

---

## 45. Model F — richer mixed workflow

Weekly Data Intelligence plus selected enriched creator lookups and shared trend/sound checks can land roughly in the:

`$70–$80/month`

range for five customers under reasonable assumptions.

Status: `PLANNING-ESTIMATE`

This should be measured, not guessed, if integrated.

---

## 46. Cost control design

If Virlo is adopted, every job must have:

```
customer_id
task_type
provider_operation
expected_max_credits
actual_credits
actual_cost
cache_hit
observed_at
```

Hard monthly controls:

- global provider budget;
- per-customer budget;
- per-job max cost;
- daily spend alarm;
- disable auto-top-up by default;
- no broad tracking without explicit budget;
- cache-aware dedupe.

---

# PART XV — WHAT VIRLO DOES NOT SOLVE

## 47. Own-account truth

Virlo does not replace Zernio / official Instagram for:

- exact customer publishing state;
- own follower/account analytics;
- own content Insights;
- own comments/inbox;
- provider-native best-time signals where available;
- official account identity.

---

## 48. Customer-specific relevance

Virlo can identify a candidate trend.

Vitreum must decide:

- is it appropriate for this business?
- does it fit this customer's assets?
- language?
- city?
- positioning?
- capacity?
- brand safety?
- current growth objective?
- previous experiment results?

That is Vitreum's Coach layer.

---

## 49. Community actions

Virlo can help find:

- creators;
- posts;
- niches;
- signals.

It does not by itself authorize or safely execute:

- follow;
- like;
- comment;
- DM;
- collaboration requests.

Those remain separate authorization/Advanced actuator concerns.

---

## 50. Viral certainty

No Virlo metric can truthfully guarantee:

> post this and it will go Explore.

Coach output must remain:

- evidence-backed hypothesis;
- confidence;
- experiment;
- measurement plan.

---

# PART XVI — SELF-BUILD REPRODUCTION BLUEPRINT

## 51. What would Vitreum need to reproduce?

To avoid Virlo entirely, Vitreum would need several independent systems.

This is the most important architectural comparison.

---

## 52. Layer A — raw platform collectors

Required capabilities:

### Instagram

- search;
- hashtag;
- creator profile;
- creator recent Reels;
- one Reel;
- comments;
- audio ID / audio pages;
- related accounts;
- Explore/recommendation sensor if desired.

Possible inputs from R3/R4:

- instagrapi/private mobile protocol;
- authenticated web REST/GraphQL fallback;
- browser-native Scout.

### TikTok

Equivalent:

- search;
- creators;
- videos;
- sounds;
- comments;
- hashtags.

### YouTube Shorts

Equivalent:

- search;
- channels;
- Shorts;
- comments;
- audio/topic metadata where available.

### Cost to build

No vendor request fee, but engineering/maintenance burden is significant.

---

## 53. Layer B — normalized evidence store

Canonical records:

```
CreatorObservation
VideoObservation
AudioObservation
HashtagObservation
PlaceObservation
CommentObservation
PlatformSearchObservation
```

Each needs:

- platform IDs;
- canonical URL;
- source method;
- observed_at;
- published_at;
- language;
- raw metrics;
- provenance;
- parser version;
- evidence snapshot/ref.

Virlo already normalizes much of this.

---

## 54. Layer C — relative-performance engine

Need:

- creator baseline;
- format baseline;
- niche baseline;
- recency window;
- sample-size controls;
- robust medians/percentiles;
- velocity/time series.

Do not copy one universal threshold.

Outputs:

```
metric
baseline_type
baseline_value
sample_size
multiple
percentile
velocity
confidence
```

Virlo provides multiple versions of this; Vitreum must define its own canonical semantics either way.

---

## 55. Layer D — trend clustering

Need to fingerprint:

- audio;
- topic;
- hook;
- scenario;
- format;
- visual grammar;
- editing grammar;
- CTA;
- language.

Then cluster across:

- independent creators;
- niches;
- time windows;
- geography.

Lifecycle:

```
VIRAL_EXAMPLE
REPEATED_PATTERN
RISING
SUSTAINED
DECLINING
INSUFFICIENT_EVIDENCE
```

Virlo Content Trends + Agents can shortcut part of this build.

---

## 56. Layer E — media understanding

Need managed multimodal AI for selected candidates:

- transcription;
- OCR;
- first-frame analysis;
- shot segmentation;
- hook classification;
- scenario;
- edit rhythm;
- visual structure;
- CTA;
- audio/voice relationship.

Do not run expensive multimodal AI over every scraped candidate.

Use:

```
cheap metadata filter
→ relative-performance filter
→ recurrence filter
→ multimodal analysis only on shortlisted candidates
```

Virlo Data Intelligence is a managed shortcut here.

---

## 57. Layer F — sounds intelligence

Need:

- stable audio IDs;
- videos-per-audio sample;
- independent creator counts;
- first/last seen;
- adoption velocity;
- historical snapshots;
- niche affinity.

Virlo already exposes a meaningful sound suite.

Self-building this cross-platform is non-trivial.

---

## 58. Layer G — hook corpus

Need:

- hook extraction;
- spoken vs on-screen vs visual hook;
- taxonomy;
- effectiveness by niche/language;
- semantic search;
- examples;
- trend over time.

Virlo has a prebuilt corpus.

Self-building a Persian-first hook corpus could eventually be more valuable to Vitreum, but requires time and media processing.

---

## 59. Layer H — tracking

Need scheduler + snapshots for:

- creators;
- videos;
- follower change;
- views change;
- posting cadence;
- new post detection;
- velocity;
- outlier signals.

Virlo provides this managed.

Self-build requires job scheduling, error handling and platform collector maintenance.

---

## 60. Layer I — search / niche graph

Need:

- keyword search;
- embeddings;
- creator/video index;
- language handling;
- geo/local filters;
- graph edges;
- related-account fan-out.

Virlo's library is useful, but English bias is a risk.

For Persian, a Vitreum-owned index may become strategically valuable.

---

## 61. Layer J — data delivery

Need:

- polling;
- jobs;
- webhooks;
- retries;
- idempotency;
- export;
- data warehouse sync;
- cost accounting.

Virlo already provides API/MCP/webhooks/Supabase sync.

---

# PART XVII — BUILD VS BUY BY CAPABILITY

## 62. Capability decision matrix

| Capability | Virlo maturity | Self-build difficulty | Startup recommendation |
|---|---|---:|---|
| Raw Instagram reads | High managed value | Medium/high maintenance | self-managed primary + provider fallback is credible |
| Cross-platform raw reads | High | High | Virlo valuable |
| Broad top videos | High | Medium | optional |
| Topic trends | High for supported regions | High | useful globally, weak for Iran |
| Content Trends | High curated value | High | strong provider value |
| Niche agents | High | Medium/high | strong startup shortcut |
| Creator outlier | High | Medium | can reproduce |
| Video velocity | Good tracking | Medium | provider useful early |
| Sounds | Strong | High cross-platform | strong provider value |
| Hook corpus | Strong | High | strong provider value, language risk |
| Creator lookup | Strong | Medium | provider useful selectively |
| Persian/local discovery | Unproven | Medium | Vitreum Scout required |
| Own customer Insights | Not primary source | already via official/Zernio | do not use Virlo |
| Community authorization | Not solution | Vitreum-owned | do not use Virlo |
| Coach learning loop | Not solution | Vitreum-owned | must build |
| Trend adaptation to customer | partial inputs only | Vitreum differentiator | must build |

---

# PART XVIII — PROVIDER ADAPTER DESIGN IF ADOPTED

## 63. Provider-neutral interface

Never expose Virlo endpoint names to Coach logic.

Example:

```text
TrendEvidenceProvider
  get_broad_video_candidates()
  get_topic_trends()
  get_format_trends()
  get_sound_candidates()
  find_creators()
  find_videos()
  inspect_creator()
  inspect_video_outlier()
  read_public_profile()
  read_public_posts()
```

Virlo implements one adapter.

Scout/self-managed implements another.

---

## 64. Provenance

Every normalized item should include:

```text
provider = VIRLO
provider_surface = ...
provider_object_id = ...
provider_metric_name = ...
provider_metric_version = ...
source_platform = ...
observed_at = ...
source_published_at = ...
cost_credits = ...
cost_usd = ...
raw_evidence_ref = ...
```

This prevents vendor semantics from leaking into product truth.

---

## 65. Caching

Before every billed call:

1. check normalized evidence freshness;
2. check provider-documented cache window;
3. dedupe concurrent request;
4. use shared/global evidence where lawful;
5. only refresh if customer decision needs fresher data.

At <=5 customers this can cut provider cost dramatically.

---

# PART XIX — RED FLAGS / LIMITATIONS

## 66. No real free API trial

Fresh account:

- zero credits;
- key generation disabled;
- minimum top-up $10.

This means implementation quality cannot be fully verified without a paid micro-benchmark.

Status: `BROWSER-TESTED`

---

## 67. Public playground is not live execution

It replays recorded JSON.

This is useful for:

- shape;
- UI;
- sample output;
- request examples.

It does not prove:

- current live latency;
- current exact data quality;
- current success rate;
- Persian coverage.

Status: `BROWSER-TESTED`

---

## 68. Persian quality is unknown

This is the largest Growth Coach fit risk.

Do not infer Persian performance from English/global demos.

---

## 69. Iran region missing

Topic Trends does not currently expose Iran as a region.

This materially limits local-current-topic value.

---

## 70. Vendor-defined analytics are heterogeneous

Virality/outlier meanings differ across surfaces.

Adapter must preserve semantics.

---

## 71. Tracking can create hidden recurring spend

Anything scheduled needs explicit budget and pause logic.

---

## 72. Provider dependence

Virlo itself depends on upstream social platforms.

Platform breakage can still appear as:

- temporary errors;
- missing fields;
- changing schemas;
- stale data.

A managed provider moves maintenance burden; it does not abolish it.

---

## 73. Legal anti-resale boundary

Vitreum can build customer products with Virlo API responses, but should not become a raw Virlo data reseller or direct analytics clone.

---

## 74. Webhooks lack signatures

Custom secret-header verification is mandatory if used.

---

# PART XX — WHAT A PAID MICRO-BENCHMARK SHOULD TEST

## 75. Only if owner later approves $10

Do not purchase automatically.

The minimum top-up currently observed is $10.

If explicitly approved, spend a tiny bounded subset and measure actual outputs.

### Suggested maximum test budget

`<= $3 of the $10 balance`

Keep the rest untouched.

---

## 76. Exact benchmark cases

### Persian beauty niche

Queries:

- رنگ مو
- بالیاژ
- هایلایت
- کراتین
- مراقبت مو

Need:

- video search precision;
- creator precision;
- Persian hook extraction;
- captions;
- Instagram coverage.

### Shiraz local

Need:

- place search;
- creator search;
- Instagram local businesses;
- local relevance.

### Cross-niche broad trend

Need:

- Content Trends;
- Topic Trends fashion/beauty;
- global generic formats adaptable to hair color.

### Audio

Need:

- trending sounds;
- breakout sounds;
- usage history;
- actual Instagram availability.

### Creator outlier

Pick known beauty creators and compare:

- vendor outlier score;
- raw recent posts;
- manual calculation.

### Data Intelligence

Run only one or two examples.

Validate:

- hook;
- scenario;
- first-frame;
- visual grammar;
- edit characterization;
- Persian quality.

---

## 77. Acceptance metrics for paid benchmark

For each surface:

```
precision_at_10
useful_items_at_10
Persian_recall_proxy
local_relevance
freshness
field_completeness
latency
actual_credits
actual_cost
manual_quality_score
```

The purchase decision should be data-driven.

---

# PART XXI — OWNER-FACING DECISION

## 78. Should Vitreum buy Virlo now?

R2 alone says:

**Not yet as a committed production dependency.**

Reason is not price.

Price at <=5 customers is potentially attractive.

The unresolved issue is **fit**, especially:

- Persian;
- Iran/local;
- Instagram-specific current trend usefulness;
- exact Data Intelligence quality.

### Best next decision point

R5 should compare:

1. R3 self-managed Scout;
2. R4 web-session reuse patterns;
3. Virlo's managed surfaces/costs;
4. other provider candidates only where necessary.

Then choose the smallest architecture that covers required evidence.

---

## 79. If Virlo wins part of the stack

Start with selective operations, not "use Virlo for everything."

Best candidate managed surfaces:

1. Content Trends;
2. Topic Trends for broad/global context;
3. sounds;
4. hooks;
5. selective creator/video deep dives;
6. selective Data Intelligence;
7. cross-platform evidence.

Keep self-managed/local:

1. Persian/local Instagram Scout;
2. customer-specific niche graph;
3. official own-account truth;
4. Coach scoring;
5. learning loop;
6. action authorization.

---

## 80. If Virlo is rejected

The self-build blueprint in this document defines the replacement work.

R3/R4 already show that Instagram-only public acquisition can be built with modest infrastructure.

The expensive parts to replace are not basic scraping; they are:

- cross-platform normalization;
- historical tracking;
- content-format trend clustering;
- sounds history;
- hook corpus;
- media-intelligence enrichment;
- reliable managed scheduling/export.

That is the real buy-vs-build tradeoff.

---

# PART XXII — CURRENT ENDPOINT INVENTORY RELEVANT TO GROWTH COACH

The following inventory is derived from the live OpenAPI on 2026-12-10.

It is intentionally grouped by Growth Coach use rather than copying all 171 operations line-by-line.

## 81. Broad trend / hashtags

- `GET /v1/hashtags`
- `GET /v1/hashtags/{hashtag}/performance`
- `GET /v1/videos/digest`
- `GET /v1/tiktok/hashtags`
- `GET /v1/tiktok/videos/digest`
- `GET /v1/youtube/hashtags`
- `GET /v1/youtube/videos/digest`
- `GET /v1/instagram/hashtags`
- `GET /v1/instagram/videos/digest`

## 82. Topic trends

- `GET /v1/topic-trends/regions`
- `GET /v1/topic-trends/today`
- `GET /v1/topic-trends/emerging`
- `GET /v1/topic-trends`

Deprecated `/v1/trends*` should not be used for new integration.

## 83. Content trends

- `GET /v1/content-trends`
- `GET /v1/content-trends/{id}`

## 84. Research agents

- `POST /v1/agents/suggest-keywords`
- `POST /v1/agents`
- `GET /v1/agents`
- `GET /v1/agents/{id}`
- `PUT /v1/agents/{id}`
- `DELETE /v1/agents/{id}`
- `GET /v1/agents/{id}/summary`
- `GET /v1/agents/{id}/videos`
- `GET /v1/agents/{id}/slideshows`
- `GET /v1/agents/{id}/ads`
- `GET /v1/agents/{id}/creators/outliers`
- `GET /v1/agents/{id}/hashtags`
- `GET /v1/agents/{id}/benchmarks`
- `GET /v1/agents/{id}/affinity`
- `GET /v1/agents/{id}/creators/{creator_id}/similar`
- `GET /v1/agents/{id}/trends/latest`
- `GET /v1/agents/{id}/trends`
- `GET /v1/agents/{id}/analysis/latest`
- `GET /v1/agents/{id}/analysis`
- `GET /v1/agents/{id}/runs`
- `GET /v1/agents/{id}/runs/{run_id}`
- `GET /v1/agents/{id}/activity`
- `GET /v1/agents/{id}/events`
- `PUT /v1/agents/{id}/autonomy`
- `GET /v1/agents/{id}/sounds`
- `GET /v1/agents/{id}/hooks`

## 85. Search

- `POST /v1/search/videos`
- `POST /v1/search/creators`

## 86. Satellite / deep lookups

Core relevant operations include:

- creator lookup by platform/username;
- JSON-body creator lookup;
- creator status;
- batch creators;
- batch status;
- video-outlier start/status;
- sound lookup/status;
- hashtag lookup/status;
- saved lookup/run reads;
- saved run videos/posts;
- compare runs;
- refresh run.

The exact current route names should be generated from OpenAPI rather than hand-maintained in product code.

## 87. Sounds

- `GET /v1/sounds/trending`
- `GET /v1/sounds/breakout`
- `GET /v1/sounds/search`
- `GET /v1/sounds/by-creator/{platform}/{handle}`
- `GET /v1/sounds/{sound_id}/usage-history`
- `GET /v1/sounds/{sound_id}/videos`
- `GET /v1/sounds/{sound_id}`
- `GET /v1/agents/{id}/sounds`

## 88. Hooks

- `GET /v1/hooks/types`
- `GET /v1/hooks/trending`
- `GET /v1/hooks/search`
- `GET /v1/hooks/library/categories`
- `GET /v1/hooks/library`
- `GET /v1/agents/{id}/hooks`

## 89. Raw platform data

- `GET /v1/raw/{platform}/search`
- `GET /v1/raw/{platform}/hashtag/{hashtag}`
- `GET /v1/raw/{platform}/video`
- `GET /v1/raw/{platform}/video/comments`
- `GET /v1/raw/{platform}/video/transcript`
- `GET /v1/raw/{platform}/creator/{handle}`
- `GET /v1/raw/{platform}/creator/{handle}/videos`

## 90. Places

- `GET /v1/places`
- `GET /v1/places/{id}/videos`

## 91. Creator/video tracking

Creator:

- start/list/get/update/delete;
- report;
- snapshots;
- signals;
- posts;
- post;
- collect posts;
- collection status;
- posting cadence;
- audience demographics;
- audience geography;
- audience refresh/status.

Video:

- start/list/get/update/delete;
- report;
- snapshots.

## 92. Account/billing

- `GET /v1/account/balance`
- `POST /v1/account/top-up`
- `POST /v1/account/auto-top-up`

Owner permission should be required before any automatic top-up enablement.

## 93. Webhooks

All nine current webhook management/delivery operations are relevant if scheduled provider jobs are adopted.

## 94. Meta ad research

Five current raw Meta ad/advertiser operations exist.

Not a Phase-1 Growth Coach requirement.

---

# PART XXIII — TESTED VS DOCUMENTED MATRIX

## 95. Core matrix

| Surface | Documented | Browser-tested | Live paid call tested |
|---|---|---|---|
| Account creation | yes | yes | n/a |
| OAuth | yes | yes | n/a |
| Developer team | yes | yes | n/a |
| Credits | yes | yes, zero on fresh account | n/a |
| API key gate | yes | yes | no key created |
| Billing minimum | yes/UI | yes, $10 | no purchase |
| Playground | yes | yes | confirmed recorded sample |
| OpenAPI | yes | yes, 171 ops | n/a |
| Raw Instagram | yes | schema/sample only | no |
| Search | yes | schema/sample only | no |
| Agents | yes | onboarding/docs only | no |
| Topic Trends | yes | docs/spec | no |
| Content Trends | yes | docs/spec | no |
| Sounds | yes | docs/spec | no |
| Hooks | yes | docs/spec | no |
| Creator lookup | yes | docs/spec | no |
| Video outlier | yes | docs/spec | no |
| Tracking | yes | docs/spec | no |
| Webhooks | yes | docs/spec | no |
| Data Intelligence | yes | docs | no |
| MCP | yes | docs | no |
| Supabase Sync | yes | docs | no |

No row should be interpreted as live-tested when the live call was purchase-gated.

---

# PART XXIV — SOURCE REGISTER

## 96. Live protocol sources

### OpenAPI

https://api.virlo.ai/openapi.json

Use for:

- current paths;
- methods;
- tags;
- deprecations;
- schemas;
- parameters;
- error codes.

### Developer docs root

https://dev.virlo.ai/docs

### API playground

https://dev.virlo.ai/docs/playground

Important tested note:

public Send request uses recorded `playground-samples/*.json`.

### Credits/pricing

https://dev.virlo.ai/docs/credits

### Rate limits

https://dev.virlo.ai/docs/rate-limits

---

## 97. Product capability docs

### Raw data

https://dev.virlo.ai/docs/raw

### Search

https://dev.virlo.ai/docs/search

### Content Research Agents

https://dev.virlo.ai/docs/agents

### Content Trends

https://dev.virlo.ai/docs/content-trends

### Topic Trends

https://dev.virlo.ai/docs/topic-trends

### Sounds

https://dev.virlo.ai/docs/sounds

### Hooks

https://dev.virlo.ai/docs/hooks

### Tracking

https://dev.virlo.ai/docs/tracking

### Satellite / lookups

https://dev.virlo.ai/docs/satellite

### Data Intelligence

https://dev.virlo.ai/docs/data-intelligence

### Webhooks

https://dev.virlo.ai/docs/webhooks

### MCP

https://dev.virlo.ai/docs/mcp

### Supabase / integrations

Use current developer integration documentation and current OpenAPI/spec links; exact navigation may change.

---

## 98. Legal sources

### Terms of Service

https://virlo.ai/legal/terms-of-service

Current task review observed Terms updated 2026-12-07.

### Privacy

https://virlo.ai/legal/privacy-policy

### Acceptable Use

https://virlo.ai/legal/acceptable-use

---

# PART XXV — FINAL R2 DECISION

## 99. Facts established

R2 establishes that Virlo is not vaporware or merely a dashboard.

It has:

- a large active API surface;
- cross-platform data;
- managed research agents;
- explicit current trend surfaces;
- sounds;
- hooks;
- creator/video deep analysis;
- tracking;
- raw reads;
- webhook/export infrastructure;
- MCP.

It is technically capable of replacing a significant amount of bespoke trend-data infrastructure.

---

## 100. Facts not established

R2 does **not** establish that Virlo is superior to Vitreum's self-managed path.

It does not establish acceptable quality for:

- Persian;
- Iran;
- Shiraz;
- local beauty-business discovery;
- Persian hooks/transcription;
- exact Instagram audio applicability.

Those are the decisive product-fit unknowns.

---

## 101. Cost conclusion

At <=5 customers, Virlo's cost can be low enough that **cost alone is not a reason to reject it**.

A disciplined weekly/shared pattern can be tens of dollars per month.

A naïve daily Data Intelligence pattern can rise into hundreds.

Infrastructure burden is far lower than building all cross-platform intelligence in-house.

---

## 102. Integration conclusion

If later selected:

- use it behind a provider adapter;
- log cost per call;
- preserve vendor metric semantics;
- cache aggressively;
- keep official own-account data separate;
- keep a self-managed fallback;
- never expose Virlo's raw vendor score as Vitreum product truth.

---

## 103. Purchase conclusion

No purchase was made in R2.

A fresh developer account has zero credits and cannot generate an API key.

The current minimum top-up is $10.

Therefore a true live paid-data benchmark requires a future explicit owner approval.

R2 is complete without fabricating that evidence.

---

## 104. Input to R5

R5 can now compare:

### Self-managed path

From R3/R4:

- low recurring cash cost;
- higher protocol/maintenance burden;
- strong control;
- potentially better Persian/local specialization.

### Virlo path

From R2:

- low infrastructure burden;
- broad cross-platform coverage;
- ready-made trend/sound/hook/tracking intelligence;
- modest startup cost;
- unknown Persian/Iran fit;
- vendor dependence;
- paid live benchmark still needed for final quality confidence.

The next decision should be architectural, not ideological:

> use the minimum number of systems necessary to obtain high-quality, current, explainable evidence for each customer.
