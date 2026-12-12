# Zernio Technical + Product + Business Report for Vitreum

Status: **FINAL PROVIDER AUTHORITY**  
Decision date: 2026-10-02  
Scope: customer-owned Instagram/social transport for Vitreum Admin, Coach first-party evidence, Content/Publishing delivery, Measure inputs, and future supported social channels.

> Owner decision: **Zernio is the final selected production provider.**
>
> HookMyApp documentation remains preserved as historical comparison/evidence and is not an active provider candidate. Do not delete, rewrite, or "synchronize" the HookMyApp corpus to this decision. This report supersedes earlier provider-selection ambiguity at the top-level product architecture.

## 0. Authority and evidence model

When statements conflict, use this order:

1. Current Zernio OpenAPI and current official `docs.zernio.com`.
2. Live authenticated behavior captured in this repository.
3. Current official Zernio SDKs/GitHub repositories.
4. Current Zernio public product/trust/pricing pages.
5. CLI/MCP/Skill prose where consistent with the API contract.
6. Historical local notes.

Evidence labels used here:

- **LIVE_PROVEN** — exercised against real QA Instagram accounts and observed end to end.
- **OFFICIAL_CONTRACT** — current OpenAPI/docs contract.
- **OFFICIAL_BUSINESS** — current official pricing/commercial/trust material.
- **DESIGN_DECISION** — Vitreum production rule chosen from provider + security/product evidence.
- **HISTORICAL_REFERENCE** — preserved HookMyApp/private-API evidence, not current runtime authority.
- **OPEN_EXTERNAL** — not publicly specified or not safely testable yet; must never be guessed.

Canonical supporting files:

- `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`
- `ZERNIO_KNOWLEDGE/notes/BEST_IMPLEMENTATION_DECISION.md`
- `ZERNIO_KNOWLEDGE/notes/FEATURE_PARITY_DECISION.md`
- `ZERNIO_KNOWLEDGE/notes/CONSTRAINT_ARCHITECTURE_AUDIT.md`
- `ZERNIO_KNOWLEDGE/notes/VITREUM_ZERNIO_INTEGRATION_STANDARD.md`
- `ZERNIO_KNOWLEDGE/notes/INSTAGRAM_CONNECT_BRANDING.md`
- `ZERNIO_KNOWLEDGE/notes/ZERNIO_MULTI_CHANNEL_MAP.md`
- `ZERNIO_REPLACEMENT_HANDOFF.md`

## 1. Final decision

Vitreum will use Zernio as its **API-first social transport/control plane**.

Zernio is not the Vitreum product. It supplies:

- official account connection and token lifecycle;
- customer/profile grouping;
- account health and reconnect primitives;
- DMs/inbox transport;
- comments/moderation primitives;
- publishing;
- first-party analytics;
- signed lifecycle/content events;
- operational logs and provider-side redelivery.

Vitreum continues to own:

- product identity and authentication;
- customer/tenant model;
- Admin UI and inbox UX;
- contacts/CRM semantics;
- business knowledge/RAG/graph;
- AI/model selection;
- policy and approvals;
- human handoff/escalation;
- automations and rules;
- Coach reasoning and recommendations;
- Content Studio creation/editing;
- Video Studio/SynthCut;
- product analytics/attribution;
- customer billing/entitlements;
- public trend discovery Scout;
- audit semantics and data governance.

Do not make Zernio Dashboard, CRM, workflows, AI agents, MCP, CLI, or hosted UI a required customer-runtime dependency when a public API/SDK primitive exists.

## 2. Why Zernio replaced HookMyApp

HookMyApp successfully proved that the core Instagram operations were feasible, but the final comparison favored Zernio for Vitreum's product boundary.

### 2.1 Main reasons

1. **Cleaner customer connection path.** Zernio's documented Instagram connect API returns an Instagram authorization URL without requiring a HookMyApp-branded onboarding page.
2. **Supported white-label surface.** Vitreum owns pre-connect and post-connect UX without depending on an internal/unsupported provider frontend route.
3. **Direct multi-tenant primitive.** Zernio Profiles map naturally to Vitreum tenants and are free.
4. **Broader event/recovery tooling.** Signed at-least-once webhooks, webhook logs, redelivery, dead-letter behavior, unified activity logs, request IDs.
5. **Predictable active-account economics.** Primary social cost is connected accounts rather than charging each reply/publish as a pooled Action.
6. **Broader future channel surface.** The same provider supports multiple social/messaging platforms without making those optional features product dependencies.
7. **Official SDK/OpenAPI breadth.** The production runtime can remain a thin adapter around the maintained provider contract.
8. **No need to preserve a provider-specific user identity.** Instagram `platformUserId` remains the canonical external identity.

### 2.2 What remains valuable from HookMyApp

HookMyApp remains valuable evidence for:

- product capability discovery;
- historical pricing comparison;
- Meta/Instagram limits;
- successful Admin/publishing test cases;
- the lesson that provider workspace/channel IDs must not become product identity;
- the lesson that unsupported frontend shortcuts must not become production architecture.

No HookMyApp file should be removed merely because the final provider changed.

## 3. Product boundary in the main repository plan

The repository's main product remains Goose Video Studio plus Trend Coach and the customer-owned Instagram surfaces.

Zernio fits only at the social provider boundary.

### Admin

Zernio provides transport primitives for:

- account connect/health/reconnect;
- inbound DMs;
- conversation history;
- outbound replies;
- read state;
- reactions;
- attachments/interactive forms where Meta permits;
- inbound comments;
- public reply;
- private reply;
- hide/unhide/delete moderation;
- mentions/referrals where exposed;
- signed event delivery.

Vitreum owns the Admin product itself.

### Coach

Zernio supplies first-party customer evidence:

- account/profile data;
- own media;
- account insights;
- post/Reel/Story insights;
- follower history/demographics where available;
- publish outcome/readback.

Zernio does **not** replace public trend discovery. The Scout/private research path remains separate because official customer APIs do not provide arbitrary Explore/competitor crawling.

### Content Studio

Zernio does not create or edit video. It is only an input/readback and delivery boundary.

Video editing, generation, timeline state, review, rendering and QC remain in the existing Video Studio architecture.

### Publishing

Zernio is the selected final social publishing adapter. Live acceptance includes image, Reel, Story and carousel.

### Measure

Zernio contributes Instagram-side metrics and lifecycle facts. Vitreum owns attribution such as which automation, response, content choice or Coach recommendation caused which product/business outcome.

### Authentication

A connected Instagram or WhatsApp account is not Vitreum login state. Authentication remains provider-independent.

## 4. Canonical identity and tenancy

Production identity model:

```text
Instagram platformUserId
        ↓
Vitreum user / tenant
        ↓
Zernio profileId
        ↓
Zernio accountId
```

Rules:

- `platformUserId` is the canonical external Instagram identity.
- Instagram username is mutable display data and is never an identity key.
- Zernio `profileId` and `accountId` are transport resource IDs only.
- One Vitreum Instagram user maps to one canonical Zernio Profile and one canonical Instagram account connection in the current product.
- Database uniqueness must prevent two Vitreum users from claiming the same `platformUserId`.
- Database uniqueness must prevent the same provider `accountId` from being bound to multiple Vitreum users.
- Every provider operation resolves the current authenticated Vitreum tenant first, then its stored provider mapping.
- A fresh browser session must never select "the first connected account" or any global default account.

## 5. Live multi-tenant proof

**LIVE_PROVEN 2026-10-02.**

Two real QA tenants completed isolated acceptance.

`vitreum_1` and `vitreum_2` have:

- distinct Vitreum user IDs;
- distinct Zernio Profile IDs;
- distinct Zernio Account IDs;
- distinct Instagram `platformUserId` values;
- healthy provider state and valid tokens;
- isolated browser/product sessions.

The tenant-two UI contained `vitreum_2` and no `vitreum_1`; the account-one UI contained `vitreum_1` and no `vitreum_2`.

A signed `account.connected` event for account two was persisted and routed to the correct tenant.

The special cookie transfer used once to work around Instagram login-page throttling was test-harness pre-authentication only: only already-authorized Instagram cookies were copied into the isolated browser context. No Vitreum/Zernio cookie, provider key, product session, account mapping, or product identity state was transferred. This is not part of production architecture.

## 6. Instagram connection contract

Preferred method:

- documented Zernio Instagram connect API;
- `loginMethod=instagram_login`;
- requested product scopes: posting, analytics, comments, messaging;
- Vitreum-owned final `redirect_url`;
- server-side profile/account/health verification before binding.

Current Meta/Instagram permissions observed/required:

- `instagram_business_basic`
- `instagram_business_content_publish`
- `instagram_business_manage_insights`
- `instagram_business_manage_comments`
- `instagram_business_manage_messages`

Connection steps:

1. Establish Vitreum signup attempt/session.
2. Create/reuse the expected Zernio Profile.
3. Request the documented Zernio Instagram auth URL.
4. Redirect the browser to the returned Instagram URL.
5. User completes Instagram login/consent/2FA when required.
6. Zernio completes provider OAuth/token exchange.
7. Browser returns to Vitreum.
8. Treat callback parameters as correlation/UX, not authentication truth.
9. Re-read the exact account under the expected Profile.
10. Require healthy provider state.
11. Read stable `platformUserId`.
12. Transactionally create/find the Vitreum user and bind the provider resource.
13. Issue/rotate the Vitreum product session.

## 7. OAuth races and recovery

The implementation must expect provider events to race the browser callback.

**LIVE_PROVEN:** `account.connected` can arrive before the callback binding exists.

Production rule:

- persist every valid signed event before business projection;
- keep an unrouted event until account→tenant mapping becomes available;
- late-bind it after successful identity reconciliation;
- never infer connection truth solely from the browser callback.

Reconnect:

- use the existing canonical Profile;
- use the exact known account/reconnect semantics where supported;
- require the stable Instagram identity to match the expected Vitreum user;
- signed lifecycle events remain provider truth.

A real stale provisional-profile case was discovered: after an anonymous connect attempt was canceled, local state could retain a Profile that the provider had removed. The next connect returned provider `404 profile_not_found`.

The accepted recovery rule is narrow:

- only for anonymous signup;
- only when provider explicitly returns `profile_not_found`;
- clear stale local provisional profile reference and its idempotency key;
- create a fresh provisional Profile;
- continue the same explicit user action;
- do not create a generic retry loop;
- do not apply this rule to authenticated user mappings.

This fix passed live tenant-two acceptance.

## 8. Product login and channel connection are separate

First Instagram connection may bootstrap Vitreum signup/binding.

