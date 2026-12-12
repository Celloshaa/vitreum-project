# Vitreum Phase 1 — Hermoso Live Qualification

Date: 2026-11-20
Scope: Hermoso qualification only. This report does not start fallback implementation, Admin implementation, Story implementation, or a provider migration.

## Decision

**Do not switch Vitreum from the current Zernio baseline to Hermoso in this phase.**

Hermoso is a serious challenger with attractive base economics and a real SaaS/backend integration model. The API-first re-qualification below now live-proves Hermoso CLI authentication, the versioned `/v1` backend contract, a healthy direct-Instagram connection for `vitreum_2`, and several connected-account read surfaces. It still does **not** justify a provider switch yet because two-tenant completion, a fresh within-window outbound DM reply, Meta-connector Like, and real Vitreum webhook ingress remain incomplete.

Two Community Growth Coach requirements are also not satisfied by Hermoso's current official Instagram surface:

- Instagram Follow/Unfollow: **NOT_SUPPORTED** in the current official action surface found during this qualification.
- Arbitrary external top-level Instagram comment: **NOT_SUPPORTED** in the current official action surface found during this qualification.

Therefore Hermoso does not eliminate the need for a narrowly scoped independent fallback for unsupported Community writes, and it has not displaced Zernio's existing live acceptance evidence for Admin transport.

Zernio remains the current provider baseline. The provider choice must remain adapter-neutral so Hermoso can be re-qualified later without changing Vitreum domain identity.

## API-first re-qualification — 2026-11-20

This section **supersedes earlier UI-only blocker conclusions below**. Historical UI/OAuth observations remain useful evidence, but Vitreum is not a Hermoso-dashboard wrapper. The production integration model is server/API-first:

```text
Vitreum domain decision
-> ActionIntent
-> Vitreum policy / authorization / durable state
-> provider-neutral social adapter
-> Hermoso REST /v1 (modeled resources) or /v1/tools (dynamic tool surface)
-> Instagram / Meta

Hermoso UI
-> only unavoidable provider setup, OAuth/consent, billing/review boundaries
```

### Backend surface — LIVE_PROVEN

- Official Hermoso CLI loopback authentication completed successfully; the resulting credential is stored locally by the CLI and was never copied into chat, shell arguments, Markdown, or screenshots.
- Authenticated server-side REST calls to `/v1`, `/v1/brands`, `/v1/connections`, and `/v1/channels` returned HTTP 200.
- Live API version observed: `2026-08-26`.
- Hermoso's live compatibility contract distinguishes modeled `/v1` resources from the evolving `/v1/tools` passthrough. Vitreum should hard-code modeled resources only and introspect/version-guard tool passthrough where used.
- Live rate-limit headers were present on modeled reads; the documented per-key budget remains approximately 300 reads/minute and 60 writes/minute.

### Direct Instagram connection — LIVE_PROVEN

- `/v1/connections` reports direct Instagram `@vitreum_2` connected with `needs_reconnect=false`.
- `/v1/channels` simultaneously reports the Instagram `meta` channel as not connected. This is intentional surface separation: the modeled Instagram channel row represents the Meta/Facebook connector and **must not** be used as the sole connection source of truth for a direct Instagram-login connection.
- Vitreum adapter logic must therefore resolve connection state from `/v1/connections` / provider-specific state, not from `channels.connected` alone.

### Connected-account reads — LIVE_PROVEN on `vitreum_2`

- `list_inbox` returned the controlled Instagram DM item from `vitreum_1`.
- That historical DM is an Instagram message type Meta does not expose to apps; Hermoso correctly returns an unavailable/unsupported representation while still exposing `canReply=true`. Admin Core must tolerate unavailable message bodies instead of treating every inbound item as text.
- `list_instagram_media` returned the account's live media.
- `list_meta_stories` returned the live Story and current metrics.
- `instagram_story_insights` returned retained Story insight state and identifies the Story as published through Hermoso.
- `instagram_insights` returned current account/profile metrics.
- `list_meta_comments` returned HTTP 200 for the controlled Instagram media and an empty comment set.

### DM reply window — LIVE error semantics, fresh write still pending

