# Vitreum GAP-009 — Gate 0 Live Provider Trials

Date: 2026-11-26
Status: Current live no-spend provider trial evidence plus the later Browser deep-qualification addendum. No Instagram login/action, provider purchase or proxy purchase occurred. The current provider economics/test order is controlled by `VITREUM_GAP009_COST_PROVIDER_FILTER_2026-11-26.md`; §11 is the latest Browser evidence and supersedes earlier Browser rankings in §§1–10.

> **Current authority note — updated 2026-12-03:** This document remains historical qualification evidence. The Section 12.1 custom Vitreum credential/code form choice and the Section 12.3/12.6 separately launched self-hosted Chrome path are **superseded as current product/runtime decisions**. Current authority is `VITREUM_PROJECT_WORKING_RULES.md` + `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md` + `HANDOFF_CURRENT.md`: Developer Browser is the only current browser runtime, each customer has one durable profile, the purchased/shared route is scoped only to the active Advanced session, cross-host profile restore remains an acceptance gate, and second login is now a short-lived interactive live view of the **real Instagram page** rather than a Vitreum-owned credential/code form.
Scope: exactly two production branches — official-app Cloud Android (A1 dedicated persistent identities vs A2 VMOS V08 2x5 cost reference) and persistent Browser profile per customer account.

## 1. Executive result

Public-document research had ranked VMOS first for Android and GoLogin first for Browser. Live provider interaction changed the practical trial ranking:

### Android
1. **DuoPlus — strongest currently actionable managed Android trial.**
   - Google OAuth signup succeeded.
   - New account received one 30-day Cloud Phone entitlement plus 30 minutes complimentary temporary startup.
   - The zero-cost Cloud Phone was successfully claimed.
   - Trial account exposes an API Key section and API Reference, confirming API entitlement. No key was generated, so no secret entered model/log/docs.
   - Device configuration requires a valid proxy before the phone can be powered on.
   - DuoPlus has no free built-in proxy on the trial account; integrated static proxy currently starts at $4.99 and rotating proxy at $1.59. No proxy was purchased.
   - Therefore actual cold/warm startup and persistence remain unmeasured until a valid intended route is supplied or spend is approved.

2. **VMOS — low-cost public pricing leader, but live trial provisioning blocked by human CAPTCHA.**
   - Google OAuth signup succeeded.
   - Dashboard and Welcome benefits loaded.
   - New-user benefit explicitly offered 2 hours free Cloud Phone time.
   - Trial claim was attempted once after dismissing a non-destructive promotional overlay.
   - No device was provisioned.
   - Network trace showed Alibaba CAPTCHA/device-auth endpoints and puzzle assets immediately after the claim.
   - No CAPTCHA bypass/automation was attempted.
   - VMOS remains viable after a human CAPTCHA is completed, but it is not currently the easiest unattended Gate 0 path.

3. **MoreLogin Android — no new account created in this turn.**
   - Public page confirms 2 permanently free browser profiles + 100 Cloud Phone minutes.
   - Google OAuth eventually opened, but the Google identity is already registered with MoreLogin.
   - The website states the existing account must sign in through the MoreLogin application.
   - No password was created/guessed and no desktop app was installed in this turn.
   - MoreLogin remains useful as a cross-runtime A/B platform but requires access to the existing account/app path before live Gate 0 can continue.

## 2. DuoPlus live evidence in detail

### Account / entitlement
- Authenticated with the already-authorized Google session; Google requested only basic profile/email identity.
- Provider confirmed a one-month Cloud Phone gift.
- Onboarding explicitly states: one 30-day free trial Cloud Phone + 30 minutes complimentary temporary startup for new users.
- Trial phone was successfully claimed without a charge.

### API
- Free account exposes an API page with 'Generate Key' and API Reference.
- API entitlement therefore exists on the trial account.
- An API key was intentionally **not** generated to avoid exposing/persisting a secret in browser snapshots, logs or model context before a secure secret-custody path is prepared.

### Network prerequisite
- Device settings explicitly state the Cloud Phone must be configured with a proxy IP before it can be used.
- Supported configuration includes SOCKS5/custom proxy and provider proxy catalog.
- Integrated catalog observed on the live account:
  - static proxy: from $4.99;
  - rotating proxy: from $1.59.
- No zero-cost provider-supported proxy was present.
- Rotating proxy is not considered suitable for the intended stable account/network identity.

### Consequence
Live startup measurement is blocked only on the network prerequisite, not on device entitlement or API access.

