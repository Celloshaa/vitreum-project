# Zernio Infrastructure Capability Catalog — 2026-12-10

Status: **provider-complete research catalog**
Shrimp task: `a570dfac-7dac-465e-8941-feeaa846991c`
Scope: current Zernio infrastructure, intentionally **unfiltered by Vitreum product need**

## 1. Current provider surface

The live Zernio API v2 is substantially broader than the earlier package snapshots.

Current live authority:

- OpenAPI URL: `https://zernio.com/openapi-v2.json`
- API server: `https://api.zernio.com/v2`
- OpenAPI: 3.1.0
- API spec version: `2.20261210.33541`
- paths: **862**
- operations: **1211**
- capability groups: **54**
- methods: **508 GET / 420 POST / 134 PATCH / 149 DELETE**
- cursor-paginated operations: **169**
- asynchronous job-class operations: **46**
- idempotency-required operations: **211**
- API-key-only operations: **8**
- operations explicitly replacing v1 routes: **1124**
- deprecated operations in the live spec: **0**

The exact operation-by-operation catalog is in `openapi_v2_live_endpoints.json`.

## 2. Complete capability groups

The provider exposes all of the following current infrastructure groups. No USE/DEFER filtering is applied.

| Capability group | Ops | What it provides |
|---|---:|---|
| API keys | 4 | Create, list, inspect and revoke API credentials for a team/workspace. |
| Account groups | 5 | Organize connected accounts into reusable groups for targeting and operations. |
| Accounts | 54 | Manage connected channel accounts, platform settings, capabilities, limits, health and account-level resources. |
| Address book | 2 | Search people and groups live from connected Google or Microsoft address books. |
| Ads | 253 | Full ad infrastructure: managed businesses, ad accounts, campaigns, ad sets, creatives, assets, targeting, budgets, recommendations, billing setup and platform-specific controls. |
| Auth | 1 | Inspect the current API key/OAuth token, its owner/team, access restrictions and rate-limit context. |
| Automations | 45 | Create and operate automation templates and automation logic including workflow, sequence and comment/engagement automation capabilities. |
| Balance | 11 | Read and fund the prepaid balance, preview charges and manage top-up lifecycle. |
| Blogs | 13 | Manage blogs and articles on connected commerce/CMS platforms, including drafts, publishing and scheduling. |
| Branded calling | 17 | Register businesses and branded caller identities so supported calls can display verified brand information. |
| Broadcasts | 11 | Create, schedule, send, cancel and measure bulk message broadcasts and recipient delivery. |
| Business agent | 58 | Configure Meta/WhatsApp Business Agent onboarding, business knowledge, settings, handoff, audiences and AI budgets. |
| CRM records | 9 | Read and modify contacts/leads/deals in connected CRMs and log CRM activities. |
| Calendar events | 7 | Create, read, update and delete connected-calendar events, recurring instances and RSVPs. |
| Calendars | 3 | List connected calendars, query free/busy time and find multi-participant availability. |
| Calls | 15 | Place and inspect phone/WhatsApp calls, estimate cost, manage WebRTC browser calling and call permissions. |
| Comments | 9 | Read social comments, post/reply, send private replies and perform supported moderation actions. |
| Commerce | 86 | Operate connected stores: products, variants, inventory, collections, orders, fulfillment, returns, locations and sales channels. |
| Connected apps | 2 | List and revoke authorized OAuth/AI applications that still hold access to the Zernio account. |
| Connections | 33 | Connect channels and mailboxes, configure hosted connect, custom OAuth apps and platform-specific authorization flows. |
| Contacts | 15 | Maintain Zernio-native contacts, channels, tags and custom fields, including bulk/contact-enrichment workflows. |
| Conversations | 23 | Unified inbox infrastructure for conversations, messages, attachments, sending, editing, read/archive state and channel-specific messaging. |
| Creator portal | 14 | Creator-facing portal flows for campaign joining, account connection, submissions, drafts, samples, earnings and payout setup. |
| Creators | 38 | Run creator/influencer campaigns, invitations, participants, submissions, approvals, earnings and campaign lifecycle. |
| Discord | 21 | Operate Discord server resources such as members, roles, channels and supported community/message actions. |
| Email | 36 | Operate connected email inboxes: threads/messages, labels, attachments, sending and mailbox state. |
| External posts | 2 | Read and synchronize posts that were published outside Zernio. |
| Feedback | 1 | Submit structured product feedback or bug reports to Zernio support infrastructure. |
| Files | 9 | Upload, inspect, retrieve and manage files used by other Zernio capabilities. |
| Google Business | 22 | Operate Google Business locations and related profile data, media, reviews, menus/services and place actions. |
| Jobs | 1 | Poll and retrieve results of asynchronous long-running API operations. |
| Logs | 2 | Read developer/request execution logs exposed by Zernio. |
| Media | 6 | Validate media and run upload/complete-upload workflows for publishable files. |
| Mentions | 3 | Read supported social mentions and mention-related resources. |
| Metrics | 40 | Read normalized and platform-specific analytics for accounts, posts, ads, audiences and reporting catalogs. |
| Operations | 1 | Search/discover the current API operation catalog itself. |
| Payouts | 9 | Manage creator-campaign payout ledgers, balances, payables, batch previews and payout batches. |
| Phone numbers | 41 | Search, purchase, port, inspect, configure and release phone numbers and regulatory/carrier state. |
| Posts | 18 | Create, validate, schedule, publish, update, retry, inspect and delete supported social posts. |
| Profiles | 7 | Group accounts and resources into profiles and move profile-owned resources across workspaces. |
| Queues | 8 | Create recurring publishing queues and inspect/manage their schedule slots. |
| RCS | 12 | Register RCS brands/agents, configure agents and submit carrier launch requests. |
| Reviews | 4 | Read and reply to supported Google Business/Facebook reviews. |
| SMS | 17 | Manage SMS sender identities, carrier lookups, opt-outs, registrations and messaging compliance infrastructure. |
| Support | 3 | Run and inspect Zernio's support-assistant jobs. |
| Team | 11 | Manage members, roles, invitations, join requests and team-management audit history. |
| Tracking | 88 | Server-side conversion/event infrastructure: event ingestion, forwarding rules/destinations, attribution, consent, tracking sites and custom endpoint tests. |
| Usage and billing | 17 | Read usage/billing and manage billing/payment-method/plan operations where credential type permits. |
| Verify | 3 | Send and verify one-time codes over supported SMS or WhatsApp channels. |
| Webhooks | 10 | Create event subscriptions, manage signing credentials, test delivery, inspect logs/events and redeliver where supported. |
| WhatsApp | 59 | WhatsApp infrastructure including sandbox, templates, account setup, flows, calling and related platform controls. |
| Workspaces | 6 | Create and manage workspaces and workspace-scoped API credentials. |
| X | 8 | Use supported X/Twitter read and engagement actions such as search, retweet, bookmark and follow. |
| iMessage | 18 | Provision and manage iMessage senders, registration, opt-in links, branding/contact-card and sender lifecycle. |

