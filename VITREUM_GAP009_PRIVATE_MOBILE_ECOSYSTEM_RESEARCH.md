# Vitreum GAP-009 — Private/Mobile Instagram Ecosystem Research

Date: 2026-11-26
Status: research evidence for GAP-009 only; no production selection and no live customer action.

## 1. Scope

Vitreum already uses Zernio for official Instagram capabilities. This research is limited to self-hosted fallback execution for mandatory Community writes that remain unavailable through the selected official path. The production requirement is autonomous operation after one-time activation, with account safety first and low fixed cost for roughly 10 customer businesses.

Evaluation dimensions:
- exact Follow / Unfollow / Like / Comment coverage;
- saved-session persistence across process/server restart;
- stable device identity and network/proxy attachment;
- typed challenge/restriction/login-required handling;
- read-back/idempotency feasibility;
- maintenance activity and protocol update cadence;
- license and source availability;
- deployment fit for a small shared/on-demand worker pool;
- absence of a new mandatory hosted/provider dependency.

No project is accepted as reliable merely because of stars, README claims, or popularity.

## 2. Shortlist conclusion

### A. instagrapi — primary baseline

Repository: https://github.com/subzeroid/instagrapi
Releases: https://github.com/subzeroid/instagrapi/releases
Changelog: https://github.com/subzeroid/instagrapi/blob/master/CHANGELOG.md
Documentation: https://subzeroid.github.io/instagrapi/

Disposition: PRIMARY BASELINE for controlled qualification.

Evidence:
- Actively maintained through late 2026 with frequent protocol/transport fixes and releases.
- MIT licensed.
- Exposes private/mobile Follow and Unfollow methods (`user_follow`, `user_unfollow`), media Like/Unlike, media Comment, comment Like/Unlike and related read methods.
- Provides explicit settings persistence APIs (`get_settings`, `dump_settings`, `load_settings`) that retain cookies/auth state, device settings, UUIDs, user-agent/locale/timezone and related session identity.
- Supports explicit per-client proxy configuration.
- Exposes typed exception classes for important stop conditions including ChallengeRequired, LoginRequired, PleaseWaitFewMinutes, FeedbackRequired, ClientThrottledError and AccountSuspended.
- Project guidance explicitly recommends retaining the same session/device profile and stable network identity rather than repeatedly fresh-login or churn network identity.
- Documentation also acknowledges that private API automation is inherently more fragile than official API access, which matches Vitreum's fallback-only boundary.

Engineering implication:
- Vitreum should consume only the narrow missing-write surface through its own adapter rather than expose the entire library.
- Durable encrypted account state and a per-account execution lease can remain Vitreum-owned while compute is pooled/on-demand.
- This project is strong enough to be the reference implementation for later controlled QA, but account-safety claims still require Vitreum's own live evidence.

## 3. aiograpi — primary async challenger

Documentation: https://subzeroid.github.io/aiograpi/
Source family: https://github.com/subzeroid/aiograpi

Disposition: PRIMARY CHALLENGER, subject to exact parity verification against the required methods.

Evidence:
- Current async private Instagram client in the same maintained project family.
- Supports saved settings/session reuse, device/session state and proxy configuration.
- Documents Follow/Unfollow, Like/Unlike, media Comment, comment Like/Unlike and comment deletion/read surfaces.
- Uses the same general saved-session/device-identity model suitable for per-account durable state.
- Current 2.x documentation includes modern login/transport migration guidance.

Engineering implication:
- For a Vitreum Python worker pool, native async execution may reduce process/thread overhead when multiple accounts are scheduled, but this is an architectural hypothesis until measured.
- Before replacing instagrapi as baseline, verify exact action/read-back/error parity and maintenance cadence for every GAP-009 command.
- Do not change library + account bootstrap + network topology simultaneously during QA; isolate variables.

## 4. aiograpi-rest — deployment-boundary reference, not engine baseline

Repository: https://github.com/subzeroid/aiograpi-rest

