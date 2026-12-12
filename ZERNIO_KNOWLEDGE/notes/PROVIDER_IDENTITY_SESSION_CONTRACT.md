# Vitreum Universal Provider Identity / Session / Transport Contract

Status: NORMATIVE architecture rule for every Instagram transport provider.

Applies to Zernio, HookMyApp, direct Meta, or any future provider. A provider adapter may change; Vitreum product semantics must not.

## 1. Non-negotiable invariants

1. The first successful Instagram account connection is Vitreum signup + immediate login.
2. A Vitreum User is permanent product identity and is independent of provider connection state.
3. A Vitreum Session is temporary authenticated product state and is independent of provider connection state.
4. Logout revokes only Vitreum session(s). Logout MUST NOT disconnect Instagram.
5. Disconnect Instagram revokes/disconnects only the social provider connection. Disconnect MUST NOT delete the Vitreum user, passkeys, product data, or current product session.
6. A connected Instagram account remains connected when the user logs out or closes the browser.
7. Provider token expiry/revocation changes only ProviderConnection state. It MUST NOT log the Vitreum user out.
8. Provider IDs are infrastructure references. They MUST NOT become Vitreum primary user identity.
9. Instagram username/display name is mutable metadata and MUST NOT be used as identity proof or primary identity.
10. The stable external identity binding is the Instagram platform user ID returned by the supported provider/API contract.
11. AI is optional. Transport works with zero AI configured.
12. Human, AI, or deterministic automation may decide an action; only the transport adapter/tool executes send/reply/react/publish/moderation against the social network.
13. Provider state changes are event-first. Polling is not normal runtime behavior; reads are for initial hydration, explicit user action, or reconciliation.
14. No provider adapter may invent lower product ceilings, arbitrary polling intervals, retry delays, session TTLs, queue caps, or feature limits without a separate documented provider/standard/product requirement.

## 2. Core entities

### VitreumUser
- id: random opaque internal identifier; product primary key.
- lifecycle: ACTIVE -> optionally SUSPENDED/DELETED by explicit product policy.
- never deleted merely because a provider is disconnected.

### ExternalIdentityBinding
- user_id
- platform = instagram
- platform_user_id = stable Instagram identity returned by supported API
- mutable username/name/avatar metadata
- verified_at / last_verified_at

Database invariant: UNIQUE(platform, platform_user_id).

### Authenticator
Represents how the user proves identity to Vitreum after onboarding.

Preferred authenticator: discoverable WebAuthn/passkey.

Passkey record includes opaque user handle, credential ID, public-key representation and library-required metadata. Private key stays with the authenticator.

Multiple authenticators per user are allowed. Authenticator lifecycle is separate from social connections.

### Session
- session_id / server-side session reference
- user_id
- authenticated_at / security metadata
- ACTIVE / REVOKED / EXPIRED according to explicit Vitreum security policy.

Session lifetime is a Vitreum security/product decision. It MUST NOT be derived from Zernio/Meta token lifetime.

### ProviderConnection
- user_id
- platform = instagram
- transport_provider = zernio | hookmyapp | meta | future
- provider_profile/workspace reference
- provider_account/channel reference
- CONNECTING / CONNECTED / DISCONNECTED / RECONNECT_REQUIRED / ERROR
- stable external platform_user_id observed for reconciliation
- provider diagnostic metadata.

Exactly one canonical Instagram connection is associated with the user's Instagram external identity for the active provider implementation.

### Channel
Product-facing social channel abstraction. Instagram is a Channel backed by ProviderConnection. Additional channels such as WhatsApp remain separate channels and do not automatically become authentication methods.

### Actor
Who decides an action:
- HUMAN
- AI
- AUTOMATION / RULE.

Actor has no provider credential and does not directly call Meta/Instagram.

### ActionIntent
Provider-independent command produced by an Actor. Example fields:
- action_id / idempotency key
- user_id / channel_id
- causation_event_id
- actor_type / actor_id
- action_type: reply_message, reply_comment, hide_comment, unhide_comment, delete_comment, react, mark_read, publish, etc.
- validated payload.

