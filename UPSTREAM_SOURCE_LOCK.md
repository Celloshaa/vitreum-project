# Trend Coach Upstream Source Lock

Status: authoritative implementation reference for the Trend Coach phase.
Rule: upstream behavior is reused from the pinned source below. Goose only wraps/orchestrates it and MUST NOT silently replace documented upstream logic with a custom equivalent.

## 1. Primary Instagram acquisition — instagrapi

- Repository: https://github.com/subzeroid/instagrapi
- Pinned commit: `587c1c12e33fb7cef767033852f2bf41775921c8`
- Release message at pin: `3.0.6`
- License: MIT
- Role: primary read-only Instagram discovery/crawl engine on a dedicated secondary Scout account.
- Reference source paths:
  - `instagrapi/mixins/timeline.py`
  - `instagrapi/mixins/fbsearch.py`
  - `instagrapi/mixins/media.py`
  - `docs/usage-guide/media.md`
  - `tests/live/test_fbsearch.py`
  - `tests/regression/test_fbsearch.py`
- Required upstream primitives:
  - language-wide discovery uses the pinned `ReelsMixin` `clips/discover/` behavior and its `paging_info.more_available` / `paging_info.max_id` pagination semantics; the local iterator continues until the upstream high-view research target is satisfied or the source naturally terminates
  - explicit niche/topic query only: `fbsearch_reels_v2(query)`, backed by `fbsearch/reels_serp/`
  - blended lookup when exact metadata/search resolution is required: `fbsearch_topsearch_v2(query)`
  - `media_info` / media metadata and creator profile follower count for viral-outlier calculations
  - `search_music` only when resolving a named audio query
- Upstream facts to preserve:
  - authenticated sessions are preferred over anonymous/public paths;
  - v2 Reels SERP is the same search surface used by the Instagram app's Reels tab;
  - session/challenge/rate-limit handling follows instagrapi Best Practices, not custom retry guessing.
- Local policy:
  - Scout account only;
  - read-only usage;
  - no like/follow/comment/DM/post automation;
  - risk to the Scout account is accepted by product decision.

## 2. Viral outlier methodology — instagram-viral-reels-research-claude-skill

- Repository: https://github.com/w-avw/instagram-viral-reels-research-claude-skill
- Pinned commit: `a6d84757dd9518a4db348f733fdd17555c19e1a4`
- License: MIT
- Strategy credit in upstream: Ava Yuergens (@personalbrandlaunch)
- Role: downstream viral filtering and creative-formula extraction.
- Canonical reference:
  - `skills/viral-outliers/SKILL.md`
  - `skills/viral-outliers/references/brand-profile.md`
  - `skills/viral-outliers/references/script-card.md`
- Preserve upstream logic exactly unless an explicit documented deviation exists:
  1. Pull a large candidate set before judging quality.
  2. Filter 1: absolute views >= 700,000.
  3. Filter 2: views >= 5x creator followers.
  4. For accounts >500K followers, use 5x creator's own median as upstream specifies.
  5. Prefer 1K-100K follower creators for reusable templates.
  6. Download the actual Reel MP4; do not infer the script from caption alone.
  7. Inspect at least six frames spread across the full Reel; 10-12 for fast-changing Reels.
  8. Transcribe actual audio and verify the opening hook is not silently dropped.
  9. Keep caption, on-screen text and spoken transcript as three separate evidence sources.
  10. Classify by function/structure only when the transcript/video proves it.
  11. Convert the proven structure into a reusable formula, then adapt the formula to the user's domain.
- Approved integration deviation:
  - Upstream discovery uses Agent-Reach/OpenCLI.
  - Our acquisition layer is replaced by the more capable pinned instagrapi crawler.
  - Everything from candidate metrics/outlier gate onward follows the upstream skill semantics.
- Important:
  - Do not silently lower the upstream 700K/5x rule and still call the result an upstream "viral outlier".
  - If we later add language-relative outliers, they must be labeled separately (e.g. `LANGUAGE_OUTLIER`) and must never be confused with the upstream `VIRAL_OUTLIER` class.

## 3. Trend history/lifecycle — TrendRadar

- Repository: https://github.com/sansan0/TrendRadar
- Pinned commit: `792bcc3928b1617bba09df34989fd5675c159b86`
- License: GPL-3.0
- Integration mode: external pinned service/MCP; do not copy TrendRadar source into Goose Video Studio.
- Role: current ranked-list history, frequency/hotness, period comparison, anomaly/lifecycle analysis.
- Reference source paths:
  - `trendradar/crawler/fetcher.py` — NewsNow-compatible fetcher and custom `api_url`
  - `trendradar/core/analyzer.py`
  - `trendradar/core/frequency.py`
  - `mcp_server/tools/analytics.py`
  - `README-MCP-FAQ-EN.md`
  - `config/config.en.yaml` — custom platform `api_url` support
