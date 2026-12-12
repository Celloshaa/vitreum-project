# P1-04.2 — Exhaustive Zernio Pricing, Account, CLI/MCP and Capability Audit

Status: **research gate complete — decision evidence for P1-04**
Audit date: **2026-12-09**
Shrimp task: `680ffcac-5219-4714-8516-493185207292`
Worker branch: `task/p1-04-2-zernio-audit`

## 1. Executive conclusion

Zernio is materially broader and more capable than the current Vitreum production integration, but Vitreum should **not** mirror its full API.

For Phase-1 Admin:

- **USE Zernio** for Instagram authorization/account health, DM/comment transport, signed events, history/bootstrap reads, publishing transport, analytics transport and provider usage/health metadata.
- **WRAP only narrow product capabilities** needed by Admin: inbound event normalization, conversation/history reads, send message, comment reply/private reply, selected moderation, account health/reconnect, analytics reads and provider observability.
- **DEFER** reactions, typing, broad contacts sync, broadcasts, sequences, broad provider workflow authoring, ads, commerce, phone/WhatsApp and non-Instagram surfaces unless a concrete Phase-1 requirement appears.
- **DO NOT DUPLICATE** Zernio's social authorization, transport, publishing infrastructure, provider retry machinery, workflow engine, billing, analytics acquisition or broad MCP/API surface.
- Vitreum continues to own tenant identity, Business Truth/RAG, durable Conversation State, People/Lead semantics, AI decision policy, approval, authorization, idempotent product commands, audit and outcome lineage.

A major time-sensitive finding is that Zernio has moved to **API v2**. The current public Python SDK line is 1.5.x and exposes v2; the current official CLI 1.0.0 is v2-first. Zernio states API v1 remains supported until **March 7, 2027**. Vitreum's current Python PoC is pinned to `zernio-sdk==1.4.1066` and production .NET Social to NuGet `Zernio 0.0.1597`, both pre-dating this transition. P1-04 should therefore avoid expanding substantial new Admin behavior on frozen v1 contracts.

## 2. Audit method and safety

Evidence was reconciled from four independent surfaces:

1. current Vitreum source/tests/config;
2. actual installed Developer-server Zernio runtime and package source;
3. authenticated Zernio dashboard/account, read-only through Developer Browser;
4. current public Zernio pricing, documentation, package registries and changelog material.

No live customer/provider mutation was performed.

Not performed:
- no account connect/disconnect;
- no message/comment send;
- no publishing;
- no automation/workflow creation;
- no webhook creation/test/redelivery;
- no API-key creation/view/copy;
- no billing/plan/card mutation;
- no package upgrade/install;
- no account/team/member mutation.

Private identifiers exposed by the authenticated UI were deliberately omitted from all artifacts.

Supporting artifacts:
- `live_account_evidence_sanitized.json`
- `installed_surface.json`
- `inventory_installed_zernio.py`
- `instagram_capability_matrix.json`

## 3. Authenticated live-account findings

Sanitized observation of the currently authenticated Zernio account:

- authenticated session: **yes**;
- workspace type observed: Personal;
- account/billing label: **Free / Usage-Based**;
- billing cadence: monthly;
- connected social accounts: **2**;
- both connected accounts: **Instagram**;
- both connection states: **Connected**;
- current period spend observed: **$0**;
- Usage page, last 30 days: **No charges in this period**.

Dashboard surfaces currently visible include Connections, Posts, Analytics, Inbox, Ads, Conversions, Automations, Commerce, Creators, WhatsApp, iMessage, Phone, API Keys, Webhooks, Logs, Members, Usage, Billing and Settings.

### Live billing state

The authenticated Billing UI stated:

- first two connected accounts are covered by a **$12 monthly credit**;
- accounts 3–10: **$6/account/month**;
- accounts 11–100: **$3/account/month**;
- accounts 101+: **$1/account/month**;
- no subscription is required; disconnecting accounts stops account charges;
- phone/SMS/calls/X/iMessage/RCS/Verify use prepaid balance rather than the social-account monthly bill.