After that:

- logout ends only the Vitreum product session;
- logout does not disconnect Instagram;
- disconnect removes provider authorization/connection but does not delete the Vitreum user;
- returning login must not require Instagram OAuth each time;
- reconnect is a separate transport action.

Current PoC recurring login:

- separate Vitreum username;
- Argon2id password hash using maintained `argon2-cffi` defaults;
- encrypted state;
- Secure + HttpOnly + SameSite cookie;
- password is never the Instagram identity.

Production session rules are specified in `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`.

## 9. Zernio Verify

Zernio Verify is a separate managed OTP product, not the same thing as a connected customer communication channel.

Current canonical OpenAPI:

- channels: SMS and WhatsApp;
- recipient: E.164 phone number;
- SMS requires an SMS-enabled sender;
- WhatsApp requires a connected WhatsApp number;
- WhatsApp uses a Meta AUTHENTICATION template;
- code stored as hash only;
- correct code is single-use;
- resends reuse the active verification and generate a new code;
- provider owns the documented resend cooldown, code TTL range and attempt semantics;
- `verification.approved` / `verification.failed` events exist;
- usage-based billing required.

Do not connect a customer's WhatsApp Business account merely to make Vitreum login work.

If Verify is adopted later, treat it as an independent authenticator adapter bound to a verified user phone number.

Exact Verify unit-price disposition is maintained in the "remaining unknown closure" section and production spec. Never invent a fee from the generic outbound-message rate.

## 10. White-label and branding

Current supported Instagram journey:

```text
Vitreum UI
  -> Instagram-owned login/consent
  -> Meta app identity "Social Media Connector"
  -> provider callback/token handling
  -> Vitreum result UI
```

### Vitreum controls

- connect button;
- signup UI;
- loading/holding UI;
- success/failure UX;
- reconnect/health UI;
- Admin/Coach/Content/Measure UI;
- customer session;
- webhook endpoint;
- product domain and navigation;
- customer billing.

### Provider/platform controlled

- Instagram login/consent UI;
- Meta app identity shown on the Instagram consent screen;
- Zernio's registered OAuth callback infrastructure.

### Classification — updated 2026-11-24

Zernio supports two technical Instagram OAuth ownership modes, but Vitreum selects only one for production:

1. **Selected: provider-managed Zernio app** — high external white-label. The live October acceptance used this mode and Meta showed `Social Media Connector`. Zernio owns developer-app approvals, token lifecycle and quota operations.
2. **Dormant future option: Vitreum-owned Meta OAuth app through Zernio** — technically supported through `oauthAppId`, but not selected while avoiding Meta App Review is an owner requirement. For arbitrary SaaS customers, the required permissions/features need Advanced Access approval; app-role-only no-review usage is not a production customer model.

No Zernio-branded product dashboard is required. Vitreum owns launch/result UX; Zernio-hosted connect screens can be branded Vitreum and optionally use a custom connect domain. Meta's own consent dialog still identifies the active OAuth app.

The current Vitreum Zernio workspace has zero custom OAuth apps registered **by design**. Keep `ZERNIO_OAUTH_APP_ID` unset.

`headless` still controls provider selection UX and must not be treated as proof of OAuth-app ownership. Canonical current details: `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`.

## 11. Webhook/event architecture

Production event path:

```text
Instagram/provider
   ↓
Zernio
   ↓ signed HTTPS webhook
Vitreum ingress
   ↓ persist + dedupe
tenant routing / projection
   ↓
product event bus/read models
   ↓
Admin / Coach / Measure / automations / SSE
```

### Authenticity

For webhook settings with a secret:

`X-Zernio-Signature = HMAC-SHA256(raw_body, webhook_secret)`

Verify before parsing or projecting payload data. Use constant-time comparison.

### Delivery semantics

Current official contract:

- at-least-once delivery;
- stable provider event ID in payload/header;
- recipient should return 2xx quickly after durable persistence;
- up to 7 attempts including first delivery;
- exponential retry schedule with provider-defined delays;
- after terminal failure, event enters provider dead-letter handling;
- webhook logs expose attempts;
- official redelivery exists.

Vitreum must not invent a competing retry cadence for provider delivery.

### Dedupe

Provider event ID is a unique database key. Duplicate delivery must not re-run domain side effects.

### Routing

Route account-scoped events by provider account/profile fields and Vitreum's persisted mapping. Never route by whichever user is currently active in a browser.

### Event-first truth

Provider lifecycle changes are projected from signed events.

Allowed reads:

- initial hydration;
- explicit user action;
- event-triggered read-model refresh;
- explicit recovery/reconciliation.

Do not run periodic status polling as the primary provider-state detector.

## 12. Live event evidence

The acceptance runtime proved:

- signed webhook verification;
- durable event persistence;
- dedupe;
- account routing;
- SSE delivery;
- UI refresh without a status polling loop;
- `account.connected`;
- `account.disconnected`;
- `message.received`;
- `message.sent`;
- `message.read`;
- analytics event redelivery;
- connect/callback race late binding.

Fresh DM acceptance:

`vitreum_2 -> vitreum_1` produced a genuinely fresh inbound message, then:

1. signed routed `message.received`;
2. normal outbound Zernio reply inside Meta service window;
3. mark-read success;
4. visible reaction on the incoming message;
5. Instagram showed the outbound reply as Seen;
6. signed routed `message.sent` and `message.read`.

