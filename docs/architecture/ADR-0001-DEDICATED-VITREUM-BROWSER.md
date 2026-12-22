# ADR-0001 — Dedicated Vitreum Browser Runtime

> Current authoritative product experience rules for this runtime and its DOM projection: [`VITREUM_BROWSER_PRODUCT_RULES.md`](./VITREUM_BROWSER_PRODUCT_RULES.md). That document supersedes conflicting wording or UX descriptions below; customer-facing name is **Advanced Coaching**.

Date: 2026-12-04
Status: **ACCEPTED — owner decision**
Scope: P1-02 Vitreum Browser runtime

## Context

Vitreum needs a Vitreum Browser plane for customer-authorized operations that are not sufficiently covered by the official Zernio/API plane. The runtime must support one durable browser profile per customer, safe profile switching, a session-scoped network route, real customer authentication on the real site, and later controlled automation evidence.

The earlier plan targeted Developer Browser. P1-02.10 proved the generic Vitreum-side profile/route semantics and then inspected the real Developer Browser boundary. Developer Browser intentionally exposes page-level control around the owner's persistent browser profile or ephemeral isolated browser contexts; it does not provide the named durable per-customer profile + Vitreum-owned session-route contract required by the product.

Exact supporting Vitreum evidence before this decision:

- executable SHA `099562d40afc4fa27baf660a5d65604ff237ca5d`;
- full hosted run `47454493439` — success;
- `VitreumBrowserSession`, fail-closed route lifecycle, loopback-only route binding, profile-directory stop/start/switch tests and reusable Flame route lifecycle are already hosted-green.

## Decision

Vitreum will use a **dedicated Vitreum Browser runtime** for Advanced Coaching.

This means:

- Vitreum owns the runtime lifecycle and customer profile mapping;
- the runtime uses a normal Chromium-compatible browser implementation behind `RuntimeBackend`;
- exact browser binary/distribution remains replaceable and is an implementation choice, not product semantics;
- Phase 1 uses **one managed active browser runtime slot**; customer profiles are switched into that slot instead of keeping one running browser per customer;
- each customer has one durable browser profile containing normal browser-managed cookies, local storage, IndexedDB and session state;
- inactive customer profiles consume durable storage but do not require continuously running browser processes;
- the configured local route is bound only to the active Vitreum Browser runtime; host traffic remains native;
- no host-global proxy is allowed;
- no parallel browser pool, per-customer always-on browser fleet or second product browser runtime is required in Phase 1.

### Orthogonal runtime, network and presentation layers

These three concerns are independent and must not be collapsed into one architecture:

1. **Dedicated Vitreum Browser runtime** — the Vitreum-owned Chromium process/target, customer profile, browser session, lifecycle, checkpoint/recovery and ownership model.
2. **Network route** — the replaceable outbound network adapter used by that browser session. Xray is only the current owner-approved Development route. It may be replaced later without changing browser identity, profile/session semantics or presentation. Network routing is not FloeBrowser and is not part of the projection architecture.
3. **Presentation/projection** — the mechanism that exposes the live browser content and human interaction to the end user. The accepted Advanced Coaching login presentation is the FloeBrowser live DOM projection described below. It consumes the browser target; it must not depend on which approved network route the browser uses.

A change in one layer does not authorize redesign of either of the other two. In particular, a projection/input defect must be repaired in the presentation/integration layer rather than hidden by changing the network route, and replacing Xray does not justify changing FloeBrowser or the Dedicated Vitreum Browser runtime.

For the current owner-approved Development Xray route, set `VITREUM_BROWSER_SOCKS5_PORT=10808` in the Development service environment before activation. Chromium uses that loopback listener for the lifetime of that browser session. An unavailable configured listener blocks activation and loss of the listener fails that route closed. This is a Development network configuration detail, not a browser or projection identity.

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

## Advanced Coaching login presentation

