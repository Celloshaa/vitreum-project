# Vitreum Growth Coach — R4 Web-Session Research vs Vitreum Second-Login

Date: 2026-12-09  
Branch: `task/p1-07-1-growth-coach`  
Shrimp: `65f0d9e8-6f1b-4977-96b5-09889db39f25`  
Status: **Research only — no Advanced implementation changes, no live Instagram writes, no R5 work**

## 1. Question

The owner asked for a mechanism-level comparison between:

1. the previously identified open-source Instagram research workflow that uses the user's own web session, avoids Apify, discovers competitor posts, scores outliers and extracts hook/format patterns; and
2. Vitreum's current second-login / durable-browser implementation.

The comparison must answer:

- what the upstream project actually is and which exact version was inspected;
- how each system authenticates;
- what session state each system stores;
- how each reads Instagram after login;
- how competitor discovery works;
- how outliers are actually calculated;
- what "hook extraction" and "format extraction" really mean;
- which code/data-flow ideas are reusable in Vitreum;
- which parts should not be copied;
- what Vitreum already has that the upstream project does not.

This task does **not** determine whether this path eliminates all external providers. That belongs to R5.

---

## 2. Exact upstream project

Repository:

`proyecto26/instagram-ai-plugin`

Relevant research skill:

`skills/instagram-research/SKILL.md`

Manifest version:

`0.1.0`

Exact inspected commit:

`d793e5995b583fe220c934bddd2b810b0f654bac`

Commit date:

2026-11-18

License:

MIT

Repository:

https://github.com/proyecto26/instagram-ai-plugin

The repository describes itself as an Instagram plugin driven by the user's own browser session, without a Meta Graph API app or Apify.

### Evidence level

**UPSTREAM-SOURCE-PROVEN**

The comparison below is pinned to the immutable commit above rather than the moving default branch.

---

## 3. Executive conclusion

The upstream project is **not** a complete Trend Intelligence engine.

Its most reusable contribution to Vitreum is a practical transport/research pattern:

```
real Chrome login
    ↓
capture authenticated web-session state through CDP
    ↓
close Chrome
    ↓
perform paced structured Instagram web reads
    ↓
REST candidate
    ↓ fallback
GraphQL persisted query discovered from live bundles
    ↓ fallback
embedded page data
    ↓
normalize posts
    ↓
account-relative outlier calculation
    ↓
swipe file
    ↓
text hook/format pattern aggregation
```

Vitreum already owns the harder **product-grade browser/session boundary**:

```
official connected Instagram identity
    ↓
tenant-bound durable Chrome profile
    ↓
real Instagram login/challenge in browser
    ↓
CDP session + authenticated in-page identity fetch
    ↓
expected-account verification
    ↓
wrong-account fail closed
    ↓
encrypted portable full-profile checkpoint
```

So the recommendation from R4 is **not** "replace Vitreum second-login with this plugin."

The useful direction is:

> Keep Vitreum's current browser/profile/identity model. Reuse selected upstream design patterns for a separate read-only Scout acquisition adapter: structured endpoint fallback, live persisted-query discovery, typed account-stop signals, pacing, normalization/provenance and bounded swipe research.

Do **not** adopt as product truth:

- `3x` as a universal threshold;
- likes+comments as the canonical outlier metric;
- caption first line as the complete Reel hook;
- the static English 26-hook taxonomy as multilingual intelligence;
- direct research reads from customer Advanced profiles;
- an additional plaintext cookie store unless a benchmark proves it necessary.

---

## 4. Side-by-side architecture

| Concern | proyecto26 upstream | Vitreum today | R4 judgment |
|---|---|---|---|
| Login UI | Dedicated Chrome opened directly | Dedicated Vitreum Browser viewer | Same underlying pattern |
| Browser | Chrome/Chromium/Edge | Replaceable normal Chromium-compatible runtime | Vitreum already sufficient |
| CDP | Yes | Yes | Strong overlap |
| Login credential capture | None; human enters into Instagram | None; human enters into Instagram | Strong overlap |
| Account identity binding | Whatever account has valid session cookies | Must match official connected Instagram username/platform user ID | Vitreum stronger |
| Browser session source of truth | Chrome profile plus exported cookie map | Full Chrome user-data-dir/profile | Different |
| Portable stored auth | Private local cookie JSON + Chrome profile | Encrypted profile artifact + active Chrome profile | Vitreum stronger artifact boundary |
| Routine read transport | Direct HTTP outside Chrome | No generalized research client yet; one in-page identity fetch exists | Upstream fills real gap |
| Page-context Instagram fetch | Not primary routine read path | Already used for authenticated identity | Vitreum has seam |
| REST fallback | Yes | Not generalized | Reusable pattern |
| GraphQL doc-id discovery | Yes, from live bundles | Not implemented for research | Reusable pattern |
| Embedded page fallback | Yes | Not implemented for research | Potentially reusable |
| Read pacing | >=1.5 s | No research collector yet | Reusable concept |
| Stop on challenge/rate signal | Yes | Challenge state handled in viewer; no research loop | Reusable concept |
| Competitor selection | User supplies 5–12, or search/hashtag | Not implemented in Coach runtime | Workflow reference |
| Outlier | public engagement / own median | Not implemented | Heuristic only |
| Hook extraction | caption first line | Not implemented | Too weak as final semantics |
| Hook classification | static regex taxonomy | Not implemented | Reference only |
| AI required for swipe | No | central AI planned later | Upstream swipe is deterministic |
| Video understanding | Separate skill, not core research swipe | not R4 scope | R6 concern |
| Customer tenancy | none | tenant-bound | Vitreum stronger |
| One runtime slot | upstream standalone process per login | one current logical Advanced slot | Vitreum resource constraint |
| External provider required | no for this bounded workflow | no for browser itself | Does not prove full provider independence |

