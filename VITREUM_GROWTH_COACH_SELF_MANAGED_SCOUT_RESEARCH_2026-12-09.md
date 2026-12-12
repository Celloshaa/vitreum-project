# Vitreum Growth Coach — R3 Self-Managed Instagram Scout Architecture Research

Date: 2026-12-09  
Branch: `task/p1-07-1-growth-coach`  
Shrimp: `27e77fb7-8b4b-4d92-a906-c626957ef081`  
Status: **Research only — no Scout implementation, no live Instagram writes, no Gate-B architecture freeze**

## 1. Owner question

This research answers four concrete questions:

1. If Vitreum self-manages Instagram discovery, should one disposable Scout account serve every customer/niche, or should we maintain multiple Scout accounts?
2. For self-managed acquisition, what is the best current method: the existing Vitreum Browser, `instagrapi`/private mobile API, a browser-minted web session with direct GraphQL/REST extraction, or another method?
3. What does each method actually cover for Growth Coach: related accounts, Reels, Explore, search, hashtags, locations, audio, comments, freshness and personalized recommendations?
4. What is the smallest credible self-managed stack for an early startup with at most five customers, without committing Vitreum to heavy infrastructure?

This task does **not** decide the final Growth Coach architecture. R2 remains open and must still be included before the final Gate-B synthesis.

---

## 2. Executive answer

### Recommendation

For a self-managed path, the strongest current design is:

```
one general-purpose Vitreum Scout account
        |
        +-- explicit search / related-account graph / hashtag / location / creator reads
        |       via instagrapi (or aiograpi if async becomes useful)
        |
        +-- Explore/Reels personalized feed as SECONDARY evidence only
        |
        +-- existing Vitreum Browser
                used for login/challenges,
                native UI verification,
                and web-session / network-protocol repair
```

Do **not** start with one Scout account per customer, per language, or per niche.

Do **not** make DOM/browser crawling the primary structured acquisition method.

Do **not** treat one Scout's Explore/Reels feed as global trend truth.

Add specialized Scout accounts only if a benchmark proves that personalized Explore/Reels surfaces recover materially useful trend candidates that explicit search/graph methods miss.

### Why

The decisive distinction is:

- **Explicit acquisition** — search, target profile, suggested profiles, category-related accounts, hashtags, locations, creator media, Reel search. This can be parameterized by niche/customer and can reasonably share one authenticated Scout.
- **Personalized recommendation acquisition** — Explore, Reels recommendation feed, Home recommendations. Instagram intentionally changes these surfaces based on the account's interaction history and preferences. A single account therefore becomes a mixed-interest sensor when it is trained across unrelated industries.

A second Chrome profile using the **same Instagram account** does not create an independent recommender persona. The recommendation state belongs substantially to the Instagram account and its interaction history. Independent algorithmic sensors require separate Instagram accounts, not merely separate local browser profiles.

For <=5 early customers, the correct default is therefore:

> **one neutral/shared collector account; multiple specialized recommendation-sensor accounts only when proven necessary.**

---

## 3. Evidence labels

- **SOURCE-PROVEN** — verified directly in current Vitreum source.
- **UPSTREAM-DOCUMENTED** — current upstream project/Meta documentation.
- **CURRENT-BREAKAGE-EVIDENCE** — recent 2026 issue/changelog showing real upstream churn.
- **ARCHITECTURE-INFERENCE** — conclusion derived from multiple sources; not a platform guarantee.
- **NOT-PROVEN** — must be benchmarked before product commitment.

---

## 4. Current Vitreum Browser: what already exists

### 4.1 One logical runtime slot

`src/goose_video_studio/vitreum_browser/runtime.py` defines `VitreumBrowserRuntime` as one managed dedicated browser runtime slot.

Current source says:

- one normal Chromium-compatible process backend;
- one `ChromeController`;
- one `AdvancedBrowserSession`;
- durable profiles under `profiles_root`;
- switching profiles reuses the same logical runtime slot.

Evidence: runtime.py lines 63-69.  
Label: **SOURCE-PROVEN**.

### 4.2 Durable encrypted profiles

`profile_store.py` implements `PortableProfileStore`:

- normal Chrome `user-data-dir` while active;
- profile checkpoint after Chrome stops;
- encrypted artifact using Fernet;
- transient process locks/caches excluded;
- later restore into a compatible path.

Evidence: profile_store.py lines 45-52, 108-161.  
Label: **SOURCE-PROVEN**.

### 4.3 CDP/browser-control seam already exists

Current Vitreum browser launches ordinary Chromium with a loopback remote-debugging endpoint and a durable user-data-dir. Existing tests prove:

- `--user-data-dir=...`
- `--remote-debugging-address=127.0.0.1`
- `--remote-debugging-port=9222`
- normal non-headless Chromium semantics, not an anti-detect browser.

