# Vitreum Growth Coach — R5 Provider-Independence and Outlier Reliability Assessment

Date: 2026-12-10  
Branch: `task/p1-07-1-growth-coach`  
Shrimp: `090c2ee1-f84c-46f0-bb93-1e7811c978f4`  
Status: **Research only — no Scout implementation, no live Instagram writes, no provider purchase, no Gate-B architecture freeze**

---

## 1. Question

This task answers one concrete product/architecture question:

> Can Vitreum's self-managed Scout/outlier pipeline make Growth Coach independent of external trend-data providers, and if yes, what must Vitreum itself build and maintain for that claim to be true?

The required answer is not binary unless we define "independence" precisely.

This document therefore separates:

1. **raw acquisition independence** — can Vitreum obtain the public Instagram evidence itself?
2. **trend-inference independence** — can Vitreum turn raw observations into defensible outlier/trend evidence itself?
3. **historical-intelligence independence** — can Vitreum build velocity/lifecycle/audio history itself?
4. **media-understanding independence** — can Vitreum identify hooks/scenarios/edit patterns without a trend-data vendor?
5. **cross-platform independence** — can Vitreum cover TikTok/YouTube as well as Instagram without a managed data vendor?
6. **operational independence** — can the system stay reliable enough for <=5 customers without disproportionate maintenance?

The result must also distinguish:

- what R2-R4 **proved**;
- what can be **derived architecturally** from those mechanisms;
- what remains **unbenchmarked**;
- what is only a **heuristic**.

---

## 2. Evidence labels

### `SOURCE-PROVEN`

Verified from current Vitreum source/tests or a pinned upstream implementation inspected in R3/R4.

### `UPSTREAM-DOCUMENTED`

Documented by current upstream project/vendor documentation.

### `CURRENT-BREAKAGE-EVIDENCE`

Recent observed issue/changelog evidence showing real protocol churn.

### `PROVIDER-DOCUMENTED`

Current managed-provider capability documented by Virlo and inspected in R2.

### `BROWSER-TESTED`

Directly observed in R2 through Developer Browser.

### `MECHANISM-PROVEN`

The acquisition or calculation mechanism is concretely known and traceable, even if its product usefulness is not yet benchmarked.

### `ARCHITECTURE-INFERENCE`

A conclusion derived from proven mechanisms and current Vitreum constraints.

### `HEURISTIC`

A useful but non-authoritative ranking/threshold rule that must not become product truth without outcome validation.

### `NOT-LIVE-BENCHMARKED`

The mechanism is known, but current live Instagram/Persian/local precision/recall has not been measured in this research program.

---

## Binding owner decision — 2026-12-10

The owner explicitly rejected multi-path/fallback acquisition for Growth Coach because it increases implementation and operating complexity.

This decision supersedes every fallback/provider-seam recommendation elsewhere in R3-R5 for Phase-1 Coach public Instagram acquisition.

The selected direct path is:

```text
one disposable general-purpose Scout account
  -> instagrapi/private-mobile structured acquisition only
  -> normalized Vitreum evidence history
  -> Vitreum trend/outlier logic
  -> central managed AI for selected media understanding
```

Explicitly rejected as Coach acquisition fallbacks:

- Browser/DOM crawling;
- browser-minted web REST/GraphQL as a second acquisition path;
- Virlo or another managed trend-data provider as fallback;
- automatic provider switching;
- multi-provider/provider-polymorphic routing for Phase 1.

The existing Vitreum Browser remains a separate product capability for its existing customer-facing Advanced/second-login responsibilities; it is not a backup acquisition route for Coach.

Failure policy for Coach acquisition is therefore simple: if the selected instagrapi path fails, the job fails or pauses visibly and that same path is repaired/upgraded/re-authenticated. The system does not silently switch transport/provider.

This is an owner decision, not a research hypothesis. Later Growth Coach tasks must preserve this single-path constraint unless the owner explicitly changes it.

---

# PART I — EXECUTIVE ANSWER

## 3. Short answer

### 3.1 Can Vitreum eliminate an external trend-data provider for Phase-1 Instagram Growth Coach?

**Yes — technically.**

For an Instagram-first Growth Coach with <=5 customers, no external **trend-data provider** is strictly required to obtain the core raw evidence needed for:

- niche/account discovery;
- related/suggested creator discovery;
- creator recent Reels/posts;
- Reel search;
- hashtag discovery;
- location discovery;
- Explore/Reels candidate discovery;
- comments;
- public engagement metrics;
- public creator metrics;
- audio/track IDs and attached metadata where exposed;
- audio-page/pivot reads where exposed;
- repeated observations over time.

Evidence basis:

- R3 traced these surfaces through current `instagrapi` / private-mobile methods and browser/web fallbacks.
- R4 traced a second independent self-managed pattern: browser-authenticated web session -> structured REST/GraphQL reads -> normalization.
- Current `instagrapi` 3.2.26 was released 2026-12-05 and its changelog continues to show active protocol adaptation.

Classification:

`MECHANISM-PROVEN + UPSTREAM-DOCUMENTED`

### 3.2 Does the existing 3x outlier workflow make Vitreum provider-independent by itself?

**No.**

The upstream 3x workflow only proves a bounded competitor swipe mechanism:

```
public engagement = likes + comments
baseline = account median public engagement
outlier_multiple = post engagement / account median
candidate if multiple >= 3
```

It does **not** provide:

- trend recurrence across independent creators;
- velocity;
- first-seen / last-seen;
- lifecycle;
- format-aware baselines;
- audio adoption history;
- niche-relative baselines;
- robust multilingual hook understanding;
- scenario recognition;
- video/edit understanding;
- own-account outcome causality.

Therefore:

> self-managed acquisition is provider-independent; the simple upstream outlier heuristic is not a complete Trend Intelligence system.

Classification:

`SOURCE-PROVEN + HEURISTIC`

### 3.3 Can Vitreum build the missing intelligence itself?

**Yes. None of the missing Trend Intelligence layers fundamentally require a trend-data provider.**

They require:

- persistent observation history;
- robust relative-performance calculations;
- recurrence clustering;
- time-series/velocity;
- audio history;
- semantic/visual fingerprints;
- central managed multimodal AI for selected candidates;
- job scheduling and provenance.

These are engineering work, not proprietary provider-only capabilities.

### 3.4 Then why would Virlo or another provider still be useful?

Because a provider can buy back engineering/operations time.

