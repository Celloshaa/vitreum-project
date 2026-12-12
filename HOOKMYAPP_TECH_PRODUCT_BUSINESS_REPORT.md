# HookMyApp Technical + Product + Business Report for Vitreum

Status: working evidence report, not an immutable specification  
Updated: 2026-10-01  
Audience: engineering, product owner/manager, business/finance, future agents  
Primary purpose: explain what we think we learned, how we tested it, how the current Vitreum integration is implemented, what failed along the way, what appears reliable, what is still uncertain, and how HookMyApp cost maps to Vitreum customers.

> Important: treat this document as a **reconstructable evidence trail**, not as doctrine. Re-check vendor behavior when a current result conflicts with this report, when HookMyApp changes version/API/docs, or before making an irreversible commercial commitment.

## 0. Read this first

For a new agent starting from zero, use this read order:

1. `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md` — neutral product-fit/OAuth/white-label review frame and coverage map.
2. `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md` — current live-test identity authority; only the accounts listed there are usable for new tests.
3. `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md` — independent re-verification mission; it intentionally does not preselect an outcome.
4. `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md` — this report: end-to-end findings, experiment history, uncertainty, cost model.
5. `HOOKMYAPP_KNOWLEDGE/notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md` — current code/implementation description and QA evidence, not proof of optimality.
6. `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md` — billing/action ledger.
7. `HOOKMYAPP_CAPABILITY_MAP.md` — provider capability map.
8. `HOOKMYAPP_SURFACE_GAPS.md` — known CLI/API/MCP/docs differences and gaps.
9. `HOOKMYAPP_KNOWLEDGE/sources/**` — local snapshots of official docs/OpenAPI/CLI/Agent Skill/GitHub.
10. `HOOKMYAPP_KNOWLEDGE/evidence/**` — historical support/live evidence.

Do not assume an older conclusion is still current merely because it exists in a handoff. Several connection-flow decisions changed after live failures exposed wrong assumptions.

## 1. Evidence language used in this report

Use these labels when repeating a conclusion:

- **DOCUMENTED** — stated by current official HookMyApp docs / official Agent Skill.
- **OPENAPI** — exposed in the current official OpenAPI snapshot.
- **CLI_CONFIRMED** — behavior or payload confirmed in official CLI source/tests.
- **MCP_CONFIRMED** — exposed by official HookMyApp MCP.
- **GITHUB_CONFIRMED** — confirmed by official source/tests outside CLI.
- **LIVE_PROVEN** — executed against real connected Instagram test accounts.
- **CONTROLLED_QA** — verified against our runtime with controlled/mock signed events or browser automation, but not necessarily a real Instagram Allow step.
- **HISTORICAL_SUPPORT** — confirmed by older vendor support evidence already stored locally. Do not contact support again unless the product owner explicitly changes the instruction.
- **WORKING_HYPOTHESIS** — current interpretation that still deserves re-checking.
- **OPEN** — unresolved or insufficiently evidenced.

A finding can move backward. Example: an implementation can be technically working in one test and still be rejected as the product architecture when later evidence shows it is the wrong HookMyApp flow for SaaS customers.

---

# Part I — Product model

### Discovery coverage snapshot

The local knowledge base was built to avoid repeatedly rediscovering HookMyApp from the web. Snapshot counts from the completed discovery pass:
- official docs inventory: 218 unique URLs;
- OpenAPI: 49 operations;
- installed CLI: 147 command nodes / 113 leaf commands;
- installed vendor Agent Skill surface: 50 files;
- current MCP index: 63 tools;
- official public GitHub org snapshots: 6 repositories (`agent-skills`, `webhook-starter-kit`, `cli`, `openclaw-plugin`, `hermes-agent-plugin`, `templates`);
- CLI package/version investigated: `@gethookmyapp/cli` 0.14.27.

These counts are a snapshot, not an invariant. If HookMyApp updates docs/CLI/MCP, refresh the relevant index instead of assuming the counts stay fixed.

Known cross-surface drift observed during discovery:
- the Agent Skill/tool-count wording and the indexed MCP tool count were not always identical;
- some Skill/CLI command wording drifted between versions;
- some useful operational functionality exists in MCP/CLI but not the public OpenAPI;
- therefore use the surface crosswalk instead of assuming Docs = OpenAPI = CLI = MCP.

## 2. What Vitreum is relative to HookMyApp

Current product interpretation:

- Vitreum is the SaaS.
- A Vitreum Customer is the business/creator/store/page owner who directly connects their Instagram Professional account.
- A follower/commenter/DM sender is an audience/contact, not a Vitreum customer.
- HookMyApp is infrastructure/provider, not the product domain.
- Scout/public-trend infrastructure is separate from customer Instagram transport.

For the current Admin product, HookMyApp is being evaluated as the official first-party transport for:
- customer connection/OAuth lifecycle;
- DMs and conversation history;
- comments and moderation;
- public/private replies;
- profile/media reads;
- account/media insights;
- publishing;
- webhook delivery;
- connection health/reconnect.

Vitreum still owns:
- product user identity;
- tenant/user isolation;
- UI/UX;
- automation rules;
- future knowledge/AI layer;
- audit/dedupe/idempotency;
- per-customer usage accounting;
- business pricing/limits;
- human handoff/approval;
- product-level error handling.

## 3. Current identity model

Current intended product behavior is:

`Connect Instagram = Sign up / Sign in to Vitreum`

Conceptually:

```text
Instagram Professional account
        <- stable account identity ->
Vitreum user
        <- provider mapping ->
HookMyApp customer workspace
        <- exact transport ->
Instagram channel
```

A fresh browser must never inherit another customer's profile simply because HookMyApp already contains a connected channel.

