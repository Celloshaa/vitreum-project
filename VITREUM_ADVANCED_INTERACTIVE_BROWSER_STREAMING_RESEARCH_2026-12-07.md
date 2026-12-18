# Vitreum Browser Research (historical “Advanced Interaction” label) — 2026-12-07

Status: **research complete / implementation decision recommended**

Historical note: the retired “Advanced Interaction” label referred only to the Instagram Coaching login/activation surface now called Vitreum Browser. It was never a second coaching product, a second Growth Coach workflow, or another coaching feature.

Scope: customer-facing Instagram Coaching login/recovery viewer only. This memo does **not** change the durable customer-profile model, the one-active-runtime-slot rule, the official Instagram connection model, or the prohibition on storing Instagram passwords/OTP/challenge content.

## 1. Executive decision

The current customer-facing CDP/JPEG/MJPEG viewer is rejected for Phase-1 UX.

Keep:

- one Vitreum-owned active Chromium runtime slot;
- one durable encrypted browser profile per customer;
- the existing proxy/route binding and exact-identity verification;
- Chrome/CDP as a **control and inspection plane**;
- browser shutdown + profile checkpoint after login/recovery.

Change only the **presentation plane**:

- do not use `Page.captureScreenshot`, CDP JPEG screencast, multipart MJPEG, or an `<img>` as the primary customer surface;
- stream the already-running headful Chromium display as real low-latency video;
- make touch/keyboard input part of that same real-time session;
- run the streamer only while login/recovery is visible, then stop it with Chromium.

### Recommended Phase-1 implementation

**Primary self-hosted candidate: Neko v3.x client/core + WebRTC/H.264, attached to the same X display as the existing Vitreum Chromium.**

Why:

1. Neko is specifically a self-hosted virtual-browser/desktop project rather than a generic screenshot relay.
2. WebRTC is the primary video path; Neko itself documents JPEG screencast as a fallback that should not be the primary stream because of latency, quality and bandwidth.
3. Neko v3.2 added a framework-free TypeScript client core with WebRTC, typed input channels, keyboard/mouse/touch overlay, reconnection, on-screen keyboard/IME handling, and an embeddable architecture.
4. Neko can run against an X display rather than forcing a second browser architecture. Vitreum's Chromium is already headful under Xvfb, so the existing browser/profile can remain authoritative.
5. Touchscreen input support exists through the Neko X input driver; the current codebase also has explicit mobile touch support.
6. The browser profile stays with Vitreum. Neko transports pixels/input; it does not need to own the customer's durable session artifact.

### Hosted UX benchmark / fallback

**Hyperbeam** is the strongest hosted benchmark found for the exact customer experience Vitreum wants: embeddable virtual Chromium, kiosk mode, mobile/touch support, session save states, profile load/save, permissions and proxy configuration. It is the fastest way to benchmark how good the handoff should feel, but moving the canonical browser/profile to Hyperbeam would make the durable session vendor-specific and move the customer's interactive browser into a third-party cloud. Therefore it is a benchmark/fallback, not the recommended default architecture unless that tradeoff is explicitly accepted.

**Steel Cloud** is a useful second benchmark because its headful live view is explicitly H.264 over WebRTC, but its current embedded live view converts taps to mouse input and does not forward swipe/drag/pinch gestures. That is a material mobile UX limitation for Vitreum.

## 2. Why the current viewer feels wrong

The current Vitreum implementation is not a real browser surface.

Backend:

- `Page.startScreencast`
- JPEG quality `78`
- `maxWidth=430`, `maxHeight=932`
- each CDP frame is base64-decoded
- frames are repackaged as multipart `image/jpeg`

Frontend:

- renders `/api/social/advanced/viewer/stream` inside an `<img>`
- maps pointer coordinates back to remote coordinates
- relays pointer/wheel events separately
- uses a hidden text input to synthesize keyboard/text events

Consequences:

- a 430px-wide JPEG becomes visibly soft when enlarged beyond that backing size;
- even at phone size, text edges and motion are video-like/image-like rather than native browser rendering;
- scroll/touch/keyboard semantics are reconstructed rather than native;
- browser/OS dialogs, selection, IME and unusual widgets are fragile;
- if the CDP compositor stops producing screencast frames, the `<img>` has no independent rendering path;
- the customer sees a remote-picture metaphor instead of “I am temporarily inside Instagram”.