Virlo currently packages:

- cross-platform normalization;
- Content Trends;
- Topic Trends;
- curated trend lifecycle;
- 30-day trend history;
- sounds history;
- hook corpus;
- creator/video tracking;
- creator deep lookups;
- managed jobs;
- webhooks/export;
- Data Intelligence.

A provider is therefore a **shortcut and resilience option**, not a mandatory source of truth.

### 3.5 Final R5 answer

For Phase 1:

> **Vitreum can be independent of external trend-data providers for Instagram-first Trend/Content Intelligence, provided it builds its own evidence history, lifecycle logic, audio history, recurrence clustering and selective media understanding.**

However:

> **Vitreum cannot claim provider-independent Trend Intelligence if it only implements the upstream 3x engagement swipe.**

And:

> **Cross-platform parity with a managed provider is not free; without a provider, Vitreum must separately build and maintain TikTok and YouTube acquisition plus normalization.**

---

# PART II — WHAT "PROVIDER-INDEPENDENT" DOES AND DOES NOT MEAN

## 4. Independence is not platform independence

A self-managed Scout still depends on Instagram itself.

It is independent of a **third-party trend-data reseller/provider**, not independent of:

- Instagram protocol changes;
- Instagram account/session state;
- Instagram recommendation personalization;
- the public metrics Instagram exposes.

This distinction matters.

---

## 5. Independence is not official-data independence

Customer first-party truth should still come from:

- Zernio / official Instagram connectivity;
- provider-native account/content Insights;
- Vitreum's own outcome history.

That is not the same problem as public trend discovery.

R5 does **not** recommend replacing Zernio with a Scout.

---

## 6. Independence is not AI-provider independence

The project direction already rejects local models for Coach.

Scenario/hook/video understanding should use Vitreum's central managed AI Runtime.

That is an AI/model dependency, not a trend-data dependency.

A self-managed trend stack can therefore still be "trend-data-provider independent" while using managed AI.

---

# PART III — INPUT EVIDENCE FROM R2-R4

## 7. R2 — managed-provider baseline

R2 established current Virlo capabilities including:

- 171 OpenAPI operations across 155 paths;
- Content Research Agents;
- Content Trends;
- Topic Trends;
- sounds;
- hooks;
- raw public platform reads;
- creator/video tracking;
- Satellite deep lookups;
- creator-relative outlier analysis;
- MCP;
- webhooks;
- export/sync;
- Data Intelligence.

R2 also established:

- new account starts with 0 API credits;
- API-key generation is disabled until credits are purchased;
- minimum observed top-up is $10;
- public playground replays recorded sample JSON and is not a live free API trial;
- Persian/Iran/Shiraz quality is not proven.

R2 conclusion:

> provider value is mainly managed intelligence/infrastructure, not unique access to product truth.

---

## 8. R3 — self-managed acquisition baseline

R3's Phase-1 self-managed recommendation:

```
1 general disposable Scout account
        |
        +-- instagrapi structured reads
        |
        +-- explicit search / related / hashtag / location / creator media
        |
        +-- Explore/Reels as secondary personalized evidence
        |
        +-- existing Vitreum Browser/CDP
              for auth, verification, browser-only gaps, protocol repair
```

R3 specifically found self-managed coverage for:

- account search;
- related/suggested profiles;
- category recommendations;
- Reel search;
- Explore Reels;
- creator clips;
- hashtag Reels;
- locations;
- comments;
- public metrics;
- media metadata;
- music/Track metadata;
- audio pivots;
- native browser audio pages.

R3 also documented active 2026 protocol churn.

---

## 9. R4 — exact open-source outlier truth

Pinned upstream:

`proyecto26/instagram-ai-plugin@d793e5995b583fe220c934bddd2b810b0f654bac`

The actual workflow is:

```
browser session
  -> direct structured Instagram web reads
  -> selected competitor accounts
  -> normalize posts
  -> public engagement = likes + comments
  -> median baseline per account
  -> >=3x candidate filter
  -> first caption line as hook candidate
  -> static English hook regex taxonomy
```

R4 explicitly proved it does **not** use:

- views in its swipe threshold;
- reach;
- impressions;
- saves;
- shares/sends;
- watch time;
- retention;
- profile visits;
- follows from post.

This is critical to R5.

---

# PART IV — CAPABILITY-BY-CAPABILITY INDEPENDENCE TEST

## 10. Niche/account discovery

### Self-managed

Available mechanisms:

- account search;
- top search;
- suggested profiles;
- "Suggested for you";
- category recommendations;
- related profiles;
- hashtag pivots;
- location pivots;
- follower/following relationships where useful.

Status:

`MECHANISM-PROVEN`

### Provider-backed

Virlo adds:

- indexed creator search;
- semantic search;
- similar creators/affinity;
- cross-platform normalization;
- managed historical library.

### Independence verdict

**Independent for Instagram.**

A provider can improve convenience and cross-platform breadth, but no managed provider is required to construct an Instagram niche graph.

### Remaining self-build work

Vitreum still needs to rank discovered accounts by:

- topic fit;
- audience/JTBD fit;
- language;
- geo;
- recency;
- expertise;
- relationship value;
- brand safety;
- content compatibility.

That ranking is product logic and should be Vitreum-owned either way.

---

## 11. Creator/post/Reel acquisition

### Self-managed

Strong current options:

1. `instagrapi` private/mobile API;
2. browser-minted web session + structured web REST/GraphQL;
3. Browser/page-context reads for gaps;
4. downloader/backfill utilities for media when needed.

Status:

`MECHANISM-PROVEN`

### Provider-backed

Virlo can return normalized public TikTok/YouTube/Instagram data at low per-call cost.

### Independence verdict

**Independent for Instagram.**

Managed provider is an operational convenience.

---

## 12. Explore/Reels recommendation feed

### Self-managed

The actual Instagram account can access:

- Explore;
- Reels recommendation feed;
- native UI recommendation surfaces.

A Browser can observe exactly what the Scout account sees.

### Limitation

Recommendation feed is personalized.

One account researching unrelated verticals becomes a mixed-interest sensor.

### Independence verdict

**Independent, but not globally objective.**

A provider does not magically turn a personalized feed into universal truth either.

The product must record:

`personalized_surface = true`

and never equate it with global trend evidence.

---

## 13. Hashtag discovery

### Self-managed

R3 confirmed hashtag top/recent/Reel surfaces.

### Provider-backed