The provider adapter translates ActionIntent into supported provider SDK/API operations. This is the only transport boundary.

## 3. State machines

### User/session

UNAUTHENTICATED -> successful first Instagram bootstrap -> USER_EXISTS + SESSION_ACTIVE

USER_EXISTS + no session -> passkey authentication -> SESSION_ACTIVE

SESSION_ACTIVE -> logout -> SESSION_REVOKED

Logout has no transition on ProviderConnection.

### Provider connection

DISCONNECTED -> explicit Connect/Reconnect authorization -> CONNECTING
CONNECTING -> verified provider callback/server truth -> CONNECTED
CONNECTING -> user denial/provider failure -> DISCONNECTED or ERROR
CONNECTED -> explicit Disconnect -> DISCONNECTED
CONNECTED -> provider token revoked/invalid -> RECONNECT_REQUIRED
RECONNECT_REQUIRED -> explicit Reconnect authorization -> CONNECTED

ProviderConnection transitions have no automatic transition on Session.

## 4. Exact user journeys

### A. First-ever user
1. User chooses Connect Instagram.
2. Supported provider flow redirects to Instagram/Meta authorization.
3. Backend verifies callback against the expected attempt and re-reads exact provider connection server-side.
4. Read stable Instagram platform_user_id.
5. Under database uniqueness/transaction, find existing ExternalIdentityBinding or create a new VitreumUser.
6. If new, create ExternalIdentityBinding and canonical ProviderConnection.
7. Issue/rotate a Vitreum Session.
8. Prompt user to register a passkey for future Vitreum login.

Result: first Instagram connection is both signup and login exactly as required.

### B. Connected user logs out
1. Revoke current Vitreum Session.
2. Close active SSE/UI stream for that session.
3. Do not call provider disconnect.
4. Continue receiving provider webhooks server-side because the Instagram account is still connected.

Result: account remains connected while user is logged out.

### C. Logged-out user, Instagram still connected, wants to log in
Preferred normal path:
1. User chooses Sign in with passkey.
2. WebAuthn verifies the RP-scoped credential and resolves opaque user handle/credential to VitreumUser.
3. Create fresh Vitreum Session.
4. Initial hydration loads existing CONNECTED ProviderConnection.
5. Open SSE/event stream for the new session.

No Instagram OAuth and no Zernio connect API call is required.

### D. Logged-in user disconnects Instagram
1. Explicit Disconnect action targets canonical ProviderConnection.
2. Provider adapter disconnects the exact provider account/channel.
3. Event/server result changes ProviderConnection -> DISCONNECTED.
4. VitreumUser remains.
5. Current Vitreum Session remains authenticated.
6. Product data/history remain according to product retention policy.

### E. Disconnected user then logs out
Logout revokes only Session. ProviderConnection is already DISCONNECTED. User and authenticators remain.

### F. Logged-out user whose Instagram is disconnected wants to log in
1. Authenticate with passkey.
2. Issue Vitreum Session.
3. UI shows Instagram DISCONNECTED.
4. User may use product areas that do not require live Instagram transport.
5. If they want Instagram operations again, they explicitly choose Reconnect Instagram.

Login does not silently reconnect the provider.

### G. Connected token expires/revokes
1. Provider webhook/health signal changes ProviderConnection -> RECONNECT_REQUIRED.
2. VitreumUser and Sessions remain valid.
3. UI receives event while logged in and shows reconnect requirement.
4. User performs explicit Reconnect flow.

### H. User has no working Vitreum authenticator
Instagram reauthorization MAY be offered as a recovery/login fallback because it can re-prove control of the already-bound Instagram platform_user_id.

Recovery rules:
- returned platform_user_id must exactly match an existing ExternalIdentityBinding;
- username alone is never enough;
- recovery must not silently replace a healthy canonical provider connection;
- if the flow necessarily creates provider authorization, UI must say whether it is Login only or Login + Reconnect;
- security/audit event is recorded;
- after recovery, user should register another Vitreum authenticator.

Normal recurring login MUST NOT require Instagram OAuth when a valid Vitreum authenticator exists.

