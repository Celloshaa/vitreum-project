# Vitreum GAP-009 — Cloud-Phone Provider + Self-Hosted Android QA Plan

Date: 2026-11-26
Status: Research/QA plan only. **Do not execute from this document without a new owner instruction.** No Instagram login/write, provider signup, proxy purchase, or live QA was performed while recording it.

## Goal

Validate this production execution shape:

```text
Coach
  -> typed ActionPlan
  -> deterministic policy/authorization
  -> AndroidActuator
  -> official Instagram Android app
```

The target operating model is **one persistent account identity/state per customer, with shared queued compute slots**, not one always-on Android runtime per customer.

## Managed trial candidate: MoreLogin

Official MoreLogin material reviewed in the preceding research states that:

- new users are offered 100 Cloud Phone minutes;
- registration supports Google or email;
- Cloud Phone profiles can use self-owned SOCKS5 proxies;
- Cloud Phone management exposes API/CLI/RPA/ADB-related capabilities;
- minute billing is tied to running Cloud Phone time;
- managed RPA is useful as a provider baseline but should not own Vitreum business logic.

References:

- https://www.morelogin.com/blog/free-cloud-phone
- https://www.morelogin.com/register
- https://guide.morelogin.com/api-reference/cloud-phone
- https://guide.morelogin.com/api-reference/getting-started
- https://guide.morelogin.com/rparobotic-process-automation/01-overview/01-rpa-introduction
- https://guide.morelogin.com/rparobotic-process-automation/02-using-rpa/02-create-schedule
- https://support.morelogin.com/en/articles/10204320-self-owned-proxy-settings
- https://support.morelogin.com/en/articles/10198915-create-cloud-phone-profiles

### Required first provider gate — NO Instagram

Before any account-touching test:

1. Confirm the free trial and exact feature availability.
2. Create one Cloud Phone only.
3. Bind one stable approved SOCKS5 route before runtime start.
4. Measure power-on -> runnable -> ADB -> automation-ready time.
5. Verify route/egress without opening Instagram.
6. Run a harmless system-app UI test.
7. Stop/start and verify persistent local test state.
8. Confirm observed egress remains the intended route.

If trial API/ADB is unavailable, record that restriction. Do not work around it by touching Instagram.

## Vitreum actuator boundary

Primary test path:

```text
Mock Coach
   |
   v
Typed ActionPlan
   |
   v
Vitreum AndroidActuator
   |
   +--> managed Cloud Phone adapter
   |
   +--> self-hosted Android adapter
   |
   v
ADB + UIAutomator2/Appium
   |
   v
official Instagram Android app
```

Provider-native RPA may be benchmarked secondarily, but the primary product interface should remain Vitreum-owned so the same command contract can move between managed and self-hosted runtimes.

## Mock Coach ActionPlan

Representative QA shape:

```json
{
  "plan_version": "gap009.qa.v1",
  "account_ref": "qa_account_a",
  "expected_instagram_identity": "vitreum_1",
  "route_ref": "qa_route_a",
  "commands": [
    {"type": "FOLLOW", "target_account": "vitreum_2"},
    {"type": "LIKE_MEDIA", "target_media": "<QA-owned media>"},
    {"type": "COMMENT_MEDIA", "target_media": "<QA-owned media>", "text": "<approved text>"}
  ],
  "hard_stops": [
    "unexpected_identity",
    "login_required",
    "challenge_or_checkpoint",
    "account_warning",
    "action_restricted",
    "route_mismatch",
    "ambiguous_write_result"
  ]
}
```

The Coach proposes; deterministic authorization, idempotency, routing, execution, verification and audit remain outside the model.

## Self-hosted candidates already identified

### redroid / Nredroid

Primary open-source baseline to test for:

- independent persistent Android `/data`;
- multi-instance operation;
- ADB compatibility;
- static proxy/network controls;
- ability to queue a limited number of active runtimes over many stopped identities.

Reference:
https://github.com/remote-android/redroid-doc

### Xenoid

High-value wrapper/reference because its public design emphasizes persistent redroid instances and fail-closed proxying/quarantine rather than silently exposing direct egress.

Reference:
https://github.com/Umiade/xenoid

### android-cloud-phones

Useful architectural reference for a per-account network namespace + tun2socks sidecar + persistent Android data design. Treat as a young project whose invariants must be reproduced independently, not trusted by claim.

Reference:
https://github.com/Yklein888/android-cloud-phones

### Anbox Cloud

Keep as an infrastructure comparator, not a default winner. Compatibility, GMS/Play dependencies, Android identity continuity and Instagram behavior must be verified rather than assumed.

Reference:
https://canonical.com/anbox-cloud/docs/

## Functional QA after non-Instagram infrastructure gate

Only after separate owner authorization:

- one-time interactive login/2FA;
- exact expected account identity validation;
- stop/start session persistence;
- FOLLOW read-before-write -> write once -> read-back -> idempotency -> cleanup;
- LIKE on QA-owned media with read-back/idempotency/cleanup;
- COMMENT exact approved text -> exact read-back -> no duplicate -> cleanup;
- route mismatch, challenge, login-required or ambiguous mutation => immediate hard stop.

## Capacity model to measure

Do not assume 10 concurrent Android runtimes.

Measure:

- cold and warm startup;
- app-ready time;
- per-command latency;
- shutdown time;
- persistent state size;
- 1 active slot;
- 2 active slots.

Target topology to validate:

```text
10 persistent identities on storage
          |
          v
      scheduler
          |
          +--> active slot 1
          +--> active slot 2 only if backlog justifies it
```

## Cost interpretation

For a workload such as 10 accounts x 10 running minutes/day x 30 days:

```text
10 x 10 x 30 = 3,000 device-minutes/month
```

Queueing reduces concurrent compute requirements and elapsed resource pressure; it does **not** reduce total provider device-minutes if every account still runs for the same duration.

## Non-goals / prohibited assumptions

- Do not call any unofficial path ban-proof.
- Do not use a successful one-off write as evidence of long-term account safety.
- Do not rotate network identity because an Instagram action fails.
- Do not start provider signup, paid capacity, proxy purchase, Instagram login or write solely from this document.