- `reply_to_inbox_item` against the old controlled DM returned HTTP 403 because the message is outside Meta's allowed reply window.
- The provider error explicitly warns that this result alone must not be interpreted as a broken connection or solved by blind reconnect.
- A **fresh** inbound QA DM is still required to live-prove an outbound reply inside the allowed window. Zernio's current `vitreum_1` account is independently marked as needing reconnection, so Phase 1B-R did not detour into repairing Zernio merely to synthesize this fixture.

### Official Instagram Like boundary — LIVE_PROVEN limitation

- `like_instagram` against a controlled media id returned HTTP 400 before any Like was created.
- Hermoso explicitly states that API Like is available only for Instagram accounts connected through the **Meta / Facebook Login connector**; Meta exposes no likes edge for a direct Instagram-login connection.
- Therefore direct Instagram login is sufficient for several Admin/Story surfaces but **not** the official Like route needed by Community Growth Coach.
- The Meta connector OAuth entrypoint is live-proven, but the managed QA browser currently has no authorized Facebook personal-profile session. Official Like remains **PROVIDER_BLOCKED pending Meta connection**, not LIVE_PROVEN.

### SaaS brand / tenant model — LIVE_PROVEN in part

- Hermoso's intended commercial integration is `brand per customer -> server-generated connect link -> customer OAuth/consent -> brand-scoped API/webhooks`.
- A dedicated QA brand and short-lived Instagram connect link were created server-side without exposing the bearer link or API credential.
- The customer-facing connect-link page opened successfully and proceeded to Instagram's own OAuth page.
- An invalid `X-Hermoso-User` value returns HTTP 404 `brand_not_found`, proving the account-wide key cannot silently act on an arbitrary nonexistent brand id.
- Dedicated-brand OAuth for `vitreum_1` passed primary credential authentication **and WhatsApp 2FA**. Instagram then redirected to `accounts/suspended/`; live inspection showed a mandatory new-mobile-number checkpoint, and the owner subsequently reported that Instagram also requests **Upload a verification selfie**. No underlying suspension reason is exposed. `vitreum_1` is therefore retired from further Phase 1B-R testing for now; do not retry login/OTP/selfie/recovery from automation.

### Webhook/event contract

- Hermoso signed webhook delivery is **LIVE_PROVEN** on the default brand: backend alert state recorded a signed test webhook delivered with HTTP 200 and a successful redelivery (2 attempts total) for the same message id.
- The webhook events configured for the proof were `posts`, `connections`, and `inbox`. After preserving the delivery evidence, the temporary webhook connector was disconnected cleanly through the backend API so no dead test sink remains attached. A production Vitreum ingress still needs Vitreum-owned signature verification, deduplication, durable persistence, retry handling, and tenant routing, but Hermoso's provider-side signed delivery/redelivery behavior itself is now live-proven.

### Cost-control observation

- `search_instagram` cost estimation reported about 6 credits for the requested discovery run. The search was **not executed and no credits were charged**. Production Coach discovery must therefore include explicit cost budgeting/cache/index reuse rather than calling paid discovery blindly.

### Current provider decision after API-first evidence

**Do not switch yet.** Hermoso is materially stronger than the original UI-only qualification suggested and is now a credible API-first transport candidate. `vitreum_2` remains healthy with all requested direct-Instagram scopes held and no scope drift; inbox/media/Story/insights reads, scheduled Story publish/readback, and signed webhook delivery/redelivery are live-proven. Remaining decisive gaps are a fresh within-window outbound DM reply, Meta-connector Like with an authorized Facebook session, and replacement of the blocked second QA tenant if two-tenant live proof is still required. Instagram Follow/Unfollow and arbitrary external top-level Comment remain official gaps unless new evidence proves otherwise.

## Evidence rules

Statuses in this report:

- **LIVE_PROVEN** — exercised end-to-end against the relevant live system/account in this phase.
- **DOCUMENTED_NOT_PROVEN** — current Hermoso official documentation or live product UI exposes the capability, but it was not completed against the authorized QA Instagram accounts.
- **BLOCKED** — the live test was attempted and reached a concrete external/runtime gate that could not be safely crossed in this phase.
- **NOT_SUPPORTED** — no official Hermoso Instagram capability supporting the required action was found after current documentation/product-surface review.

Authorized Instagram write-test identities remain only:

- `vitreum_1`
- `vitreum_2`

No credentials, auth codes, tokens, phone numbers, or one-time sign-in links are recorded here.