---

## 5. Upstream authentication flow

### 5.1 Dedicated Chrome profile

`skills/instagram/scripts/auth.ts` launches a normal Chrome-family browser with:

- a dedicated `user-data-dir`;
- a dynamically allocated loopback remote-debugging port;
- Instagram as the start page.

The user signs in to Instagram in the browser. Two-factor authentication is allowed.

The tool does not collect the username, password or 2FA code itself.

### 5.2 Why CDP is used

The required Instagram session cookie `sessionid` is HttpOnly.

Therefore the tool cannot rely on `document.cookie`.

It attaches through Chrome DevTools Protocol and calls:

- `Network.getAllCookies`, with fallback to equivalent cookie access where needed;
- `Runtime.evaluate` for current page URL.

Required session cookies are:

- `sessionid`
- `csrftoken`
- `ds_user_id`

The sign-in is accepted only when the required cookies exist and the page has left login/onetap/suspended/challenge paths.

### 5.3 Browser closes after login capture

After successful session capture, the upstream auth helper closes the browser.

Routine read operations do **not** require that Chrome remain open.

### Evidence

Pinned source:

- `skills/instagram/scripts/auth.ts`
- commit `d793e599...`

Label: **UPSTREAM-SOURCE-PROVEN**.

---

## 6. Upstream session persistence

The upstream project has **two session-related persistence layers**.

### 6.1 Chrome profile

The dedicated Chrome user-data-dir remains reusable for future interactive login/challenge work.

### 6.2 Separate cookie map

`cookie-store.ts` also persists a separate application-level cookie map.

Required:

- `sessionid`
- `csrftoken`
- `ds_user_id`

Useful when present include:

- `mid`
- `ig_did`
- `datr`
- `rur`
- other routing/device cookies.

The tool accepts multiple import formats:

- its own JSON;
- browser-extension cookie JSON;
- Netscape cookies.txt;
- raw Cookie header.

### 6.3 Storage protection

The cookie file is:

- written atomically through a temporary file;
- stored with current-user-only filesystem permissions;
- kept in a private directory.

The cookie JSON itself is not encrypted by `cookie-store.ts`.

This is materially different from Vitreum's encrypted portable profile artifact.

### 6.4 Cookie rotation

HTTP responses can rotate cookies such as CSRF/routing state.

The upstream client merges `Set-Cookie` updates back into the map and later flushes the updated map to disk.

### Evidence

Pinned source:

- `skills/instagram/scripts/cookie-store.ts`

Label: **UPSTREAM-SOURCE-PROVEN**.

---

## 7. Upstream routine read transport

After login, `IgClient` performs direct HTTP requests outside Chrome.

### 7.1 Headers

The client reconstructs Instagram web-client request context using:

- Cookie;
- `X-CSRFToken`;
- `X-IG-App-ID`;
- `X-ASBD-ID`;
- `X-IG-WWW-Claim`;
- `X-Requested-With`;
- Origin;
- Referer;
- Sec-Fetch headers;
- a configured user agent.

### 7.2 Host protection

The client refuses to send the Instagram session to arbitrary hosts.

Only known HTTPS Instagram hosts are accepted.

Redirects are handled manually rather than automatically following an auth-bearing redirect.

This is a good pattern for any future Vitreum session-derived HTTP adapter.

### 7.3 Runtime configuration

The upstream client can refresh web app identifiers from the current Instagram page and persist runtime values such as:

- app ID;
- ASBD ID;
- WWW claim.

This avoids treating every web header as a permanent constant.

### Evidence

Pinned source:

- `skills/instagram/scripts/client.ts`
- `skills/instagram/references/endpoints.md`

Label: **UPSTREAM-SOURCE-PROVEN**.

---

## 8. Upstream read fallback chain

The research client does not depend on one undocumented endpoint.

For each logical read it can try ordered candidates.

Examples in the endpoint reference include:

### Profile

`web_profile_info` candidates.

### Posts

Possible candidates include:

1. feed/user REST form;
2. username REST form;
3. GraphQL `PolarisProfilePostsQuery`;
4. embedded profile media from profile-page data.

### Search

Possible candidates include:

1. web topsearch;
2. mobile-style fbsearch;
3. users search;
4. GraphQL `PolarisAPITopsearchQuery`.

### Media/comments/hashtags

Dedicated REST-like endpoints are normalized behind the client.

### Fallback discipline

The client does **not** blindly keep retrying.

It only falls through to another candidate on endpoint/shape absence such as:

- not found;
- unexpected response shape.

It stops the operation on account signals such as:

- not logged in;
- checkpoint;
- rate limit;
- feedback required.

This matters because a fallback chain that retries through a challenge can make a bad session state worse.

### Evidence

Pinned source:

- `client.ts`
- `endpoints.md`

Label: **UPSTREAM-SOURCE-PROVEN**.

---

## 9. Persisted GraphQL query discovery

This is one of the most useful upstream mechanisms.

Instagram's web application bundles register Relay operations containing current persisted-query document IDs.

The upstream project:

1. loads an Instagram page with the authenticated session;
2. obtains page tokens such as `fb_dtsg` and `lsd`;
3. fetches referenced JavaScript bundles without sending cookies;
4. searches those bundles for Relay operation names and document IDs;
5. caches discovered document IDs for 24 hours;
6. uses them for GraphQL requests.

Examples include:

- `PolarisProfilePostsQuery`;
- `PolarisProfilePageContentQuery`;
- `PolarisAPITopsearchQuery`;
- comment/post operations.

### Important limitation

Discovering the current `doc_id` does not make the protocol stable.

Variable shapes and response shapes can also change.

The upstream documentation explicitly treats some GraphQL variable contracts as experimental and provides a manual re-verification procedure.

### Re-verification model

After an Instagram change:

- open a signed-in Instagram browser;
- inspect current scripts/network;
- search for current operation identifiers;
- refresh configuration/doc IDs;
- update endpoint/parser code when field shapes changed.

### R4 conclusion

This is a valuable **protocol-repair pattern**, not an official or permanent API.

---

## 10. Upstream account safety / request discipline

The research skill enforces bounded activity.

For one research run:

- maximum 12 accounts;
- maximum 50 posts per account;
- at least 1.5 seconds between requests;
- stop on rate limit or checkpoint;
- no follow/like/comment as part of research.

The research instructions say one research run per session is plenty.

These limits are upstream design choices, not Instagram-published safe limits.

R4 treats them as operational guardrails, not platform truth.

### Useful reuse idea

Vitreum should retain the **concept** of:

- bounded research runs;
- explicit maximum breadth;
- pacing;
- stop-on-account-signal;
- resumable later job.

It should not encode the exact 12/50/1.5-second numbers as universal product constants without benchmark evidence.

---

## 11. How upstream finds competitor accounts

The research workflow prefers 5–12 accounts in the same niche, ideally similar or slightly larger.

If handles are not already known, the skill suggests:

- Instagram search by niche keyword;
- hashtag top/recent posts.

This is a useful bootstrap workflow but is **not** a full automatic niche graph.

It does not by itself produce:

- a deep related-account graph;
- local complementary-business graph;
- customer/creator relationship graph;
- multi-hop niche expansion;
- Community Intelligence prioritization.

Those remain separate Coach concerns.

---

## 12. How upstream calculates outliers — exact truth

This is an important correction to earlier high-level descriptions.

### 12.1 Metric

The research swipe file uses:

`engagement = likes + comments`

If like count is hidden/unavailable, the post is excluded rather than using comments alone.

### 12.2 Baseline

For each account:

`baseline = median(public engagement across sampled posts)`

### 12.3 Multiple

For each post:

`outlier_multiple = post engagement / account median engagement`

### 12.4 Default threshold

The research skill invokes swipe with:

`--min 3`

So the default outlier is:

`>= 3x own-account median public engagement`

### 12.5 Minimum sample warning

The research skill says an account with fewer than six posts read is too thin to judge.

### 12.6 What it does **not** use

The swipe threshold does not use:

- Reel views;
- reach;
- impressions;
- saves;
- sends/shares;
- watch time;
- retention;
- profile visits;
- follows from post.

The source explicitly marks these as unavailable from the web-session public analytics path / Insights-only.

### Evidence

Pinned source:

- `skills/instagram/scripts/analytics.ts`
- `skills/instagram-research/SKILL.md`

Label: **UPSTREAM-SOURCE-PROVEN**.

---

## 13. Is the 3x method good?

It is useful as a simple candidate filter.

Why:

- relative-to-creator performance is better than a universal raw-view threshold;
- median is robust to one extreme viral post;
- cross-account comparison becomes easier.

But R4 does **not** accept `3x` as Vitreum's trend truth.

Weaknesses:

1. public engagement is not the same as distribution/reach;
2. posts with hidden likes disappear from scoring;
3. comments may be disproportionately influenced by controversy;
4. different formats may have different normal engagement profiles;
5. sample recency/window is not inherently a trend lifecycle;
6. there is no velocity/time-series requirement;
7. one creator outlier is not a trend.

For Vitreum, any future outlier record should retain:

- metric;
- comparator;
- baseline value;
- baseline sample size;
- sampling window;
- format;
- multiple;
- observed_at;
- source.

Do not reduce it to one Boolean.

---

## 14. What upstream calls a hook

The research workflow initially sets:

`hook = first non-empty line of caption, maximum 140 characters`

That is the value emitted in the swipe file.

This is **not** equivalent to:

- first spoken line;
- first on-screen text;
- first visual event;
- first-frame composition;
- first two seconds of editing.

The separate content tooling acknowledges those richer hook concepts, but the research swipe itself does not automatically extract them from the Reel video.

### Consequence

The upstream research workflow can identify **caption-opening patterns** cheaply.

It does not provide complete Reel hook understanding.

That distinction is critical for R6 later.

---

## 15. Hook taxonomy and scoring

The repository includes `hooks.json` with 26 named hook formulas.

Examples include:

- Cost Confession;
- Negative Command;
- Nobody Tells You;
- Time Collapse;
- Before And After;
- Cold Open Demo;
- Contrarian Flip;
- Reveal.

Each formula includes a regular expression for matching text.

Classification is performed in a static specificity order.

### Hook score

`hook-score.ts` is explicitly local deterministic logic.

It scores five text properties:

1. length;
2. specificity;
3. stakes;
4. front-loading;
5. viewer address.

It also applies deterministic dealbreakers.

The file explicitly says:

> it is not a view predictor.

No LLM or external AI is required for this hook score.

### R4 interpretation

