# HookMyApp Purchase Decision — Vitreum

Status: DECISION DRAFT — strong historical technical evidence; latest rebuilt onboarding path still awaits one fresh real Allow acceptance  
Updated: 2026-10-01

## 2026-10-01 revalidation note

The older sections below preserve the purchase-evaluation evidence from the successful two-account acceptance period. Do not read them as proof that the latest rebuilt signup implementation has completed final acceptance.

Since those tests, Vitreum's onboarding implementation went through several revisions:
- duplicate/per-browser workspace proliferation exposed a tenancy bug;
- a temporary single-workspace PoC was rejected as the product architecture;
- the own/team CLI OAuth path was rejected for SaaS end customers;
- one untargeted auto-create onboarding attempt ended in provider `service_error`;
- the current implementation was rebuilt around explicit customer creation + targeted onboarding + org-level destination + signed attempt-specific result.

The earlier capability evidence remains valuable, but the latest exact signup path still needs one real fresh Instagram `Allow` acceptance before this document should return to a stronger acceptance-ready posture.

Commercial/purchase findings should also be rechecked against:
- `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`
- `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md`
- `HOOKMYAPP_KNOWLEDGE/notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md`

No new vendor Support contact should be initiated without explicit product-owner authorization.

## 1. Executive conclusion

HookMyApp has passed the main technical viability tests required to serve as Vitreum's official Instagram transport for customer Professional accounts.

Live evidence now covers:

- SaaS customer onboarding through official Instagram authorization;
- two separate customer workspaces with two distinct Instagram accounts;
- tenant-scoped profile/media/insight reads;
- real inbound DM and comment delivery;
- signed/HMAC-verified webhook forwarding;
- outbound DM reply;
- public comment reply;
- private comment reply;
- comment hide/unhide;
- mark-seen;
- image publishing;
- Reel publishing;
- Story publishing on an eligible Business account;
- carousel publishing on an eligible account;
- Action metering for representative operations;
- pooled organization usage across customer workspaces;
- Vitreum-side webhook receiver restart without disconnecting customer channels.

For Vitreum's architecture this is enough evidence to treat HookMyApp as a serious production-provider candidate, not merely a prototype convenience.

The remaining decision risks are mainly vendor/commercial rather than core Instagram capability:

1. HookMyApp support confirmed there is no custom domain/CNAME, custom onboarding branding, or dedicated/BYO Vitreum Meta app on any current plan; the shared HookMyApp Meta app identity remains visible during consent;
2. HookMyApp offers no SLA today; support is ticket-based;
3. a transient session-expiry incident occurred on one test channel, but support traced it to Meta invalidating that account's session and confirmed reconnect via a new onboarding link is the intended production recovery;
4. the earlier comment-delete rejection is closed: support confirmed the first delete succeeded and the later request was a duplicate against an already-deleted comment;
5. HookMyApp advertises Meta Business Partner status, but an independently verifiable public Meta listing has not yet been supplied;
6. auto top-up/auto-upgrade behavior and upgrade proration are confirmed, but exact top-up unit/price is still not answered;
7. DPA/subprocessor/security-attestation/retention-control follow-ups are still awaiting a vendor reply.

### Historical purchase posture from the prior acceptance round

The earlier evidence supported treating HookMyApp as technically promising/suitable enough to continue toward purchase, provided Vitreum accepted the visible HookMyApp identity during Meta consent and the remaining vendor/commercial questions were acceptable.

That posture should now be read as **conditional**, because the exact latest rebuilt signup/orchestration path still needs one fresh real Allow acceptance.

For an initial cohort of up to ten customers, Scale at $24/month remains economically plausible when pooled billable usage stays comfortably below 15,000 Actions/month, but this is a scenario estimate rather than a recommendation. Use the current COGS tables in `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md` and account for headroom/top-up uncertainty.

Do not make a purchase decision solely from the historical body of this file.

---

## 2. Scope — what HookMyApp is and is not responsible for

### HookMyApp customer transport

HookMyApp is evaluated as the official transport for each customer's own Instagram Professional account.

