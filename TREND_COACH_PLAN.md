# Instagram Trend Coach — Historical/Frozen Operational Plan

Status: frozen relative to its original implementation scope; product/provider assumptions require reconciliation with the 2026-10-01 Vitreum product model  
Execution order: historical plan metadata  
Source authority for its original content: `UPSTREAM_SOURCE_LOCK.md`

2026-10-01 integration note:
- HookMyApp should be evaluated here only for customer first-party account/media/insight/publishing evidence;
- public trend discovery remains a separate Scout concern unless current evidence proves a supported replacement;
- any OpenAI/Qwen/model-provider wording later in this file is historical implementation detail, not a canonical Vitreum product dependency;
- current HookMyApp/Product boundary review is `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`.

## 1. Exact product outcome

Trend Coach answers one practical question:

> What is actually viral/trending in a language on Instagram right now, what real Reels prove it, what audio/scenario repeats, and how should I adapt it to my domain?

V1 is language-first only:
- `fa`
- `ar`
- `en`
- any other requested language

Country/geo segmentation is not part of V1. It is not required for the current product goal and adds acquisition complexity without improving the core language-wide answer.

Default continuously monitored language is `fa`. Additional continuously monitored languages are added by one config entry and one dedicated Scout account for that language. An on-demand query can run for any configured Scout language without code changes.

## 2. Final architecture

Trend Coach is an internally independent scheduled subsystem with its own Python namespace, state store, scheduler and lifecycle, but it is NOT a second public MCP product. All user-facing Trend Coach operations are registered on the existing `goose-video-studio` MCP and governed by the same `instagram-reel-producer` Skill. Video Studio consumes Trend Coach evidence directly through this unified public surface; internal separation exists only where lifecycle/state ownership differs.

```text
scheduled local runner
(default 60 minutes; configurable)
        |
        v
dedicated Scout account for language
        |
        v
pinned instagrapi
  explore_reels + exact metadata
        |
        v
language filter
        |
        v
upstream viral-outlier gate
  >=700K views AND >=5x followers
        |
        v
new VIRAL_OUTLIERS
        |
        +---------------------------+
        |                           |
        v                           v
audio identity                actual MP4 evidence
deterministic                 frames + transcript
        |                           |
        |                           v
        |                  Qwen3.5-9B once per
        |                  new viral survivor
        |                           |
        +-------------+-------------+
                      v
             repeated pattern
       across independent creators
                      |
                      v
                 TrendRadar
          history / lifecycle
                      |
                      v
           latest Trend Report
                      |
          +-----------+-----------+
          |                       |
          v                       v
   Video Studio             own-account timing
                         HookMyApp insights + MABWiser
```

No always-on AI process exists.
No always-on Colab exists.
No custom trend score exists.

## 3. Scheduling — fixed

Background monitoring runs through a local systemd timer. The default interval is 60 minutes because it balances freshness with unnecessary polling, but the interval is configuration, not evidence logic or a product restriction.

Unit names:
- `goose-trend-monitor.service`
- `goose-trend-monitor.timer`

Timer:
- default every 60 minutes, configurable without code changes;
- persistent, so a missed run executes when the host returns;
- one process per run, then exit;
- overlapping runs are skipped with a local lock.

The monitor is independent of ChatGPT/Goose. It continues to crawl, update history and write reports while no chat is open.

Every run writes:
- `trend/latest/<language>.json`
- `trend/latest/<language>.md`
- append-only observation/history rows in SQLite.

A status change to CURRENT_VIRAL_PATTERN/RISING/SUSTAINED/DECLINING is appended to `trend/alerts.jsonl`.

No Telegram/email/push integration is part of V1; it adds no detection quality.

## 4. On-demand query — fixed

For a prompt such as:

> الان ترند فارسی چیه؟

