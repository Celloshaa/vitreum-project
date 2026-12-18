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
- The login surface must open directly on Instagram's real username/password login page. It must not show the mobile landing page, an “Open Instagram” entry step, or an intermediate browser screen.
- Instagram must fill the surface cleanly at its natural responsive height and width. If the parent page needs more room, the parent page scrolls; Instagram content must not be clipped or covered.
- Vitreum attribution and status content (including “Secured by Vitreum”) must be appended after the Instagram page, never overlaid on or visually conflicting with Instagram content or its footer.
- Interaction must feel like using Instagram directly:
  - taps/clicks navigate and activate real controls, links, fields, and dialogs;
  - page and nested scrolling work naturally;
  - fields accept typing, password masking/reveal/remask works, and the mobile keyboard opens only for editable targets;
  - text selection and copy work wherever normal browser behavior allows;
  - taps on non-editable areas produce no stray keyboard or bogus tap effect.
- After successful Instagram login, Vitreum detects the authenticated session, closes the projection gently using the subtle top progress line, checkpoints the encrypted profile, and shows **Advanced Coaching is on** with the connected account. Inner Instagram pages must not remain visible.
- Escape may cancel an active projection. The login surface must not add an Instagram top bar or conflicting Close control.
- One Vitreum Browser and one live projection exist per customer across all of that customer's open pages. Opening a second page attaches to the same projection; it must never launch another browser, stop the projection, or show an “active in another tab” or similar error. Control moves naturally to the page the customer is using without restarting the browser or losing website state.
- While any page is attached the shared browser stays available. After the last page closes, the browser stays available for a short offline grace period (5 minutes by default) so a quick tab close/reopen or refresh resumes the same login without a relaunch. After the grace period, or when the page cancels, activation completes, the account is wrong or the session/account changes, the projection closes and the profile is checkpointed. Grace expiry must be silent: a returning customer sees the normal loading state, never “Off” or a technical closure message.

## 3. DOM projection requirements

- The login surface is a live DOM projection of the real Instagram page in the customer's dedicated Vitreum Browser profile.
- Use FloeBrowser's native DOM projection capabilities first; keep Vitreum's adapters thin and add only minimal, justified patches for proven missing capabilities.
- Raster presentation (screenshots, video, screencast, canvas remote desktop, VNC-style surface) is not an acceptable implementation or fallback.
- Source viewport dimensions follow the customer's device through FloeBrowser's genuine responsive viewport sizing, while the source browser stays on its native desktop Chrome identity and capabilities: do not enable mobile device metrics, touch capability emulation, or mobile/Android fingerprints. The website's own responsive CSS owns the final layout. Customer touch gestures are forwarded to the source without advertising touch capability. Do not add fingerprint spoofing, stealth, anti-detect behavior, CAPTCHA bypass, or zero-ban claims.
- Projection must preserve normal page behavior: styles, media, navigation, form controls, frames, dialogs, popups, and inner pages.
- Credentials are entered only in the projected Instagram page. Vitreum never intercepts, replaces, shadows, or stores customer passwords; credentials and session secrets never appear in logs, screenshots, client errors, or public artifacts.

## 4. Startup, loading, and readiness

- The customer sees one generic loading indicator (a centered spinner or horizontal indicator) from the moment they start activation until the actual Instagram page is ready.
- The indicator covers the entire lifecycle: Vitreum Browser runtime launch, profile preparation, source target creation, projection attachment, viewer connection, Instagram navigation, initial complete DOM render/frame, and viewport/input readiness.
- Never expose a blank white screen and never display a partially initialized projection. Never tell the customer that a browser is launching or describe internal infrastructure.
- Remove the loading indicator only after an actual host/viewer readiness signal confirms the page is ready. Do not use a fixed timer as readiness.
- If startup fails, show a clear generic error/retry state instead of a blank or endless loading screen.
- During automatic close after authentication, show the subtle top progress indicator and do not flash Instagram inner pages.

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
- Live acceptance must cover: activation loading state through readiness, multiple pages sharing one projection and seamless control handoff without errors or relaunch, offline grace retention and silent expiry/restart, direct username/password login page after disconnect/reconnect, clean full-height Instagram with appended non-overlapping Vitreum footer, clicks/taps/scroll/typing/password masking/text selection, inner pages as the flow progresses, automatic close/success/checkpoint, reopening in the authenticated state, deactivation preserving the profile and official connection, fresh login on reconnect, and recovery from start/stop/status/disconnect failures.
- Test both mobile and desktop viewports and capture UI evidence with screenshots where safe (no credential exposure).
- Use the designated test Instagram account only within real Instagram pages. Do not perform Instagram write actions. If a visible security challenge appears, it may be handled only as a normal user interaction where feasible; never add a CAPTCHA bypass or stealth mechanism. Stop and report if a restriction blocks testing.
- Never expose test credentials in chat, logs, screenshots, client output, or committed files.
- A release is not complete until the exact deployed artifact SHA has hosted CI evidence and live Development acceptance evidence proving these rules.
