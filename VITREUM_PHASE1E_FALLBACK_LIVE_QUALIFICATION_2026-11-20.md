# Vitreum Phase 1E — Private/Mobile Fallback Live Qualification

Date: 2026-11-20
Scope: Controlled QA qualification of the narrow fallback only.

## Decision

**Phase 1E is CLOSED AS BLOCKED BY A MISSING PRIVATE-SESSION PREREQUISITE.**

No fallback write was executed in this phase. This is an intentional safety result, not a failed workaround attempt.

## 1. Authorized QA state

Authorized identities remain only:
- `vitreum_1`
- `vitreum_2`

Owner update on 2026-11-20:
- `vitreum_1` has been restored by the owner and is no longer treated as retired from future QA.
- This is owner-reported account recovery, not a private-mobile session-health proof.

## 2. Prerequisite checked before any write

Exact required capability:
- reuse an existing saved private-mobile Instagram session for each QA account;
- preserve its pinned device/network identity;
- validate it with a lightweight authenticated account read;
- only then execute one reversible Follow/Unfollow action.

Why this capability is required:
- Phase 1E must qualify the selected private/mobile fallback itself;
- a browser/UI action would test a different implementation;
- a fresh login would violate the current safety rule until login/proxy conditions are explicitly safe.

## 3. Current Runner findings

The expected Mode A state directory:
- `poc/instagram_connection/.state`

is absent on the current Windows working copy.

Safe filename/state checks found:
- no `*.session.enc` for `vitreum_1` or `vitreum_2`;
- no `*.profile.enc` for either current account;
- no `instagram_test_credentials.enc` vault in the repository;
- no Instagram QA credential registered in the supported Developer credential store.

The only similarly named local keys found were unrelated Hermoso/Zernio state keys and were not used.

A broader filename-only search outside the repository did not produce evidence before timing out; it was not repeated indefinitely.

No credential, cookie, session token, OTP or password was exposed.

## 4. Why no login workaround was used

The current canonical handoff requires:
- no new Instagram login/reconnect merely to force a test while proxy/login safety is unresolved;
- preserve account identity and avoid repeated login attempts;
- use the selected private/mobile implementation, not browser automation, for this qualification.

The Mode A code itself already has the correct safe behavior:
- `restore_key_sync` loads an encrypted saved session;
- enforces pinned account/network profile before Instagram I/O;
- calls a lightweight `account_info()` validation;
- returns typed `attention_required`, `login_required`, `temporarily_limited`, `connection_profile_drift` or safe error states;
- does not need to begin password login.

That safe path cannot run because the reusable state is missing on this Runner.

## 5. Action matrix

| Fallback action | Current Phase 1E status | Evidence |
|---|---|---|
| Follow | **BLOCKED** | Required current live proof cannot start without a reusable private session or an explicitly safe new-login prerequisite. |
| Unfollow rollback | **BLOCKED** | Depends on a successful controlled Follow and the same missing session prerequisite. |
| External media Like | **BLOCKED for current revalidation** | Historical Mode A is LIVE_PROVEN, but current Phase 1E revalidation cannot start without private session state. |
| Unlike rollback | **BLOCKED for current revalidation** | Same prerequisite. |
| External top-level Comment | **BLOCKED for current revalidation** | Historical Mode A is LIVE_PROVEN; current proof blocked by missing private session state. |
| Comment delete cleanup | **BLOCKED for current revalidation** | Depends on current controlled comment write. |
| Comment/reply Like | **BLOCKED for current revalidation** | Historical Mode A live evidence exists; current proof blocked by missing private session state. |
| Comment/reply Unlike rollback | **BLOCKED for current revalidation** | Same prerequisite. |

Historical evidence is preserved:
- cross-account Like: prior LIVE_PROVEN;
- cross-account Comment: prior LIVE_PROVEN;
- comment Like: prior LIVE_PROVEN;
- durable saved-session restore and private account actions were prior LIVE_PROVEN.

None of those historical results are falsely relabeled as current Phase 1E live proof.

## 6. Session / recovery classification

Current Phase 1E:
- session persistence on current Runner: **BLOCKED / state absent**;
- device/profile stability: **BLOCKED / state absent**;
- proxy/egress stability: **BLOCKED / no current pinned private profile to inspect**;
- challenge incidence: **NOT EXERCISED**;
- login recovery: **NOT EXERCISED by design**;
- uncontrolled/bulk action: **NONE**.

## 7. Headless comparison

Not executed.

Phase 1D rejected headless/Playwright as the primary fallback because it has higher browser/DOM/fingerprint/operations burden with no current required-action advantage. Testing it here would not solve the missing prerequisite for the selected private/mobile candidate and would create an unrelated workaround.

## 8. Exact unblock path

Phase 1E can be reopened only when one of these legitimate prerequisites exists:

1. the original encrypted Mode A saved session/profile state for the authorized QA accounts is restored to the expected runtime securely; or
2. the owner explicitly declares proxy/login conditions safe and supplies/registers authorized Instagram QA credentials through a secure local/Developer-supported path, not chat/log/shell arguments.

Then:
- validate saved session first;
- do not regenerate device identity;
- execute one `vitreum_1 -> vitreum_2` or reverse controlled Follow;
- read back relationship state;
- rollback Unfollow;
- repeat reverse direction only if the first direction is healthy and acceptance requires it;
- stop immediately on challenge/restriction signals.

## 9. Phase disposition

Phase 1E acceptance permits required actions to be classified LIVE_PROVEN, BLOCKED or REJECTED_BY_RISK.

All current required live writes are truthfully **BLOCKED** by the same missing reusable private-session prerequisite. No arbitrary account, browser workaround, private credential extraction or repeated login was used.

This blocker should not erase historical Mode A evidence and should not stop non-live downstream product-definition work that can proceed with the fallback capability treated as conditionally available pending live requalification.
