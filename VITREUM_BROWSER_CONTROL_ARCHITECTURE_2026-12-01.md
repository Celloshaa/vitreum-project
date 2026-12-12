# Vitreum Chrome Control Architecture — 2026-12-01

Status: **CURRENT technical authority for Vitreum-owned browser control**

## 1. Decision

Vitreum controls a normal Chrome-compatible browser through a small Vitreum-owned control layer.

The browser runtime and the control layer are separate concerns:

- **browser runtime**: a normal Chrome-compatible runtime available on the same host as Vitreum;
- **Vitreum controller**: selects the customer profile, starts/attaches/stops the active runtime through a backend boundary, binds or clears any optional proxy route, and exposes runtime state;
- **product/runtime policy**: decides which customer/profile should be active and when.

For current development and testing, **Developer Browser is the browser runtime**. For production planning, use the same co-located host model: Vitreum and Developer may run on the same server and a Chrome-compatible browser runtime is available there. Vitreum must treat Developer Browser only as a browser runtime; no Developer-specific paths, product logic or assumptions belong in Vitreum's controller or business policy.

The control layer must remain independent of the concrete browser host so the same Vitreum profile/session logic can later use an equivalent Chrome-compatible runtime on another server without redesigning the product.

## 1.1 Product connection flow

The customer-facing product flow has two separate Instagram connections:

1. the customer signs into the Vitreum dashboard and connects Instagram through the official Zernio flow; this remains the primary/official provider connection;
2. only if the customer enables Advanced Community interaction, Vitreum asks for a separate Instagram authentication into that customer's durable browser profile.

The second authentication does not replace or merge with Zernio. It exists only to establish the browser session needed for Advanced Community actions.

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

Each customer has one durable Chrome profile. After the first successful login, cookies, local storage, IndexedDB and normal browser session state remain Chrome-owned inside that profile so routine profile switches and server restarts should not require another login.

The durable profile must be stored as a runtime-independent encrypted artifact that can be restored into a compatible Chrome runtime on the same host or another server. The existing `ProfileVault` archive/external-key design is useful evidence for this shape, but **cross-host restore is a required acceptance gate and is not yet proven**.

## 4. Proxy model

`ProxyBinding.server` is deliberately a **Chrome-native proxy-server string**, not a Vitreum protocol enum.

Vitreum does not maintain an allowlist such as HTTP/HTTPS/SOCKS5. The controller passes the requested value to Chrome's native `--proxy-server` mechanism after basic safety validation.

This keeps the controller compatible with the proxy forms supported by the selected Chrome build now or later.

Proxy credentials must not be embedded in Chrome command-line arguments. When an upstream route requires credentials, protocol conversion, VLESS, or another transport that Chrome should not handle directly, expose a normal local proxy endpoint to Chrome through a small adapter such as Xray:

`Chrome -> localhost proxy -> route adapter -> upstream route`

The adapter is not part of `ChromeController`.

Current Phase-1 network policy uses one purchased/shared route for Advanced Community sessions initially. The route is **session-scoped**, not host-wide: Vitreum binds it only to the active logical Advanced browser session/profile; host traffic and unrelated Developer Browser sessions remain on their normal/native network. The same purchased route may be reused across customer sessions. Per-customer IP/proxy assignment is optional later only if measured safety, continuity or operational evidence requires it.

## 5. Browser backend boundary

`RuntimeBackend` is the execution boundary between Vitreum's browser policy and whichever Chrome-compatible runtime is available.

Current authority:

- **Developer Browser is the current development/test runtime** on the co-located host;
- production may use the same co-located Developer+Vitreum host shape or another server exposing an equivalent Chrome-compatible runtime;
- a thin backend/adapter may be added only where necessary to let Vitreum activate, persist and switch its customer profiles through that runtime;
- Vitreum business/profile/session logic must not become Developer-specific.

The current Developer Browser API does not expose an arbitrary custom proxy endpoint at `new_page` creation. Therefore purchased-route binding is a required backend capability, not something to fake in product logic. If needed, add the smallest runtime/backend adapter that can create or attach the logical Advanced session with Vitreum's selected route while leaving the rest of Developer Browser and the host network unchanged. Do not solve this by launching a second Chrome.

`NativeChromeBackend` and direct process launching remain useful reference/PoC implementations, but they are **not the current product-runtime decision**. A backend change must not change customer profile identity, persistence, switching or network-policy semantics.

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

- use Developer Browser as the current runtime through the generic backend boundary;
- persist and restore a customer profile without requiring routine re-login;
- switch between customer profiles safely;
- prove the persisted profile can be restored on another compatible browser/runtime host;
- keep network policy independent from profile identity: the purchased/shared Advanced route is bound only to the active logical Advanced browser session, while host and unrelated browser traffic stay native;

Do not convert historical direct-process evidence into a requirement to launch a second Chrome process.

## 8. Current network position

The Flame/VLESS/Xray qualification work remains useful network and adapter evidence, but it is not the definition of customer identity.

Current product rule:

- customer identity continuity lives in the durable Chrome profile;
- the current purchased/shared route is reused across Advanced customer sessions initially;
- Vitreum applies that route only to the active logical Advanced browser session/profile, never OS/host-wide;
- unrelated Developer Browser sessions and host traffic remain on native networking;
- per-customer dedicated/static IP is **not a current requirement**;
- revisit per-customer routing only if measured evidence shows the shared route is inadequate;
- keep all provider-specific details outside the generic browser controller; add only the minimum runtime/backend adapter required for session-scoped route binding.

## 9. Current decision: how the second login is presented

The customer-facing second Instagram authentication is now decided at the **product UX level**:

- inside the Vitreum dashboard, Advanced Community opens a short-lived interactive live view of the customer's Developer Browser session;
- that live view shows the **real `instagram.com` page** running in the customer's durable Chrome profile;
- the customer types username/password, verification codes and challenge responses directly into the real Instagram page;
- Vitreum does **not** render its own username/password/OTP form, clone Instagram HTML, or embed Instagram itself in a direct iframe;
- Vitreum observes only the high-level authentication/session state required to know when login is complete or re-authentication is needed;
- after successful login, verify the exact expected Instagram identity, close the interactive viewer, persist the customer profile, and release interactive runtime resources;
- future Instagram login/challenge UI changes should surface naturally through the real browser page rather than requiring Vitreum to duplicate Instagram's forms.

The exact live-view transport implementation may be selected during the approved rewrite, but it must preserve this UX and must not introduce a second Chrome runtime. Use the smallest transport/boundary that provides interactive viewing and input for the existing Developer Browser session.