“Advanced Coaching” is the customer-facing name of the optional Vitreum Browser Instagram login/activation surface. The retired “Advanced Interaction” label referred to the same surface and must not be read as a second coaching product, a second Growth Coach workflow, or another coaching feature.

The December 13 incident exposed two defects in the then-current Vitreum/FloeBrowser integration: Instagram's password eye did not reveal the expected locally typed value in the projected view, and the Android challenge flow became gray/unresponsive during a real challenge.

These defects do **not** change the accepted product presentation architecture.

Vitreum Browser Advanced Coaching login uses a live DOM-based projection of the real Vitreum-owned Chromium target. The required user experience is the previous clean FloeBrowser `DOMBrowserView` experience: the user should feel they are directly operating the website, not watching a remote desktop.

The authoritative projection model is:

- website requests, scripts, cookies, storage and form submission execute only in source Chromium;
- FloeBrowser records/reconstructs a live inert DOM projection and maps user input back to the source;
- the viewer does not execute website JavaScript;
- source Chromium remains authoritative for navigation, focus, scrolling, form effects, iframe ownership and browser state;
- the customer surface fills the available area with the site. FloeBrowser selects source-created foreground popups and returns to a remaining source target when they close;
- refreshing the viewer reconnects to the same browser session and obtains a current projection. The site page, its history and its form state remain in source Chromium;
- same-origin and cross-origin iframe DOM/input/navigation are projected through FloeBrowser's frame model;
- password fields use the native website input and must not be replaced by a fake form, overlay or duplicated DOM renderer;
- FloeBrowser's native DOM projection renders bullets/visibility for ordinary password inputs and the source website controls their reveal/hide state; Vitreum must not keep a password shadow, intercept plaintext, or add a custom input replacement;
- sensitive typed values are never persisted, logged, audited, telemetry-recorded or broadcast; credentials and challenge answers are entered only into the real website shown by the source browser.

A full-page screenshot, JPEG/video stream, CDP screencast, canvas remote desktop, VNC-style surface or equivalent rasterized presentation is **not** an accepted final implementation for Advanced Coaching login.

The integration priority is binding:

1. use/qualify the current upstream FloeBrowser release with `DOMBrowserView`;
2. fix Vitreum adapter/configuration defects;
3. if a concrete upstream defect remains, maintain the smallest FloeBrowser fork/patch that fixes it while preserving the DOM architecture;
4. this ADR does **not** authorize an agent to replace FloeBrowser. If the steps above produce reproducible evidence that FloeBrowser cannot satisfy a required invariant, stop and return that evidence to the owner;
5. only an explicit owner architecture decision may authorize evaluation of another live DOM/native-interaction projection implementation, and only an explicit owner decision after that may authorize Vitreum to implement an equivalent DOM projection itself.

The presentation class is therefore frozen independently of implementation difficulty: no agent may degrade Advanced Coaching login into full-page pixels, screenshot/video/screencast/canvas/VNC-style presentation as a workaround.

Official FloeBrowser documentation reviewed for this decision states that the browser surface is DOM-based rather than screen capture, supports source scrolling, native text focus/carets/IME, navigation, same-origin and cross-origin iframe DOM/input/navigation, and user-operable DOM-based CAPTCHA widgets. Site admission and image-challenge compatibility remain provider/site qualification concerns and must never be bypassed.

### Current reviewed FloeBrowser integration patch and native media carrier

FloeBrowser 0.1.28 remains the pinned release and `DOMBrowserView` runtime. Vitreum's adapter serves the upstream viewer and uses FloeBrowser's native `NativeMediaBridge` and media carrier WebSocket so source Canvas/media elements receive upstream frames instead of the gray unavailable placeholder. The projection server adds no custom CSP or extra security-header layer over the projected document or its resources.

Owner-approved presentation decisions (2026-12-21):