Current implementation attempts to enforce:
- provisional Vitreum browser/session state before successful connection;
- explicit HookMyApp customer workspace per Vitreum customer;
- targeted onboarding link to that workspace;
- exact signed `channel.connected` event as server-side confirmation;
- exact `workspaceId + channelPublicId` mapping;
- stable Instagram/Meta resource identity used to reconcile returning users;
- exact saved workspace/channel for every subsequent read/write.

This model is **current**, but the final real fresh Instagram Allow acceptance on the latest rebuilt flow is still pending.

### 2026-10-01 clean baseline before the next human acceptance

After QA cleanup, the provider/product test baseline was intentionally returned to:
- HookMyApp customer workspaces: 0;
- active onboarding links: 0;
- connected customer channels: 0;
- live Vitreum product tenant/user/workspace/attempt files: 0;
- backend organization credential and organization webhook configuration preserved;
- QA traces/state archived locally instead of being treated as live customer state.

This matters because the next real Connect test should not be contaminated by a previous penguin/test account or stale workspace.

---

# Part II — What we discovered and how the implementation evolved

## 4. The connection-flow lesson: several plausible paths are not interchangeable

HookMyApp exposes more than one connection surface. That caused real confusion during implementation.

### 4.1 Own/team channel flow

Official CLI exposes commands such as:
- `hookmyapp channels connect instagram`
- internal/API behavior around `POST /instagram/oauth/start`

We confirmed the CLI can obtain an OAuth redirect URL and open/print it.

What we initially inferred:
- perhaps this could be the cleanest white-label bridge for Vitreum customers.

What we later found:
- HookMyApp's own Agent Skill distinguishes **own/team channel connection** from **SaaS end-customer onboarding**.
- Those flows are described as distinct and should not be treated as interchangeable.

Result:
- the CLI own/team connect path remains useful for operator/dev accounts;
- it should not define the normal Vitreum end-customer signup architecture.

Evidence:
- official Agent Skill;
- CLI source/tests;
- local source snapshots under `HOOKMYAPP_KNOWLEDGE/sources/github/`.

### 4.2 SaaS customer flow

The current preferred provider semantics are:

1. create/select a HookMyApp **customer workspace**;
2. create a **targeted onboarding link** for that workspace;
3. let the customer complete Instagram/Meta authorization;
4. consume signed connection result;
5. bind the exact resulting workspace/channel to the Vitreum user.

This ordering is consistent with:
- SaaS docs;
- Agent Skill guidance;
- CLI `customers onboarding-links create` semantics;
- our earlier successful targeted customer tests.

### 4.3 Untargeted auto-create experiment

At one point we changed the design to:
- create an onboarding link with no `targetWorkspaceId`;
- let HookMyApp create a customer workspace after successful OAuth.

Why:
- this seemed elegant for `Connect Instagram = signup`;
- it avoids provisional provider infrastructure before we know the account.

What happened:
- one real attempt reached Instagram authorization but ended with HookMyApp `service_error`;
- no Vitreum user/customer mapping was completed;
- this did not prove untargeted links are generally broken, but it gave us insufficient confidence in using that path as our default.

Interpretation:
- **do not claim the auto-create path is impossible**;
- our observed attempt failed;
- the explicit pre-create + targeted onboarding sequence has stronger evidence from both official CLI semantics and prior live success.

Current direction:
- explicit provisional HookMyApp customer workspace first;
- targeted onboarding link second.

### 4.4 Shared/single-workspace experiment — rejected

A major implementation error was temporarily using one active HookMyApp customer workspace for the PoC and binding browser sessions into it.

Observed problem:
- fresh devices could end up seeing the already-connected legacy test account;
- the provider could report the account already connected in another workspace when duplicate test workspaces existed;
- browser/session identity and Instagram account identity became conflated.

We also found the PoC had accumulated multiple temporary customer workspaces from repeated browser sessions.

What we learned:
- a workspace is not a browser session;
- a connected HookMyApp channel is not automatically the identity of a fresh Vitreum session;
- "first connected Instagram channel" is never a safe ownership rule.

Current invariant:
- reads/writes after authentication must resolve through the exact Vitreum user's persisted mapping;
- no workspace scanning/adoption for fresh browsers.

### 4.5 CLI callback experiment

We tried a flow based on:
- `POST /instagram/oauth/start {"flow":"cli"}`;
- Instagram;
- HookMyApp `/cli/callback/instagram`;
- callback auto-close.

Why:
- the HookMyApp CLI callback appeared to be small and auto-closing, potentially reducing provider UI.

What we observed:
- it could still surface the HookMyApp callback URL;
- when account/workspace state was wrong, it produced "already connected in another workspace";
- more importantly, it belongs to the own/team CLI connection model, not the canonical SaaS customer onboarding model.

Result:
- this experiment was useful for understanding provider internals;
- it is not the current customer-runtime architecture.

### 4.6 Initial HookMyApp onboarding page and white-label investigation

Official customer onboarding normally exposes:

`https://app.hookmyapp.com/connect/<token>`

We investigated whether that first visible provider page is only a relay.

Production frontend behavior inspected at the time showed the page performing approximately:

`GET /org/connect/<token>/start -> { redirectUrl } -> navigate to Instagram/Meta`

That suggested Vitreum could reproduce only the first hop server-side.

This is **not a public/stable contract** in the same sense as the documented onboarding-link API.

Product-owner requirement:
- keep the first visible HookMyApp relay hidden if possible.

Current implementation therefore contains an explicitly isolated **cosmetic exception**:
- customer/workspace/onboarding/finalization semantics stay on the SaaS model;
- Vitreum calls the observed first-hop start endpoint server-side;
- it validates that the returned external destination is Instagram/Meta;
- it redirects the branded Vitreum popup directly there;
- it does not proxy provider callback/finalize/account-selection logic.

