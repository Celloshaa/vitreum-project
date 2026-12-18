# Vitreum Chrome Control Architecture — 2026-12-01

Status: **CURRENT technical authority for Vitreum-owned browser control**

## 1. Decision

Vitreum controls a normal Chrome-compatible browser through a small Vitreum-owned control layer.

The browser runtime and the control layer are separate concerns:

- **browser runtime**: a normal Chrome-compatible runtime available on the same host as Vitreum;
- **Vitreum controller**: selects the customer profile, starts/attaches/stops the active runtime through a backend boundary, binds or clears any optional proxy route, and exposes runtime state;
- **product/runtime policy**: decides which customer/profile should be active and when.

**Current owner decision (2026-12-04): the runtime is a dedicated Vitreum Browser.** It is a normal Chromium-compatible runtime controlled by Vitreum behind `RuntimeBackend`. Developer Browser is no longer the target runtime for Vitreum Browser logins. This scope is product-specific: Developer Browser remains available for general Developer/model web operations and operator workflows outside the customer-runtime boundary.

Phase 1 uses one logical active managed browser runtime slot. Each customer has one durable profile that is activated into that slot; inactive profiles remain stored without requiring always-on browser processes. The control layer remains independent of the exact Chrome/Chromium distribution so the binary can be replaced without redesigning product/profile/session semantics.

## 1.1 Product connection flow

The customer-facing product flow has two separate Instagram connections:

1. the customer signs into the Vitreum dashboard and connects Instagram through the official Zernio flow; this remains the primary/official provider connection;
2. only if the customer enables Instagram Coaching, Vitreum asks for a separate Instagram login into that customer's durable browser profile.

The second login does not replace or merge with Zernio. It exists only to establish the Instagram login needed for Instagram Coaching.

## 2. Canonical implementation

Source:

- `src/goose_video_studio/vitreum_browser/controller.py`
- `src/goose_video_studio/vitreum_browser/__init__.py`
- `tests/unit/test_vitreum_browser_control.py`

Public primitives:

- `ChromeController`
- `ProxyBinding`
- `ChromeLaunchRequest`
- `BrowserState`
- `RuntimeBackend`
- `NativeChromeBackend`

## 3. Minimal controller contract

One controller instance represents one active browser runtime slot. Customer identity is represented by a logical `profile_id`, not by a permanently running process or one machine-specific directory.

Required operations:

1. `activate(profile_id, proxy=...)`
   - materialize/restore the selected customer Chrome profile for the current runtime;
   - if the same live profile+network binding is already active, do nothing;
   - otherwise persist/detach the previous profile safely before activating the requested one.
2. `set_proxy(proxy | None)`
   - keep the same customer profile;
   - change only the browser network binding when policy requires it.
3. `stop()`
   - stop/detach the active runtime cleanly;
   - persist the customer profile; do not delete it.
4. `state()`
   - return the active logical profile, runtime identity, network-binding state, and start time.

Each customer has one durable Chrome profile. After the first successful login, cookies, local storage, IndexedDB and normal browser session state remain Chrome-owned inside that profile so routine profile switches, runtime restarts and server replacement must not introduce a routine re-login assumption.

The durable profile is persisted as a runtime-independent encrypted artifact that excludes transient Chrome locks/caches and can be materialized into a compatible Chrome runtime on the same host or another server/path. Profile identity is stable and tenant-derived; route/proxy binding is reapplied independently. The existing `ProfileVault` archive/external-key design is useful evidence for this shape. P1-02.13 must still prove the current implementation on a clean compatible target.

## 4. Proxy model

`ProxyBinding.server` is deliberately a **Chrome-native proxy-server string**, not a Vitreum protocol enum.

Vitreum does not maintain an allowlist such as HTTP/HTTPS/SOCKS5. The controller passes the requested value to Chrome's native `--proxy-server` mechanism after basic safety validation.

This keeps the controller compatible with the proxy forms supported by the selected Chrome build now or later.

Proxy credentials must not be embedded in Chrome command-line arguments. When an upstream route requires credentials, protocol conversion, VLESS, or another transport that Chrome should not handle directly, expose a normal local proxy endpoint to Chrome through a small adapter such as Xray:

`Chrome -> localhost proxy -> route adapter -> upstream route`

The adapter is not part of `ChromeController`.

Current Phase-1 network policy uses one **approved shared route** for Instagram Coaching logins initially. The route is **login-scoped**, not host-wide: Vitreum binds it only to the active logical Vitreum Browser login profile; host traffic and unrelated processes/logins remain on their normal/native network. The same approved route may be reused across customer logins when account-safety evidence permits. Whether that route is trial, paid shared residential, or later dedicated Static ISP is a provider/procurement decision outside `ChromeController`. Per-customer IP/proxy assignment is optional later only if measured safety, continuity or operational evidence requires it.