- Active Advanced Coaching login is a pure fullscreen white surface with only the projection iframe once native usable-paint readiness is confirmed; no Vitreum shell/header/heading/card/frame/chip/footer/attribution/progress line appears during preview. Every loading and closing phase shows a centered blue HeroUI `<Spinner color="accent" size="lg" />`; startup/readiness errors use a centered generic recoverable overlay with Try again/return; Escape cancel and idle flow are preserved. No blank iframe flashes and no inner Instagram page flashes after the authenticated terminal.
- **2026-12-21 amendment (owner-approved):** source Chrome has two mutually exclusive launch modes of the same encrypted per-user profile/session selected explicitly on the internal bridge/projection contract; public Advanced Coaching activation is always Mode A (`mobile_second_login`), with no user toggle. **Mode A** captures one bounded descriptor of the current request device's standard browser-exposed fields at activation (`navigator.userAgent`, `navigator.userAgentData` fields when present, `platform`, languages, screen/viewport, DPR, orientation, coarse pointer, max touch points; no invasive identifiers, listeners, or enumeration), validates it in the backend/internal boundary, and normalizes it for that attempt only into one coherent transient mobile Chrome profile (Android Chrome initiator derives from its validated geometry/DPR/orientation/touch and Chrome UA/UA-CH; non-Android/desktop chooses the closest coherent Android Chrome profile by display class/aspect/DPR/orientation/touch without foreign UA mixing or reuse; minimal coherent default fallback when no descriptor is usable). Standard CDP/Playwright emulation is applied by the single source owner (`Emulation.setDeviceMetricsOverride` with `mobile:true`, `Emulation.setTouchEmulationEnabled`, `Emulation.setUserAgentOverride` with matching metadata/Accept-Language/platform) before navigation, and because Chromium 158 can drop the emulated `navigator.platform` on a new main-frame document navigation during login/challenge, the same owner reaffirms the identical fixed in-memory profile on main-frame navigation lifecycle events; FloBrowser `setViewportSize` cannot overwrite it. **Nothing about the device/emulation profile is persisted** — memory only for the active attempt/projection, discarded on cancel/failure/grace expiry/successful close/restart; no disk, Preferences, profile artifact, auth marker, user-data-dir, localStorage, telemetry, logs, or database; no table/file/migration/backfill/device store. Only the existing encrypted profile/session artifact and auth marker are durable. **Mode B (`desktop`)** is an explicit internal/owner launch mode of the same profile/session: fixed honest Linux desktop **1280×800 CSS, DPR 1**, desktop UA/UA-CH, `mobile:false`, no touch emulation, fresh target with no Mode A override leak. Switching requires sequential stop/projection stop/graceful close/durable checkpoint; invalid/missing/ambiguous mode fails closed recoverably before launch; one per-user lock and one runtime slot take precedence over concurrent launches. Mode and transient profile are fixed for the session; viewer/container resize, pointer, orientation, or reconnect never mutate them. The projection server validates mode/profile before CDP connect, applies the profile last during attach through `PlaywrightSourceBrowser` → `adopt(page)`, reaffirms that identical transient profile on main-frame navigation lifecycle events in Mode A, and performs the direct login navigation on that same source CDP session via `/internal/navigate` before the bridge observer attaches, then opens `StandaloneSourceDirectory` → `BrowserSession.open`, owns cleanup in idempotent order `projection.close()`, `directory.dispose()`, `owner.dispose()`, `mediaBridge.close()`, `browser.close()`, and never closes shared/user pages. All prior prohibitions remain: no anti-detect/stealth/randomization, canvas/WebGL/audio/font/GPU spoofing, injected JS/CSS, selector/DOM rewriting, network interception, CAPTCHA bypass, fake forms, or zero-ban claims.
- **2026-12-21 bridge/source CDP ownership fix (updated after live Chromium 158 observation):** Chromium 158 clears the `Emulation.setUserAgentOverride` `navigator.platform` value when CDP `Page.navigate` is issued while another DevTools session is attached, when an attached DevTools session detaches, and — as observed live on the initial login page's own navigation to the Instagram `/auth_platform/recaptcha` challenge document — on a new main-frame document navigation even with the source and observer sessions attached. The projection source adapter therefore applies the device profile last during attach, reaffirms the identical fixed in-memory profile's standard `Emulation.setUserAgentOverride` on main-frame `Page.frameStartedLoading`/`Page.frameNavigated` lifecycle events from the same CDP owner, and performs the initial direct login navigation through `/internal/navigate` on that same source CDP session before the bridge opens its persistent browser-level flattened target observer. No JS injection, identity mutation, or extra observer is introduced. The bridge observer then only reads/verifies state and interacts where required (status inspection, identity verification, deactivation) and stays attached until projection stop/graceful browser close; it never issues `Page.navigate`.
- The viewer uses native `setViewportMode("fit")`. Mode A source geometry reflects the current device's logical viewport/screen so a matching-size viewer fills cleanly (~1:1 with no tiny desktop letterbox); Mode B scales/centers the fixed 1280×800 desktop source natively (1:1 at 1280×800). Scaling/centering/letterboxing never reflows the source; root horizontal scrolling is clamped/locked, vertical page/nested scrolling remains native, and outer resize/orientation/keyboard recomputes viewer fit only. The source input patch translates Mode A left pointer presses to standard CDP touch events and nested-frame hit geometry resolves general frame-local viewport bounds so reCAPTCHA iframe content is interactively operable through the real viewer path.

