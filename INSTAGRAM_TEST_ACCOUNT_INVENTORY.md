# Vitreum Instagram QA Account Inventory

Status: **CURRENT operational authority for Instagram testing-account authorization, identity verification, and known QA credential sources**
Updated: 2026-12-18

## 1. Owner-authorized testing accounts

The owner's explicit authorization (2026-12-18) covers the accounts, test credentials, and resources the owner provides for their intended Vitreum development, testing, and verification purposes. This inventory is **not an exclusive account allowlist**: accounts beyond the historical three-account fixture set may be used when the owner provides or authorizes them for the test.

Known reusable Instagram QA fixtures:

- `vitreum_1`
- `vitreum_2`
- `vitreum_customer`

These are **Instagram QA accounts**, not Telegram accounts. Any reference to "Telegram test accounts" alongside these names is a wording/context mistake, not a second account set.

Additional owner-authorized accounts may be used through their existing official authorization or registered credential source (for example, the account bound by the official Zernio connection for the tenant under test). The authoritative expected identity for such an account is the official binding/identity record, not this file and not a username copied from historical notes. Verify the exact expected identity after authentication and fail closed on mismatch.

This authorization does not create permission to write Instagram content. Likes, Follows, Comments, publishing, messages, and other Instagram writes remain prohibited unless separately authorized by the owner. Third-party provider permissions, platform rules, proxy terms, and human-only challenge stop conditions continue to apply.

## 2. Single credential source of truth

Approved recoverable source files for the known QA fixtures are:

- `private/credentials/instagram.vitreum_1`
- `private/credentials/instagram.vitreum_2`
- `private/credentials/instagram.vitreum_customer`

Developer's registered credential records remain the live runtime mirror used by tests and tools:

- `instagram.vitreum_1` -> `/var/lib/developer/instance/credentials/instagram.vitreum_1`
- `instagram.vitreum_2` -> `/var/lib/developer/instance/credentials/instagram.vitreum_2`
- `instagram.vitreum_customer` -> `/var/lib/developer/instance/credentials/instagram.vitreum_customer`

P1-02.02 completed 2026-12-04: the three QA credential files are committed under `private/credentials/` on both `dev` and `main`; the private canonical repository is the recoverable source of record. Developer credential records remain the operational mirrors. GitHub-App settings are handled by the owner and were not changed during that task.

Owner intent remains: the known QA accounts use the same synchronized password for fast repeatable testing. Do not create another account-password file, encrypted mirror, fixture copy or ad-hoc desktop store. Use existing registered credentials directly when available and do not ask the owner to re-supply them. Additional owner-authorized accounts use their existing registered credential source or official authorization; never duplicate their secret values into this file, another file, or test fixtures.

Credential values are never printed into Markdown, chat, logs, screenshots or test output.

## 3. Proxy-route storage is separate

The approved recoverable route credential is `private/credentials/flame_trial_premium.json`. It is synchronized to the owner-authorized **Premium Residential / United States / Sticky / 30-minute** QA route; do not reconstruct or re-request the password from chat.

The transitional encrypted route-only bundle is `poc/instagram_connection/test_credentials/instagram_test_accounts.enc`, route id `flame_trial_premium`. It has been synchronized to the same exact route credential. Its registered decrypt-key mirror is `instagram.test_bundle_key` -> `/var/lib/developer/instance/credentials/instagram.test_bundle.key`.

The encrypted bundle remains **route-only** under `proxy_routes`; it must not receive QA Instagram usernames/passwords. The private JSON above is the recoverable provider-route source of record.

## 4. Account selection and allocation

Select an owner-authorized account that is designated for the current workflow and has a healthy official Zernio Instagram binding. Do not treat the historical `vitreum_1`-only allocation as a current restriction, and do not redo unrelated historical tasks.

Before contacting Instagram:

1. confirm the desired account is owner-authorized for this test and derive the expected Instagram identity from the authoritative official binding/identity record;
2. bind the approved route to the active Vitreum Browser session/profile and qualify its current egress if required by the active test/runbook;
3. stop before account contact if route, identity, or authorization is ambiguous;
4. do not silently switch account, route, browser runtime, or login mechanism when a gate fails; resolve ambiguity or obtain explicit owner direction first;
5. no Instagram write is authorized by this inventory.

The earlier P1-02.11 allocation, exit-IP record, and route-specific evidence remain historical in `HANDOFF_CURRENT.md` and `VITREUM_PROJECT_REFERENCE.md`; they do not restrict current owner-authorized testing accounts.

## 5. Live preconditions for any authorized account

Before contacting Instagram:

1. use the **Dedicated Vitreum Browser** product runtime, not Developer Browser as the customer runtime;
2. use the same durable Vitreum customer profile/runtime slot; product profile identity is tenant-derived and must remain independent of Instagram username and proxy IP;
3. bind the approved route only to the active Vitreum Browser session/profile, never host-wide;
4. confirm browser egress and host egress separately when the active runbook requires neutral qualification before account contact;
5. require the official Zernio Instagram binding to be healthy; it supplies the expected Instagram username for identity verification;
6. if login/re-authentication is required, present the real Instagram page through the Vitreum Browser projected Instagram login inside Instagram Coaching; no Vitreum credential/OTP/challenge form exists;
7. verify the exact expected Instagram identity after authentication; a wrong account fails closed and its Instagram auth is cleared;
8. close/release the interactive browser after success/stop while preserving the durable profile;
9. stop on challenge/restriction/identity/route ambiguity. Do not Like, Follow, Comment, publish, message or perform another write unless separately authorized.

Do not silently switch route, account, browser runtime or login mechanism when a gate fails.

## 6. Browser/profile role

Each customer has one durable Chrome profile owned by Vitreum. `ChromeController` stores it as a persistent `user-data-dir`; Chrome owns cookies/localStorage/IndexedDB/session state inside that profile. Runtime stop/start and viewer close stop processes but do **not** delete the profile, so same-storage login persistence is implemented and proven.

Developer Browser remains valid for general Developer/operator web work, but it is **not** the product runtime for Advanced customer sessions.

Server independence is not yet claimed as complete. `P1-02.13 — Prove durable profile continuity and cross-host restore` is pending and must prove restore on a clean compatible target without machine-specific path dependence. Do not describe current same-storage durability as already-proven cross-host portability.