This is useful as:

- a vocabulary;
- a cheap heuristic prefilter;
- inspiration for deterministic features.

It is **not** suitable as Vitreum's multilingual hook truth.

The current rules are heavily English-specific.

Persian and other languages would require a different semantic layer.

---

## 16. How format is extracted

The upstream Instagram client normalizes each post into a format label such as:

- reel;
- carousel;
- photo;
- video;
- unknown.

The research aggregation then compares which formats appear disproportionately among outliers.

This is useful metadata-level format analysis.

It does not by itself understand internal Reel editing grammar such as:

- talking head → B-roll → reveal;
- 0.8-second cut cadence;
- before/process/after;
- split-screen;
- text-message reenactment;
- transition style.

Those require media understanding or deeper structured analysis.

Again, that belongs later in R6.

---

## 17. Cross-account pattern logic

After outliers are selected, the skill asks the agent/user to aggregate:

- hook formulas;
- formats;
- repeated topics.

It suggests that a topic winning on three or more accounts is a strong signal.

This is a reasonable **research heuristic**, not a statistical trend model.

There is no implemented:

- trend lifecycle;
- independent-creator velocity history;
- audio acceleration;
- first-seen/last-seen;
- geographic spread;
- time-decay model;
- confidence calibration.

So this project proves a useful competitor swipe workflow, not a complete Trend Radar.

---

## 18. Upstream session failure model

The HTTP client classifies failures into typed categories including:

- `not_logged_in`;
- `checkpoint`;
- `rate_limited`;
- `feedback_required`;
- `not_found`;
- `bad_request`;
- `server_error`;
- `unexpected_response`.

The important behavior is:

> authentication/rate/checkpoint signals are terminal for the current candidate chain.

The client does not use "try more endpoints" as a way to push through an account restriction.

That principle is appropriate for Vitreum.

---

## 19. Vitreum second-login architecture — actual implementation

Vitreum's current second-login path is not a generic cookie importer.

It is a product-bound browser identity system.

### Product boundary

`backend/src/Vitreum.Social/AdvancedBrowserService.cs`

requires an official Instagram connection first.

For `StartAsync`:

1. Vitreum gets the official Instagram identity;
2. it requires both official username and official platform user ID;
3. it derives a browser profile ID from the Vitreum tenant;
4. it calls the Advanced Browser bridge with:
   - tenant profile ID;
   - expected username;
   - expected platform user ID.

The profile ID is:

`tenant-{TenantId}`

### Consequence

The Advanced browser cannot silently bind to any Instagram account the user happens to log into.

This is a stronger product invariant than the upstream standalone CLI.

---

## 20. Vitreum browser runtime

`VitreumBrowserRuntime` owns:

- one normal Chromium-compatible backend;
- one `ChromeController`;
- one `AdvancedBrowserSession`.

There is one logical active browser runtime slot.

Different durable profiles can be switched through that slot.

### Source

`src/goose_video_studio/vitreum_browser/runtime.py`

Label: **SOURCE-PROVEN**.

---

## 21. Vitreum profile persistence

`ChromeController` defines the Chrome profile itself as durable session state.

Chrome owns:

- cookies;
- local storage;
- IndexedDB;
- other browser session data.

Calling `stop()` does not intentionally erase the profile.

When a portable profile store is configured, stop also checkpoints the profile.

### Portable artifact

`PortableProfileStore`:

- excludes transient process locks/caches;
- archives durable profile state;
- encrypts the archive with Fernet;
- restores it later into a compatible profile directory.

The active Chrome user-data-dir remains a normal Chrome directory while in use; the **portable artifact** is encrypted.

### Source

- `controller.py`
- `profile_store.py`

Label: **SOURCE-PROVEN**.

---

## 22. Vitreum CDP identity verification

`CdpViewer.authenticated_identity()` already performs a relevant authenticated Instagram web read.

It:

1. reads Instagram cookies through CDP;
2. requires `sessionid` and `ds_user_id`;
3. executes a fetch **inside the Instagram page context**:
   - `/api/v1/users/{ds_user_id}/info/`
   - `credentials: include`
   - `cache: no-store`
   - X-Requested-With header;
4. reads returned Instagram user ID and username;
5. verifies the returned user ID equals the `ds_user_id` cookie.

### Importance

Vitreum therefore already proves the core technical concept:

> A durable authenticated Chrome profile can be used through CDP to make a structured authenticated Instagram web request without scraping the DOM.

We do **not** need the upstream project to prove that concept.

The upstream adds breadth and fallback mechanics.

---

## 23. Vitreum challenge/login state machine

During the active viewer:

### Challenge

If:

- URL indicates challenge/checkpoint; or
- the page visibly indicates a verification challenge,

Vitreum returns:

`challenge_required`

and keeps the interactive viewer active so the human can complete it.

### Login needed

If a visible login form exists and no session cookie is present:

`reauth_required`

### Authenticated

If:

- session cookie exists; and
- authenticated identity was read; and
- username matches official expected username,

Vitreum persists the verified platform identity and closes the interactive runtime.

### Wrong account

If authenticated Instagram username does not match the official expected identity:

- verified auth marker is cleared;
- Instagram auth/storage is cleared;
- runtime closes fail-closed;
- state = `wrong_account`.

This is stronger than "session cookies exist."

---

## 24. Vitreum verified-auth marker

Vitreum also persists a product-level marker for the verified platform user ID.

If the profile has previously been verified against the same expected platform user, status can report authenticated without reopening the viewer.

