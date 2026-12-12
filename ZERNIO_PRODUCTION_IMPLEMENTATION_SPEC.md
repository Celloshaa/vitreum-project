# Zernio Production Implementation Specification for Vitreum

Status: **PRODUCTION CONTRACT / IMPLEMENTATION AUTHORITY**  
Provider: **Zernio — final selected provider**  
Companion business/capability authority: `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md`

This document tells an implementation agent what to build. It intentionally separates product-domain state from provider state and replaces PoC-only encrypted-file persistence with a production design.

## 0. Non-negotiable architecture rules

1. Zernio is transport/control-plane infrastructure, not product identity.
2. `Instagram platformUserId` is the canonical external identity for an Instagram-linked Vitreum user.
3. One current Vitreum Instagram user gets one canonical Zernio Profile and one canonical Instagram Account.
4. Provider lifecycle state comes from signed provider events; reads are for hydration, explicit action and recovery/reconciliation.
5. No periodic status polling loop.
6. No unsupported provider frontend/internal endpoints.
7. Use the official Zernio SDK/OpenAPI; do not maintain a duplicate handwritten transport.
8. No provider API key or webhook secret in the browser/mobile app.
9. Logout and Instagram disconnect are different product operations.
10. HookMyApp is historical/reference only and is not a runtime fallback.
11. Do not invent local caps/timeouts/retry budgets that contradict or silently narrow provider/standard behavior.
12. All destructive/provider-changing actions are tenant-authorized and idempotent where the provider contract supports idempotency.

## 1. Production components

```text
Browser / mobile
      |
      v
Vitreum application API
      |
      +-- Auth/session service
      +-- Provider identity/binding service
      +-- Admin/Coach/Content/Measure domain
      +-- Action dispatcher
      |
      +--> PostgreSQL
      +--> durable job/event worker
      |
      +--> Zernio official SDK/API
      |
Zernio signed webhook
      |
      v
Webhook ingress -> transaction -> event projection/outbox -> workers/SSE
```

Cloudflare/reverse proxy may terminate public HTTPS, but must not become a second application-state authority.

## 2. PostgreSQL schema

Use PostgreSQL or an equivalent relational database with transactional uniqueness semantics. Names below are canonical recommendations.

### 2.1 `users`

- `id uuid primary key`
- product profile fields
- `created_at timestamptz not null`
- `deleted_at timestamptz null`

Do not put provider account IDs directly on the user row as the only mapping.

### 2.2 `external_identities`

Purpose: stable social identity independent of transport provider.

Columns:

- `id uuid primary key`
- `user_id uuid not null references users(id)`
- `platform text not null` — current value `instagram`
- `platform_user_id text not null`
- `username text null` — display only
- `display_name text null`
- `created_at timestamptz not null`
- `updated_at timestamptz not null`

Constraints:

- `unique(platform, platform_user_id)`
- index `(user_id, platform)`

### 2.3 `provider_profiles`

- `id uuid primary key`
- `user_id uuid not null references users(id)`
- `provider text not null` — `zernio`
- `provider_profile_id text not null`
- `state text not null` — provisional/active/orphaned/deleting/deleted as product projection
- `created_at`
- `updated_at`

Constraints:

- `unique(provider, provider_profile_id)`
- one canonical active Zernio profile per current Instagram user enforced transactionally/application invariant.

### 2.4 `provider_accounts`

- `id uuid primary key`
- `user_id uuid not null`
- `external_identity_id uuid not null`
- `provider_profile_row_id uuid not null`
- `provider text not null`
- `platform text not null`
- `provider_account_id text not null`
- `connection_state text not null`
- `provider_username text null`
- `last_health_status text null`
- `last_health_checked_at timestamptz null`
- `connected_at timestamptz null`
- `disconnected_at timestamptz null`
- timestamps

Constraints:

- `unique(provider, provider_account_id)`
- prevent two active canonical rows for same user/platform/provider.
- provider account binding must point to the same Vitreum user as the external identity/profile.

### 2.5 `provider_connection_attempts`