1. Read the latest completed `fa` snapshot.
2. If snapshot age is within the configured monitor interval, answer from it.
3. If no snapshot exists or it is older than the configured interval, run one synchronous fresh scan.
4. Return CURRENT_VIRAL_PATTERN immediately when current evidence exists.
5. Return RISING/SUSTAINED/DECLINING only when TrendRadar history already supports that lifecycle.
6. If no repeated trend exists, return the strongest upstream-qualified VIRAL_OUTLIERS as examples and label them viral outliers, not a trend.
7. Never lower the upstream viral threshold merely to produce an answer.

Thus one prompt is sufficient for current viral patterns. Time history is required only for direction/lifecycle.

## 5. Instagram acquisition — fixed

Primary acquisition is the pinned direct `instagrapi` Private API client on a dedicated secondary Scout account.

One Scout account is assigned to one continuously monitored language. This prevents the Explore feed from mixing language interests while keeping the architecture simple.

The Scout account is dedicated to research and its restriction/ban risk is accepted. Before first production use, log into Instagram once and manually prime that account toward its target language. No automated training loop or curated top-page list is built.

The business/publishing account is not used for crawling.

Read-only acquisition only:
- discovery;
- search;
- media/profile metrics;
- video/audio metadata.

No write automation is required.

### Exact discovery sequence

Each scan:

1. Follow the pinned instagrapi `clips/discover/` pagination semantics page by page.
2. Deduplicate by media PK.
3. Keep Reel/clip media.
4. Detect requested language from caption text first.
5. Apply the upstream >=700K absolute-view gate before creator follower lookup.
6. Fetch creator follower count only for candidates still capable of becoming an upstream VIRAL_OUTLIER.
7. Continue until the upstream research target of at least 100 high-view candidates has been collected, or Instagram reports no more pages / repeats the cursor / terminates the request.
8. Download and deeply inspect only viral survivors.

The upstream 100+ high-view target is a research target, not a maximum. There is no fixed total-Reel scan cap.

`fbsearch_reels_v2(query)` is not part of the normal scheduled scan. It is used only when the user explicitly supplies a topic/domain/query and asks for niche-specific viral examples. The schedule cadence is configuration; the 60-minute default is not evidence logic, a freshness threshold, or a product limit.

No curated top-page list is maintained.

## 6. Viral-outlier definition — unchanged upstream authority

Canonical source:
`w-avw/instagram-viral-reels-research-claude-skill`

```text
VIRAL_OUTLIER =
    views >= 700,000
    AND
    views >= 5 x creator_followers
```

For creators above 500K followers, use the upstream 5x-own-median rule.

This definition is not modified for Persian/Arabic/English.

If fewer candidates pass, the system returns fewer candidates. It does not invent a weaker threshold.

A future weaker language-relative metric is outside V1.

## 7. Candidate work is ordered for speed

Do cheap work before expensive work:

1. Crawl metadata.
2. Filter language from caption where possible.
3. Apply >=700K absolute view gate.
4. Fetch creator follower count.
5. Apply >=5x gate.
6. Only then download the Reel MP4.
7. Only then perform frame/audio analysis.

Non-survivors are never downloaded for deep analysis.

## 8. Actual Reel understanding — exact upstream evidence rule

Every VIRAL_OUTLIER used for scenario analysis must have:

- actual downloaded MP4;
- at least 6 frames spread across the full Reel;
- 10-12 frames only when the Reel has fast cuts/text changes;
- actual spoken-audio transcript;
- separate caption text;
- separate on-screen text;
- opening-hook check.

Use the pinned upstream faster-whisper transcription parameters for this evidence stage.

Do not infer the video script from its Instagram caption.

## 9. Qwen role — fixed and minimal

Production model:
`Qwen/Qwen3.5-9B`

Runtime:
`trend-coach-gpu`

Target:
8-bit bitsandbytes on free T4.

The exact Hugging Face revision is frozen after one real T4 compatibility smoke.

### Trigger rule

Qwen starts only when the scan contains a VIRAL_OUTLIER without a valid stored fingerprint for the current analysis revision.