Important uncertainty:
- because this first-hop endpoint is non-public, it must be treated as replaceable;
- if HookMyApp changes it, customer onboarding should fail closed in Vitreum rather than silently falling back to an unexpected page;
- a future agent should re-check this exception if connection behavior changes.

### 4.7 Earlier `service_error` and why we rebuilt again

We previously saw a real `service_error` while trying a different onboarding arrangement.

We initially suspected the cosmetic relay itself.

Further review found other differences in our integration that were more important:
- using untargeted workspace auto-create rather than explicit customer creation;
- mixing message-destination fields directly into onboarding-link creation;
- conflating provider connection state with product identity.

The latest rebuild therefore changed the **standard parts** first:
- explicit customer creation;
- targeted link;
- minimal onboarding semantics aligned with CLI;
- organization-level default webhook destination;
- attempt-specific connection notification;
- structured trace.

We cannot yet claim which earlier difference caused that `service_error`. The current flow still needs one human fresh Allow acceptance.

---

# Part III — Current implementation, with evidence and caveats

## 5. Provisional customer creation

Current implementation pre-creates the provider-side customer workspace using the documented organization customer endpoint.

Why:
- aligns with SaaS docs/CLI ordering;
- gives Vitreum a deterministic `workspaceId` before OAuth;
- allows retry to reuse the same provisional workspace;
- prevents cross-customer placement.

On cancel/failure:
- onboarding link is revoked;
- provisional workspace can remain temporarily and be reused by the same local signup session;
- QA-only empty workspaces were removed operationally with official MCP `delete_workspace`;
- runtime does not currently depend on MCP merely to delete a provisional workspace inline.

Potential future improvement:
- decide a provider-supported garbage-collection policy for abandoned provisional workspaces after observing realistic signup-abandonment rates.

## 6. Targeted onboarding link

Current link semantics intentionally include:
- `channelType=instagram`;
- `label`;
- `targetWorkspaceId`;
- `externalId`;
- `connectedNotificationUrl`;
- `successRedirectUrl`;
- `failureRedirectUrl`.

Current implementation intentionally does **not** put message-destination configuration into each link.

Why:
- CLI's customer onboarding path primarily uses `label + channelType + targetWorkspaceId`;
- OpenAPI documents result/callback fields;
- HookMyApp's SaaS guidance describes message destination as organization/channel configuration, not something Vitreum needs to re-send on every login.

## 7. Organization-level inbound webhook

Current message destination:

`https://insta-test.7x0.ir/api/admin/instagram/webhook/org`

It is configured with official `set_org_destination`.

Observed verification:
- public verification GET with `User-Agent: HookMyApp-Webhook-Verifier` returned HTTP 200 and echoed the expected verify token;
- verification POST returned 2xx;
- signed public delivery QA returned HTTP 200;
- bad HMAC returned HTTP 401.

Routing strategy:
- Instagram webhook body contains account identity in `entry[].id`;
- Vitreum uses that identity to choose the candidate persisted user/workspace mapping;
- raw-body HMAC must then verify using that exact channel/workspace HMAC secret before the event is accepted.

This was controlled QA, not proof that every future Meta webhook shape will be identical. Continue to follow official Instagram webhook schemas and verify before expanding parsers.

## 8. Connection notification

`connectedNotificationUrl` is currently attempt-specific:

`/api/admin/instagram/connection-event/{tenantId}/{attemptId}`

Reason:
- a delayed failure from an old attempt must not overwrite a newer retry;
- a delayed success after explicit Cancel must not silently authenticate the user;
- event HMAC secret is specific to the exact onboarding attempt.

Controlled QA confirmed:
- stale old failure leaves current retry intact;
- success after Cancel triggers exact-channel disconnect and does not authenticate;
- normal signed success binds exact workspace/channel/profile;
- success browser callback can arrive before signed server event and Vitreum waits for server truth.

## 9. Browser UX/state machine

Current intended UX:
- fresh user sees one Connect CTA;
- no provider profile leak before successful connection;
- Connect opens a branded Vitreum holding window;
- authorization proceeds on official Instagram/Meta;
- Vitreum parent reconciles on focus/pageshow/visibility/cross-tab signal;
- browser success is not treated as product ownership proof;
- signed server event is authoritative;
- "Finishing connection" is allowed while waiting for server confirmation;
- closing the auth tab does not automatically cancel the server attempt;
- Cancel is explicit.

Responsive QA:
- mobile 390x844 and desktop checked;
- no horizontal overflow;
- one visible primary Connect CTA while disconnected;
- Vitreum V mark remains visible;
- no console error in verified cases.

Remaining human acceptance:
- a real fresh Instagram Allow on the latest rebuilt standard flow.

## 10. Session policy

Current browser cookie:
- HttpOnly;
- Secure;
- SameSite=Lax;
- long persistent max-age, refreshed by normal product activity.

Interpretation:
- this is product session persistence;
- it does not override HookMyApp/Meta auth state;
- if provider connection becomes invalid, Vitreum must show reconnect/health state even if local cookie remains present.

Disconnect UX is currently treated as logout/disconnect:
- disconnect exact channel;
- mark product user disconnected;
- unauthenticate current product session;
- return to Connect.

Whether future product needs "logout without disconnecting Instagram" should be a separate product decision, not inferred from the current MVP behavior.

---

# Part IV — Capability findings for Admin / Coach / Studio

## 11. Live-proven Admin transport

Historical live evidence includes:
- two distinct customer workspaces/accounts;
- tenant-scoped profile reads;
- media reads;
- account/media insights;
- inbound DM;
- inbound comment;
- raw-body HMAC verification;
- outbound DM reply;
- public comment reply;
- private comment reply;
- hide comment;
- unhide comment;
- mark seen;
- image publish;
- Reel publish;
- Story publish on an eligible Business account;
- carousel publish on an eligible account;
- receiver restart without disconnecting customer channels;
- reconnect restoring channel state.