## 3. VMOS live evidence in detail

### Account / entitlement
- Google OAuth signup succeeded using only basic identity scopes.
- Dashboard showed no pre-provisioned phone but exposed Welcome benefits.
- Welcome benefits explicitly stated new users can claim 2 hours free Cloud Phone time, with a limited claim window.

### Claim behavior
- A promotional onboarding overlay initially intercepted clicks; its normal 'Close this dialog' control was identified read-only in DOM and dismissed.
- The explicit free trial claim was then submitted once.
- No device appeared and the claim control returned to enabled state.
- XHR/network inspection showed Alibaba CAPTCHA/device-auth requests and puzzle assets directly after the claim.

### Consequence
- Human CAPTCHA verification is a real VMOS trial-provisioning prerequisite in this account/session.
- No bypass was attempted.
- VMOS remains attractive on public cost/API terms, but DuoPlus is currently more operationally accessible for our no-spend trial once a proxy is available.

## 4. Browser live provider evidence

### GoLogin

#### Signup
- Google signup control did not reliably open OAuth in the Developer Browser.
- Provider-supported passwordless 'Send me a sign up link' flow was used instead.
- Only the GoLogin signup email was retrieved from the connected Gmail account; no unrelated email was read.
- Magic-link verification succeeded at the API level (verify returned success; user APIs returned authenticated responses).
- Authenticated GoLogin dashboard loaded.

#### Trial entitlement mismatch
- Public Cloud Browser landing page advertises a no-card free Cloud Browser/API tier with 3 runs up to 15 minutes each.
- Authenticated trial dashboard instead displayed:
  - Cloud Launch requires a paid plan;
  - full API is available only in the paid version.
- The dedicated Cloud Browser section also showed the paid-plan requirement.

#### Consequence
- The public 3-free-run/API-key claim was **not available in the newly created authenticated account flow**.
- No upgrade or payment was attempted.
- GoLogin managed Cloud Browser cannot currently provide a no-spend live runtime benchmark.

### MoreLogin
- Public registration page confirms 2 permanently free profiles + 100 minutes of Cloud Phone usage.
- Google OAuth eventually opened in a delayed popup.
- After Google authorization, provider returned 'Account Is Registered'; the Google identity already has a MoreLogin account.
- MoreLogin website instructs existing users to download/install the MoreLogin application and sign in directly.
- No password was created or guessed; no app was installed in this turn.
- Therefore MoreLogin live Android/Cloud Browser entitlements under the existing account remain unmeasured.

### Multilogin
- No live account trial was attempted in this turn.
- Prior current docs classify it as a hybrid profile-management option because browser launch still requires a local desktop app/agent/launcher rather than a true GoLogin/MoreLogin-style fully remote managed runtime.

## 5. Self-hosted Browser evidence retained

Corrected local Windows Runner baseline from the public Gate 0 report remains valid:
- Chrome cold to DevTools readiness: ~401 ms;
- warm: ~385 ms;
- ~11 processes;
- ~0.50 GB working set at about:blank;
- ~0.255 GB private memory;
- ~11.5 MB empty persistent profile.

This is no-Instagram local engineering evidence only. It does not solve network identity/fingerprint policy by itself.

## 6. Network conclusion strengthened by live trials

The managed Android providers themselves reinforce that network identity is not optional infrastructure:
- DuoPlus will not start a Cloud Phone until a valid proxy is configured.
- VMOS public product/API material also treats proxy/network resources as explicit configuration.

Current free Cloudflare remains insufficient for stable exclusive per-account public egress under official docs. Therefore:
- Android Gate 0 now needs one stable test/cohort route before startup can be measured;
- Browser managed trials need their actual profile/IP persistence entitlement measured, not assumed from marketing;
- self-hosted Browser still requires an explicit N1/N2 egress decision.

## 7. Current provider order — supersedes the initial trial ranking above

### Android (R1A; see the Cost Provider Filter for full TCO)
1. **MoreLogin** — first if existing-account/application access is available; usage-billed identity economics are attractive, but live startup/persistence/API entitlement still need measurement.
2. **PhoneGrid** — next free 2-profile/100-minute trial; verify exact 10-profile base price, own-proxy requirement, API/ADB and persistence.
3. **Multilogin Cloud Phone** — free runtime for one-phone-per-account isolation/persistence evidence; do not buy Pro 10 before the free device test; mobile API requires the paid Pro 10+ tier.
4. **VMOS V08** — fixed-cost A2 2x5 reference; the current 2-hour free claim was blocked by a human CAPTCHA, so do not bypass it.
5. **DuoPlus** — already has a claimed 30-day free phone and API entitlement, but is deprioritized because power-on requires a valid stable proxy and its network/startup billing adds complexity. This is a cost/fit priority decision, not a provider failure.