Provider may add:

- normalized analytics;
- historical comparisons;
- cross-platform hashtags.

### Independence verdict

**Independent for raw Instagram hashtag evidence.**

Historical hashtag intelligence must be built internally if needed.

---

## 14. Location/local discovery

### Self-managed

Private/mobile and Browser surfaces support location search/media.

### Provider-backed

Virlo exposes Places beta, but R2 did not prove Shiraz/Iran quality.

### Independence verdict

**Self-managed is at least as strategically important for Persian/local use because provider coverage is unproven.**

No provider is required.

---

## 15. Comments and public engagement

### Self-managed

Can read:

- likes where public;
- comments;
- comment text;
- media metadata.

### Missing public metrics

A Scout cannot assume access to:

- private reach;
- saves;
- sends;
- watch time;
- retention.

But a provider also cannot manufacture true creator-private Insights for arbitrary competitors.

### Independence verdict

**Independent for public engagement evidence.**

Official own-account metrics remain a separate first-party source.

---

# PART V — OUTLIER RELIABILITY

## 16. The upstream 3x rule

Exact mechanism:

```
E = likes + comments
M = median(E over sampled posts from same creator)
R = E_post / M

candidate if R >= 3
```

Minimum-sample warning in the upstream workflow:

- fewer than roughly six posts is considered too thin.

Status:

`SOURCE-PROVEN`

---

## 17. What is good about relative-to-creator outliers

Relative performance is materially better than a universal threshold such as:

- 100k views;
- 700k views;
- 10k likes.

Why:

1. creator scale differs;
2. audience size differs;
3. niche size differs;
4. small creators can have true breakout posts;
5. median is less distorted by one huge hit than mean.

This principle should be retained.

---

## 18. Why 3x is not product truth

The number 3 has not been established as:

- Instagram's algorithmic threshold;
- a causal discovery threshold;
- a universally optimal statistical cut;
- a threshold valid across all formats;
- a threshold valid across all account sizes.

It is a practical swipe-file cutoff.

Classification:

`HEURISTIC`

---

## 19. Metric problem: likes + comments

`likes + comments` is not distribution.

Failure modes:

- comments can spike from controversy;
- likes may be hidden;
- sends can matter more for non-follower distribution;
- views/reach may diverge from public engagement;
- a long educational carousel and a short Reel behave differently;
- audience size and post format affect engagement norms.

Therefore:

> a high engagement multiple is a useful candidate signal, not a trend label.

---

## 20. Sample problem

A median from six or eight posts can move substantially when:

- the sample contains multiple old hits;
- the account recently changed content style;
- different formats are mixed;
- one campaign period dominates;
- hidden-like posts are excluded.

A future Vitreum record must retain:

```
baseline_metric
baseline_value
baseline_sample_size
baseline_window
format
post_age
source
observed_at
```

---

## 21. Recency problem

A creator can have a 5x post from six months ago.

That is an outlier.

It is not necessarily a current trend.

Therefore outlier scoring must be separate from trend freshness.

---

## 22. Velocity problem

One snapshot cannot tell whether a Reel is:

- accelerating;
- peaking;
- plateaued;
- declining.

Velocity requires repeated observations.

A self-managed system must store time series such as:

```
post_id
observed_at
views
likes
comments
other_public_metrics
```

when those fields are available.

---

## 23. Format problem

The creator's normal Reel may have different performance from their normal:

- carousel;
- static image;
- Story;
- collaboration post.

Future baseline should prefer format-compatible comparisons when sample size permits.

---

## 24. Niche-relative problem

A creator-relative breakout can still be weak relative to the niche.

A stronger future evidence model should combine:

1. creator-relative outlier;
2. niche-relative outlier;
3. recency;
4. independent-creator recurrence;
5. velocity.

No one component alone should be called "trend truth."

---

# PART VI — PROPOSED OUTLIER EVIDENCE MODEL

## 25. Do not freeze a universal formula in R5

R5 is research, not Gate-B contract freeze.

The following is the evidence structure that should be tested later, not a final scoring formula.

---

## 26. Creator-relative evidence

Record:

```
CreatorRelativeEvidence
  subject_post_id
  metric
  numerator
  baseline_type
  baseline_value
  sample_size
  window
  format
  multiple
  percentile_if_available
  robust_z_if_valid
  observed_at
```

Possible metrics:

- views;
- public engagement;
- view-to-follower proxy;
- comment rate;
- like rate.

Only use fields actually observed.

---

## 27. Robust statistics option

A future evaluator can consider:

- median;
- median absolute deviation (MAD);
- percentile rank;
- log-transformed ratios.

Example conceptual robust score:

```
z_robust = (x - median) / (1.4826 * MAD)
```

But:

- this fails when MAD is zero;
- small sample sizes are unstable;
- different formats may need separate baselines.

Therefore R5 does not adopt a fixed robust-z threshold.

---

## 28. Niche-relative evidence

Compare a candidate against comparable posts from independent creators in the same research lane.

Keep:

```
niche
language
geo
format
window
creator_count
post_count
metric
candidate_percentile
```

---

## 29. Recurrence evidence

A trend requires repetition.

Minimum record:

```
pattern_fingerprint
distinct_creators
distinct_posts
first_seen
last_seen
observations
niches
languages
geos
```

The exact minimum number of creators must be benchmarked.

Do not freeze "3 creators" or "10 creators" without data.

---

## 30. Velocity evidence

For a repeated pattern:

```
current_window_creator_count
prior_window_creator_count
growth_ratio
new_creator_count
post_velocity
```

Virlo demonstrates one managed implementation of this idea.

Its current Content Trends documentation uses lifecycle signals such as:

- `new`;
- `rising`;
- `peaking`;
- `fading`;
- `archived`;

with creator counts across rolling weekly windows.

That proves the usefulness of recurrence + time series, not that Vitreum must copy Virlo's exact thresholds.

---

# PART VII — FROM OUTLIER TO TREND

## 31. Required semantic distinction

### `VIRAL_EXAMPLE`

One post materially outperforms its creator baseline.

### `REPEATED_PATTERN`

A content/audio/hook/scenario pattern appears across independent creators.

### `RISING`

Recurrence or adoption is increasing across time windows.

### `SUSTAINED`

The pattern remains active without clear acceleration.

### `DECLINING`

Adoption/velocity falls after prior evidence.

### `INSUFFICIENT_EVIDENCE`

