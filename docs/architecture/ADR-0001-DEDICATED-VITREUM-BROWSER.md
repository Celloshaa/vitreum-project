# ADR-0001 — Dedicated Vitreum Browser Runtime

Date: 2026-12-04
Status: **ACCEPTED — owner decision**
Scope: P1-02 Advanced browser runtime

## Context

Vitreum needs an Advanced browser plane for customer-authorized operations that are not sufficiently covered by the official Zernio/API plane. The runtime must support one durable browser profile per customer, safe profile switching, a session-scoped network route, real customer authentication on the real site, and later controlled automation evidence.

The earlier plan targeted Developer Browser. P1-02.10 proved the generic Vitreum-side profile/route semantics and then inspected the real Developer Browser boundary. Developer Browser intentionally exposes page-level control around the owner's persistent browser profile or ephemeral isolated browser contexts; it does not provide the named durable per-customer profile + Vitreum-owned session-route contract required by the product.

Exact supporting Vitreum evidence before this decision:

- executable SHA `099562d40afc4fa27baf660a5d65604ff237ca5d`;
- full hosted run `47454493439` — success;
- `AdvancedBrowserSession`, fail-closed route lifecycle, loopback-only route binding, profile-directory stop/start/switch tests and reusable Flame route lifecycle are already hosted-green.

## Decision

Vitreum will use a **dedicated Vitreum Browser runtime** for the Advanced plane.

This means:

- Vitreum owns the runtime lifecycle and customer profile mapping;
- the runtime uses a normal Chromium-compatible browser implementation behind `RuntimeBackend`;
- exact browser binary/distribution remains replaceable and is an implementation choice, not product semantics;
- Phase 1 uses **one managed active browser runtime slot**; customer profiles are switched into that slot instead of keeping one running browser per customer;
- each customer has one durable browser profile containing normal browser-managed cookies, local storage, IndexedDB and session state;
- inactive customer profiles consume durable storage but do not require continuously running browser processes;
- the configured local route is bound only to the active Advanced runtime; host traffic remains native;
- no host-global proxy is allowed;
- no parallel browser pool, per-customer always-on browser fleet or second product browser runtime is required in Phase 1.

For the owner-approved Development Xray route, set `VITREUM_ADVANCED_SOCKS5_PORT=10808` in the Development service environment before activation. Chromium uses that loopback listener for the lifetime of the Advanced session. An unavailable configured listener blocks activation and loss of the listener closes the viewer on the next status check. The existing managed Flame route remains the default for environments without a selected external listener.

## Browser normality and account-safety principles

The goal is compatibility with ordinary browser behavior and account continuity, **not evasion of platform detection**.

Required:

- use a stable, standard Chromium-compatible browser/runtime with minimal necessary control flags;
- keep customer browser identity/profile state stable rather than randomizing it;
- preserve normal browser storage/cookie behavior;
- customer enters credentials, verification codes and challenges only in the real website shown by the browser;
- exact expected account/profile/network context is verified before later writes;
- stop on challenge, restriction, ambiguous authentication state or unexpected account identity;
- automation rate/cooldown/eligibility is conservative and empirically calibrated in later evidence gates;
- zero-ban/zero-restriction guarantees are not claimed.

Explicitly prohibited as the default architecture:

- anti-detect browsers;
- fingerprint spoofing or randomization;
- stealth patches whose purpose is to hide automation;
- CAPTCHA/challenge bypass;
- platform-detection evasion;
- fake Instagram credential forms;
- storing Instagram passwords/OTP/challenge answers in Vitreum state/logs.

## Resource discipline

Phase 1 optimizes for correctness and low server waste:

1. one active managed Vitreum Browser runtime slot;
2. one durable profile artifact/directory per customer;
3. graceful stop before switching customers;
4. inactive profiles remain stored but have no required running browser process;
5. concurrency/browser pools are deferred until measured demand requires them;
6. normal Chromium child processes are implementation detail and do not change the one-logical-runtime-slot rule.

## Advanced Second Login presentation

The December 13 incident exposed two differences in the semantic DOM viewer.
The original Instagram password eye could still show masked text in the viewer,
and the Android handoff became gray and unresponsive during a real challenge.
The pinned FloeBrowser recorder masks password inputs independently of the
source browser. Vitreum requires the rendered result of the website's own action.

The authenticated viewer relays Chromium's composited page frames and sends
human input to the same source target through CDP. Chromium renders the original
DOM, nested frames, field masking and site dialogs on its own. Source-opened
popup targets belong to the same viewer lease. The viewer controls resize and
browser history through Chromium. It does not interpret challenge content or
submit input on the customer's behalf. Frames and input stay in the live
authenticated channel and are not retained, cached or logged. The existing
runtime slot, browser process, profile, network route and ownership continue to
apply.

## Checkpoint deployment

Worker replacement requires the existing encrypted portable profile store on an
approved shared filesystem with cross-host advisory locks and atomic rename.
Development accepts that filesystem through
`VITREUM_BROWSER_PROFILE_ARTIFACTS_MOUNT` and stores checkpoints under
`VITREUM_BROWSER_PROFILE_ARTIFACTS_ROOT`. The launcher refuses an unmounted
destination or a key reference stored on that mount.
`VITREUM_BROWSER_PROFILE_KEY_FILE` points to the independently provisioned key.
Transfer the existing encryption key through the approved secrets authority
when moving existing checkpoints so they remain readable. The local Development
configuration can still run the product but does not demonstrate worker recovery.
After acquiring the writer lock, a worker restores the latest encrypted
checkpoint even if an earlier activation left a local copy. An interrupted
browser leaves an existing checkpoint intact for recovery.

## Consequences

- Developer Browser is no longer the target runtime for Vitreum Advanced sessions.
- This is **not** a global deprecation of Developer Browser. Developer Browser remains an operator/model tool for general web work outside the product-owned customer runtime, including authorized website navigation, provider/admin dashboards, API-key retrieval when authorized, and similar project operations.
- The prior Developer Browser investigation remains evidence explaining this decision, not a current dependency.
- `ChromeController`, `AdvancedBrowserSession`, `ProxyBinding`, `AuthenticatedHttpProxyAdapter` and `FlameRouteAdapter` remain reusable.
- P1-02.10 is no longer blocked on Developer; it remains **IN_PROGRESS** until a concrete Vitreum-owned backend passes the original lifecycle/network acceptance.
- P1-02.11 real Instagram second-login UX remains gated behind P1-02.10 acceptance.
- Cross-host encrypted profile restore requires acceptance evidence before the current Advanced login task can close.

## Non-decisions / still open

The following are not frozen by this ADR:

- exact Chrome vs Chromium distribution/version channel;
- exact process supervisor implementation;
- whether later non-interactive work may use a background/headless mode;
- future concurrency/pool size;
- future per-customer network/IP policy.

Any later choice must preserve the durability, isolation, normal-browser, fail-closed and resource-discipline invariants above.