A viral Reel is reanalyzed only when the Qwen model revision, analysis prompt/fingerprint schema changes, or its stored evidence is incomplete.

Persist:
- hook type;
- ordered beats;
- transition;
- reveal;
- CTA;
- pacing;
- framing/camera grammar;
- concise structural formula.

Subsequent scheduled scans reuse a valid stored fingerprint until its model/prompt/schema analysis revision changes or evidence is incomplete.

When a repeated pattern is found, final adaptation synthesis uses the stored evidence/fingerprints. It does not re-upload every video. A representative video is re-opened only when stored evidence is insufficient for a requested detail.

The Colab session remains alive for the current batch of new survivors, then stops when the batch finishes.

No Colab monitoring daemon exists.

## 10. Dedicated GPU separation — fixed

Trend Coach:
`trend-coach-gpu`

Video Studio:
`video-studio-gpu`

Both product compute domains share the single public `goose-video-studio` MCP surface and single project Skill, but do not share internal:
- product state database/config ownership;
- Colab session;
- lifecycle;
- job state;
- uploaded media;
- model process;
- failure state.

Their internal runtime state remains independent. Sharing the public MCP or a public model-download source does not merge session/cache/job ownership.

## 11. Pattern/trend definition — simple

### AUDIO pattern
Same canonical Instagram audio ID across at least two independent VIRAL_OUTLIERS.

No AI is required to recognize audio identity.

### SCENARIO pattern
Same canonical ScenarioFingerprint across at least two independent creators' VIRAL_OUTLIERS.

The fingerprint reuses the pinned upstream named structure/template taxonomy when it fits, while allowing the upstream-valid `none` label. Qwen emits fixed categorical fields for hook mechanic, ordered beat roles, transition, reveal, CTA presence, pacing and framing grammar. Normalization is enum/spelling normalization only; there is no embedding-similarity threshold or clustering cutoff. Deterministic grouping counts independent creators.

### AUDIO + SCENARIO
Both conditions are true for the same group.

### CURRENT_VIRAL_PATTERN
At least one AUDIO or SCENARIO repeated pattern exists in the current completed scan.

One viral Reel is not called a repeated pattern. Additional independent occurrences strengthen the evidence without another custom eligibility threshold.

## 12. Trend direction — TrendRadar only

After every scheduled scan, current pattern observations are exposed to the pinned TrendRadar instance through one localhost-only NewsNow-compatible adapter using TrendRadar's supported custom `api_url`.

The adapter returns ranked `items` with `title`, `url`, and `mobileUrl`, preserves current evidence order/provenance, and performs no scoring.

TrendRadar alone supplies:
- current history;
- frequency/hotness history;
- period comparison;
- lifecycle/direction.

Labels:
- CURRENT_VIRAL_PATTERN — current repeated viral evidence, no direction claim.
- RISING — TrendRadar reports an upward lifecycle from accumulated history.
- SUSTAINED — TrendRadar reports continued strong presence.
- DECLINING — TrendRadar reports downward lifecycle.

No local "two-snapshot rule", slope formula, ADWIN or hand-built score is added.

## 13. Google Trends — reduced to one role

Pinned `trendspyg` is used only for a TOPIC result or an explicit user request for search-demand context.

It is not called on the normal hourly AUDIO/SCENARIO monitoring path.

It never decides Instagram virality.

This removes unnecessary network work from the core loop.

## 14. Own-account publish timing — fixed

Customer own-account data should come from the HookMyApp official Instagram channel after live acceptance; the disposable Scout private-API path remains separate and is never used for customer accounts.

Optimization uses pinned MABWiser LinUCB.

Default objective:
`reach`

Allowed alternative objectives, selected explicitly by the user, are:
- interactions;
- shares;
- saves.

No composite score.

### Routing