Too few observations, too stale, or inconsistent fields.

This lifecycle can be computed without a provider if Vitreum owns observation history.

---

## 32. Trend fingerprint

A useful trend fingerprint may include:

```
audio_id
audio_title
hook_text
spoken_hook
on_screen_text
topic
scenario
format
shot_structure
edit_pattern
visual_grammar
CTA
language
```

Not every field is available from raw Instagram metadata.

This is where selective media understanding becomes necessary.

---

# PART VIII — AUDIO INDEPENDENCE

## 33. What self-managed collection gives us

R3 found:

- audio attached to observed Reels;
- Track/music metadata;
- audio IDs when exposed;
- native audio pages/pivots;
- videos associated with an audio surface where available.

Status:

`MECHANISM-PROVEN`

---

## 34. What self-managed collection does not automatically give us

It does not automatically produce a global "trending audio database."

To infer audio momentum, Vitreum needs repeated observations:

```
sound_id
observed_at
distinct_reels
distinct_creators
niche
language
geo
first_seen
last_seen
velocity
```

This is an internal time-series problem.

---

## 35. Provider comparison

Virlo currently provides managed:

- trending sounds;
- breakout sounds;
- usage history;
- videos using a sound;
- creator sounds;
- cross-platform sound data.

That is valuable.

But it is not unique access to a mathematically impossible dataset.

It is a prebuilt collection/history/index.

---

## 36. Audio independence verdict

**Yes for Instagram, if Vitreum is willing to build and maintain audio history.**

Provider becomes attractive when:

- global breadth matters;
- cross-platform audio mapping matters;
- we want historical coverage before Vitreum has accumulated its own history.

---

# PART IX — SCENARIO / FORMAT / HOOK INDEPENDENCE

## 37. Raw metadata is insufficient

The R4 upstream workflow treats:

- first caption line as hook candidate;
- media type as basic format.

That does not understand the actual Reel.

For the owner's desired Coach output, Vitreum needs richer understanding:

- first visual event;
- first spoken line;
- first on-screen text;
- before/after structure;
- reveal timing;
- process sequence;
- edit rhythm;
- CTA;
- scenario/meme template.

---

## 38. Can self-managed acquisition supply the media?

Yes, where the platform/session allows media retrieval or browser access.

R3/R4 inspected multiple self-managed download/read paths.

---

## 39. Can Vitreum interpret the media without a trend-data provider?

Yes.

The project direction is:

```
raw candidate
  -> cheap metadata filter
  -> outlier/recurrence filter
  -> selected candidate media
  -> central managed multimodal AI
  -> typed fingerprint
```

No local model is required.

No trend-data provider is required.

---

## 40. Provider advantage

Virlo Data Intelligence and Content Trends pre-package much of this.

Virlo Content Trends currently provides:

- repeatable format descriptions;
- creator counts;
- lifecycle;
- 30-day series;
- example videos;
- recipe/fit concepts.

This is a large shortcut.

---

## 41. Scenario/format independence verdict

**Technically independent, operationally more expensive to build.**

This is a build-vs-buy decision, not an access impossibility.

---

# PART X — HOOK INDEPENDENCE

## 42. Cheap self-managed hook candidate

From metadata:

- first caption line.

Useful as:

- text candidate;
- search seed;
- cheap classifier input.

Not sufficient for Reel hook truth.

---

## 43. Rich hook extraction

For selected videos, central AI can extract:

- spoken hook;
- on-screen hook;
- visual hook;
- promise;
- curiosity gap;
- before/after reveal;
- negative command;
- contrarian framing;
- direct demo.

---

## 44. Provider comparison

Virlo has a large managed hook corpus and trend/search surfaces.

This helps with:

- cold start;
- cross-platform examples;
- template retrieval.

But hook intelligence itself is reproducible from Vitreum-owned observations over time.

---

## 45. Hook independence verdict

**Yes, with slower cold-start learning.**

Provider gives a corpus immediately.

Self-managed gives stronger opportunity for Persian-specific hooks after enough history.

---

# PART XI — CREATOR DISCOVERY INDEPENDENCE

## 46. Explicit creator graph

Self-managed sources can fan out from seeds through:

- related profiles;
- suggested profiles;
- category recommendations;
- search;
- hashtags;
- locations;
- followers/following where useful;
- creator interactions/comments where available.

This can generate a sufficiently rich Phase-1 niche graph.

---

## 47. Personalized-feed creator discovery

Explore/Reels can discover creators that explicit graph/search misses.

But the feed is account-personalized.

R3 recommendation remains:

- one general Scout by default;
- specialized Scout only if controlled benchmark proves meaningful incremental recall.

---

## 48. Provider comparison

A managed provider may offer:

- similar-creator models;
- affinity;
- semantic search;
- indexed creator library.

This is useful, but not a hard dependency for Instagram.

---

# PART XII — FRESHNESS AND LIFECYCLE

## 49. Self-managed freshness

For explicit public reads, freshness is fundamentally controlled by when Vitreum asks Instagram.

A self-managed collector can be fresh.

The challenge is scheduling and repeat observation, not inability to query.

---

## 50. Provider freshness

Virlo currently documents different freshness per surface.

Examples:

- Content Trends refreshed hourly;
- Topic emerging trends roughly every two hours;
- raw reads at request time;
- agents according to run schedule;
- tracking according to tracking schedule.

Provider freshness is therefore also a job-design problem.

---

## 51. Historical cold-start

This is one area where providers have a real startup advantage.

If Vitreum starts collecting today, it has no previous 30-day internal history.

A provider may already have:

- historical trend series;
- sound history;
- creator histories;
- indexed older posts.

### Independence implication

Provider independence is technically possible from day one, but confidence in lifecycle improves as Vitreum accumulates history.

For cold start, Vitreum can:

1. backfill recent creator posts where available;
2. begin repeated snapshots;
3. use lower-confidence labels until enough history exists;
4. optionally use provider data as temporary enrichment.

No provider should be silently promoted to product truth merely because it has longer history.

---

# PART XIII — BREAKAGE AND RELIABILITY

## 52. Self-managed private/mobile breakage

R3 found active `instagrapi` maintenance through December 2026.

Recent changes include:

- transport;
- place lookup fallback;
- web search;
- login diagnostics;
- Reels/Clips behavior;
- GraphQL/search response repair.

This is direct evidence that the protocol moves.

Classification:

`CURRENT-BREAKAGE-EVIDENCE`

