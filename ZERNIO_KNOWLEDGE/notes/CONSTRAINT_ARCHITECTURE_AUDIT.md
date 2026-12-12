# Zernio Event-First Constraint Architecture Audit

Status: 2026-10-02, revalidated 2026-11-24. Scope: `poc/zernio_connection` development/initial-acceptance runtime only. HookMyApp is comparison evidence and was not modified. The Cloudflare Tunnel and any local relay described here are test scaffolding and are not production architecture.

## Result

The current Zernio PoC is event-first and contains no application-defined polling cadence, retry budget, request timeout, event TTL, queue ceiling, worker/concurrency ceiling, login-attempt ceiling, or provider-state refresh loop.

Provider state transitions are projected from signed Zernio lifecycle events. Browser reads are limited to initial hydration, explicit user actions, and recovery/reconciliation. The runtime uses the official `zernio-sdk`; Vitreum does not maintain a second HTTP transport.

## Constraint register

| Surface | Current behavior | Classification | Evidence / rationale |
|---|---|---|---|
| Provider transport timeout/retry/rate parsing | Delegated to official `zernio-sdk` | PROVIDER/SDK_OWNED | `poc/zernio_connection/zernio_client.py`; adapter only wraps SDK errors and provider reset/limit metadata. |
| Provider-state refresh cadence | None | NO_LOCAL_CONSTRAINT | UI has one EventSource and no `setInterval`/timer/focus/visibility status loop. |
| SSE wait duration | Indefinite until event/session revocation | EVENT_DRIVEN | Server waits on `asyncio.Condition` with no timeout. Logout/session rotation wakes waiters and revokes stream without polling. |
| Webhook authenticity | HMAC-SHA256 over raw body, constant-time compare | PROVIDER/SECURITY_REQUIRED | Signed Zernio webhook contract; `app.py` verifies before JSON projection/persistence. |
| Webhook dedupe | Stable provider event id | PROVIDER_REQUIRED | SQLite primary key is provider event id; duplicate deliveries do not re-project state. |
| Webhook retention TTL | None in PoC | NO_LOCAL_CONSTRAINT | No arbitrary event expiration/cleanup window is imposed. Production retention is an explicit product/data-governance decision. |
| Event queue/backlog ceiling | None in PoC | NO_LOCAL_CONSTRAINT | Durable SQLite log + cursor; no in-memory bounded queue or drop policy. |
| Browser EventSource reconnection | Browser standard behavior | STANDARD_OWNED | No local reconnect interval/backoff is specified. |
| Session lifetime | Browser session cookie; no app TTL/max-age | STANDARD/PRODUCT | Secure/HttpOnly/SameSite=Lax cookie. Logout/revocation is explicit; no invented expiration period. |
| Session/user/OAuth-attempt ids | Python `secrets` default entropy | STANDARD_LIBRARY_OWNED | `secrets.token_urlsafe()` / `token_hex()` called without local byte counts. |
| Password hashing | `argon2-cffi` `PasswordHasher()` maintained defaults | STANDARD_LIBRARY_OWNED | No local time/memory/parallelism values; automatic rehash follows library policy. |
| Login retry/lockout | No local attempt count | NO_ARBITRARY_CAP | Production abuse controls remain an explicit auth/security policy decision rather than an invented PoC threshold. Missing-user verification uses a dummy Argon2 hash to reduce username timing leakage. |
| CSRF | Exact same-origin validation on browser state-changing POSTs | STANDARD_SECURITY | Signed webhook endpoint is excluded because it uses provider HMAC rather than browser origin. |
| Recent-content count | 8 cards | PRESENTATION_ONLY | `RECENT_CONTENT_PREVIEW_ITEMS`; explicitly not an API/product cap. Other reads must page according to need. |
| File permissions | state dir 0700; secret files 0600 | STANDARD_SECURITY | Local least-privilege secret storage for acceptance evidence. |
| Cloudflare topology | one named **development-only** tunnel -> optional localhost Xray-backed TCP relay on this Runner -> 127.0.0.1:8787 | INFRASTRUCTURE / DEV_ONLY | No application timeout/rate/concurrency policy is introduced by Vitreum. The relay exists only because this Runner's direct TCP/7844 edge path is unstable. Production must never depend on Cloudflare Tunnel, `zernio.7x0.ir`, or the relay. |
| Zernio Verify OTP timings/attempt limits | Not reimplemented locally | PROVIDER_OWNED | Current OpenAPI defines Verify behavior; PoC defers Verify and does not clone provider TTL/resend/attempt policy. |

## Event-first proof

Live acceptance proof on 2026-10-02:

1. Development/initial-acceptance public runtime `https://zernio.7x0.ir` served from the current managed uvicorn on `127.0.0.1:8787`; this hostname/tunnel is not a production origin.
2. Initial browser network contained one explicit `/api/admin/instagram/status`, one `/api/admin/instagram/overview`, and one `/api/events/stream`; no repeating status request occurred.
3. A genuine historical Zernio `analytics.synced` event was redelivered with the official SDK/webhook redelivery contract. The request passed HMAC verification, persisted in the durable event table, routed to account one, crossed SSE, and caused exactly one UI overview refresh. No status-poll loop appeared.
4. The obsolete trycloudflare webhook used only for safe redelivery was deleted afterward; the active **development acceptance** webhook remains at `https://zernio.7x0.ir/api/zernio/webhook`. Production webhooks must terminate on the production hosting/ingress origin, never this tunnel.
5. Live account-one disconnect returned only `disconnect_requested`; local state did not change from the command response. The signed `account.disconnected` event then projected `connected=false`, unbound the provider routing entry, and reached the UI through SSE.
6. A later separate OAuth reconnect produced a signed `account.connected` event. The same Vitreum user was projected back to connected. Historical lifecycle replay is bounded by the current OAuth attempt's `connectStartedAt`, preventing stale older disconnect events from overriding a reconnect.

## Read policy

Allowed reads:
- initial page/session hydration;
- explicit user actions such as Check connection;
- explicit recovery/reconciliation after a provider/API inconsistency;
- event-triggered read models such as refreshing overview after `analytics.synced` or `post.*`.

Disallowed runtime pattern:
- periodic account/status polling used to discover provider state transitions.

## Verify-specific provider constraints

Current canonical OpenAPI documents Verify as usage-based billing. WhatsApp Verify requires a connected WhatsApp sender and bills a Zernio verification fee per accepted send; Meta authentication-template charges also apply to the WABA. The shared WhatsApp sandbox is documented for sandbox message-flow testing with its sandbox template and is not documented as a free Verify sender. Therefore no Verify OTP was sent during this acceptance work.

Any provider-defined resend/code-expiry/wrong-attempt behavior belongs to Zernio Verify when that adapter is enabled; Vitreum must not copy those numbers into an independent local OTP implementation without a product requirement.

## Production policy closure

The PoC correctly left these unspecified rather than inventing local constants. They are now resolved for production in `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md` and `ZERNIO_KNOWLEDGE/notes/PRODUCTION_SECURITY_DATA_POLICY.md`:

- password-only customer session is AAL1-like with a NIST-grounded 30-day maximum overall reauthentication period and no invented shorter inactivity timeout by default;
- login abuse control is adaptive/account-aware per OWASP, with edge/risk configuration rather than a permanent hard-coded lockout threshold;
- encrypted raw webhook envelopes retain 90 days to align with Zernio's documented operational-log evidence window, then raw content is purged while minimal event-id/audit metadata remains;
- production persistence is relational/transactional PostgreSQL with uniqueness on external identity and provider account mapping;
- Verify stays disabled as a default authenticator until its numeric Zernio verification fee is authoritative, because current public material documents the fee but not the amount.
- production ingress is normal production-grade publicly reachable hosting; Cloudflare Tunnel, `zernio.7x0.ir`, the localhost relay and the PoC runtime are explicitly prohibited as production dependencies;

These production choices do not alter the acceptance PoC's no-arbitrary-constraint result; they are derived from current standards/provider evidence.

## Actor/action boundary

AI is not a transport dependency. `actions.py` defines `ActorRef`, provider-neutral `ActionIntent`, `ActionDispatcher`, and `ZernioActionTransport`. The Human HTTP route and any future AI/automation actor emit the same action intent; only `ZernioActionTransport` maps that intent to the official SDK adapter. The acceptance test sends the identical `conversation.mark_read` intent through Human and mock non-OpenAI actors and records the same two calls through the same Zernio transport mapping. No OpenAI/Anthropic/Gemini package or runtime configuration is required for Instagram transport.

## Final source/runtime scan

Post-change AST scan of `app.py`, `actions.py`, `zernio_client.py`, and `password_auth.py` found only two module-level assigned numeric values: `RECENT_CONTENT_PREVIEW_ITEMS = 8` (PRESENTATION_ONLY, registered above) and `event_generation = 0` (counter initialization, not a limit). Protocol HTTP status codes and CSS/layout numbers are not runtime/business constraints.

Policy scan found no local timeout, retry count, sleep cadence, semaphore, queue size, cookie max-age, TTL, or timer-based browser polling. The only `limit=` used by Vitreum is the recent-content presentation count; the adapter otherwise leaves provider/SDK pagination contracts untouched. Official SDK list operations used for profiles/accounts/webhooks expose no Vitreum-supplied page ceiling, and `analytics` receives the optional presentation limit only when rendering recent cards.

Transport import scan found no `requests`, `httpx`, or `aiohttp` import in Vitreum adapter/runtime files. The only provider transport is the official Zernio SDK.

Development runtime process scan originally confirmed one named Cloudflare tunnel and one uvicorn on `127.0.0.1:8787`; the obsolete quick tunnel is absent. On 2026-11-24 the same named tunnel was revalidated using a localhost-only Xray-backed TCP relay because this Runner's direct TCP/7844 path dropped tunnel control streams. Three consecutive public requests to `https://zernio.7x0.ir/` returned HTTP 200. Zernio webhook reconciliation returned `verified=true` with 25 subscribed event types; an external `POST /api/zernio/webhook` returned 200 and `webhook.test` was durably persisted in the encrypted event-store path. This entire ingress/relay topology remains development/initial-acceptance scaffolding only.
