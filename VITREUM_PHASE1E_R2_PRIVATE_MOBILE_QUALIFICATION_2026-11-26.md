# Phase 1E-R2 — Narrow Private-Mobile Qualification

Status date: 2026-11-26
Shrimp task: `65a68a52-f64b-446a-90c5-0839b8950b54`
Status: **BLOCKED — live qualification not complete**

## Scope

Authorized QA only:

- `vitreum_1`
- `vitreum_2`

This qualification covers only the missing Community write surface behind a narrow saved-session actuator. It does not authorize crawling, mass action, quota testing, fresh-login retry loops, proxy rotation, or customer deployment.

## Existing safety/session primitives reused

The current private-mobile runtime already provides:

- encrypted `SessionStore` state under `.state/`;
- encrypted immutable account profile state;
- pinned device identity;
- exact per-account proxy-route fingerprint when a proxy is explicitly configured;
- observed egress-IP pinning;
- fail-closed profile drift detection;
- explicit operator-only network rebind;
- typed hard-stop handling for challenge, suspension, login-required, wait/throttle and feedback signals.

The profile/network check occurs before private-mobile actuation. There is no shared/default proxy fallback.

## Implemented NarrowFallbackAdapter

Created:

- `poc/instagram_connection/narrow_fallback_adapter.py`
- `poc/instagram_connection/test_narrow_fallback_adapter.py`

The adapter is deliberately **saved-session only**:

- it has no login/bootstrap method;
- a missing authenticated session returns typed `SESSION_MISSING / reconnect_required`;
- it loads only encrypted `SessionStore` state;
- it applies the existing pinned device/network profile before actuation;
- it serializes each account with an in-process per-account lock;
- production is expected to add the existing architecture's durable per-account lease when multiple worker processes are present;
- it never exposes session secrets to AI.

Supported narrow actions:

- FOLLOW / UNFOLLOW with friendship-state read-before-write and read-back;
- LIKE / UNLIKE with `Media.has_liked` read-before-write and read-back;
- contextual COMMENT with own-comment idempotency, exact post-write read-back, and deterministic `comment_bulk_delete` cleanup.

Typed safety mapping includes:

- `AccountSuspended` / `ChallengeRequired` -> `attention_required`;
- `LoginRequired` -> `reconnect_required`;
- `PleaseWaitFewMinutes` / `ClientThrottledError` / `FeedbackRequired` -> `temporarily_limited`;
- pinned profile drift -> `attention_required`.

No automatic login retry, network migration or proxy rotation is performed.

## Installed runtime evidence

Current private-mobile runtime remains the pinned existing implementation:

- `instagrapi==3.0.14`

Verified installed method/return surface includes:

- `user_follow`, `user_unfollow`, `user_friendship_v1`;
- `media_like`, `media_unlike`, `media_info`;
- `media_comment`, `media_comments`, `comment_bulk_delete`;
- relationship `following` / `outgoing_request`;
- media `has_liked`;
- comment `pk`, `text`, and actor identity.

The current research order remains binding: validate the existing instagrapi path first; do not change library, account identity and network identity in the same live test. `aiograpi` remains the production-runtime challenger after functional/session parity is proven; no migration was attempted while the canonical QA sessions are absent.

## Focused no-network verification

The adapter was verified without any Instagram request:

- Python compile passed;
- `git diff --check` passed for the R2 files;
- focused unit suite passed **10/10** tests.

Covered cases:

1. missing session fails closed without login;
2. profile drift blocks before write;
3. `LoginRequired` is a typed hard stop;
4. FOLLOW existing-state idempotency;
5. FOLLOW write + read-back;
6. LIKE existing-state idempotency;
7. LIKE write + read-back;
8. COMMENT write + read-back + cleanup;
9. COMMENT existing-state idempotency;
10. stable per-account serialization lock.

## Current authenticated-session evidence

Canonical QA keys:

- `vitreum_1` -> `351e4b24df6a07d70088`
- `vitreum_2` -> `6f1f58d965bd986c6840`

For both accounts:

- encrypted `*.profile.enc` exists;
- `*.session.enc` does **not** exist;
- legacy `*.session.json` does **not** exist.

Only filename/existence metadata was inspected; encrypted profile contents and secret values were not exposed.

Developer secure credential inventory was also checked by metadata only. It contains Cloudflare/GitHub credentials but **no Instagram QA credential identity**.

Therefore a fresh private-mobile login was not attempted and plaintext credential hunting was not performed.

## Resource evidence

Idle saved-session worker baseline on the current Runner:

- Python worker Working Set: approximately **45.66 MB**
- Python worker Private memory: approximately **38.41 MB**
- CPU time observed after startup/idle sample: approximately **1.594 s**

The measurement used an adapter instance only and made no Instagram request.

Active-action CPU/RAM and latency cannot yet be measured because no approved authenticated QA session is present.

## 10-customer infrastructure implication

The measured idle Python footprint supports the intended low-fixed-cost shape better than a permanently resident Android/Appium stack:

- shared modest server;
- on-demand/pooled workers;
- durable per-account execution lease;
- serialized writes per account;
- encrypted tenant-scoped session/device/network state;
- no GPU;
- no permanent worker process required per customer.

This is an **infrastructure observation only**, not an account-safety selection. Candidate B cannot outrank Candidate A until comparable live safety/restriction evidence exists.

## Remaining R2 acceptance gates

R2 must remain pending until:

1. an approved one-time bootstrap supplies an authenticated QA session through a secure credential/session path;
2. saved session survives process restart without fresh login;
3. `vitreum_1` session identity is validated;
4. FOLLOW between authorized QA accounts is executed with read-back/idempotency/cleanup as appropriate;
5. LIKE on QA-owned media is executed with read-back/idempotency and cleanup;
6. contextual COMMENT on QA-owned media is executed with read-back and deterministic cleanup;
7. the same required coverage is obtained on `vitreum_2`;
8. any challenge/restriction/wait/feedback/login-required signal is proven to hard-stop execution;
9. active CPU/RAM and action latency are measured;
10. pooled/serialized recovery burden is documented.

## Current conclusion

Candidate B is **not qualified or rejected yet**.

Its deterministic adapter, encrypted-state boundary, network/profile drift protection, idempotency contract and low idle resource footprint are now implemented and locally verified. Live qualification is blocked by the absence of authenticated saved sessions and the absence of an approved Instagram QA credential identity in Developer Vault. No unsafe credential recovery or fresh-login workaround was attempted.