---

## 53. Web/GraphQL breakage

R3/R4 documented current breakage classes:

- persisted `doc_id` rotation;
- variable contract changes;
- response-shape changes;
- endpoint retirement;
- 200 responses containing GraphQL errors;
- login redirects;
- rate limits.

---

## 54. DOM breakage

DOM crawling adds:

- selector changes;
- layout changes;
- lazy-loading state;
- navigation state;
- modal overlays;
- one-slot Browser contention.

Therefore DOM should not be primary structured acquisition.

---

## 55. Provider breakage is shifted, not eliminated

A managed provider also depends on Instagram/TikTok/YouTube.

When upstream breaks:

- provider fixes it;
- customer sees outage/stale data/error.

The maintenance burden moves from Vitreum to vendor.

That is useful, but it is not fundamentally different data physics.

---

## 56. Reliability architecture for self-managed mode — superseded by owner decision

R3/R4 showed that layered fallback is technically possible, but the owner explicitly rejected that architecture for Phase 1 because the additional transports/providers increase complexity and maintenance surface.

The accepted reliability model is now single-path:

```
instagrapi/private-mobile structured acquisition
  -> success: normalize and continue
  -> failure: fail/pause explicitly, repair or upgrade the same path, then resume
```

There is no automatic second transport, Browser acquisition fallback, web-GraphQL fallback or managed-provider fallback.

---

## 57. Fail-closed signals

A self-managed research loop must stop on:

- checkpoint;
- login required;
- feedback required;
- rate limit;
- unexpected schema;
- wrong account/session identity.

Do not blindly retry through account restriction states.

---

## 58. Protocol provenance

Every observation should carry:

```
source_method
parser_version
session_version
observed_at
raw_source_ref
```

This lets Vitreum detect when a parser/protocol change coincides with data-shape changes.

---

# PART XIV — SCALE TO <=5 CUSTOMERS

## 59. Why <=5 is a favorable scale

The owner explicitly prioritizes:

- low infrastructure;
- low cost;
- low build risk;
- early startup scale.

R3 already showed that one general Scout can serve multiple research lanes when explicit acquisition is primary.

---

## 60. No browser farm required

Phase-1 self-managed mode does not require:

- one Chrome per customer;
- one Scout per customer;
- one Scout per language;
- a proxy pool by architectural necessity;
- Android device farm;
- separate crawler cluster;
- local GPU;
- duplicate SQLite/history service.

---

## 61. Existing infrastructure reuse

Use existing:

- PostgreSQL;
- job/outbox infrastructure;
- central AI Runtime;
- Vitreum Browser lower-level profile/CDP machinery;
- observability.

Do not create a parallel micro-stack just for Scout.

---

## 62. One logical Browser slot

Current Vitreum Browser has one logical active customer runtime slot.

Therefore:

- routine Scout reads should not depend on always-on Chrome;
- Browser should be for auth, challenge repair, UI verification and web-only gaps;
- structured direct reads should do routine acquisition.

If later contention is measured, a separate Scout runtime can be considered.

Do not prebuild it.

---

## 63. Account count

Recommended default:

`Scout-0 = one general disposable collector`

Add specialized Scout accounts only if a benchmark proves that a personalized recommendation lane finds materially useful unique candidates.

The correct scaling variable is **unique acquisition value**, not customer count.

---

# PART XV — MAINTENANCE COST

## 64. Direct provider bill

Self-managed Instagram acquisition:

- open-source library bill: $0;
- existing Browser infrastructure reused;
- no third-party trend-data request billing.

Environment-specific account/proxy costs are not assumed.

---

## 65. Engineering/operations cost

Self-managed requires ongoing work in these classes:

### Session/account

- login;
- challenge;
- session restore;
- disposable-account replacement if needed.

### Private/mobile protocol

- dependency upgrades;
- changed response fields;
- changed search/Reels behavior;
- device/login behavior.

### Web fallback

- operation IDs;
- variables;
- page tokens;
- response schemas.

### Trend system

- scheduling;
- history;
- dedupe;
- clustering;
- lifecycle;
- data quality.

### Media understanding

- selective media download/access;
- AI cost;
- schema validation;
- caching.

---

## 66. Provider cost

R2 showed that for <=5 customers, managed provider spend can plausibly stay in the tens of dollars per month under disciplined schedules.

Therefore:

> the economic case for self-managed is not primarily "save $30."

The real case is:

- control;
- Persian/local specialization;
- avoiding vendor lock-in;
- owning evidence semantics;
- avoiding dependency on provider coverage gaps.

---

## 67. When provider is cheaper in total cost of ownership

A provider can be cheaper if self-managed requires frequent emergency protocol work.

Examples:

- weekly breakage;
- multiple Scout accounts;
- heavy cross-platform coverage;
- deep media enrichment on large volume;
- large historical backfill.

At <=5 customers, this must be measured, not assumed.

---

# PART XVI — PROVIDER-BACKED VS SELF-MANAGED DATA MATRIX

## 68. Core comparison

| Capability | Self-managed Instagram | Virlo/managed | Self-build required for parity? | External provider strictly required? |
|---|---|---|---|---|
| Creator search | yes | yes | no | no |
| Related/suggested accounts | yes | similar/affinity | ranking only | no |
| Reel search | yes | yes | no | no |
| Creator recent Reels | yes | yes | no | no |
| Explore/Reels personalized feed | yes | not equivalent | labeling/history | no |
| Hashtag media | yes | yes | no | no |
| Location media | yes | Places beta | no | no |
| Comments | yes | raw read | no | no |
| Public likes/comments | yes | normalized | no | no |
| Public views where exposed | surface-dependent | normalized where available | normalization | no |
| Audio attached to Reel | yes | yes | no | no |
| Audio pages/pivots | yes where surface works | yes | fallback/history | no |
| Trending audio history | not automatic | yes | **yes** | no |
| Creator-relative outlier | can compute | yes | **yes, own semantics** | no |
| Niche-relative outlier | can compute | provider partial | **yes** | no |
| Trend recurrence | raw evidence only | Content Trends/agents | **yes** | no |
| Trend lifecycle | no automatic | yes | **yes** | no |
| 30-day trend history | only after collecting/backfill | yes | **yes** | no |
| Hook text | cheap caption candidate | corpus | **yes for rich hook** | no |
| Spoken/on-screen/visual hook | media + AI | Data Intelligence | **yes** | no |
| Scenario/format | media + AI | Content Trends/Data Intelligence | **yes** | no |
| Edit pattern | media + AI | enrichment | **yes** | no |
| Creator/video tracking | repeated jobs | managed tracking | **yes** | no |
| Webhooks/export | existing internal jobs | vendor-managed | internal integration only | no |
| TikTok | separate collector needed | yes | **yes** | no, but build needed |
| YouTube Shorts | separate collector needed | yes | **yes** | no, but build needed |
| Own account Insights | Zernio/official | not primary source | already external official | trend provider no |
| Persian/local specialization | potentially strong | unproven | own tuning | no |