The live account still exposes historical addon-style state booleans for analytics/inbox/ads. These are not treated as current entitlement authority because current public pricing explicitly says every social-account feature is included and there are no feature tiers/add-ons.

## 4. Current public pricing — 2026-12-09

Current official pricing states:

### Connected social accounts

- first **2 accounts free**;
- after that graduated connected-account pricing:
  - accounts 3–10: $6/account/month;
  - 11–100: $3/account/month;
  - 101+: $1/account/month;
- enterprise custom terms beyond 2,000 accounts;
- accounts past 100 can be parked after eligibility conditions, stopping provider calls/billing while retaining readable history.

### Included with every connected social account

Current pricing says every account includes:

- scheduling/publishing;
- unlimited posts from Zernio's billing perspective;
- analytics;
- inbox DMs;
- comments/reviews;
- full API;
- social webhooks.

Platform-native caps still apply. For Instagram, current docs expose a 100-post rolling-24-hour quota and advise reading the returned quota rather than hard-coding it.

### Metered items relevant to Vitreum

- first **10,000 sent inbox messages/emails/month free**, then **$1 per 10,000**;
- automation runs: first **2,000/month** included, then **$2 per 1,000**;
- tracking-tag website events: first **100,000/month free**, then **$10 per million**;
- managed ads: first 500 are free before metering;
- X/Twitter API charges are passed through at X's rates with zero markup;
- phone numbers/SMS/calls/X/iMessage/RCS/Verify are prepaid-balance categories from Dec 1, 2026.

### Pricing decision for Vitreum

For a Phase-1 customer with one Instagram account, Zernio transport cost can plausibly remain $0 until messaging/automation usage crosses included thresholds. Vitreum should still meter provider usage internally because:
- sent-message volume is product-driven;
- automation runs can become a hidden cost multiplier;
- future multi-account customers cross paid account tiers.

Do not implement a duplicate Zernio billing engine. Persist provider usage/cost observations and expose them to product cost telemetry.

## 5. Installed Developer-server Zernio tooling

### Python SDK

Actual service environment:

`/var/lib/developer/repositories/vitreum/poc/instagram_connection/.venv`

Installed distribution:

- `zernio-sdk 1.4.1066`;
- the `zernio` Python namespace is a compatibility re-export of the legacy `late` package.

PoC requirement pin:
- `poc/zernio_connection/requirements.txt` -> `zernio-sdk==1.4.1066`.

### Production .NET SDK

Production Social is centrally pinned to:

- NuGet `Zernio 0.0.1597`.

Current production adapter uses:
- Profiles API;
- Connect API;
- Accounts API;
- Instagram connection/account-health lifecycle;
- signed webhook ingestion.

### Generic CLI

No generic `zernio` CLI executable is installed on the Developer server or the active project venv.

Current official public CLI:
- package: `@zernio/cli`;
- current audited version: **1.0.0**;
- API v2-first;
- one command per v2 operation in `<group>:<action>` form;
- supports cursor `--all`, job `--wait`, `--idempotency-key` and local media upload;
- `zernio v1 ...` remains as legacy compatibility until v1 shutdown.

Recommendation: do not install the CLI just to make the product work. It is useful operator/developer tooling, not the product integration boundary.

## 6. Installed MCP surface

Installed console entry points:

- `zernio-mcp`;
- `zernio-mcp-http`;
- legacy `late-mcp`;
- legacy `late-mcp-http`.

However, the current service venv does **not** contain the optional `fastmcp` dependency. Starting the installed MCP entry point currently fails with `ModuleNotFoundError: fastmcp`.

This is consistent with the current SDK distribution documenting MCP as an optional extra:
`pip install zernio-sdk[mcp]`.

No package was installed or repaired during this audit.

### Complete installed MCP inventory

The static, reproducible inventory found:

- **20** core declarative MCP tools;
- **938** generated MCP tool handlers;
- **69** generated SDK groups.

The complete tool/group/call list is committed in `installed_surface.json`.

Largest installed groups include:

| Group | Generated tools |
|---|---:|
| commerce | 74 |
| ad_accounts | 62 |
| ad_campaigns | 61 |
| connect | 57 |
| business_agent | 55 |
| whatsapp | 46 |
| accounts | 39 |
| phone_numbers | 30 |
| analytics | 26 |
| discord | 24 |
| sms | 22 |
| tracking_tags | 22 |
| conversions | 21 |
| messages | 16 |
| comments | 15 |
| workflows | 14 |
| account_settings | 12 |
| broadcasts | 10 |
| sequences | 10 |

Admin-relevant installed operations include:
- account health/list;
- inbox conversation list/get/history/send;
- mark read;
- typing;
- reactions;
- thread control;
- comment list/reply/private reply/hide/delete/moderation/like/pin;
- contacts;
- broadcasts;
- sequences;
- workflows;
- Instagram analytics;
- webhooks/settings/logs/redelivery;
- usage/billing reads;
- posts/media;
- Instagram account settings.

This breadth is evidence **against** mirroring Zernio into Vitreum. Only narrow capabilities should cross the product boundary.

## 7. Current hosted MCP and API v2 transition

Current Zernio SDK documentation exposes two hosted MCP endpoints:

- legacy v1: `https://mcp.zernio.com/mcp`;
- current v2: `https://mcp.zernio.com/v2/mcp`.

The v2 hosted MCP exposes a bounded pinned set plus discovery/dispatch tools such as `search_operations` / `call_operation`, rather than materializing the entire long tail into the agent context.

This is a better pattern for developer/operator agents than the legacy local generated surface of ~1,000 tools.

### API v2 timing

Current public SDK documentation states:

- API v2 available from **December 7, 2026**;
- v1 remains supported until **March 7, 2027**;
- Python SDK v2 is available under `client.v2`;
- current CLI 1.0.0 calls v2 by default.

The current Vitreum Python and .NET package pins are therefore migration debt.

### P1-04 migration decision

Before broadening Admin writes:
1. preserve current production connect/recovery/webhook behavior with regression tests;
2. qualify a current Zernio SDK/API v2 adapter in the same `IZernioGateway`/Social boundary;
3. avoid leaking provider v2 models throughout Admin;
4. add only the message/comment/history/account/analytics capabilities P1-04 needs;
5. leave v1 compatibility only as a transition layer.

Do not combine the provider upgrade with an architectural rewrite of Vitreum.

## 8. Instagram capability audit

Current official Instagram docs confirm:

- Business/Creator accounts supported; personal accounts not supported for API publishing;
- Instagram Login and Facebook Login;
- publishing feed, carousel, Story and Reel;
- scheduling;
- DMs;
- comments;
- comment-to-DM automations;
- story-reply automations;
- story-mention/live-comment automations;
- analytics.

Facebook Login is specifically needed for certain Meta/ads-related permissions, catalog audio and paid-partnership scenarios. The current Vitreum default Instagram Login path remains correct for ordinary publishing/analytics/comments/inbox.

### DM / conversation operations

Provider capability includes:
- list/search/get conversations;
- conversation message history;
- send message;
- create conversation where supported;
- mark read;
- edit/delete where supported;
- attachment/media access;
- typing indicators;
- reactions;
- thread-control/handover semantics.

**Phase-1 decision:** wrap list/history/send; preserve story/referral metadata; defer reactions/typing/thread-control unless required by human-handoff UX.

### Comments

Provider capability includes:
- list post/inbox comments;
- reply;
- private reply DM to a comment;
- hide/unhide;
- delete;
- moderation;
- like/unlike;
- pin/unpin where supported.

Private comment replies are a directly useful ManyChat-class primitive. Vitreum should decide **whether and what to send**; Zernio should perform the actual transport.