If the official bound platform user changes, the old verified auth state no longer matches.

This is a product identity invariant not present in the upstream standalone research tool.

---

## 25. Fundamental session-model difference

### Upstream

```
Chrome profile
   ↓
CDP cookie capture
   ↓
plain/private cookie JSON
   ↓
direct HTTP client
```

The direct HTTP cookie map becomes the routine read credential.

### Vitreum

```
tenant profile
   ↓
Chrome owns session state
   ↓
CDP/page-context operations
   ↓
encrypted portable profile checkpoint
```

The browser profile remains the session source of truth.

### R4 recommendation

Do not replace Vitreum's profile model with a standalone cookie-file model.

If a future Scout HTTP adapter needs cookies, prefer one of these in order:

1. page-context fetch through the real browser when the browser is already active;
2. ephemeral in-memory cookie/header material derived from the Scout profile for a bounded read job;
3. only if necessary, a separate encrypted Scout transport credential artifact.

Avoid creating a long-lived second plaintext secret store just because the upstream project does.

---

## 26. Fundamental identity-model difference

### Upstream

The auth helper accepts whichever Instagram identity produced valid required cookies and is no longer on login/challenge UI.

There is no product-level "expected account" invariant inside `getInstagramCookiesViaChrome`.

### Vitreum customer Advanced

The browser login must correspond to the account already connected through the official connection.

Expected username and platform user ID come from Vitreum's official Instagram connection state.

Wrong identity fails closed.

### Scout implication

A disposable Vitreum Scout should **not** use the customer-bound `AdvancedBrowserService` as-is.

The reusable pieces are lower-level:

- `VitreumBrowserRuntime`;
- `ChromeController`;
- `PortableProfileStore`;
- CDP utilities/concepts.

The Scout should have its own explicit internal account identity/purpose, separate from customer Advanced profile IDs.

---

## 27. Browser-runtime difference

### Upstream

Chrome runs only for interactive login/cookie capture in the normal research path.

Routine research runs via direct HTTP and therefore does not occupy a Chrome process continuously.

### Vitreum today

The product has one logical active Advanced Browser runtime slot.

If research is implemented only with browser/page-context reads, every Scout collection job occupies that slot while it runs.

### Reuse implication

The upstream architecture demonstrates a useful optimization:

> browser for authentication/repair; structured HTTP for bounded read collection.

But R4 does not decide whether Vitreum should implement the HTTP replay route. R3 currently ranks instagrapi as the primary self-managed collector and web-session extraction as companion/fallback.

R4 only shows that the upstream direct-web pattern is technically compatible with Vitreum's browser foundation.

---

## 28. What can be reused almost directly as design patterns

### 28.1 Typed logical endpoint adapter

Define logical operations such as:

- profile;
- account posts;
- media;
- comments;
- search;
- hashtag.

Hide raw endpoint URLs behind a protocol adapter.

**Reuse value: high.**

### 28.2 Candidate fallback chain

For one logical read:

```
known REST candidate
   ↓ missing/shape failure only
current GraphQL candidate
   ↓ missing/shape failure only
embedded page data
```

Stop on account-level restriction.

**Reuse value: high.**

### 28.3 Persisted-query discovery

Discover current Relay operation IDs from live Instagram web bundles instead of permanently hard-coding only one doc ID.

**Reuse value: high as fallback/repair tooling.**

### 28.4 Provenance

Upstream returns which candidate answered (`via`).

Vitreum should similarly persist acquisition provenance.

Example:

```text
method = WEB_SESSION
transport = REST | GRAPHQL | EMBEDDED
operation = PROFILE_POSTS
parser_version = ...
observed_at = ...
```

**Reuse value: very high.**

### 28.5 Typed stop conditions

Challenge, not-logged-in and rate-limit states should stop a research job rather than trigger more fallback requests.

**Reuse value: very high.**

### 28.6 Bounded research jobs

Hard caps on accounts/posts and explicit sample-size annotations are useful.

Exact upstream numbers should remain configurable/experimental.

**Reuse value: high.**

---

## 29. What should be reused only conceptually

### 29.1 Account-relative median

The relative-baseline concept is good.

The exact metric and threshold are not universal.

Reuse:

`candidate performance / relevant creator baseline`

Do not freeze:

`(likes + comments) / median(likes + comments) >= 3`

### 29.2 Swipe-file output

A compact record of:

- creator;
- post;
- format;
- relative performance;
- hook;
- topic;
- evidence URL;

is useful.

Vitreum should enrich it with provenance, time, language, geography, audio and actual comparator semantics.

### 29.3 Pattern repetition across accounts

Cross-account recurrence is useful trend evidence.

But "three accounts = trend" should remain a heuristic input, not a hard rule.

---

## 30. What should **not** be copied as product truth

### 30.1 3x engagement threshold

Reason:

- not validated as universal;
- not view/reach-based;
- format and niche differences matter;
- hidden likes remove posts.

### 30.2 First caption line = hook

Reason:

- visual and spoken hooks can differ completely;
- many Reels have weak/no caption yet strong opening;
- subtitles/on-screen text may carry the true hook.

### 30.3 English regex hook taxonomy as universal

Reason:

- language-specific;
- Persian syntax and rhetorical patterns differ;
- formula naming can help ideation but is not multilingual inference.

### 30.4 Cookie JSON as default session source

Reason:

- duplicates a sensitive credential outside the browser profile;
- Vitreum already has stronger full-profile persistence;
- page-context fetches already work.