---

# PART XVII — WHAT A PROVIDER ACTUALLY BUYS

## 69. Managed history

The provider may already have observations from before Vitreum existed.

Value:

- cold-start lifecycle;
- historical comparisons;
- sound adoption history.

---

## 70. Cross-platform normalization

Provider normalizes:

- TikTok;
- Instagram;
- YouTube.

Self-managed must implement each platform independently.

---

## 71. Curated trend semantics

Virlo Content Trends currently provides:

- human-reviewed formats;
- lifecycle;
- creator counts;
- series;
- recipes;
- examples.

This saves product/research effort.

---

## 72. Prebuilt corpus

Provider may already have:

- hook corpus;
- sound corpus;
- creator index;
- trend library.

Self-managed starts with less history.

---

## 73. Operational shielding

Provider absorbs:

- protocol repairs;
- crawler scaling;
- provider-specific retries;
- some normalization work.

This is the biggest practical provider value.

---

# PART XVIII — WHAT A PROVIDER CANNOT OWN FOR VITREUM

## 74. Customer truth

Provider cannot replace:

- customer first-party Insights;
- customer goals;
- customer capacity;
- customer brand constraints;
- customer previous experiment outcomes.

---

## 75. Vitreum trend semantics

Provider should not dictate what Vitreum means by:

- outlier;
- repeated pattern;
- rising;
- sustained;
- declining;
- confidence.

Those must be canonical Vitreum semantics.

---

## 76. Persian/local relevance

Even a broad provider cannot substitute for proving:

- Shiraz relevance;
- Persian language nuance;
- local business graph fit;
- Iranian creator ecosystem relevance.

---

## 77. Learning loop

Provider can give evidence.

Vitreum must learn:

```
recommendation
  -> customer executes
  -> first-party outcome
  -> compare to expectation
  -> update customer strategy
```

That is the product moat.

---

# PART XIX — FAILURE MODES

## 78. Self-managed failure: private API route disappears

Mitigation:

- upgrade upstream library;
- switch logical operation to web fallback;
- Browser/CDP inspect current behavior;
- fail with explicit missing capability.

Do not silently substitute stale fields.

---

## 79. Self-managed failure: Scout challenge/login

Mitigation:

- pause jobs;
- Browser reauth/challenge flow;
- replace disposable Scout if necessary;
- keep customer profiles separate.

---

## 80. Self-managed failure: personalized feed contamination

Mitigation:

- treat Explore as secondary evidence;
- explicit search/graph remains primary;
- optional specialized research-lane Scout only after benchmark.

---

## 81. Self-managed failure: hidden likes

Mitigation:

- do not compute likes+comments outlier for that post;
- use another available metric only if semantically explicit;
- mark insufficient evidence.

Never impute fake likes.

---

## 82. Self-managed failure: format-mixed baseline

Mitigation:

- prefer same-format baseline;
- otherwise record mixed-format comparator;
- lower confidence.

---

## 83. Self-managed failure: no historical velocity yet

Mitigation:

- classify as viral example / insufficient lifecycle evidence;
- continue observing;
- do not label "rising" without time-series support.

---

## 84. Self-managed failure: audio ID instability/missing field

Mitigation:

- combine platform sound ID, title/artist, Reel references and browser audio URL where available;
- preserve raw source;
- avoid irreversible dedupe on title alone.

---

## 85. Self-managed failure: AI semantic disagreement

Mitigation:

- typed output;
- evidence references;
- confidence;
- versioned prompt/model;
- allow unknown/abstain;
- cache source media/fingerprint evidence.

---

## 86. Provider failure: outage/stale provider library

Mitigation:

- provider-neutral adapter;
- self-managed fallback;
- explicit freshness;
- do not block Coach if one provider is unavailable.

---

# PART XX — WHAT STILL REQUIRES AN EXTERNAL PROVIDER?

## 87. External trend-data provider

For Instagram-first Phase 1:

**Nothing is strictly mandatory.**

All core trend evidence can be acquired or derived self-managed, with the build work described above.

---

## 88. Official own-account provider

Still needed for official first-party data.

In current Vitreum:

- Zernio / official platform integration remains the correct own-account plane.

This is not a trend-data-provider dependency.

---

## 89. Managed AI

Still needed under current product direction for rich media understanding.

This is not a trend-data-provider dependency.

---

## 90. Cross-platform data

If the owner requires strong TikTok + YouTube + Instagram parity immediately:

Two choices exist:

### A. managed provider

Fastest/lowest build burden.

### B. self-build collectors

Still provider-independent, but more engineering/maintenance.

Therefore cross-platform does not **require** a provider; it changes the build-vs-buy economics.

---

# PART XXI — MINIMUM PROVIDER-INDEPENDENT PHASE-1 STACK

## 91. Research recommendation

Not a Gate-B freeze.

```
Zernio / official
  -> own-account truth only

Scout-0 disposable Instagram account
  -> instagrapi structured reads
  -> explicit search/related/hashtag/location/creator media
  -> Explore/Reels secondary personalized sensor

Vitreum Browser/CDP
  -> Scout login/repair
  -> native UI verification
  -> protocol inspection
  -> browser-only/audio gaps

Web structured fallback
  -> REST / GraphQL / embedded JSON when needed

PostgreSQL evidence history
  -> raw observations
  -> time-series snapshots
  -> audio history
  -> pattern fingerprints
  -> provenance

Trend evaluator
  -> creator-relative evidence
  -> niche-relative evidence
  -> recurrence
  -> velocity
  -> lifecycle

Central AI Runtime
  -> selected media understanding
  -> hooks
  -> scenarios
  -> edit/visual fingerprints

Coach
  -> customer-specific recommendation
  -> experiment
  -> next-cycle learning
```

No external trend-data provider is mandatory in this design.

---

