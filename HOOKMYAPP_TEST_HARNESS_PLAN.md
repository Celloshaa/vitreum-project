# HookMyApp Test Harness + Purchase Validation Plan — Vitreum

Status: IMPLEMENTED/HISTORICAL PLAN — keep for test intent and provenance; current acceptance delta is in `HOOKMYAPP_VALIDATION_SUBPLAN.md`
Updated: 2026-10-01
Scope: HookMyApp only. Do not modify Shrimp, Video Studio plan, Coach plan, Scout, or unrelated worktree state.

> Current consolidated findings: `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`. Do not repeat already-proven billable tests merely because the original plan below describes them as work to perform.

## Goal

Build a durable, reusable HookMyApp validation harness around the existing Instagram connection PoC so Vitreum can make a purchase decision from repeatable evidence rather than one-off manual tests.

The harness must answer, with official-source provenance and live evidence:

1. Is customer Instagram onboarding smooth, professional, and supportable?
2. Can Vitreum keep the UX first-party enough for the intended product?
3. Is inbound processing event-first, reliable, signed, deduplicatable, and observable?
4. Which reads/writes consume Actions, and how should Vitreum allocate cost per tenant/customer?
5. Are the required Admin, Video Studio, and Coach own-account capabilities available and reliable?
6. What are CLI, MCP, Agent Skill, REST API, dashboard, and GitHub assets each for?
7. Which surfaces belong in production runtime versus developer/operator tooling?
8. What local/server resources and dependencies does each integration path require?
9. Are docs, CLI, Skill, MCP, OpenAPI, dashboard, and live behavior mutually consistent?
10. What exact conditions justify Scale, Business, Custom, or rejecting HookMyApp?

## Current known state

- Two customer workspaces already exist, each with exactly one Instagram channel.
- Both channels currently report Meta connected and forwarding enabled.
- Existing live proofs cover inbound DM/comment, signed webhook verification, outbound replies, moderation, reads/insights, image/Reel/Story/carousel publishing, and representative Action deltas.
- Do not repeat those writes simply because this harness is new.
- Current Business trial usage observed on 2026-09-30: 12 Actions used of a 100,000 trial/business allowance.
- Three support tickets remain open: white-label/commercial limits, comment delete Meta rejection, and one transient session-expiry incident.
- Current official Skill and current CLI have at least one drift point: the Skill references a top-level `status` operation while CLI 0.14.27 does not expose that subcommand. Track such inconsistencies as product-quality evidence.

## Production architecture evaluation — no self-imposed path

Do not force Vitreum onto a preferred implementation merely because it is convenient in this PoC. Compare every official HookMyApp path and choose the simplest vendor-supported shape that fits the final multi-tenant product.

Current official evidence gives a **canonical SaaS loop**, not an arbitrary Vitreum preference:

1. Vitreum creates/maintains a HookMyApp customer workspace through the REST API.
2. Vitreum mints an onboarding link through REST; the end-customer needs no HookMyApp account.
3. After OAuth, Vitreum resolves the customer's channel with `X-Workspace-Id`.
4. Inbound traffic is sent to Vitreum's public HTTPS webhook and verified with HookMyApp HMAC.
5. Outbound messaging uses the HookMyApp gateway with that channel's scoped `hmat_` token.
6. Product/runtime control-plane operations use the REST API with a server-side `hmok_` key.

This is currently the leading architecture because it is the vendor's documented SaaS runtime flow. It remains subject to live validation and cross-surface reconciliation. If HookMyApp documents a simpler supported path with equivalent tenancy, UX, observability and safety, prefer the simpler path.

### REST control plane

Use server-side REST where Vitreum itself needs runtime automation, including:
- customer/workspace lifecycle;
- onboarding links;
- channel discovery and connection state;
- channel token/env retrieval;
- webhook config and delivery logs;
- event subscriptions where useful;
- org/customer usage visibility;
- other runtime account operations exposed officially.

Keep `hmok_` credentials server-side and outside browser code/logs.

### Gateway data plane

For outbound Instagram messaging, the official SaaS flow recommends the HookMyApp gateway using the customer's channel-scoped `hmat_` token. Do not add a CLI hop or MCP hop to normal customer traffic.

Publishing/moderation/insight operations must be mapped individually to their simplest official gateway or REST endpoint rather than forcing all actions through one surface.

### Event path

Primary production candidate:

```text
Instagram/Meta
  -> HookMyApp
  -> signed public HTTPS webhook
  -> Vitreum fast ACK
  -> dedupe / tenant route / queue
  -> AI/RAG/policy or product workflow
  -> HookMyApp gateway or documented REST action
  -> Instagram
```

Use event subscriptions only when Vitreum has a concrete need for extra independent consumers; do not add them merely because they exist.

Polling/recent-events is not the primary live transport when webhooks are available. Use it only for recovery, diagnostics, reconciliation, test assertions or support tooling.

### Alternative official delivery path

`hookmyapp channels listen` is officially supported for local development and always-on self-hosted agents/servers. It provisions the tunnel for you and is preferable to a hand-rolled tunnel. Evaluate it for development convenience, but do not force production Vitreum to keep one CLI+Cloudflared process per customer channel if a normal public HTTPS backend is simpler.

### CLI

Purpose:
- installation/authentication;
- local development;
- channel inspection;
- health/logging;
- billing/support operations;
- safe local tunnels through `channels listen`;
- operator diagnostics.

The CLI is not the production application transport.

Current CLI requirement from official Skill/source: Node.js 20+ and network access.

### MCP

Purpose:
- optional hosted agent-facing interface to HookMyApp operations;
- convenient structured tool calls for coding/ops agents.

It is not required for Vitreum runtime and should not be on the customer request path.

Because the MCP endpoint is hosted by HookMyApp, there is no HookMyApp MCP server process to host locally. Local cost is only the MCP client/agent session. We will evaluate MCP coverage against REST/CLI before deciding whether to configure it on the Developer machine.

### Agent Skill

Purpose:
- vendor-authored workflow/instructions for AI agents;
- explains safe command order, platform constraints, CLI/MCP/REST choices, and operational caveats;
- may include scripts/assets/references.

Treat it as guidance and a discovery surface, not as a runtime component. Validate it against current CLI/OpenAPI/live behavior because drift is possible.

## Test harness architecture

Adopt the existing FastAPI shell under `poc/instagram_connection/` instead of creating a second standalone UI.

Add a separate HookMyApp integration surface. Do not alter the existing private API and Mode B flows except for wiring the new router into the app.

Target routes:

- `GET /hookmyapp`
  - Vitreum-style test dashboard.
- `GET /hookmyapp/api/summary`
  - safe read-only summary: two customer workspaces, connected channel health, billing/Action usage, support-ticket state.
- `POST /hookmyapp/api/connect/{customer_slot}`
  - create a customer-targeted Instagram onboarding link through the REST API.
  - must include Vitreum-owned success/failure redirect URLs.
  - must include a dedicated signed connection-notification URL where practical.
  - never expose the org API key or returned signing secret to browser logs.
- `GET /hookmyapp/callback/success`
  - validate correlation, verify backend channel state, notify opener, auto-close.
- `GET /hookmyapp/callback/failure`
  - map provider reason to Vitreum-owned UX, notify opener, auto-close.
- `POST /hookmyapp/connection-event`
  - receive signed `channel.connected` / `channel.connect_failed` notifications.
- `POST /hookmyapp/webhook/{tenant_slot}`
  - production-shaped signed inbound message/comment endpoint for harness tests.

The UI must show:
- `Connect Instagram` / `Reconnect Instagram`;
- current tenant slot A/B;
- connection health;
- Action usage;
- last connection event;
- last inbound event;
- no secrets or raw customer message bodies by default.

## White-label/login UX acceptance

Desktop target:

```text
Vitreum / Integrations / Instagram
  -> Connect Instagram
  -> Vitreum-controlled popup
  -> HookMyApp onboarding handoff
  -> official Instagram/Meta authorization
  -> Vitreum success/failure callback
  -> opener receives exact-origin postMessage
  -> popup closes
  -> Vitreum verifies backend channel state
  -> Connected
```

Acceptance criteria:
- password/2FA entry only on official Instagram/Meta UI;
- no Meta Developer setup for the customer;
- no HookMyApp dashboard access for the customer;
- no generic HookMyApp completion page when redirects are available;
- no unnecessary iframe/reverse proxy;
- identify every unavoidable HookMyApp brand/domain surface;
- record click count, visible domains, failure behavior, reconnect behavior, and mobile fallback.

## Action and per-customer cost model

Official current billing definition:
- billable: successful outbound message, comment reply, hide/unhide, final post/Reel/Story publish;
- free: inbound/receive, reads, insights, delete comment, failed send, draft/upload before final publish.

Validate cost with the organization counter for representative operations only.