Evidence:
- `tests/unit/test_vitreum_browser_control.py`
- `tests/unit/test_vitreum_browser_runtime.py`
- `HANDOFF_CURRENT.md` current accepted Advanced-browser evidence.

Label: **SOURCE-PROVEN**.

### 4.4 Important constraint

`AdvancedBrowserSession` binds at most one active route/browser session to the logical runtime slot. A continuously crawling Scout on this same slot can contend with customer Advanced sessions.

Evidence: `session.py` lines 27-33 and activation/stop lifecycle.  
Label: **SOURCE-PROVEN**.

### 4.5 Reuse boundary

The lower-level runtime/profile/CDP machinery is reusable for a Scout concept.

The current customer-facing Advanced flow should **not** simply be repurposed as a crawler because it also owns:

- tenant/customer identity expectations;
- interactive viewer lifecycle;
- customer session route behavior;
- fail-closed account binding.

A future Scout should reuse the lower-level browser/runtime abstractions, not silently turn the customer Advanced service into an autonomous crawler.

Label: **ARCHITECTURE-INFERENCE**.

---

## 5. Why one browser profile is not the same as one recommendation persona

Meta's recommendation-reset documentation states that after recommendations are reset, Explore, Reels and Feed begin personalizing again based on the **content and accounts the user interacts with**.

Meta's 2026 recommendation explanation again states that what a person watches, likes, saves, shares and directly marks as interesting affects what appears in Reels/Explore.

Sources:

- https://about.fb.com/news/2024/11/introducing-recommendations-reset-instagram/
- https://about.fb.com/news/2026/12/introducing-reeltalk-jimmy-rees-asks-what-shapes-your-instagram-algorithms/
- https://about.fb.com/news/2026/11/an-update-on-the-content-we-recommend-on-instagram-in-india/
- https://about.fb.com/news/2023/01/instagram-quiet-mode-manage-your-time-and-focus/

Label: **UPSTREAM-DOCUMENTED**.

### Consequence

Suppose one Scout account researches:

- hair coloring;
- restaurants;
- real estate;
- language education;
- fitness.

If it watches, likes, saves or marks content as Interested across all five, its personalized Explore/Reels surface becomes a mixture of these interests.

Opening the same Instagram account in a second Chrome user-data-dir does not give the recommender a clean new interaction history. The local profile changes cookies/local state; it does not create a new Instagram identity.

Label: **ARCHITECTURE-INFERENCE strongly supported by Meta personalization docs**.

---

## 6. Can we reset one Scout between niches?

Instagram provides **Reset suggested content** across Explore, Reels and Feed, after which recommendations repersonalize over time.

This proves two things:

1. recommendation state can be deliberately cleared;
2. the account then has to build a new recommendation profile again.

For concurrent daily research across unrelated clients, repeated reset/retraining is therefore a poor isolation strategy.

It may be useful for experiments, but it is not a good production scheduling primitive.

Label: **UPSTREAM-DOCUMENTED + ARCHITECTURE-INFERENCE**.

### 2026 "Your Algorithm" control

Instagram also exposes controls that let a user inspect or alter topics they want more/less of in Reels.

This can help tune a human research account, but it is still an account-level recommendation control, not an API contract for parallel niche isolation.

Source:
https://about.fb.com/de/news/2026/01/eine-neue-moeglichkeit-deinen-algorithmus-einzusehen-und-zu-steuern/

---

## 7. One Scout vs many Scouts

### 7.1 Option A — one Scout for everything

Best when the primary reads are explicit:

- profile lookup;
- target-account recent media;
- account suggestions/related accounts;
- business-category related accounts;
- query search;
- Reel search;
- hashtag media;
- location media;
- known audio/media pivot.

Advantages:

- one login/session to maintain;
- one device identity;
- one account recovery path;
- one stored session;
- minimal operational burden;
- easy for <=5 customers;
- language does not require separate accounts by itself.

Weakness:

- Explore/Reels personalized feed is mixed across researched interests.

Verdict:

> **Best Phase-1 default if personalized feeds are secondary evidence.**

### 7.2 Option B — one Scout per customer

Advantages:

- clean recommendation persona per customer;
- customer-specific Explore/Reels feed;
- independent interaction history.

Weaknesses:

- up to five logins/challenges/device identities immediately;
- account creation/warm-up overhead;
- more state, session recovery and scheduler complexity;
- duplicated research when customers share industries;
- poor economics if personalized feed adds little unique evidence.

Verdict:

> **Not justified by default.**

### 7.3 Option C — one Scout per language

No strong evidence supports this as a default requirement.