The owner's screenshot on 2026-12-07 is consistent with these constraints: a visibly low-resolution Instagram surface centered inside a black shell, followed later by a fully black viewing area.

## 3. Black-screen research

The exact black-screen incident has not been reduced to one line of Vitreum code, but the transport is operating in a known fragile class.

Chromium's `Page.startScreencast` is still marked experimental. It emits compressed JPEG/PNG frames and requires `screencastFrameAck`. Chromium's implementation depends on an active render widget/compositor surface.

Recent 2026 GitHub reports around CDP screenshot capture show the same failure family:

- `Page.captureScreenshot` can hang when a headless/hidden tab stops producing compositor frames even though DOM/CDP commands remain responsive;
- other reports show long compositor-idle screenshot stalls while the browser itself remains usable;
- proposed recovery techniques explicitly “wake” the compositor with a temporary screencast before retrying a screenshot.

This does **not** prove the exact Vitreum black screen had the same root cause, but it is strong evidence that screenshot/screencast capture should not be the customer-facing reliability boundary.

Sources:

- Chrome DevTools Protocol Page.startScreencast: https://chromedevtools.github.io/devtools-protocol/tot/Page/
- Chromium PageHandler screencast implementation: https://chromium.googlesource.com/chromium/src/+/refs/heads/main/content/browser/devtools/protocol/page_handler.cc
- browser-use/browser-harness issue #882 (hidden tab screenshot hangs): https://github.com/browser-use/browser-harness/issues/882
- browser-use/browser-harness issue #812 (compositor-idle screenshot timeout): https://github.com/browser-use/browser-harness/issues/812
- vercel-labs/agent-browser issue #1437: https://github.com/vercel-labs/agent-browser/issues/1437

## 4. Zernio CLI / API: does it give us the user's Instagram browser session?

**No documented/current capability was found that gives Vitreum a reusable Instagram Chrome session, cookies, or Chrome user-data profile.**

### What the CLI actually authenticates

Current Zernio CLI documentation says:

- install: `npm install -g @zernio/cli`
- `zernio auth:login` opens a browser to authorize the **CLI**
- Zernio creates an API key and stores it in `~/.zernio/config.json`
- CLI API commands authenticate with the **Zernio API key**, not the social account's access token

The CLI is an API wrapper, not a remote Instagram browser-session exporter.

Current CLI surface includes, among others:

- profiles/accounts/connect;
- posts/media/queue/validation;
- conversations/comments/reviews;
- contacts/broadcasts/sequences/automations/workflows;
- analytics;
- ads/campaigns/audiences/leads;
- platform-specific Instagram/WhatsApp/Google Business/Discord/Reddit/X commands;
- API keys/users/invites/settings/webhooks.

### Current OpenAPI verification

On 2026-12-07 the current public Zernio OpenAPI (`https://zernio.com/openapi.yaml`) was downloaded and searched for browser/cookie/session operations.

Findings:

- no `user-data` concept;
- no Instagram browser-cookie export operation;
- no browser-profile export operation;
- no operationId/endpoint that hands out an authenticated Instagram browser session;
- `session` endpoints found in the spec were unrelated concepts such as billing checkout sessions, Google file picker sessions, browser softphone sessions and WhatsApp sandbox sessions.

The existing Vitreum Zernio knowledge base already reaches the same architectural conclusion: Zernio/provider state is **transport authorization/token lifecycle**, not the Vitreum browser session and not a Chrome profile.

Therefore Zernio cannot currently remove the Advanced second login by donating its own browser cookies to Vitreum.

Sources:

- Zernio CLI: https://docs.zernio.com/cli
- Zernio CLI GitHub: https://github.com/zernio-dev/zernio-cli
- Zernio GitHub/API overview: https://github.com/zernio-dev
- Zernio Instagram platform docs: https://docs.zernio.com/platforms/instagram
- Zernio privacy/token description: https://zernio.com/privacy-policy
- internal: `ZERNIO_CAPABILITY_MAP.md`
- internal: `ZERNIO_KNOWLEDGE/notes/PROVIDER_IDENTITY_SESSION_CONTRACT.md`
- internal: `ZERNIO_KNOWLEDGE/notes/SOCIAL_IDENTITY_SESSION_RESEARCH.md`

## 5. Technology survey

### A. Current Vitreum CDP/MJPEG

Transport: CDP JPEG frames -> multipart MJPEG -> `<img>`.