Fresh `comment.received` is LIVE_PROVEN on the current final webhook; event `bd7cc957-39bd-41b5-8c4d-22205043f34e` was signed, persisted and routed to `vitreum_1`, and the disposable QA comment was deleted afterward.

## 13. Admin capability matrix

### Live proven

- connect/reconnect;
- account health;
- DM history;
- fresh inbound DM;
- outbound text reply;
- read state;
- reactions;
- public comment reply;
- private comment reply;
- hide/unhide comment;
- delete comment;
- signed lifecycle events;
- tenant routing.

### Official contract additionally covers

- message attachments/media;
- richer inbox/message types where Instagram permits;
- message lifecycle variants;
- comment inbox;
- comment-to-DM primitives/automations;
- configurable Instagram DM entry surfaces such as ice breakers;
- referrals/mentions depending upstream event type.

### Meta constraints remain Meta constraints

- no arbitrary cold DM to any username;
- service-window/policy limits apply;
- HUMAN_AGENT outside normal service window requires Meta permission and is not available merely because the provider offers a send endpoint;
- private-comment-reply policy remains upstream-governed;
- consumer Instagram accounts are not the same product target as Professional accounts.

## 14. Comment and moderation behavior

Current live parity includes:

- list/read;
- public reply;
- private reply;
- hide;
- unhide;
- delete.

A provider API command succeeding is not a substitute for a signed inbound-event test. That signed inbound proof is now LIVE_PROVEN by event `bd7cc957-39bd-41b5-8c4d-22205043f34e` on the current final webhook.

Do not treat Instagram comment-like support as generally available unless the current provider/Meta contract explicitly says so; any limited-release capability remains opt-in evidence, not product baseline.

## 15. Publishing

**LIVE_PROVEN:**

- image;
- Reel;
- Story;
- carousel.

Current provider surface also documents platform-specific publishing metadata such as scheduling, collaborator/tag options, trial Reel support, first comment and other Meta-supported settings where the selected login method permits them.

Publishing architecture rule:

- Content Studio creates canonical assets and intent;
- Zernio adapter receives public/accessible media and normalized publishing metadata;
- provider/platform processing status is projected into Vitreum;
- published platform IDs/URLs are stored as external delivery facts;
- provider IDs never replace Vitreum content IDs.

## 16. Analytics / Coach

Useful provider data includes:

- account/profile data;
- post/media analytics;
- account insights;
- story list/insights;
- follower history;
- demographics;
- external-post sync/readback.

This is first-party customer evidence only.

Public-market trend discovery, competitor crawling, and recommendation reasoning remain outside the provider boundary.

## 17. Measure / attribution

Provider metrics answer "what happened on Instagram."

Vitreum must join them to its own:

- content version;
- publish job;
- campaign/goal;
- Admin action;
- human vs automation actor;
- rule/workflow;
- Coach recommendation;
- experiment;
- customer/product cohort.

Do not expect Zernio to be the source of truth for Vitreum business attribution.

## 18. Provider-neutral action boundary

AI is not a transport dependency.

Current PoC already defines:

- `ActorRef`;
- provider-neutral `ActionIntent`;
- `ActionDispatcher`;
- `ZernioActionTransport`.

Human UI and future AI/automation actors should emit the same intent. Only the transport adapter knows Zernio-specific SDK calls.

This prevents the Admin agent from becoming coupled to one provider or one model vendor.

## 19. Runtime surfaces

### REST / official SDK — production runtime

Primary supported runtime boundary.

The local adapter must stay thin and must not introduce a second handwritten HTTP client when the official SDK supports the operation.

### Signed webhooks — production runtime

Primary provider-to-Vitreum change/event transport.

### OpenAPI — contract authority

Used to validate schemas, operations, errors, provider constraints and SDK drift.

### MCP — operator/agent convenience

Useful for development/exploration/operator work. Not required for normal customer runtime.

### CLI — operator/developer convenience

Useful for debugging, inventory, setup and CI/admin actions. Do not shell out from product request handlers.

### Dashboard — human operations

Useful for billing, support and visual diagnostics. Product correctness must not require a human dashboard click.

### Zernio workflows/CRM/AI — optional

Do not adopt merely because they exist. Vitreum already owns the corresponding product/domain behavior unless a future requirement justifies delegation.

## 20. Multi-channel future

Current Zernio platform surface is broader than Instagram and includes multiple social/messaging/commerce channels.

The selected architecture can therefore extend without changing the core Vitreum domain model:

```text
Vitreum tenant
  -> provider profile
    -> one or more typed provider connections
```

But each channel must have its own capability/constraint map. Never copy Instagram limits into WhatsApp, TikTok, Facebook, etc.

Channels remain transport; they do not become product authentication.

## 21. Pricing model

Current official connected-account pricing is graduated and prorated by account-day:

| Connected account position | Price/account/month |
|---|---:|
| 1-2 | $0 |
| 3-10 | $6 |
| 11-100 | $3 |
| 101-2,000 | $1 |
| 2,001+ | $1 |

Profiles are free.

Stable full-month examples:

| Connected accounts | Monthly Zernio connected-account cost |
|---:|---:|
| 2 | $0 |
| 10 | $48 |
| 20 | $78 |
| 100 | $318 |
| 1,000 | $1,218 |