Persian/English content can be requested explicitly by query, target accounts, captions and creator seeds. A separate account is only justified if benchmark evidence shows account-level language personalization materially improves recommendation-feed recall.

Verdict:

> **Reject as default.**

### 7.4 Option D — one Scout per broad niche cluster

Example clusters might emerge such as:

- visual beauty/fashion;
- food/hospitality;
- local professional services;
- education/knowledge;
- property/commerce.

The clusters should **not** be predeclared as product truth. They should only exist if actual customer workloads demonstrate that specialized recommendation personas produce useful unique candidates.

Verdict:

> **Best expansion path if one neutral Scout proves insufficient.**

### 7.5 Recommended account strategy

```
Phase 1:
  Scout-0 = neutral/general collector

If benchmark proves personalized feed adds unique value:
  add Scout-1 / Scout-2 only for broad active research lanes

Never:
  automatically create one account per customer
  automatically create one account per language
```

---

## 8. Method 1 — instagrapi / private mobile API

### Current status

As of 2026-12-05, `instagrapi` current changelog shows version 3.2.26 and very active adaptation to Instagram changes.

Source:
https://github.com/subzeroid/instagrapi/blob/master/CHANGELOG.md

Label: **UPSTREAM-DOCUMENTED**.

### Relevant discovery capabilities

Current docs expose:

- `reels()`
- `explore_reels()`
- `friends_reels()`
- timeline feed;
- `user_clips_v1()`;
- `media_search()`;
- `media_search_top_gql()`;
- `fbsearch_accounts_v2()`;
- `fbsearch_reels_v2()`;
- `fbsearch_topsearch_v2()`;
- `fbsearch_typehead()`;
- `user_suggested_profiles()`;
- `chaining()` — Suggested for you;
- `fetch_suggestion_details()`;
- `discover_recommended_accounts_for_category_v1()`;
- `user_related_profiles_gql()`;
- hashtag top/recent/Reels;
- location search/top/recent;
- media/comments/user metadata;
- music/Track objects and clips-pivot stream helpers.

Sources:

- https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/media.md
- https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/user.md
- https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/hashtag.md
- https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/location.md
- https://github.com/subzeroid/instagrapi
- https://github.com/subzeroid/aiograpi/blob/main/docs/usage-guide/private-graphql.md

### Why it is strong for Vitreum

It directly exposes most of the exact data families Coach needs for Niche Graph and fresh public discovery, with typed Python methods rather than DOM extraction.

For <=5 customers it does not require:

- a browser process per request;
- a crawler farm;
- a separate database;
- a proxy pool by architectural necessity;
- a paid external data provider.

Software cost is zero.

### Main weakness

The maintainer explicitly describes private-API automation as fragile in production because account trust, proxies, device state, challenges and rate limits change independently.

The changelog itself is strong proof of churn: throughout 2026 it repeatedly updates:

- Android app profiles;
- login/CAA flows;
- TLS/HTTP2 behavior;
- GraphQL doc IDs;
- search/reels responses;
- legacy endpoint fallbacks.

This is not theoretical maintenance risk; it is visible ongoing protocol maintenance.

Label: **CURRENT-BREAKAGE-EVIDENCE**.

### Practical conclusion

Because the owner accepts disposable Scout accounts, the biggest objection to instagrapi is reduced.

For **internal research acquisition**, instagrapi is currently the best self-managed primary candidate.

It should still sit behind a narrow adapter so Coach never depends on instagrapi-specific response models.

---

## 9. instagrapi vs aiograpi

`aiograpi` is the async sibling/fork and `aiograpi-rest` wraps it behind an HTTP service.

Source:
https://github.com/subzeroid/aiograpi-rest

For Vitreum:

- current backend is already Python;
- <=5 customers do not require a separate REST sidecar merely to cross a language boundary;
- sync `instagrapi` is simpler for an early bounded collector;
- async becomes attractive only if concurrent collection volume becomes meaningful.

Recommendation:

> Start conceptually with an adapter whose implementation can use instagrapi; do not add aiograpi-rest/Docker as Phase-1 infrastructure merely for architecture aesthetics.

---

## 10. Method 2 — existing Vitreum Browser + DOM crawling

### Strength

This sees the same UI a human sees:

- Explore;
- Reels;
- Search;
- audio pages;
- related UI;
- local/native recommendation badges;
- any surface not exposed cleanly in a library.

It naturally carries a real authenticated Chrome session.

### Weakness

DOM crawling must maintain:

- selectors;
- scroll behavior;
- virtualized lists;
- modals;
- loading states;
- navigation state;
- visual structure;
- retries/timeouts.

It is also slower and consumes a full Chrome runtime while active.

In Vitreum specifically, using the existing Advanced slot continuously would compete with customer Advanced sessions.

Verdict:

> **Do not use DOM crawling as the primary structured collector.**