- `id uuid primary key`
- `browser_session_id uuid/null`
- `user_id uuid/null`
- `provider text not null`
- `platform text not null`
- `expected_profile_id text not null`
- `reconnect_account_id text null`
- `state text not null`
- `started_at timestamptz not null`
- `completed_at timestamptz null`
- `failure_code text null`
- `provider_request_id text null`
- `correlation_nonce_hash text not null`

Never store OAuth codes/tokens in long-lived attempt records.

### 2.6 `provider_webhook_events`

- `event_id text primary key`
- `provider text not null`
- `event_type text not null`
- `provider_account_id text null`
- `provider_profile_id text null`
- `user_id uuid null`
- `occurred_at timestamptz null`
- `received_at timestamptz not null`
- `signature_verified boolean not null`
- `raw_payload_ciphertext bytea/null`
- `projection_state text not null`
- `routed_at timestamptz null`
- `last_projection_error_code text null`

The primary key is the provider event ID. Insert-on-conflict is the dedupe gate.

### 2.7 `provider_event_audit`

Minimal long-lived metadata:

- provider event ID;
- event type;
- tenant/user ID;
- provider account ID;
- received time;
- projection result;
- no raw message/comment body after raw-retention purge.

### 2.8 `authenticators`

Current password adapter:

- `id uuid primary key`
- `user_id uuid not null`
- `type text not null` — password, future passkey, future verify_phone
- `login_identifier_normalized text null`
- `password_hash text null`
- `phone_e164 text null`
- verification/binding metadata
- timestamps
- disabled/revoked timestamp

Constraint: normalized product login identifier unique when active.

### 2.9 `sessions`

- `id uuid primary key`
- `user_id uuid not null`
- `secret_hash bytea not null unique`
- `created_at timestamptz not null`
- `authenticated_at timestamptz not null`
- `last_activity_at timestamptz not null`
- `reauthenticated_at timestamptz not null`
- `revoked_at timestamptz null`
- `revocation_reason text null`
- device/browser risk metadata as justified

Cookie carries only an opaque random secret/handle. Store a one-way server-side representation of the usable session secret.

### 2.10 `security_events`

Structured authentication/security audit:

- login success/failure;
- password setup/reset;
- reauthentication;
- logout/session revocation;
- authenticator changes;
- suspicious/risk challenge decisions;
- provider identity mismatch;
- webhook signature failure.

Never store attempted plaintext passwords.

### 2.11 Domain tables

Messages/comments/posts/analytics remain product-domain records, not raw provider-event blobs.

Each domain row includes:

- Vitreum tenant/user ownership;
- provider/platform external IDs as alternate keys;
- timestamps;
- provider raw extensions only where a real consumer exists.

## 3. Transactional binding algorithm

On successful first connect:

1. Begin DB transaction.
2. Lock/select by `(platform='instagram', platform_user_id)`.
3. If identity exists:
   - use its existing Vitreum user;
   - do not create a duplicate user.
4. Else create Vitreum user + external identity.
5. Validate provider Profile and Account belong to expected connect attempt.
6. Upsert provider profile/account mapping.
7. Reject if provider account is already bound to a different user.
8. Mark attempt completed.
9. Commit.
10. Rotate/issue product session.
11. Late-bind any persisted unrouted account events that fall within the valid connection attempt boundary.

No browser callback query alone may skip provider verification.

## 4. Signup/connect state machine

States:

- anonymous
- preparing
- authorizing
- callback_received
- reconciling
- connected
- failed
- canceled

Provider truth and browser UX are separate.

A browser can be at "callback_received" while the signed provider event has already arrived. Persist both facts and reconcile by account/profile identity.

## 5. Stale provisional Profile recovery

Only apply when all are true:

- connect belongs to an anonymous/new-user attempt;
- stored Profile is provisional;
- provider explicitly returns `profile_not_found`;
- no canonical authenticated Vitreum user mapping depends on that Profile.

Then:

1. clear local provisional Profile reference;
2. clear its profile-create idempotency key;
3. persist the corrected attempt state;
4. create a new provisional Profile;
5. continue the same explicit connect action.

Never turn this into a catch-all retry-on-404 rule.

## 6. Webhook ingress transaction

For each request:

1. Read raw body bytes.
2. Require provider signature header.
3. Compute HMAC-SHA256 with endpoint secret.
4. Constant-time compare.
5. Reject invalid signature.
6. Parse JSON only after signature success.
7. Extract canonical event ID/type.
8. Begin DB transaction.
9. Insert event ID/raw encrypted envelope with `ON CONFLICT DO NOTHING`.
10. If duplicate, commit and return 2xx.
11. Resolve account/profile mapping when possible.
12. Apply only deterministic projection needed to establish product/provider state.
13. Write outbox/work item for expensive downstream processing.
14. Commit.
15. Return 2xx within provider's delivery deadline.
16. Background workers perform non-ingress work.

Do not call AI models inside the webhook response path.

## 7. Provider webhook retry ownership

Zernio owns webhook delivery retry timing.

Current official delivery contract:

- 7 total attempts;
- provider-defined backoff;
- dead-letter after terminal failure;
- redelivery available;
- 2xx within 5 seconds is success.

Vitreum must not create a competing request-level provider-delivery retry scheduler.

Its own durable worker may retry **internal processing** using an idempotent job/outbox design, but internal retry policy is separate from re-requesting provider side effects.

## 8. Event-first read policy

No periodic provider-status polling.

Allowed:

- initial authenticated page hydration;
- explicit "Check connection"/repair action;
- recovery after inconsistent provider response;
- event-triggered refresh of a read model;
- operational/manual diagnostics.

For missed lifecycle protection, prefer:

- provider webhook logs/redelivery;
- durable event store;
- explicit reconciliation jobs initiated by evidence/incident;
- current account health read when the user opens the connection surface.

If a future production requirement adopts a scheduled health reconciliation recommended by provider docs, record that as an explicit architecture change with its provider basis; do not smuggle it in as an arbitrary timer.

## 9. Session assurance target

The current product password login is a single-factor authenticator and should be treated as an AAL1-like product session until a second factor/passkey is added.

Use current NIST SP 800-63B-4 as the timing authority:

- AAL1 definite overall reauthentication timeout: no more than 30 days.
- AAL1 inactivity timeout is optional.

Production Vitreum baseline:

- **overall reauthentication: 30 days maximum** for ordinary customer sessions;
- no invented shorter inactivity timeout for ordinary AAL1 sessions unless product risk requires one;
- explicit logout revokes immediately;
- password/authenticator change revokes or rotates relevant sessions;
- high-risk/privileged actions may require step-up/reauthentication independent of ordinary page access;
- if Vitreum later moves the customer session to AAL2, enforce the then-current NIST AAL2 limits (current SP 800-63B-4: 24h overall, 1h inactivity).

Why this is not arbitrary: the ceiling comes from the current NIST assurance standard and matches the actual current authenticator strength.

Do not claim AAL2 while only username/password is required.

## 10. Session cookie

Cookie:

- Secure;
- HttpOnly;
- SameSite=Lax by default for normal first-party web UX;
- Path=/;
- host-only unless a documented cross-subdomain requirement exists;
- no usable identity/provider credential in cookie contents.

Rotate token:

- after authentication;
- after reauthentication;
- after privilege/role elevation;
- after recovery from suspected fixation.

Server enforces reauthentication timing; client cookie expiration is not the security authority.

## 11. CSRF

State-changing browser requests:

- exact allowed Origin validation;
- SameSite cookie;
- for cross-origin architecture, add synchronizer/double-submit CSRF token as appropriate.

Provider webhook endpoints are not CSRF endpoints; they authenticate by HMAC signature.

## 12. Password storage

Use maintained Argon2id implementation/default policy. Store only hash/verifier.

Rules:

- normalize login identifier separately from password;
- do not normalize or mutate password content;
- support library `needs_rehash` migration;
- use a dummy hash path for nonexistent users to reduce obvious username timing differences;
- no plaintext password logs/analytics.

## 13. Login abuse control

OWASP requires login throttling/account-aware defenses and warns against DoS-prone fixed lockout.

Production policy:

1. Do not rely on IP-only blocking.
2. Track failed authentication against the account/login identifier plus risk signals.
3. Use progressive friction rather than a permanent fixed lock:
   - risk/challenge escalation;
   - temporary adaptive delay/challenge;
   - recovery path remains available.
