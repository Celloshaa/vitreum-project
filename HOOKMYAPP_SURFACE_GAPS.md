> Independent product/integration review: `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`
> Independent verification handoff: `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md`
> Consolidated evidence report: `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`
> Current execution delta: `HOOKMYAPP_VALIDATION_SUBPLAN.md`

# HookMyApp Surface Gaps / Acceptance Remainder

> Current live-test identity/authorization authority: `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`. The owner's explicit authorization covers owner-provided accounts, test credentials, and resources for intended development, testing, and verification; the historical three-account list is not an exclusive allowlist. Old account aliases below are historical evidence only.

Status date: 2026-10-01

This file contains only unresolved items that can materially change the decision to depend on HookMyApp. It is intentionally not a generic TODO list.


## 2026-10-01 current unresolved set

Use this list before the historical gap sections below:
1. one fresh real Instagram Allow on the latest explicit-customer + targeted-onboarding implementation;
2. confirm the resulting real channel inherits/uses the org-level destination and exact signed connection event is received;
3. confirm exact authorized profile/workspace/channel mapping on that real attempt;
4. optionally connect a second distinct real account on the latest build to re-prove current multi-user isolation;
5. exact auto-top-up unit/price remains unknown;
6. revalidate the historical 100-customer-workspace/org ceiling before production scale design;
7. decide abandoned provisional-workspace cleanup policy;
8. re-check the non-public cosmetic first-hop exception whenever provider onboarding changes;
9. compliance/DPA/subprocessor/data-residency/security evidence remains a commercial due-diligence item if required.

Older `sup_281/sup_282/sup_283 open` wording below is historical. Those tickets already produced evidence stored in `HOOKMYAPP_KNOWLEDGE/evidence/`; do not contact Support again without explicit authorization.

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

## Priority authority

Use `HOOKMYAPP_PURCHASE_DECISION_PLAN.md` for execution order. The gap list below is evidence detail. Current purchase blockers are grouped there as: Vitreum UX/white-labeling, second-customer isolation, critical Admin round trips, Action economics, reliability/reconnect, and commercial/security/support due diligence.

## P0 — must resolve before production dependency

### 1. Channel session durability / reconnect semantics

Resolved write-path evidence:
- fresh controlled DM reply succeeded and cost +1 Action;
- fresh-thread mark-seen succeeded and cost 0 Actions.

Remaining reliability gap:
- Customer B became `metaConnected=false` with `AUTH_REQUIRED / Session expired` within minutes of successful official OAuth while Customer A and CLI auth stayed healthy;
- reconnect restored B in place and used 0 Actions;
- both channels are healthy now;
- support ticket `sup_283` is open for root cause, supported reconnect semantics, and health-event guidance.

Acceptance: understand whether this was expected Meta revocation/token behavior or a HookMyApp defect, and define the production reconnect UX.

### 2. Production webhook permanence / retry semantics

Already LIVE_PROVEN:
- real inbound DM and comment webhooks arrived;
- controlled receiver verified `X-HookMyApp-Signature-256`;
- HookMyApp delivery logs show delivered responses;
- receiver restart was followed by additional verified deliveries without reconnecting Instagram.

Remaining:
- finalize permanent Vitreum webhook endpoint/configuration rather than temporary `channels listen`;
- characterize duplicate/retry/idempotency behavior under deliberate receiver failure.

### 3. Delete-comment failure / remaining representative operations

Already LIVE_PROVEN on controlled interactions:
- outbound DM reply;
- public comment reply;
- private comment reply;
- hide/unhide;
- mark-seen.

Open issue:
- delete comment returned Meta `META_REJECTED` and used 0 Actions; support ticket `sup_282` is open.

Remaining representative operations are lower-priority: optional reaction/typing and carousel publish if V1 requires them.

## P1 — required capability proofs for our product

- Public comment reply: CLI_EXPOSED, not live-proven.
- Private comment reply: CLI_EXPOSED, not live-proven.
- Hide/unhide comment: CLI_EXPOSED, not live-proven.
- Own-post publishing: image, Reel/video, Story, carousel: CLI_EXPOSED, not live-proven.
- Tagged-media read: CLI_EXPOSED, not yet cleanly live-proven in this run.
- Media-specific insights: CLI_EXPOSED, not yet cleanly live-proven in this run.
- Mention reply: CLI_EXPOSED, needs controlled mention event.
- Permanent webhook URL + verification handshake: CLI_EXPOSED, not live-proven.
- HMAC verification against a real delivery: documented/exposed, not live-proven.
- Restart/recovery: verify a receiver restart does not lose or duplicate an event; characterize Meta retry `on` vs `off` for our ack strategy.


## P0 UX / branding — purchase decision blocker

### Customer-facing onboarding is not currently proven white-label

Live evidence on 2026-09-29:

- The SaaS onboarding URL itself is hosted on `app.hookmyapp.com`.
- Opening that link redirects the customer into the official `instagram.com` authorization/consent flow.
- With an already logged-in Instagram account, no Instagram password is collected by HookMyApp; the user sees Instagram's own consent UI.
- Instagram's consent UI displayed the provider/app name `HookMyApp v4-IG` and requested profile/media, comments, messages, content-publishing, and insights permissions.
- When no custom redirect is configured, successful connection returns to a HookMyApp-hosted page saying `Connected successfully. You can close this window.`
- Official docs/OpenAPI expose `successRedirectUrl` and `failureRedirectUrl`; therefore the final HookMyApp success/failure page is optional and can be replaced by a redirect back to our product.
- The current public onboarding-link API schema and CLI expose no custom-domain, logo, theme, branding, iframe, or white-label fields. No public documentation was found for replacing `app.hookmyapp.com` or the Meta-visible `HookMyApp v4-IG` app identity with our own brand.