## 1. Live qualification performed

### 1.1 Managed browser/proxy prerequisite

The Developer-managed Browser runs on the local Runner. Its traffic is routed through the owner's server-side proxy; the Browser itself is not a cloud-browser service.

#### Managed Browser risk diagnosis — 2026-11-20

Read-only fingerprint inspection does **not** support a bad-User-Agent/obvious-automation explanation: the local managed Browser presents a normal Windows Chrome 157 UA/client-hints pair and `navigator.webdriver=false`. The risk-relevant inconsistency is at the proxy/network layer: Browser timezone is `America/Los_Angeles`, while the owner's proxy egress geolocates to Kansas City / `America/Chicago`, and the egress ASN is hosting-class. That timezone/network mismatch, server-proxy egress, and repeated OAuth/login attempts are plausible Instagram risk signals. They are **not proven** to be the cause of the `vitreum_1` checkpoint, especially because that account had already shown an account-security checkpoint before the latest qualification attempts.

Live reachability was proved for:

- Instagram;
- Facebook OAuth;
- Hermoso app.

The previous public Zernio acceptance URL currently returns **Cloudflare Error 1033**. This is independent of the browser proxy: Meta/Hermoso load through the same proxy while Cloudflare reports the Zernio tunnel/origin unavailable.

Local inspection found:

- no listener on the historical Zernio acceptance port `127.0.0.1:8787`;
- no usable dedicated Zernio tunnel runtime evidenced;
- the former local tunnel token/runtime paths are not present;
- the current Developer lease has no supported secret-aware mechanism for injecting the protected Cloudflare owner credential into a tunnel restore process.

No Cloudflare secret was extracted or reconstructed.

### 1.2 Hermoso account/authentication

Hermoso itself was reached and authenticated on the free path.

Live-proven:

- Hermoso application reachable;
- passwordless sign-in request accepted;
- sign-in email delivered;
- authenticated Hermoso session established;
- one-time sign-in URL consumed and normalized away;
- no card/payment required;
- Free plan usable.

This proves Hermoso account access, not customer Instagram account connection.

### 1.3 Live connector surfaces

Authenticated Hermoso Connectors UI exposes two distinct official paths:

**Direct Instagram**
- product text: post, reply to comments, answer DMs without a Facebook Page;
- official OAuth reached Instagram login;
- requested scopes observed:
  - `instagram_business_basic`
  - `instagram_business_content_publish`
  - `instagram_business_manage_comments`
  - `instagram_business_manage_insights`
  - `instagram_business_manage_messages`

**Meta**
- product text: post/run ads/answer comments and DMs on Facebook and Instagram;
- live preflight requires a personal Facebook profile with full control and selection of relevant business/Page/Instagram/ad resources;
- official Facebook OAuth was reached;
- broad Meta permissions for Pages, Instagram publishing/insights/comments/messages/engagement and related business features were requested.

### 1.4 OAuth blocker

Both live customer-account paths reached an authentication gate:

- Meta path: empty Facebook login; no authenticated/saved authorized QA Facebook session.
- Direct Instagram path: empty Instagram login; no authenticated/saved authorized QA Instagram session.

The repository's canonical QA inventory documents credentials in an encrypted local vault and explicitly forbids exposing them in Markdown, logs, shell arguments, chat, or screenshots. A bounded current-runtime check found that the documented encrypted vault and session-key paths are **not present** in the current working state, so there is no credential material available to bridge into official OAuth.

The existing repository auth engine is an `instagrapi` private/mobile login path. It is **not** an approved bridge into official Meta/Instagram OAuth and cannot be used to replace the official provider path in this phase.

Result: customer Instagram account connection is **BLOCKED** rather than falsely treated as live-proven. No credential was guessed, recreated, or recovered from an unapproved source.

## 2. Hermoso capability matrix