The bands are graduated, not "all accounts move to the lowest band."

### Outbound messages

Current official pricing:

- first 10,000 managed outbound messages per team/month: free;
- after that: $0.0001/message.

Do not conflate the outbound-message meter with connected-account charges, X API pass-through charges, telephony/SMS, WhatsApp Meta template billing, Verify, ads, or phone numbers.

### Publishing

No separate Zernio "Action" fee is charged per Instagram publish under the connected-account model.

### Reads/analytics/comments

Do not model HookMyApp's Action accounting in Zernio. Use Zernio's current usage/billing endpoint/product-family breakdown as billing truth.

## 22. HookMyApp cost comparison

Historical HookMyApp Scale evidence: $24/month for 15,000 pooled Actions.

Therefore:

- for a small number of lightly active customers, HookMyApp can be cheaper;
- for an active Admin with many replies/publishes/moderation writes, Zernio's connected-account + low message-meter model is more predictable;
- Zernio's cost scales with active connections even when those users are idle;
- HookMyApp's cost scales more with successful billable writes.

This cost tradeoff did not outweigh the architecture/branding/operational reasons for the final Zernio selection.

HookMyApp is not retained as an automatic production fallback.

## 23. Rate limits

Current official Zernio team API limit scales with connected-account count and is documented as 60, 600 or 1,200 requests/minute on a sliding window.

Rules:

- read `X-RateLimit-Limit`, `X-RateLimit-Remaining` and reset metadata;
- when provider returns 429, obey `Retry-After`;
- do not hardcode a stricter global Vitreum API cap merely because a current band is known;
- profile-scoped API keys are for access isolation, not extra throughput;
- product scheduling should avoid one tenant starving the team-wide pool;
- design fairness/backpressure at the Vitreum queue/worker layer from current provider headers and workload, not arbitrary constants.

Platform-specific Meta limits still apply separately.

## 24. Billing/procurement

Current official pricing is self-service and usage-based.

Key points:

- card/payment method for paid usage;
- profiles are not billed;
- connected-account usage prorates;
- no mandatory quote or sales call at ordinary scale;
- optional enterprise/commercial terms can exist;
- invoice/usage APIs expose spend by product family;
- pricing sources must be re-read when business modeling changes.

Phone/SMS/WhatsApp/Verify and other non-Instagram products have their own billing lines.

## 25. Reliability and operational evidence

Provider-side:

- signed webhook delivery;
- multiple retries;
- dead-letter behavior;
- redelivery endpoint;
- webhook/activity logs;
- current unified logs retained by Zernio for 90 days;
- public rate-limit metadata;
- account health;
- official reconnect flow.

Zernio public product pages currently advertise high uptime and a compliance/trust posture; exact SLA/commercial guarantees should be taken from the current contract/enterprise terms, not copied from a marketing page into an internal SLO.

Vitreum must still implement:

- durable ingress;
- idempotency;
- transactional tenant mapping;
- observability;
- failure classification;
- customer-visible connection health;
- safe recovery;
- product-side queues/workers when actions need asynchronous execution.

## 26. Webhook/provider-log retention

Current official `GET /v1/logs` documentation states Zernio activity logs are retained for 90 days.

This is useful for incident correlation but is not Vitreum's customer-data retention policy.

Vitreum retention rules are defined in the production spec:

- provider raw envelopes/delivery diagnostics have a bounded operational retention aligned to provider evidence;
- canonical customer/domain data follows Vitreum account/data lifecycle;
- minimal event identity/audit metadata can outlive raw payload content when needed for dedupe/audit.

## 27. Security boundary

Never expose in browser/mobile/customer API responses:

- Zernio master API key;
- profile-scoped provider secrets;
- webhook secret;
- OAuth temporary tokens;
- Instagram credentials;
- internal callback credentials.

Production:

- secrets in managed secret store/KMS, not repository files;
- API keys only server-side;
- HMAC verified over raw webhook body;
- unique constraints protect tenant/provider mappings;
- authenticated product actions authorize the Vitreum tenant before loading provider resources;
- provider resource IDs supplied by a client are never sufficient authorization;
- state-changing browser requests require CSRF/same-origin protection;
- product sessions rotate on authentication;
- logout revokes product session independently of provider connection.

## 28. Data minimization

Store only data with a product purpose.

Separate:

1. provider delivery/raw diagnostic data;
2. normalized Vitreum domain records;
3. audit/security metadata;
4. derived analytics/read models.

Do not retain raw provider payloads indefinitely just because storage is cheap.

Customer data deletion must cascade through normalized records and provider bindings as defined in the production spec while preserving only legally/security-required minimal audit metadata.

## 29. SDK/versioning policy

- Pin tested official SDK version in production builds.
- Keep OpenAPI snapshot/version in evidence.
- Upgrade deliberately.
- Contract-test the operations Vitreum actually uses.
- Do not auto-adopt new optional provider behavior.
- Provider errors/codes become typed adapter errors.
- Unknown new provider errors fail safely and remain observable.

## 30. Observability

Every provider operation should correlate:

- Vitreum request/trace ID;
- tenant/user ID;
- provider profile/account ID;
- provider request ID when returned;
- operation name;
- result/error code;
- event ID for asynchronous completion.

Never log credentials, auth codes, webhook secrets, full session secrets or plaintext passwords.

Metrics:

- webhook ingestion latency;
- signature failures;
- duplicate event count;
- unrouted-event count/age;
- provider 429 frequency;
- provider 5xx frequency;
- account health changes;
- reconnect count;
- publish success/failure;
- outbound message success/failure;
- queue age where applicable.

## 31. Error-handling philosophy

Classify errors by authority:

- **provider explicit permanent error** — surface product state/action required; do not blind retry;
- **provider explicit Retry-After/rate limit** — obey provider timing;
- **transient transport/provider error** — use SDK/provider semantics and idempotent recovery where documented;
- **identity mismatch** — fail closed;
- **stale provisional anonymous resource** — only explicit `profile_not_found` recovery described earlier;
- **webhook duplicate** — dedupe and return success;
- **unknown signature** — reject before parsing;
- **browser callback without verified provider state** — do not authenticate/bind.

No arbitrary local retry budget/timeout/TTL should silently redefine provider behavior.

## 32. Production database direction

Production uses a relational transactional database, recommended PostgreSQL.

Required entities at minimum:

- Vitreum users/tenants;
- authenticators;
- sessions;
- provider profiles;
- provider accounts;
- provider connection attempts;
- webhook events;
- provider event projections;
- conversations/messages/comments as product domain requires;
- publishing jobs/deliveries;
- analytics snapshots/read models;
- audit/security events.

Exact schema/constraints are in `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`.

## 33. Session/auth production direction

The PoC's encrypted-file session store is evidence code, not production persistence.

Production requires:

- server-side session records;
- opaque random session token in cookie;
- hash/token fingerprint server-side rather than storing usable session secrets;
- Secure/HttpOnly/SameSite cookies;
- explicit revocation;
- session rotation after authentication or privilege change;
- standards-grounded overall/idle reauthentication policy;
- login abuse controls;
- recovery path independent of Instagram provider connection.

Exact policy is in the production spec.

## 34. White-label comparison with HookMyApp

### HookMyApp historical supported path

Observed/supported evidence included:

- provider onboarding URL on `app.hookmyapp.com`;
- no current custom CNAME;
- no custom onboarding logo/colors/name;
- Meta consent identity under HookMyApp's app;
- no BYO Vitreum Meta app in investigated SaaS Mode;
- internal first-hop bypass explicitly classified by support as unsupported.

### Zernio selected path

- Vitreum owns launch UI;
- documented API returns the platform auth path;
- no Zernio-branded onboarding page is required in tested Instagram Login;
- final UX returns to Vitreum;
- provider name "Zernio" need not be customer-visible;
- the live-tested provider-managed default path shows `Social Media Connector` on Meta consent;
- the current contract technically supports a Vitreum-owned Meta OAuth app through Zernio via `oauthAppId`, but Vitreum deliberately leaves that capability unused while avoiding Meta App Review is required.

Therefore the selected product uses Zernio's provider-managed OAuth app as the strongest no-App-Review white-label/transport boundary. Exact Vitreum identity on Meta's consent screen is intentionally not a production requirement.

## 35. Known non-core HookMyApp differences

Current Zernio parity work preserved several provider-specific differences that are not blockers for the current product core, including items such as:

- persistent Instagram menu behavior;
- native own-post `MEDIA_SHARE` variant;
- heart sticker;
- a post-publication comment toggle path;
- different rate-limit/billing shapes.

If one becomes a product requirement, evaluate that feature specifically. Do not re-open the entire provider decision without requirement-changing evidence.

## 36. Procurement/compliance

Current public Zernio material describes:

- self-service paid usage;
- SOC 2 Type II / GDPR materials through its trust/compliance surface;
- optional enterprise/commercial track;
- no Instagram-specific KYC for ordinary social connection;
- KYC requirements are relevant to regulated telecom/number products, not ordinary Instagram connection.

Legal/procurement production checklist still includes:

- accept/review DPA and subprocessor list;
- confirm contract/SLA tier selected by Vitreum;
- confirm data residency/transfer terms needed by target customers;
- review incident/support terms;
- validate current trust artifacts before enterprise sales claims.

## 37. Migration/lock-in boundary

Vitreum must remain able to replace the provider later.

Never make Zernio IDs the customer identity.

Maintain provider-neutral domain contracts around:

- connect/reconnect;
- health;
- messages;
- comments;
- publishing;
- analytics;
- events;
- actions.

Provider-specific metadata can be stored in adapter tables/JSON fields but must not leak into core product identifiers.

If migration is ever required:

1. keep Vitreum user identity;
2. connect the same Instagram account through the replacement provider;
3. verify `platformUserId`;
4. bind new provider resources;
5. switch event/action adapter;
6. preserve Vitreum domain history independently.

## 38. Live acceptance summary

### Connection/identity

- account one connect — LIVE_PROVEN;
- disconnect/reconnect — LIVE_PROVEN;
- logout without disconnect — LIVE_PROVEN;
- product login while disconnected — LIVE_PROVEN;
- account two isolated connect — LIVE_PROVEN;
- cross-tenant isolation — LIVE_PROVEN;
- stale provisional profile recovery — LIVE_PROVEN.

### Messaging

- existing inbox read — LIVE_PROVEN;
- fresh inbound DM — LIVE_PROVEN;
- outbound reply — LIVE_PROVEN;
- mark read — LIVE_PROVEN;
- reaction — LIVE_PROVEN;
- Seen/read event path — LIVE_PROVEN.