### 30.5 Customer Advanced profile as Scout profile

Reason:

- customer Advanced has an official identity invariant;
- Scout is an internal disposable research identity;
- their lifecycle and authorization semantics are different.

### 30.6 Upstream write/publish paths

R4 concerns read-side research.

No upstream write code is required for Growth Coach discovery.

---

## 31. Does upstream require AI?

For the `instagram-research` swipe workflow itself:

**No external AI is required for the core mechanics.**

Deterministic code handles:

- fetching;
- normalization;
- engagement median;
- outlier multiple;
- first caption line;
- format labels;
- static hook taxonomy;
- heuristic hook score.

An LLM/agent can use the resulting structured output to synthesize ideas, but the acquisition and scoring code itself is local deterministic logic.

This is important because the workflow's usefulness does not depend on an expensive model.

However, the workflow does **not** perform rich video understanding.

R6 will separately evaluate media-understanding tools and managed AI cost.

---

## 32. Does upstream understand video editing/scenario?

Not in the core `instagram-research` swipe.

The repository contains separate video-breakdown/remake skills, but R4 must not conflate them with the research skill.

The swipe workflow primarily understands:

- public post counters;
- normalized media type;
- caption;
- first caption line;
- comments on demand.

It does not automatically derive from every competitor Reel:

- shot list;
- transitions;
- cut rhythm;
- spoken transcript;
- on-screen text;
- visual hook;
- scenario arc;
- CTA timing.

Therefore it cannot alone answer the full Coach question:

> "What exact Reel scenario/edit/audio should I make today?"

It supplies useful candidate evidence, not the whole intelligence layer.

---

## 33. Data Vitreum currently lacks if we wanted this workflow

Vitreum's second-login foundation does not yet expose a general read adapter for:

- arbitrary profile lookup;
- profile post pagination;
- arbitrary media info;
- comments;
- hashtag query;
- search;
- GraphQL persisted-query discovery;
- normalized public post model;
- competitor swipe calculation.

These are the real gaps the upstream code illuminates.

The browser/login foundation itself is **not** the gap.

---

## 34. Data model Vitreum should prefer

If this design pattern is ever implemented, keep protocol data out of Coach domain contracts.

### Example acquisition record

```text
InstagramPublicObservation
  observation_id
  scout_account_id
  surface
  logical_operation
  seed_or_query
  subject_id
  observed_at

  transport
    PRIVATE_MOBILE
    WEB_REST
    WEB_GRAPHQL
    WEB_EMBEDDED
    BROWSER_PAGE_CONTEXT

  upstream_operation_name
  parser_version
  raw_evidence_ref
```

### Example relative-performance record

```text
RelativePerformanceEvidence
  media_id
  metric
  numerator
  comparator
  baseline_value
  baseline_sample_size
  baseline_window
  multiple
  observed_at
```

Do not persist merely:

`viral = true`

---

## 35. Reuse map

| Upstream component/concept | Reuse level | Vitreum target |
|---|---|---|
| Chrome login via CDP | Already implemented | keep Vitreum |
| Dedicated durable profile | Already stronger | keep Vitreum |
| Cookie extraction | selective only | ephemeral Scout transport if needed |
| Plain cookie file | reject default | avoid second secret store |
| HTTP request headers/client | conceptual | isolated Scout web adapter |
| Known-host restriction | strong reuse | security boundary |
| REST candidate chain | strong reuse | Scout acquisition |
| GraphQL doc-id discovery | strong reuse | web fallback/repair |
| Embedded page fallback | optional reuse | web fallback |
| typed auth/rate/checkpoint errors | strong reuse | collector stop semantics |
| 1.5s pacing | concept only | benchmark/config |
| 12 accounts / 50 posts | concept only | bounded job policy |
| engagement median | concept only | evidence feature |
| 3x threshold | do not freeze | experiment only |
| caption first-line hook | weak feature only | evidence input |
| 26 English hook regexes | reference only | not domain truth |
| static hook scorer | optional cheap feature | not predictor |
| swipe file | strong product pattern | normalized evidence view |
| "3 accounts = strong signal" | heuristic only | recurrence feature |
| publish/comment code | not R4 reuse | out of scope |

---

## 36. Security comparison

### Upstream strengths

- session only sent to known HTTPS Instagram hosts;
- redirects are not blindly followed;
- cookie file uses restrictive filesystem permissions;
- challenge/rate states stop request chains;
- sensitive response text is redacted.

### Upstream weaknesses relative to Vitreum

- standalone cookie map is another bearer credential artifact;
- no product-level expected-account binding in login helper;
- no tenant model;
- no encrypted cookie artifact in the inspected cookie-store implementation.

### Vitreum strengths

- official connected account provides expected identity;
- wrong-account fail closed;
- credentials/OTP are not Vitreum product state;
- full browser profile is durable;
- portable profile artifact is encrypted;
- route/session lifecycle fails closed;
- profile ID is tenant-derived.

### Vitreum current gap

No generalized research transport exists yet.

---

## 37. Operational comparison

### Upstream research path

After initial login:

- browser cost is low;
- direct HTTP is fast;
- requests are structured;
- endpoint maintenance is the main burden.

### Browser-only Vitreum research path

Without a new read adapter:

- every read job requires Chrome;
- the one logical browser slot is occupied;
- DOM/UI or page-context scripting must drive the job;
- structured extraction is possible but tied to browser uptime.

### R4 interpretation

For low infrastructure, the upstream split is attractive:

`browser for session establishment + HTTP for data collection`