## 5. Connection versus authentication semantics

Connect Instagram means: authorize social transport; on first-ever identity binding it also bootstraps signup/login.

Reconnect Instagram means: restore social transport for an already-known Vitreum user. It is not ordinary product login.

Disconnect Instagram means: remove/revoke social transport only.

Login means: establish a Vitreum product session for an existing user.

Logout means: revoke the Vitreum product session only.

Recovery means: regain the ability to authenticate to an existing Vitreum user through a separately defined high-assurance flow.

These verbs MUST remain distinct in UI, backend routes, state transitions, logs and analytics.

## 6. Event/UI contract

Provider events are processed whether or not the user currently has a browser session.

Flow:
provider webhook -> verify signature -> durable event -> domain projection/state -> optional automation/AI/human workflow -> action intent -> provider adapter

UI is only a subscriber/projection:
- on login/page load: one initial hydration read;
- while active: event stream pushes changes;
- on event: UI may update directly from event or request the affected projection once;
- on browser/SSE reconnect: resume from event cursor or perform reconciliation;
- no periodic polling loop.

Logged-out users do not need a live SSE connection. Backend continues to ingest events and update durable state. When the user logs in again, initial hydration returns current state and SSE continues from there.

## 7. AI independence contract

Transport and product functionality MUST work with no AI provider configured.

AI responsibilities may include:
- interpreting inbound events/content;
- deciding whether/how to respond under product rules;
- generating text/media recommendations/content;
- emitting a validated ActionIntent / function call.

AI MUST NOT:
- own Zernio/Meta credentials;
- directly become the transport implementation;
- determine transport retries/rate limits outside provider adapter policy;
- be required for human/manual actions.

A human operator can emit the same ActionIntent through UI. A deterministic rule can emit the same ActionIntent without AI. The Zernio adapter executes all three identically.

OpenAI is therefore one interchangeable AI implementation, not an architectural dependency of Instagram transport.

## 8. Provider adapter obligations

Every provider implementation MUST:
- expose canonical connect/reconnect/disconnect operations;
- map provider IDs to the same Vitreum ProviderConnection schema;
- expose stable external platform identity when supported;
- consume provider-native webhooks/events before considering polling;
- verify signed events according to provider contract;
- deduplicate using provider event identity;
- use official SDK/API contracts where available;
- use provider-native idempotency on writes when available;
- preserve provider rate-limit/reset information;
- avoid lower local ceilings unless a separately documented product requirement exists;
- never couple provider token lifetime to Vitreum session lifetime.

## 9. Database constraints for production

At minimum:
- VitreumUser.id PRIMARY KEY = opaque random internal ID.
- ExternalIdentityBinding UNIQUE(platform, platform_user_id).
- Authenticator credential ID UNIQUE.
- ProviderConnection provider resource IDs unique within provider/account namespace.
- Session references user_id only; no provider token in session.
- Transaction/locking around first external identity binding to prevent duplicate Vitreum users under concurrent callbacks.

PoC encrypted files are acceptance evidence, not the final production database.

## 10. Explicit non-decisions

This contract deliberately does not invent:
- session lifetime/idle timeout;
- maximum active sessions;
- maximum passkeys;
- recovery delay;
- event retention TTL;
- queue size/concurrency cap.

Those require a separate explicit security/product/scale decision. Provider adapters may not smuggle such limits into the product.

## 11. Acceptance checklist for any future provider

A provider cannot be considered a drop-in Instagram transport until all are true:

- first connect can bind the exact Instagram platform identity;
- logout can occur without provider disconnect;
- disconnect can occur without user/session deletion;
- returning product login does not require provider reconnection;
- reconnect targets exact existing identity and cannot overwrite another account;
- provider events can route to the correct user/channel while user is logged out;
- AI-free manual operations remain functional;
- provider-specific limits/costs are surfaced, not replaced by arbitrary Vitreum limits.

## Normative result

Vitreum owns identity, authentication, sessions, product state, actor decisions and UI.

The social integration provider owns transport authorization/token lifecycle and API/event access to the social network.

Those boundaries must remain separate for every provider implementation.