These proofs were produced across earlier PoC generations. They remain capability evidence, but do not substitute for the pending latest signup-flow acceptance.

## 12. Important Instagram/Meta constraints observed or documented

Do not assume HookMyApp can do arbitrary consumer-instagram automation.

Current known constraints include:
- no arbitrary cold DM by username; messaging must use an eligible interaction/context/IGSID;
- private reply to comments is subject to Meta window/one-per-comment limits;
- Story publishing has account eligibility restrictions;
- no follow/unfollow surface in current official provider map;
- no like/unlike surface;
- no Explore/search/trend crawling surface;
- public trend discovery is therefore not replaced by HookMyApp customer transport;
- some features/limits are Meta-side and should be re-checked before hardcoding product ceilings.

## 13. Coach relevance

HookMyApp appears useful for first-party customer evidence:
- profile;
- own media;
- account insights;
- media/Reel/Story performance metrics;
- publishing outcomes.

It is not the current solution for broad public trend discovery. Scout remains a separate concern.

## 14. Studio relevance

Historical live proof indicates final publishing works for:
- image;
- Reel/video;
- Story where account eligible;
- carousel.

Publishing preparation such as drafts/uploads/container creation did not appear to consume extra Actions before the final publish in observed/documented behavior.

---

# Part V — Runtime surfaces: what each HookMyApp surface seems best for

## 15. REST/API

Preferred for shipped Vitreum backend control-plane operations:
- organization/customer workspace management;
- onboarding-link creation;
- status/control-plane APIs exposed publicly;
- billing/eligibility where available;
- deterministic server-side provisioning.

## 16. Gateway

Preferred for product runtime Instagram operations once a channel is connected:
- reads;
- messages;
- comments;
- insights;
- publishing;
- Meta-compatible resource operations.

Do not turn CLI subprocesses into the normal customer runtime if a stable API/Gateway route exists.

## 17. Webhooks

Preferred inbound model:
- event-driven;
- signed;
- public route outside product session-auth middleware;
- verify raw body before processing.

Polling should be diagnostic/reconciliation, not the primary DM/comment transport when HookMyApp already forwards events.

## 18. CLI

Useful for:
- human/operator diagnostics;
- health;
- billing status;
- dev connection testing;
- source-of-truth examples for provider payload semantics;
- logs;
- channel operations;
- exploratory/admin work.

Not preferred as Vitreum's normal customer runtime.

## 19. MCP

Useful for:
- agent/operator administration;
- org destination management;
- workspace cleanup/deprecation;
- health/log/support/ops tooling;
- structured agent access.

Not required as a customer-facing runtime dependency.

## 20. Agent Skill

Very useful as integration doctrine:
- SaaS vs own/team distinction;
- billing behavior;
- retry guidance;
- webhook handling;
- development advice.

Treat it as official guidance, but still reconcile with OpenAPI/source when exact payload behavior matters.

### Operational surface details learned during discovery

- Operational MCP is hosted by HookMyApp at `https://api.hookmyapp.com/mcp`; a docs/read-only MCP surface is exposed at `https://docs.hookmyapp.com/mcp` in the indexed material.
- Vitreum does not need to run a HookMyApp MCP server locally for customer runtime.
- `channels listen` is an official CLI development/self-hosted bridge using a Cloudflare tunnel to localhost. It is useful for local testing, but a centralized SaaS backend can use one normal public HTTPS destination instead of one CLI tunnel per customer.
- Earlier resource observation for the dev tunnel was roughly Node ~166 MB RSS plus cloudflared ~38 MB RSS. Treat that as one environment observation, not a universal sizing guarantee.
- `HOOKMYAPP_APP_URL` found in CLI source is an environment selector for HookMyApp's own local/staging/production frontend. It is not evidence of a customer custom-domain/white-label feature.
- CLI login/session credentials are not the same thing as a production organization API key. Do not repurpose CLI JWT/session material as Vitreum backend credentials.
- The gateway uses per-channel access credentials; keep them server-side and scope every call to the exact persisted user/workspace/channel mapping.
- `hookmyapp agent setup` / MCP installation are operator conveniences, not required runtime dependencies for Vitreum.

### Surface-selection rule currently used by Vitreum

Prefer the least indirect official surface for the job:
- REST/control plane for customer/workspace/onboarding provisioning;
- signed HTTPS webhook for inbound delivery;
- Gateway/API for customer Instagram data and mutations;
- CLI/MCP for development, diagnostics, cleanup, and operator workflows;
- dashboard only where the provider intentionally requires human billing/account action.

---

# Part VI — Pricing and Actions

## 21. Current plan table

Evidence: official HookMyApp billing Agent Skill / billing docs; historical support evidence for some limits.

| Plan | Monthly | Annual | Included Actions | Nominal monthly cost per included Action if 100% utilized |
|---|---:|---:|---:|---:|
| Trial | $0 for 7 days | — | 100,000 during trial | n/a |
| Build | $1 | $10/year | 200/month | $0.005000 |
| Scale | $24 | $240/year | 15,000/month | $0.001600 |
| Business | $97 | $970/year | 100,000/month | $0.000970 |
| Above Business | quote | quote | custom | unknown |

Annual-plan monthly-equivalent nominal cost:
- Build: about $0.833/month equivalent -> about $0.004167 per included Action at full utilization.
- Scale: $20/month equivalent -> about $0.001333 per included Action.
- Business: about $80.833/month equivalent -> about $0.000808 per included Action.

These are **allocation ratios**, not a per-action invoice. HookMyApp bills a pooled plan, not each action individually.