### Browser (R4; §11 is the latest live evidence)
1. **Kernel** — first live managed test: persistent profile per account, same-profile two-session fingerprint/network continuity, API and TCO.
2. **Hyperbrowser** — a real free managed Chrome runtime has already run successfully with standard Stealth; finish the same-profile two-session test. Proxy/OS selection are paid; Ultra Stealth is Enterprise.
3. **Browserbase** — free Context/Identity A/B only after owner completes human reCAPTCHA.
4. **Browserless** — free Authenticated Profile test via email OTP; Google SSO did not establish the dashboard session in the Developer Browser.
5. **Self-hosted persistent Chrome** — low-compute control; network/fingerprint/recovery/operator TCO still need qualification.

**Research-only/low priority:** Browser Use Cloud unless per-profile stable fingerprint can be proven; its current anti-detect material emphasizes per-session fingerprint randomization. GoLogin Cloud Browser is paid-blocked in the authenticated trial; MoreLogin needs existing-account/application access; Multilogin is a hybrid/local-launcher reference.

## 8. Exact remaining Gate 0 work and external prerequisites

### Android (R1A)
- **MoreLogin:** establish sign-in through the already-registered account/application; then use the free/runtime allowance for non-Instagram start/stop/persistence/API/ADB measurements.
- **PhoneGrid:** create the free account/trial (2 profiles / 100 minutes), verify exact 10-profile base price, proxy requirement, Open API/ADB, startup and stop/start persistence.
- **Multilogin:** use the free Cloud Phone allowance to measure dedicated identity/app-state/network persistence; do not purchase Pro 10 before the free runtime test. Paid API qualification may require Pro 10+ and is not authorized here.
- **VMOS:** human CAPTCHA completion is required before the 2-hour free Cloud Phone claim can provision a device; do not bypass it.
- **DuoPlus:** one 30-day free phone is already claimed and API entitlement is visible, but startup requires a valid stable proxy. It remains deprioritized; do not buy a proxy unless the owner explicitly approves a route and spend.

### Browser (R4)
- **Kernel:** create/use a free account and run the same-profile two-session fingerprint/network/persistence test.
- **Hyperbrowser:** finish the same-profile two-session test using the existing free account/runtime. The earlier Developer transport failure is not a provider failure; do not misclassify it.
- **Browserbase:** owner must complete human reCAPTCHA before the free Context test can proceed.
- **Browserless:** retry dashboard access through provider email OTP; then test Authenticated Profiles.
- **Self-hosted Chrome:** continue N1/N2 network, stable fingerprint, profile backup/recovery and full operator TCO qualification as the zero-cost control.

No item above requires Instagram login or a provider purchase by default. Gate 0 remains entirely non-Instagram; do not promote a provider to functional Instagram QA until the owner explicitly resumes it.

## 9. Security/secret hygiene

- No Instagram credentials or Instagram session were used.
- No DuoPlus API key was generated.
- In the later Hyperbrowser attempt, the dashboard's masked **Copy API Key** control was clicked. Clipboard contents were not inspected; no key value was emitted to the model, printed, logged, persisted in the repository or successfully used in an API request. The clipboard may have contained the provider key after that click; do not paste it into chat/logs. If secure API testing is resumed and clipboard custody is uncertain, rotate/revoke the key and store its replacement in the approved secret vault.
- No OAuth code, magic-link token, email address, device/order identifier or provider secret value is recorded in repository documentation.
- No CAPTCHA was bypassed.
- No proxy or provider plan was purchased.

## 10. Decision impact

Do not select a production actuator yet.

The current Gate 0 direction is:
- **Android:** follow the cost-filtered R1A order — MoreLogin (existing-account/app access), PhoneGrid (free 100-minute trial and exact 10-profile price), Multilogin free Cloud Phone runtime, then VMOS V08 as the fixed-cost A2 reference after human CAPTCHA. DuoPlus is deprioritized, not failed; its free phone is claimed but needs a stable proxy before power-on.
- **Browser:** a free managed runtime has been proven live on Hyperbrowser (standard Stealth, 4 credits / 2.79 minutes), but the decisive same-profile two-session fingerprint/persistence test remains incomplete due the previous Developer transport outage. Kernel is the next live test; Browserbase and Browserless remain conditional free tests; self-hosted Chrome is the low-compute control. Browser Use remains research-only/low priority unless stable per-profile fingerprint can be proven.

