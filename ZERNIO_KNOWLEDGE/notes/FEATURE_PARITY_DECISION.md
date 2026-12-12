# Zernio vs HookMyApp - Instagram Feature Parity Decision

Status: CURRENT, 2026-10-02.

## Core conclusion

For Vitreum's required Instagram transport boundary - connect/identity, DMs, comments and moderation, publishing, analytics, webhooks, health and reconnect - Zernio is not materially less capable than HookMyApp based on current official contracts plus the vitreum_1 live run.

## LIVE_PROVEN on vitreum_1

- Supported connect API returned a direct instagram.com auth URL.
- Instagram consent identity was "Social Media Connector"; neither Zernio nor Vitreum is shown as the app name.
- Exact account health, disconnect and reconnect passed.
- Public Vitreum UI at https://zernio.7x0.ir uses the same acceptance UI snapshot as the HookMyApp reference and has a real Disconnect Instagram action.
- Public comment reply, private reply, hide, unhide, delete of a disposable QA comment, and mark-read passed.
- Image, Reel, Story and Carousel publishing passed.
- The first Carousel failure was not a provider failure: the two QA images were byte-identical because a local fallback copied the first asset. A single retry with two genuinely different 1080x1080 JPEGs published successfully.
- Signed webhook delivery is working. A real account.connected-before-callback race was observed; the PoC now persists early events and late-binds them after Instagram identity reconciliation.
- Existing inbox history is readable through Zernio.
- Fresh-DM lifecycle is LIVE_PROVEN: `vitreum_2` inbound -> signed routed `message.received` -> normal Zernio reply -> mark-read -> 👍 reaction -> Instagram Seen, with signed routed `message.sent` and `message.read`.

## Account-one certification matrix

Classification is limited to Vitreum requirements, not a generic provider score.

| Vitreum surface | Classification | Account-one evidence |
|---|---|---|
| Direct Instagram connect / signup binding | ZERNIO+ | Supported public connect contract returns direct Instagram OAuth; live connected `vitreum_1`. |
| Stable product identity / tenant mapping | PARITY | Instagram `platformUserId` is the Vitreum identity; provider ids remain transport-only. |
| Logout independent of Instagram connection | PARITY | LIVE: logout revoked only Vitreum session; provider account remained connected. |
| Disconnect / reconnect lifecycle | ZERNIO+ | LIVE signed `account.disconnected` and `account.connected` events project provider truth; reconnect reused canonical identity. |
| DM history / conversation reads | PARITY | LIVE existing history/read access. |
| Mark conversation read | PARITY | LIVE on account one; also exposed behind provider-neutral action intent. |
| Normal DM send + reaction inside Meta 24h window | PARITY | LIVE 2026-10-02: fresh inbound from `vitreum_2` produced signed routed `message.received`; Zernio sent a normal reply in-window, mark-read returned `markedCount=1`, the reaction API placed 👍 on the inbound message, and Instagram showed the reply as Seen. Signed `message.sent` and `message.read` events were persisted/routed. |
| HUMAN_AGENT outside 24h | LIMIT | Live managed Zernio Meta app returned Meta 403; current HookMyApp app also lacks HUMAN_AGENT permission, so this is not a provider regression. |
| Public comment reply | PARITY | LIVE. |
| Private comment reply | PARITY | LIVE, subject to Meta private-reply rules. |
| Hide / unhide / delete comment | PARITY | LIVE. |
| Comment-received event on the current acceptance webhook | PARITY | LIVE 2026-10-02: fresh `vitreum_2` comment on `vitreum_1` produced signed routed `comment.received` event `bd7cc957-39bd-41b5-8c4d-22205043f34e`; payload text matched exactly. QA comment was deleted after evidence capture. |
| Image/feed publishing | PARITY | LIVE published. |
| Reel publishing | PARITY | LIVE published. |
| Story publishing | PARITY | LIVE published. |
| Carousel publishing | PARITY | LIVE published after correcting duplicate local QA assets. |
| Post/content event path | ZERNIO+ | LIVE signed account events plus 13 routed `post.external.created` events and event-driven SSE projection. |
| Account/media analytics | PARITY | LIVE reads plus signed `analytics.synced` delivery. |
| Persistent Instagram menu | HMA+ | HookMyApp documents Instagram persistent menu; no equivalent current Zernio Instagram contract found. Not a current Vitreum core requirement. |
| Native DM `MEDIA_SHARE` | HMA+ | HookMyApp documents own-post share; no equivalent current Zernio contract found. Not a current core requirement. |
| Instagram heart sticker | HMA+ | HookMyApp documents `like_heart`; no equivalent current Zernio contract found. Not a current core requirement. |
| Toggle comments on already-published media | HMA+ | HookMyApp has a dedicated PATCH; Zernio only exposes creation-time comments setting in current contract. Not a current core requirement. |
| API throughput isolation | HMA+ | HMA support evidence: 600 req/min per connection. Zernio current default is team-pooled 60/min at 0-2 accounts, 600/min at 3-2000, 1200/min at 2001+. Read provider headers; do not hardcode these defaults. |
| Webhook delivery / recovery tooling | ZERNIO+ | Signed HMAC events, stable ids, delivery logs/redelivery/DLQ contract, live public delivery and replay proof. |
| Provider logs / health / reconnect tooling | ZERNIO+ | Unified provider surfaces plus LIVE health/reconnect. |
| Pricing for active transport users | TRADEOFF | HMA pools Actions; Zernio primarily meters connected account-days, with first two accounts free and outbound-message usage after its included pool. Which is cheaper depends on activity/user count. |