Current official billing guidance also says:
- the trial is 7 days on Business with 100,000 Actions and no card required;
- at trial end, usage bands determine the eligible Build/Scale/Business plan;
- no card/plan selection at the end of the trial can pause channels;
- paid-plan allowance resets on the provider billing cycle;
- auto top-up/auto-upgrade can avoid a pause, but exact top-up unit economics are still open for us.

## 22. Billing scope

Current evidence says:
- one subscription is organization-scoped;
- one pooled Action allowance covers workspaces/customers in that organization;
- channels are currently described as unlimited by plan docs;
- historical support evidence stated a current cap of 100 customer workspaces per organization.

The 100-customer figure should be revalidated before scale planning because it is a vendor/product constraint, not something Vitreum should hardcode permanently.

## 23. What appears to cost one Action

Strongest current evidence:

| Operation | Current interpretation | Evidence |
|---|---:|---|
| Successful outbound DM/message | +1 | DOCUMENTED + LIVE_PROVEN |
| Public comment reply | +1 | DOCUMENTED + LIVE_PROVEN |
| Private comment reply | +1 | DOCUMENTED + LIVE_PROVEN |
| Hide comment | +1 | DOCUMENTED + LIVE_PROVEN |
| Unhide comment | +1 | DOCUMENTED + LIVE_PROVEN |
| Final image publish | +1 | DOCUMENTED + LIVE_PROVEN |
| Final Reel publish | +1 | DOCUMENTED + LIVE_PROVEN |
| Final Story publish | +1 | DOCUMENTED + LIVE_PROVEN |
| Final carousel publish | +1 | LIVE_PROVEN / consistent with publish rule |

## 24. What currently appears free

| Operation | Current interpretation | Evidence |
|---|---:|---|
| Connect Instagram | 0 | DOCUMENTED / LIVE observations |
| Reconnect | 0 in observed test | LIVE_PROVEN |
| Receive DM | 0 | DOCUMENTED + LIVE_PROVEN |
| Receive comment/event | 0 | DOCUMENTED + LIVE_PROVEN |
| Profile/media reads | 0 | DOCUMENTED + LIVE_PROVEN |
| Conversation/history reads | 0 | DOCUMENTED + LIVE_PROVEN |
| Insights reads | 0 | DOCUMENTED + LIVE_PROVEN |
| Mark seen | 0 in live test | LIVE_PROVEN |
| Delete comment | documented free | DOCUMENTED + successful-delete historical evidence |
| Failed send/write | 0 where tested | DOCUMENTED + LIVE_PROVEN |
| Failed/ineligible publish | 0 where tested | LIVE_PROVEN |
| Draft/upload/container before final publish | 0 current evidence | DOCUMENTED + observed sequence |

Do not expand "free" by analogy. If a new mutation is introduced, measure it.

## 25. Delete-comment history

An earlier delete sequence looked like a failure.

Later evidence indicated:
- first delete succeeded;
- repeated delete hit an already-deleted resource and was rejected;
- no reason to count the duplicate failure as a billed Action.

Lesson:
- do not infer billing from error count alone;
- preserve request/result IDs and resource state.

## 26. Failed calls

Current docs say failed sends are free, and our tested failures did not increase Action count.

Operational implication:
- billing does not justify blindly retrying;
- permanent Meta rejections should still not be retried because they cannot succeed and create noise/risk;
- transient/provider errors should follow provider semantics.

## 27. Quota behavior

Official billing guidance:
- once allowance is exhausted, provider operations can be rejected/paused;
- top-up or upgrade is required;
- do not treat usage-limit rejection as transient.

There is a documentation inconsistency in locally captured guidance:
- one Agent Skill development note describes `429 CHANNEL_USAGE_LIMIT_EXCEEDED`;
- some `llms-full` snapshots show `403 CHANNEL_USAGE_LIMIT_EXCEEDED`.

Therefore:
- branch on the machine code `CHANNEL_USAGE_LIMIT_EXCEEDED`, not a single assumed HTTP status;
- preserve `requestId`;
- re-check current provider response before hardcoding status-specific logic.

## 28. Top-up

What we think we know:
- auto top-up exists;
- auto-upgrade exists;
- card is required for automated paid continuation;
- historical support said there is no simple one-off manual overage purchase.

Still open:
- exact top-up unit size;
- exact top-up unit price;
- whether pricing changes by plan/interval;
- whether top-up economics beat plan upgrade for Vitreum's expected distribution.

Without this, a precise marginal cost beyond the included pool cannot be calculated.

---

# Part VII — HookMyApp COGS per Vitreum customer

## 29. The most important accounting fact

HookMyApp does **not** currently give Vitreum a fixed vendor cost per user.

It gives Vitreum:
- an organization subscription fee;
- a pooled Action allowance;
- possible top-up/upgrade cost;
- a current reported workspace-count ceiling per organization.

Therefore "HookMyApp cost per user" must be an internal allocation model.

### Inactive/low-activity customer interpretation

A newly connected customer who only receives events and performs free reads may add essentially **zero immediate Action consumption** under the current evidence. That does not mean the customer is literally free:
- they occupy a customer workspace slot;
- they share the organization's fixed subscription cost;
- enough customers may force another organization if the historical 100-workspace ceiling still applies;
- their future outbound activity can consume the pooled allowance.

So there are two different concepts:
- **marginal Action cost:** can be near zero for an inactive/read-only customer;
- **allocated COGS:** some share of the organization's subscription and any overage/top-up cost.

A heavy user can therefore raise COGS for all customers by pushing the organization into a higher plan/top-up even when many other users are light.

## 30. Two useful internal allocation methods

### Method A — equal subscription allocation

For `N` active customers:

`base_cost_per_customer = plan_price / N`

Simple, but ignores heavy/light usage.

### Method B — usage-weighted allocation