Concrete upstream defects are repaired by the single build-time patch `poc/instagram_connection/projection/patch-floebrowser.mjs`, strictly pinned to FloeBrowser 0.1.28 with fail-closed pristine SHA-256 hash and line-count validation before patching:

- `host/recorder.js` (484 lines, pristine SHA-256 `fb165e03341fc2bda9762d2b59fc9dd186560fb15452a7f8d2045d7d2a26a2d0`): rrweb retains password masking permanently once an input was observed as `type=password`. The retained mask-input/type-observer patch keeps rrweb's mask enabled, selects masked versus source-visible text from the input's live `type` on each input event, and emits the mask-state transition when a website's own control toggles the input `type` without a synthetic input event. The source website remains the only owner of reveal/hide; no password shadow, interception, or replacement input is added.
- `viewer/replay.js` (147 lines, pristine SHA-256 `ef254b7354bfe1f57f4fd614b8cca1ad77e4eda92958f3fb1b73e33c58c9ba36`): upstream `liveScroll` applies remote scroll positions with instant `scrollTo`. The retained patch adds a per-replay `localScrollGuards` WeakMap consulted before remote scroll application; while local wheel/touch motion for that target is pending or in flight, remote echoes are deferred/ignored, and the final authoritative position reconciles once local motion settles.
- `host/playwright-source.js` (315 lines, pristine SHA-256 `9a2dbe5e40d95be3ea6631edf0e8472c4b592314f2e512d35c6d73e68b7b8245`), `host/cdp-source.js` (691 lines, `a7288a0fde681a5d57a267f76747515a78b98a17136856273f5180baf2086324`), `host/engine.js` (1742 lines, `d40640cf51d10dbaf0b2182114fee4733336698e22aca73b7945e760c4451976`): minimal mode-driven source adapter capability — forward the fixed `deviceProfile` option, apply standard CDP UA/metrics/touch emulation from the single source owner during attach and reaffirm the identical Mode A in-memory profile's `Emulation.setUserAgentOverride` on main-frame `Page.frameStartedLoading`/`Page.frameNavigated` (Mode A mobile; Mode B explicit desktop 1280×800 DPR1 no touch/no UA override), block source `setViewportSize`/viewport actions from overriding the fixed profile, translate Mode A left pointer presses to standard CDP touch events with release cleanup, and use source viewport rect for root-target coordinates.
- `viewer/input-geometry.js` (190 lines, pristine SHA-256 `f398c34c279714a71ca5515306bad1c33741807f0dd21adead65ba7ab49e3aae`): general nested-frame hit fix widening `framePoint` bounds to the frame document/window viewport and resolving nested `iframe`/`frame` descendants in `replayHit` without site-specific selectors or offsets.
- `viewer/client.js` (1746 lines, pristine SHA-256 `20bb53a51199e414b8b71e003f4b5e9e4a7f57d91b4a09fba8a3c4f47fc6f027`): root-aware `point(hit)` viewport geometry plus retained editable-focus gating/proxy live `type` synchronization and the minimal viewer-only non-native scroll/touch adapter:
  - wheel input applies local optimistic scrolling synchronously, clamps root horizontal delta, and queues coalesced source wheel actions via the existing ordered dispatch pipeline; one in-flight wheel is acknowledged/settled with echo suppression, and pending/queued state clears on failure/epoch/control handoff/reconnect;
  - coarse-pointer viewers (`pointer: coarse`) project touch natively in the replay iframe (`scrolling=yes`, iframe `pointer-events:auto`, input surface `pointer-events:none`, vertical `touch-action:pan-y`); taps translate through existing fit-transform hit/geometry mapping into normal FloBrowser pointer actions; in Mode A the source adapter translates left pointer presses into standard CDP touch events so source controls receive real touch input. Fine-pointer actual touch (`pointerType === 'touch'`) routes through the same tap/local-scroll path without changing source identity;
  - native replay `scroll`/`scrollend` events drive local scroll bookkeeping and delta-to-wheel source sync during active touch/inertia; nested scrollers map via existing `mapWheelPoint`/mirror-node ids with no RAF fit/overflow measurement loops;
  - editable controls in the replay blur and focus existing FloeBrowser sink/proxy immediately so the device keyboard opens only for editable targets; non-editable taps blur and engage no sink; the reused input proxy follows source input live `type` for password reveal/remask truthfully;
  - root horizontal scroll is clamped and replay CSS locks `html,body{overflow-x:clip;overscroll-behavior-x:none;touch-action:pan-y}`; guard state resets explicitly on frame clear/reconnect/full-snapshot rebuild/control revocation, and replay document touch bindings are re-registered after rrweb replaces the document contents on a full snapshot;
  - when a coarse-pointer replay iframe is uncontrolled, a touch does not bubble to the viewer window, so the adapter dispatches a bubbling `vitreum-control-intent` event that the Vitreum viewer handles by requesting shared control; presentation/live transport events never steal control and arbitration remains server-owned.