Target UX to validate before purchase:

`Our product -> Connect Instagram -> controlled popup/new window -> HookMyApp handoff -> official Instagram consent -> successRedirectUrl on our domain -> popup closes / parent UI becomes Connected`.

This can hide the generic HookMyApp completion screen and keep the interaction product-shaped, but it is **not full white-label** while the browser handoff and Meta consent still identify HookMyApp.

Purchase-decision questions still requiring vendor confirmation:

1. Is a custom onboarding domain/CNAME available on Scale, Business, or Custom?
2. Can the customer-facing connect page use our logo/name/colors?
3. Can the Meta/Instagram consent app identity be branded to our product, or is `HookMyApp v4-IG` fixed for shared SaaS onboarding?
4. Is there an officially supported popup/embedded SDK pattern, or should SaaS products simply `window.open()` the onboarding URL and use `successRedirectUrl`/`failureRedirectUrl`?
5. Are any white-label capabilities restricted to Custom/enterprise pricing?

Acceptance for our product: the user should start from our UI, complete only official Meta/Instagram authorization steps, and return directly to our UI without an avoidable HookMyApp completion page. Any unavoidable HookMyApp branding must be explicit in the purchase decision.

## Commercial / multi-tenant questions

- Verify in live billing that one organization subscription/quota is pooled as expected across customer workspaces/channels.
- Measure exact action increments for send, public reply, private reply, publish, moderation/read operations.
- Confirm whether hide/delete/mark-seen consume billable actions; do not infer from the marketing definition alone.

## Non-blockers / things not to waste time on

- `account_1` suspension/recovery is unrelated to HookMyApp viability. Keep it out of the acceptance path.
- `account_2` does not need to be forced into the test if another healthy account is already connected.
- The earlier HTTP 429 came from a temporary/fresh Chrome profile login context and is not evidence that HookMyApp or the whole machine IP is blocked.
- Do not build a customer-owned Meta Developer App merely to replace a working HookMyApp onboarding path unless a concrete HookMyApp product gap forces that decision.
- Do not use public trend crawling as a criterion for HookMyApp customer-account transport; it is outside the official transport surface.

## Current decision state

HookMyApp is no longer `BLOCKED` at OAuth/onboarding. It is **VIABLE WITH OPEN WRITE/WEBHOOK ACCEPTANCE GAPS**.

Proven now:

- SaaS customer onboarding.
- Official Instagram OAuth and permission grant.
- Customer-scoped channel creation.
- Enabled forwarding.
- Profile/quota reads.
- Own media reads.
- DM thread reads.
- Account insights.

Do not call it production-accepted until the P0 items above are closed.

## 2026-09-30 live closure update

Closed as LIVE_PROVEN: two-customer channels, tenant-separated reads, controlled inbound DM, HMAC-verified webhook delivery, outbound DM reply, controlled inbound comment, public comment reply, private comment reply, hide/unhide moderation, fresh-thread mark-seen, image publish, Reel publish, Story publish on an eligible account, and receiver restart without OAuth/channel loss.

Still material:
- exact auto-top-up unit/price from `sup_281` follow-up;
- DPA/subprocessors/hosting or residency/security-attestation/retention-control answers from `sup_281` follow-up;
- independently verifiable Meta Business Partner designation/link;
- final choice of accepted provider-visible consent UX versus another provider if complete white-label is mandatory;
- final Coach own-account data sufficiency statement and production retention strategy.


## 2026-09-30 support closures and surface-quality findings

SUPPORT_CONFIRMED:

- `sup_281`: no CNAME/custom domain, no custom onboarding branding, and no dedicated/BYO Vitreum Meta app identity on any current plan. Intended integration is onboarding URL + success/failure redirects; `connectedNotificationUrl` is the signed server-side completion signal. No JS SDK/special popup mode.
- `sup_281`: Scale is $24/month ($240/year), 15,000 pooled Actions; unlimited channels; current customer-workspace cap is 100/org; default quota exhaustion is hard-stop; auto top-up and auto-upgrade are supported with a card; upgrades are immediate/prorated; no one-off manual overage purchase; no SLA.
- `sup_281`: support cited 600 requests/minute per connection, with Meta account/endpoint limits remaining separate.
- `sup_282`: comment delete succeeded on the first request. The observed later rejection was a duplicate invocation after the target was already deleted.
- `sup_283`: Meta invalidated Customer B's Instagram session; reconnect restored it. HookMyApp acknowledged the CLI's `run hookmyapp login` diagnostic was wrong for this case and said it is being fixed.

Current cross-surface drift worth tracking:

- Installed CLI 0.14.27 has no top-level `status` subcommand, while the vendor Agent Skill instructs agents to use `status`.
- Current indexed MCP inventory contains 63 tools, while current Skill prose says 59.
- OpenAPI documents the production control plane; vendor prose/Skill also documents gateway operations that are not one-to-one OpenAPI operations.

Runtime surface conclusion is documented in `HOOKMYAPP_KNOWLEDGE/indexes/RUNTIME_SURFACE_MATRIX.md`. Do not treat CLI, MCP, REST, gateway, Skill and dashboard as interchangeable or force one surface everywhere.

