# HookMyApp Validation Subplan — Vitreum

Status: HISTORICAL + CURRENT CHECKLIST — most capability gates passed historically; latest rebuilt signup orchestration still needs one fresh real Allow acceptance  
Updated: 2026-10-01

> Read first: `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`.
> Do not repeat historical billable capability tests unless current evidence contradicts them.
> Do not contact HookMyApp Support unless explicitly authorized by the product owner.

## 2026-10-01 current validation delta

The remaining connection acceptance is narrow:
1. one fresh real Instagram account completes Connect -> Allow on the latest rebuilt targeted-customer flow;
2. verify signed `channel.connected` for the exact attempt;
3. verify exact workspace/channel/profile mapping and no cross-session leak;
4. verify inherited org destination on the resulting real channel;
5. optionally connect one second distinct account to re-prove current multi-user isolation.

All older sections below are preserved as evidence/history. If they describe a capability as pending that was later live-proven, prefer the consolidated report and current capability map.

## Mission

Finish the HookMyApp evaluation fast enough to make a purchase decision without losing architectural context.

The only question this subplan answers is:

> Can HookMyApp be Vitreum's respectable, safe, conventional production Instagram provider for customer connections, while covering the full customer-account transport needs of Admin, Video Studio publishing, and Coach own-account intelligence at acceptable UX and cost?

This subplan does **not** evaluate public-trend Scout crawling. Scout is a separate risk domain and must never be conflated with the two customer-like HookMyApp test accounts.

## Product-role separation — mandatory mental model

### 1. Customer account through HookMyApp — Admin

HookMyApp must support the customer's real Professional Instagram account for:

- official OAuth connection;
- inbound DM/comment/mention events;
- conversation/context reads;
- outbound DM reply;
- public/private comment reply;
- moderation operations;
- connection health/reconnect;
- tenant-safe routing into Vitreum AI/RAG/policy.

### 2. Customer account through HookMyApp — Video Studio

The same customer Instagram channel must also be the official publish transport for:

- image post;
- Reel;
- Story;
- carousel when needed;
- publish status/quota/processing evidence.

The customer's publishing path must not go through Scout or customer private API.

### 3. Customer account through HookMyApp — Coach own-account intelligence

HookMyApp must provide first-party evidence from the customer's own page for Coach personalization and posting decisions:

- own profile/account counters;
- own published media;
- account insights;
- media/Reel/Story insights;
- historical outcome data available through the official surface;
- publishing-result evidence useful to MABWiser/posting-time optimization.

If the official API does not expose enough temporal/history granularity for a Coach feature, document the exact missing field. Do not silently substitute Scout data for customer own-account data.

### 4. Scout — separate and NOT part of HookMyApp customer transport

Scout is a dedicated secondary/disposable Instagram account per monitored language using pinned instagrapi/private API for public discovery:

- Explore/Reels discovery;
- public search;
- public creator/media metrics;
- trend/viral evidence acquisition.

Current test-account authority is `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`. The only two current HookMyApp/Vitreum test identities are `vitreum_1` and `vitreum_2`. They are **not Scout accounts**; they are customer-like acceptance accounts used to prove SaaS multi-tenancy and customer-account capabilities. Older aliases in historical sections are not current login targets.

## Current verified state — do not repeat these tests

### Connection / tenancy — LIVE_PROVEN

- Business trial authenticated and healthy.
- Customer A and Customer B each have exactly one enabled Instagram `instagram_login` channel in separate HookMyApp customer workspaces.
- The two channels resolve to distinct Instagram profile identities.
- Both profiles, own media and account insights read independently in their own workspaces.
- Cross-tenant read sweep consumed 0 Actions.
- Second account OAuth completed login + verification code + official consent and persisted as Customer B channel.
- Connection/reconnect themselves consumed 0 Actions.
- Current health check: both channels report `metaConnected=true`, `forwardingEnabled=true`, `consecutiveForwardFailures=0`.

### Admin critical path — LIVE_PROVEN

