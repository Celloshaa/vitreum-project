# Provider-Agnostic Social Identity and Session Research

Status: CURRENT, 2026-10-02.

## Decision summary

Vitreum must distinguish four independent things:

1. Vitreum User — the persistent product account.
2. Vitreum Authenticator — how that user proves identity to Vitreum after signup.
3. Vitreum Session — a revocable browser/device login session.
4. Social Provider Connection — authorization for Vitreum/Zernio to act on a social account.

The first successful Instagram authorization is intentionally accepted as signup + immediate login for Vitreum. After that point, the provider connection must not be used as the application's session and must not be required to stay logged in.

## Standards evidence

### OAuth is authorization, not a general authentication protocol

RFC 6749 defines OAuth 2.0 as a framework that lets a third-party application obtain limited access to an HTTP service on behalf of a resource owner. Its access token represents delegated resource access.

OpenID Connect Core explicitly adds an identity layer on top of OAuth 2.0 so a client can verify the identity of the end-user and receive an ID Token containing authentication claims.

Therefore:
- Instagram OAuth is valid evidence that the person completing the flow currently controls/has authority over that Instagram account.
- It is suitable for the initial Vitreum account binding.
- Unless the provider exposes an OIDC-style authentication contract/ID Token for Vitreum, it should not be treated as Vitreum's sole recurring authentication protocol by default.

OAuth 2.0 Security BCP (RFC 9700) also requires modern protections such as PKCE/state/CSRF binding where the authorization server/client contract supports them. Zernio manages the upstream Meta OAuth client; Vitreum must still bind its own launch/callback attempt to the initiating browser/user transaction.

### Product authentication and provider authorization are separate in comparable products

Buffer requires users to have a Buffer account and separately connect social channels. Its current help center states that once a social channel is connected, the network gives Buffer an access token and the user does not need to remain logged into that social network in the browser.

Hootsuite likewise models social accounts as connections inside the Hootsuite organization/account rather than as the user's Hootsuite browser session.

Postiz publicly separates Postiz account identity/authentication from connected social/messaging platform OAuth credentials.

This is the established SaaS pattern: authenticate to the product; authorize social channels separately.

## Recommended Vitreum-native authenticator

After the first Instagram signup succeeds, offer/register at least one Vitreum-native authenticator.

Preferred default: passkey (WebAuthn discoverable credential).

Why:
- W3C WebAuthn Level 3 is a Recommendation and defines strong, scoped public-key credentials for authenticating users.
- A discoverable passkey supports username-less login: the browser/authenticator returns the RP-scoped credential and opaque user handle, which Vitreum resolves directly to its internal user.
- No password database is required.
- It is phishing resistant when implemented correctly.
- It works independently of whether Instagram is currently connected.
- It introduces no recurring Zernio API call or provider connection churn.

OWASP guidance requires server-generated single-use challenges, exact RP ID/origin verification, stable opaque user handles, credential/public-key uniqueness, creation of the application session only after full assertion verification, and deliberate recovery/multiple-authenticator design.

A passkey must be registered only after the initial Instagram account binding has already authenticated/created the intended Vitreum user.

## Identity records retained after first Instagram connect

Persist:

### Vitreum user
- vitreum_user_id: random/opaque internal primary identifier.
- product/profile settings and billing ownership as required by Vitreum.

### External/social identity binding
- platform = instagram
- stable Instagram platform_user_id
- mutable display fields such as current username/name/avatar only as metadata.

Enforce uniqueness on (platform, platform_user_id). Do not use username as identity because it can change.

### Provider transport binding
- provider = zernio
- Zernio profile_id
- Zernio account_id
- connection state such as connected, disconnected, reconnect_required
- provider diagnostic metadata required for reconciliation.

Zernio IDs are transport references, not Vitreum identity.

### Vitreum authenticator
For passkeys retain credential ID, public key/library-required credential representation, opaque WebAuthn user handle mapped to vitreum_user_id, authenticator metadata needed by the maintained WebAuthn library, and lifecycle/audit timestamps. The private key never belongs to Vitreum.

### Session
Store product session separately. A session references vitreum_user_id; it never owns or controls the provider connection.

## Required scenario matrix