- `@rrweb/replay/dist/replay.js` (12887 lines, pristine SHA-256 `f8cdf98e8c5e4ef52c2f3b898af0645fb28b71e4fdc26859e5ae5486ad41c4c4`, bundled by FloeBrowser 0.1.28): rrweb 2.1.7's live dialog emulation removed a closed `<dialog>`'s attributes without running native close steps, leaving a `showModal()` dialog's top-layer/inert state active after the source closed it; Chromium hit testing then returned only the root element and native touch scrolling targeted the wrong scroll node. The minimal patch invokes native `dialog.close()` while `open` is still present, restoring standard modality, focus, hit testing, and scroll targeting in the replay document.
- Removed from the patch entirely (no commented legacy): `initialViewport` patches in host session/Playwright source, engine stale `ViewportResize` guard, `shared/protocol.js` touch literals, engine CDP touch validation and viewer `bindTouchInput`/touch dispatch path. Under the 2026-12-21 owner amendment, the only touch integration is the minimal mode-driven standard CDP touch path in `host/engine.js` above; Mode B remains standard desktop mouse/wheel/keyboard with native desktop identity. No anti-detect/stealth/randomization, fingerprint spoofing beyond the owner-approved transient coherent Mode A emulation, site CSS/JS override, network interception, DOM hiding, or provider challenge bypass is added.

The Dedicated Vitreum Browser runtime slot, Chromium target, durable profile, session-scoped network route, principal projection authorization and browser/session ownership remain unchanged by this presentation decision.

### Verified account binding and persistent login state

