# Zernio Provider Capability Operating Model — 2026-11-24

> **Authority note (2026-12-04):** provider-specific operating reference subordinate to `VITREUM_PROJECT_REFERENCE.md`. Zernio capabilities do not define Vitreum product semantics.


Status: **CANONICAL CURRENT PROVIDER OPERATING MODEL**

This document defines how Vitreum uses Zernio, what Zernio can do, which capabilities belong in customer/product UX, which belong in the Vitreum owner/operator control plane, and which provider-native capabilities must remain subordinate to Vitreum-owned reasoning and policy.

## 1. Binding boundary

Zernio is the selected official social transport/control-plane provider. It is not the Vitreum product brain.

### Zernio owns

- official Instagram/Meta account authorization and provider token lifecycle;
- social API transport;
- provider account/profile identifiers and health metadata;
- signed social/provider events and delivery evidence;
- platform/API rate-limit and billing metadata;
- provider-native publishing, inbox, comments, analytics and supported platform-specific operations;
- provider-native thread-control/workflow primitives only when Vitreum explicitly chooses to use them.

### Vitreum owns

- customer/tenant identity, authentication and authorization;
- Business Truth and RAG;
- conversation memory, owner style memory and knowledge candidates;
- AI/toolchain decisions, confidence/policy and action selection;
- human escalation, assignment, SLA and audit state;
- product automation semantics and eligibility/cooldown policy;
- product outcomes, attribution and customer billing;
- the customer-facing product UX;
- operator RBAC and approval policy around provider mutations.

The default execution path is:

```text
Zernio signed event
  -> Vitreum durable event store
  -> tenant routing
  -> Business Truth / memory / policy / AI
  -> provider-neutral ActionIntent
  -> Zernio transport adapter
  -> Instagram/Meta
```

Provider-native workflows never replace this path for knowledge-driven decisions.

## 2. Product/customer/tenant terminology

### Vitreum customer

A person or business that pays for/uses Vitreum. The customer is a Vitreum product entity, not a Zernio identity.

### Vitreum user

An authenticated human identity inside Vitreum. The first verified Instagram connection may create the initial Vitreum user, but later product login is independent from Instagram authorization.

### Vitreum tenant/workspace

The product isolation boundary containing customer data, Business Truth, conversations, content, policy, audit and entitlements.

### Zernio Team

The provider billing/rate/security boundary that owns API keys, team users, provider Profiles, connected Accounts, webhooks and usage. A shared Zernio Team can serve many Vitreum customers.

### Zernio Profile

The documented multi-tenant container used to group one customer's provider-side accounts/resources. Vitreum uses one Profile per customer/tenant unless a future product requirement explicitly changes that mapping.

Canonical invariant:

```text
Vitreum tenant/user ID
      ↓ stored as Profile.externalId
Zernio Profile
      ↓
one or more Zernio Accounts
      ↓
Instagram / future social channels
```

`Profile.externalId` must be the stable Vitreum ID, never an Instagram username or provider account ID.

### Zernio Account

One connected social account/channel inside a Profile. Account IDs are provider transport references, not Vitreum identity.

## 3. Billing, usage, suspension and rate limits

A shared Zernio Team does **not** mean Vitreum loses per-customer cost attribution.

- Provider invoice/payment state is team-wide.
- Provider request rate limit is team-wide.
- Zernio usage can be grouped by Profile, so Vitreum can attribute provider cost/usage to each customer without creating one provider Team per customer.
- Profile-scoped API keys/permissions are access controls, not independent throughput pools.
- A team-level billing failure can affect all customers on that Team.
- One noisy customer can consume a disproportionate share of the shared provider rate budget unless Vitreum adds fair tenant queues/admission control.

Vitreum production rule:

1. keep one shared provider Team by default;
2. use one Profile per Vitreum customer/tenant;
3. meter provider usage by Profile for chargeback/cost analytics;
4. maintain Vitreum-side per-tenant fair scheduling so one tenant cannot starve others;
5. dynamically honor provider rate-limit headers/Retry-After rather than hard-coding a lower global provider ceiling;
6. consider a dedicated Zernio Team for a customer only when contractual/legal/data-residency/credential ownership or hard billing isolation requires it — not merely for normal SaaS tenancy.