**Account-one result:** no current Vitreum core Admin/Coach/Content/Publishing requirement is blocked by a Zernio capability deficit. The account-one workstream passed, and the later second-account isolation/fresh-DM gate also passed live on 2026-10-02.

## HMA-only documented edges found

These are real current gaps in Zernio's public Instagram contract:

1. Instagram persistent menu. HookMyApp documents it; Zernio documents Instagram ice breakers only and persistent menus only for Facebook Messenger.
2. Native Instagram DM MEDIA_SHARE for one of the business account's own posts. HookMyApp documents it; no Zernio contract was found.
3. Instagram heart sticker / like_heart send. HookMyApp documents it; no Zernio contract was found.
4. Toggle comments on an already-published existing media object. HookMyApp has an explicit PATCH endpoint. Zernio exposes commentsEnabled on post creation, but no separate current endpoint was found for changing an existing media object's comment setting.
5. Request-rate scaling. HookMyApp support confirmed 600 requests/minute per connection. Zernio defaults are pooled team-wide: 60/min for 0-2 connected accounts, 600/min for 3-2000, 1200/min for 2001+.

The first four are not current Vitreum core requirements. The fifth is a scale architecture consideration.

## Zernio advantages that matter to Vitreum

- Direct-to-Instagram supported OAuth start instead of an unsupported provider relay workaround.
- One free Profile per Vitreum user/customer; provider tenancy maps cleanly to the product.
- Stable Instagram platformUserId can remain Vitreum's provider-independent identity.
- DM history replay/storage: up to 500 conversations/account and 500 newest messages/conversation.
- Rich normalized message lifecycle and webhook events.
- HMAC-signed webhooks with stable event ids, 7 attempts, DLQ and redelivery.
- Unified logs across publishing, connections, webhooks, messaging and API requests with 90-day retention.
- Dedicated health/reconnect surface.
- Official CLI, hosted MCP, docs MCP, Skills and 8 official SDK languages.
- Built-in Instagram Story insights, follower history/demographics and external-post sync.
- Built-in scheduling and publishing conveniences.

## Messaging details