## 5. Browser backend boundary

`RuntimeBackend` is the execution boundary between Vitreum's browser policy and the dedicated Chromium-compatible runtime.

Current authority:

- **Dedicated Vitreum Browser is the current product runtime decision** for Instagram Coaching logins;
- start with a stock/stable Chromium-compatible runtime and the smallest necessary control surface;
- exact binary/distribution/version channel remains replaceable behind `RuntimeBackend`;
- one logical active managed runtime slot is sufficient in Phase 1;
- customer profile identity, durability and switching belong to Vitreum, not to Developer Browser or a user personal browser;
- inactive customer profiles must not require continuously running browser processes;
- network binding must be scoped to the active runtime only.

`NativeChromeBackend` and the existing direct-process evidence are now valid starting substrates for the dedicated runtime path, provided they are tightened to the current resource/safety requirements and remain behind `RuntimeBackend`. This does not freeze the exact executable distribution.

The runtime should preserve ordinary browser behavior. Do not introduce anti-detect/fingerprint spoofing/randomization, stealth patches, CAPTCHA bypass or platform-detection evasion as a substitute for account-safety engineering.

## 6. What does not belong in this controller

Do not add the following to `ChromeController`:

- proxy-provider names or APIs;
- provider credentials;
- customer billing or route procurement;
- Instagram login/restriction logic;
- Community Coach behavior;
- action pacing/quotas;
- anti-detect or fingerprint spoofing;
- proxy rotation policy;
- country selection policy;
- account recovery policy;
- multi-customer scheduling;
- production secrets storage.

Those concerns belong above or below the controller as separate components.

## 7. Proven evidence vs. remaining gates

Earlier direct-process Chrome tests remain valid evidence that the generic plumbing can support persistent profiles, browser-local proxying, host-route separation and fail-closed proxy behavior.

Those tests do **not** prove the final current-runtime contract by themselves. The remaining browser-runtime gates are:

- implement the dedicated Vitreum Browser as the current runtime through the generic backend boundary;
- persist and restore a customer profile without requiring routine re-login;
- switch between customer profiles safely;
- prove the persisted profile can be restored on another compatible browser/runtime host;
- keep network policy independent from profile identity: the purchased/shared Vitreum Browser route is bound only to the active logical Vitreum Browser login, while host and unrelated browser traffic stay native;

Do not convert historical direct-process evidence into a requirement to launch a second Chrome process.

## 8. Current network position

The Flame/VLESS/Xray qualification work remains useful network and adapter evidence, but it is not the definition of customer identity.

Current product rule:

- customer identity continuity lives in the durable Chrome profile;
- the current purchased/shared route is reused across Vitreum Browser logins initially;
- Vitreum applies that route only to the active logical Vitreum Browser login profile, never OS/host-wide;
- unrelated Developer Browser sessions and host traffic remain on native networking;
- per-customer dedicated/static IP is **not a current requirement**;
- revisit per-customer routing only if measured evidence shows the shared route is inadequate;
- keep all provider-specific details outside the generic browser controller; add only the minimum runtime/backend adapter required for session-scoped route binding.

## 9. Current decision: how the Instagram Coaching login is presented

“Instagram Coaching” is the customer-facing name of the optional Vitreum Browser Instagram login/activation surface. The retired “Advanced Interaction” label referred to the same surface and is not a second coaching product, a second Growth Coach workflow, or another coaching feature.

The customer-facing second Instagram authentication is now decided at the **product UX level**:

- inside Vitreum, Instagram Coaching opens a short-lived **full-screen** interactive handoff only for first authentication or genuine Instagram re-auth/recovery;
- that handoff shows the **real `instagram.com` page** running in the customer's durable Chrome profile;
- visual delivery is continuous/event-driven rather than periodic screenshot polling, and the customer should experience normal mobile touch/keyboard interaction rather than a remote-desktop/debug surface;
- the customer types username/password, verification codes and challenge responses directly into the real Instagram page;
- Vitreum does **not** render its own username/password/OTP form, clone Instagram HTML, or embed Instagram itself in a direct iframe;
- Vitreum observes only the high-level authentication/session state required to know when login is complete or re-authentication is needed;
- after successful login, verify the exact expected Instagram identity, close the interactive viewer, checkpoint/persist the same customer profile artifact, and release interactive runtime resources;
- later routine product use shows Instagram Coaching as on and does not reopen login; only genuine Instagram re-auth/recovery may reopen the handoff;
- future Instagram login/challenge UI changes surface naturally through the real browser page rather than requiring Vitreum to duplicate Instagram's forms.