## 4. Customer dashboard

Customers see Vitreum product concepts, not raw Zernio CLI/API administration.

Customer surfaces:

- **Connection** — Connect/Reconnect Instagram, connection health, required reauthorization.
- **Inbox** — DMs, history, read/reaction state, AI/human assignment and handoff state.
- **Comments** — comments, replies, private replies and supported moderation.
- **Publishing** — Posts, Reels, Stories, carousels, scheduling and delivery state.
- **Analytics** — account/content outcomes exposed through the provider and normalized by Vitreum.
- **AI automations** — Vitreum-owned RAG/policy/agent automations; no provider workflow graph editor.
- **People/context** — conversation participants and useful customer context; provider Contacts may be used underneath but are not product truth.
- **Activity** — customer-visible audit trail and provider delivery outcomes.

The customer UI must not expose team API keys, provider invites, global webhooks, cross-customer Profiles, provider billing secrets, raw CLI execution or other global provider administration.

## 5. Vitreum owner/operator control plane

The owner/operator surface should become a **Provider Control Center** built over typed Zernio SDK/API adapters.

### Primary operator experience

Graphical Vitreum UI with:

- tenant/Profile/account browser;
- account health and reconnect diagnostics;
- webhook status, attempts, redelivery evidence and dead-letter diagnostics;
- activity/request logs with request-ID correlation;
- provider usage/cost grouped by Profile/customer;
- publishing/inbox/comment diagnostics;
- automation/workflow inventory and logs;
- API changelog/provider-drift monitor;
- platform capability inventory;
- controlled mutation actions with confirmation, audit and owner-level RBAC;
- view of equivalent provider operation/CLI command where useful for diagnostics.

### Direct CLI

Direct Zernio CLI is a **secondary trusted-operator / break-glass / debugging tool**, not the normal product control plane.

It is useful for:

- reproducible diagnostics;
- scripted maintenance;
- emergency provider operations;
- comparing Vitreum adapter behavior against provider-native behavior;
- agent-assisted operations in a controlled operator environment.

Do not build a browser terminal that runs arbitrary CLI commands as the normal operator UI. A typed UI action is safer because Vitreum can enforce tenant context, confirmation, RBAC, idempotency, secret isolation and audit.

### Internal agent/MCP access

A trusted internal Vitreum operator agent may use Zernio CLI/MCP with a scoped credential when this gives better diagnostics or tool breadth. It remains an operator capability, not customer runtime.

## 6. Provider CLI/API capability groups

The current provider control surface is broader than Instagram Phase 1. Vitreum tracks it even when features are not enabled.

### Core social and tenancy

- Profiles — customer/provider containers.
- Accounts — connected social account inventory, details, health, move/disconnect.
- Connect — OAuth/connect URLs, reconnect, welcome/handoff flows, custom OAuth apps.
- Account Groups — provider-side organization/targeting of accounts.
- Platform-specific account operations — Instagram, Facebook, X, Reddit, Google Business Profile, Discord, WhatsApp and other supported channels.

### Publishing

- Posts — create/schedule/read/delete/retry.
- Media — upload/prepare provider media.
- Queue — publishing queue/delivery state.
- Validation — provider/platform preflight validation.
- Instagram-specific publishing controls and publishing-limit reads.

### Inbox and engagement

- Conversations and messages.
- Read state/reactions.
- Comments, replies, private replies and moderation.
- Reviews and review replies where supported.
- Contacts and contact channels.
- Custom contact fields.
- Thread Control / conversation ownership transfer when the platform/connection mode permits it.

### Messaging campaigns

- Broadcasts.
- Sequences.
- Comment/Story automations.
- Workflows.

These are provider execution features; Vitreum decides whether each feature is product-authoritative or merely a downstream execution helper.

### Analytics and operations

- Post/account/follower/inbox analytics.
- Best-time/other provider analytics where supported.
- Activity/API delivery logs.
- Usage/billing reads.
- Webhook configuration/testing/logs/redelivery.
- Provider changelog/API-drift feed.

### Advertising and growth

- Ads.
- Campaigns/ad sets.
- Audiences.
- Lead forms/leads.
- Conversion events.
- Tracking tags.