Pros:

- smallest code change from CDP;
- very low infrastructure complexity;
- directly tied to the existing page target.

Cons:

- poor visual fidelity;
- synthetic input path;
- experimental compositor capture;
- black/stalled-frame failure class;
- not credible as final customer UX.

Verdict: **reject as customer-facing transport. Keep only as diagnostics/fallback evidence if needed.**

### B. Raw `Page.startScreencast` over WebSocket

This removes HTTP/MJPEG packaging but not the underlying limitation. CDP still sends JPEG/PNG frames, not an H.264/WebRTC video stream.

Verdict: **not enough.** It is an optimization of the rejected architecture, not a UX redesign.

### C. Browserless Live URL

Browserless has a polished human-in-the-loop API, resizing, virtual keyboard/component emulation and interactive links. However its documented stream format is still JPEG/PNG with configurable quality/capture scale.

Verdict: **good implementation reference, not the final answer to the owner's complaint.**

Sources:

- https://docs.browserless.io/bql-schema/operations/mutations/live-url
- https://docs.browserless.io/overview/getting-started/create-a-browser-session

### D. Browserbase

Strengths:

- remote Chromium over CDP;
- Live View/debug URLs;
- persistent Contexts that keep cookies, localStorage, IndexedDB, service workers and preferences;
- Contexts survive across sessions and are designed for “log in once, reuse”.

Weaknesses for this decision:

- the current public material does not make mobile touch/input fidelity as explicit as Hyperbeam/Neko;
- the durable profile becomes a Browserbase Context rather than Vitreum's portable encrypted artifact;
- hosted vendor dependency.

Verdict: **strong cloud-browser benchmark; not first self-hosted choice.**

Sources:

- https://www.browserbase.com/observability
- https://www.browserbase.com/templates/context
- https://www.browserbase.com/blog/keep-browser-sessions-logged-in
- https://github.com/browserbase/sdk-node

### E. Hyperbrowser

Strengths:

- cloud Chrome;
- embeddable Live View with control takeover;
- profiles save cookies/storage and can persist changes;
- Playwright/Puppeteer/CDP compatibility.

Weaknesses:

- hosted/vendor profile ownership;
- public material reviewed here is less explicit about video/touch transport details than Hyperbeam/Steel/Neko.

Verdict: **cloud benchmark, not primary recommendation.**

Source: https://www.hyperbrowser.ai/browser-sessions

### F. Steel Cloud

Strengths:

- headful session is real H.264 video over WebRTC;
- 20 fps documented today (launch article described the original rollout at 25 fps);
- embeddable `debugUrl`;
- human takeover;
- persistent browser profiles;
- same-session automation can continue after handoff.

Important mobile limitation:

- a phone tap becomes a mouse click;
- current live view does not forward swipes, drags, long presses, pinches or multi-finger gestures;
- docs recommend using CDP touch events when real touch gestures are needed.

Verdict: **good hosted video benchmark; not the best direct mobile handoff without additional touch work.**

Sources:

- https://steel.dev/docs/observability/live-view
- https://steel.dev/docs/observability/embed-a-live-browser
- https://steel.dev/docs/logins/browser-state
- https://steel.dev/blog/webrtc

### G. Steel Browser self-hosted

Steel Browser is Apache-2.0 and runs one Chrome behind a REST/CDP API, which superficially matches Vitreum's one-slot model. But the self-hosted edition differs materially from Steel Cloud:

- one browser/session at a time;
- `/ui` live UI exists;
- no Profiles API;
- `persist: true` uses one server-side user-data-dir;
- cloud-grade WebRTC/profile/credential features are not all present in self-hosted.

Verdict: **useful source/reference, but adopting it would replace more of Vitreum's already-working browser/profile controller than Neko would.**

Sources:

- https://steel.dev/docs/self-hosting/steel-browser
- https://steel.dev/docs/self-hosting/configuration
- https://github.com/steel-dev/steel-browser

### H. Hyperbeam

Strengths:

- purpose-built embeddable virtual computers;
- Chromium sessions return an `embed_url`;
- kiosk mode hides Chromium navigation UI;
- explicit mobile/touch support: tap, gesture, drag-and-drop;
- session save states;
- profile `load` + `save` across sessions;
- region selection and HTTP proxy configuration;
- programmatic browser control and permissions;
- current pricing advertises 10,000 free participant-minutes/month, then usage pricing.