Comment-like support has permission/release constraints on Instagram and must not be a Phase-1 product dependency.

### ManyChat-class triggers and automation primitives

Current provider docs cover:
- comment-to-DM;
- story reply;
- story mention;
- live comments;
- referral links;
- quick replies/buttons/postbacks;
- typo-aware keyword matching;
- repeat rules;
- follower targeting/follow gates;
- delays;
- workflow start from postback;
- handoff/thread-control.

Vitreum should not expose a ManyChat node-graph builder in Phase 1.

Correct separation:

`provider trigger/event -> Vitreum conversation/knowledge/policy -> GroundedDecision -> deterministic authorized command -> Zernio transport`.

Provider-native workflows can remain optional for transport-specific optimizations, not canonical product logic.

### 8.1 Changelog evidence relevant to Admin

The official changelog was explicitly reviewed because several Admin-critical behaviors were added or clarified during 2026 rather than being safe to infer from older SDK shapes.

Relevant current entries include:

- **2026-09-25:** inbox comments can fetch a specific comment's replies using `commentId`, including Instagram, with cursor pagination;
- **2026-09-24:** Instagram/Messenger message history added richer `storyReply`, `isStoryMention` and `noRenderableContent` context;
- **2026-09-24:** comment automations can continue into a provider workflow after a DM postback tap;
- **2026-09-14:** comment-automation logs expose platform failure details and whether an Instagram private reply was consumed;
- **2026-09-02:** Instagram may reject interactive private replies to non-followers; the failed attempt can still consume the comment's one private-reply allowance, so plain text is the safer cold-reach default;
- **2026-08-13:** Instagram comment pagination gained broader `nextCursor` support with an explicit warning to treat cursors as opaque and dedupe by id;
- **2026-08-09:** Instagram/Facebook DM media gained refreshable attachment URLs because Meta media URLs expire;
- **2026-08-07:** Instagram message reactions became available;
- **2026-08-06:** incoming `message.received` webhooks gained quote-reply context;
- **2026-07-29:** Instagram/Facebook pre-connect DM history replay was added: up to 500 conversations/account and 500 newest messages/conversation, replayed as read and without webhooks;
- **2026-05-08:** outbound message lifecycle webhook events were added: `message.sent`, `message.edited`, `message.deleted`, `message.delivered`, `message.read`, `message.failed`;
- **2026-05-04/05:** Instagram private replies gained quick replies and inline buttons;
- **2026-02-11:** inbox send gained interactive messages including quick replies, buttons and generic carousels;
- **2026-01-28:** Instagram comment private-reply endpoint was introduced with one-private-reply-per-comment and seven-day constraints.

Product implication: P1-04 cannot rely on the older installed SDK surface or the November provider catalog alone for detailed Inbox semantics. Event payloads and restrictions must be accepted from the current provider contract and projected into a stable Vitreum-owned model.

## 9. Webhook delivery contract

Current official webhook contract aligns strongly with Vitreum's existing durable ingress.

Key semantics:

- signed JSON POST;
- `X-Zernio-Signature` is HMAC-SHA256 over the raw body using the endpoint secret;
- event id appears in payload `id` and `X-Zernio-Event-Id`;
- answer any 2xx within 5 seconds;
- at-least-once delivery;
- duplicates are explicitly possible;
- dedupe on event id;
- up to 50 webhook endpoints/user.

### Retry schedule

Ordinary retry schedule:

1. immediate;
2. +10 seconds;
3. +1m40s;
4. +16m40s;
5. +2h46m40s;
6. +24h;
7. +24h;

then dead-letter.

The provider also has special Retry-After-aware behavior for 429/503 cases.

### Existing Vitreum alignment

Production Social already:
- verifies HMAC;
- stores raw JSON + payload SHA256;
- stores provider event id;
- uses durable PostgreSQL ingress;
- detects exact duplicates;
- detects conflicting duplicate ids.

This is correct and should be extended, not replaced.