| Scenario | Correct behavior |
|---|---|
| New person connects Instagram first time | Instagram OAuth proves control -> read stable platformUserId -> create/bind Vitreum user -> create Vitreum authenticated session -> invite/register passkey. Provider connection remains active independently. |
| Connected user closes browser | No provider action. Connection remains active. |
| Connected user logs out | Revoke/delete only Vitreum session. Do not call Zernio disconnect. Instagram stays connected and webhooks keep arriving for the user's workspace. |
| Logged-out user whose Instagram is still connected wants to return | Authenticate to Vitreum with passkey (preferred). After success, issue a fresh Vitreum session and load the already-connected provider binding. No Instagram reauthorization. |
| Logged-in user presses Disconnect Instagram | Disconnect only the provider account. Keep Vitreum user, passkeys, sessions and product data. UI/provider state becomes disconnected. |
| Disconnected user logs out | Revoke only session. User record and authenticator remain. |
| Logged-out user whose Instagram is disconnected returns | Authenticate with Vitreum passkey. User can use non-Instagram product areas. Show Instagram as disconnected and offer separate Reconnect Instagram action. |
| Connected provider token later expires/revokes | Account/user/session remain. Event/health marks connection reconnect_required; user reauthorizes only the social connection. |
| User loses all Vitreum authenticators | Use separately designed recovery. Instagram reauthorization can be one recovery proof if it returns the already-bound platformUserId, but it is not the normal recurring login mechanism. |

## Is reauthorizing Instagram on every login principled?

It is possible, but it is not the preferred recurring login architecture.

If Vitreum has no independent authenticator at all, a fresh Instagram authorization can re-prove control of the Instagram account and therefore recover/login the corresponding platformUserId. That is safer than trusting a username or stale cookie.

However it has structural drawbacks:
- OAuth is primarily resource authorization, not an OIDC identity assertion for Vitreum.
- it unnecessarily involves Meta/Zernio for every product login;
- it adds external availability/rate-limit/friction to basic authentication;
- when a canonical provider connection already exists, a cold-login flow does not know that canonical Zernio profile/account before the OAuth result reveals the Instagram identity;
- a temporary connection/reconciliation flow can create unnecessary provider state and potentially account-day billing churn;
- logging into Vitreum becomes impossible during a provider OAuth outage even though the existing connection and Vitreum account may otherwise be healthy.

Therefore:
- normal login: Vitreum-native authenticator (passkey);
- social connection/reconnect: Instagram OAuth;
- recovery fallback: optionally Instagram reauthorization against the already-bound platformUserId, with strict server-side reconciliation.

## Why a discoverable passkey is especially suitable here

It avoids requiring the user to remember/provide an email or Instagram handle before login.

Username-less WebAuthn can:
1. show Sign in with passkey;
2. authenticator returns a discoverable credential + opaque user handle;
3. Vitreum verifies the assertion;
4. credential/user handle maps directly to vitreum_user_id;
5. issue Vitreum session;
6. independently read whether Instagram connection is connected/disconnected.

This eliminates the cold-login chicken-and-egg problem around finding the correct Zernio profile before Instagram OAuth.

## Session semantics

The session is an authentication proof cache, not the social token.

Rules:
- login creates/rotates a Vitreum session;
- logout revokes only that session;
- session expiration/revocation never disconnects a social account;
- provider disconnect/revoke never automatically logs the user out;
- sensitive authenticator changes should require recent authentication;
- session lifetime/refresh policy must be a separate explicit security/product decision, not copied from Zernio or Instagram token lifetime.

## Recovery

Do not weaken passkey security with an easier recovery path.

Preferred progression:
1. allow/register multiple passkeys;
2. optionally add a verified recovery channel that Vitreum deliberately owns;
3. retain Instagram reauthorization as an account-specific recovery signal if the returned platformUserId exactly matches the already-bound external identity;
4. recovery rotates/reviews active product sessions and is auditable.

Do not use a mutable Instagram username as recovery proof.

## Sources / evidence

Primary standards:
- RFC 6749, OAuth 2.0 Authorization Framework: https://www.rfc-editor.org/rfc/rfc6749
- RFC 9700, OAuth 2.0 Security Best Current Practice: https://www.rfc-editor.org/rfc/rfc9700
- OpenID Connect Core 1.0: https://openid.net/specs/openid-connect-core-1_0.html
- W3C WebAuthn Level 3 Recommendation: https://www.w3.org/TR/webauthn-3/
- NIST SP 800-63B-4: https://pages.nist.gov/800-63-4/sp800-63b.html
- OWASP Authentication Cheat Sheet: https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html
- OWASP Passkey Security Cheat Sheet: https://cheatsheetseries.owasp.org/cheatsheets/Passkey_Security_Cheat_Sheet.html
- OWASP Session Management Cheat Sheet: https://cheatsheetseries.owasp.org/cheatsheets/Session_Management_Cheat_Sheet.html

Comparable product evidence:
- Buffer: current help center separates the Buffer account from connected channel access tokens and says browser social login need not remain active.
- Hootsuite: social accounts are connections inside a Hootsuite organization/account.
- Postiz: public account/login and privacy docs separately model product identity/authentication from connected-platform OAuth credentials.

## Result

First Instagram connection may bootstrap Vitreum identity, but the persistent Instagram authorization is not the persistent Vitreum login credential.

After signup, product authentication and provider connection are independent lifecycles.
