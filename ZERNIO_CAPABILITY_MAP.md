# Zernio Capability Map for Vitreum

Snapshot: 2026-10-02.

Evidence labels:

- **LIVE_PROVEN**: exercised against the real Zernio service in this evaluation.
- **DOCS_VERIFIED**: present in current official docs/OpenAPI/official Skill, not yet exercised here.
- **PENDING_LIVE**: explicitly queued for the full acceptance test.
- **NOT_NEEDED**: available but outside the current Vitreum provider boundary.

## Connection and tenancy

| Capability | Status | Evidence / note |
|---|---|---|
| Self-service account signup | LIVE_PROVEN | Google signup completed without sales interaction or verification code. |
| API key creation | LIVE_PROVEN | Onboarding issued an API key; stored encrypted locally. |
| One provider Profile per Vitreum tenant | LIVE_PROVEN | Local PoC created a dedicated Profile through `POST /v1/profiles`. |
| Direct Instagram OAuth URL | LIVE_PROVEN | Both Zernio dashboard and the Vitreum local PoC returned `https://www.instagram.com/oauth/authorize`. |
| Vitreum callback URL | DOCS_VERIFIED | `redirect_url` is a public parameter of `GET /v1/connect/{platform}`. |
| Scoped connect permissions | LIVE_PROVEN | Real OAuth requested basic, publishing, insights, comments and messages. |
| Exact account/profile server verification | LIVE_PROVEN | `GET /v1/accounts` confirmed one connected Instagram account after callback. |
| Account health | LIVE_PROVEN | Real connected account: healthy, token valid, canPost, canFetchAnalytics, no missing required scopes. |
| Exact reconnect | LIVE_PROVEN | Separate reconnect of `vitreum_1` succeeded; signed `account.connected` projected the same Vitreum user back to connected. |
| Exact disconnect | LIVE_PROVEN | Disconnect command succeeded; local state changed only after signed `account.disconnected`; Vitreum user survived. |
| Account connected/disconnected webhooks | LIVE_PROVEN | Both signed lifecycle events reached the public endpoint, persisted/deduped, projected state and crossed SSE. |
| Profile-scoped webhooks | DOCS_VERIFIED | `profileIds` filter exists; profiles are stable across account reconnects. |

## Admin: DMs and conversations

| Capability | Status |
|---|---|
| List conversations | LIVE_PROVEN |
| Read conversation messages | LIVE_PROVEN |
| Send DM | DOCS_VERIFIED / PENDING_LIVE |
| Mark conversation read | LIVE_PROVEN |
| Typing indicator | DOCS_VERIFIED |
| Edit/delete message where platform permits | DOCS_VERIFIED |
| Message reactions | DOCS_VERIFIED |
| Attachments | DOCS_VERIFIED |
| Inbound DM webhook | DOCS_VERIFIED / PENDING_LIVE |
| Sent/delivered/read/failed lifecycle webhooks | DOCS_VERIFIED |
| Conversation history replay on connect | DOCS_VERIFIED |
| Inbox volume/heatmap/source/response-time analytics | DOCS_VERIFIED |

Live read proof returned 2 Instagram conversations without performing any write.

## Admin: comments and engagement

| Capability | Status |
|---|---|
| List commented posts/comments | LIVE_PROVEN |
| Public reply | LIVE_PROVEN |
| Private reply to comment | LIVE_PROVEN |
| Delete comment | LIVE_PROVEN |
| Edit comment where platform permits | DOCS_VERIFIED |
| Hide/unhide | LIVE_PROVEN |
| Moderation status | DOCS_VERIFIED |
| Pin/unpin | DOCS_VERIFIED |
| Like/unlike comment | LIMITED_RELEASE / NOT_CREDITED |
| Like/unlike post | DOCS_VERIFIED |
| Mentions list/reply | DOCS_VERIFIED |
| Comment webhook | DOCS_VERIFIED / PENDING_LIVE |
| Comment-to-DM automation | DOCS_VERIFIED, NOT_NEEDED for provider boundary |

Live read proof returned comment data without performing any write.

## Publishing and media

Current official docs/OpenAPI expose:

- feed/image posts
- carousels
- Reels/video
- Stories
- collaborators
- scheduled and immediate publishing
- direct media upload and presigned media upload
- retry failed post
- list posts published on the platform
- publishing-limit readback
- post analytics and timeline

Status: **LIVE_PROVEN** for representative Instagram image/feed, Reel, Story and carousel publishing on `vitreum_1`.

The documented Instagram platform limit is 100 publishing operations in a rolling 24-hour window. Vitreum should read the provider/platform quota endpoint rather than turn that into a product-defined cap.

## Coach / first-party analytics

| Capability | Status |
|---|---|
| Post analytics | LIVE_PROVEN |
| Daily metrics | DOCS_VERIFIED |
| Instagram account insights | DOCS_VERIFIED |
| Follower history | DOCS_VERIFIED |
| Demographics | DOCS_VERIFIED |
| Active Story list | DOCS_VERIFIED |
| Story insights | DOCS_VERIFIED |
| Best-time-to-post | DOCS_VERIFIED |
| Content-decay / posting-frequency analysis | DOCS_VERIFIED |

Live analytics read returned data for the connected account.

Public trend discovery / Explore / competitor crawling remains outside this provider boundary.

## Webhooks

**DOCS_VERIFIED**

Signature:

`lowercase_hex(HMAC-SHA256(secret, raw_request_body))`

Header: `X-Zernio-Signature`.

Delivery is at least once. Deduplicate on payload `id`, acknowledge within 5 seconds, and process asynchronously in production.

The PoC implements raw-body HMAC verification and SQLite event-id deduplication. Public delivery is **LIVE_PROVEN** at `zernio.7x0.ir` with routed real `analytics.synced`, `account.connected`, `account.disconnected`, and `post.external.created` events delivered through SSE.

## Pricing behavior relevant to Vitreum

- first 2 connected accounts: free
- accounts 3-10: $6 each/month
- 11-100: $3 each/month
- 101+: $1 each/month
- graduated billing, daily proration
- Profiles: free
- posts: no Zernio per-post meter
- incoming messages/read operations/comment replies: no outbound-message charge
- outbound messages: first 10,000/month free, then $0.0001 each
- standard usage is self-service card billing

## Extra provider features not required by Vitreum

Zernio additionally exposes Contacts/CRM, broadcasts, sequences, workflows, ads, commerce, phone/SMS/RCS/iMessage/WhatsApp, and a Meta Business Agent stack with knowledge files, websites, FAQs, skills, connector/MCP tools, budgets and evals.

These are recorded for awareness only. Vitreum should keep its own product logic, knowledge, AI decisioning and human handoff above the provider adapter unless a later product decision explicitly changes that boundary.

## Current acceptance delta

Account one is certified for the Vitreum core provider boundary. The only blocking acceptance gate before the final replacement decision is the existing `vitreum_2` task:

1. second Instagram identity -> distinct Vitreum user/profile/account with no cross-tenant leakage;
2. fresh inbound DM -> signed inbound event -> normal outbound reply + mark-read + reaction inside Meta's real 24-hour window.

Known non-core HMA advantages remain explicit: Instagram persistent menu, native `MEDIA_SHARE`, heart sticker, toggle-comments-on-existing-media, and per-connection rate-limit isolation. Zernio's current team-pooled request limit is a scale tradeoff, not a hidden product cap.