These are future product surfaces, not Phase-1 Admin requirements.

### Communications beyond Instagram

- WhatsApp.
- SMS.
- Phone numbers.
- Calls/telephony.
- Other platform-specific messaging operations.

These remain optional future channel capabilities.

### Provider administration

- CLI/API authentication.
- API key lifecycle and permission/scoping.
- team users/roles.
- invites.
- account groups.
- settings.
- webhooks.
- generated OpenAPI-derived CLI operations beyond the hand-written command groups.

Provider administration belongs to Vitreum owner/operator tooling, never the customer dashboard unless a future delegated-admin product explicitly requires it.

## 7. Exact automation primitives

### 7.1 Comment-to-DM

A qualifying comment can trigger a private Instagram DM and, when configured/supported, a public comment reply or related engagement action.

Useful provider mechanics include keyword matching, exclusions, matching mode, typo tolerance, message variations, inline buttons, follower gating, public reply, click tagging/tracking and delays.

**Vitreum rule:** Business Truth, response text, eligibility, compliance and policy belong to Vitreum. Zernio may execute a simple deterministic trigger/delivery flow when doing so materially improves reliability or latency.

### 7.2 Story Mention automation

When another Instagram user mentions the connected business in a Story and Meta/Zernio exposes the event, it can trigger a response or action.

**Vitreum rule:** ingest the mention as a social event. Vitreum AI/policy decides whether/how to respond. A provider-side deterministic acknowledgement is optional, not authoritative.

### 7.3 Story Reply

A reply to the business's Story becomes an inbound trigger/message and can enter an automation.

**Vitreum rule:** prefer provider event -> Vitreum RAG/policy -> ActionIntent. Provider-native trigger execution is acceptable only when it improves a concrete delivery requirement.

### 7.4 Live Comment

Comments on supported live content can become real-time engagement triggers where the platform/provider exposes them.

**Vitreum rule:** Zernio supplies event/action transport; Vitreum owns interpretation, prioritization and reply policy.

### 7.5 Referral link / QR-based entry

Instagram referral links can carry a `ref` payload into a DM/conversation. A QR code can encode such a referral link for offline acquisition.

The referral payload may include source/referrer/ad context and is valuable for campaign attribution even when an existing conversation is reopened without a new text message.

**Vitreum rule:** campaign/referral semantics and attribution live in Vitreum. Zernio supplies the referral event/metadata.

This is distinct from **OAuth handoff QR**, which moves the account-connection flow to a phone.

### 7.6 Button / Postback

Interactive message buttons can open a URL or return a postback payload representing an explicit user choice.

**Vitreum rule:** postback state normally returns to the Vitreum conversation/agent state machine. A provider workflow graph is unnecessary merely to branch on a button choice.

### 7.7 Wait for Reply

A deterministic provider workflow can suspend until a contact replies and then continue.

**Vitreum rule:** use provider-native wait only when provider-side durable waiting materially improves correctness/availability. Otherwise Vitreum's conversation state remains authoritative.

### 7.8 Repeat Policy

Defines whether and how often an automation may trigger again for the same contact/content/context.

**Vitreum rule:** canonical eligibility, cooldown and safety policy live in Vitreum. Provider repeat controls may be a secondary fail-safe, not the sole product policy.

### 7.9 Contact Tags

Provider contact records can carry tags for segmentation/routing.

**Vitreum rule:** Vitreum customer knowledge is canonical. Mirror only tags needed by a provider-native feature. Do not allow provider tags to become Business Truth.

### 7.10 Transfer conversation / Human Handover / Thread Control

The provider exposes a Thread Control primitive that can change conversation ownership/routing between supported apps/inboxes.

**Vitreum rule:** escalation is decided by Vitreum's agent/policy/toolchain. Vitreum owns the escalated state, owner/assignee, reason, SLA, notifications and audit. Zernio Thread Control is an optional downstream transport action only when the platform and connection mode support the requested transfer. Fail closed when unsupported; never infer successful handover merely from the command.

Observe `conversation.control_changed` as provider-side evidence of routing changes.

## 8. Zernio Workflows decision

Vitreum customers do **not** build Zernio workflow graphs.

A provider workflow may contain trigger/message/wait/condition/webhook/handoff/end-style nodes, but that graph is not Vitreum's intelligence layer.