For customer `i` with `A_i` billable Actions:

`allocated_cost_i = total_HookMyApp_invoice * A_i / total_billable_actions`

Better for COGS attribution when usage differs significantly.

Edge case:
- if total billable actions are zero, use equal/base allocation rather than dividing by zero.

Recommendation:
- store actual per-tenant Action attribution first;
- choose commercial customer pricing later.

## 31. Base subscription cost per customer

Monthly plan fee divided equally by active customers:

| Active customers in one org | Scale $24 | Business $97 |
|---:|---:|---:|
| 10 | $2.40/customer | $9.70/customer |
| 25 | $0.96/customer | $3.88/customer |
| 50 | $0.48/customer | $1.94/customer |
| 100 | $0.24/customer | $0.97/customer |

This table ignores top-ups and unused capacity.

## 32. Included Action budget per customer if shared equally

| Active customers | Build 200 | Scale 15,000 | Business 100,000 |
|---:|---:|---:|---:|
| 10 | 20/user/mo | 1,500/user/mo | 10,000/user/mo |
| 25 | 8/user/mo | 600/user/mo | 4,000/user/mo |
| 50 | 4/user/mo | 300/user/mo | 2,000/user/mo |
| 100 | 2/user/mo | 150/user/mo | 1,000/user/mo |

This is not a product quota recommendation. Heavy users can consume more while light users consume less.

## 33. Nominal usage-equivalent cost per user

This uses plan price / included Actions purely as a COGS-equivalent ratio at full plan utilization.

| Avg billable Actions/user/day | Actions/user/month (30d) | Scale nominal equivalent | Business nominal equivalent |
|---:|---:|---:|---:|
| 10 | 300 | $0.48 | $0.291 |
| 20 | 600 | $0.96 | $0.582 |
| 30 | 900 | $1.44 | $0.873 |
| 50 | 1,500 | $2.40 | $1.455 |
| 100 | 3,000 | $4.80 | $2.910 |

Again: this is **not** what HookMyApp invoices per customer. It is an internal way to reason about pooled capacity.

## 34. Practical plan-fit examples

| Customers | Avg Actions/customer/month | Total pooled Actions | Current simple fit before headroom/top-up |
|---:|---:|---:|---|
| 10 | 300 | 3,000 | Scale |
| 10 | 1,500 | 15,000 | Scale exactly at included limit |
| 25 | 600 | 15,000 | Scale exactly at included limit |
| 50 | 300 | 15,000 | Scale exactly at included limit |
| 50 | 1,500 | 75,000 | Business |
| 100 | 300 | 30,000 | Business |
| 100 | 1,000 | 100,000 | Business exactly at included limit |
| 100 | 1,500 | 150,000 | exceeds included Business; top-up/custom/multi-org economics must be checked |

A commercial product should keep headroom and should not deliberately run exactly at 100%.

## 35. Example: publishing contribution

If one user publishes 30 times/month:
- current evidence suggests roughly 30 billable Actions for the final publishes;
- on Scale's nominal full-utilization ratio, that is about $0.048 of pooled capacity;
- on Business, about $0.0291 of pooled capacity.

The larger COGS driver for an active Admin product is likely repeated outbound engagement/replies, not reads/insights.

## 36. What to meter per Vitreum user

Recommended internal ledger fields:

```text
vitreum_user_id
workspace_id
channel_id
operation_type
provider_request_id
result
billable_action_delta
timestamp
```

The ledger should be based on observed/provider-confirmed billing deltas, not guessed from endpoint verbs.

---

# Part VIII — Reliability, limits, operations

## 37. Rate limits

Historical support evidence reported:
- 600 requests/minute per connection;
- per-channel/account rather than one shared customer-global pool;
- examples of Meta-side publish/private-reply/conversation limits.

Treat these as revalidation inputs, not Vitreum-imposed limits.

Do not hardcode a restrictive product ceiling merely because one provider/platform limit exists. Enforce only what the active API/platform contract requires.

## 38. Meta-side permanent errors

Some Meta errors are inherently non-retryable, e.g.:
- private reply already used;
- private-reply window expired;
- unavailable/deleted participant.

HookMyApp docs expose Meta error fields/subcodes. Product runtime should branch on those where documented rather than blindly retrying.

## 39. Session invalidation / reconnect

One historical test channel was invalidated by Meta/security state.

Observed:
- HookMyApp marked it disconnected;
- reconnect restored operation.

A CLI message during that incident incorrectly implied HookMyApp CLI login had expired; vendor evidence later indicated the Instagram/Meta session was the real problem.

Lesson:
- distinguish organization/API credential health from customer Meta channel health;
- reconnect is a normal customer auth lifecycle, not necessarily a backend outage.

## 40. No SLA / maturity concern

Historical support evidence says:
- no formal SLA currently;
- support is ticket-oriented.

This is a business/vendor-risk consideration, not a capability blocker.

---

## Affiliate / reseller status (2026-10-01)

Current public evidence shows a separate HookMyApp Affiliate Program, not a reseller/white-label product tier.

- free to join;
- no HookMyApp customer subscription required to become an affiliate;
- 20% recurring commission on legitimate referred-customer payments for the lifetime of the referred subscription;
- includes base subscription, add-ons, metered usage/overages, and annual prepay, net of discounts and excluding tax/VAT;
- 90-day click attribution;
- Net-30 payouts with a $50 minimum;
- self-referrals/accounts controlled by the affiliate are prohibited;
- terms mention master affiliates/bounded recruitment override but do not publish a public override rate or qualification path.

Implication for Vitreum:
- becoming an affiliate does not lower Vitreum's own HookMyApp bill through self-referral;
- Vitreum end-customer workspaces inside Vitreum's one HookMyApp organization are not separate paying HookMyApp subscribers and therefore do not generate affiliate commission by themselves;
- affiliate status does not grant white-label/CNAME/BYO-Meta-app rights in any current public affiliate material;
- no separate public reseller/retail account tier was found in the current scan.

