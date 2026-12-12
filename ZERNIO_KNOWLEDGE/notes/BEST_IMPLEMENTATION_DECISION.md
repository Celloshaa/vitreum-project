# Vitreum × Zernio — Best Implementation Decision

Status: 2026-10-01. This document is the production-oriented architecture decision derived from current official Zernio contracts plus the live acceptance PoC.

## Decision

Use Zernio as an **API-first Instagram transport/control plane** under Vitreum. Do not use the Zernio Dashboard, CLI, MCP, CRM or provider AI as normal customer-runtime dependencies. Provider-native Workflows may be used only as bounded deterministic execution primitives when they materially improve transport reliability/durable waiting/platform handoff; Vitreum remains the source of Business Truth, RAG, policy, reasoning, state and audit.

### Canonical identity model

```
Instagram platformUserId
        ↓
Vitreum user
        ↓
Zernio profileId   (provider tenant container)
        ↓
Zernio accountId   (provider transport resource)
```

Only `platformUserId` is the external identity key for Vitreum. A username is display data and can change. Zernio account/profile IDs are provider-local infrastructure and must never become the product's customer identity.

The Vitreum product requirement is one Instagram account = one Vitreum user. Therefore use one Zernio profile per Vitreum user and one canonical Instagram connection in that profile. This is a safe subset even where current Zernio docs disagree about whether a profile may hold multiple accounts of the same platform.

## Signup

The first Instagram authorization is both connection and signup:

1. Browser has a Vitreum signup attempt/session.
2. Backend creates a provisional free Zernio profile.
3. Backend calls documented `GET /v1/connect/instagram` with:
   - `profileId`;
   - `loginMethod=instagram_login`;
   - `scopes=posting,analytics,comments,messaging`;
   - Vitreum-owned public `redirect_url`.
4. Backend returns only a Vitreum launch URL to frontend; frontend never receives the Zernio API key.
5. Launch redirects to Zernio's documented `authUrl`, currently direct Instagram.
6. Zernio handles Meta OAuth/token lifecycle.
7. Callback query is **not** sufficient authentication. Backend re-reads exact account under expected profile and requires healthy provider state.
8. Backend reads stable Instagram `platformUserId`.
9. Under an identity lock / unique database constraint, create or find the Vitreum user for that platformUserId.
10. Bind the canonical profile/account and issue/refresh the normal Vitreum authenticated session.

A relational production database should enforce UNIQUE(platform, platform_user_id), UNIQUE(provider, provider_account_id) and transactional user/provider binding. The encrypted-file store in the PoC is evidence code, not the final database design.

## Returning user

### Normal return

A valid Vitreum session authenticates the user. Do **not** force Instagram OAuth on every page visit. Instagram OAuth established the identity; Vitreum's normal secure session maintains login.

### Reauthorization / reconnect

When the user is known, always use their exact canonical `profileId` and `reconnectAccountId`. Zernio documents that reconnectAccountId protects against authorizing a different platform account and preserves the account/history when the same account reconnects.

### Cold login on a new browser/device

If Vitreum has no session, a pure one-click OAuth flow cannot know the canonical Zernio profile until Instagram reveals the identity after OAuth. The safe fallback is:

provisional profile -> OAuth -> platformUserId -> transactional reconciliation -> discard/adopt temporary transport.

This is functionally safe, but a temporary duplicate connected account can exist briefly. Because connected-account billing is account-day based, do not intentionally use this fallback as a high-frequency login mechanism.

Production optimization options, in order:
1. Persist normal Vitreum sessions so cold OAuth login is uncommon.
2. If product UX permits, accept an Instagram handle/user hint before OAuth, look up the canonical user, then use canonical profile + reconnectAccountId. OAuth still proves the identity; the hint itself authenticates nothing.
3. Keep provisional-profile fallback for unknown/new users and stale/renamed handles.

Do not build a shared transient "login profile": concurrent users and replacement semantics make it unsuitable for authentication isolation.

## OAuth / white-label