4. Use Cloudflare/edge managed bot and abuse signals for broad automation pressure.
5. Require additional challenge/step-up for materially suspicious login context when available.
6. Log and alert authentication failures and abnormal distributed patterns.
7. Never compile a magic global "N failures forever" constant into domain logic.
8. Thresholds used by WAF/risk engines are deployment security policy and must be observable/configurable; tune from attack telemetry and false-positive data.

This follows OWASP Authentication and Credential Stuffing guidance without creating a product identity lockout that attackers can weaponize for denial of service.

## 14. Future MFA/passkeys/Verify

Preferred security upgrade path:

- offer passkey/WebAuthn or another phishing-resistant authenticator;
- optionally add Zernio Verify phone OTP as recovery/secondary factor if economics/product fit justify it.

Do not replace provider-independent login with repeated Instagram OAuth.

## 15. Event retention policy

Separate content from operational evidence.

### Raw provider webhook envelope

Retain encrypted raw payload for **90 days**, aligned to Zernio's current documented activity-log retention window.

Rationale:

- enough time to correlate local incident evidence with provider logs;
- avoids indefinite retention of message/comment bodies solely for debugging;
- not an arbitrary number: it follows the provider's own available operational evidence window.

After 90 days:

- remove raw payload ciphertext;
- keep minimal event audit metadata needed for dedupe/security/history.

### Minimal provider event audit

Retain:

- event ID;
- type;
- provider/account/tenant references;
- timestamps;
- signature/projection result;
- no raw message/comment text.

Retention follows the Vitreum security/audit policy and can remain with the customer record because it no longer contains the full communication payload.

### Canonical customer/domain data

Messages, comments, posts, analytics and workflow history are retained because they are product data, not because they arrived in a webhook.

Baseline:

- retain while the customer account/workspace is active when needed by the product;
- delete/anonymize on workspace/account deletion according to the product deletion policy and legal obligations;
- do not apply the 90-day raw-event TTL to canonical customer data automatically.

### Security events

Retain according to Vitreum security/legal requirements; keep payloads minimized.

## 16. Dedupe retention

The webhook `event_id` primary-key/audit row may remain after raw payload purge.

This avoids accepting an old provider redelivery/replay as new without retaining the sensitive body.

If privacy policy later requires full deletion of an event ID, the provider's maximum practical redelivery/log horizon must be considered before deleting the dedupe key.

## 17. Provider logs

Current Zernio unified activity logs are documented as retained 90 days.

Do not treat provider logs as Vitreum's only audit store.

Use them for:

- request ID correlation;
- webhook attempt diagnosis;
- provider-side status/body evidence;
- support incident evidence.

## 18. Action authorization

Every action:

1. authenticate Vitreum session;
2. load tenant/user;
3. authorize product capability;
4. load canonical provider mapping owned by that tenant;
5. construct provider-neutral `ActionIntent`;
6. adapter maps to official SDK;
7. persist result/correlation;
8. final asynchronous provider truth comes from signed event when the action has such an event contract.

Never accept arbitrary browser-supplied `accountId` as authorization.

## 19. Idempotency

For provider operations with documented idempotency support:

- derive/store a stable action idempotency key per Vitreum command;
- retries of the same product command reuse that key;
- a different payload must not reuse the same key.

For operations without provider idempotency:

- product command table/outbox must prevent accidental duplicate execution;
- reconciliation reads determine whether a timed-out operation actually completed before repeating a mutation.

## 20. Rate-limit handling

Zernio global/team limit is provider-owned and dynamic by connected-account tier.

On every relevant response:

- inspect rate-limit metadata;
- on 429 obey provider `Retry-After`;
- queue product work when immediate execution cannot proceed;
- do not spin;
- do not create a second stricter hardcoded global cap.

Fairness:

- scheduler/workers should prevent one tenant from consuming the entire shared pool;
- implement fair queueing by tenant/workload;
- capacity derives from observed provider headers/current documented tier, not a copied static number.

## 21. Internal job system

Use a durable DB-backed queue/outbox or production queue service.