| Capability | Hermoso status | Qualification result |
|---|---|---|
| Customer account connection / OAuth | **LIVE_PROVEN (single tenant)** | Direct Instagram OAuth completed for authorized QA account `vitreum_2`; `/v1/connections` reports it connected with `needs_reconnect=false`. `vitreum_1` is retired after an Instagram account-verification/suspension flow. |
| Customer / tenant isolation | **PARTIAL / BLOCKED_BY_QA_ACCOUNT_STATE** | Brand-scoped connect-link generation and invalid-brand rejection are live-proven. Two simultaneously connected QA tenants are not proven because `vitreum_1` cannot complete Instagram onboarding. |
| Inbound DM events | **DOCUMENTED_NOT_PROVEN** | Signed webhook transport is live-proven, but a fresh Instagram DM event was not observed on `vitreum_2` during this re-qualification. |
| DM history | **LIVE_PROVEN** | `list_meta_conversations` + `read_meta_conversation` returned the existing Instagram thread/history for `vitreum_2`, including message kinds and the 24-hour service-window state. |
| Outbound DM reply | **PARTIAL** | Reply API/error semantics are live-proven: the historical thread correctly returns HTTP 403 outside Meta's 24-hour window. A fresh within-window reply still requires a new authorized inbound stimulus. |
| Comments / moderation | **PARTIAL** | `list_meta_comments` returned HTTP 200 on controlled media. No controlled live comment existed, so reply/moderation writes were not exercised. |
| Story publish | **LIVE_PROVEN** | A Story published through Hermoso on `vitreum_2` and is present in published history/readback. |
| Story schedule | **LIVE_PROVEN** | Scheduler history shows the Instagram Story fired successfully; no duplicate write was needed. |
| Story insights | **LIVE_PROVEN** | `list_meta_stories`, `get_meta_story`, and `instagram_story_insights` returned the live Story and retained metrics. |
| Account / post analytics | **LIVE_PROVEN** | `instagram_insights` and `meta_post_insights` returned account and controlled feed-post metrics on `vitreum_2`. |
| Disconnect / reconnect / revocation | **PARTIAL** | Connection health, held scopes, scope drift and connector-local removal behavior are live-proven. Instagram disconnect/reconnect and forced upstream revocation were intentionally not exercised while the proxy is pending correction. |
| Instagram media Like | **PROVIDER_BLOCKED on current connector** | Live `like_instagram` call returned the provider limitation: direct Instagram Login has no likes edge; official Like requires Hermoso's Meta/Facebook Login connector. |
| Instagram comment/reply Like | **PROVIDER_BLOCKED on current connector** | Same Meta/Facebook connector dependency applies to comment/reply Like/unlike; no authorized Facebook session is currently available. |
| External target discovery/read behavior | **COST_ESTIMATE_ONLY** | `search_instagram` cost estimation returned about 6 credits; the paid discovery run was not executed and no credits were charged. |
| Arbitrary external top-level comment | **NOT_SUPPORTED** | No official Hermoso Instagram action for arbitrary top-level commenting on a third-party post was found. Existing reply/mention/first-comment surfaces do not satisfy this requirement. |
| Instagram Follow / Unfollow | **NOT_SUPPORTED** | No Instagram Follow/Unfollow action was found. Follow capability found in the current action catalog is for X, not Instagram. |

### Important interpretation

The table now distinguishes what is genuinely live-proven on the healthy `vitreum_2` direct-Instagram connection from what still requires a fresh event, a Meta/Facebook connector, a replacement second QA tenant, or an intentional Instagram lifecycle disruption. Do not downgrade live backend evidence merely because the original UI-first qualification section below is historical.

## 3. Community Growth Coach implications

The owner requirement is explicit: Coach must be able to execute meaningful Like, Comment, and Follow interactions from the customer's Instagram identity. Those requirements cannot be relaxed to fit a provider.

### What Hermoso improves

Current official Hermoso surface is useful for:

- discovering an external **professional** Instagram account by handle;
- retrieving recent public media and engagement metadata;
- first-party evidence collection for a Community Index;
- official Instagram Like through the Meta connector, once connected and within supported target semantics;
- comments/replies under supported Meta surfaces;
- scheduling and first-party analytics.

This makes Hermoso potentially valuable as a Community evidence/action adapter.

### What remains missing

The current official surface does not close:

- Instagram Follow/Unfollow;
- arbitrary external top-level comment.

Arbitrary competitor-post Like is also **not live-proven** here and should not be inferred merely from the existence of a Like action.

Therefore a future Community execution design still needs:

```text
Coach decision
  -> provider-neutral CommunityAction
     -> official provider adapter when officially supported
     -> independent private/mobile fallback only for the unsupported action
```