But because R3 currently ranks instagrapi first, R4 does not recommend independently building a full web HTTP client immediately.

The more conservative sequence is:

1. use instagrapi for structured primary reads;
2. use Vitreum Browser/CDP for auth/verification;
3. reuse upstream web-session mechanics only for missing/broken surfaces;
4. expand to a durable web adapter only if benchmark evidence justifies the maintenance.

---

## 38. Exact overlap

Both systems already share these architectural primitives:

- real Chrome/Chromium;
- dedicated persistent profile;
- loopback CDP;
- human login on real instagram.com;
- no product password/OTP form;
- reading HttpOnly Instagram cookies through CDP;
- detecting session/challenge state;
- preserving session across runs.

Therefore importing the upstream auth layer would duplicate work.

---

## 39. Exact gap upstream fills conceptually

Upstream has a generalized read/client layer Vitreum does not currently have:

```
authenticated session
  -> normalized HTTP client
  -> logical operation
  -> fallback candidates
  -> normalized result
  -> provenance
  -> research calculation
```

This is the highest-value lesson from R4.

---

## 40. Exact gap Vitreum fills better

Vitreum has a stronger product/session boundary upstream does not have:

```
tenant
  -> official Instagram binding
  -> expected platform identity
  -> durable profile
  -> browser login
  -> authenticated in-page identity verification
  -> wrong-account clearing
  -> encrypted portable profile artifact
```

This should not be weakened merely to imitate an open-source CLI.

---

## 41. Should we literally vendor/copy upstream code?

R4 recommendation:

**No, not as a whole.**

Reasons:

1. Vitreum's backend/runtime is different;
2. auth/profile logic would duplicate stronger existing code;
3. many endpoint contracts are undocumented and intentionally volatile;
4. TypeScript/Bun client would introduce another runtime path if copied directly;
5. R3 already identifies a Python-native primary collector candidate;
6. the most valuable parts are patterns and small protocol mechanisms.

If a specific fallback mechanism becomes necessary later, its license is MIT, but any code reuse should still be isolated, attributed and tested against current protocol behavior.

---

## 42. Should we copy the GraphQL doc-id discovery idea?

**Yes, if a web fallback is needed.**

It solves a real maintenance problem:

hard-coded persisted query IDs expire.

But implement it as:

- an isolated protocol-repair module;
- no Coach-domain dependency on doc IDs;
- short cache;
- explicit parser/version provenance;
- stop on unexpected variable/response shape.

Do not make auto-discovered doc IDs a claim that the endpoint is stable.

---

## 43. Should we copy the cookie replay architecture?

**Not by default.**

Vitreum already proves a safer alternative:

- launch/restore actual profile;
- perform fetch inside Instagram page context.

Cookie replay becomes attractive only when:

- Chrome slot cost is materially limiting;
- direct HTTP throughput is necessary;
- browser-context extraction cannot meet scheduled workload.

For <=5 customers, this is a benchmark decision, not an obvious requirement.

---

## 44. Can the existing Vitreum second-login become the Scout directly?

Not the product-level service.

`AdvancedBrowserService` is customer-bound and requires official identity.

The Scout is an internal disposable research account.

Correct reuse boundary:

### Reuse

- Chromium backend;
- ChromeController;
- durable profile;
- PortableProfileStore;
- CDP utilities/patterns;
- challenge/login browser experience;
- page-context fetch technique.

### Keep separate

- tenant customer profile IDs;
- official Zernio expected identity;
- customer viewer semantics;
- customer Advanced authorization;
- customer route ownership.

A Scout must have its own profile/account ownership semantics.

---

## 45. Can one current Vitreum browser slot support the Scout?

Technically, bounded jobs can reuse the same lower-level runtime mechanism.

Operationally, a continuously scheduled Scout would compete with customer Advanced sessions because current Phase-1 runtime intentionally has one logical active slot.

R4 therefore recommends **no always-on browser crawler**.

Possible later options:

- bounded scheduled Scout browser windows when the slot is free;
- direct structured collector for routine reads;
- separate logical Scout runtime only if measured contention requires it.

R4 does not choose among them.

---

## 46. What the upstream project teaches us about "trend"

The upstream workflow's strongest concept is:

> compare a post with its own creator baseline, then look for repeated patterns across multiple independent accounts.

This is directionally useful.

But it is not a trend lifecycle system.

To become Vitreum trend evidence, the workflow would still need:

- publication time;
- repeated observations;
- independent creator count;
- velocity;
- first seen / last seen;
- audio identity/history;
- language/geo;
- semantic/visual fingerprint;
- recurrence across time.

Those gaps are intentionally deferred to later research tasks.

---

## 47. Important correction to previous language

Earlier high-level descriptions could make the project sound like:

> "It finds 3x median viral Reels and extracts hooks/formats."

The precise description is:

> It fetches public posts from selected Instagram accounts using the user's authenticated web session, computes a public-engagement outlier multiple from likes+comments versus that account's sampled median, labels media format from post metadata, takes the first caption line as a hook candidate, then uses a static text taxonomy/score and human/agent aggregation to identify repeated patterns.

That is substantially narrower and more accurate.

This correction should govern all later Growth Coach reasoning.

---

## 48. R4 recommendation for Vitreum

### Keep

Vitreum's existing second-login architecture unchanged.

### Reuse as design patterns

