# Vitreum Browser and DOM Projection Product Rules

Status: **authoritative owner-approved product rules**
Scope: Vitreum Browser experience, live DOM projection, and the Advanced Coaching Instagram second-login flow.

This document is the single authoritative reference for this part of the product. Where other documentation, comments, tests, or historical notes conflict with these rules, this document and the current live code take precedence.

## 1. Names and customer wording

- Internal and engineering name everywhere: **Vitreum Browser** / **`VitreumBrowser`**.
- Customer-facing feature name: **Advanced Coaching**.
- Required action and state wording:
  - **Activate Advanced Coaching**
  - **Advanced Coaching is on**
  - **Deactivate Advanced Coaching**
- Use the same terminology consistently in UI, errors, tests, and current documentation. Do not describe deactivation as turning off coaching generally; it applies only to Advanced Coaching's local Instagram login state.

## 2. Expected customer experience

The customer is activating Advanced Coaching, not operating a browser product.

- Vitreum handles startup, navigation, and login in the background. The customer never types an Instagram URL and never sees browser chrome, an address bar, or implementation details.
- The login surface opens directly on Instagram's real username/password login page. It must not show the mobile landing page, an “Open Instagram” entry step, or an intermediate browser screen.
- The active login preview is a pure fullscreen surface: a fixed white container covering the actual device viewport with only the live DOM projection iframe once native usable-paint readiness is confirmed, and a centered blue HeroUI `<Spinner color="accent" size="lg" />` overlay during every loading and finishing phase. No Vitreum shell, header, heading, card, frame, chip, footer, attribution (“Secured by Vitreum”), progress line, or other page chrome appears during the active preview.
- Startup/readiness failures show a centered generic recoverable failure state with retry and a return to the Instagram account screen; technical details stay in structured logs. Escape cancels an active projection as before, and the idle/authenticated page flow is unchanged. The login surface does not add an Instagram top bar or conflicting Close control.
- The source browser is an honest Linux desktop Chrome at a fixed **1280×800** CSS viewport with device scale factor **1**, set once before navigation through FloeBrowser's public API (`PlaywrightSourceBrowser` → `adopt(page)` → `source.setViewportSize({width: 1280, height: 800}, 1)` → `StandaloneSourceDirectory` → `BrowserSession.open`). The source viewport never follows the customer's device dimensions, outer resize, orientation, or virtual keyboard; the source browser does not enable mobile UA, touch capability emulation, or mobile/Android fingerprints.
- The viewer uses FloeBrowser's native `fit` viewport mode. It scales, centers, and letterboxes the fixed desktop source surface inside the actual device-sized fullscreen container (for example 390×844 → about 390×244 centered; 1280×800 → 1:1 desktop), with no source reflow, no horizontal page scroll, and no artificial vertical jump.
- Interaction uses the minimal viewer-only non-native scroll/touch adapter pinned to FloeBrowser 0.1.28 (see §3) and keeps normal website behavior:
  - mouse wheel scrolls locally immediately at input speed while source wheel actions reconcile asynchronously; remote echoes do not snap local motion back;
  - coarse-pointer touch uses native replay-iframe scrolling with inertia and vertical-only touch panning, nested-scroller targeting, editable focus gating, and standard mouse pointer actions sent to the source on tap; fine-pointer actual touch routes through the same tap/local-scroll translation without changing source identity;
  - page and nested vertical scrolling work; root horizontal scrolling is clamped/locked at all viewport sizes;
  - fields accept typing, password masking/reveal/remask and editing follow the real source control, and the mobile keyboard opens only for editable targets;
  - text selection and copy work wherever normal browser behavior allows; taps on non-editable areas produce no stray keyboard or bogus tap effect.
- Remote DOM projection preserves source ownership and therefore retains the honest input round-trip latency floor (click/tap/typing feedback must traverse the server Chrome and return DOM mutations); the adapter smooths local vertical scrolling but does not fake input feedback or promise zero-latency clicks.
- After successful verified Instagram login, Vitreum stops the projection first, gracefully closes Chrome through native CDP `Browser.close` and awaits process exit, checkpoints the stopped encrypted profile, records the external server auth marker only after durable verification, and shows **Advanced Coaching is on** with the connected account. During closing the fullscreen Spinner remains visible and inner Instagram pages must not flash or remain visible. If checkpointing fails, no auth marker is written, the newer raw profile is preserved, and the customer gets a generic recoverable failure with retry instead of an authenticated terminal state.
- One Vitreum Browser and one live projection exist per customer across all of that customer's open pages. Opening a second page attaches to the same projection; it must never launch another browser, stop the projection, or show an “active in another tab” or similar error. Control moves naturally to the page the customer is using without restarting the browser or losing website state.
- While any page is attached the shared browser stays available. After the last page closes, the browser stays available for a short offline grace period (5 minutes by default) so a quick tab close/reopen or refresh resumes the same login without a relaunch. After the grace period, or when the page cancels, activation completes, the account is wrong or the session/account changes, the projection closes and the profile is checkpointed. Grace expiry must be silent: a returning customer sees the normal loading state, never “Off” or a technical closure message.