The Advanced Coaching login belongs to the same Instagram account that the customer connected through the official Zernio connection. Provider numeric identifiers are not compared across provider ID spaces: the bridge verifies the Instagram current-user response against the active `sessionid`/`ds_user_id` cookies and compares the normalized username from that response with the official Zernio username. A mismatch clears the Instagram authentication state and fails closed as `wrong_account`.

After this verification, one durable-session contract owns every fact:

- **Never checkpoint a live/running Chrome profile.** No auth-success call snapshots the running profile; `checkpoint_active` is removed so no caller can do so. On verified identity, the bridge stops the projection first (inner Instagram surface gone), then gracefully closes Chrome through native CDP `Browser.close` via loopback `/json/version` `webSocketDebuggerUrl` and awaits browser/process exit. Bounded SIGTERM (5 s)/SIGKILL (5 s) remains only as documented resource-safety fallback if graceful close fails; only after process exit is the stopped profile checkpointed.
- **Stopped-profile encrypted checkpoint:** `profile_store.checkpoint()` builds the plain archive, validates zip identity (`{"version":1,"profileId":...}`), rejects absolute/traversal paths, requires profile storage presence (`Default/Network/Cookies` or `Default/Cookies`), encrypts/seals it, verifies the sealed artifact decrypts/validates, writes atomically via temp file + fsync + 0600 + replace + directory fsync, and records the SHA-256 `.prof` digest. Failure never writes an auth marker; newer raw profile data is preserved and never overwritten later by an older artifact. Stop/checkpoint failures propagate as generic recoverable `profile_state_unavailable` (HTTP 503, generic user copy, retry path), never as authenticated.
- **External auth marker:** server metadata lives beside the encrypted artifact (not inside Chrome user-data-dir), atomically written 0600 with `{version, profileId, platformUserId, artifactDigest, verifiedAt}` only after checkpoint verification succeeds. Legacy in-profile `.vitreum-browser-auth.json` is cleared/ignored. `start()`/`status()` short-circuit authenticated only when the marker's `platformUserId` matches expected, the exact artifact exists and verifies, its digest matches the marker, and local checkpoint metadata is clean/consistent; otherwise fail closed (clear stale/mismatched marker and launch/verify source Chrome). Account-binding mismatch still stops/clears as `wrong_account`.
- **Authoritative local vs artifact copy:** per-profile checkpoint metadata records `clean|dirty` plus artifact digest. Activation never lets `restore(replace_existing=True)` clobber a newer local profile holding an uncheckpointed verified session: local usable + dirty preserves the raw local copy (matching digest) or fails closed (mismatched/dirty base); local usable + clean uses matching digest as authoritative or restores a differing verified artifact; local usable with no metadata (legacy migration) is preserved and marked dirty; no usable local restores the verified artifact or starts fresh. Malformed metadata/digest fails closed.
- The bridge records verified auth via the external marker; status after runtime/bridge restart reports `authenticated` with `viewerActive: false` without launching Chrome, and opening Advanced Coaching/starting the same verified account shows “Advanced Coaching is on” without Chrome launch or re-login.
- One Vitreum Browser and one live projection exist per customer, shared by every open page for that customer. Pages attach as independent FloeBrowser observers to the same projection; one exclusive input controller follows the active page so control hands off deterministically without a second browser, a relaunch, or an “active in another tab” error. A coarse-pointer tap in an uncontrolled replay requests control through the explicit intent bridge above; server arbitration remains authoritative.
- During authenticated finish the fullscreen Spinner remains visible while the bridge stops projection and gracefully closes/checkpoints Chrome; inner Instagram pages must not flash. Failure keeps the user on a recoverable failure overlay with retry, not a dead end.
- Pages are online presence only: the bridge counts attached projection viewers and keeps the shared browser alive while at least one viewer is connected. When the last viewer disconnects—or at bridge startup before any viewer attaches—one offline grace period starts (`VITREUM_BROWSER_IDLE_TIMEOUT_SECONDS`, default 300). A viewer reconnecting within the grace period cancels it and resumes the same browser without relaunch. Grace expiry stops projection, gracefully closes/checkpoints the stopped profile, and returns closed/authenticated based on verified cookie presence. Explicit cancellation, deactivation, verified login, wrong account and account/session invalidation stop immediately.
- Projection WebSockets use native protocol ping/pong heartbeat (`VITREUM_PROJECTION_HEARTBEAT_MS`, default 30000) so an idle reverse-proxy connection keeps at least one viewer online and dead connections are removed.
- “Deactivate Advanced Coaching” removes only Instagram login cookies/origin auth from the live/raw/checkpoint profile (active and inactive paths), stops and checkpoints the clean profile, removes the external marker, preserves browser preferences/profile artifact for later login, and offers a fresh direct login page; it does not disconnect the official Zernio/Instagram account.
- Sessions, cookies, storage and browser metadata stay inside the customer's dedicated browser profile and encrypted artifact or external server marker, never in product logs or ordinary state files. Structured logs record stage/timing facts only (no credential, cookie, token, or session values).