1. Derive candidate posting-time arms at the temporal resolution actually available in the account's own historical outcomes and online-follower data.
2. If at least two distinct arms have historical outcome evidence, fit LinUCB.
3. Otherwise, if online-follower data exists, use the strongest account-specific follower-online periods at their native resolution.
4. If neither source exists, return `insufficient_account_data`.

No arbitrary minimum post count is imposed.

## 15. Output — fixed

Every result contains evidence, not only a label.

```text
TrendPackage
  language_scope
  generated_at
  status
  trend_kind
  survivor_count
  creator_count

  representative_reels[]
    url
    views
    creator_followers
    outlier_ratio
    audio_id
    evidence_fingerprint

  audio_recommendation
  scenario_recipe
  visual_grammar
  trendradar_history
  topic_context
  publish_window
```

Fields that do not apply are null; no extra fallback logic is introduced.

## 16. Video Studio handoff — fixed

Trend Coach supplies creative guidance only:
- real examples;
- scenario formula;
- audio;
- pacing;
- reveal/transition grammar.

Video Studio remains authority for:
- source-footage retrieval;
- exact source ranges;
- timeline;
- edit;
- render;
- QC.

Trend Coach does not modify source-selection truth or timeline state.

## 17. Failure behavior — minimal

- Instagram Scout unavailable -> return `scout_unavailable`.
- No VIRAL_OUTLIERS -> return `insufficient_viral_evidence`.
- Viral outliers exist but no repeated pattern -> return the outliers, label `viral_examples_only`.
- Colab unavailable -> keep deterministic viral/audio evidence and return `scenario_analysis_unavailable`; do not switch provider/model.
- TrendRadar unavailable -> return current pattern evidence with lifecycle `unknown`; do not implement a replacement score.
- Own-account insights absent -> `insufficient_account_data`.

No provider router, retry maze or silent downgrade.

## 18. Verification policy

No repeated full-stack testing.

Each owning task runs focused tests once.

Trend Coach has exactly one live production E2E after implementation:
- one language (`fa`);
- one real Scout account;
- one scheduled-equivalent scan;
- exact upstream viral gate;
- actual MP4/frame/transcript evidence;
- Qwen on `trend-coach-gpu`;
- TrendRadar integration;
- real representative Reel URLs;
- Video Studio dry-run handoff.

Lifecycle direction is verified using controlled historical fixtures plus whatever real history already exists; the E2E does not wait hours merely to manufacture time-series history.

## 19. Historical stack snapshot

1. `subzeroid/instagrapi` — discovery/crawl.
2. `w-avw/instagram-viral-reels-research-claude-skill` — exact viral-outlier/evidence/formula method.
3. `sansan0/TrendRadar` — trend history/lifecycle.
4. `Qwen/Qwen3.5-9B` — one-time fingerprint of each new viral survivor.
5. `flack0x/trendspyg` — TOPIC/search corroboration only.
6. HookMyApp official Instagram channel — customer own-account media/insights only; keep customer accounts off the Scout private-API path.
7. `fidelity/mabwiser` — posting-time LinUCB.
8. internal Trend Coach service + systemd timer + SQLite — autonomous local monitoring/history, exposed through the existing `goose-video-studio` MCP.

Historical exclusions for this plan revision:
- permanent Colab monitor;
- permanent Qwen process;
- OpenAI API for production analysis (historical implementation choice, not a Vitreum-wide provider prohibition);
- browser crawler as primary acquisition;
- curated top-page lists;
- custom TrendScore;
- geo segmentation in V1;
- TikTok;
- paid trend providers;
- provider fallbacks.

## 20. Acceptance questions

The product is done when it can answer, from stored/live evidence:

1. What is viral/trending in Persian Instagram right now?
2. Which real Reels prove it?
3. What are their views/follower ratios?
4. Which audio or scenario repeats across independent viral creators?
5. Is it merely current or is TrendRadar showing rising/sustained/declining history?
6. What is the reusable scenario formula?
7. How is it adapted to the user's domain?
8. When should the user's own account publish it?
9. What upstream versions and evidence produced every conclusion?