It is responsible for:

- OAuth/connection lifecycle;
- DMs/comments/mentions transport;
- own-account reads;
- own-account insights;
- moderation writes;
- customer-account publishing;
- webhook forwarding;
- provider-side health/token lifecycle.

### Vitreum remains responsible for

- tenant identity;
- AI/RAG/knowledge graph;
- response policy/approval;
- human escalation;
- queues/dedupe/audit;
- customer-facing UX;
- usage analytics per Vitreum tenant;
- product-level health/reconnect UX.

### Scout is separate

Scout is **not** one of the HookMyApp customer accounts and is not a substitute for customer own-account data.

Scout remains a dedicated disposable/private-API discovery account for public Instagram trend acquisition. HookMyApp covers first-party customer-account evidence for Coach personalization.

---

## 3. Customer connection / UX verdict

### Live flow observed

```text
Vitreum/customer launch
  -> HookMyApp SaaS onboarding link
  -> official instagram.com authorization/consent
  -> connected Instagram channel
  -> HookMyApp completion page when no custom redirect is configured
```

Two real controlled accounts completed this model and now exist under separate HookMyApp customer workspaces.

### What is professional about the flow

- customer does not create a Meta Developer App;
- customer does not provide App ID/App Secret;
- Vitreum does not need the customer's Instagram password;
- password/code challenge, when needed, occurs on official Instagram UI;
- consent is explicit and official;
- connected channel persists server-side;
- Vitreum can receive connection notification and verify channel state through backend APIs.

This is the same broad UX pattern used by established Instagram automation products: product CTA -> popup/window -> official Instagram/Meta permissions -> return to product.

ManyChat's current documentation similarly presents a Connect button that opens an Instagram/Meta permission flow and returns the user to ManyChat. HookMyApp therefore follows a conventional connector interaction model.

### White-label reality

Live Meta consent showed:

`HookMyApp v4-IG`

The onboarding URL is hosted on:

`app.hookmyapp.com`

Public HookMyApp OpenAPI supports:

- `successRedirectUrl`;
- `failureRedirectUrl`;
- `connectedNotificationUrl`;
- customer/workspace targeting and correlation.

Public schema does **not** expose:

- custom domain/CNAME;
- logo override;
- product-name override;
- theme/colors;
- white-label flag;
- iframe/embed control;
- Meta app identity replacement.

### Maximum Vitreum branding available now

Vitreum can own:

- Integrations UI;
- Connect button;
- popup shell;
- loading state;
- callback pages;
- success/failure messaging;
- automatic popup close;
- Connected state;
- reconnect UX;
- health/status UX.

The generic HookMyApp `Connected successfully` page can be avoided with `successRedirectUrl`.

See `VITREUM_HOOKMYAPP_CONNECTION_UX.md` for implementation detail.

### White-label decision

Current functionality supports **professional first-party wrapping**, not complete provider invisibility.

HookMyApp support confirmed this is not a hidden higher-plan feature: no custom onboarding domain/CNAME, branding controls, or dedicated/BYO Vitreum Meta app exists on any current plan. Support says the intended SaaS pattern is to open the onboarding URL as a full page or new tab, then return via `successRedirectUrl` / `failureRedirectUrl`; `connectedNotificationUrl` supplies the signed server-side completion signal. There is no HookMyApp JS SDK or special popup mode.

Therefore, if Vitreum requires complete provider invisibility, the current HookMyApp product does not meet that requirement.

The supported vendor contract still uses HookMyApp onboarding, but the current maximum-branding PoC deliberately uses the experimentally proven internal start relay: Vitreum backend resolves the provider authorization URL and sends the browser directly to Instagram. This removes the initial HookMyApp onboarding page; the HookMyApp OAuth callback and Meta app identity remain.

---

## 4. Two-customer / multi-tenant evidence

LIVE_PROVEN:

- Customer A: one enabled Instagram `instagram_login` channel.
- Customer B: one enabled Instagram `instagram_login` channel.
- Connected profiles are distinct.
- Profile/media/insight reads work independently in each workspace.
- Customer A reads do not silently switch to B and vice versa.
- Both customers share the same organization subscription/quota.