The acceptance evidence for this behavior is recorded under the deployed release acceptance directory; clean-target restore demonstrates the artifact alone is sufficient to recover the login when the external profile key is available. Cross-host worker recovery still requires the approved shared artifact mount and key provisioned through the secrets authority; that operational migration gate (P1-02.13) is not claimed as proven by local Development restore.

### Operational transport bounds and projection authorization

Chrome's remote debugging endpoint exposes standard HTTP discovery (`/json/version`, `/json/list`); it has no push event announcing that a newly started process is ready for CDP attachment. The bridge therefore verifies those documented endpoints within a bounded startup wait. The initial direct login navigation is issued by the projection source owner on its profile CDP session through `/internal/navigate`, using FloBrowser source navigation (`Page.navigate` on that same session) and waiting for the source main-frame load event; the bridge attaches its persistent browser-level flattened observer afterward and verifies the login surface through read-only evaluation, never issuing `Page.navigate`. The source adapter reaffirms the same fixed in-memory Mode A profile's user-agent/platform override on subsequent main-frame navigation lifecycle events, so the challenge/redirect documents retain coherent emulated identity. Timeouts in this path are configurable transport/protocol bounds, not page-readiness timers:

- `VITREUM_BROWSER_CDP_TIMEOUT_SECONDS` (default `6`) — CDP command and loopback HTTP timeout;
- `VITREUM_BROWSER_CDP_READY_TIMEOUT_SECONDS` (default `12`) — startup discovery bound;
- `VITREUM_BROWSER_CDP_READY_RETRY_SECONDS` (default `0.08`) — delay between bounded discovery probes;
- `VITREUM_BROWSER_CDP_NAVIGATION_TIMEOUT_SECONDS` (default `24`) — bridge-to-projection source navigation/load bound;
- `VITREUM_BROWSER_PROJECTION_TIMEOUT_SECONDS` (default `12`) — bridge-to-projection control lease bound;
- `VITREUM_BROWSER_ROUTE_CONNECT_TIMEOUT_SECONDS` (default `20`) — authenticated upstream route connect/read bound;
- `VITREUM_BROWSER_SOCKS5_PROBE_TIMEOUT_SECONDS` (default `1`) — loopback SOCKS5 route reachability probe bound.

Retained resource/security bounds that are not product-state logic: FloeBrowser protocol command payload cap, viewer outbound backpressure cap (`16 MiB`), pending control-message cap (`16`), media payload cap (`64 bytes`), bounded loopback CDP discovery/`Browser.close` waits (2 s each), graceful Chrome close wait (10 s) before bounded SIGTERM (`5 s`)/SIGKILL (`5 s`) resource-safety fallback, and shell/profile artifact read/write sizes constrained by store policy. The removed client viewport dimension cap/request contract no longer exists because source geometry is fixed per launch mode (Mode A transient current-device profile; Mode B honest 1280×800 DPR 1).

