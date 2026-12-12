# HookMyApp Purchase Decision Plan — Vitreum

> Current account override (2026-10-01): use `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`. Only `vitreum_1` and `vitreum_2` are current live-test accounts; all older account aliases in this historical plan are non-current.

Status: HISTORICAL PURCHASE PLAN + REFERENCE; current evidence authority moved to the consolidated report  
Updated: 2026-10-01  
Product name for UX planning: **Vitreum**

> Read first: `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md` and `HOOKMYAPP_VALIDATION_SUBPLAN.md`. Older task ordering below is retained for provenance and should not override the 2026-10-01 acceptance delta.


## Vendor-contact constraint

As of 2026-09-30, the product owner explicitly prohibits any further contact with HookMyApp Support. Do not open/reply/watch/escalate vendor tickets unless the product owner explicitly reverses this rule. Resolve remaining questions from documentation, API/CLI/MCP surfaces, dashboard evidence, source/bundle inspection, and controlled local/live tests.

## 2026-09-30 validation reconciliation

Current detailed evidence and remaining work live in:
- `HOOKMYAPP_VALIDATION_SUBPLAN.md`
- `HOOKMYAPP_PURCHASE_DECISION.md`

Do not repeat already-proven writes merely because an older section below says they are pending. Recovered live evidence now includes:

- two distinct enabled Instagram customer channels in two HookMyApp customer workspaces;
- independent profile/media/insight reads on both tenants;
- controlled inbound DM and comment deliveries with verified HookMyApp HMAC;
- outbound DM reply, public comment reply, private comment reply;
- hide + unhide moderation;
- fresh-thread mark-seen success;
- image, Reel, and Business-account Story publishing;
- Story/Reel/media/account insights;
- exact Action deltas for the representative operations;
- reconnect-in-place with zero Action cost;
- current A/B health connected + forwarding.

Open vendor/edge gaps are now limited mainly to:
- `sup_281` white-label/custom-domain/Scale-commercial answers;
- `sup_282` comment-delete `META_REJECTED`;
- `sup_283` explanation of one transient session disconnect;
- carousel only if V1 explicitly requires it;
- persistent production Vitreum endpoint/idempotency implementation after purchase decision.

Coach separation is explicit: HookMyApp supplies **customer own-account** profile/media/insights for personalization and posting outcomes. The disposable Scout account remains a separate private-API path for **public trend discovery** and is not one of the HookMyApp customer accounts.

## 1. Objective

Decide, with live evidence rather than vendor claims, whether HookMyApp should be purchased and used as Vitreum's production transport for customer Instagram Professional accounts.

The decision must answer all of these questions:

1. Can Vitreum offer a professional, low-friction Instagram connection experience comparable to mature SaaS connectors?
2. How much HookMyApp branding is unavoidable, and what is the maximum supported customization/white-labeling?
3. Can at least two real customer accounts coexist safely under separate HookMyApp customer workspaces with no cross-tenant leakage?
4. Does the complete Admin critical path work live: inbound DM/comment -> event/webhook -> Vitreum -> outbound reply/moderation?
5. Do publishing, own-account data and insights cover Vitreum Admin / Coach / Video Studio needs?
6. What exactly is an Action, which operations consume one, and is the counter pooled across all customer workspaces?
7. Is the $24 Scale plan sufficient for up to ten customers at realistic usage, and what happens at/above the limit?
8. Is reliability, reconnect behavior, support, security and observability good enough for production dependency?
9. What useful HookMyApp capabilities exist beyond the original requirements?
10. What are the exact reasons to buy, not buy, or require a higher/custom plan?

Historical Mode A work is evidence only. Account-specific problems are not allowed to distract from this objective.

## Active execution subplan

The fast operational checklist for completing this evaluation is `HOOKMYAPP_VALIDATION_SUBPLAN.md`. The durable pre-purchase infrastructure/UI work is specified in `HOOKMYAPP_TEST_HARNESS_PLAN.md`. This file remains the parent purchase-decision authority; the subplan and test-harness plan carry the current execution detail.