The fallback must never become the DM, publishing, Story, analytics, or account-lifecycle path.

No fallback implementation or selection was started in this phase.

## 4. SaaS, white-label and tenancy

Current Hermoso partner documentation supports using Hermoso behind another SaaS product:

- each customer/workspace can be represented as a **brand**;
- customer connect links can be generated for a provider + brand;
- customers can connect without logging into a Hermoso dashboard account;
- server API keys can be account-wide or scoped to one brand;
- signed webhook events can be routed back to the product.

This is commercially relevant for Vitreum.

However this is **not pure invisible white-label**:

- the customer connection/consent path identifies Hermoso;
- the customer is presented Hermoso Terms/Privacy;
- current partner terms require appropriate disclosure/authorization.

Vitreum must keep provider identity outside its own domain model and treat provider branding/consent as a connection-boundary concern.

### Key isolation constraint at 100 customers

Current Hermoso documentation states a limit of **50 API keys per Hermoso account**.

This does not mean only 50 brands can exist. It does mean that a design requiring one unique brand-scoped API key per Vitreum customer cannot cover 100 customers from one Hermoso account.

Options would be:

1. one account-wide key with strict Vitreum server-side tenant authorization and brand routing;
2. multiple Hermoso accounts;
3. written commercial arrangement raising/changing the key model.

Option 1 increases credential blast radius and requires strong Vitreum-side authorization. This must be considered before claiming Hermoso tenant isolation is production-proven.

## 5. Rate limits

Current Hermoso API documentation states per-key budgets of approximately:

- 300 reads/minute;
- 60 writes/minute;

with rate-limit response headers and `Retry-After` on 429.

Separate keys have separate budgets.

For Vitreum this means:

- do not encode arbitrary folklore quotas;
- read provider rate-limit metadata;
- use a fair tenant-aware scheduler/worker queue;
- distinguish provider rate limits from Meta's upstream platform-specific limits;
- do not let a high-activity tenant monopolize a shared account-wide key.

## 6. Pricing and 50/100-customer economics

### Hermoso public plan baseline

Current public pricing observed in this phase:

- Free: $0, limited monthly posting;
- Basic: **$19.99/month**, unlimited posting/scheduling;
- Starter: **$29/month**;
- Pro: **$69/month**;
- Studio: **$149/month**;
- multiple/unlimited profiles/team seats are advertised across the current plan surface;
- AI/model generation uses credits; publishing/scheduling, analytics/insights, comments/DMs, connectors and profiles are not modeled as per-action credits in the current pricing material;
- custom volume pricing is available commercially.

These are public plan prices, not a signed Vitreum SLA/enterprise quote.

### Base social-transport comparison

Assumption for this table: one customer = one connected Instagram account/brand, excluding AI-generation credits and any custom enterprise contract.

| Scale | Hermoso Basic base | Hermoso Studio base | Zernio connected-account base |
|---:|---:|---:|---:|
| 50 customers | $19.99/mo | $149/mo | **$168/mo** |
| 100 customers | $19.99/mo | $149/mo | **$318/mo** |

Derived per-customer base cost:

| Scale | Hermoso Basic | Hermoso Studio | Zernio |
|---:|---:|---:|---:|
| 50 | ~$0.40 | $2.98 | $3.36 |
| 100 | ~$0.20 | $1.49 | $3.18 |

Zernio's current repository authority uses graduated pricing:

- positions 1-2: $0;
- positions 3-10: $6/account/month;
- positions 11-100: $3/account/month.

Therefore 50 accounts = `8 × $6 + 40 × $3 = $168/month`; the repository's exact 100-account example is $318/month.

### Economics conclusion

Hermoso is materially cheaper on the public base plan **if** its SaaS terms, account/brand scale, support, security, rate limits and operational model are acceptable at production scale.

That cost advantage is real enough to keep Hermoso as a serious challenger.

It is **not sufficient evidence to switch providers** because:

- customer Instagram OAuth did not complete live;
- no two-tenant acceptance was performed;
- no live DM/comment/Story/analytics/lifecycle acceptance was performed;
- Follow and arbitrary external top-level Comment remain unsupported in the official Instagram surface;
- support/SLA/compliance evidence is weaker publicly than the current Zernio baseline.

## 7. Security, compliance, DPA, subprocessors and support