Persist a tenant usage ledger in Vitreum even though HookMyApp bills organization-wide:

```text
tenant_id
provider_channel_id
operation
billable_action_delta
provider_timestamp
vitreum_request_id
provider_result
```

Per-customer monthly estimate:

```text
customer_actions =
  successful_outbound_messages
+ successful_comment_replies
+ successful_hide_unhide_operations
+ successful_final_publishes
+ any other vendor-confirmed billable mutations
```

Do not allocate inbound events, reads, or insights as Actions unless live/vendor evidence changes.

Model:
- actual customer Action usage;
- pooled organization quota;
- reserve/overage/top-up behavior;
- uneven heavy/light tenants;
- Vitreum's own margin and safety buffer.

## Quality/reliability scorecard

Track factual evidence for:
- onboarding success rate and friction;
- redirect correctness;
- webhook delivery latency;
- signature verification;
- duplicate/retry behavior;
- channel persistence across Vitreum restart;
- reconnect behavior;
- health observability;
- delivery log usefulness;
- API error consistency;
- documentation drift;
- CLI/Skill/MCP/OpenAPI parity;
- support response quality;
- rate limits and quota-exhaustion behavior.

Do not hide inconsistencies. Record them in `HOOKMYAPP_SURFACE_GAPS.md` and the permanent knowledge base.

## Resource and stack characterization

Measure and document:
- remote HookMyApp components: no Vitreum CPU/RAM beyond HTTP/MCP client work;
- CLI local requirements: Node.js 20+, network;
- local CLI tunnel: one Node CLI process plus one Cloudflared process;
- current Vitreum PoC stack: Python 3.12 + FastAPI + httpx;
- official starter kit reference: Node 20+ + Express 5 + dotenv;
- persistent production queue/storage remains a Vitreum concern, not a HookMyApp requirement.

Do not switch Vitreum to Express merely because the official starter kit uses Express. Reuse protocol patterns in the existing FastAPI stack.

## MCP evaluation gate

We should evaluate HookMyApp MCP, but not install/configure it as a mandatory runtime component.

Evaluate:
1. tool inventory and scopes;
2. parity with REST and CLI;
3. unique MCP-only capabilities;
4. secret-bearing outputs;
5. multi-workspace/tenant behavior;
6. reliability and error quality;
7. whether Developer/Goose gains meaningful operational value.

Only after that decide whether to configure it on `mcp-dev` for developer/operator convenience.

## Permanent evidence outputs

- `HOOKMYAPP_KNOWLEDGE/evidence/` — concise non-secret test records;
- `HOOKMYAPP_KNOWLEDGE/indexes/SURFACE_CROSSWALK.*`;
- `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.*`;
- `HOOKMYAPP_KNOWLEDGE/indexes/WEBHOOK_EVENTS_INDEX.*`;
- `HOOKMYAPP_KNOWLEDGE/indexes/SAAS_ONBOARDING_INDEX.*`;
- `HOOKMYAPP_TEST_HARNESS_PLAN.md`;
- synced `HOOKMYAPP_PURCHASE_DECISION.md`.

## Execution order

1. COMPLETE enough official-source onboarding to freeze runtime/tooling architecture.
2. Scaffold the permanent FastAPI HookMyApp test dashboard around the existing UI.
3. Add safe read-only two-customer health + billing summary using the current authenticated CLI for local harness visibility.
4. Provision a server-side HookMyApp org API key for the harness without exposing it.
5. Implement REST onboarding-link creation with Vitreum success/failure/notification redirects.
6. Run one controlled login/connect UX proof only when needed; do not disturb both healthy channels unnecessarily.
7. Wire a permanent signed event receiver and event evidence store.
8. Characterize remaining Action semantics and build per-customer pricing scenarios.
9. Evaluate hosted MCP and Agent Skill/CLI parity.
10. Finish reliability/reconnect and support/commercial unknowns.
11. Complete the permanent knowledge repository and sync the purchase decision.

## Definition of done

The purchase-validation harness is ready when:
- the HookMyApp dashboard is reachable in the existing PoC;
- both test tenants show independently and safely;
- a branded Connect Instagram button can launch customer onboarding;
- success/failure return to Vitreum;
- the backend verifies actual channel state after the browser return;
- signed event delivery works without polling as the primary transport;
- Action usage can be attributed to each customer;
- CLI/MCP/Skill/REST roles are documented and tested;
- resource requirements and production stack are explicit;
- remaining unknowns are vendor-only, not missing local engineering evidence.