Current tooling/runtime finding (not an imposed preference): HookMyApp's own SaaS documentation defines REST for backend runtime control-plane, a signed public HTTPS webhook for inbound events, and the per-channel gateway (`hmat_`) for outbound messaging. CLI is terminal/dev/ops tooling, MCP is optional agent tooling, and the vendor Agent Skill is guidance/discovery. We will still compare all official surfaces and prefer any simpler vendor-supported path that preserves Vitreum tenancy, UX, reliability and observability.


## 2026-09-30 final-decision closeout sequence

Goal: reach the HookMyApp purchase/architecture decision today without repeating already-proven writes.

### Closeout 1 — connection UX and tenant isolation

Current MVP acceptance before moving on:
- a fresh Vitreum browser/session sees `not_connected`, never a historical test fixture;
- a connection creates/reuses only that Vitreum tenant's HookMyApp customer workspace;
- frontend JavaScript receives no HookMyApp API/onboarding credential or onboarding URL; the browser follows the official provider onboarding URL as required;
- Connect starts at a Vitreum URL; backend performs all control-plane work and server-side redirects to the official HookMyApp onboarding URL;
- success/failure returns to Vitreum and backend channel state is authoritative;
- DM/comment webhook destination is tenant-specific and HMAC-verified;
- old controlled A/B accounts remain test evidence, not default product identity.

### Closeout 2 — exhaustive Action + pricing semantics

After the user's connection-UX test, finish the commercial model from official docs/OpenAPI/CLI/MCP/current support and existing live counter evidence.

Produce one canonical operation ledger for every HookMyApp capability relevant to Admin/Coach/Studio:
- operation / endpoint / surface;
- whether it is read, inbound event, audience-reaching mutation, moderation, publish step, control-plane operation or diagnostic;
- documented Action rule;
- strongest live delta evidence;
- failure/no-op/retry behavior;
- whether multiple provider API calls are required for one product action;
- provider/Meta rate limits that actually apply;
- best official surface for Vitreum runtime;
- optimization rule, if any, that preserves behavior.

Optimization principle: minimize paid Actions and infrastructure by using the provider's own semantics, not by disabling product capability. Prefer free reads/events/control-plane calls when they answer the requirement; pay an Action when the intended customer-visible mutation requires one. Never introduce a Vitreum-side request/action/time ceiling merely to fit a plan.

Resolve remaining commercial unknowns:
- exact auto-top-up unit and price;
- current plan thresholds and upgrade economics;
- any billing distinction not captured by the existing Action ledger;
- 100-customer organization handling for growth beyond the current vendor cap.

### Closeout 3 — final Vitreum economics

Model real product usage as a distribution, not an equal-share assumption:
- Admin DM replies;
- public/private comment replies;
- moderation writes;
- publishing;
- non-billable inbound/read/insight/control-plane volume separately.

Calculate Scale vs Business vs top-up/upgrade scenarios from the actual operation mix. No product limit is derived from the plan; the result informs Vitreum pricing/margins and provider-plan selection.

### Closeout 4 — decision

Update `HOOKMYAPP_PURCHASE_DECISION.md` with:
- accepted connection UX and unavoidable visible provider traces;
- complete capability coverage for Admin/Coach/Studio;
- exact Action economics and best-use architecture;
- reliability/support/compliance residuals;
- explicit buy / defer / reject conditions grounded in evidence.


## 2. Current verified state

Already live-proven:

- HookMyApp CLI/authentication and Business trial work.
- Two HookMyApp customer workspaces exist: Viability A and Viability B.
- Customer A has a working Instagram channel.
- Customer A can read profile/quota, own media, DM threads/history and account insights through HookMyApp.
- Official Instagram OAuth/consent works through HookMyApp.
- Consent requests profile/media, comments, messages, publishing and insights.
- Instagram displays the provider/app identity **HookMyApp v4-IG** during consent.
- An onboarding link without a custom success redirect ends on HookMyApp's generic `Connected successfully` page.
- Official docs/OpenAPI expose `successRedirectUrl`, `failureRedirectUrl`, and `connectedNotificationUrl`.
- The second healthy account (`account_2`) completed Instagram login/code verification and the HookMyApp flow reached `Connected successfully` for Customer B in the browser.
- Customer B channel persistence is CLI/API verified: Customer A and B each expose exactly one enabled `instagram_login` channel, and the two resolve to distinct Instagram profiles.
- Connection/reconnect and read sweeps are confirmed non-billable. Current counter reached 10 only through successful billable writes/publishes described below.
- `mark seen` later succeeded on a fresh eligible thread at 0 Actions; the historical stale-thread 500 is not a current capability gap.

