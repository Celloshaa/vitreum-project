# Mode B — Customer-Owned Meta App

Status: HISTORICAL / REJECTED FOR CUSTOMER UX. Do not execute this path unless the user explicitly revives it. Current authority is `../../INSTAGRAM_PRODUCT_STACK.md`, with HookMyApp SaaS Mode pending live acceptance.

## Decision

Mode B intentionally avoids our own app review queue.

Each customer owns a Meta Developer App and connects only their own Instagram Professional account under Standard Access.

Target customer journey:

```
Connect Instagram Official
  -> Meta sign-in / security checkpoint if required
  -> automated Meta Developer/App setup
  -> customer confirms Instagram authorization/tester invite when Meta requires it
  -> backend captures the customer's app credentials securely
  -> OAuth/token setup
  -> webhook setup
  -> capability verification
  -> Connected
```

The customer should never need to understand App IDs, secrets, redirect URIs, permissions, webhooks, access levels or Graph API.

## Why this mode exists

A single platform-owned app serving arbitrary customer accounts would require Advanced Access/App Review for the relevant permissions. That review path is intentionally out of scope for the current product test.

Standard Access is the relevant path when a person has a role on the app and operates assets they own/manage. The customer-owned-app model is designed around that boundary.

## Required customer/account prerequisites

1. Instagram account must be Professional (Business or Creator). Personal accounts are not supported by the current Instagram Platform API.
2. Prefer Business for the PoC so the test matches the intended commercial customer profile.
3. The customer needs a Meta Developer identity/session capable of creating an app.
4. Instagram Login is preferred over Facebook Login because it does not require a Facebook Page for the Instagram account.

## Automation boundary

Meta does not provide a supported public API for end-to-end creation of a Developer App.

Therefore the Developer Dashboard setup is an assisted browser workflow.

Human-only checkpoints:
- Meta/Facebook login if not already authenticated;
- password/2FA/security checkpoints;
- developer registration confirmations Meta explicitly requires;
- re-authentication before revealing sensitive credentials if Meta requires it;
- Instagram tester/invite or consent confirmations that Meta requires the account owner to perform.

Automated steps after authentication, subject to live UI verification:
1. Create the customer's Meta app.
2. Select the current Business/Instagram use case.
3. Add/configure Instagram API with Instagram Login.
4. Configure our shared HTTPS OAuth redirect URI.
5. Configure our shared webhook callback and verification token.
6. Enable only the permissions the product actually needs.
7. Add/connect the customer's Instagram Professional account/tester role where required.
8. Guide or automate navigation to the Instagram tester invitation; customer confirms it.
9. Capture the Instagram App ID and App Secret into encrypted secret storage; never log or display them again.
10. Run Instagram OAuth.
11. Exchange/store the token and implement token refresh.
12. Configure webhook subscriptions.
13. Verify account/profile, comments, messages, publishing and insights through live API calls.

## Permissions to test

Instagram Login current family:
- instagram_business_basic
- instagram_business_content_publish
- instagram_business_manage_comments
- instagram_business_manage_messages
- instagram_business_manage_insights

Do not request more permissions than the actual product needs.

## Webhook caveat to live-prove

There is conflicting practical evidence around real Instagram webhook delivery while an app remains in Development mode.

Therefore do not assume either behavior.

PoC gate:
1. configure and verify webhook callback;
2. test dashboard-generated webhook;
3. trigger a real comment/DM against the customer's account;
4. if real events do not arrive, switch the customer's app to Live if Meta permits this under Standard Access without App Review and repeat;
5. record exact result.

This is a test gate, not a reason to introduce polling.

## UX target

Customer-visible screens should be no more complex than:

1. Connect Instagram Official
2. Sign in to Meta
3. "Setting up your connection" while the browser automation creates/configures the app
4. One explicit Instagram permission/tester confirmation if Meta requires it
5. Connected

All Developer Dashboard terminology stays hidden unless a human checkpoint makes it unavoidable.

## Security

- Do not persist Instagram passwords.
- Do not log Meta/Instagram passwords, OTPs, session cookies, App Secrets or access tokens.
- App Secret and access token are encrypted at rest.
- Customer credentials are never copied into source code, markdown, logs or test fixtures.
- Browser automation pauses for 2FA/security challenges; it does not attempt to bypass them.

## New test account

A fresh Instagram account has been created by the user for Mode B.

Before using it with the official API, convert it to an Instagram Professional Business account in the official Instagram app.

Do not use this account for Mode A/private-API stress tests.

## PoC execution order

1. Convert the new account to Professional Business.
2. Confirm/establish the customer Meta Developer login.
3. Run the real customer-owned app creation flow once manually-assisted while recording every unavoidable human checkpoint.
4. Automate every deterministic dashboard step that follows authentication.
5. Capture app credentials securely.
6. Complete Instagram Login/token flow.
7. Prove profile + comments + publishing + insights.
8. Configure and live-prove webhooks.
9. Prove messaging.
10. Restart backend and prove token/session continuity.
11. Measure the final customer UX by number of human actions and screens.
12. Compare Mode B evidence with frozen Mode A evidence.

## Product criterion

Mode B succeeds only if a normal customer can complete the one-time setup without understanding Meta developer concepts. App ownership may belong to the customer internally, but the product UX must present it as one guided Instagram connection flow.