- Controlled inbound DM B -> A was delivered through HookMyApp to the local receiver.
- Receiver verified `X-HookMyApp-Signature-256` successfully.
- Inbound DM consumed 0 Actions.
- Controlled outbound DM reply A -> B succeeded and consumed exactly +1 Action.
- Controlled inbound comment generated a HookMyApp comment webhook with verified HMAC and consumed 0 Actions.
- Public comment reply succeeded and consumed exactly +1 Action.
- Private comment reply succeeded and consumed exactly +1 Action.
- Hide controlled comment succeeded and consumed +1 Action.
- Unhide controlled comment succeeded and consumed +1 Action.
- `mark seen` succeeded on a fresh controlled thread and consumed 0 Actions; the older 500 is superseded as a stale-thread-specific failure, not a current blocker.
- A fresh disposable controlled comment was deleted successfully and consumed 0 Actions. The earlier `META_REJECTED` was target-specific; delete is now LIVE_PROVEN. `sup_282` received a resolution follow-up and is no longer a purchase blocker.
- HookMyApp delivery logs show delivered DM/read/comment webhook records, and the controlled receiver recorded verified HMAC deliveries.

### Video Studio publishing — LIVE_PROVEN / partial

- Image publish succeeded and consumed exactly +1 Action.
- Reel publish succeeded; billing moved from 8 to 9 before the Story tests, establishing +1 Action for the Reel.
- Story publish on Customer A was rejected by Meta because A is a Creator account; no Action was consumed. This is the documented Meta/HookMyApp requirement that Stories need a Business account.
- Story attempt on Customer B (Business) moved billing 9 -> 10 with no CLI stderr. However the CLI output file was empty and Story media is not returned by the ordinary media-list read, so customer-visible Story confirmation remains pending before marking Story fully LIVE_PROVEN.
- Carousel remains untested and is only required if V1 needs it.

### Coach own-account intelligence — LIVE_PROVEN core

- Own profile/account counters are readable.
- Own media inventory is paginated/readable and returns timestamps; on Customer A the live inventory contained 9 items (4 video, 5 image), all timestamped.
- Account insights are readable at zero Action cost.
- A direct official gateway read of account `reach&period=day` returned a real time series with per-period `end_time` values.
- Official account metrics include `reach`, `views`, `likes`, `comments`, `shares`, `saves`, `total_interactions`, `accounts_engaged`, `profile_links_taps`, `follows_and_unfollows`, and `reposts`.
- Official demographic metrics include `follower_demographics` and `engaged_audience_demographics` with timeframe support (14/30/90 days, previous/current month) and Meta's >=100 follower requirement.
- On a live Reel, `views`, `reach`, `saved`, `shares`, `total_interactions`, `ig_reels_avg_watch_time`, and `reels_skip_rate` all resolved successfully.
- Official media metrics also cover Story navigation/replies while a Story is live.
- HookMyApp public Instagram docs expose no `online_followers`, `followers online`, `active times`, or equivalent hour-of-day audience-online metric. Posting-time optimization must therefore use own-media timestamps + own-media/account outcomes when sufficient. Do not substitute Scout/public trend data for missing customer own-account data.

### UX / branding

- Customer-facing onboarding starts from a HookMyApp-hosted URL and hands off to official `instagram.com` authorization.
- With an existing Instagram login, HookMyApp does not collect the Instagram password itself.
- Meta/Instagram consent displayed provider/app identity `HookMyApp v4-IG`.
- Consent included profile/media, comments, messages, publishing and insights permissions.
- Default completion page is HookMyApp `Connected successfully`.
- `successRedirectUrl` and `failureRedirectUrl` are officially supported, so Vitreum can replace the generic completion page with its own callback UX.
- Public onboarding schema currently exposes no custom-domain/logo/theme/white-label field.
- `sup_281` is SUPPORT_CONFIRMED for onboarding branding: no custom domain/CNAME, no custom branding, no dedicated/BYO Vitreum Meta app, provider callback mandatory, and the frontend-observed direct-start endpoint is internal/unsupported. Scale price/pooling/limits were also answered; exact auto-top-up unit price and compliance follow-ups remain.

### Billing facts — LIVE_PROVEN