No production winner is selected. R3 must remain pending until R1A and R4 have comparable runtime/persistence/network evidence and later owner-authorized functional/longitudinal evidence.


## 11. Browser deep-qualification addendum — later same-day evidence

This section records the later Browser-focused Gate 0 work and supersedes the Browser practical-order/remaining-blocker statements above where they conflict.

### 11.1 Unified Browser objective

The Browser branch is now evaluated only as one production topology:

- one durable browser identity/profile per customer Instagram account (up to 10);
- only 1–2 runtime slots active at a time;
- no private Instagram API;
- one-time customer login, then server-side execution;
- identity continuity is more important than generic anti-bot score or per-session fingerprint randomization.

For each profile-backed provider, the decisive test is two separate sessions using the same durable profile and comparing:
- cookies/localStorage/IndexedDB persistence;
- navigator.webdriver;
- UA / UA-CH / platform / languages / timezone;
- screen/DPR/color depth;
- hardwareConcurrency/deviceMemory;
- Canvas hash;
- WebGL vendor/renderer;
- IP/ASN/country;
- exact account/session identity continuity.

Randomizing fingerprint on every session is not treated as an advantage for a long-lived signed-in Instagram account.

### 11.2 Hyperbrowser — live managed runtime succeeded

Live no-spend results:
- Google OAuth signup succeeded with no CAPTCHA and no payment.
- The authenticated account showed 5,000 free credits.
- A real managed cloud Chrome session launched successfully from the provider playground.
- The default Hacker News script executed inside the remote browser.
- Live VNC, output logs, network and metrics surfaces were available.
- Standard Stealth Mode was enabled on the free account.
- Proxy selection requires a paid plan.
- Operating-system selection requires a paid plan.
- Ultra Stealth requires Enterprise.
- The first test consumed 4 credits and the dashboard recorded 2.79 session minutes.
- The session was stopped cleanly.
- No Instagram page/account was touched.

Official Hyperbrowser profile docs support persistent browser profiles with cookies/storage reuse between sessions. The decisive two-session same-profile fingerprint/persistence test was prepared but did not complete because the Developer Runner transport went down during the test. This is **not** a Hyperbrowser failure.

### 11.3 Browserbase — architecture strong; live signup blocked by human verification

- Public/current product architecture remains strong for Vitreum because Contexts/Identity are designed for durable authenticated browser state.
- Live Google signup was attempted.
- Signup reached a human reCAPTCHA.
- No CAPTCHA bypass was attempted.
- Therefore a live Context A/B fingerprint test remains pending human verification.

### 11.4 Browserless — free tier confirmed; dashboard auth flow unresolved

- Public site confirmed a real free plan with 1,000 units/month, 2 concurrent browsers and no card.
- Public/current product surface includes Authenticated Profiles and stealth/browser automation.
- Google OAuth completed on the Google side, but the cloud dashboard session did not become authenticated in the Developer Browser.
- This is treated as an auth-flow blocker, not a runtime failure.
- Email OTP remains an untried fallback.
- No Browserless runtime session was launched.

### 11.5 Kernel and Browser Use — research-only ranking correction

Current public research added two notable contenders:
- **Kernel**: profile-per-user/account guidance, persistent profiles, stealth, managed auth and a low-cost/free-credit entry path make it a high-value next Browser test.
- **Browser Use Cloud**: persistent profiles are useful, but its current anti-detect material explicitly emphasizes per-session fingerprint randomization. For Vitreum's long-lived signed-in Instagram identities, that behavior is a concern rather than an automatic advantage unless a per-profile stable fingerprint can be proven.

These were not live-tested in this evidence turn.

### 11.6 Current Browser test order

The current high-value managed Browser order is:
1. Kernel — test profile A across two independent sessions.
2. Hyperbrowser — finish the same-profile A/B fingerprint/persistence test already prepared.
3. Browserbase — after owner completes the human reCAPTCHA.
4. Browserless — try email OTP, then Authenticated Profile A/B.
5. Self-hosted persistent Chrome — retained as the low-compute baseline and only selected if network/fingerprint operations are defensible.