Jobs should contain:

- Vitreum command/action ID;
- tenant/user ID;
- provider mapping reference;
- operation type;
- idempotency key if applicable;
- payload reference, not unnecessary secret copies;
- attempt/diagnostic state.

Do not use an arbitrary in-memory bounded queue as the source of truth.

## 22. Connection health

Primary:

- signed `account.disconnected`;
- provider lifecycle events.

Secondary/recovery:

- account health read on initial connection surface hydration;
- explicit user check;
- operator/incident reconciliation.

If later implementing scheduled reconciliation, make it a documented explicit production control based on provider recommendation and measured need, separate from normal UI polling.

## 23. Controlled reconnect

When connection needs reauthorization:

- keep the Vitreum user;
- keep external Instagram identity;
- reuse canonical Profile;
- use exact reconnect semantics/account identity guard;
- user authorizes;
- verify resulting `platformUserId` matches expected identity;
- project signed lifecycle event;
- rotate transport state without changing product identity.

If a different Instagram identity is authorized, fail closed and present an explicit product choice rather than silently moving the user.

## 24. Token revocation

Production expected behavior:

- Meta/customer revocation eventually makes Zernio account health error/needsReconnect and/or emits `account.disconnected`;
- Vitreum marks the provider connection unavailable but keeps the product user/session;
- Admin/Publishing actions requiring Instagram fail with typed "reconnect required" state;
- reconnect is user-driven and restores the same identity.

The controlled QA revocation test and exact observed events are appended after closure work.

## 25. Publishing jobs

Persist a Vitreum publishing job independent of provider post IDs.

States:

- created;
- provider_submitted;
- processing/scheduled as applicable;
- published;
- partial;
- failed;
- canceled when supported.

Signed provider post events update final delivery state. Browser request success alone is not final publish truth when provider processing remains asynchronous.

## 26. Messaging window/policy

Store enough upstream conversation/message timestamps/context to determine whether an action is allowed, but do not recreate Meta policy with guessed constants when provider/Meta returns authoritative eligibility errors.

The product UI should represent:

- normal response available;
- tagged/special response available when permission exists;
- reconnect/policy action required;
- provider rejection with safe reason.

## 27. Production secrets

Use a managed secret store/KMS.

Separate secrets:

- master Zernio API key;
- optional profile-scoped keys;
- webhook signing secret;
- DB credentials;
- session-secret hashing/encryption keys;
- any external auth provider secrets.

Rotation must not require a customer rebind unless the provider contract requires it.

## 28. Master vs profile-scoped provider keys

MVP production can use the master/team key in server-only infrastructure with strict tenant mapping.

Profile-scoped provider keys are optional defense in depth:

- reduces blast radius of an adapter authorization bug;
- useful for isolated worker execution.

Tradeoff:

- more secret lifecycle/storage/rotation complexity;
- master/admin credential still needed for provisioning/team-wide operations.

Do not use multiple API keys to try to bypass rate limits.

## 29. Database isolation

Every customer-domain query is tenant-scoped.

Recommended defense:

- service-layer tenant ownership checks;
- relational FKs/unique constraints;
- optional PostgreSQL Row-Level Security after application model is stable;
- background jobs carry immutable tenant ownership;
- provider account/profile mappings are resolved server-side.

Test cross-tenant negative cases explicitly.

## 30. Deletion

Product "Disconnect Instagram":

- disconnect exact provider account;
- wait/project signed lifecycle state;
- preserve Vitreum user and authenticator/session unless user separately logs out/deletes account.

Product "Delete Vitreum account/workspace":

- revoke product sessions;
- disable/delete product authenticators;
- disconnect/release provider resources according to provider contract and billing intent;
- delete/anonymize customer domain data per product/legal policy;
- delete provider binding records after necessary completion evidence;
- preserve only minimal legally/security-required audit facts.

## 31. Logging

Structured logs:

- no plaintext secrets;
- no password values;
- no OAuth codes;
- no full session cookie;
- avoid full DM/comment body in normal operational logs.

Use IDs/correlation and error codes.

## 32. Monitoring/SLOs

Vitreum internal SLOs are product decisions and must not blindly copy provider marketing uptime.