- Business trial quota: 100,000 Actions.
- Connection/reconnect: 0.
- Profile/media/history/insight reads: 0.
- Inbound DM/comment: 0.
- `mark seen`: 0.
- Successful outbound DM: +1.
- Public comment reply: +1.
- Private comment reply: +1.
- Hide: +1.
- Unhide: +1.
- Failed delete: 0.
- Successful delete: 0.
- Image publish: +1.
- Reel publish: +1.
- Business-account Story acceptance attempt: +1, customer-visible confirmation pending.
- Current observed organization counter after these tests: 10 Actions.

### Reliability / reconnect

- Customer B was observed once with `metaConnected=false` while forwarding remained enabled and token expiry was still in the future.
- Reconnect updated the same channel in place, restored profile reads, and consumed 0 Actions.
- Current health now reports both A and B connected and forwarding with zero consecutive forwarding failures.
- `sup_283` is closed for root cause/recovery: Meta invalidated the customer Instagram session; HookMyApp detected it, reconnect restored service, and production recovery is a fresh onboarding link. The misleading CLI login diagnostic is a vendor bug they acknowledged.
- Receiver/listener survived across the overnight test period and delivery logs remained available; a receiver restart did not disconnect the Instagram channel.

## 2026-09-30 reconstructed live progress

The ChatGPT UI stopped before several operations completed, but local artifacts, HookMyApp delivery logs, billing snapshots and live health checks reconstruct the following evidence. Do not repeat these tests unless a later regression requires it.

### LIVE_PROVEN now

- Two separate HookMyApp customer workspaces each have one enabled `instagram_login` channel mapped to distinct Instagram profiles.
- Profile, own-media and account-insight reads work independently per tenant and consumed `0 Actions`.
- One controlled inbound DM from B to A reached HookMyApp and the local receiver; HMAC verification succeeded. Inbound DM consumed `0 Actions`.
- One controlled outbound DM reply through HookMyApp succeeded and consumed exactly `+1 Action`.
- One controlled inbound comment reached HookMyApp and the signed receiver; inbound comment consumed `0 Actions`.
- One public comment reply succeeded and consumed exactly `+1 Action`.
- One private reply to a controlled comment succeeded and consumed exactly `+1 Action`.
- Hide one controlled comment succeeded and consumed exactly `+1 Action`.
- Unhide the controlled comment succeeded and consumed exactly `+1 Action`.
- `mark seen` succeeded on a fresh controlled DM thread and consumed `0 Actions`; the earlier stale-thread 500 is superseded as a generic viability blocker.
- Historical delete attempt on one target returned `META_REJECTED`; a fresh disposable delete later succeeded at 0 Actions. Treat the earlier failure as target-specific history, not an open capability gap.
- Image feed publish succeeded and consumed exactly `+1 Action`.
- Reel publish succeeded; the surrounding billing sequence is consistent with `+1 Action`, though the final decision table should prefer the strongest available before/after pair when documenting it.
- Story publish on Customer A was rejected by Meta because that account is not eligible for this Stories path; failed attempt consumed `0 Actions`.
- A clean Story publish on Customer B succeeded with returned `mediaId/permalink` and consumed exactly `+1 Action`.
- Carousel attempt on Customer A was rejected by Meta as `User access is restricted` and consumed `0 Actions`. Do not retry A; use an eligible account only if a carousel proof remains decision-relevant.
- HookMyApp delivery logs contain real Instagram `messaging` and `comments` webhook payload classes and report deliveries as `delivered`. The controlled receiver recorded HMAC `verified=true`.
- Restarting the Vitreum-side local webhook receiver does not disconnect either Instagram channel: after receiver restart, both A and B remained `metaConnected=true`, `forwardingEnabled=true`, `consecutiveForwardFailures=0`.
- Both channels are currently healthy after the earlier transient Customer B session issue; `sup_283` confirmed Meta-side session invalidation and the reconnect recovery path.

### Coach own-account findings