GoLogin is deprioritized because the authenticated trial required a paid plan for Cloud Launch/full API. MoreLogin remains blocked on existing-account/application access. Multilogin remains a hybrid/profile reference.

### 11.7 Decision impact

Browser remains a primary contender against shared official-app Cloud Android. No winner is selected.

The Browser branch should only advance a provider to functional Instagram QA if it first proves:
- durable profile state;
- sufficiently stable browser/device fingerprint across separate sessions;
- stable and understandable network identity;
- backend/API controllability;
- acceptable full TCO for approximately 10 customer accounts.


## 12. 2026-11-29 self-hosted secondary-login qualification addendum

This addendum continues R4 from the current handoff without restarting provider research. It does not select the overall Android-vs-Browser winner. It selects the preferred Browser-side secondary-login UX and records the remaining self-hosted qualification gates.

### 12.1 Selected UX: deterministic Vitreum form driving the real Instagram page

**Primary implementation choice: Option B.** Vitreum should present a small username/password step and, only when the real Instagram browser state requests it, a 2FA/code step. The controller enters those transient values into the real `instagram.com` page inside that customer's persistent Chrome profile through deterministic browser control. Password/code values must never be retained, logged, sent to analytics or exposed to AI/model context.

Option A — streaming the actual Instagram browser UI to the customer — remains technically valid but is not the primary path. It requires an authenticated live-view/input transport and its security/bandwidth/lifecycle surface, but **does not inherently require headful Chrome or Xvfb**: a no-display browser can expose the real page through CDP screencast/remote-input infrastructure. That extra transport still does not improve the normal one-time username/password + code flow enough to justify making it the default. Unknown or complex challenges fail closed instead of being guessed; a future same-profile real-browser interaction surface may be added only as an exceptional manual recovery path if evidence shows it is needed.

### 12.2 Live Instagram DOM/state evidence

A fresh real `https://www.instagram.com/accounts/login/` page was inspected without credentials or account actions. Current controls expose:

- username/email input: `input[name=email]`, type `text`, `autocomplete="username webauthn"`;
- password input: `input[name=pass]`, type `password`;
- login submit control is an `input[type=submit]` rather than a `button` in the inspected DOM;
- the login page is at the canonical `/accounts/login/` route.

Production detection must not depend on visible English text. The state machine should combine allowlisted URL families, form/control semantics and stable attributes. The current `name=email` / `name=pass` values are useful primary selectors, while semantic fallback should use `autocomplete` / input type rather than brittle CSS ancestry. A later Instagram UI change that does not match a known state is `UNKNOWN -> PAUSE/QUARANTINE`, never model interpretation or blind clicking.

Current external evidence also supports treating redirects to `/accounts/login/`, `/challenge/` and newer auth-platform/Bloks challenge families as typed stop/re-auth states. Code-based 2FA/challenge selectors must be live-mapped on the authorized `vitreum_1` bootstrap before implementation is declared complete; no selector is accepted by assumption.

### 12.3 Headless re-evaluation — stable no-display Chrome is the first self-hosted configuration to qualify

The previous conclusion that self-hosted production required headful Chrome on Xvfb was too strong. Current evidence now separates **headless mode** from **bad/default headless fingerprint configuration**:

- Chrome's current Headless mode is the same Chrome implementation as headful; since Chrome 112 it creates platform windows without displaying them, and current Chrome documentation describes the browser implementation as unified.
- The Developer-owned browser on this Linux Runner is a real Google Chrome 158 with a durable user-data profile and direct networking. It runs with `--ozone-platform=headless` rather than the normal `--headless` automation flag, is currently authenticated to Google, exposes a normal `Chrome/158` UA and reports `navigator.webdriver=false`.
- Its current browser-visible defaults are still unsuitable to copy unchanged for Instagram: `screen=1x1`, timezone `UTC`, and WebGL returned null. CDP viewport emulation changed `innerWidth/innerHeight` to 1365x768 but the Developer wrapper did not override the native virtual screen values.
- Chrome DevTools Protocol itself supports explicit headless virtual screens, `screenWidth` / `screenHeight`, device metrics and `Emulation.setTimezoneOverride`, so the observed 1x1/UTC values are configuration issues rather than intrinsic limitations of headless Chrome.
- Chromium supports software WebGL through SwiftShader/ANGLE when explicitly configured; this must be measured rather than assumed because the current Developer configuration returned no WebGL context.