Billing proof:

- organization total observed: 11 Actions at the time of the pooling test;
- Customer A workspace breakdown: 9;
- Customer B workspace breakdown: 2;
- both workspaces reported the same organization quota of 100,000 Actions.

This demonstrates organization-level pooling with workspace/channel-level usage visibility.

Current HookMyApp docs state every plan includes unlimited channels and the whole team.

### Implication for Vitreum

Ten customers do not require ten HookMyApp subscriptions under the currently documented SaaS model. Vitreum should create one customer workspace per Vitreum tenant and retain an explicit tenant -> HookMyApp workspace -> channel mapping.

---

## 5. Admin capability acceptance

| Capability | Evidence | Result |
| --- | --- | --- |
| Inbound DM | controlled B -> A live event | LIVE_PROVEN |
| Signed webhook | raw-body HMAC validation | LIVE_PROVEN |
| DM conversation/history read | live channel | LIVE_PROVEN |
| Outbound DM reply | controlled thread | LIVE_PROVEN |
| Mark seen | fresh controlled thread | LIVE_PROVEN |
| Inbound comment | controlled comment + webhook | LIVE_PROVEN |
| Public comment reply | controlled comment | LIVE_PROVEN |
| Private comment reply | controlled comment | LIVE_PROVEN |
| Hide comment | controlled comment | LIVE_PROVEN |
| Unhide comment | controlled comment | LIVE_PROVEN |
| Delete comment | first controlled delete succeeded; later duplicate delete hit missing-target rejection | LIVE_PROVEN / SUPPORT_CONFIRMED |
| Mentions | API/CLI exposed | not required to re-prove core viability; representative live proof remains optional |
| Message media/attachments | documented/API exposed | sufficient for integration plan; representative media DM can be tested during implementation if needed |

### Meta policy boundaries relevant to Admin

- normal free-form DM responses are governed by Meta's messaging window/rules;
- private comment replies are limited to one per comment and normally within seven days;
- live-video comment private replies have stricter timing;
- HookMyApp documents a 750/hour private-reply Meta quota;
- rejected permanent-policy errors must not be blindly retried.

These are official-platform constraints, not HookMyApp-specific defects.

---

## 6. Webhook/event acceptance

LIVE_PROVEN:

```text
Instagram event
 -> HookMyApp
 -> HookMyApp delivery
 -> temporary public tunnel
 -> Vitreum-shaped local receiver
 -> HMAC verification
 -> HTTP 2xx
```

Observed delivery classes include:

- `messaging` events;
- read events;
- comment change events.

HookMyApp delivery logs reported controlled deliveries as delivered.

The receiver recorded HMAC verification as true.

### Production design requirement

Vitreum must:

1. verify `X-HookMyApp-Signature-256` over the untouched raw body;
2. acknowledge fast with 2xx;
3. perform AI/RAG asynchronously;
4. dedupe provider events;
5. tolerate duplicates/out-of-order events;
6. retain tenant/channel identity separately from payload content.

HookMyApp docs explicitly warn that events can be duplicated/out of order on subscription surfaces; Vitreum should treat idempotency as mandatory.

---

## 7. Action semantics — live meter

Current vendor definition: an Action is an operation that reaches the audience, such as a sent message, comment reply or published post; receiving is free.

Live tests refine this definition:

| Operation | Live Action delta | Status |
| --- | ---: | --- |
| Connect Instagram channel | 0 | LIVE_PROVEN |
| Receive DM | 0 | LIVE_PROVEN |
| Receive comment | 0 | LIVE_PROVEN |
| Profile/media/account-insight reads | 0 | LIVE_PROVEN |
| Successful outbound DM | +1 | LIVE_PROVEN |
| Public comment reply | +1 | LIVE_PROVEN |
| Private comment reply | +1 | LIVE_PROVEN |
| Hide comment | +1 | LIVE_PROVEN |
| Unhide comment | +1 | LIVE_PROVEN |
| Mark seen | 0 | LIVE_PROVEN |
| Delete attempt rejected by Meta | 0 | LIVE_PROVEN failure semantics |
| Image publish | +1 | LIVE_PROVEN |
| Reel publish | +1 consistent with sequence; publish itself LIVE_PROVEN | HIGH-CONFIDENCE LIVE EVIDENCE |
| Story publish | +1 | LIVE_PROVEN |
| Failed Story publish / ineligible account | 0 | LIVE_PROVEN |
| Carousel publish | +1 | LIVE_PROVEN |
| Failed Carousel / ineligible account | 0 | LIVE_PROVEN |