Parity:
- conversation/message reads
- text
- image/video/audio/PDF
- quick replies
- buttons/generic cards
- DM generic-template carousel
- reactions
- typing
- read/seen
- ice breakers
- comment-to-DM/private reply

Zernio additionally exposes normalized archive/unarchive and richer stored message lifecycle/history.

HUMAN_AGENT:
Zernio docs say Instagram HUMAN_AGENT is supported, but the LIVE managed Zernio Meta app returned a Meta 403 explicitly saying Human Agent has not been reviewed/approved for that app. Treat outside-24h HUMAN_AGENT as unavailable today. HookMyApp's first-party support evidence also says its current Instagram app does not have HUMAN_AGENT permission, so this is not a regression versus HookMyApp; it is a docs-vs-live discrepancy on Zernio.

LIVE 2026-10-02: `vitreum_2` sent fresh inbound `Zernio fresh DM acceptance 2026-10-02 A` to `vitreum_1`. The acceptance webhook persisted/routed `message.received` event `c45ba812-1a7f-484f-8ebf-cb8f69d2dc46` for conversation `6abebcee515bcd9cbaa431d9`. Zernio then sent `Zernio fresh outbound reply 2026-10-02 A`, returned success for mark-read (`markedCount=1`) and reaction, and Instagram visibly showed 👍 on the inbound message plus the outbound reply as Seen. Signed routed `message.sent` and `message.read` events followed. The normal Meta 24-hour DM/reaction gate is therefore live-proven.

## Comments

Parity/live:
- list
- public reply
- private reply
- hide/unhide
- delete

Zernio also supports top-level comments. Instagram comment likes are limited-release only and must not be treated as generally available.

## Publishing

LIVE:
- Image: published.
- Reel: published.
- Story: published.
- Carousel: published after fixing the duplicate QA asset.

Current Zernio docs also cover scheduling, Trial Reels, collaborators, user tags, first comment, paid partnership, location and catalog audio where Meta/login method permits.

## Analytics

No material Vitreum loss found:
- profile/account data
- media/post analytics
- account insights
- Story list/insights
- follower history/demographics
- external-post sync/readback

## Pricing under one Instagram account = one Vitreum user

Current Zernio connected-account pricing is graduated and prorated by account-days:
- users 1-2: free
- users 3-10: $6/account-month
- users 11-100: $3/account-month
- users 101+: $1/account-month
- profiles: free
- posts: no separate Zernio posting fee
- outbound messages: first 10,000/team/month free, then $0.0001/message

Stable full-month examples:
- 2 users: $0
- 10 users: $48
- 20 users: $78
- 100 users: $318
- 1,000 users: $1,218

HookMyApp remains cheaper for a small number of lightly active users at its Scale $24/15,000 Actions tier. Zernio becomes more predictable for active accounts because the main meter is connected users rather than every outbound write/publish/reply action.

## Procurement

LIVE:
- signup was immediate;
- no Zernio KYC/company verification or Meta App Review was required for Instagram;
- Billing dashboard exposes Stripe Add card;
- VAT/tax ID is optional;
- current public docs say self-service at any scale with a card on file; no quote, sales call or contract is required.

A normal card accepted by Stripe is the intended payment path. Actual card acceptance still depends on Stripe/card issuer/country.

## Branding

Current maximum supported managed Instagram flow:

Vitreum UI -> instagram.com OAuth -> Meta consent app "Social Media Connector" -> Zernio callback -> Vitreum result UI.

No current public Zernio docs/OpenAPI/GitHub contract was found for BYO/custom Instagram Meta App credentials. Fields such as brandName/primaryColor found elsewhere are not an Instagram BYOK contract.

This is still better visible branding than HookMyApp because the supported Zernio flow does not require a visible Zernio onboarding page. It does not provide Vitreum-owned Meta consent identity.

## Second-account live acceptance — 2026-10-02