- HookMyApp/Meta officially expose account metrics including `reach`, `views`, `likes`, `comments`, `shares`, `saves`, `total_interactions`, `accounts_engaged`, `profile_links_taps`, `follows_and_unfollows`, and `reposts`, plus follower/engaged-audience demographics when eligibility thresholds are met.
- Media/Reel/Story insights include `views`, `reach`, `likes`, `comments`, `saved`, `shares`, `total_interactions`, Reel average watch time, Reel skip rate, Story navigation/replies, reposts and cross-platform view totals where applicable.
- Some account metrics support per-period time series (for example daily `reach`). Demographics support documented timeframes.
- Official docs contain no `online_followers` / follower-by-hour metric. Therefore Vitreum should persist timestamped own-media outcomes over time and let MABWiser learn posting-time performance from first-party customer history rather than assume an unavailable follower-online field.
- Data can lag up to 48 hours, values below 5 may be withheld, and Story insights are available only while the Story is live. The small test accounts legitimately return empty metric sets; that is not evidence of transport failure.
- This Coach path is customer first-party data through HookMyApp. It is completely separate from the disposable Scout account used for public trend discovery.

### Open vendor questions / tickets

- `sup_281`: connection branding and core Scale commercial limits answered; no custom domain/branding/BYO app, no supported hidden-domain flow, provider callback mandatory. Exact top-up/compliance/partner-verification follow-ups remain.
- `sup_282`: closed; first delete succeeded and later rejection was duplicate post-success invocation.
- `sup_283`: closed for root cause/recovery; Meta invalidated session, HookMyApp detected it, reconnect via onboarding link restored service.


## Track A — Professional onboarding / maximum white-label

### A1. Define Vitreum target UX

Target:

`Vitreum -> Connect Instagram -> Vitreum popup -> HookMyApp handoff -> official Instagram consent -> Vitreum callback -> popup closes -> Vitreum shows Connected`

Requirements:

- main Vitreum UI stays open;
- customer never needs HookMyApp dashboard access;
- customer never creates a Meta Developer App;
- password entry, when needed, occurs only on official Instagram/Meta UI;
- HookMyApp generic success page is not shown in production;
- failure/cancel/revoke returns to Vitreum with clear state;
- mobile-browser path is characterized.

### A2. Validate redirect mechanics

Using a disposable new onboarding link only if needed:

- set Vitreum-like `successRedirectUrl`;
- set `failureRedirectUrl`;
- optionally set `connectedNotificationUrl`;
- prove successful connection returns directly to our callback;
- characterize callback query/body/state fields;
- define safe opener/postMessage/close behavior;
- ensure tenant correlation does not depend on user-visible secrets.

Do not disconnect an already-working channel merely to prove cosmetics if equivalent behavior can be tested safely.

### A3. Maximum customization/support answers

Resolve from `sup_281` or follow-up:

- custom domain/CNAME;
- hosted page logo/name/colors;
- dedicated/BYO Meta app identity;
- replacing `HookMyApp v4-IG` with `Vitreum`;
- official popup/SDK pattern;
- Scale/Business/Custom restrictions;
- contractual branding requirements.

Evidence levels:

- redirect support: DOCUMENTED + OPENAPI + live flow context;
- full white-label: UNKNOWN until vendor reply or live paid/custom configuration evidence.

## Track B — Multi-tenant correctness

Already have two distinct live channels. Finish:

- record stable customer -> channel -> Vitreum tenant mapping;
- prove profile/media/insight calls scoped to A cannot silently read B;
- prove organization-level billing sees both customers under one subscription;
- prove channel health separately for A and B;
- verify no customer-specific Action quota exists unless vendor says otherwise.

Acceptance: two live customers coexist with no ambiguous routing or separate subscription requirement.

## Track C — Critical Admin round trip

Use the two connected customer-like accounts as controlled actors.

### C1. Inbound DM

- create one fresh DM from B to A (or A to B);
- observe HookMyApp event;
- verify signed webhook HMAC;
- verify event maps to correct customer/channel;
- read resulting conversation/thread;
- send exactly one HookMyApp DM reply;
- verify reply arrives in Instagram;
- measure Action before/after.

### C2. Inbound comment

- create one fresh comment on controlled media;
- observe comment event;
- read/get comment through HookMyApp;
- send one public reply;
- verify on Instagram;
- measure Action delta.

### C3. Additional Admin writes

Representative proof only:

- private comment reply;
- hide then unhide one controlled comment;
- delete only if a disposable controlled comment exists;
- mark-seen once on fresh eligible thread;
- reaction/typing only if product relevance justifies it.