# PART XXII — PROVIDER-OPTIONAL ARCHITECTURE

## 92. Keep a provider seam anyway

Even if Phase 1 launches self-managed, keep:

```
TrendEvidenceProvider
```

with implementations such as:

```
SelfManagedInstagramProvider
VirloProvider
OtherManagedProvider
```

Why:

- fallback;
- benchmarking;
- temporary cold-start history;
- cross-platform expansion;
- commercial flexibility.

Provider independence is stronger when the product can add/remove providers without changing Coach semantics.

---

# PART XXIII — RELIABILITY / CONFIDENCE MODEL

## 93. Suggested evidence tiers

A future Coach can rank evidence roughly as:

1. customer first-party official outcome;
2. repeated self-managed public observation;
3. multiple independent creators with consistent pattern;
4. provider-curated trend evidence;
5. one creator outlier;
6. personalized Scout feed candidate;
7. practitioner heuristic/anecdote.

The exact numeric weighting is not frozen in R5.

---

## 94. Why provider-curated evidence is not automatically superior

Provider curation may be:

- global rather than local;
- English-biased;
- delayed;
- opaque;
- based on vendor-specific thresholds.

For Persian/local customers, repeated self-managed local evidence may be more relevant.

---

# PART XXIV — MAINTENANCE DECISION FRAMEWORK

## 95. Keep self-managed as primary if

Measured operation shows:

- acceptable discovery precision;
- acceptable Persian/local recall;
- manageable protocol incidents;
- history jobs stay reliable;
- provider results add little unique evidence;
- browser contention stays low.

---

## 96. Add managed provider if

Measured operation shows:

- repeated self-managed outages;
- substantial missing cross-platform evidence;
- provider produces high-value unique trends;
- provider historical audio/trend coverage materially improves decisions;
- engineering maintenance exceeds provider cost by a meaningful margin.

---

## 97. Provider should not be adopted merely because

- it has a large endpoint count;
- it calls something "AI";
- it has a dashboard;
- it returns a "viral score";
- it is cheaper than one engineering hour in isolation.

The decision should be based on incremental evidence value and operational TCO.

---

# PART XXV — REQUIRED BENCHMARK BEFORE FINAL ARCHITECTURE

## 98. Same-seed comparison

Use the same Persian beauty/hair-color seeds against:

### Self-managed A

- account search;
- related/category accounts;
- Reel search;
- creator recent Reels;
- hashtag;
- location;
- audio pivots.

### Self-managed B

- personalized Explore/Reels Scout.

### Managed C

- provider search/agent/trend/sound/creator surfaces if a paid benchmark is authorized.

---

## 99. Metrics

Measure:

```
precision_at_k
unique_relevant_candidates
duplicate_rate
freshness
field_completeness
Persian_quality
Shiraz_local_relevance
audio_identity_completeness
creator_graph_quality
latency
maintenance_incidents
operator_minutes
provider_cost
AI_cost
```

---

## 100. Trend-specific benchmark

For each candidate pattern:

- distinct creators;
- distinct posts;
- first seen;
- last seen;
- current-window count;
- prior-window count;
- creator-relative performance;
- niche-relative performance;
- audio recurrence;
- semantic/visual recurrence.

Then ask:

> Did the managed provider find a genuinely useful trend that self-managed evidence did not?

That is the economically meaningful provider test.

---

# PART XXVI — PROVEN VS HEURISTIC MATRIX

## 101. Proven mechanisms

### Proven

- self-managed authenticated Instagram acquisition is feasible;
- structured private/mobile methods expose broad discovery surfaces;
- browser-minted sessions can perform structured web reads;
- Vitreum already has durable Browser/CDP primitives;
- public account-relative median outlier can be computed;
- audio metadata/pivots can be observed;
- observation history can be persisted in existing PostgreSQL infrastructure;
- managed providers already package trend history/lifecycle.

---

## 102. Heuristic / not product truth

### Heuristic

- >=3x median public engagement;
- fixed number of competitor accounts;
- fixed number of posts per account;
- fixed request pacing values from upstream;
- "first caption line = hook";
- static English hook regex;
- one Scout Explore feed = global trend;
- any fixed creator-count threshold for trend;
- any fixed audio-velocity threshold before benchmark.

---

## 103. Not live benchmarked

Still unproven in this research program:

- Persian search recall;
- Shiraz local recall;
- live self-managed response success rate under Vitreum Scout credentials;
- live provider Persian/local quality;
- self-managed vs provider unique-candidate recall;
- exact maintenance incident frequency in production;
- actual per-customer operator burden.

This limitation must remain explicit.

---

# PART XXVII — DIRECT ANSWERS TO R5 ACCEPTANCE QUESTIONS

## 104. Reliability

### Answer

Self-managed can be reliable enough for <=5 customers if:

- structured private/mobile is primary;
- web/Browser fallback exists;
- research jobs stop on account/protocol errors;
- observations are provenance-versioned;
- no always-on DOM crawler is required.

But reliability burden is owned by Vitreum.

Provider shifts that burden to vendor.

---

## 105. Data completeness

### Answer

Self-managed is complete enough for core public Instagram discovery.

It is not automatically complete for:

- historical trend series;
- audio adoption history;
- rich semantic fingerprints;
- cross-platform normalization.

Those must be built.

Private customer Insights remain unavailable for competitors regardless of provider.

---

## 106. Breakage

### Answer

Breakage is real and current.

The most important self-managed risk is not account bans; the owner accepts disposable Scout accounts.

The real risk is protocol maintenance:

- login/device behavior;
- endpoint changes;
- GraphQL contracts;
- schema changes;
- browser-only gaps.

A layered adapter can contain this risk.

---

## 107. Trend inference

### Answer

Raw self-managed data is sufficient to infer trends **only after** Vitreum adds:

- recurrence;
- history;
- velocity;
- lifecycle;
- pattern fingerprinting.

One outlier is not a trend.

---

## 108. Outlier math

### Answer

Retain creator-relative comparison.

Reject a universal 3x threshold as product truth.

Store comparator semantics and test thresholds against outcomes later.

---

## 109. Audio

### Answer

Raw audio identity/pivots can be collected self-managed.

Trend status requires Vitreum-owned history and adoption velocity.

No provider is strictly required.

---

## 110. Scenario/format

### Answer

Raw media can be obtained/self-managed.

Rich scenario/format understanding requires selective multimodal analysis.

No trend-data provider is strictly required; central AI Runtime can perform this.