Use it for:

- verification;
- browser-only evidence;
- auth/challenge recovery;
- fallback when structured routes are missing.

---

## 11. Method 3 — browser-minted web session + direct web/GraphQL extraction

This is distinct from DOM crawling.

### Mechanism

A real logged-in browser creates the Instagram web session.

The collector then uses:

- session cookies such as `sessionid`, `ds_user_id`, `csrftoken`;
- page/session tokens such as `fb_dtsg` and `lsd` where needed;
- current Instagram web app headers;
- REST/GraphQL/Polaris operations observed in the browser.

Requests can be:

1. made inside the real browser/page context; or
2. replayed by a sidecar using the captured session.

### Strong current examples

#### SpeedGram

The active architecture uses:

- browser-minted web session;
- encrypted session vault;
- direct authenticated Instagram web requests;
- web backend preferred;
- `instagrapi` mobile backend as fallback/mobile-only path.

The project explicitly describes the combination as complementary.

Source:
https://github.com/aryasarukkai/instagram-fast-react-client

Label: **UPSTREAM-DOCUMENTED architectural precedent**.

#### OpenWeb

Its Instagram adapter documents:

- cookie session;
- CSRF from browser context;
- Instagram app ID;
- browser/page transport because direct Node requests are more likely to be blocked;
- JSON REST/GraphQL surfaces.

Source:
https://github.com/imoonkey/openweb/blob/main/src/sites/instagram/DOC.md

#### GramGrab

GramGrab documents a practical protocol-refresh workflow:

- use a real logged-in Instagram browser;
- open DevTools Network;
- trigger a specific surface;
- capture the relevant GraphQL request;
- update only protocol metadata such as `doc_id`/friendly-name candidates;
- keep credentials out of source.

Source:
https://github.com/zytact/GramGrab/blob/main/docs/instagram-protocol.md

This is especially relevant to Vitreum because we already own CDP/browser control.

### Strengths

- structured JSON rather than DOM;
- real browser-minted authenticated session;
- can reuse our existing durable browser profile;
- lower extraction overhead than UI scraping;
- excellent fallback and protocol-repair path;
- can expose web-only surfaces that private-mobile wrappers do not normalize.

### Weaknesses

Instagram web GraphQL operations change.

Recent 2026 gallery-dl/Instaloader issues show:

- `doc_id` rotation;
- required-variable changes;
- endpoint retirement;
- HTTP 200 containing GraphQL application errors;
- profile/reels query breakage.

Sources:

- https://github.com/mikf/gallery-dl/issues/9816
- https://github.com/mikf/gallery-dl/issues/9564
- https://github.com/instaloader/instaloader/issues/2750
- https://github.com/misiektoja/instagram_monitor/blob/main/RELEASE_NOTES.md

Label: **CURRENT-BREAKAGE-EVIDENCE**.

### Verdict

> **Best companion/fallback to instagrapi, and potentially the best method for web-only or audio/UI-specific gaps.**

It is more attractive for Vitreum than for a greenfield project because we already have durable Chromium profiles and CDP.

---

## 12. Page-context network extraction vs cookie replay

### Page-context fetch

Run the fetch/XHR inside the active Instagram browser page.

Pros:

- actual browser TLS/network stack;
- current cookies/tokens automatically present;
- closest to native web behavior.

Cons:

- Chrome must be running;
- consumes a browser slot;
- browser lifecycle becomes part of every collection job.

### Cookie/session replay in a sidecar

Capture a real web session once, then perform direct HTTP requests outside the browser.

Pros:

- no Chrome process for every read;
- faster and cheaper;
- structured data.

Cons:

- must reproduce headers/tokens correctly;
- session/token refresh complexity;
- greater sensitivity to transport/fingerprint changes;
- credentials become a separate protected storage boundary.

### Recommendation

For Phase-1 research:

- use **page-context/CDP network observation** as the safest repair/verification mechanism;
- do not build a large independent cookie-replay client until a real gap justifies it.

---

## 13. Method 4 — Instaloader

Instaloader remains actively maintained. Version 4.16.1 was released in late November 2026.

It is strong at:

- profile/post retrieval;
- downloading media;
- metadata;
- some feed/profile traversal.

Sources:

- https://github.com/instaloader/instaloader/releases
- https://github.com/instaloader/instaloader/blob/master/docs/troubleshooting.rst

### Weakness for Coach

It is not primarily a recommendation/discovery client.

It does not give us the same broad current app discovery surface as instagrapi:

- Explore Reels;
- rich suggested-account graph;
- category recommendations;
- modern search SERPs;
- native music pivots.

Recent 2026 issues also show repeated 429 and GraphQL changes.

Verdict:

> useful downloader/backfill utility; not core Scout.

---