**Presentation transport decided — 2026-12-07 and refined through 2026-12-17.** The CDP/JPEG/MJPEG customer viewer is rejected because it produces visibly soft, synthetic interaction and can degrade to stalled/black rendering. The durable one-slot Chromium/profile architecture remains unchanged. The accepted presentation is FloeBrowser native live semantic DOM projection (`DOMBrowserView`) of the same active Vitreum Browser target, with source Chromium authoritative and input returned to the source. Whole-page screenshot/MJPEG, video/WebRTC/Neko/Hyperbeam remote-display streaming, CDP screencast, full-page canvas and VNC are not the customer path. See the ADR and `VITREUM_ADVANCED_INTERACTIVE_BROWSER_STREAMING_RESEARCH_2026-12-07.md` for historical evaluation evidence.
## 10. Superseded Developer Browser investigation evidence — 2026-12-04

P1-02.10 produced a concrete runtime-capability finding. This is implementation evidence, not a change to the product UX decision above.

### 10.1 What is now hosted-green on the Vitreum side

Exact Vitreum SHA `099562d40afc4fa27baf660a5d65604ff237ca5d`, full Verify Vitreum run `47454493439` success, proves:

- `VitreumBrowserSession` composes route lifecycle outside `ChromeController`;
- required routes are established before browser activation and route failure tears the browser slot down fail-closed;
- only loopback route endpoints are accepted by the Vitreum composition;
- logical profile directories survive stop/start and safe switching in hosted tests;
- a separately controlled browser slot remains direct/native while the Vitreum Browser slot is route-bound;
- proxy-adapter liveness and dead-thread stop handling are explicit;
- `FlameRouteAdapter` exposes a reusable local-route lifecycle.

These tests prove Vitreum semantics. They remain reusable on the dedicated Vitreum Browser path.

### 10.2 What the current Developer Browser API actually provides

A read-only Browser probe succeeded. Developer source at the current installed/repository generation was then inspected read-only. The current public/model-facing Browser contract intentionally removes raw profile, user-data-dir, proxy-server, CDP and lifecycle configuration.

On Linux:

- the persistent/default Browser path uses the owner's existing signed-in Chrome profile and native network settings;
- isolated mode is implemented with CDP `Target.createBrowserContext`;
- those isolated browser contexts are ephemeral and are disposed as lifecycle contexts;
- the internal context state tracks target/context/auth lifecycle but does not provide a named durable customer-profile persistence contract.

Therefore neither current mode satisfies Vitreum's requirement for **one isolated durable Chrome profile per customer**. The owner's persistent Developer Browser profile must never be reused as a customer profile, and an ephemeral isolated context must never be labeled durable.

### 10.3 Owner resolution

The owner chose not to spend additional product time extending Developer Browser. The Developer Browser path is superseded.

Vitreum will implement the required durability/isolation/network semantics directly in its own dedicated Chromium-compatible runtime behind `RuntimeBackend`. The investigation above remains useful evidence explaining why the path changed.

### 10.4 Current acceptance consequence

P1-02.10 is **IN_PROGRESS** and no longer blocked on Developer. The next implementation is the concrete dedicated Vitreum Browser backend. P1-02.11 must not begin until P1-02.10 proves one durable profile/customer, safe stop/start/switching, one active runtime slot, session-scoped route binding, native host traffic and fail-closed route behavior.

## 11. Dedicated Vitreum Browser account-safety and resource contract

### 11.1 Normal-browser principle

The purpose is to preserve ordinary browser compatibility and customer account continuity, not to hide automation. Start with standard Chromium-compatible behavior and stable customer profile state. Do not add anti-detect/fingerprint spoofing/randomization, stealth patches, challenge bypass or platform-detection evasion.

### 11.2 Resource principle

Phase 1 has one logical active runtime slot. Profiles are durable storage artifacts; a customer does not require an always-running browser when inactive. Normal Chromium renderer/helper processes do not constitute a browser pool. Concurrency is added only after measured need.

### 11.3 Account-risk principle

Later live actions must be authorized, exact-account verified, route/profile verified, conservative in pacing, and stop on challenge/restriction/ambiguity. Risk envelopes are calibrated empirically. Zero-ban or zero-restriction guarantees are not valid acceptance claims.
## Login presentation override — 2026-12-07

For Instagram Coaching login/challenge/recovery only, customer presentation is a short-lived semantic projection of the **existing Vitreum-owned Chromium target**. The source Chromium/profile/proxy/CDP lifecycle stays authoritative. Whole-page CDP screenshot/MJPEG and remote-display/video streaming are not the customer experience. The accepted implementation is a thin adapter around the pinned, qualified FloeBrowser projection library attached to the existing `targetId`; destroying the projection must not close or migrate the source tab/profile. Normal post-login Instagram Coaching automation has no customer viewer and is architecturally separate.