### P1-04 event expansion

Today production normalization only accepts incoming Instagram `message.received`.

P1-04 should add only bounded event projections required by the product:
- incoming DM events;
- comment.received and relevant comment lifecycle events;
- outbound message lifecycle events required for delivery observability;
- reaction/referral metadata only if used;
- account connected/disconnected/health events if they improve recovery;
- story-reply/mention context attached to messages.

Do not normalize every Zernio webhook family into Social.

## 10. Pagination

Current API/CLI uses opaque cursor pagination.

Rules for Vitreum:
- never parse or construct provider cursors;
- persist a cursor only for a bounded resync job where needed;
- cap page/result counts;
- dedupe resources/events by provider identity;
- for bootstrap history, separate historical replay from new live events.

Current provider behavior can replay message history after connection. That is useful for bounded conversation bootstrap but should never trigger historical automatic customer replies.

## 11. Rate limits

Current official workspace rate tiers:

| Connected accounts | Requests/minute | Analytics requests/second |
|---|---:|---:|
| 0–2 | 60 | 6 |
| 3–2,000 | 600 | 10 |
| 2,001+ | 1,200 | 20 |

Headers:
- `X-RateLimit-Limit`;
- `X-RateLimit-Remaining`;
- `X-RateLimit-Reset`;
- `Retry-After` on 429.

Current docs explicitly say limits belong to the workspace, not individual API keys.

### Product implication

Rate state is provider transport state:
- adapter/runtime should expose retry-after/rate metadata;
- deterministic queue/retry policy should honor it;
- the model must never decide retry timing.

## 12. Provider retry and idempotency semantics

Current Python v2 SDK documentation:

- operations that require `Idempotency-Key` get a random key if absent;
- retries of that operation reuse the same key;
- default retry budget up to 3 for GETs and operations that require idempotency on retryable errors/429/503/network failures;
- unsafe writes are not blindly replayed after ambiguous platform/5xx/timeout/lost-response cases;
- list endpoints expose cursor-all helpers.

This is a strong provider safety layer, but not Vitreum's authorization or idempotency authority.

### Vitreum rule

For every external write:

`GroundedDecision -> deterministic policy -> authorized Vitreum command/idempotency key -> provider adapter -> provider request/idempotency where supported -> correlated result`.

Provider idempotency is an additional transport guarantee, not the canonical product command identity.

## 13. Error semantics

Current provider/SDK/CLI surface distinguishes:
- validation / invalid request;
- authentication;
- permission/billing;
- not found;
- rate limited;
- provider/platform errors;
- temporary service unavailable;
- request identifiers;
- retryable state.

Important provider behavior: unknown request/query fields may not always be rejected. Vitreum therefore must validate its own typed adapter requests rather than relying on Zernio to catch accidental fields.

For ambiguous writes, the safe behavior is:
- do not immediately replay an unsafe command;
- query provider/product outcome first;
- retry only under the specific operation's documented idempotency semantics.

## 14. Provider caching and freshness

Current docs expose caching/freshness behavior such as:
- post analytics cached around 60 minutes;
- follower statistics refresh daily;
- comment/inbox reads may be cached;
- webhooks remain the realtime event path.

Product rule:
- `observed_at`, source and freshness survive into Vitreum evidence;
- realtime conversation decisions should prefer durable webhooks/state;
- read API snapshots are not assumed real-time merely because the request succeeded.

## 15. History, deletion and message lifecycle

Current Zernio inbox behavior includes bounded historical replay when connecting/resyncing accounts.

P1-04 should distinguish:
- `live` inbound event;
- `history_replay`;
- manually requested resync.

Historical records can seed conversation context but must not trigger automatic outbound side effects.

Where provider deletion events preserve historical content for API/audit purposes, Vitreum should preserve its own audit semantics while respecting product retention/privacy policy. Provider history is not canonical product memory.

## 16. Pricing assumption reconciliation