## 14. Method 5 — gallery-dl

Excellent general-purpose downloader, but current Instagram issues repeatedly show:

- Reel/profile breakage after Instagram changes;
- login redirects;
- GraphQL operation changes;
- query parameter repairs.

Sources:

- https://github.com/mikf/gallery-dl/issues/9564
- https://github.com/mikf/gallery-dl/issues/9714
- https://github.com/mikf/gallery-dl/issues/9816
- https://github.com/mikf/gallery-dl/issues/9818

Verdict:

> media download fallback only; not a discovery engine.

---

## 15. Method 6 — yt-dlp

Useful for individual media extraction on supported pages, but current 2026 Instagram profile extraction is explicitly broken/not planned in at least one current issue.

Source:
https://github.com/yt-dlp/yt-dlp/issues/17683

Verdict:

> not a Scout architecture.

---

## 16. Method 7 — newer private-mobile reverse-engineering SDKs

Projects such as `molkex/instagram-private-api` and other new 2026 reverse-engineering clients expose broad native mobile surfaces.

Some advertise:

- feed;
- Explore;
- Reels;
- friendship;
- warmup;
- comments;
- DMs;
- native TLS/signing.

Source:
https://github.com/molkex/instagram-private-api

### Why not select them now

The strongest-looking alternatives are:

- newer;
- much less battle-tested than instagrapi;
- sometimes dependent on a remote signer/API key despite being described as a private API SDK;
- therefore not truly provider-independent.

They are valuable research references, not the default dependency.

Verdict:

> monitor, do not adopt ahead of instagrapi without benchmark evidence.

---

## 17. Method 8 — Android instrumentation / Frida / Burp / ADB

This gives the deepest visibility because it observes the actual mobile app protocol.

Current reverse-engineering projects use:

- Frida;
- JADX;
- Burp Suite;
- ADB;
- intercepted mobile traffic.

Example:
https://github.com/Yahks/instagram-api-research

### Why reject for Phase 1

It introduces:

- Android device/emulator management;
- APK/version tracking;
- certificate pinning/reverse-engineering work;
- much larger operational surface.

This conflicts directly with the owner's low-build-risk requirement.

Verdict:

> research laboratory only, not product acquisition.

---

## 18. Ranked method matrix

Scores are relative qualitative engineering assessment for Vitreum Phase 1; 5 is best.

| Method | Discovery coverage | Structured data | Freshness | Maintenance | Infra simplicity | Personalized surfaces | Local/niche graph | Phase-1 fit |
|---|---:|---:|---:|---:|---:|---:|---:|---|
| instagrapi/private mobile | 5 | 5 | 5 | 3 | 5 | 5 | 5 | **1st** |
| browser session + network/GraphQL | 4 | 5 | 5 | 3 | 4 | 4 | 4 | **2nd / companion** |
| existing Browser DOM | 5 UI coverage | 2 | 5 | 2 | 2 | 5 | 4 | verification only |
| aiograpi-rest | 5 | 5 | 5 | 3 | 3 | 5 | 5 | unnecessary sidecar now |
| Instaloader | 2 | 4 | 5 | 3 | 5 | 1 | 2 | backfill/download |
| gallery-dl | 1 | 3 | 5 | 2 | 5 | 1 | 1 | download fallback |
| yt-dlp | 1 | 2 | 5 | 2 | 5 | 1 | 1 | media fallback |
| Android instrumentation | 5 | 4 | 5 | 1 | 1 | 5 | 5 | reject Phase 1 |

"Maintenance" score measures how favorable the burden is; higher = lower burden.

---

## 19. What instagrapi can cover for Coach

### Niche Graph

Strong:

- account search;
- related/suggested profiles;
- category-similar businesses;
- followers/following when useful;
- locations;
- hashtag media;
- target account media.

### Trend Radar raw evidence

Strong:

- Reels;
- Explore Reels;
- Reel search;
- hashtag Reels;
- target creator clips;
- media metadata;
- track/audio metadata where present.

### Community Intelligence discovery

Strong for read-side candidate generation:

- account relationships;
- recent posts/Reels;
- comments;
- related accounts;
- local businesses/places.

This R3 task does **not** approve live LIKE/COMMENT/FOLLOW writes.

---

## 20. Audio limitation

Neither instagrapi nor a browser session automatically gives Vitreum a complete "global trending audio database."

They give:

- audio attached to observed Reels;
- Track/music metadata;
- audio pivot/stream surfaces when available;
- native audio pages/surfaces through browser/private methods.

To derive **trend**, Vitreum still needs history:

```
sound_id
observed_at
new_reels_count
distinct_creators
niche/language/geo
velocity
```

Then compare observations across time.

R3 therefore evaluates acquisition only; trend inference remains a separate intelligence concern.