The generated `CAPABILITY_GROUPS.md` and `capability_groups.json` contain the same group catalog plus per-group method/pagination/job/idempotency/CLI coverage statistics and representative endpoints.

## 3. Important sub-capabilities that are easy to miss

### Connections and white-label onboarding

The v2 Connections group is not just OAuth connect.

It includes:
- generic account connect/completion flows;
- direct authorization-code completion;
- hosted connect settings;
- custom OAuth applications;
- live OAuth-app key validation;
- connection invite links so another person can connect an account;
- custom branded connection domains with DNS verification;
- Google/Microsoft organization-wide grants and allowlists;
- IMAP/SMTP discovery and direct mailbox connection;
- WhatsApp Embedded Signup configuration;
- WeChat IP-allowlist setup.

This means Zernio can be used as a white-label connection infrastructure, not only as a backend account token store.

### Unified inbox / conversations

The Conversations group covers a cross-channel conversation layer:
- list/search/get conversations;
- message history;
- send messages;
- attachments;
- archive/reopen/delete conversation state;
- edit supported sent messages;
- read state and channel-specific capabilities;
- SMS/RCS/WhatsApp/email/social messaging through a unified model.

### Engagement

Comments, Mentions, Reviews and Conversations together cover:
- public comments;
- replies;
- private comment-to-DM replies;
- supported hide/like/pin/moderation actions;
- social mentions;
- review replies;
- DM/referral/reaction/comment lifecycle through webhooks.

### Automations

API v2 consolidates multiple automation concepts under the Automations group:
- reusable templates;
- shared templates;
- install from template;
- automation lifecycle;
- execution/run state;
- comment/engagement automations;
- sequence/workflow-style behavior;
- collected-contact export;
- webhookable workflow/alert events.