Use only public documented Zernio connect APIs. Never reverse-engineer or proxy a provider-internal frontend route.

Current maximum white-label without Vitreum Meta App Review:
```
Vitreum UI
 -> Instagram-owned authorization UI
 -> Meta app identity "Social Media Connector"
 -> Zernio registered callback internally
 -> Vitreum redirect/result UI
```

Updated 2026-11-24: current public Zernio contract supports a custom Instagram OAuth app selected by `oauthAppId`, but **Vitreum will not activate this path while avoiding Meta App Review is a requirement**. For arbitrary SaaS customers, a Vitreum-owned Meta app would need the required permissions/features approved for Advanced Access; the no-review exception only covers app-role/internal users and is not a production customer-onboarding model. The selected production path is Zernio's provider-managed OAuth app, with Vitreum UI before/after OAuth and optional Zernio white-label welcome/selection/closing screens branded Vitreum (and optionally on a Vitreum-owned connect domain). The Meta consent dialog itself may show the provider-managed app identity; historical live acceptance showed `Social Media Connector`, which is explicitly acceptable. Keep `ZERNIO_OAUTH_APP_ID` unset.

## Server truth and races

- Store Vitreum attemptId separately from provider request_id.
- Treat callback query parameters as correlation data.
- Verify exact provider profile/account server-side.
- Require account health before authenticating.
- Persist webhook events before business processing.
- Verify HMAC over the raw body using constant-time compare.
- Deduplicate by stable provider event id.
- Accept that `account.connected` may arrive before the browser callback; persist it unrouted and late-bind it once account->user mapping exists.
- Use provider request_id and stage for diagnostics.
- On duplicate OAuth callback / code replay, re-read account state instead of blindly retrying writes.

## Webhooks

Use one centralized Vitreum HTTPS endpoint for the environment. Do not create one tunnel or webhook endpoint per customer.

Current acceptance subscription:
- account.connected / account.disconnected
- message.received / message.sent / message.read
- reaction.received
- comment.received
- post.platform.published / post.platform.failed
- post.published / post.partial / post.failed
- analytics.synced

Production may subscribe to additional events only when a feature consumes them.

## API credentials

MVP:
- one master Zernio API key, server-side only, encrypted at rest;
- strict Vitreum mapping checks on every account/profile operation;
- no API key in browser, mobile app, logs, query string or customer DB response.

Hardening option:
- Zernio officially supports profile-scoped API keys.
- Per-profile keys can make cross-tenant provider access impossible even if application code supplies a wrong ID.
- This is useful defense-in-depth but adds secret lifecycle/storage complexity. It is not required for the release-week acceptance path.
- Master/team key remains necessary for provisioning and team-wide webhook/key administration.

## Provider surfaces

Runtime preference:
1. REST/API/official SDK
2. signed webhooks
3. OpenAPI contract

Operator/development only:
- CLI
- hosted MCP
- docs MCP
- Skills
- dashboard

Never shell out to CLI/MCP for normal customer requests when the REST contract exists.

## Billing-aware behavior

- Profiles are free: create them to model users/tenants.
- Connected accounts are the primary meter and are prorated by account-days.
- Disconnect unused/abandoned temporary connections quickly.
- Garbage-collect abandoned empty provisional profiles; profiles themselves cost $0, but stale active connections do.
- Do not repeatedly connect temporary duplicate accounts as an authentication heartbeat.
- Publish/read/analytics do not need product-side action metering for Zernio's account fee model; outbound messages have their own very low usage meter after the team free allowance.

## Cloudflare/runtime topology

Use a dedicated tunnel **only for development and initial live acceptance**, rather than sharing Developer's control-plane tunnel:

```
zernio.7x0.ir
  -> development-only Cloudflare Tunnel: zernio-connection-poc
  -> optional localhost-only TCP relay / existing Xray egress when the Runner's direct edge path is unstable
  -> 127.0.0.1:8787
  -> Vitreum Zernio FastAPI
  -> Zernio public API
```