No write bursts. One valid proof per behavior.

## Track D — Webhook / event architecture

Prove production-shaped delivery:

- real Instagram event -> HookMyApp -> signed webhook -> Vitreum receiver;
- exact `X-HookMyApp-Signature-256` HMAC verification;
- immediate 2xx acknowledgement;
- no AI inference on webhook request path;
- provider event ID dedupe;
- customer/channel tenant mapping;
- delivery log visibility;
- retry behavior;
- duplicate behavior during receiver restart;
- safe storage/redaction policy for raw payloads.

Use `channels listen` only as a temporary proving surface; final acceptance should also cover a persistent Vitreum-shaped endpoint or equivalent permanent webhook configuration.

## Track E — Action semantics / economics

Live measure before and after exactly one representative operation:

- inbound event: expected 0;
- profile/media/history/insight read: live-proven 0;
- connection: live-proven 0;
- successful outbound DM: expected +1;
- failed outbound DM: expected 0;
- public comment reply: expected +1;
- private comment reply: expected +1;
- hide/unhide: verify exact count;
- delete comment: verify 0 claim;
- image publish: expected +1;
- Reel publish: expected +1;
- Story publish: expected +1;
- carousel: determine whether final publish is one Action or more;
- mark-seen / typing / reaction: determine exact semantics.

### Ten-customer decision model

Assuming current public Scale allowance remains 15,000 pooled Actions/month:

- 10/day/customer -> ~3,000 Actions/month total;
- 30/day/customer -> ~9,000;
- 50/day/customer -> ~15,000;
- 100/day/customer -> ~30,000.

Need vendor-confirmed answers for:

- current Scale price/quota;
- organization-wide pooling;
- unlimited channels/workspaces claim;
- overage/top-up behavior;
- hard stop vs auto top-up vs auto upgrade;
- proration/mid-cycle upgrade;
- independent API/rate limits;
- Business/Custom thresholds.

## Track F — Video Studio publishing

Prove official customer-account publishing through HookMyApp:

- one image post;
- one Reel;
- one Story;
- carousel only if required for V1;
- publish processing/status behavior;
- publishing quota;
- exact Action delta;
- customer-visible result on Instagram.

Record official limitations such as Story stickers/music/links or any upstream Meta constraints. These are capability boundaries, not HookMyApp defects unless HookMyApp claims otherwise.

## Track G — Coach own-account data acceptance

This track is mandatory and independent from Scout.

For both connected customer-like accounts where data exists, map exactly what HookMyApp can provide to Coach:

### G1. Account/profile evidence

- follower/following/media/account counters available;
- account identity/type;
- any audience/online-follower fields available through insights.

### G2. Own media inventory

- media list/history depth;
- Reel/Story/feed discrimination;
- timestamps;
- captions/IDs/permalinks/thumbnails where officially available;
- engagement counts.

### G3. Account insights

Inventory exact metrics, periods, breakdowns and retention windows.

### G4. Media/Reel/Story insights

Inventory exact metrics and history availability needed for:

- reach objective;
- interactions;
- shares;
- saves;
- posting-time historical outcomes;
- Coach personalization.

### G5. Posting-time feasibility

Determine whether HookMyApp/Meta own-account insight history provides enough timestamped outcomes / online-follower data for `TREND_COACH_PLAN.md` section 14.

If not enough:

- return/document `insufficient_account_data` for the missing dimension;
- identify a safe first-party alternative if one exists;
- do **not** use Scout/public trend data as a fake replacement for the customer's own historical outcomes.

Acceptance: we can state exactly which Coach own-account features HookMyApp enables and which official-data gaps remain.

## Track H — Reliability / reconnect / operational dignity

Prove HookMyApp behaves like a production connector provider:

- backend restart does not disconnect channels;
- no customer Instagram password/session lives on Vitreum backend;
- revoked permission becomes detectable;
- reconnect flow can start from Vitreum;
- health status exists per channel;
- delivery logs are useful;
- outbound retries/idempotency are characterized;
- Meta retry behavior is characterized;
- notifications/alerts/support surfaces are useful;
- vendor outage can be represented as connector health rather than corrupting state.