---

## 111. Creator discovery

### Answer

Strong self-managed coverage exists through search, related, suggested, category, hashtag and location surfaces.

Provider similar-creator/semantic index is useful but optional.

---

## 112. Freshness

### Answer

Self-managed explicit reads can be current at query time.

Lifecycle freshness depends on scheduling/repeated observation.

Provider has managed schedules but is not uniquely fresher by definition.

---

## 113. Scale <=5

### Answer

One general Scout plus structured reads is a credible Phase-1 footprint.

Do not create one Scout/browser per customer unless a benchmark proves personalized-feed incremental value.

---

## 114. Maintenance burden

### Answer

Moderate and real.

Main burden:

- upstream SDK upgrades;
- session/challenge repair;
- web protocol fallback;
- parser/schema repair;
- trend history jobs.

Still substantially lighter than:

- browser farm;
- Android reverse-engineering stack;
- custom mobile protocol;
- local AI stack.

---

# PART XXVIII — FINAL DECISION

## 115. Provider independence verdict

### Verdict A — Instagram raw discovery

**YES — provider-independent.**

### Verdict B — creator-relative outlier candidates

**YES — provider-independent.**

### Verdict C — complete trend lifecycle

**YES, but only after Vitreum builds its own history/recurrence/velocity layer.**

### Verdict D — rich hook/scenario/edit understanding

**YES, with central managed AI over selected self-managed media.**

### Verdict E — global cross-platform trend corpus on day one

**NO, not without either extra self-build work or a managed provider.**

### Verdict F — production maintenance independence

**NO system is maintenance-independent.**

Self-managed means Vitreum owns maintenance.

Managed means vendor owns more of it.

---

## 116. R5 recommendation — amended by owner decision

Phase-1 Coach public Instagram acquisition uses one path only:

```text
one disposable general-purpose Scout
  -> instagrapi/private-mobile structured acquisition
```

There is no managed-provider enrichment path, no Browser/Web-GraphQL acquisition fallback, and no automatic transport/provider switching.

Other systems remain separate by responsibility rather than as fallbacks:

```text
Zernio / official = own-account truth
central AI Runtime = selective semantic understanding of shortlisted media
```

If instagrapi acquisition fails, the job fails or pauses visibly and that same path is repaired/upgraded/re-authenticated before resuming.

This single-path constraint is now an explicit owner decision for later Growth Coach research.

---

## 117. Most important correction

The self-managed path is viable **because the acquisition primitives are strong**, not because a 3x heuristic is sophisticated.

The correct progression is:

```
public acquisition
  -> normalized observations
  -> creator-relative evidence
  -> niche-relative evidence
  -> repeated independent pattern
  -> time-series velocity
  -> lifecycle
  -> customer-specific adaptation
  -> first-party outcome learning
```

That is a defensible Trend/Content Intelligence system.

---

# PART XXIX — SOURCE REGISTER

## 118. Prior Vitreum R2-R4 artifacts

### R2 — Virlo due diligence

`VITREUM_GROWTH_COACH_VIRLO_DUE_DILIGENCE_2026-12-09.md`

Evidence used:

- managed capability inventory;
- pricing;
- Content Trends;
- Topic Trends;
- sounds;
- hooks;
- tracking;
- Data Intelligence;
- raw data;
- Persian/local unknowns;
- self-build blueprint.

### R3 — Self-managed Scout

`VITREUM_GROWTH_COACH_SELF_MANAGED_SCOUT_RESEARCH_2026-12-09.md`

Evidence used:

- one-Scout architecture;
- instagrapi capabilities;
- personalized feed distinction;
- Browser/CDP fallback;
- audio limitation/history requirement;
- breakage evidence;
- <=5-customer footprint.

### R4 — web-session vs second-login

`VITREUM_GROWTH_COACH_WEB_SESSION_VS_SECOND_LOGIN_2026-12-09.md`

Evidence used:

- exact upstream project;
- session/read architecture;
- exact 3x engagement outlier;
- missing metrics;
- hook limitation;
- GraphQL repair;
- reuse boundaries.

---

## 119. Current open-source references

### instagrapi

https://github.com/subzeroid/instagrapi

### current changelog

https://github.com/subzeroid/instagrapi/blob/master/CHANGELOG.md

Fresh external verification on 2026-12-10:

- latest current changelog release inspected: 3.2.26, dated 2026-12-05;
- recent releases continue to include search/location/login/transport fixes.

### proyecto26 Instagram AI Plugin

https://github.com/proyecto26/instagram-ai-plugin

Pinned R4 research commit:

`d793e5995b583fe220c934bddd2b810b0f654bac`

---

## 120. Virlo references used for managed comparison

### Docs

https://dev.virlo.ai/docs

### Content Trends

https://dev.virlo.ai/docs/content-trends

Current documentation describes:

- cross-platform repeatable formats;
- lifecycle;
- creator counts;
- 30-day series;
- hourly refresh;
- example videos.

### Sounds

https://dev.virlo.ai/docs/sounds

Current documentation describes:

- trending;
- breakout;
- usage history;
- sound videos;
- cross-platform sound data.

### OpenAPI

https://api.virlo.ai/openapi.json

R2 observed:

- 171 operations;
- 155 paths;
- active/deprecated families.

---

# PART XXX — OWNER-FACING BOTTOM LINE

## 121. One sentence

> **Yes: Vitreum can run an Instagram-first Trend/Content Intelligence product without an external trend-data provider, but only if it treats self-managed Instagram access as the acquisition layer and builds its own history, recurrence, velocity, audio tracking and semantic pattern layer; the open-source 3x swipe rule alone is nowhere near enough.**

## 122. What is deliberately excluded from Phase 1

The owner has chosen simplicity over optional fallback breadth for Coach public acquisition.

Therefore Phase 1 deliberately excludes:

- managed trend-data providers in the acquisition path;
- Browser/DOM or web-GraphQL backup acquisition;
- provider switching;
- multi-provider routing abstractions.

If later evidence shows the single selected path is insufficient, that becomes a new explicit architecture decision rather than an automatic fallback already built into Phase 1.

## 123. What remains mandatory

For product correctness:

- official own-account truth;
- explicit evidence provenance;
- customer relevance;
- first-party outcome learning;
- trend lifecycle rather than one viral post;
- honest unknown/insufficient-evidence states.

Those remain Vitreum responsibilities whether or not a managed provider is used.