1. logical read operations behind an adapter;
2. candidate REST/GraphQL/embedded fallback;
3. persisted-query discovery from current web bundles;
4. strict known-host credential boundary;
5. typed account restriction states;
6. bounded/paced research runs;
7. acquisition provenance;
8. account-relative performance evidence.

### Do not freeze

- exact endpoints;
- exact request gap;
- exact research caps;
- 3x threshold;
- likes+comments metric;
- caption-first-line hook;
- static English taxonomy.

### Do not build in R4

- new web HTTP client;
- new cookie vault;
- new Scout account;
- browser crawler;
- outlier service;
- hook classifier.

R4 is research only.

---

## 49. Owner-facing answer

The upstream project does **not** replace what Vitreum built for the second login.

Vitreum's current implementation is stronger where product correctness matters:

- durable browser identity;
- customer tenancy;
- official-account cross-check;
- wrong-account fail closed;
- encrypted portable profile artifact.

The upstream is stronger in one missing area:

> turning a valid Instagram web session into a low-overhead structured read client for competitor research.

The sensible reuse is therefore:

```
Vitreum Browser / profile / identity
            |
            +---- session establishment and repair
            |
            v
provider-neutral Scout read adapter
            |
            +---- instagrapi primary (R3 candidate)
            |
            +---- web REST / GraphQL fallback
                    informed by proyecto26 patterns
            |
            v
normalized evidence
            |
            v
Vitreum-owned outlier/trend intelligence
```

Do not copy the upstream 3x engagement rule or hook regex system as product truth.

---

## 50. Source register — upstream

All upstream source references below were inspected at:

`proyecto26/instagram-ai-plugin@d793e5995b583fe220c934bddd2b810b0f654bac`

### Identity/version

1. `plugin.json`
   - version 0.1.0;
   - MIT;
   - project description and repository.

2. GitHub commit history
   - pinned latest inspected commit dated 2026-11-18.

### Research workflow

3. `skills/instagram-research/SKILL.md`
   - account selection;
   - bounds;
   - swipe command;
   - >=3x rule;
   - reverse-engineering procedure;
   - repeated-topic heuristic.

### Authentication/session

4. `skills/instagram/scripts/auth.ts`
   - browser launch;
   - loopback CDP;
   - cookie capture;
   - session/challenge checks;
   - browser close.

5. `skills/instagram/scripts/cookie-store.ts`
   - required cookies;
   - supported import formats;
   - private cookie persistence;
   - Set-Cookie rotation.

6. `skills/instagram/scripts/client.ts`
   - HTTP headers;
   - known-host validation;
   - pacing;
   - typed errors;
   - fallback semantics;
   - runtime config.

### Protocol

7. `skills/instagram/references/endpoints.md`
   - REST candidates;
   - GraphQL persisted queries;
   - doc-id discovery;
   - evidence levels;
   - re-verification procedure.

### Outlier/analytics

8. `skills/instagram/scripts/analytics.ts`
   - engagement definition;
   - median;
   - outlier multiple;
   - missing metrics;
   - first-line hook.

### Hook system

9. `skills/instagram-content/scripts/hooks.json`
   - 26 static hook formulas;
   - regex classifiers.

10. `skills/instagram-content/scripts/hook-score.ts`
    - deterministic text heuristic score;
    - explicit statement that it is not a view predictor.

---

## 51. Source register — Vitreum

### Product service

1. `backend/src/Vitreum.Social/AdvancedBrowserService.cs`
   - official Instagram connection required;
   - expected username/platform ID;
   - tenant-derived profile ID;
   - bridge calls and public status.

### Browser/CDP bridge

2. `poc/instagram_connection/advanced_browser_bridge.py`
   - CDP cookie inspection;
   - authenticated in-page Instagram identity fetch;
   - login/challenge detection;
   - wrong-account clearing;
   - verified-auth marker;
   - viewer lifecycle.

### Runtime

3. `src/goose_video_studio/vitreum_browser/runtime.py`
   - one managed logical browser slot;
   - composition of backend/controller/session.

4. `src/goose_video_studio/vitreum_browser/controller.py`
   - durable user-data-dir;
   - activate/switch/stop;
   - profile checkpoint.

5. `src/goose_video_studio/vitreum_browser/profile_store.py`
   - encrypted portable profile artifact;
   - restore;
   - transient-cache exclusion.

6. `src/goose_video_studio/vitreum_browser/session.py`
   - route lifecycle;
   - fail-closed route behavior.

### Verification source

7. `tests/unit/test_advanced_browser_bridge.py`
   - authenticated state;
   - wrong-account fail closed;
   - DOM username is insufficient;
   - restored verified-auth state.

8. `tests/unit/test_vitreum_browser_control.py`
   - persistent profiles;
   - switching;
   - portable encrypted profile behavior.

9. `tests/unit/test_vitreum_browser_runtime.py`
10. `tests/unit/test_vitreum_browser_session.py`

### Accepted continuity

11. `HANDOFF_CURRENT.md`
    - accepted one-slot/durable-profile semantics;
    - official identity binding;
    - no credential product state.

---

## 52. Final R4 decision

**The open-source project is useful, but for a narrower reason than initially assumed.**

It proves a workable, low-cost architecture for:

`real browser session → structured web reads → endpoint fallback → relative competitor swipe research`

It does **not** provide a complete Trend/Content Intelligence engine.

Vitreum should retain its own stronger second-login/session foundation and, if later benchmarks justify it, borrow only the read/protocol-repair patterns from the upstream implementation.

No implementation decision is frozen here. R5 will separately answer whether self-managed outlier/research tooling can eliminate external providers.