---

## 21. Multiple industries: when personalized feed matters

### Beauty / fashion / food / entertainment

High value from Explore/Reels recommendation surfaces because:

- visual formats propagate quickly;
- audio and editing patterns matter;
- creator imitation is common.

A specialized Scout may eventually add meaningful recall.

### Real estate / local services / medical-adjacent / professional services

Explicit acquisition is often more useful:

- location;
- account category;
- competitor pages;
- recent local media;
- related businesses;
- local creators.

One neutral shared collector is more likely to be sufficient.

### Education / consulting / knowledge businesses

Search, hooks, topic patterns and creator graph can be more useful than a heavily personalized visual Explore feed.

### E-commerce

Both are useful:

- explicit product/category/creator search;
- personalized visual feed for format/audio trends.

Conclusion:

> Scout count should be determined by the acquisition mode needed, not by customer count alone.

---

## 22. Why one Scout per language is unnecessary

Language is a property we can attach to:

- query;
- caption;
- transcript;
- creator;
- trend fingerprint;
- customer target.

A Persian query can be issued from the same authenticated account used for English queries.

The only reason to create a Persian-specific Scout is if:

> the **personalized recommendation feed itself** gives materially better Persian candidate recall after sustained Persian-only training.

That remains **NOT-PROVEN** and must be benchmarked.

---

## 23. How to keep one shared Scout as neutral as practical

If one shared Scout is used:

1. treat explicit searches and graph pivots as primary;
2. do not mass-like/follow/comment merely to "train" it;
3. do not use its raw Explore rank as a global score;
4. label Explore/Reels observations as personalized Scout evidence;
5. store query/seed/context with every observation;
6. keep customer/niche evidence separated in Postgres even when one account collected it;
7. use Interested/Not Interested only in deliberate experiments, because they intentionally change future recommendations;
8. consider Recommendation Reset only as an experiment/control, not routine multi-customer switching.

---

## 24. Suggested evidence provenance fields

Every self-managed observation should include enough context to show how it was obtained.

```text
ScoutEvidence
  scout_account_id
  acquisition_method
    PRIVATE_MOBILE
    WEB_SESSION_JSON
    BROWSER_UI
    PUBLIC_WEB
  surface
    SEARCH
    REELS_SEARCH
    EXPLORE
    REELS_FEED
    RELATED_PROFILE
    CATEGORY_RECOMMENDATION
    HASHTAG
    LOCATION
    CREATOR_MEDIA
    AUDIO_PIVOT
  query_or_seed
  customer_id / research_lane
  observed_at
  cursor/page
  personalized_surface: bool
  raw_source_ref
  parser_version
```

This prevents a personalized Explore result from being confused with global trend evidence.

---

## 25. Suggested account-state fields

```text
ScoutAccountState
  scout_account_id
  purpose
    GENERAL_COLLECTOR
    SPECIALIZED_SENSOR
  specialization
  language_bias
  active_since
  last_login_ok_at
  last_challenge_at
  last_reset_at
  interaction_training_mode
  session_version
  device_profile_version
```

No passwords/OTP/challenge secrets belong in Coach domain state.

---

## 26. Breakage strategy

A self-managed stack should assume Instagram will change.

### Private/mobile breakage

Primary response:

- update instagrapi/aiograpi;
- preserve saved session/device state;
- stop/recover on explicit challenges;
- avoid inventing our own mobile protocol unless the upstream project fails us materially.

### Web GraphQL breakage

Primary response:

- use the real Vitreum Browser;
- inspect CDP Network traffic;
- identify current operation/doc ID;
- update protocol metadata/config, not business semantics.

This is the pattern demonstrated by GramGrab.

### DOM/UI breakage

Do not rely on broad selectors as primary extraction. Keep UI automation bounded to verification/auth/browser-only gaps.

---

## 27. Maintenance burden

### One instagrapi Scout

Ongoing work:

- library updates;
- saved session;
- challenge/relogin;
- occasional response-schema/endpoint change;
- route/proxy if needed.

No always-on browser required.

### Five instagrapi Scouts

Same classes of work multiplied across:

- sessions;
- device identities;
- challenges;
- health state;
- account-specific personalization.

This is why one-per-customer is not the low-risk default.

### Browser collector

Even with existing code, autonomous scheduled crawling introduces:

- runtime scheduling;
- slot contention;
- navigation state;
- page recovery;
- long-running Chrome resource use.

### Web-session protocol layer

Maintenance is concentrated in:

- operation IDs;
- variables;
- token bootstrap;
- response schemas.

This is more manageable than DOM crawling but still an undocumented protocol.

---

## 28. Cost assessment for <=5 customers

### Direct software cost