### Comments

- read/list — LIVE_PROVEN;
- public reply — LIVE_PROVEN;
- private reply — LIVE_PROVEN;
- hide/unhide — LIVE_PROVEN;
- delete — LIVE_PROVEN;
- fresh `comment.received` on current final webhook — LIVE_PROVEN; event `bd7cc957-39bd-41b5-8c4d-22205043f34e`, routed to `vitreum_1`; QA comment removed afterward.

### Publishing

- image — LIVE_PROVEN;
- Reel — LIVE_PROVEN;
- Story — LIVE_PROVEN;
- carousel — LIVE_PROVEN.

### Events

- signature verification — LIVE_PROVEN;
- dedupe/persistence — LIVE_PROVEN;
- routing — LIVE_PROVEN;
- SSE UI delivery — LIVE_PROVEN;
- account lifecycle — LIVE_PROVEN;
- messaging lifecycle — LIVE_PROVEN;
- no current polling loop — LIVE_PROVEN.

## 39. Final product fit

For the current Vitreum Admin / Coach-first-party / Content-delivery / Publishing / Measure transport needs, Zernio is accepted as the final provider.

This does not mean every possible Instagram feature exists or that every future social feature should be forced through Zernio.

The decision means:

- current required provider boundary is covered;
- the implementation model is production-worthy after replacing PoC storage with production persistence/security controls;
- the provider is no longer under bake-off against HookMyApp;
- HookMyApp remains preserved reference material;
- only genuinely new requirements should re-open a capability question.

## 40. Production-unknown closure — FINAL

The five previously explicit unknowns now have evidence-backed dispositions.

### 40.1 Verify OTP unit price

**PUBLICLY UNSPECIFIED, implementation decision closed.** Current OpenAPI proves every accepted Verify delivery bills a separate Zernio verification fee, with SMS/Meta costs layered as applicable. Current public pricing/docs/OpenAPI expose no numeric per-verification rate. Authenticated usage/billing reports Verify as a separate product family but this QA team has zero Verify usage, so no line item exists from which to derive a unit charge. No billable OTP was sent. Enable Verify only after a published rate, explicit owner-approved billed test, or written commercial confirmation. See `ZERNIO_KNOWLEDGE/notes/VERIFY_PRICING_AND_BRANDING_CLOSURE.md`.

### 40.2 Fresh comment webhook

**LIVE_PROVEN.** A fresh `vitreum_2` comment on a `vitreum_1` post generated signed routed `comment.received` event `bd7cc957-39bd-41b5-8c4d-22205043f34e` on the current final webhook. The decrypted payload matched the exact QA text. The comment was deleted after evidence capture.

### 40.3 Forced upstream token revocation

**LIVE_PROVEN.** Removing Social Media Connector from Instagram Apps and websites invalidated the token immediately from Zernio health (`status=error`, `tokenStatus.valid=false`, `needsReconnect=true`, issue `Access token was invalidated by Meta`). No immediate `account.disconnected` arrived solely from Meta removal, consistent with Zernio documentation that disconnect notifications are best-effort. This proves production needs health reconciliation in addition to event-first lifecycle processing. QA was restored to the same Profile, same Zernio account id and same Instagram platformUserId, and a new signed `account.connected` event was late-bound. Both QA accounts finished healthy/token-valid. A free-tier/no-card `reconnectAccountId` request returned typed `402 PAYMENT_REQUIRED`; the adapter passed the parameter correctly. See `REVOCATION_COMMENT_ACCEPTANCE.md`.

### 40.4 Session, abuse, retention and database policy

**CLOSED AS PRODUCTION BASELINE.** Current password login is treated as AAL1-like. NIST SP 800-63B-4 supplies a maximum ordinary overall reauthentication baseline of 30 days; AAL1 inactivity timeout is not required, so Vitreum does not invent a shorter one by default. Sessions are server-side opaque-token records, rotated on authentication/reauth/privilege change and immediately revocable. OWASP-aligned credential-stuffing defenses are adaptive/account-aware and avoid a remotely weaponizable permanent fixed lockout. PostgreSQL transactional uniqueness protects social/provider identity. Encrypted raw provider webhook envelopes retain for 90 days, aligned to Zernio's current provider-log evidence window, then raw content is purged while minimal dedupe/audit metadata remains; normalized product data follows customer/product deletion policy. Full policy: `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md` and `PRODUCTION_SECURITY_DATA_POLICY.md`.

### 40.5 Vitreum name on Meta consent / BYO app

**CURRENT PUBLIC ZERNIO CONTRACT: CUSTOM OAUTH APP EXISTS, BUT IS NOT THE SELECTED PRODUCTION MODE.** The October live default path proves that provider-managed Instagram consent identifies `Social Media Connector`. Current Zernio contract also exposes Instagram custom OAuth apps through `oauthAppId`, but a Vitreum-owned Meta app serving arbitrary SaaS customers would require the needed permissions/features at Advanced Access and therefore Meta App Review/permission approval. The owner explicitly prefers avoiding that process. The current Vitreum Zernio workspace has zero custom OAuth apps registered by design; keep `ZERNIO_OAUTH_APP_ID` unset and use Zernio's provider-managed app. Zernio-hosted connect screens may still be branded Vitreum and use a custom connect domain. `headless=true` remains selection UX, not app ownership.

