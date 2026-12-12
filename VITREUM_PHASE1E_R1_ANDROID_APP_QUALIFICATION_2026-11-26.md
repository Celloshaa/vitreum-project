# Phase 1E-R1 — Official Instagram Android App Qualification

Status date: 2026-11-26
Shrimp task: `979d8bd2-e1f8-42b3-a7db-ef331dd6634e`
Status: **BLOCKED — live qualification not complete**

## Scope

Authorized QA only:

- `vitreum_1`
- `vitreum_2`

No customer account, credential recovery, proxy rotation, retry-login loop, or model-driven UI execution is allowed.

## Implemented QA harness

Created isolated deterministic harness:

- `poc/instagram_android_actuator/actuator.py`
- `poc/instagram_android_actuator/bootstrap_appium.ps1`
- `poc/instagram_android_actuator/README.md`

The harness:

- accepts only the two QA actor identities;
- accepts Follow targets only from the same two-account allowlist;
- accepts media actions only on `https://www.instagram.com/...` URLs;
- stores no Instagram credential/session material;
- uses the official Instagram Android app session;
- verifies own-profile markers before writes;
- performs read-before-write idempotency checks;
- performs post-write read-back checks;
- emits typed hard stops for login/challenge/checkpoint/restriction/wait signals;
- never performs login recovery, proxy rotation, or model-directed retry;
- supports deterministic comment cleanup;
- captures device-side Instagram memory/CPU evidence once ADB is authorized.

## Toolchain evidence

Resolved and pinned:

- Appium `4.0.1`
- Appium UiAutomator2 driver `10.4.0`

Toolchain is installed only under gitignored local `.state/` runtime state.

Verified live server startup:

- listener: `http://127.0.0.1:4723`
- Appium: `4.0.1`
- UiAutomator2: `10.4.0`

Source sanitation passed:

- Python compile;
- PowerShell parse;
- `git diff --check` for the new harness;
- CLI construction/help path.

## Safety-stop evidence

Connected Android serial observed:

- `R58T607Q7XR`

The first non-write QA probe for `vitreum_1` stopped before creating an Appium session or touching Instagram because ADB reported the device as unauthorized.

Typed result:

```json
{"code":"DEVICE_UNAUTHORIZED","message":"Approve the standard USB debugging dialog on the device.","ok":false}
```

No Follow, Like, Comment, login, session mutation, or challenge workaround was attempted.

This is the required fail-closed behavior for an unavailable device authorization boundary.

## Resource evidence captured so far

Idle Appium core process on the current Runner:

- core process: `node.exe`
- Working Set: approximately **96.63 MB**
- Private memory: approximately **101.54 MB**

Developer wrapper PowerShell/cmd processes were measured separately and are not counted as Appium core production memory.

Not yet measurable because the Android device is unauthorized:

- Instagram device-side idle memory;
- active action memory/CPU;
- action latency;
- restart/session-persistence behavior.

## Remaining R1 acceptance gates

R1 must remain pending until all of the following are measured on the authorized QA accounts:

1. ADB becomes authorized through the standard Android USB debugging confirmation.
2. Official Instagram app package/session is confirmed without login recovery.
3. `vitreum_1` own-profile precondition passes.
4. Restart Appium and repeat probe without re-login.
5. Qualify Follow between the two QA accounts with read-back/idempotency.
6. Qualify Like on QA-owned media with read-back/idempotency and cleanup.
7. Qualify contextual Comment on QA-owned media with read-back and deterministic cleanup.
8. Repeat required coverage on `vitreum_2`.
9. Record device-side idle/active Instagram CPU/RAM and host-side active Appium footprint.
10. Decide whether one pooled/serialized Android execution pool can cover approximately 10 customers without one permanent emulator/device/VM per customer.

## Current conclusion

Candidate A is **not qualified or rejected yet**. The deterministic harness and local toolchain are working, and the first real boundary test failed closed correctly. Live action evidence is blocked only by standard physical ADB authorization on the connected QA device.