| Method | Software/API bill |
|---|---:|
| instagrapi | $0 |
| aiograpi | $0 |
| existing Vitreum Browser | existing infrastructure |
| browser web-session extraction | $0 provider bill |
| Instaloader/gallery-dl/yt-dlp | $0 |
| Android instrumentation | $0 licenses, high engineering cost |

The meaningful cost is engineering/operations, not request billing.

Proxy/account/SMS/email costs are environment-specific and were not estimated because R3 found no defensible universal current price to use.

---

## 29. What R3 recommends we do **not** build

Do not build in Phase 1:

- browser farm;
- one always-on Chrome per customer;
- one Scout per language;
- one Scout per customer before proving benefit;
- Android emulator/device farm;
- custom TLS/mobile signer;
- general anti-detect framework;
- DOM scraper as the primary source;
- standalone duplicate SQLite/history system.

---

## 30. What R3 recommends we keep available

1. **one disposable general Scout account**
2. **instagrapi behind a provider-neutral acquisition adapter**
3. **existing Vitreum Chromium/CDP profile machinery for auth, verification and protocol repair**
4. **optional browser-session JSON extraction for gaps**
5. **ability to add specialized Scout accounts later without changing Coach domain contracts**

---

## 31. Proposed Phase-1 self-managed acquisition flow

Research recommendation only:

```
Customer/niche seeds
      |
      v
explicit queries / account pivots
      |
      v
instagrapi Scout
  - accounts
  - related/suggested
  - Reels search
  - creator clips
  - hashtags
  - locations
  - Explore/Reels secondary
      |
      v
normalize observations
      |
      +---- gap? ---> Vitreum Browser/CDP
      |                  |
      |                  +--> UI verification
      |                  +--> observe current web requests
      |                  +--> browser-only surface
      |
      v
Postgres evidence history
```

No new provider, crawler farm or local AI is required for this acquisition layer.

---

## 32. When to add a specialized Scout

Do not add one because:

- a customer is new;
- a customer speaks Persian;
- a niche has a different label.

Add one only if a controlled comparison shows the personalized feed provides meaningful incremental value.

Measure:

- unique relevant candidates recovered only by personalized Explore/Reels;
- freshness/time-to-discovery;
- relevance precision;
- cross-niche contamination;
- duplicate rate;
- maintenance incidents;
- account-training effort.

If explicit acquisition recovers the same useful candidates, do not add another account.

---

## 33. Benchmark required before adoption

Use several unrelated industries, for example:

- Persian hair/color salon;
- restaurant;
- real estate;
- language education;
- fitness/e-commerce.

For each lane compare:

### A. explicit instagrapi
- search;
- Reels search;
- related/category accounts;
- hashtag/location;
- creator recent clips.

### B. one shared account Explore/Reels
Measure personalized recommendation yield.

### C. specialized trained account, only for benchmark
Measure incremental yield.

### D. Browser/web-session fallback
Measure gaps and fields unavailable through instagrapi.

Outputs:

- precision;
- unique candidate recall;
- freshness;
- data completeness;
- extraction latency;
- maintenance failures;
- contamination rate.

R3 does not perform that live benchmark; it defines the decision experiment.

---

## 34. Final R3 decision

### One account or many?

**Start with one general-purpose disposable Scout.**

Not because one account has a "neutral algorithm" — it does not.

Start with one because the primary collector should use explicit acquisition surfaces that do not require a pure personalized feed per customer.

If personalized Explore/Reels proves valuable enough, add **specialized sensor accounts by broad research lane**, not by default per customer/language.

### Browser or instagrapi?

**instagrapi first for structured collection.**

**Existing Vitreum Browser second for auth, verification, browser-only surfaces and network/protocol repair.**

### Other method?

The strongest additional method is:

**browser-minted web session + direct structured Polaris/GraphQL extraction.**

Use it as a companion/fallback, not as a large new framework on day one.

### Why not Browser primary?

Because we already know it works, but structured private/mobile calls are cheaper operationally than driving and parsing UI for every discovery job, and the current Vitreum Browser has one active logical slot.

### Why not a provider?

R3 is intentionally self-managed research. It shows a credible low-infrastructure self-managed path exists. It does **not** yet prove that self-managed is better than Virlo/Hiker/managed providers; that decision remains for later tasks.

---

## 35. Open risks

1. Persian/local recall has not yet been live benchmarked.
2. instagrapi/private API churn remains real.
3. one shared Scout's explicit search may still have some account-level ranking personalization.
4. audio trend history still has to be built from repeated observations.
5. current one-slot Vitreum Browser cannot become a continuous Scout crawler without scheduling/resource decisions.
6. R2 remains open and must still be reconciled before final architecture.
7. no live Instagram calls were made in R3.

---

## 36. Source register

### Vitreum source — highest authority for current implementation