### Rejected use

Do not move these into Zernio Workflows:

- Business Truth lookup;
- RAG;
- owner style memory;
- AI model/tool selection;
- confidence/uncertainty policy;
- escalation reasoning;
- canonical contact/business state;
- Vitreum product eligibility/cooldown policy.

### Allowed use

Vitreum may internally compile a bounded provider-native workflow when at least one is true:

1. provider-native durable waiting materially improves reliability;
2. a provider-native postback/quick-reply continuation is required;
3. a simple deterministic fallback should remain available during a temporary Vitreum worker outage;
4. platform-native handoff/ownership semantics require provider-side execution;
5. provider execution removes meaningful complexity without taking product authority away from Vitreum.

Even then, Vitreum owns the source definition, policy, version, audit and lifecycle. Customers never author the provider graph directly.

## 9. Instagram connection hardening

### First connection

Primary logged-out customer action is **Connect Instagram**.

First verified Instagram connection:

1. creates/reuses a provisional provider Profile;
2. opens official Zernio/Instagram authorization;
3. validates exact callback Profile/account and health;
4. reads stable Instagram `platformUserId`;
5. creates/finds the Vitreum user;
6. sets canonical Zernio `Profile.externalId = Vitreum user ID`;
7. binds the provider Account/Profile;
8. creates the Vitreum product session.

Returning password/passkey login remains independent from Instagram.

### Wrong-account prevention

Explicit Connect/Reconnect requests use provider reauthentication plus expected identity guards when Vitreum already knows the account:

- `forceReauth=true`;
- `expectedPlatformUserId=<bound Instagram identity>`;
- `expectedUsername=<current known username>`;
- `reconnectAccountId=<canonical provider account>`.

Final server-side Profile/account/health verification remains mandatory even when provider-side guards are supplied.

## 10. Vitreum-owned Meta OAuth app through Zernio

The October 2 conclusion that Zernio had no public BYO/custom Instagram OAuth-app path is **superseded**.

Current official provider contract and live read-only workspace verification on 2026-11-24 show:

- Instagram appears in `GET /v1/connect/oauth-apps` supported platforms;
- the supported Instagram scope areas include posting, analytics, comments and messaging;
- the pinned Python SDK exposes create/get/update/test/delete/list OAuth-app operations;
- `GET /v1/connect/{platform}` accepts `oauthAppId`;
- the current Vitreum Zernio workspace has **0** custom OAuth apps registered.

Vitreum code now accepts `ZERNIO_OAUTH_APP_ID` and passes it to the official connect API.

### Production decision: do not activate a Vitreum Meta app while avoiding Meta App Review is a requirement

A Vitreum-owned Meta Developer App is technically supported by Zernio through `oauthAppId`, but it is **not the selected production path**.

For a SaaS product where arbitrary customer businesses connect their Instagram accounts, Meta's access model requires the app's needed permissions/features to have Advanced Access; unapproved permissions are limited to people who hold roles on the app. A Vitreum-owned app serving real external customers would therefore put Vitreum into Meta App Review/permission-approval operations (and, for applicable business-data permissions, Tech Provider/access-verification requirements).

The only meaningful no-review exception is development/internal use where every connecting person is an app developer/tester/role user. That does not satisfy Vitreum's production SaaS onboarding requirement.

Selected production mode:

1. use Zernio's provider-managed Meta/Instagram OAuth app and let Zernio own developer-app approvals, token lifecycle and quota operations;
2. keep `ZERNIO_OAUTH_APP_ID` unset;
3. keep Vitreum-owned UI before and after OAuth;
4. use Zernio's documented white-label welcome/selection/closing surfaces when useful, with Vitreum `brandName`, logo and optionally a Vitreum-owned custom connect domain;
5. accept that the Meta/Instagram consent dialog itself is controlled by Meta and identifies the provider-managed OAuth app rather than Vitreum. Historical live acceptance showed the app identity `Social Media Connector`; this is acceptable under the current owner requirement because avoiding Meta App Review is higher priority than exact consent-screen app identity.

The custom-`oauthAppId` adapter support remains dormant future capability only. It becomes relevant if the owner later explicitly accepts Meta App Review/Advanced Access in exchange for exact Vitreum identity on Meta's consent screen.