For current top-up mechanics and derived Scale/Business examples, see `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md`.

# Part IX — Branding / white-label findings

## 41. What Vitreum controls

Current implementation controls:
- Vitreum Connect button;
- branded holding/connect state;
- success/failure return pages;
- product session;
- post-connect dashboard;
- health/reconnect UI;
- inbound backend;
- Admin product UI.

## 42. What currently appears provider-owned

Historical evidence indicates:
- Instagram/Meta consent identifies HookMyApp's Meta app;
- no custom CNAME/domain onboarding option was found in public supported surfaces;
- no custom logo/theme/app-identity field was found in current onboarding OpenAPI;
- no dedicated/BYO Vitreum Meta app path was available in the investigated HookMyApp model.

Therefore full provider invisibility is not currently supported by evidence.

## 43. Current cosmetic workaround — under independent review

Vitreum currently hides the first visible HookMyApp relay hop using the non-public start call described earlier.

Historical support evidence in `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_281.md` says this endpoint is internal/unsupported and that the supplied onboarding URL is the supported production pattern.

Therefore the current workaround must be treated as:
- **CODE_OBSERVED / NON-PUBLIC**;
- not part of the stable provider contract based on the evidence we have;
- an explicit comparison point for the independent OAuth/white-label review.

Do not infer from this report whether it should remain or be removed. Re-check current vendor surfaces first.

---

# Part X — Experiment history / things we tried and reversed

## 44. Chronological lessons

### A. Private/mobile API PoC (Mode A)
Learned:
- broad Instagram capability is possible;
- private/mobile automation carries account/security/verification risk.

Result:
- not the preferred customer transport if HookMyApp official path remains viable;
- still potentially relevant to separate Scout/public-discovery work, not customer transport.

### B. HookMyApp viability with customer workspaces
Learned:
- official OAuth connection works;
- customer workspaces can isolate accounts;
- profile/media/insights/DM/comment transport works;
- representative writes/publishing work.

### C. Billing metering experiments
Learned:
- reads/inbound free in tested sequences;
- representative successful outbound mutations +1;
- final publishes +1;
- failed writes generally no Action;
- billing is pooled.

### D. White-label exploration
Tried:
- official onboarding link;
- CLI OAuth start/callback path;
- server-side first-hop relay;
- branded callback/holding window.

Learned:
- different provider flows are not interchangeable;
- first hop can currently be hidden technically;
- Meta consent provider app identity remains visible.

### E. Workspace proliferation
Cause:
- browser-session-driven workspace creation during PoC.

Symptoms:
- multiple test workspaces;
- account already connected in another workspace;
- wrong account/profile visible to unrelated device/session.

Lesson:
- provider workspace is customer infrastructure, not browser identity.

### F. Single-workspace consolidation
Temporarily reduced all PoC state to one workspace.

Useful:
- removed workspace ambiguity for one-user testing.

Wrong as product architecture:
- Vitreum must support many independent customers;
- one shared customer workspace is not the final SaaS tenancy model.

### G. "Instagram = Vitreum login" correction
Product decision:
- connecting Instagram is the current signup/sign-in mechanism.

Architecture consequence:
- product user mapping must be explicit and account-specific.

### H. Untargeted onboarding experiment
Goal:
- let provider create workspace after account known.

Observed:
- real `service_error` in one fresh attempt.

Conclusion:
- not enough evidence to standardize on this path;
- do not claim root cause with certainty.

### I. Standard rebuild
Current:
- pre-create customer;
- targeted onboarding;
- org-level destination;
- minimal link payload;
- signed attempt-specific result;
- structured trace;
- exact workspace/channel mapping.

Status:
- contract/controlled QA strong;
- final real fresh Instagram Allow on this exact rebuilt version still pending.

---

# Part XI — What is still open

## 45. Technical open items

1. Final real fresh Instagram Allow acceptance on the latest rebuilt flow.
2. Verify resulting real channel inherits/uses the intended org destination after successful connection.
3. Verify real signed `channel.connected` trace from this final architecture.
4. Verify profile shown after that connection is exactly the account just authorized.
5. Verify a second distinct account creates a second independent Vitreum user/workspace with no cross-leak.
6. Capture disconnect Action delta on the latest billing model if we need to classify it precisely.
7. Decide cleanup policy for abandoned provisional workspaces.
8. Re-check cosmetic first-hop exception when provider frontend/version changes.

## 46. Billing/business open items

1. Exact auto-top-up quantity and unit price.
2. Whether top-up economics differ by plan/interval.
3. Revalidate current 100 customer-workspace/org cap before commercial scaling.
4. DPA/subprocessors/data residency/security certification details if required commercially.
5. Retention/log-control options.
6. Independently re-check Meta partner designation if it matters to sales/procurement.
7. Determine whether Custom plan is cheaper than multiple orgs/top-ups at high customer/action volume.

## 47. Product open items

1. Whether Disconnect should always mean provider disconnect + logout, or whether product needs a separate "Sign out but keep Instagram connected" action.
2. What Vitreum plans/limits should be, independent of provider plan ceilings.
3. Whether customers get Action-based fair-use, operation-based limits, or usage-based pricing.
4. Whether publishing belongs in all paid tiers or higher tiers.
5. How human handoff/knowledge/AI changes outbound Action volume and therefore COGS.

---

# Part XII — Guidance for the next agent

## 48. Before doing anything

Read:
1. this report;
2. `VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md`;
3. `BILLING_ACTION_INDEX.md`;
4. the specific official snapshot/source relevant to the task.

