# Google Auth + Calendar Verification State — 2026-12-11

> Historical snapshot. The statements below describe the 2026-12-11 state and are intentionally preserved as evidence. They are not the current Google Sign-In activation state.
>
> **Superseded on 2026-12-12:** the real `Vitreum Development Web` OAuth client was created in Google Cloud project `vitreum-auth-20261211` with authorized origin `https://vitreum-dev.7x0.ir` and callback `https://vitreum-dev.7x0.ir/api/auth/google/callback`. Its owner-only credential is stored as the central bundle `/var/lib/developer/repositories/vitreum/private/credentials/google.oauth-web.json` and registered in Developer credential storage as `google.vitreum_oauth_web`. Development runtime wiring now consumes that single bundle; the two `$STATE_ROOT/secrets/google-oauth-*` paths mentioned later in this historical snapshot are obsolete. Google Calendar runtime and sensitive-scope verification remain separate and are still not implemented/submitted by this evidence update.

Updated: 2026-12-11T22:26:36Z
Shrimp task: `cabf3152-1680-433f-a524-2a5a959546f0`

## Scope boundary

This turn implements Google Sign-In / Sign-Up for Vitreum and starts the Google Calendar OAuth verification process only.

Explicitly out of scope:
- Google Calendar event CRUD runtime
- Calendar access/refresh-token persistence for runtime operations
- free/busy
- booking sync
- availability logic
- Google Calendar booking engine

Normal Google login requests only:
- `openid`
- `email`
- `profile`

Calendar scopes are not requested by the normal sign-in flow.

## Google Cloud project

- Project name: `Vitreum`
- Project ID: `vitreum-auth-20261211`
- Parent: No organization
- Creation: completed successfully in the owner's authenticated Developer Chrome during this turn.
- Auth Platform project configuration route was reached.
- No duplicate project was created.

## Google Auth runtime contract

Planned/implemented web callback:
`https://vitreum-dev.7x0.ir/api/auth/google/callback`

Vitreum remains authoritative for:
- internal user ID
- tenant ID
- ProductSession
- permissions
- product state
- Instagram/Zernio resource connections

Google identity authority is the stable OpenID Connect `sub`. Email and display name are metadata only.

Development OAuth credentials are external secrets:
- `$STATE_ROOT/secrets/google-oauth-client-id`
- `$STATE_ROOT/secrets/google-oauth-client-secret`

No Google client secret or token is committed to the repository.

## Calendar verification research

Narrow future Calendar scope candidate:
`https://www.googleapis.com/auth/calendar.app.created`

Reason for considering it:
The future Vitreum Calendar integration is expected to operate on an application-created secondary calendar rather than requiring broad access to all user calendars. This scope still requires a future product/architecture decision and Google verification evidence before it is frozen.

The scope is not used by the current Google Sign-In runtime.

## Current verification state

As of the timestamp above:

- Google Cloud project: CREATED
- Google Auth Platform onboarding: PROJECT CONFIGURATION ROUTE REACHED; configuration not yet confirmed submitted
- Web OAuth client: NOT YET CONFIRMED CREATED
- Development redirect URI configured in code/runbook: YES
- Calendar sensitive scope used by runtime: NO
- Calendar scope verification submission: NOT SUBMITTED
- Google verification reference/request ID: NONE
- Calendar runtime/demo: NOT IMPLEMENTED by design

## Current blockers before a truthful sensitive-scope submission

Repository/public-product inspection found no Vitreum-owned public privacy-policy/terms surface. Current Google sensitive-scope/brand verification requirements require public and accurate app information on an owned/verified domain, including an accessible privacy policy. Sensitive-scope review can also require a detailed demo/video showing the actual authorization and feature use.

Because this turn intentionally forbids Calendar runtime, Vitreum cannot truthfully demonstrate a working Calendar authorization/use flow yet. A sensitive-scope verification submission must not claim functionality that does not exist.

Therefore the correct current action is:
1. finish Google Auth Platform branding/audience/web-client configuration for authentication;
2. record the future narrow Calendar scope and its prerequisites;
3. add/approve a real public Vitreum privacy policy and complete domain ownership verification;
4. after the separate Calendar architecture/runtime decision, create the real Calendar authorization/use demo required for a truthful verification submission;
5. then submit/continue sensitive-scope verification and record Google request/reference state.

## Testing / additional accounts

The Google Auth app should remain in the appropriate Testing/Publishing state until branding and verification prerequisites are satisfied. The owner and additional approved Google accounts can be used for authentication testing according to the Google app state and test-user rules configured in Cloud Console.

No team/friend email addresses were supplied in this task, so no specific additional test-user identities are recorded here.

## Non-actions / safety evidence

This Google workstream did not:
- reconnect, disconnect, or create Zernio/Instagram accounts;
- modify Zernio hardening or classify `getAd`;
- modify Vitreum Browser / Instagram Coaching login;
- implement Calendar runtime;
- make Google Calendar permission part of normal Google login.