Disposition: OPTIONAL REFERENCE / POSSIBLE FORK, not current core recommendation.

Evidence:
- MIT-licensed REST/Docker wrapper around aiograpi.
- Provides a process/service boundary and health-oriented deployment shape useful for non-Python callers or worker isolation.
- The observed published v6 line pins an older aiograpi generation than the current 2.x documentation.

Engineering implication:
- Vitreum is already Python-capable and does not need an extra REST hop solely to use aiograpi.
- If process isolation becomes valuable, a thin Vitreum-owned service or an updated fork is preferable to freezing on an older wrapped dependency.

## 5. dilame/instagram-private-api — reject as current production base

Repository: https://github.com/dilame/instagram-private-api

Disposition: REJECT for current Vitreum base.

Evidence:
- Public Node.js repository is no longer a convincing current-maintenance baseline for a production private Instagram transport.
- Public project material directs users toward a newer private/paid repository and public issues contain repeated activity/maintenance concerns.
- Historical session/device abstractions are useful background but do not offset current maintenance risk.

Engineering implication:
- Do not base GAP-009 on this public package or old forks unless a future independently maintained fork demonstrates current protocol parity.

## 6. Gitee findings

Example mirror: https://gitee.com/crawler-hub/instagrapi

Disposition: no independent strong Gitee candidate identified in this pass.

Evidence:
- The strongest relevant Gitee result found is effectively an instagrapi mirror rather than a distinct maintained implementation.
- Other surfaced projects/forks were older generic Instagram automation packages without stronger maintenance/session-safety evidence than the subzeroid family.

Engineering implication:
- Gitee remains worth monitoring for mirrors/forks, but no Gitee-specific engine currently displaces instagrapi/aiograpi.

## 7. molkex/instagram-private-api — watchlist only

Repository: https://github.com/molkex/instagram-private-api

Disposition: WATCHLIST; DO NOT SHORTLIST FOR PRODUCTION YET.

Evidence:
- Public project claims modern mobile/TLS-signing support, broad Instagram actions, and Python/TypeScript surfaces.
- Its documented architecture includes an external/managed signer or separate signer daemon/commercial access path.
- Several safety/performance claims are project-authored assertions and are not independently established by the evidence reviewed here.

Engineering implication:
- The mandatory signer/commercial boundary may conflict with the owner's requirement to avoid buying another provider-like dependency.
- Reconsider only if source completeness, self-hostability, licensing, signer independence and protocol maintenance can all be independently verified.

## 8. What this survey does NOT establish

This research does not establish that any private/mobile client prevents bans, challenges or restrictions. No unofficial client can make that guarantee from the evidence reviewed.

It also does not establish that residential/mobile/proxy routing is inherently safe. Network identity is a separate RS3 decision and must be backed by official network documentation, comparable-product public evidence and measured QA.

## 9. Production-oriented architecture implied by the evidence

The private/mobile branch worth testing is narrow and Vitreum-owned:

```text
Vitreum typed ActionIntent
  -> policy / tenant authorization
  -> durable per-account execution lease
  -> NarrowFallbackAdapter
  -> instagrapi baseline OR aiograpi challenger
  -> encrypted saved session + device state
  -> account-pinned network route
  -> Instagram private/mobile surface
  -> deterministic read-back
  -> durable audit / stop state
```

Compute can be shared/on-demand. Account session/device/network state must not be shared.

## 10. RS2 decision

Carry forward:
1. instagrapi as the primary baseline.
2. aiograpi as the primary async challenger after exact parity verification.
3. aiograpi-rest only as an optional deployment-boundary reference.
4. molkex only as a watchlist item pending independent source/licensing/signer validation.

Reject for current base:
- dilame/instagram-private-api public package;
- stale/old generic forks;
- Gitee mirrors that add no independent maintenance evidence.

Next required research: determine the safest practical per-account network identity model and actual 10-customer cost before any live private-mobile qualification.