Do not:
- assume an old handoff is more current than the canonical report;
- repeat billable live mutations merely to prove known capabilities;
- contact HookMyApp Support unless explicitly authorized;
- print secrets/tokens/cookies/HMAC values;
- reset/clean unrelated repository work;
- use the legacy single-workspace architecture;
- use own/team CLI OAuth as Vitreum's customer flow;
- infer a customer's account by scanning for "the connected channel".

## 49. If debugging a future connection failure

Use this order:

1. Read Vitreum structured trace.
2. Identify `attemptId`, `workspaceId`, provider `requestId`, and failure stage.
3. Check customer workspace exists and is the targeted workspace.
4. Check onboarding link is active and targets that exact workspace.
5. Check the cosmetic first-hop output only as a branding exception.
6. Distinguish browser callback from signed connection event.
7. Confirm signed event HMAC and exact workspace/channel.
8. Confirm channel is queryable/`metaConnected`.
9. Confirm org destination/webhook verification.
10. Check provider/Meta error code before retrying.

Do not change multiple layers at once without evidence.

## 50. If changing pricing assumptions

Re-read:
- official `references/billing.md`;
- current pricing page/snapshot;
- billing status JSON;
- `BILLING_ACTION_INDEX.md`.

Then update this report and the billing index with:
- date;
- evidence class;
- exact changed value;
- effect on per-user COGS scenarios.

## 51. Starter prompt for a new agent

```markdown
@developer

در `/root/goose-video-studio` کار HookMyApp/Vitreum را ادامه بده. اول `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md` را کامل بخوان، بعد `HOOKMYAPP_KNOWLEDGE/notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md` و `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md` را بخوان. اسناد قدیمی را تاریخچه تلقی کن مگر با این authorityها سازگار باشند.

هیچ تست billable اثبات‌شده را تکرار نکن، Support را بدون اجازه صریح تماس نگیر، secret/token/cookie/HMAC را چاپ نکن، shared-workspace یا own/team CLI OAuth را برای مشتری Vitreum برنگردان. یافته‌ها را قطعی فرض نکن؛ اگر رفتار جاری با سند تعارض داشت، با منبع رسمی و trace دوباره بررسی و سند authority را به‌روز کن.

اگر هدف ادامه acceptance است، فقط delta فعلی را انجام بده: fresh real Connect -> Allow روی flow جدید، signed event، exact workspace/channel/profile mapping، org destination، و در صورت نیاز حساب دوم برای isolation.
```

---

# References

Official HookMyApp pages to re-check when current behavior changes:
- `https://docs.hookmyapp.com/saas-mode/overview`
- `https://docs.hookmyapp.com/saas-mode/customers`
- `https://docs.hookmyapp.com/saas-mode/onboarding-links`
- `https://docs.hookmyapp.com/saas-mode/connection-events`
- `https://docs.hookmyapp.com/instagram/receive-webhooks`
- pricing snapshot source currently indexed as `https://docs.hookmyapp.com/whatsapp/faq/pricing`; the Agent Skill billing reference applies the same HookMyApp Action plans organization-wide.

Canonical local sources:
- `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt`
- `HOOKMYAPP_KNOWLEDGE/sources/openapi.yaml`
- `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/SKILL.md`
- `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/references/billing.md`
- `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/references/development-advice.md`
- `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/references/customers.md`
- `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/references/mcp.md`
- `HOOKMYAPP_KNOWLEDGE/sources/github/cli/src/commands/customers.ts`
- `HOOKMYAPP_KNOWLEDGE/sources/github/cli/src/__tests__/customers.test.ts`
- `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_281.md`
- `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_282.md`
- `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_283.md`

Current technical authority:
- `HOOKMYAPP_KNOWLEDGE/notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md`

Billing authority:
- `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md`

## Reference map for re-checking conclusions

| Topic | Local official evidence | What it supports |
|---|---|---|
| SaaS customer vs own/team channel | `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/references/customers.md:8-14` | end-customer channels belong to customer workspaces/onboarding; own/team uses channels connect |
| Create customer workspace | `.../references/customers.md:25-43` and `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt:7505-7525` | explicit customer creation with optional external ID; untargeted link may auto-create |
| Create targeted onboarding link | `.../references/customers.md:63-84` | label/channel-type/customer target semantics |
| Onboarding request/response schema | `HOOKMYAPP_KNOWLEDGE/sources/openapi.yaml:394-535` | documented link fields, redirects, notification URL, signing secret |
| Browser failure reasons | `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt:7392-7412` | customer_cancelled, permission_denied, already_connected, temporary_failure, service_error, etc. |
| Signed connection events | `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt:7414-7502` | event payload, HMAC header, signature verification, provider retry behavior |
| Org default destination | `.../references/customers.md:12-14` and `.../references/mcp.md:194-211` | new customer channels can inherit org-level destination |
| CLI payload semantics | `HOOKMYAPP_KNOWLEDGE/sources/github/cli/src/commands/customers.ts:144-225` and corresponding CLI tests | practical official implementation of customer/onboarding CLI flow |
| Billing scope/plans/actions | `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/references/billing.md:10-24` | org pooling, plan prices, what counts/free |
| Billing status/usage monitoring | `.../references/billing.md:26-48` | usage output and 80%/100% behavior |
| Trial and plan prices | `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt:9472-9495` | free operations, 7-day trial, prices, plan allowance, pause/top-up behavior |
| Historical commercial limits/white-label | `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_281.md` | older support-confirmed customer cap, top-up/branding/SLA answers; revalidate if business-critical |
| Delete/reconnect incidents | `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_282.md`, `support_sup_283.md` | historical explanation of duplicate delete and Meta session invalidation/reconnect |

The older files remain valuable historical evidence, but future agents should interpret them through this report's evidence labels and current-date notes rather than treating every old sentence as current truth.