## 3. DOM projection requirements

- The login surface is a live DOM projection of the real Instagram page in the customer's dedicated Vitreum Browser profile.
- Use FloeBrowser's native DOM projection capabilities first; keep Vitreum's adapters thin and add only minimal, justified patches for proven missing capabilities.
- Raster presentation (screenshots, video, screencast, canvas remote desktop, VNC-style surface) is not an acceptable implementation or fallback.
- Source viewport is fixed at 1280×800 DPR 1 as described in §2 and is set once before navigation through FloeBrowser's public API; no source resize/responsive command or client viewport request exists. Source Chrome keeps its honest Linux desktop identity and capabilities (desktop UA, `navigator.platform`, `language`, `mobile: false`, fine pointer, no touch points/events); do not enable mobile device metrics or touch-capability emulation. Viewer `fit` owns presentation scaling only. Do not add fingerprint spoofing, stealth, anti-detect behavior, CAPTCHA bypass, or zero-ban claims.
- **Pinned FloeBrowser 0.1.28 patch inventory** (`poc/instagram_connection/projection/patch-floebrowser.mjs`, validated fail-closed against pristine 0.1.28 file SHA-256 hashes and line counts before any patch applies):
  - `host/recorder.js` (484 lines, SHA-256 `fb165e03341fc2bda9762d2b59fc9dd186560fb15452a7f8d2045d7d2a26a2d0`): keep the minimal password mask-input/type-observer patch so a website-controlled reveal/remask updates rrweb masking without shadowing or replacing the input.
  - `viewer/replay.js` (147 lines, SHA-256 `ef254b7354bfe1f57f4fd614b8cca1ad77e4eda92958f3fb1b73e33c58c9ba36`): native remote scroll application consults the viewer's local-scroll guard so remote scroll echoes are ignored while local wheel/touch motion is pending or in flight, then reconcile once settled.
  - `viewer/client.js` (1746 lines, SHA-256 `20bb53a51199e414b8b71e003f4b5e9e4a7f57d91b4a09fba8a3c4f47fc6f027`): viewer-only non-native scroll/touch adapter and the retained editable-focus/proxy type-sync patches. The adapter handles local optimistic wheel scrolling with queued, acknowledged source wheel serialization and echo suppression; coarse-pointer native replay-iframe scrolling (`scrolling=yes`, iframe `pointer-events:auto`, input surface `pointer-events:none`, vertical `touch-action:pan-y`) with tap translation to normal FloeBrowser mouse pointer actions respecting fit-transform geometry; fine-pointer actual touch through the same local-scroll/tap path; native `scroll`/`scrollend` delta sync to source wheel actions; editable focus sink/proxy gating and non-editable blur; root horizontal clamp/lock (`overflow-x:clip`, `overscroll-behavior-x:none`); explicit echo-guard reset on reconnect, frame clear, or control handoff; and a bubbling `vitreum-control-intent` request when an uncontrolled coarse-pointer replay is tapped so explicit user activation requests the shared controller without stealing it.
  - `@rrweb/replay/dist/replay.js` (12887 lines, SHA-256 `f8cdf98e8c5e4ef52c2f3b898af0645fb28b71e4fdc26859e5ae5486ad41c4c4`, bundled by FloeBrowser 0.1.28): rrweb 2.1.7 live dialog emulation removed a closed `<dialog>`'s attributes without running its native close steps, leaving a `showModal()` dialog's top-layer/inert state active and breaking hit testing and native touch-scroll targeting in the replay iframe. The minimal patch calls native `dialog.close()` while `open` is still present, so modality, focus, and hit testing follow standard Chromium.
  - Removed from the patch entirely (no commented legacy): `initialViewport` patches in host session/Playwright source, engine stale `ViewportResize` guard, `shared/protocol.js` touch literals, engine CDP touch validation/`resolvePoint` touch branch/`Input.dispatchTouchEvent`, and viewer `bindTouchInput`/touch dispatch path.
- The projection server session flow and cleanup order are owned by Vitreum's adapter: `projection.close()`, `directory.dispose()`, `owner.dispose()`, `mediaBridge.close()`, `browser.close()` safely/idempotently; it never closes shared or user pages or leaves an attached debugger.
- Projection must preserve normal page behavior: styles, media, navigation, form controls, frames, dialogs, popups, and inner pages.
- Credentials are entered only in the projected Instagram page. Vitreum never intercepts, replaces, shadows, or stores customer passwords; credentials and session secrets never appear in logs, screenshots, client errors, or public artifacts.

## 4. Startup, loading, and readiness