Weaknesses:

- hosted vendor owns execution/profile persistence;
- portability becomes vendor-specific;
- customer's real Instagram interaction happens in a third-party cloud browser;
- moving to Hyperbeam would replace the Vitreum-owned browser runtime rather than merely the presentation layer.

Verdict: **best hosted UX benchmark / fastest external fallback.**

Sources:

- https://hyperbeam.com/
- https://next.hyperbeam.com/docs/home/features/
- https://next.hyperbeam.com/docs/rest-api/dispatch/starting-a-session/
- https://github.com/hyperbeam/docs

### I. Neko v3.x

Strengths:

- 22k+ GitHub stars and a long-lived browser-specific project;
- real WebRTC virtual-browser streaming;
- explicitly contrasts itself with VNC/image approaches and cites smoother video;
- persistent-browser use case with cookies staying in the remote environment and only video crossing to the viewer;
- can run applications/browser on an X server rather than requiring a separate browser API architecture;
- v3.2 framework-free TypeScript client core can be embedded without adopting the stock React GUI;
- WebRTC, typed input channels, keyboard/mouse/touch overlay;
- reconnect/backoff and replacement media-peer behavior;
- on-screen keyboard/IME handling improvements;
- custom X input driver supports touchscreen events;
- configurable resolution/fps/bitrate;
- JPEG screencast exists only as fallback and is explicitly documented as inappropriate for primary streaming.

Risks/notes:

- WebRTC needs proper ICE/TURN/TCP fallback engineering;
- mobile trackpad-style UX is still evolving in the stock client, so Vitreum should use the core library and own the mobile interaction shell rather than ship stock Neko UI;
- a Chromium-in-container black screen can still occur if shared memory is misconfigured; Neko documents `shm_size >= 2gb` for its standard Chromium image. Vitreum can avoid that specific container default by streaming its existing host X display rather than adopting the whole Neko browser container.

Verdict: **primary self-hosted candidate.**

Sources:

- https://github.com/m1k1o/neko
- https://neko.m1k1o.net/docs/v3/release-notes
- https://neko.m1k1o.net/docs/v3/configuration/capture
- https://github.com/m1k1o/neko/blob/master/webpage/docs/configuration/desktop.md
- https://neko.m1k1o.net/docs/v3/troubleshooting

### J. Selkies

Strengths:

- open-source low-latency accelerated remote desktop;
- WebSocket default and WebRTC opt-in;
- targets at least 60 fps at Full HD;
- GPU and CPU encoding paths;
- keyboard/mouse/gamepad, clipboard, microphone/webcam forwarding;
- designed to embed in HTML5 interfaces.

Weaknesses:

- broader desktop/HPC platform rather than browser-specific handoff;
- more moving parts than Neko for Vitreum's single-page login use case;
- project explicitly asks for more maintainers/community help;
- WebRTC networking/audio-session requirements add operational complexity.

Verdict: **high-performance second self-hosted candidate if Neko fails measured acceptance.**

Sources:

- https://github.com/selkies-project/selkies
- https://docs.selkies.io/

### K. KasmVNC

Strengths:

- modern VNC-derived web stack;
- WebCodecs H.264/H.265/AV1;
- WebRTC UDP transit and TURN;
- dynamic JPEG/WebP fallback;
- hardware acceleration options;
- strong mature remote-desktop feature set.

Weaknesses:

- remote-desktop semantics and UI are heavier than Vitreum needs;
- community reports specifically call out weak phone UX unless carefully configured;
- still more desktop-like than “temporary handoff into Instagram”.

Verdict: **capable fallback; not preferred mobile UX.**

Sources:

- https://github.com/kasmtech/KasmVNC
- https://docs.kasmvnc.com/docs/video_streaming_mode
- https://docs.kasm.com/docs/latest/reference/kasm-performance
- community example: https://www.reddit.com/r/kasmweb/comments/1l5n0bw

### L. noVNC / Apache Guacamole

Both are mature and widely deployed. noVNC supports mobile browsers, scaling, touch-to-mouse gestures and many VNC encodings. Guacamole provides a strong HTML5 remote-desktop gateway/API.

For Vitreum they are not preferred because the UX remains generic remote desktop/VNC rather than browser-video handoff, and community feedback on mobile fluidity is weaker than the video-streaming alternatives.

Verdict: **do not choose for Phase 1 unless every video option fails.**

Sources:

- https://github.com/novnc/noVNC
- https://guacamole.apache.org/doc/gug/introduction.html
- https://guacamole.apache.org/doc/gug/guacamole-architecture.html

### M. Voxl

Voxl is a new Rust H.264/WebCodecs remote-desktop project with very strong published self-benchmarks, including materially lower latency/higher FPS than Neko/Kasm/noVNC in its test matrix.

Risk: it is new and the benchmark is authored by the project itself. It has not yet accumulated the production history of Neko/Kasm/Guacamole.

Verdict: **watch/benchmark, do not make it the Phase-1 dependency yet.**

Source: https://github.com/tembo/voxl

## 6. Community signal

The community pattern matches the formal documentation:

- developers who tried CDP screencast + canvas/image relays describe the same “frames over WebSocket” scaling/latency problem and often move toward WebRTC/Kasm/Neko/hosted live-view products;
- a 2026 Reddit human-in-the-loop thread explicitly identifies Browserbase/Browserless live views as useful but infrastructure-specific;
- Kasm community feedback says desktop works better than phone and that local scaling/resolution tuning matters;
- Neko users reported mobile-control friction, leading to touch-event work in the v3 client/core; the project has since added touch-overlay/input-channel support, though Vitreum should still validate the exact phone UX itself.

Community references:

- https://www.reddit.com/r/WebRTC/comments/1hft1p7
- https://www.reddit.com/r/LangChain/comments/1s9hgxi/
- https://www.reddit.com/r/kasmweb/comments/1l5n0bw
- https://github.com/m1k1o/neko/issues/640

## 7. Recommended Vitreum architecture

### Control plane — keep

Keep current Vitreum browser authority:

- `ChromeController` / one active logical slot;
- durable customer `user-data-dir` materialized from encrypted artifact;
- exact route/proxy binding;
- CDP for navigation, health/state classification, expected-identity verification and automation;
- existing stop/checkpoint/release lifecycle.

### Presentation plane — replace

1. Replace `xvfb-run -a` with an explicitly owned display lifecycle for the one active slot, for example a stable Xvfb/Xorg display created when the viewer starts.
2. Launch the existing Chromium on that display with the same durable profile and proxy.
3. Attach Neko capture/input to **that same display**. Do not let Neko start a second Chromium.
4. Use WebRTC/H.264 as the primary video stream.
5. In the Vitreum frontend, use Neko's client/core primitives or a very thin custom integration rather than stock Neko chrome/chat UI.
6. Show only the Instagram surface; no Neko branding, desktop chrome, debug UI or provider branding.
7. Use the Neko touch/input path for taps/swipes/native keyboard/IME. Keep CDP input only for automation/control-plane cases, not as the primary human input path.
8. On `authenticated`, Close, or unrecoverable error: stop stream -> stop Chromium -> checkpoint encrypted profile -> destroy display/streamer.
9. Inactive customers still consume **zero browser/streamer processes**.

This changes presentation transport only. It does not create a browser pool, a second customer browser, or an always-running remote desktop.

## 8. Phase-1 resource posture

The login/recovery viewer is short-lived. It does not need gaming-grade settings.

Recommended starting target:

- portrait-only mobile stream;
- ~720p-class portrait backing resolution rather than 430px JPEG;
- H.264;
- 24–30 fps cap;
- audio disabled;
- chat/file-transfer/webcam/microphone disabled;
- one active stream because Phase 1 already has one active browser slot;
- bitrate/congestion control enabled;
- software encode first; add VAAPI/NVENC only if measurement says CPU is a problem.

Hyperbeam's published reference says 720p at 24 fps needs roughly 5 Mbps; use that as an order-of-magnitude UX benchmark, not a Vitreum guarantee.

Because the viewer exists only during first login or genuine recovery, a short CPU burst is preferable to a low-quality customer-facing experience that damages activation conversion.

## 9. Mobile acceptance gate

Do not accept the replacement viewer on screenshots alone. Test on real mobile browsers.

Required acceptance:

1. real iOS Safari and Android Chrome, with Vitreum product target widths around 360–430 CSS px;
2. Instagram text is sharp enough to read without zoom;
3. swipe scroll behaves naturally;
4. tap/focus opens the native phone keyboard;
5. username/password and two-step-code fields accept normal typing, delete, paste where Instagram permits it, and IME/autocorrect does not corrupt input;
6. no double-tap/double-click behavior from touch-to-mouse duplication;
7. viewer survives at least 5 minutes idle and resumes without a black frame;
8. brief network interruption reconnects to the same browser/session instead of restarting login;
9. input-to-photon latency target: p50 <= 150 ms, p95 <= 250 ms on a representative mobile connection;
10. active scrolling target: >= 24 fps under normal connection, with adaptive degradation rather than frame queue buildup;
11. exact expected Instagram identity still verifies after login;
12. Close/authenticated teardown leaves zero customer browser/streamer processes and a valid encrypted profile artifact;
13. restart/switching still restores the same authenticated profile without routine re-login.

## 10. What not to spend time on

Do **not** invest further Phase-1 product time in:

- raising JPEG quality on the current `<img>` viewer;
- increasing CDP screencast resolution as the final solution;
- adding more pointer/key patches around MJPEG;
- direct Instagram iframe embedding;
- DOM reconstruction/proxying Instagram HTML;
- noVNC/Guacamole solely because they are familiar;
- building a custom WebRTC media stack from zero before testing Neko/Hyperbeam.

Those paths either preserve the rejected UX class or add unnecessary engineering.

## 11. Implementation decision gate

Recommended sequence:

1. Build a **small Neko-on-the-existing-X-display spike** using the same Vitreum Chromium/profile/proxy. No product rewrite.
2. In parallel, benchmark Hyperbeam on a real phone as the hosted UX ceiling.
3. Compare Neko against the mobile acceptance gate above.
4. If Neko passes, keep Vitreum-owned browser/profile/session and adopt Neko presentation.
5. If Neko fails mobile fidelity after a bounded attempt, choose between Hyperbeam and a Selkies/custom-video path based on vendor/session-portability tradeoff.
6. Do not promote the current MJPEG viewer to Production.

## 12. Final answer to the owner's questions

**Is this the only way to see/control a remote Chrome?** No. Screenshot/MJPEG is one of the least natural ways. Real browser-video streaming over WebRTC/H.264 is mature and widely used.

**What is the most natural path for Vitreum?** Preserve the current dedicated Chromium/session architecture and stream its real X display as video. Neko v3 is the strongest self-hosted fit found; Hyperbeam is the strongest hosted UX benchmark found.

**Can Zernio CLI give us the already-authenticated Instagram browser session?** Not through any current documented CLI/OpenAPI capability found. Zernio gives API/provider authorization and account operations, not a portable Chrome session/cookie jar/user-data directory.

**Should we keep improving the current viewer?** No. It should be retired as a customer-facing transport.
## 13. Final correction: login-only existing-tab projection, not remote-display streaming

### Product boundary

The owner clarified the Advanced presentation requirement further. The customer-facing viewer exists **only for Instagram login, challenge and recovery**. After authentication succeeds, Vitreum does not need a customer-visible browser surface for normal Advanced automation. Later like/comment/follow workflows remain a separate browser-control/runtime concern and must not be coupled to this login viewer.

Therefore the login presentation contract is now:

```text
existing Vitreum Chromium
  same customer profile/cookies/proxy/session
  same already-authorized Instagram tab / CDP targetId
        |
        v
short-lived projection gateway
        |
        v
private interactive URL
        |
        v
Vitreum /advanced login frame
```

There must be no second Chromium, no migrated browser session, no browser vendor ownership, no whole-page screenshot/MJPEG/WebRTC/video transport, and no remote desktop. The source tab remains authoritative and host-owned for the entire handoff. The projection is destroyed immediately after authenticated identity verification or explicit close; destroying the projection must not destroy the source tab/profile.

### Ready-made primitive that matches this contract: FloeBrowser

Current public FloeBrowser exposes the unusually exact ownership boundary Vitreum needs:

- `CDPSourcePage.attach(...)` can wrap an already-authorized host-owned target/debugger.
- `BrowserProjection.attach(source, ...)` projects that source page without owning the browser.
- closing a projection removes its recorder/listeners but leaves the source page and borrowed debugger alive.
- the viewer receives an inert DOM projection rather than a whole-page screen capture; website JavaScript, cookies, requests, storage and business effects remain in the source Chromium.
- its reusable viewer supports live DOM mutations, CSS/resources/fonts, input values, source scroll, keyboard editing, IME, native selects, forms, same/cross-origin iframe DOM, navigation, source viewport synchronization and native text selection.
- the host remains responsible for authentication, target leases, browser/profile lifecycle, transport and product UI. This is the exact responsibility split Vitreum wants.