1. `src/goose_video_studio/vitreum_browser/runtime.py`
   - one logical runtime slot;
   - durable profiles root;
   - replaceable normal Chromium.

2. `src/goose_video_studio/vitreum_browser/profile_store.py`
   - encrypted portable profile artifacts;
   - transient-cache exclusion;
   - checkpoint/restore behavior.

3. `src/goose_video_studio/vitreum_browser/session.py`
   - at-most-one active route/browser session;
   - activation/stop/fail-closed lifecycle.

4. `tests/unit/test_vitreum_browser_control.py`
5. `tests/unit/test_vitreum_browser_runtime.py`
6. `tests/unit/test_advanced_browser_bridge.py`

Evidence: **SOURCE-PROVEN**.

### Meta / Instagram

7. Recommendations Reset  
   https://about.fb.com/news/2024/11/introducing-recommendations-reset-instagram/

8. 2026 ReelTalk recommendation explanation  
   https://about.fb.com/news/2026/12/introducing-reeltalk-jimmy-rees-asks-what-shapes-your-instagram-algorithms/

9. Recommendation behavior / India update  
   https://about.fb.com/news/2026/11/an-update-on-the-content-we-recommend-on-instagram-in-india/

10. Interested / Not Interested recommendation controls  
    https://about.fb.com/news/2023/01/instagram-quiet-mode-manage-your-time-and-focus/

11. Your Algorithm topic control  
    https://about.fb.com/de/news/2026/01/eine-neue-moeglichkeit-deinen-algorithmus-einzusehen-und-zu-steuern/

Evidence: **UPSTREAM-DOCUMENTED**.

### instagrapi / aiograpi

12. Main repository  
    https://github.com/subzeroid/instagrapi

13. Current changelog  
    https://github.com/subzeroid/instagrapi/blob/master/CHANGELOG.md

14. Media/Reels  
    https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/media.md

15. Users / suggested / related accounts  
    https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/user.md

16. Hashtag  
    https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/hashtag.md

17. Location  
    https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/location.md

18. Private GraphQL/search surface  
    https://github.com/subzeroid/aiograpi/blob/main/docs/usage-guide/private-graphql.md

19. aiograpi REST wrapper  
    https://github.com/subzeroid/aiograpi-rest

Evidence: **UPSTREAM-DOCUMENTED + CURRENT-BREAKAGE-EVIDENCE**.

### Browser/web-session architecture references

20. SpeedGram dual web/mobile backend  
    https://github.com/aryasarukkai/instagram-fast-react-client

21. OpenWeb Instagram session/transport notes  
    https://github.com/imoonkey/openweb/blob/main/src/sites/instagram/DOC.md

22. GramGrab Instagram protocol-refresh workflow  
    https://github.com/zytact/GramGrab/blob/main/docs/instagram-protocol.md

Evidence: **UPSTREAM-DOCUMENTED architectural precedents**.

### Downloader / breakage references

23. Instaloader releases  
    https://github.com/instaloader/instaloader/releases

24. Instaloader rate-limit troubleshooting  
    https://github.com/instaloader/instaloader/blob/master/docs/troubleshooting.rst

25. Instaloader current 429 issue  
    https://github.com/instaloader/instaloader/issues/2750

26. gallery-dl public-Reel/login GraphQL issue  
    https://github.com/mikf/gallery-dl/issues/9564

27. gallery-dl Reel breakage  
    https://github.com/mikf/gallery-dl/issues/9714

28. gallery-dl GraphQL variable breakage  
    https://github.com/mikf/gallery-dl/issues/9816

29. gallery-dl user query breakage  
    https://github.com/mikf/gallery-dl/issues/9818

30. yt-dlp current Instagram profile failure  
    https://github.com/yt-dlp/yt-dlp/issues/17683

Evidence: **CURRENT-BREAKAGE-EVIDENCE**.

### Alternative private/mobile research

31. instagram-private-api 2026 mobile SDK  
    https://github.com/molkex/instagram-private-api

32. Android API reverse-engineering research  
    https://github.com/Yahks/instagram-api-research

Evidence: **UPSTREAM-DOCUMENTED, lower maturity than instagrapi**.

---

## 37. Owner-facing bottom line

For Vitreum's current size and priorities:

```
Do not build a browser farm.
Do not create one Scout per customer.
Do not create one Scout per language.

Start self-managed research with:
  1 general disposable Scout
  + instagrapi structured acquisition
  + existing Vitreum Browser/CDP for auth + verification + protocol repair.

Treat personalized Explore/Reels as one sensor, not global truth.

Only add specialized Scout accounts if a benchmark proves their personalized feeds
find materially useful candidates the explicit collector misses.
```

This is the R3 recommendation only. It is intentionally not the final Growth Coach technology decision.