Credential rules remain strict: no password, OTP, token, cookie, HMAC secret or private session may be printed or committed.

### Current reconstructed acceptance evidence

- inbound DM: HMAC-verified, 0 Actions; outbound DM reply: +1;
- inbound comment: HMAC-verified, 0 Actions; public reply: +1; private reply: +1;
- hide: +1; unhide: +1; mark-seen: success, 0 Actions;
- delete: successful controlled delete confirmed at 0 Actions; support confirmed the later rejection was a duplicate delete against the now-missing comment;
- image publish: success, +1; Reel publish: success, billing sequence consistent with +1;
- Story on Creator: rejected by Meta, 0 Actions; Story on Business: success, active Story verified, +1;
- receiver restart: subsequent signed webhook deliveries succeeded;
- current A/B health: Meta connected, forwarding enabled, zero consecutive forward failures;
- B had one transient channel-session expiry after OAuth; support traced it to Meta session invalidation and confirmed reconnect via a new onboarding link as the production recovery path;
- `sup_281` closed the connection-branding question: no custom domain/branding/BYO app, internal direct-start endpoint unsupported, provider callback mandatory; commercial/compliance follow-ups remain.

## 3. Priority order

Execution is goal-first and ordered by purchase risk, not by old document chronology.

### P0-A — Vitreum connection UX and maximum white-labeling

This is a purchase-decision blocker.

Target customer experience:

```text
Vitreum -> Integrations -> Instagram -> Connect
  -> Vitreum-controlled popup/new window
  -> Vitreum server resolves/creates the official HookMyApp onboarding resource
  -> server-side redirect to official HookMyApp onboarding URL
  -> HookMyApp handoff to official instagram.com login/consent
  -> Vitreum success/failure callback
  -> popup closes automatically
  -> parent Vitreum UI changes to Connected
```

The customer should never need:
- a Meta Developer account;
- their own Meta App;
- App ID/App Secret handling;
- HookMyApp operator/dashboard access;
- a generic HookMyApp completion page when Vitreum can redirect instead.

#### Vitreum UX implementation plan

1. Vitreum UI exposes one branded `Connect Instagram` CTA.
2. Browser opens a controlled popup from a Vitreum route, e.g. `/integrations/instagram/connect/start`.
3. Vitreum backend creates or retrieves a customer-targeted HookMyApp onboarding link with:
   - target customer workspace;
   - Vitreum tenant/customer correlation via `externalId` where supported;
   - `successRedirectUrl` on the Vitreum domain;
   - `failureRedirectUrl` on the Vitreum domain;
   - `connectedNotificationUrl` to Vitreum backend when useful.
4. The Vitreum start route keeps the onboarding URL server-side and returns a server-side `303` to the official onboarding link.
5. Frontend JavaScript never receives provider secrets or the onboarding URL itself.
6. Do not call `/org/connect/:token/start` or `/org/connect/finalize` from Vitreum: support explicitly classifies those as internal/unsupported. Do not reverse-proxy/iframe the OAuth UI.
6. Success returns to a Vitreum callback page, not HookMyApp's generic completion screen.
7. Callback validates status/correlation, notifies the opener with `postMessage`, and closes the popup.
8. Parent Vitreum UI confirms the connection from backend/channel state and displays the connected account.
9. Failure callback maps HookMyApp reason codes into clear Vitreum-owned UX (`cancelled`, `permission denied`, `already connected`, etc.).
10. Reconnect/revoke flow uses the same Vitreum shell and never asks the customer to visit the HookMyApp dashboard.

#### Maximum customization investigation

Public docs/API currently prove only redirect customization. They do **not** expose public fields for custom domain, logo, theme, colors, white-label branding or changing Meta's app identity.

Resolve these with official support before purchase:

1. Is custom onboarding domain/CNAME available on Scale, Business or Custom?
2. Can `app.hookmyapp.com` be replaced or masked by a supported branded domain?
3. Can the onboarding page use Vitreum name/logo/colors?
4. Can the Meta/Instagram consent identity `HookMyApp v4-IG` be replaced with **Vitreum** while retaining HookMyApp SaaS Mode?
5. Is a BYO Meta App / dedicated Meta app identity supported without reintroducing customer-owned Meta App friction?
6. Is there an official popup/SDK pattern, or is `window.open()` + redirects the intended SaaS integration?
7. Are white-label/custom-domain features available only on Custom/enterprise?
8. Are there contractual restrictions on presenting HookMyApp as an underlying provider inside Vitreum?

#### UX benchmark

Benchmark against mature connector UX (ManyChat-class expectation), focusing on observable behavior rather than copying branding:

- number of customer clicks;
- whether the main Vitreum app remains open;
- whether password entry occurs only on Instagram/Meta;
- provider/domain names visible to the customer;
- consent clarity;
- time from CTA to Connected;
- cancel/failure behavior;
- success auto-close/return;
- reconnect flow;
- mobile-browser behavior.

Acceptance target: one Vitreum CTA, official Meta/Instagram authorization, automatic return to Vitreum, no avoidable HookMyApp completion page. Any unavoidable HookMyApp branding must be explicitly accepted in the final purchase decision.

### P0-B — Verify second customer/channel and tenant isolation

1. Verify via CLI/API that Customer B contains the newly connected Instagram channel.
2. Verify Customer A and Customer B each have exactly the intended Instagram channel.
3. Confirm channel/workspace IDs route deterministically to the correct Vitreum tenant.
4. Confirm reads issued against A cannot silently operate on B, and vice versa.
5. Confirm one organization can manage both without separate subscriptions.

Acceptance: two live Instagram channels under two customer workspaces with unambiguous tenant mapping.

### P0-C — Critical Admin loop: inbound -> Vitreum -> outbound

Using the two healthy controlled accounts:

1. Send one fresh DM from one account to the other.
2. Create one fresh comment on controlled media.
3. Prove HookMyApp receives both via recent events and/or delivery logs.
4. Configure the production-shaped signed webhook receiver.
5. Verify `X-HookMyApp-Signature-256` exactly as documented.
6. Acknowledge inbound delivery immediately with 2xx.
7. Normalize to Vitreum tenant/event envelope and deduplicate provider event IDs.
8. Send exactly one DM reply through HookMyApp.
9. Send exactly one public comment reply.
10. Verify both replies on Instagram.
11. DONE — `mark seen` succeeded against a fresh eligible conversation and consumed 0 Actions; do not repeat absent regression.

Acceptance: real DM and comment round trip through HookMyApp and Vitreum routing, with correct tenant identity and no repeated retry storm.

### P0-D — Action metering and ten-customer economics

Do not rely only on marketing definitions. Measure the organization counter immediately before and after one representative operation.

Live-test this matrix:

| Operation | Expected Action | Must verify live |
| --- | ---: | --- |
| inbound DM/comment/event | 0 | yes |
| profile/media/history/insight read | 0 | yes |
| successful outbound DM | +1 | yes |
| failed outbound DM | 0 | yes |
| public comment reply | +1 | yes |
| private comment reply | +1 | yes |
| hide/unhide comment | documented as billable; exact behavior | yes |
| delete comment | documented as non-billable | yes |
| image/Reel/Story publish | +1 each final publish expected | yes |
| carousel publish | determine whether one publish or per child | yes |
| mark seen / typing / reaction | determine exactly | yes |

Commercial questions to resolve from docs/live counter/support:

- Is Scale exactly 15,000 Actions/month at the current $24 price?
- Is the quota pooled organization-wide across all customer workspaces/channels?
- Are channels truly unlimited on Scale for SaaS customers?
- Is there any separate customer/workspace limit?
- What happens when the Action quota is reached: hard stop, grace, overage, automatic upgrade, or manual upgrade?
- Is overage purchasable without moving plans?
- Is usage prorated when upgrading mid-cycle?
- Are prices monthly vs annual commitments, taxes, and cancellation terms material to us?
- Is there a rate limit independent of the monthly Action allowance?

#### Ten-customer Scale model

If Scale remains 15,000 pooled Actions/month:

- 10 customers -> average 1,500 Actions/customer/month.
- 1,500/month -> about 50 outbound Actions/day/customer averaged over 30 days.
- 10 Actions/day/customer -> ~3,000/month total.
- 30 Actions/day/customer -> ~9,000/month total.
- 50 Actions/day/customer -> ~15,000/month total, approximately the Scale ceiling.
- 100 Actions/day/customer -> ~30,000/month total, so Scale would not be sufficient.

The final model must separate inbound volume from outbound Actions because inbound/reads are expected to be free. It must also model uneven customers rather than assuming equal usage.

Acceptance: we can state a concrete usage envelope for ten Vitreum customers and know the exact upgrade/limit behavior.

### P0-E — Reliability, reconnect and dependency risk

Prove:

1. Vitreum backend restart does not disconnect Instagram channels.
2. Webhook retries do not create duplicate processing.
3. HookMyApp channel remains connected without customer password/session material on Vitreum servers.
4. Revoked Instagram permission produces a detectable health state.
5. Reconnect UX can be initiated from Vitreum and returns cleanly.
6. Delivery logs and health endpoints expose enough information for support.
7. Vendor outage/degraded behavior can be surfaced to Vitreum users without losing queued work.
8. Safe retry/idempotency semantics are documented for outbound actions.

Acceptance: routine Vitreum restarts do not require OAuth again; revoked/failed connections are detectable and recoverable.

### P0-F — Commercial/support/security due diligence

Resolve before purchase:

- exact Scale/Business/Custom limits;
- SaaS/customer/channel limits;
- Action pooling;
- white-label/custom-domain availability and plan requirements;
- SLA/uptime/support response commitments;
- webhook retention and delivery-log retention;
- data/privacy/security terms relevant to customer messages;
- token rotation/revocation model;
- organization/team permissions;
- export/migration/exit path if Vitreum later leaves HookMyApp;
- current Meta Business Partner status/claims and what they materially guarantee;
- support process for production incidents.

Use HookMyApp's built-in support mechanism for questions public docs do not answer. Do not guess.

## 4. P1 — Full product capability acceptance

After P0 critical path is sound, prove representative capabilities rather than every possible write repeatedly.

### Admin

- DM history and sender/profile context;
- DM text/media reply;
- reaction/read/typing where useful;
- public comment reply;
- private comment reply;
- hide/unhide/delete;
- mention/reply behavior;
- event types required by Admin.

### Video Studio publishing

Live-prove once each where relevant:

- image post;
- Reel;
- Story;
- carousel if V1 requires it;
- publishing quota/processing behavior;
- exact Action increments.

### Coach own-account data

- own media;
- account insights;
- media/Reel/Story insights;
- publishing-result data useful to Vitreum personalization.

Public trend discovery remains separate and uses the dedicated read-only Scout path; it is not a HookMyApp purchase criterion.

## 5. P1 — Exhaustive HookMyApp discovery and claim verification

Execute `HOOKMYAPP_DISCOVERY_PROTOCOL.md` as an evidence inventory, not as a rigid blocker that overrides this priority plan.

Reconcile:

- official docs/`llms-full`;
- OpenAPI every operation;
- complete CLI command tree;
- installed vendor Skill/references/scripts/assets;
- hosted MCP when available;
- dashboard/browser-only surfaces;
- SaaS/customer control plane;
- webhooks/event subscriptions/delivery logs;
- billing/alerts/health/notifications/support;
- sandboxes;
- Instagram;
- enough WhatsApp/Facebook discovery to expose adjacent Vitreum opportunities.

Every vendor claim relevant to the purchase decision must be labeled by evidence level: DOCUMENTED / OPENAPI / CLI_EXPOSED / SKILL_CONFIRMED / MCP_EXPOSED / DASHBOARD_OBSERVED / LIVE_PROVEN.

Do not upgrade a marketing claim to production-proven without live evidence where practical.

## 6. P2 — Vitreum production integration shape

If HookMyApp passes the purchase gates, the intended architecture is:

```text
Vitreum tenant
  -> Vitreum Integration UI
  -> HookMyApp customer workspace + Instagram channel
  -> signed inbound webhook
  -> Vitreum fast-ack receiver
  -> dedupe / tenant router / queue
  -> Vitreum AI + RAG + policy
  -> HookMyApp outbound action
  -> Instagram
```