## 11. Connect branding and handoff

### Selected no-App-Review production journey

The best production branding that preserves Zernio-managed Meta approvals is:

```text
Vitreum customer UI
  -> optional Zernio white-label welcome screen branded Vitreum
  -> Instagram/Meta authorization dialog using Zernio's provider-managed OAuth app
  -> Vitreum callback/result UI
```

Vitreum owns the first and last screens completely.

Zernio's documented connect white-label layer can brand its hosted welcome/selection/closing screens with the Vitreum name and logo. Zernio also documents a custom connect domain, so those hosted screens may be placed on a Vitreum-owned subdomain rather than `zernio.com`. This white-labeling does **not** require a Vitreum Meta Developer App and does **not** move Meta App Review onto Vitreum.

The one surface that cannot be renamed to Vitreum while using the provider-managed app is Meta/Instagram's own OAuth consent dialog. Meta renders the identity of the OAuth app that requested the permissions. Historical live acceptance on the current Zernio-managed path showed `Social Media Connector`. The owner explicitly accepts a provider/generic identity at this step in exchange for avoiding Meta App Review.

### Practical defaults

- `ZERNIO_OAUTH_APP_ID`: leave unset in production.
- `ZERNIO_CONNECT_BRAND_NAME`: `Vitreum`.
- `ZERNIO_CONNECT_LOGO_URL`: set to the official square Vitreum logo once its production URL is fixed.
- `ZERNIO_CONNECT_WELCOME`: optional. For the normal desktop connect path, the current Vitreum page already provides context, so skipping the extra welcome screen is acceptable and minimizes steps. Enable it when a branded provider interstitial materially improves trust or when using QR handoff.
- custom connect domain: desirable for maximum no-review white-labeling of Zernio-hosted screens, but it is not needed to hide Zernio from the normal direct Instagram Login path if no hosted Zernio screen is shown.
- `forceReauth=true` and expected-identity guards remain enabled for connection correctness; these are unrelated to branding.

Zernio's own current public positioning states that customers do not need to create developer apps and that Zernio handles developer apps, approvals and quotas. That is the operating model Vitreum selects.

A provider OAuth handoff QR and an Instagram referral/growth QR are different capabilities and must not be conflated.

## 12. Capability drift monitoring

Provider awareness must be continuous, not a one-time research project.

The operator Provider Control Center should ingest Zernio's current changelog API and subscribe to provider changelog publication events when available.

For every provider change:

1. persist provider changelog entry and OpenAPI diff metadata;
2. classify additive / behavior-change / action-required / breaking;
3. map affected SDK/API/CLI capability group;
4. compare against Vitreum adapter usage;
5. open operator review/work item for relevant changes;
6. update capability catalog/tests before adopting a new capability;
7. never auto-enable a provider mutation merely because the provider added an endpoint.

This is the permanent mechanism for preventing provider blind spots.

## 13. Current implementation state

Implemented in the Zernio PoC adapter:

- official SDK remains the only provider transport;
- `Profile.externalId` is now a mandatory stable Vitreum mapping on canonical binding;
- connect wrapper exposes custom `oauthAppId`, identity guards, forced reauth, branding and handoff parameters;
- known reconnects pass expected platform identity/username;
- provider OAuth-app listing wrapper exists;
- provider Thread Control wrapper exists;
- logged-out UI now prioritizes **Connect Instagram** and keeps **Sign in to Vitreum** secondary;
- customer-safe capability/automation catalog exists;
- owner/operator capability catalog exists but is not exposed publicly pending owner RBAC/step-up design;
- targeted hardening + existing Phase-1G runtime unit tests pass.

## 14. Production posture

Vitreum should exploit Zernio aggressively as a **provider capability layer**, while avoiding provider lock-in at the product-intelligence layer.

Preferred rule:

> If a capability is platform-native transport, token lifecycle, delivery evidence, rate/health metadata, or materially safer provider-side execution, use Zernio.
> If it is Vitreum knowledge, reasoning, policy, customer state, attribution, UX or business semantics, own it in Vitreum.

That boundary lets Vitreum use the provider deeply without becoming the provider's workflow product.