There are no remaining implementation ambiguities in these five areas. The only unresolved value is an external commercial number — Verify's unpublished unit fee — and the production behavior for that is explicitly disabled/not assumed until authoritative pricing exists.

## 41. Phase 1C provider freeze reaffirmation — 2026-11-20

**Decision: Zernio remains the selected official Phase-1 social transport provider. Hermoso is not selected.**

This is a deliberate post-Hermoso requalification freeze, not a carry-forward assumption. The decision uses the completed Hermoso Phase 1B-R live matrix plus a 2026-11-20 refresh of current official/provider evidence.

### Go reasons for Zernio

- The preserved live acceptance is materially stronger on the exact Vitreum Admin boundary: two-tenant isolation, fresh inbound/outbound DM lifecycle, comment reply/moderation, image/Reel/Story/carousel publishing, signed event routing/dedupe, disconnect/reconnect, forced upstream revocation and safe recovery are already LIVE_PROVEN.
- Current official Zernio public procurement evidence is stronger: a public DPA applies automatically, a public subprocessor register exists, and the Trust Center reports SOC 2 Type II and GDPR compliance with report access available through the portal.
- The supported SaaS boundary remains cleaner for Vitreum: the product owns its UI and domain model, while Zernio stays server-side transport. No Zernio dashboard is required in the tested Instagram connection flow.
- Zernio's profiles/account mapping already have live two-tenant proof and fit the provider-neutral identity model without making provider IDs product identity.
- Existing operational evidence for signed webhooks, redelivery, logs, idempotency, reconnect and typed failure handling reduces production risk relative to an unproven migration.

### No-go reasons for Hermoso

- Hermoso did not beat the Zernio baseline on live Admin evidence: fresh DM event/reply, controlled comment moderation, second-tenant isolation and Instagram lifecycle/revocation remained blocked in Phase 1B-R.
- Hermoso's partner flow is valid for SaaS use, but the customer connect path identifies Hermoso, requires the end customer to accept Hermoso Terms/Privacy, and makes that end customer a Hermoso user.
- Hermoso's current Terms explicitly provide no uptime commitment or service-level agreement unless separately contracted.
- No public Hermoso production DPA, named subprocessor register, or SOC 2/ISO attestation was established in the current official-material review.
- Hermoso's lower public base price is meaningful but does not compensate for the evidence/procurement/operational gaps above.

### Community action boundary — do not overclaim the official provider

The provider freeze does **not** mean Zernio officially satisfies every Community action.

- Instagram post/comment Like exists in the current Zernio contract only as a **limited release** requiring Facebook Login, `instagram_manage_engagement`, and provider-app eligibility; non-allowed accounts receive a provider beta restriction. Treat this as provider-blocked/not-GA until Vitreum has explicit usable access.
- Arbitrary external top-level Instagram Comment is not part of the proven Zernio Admin boundary.
- Instagram Follow/Unfollow is not exposed as a proven official Zernio write.
- Therefore LIKE / COMMENT / FOLLOW remain mandatory Vitreum product actions, and any action not reliably available through the selected official provider must be handled later by the separately authorized, narrowly isolated fallback. The fallback must never replace Zernio for DM, publishing, Stories, analytics, events or account lifecycle.

### Frozen provider-neutral adapter contract

Vitreum domain logic MUST depend on provider-neutral contracts, not Zernio resource identity:

```text
ActionIntent / SocialCommand
  -> Vitreum tenant authorization + policy + durable state
  -> OfficialSocialProvider adapter
     -> connect / reconnect / disconnect / health
     -> inbox / conversation history / reply
     -> comments / moderation
     -> publish / schedule / Story
     -> analytics / insights
     -> signed events / reconciliation
     -> supported engagement actions
  -> normalized result / typed provider error
  -> audit + outcome
```

Binding rules:
- `platformUserId` remains the canonical external Instagram identity.
- Provider profile/account IDs stay in adapter/provider-mapping state only.
- No provider dashboard, MCP, CLI or hosted UI is a runtime product dependency when REST/API/webhook primitives exist.
- No silent dual-write or runtime provider roulette.
- A future provider migration must reconnect the same platform identity, bind new provider resources, switch the adapter, and preserve Vitreum domain history.
- Private/mobile fallback is a separate adapter used only for explicitly unsupported official Community actions.

### Current official refresh used for this freeze

- Zernio: current API docs/changelog, Instagram platform docs, pricing, public DPA, public Trust Center/subprocessor material, GitHub organization/SDK surface, and public request/roadmap evidence.
- Hermoso: current REST/partner docs, pricing, Terms, Privacy, and current GitHub CLI/MCP repository.
- Community/public request evidence was used only to validate current edge availability (not as a substitute for official contract/live proof).

## 42. Primary official sources

- https://docs.zernio.com/
- https://docs.zernio.com/pricing
- https://docs.zernio.com/multi-tenant
- https://docs.zernio.com/guides/rate-limits
- https://docs.zernio.com/guides/connecting-accounts
- https://docs.zernio.com/platforms/instagram
- https://docs.zernio.com/webhooks
- https://docs.zernio.com/logs/list-logs
- local current OpenAPI snapshot: `ZERNIO_KNOWLEDGE/sources/openapi.yaml`
- local docs snapshot/indexes under `ZERNIO_KNOWLEDGE/`

Security/auth standards used for production decisions are cited in `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`.