This tunnel is test scaffolding, not product architecture. **Production Vitreum must never use or depend on Cloudflare Tunnel, `zernio.7x0.ir`, the local relay, or the PoC runtime.** Production callback/webhook URLs must terminate on normal production-grade publicly reachable hosting/ingress.

The same Developer Cloudflare API token may administer development DNS/tunnels. Never reduce, revoke, rotate, replace, or otherwise diminish its permissions merely for this PoC because other applications may depend on it. No Cloudflare permission change is required for the current development tunnel. The HookMyApp tunnel and Developer tunnel remain independent and unchanged.

## Why this is the preferred implementation

It follows Zernio's public multi-tenant model, removes the unsupported HookMyApp first-hop workaround, preserves Vitreum-owned UI/business logic, keeps provider secrets server-side, uses stable Instagram identity rather than provider resource IDs, handles webhook/callback races, and keeps migration possible because Vitreum's customer ID does not depend on Zernio.

## 2026-10-02 acceptance amendments

### Event-first provider truth

Provider lifecycle projection is now strictly event-first. Connect/disconnect commands do not become local provider truth merely because an API command returned successfully. Signed `account.connected` / `account.disconnected` events are persisted, deduplicated, projected to the Vitreum user, and then delivered to the UI over SSE. Reads remain valid for initial hydration, explicit user action, and recovery/reconciliation only. No periodic status polling exists.

A reconnect may reuse the same provider account id. When an `account.connected` event arrives before the browser callback, it is persisted unrouted and late-bound. Historical lifecycle replay during callback binding is restricted to the current OAuth attempt boundary (`connectStartedAt`) so an older disconnect event cannot overwrite a new connection.

### Product login decision for this PoC

Zernio Verify WhatsApp is a legitimate future authenticator adapter, but it is not a free sandbox login path. Current canonical OpenAPI states Verify is usage-based billing, requires a connected WhatsApp sender for WhatsApp delivery, bills a Zernio verification fee on an accepted send, and is also subject to Meta authentication-template charges. The shared WhatsApp sandbox is not documented as a free Verify sender.

Therefore the acceptance PoC uses a standard Vitreum username/password credential after first Instagram signup/binding. Passwords are Argon2id-hashed through `argon2-cffi` maintained defaults; only the hash is persisted in encrypted state. Login username is a separate credential identifier and never replaces Instagram `platformUserId` as the canonical Vitreum identity. Session cookies remain Secure/HttpOnly/SameSite and have no invented application TTL. Logout revokes only the Vitreum session and never disconnects Instagram. Disconnect never deletes the Vitreum user.

No Google login is included. Verify remains a later provider adapter if its real cost/availability becomes acceptable.

### Runtime topology cleanup

Development/initial-acceptance runtime is one managed uvicorn on `127.0.0.1:8787` plus the named Cloudflare tunnel serving `zernio.7x0.ir`; on this Runner a localhost-only TCP relay through the existing Xray proxy may be used to stabilize the tunnel's TCP/7844 edge path. The obsolete trycloudflare tunnel, old local Zernio runtime, and virtual WebAuthn helper were stopped. This runtime topology is explicitly non-production; production uses normal production-grade public ingress and must not inherit the tunnel or relay.

### Two-tenant acceptance closure

The preferred architecture has now passed a live two-tenant acceptance. `vitreum_1` and `vitreum_2` map to different Vitreum users, different Zernio profiles/accounts and different Instagram `platformUserId` values; both provider accounts are healthy. Each isolated product session displays only its own tenant. Account-two `account.connected` was signed, persisted and routed, and the current UI remains SSE/event-first with no periodic status polling.

The normal Meta 24-hour messaging path is also live-proven from a genuinely fresh `vitreum_2` inbound: signed `message.received` -> normal outbound reply -> mark-read -> reaction -> Seen, with signed `message.sent` and `message.read` events.

A provider-explicit recovery rule was added for anonymous signup only: `profile_not_found` on a stale provisional Zernio profile causes that stale local reference/idempotency key to be discarded and a fresh provisional profile to be created for the same user action. This is not a generic retry policy and does not apply to authenticated users.