- The customer sees one fullscreen centered blue HeroUI Spinner (`color="accent"`, `size="lg"`) on a clean white fullscreen surface from the moment they start activation until the actual Instagram page is ready.
- The Spinner covers the entire lifecycle: Vitreum Browser runtime launch, profile preparation, source target creation, projection attachment, viewer connection, Instagram navigation, initial complete DOM render/frame, and native usable-paint/input readiness. The iframe remains hidden (`invisible`) until native readiness says it is usable, so no blank iframe or partial projection flashes.
- Never tell the customer that a browser is launching or describe internal infrastructure; startup failure shows the centered generic retry/return overlay.
- Remove the Spinner only after an actual host/viewer readiness signal confirms the page is ready. Do not use a fixed timer as readiness.
- During automatic close after authentication, keep the fullscreen Spinner visible while stopping/checkpointing and do not flash Instagram inner pages; there is no top progress line or product shell during the active preview.

## 5. Disconnect, reconnect, and profile persistence

- Deactivating Advanced Coaching removes only Instagram login cookies and origin storage from the customer's Vitreum Browser profile and clears the verified-login marker. It does not disconnect the official Zernio/Instagram account.
- The durable profile directory and encrypted checkpoint are preserved for future logins.
- Reconnecting after deactivation must reuse the preserved profile and open a fresh, direct Instagram username/password login page—never the landing page and never an already-authenticated inner page.
- Reopening Advanced Coaching while a verified Instagram login exists shows **Advanced Coaching is on** without launching a browser or asking the customer to sign in again.
- Each customer's profile is isolated. Browser resources are shared across that customer's pages and are closed after completion, cancellation, invalidation or the offline grace expiry; they must not remain always-open when no login is active.

## 6. Background diagnostics

- Record structured, timestamped lifecycle logs with a correlation ID for each activation attempt.
- Logs must show stage order and duration for runtime start, browser readiness, target discovery, projection start, viewer connection, navigation, first complete page render, readiness, close/checkpoint, and stop, including failures, timeouts, and retries.
- Logs are server-side for debugging. Never log credentials, cookies, tokens, form values, or sensitive page content.

## 7. Testing and acceptance rules

- **Real end-to-end testing on the actual Development URL is required** as the owner would perform it, using the shared persistent Chrome session and the live Vitreum Development deployment. Local fixtures and simulated tests may supplement regression coverage but cannot prove acceptance.
- Live acceptance must cover, on the exact deployed Development artifact in the shared persistent Chrome: pure fullscreen preview with no Vitreum shell/header/card/frame/chip/footer/progress/attribution, centered blue HeroUI Spinner during every loading/finishing phase, no blank iframe flash, generic recoverable failure overlay with retry/return, Escape cancel, and idle flow preserved; fixed honest Linux desktop source 1280×800 DPR 1 set once before navigation and unchanged by outer resizes/orientation/keyboard; viewer `fit` scaling/centering/letterboxing at 390×844 mobile container (~390×244 centered) and 1280×800 desktop container (1:1), with no reflow, horizontal overflow, artificial jump, or mobile UA/touch spoofing; local optimistic wheel scrolling and source reconciliation, native coarse-pointer touch inertia/vertical-only panning, nested scrolling, no horizontal page pan, and no stuck echo guard across reconnect/close/reopen; mouse/touch password eye reveal→remask/edit and repeated wrong-login retry without refresh; multiple pages sharing one projection with seamless controller handoff; offline grace retention and silent expiry/restart; real authorized login and interactive CAPTCHA/challenge completion without bypass/stealth; authenticated terminal state without inner page flash, projection stop, graceful Chrome close, and stopped-profile encrypted checkpoint of session state (presence-only inspection); persistence across close/reopen and runtime/bridge restart/profile restore without launching Chrome or re-login; stale/legacy marker fail-closed; checkpoint/verification failure returning recoverable failure while preserving newer raw profile and preventing overwrite by older artifact; restore never clobbering newer verified local profile; active/inactive deactivation clearing live/raw/checkpoint auth, removing the external marker, preserving prefs/artifact, and offering fresh direct login; structured stage timing logs with no credential/cookie values.
- Use the shared persistent Chrome via the configured chrome-devtools MCP only; never launch a second persistent profile, never close shared Chrome, and close only task tabs created for verification.
- Owner authorization for this task covers interactive login and interactive CAPTCHA/challenge completion through the real Instagram UI on authorized accounts solely for live verification; never bypass, solve with stealth, or add a CAPTCHA bypass mechanism, and never perform Instagram content writes.
- Never expose credentials, cookies, tokens, or session secrets in chat, logs, screenshots, client output, or committed files. Inspect profile/artifact session state only by presence/count/safe metadata. Capture only sanitized UI evidence.
- No new automated Agent/CI tests are added for these browser/login/projection flows; existing tests are updated only where they assert superseded behavior. Verification is hosted exact-SHA CI, canonical Development deploy, and live actual-page acceptance.
- A release is not complete until the exact deployed artifact SHA has hosted CI evidence and live Development acceptance evidence proving these rules.