Monitor:

- public API availability;
- webhook signature/ingest success;
- queue delay;
- provider 429/5xx;
- provider account disconnect count;
- unrouted event backlog;
- event-to-projection latency;
- publish success latency/rate;
- message send success;
- reconnect conversion;
- DB/outbox health.

Provider SLA/uptime evidence is an external dependency input to Vitreum SLO/error-budget design.

## 33. White-label / OAuth-app production rule — updated 2026-11-24

Use only public documented Zernio connection and OAuth-app APIs.

Selected production mode:

- use Zernio's provider-managed OAuth app; the live-tested Instagram path may display `Social Media Connector` on Meta's consent surface;
- keep `ZERNIO_OAUTH_APP_ID` unset;
- keep Vitreum UI before/after OAuth and use Zernio white-label welcome/selection/closing screens plus an optional custom connect domain when helpful.

A Vitreum-owned Meta OAuth app through Zernio is a dormant future option only. For arbitrary SaaS customers it requires the relevant Meta permissions/features at Advanced Access, which puts Vitreum into Meta App Review/permission-approval operations. The no-review exception for app-role/internal users is not a production SaaS model.

Do not:

- reverse-engineer provider frontend endpoints;
- proxy/masquerade provider-owned OAuth callbacks in unsupported ways;
- pursue a Vitreum-owned Meta app while avoiding Meta App Review remains an owner requirement;
- confuse `headless` selection UX with OAuth-app ownership;
- import or synthesize Meta tokens through an undocumented path.

Custom Meta app credentials are not part of the selected runtime. The adapter retains `ZERNIO_OAUTH_APP_ID` only as dormant future capability.

## 34. HookMyApp coexistence policy

HookMyApp artifacts remain documentation/reference only.

Production code should not:

- fan out the same customer event to both providers by default;
- maintain a silent dual-write fallback;
- select providers dynamically without a new product decision.

The old HookMyApp PoC can remain isolated for historical evidence/regression comparison but is not part of the Zernio runtime graph.

## 35. Deployment topology

Target:

```text
Vitreum public HTTPS
  -> application/API
      -> PostgreSQL
      -> worker/outbox
      -> Zernio official SDK/API

Zernio webhook
  -> dedicated signed webhook endpoint
      -> PostgreSQL event transaction
      -> outbox/workers
```

The current `zernio.7x0.ir -> Cloudflare Tunnel -> uvicorn` PoC proves connectivity, not final deployment orchestration.

Production process supervision, database HA/backups and secret management belong to the target hosting platform.

## 36. Migration from PoC

1. Freeze current live acceptance evidence.
2. Introduce PostgreSQL schema.
3. Move encrypted-file users/provider mappings/events into migration tooling or regenerate non-user QA data as appropriate.
4. Keep `platformUserId` identity semantics unchanged.
5. Replace file session store with server-side session table.
6. Replace SQLite event table with PostgreSQL webhook/event/outbox transaction.
7. Keep action interfaces and official SDK adapter.
8. Add production observability.
9. Run contract/unit/integration tests.
10. Run one non-destructive real account smoke.
11. Do not repeat all destructive acceptance writes unless a change invalidates them.

## 37. Required automated tests

### Identity

- duplicate same `platformUserId` cannot create two users;
- same provider account cannot bind two tenants;
- username rename does not change identity;
- wrong account on reconnect fails closed.

### Sessions

- authentication rotates token;
- logout revokes;
- expired overall reauth rejected;
- revoked token rejected;
- Instagram disconnect does not revoke product session.

### Webhooks

- valid signature accepted;
- invalid/missing signature rejected;
- duplicate event id does not duplicate projection;
- event-before-binding late-binds correctly;
- cross-tenant account id cannot project into wrong user;
- raw payload purge does not remove minimal dedupe/audit row.

### Provider errors

- 429 obeys Retry-After path;
- explicit permanent errors do not blind retry;
- anonymous stale `profile_not_found` recovers exactly once through resource reconciliation;
- authenticated mapping `profile_not_found` does not create a replacement silently.

### Actions