The first self-hosted prototype should therefore be **no-display/headless real Chrome with one durable user-data/profile per customer**, not mandatory Xvfb. Candidate launch/control strategies to measure are: (A) Developer-style `--ozone-platform=headless` with explicit virtual-screen/timezone/rendering controls; or (B) modern unified Chrome Headless plus a verified anti-automation/fingerprint layer. Stock `--headless` must not be treated as stealth by itself: current WebDriver guidance says Chrome reports `navigator.webdriver=true` when `--headless` or `--enable-automation` is used, so Vitreum must measure the actual browser-facing result rather than trust a flag list.

Managed providers independently validate this architecture family: Kernel offers isolated headless or headful Chromium plus persistent profiles; Hyperbrowser markets cloud-hosted Chrome and persistent profiles over CDP; Browserbase runs a real Chromium fork and its Contexts restore a reusable user-data-directory across sessions, with browser-level patches for automation/headless signals; Browserless supports Chrome, Chromium and stealth browsers, defaults to headless for standard routes, supports saved profiles and custom launch args, and documents headless stealth routes that mask the usual UA/screen headless defaults.

**Decision:** headful/Xvfb is now a fallback only. Promote it only if tuned headless `vitreum_1` QA cannot achieve stable/plausible screen, Canvas/WebGL, timezone/locale, network and session continuity.

### 12.4 Storage isolation passes source review; runtime ownership still needs hardening

The existing `ProfileVault` can be preserved:

- one encrypted archive per Vitreum user;
- unique decrypted runtime directories;
- validated archive extraction;
- Chrome singleton/DevTools/cache artifacts excluded from persisted state;
- raw cookies/session tokens are not returned through the HTTP surface.

The current `CommunityBrowserManager` is still PoC-grade for ownership/recovery. Its `threading.RLock` and `_active` slot are process-local only. Production needs one durable single-slot lease/queue with owner token/heartbeat, deterministic save -> stop -> restore -> start handoff, process-group ownership, startup orphan/runtime reconciliation and fail-closed recovery after service/Chrome crash. A different customer must never be restored while the previous owner's runtime/process/state is ambiguous.

### 12.5 Current Linux network/resource evidence

- Three immediate public-egress samples matched the same public-IP hash, ASN `AS218764 Cloud Software - FZCO`, country `FI` and route timezone `Europe/Helsinki`. This is short-window N1 shared-egress stability only; it is not longitudinal proof.
- The current Developer no-display Chrome reports timezone `UTC`; production must explicitly align each profile's timezone/locale with its intended stable route instead of inheriting accidental defaults.
- Host memory: ~3.9 GiB total with ~2.8 GiB available during inspection.
- Current persistent Developer Chrome tree: ~858.7 MiB PSS across 18 processes. This is only a coarse one-browser reference, not the final Community runtime benchmark.
- Filesystem: ~18 GiB free at inspection time.

The architecture remains economically plausible for ~10 stored profiles with exactly one active runtime. Exact Community headless CPU/RAM, encrypted profile size, restart latency and long-window network continuity must be measured after real bootstrap. There is no longer any Xvfb prerequisite solely to perform this qualification.

### 12.6 Live continuity status and next gate

Linux currently has no stored Community Browser profile and Developer has no authorized `vitreum_1` Instagram credential reference. Therefore no real login was attempted and the key claim — `login -> save/stop -> restore/start -> still logged in as the expected account` — remains **unproven**.

Next self-hosted gate, using only `vitreum_1`:

1. implement/configure the stable **headless/no-display** Chrome launch path with explicit virtual screen, locale/timezone and rendering/WebGL policy; keep headful/Xvfb only as fallback;
2. add durable single-slot lease/crash reconciliation;
3. bootstrap `vitreum_1` through the deterministic Option-B flow and live-map any 2FA/challenge state actually encountered;
4. verify expected-account identity, save/stop, restore/start and session continuity across multiple independent cycles;
5. record UA/UA-CH, webdriver, virtual screen, Canvas/WebGL, timezone/locale, egress, switch latency, CPU/RAM, encrypted profile size and crash recovery;
6. hard-stop on login-required/checkpoint/restriction/route mismatch/unknown state; never rotate proxy or retry-loop a challenge;
7. only if tuned headless fails those measured gates, run the same continuity test with headful/Xvfb before escalating to managed Browser providers.

Self-hosted Chrome remains the preferred Browser contender while these gates are feasible. The existing managed fallback order is unchanged: Kernel first, finish Hyperbrowser same-profile continuity second, then Browserbase/Browserless only if self-hosted fails measured safety/continuity/economic requirements.