Current observed total after the clean Story proof and before/around later publishing validation reached 11, then continued as further controlled publishing tests were executed. Use HookMyApp billing status rather than a hard-coded total in production.

### Practical interpretation

Inbound-heavy customer service can be inexpensive because reading/receiving is free. Cost is driven primarily by how many actions Vitreum sends back or publishes.

A comment workflow can cost more than one Action when Vitreum deliberately performs more than one audience-reaching action, for example:

- public reply = 1;
- private reply = another 1;
- hide = another 1.

---

## 8. Pricing and ten-customer economics

Current pricing extracted from HookMyApp's live public pricing bundle and docs:

| Plan | Monthly Action allowance | Monthly | Annual |
| --- | ---: | ---: | ---: |
| Build | 200 | $1 | $10/year |
| Scale | 15,000 | $24 | $240/year |
| Business | 100,000 | $97 | $970/year |
| Beyond Business | >100,000 | Custom | Custom |

Current docs state every plan includes unlimited channels and the whole team.

### Scale with ten customers

15,000 pooled Actions / 10 customers = 1,500 average Actions/customer/month.

Across 30 days, that is roughly 50 Actions/day/customer **if consumption were perfectly even**.

Real customers will not be even, so Vitreum must meter per-tenant usage internally.

### Simple scenarios

| Avg outbound Actions/customer/day | 10-customer monthly total | Scale fit before publishing overhead |
| ---: | ---: | --- |
| 10 | ~3,000 | large headroom |
| 20 | ~6,000 | comfortable |
| 30 | ~9,000 | comfortable/moderate |
| 40 | ~12,000 | workable with monitoring |
| 50 | ~15,000 | ceiling; effectively no headroom |
| 100 | ~30,000 | not Scale |

Publishing also consumes Actions. Example: 30 publishes/month/customer adds ~300 Actions across ten customers.

Therefore 50 reply Actions/day/customer plus normal publishing already exceeds Scale.

A safer operating target for a ten-customer Scale launch is to keep forecast usage materially below 15,000—e.g. below roughly 70-80% until real traffic distribution is known.

### Quota exhaustion behavior

Official HookMyApp docs state:

- reaching the monthly action limit pauses channels;
- reset occurs monthly on the billing-cycle day;
- Billing can enable auto top-up or auto-upgrade;
- `403 CHANNEL_USAGE_LIMIT_EXCEEDED` is non-retryable;
- upgrade/top-up resumes service;
- `429 GATEWAY_RATE_LIMITED` is a different temporary throttle and should obey `Retry-After`;
- `503 META_TEMPORARILY_UNAVAILABLE` is temporary and should back off.

Trial/current billing state shows `overflowMode=none`; do not infer an enabled overflow policy from the trial.

Support `sup_281` confirmed: default quota exhaustion is a hard stop; auto top-up can add Actions without a plan change, auto-upgrade can move to the next plan, both require a card, upgrades are immediate and prorated, and downgrades apply at period end. There is no one-off manual overage purchase. Exact top-up unit/price remains unanswered.

Support also confirmed channels are unlimited, customer workspaces are capped at 100 per organization today, and the main HookMyApp rate limit is 600 requests/minute per connection with Meta limits remaining per account/endpoint.

### Scale purchase threshold

Scale is sufficient for ten customers when:

- pooled monthly audience-reaching operations stay below 15,000;
- Vitreum monitors per-tenant consumption and forecast;
- heavy customers do not unexpectedly dominate the pool;
- auto top-up/upgrade policy is configured to match Vitreum's commercial model.