Prior Vitreum assumptions were broadly correct but incomplete.

### Still correct

- first 2 connected accounts free;
- first 10,000 sent messages/month free;
- then roughly $1 per 10,000;
- comments/reviews/webhooks not separately metered in ordinary social pricing.

### Newly important/current detail

- pricing now explicitly says **every feature included, no plans, no seats**;
- account pricing is graduated $6 / $3 / $1 after the first two;
- automations meter after 2,000 runs/month at $2/1,000;
- tracking website events meter after 100,000/month;
- phone/SMS/calls/X/iMessage/RCS/Verify are prepaid-balance categories;
- public feature inclusion supersedes historical addon booleans exposed in legacy account state;
- API v2 transition now creates a concrete March 7, 2027 migration deadline.

## 17. Current Vitreum gaps

### Production Social — good and should remain

- official provider authorization;
- canonical tenant/account binding;
- account health;
- server-side account identity verification;
- signed webhook ingress;
- durable raw event persistence;
- event id dedupe;
- conflicting duplicate detection;
- cross-tenant uniqueness/recovery.

### Missing for P1-04 Admin

- conversation history/bootstrap reads;
- deterministic outbound DM command;
- comment event normalization;
- comment reply/private-reply command;
- delivery/lifecycle projection for outbound status;
- story/referral context preservation;
- optional read/mark/thread control only if human handoff requires it;
- provider rate/retry/request-id telemetry normalized for Admin observability.

### Explicitly not required for Phase 1

- 938-operation provider mirror;
- ads;
- commerce;
- broad CRM sync;
- provider workflow designer;
- broadcasts/sequences;
- phone/SMS/WhatsApp;
- all account settings;
- generic MCP inside production;
- CLI shelling from production.

## 18. Exact P1-04 implementation boundary

Recommended narrow Social/Admin provider boundary:

### Account

- GetAccountHealth
- Get/Reconnect Instagram account
- existing connect/recovery lifecycle

### Conversation reads

- ListConversations / bounded bootstrap
- GetConversationMessages / bounded history

### Authorized outbound

- SendMessage
- optionally MarkConversationRead
- optionally SetThreadControl if human-handoff acceptance requires it

### Comments

- ReplyToComment
- SendPrivateReplyToComment
- Hide/Unhide/Delete only behind explicit authorization and only when product behavior calls for it

### Event normalization

- message.received
- required message delivery lifecycle events
- comment.received and required comment lifecycle
- account connection health/lifecycle where useful
- story/referral/message metadata on the same event projection

### Provider observability

- request id
- provider code
- retryable
- Retry-After
- rate-limit remaining/reset when available
- provider correlation identifiers
- usage/cost observations where needed

Everything else stays behind Zernio until a product requirement proves the need.

## 19. Phase-1 USE / WRAP / DEFER / DO NOT DUPLICATE summary

### USE + WRAP now

- Instagram connect/reconnect/account health;
- signed webhooks;
- DM history/read/send;
- comments/read/reply/private reply;
- bounded story/referral metadata;
- analytics reads needed by product;
- provider pagination/rate/retry/error telemetry;
- provider usage observations.

### DEFER

- reactions;
- typing;
- broad thread-control;
- destructive moderation automation;
- comment like/pin beta/restricted behaviors;
- contacts sync beyond direct product need;
- broadcasts/sequences;
- provider workflows;
- ads/conversions;
- commerce;
- creators;
- phone/SMS/WhatsApp/iMessage/RCS;
- generic CLI/MCP product dependency.

### DO NOT DUPLICATE

- OAuth/token lifecycle;
- social transport;
- provider retry engine;
- platform posting mechanics;
- provider billing;
- provider workflow implementation;
- provider analytics acquisition;
- Zernio's entire generated API/MCP surface.

## 20. Decision on MCP for Vitreum

Hosted MCP is useful for:
- developer investigation;
- operator workflows;
- ad-hoc agent tooling;
- discovering long-tail current API operations.