The second-account gate is LIVE_PROVEN. The isolated Developer Browser context `zernio-vitreum-tenant2-acceptance` began anonymous and contained no `vitreum_1` product data. Early OAuth attempts hit Instagram `/accounts/login/` HTTP 429 and were not hammered. The account was later authenticated through an owner-approved Instagram session; for the isolated acceptance context only, the already-authorized Instagram auth cookies (`sessionid`, `ds_user_id`, `rur`, `csrftoken`) were copied from the dedicated Developer browser context. No Vitreum/Zernio cookie, provider key, product session or account mapping was copied. This was test-harness pre-authentication only, not product architecture.

The real tenant-two OAuth then ran inside the isolated Vitreum context and displayed Instagram's `Social Media Connector` consent screen for `vitreum_2` with basic/profile, comments, messages, content publishing and insights scopes. The callback bound a new Vitreum user to a new Zernio profile/account and stable Instagram `platformUserId`:

- `vitreum_1`: Vitreum user `9uZTVwk--1jqEsAKDo06lcyQ5hkuM4z5`, profile `6abebcd63474a49679810e46`, account `6abebce9337485519874835a`, platformUserId `28416625661330921`.
- `vitreum_2`: Vitreum user `0_N0Dg6nJQGAiQTgJm0o07NIbs3epz5LgOjpzE34TtM`, profile `6abf76460f33cb0ff785db84`, account `6abf775472cbf9f08e1b4be3`, platformUserId `28098098483194706`.

Both provider accounts read `healthy` with valid tokens. Signed `account.connected` event `67d0faff-1110-4426-a7d7-459f6d8fc018` for account two was persisted and routed. The tenant-two UI displayed only `vitreum_2`; its body contained no `vitreum_1`. The account-one tab remained authenticated/connected as `vitreum_1` and contained no `vitreum_2`. Current source has `EventSource` and no `setInterval`; status/overview reads observed during this acceptance were initial hydration or explicit reconciliation only.

The acceptance also exposed and fixed a real recovery bug: a cancelled anonymous signup could retain a local provisional-profile reference after the provider removed the empty profile, causing `connect.instagram` to return provider `404 profile_not_found` and Vitreum to surface 502. The app now recovers only from that explicit provider code for anonymous signup: it discards the stale provisional reference/idempotency key, creates a new provisional profile, and continues the same user action. It does not add a generic retry loop or retry budget, and authenticated users do not take this recovery branch. The fix compiled/imported cleanly and passed live on the tenant-two OAuth.

Fresh messaging acceptance is also LIVE_PROVEN: `vitreum_2` sent a genuinely fresh inbound DM to `vitreum_1`; signed routed `message.received` event `c45ba812-1a7f-484f-8ebf-cb8f69d2dc46` arrived, Zernio sent a normal in-window reply, mark-read returned `markedCount=1`, the reaction API placed 👍 on the inbound message, Instagram displayed the reply as Seen, and signed routed `message.sent`/`message.read` followed.

## Remaining acceptance before provider switch

No blocking acceptance gate remains in this PoC for current Vitreum Admin/Coach/Content/Publishing requirements. The remaining items below are non-blocking operational/product follow-ups, not evidence gaps in the completed two-tenant replacement acceptance.

Token-revocation follow-up is now LIVE_PROVEN. Removing `Social Media Connector` from Instagram Apps and websites on `vitreum_2` immediately produced Zernio health `status=error`, `tokenStatus.valid=false`, `needsReconnect=true`, issue `Access token was invalidated by Meta`. No immediate disconnect webhook arrived from the Meta-side revocation, matching Zernio's documented best-effort notification caveat. QA recovery removed the broken provider connection, reauthorized the same Instagram identity on the same Profile, restored the same Zernio account id, received signed `account.connected` event `5a664cf1-b346-48e6-b599-6c501a64d0ba`, late-bound it, and returned both QA accounts to healthy/token-valid state. See `REVOCATION_COMMENT_ACCEPTANCE.md`.