### Tracking / conversions

Tracking is a major infrastructure layer, not a small analytics endpoint set:
- ingest conversion/events;
- retain event delivery history;
- forward events to configured destinations;
- consent gates;
- server-side destination configuration;
- tracking-site installation/snippets/status;
- custom endpoint tests;
- attribution/touch context;
- event updates/retractions where supported;
- agentic-order recording;
- destination/provider delivery status.

### Ads

Ads is the largest surface at 253 current operations:
- managed-business enrollment;
- ad-account provisioning;
- campaign/ad-set/ad CRUD;
- creatives and creative assets;
- audiences;
- targeting search/browse;
- labels;
- shared budgets;
- negative-keyword lists;
- manager/user access;
- lead forms;
- billing setup;
- recommendations;
- bid strategies;
- reach/forecast/estimate APIs;
- health checks;
- platform review/lifecycle state;
- platform-specific analytics/reporting.

### Commerce

Commerce has 86 operations covering connected-store operational data:
- products/variants;
- collections;
- inventory;
- locations;
- sales channels;
- orders;
- fulfillment;
- returns;
- state/tag bulk operations;
- connected-store capabilities.

### Communications infrastructure

Zernio is not limited to social networks.

It has first-class infrastructure for:
- WhatsApp;
- SMS/MMS;
- RCS;
- iMessage;
- PSTN/voice calls;
- WebRTC browser softphone;
- branded calling;
- OTP/Verify;
- email/mailboxes.

### Business Agent

The Business Agent group is Meta/WhatsApp-specific agent infrastructure:
- eligibility and onboarding;
- settings;
- rollout/audience;
- handoff/follow-up;
- business information;
- knowledge/configuration;
- AI/token budgets.

This is provider-native agent infrastructure distinct from Zernio's generic MCP surface.

### CRM and calendar

Zernio can operate connected business systems:
- CRM contacts/leads/deals;
- CRM activity logging;
- address-book search;
- calendars;
- free/busy;
- availability;
- calendar-event CRUD and RSVP.

### Creator / influencer infrastructure

Creators + Creator Portal + Payouts cover:
- campaign setup/lifecycle;
- invitations;
- creator joining;
- account connection;
- submissions/drafts/samples;
- earnings;
- payout ledgers/payables;
- payout previews/batches.

### Publishing infrastructure

Posts + Media + Queues + External posts provide:
- media validation/upload;
- post validation;
- draft/schedule/publish;
- retries;
- edits;
- queue scheduling;
- external-post sync;
- platform-specific post operations.

## 4. Integration/access methods

The same provider infrastructure can be reached through several different access surfaces.

| Surface | Current coverage | Main characteristic |
|---|---:|---|
| REST API v2 | 1211/1211 | Freshest source of endpoint truth. |
| Node SDK 0.3.146 | 1211/1211 | Current typed generated client. |
| Python SDK 1.5.112 | 1211/1211 | Current typed sync/async client. |
| Hosted MCP v2 | Live-spec-driven | 23 common direct tools + search/dispatch for the rest, permission-filtered. |
| CLI 1.0.0 | 1001/1211 | v2-first operator/agent CLI; trails live API by 210 operations. |
| .NET NuGet 0.0.1597 | Incomplete current-v2 coverage | Broad older generated client, not equivalent to live v2. |
| Webhooks | Event surface | Push lifecycle/events instead of polling. |
| Dashboard | Product UI | Human/operator access to major modules. |

Full details are in `ACCESS_SURFACES_2026-12-10.md`.

## 5. Hosted MCP capabilities

Canonical v2 MCP:

`https://mcp.zernio.com/v2/mcp`

It directly pins 23 common posting/account/inbox/comments/metrics/media/job operations, then exposes two generic capabilities:

- `search_operations`: discover any current API operation by words in its name/summary/path/tag;
- `call_operation`: schema-check and execute an operation by operationId.

Because the MCP server loads the live spec first, this is currently a more up-to-date long-tail operation surface than CLI 1.0.0.

MCP access is filtered by:
- OAuth scopes;
- resource groups;
- read/write access;
- API-key-only restrictions.

## 6. CLI capabilities