It should **not** be:
- production Admin authorization boundary;
- canonical conversation state;
- tenant isolation mechanism;
- Business Truth store;
- automatic arbitrary-operation toolset given to the customer-facing model.

For production, typed .NET interfaces remain preferable because they restrict the action surface and make authorization/idempotency explicit.

## 21. Decision on CLI for Vitreum

Current CLI 1.0.0 is useful for developer/operator work and reflects API v2 well.

Do not:
- install it as a runtime dependency;
- shell out from production;
- use CLI output as domain state.

If future engineering/operator tasks need it, installing the current CLI in a controlled developer environment can simplify read-only discovery and manual diagnostics. That is separate from product architecture.

## 22. API v2 migration handoff

This audit recommends a bounded migration task before or at the start of broad P1-04 provider expansion:

1. upgrade/qualify one current SDK/API v2 path behind existing provider interfaces;
2. preserve existing connect/recovery tests;
3. preserve webhook signature/dedupe behavior;
4. add narrow v2 conversation/comment methods;
5. verify current request/response/error/idempotency behavior;
6. keep v1 fallback only while required;
7. remove v1 dependency before March 7, 2027.

Do not migrate by exposing `client.v2` or generated provider models directly to Admin domain code.

## 23. Evidence discrepancies and resolution

| Discrepancy | Resolution |
|---|---|
| Public pricing says all features included; live embedded state still shows old addon booleans | Public current pricing is entitlement authority; old booleans treated as legacy state |
| Public current SDK/CLI are v2-first; Vitreum pins older Python/.NET packages | Record migration debt; do not expand new v1 coupling |
| Local MCP entry points exist but fail due missing FastMCP | Treat local MCP as non-runnable; hosted MCP exists and product does not need local MCP |
| Catalog projects huge provider surface; production Social is narrow | Keep catalog as discovery evidence; product adapter remains narrow |
| Provider supports workflows/automations | Do not redefine Vitreum as a provider flow-builder |
| Provider history can replay on connect | Use only for bounded bootstrap; never generate historical outbound side effects |
| Provider retries/idempotency exist | Keep independent Vitreum product command idempotency |

## 24. Unknowns / intentionally not overclaimed

The following are not required to freeze Phase-1 Admin and should stay explicit rather than guessed:

- whether every legacy v1 generated operation has an exact v2 operation today;
- whether a restricted/beta Instagram comment-like permission is approved for the specific Vitreum production app;
- exact throughput/latency SLOs under future high-volume tenant mix;
- exact provider zero-content-retention procurement state for Vitreum production;
- exact cost behavior of product areas Vitreum is not using in Phase 1.

These are not blockers for the narrow Admin boundary.

## 25. Primary current external evidence

Checked on 2026-12-09:

- Pricing: https://zernio.com/pricing
- Instagram platform: https://docs.zernio.com/platforms/instagram
- Webhooks: https://docs.zernio.com/webhooks
- Rate limits: https://docs.zernio.com/guides/rate-limits
- Python SDK: https://pypi.org/project/zernio-sdk/
- Python SDK 1.5.84: https://pypi.org/project/zernio-sdk/1.5.84/
- CLI: https://www.npmjs.com/package/@zernio/cli
- MCP endpoints and v2 availability are also documented by the current Python SDK release page.

## 26. Minimal implementation recommendation

The audit is sufficient to stop broad Zernio research for Phase-1 Admin.

The smallest credible next provider work is:

1. qualify current v2 SDK/API behind `IZernioGateway`;
2. add bounded conversation history reads;
3. add deterministic DM send;
4. normalize comment events;
5. add reply/private-reply commands;
6. preserve story/referral metadata where present;
7. normalize delivery/rate/error/correlation telemetry;
8. keep existing durable signed/idempotent Social ingress;
9. consume these primitives from P1-04 durable Conversation/Knowledge/GroundedDecision logic.

Do not mirror the rest of Zernio until a product requirement demands it.