Current public Hermoso material reviewed in this phase provides:

- standard technical/organizational-security language;
- GDPR/UK-GDPR privacy framing;
- use of service providers such as payment, hosting, model, analytics and email vendors;
- statement that Hermoso does not train its own models on customer data;
- model-provider handling language for prompts/assets.

Current public terms also explicitly avoid promising uptime/SLA unless a separate written agreement provides one, and the service is supplied on an as-is/as-available basis.

### Procurement gaps not closed publicly in this phase

No authoritative public evidence was found in the current official materials reviewed for:

- a public DPA document suitable to adopt as Vitreum's production DPA;
- a named current subprocessor register;
- current SOC 2 / ISO certification evidence;
- a numeric uptime SLA for normal public plans.

This does **not** prove Hermoso lacks private/enterprise documents. It means Vitreum must obtain and review them before an enterprise production selection.

Production gate if Hermoso is reconsidered:

- DPA;
- subprocessor list;
- data-transfer/residency terms;
- incident notification terms;
- SLA/support response targets;
- security certification/evidence;
- deletion/retention commitments;
- enterprise account/key/brand limits;
- written commercial terms for 50/100 customers.

## 8. Support

Current live/public plan surface indicates tiered support:

- Starter includes email support;
- higher plans advertise stronger/prioritized support;
- Studio advertises priority support/onboarding.

This is not the same as a contractual SLA.

For a customer-facing Admin product that must receive/reply to DMs and publish on schedule, Vitreum should not rely on a marketing support label as its operational SLO.

## 9. Comparison against current Zernio evidence

| Area | Hermoso Phase 1 | Current Zernio baseline |
|---|---|---|
| Customer Instagram connect | **LIVE_PROVEN (single tenant)** — `vitreum_2` connected/healthy via REST; `vitreum_1` retired after upstream Instagram verification/suspension flow | **LIVE_PROVEN** |
| Two-tenant isolation | **BLOCKED_BY_QA_ACCOUNT_STATE** — brand scoping/connect-link behavior proven, but no second healthy connected tenant | **LIVE_PROVEN** with `vitreum_1` + `vitreum_2` |
| Fresh inbound DM | DOCUMENTED_NOT_PROVEN — historical thread is readable; no fresh event fixture | **LIVE_PROVEN** |
| DM history | **LIVE_PROVEN** — direct Instagram thread/history read successfully | **LIVE_PROVEN** |
| Outbound reply/read lifecycle | **PARTIAL** — history/read and closed-window enforcement proven; fresh within-window send pending | **LIVE_PROVEN** |
| Fresh inbound comment event | DOCUMENTED_NOT_PROVEN | **LIVE_PROVEN** |
| Comment reply/moderation | **PARTIAL** — comment list/read HTTP 200; no controlled comment existed for write moderation | **LIVE_PROVEN** |
| Image/Reel/Story/carousel publish | **PARTIAL** — Story publish/schedule/readback LIVE_PROVEN; other media forms were not re-exercised in Hermoso Phase 1B-R | **LIVE_PROVEN** |
| Story analytics | **LIVE_PROVEN** — live Story detail + retained insights returned | Current contract/evidence surface available; provider baseline accepted |
| Disconnect/reconnect | **PARTIAL** — connection health/scope drift and connector-local removal proven; Instagram reconnect intentionally deferred until proxy correction | **LIVE_PROVEN** |
| Forced upstream token revocation/recovery | DOCUMENTED_NOT_PROVEN | **LIVE_PROVEN** |
| Instagram Like | **PROVIDER_BLOCKED on direct connector** — Meta/Facebook connector required; limitation live-proven | Current Zernio contract exposes Like; not treated as equivalent to completed live GA acceptance |
| Instagram Follow/Unfollow | **NOT_SUPPORTED** | Not part of current proven official baseline |
| Arbitrary external top-level comment | **NOT_SUPPORTED** | Not part of current proven official baseline |
| External professional-account discovery | Documented Hermoso advantage | Not a Zernio Admin-core replacement for public discovery |
| SaaS/customer brand model | Explicit brands/connect links | Profiles + account mapping already live-proven |
| Public base economics at 100 customers | Much lower | $318/mo connected-account base |
| Public SLA | No public SLA; separate written agreement needed | Contract/enterprise SLA still a procurement item, but current operational evidence is materially stronger |
| Current Vitreum live evidence | Partial prerequisite/entrypoint proof | Broad Admin/publishing/lifecycle live acceptance |