## Track I — Vendor claim verification / exhaustive surface knowledge

Reconcile:

- official docs + llms corpus;
- OpenAPI;
- complete CLI leaves;
- installed HookMyApp Skill/references/assets/scripts;
- MCP when available;
- dashboard/browser-only surfaces;
- billing;
- support;
- health/logs/notifications;
- sandbox;
- Instagram surface;
- adjacent WhatsApp/Facebook capabilities only to identify future Vitreum opportunities.

Every purchase-relevant claim receives an evidence label:

DOCUMENTED / OPENAPI / CLI_EXPOSED / SKILL_CONFIRMED / MCP_EXPOSED / DASHBOARD_OBSERVED / LIVE_PROVEN.

## Track J — Final purchase decision

Update/create `HOOKMYAPP_PURCHASE_DECISION.md` with:

- executive verdict;
- customer connection UX walkthrough;
- exact unavoidable HookMyApp branding;
- white-label/custom-domain matrix;
- security/trust posture;
- two-customer evidence;
- Admin critical-path evidence;
- Video Studio publishing evidence;
- Coach own-account evidence;
- Action meter table;
- 10-customer Scale economics;
- Scale -> Business -> Custom triggers;
- reliability/reconnect evidence;
- SLA/support/security/privacy/retention findings;
- exact unsupported capabilities;
- exact remaining risks;
- buy / buy-with-conditions / do-not-buy decision.

## Current immediate order

1. DONE — refreshed two-channel/health/billing state; no re-login needed.
2. IN PROGRESS — build the permanent HookMyApp test harness defined in `HOOKMYAPP_TEST_HARNESS_PLAN.md` by adopting the existing FastAPI UI.
3. Add safe read-only A/B health + pooled billing visibility to that harness.
4. Provision server-side REST auth and implement the Vitreum-owned onboarding redirect/callback/connection-notification path.
5. Run one controlled branded connection UX proof; do not repeat already-proven login/write/publish tests without a specific unresolved claim.
6. Resolve remaining Action semantics that materially change per-customer pricing and vendor overage/top-up behavior.
7. Check `sup_281`, `sup_282`, and `sup_283`; incorporate replies into evidence.
8. Finish reliability/reconnect proof and event-first production receiver behavior.
9. Compare CLI, REST, gateway, MCP, Agent Skill and dashboard by their vendor-documented caller/use case; record drift/gaps and choose the simplest supported production path rather than forcing one surface everywhere.
10. Finish exhaustive docs/OpenAPI/CLI/GitHub/dashboard/support discovery and permanent evidence indexing.
11. Sync final `HOOKMYAPP_PURCHASE_DECISION.md`.

## Time discipline

The evaluation is now decision-driven. Do not spend time on:

- suspended historical account recovery;
- old Mode A engineering;
- repeated login debugging;
- cosmetic browser automation problems;
- exhaustive low-value features before P0 purchase facts;
- Scout implementation while validating HookMyApp.

If a single operation blocks, classify it, capture minimal evidence, open support if necessary, and continue independent tracks.


## Final-day closeout — 2026-09-30

Execution order after the user manually validates the branded connection MVP:

1. Freeze connection UX evidence: tenant isolation, supported server-side handoff to the official onboarding URL, callback behavior, unavoidable provider traces, and the final `sup_281` answer rejecting the internal direct-start endpoint.
2. Reconcile every relevant HookMyApp operation against `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md`, OpenAPI, CLI, MCP, Agent Skill, support and existing live counter evidence.
3. Classify each operation as free vs billable and identify the minimum official request sequence that preserves the intended Vitreum behavior. Do not invent throttles, quotas, caps, polling windows or reduced feature behavior.
4. Close remaining Action/pricing unknowns through support/dashboard evidence without repeating billable Instagram mutations unless a missing decision-critical datum has no other source.
5. Build Scale/Business/top-up scenarios using actual Admin + publishing operation mixes and uneven customer usage.
6. Update `HOOKMYAPP_PURCHASE_DECISION.md` and stop discovery when all decision-critical rows have terminal evidence/status.

The next phase is economics/optimal usage, not new AI work.