Important qualification limits are also explicit: the project currently describes itself as a **working DOM browser preview, not a general-purpose browser replacement**; image CAPTCHA compatibility requires site qualification; WebAuthn is not supported/qualified; arbitrary rich editors/CSS edge cases need qualification; resources already discarded by Chromium may be unavailable on late attachment. For this reason Vitreum must attach the projection before navigating the login target whenever possible and must run an Instagram-specific acceptance suite before shipping.

### Build-vs-buy decision

**Do not build the projection engine from scratch.**

Using rrweb directly would provide DOM serialization/replay, but Vitreum would still have to design and maintain the hard product layer: return input to the authoritative source, source-node/epoch validation, cross-origin frame mapping, protected resource capture through the authenticated source session, viewport/caret/selection synchronization, IME, native selects/forms, navigation races, reconnect/resnapshot behavior, control leasing, stale-command fencing, popup/frame lifecycle and security sanitization. That is effectively a new remote-browser engine, not a small adapter.

Instead, use FloeBrowser as a **library only**, not its browser launcher/standalone CLI. Vitreum should own and supply the existing CDP target. Integration should consume only the reusable source/projection/viewer primitives and expose them behind Vitreum authentication.

Because FloeBrowser is young and currently has no mature ecosystem signal, dependency risk must be controlled rather than ignored:

1. Pin an exact reviewed source commit/package artifact; no floating versions.
2. Mirror/vendor the qualified artifact in the Vitreum build supply chain so upstream availability cannot break deployment.
3. Do not use its browser launcher or profile lifecycle.
4. Keep the adapter narrow enough that FloeBrowser can be replaced later without touching Vitreum's browser/profile/session contract.
5. Never add Instagram-specific DOM hacks to the adapter. A compatibility failure becomes a qualification failure or a generic upstream/fork fix.
6. Run real Instagram login/challenge qualification on Dev before replacing MJPEG.

This gives Vitreum the benefit of an existing projection/input/resource engine while preserving local ownership and making the dependency replaceable. A small maintained fork is acceptable only for generic fixes required by the accepted login contract; maintaining our own independent projection protocol is not.

### Recommended implementation boundary

```text
Vitreum browser controller (existing)
  -> obtains/owns targetId + CDP sessions
  -> creates short-lived login-view lease

Vitreum Floe adapter (new, intentionally thin)
  -> CDPSourcePage.attach(host-owned target)
  -> BrowserProjection.attach(source)
  -> one authenticated controller only
  -> same-origin opaque resource route
  -> short-lived WebSocket/message carrier
  -> destroy projection on auth success/close/expiry

Vitreum frontend
  -> branded /advanced login shell
  -> mounts FloeBrowser DOMBrowserView or an isolated same-origin iframe route
  -> no Floe browser chrome, address bar, tabs or product branding
```

For Vitreum, mounting `DOMBrowserView` directly inside the branded login shell is preferable to embedding the standalone FloeBrowser UI: it avoids exposing browser chrome and lets Vitreum control loading/recovery states. An iframe may still be used as an isolation boundary for the projection document, but it is the **DOM projection viewer**, not a video/canvas remote-desktop viewer.

### Acceptance gate before rollout

The login projection must pass all of the following on the exact Dev Instagram QA account before becoming the customer-facing path:

- real Instagram login renders without missing critical CSS/fonts/assets;
- password entry remains source-authoritative and is not logged/persisted by Vitreum;
- two-step challenge/OTP works with mobile keyboard and focus;
- source target ID and durable profile remain unchanged through attach/detach;
- exact identity verification still occurs server-side after login;
- responsive viewport works at 390x844 and common Android sizes;
- navigation, back/reload if exposed, scroll, touch, IME and native select behavior are stable;
- reconnect/resnapshot never replays stale input;
- closing/expiry destroys only the projection and leaves browser/profile lifecycle to the existing controller;
- zero viewer/projection processes remain after teardown;
- no MJPEG/screenshot/whole-page video/WebRTC stream is used by the login presentation path.

If FloeBrowser fails this gate because of a fundamental Instagram incompatibility, Vitreum should not immediately build its own engine. Re-evaluate another semantic projection library or a narrowly maintained fork first. Whole-page visual streaming remains an explicit fallback class, not the target architecture.