Business becomes economically/operationally relevant when projected usage repeatedly approaches or exceeds Scale's limit, or if vendor-only Business features are required after support clarification.

---

## 9. Video Studio publishing acceptance

| Publish mode | Evidence | Result |
| --- | --- | --- |
| Image feed post | returned mediaId/permalink | LIVE_PROVEN |
| Reel | returned mediaId/permalink | LIVE_PROVEN |
| Story | clean Customer B publish returned mediaId/permalink | LIVE_PROVEN |
| Carousel | clean Customer B publish returned mediaId/permalink | LIVE_PROVEN |

Meta content publishing quota is separate from HookMyApp monthly Actions. HookMyApp documents Meta's rolling publishing limit and exposes live quota through `content_publishing_limit` / profile quota.

Observed live quota shape includes a per-24-hour publishing quota and usage count.

### Important Story eligibility

One test account was rejected for Story publishing because its account type was not eligible for that path. An eligible Customer B account succeeded.

Vitreum should expose account eligibility clearly rather than treating every Professional account type as identical for every publish feature.

---

## 10. Coach own-account data acceptance

This section is intentionally separate from Scout.

HookMyApp provides official first-party customer data useful for Coach:

### Account metrics documented

- reach;
- views;
- likes;
- comments;
- shares;
- saves;
- total interactions;
- accounts engaged;
- profile-link taps;
- follows/unfollows;
- reposts;
- follower demographics;
- engaged-audience demographics.

Demographic data has eligibility thresholds and timeframe requirements.

### Media/Reel/Story metrics documented

- views;
- reach;
- likes;
- comments;
- saves;
- shares;
- total interactions;
- Reel average watch time;
- Reel skip rate;
- Story navigation;
- Story replies;
- reposts;
- cross-platform/crossposted view totals where available.

### Own-media history

Own media listing is newest-first and paginated, with timestamps and engagement fields where Meta provides them. This provides historical post identities/outcomes needed for Vitreum to build its own customer history store.

### Data caveats

- insights can lag up to 48 hours;
- values below 5 may be withheld;
- Story metrics are available only while the Story is live;
- low-activity test accounts can legitimately return an empty metrics list.

### Posting-time Coach implication

HookMyApp docs expose time series for supported metrics such as reach, but no documented `online_followers` / followers-by-hour metric was found.

Therefore Vitreum should not depend on a nonexistent live follower-online field. Correct design:

```text
HookMyApp own-media timestamps + own-account/media outcome metrics
  -> Vitreum historical account store
  -> time/context arms
  -> MABWiser LinUCB
```

This uses first-party customer data and is independent of Scout.

If a customer lacks enough first-party historical evidence, return `insufficient_account_data` until enough history accumulates.

---

## 11. Reliability / reconnect evidence

### Positive evidence

- channels persist independently of Vitreum receiver process;
- local webhook receiver was stopped and restarted;
- after restart both channels remained `metaConnected=true` and `forwardingEnabled=true`;
- both showed zero consecutive forward failures at the health check;
- no customer OAuth/login was needed because Vitreum receiver restarted.

### Session-expiry incident — vendor explanation received

Customer B experienced a transient channel/session state where `metaConnected=false` after successful OAuth during the earlier run. HookMyApp support traced this to Meta invalidating that Instagram account's session (for example after a password/security reset). HookMyApp detected the invalidation and marked the channel disconnected; reconnecting restored the channel and it stayed healthy.

Support also acknowledged a CLI diagnostic bug: the CLI incorrectly told us to run HookMyApp login even though the affected object was the customer Instagram channel. HookMyApp says it is fixing that message. Production recovery is to send the affected customer a new onboarding link and reconnect the channel in place.

### Retry policy

Vitreum must distinguish:

- quota exhaustion: do not retry;
- gateway rate limit: retry after header;
- Meta temporary unavailable: backoff;
- permanent Meta policy rejection: do not loop;
- duplicate webhook event: dedupe.

---