### Provider decision

Hermoso has three meaningful advantages worth preserving for future decisions:

1. public base economics;
2. first-party external professional-account discovery;
3. a broad product/API surface that includes official Meta Like plus creative-generation capabilities.

But Zernio currently has the decisive evidence advantage for the exact Vitreum Admin boundary:

- real QA connections;
- real tenant isolation;
- real inbound/outbound DM lifecycle;
- real comments/moderation;
- real Story and publishing acceptance;
- real lifecycle/revocation recovery evidence.

**Provider selection remains unchanged.**

## 10. Admin Core architecture implications

Vitreum Admin must remain an independent product/microservice regardless of provider.

Provider responsibilities:

- account connection/token lifecycle;
- Instagram/Meta event transport;
- official message/comment/publishing/analytics actions;
- provider health/reconnect facts.

Vitreum responsibilities:

- Business Truth / RAG;
- owner style/history;
- conversation memory;
- tenant/customer identity;
- audit;
- policy/approval;
- scheduling;
- Coach directives;
- response/action decisions;
- retry/failure semantics above the provider adapter;
- outcome attribution.

Required control flow:

```text
Instagram/provider event
  -> signed durable ingress
  -> dedupe + tenant route
  -> Admin state/conversation projection
  -> Business Truth + conversation history + owner style
  -> policy / action decision
  -> provider adapter
  -> audit + outcome/insight

Coach directive
  -> durable scheduled job
  -> Admin policy/action execution
  -> provider adapter
  -> audit + outcome/insight
  -> Coach feedback
```

Shrimp remains development task state only; it is not a product runtime scheduler/task store.

## 11. Story Coordinator implications

Hermoso documents useful Story primitives:

- publish;
- scheduling;
- Story listing/insights;
- retained insight capture after Story expiry.

Hermoso also exposes extensive AI creative-generation surfaces.

However this phase did **not** prove that Hermoso is a professional-quality constrained editor suitable to replace Vitreum's intended high-quality image/video editing pipeline.

Therefore:

- StoryDirective remains Vitreum-owned;
- asset acquisition remains Vitreum-owned;
- edit/render vendor is a replaceable content adapter;
- publishing/insight provider is a replaceable social adapter;
- do not bind Story creation quality to the social provider decision.

A CapCut-class/API/editor-vendor comparison belongs to a later explicitly authorized phase, not this qualification.

## 12. AI routing implications

Do not make Hermoso's internal model routing the architectural authority for Vitreum.

Vitreum should own a lightweight model-routing layer (OmniRoute-style or an internal equivalent) that selects models/vendors by:

- task type;
- quality floor;
- latency;
- cost;
- modality;
- safety/reliability;
- measured outcome.

Hermoso may be one downstream creative/tool provider, not the routing control plane.

No model router implementation was started in this phase.

## 13. Minimal production infrastructure direction

The provider choice does not remove Vitreum's core infrastructure requirement.

Minimum production-grade direction remains:

- API/webhook ingress;
- PostgreSQL transactional state;
- managed secret store/KMS;
- object storage for media/assets;
- durable queue/job scheduler;
- worker pool with tenant fairness/backpressure;
- audit/event store;
- observability/tracing;
- provider-neutral adapters;
- AI/model router;
- Content/Story render workers where needed.

For Hermoso specifically, a shared account-wide API key at 100 tenants would require particularly strict server-side tenant authorization because of the 50-key/account limit.

No infrastructure implementation was started here.

## 14. Phase disposition

Phase 1 Hermoso qualification result:

- Hermoso is **not rejected**.
- Hermoso is **not selected**.
- Zernio remains the current baseline.
- No provider migration is authorized.
- No fallback implementation is authorized by this report.
- No later implementation phase is started.

If Hermoso is re-opened later, the first missing proof is a safe official OAuth completion with an authorized QA account, followed by the exact live acceptance matrix in this report.

## 15. Phase 1B-R final close — 2026-11-20

Phase 1B-R is now **CLOSED WITH EXPLICIT BLOCKERS**. No additional live provider action is justified until the missing authorized prerequisites exist.