For the current Vitreum Admin/Coach/Content/Publishing requirements tested here, the replacement acceptance gate is closed. Remaining documented differences (persistent Instagram menu, native own-post MEDIA_SHARE, heart sticker, post-publication comment-toggle, and rate-limit/billing tradeoffs) remain product/scale considerations rather than blockers for the current core scope.

### Final production-ambiguity closure

The remaining provider/production questions were closed on 2026-10-02 and are normative through the canonical production spec:

- **Fresh comments:** live `comment.received` event `bd7cc957-39bd-41b5-8c4d-22205043f34e` was signed, persisted and routed on the final webhook.
- **Upstream token revocation:** removing `Social Media Connector` in Instagram made account health immediately report an invalid Meta token and `needsReconnect`; no immediate Meta disconnect event arrived, matching Zernio's documented best-effort notification behavior. Therefore signed lifecycle events remain primary truth, with account-health reconciliation as the required secondary repair/detection path. The QA account was restored to the same Profile/account/platform identity and returned healthy.
- **Verify price:** the public contract documents a distinct verification fee but publishes no numeric per-send rate. Verify is not a default production authenticator until the commercial rate becomes authoritative.
- **Production session/security/data:** PostgreSQL transactional identity/event storage, server-side opaque sessions, NIST AAL1-like 30-day maximum overall reauthentication, adaptive OWASP-aligned abuse controls, and 90-day encrypted raw-webhook retention are the implementation baseline.
- **Branding/BYO — updated 2026-11-24:** the provider-managed default remains live-proven as `Social Media Connector`, but current Zernio contract now supports a Vitreum-owned Meta OAuth app registered in Zernio and selected by `oauthAppId`. Live read-only provider evidence confirms Instagram support; the current workspace has zero custom apps registered. Direct token import remains undocumented and prohibited.

Canonical authorities are now `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md`, `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md` and `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`; focused evidence is in `VERIFY_PRICING_AND_BRANDING_CLOSURE.md`, `REVOCATION_COMMENT_ACCEPTANCE.md`, and `PRODUCTION_SECURITY_DATA_POLICY.md`.

## 2026-11-24 provider-capability deepening amendment

- Zernio Profile `externalId` is a mandatory mapping to the stable Vitreum user/tenant identity before canonical provider binding is finalized.
- Explicit Connect/Reconnect uses provider reauthentication; known reconnects also send expected Instagram platform identity/username and canonical reconnect account id.
- Customer UX exposes Vitreum product surfaces, not raw provider administration.
- A typed owner/operator capability catalog and Provider Control Center view exist. The operator view remains unmounted until owner RBAC, step-up authentication and destructive-action approval are designed.
- Direct Zernio CLI/MCP are trusted-operator/break-glass tools. Normal product/runtime operations use typed SDK/API adapters with tenant context and audit.
- The provider capability inventory includes the current CLI/API surface across social publishing/inbox/analytics, automations/workflows, ads, usage/webhooks/logs, telephony/SMS/WhatsApp, commerce/CMS, creator campaigns, account settings and provider integrations.
- The ten currently relevant Instagram automation primitives are explicitly modeled: Comment-to-DM, Story Mention, Story Reply, Live Comment, referral/QR entry, Button/Postback, Wait for Reply, Repeat Policy, Contact Tags and Human Handover/Thread Control.
- Vitreum AI/RAG/policy decides actions and escalation. Provider Workflows/Thread Control are optional deterministic/platform-native execution primitives, not the intelligence graph.
- One Zernio Profile per Vitreum customer/tenant is the default SaaS model; provider usage/cost can be attributed per Profile even though provider billing and request rate limits are shared at Team scope. Vitreum must enforce fair per-tenant scheduling.
- Provider awareness is continuous: ingest the Zernio changelog/OpenAPI diff and `api.changelog.published` events into an owner drift monitor; classify changes before adopting them and never auto-enable a new mutation merely because the provider added it.