## 12. Security/privacy/provider maturity

### Positive security architecture

- customer authorization uses official Instagram/Meta UI;
- Vitreum does not need customer Instagram passwords;
- HookMyApp channel/API credentials can remain server-side;
- webhook payloads are HMAC signed and live verification succeeded;
- provider delivery logs aid diagnosis;
- HookMyApp separates organization/customer/channel concepts suitable for SaaS tenancy.

### Public privacy/retention policy

HookMyApp's May 2026 public Privacy Policy states, for webhook delivery logs:

- unpaid workspaces see last 24 hours;
- paid workspaces see up to 7 days;
- message body/request-response headers are scrubbed after 7 days;
- forensic row/hash retention continues up to 30 days;
- cookies/authorization headers returned by the app are not logged;
- tokens placed directly in webhook URLs may be recorded, so Vitreum must never do that.

### SLA/maturity caveat

Public Terms state HookMyApp strives for high uptime but does not guarantee uninterrupted service. HookMyApp support explicitly confirmed that it does **not offer an SLA today** and production support runs through tickets.

No public SOC 2 evidence was found in the evaluated public materials/search. This is not proof that certification does not exist; the follow-up vendor questions about DPA, subprocessors, hosting/data residency, security attestations and retention controls are still unanswered.

### Meta partner claim

HookMyApp's public site displays `Meta Business Partners`. The live product also operates through a real Meta/Instagram OAuth application.

However, an independently verifiable public Meta directory result for HookMyApp was not found in the current search. `sup_281` now asks the vendor for its current official designation and verification link.

Do not elevate the site's self-presentation into independently verified partner status until that evidence arrives.

---

## 13. Benchmark against ManyChat-class connection UX

ManyChat's current official help describes:

- Settings -> Instagram -> Connect;
- a popup/window for Meta/Instagram connection;
- a simpler `Connect Via Instagram` path that does not require a Meta Business account;
- official permission review/Allow;
- return to ManyChat after connection.

HookMyApp can support the same broad interaction pattern for Vitreum:

```text
Vitreum Connect button
 -> controlled popup
 -> official Instagram consent
 -> Vitreum callback
 -> popup close
```

The main difference is branding ownership:

- ManyChat is the product the customer intentionally connects, so seeing ManyChat in consent is natural;
- HookMyApp is an underlying provider for Vitreum, so seeing `HookMyApp v4-IG` exposes the vendor relationship.

This is a branding/business decision, not a technical UX failure.

---

## 14. Vendor questions / closures before final paid commitment

### `sup_281` — onboarding/core commercial questions answered; due-diligence follow-ups remain

SUPPORT_CONFIRMED:

- no custom domain/CNAME on any current plan;
- no custom onboarding branding controls;
- no dedicated/BYO Vitreum Meta app identity in current SaaS Mode;
- intended integration is onboarding URL + success/failure redirects; no JS SDK/special popup mode;
- the frontend-observed `/org/connect/:token/start` endpoint is internal and unsupported for customer backends; HookMyApp explicitly requires using the onboarding URL as provided;
- the OAuth callback must go through HookMyApp and there is no supported CLI/REST/MCP/SDK/custom-domain/BYO-app route that hides the HookMyApp domain throughout connection;
- signed `connectedNotificationUrl` is the server-side completion signal;
- Scale = $24/month or $240/year for 15,000 pooled Actions;
- unlimited channels;
- 100 customer workspaces per organization currently;
- hard stop at quota by default;
- auto top-up and auto-upgrade with card on file;
- upgrades immediate/prorated; downgrades at period end;
- no one-off manual overage purchase;
- 600 requests/minute per connection plus Meta per-account limits;
- no SLA; ticket-based support.

Still open:

- exact auto-top-up unit/price;
- DPA;
- subprocessor list / hosting or residency information;
- security certifications/attestations;
- whether Instagram delivery-log retention can be shortened/disabled;
- independently verifiable Meta Business Partner designation/link.

### `sup_282` — closed