The projection authorization endpoint is validated as a loopback HTTP(S) URL without credentials and is invoked for every document/resource request, WebSocket upgrade and recurring WebSocket revalidation. Revalidation uses a non-overlapping schedule so a slow authorization response does not accumulate pending checks:

- `VITREUM_PROJECTION_AUTH_URL` (default `http://127.0.0.1:5055/api/social/vitreum-browser/viewer/projection-access`);
- `VITREUM_PROJECTION_AUTH_TIMEOUT_MS` (default `3000`);
- `VITREUM_PROJECTION_AUTH_REVALIDATION_MS` (default `5000`).

Stopping or disconnecting a customer stops the shared browser/projection and revokes that customer's projection authorization immediately through the authenticated internal control route. The backend has no push channel for revoking an already-open WebSocket; for an operator-revoked session, authorization revalidation is the security bound and closes the socket on the next check. This is a security bound, not product readiness logic. Projection lease authorization is principal-scoped: every page of the same customer is authorized against the same single browser projection path, and independent customers cannot authorize or reuse each other's path.

Backend HTTP clients and OAuth flow lifetime use validated positive integer-second configuration instead of fixed code constants:

- `VITREUM_BROWSER_BRIDGE_TIMEOUT_SECONDS` (default `45`);
- `ZERNIO_HTTP_TIMEOUT_SECONDS` (default `30`);
- `GoogleAuth__HttpTimeoutSeconds` / `GoogleAuth:HttpTimeoutSeconds` (default `30`);
- `GoogleAuth__FlowLifetimeSeconds` / `GoogleAuth:FlowLifetimeSeconds` (default `600`).

The frontend query client uses TanStack Query defaults; live status queries explicitly request `staleTime: 0` and state-changing mutations update or invalidate their affected query keys. No custom global cache duration, retry count or focus-refetch override is imposed.

Instagram exposes no official browser-login session event API. The bridge's DOM selectors for the real username/password form, challenge markers and the current-user endpoint used for username verification are isolated, fail-closed site qualifiers in `poc/instagram_connection/vitreum_browser_bridge.py`; login itself remains the real Instagram page, and session presence/clearing uses native CDP cookie storage operations. If Instagram's page markup changes, these qualifiers fail closed instead of guessing another site surface.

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
After acquiring the writer lock, activation reconciles the encrypted checkpoint
with local checkpoint metadata/digest: a verified clean matching or newer
artifact is authoritative, while a newer local profile carrying a dirty
(uncheckpointed) verified session is preserved and never clobbered by an older
artifact. Mismatched or malformed metadata fails closed. An interrupted browser
leaves the existing checkpoint and raw local profile intact for recovery.

## Consequences

- Developer Browser is no longer the target runtime for Vitreum Browser sessions.
- This is **not** a global deprecation of Developer Browser. Developer Browser remains an operator/model tool for general web work outside the product-owned customer runtime, including authorized website navigation, provider/admin dashboards, API-key retrieval when authorized, and similar project operations.
- The prior Developer Browser investigation remains evidence explaining this decision, not a current dependency.
- `ChromeController`, `VitreumBrowserSession`, `ProxyBinding`, `AuthenticatedHttpProxyAdapter` and `FlameRouteAdapter` remain reusable.
- P1-02.10 and P1-02.11 have deployed acceptance evidence for the Vitreum-owned runtime and the real Advanced Coaching login flow; remaining owner/Shrimp status is tracked in the task store.
- Local clean-target encrypted-profile restore is acceptance-proven; cross-host shared-mount/key worker recovery remains P1-02.13 until that operational environment is exercised.

## Non-decisions / still open

The following are not frozen by this ADR:

- exact Chrome vs Chromium distribution/version channel;
- exact process supervisor implementation;
- whether later non-interactive work may use a background/headless mode;
- future concurrency/pool size;
- future per-customer network/IP policy.

Any later choice must preserve the durability, isolation, normal-browser, fail-closed and resource-discipline invariants above.