Fresh backend baseline at close:
- `/v1/connections` again returned direct Instagram `@vitreum_2` with `needs_reconnect=false`.
- The current connection payload does not expose scope fields; the previously live-proven five direct-Instagram scopes remain the latest scope evidence. No OAuth/reconnect was repeated merely to re-prove them.
- No Story, analytics, history, webhook, publishing, OAuth, login, tunnel, or write test was repeated.

Final normalized qualification matrix:

| Capability | Final Phase 1B-R status | Close rationale |
|---|---|---|
| Account connection / OAuth | **LIVE_PROVEN** | `vitreum_2` remains healthy; fresh backend close check shows `needs_reconnect=false`. |
| Customer / tenant isolation | **BLOCKED** | Brand scoping is partially proven, but no replacement healthy owner-authorized second QA tenant exists. |
| Inbound DM event | **BLOCKED** | No fresh authorized inbound DM fixture exists. |
| DM history | **LIVE_PROVEN** | Existing conversation/history reads are proven. |
| Outbound DM reply | **BLOCKED** | Closed-window error semantics are proven; a within-window write requires the missing fresh DM fixture. |
| Comments / moderation | **BLOCKED** | List/read is proven; no fresh controlled authorized comment fixture exists for reply/moderation write. |
| Story publish | **LIVE_PROVEN** | Published through Hermoso and read back. |
| Story schedule | **LIVE_PROVEN** | Scheduled Story fired successfully. |
| Story detail / insights | **LIVE_PROVEN** | Live detail and retained insights returned. |
| Account / post analytics | **LIVE_PROVEN** | Account and controlled-post metrics returned. |
| Disconnect / reconnect / revocation | **BLOCKED** | Owner has not declared the proxy corrected and no explicit safe recovery path is proven; the only healthy QA account will not be disrupted. |
| Instagram media Like | **BLOCKED** | Direct connector limitation is live-proven; official Like requires an authorized Meta/Facebook connector session, which is absent. |
| Comment / reply Like | **BLOCKED** | Same missing authorized Meta/Facebook connector prerequisite. |
| External target discovery / read | **BLOCKED** | Paid search is estimated at about 6 credits; no spend approval exists and no currently usable controlled external fixture closes the gate without violating QA rules. |
| Arbitrary external top-level Comment | **NOT_SUPPORTED** | No qualifying official Hermoso Instagram action was found. |
| Instagram Follow / Unfollow | **NOT_SUPPORTED** | No qualifying official Hermoso Instagram action was found. |
| Signed webhook delivery / redelivery | **LIVE_PROVEN** | Signed delivery and redelivery both succeeded with HTTP 200. |

### Final provider recommendation

**Stay on Zernio; do not migrate to Hermoso.**

Hermoso remains a credible challenger and has materially better public base economics plus useful discovery and broad API surfaces. It does not, however, beat the preserved Zernio baseline on the current Vitreum decision boundary: Zernio has stronger live proof for two-tenant isolation, fresh DM lifecycle, comment moderation, publishing/Admin behavior, and lifecycle/recovery. Hermoso also leaves Instagram Follow/Unfollow and arbitrary external top-level Comment unsupported, while its Meta Like path is still blocked by the missing authorized Facebook session. Public procurement evidence is also weaker: no public production DPA, named subprocessor register, SOC 2/ISO evidence, or numeric public-plan SLA was established in this phase.

Economics remain part of the record, not the deciding factor: Hermoso's public base plan is much cheaper than the preserved Zernio connected-account examples at 50/100 customers, but the 50-API-key/account constraint, shared-key blast radius, support/SLA and procurement gaps prevent treating price alone as migration evidence.

No Phase 1C/provider-freeze implementation, fallback implementation, Admin Core implementation, Community Coach implementation, Story Coordinator implementation, AI router implementation, or production infrastructure build has started.

## 16. Current official source set reviewed

Hermoso:
- https://docs.hermoso.ai/
- https://docs.hermoso.ai/partner-guide
- https://docs.hermoso.ai/api-reference
- https://hermoso.ai/pricing
- https://hermoso.ai/terms
- https://hermoso.ai/privacy

Zernio baseline authority remains the current repository evidence, especially:
- `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md`
- `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`
- current Zernio OpenAPI/docs snapshots already recorded in the repository.