Support confirmed the first delete succeeded. The later `META_REJECTED` was a second invocation against the already-deleted comment. Treat this specific post-success duplicate-delete case as already deleted.

### `sup_283` — closed for root cause/recovery

Support traced the disconnect to Meta invalidating the Instagram account session, confirmed the channel recovered after reconnect, and stated production recovery is to send that customer a new onboarding link. HookMyApp also acknowledged the CLI's misleading `run hookmyapp login` error as a vendor bug being fixed.

---

## 15. Remaining local acceptance work

Very little remains that materially changes the purchase decision.

Optional/secondary:

- one live mention/reply event;
- media-DM attachment proof;
- extended soak test over a longer period;
- real high-volume customer insight data, which the tiny test accounts cannot provide.

None of these are currently required to establish the core Admin/publishing/Coach transport viability already proven.

---

## 16. Decision matrix

### Strong reasons to buy

- official OAuth instead of private customer sessions;
- no per-customer Meta developer setup;
- two-account SaaS tenancy works;
- DM/comment inbound and outbound work live;
- signed webhook works live;
- moderation writes, including delete, are live/vendor-confirmed;
- all four required publish forms are live-proven on eligible accounts;
- own-account insights/data surface is broad enough for Coach first-party evidence collection;
- incoming events/reads are free;
- Action economics are simple and measurable;
- Scale has enough pooled capacity for a ten-customer low/moderate-traffic launch;
- unlimited channels documented across plans;
- provider handles Meta token/OAuth complexity that Vitreum should not rebuild.

### Reasons for caution

- not true public white-label today;
- HookMyApp brand visible in Meta consent;
- small vendor/maturity must be judged through support responsiveness and contracts;
- no public uptime guarantee;
- no public SOC2 evidence found;
- transient Meta-side session invalidation occurred once and requires a customer reconnect path;
- CLI diagnostic text for that incident was wrong and is a vendor quality concern;
- over-quota channels pause unless top-up/upgrade behavior is configured;
- shared provider dependency means HookMyApp/Meta issues can affect Vitreum.

---

## 17. Purchase rule

### Buy Scale when all are true

1. Vitreum accepts the current provider-visible consent UX; deeper white-labeling is not available today.
2. Vitreum implements the vendor-confirmed reconnect flow for `metaConnected=false` customer channels.
3. Forecast ten-customer usage is materially below 15,000 Actions/month.
4. Vitreum implements per-tenant Action metering plus a top-up/upgrade policy before the hard pause.
5. The current no-SLA, ticket-support posture is acceptable for the initial launch.
6. Remaining compliance/vendor-due-diligence answers (DPA/subprocessors/security/retention as applicable) meet Vitreum's launch requirements.

### Move to Business when

- real monthly volume materially exceeds Scale;
- Scale top-up economics are worse than Business;
- Business includes a vendor capability Vitreum requires;
- larger operational reserve is worth the $97/month cost.

### Require Custom / alternative provider when

- true white-label/custom Meta app identity is mandatory (support says it is not available on any current plan);
- compliance/SLA requirements exceed public paid-plan terms;
- usage exceeds 100,000 Actions/month;
- session/reliability behavior proves unsuitable in soak/production.

### Do not buy HookMyApp if

- Vitreum requires fully invisible provider branding and vendor cannot offer it;
- vendor cannot give an acceptable explanation/fix for persistent channel-session instability;
- contractual/privacy/compliance requirements cannot be met.

---

## 18. Current verdict

**Current evidence supports HookMyApp as the preferred customer-account transport candidate for Vitreum.**

It has already replaced the main reasons for considering private customer-account automation: it provides official OAuth, multi-tenant channels, real DM/comment automation, moderation, publishing and own-account analytics without keeping customer private Instagram sessions on Vitreum infrastructure.

The technical core is accepted strongly enough to stop searching for another connector solely for missing functionality.

The core technical and operational questions are largely closed. The remaining paid-commitment gate is narrower: accept the known provider-visible consent/no-SLA posture, obtain any required compliance/vendor documentation, and decide whether the still-unknown exact top-up unit pricing matters to Vitreum's commercial model.