- browser cannot act on another tenant's account id;
- same idempotent command cannot double-publish/send;
- Human and automation actors use same action transport.

## 38. Operational runbooks

Create/runbook sections for:

- account disconnected;
- OAuth callback failed;
- account identity mismatch;
- webhook endpoint disabled;
- webhook DLQ/redelivery;
- provider 429;
- provider 5xx;
- stale provisional Profile;
- publishing stuck/failed;
- message rejected by Meta policy;
- API key rotation;
- webhook secret rotation;
- DB/outbox recovery;
- customer delete/export.

## 39. Deployment readiness gate

Production cutover requires:

- PostgreSQL schema and transactional constraints;
- server-side sessions;
- standards-based auth/session policy;
- abuse controls;
- secret manager;
- webhook durable ingress/outbox;
- event raw-retention job;
- observability;
- runbooks;
- backup/restore test;
- provider pricing/contract reviewed;
- current OpenAPI/SDK version pinned/tested;
- final five ambiguity closures appended below.

## 40. External/standards authorities

Zernio:

- https://docs.zernio.com/pricing
- https://docs.zernio.com/multi-tenant
- https://docs.zernio.com/guides/rate-limits
- https://docs.zernio.com/guides/connecting-accounts
- https://docs.zernio.com/platforms/instagram
- https://docs.zernio.com/webhooks
- https://docs.zernio.com/logs/list-logs
- local OpenAPI snapshot `ZERNIO_KNOWLEDGE/sources/openapi.yaml`

Session/auth security:

- NIST SP 800-63B-4: https://pages.nist.gov/800-63-4/sp800-63b/
- NIST session management: https://pages.nist.gov/800-63-4/sp800-63b/session/
- OWASP Authentication Cheat Sheet: https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html
- OWASP Credential Stuffing Prevention: https://cheatsheetseries.owasp.org/cheatsheets/Credential_Stuffing_Prevention_Cheat_Sheet.html
- OWASP Session Management: https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html

## 41. Closure appendix — FINAL

### Verify

Current public contract does not state a numeric Zernio verification-fee rate. Do not enable Verify by assuming a rate or by mapping it to outbound-message pricing. Feature flag remains off until a published rate, explicit owner-approved billed acceptance, or written commercial confirmation.

### Fresh comments

Fresh `comment.received` is LIVE_PROVEN on the final webhook: event `bd7cc957-39bd-41b5-8c4d-22205043f34e`, correctly routed to account one. No implementation gap remains.

### Upstream token revocation

Instagram-side app removal is LIVE_PROVEN to make Zernio health immediately report invalid token/error/needs reconnect. Meta disconnect webhook notification is best-effort and did not arrive immediately in this test. Therefore implement event-first lifecycle plus explicit health reconciliation; never infer health from absence of an event. A later restore returned the same Zernio account id and healthy token. Handle provider `402 PAYMENT_REQUIRED` on reconnect as a typed billing/provisioning condition; never create hidden duplicate accounts to bypass it.

### Session/security/data/database

Implement the exact baseline in sections 2-18 and `ZERNIO_KNOWLEDGE/notes/PRODUCTION_SECURITY_DATA_POLICY.md`: PostgreSQL transactional identity, server-side opaque sessions, NIST AAL1-like 30-day overall reauthentication ceiling, adaptive OWASP-aligned login abuse controls, 90-day encrypted raw webhook retention followed by payload purge/minimal audit preservation, and product-governed retention of normalized customer data.

### Meta consent branding

Current Zernio Instagram contract supports a Vitreum-owned Meta OAuth app through `oauthAppId`, but Vitreum intentionally does not activate that mode because production customer onboarding must avoid Meta App Review. The selected mode is Zernio's provider-managed OAuth app; historical live acceptance showed `Social Media Connector` on Meta consent and that provider identity is explicitly acceptable. The current Vitreum workspace has zero custom OAuth apps by design. Direct token import remains undocumented/prohibited, and `headless` remains selection UX rather than app ownership.

### Production decision

The implementation may proceed without inventing any missing defaults from these five areas. Verify pricing remains an intentionally disabled external commercial dependency until its numeric rate becomes authoritative; it is not a blocker for the selected username/password baseline.