Required Vitreum-side components:

- integration connection state table keyed by Vitreum tenant + provider channel ID;
- branded popup/start/callback flow;
- signed connection notification handler;
- signed message/comment webhook adapter;
- idempotent event store/dedupe;
- async queue;
- connector health/reconnect state;
- Action/usage telemetry per tenant, even if HookMyApp bills only at organization level;
- audit trail for outbound actions;
- provider abstraction thin enough to permit migration later.

Do not duplicate HookMyApp capabilities such as Meta token lifecycle or customer OAuth if HookMyApp proves them reliable.

## 7. Explicit non-goals / do-not-waste-time list

- Do not recover or retest suspended `account_1` for HookMyApp acceptance.
- Do not reopen Mode A unless one concrete critical HookMyApp gap requires comparison.
- Do not build a customer-owned Meta Developer App flow unless HookMyApp fails the UX/product requirement.
- Do not create extra Chrome profiles/windows; use the existing `develop` profile for official connection UI.
- Do not proxy/iframe HookMyApp OAuth merely to cosmetically hide the provider unless officially supported.
- Do not repeat destructive or billable writes after one valid proof.
- Do not buy any paid plan before the decision document is complete.
- Do not let exhaustive discovery delay a clearly higher-priority purchase blocker.

## 8. Final decision document — required output

Produce `HOOKMYAPP_PURCHASE_DECISION.md` before any purchase recommendation.

It must contain:

1. Executive summary.
2. Vitreum customer onboarding walkthrough with click count and customer-visible domains/brands.
3. White-label/customization matrix: available now / vendor-confirmed paid option / impossible or unsupported / unknown.
4. Two-customer multi-tenancy evidence.
5. Critical Admin round-trip evidence.
6. Publishing/data/insight evidence.
7. Full Action-meter table with live counter deltas.
8. Pricing table and ten-customer usage scenarios.
9. Scale -> Business -> Custom growth thresholds and upgrade/overage behavior.
10. Reliability/reconnect evidence.
11. Security/privacy/data-retention/support/SLA findings.
12. Capability map and unexpected useful capabilities.
13. Remaining gaps and their severity.
14. Exact conditions under which $24 Scale is sufficient for ten customers.
15. Exact conditions that force Business/Custom or make HookMyApp unsuitable.
16. Recommendation based on evidence, with no unresolved critical assumption hidden.

## 9. Current next steps

Execute in this order:

1. DONE — verify the two existing customer workspaces each contain exactly one healthy Instagram channel and preserve them without unnecessary re-login.
2. IN PROGRESS — adopt the existing FastAPI Instagram PoC UI as a permanent HookMyApp test dashboard; keep HookMyApp routes isolated from private API / Mode B routes.
3. Add a safe read-only two-tenant summary for channel health, billing/Action usage, and support state.
4. Provision a server-side HookMyApp org API credential for the harness; never expose it to browser/chat/logs.
5. Implement customer-targeted REST onboarding-link creation with Vitreum `successRedirectUrl`, `failureRedirectUrl`, and signed `connectedNotificationUrl`.
6. Run one controlled Vitreum-branded login/redirect proof without disturbing both already-healthy channels unnecessarily.
7. Make the permanent inbound architecture event-first: signed webhook/event subscription -> fast ACK -> dedupe -> tenant routing; use recent-events/delivery reads only for reconciliation/diagnostics.
8. Finish only the remaining Action semantics that materially change economics and produce per-customer cost scenarios for Scale/Business/Custom.
9. Evaluate HookMyApp hosted MCP and Agent Skill/CLI/OpenAPI parity; configure MCP on Developer only if it adds real operator value. Do not make MCP a product-runtime dependency.
10. Finish reliability/reconnect, vendor support/commercial questions, and exhaustive knowledge indexing.
11. Sync `HOOKMYAPP_PURCHASE_DECISION.md` from the permanent evidence base.

Detailed implementation and acceptance criteria are in `HOOKMYAPP_TEST_HARNESS_PLAN.md`.

This file is the execution-order authority. Older handoff/gate wording is historical when it conflicts with this plan.