- Required MCP behavior:
  - `get_trending_topics`
  - `analyze_topic_trend`
  - `analyze_data_insights`
  - date/history queries as needed.
- Integration contract:
  - Goose exposes a localhost-only NewsNow-compatible source through TrendRadar's supported custom `api_url`.
  - The adapter returns ranked `items` with `title`, `url`, and `mobileUrl` fields and preserves the order supplied by current pattern evidence.
  - The adapter performs no scoring; TrendRadar owns rank history/frequency/hotness/lifecycle interpretation.
  - Goose Video Studio must not implement a parallel handcrafted TrendScore.

## 4. Google trend corroboration — trendspyg

- Repository: https://github.com/flack0x/trendspyg
- Pinned commit: `8b957a56b0a67b62d9816a349a0a272b0d5a83c7`
- Release at pin: v1.8.0
- License: MIT
- Role: secondary corroboration only; never the primary authority for Instagram virality.
- Why this source:
  - actively maintained replacement for archived pytrends;
  - ships MCP support;
  - Trending Now, change detection, interest over time, related queries, region analysis and history;
  - browser-backed Explore path is explicitly designed to survive Google endpoint changes better than old raw endpoint clients;
  - public API stability contract exists.
- Reference paths:
  - `trendspyg/mcp_server.py`
  - `trendspyg/explore/_engine.py`
  - `trendspyg/rss_downloader.py`
  - `trendspyg/archive.py`
  - `STABILITY.md`
- Required tools/behaviors:
  - `get_trending_now`
  - `get_trend_changes`
  - `get_interest_over_time`
  - `get_trending_full`
  - `get_trending_history`
- Explicit exclusion:
  - do not use pytrends or MCP wrappers whose core depends on archived pytrends.

## 5. Own-account Instagram insights — IvanBBaev/instagram-mcp

- Repository: https://github.com/IvanBBaev/instagram-mcp
- Pinned commit: `6ec27efb48fd7aeaf423a8b490c2c63fd76871c0`
- Release at pin: 0.7.0
- License: MIT
- Role: official Graph API access for the user's own Professional account only.
- Reference:
  - `docs/tools.md`
  - `docs/stability.md`
  - `src/tools/media.ts`
  - account/insights tools under `src/tools`
- Required tools:
  - account insights
  - media insights
  - audience demographics when available
  - `instagram_get_online_followers` while the metric remains available.
- Rule:
  - this component is for publishing/timing/account analytics;
  - it is NOT the public viral-discovery crawler.

## 6. Publish-time optimizer — MABWiser

- Repository: https://github.com/fidelity/mabwiser
- Pinned commit: `b104071351d532aae977955d19b83872a9c1b1e3`
- License: Apache-2.0
- Role: account-specific contextual bandit.
- Policy: LinUCB.
- Reference:
  - project README
  - `tests/test_linucb.py`
  - MAB implementation and `partial_fit` behavior.
- Rule:
  - use library behavior; do not rewrite LinUCB.
  - optimization objective is one explicit metric at a time, default `reach`.
  - no custom weighted engagement reward in v1.

## 7. Reel understanding model — Qwen3.5-9B

- Official model: https://huggingface.co/Qwen/Qwen3.5-9B
- License: Apache-2.0
- Model class: native multimodal model with vision encoder and video input support.
- Role:
  - deeper visual understanding of viral-outlier survivors;
  - scenario fingerprint;
  - hook/sequence/reveal/CTA/pacing/camera grammar;
  - adapted recipe generation.
- Runtime:
  - dedicated Colab Free runtime named `trend-coach-gpu`;
  - completely independent from `video-studio-gpu` and any Developer Colab runtime;
  - target precision: 8-bit on free T4, subject to one real compatibility smoke;
  - one session stays alive only for the current batch of survivor Reels that require analysis, then stops.
- Pinning rule:
  - the Hugging Face revision actually used by the successful T4/T9-equivalent compatibility smoke must be written into this file before production use;
  - runtime MUST load by exact revision, never floating `main`.

## 8. Upstream conformance gate

Conformance is checked once in the task that first owns each dependency:

1. Install the exact pinned revision.
2. Inspect the exact referenced source path/function.
3. Run one focused smoke for the consumed feature.
4. Add a wrapper contract test only where Goose adds custom glue or normalization.
5. Record any deliberate deviation in this file before using it.

Do not run an upstream project's full test suite unless the focused smoke exposes a real integration problem. Do not implement from memory when the pinned source is available.
