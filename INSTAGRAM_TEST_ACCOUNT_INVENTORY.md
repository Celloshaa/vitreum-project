# Vitreum Instagram QA Account Inventory

Status: **CURRENT operational authority for QA identities and immediate allocation**
Updated: 2026-12-04

## 1. Exact owner-authorized QA accounts

There are exactly three current Instagram QA identities:

- `vitreum_1`
- `vitreum_2`
- `vitreum_customer`

Older aliases are historical only and must not be selected for new work.

These are **Instagram QA accounts**, not Telegram accounts. Any recent reference to "Telegram test accounts" alongside these three names is a wording/context mistake, not a second account set.

## 2. Single credential source of truth

Approved recoverable source files for the three QA identities are:

- `private/credentials/instagram.vitreum_1`
- `private/credentials/instagram.vitreum_2`
- `private/credentials/instagram.vitreum_customer`

Developer's registered credential records remain the live runtime mirror used by tests and tools:

- `instagram.vitreum_1` -> `/var/lib/developer/instance/credentials/instagram.vitreum_1`
- `instagram.vitreum_2` -> `/var/lib/developer/instance/credentials/instagram.vitreum_2`
- `instagram.vitreum_customer` -> `/var/lib/developer/instance/credentials/instagram.vitreum_customer`

P1-02.02 completed 2026-12-04: the three QA credential files are now committed under `private/credentials/` on both `dev` and `main`; the private canonical repository is the recoverable source of record. Developer credential records remain the operational mirrors. GitHub-App settings are handled by the owner and were not changed during this task.

Owner intent remains: all three QA accounts use the same synchronized password for fast repeatable testing. Do not create another account-password file, encrypted mirror, fixture copy or ad-hoc desktop store. Do not ask the owner for these credentials again when the registered Developer records or approved repository source files are available.

Credential values are never printed into Markdown, chat, logs, screenshots or test output.

## 3. Proxy-route storage is separate

The approved recoverable route credential is `private/credentials/flame_trial_premium.json`. Developer/runtime may load a mirror of that route for the active Advanced browser session.

The legacy file `poc/instagram_connection/test_credentials/instagram_test_accounts.enc` currently remains only as a transitional route-only source under `proxy_routes`; it is not the future credential authority and must never receive QA usernames/passwords again. `instagram.test_bundle.key` is therefore a legacy decrypt key, not part of the recoverable provider credential set.

Current route id: `flame_trial_premium`.

## 4. Immediate allocation and order of work

Do **not** run another live Instagram account test yet. The current priority is:

1. finalize the target application stack and architecture rules;
2. perform the clean rewrite on that approved architecture;
3. integrate the approved Developer Browser / Advanced-login path;
4. then re-run the live qualification using **`vitreum_1` only** and the purchased/qualified route;
5. first live verification remains read-only before any separately authorized write benchmark.

There is no A/B account test at this stage and no automatic fallback to `vitreum_2` or `vitreum_customer` after a failure.

## 5. Post-rewrite `vitreum_1` live preconditions

Before contacting Instagram again:

1. Developer Browser is the only current browser runtime; no second Chrome path exists in the rewritten current flow.
2. The `vitreum_1` durable customer profile is selected/restored.
3. Vitreum binds route `flame_trial_premium` only to the active Advanced browser session/profile, never host-wide.
4. Verify the browser is actually using the expected purchased route and host/unrelated Developer Browser traffic remains native.
5. If login/re-authentication is required, present the real Instagram page through the approved interactive live-view UX.
6. Verify the exact `vitreum_1` Instagram identity after authentication.
7. Perform only read-only session/account-health/restriction inspection first.
8. Stop before any Like, Follow, Comment, publish, message, or other write unless the owner separately authorizes that write.

Do not silently switch route, account, browser runtime, or login mechanism when a qualification gate fails.

## 6. Browser/profile role

Each customer has one durable Chrome profile. For current development/testing, Developer Browser is the browser runtime and Vitreum owns profile/session/network policy through its generic browser boundary. The profile must survive ordinary runtime stop/start and ultimately be portable to another compatible runtime/server; cross-host restore remains a required acceptance gate until proven.