Current `@zernio/cli 1.0.0` supports:
- device/browser login;
- manual API-key setup;
- credential/account verification;
- one `group:action` command per operation in its generated v2 catalog;
- structured flags and raw JSON body input;
- cursor pagination and `--all`;
- async job waiting;
- idempotency keys;
- local media upload;
- JSON error output suitable for agents/scripts;
- v1 compatibility group until 2027-03-07.

Current package reality: 1001 of today's 1211 live operationIds are generated into CLI 1.0.0.

## 7. SDK reality

### Node

`@zernio/node 0.3.146` currently contains all 1211 live operationIds.

### Python

`zernio-sdk 1.5.112` typed v2 client currently contains all 1211 live operationIds.

Its bundled fallback MCP spec snapshot is older (946 operations), but its MCP runtime tries the live spec before falling back.

### .NET

NuGet `Zernio 0.0.1597` is not current-complete for v2. Its XML API docs expose a large older generated surface but omit several defining current-v2 operations.

The current live OpenAPI is therefore a more complete source than the official NuGet package.

## 8. Webhook/event infrastructure

Current docs specify:
- signed JSON POST;
- HMAC signature in `X-Zernio-Signature`;
- event ID for deduplication;
- 2xx response within 5 seconds;
- at-least-once delivery;
- duplicates possible;
- retry/dead-letter/redelivery behavior.

Current v2 webhook families include, among others:
- account connected/disconnected;
- message and conversation lifecycle;
- comments;
- reactions;
- referrals;
- contacts and contact field/tag changes;
- sequence lifecycle;
- workflow-run lifecycle;
- automation alerts;
- analytics sync;
- external-post lifecycle;
- Ads lifecycle;
- WhatsApp account/template events;
- files;
- calendar events;
- tracking-site status;
- blog article published/failed.

## 9. Rate-limit infrastructure

Current docs describe a connected-account-scaled workspace budget:
- 0–2 connected accounts: 60 requests/minute;
- up to 1000 accounts: 600 requests/minute;
- after 1000, +0.6 requests/minute per additional account until 10,000;
- after 10,000, +0.3 requests/minute per additional account with no stated ceiling.

Additional independent provider/feature limits exist for analytics and platform APIs.

Standard headers include:
- `X-RateLimit-Limit`;
- `X-RateLimit-Remaining`;
- `X-RateLimit-Reset`;
- `Retry-After` on applicable throttles.

## 10. Current changelog implications

The Dec 9–10, 2026 changelog shows the API is changing rapidly.

Recent additions/changes include:
- auth access metadata;
- breaking connection/automation request-body changes;
- richer account-health provider errors;
- TikTok posting-backlog state;
- comment-automation collected-contact CSV export;
- standardized 409 conflict responses;
- automation activation/rewind changes;
- workflow/automation-alert webhooks;
- payment-method management;
- workspace moves and daily-post usage;
- cache/staleness metadata on insights;
- CM360 reporting;
- team onboarding/join-request endpoints;
- contact/sequence webhook events;
- additional billing endpoints;
- Microsoft Ads conversion-goal metrics;
- WhatsApp webhooks;
- Ads lifecycle webhooks;
- forecasting/share-card/blog/WhatsApp analytics additions.

This catalog therefore records exact source versions and hashes instead of treating any SDK package as timeless authority.

## 11. Authenticated dashboard evidence

The authenticated dashboard was inspected read-only.

Observed first-class modules:
Connections, Hashtag research, Posts, Analytics, Inbox, Ads, Conversions, Automations, Commerce, Creators, WhatsApp, iMessage, Phone, API Keys, Webhooks, Logs, Members and Settings.

The home page also explicitly presents both:
- agent-oriented integration;
- application-oriented integration.

No credential, account, billing, webhook, message, publishing, connection or automation mutation was performed.

## 12. Artifact map

- `openapi_v2_live_endpoints.json`: all 1211 current operations with method/path/group/summary/constraints/access mapping.
- `capability_groups.json`: exact 54-group statistics and representative operations.
- `CAPABILITY_GROUPS.md`: concise one-line human catalog for all 54 groups.
- `catalog_metadata.json`: source version/hash and global coverage/counts.
- `ACCESS_SURFACES_2026-12-10.md`: REST/SDK/CLI/MCP/.NET/webhook/dashboard comparison.
- `authenticated_dashboard_surface_sanitized.json`: sanitized Developer Browser evidence.
- `build_catalog.py`: deterministic generator.

No capability in this document is labeled as required or unnecessary for Vitreum. That prioritization is intentionally left to the owner.
