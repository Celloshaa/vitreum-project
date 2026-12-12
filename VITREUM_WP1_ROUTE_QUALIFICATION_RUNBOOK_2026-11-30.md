# Vitreum WP1 Route Qualification Runbook

Status: **CURRENT**
Updated: 2026-12-05
Scope: generic persistent Chrome route qualification for Vitreum development/testing.

## 1. Purpose

WP1 proves that a selected Chrome profile is using the intended route and cannot silently fall back to the host route.

The procedure is independent of the browser runtime host. The runtime is controlled through the Vitreum Chrome-control contract in:

`VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md`

No Instagram write is part of WP1.

## 2. Binding model

Each live test binding is:

`profile_id + proxy route + normal persistent Chrome`

Vitreum control responsibilities:

- select the persistent profile;
- bind or clear the route;
- start/stop the runtime;
- verify the effective route before account work.

Chrome owns normal profile/session persistence.

Proxy/provider-specific transport details stay outside the controller. If required, a local adapter such as Xray exposes a normal proxy endpoint to Chrome.

## 3. Non-negotiable route rules

- route only the selected browser runtime, not the whole host;
- preserve the same persistent Chrome profile across route changes/restarts;
- never store route credentials in Git/docs/logs/chat;
- verify browser egress independently of host egress;
- fail closed if the proxy disappears;
- never silently accept a changed route/IP for an account step;
- do not rotate provider/country/IP automatically after a challenge or restriction.

## 4. Minimum neutral qualification checks

Before using a route for an account, record:

1. browser public IPv4;
2. browser exit ASN/network;
3. browser exit country/region;
4. host public route independently;
5. browser route differs from host route when proxying;
6. repeated browser exit observations are stable for the intended test window;
7. browser profile/session continuity across the route-bound runtime cycle;
8. browser-facing properties remain normal for the selected Chrome build;
9. stopping the proxy causes an explicit proxy failure, not host-route fallback.

Additional DNS/IPv6/WebRTC checks are required before treating a route as a production-quality long-lived customer route. They are not required to repeat before the immediate already-qualified QA step unless the route implementation changes.

## 5. Current qualified test route receipt

Route label: `flame_premium_us_sticky_30_qa`

Route class/configuration:

- FlameProxies **Premium Residential**;
- United States targeting;
- Sticky mode;
- Standard pool;
- verified session duration: **30 minutes**;
- HTTP(S) gateway through Vitreum's credential-aware loopback adapter;
- proxy credential/session material remains outside Git/docs/logs.

Provider-specific qualification finding:

- the originally generated `time-500` session initially worked but later returned repeated upstream HTTP 502;
- a fresh session identifier retaining `time-500` also reproduced HTTP 502 directly against neutral endpoints, independently of Vitreum;
- a fresh **time-30** session recovered immediately, returning neutral HTTPS 200 responses and then passing the complete dedicated-runtime qualification;
- use **30 minutes** for this short QA route. Do not silently rotate session/IP during an active account step.

Final neutral dedicated-runtime receipt:

- browser exit IPv4: `104.138.225.199`;
- public route evidence: United States / Charter Communications AS11426; final geo probe reported Midway, North Carolina;
- host direct IPv4 remained separately stable at `13.140.199.254`;
- two dedicated Vitreum Browser cycles returned the same browser exit;
- durable profile marker survived the cycles;
- `navigator.webdriver=false`, geometry plausible and stable fingerprint evidence passed;
- WebGL and WebGL2 were available under the normal Linux/Xvfb runtime;
- browser IPv6 did not expose the host route;
- bash.ws reported `DNS is not leaking.` using Charter resolver evidence;
- external-origin WebRTC produced no public host candidate after Chromium `disable_non_proxied_udp` was applied through the official profile preference plus command-line defense-in-depth;
- route shutdown produced no direct host fallback and the session stopped the browser fail-closed;
- browser JavaScript timezone remained `UTC` while the route geo reported `America/New_York`; Vitreum intentionally does **not** spoof timezone from IP. Any product timezone behavior must come from real customer/account context.

Verdict for current short-term development QA: **PASS**.

Safe runtime receipt: `/var/lib/developer/runtime/vitreum/premium-route-qa/receipt.json`.

This receipt qualifies the owner-authorized shared Premium Residential route for the current short P1-02.11 acceptance only. It does not claim a dedicated monthly Static ISP or long-lived production route.

### Historical VLESS QA receipt

The earlier `owner_vless_test_route_1` qualification remains historical evidence of the route-control pattern:

- observed exit `104.28.219.196` / US Missouri / Cloudflare AS13335;
- browser-local routing and persistent profile continuity passed;
- proxy shutdown failed closed with no direct fallback.

It is **not** the current route requirement and must not override the Premium receipt above.

## 6. Pre-account route gate

Immediately before real Instagram contact:

- use `vitreum_1` only;
- use the owner-authorized Premium Residential US Sticky route with a **30-minute** session;
- verify browser egress independently of host egress;
- if the currently qualified session is still active, its browser exit must remain `104.138.225.199`;
- if the session has expired/failed or a new session is required before account contact, stop and run the same neutral qualification first, explicitly recording the new exit before proceeding;
- once Instagram/account contact begins, never rotate to another IP/session in response to a challenge, restriction or route anomaly;
- route failure must remain fail-closed and must never fall back to host networking.

## 7. Exact next account step

After the pre-account gate passes:

1. use `vitreum_1` only;
2. start the existing P1-02.11 real-page live viewer with the same durable profile/runtime slot;
3. login once if required using the secure credential path, with credentials/OTP/challenge content entered only into the real Instagram page;
4. verify exact expected account identity;
5. hard-stop on challenge, checkpoint, `login_required`, `feedback_required`, recovery ambiguity, action restriction, wrong account, wrong route, or any unclear state;
6. do not Like, Follow, Comment, publish, message, or perform another write during this acceptance;
7. close/release the interactive viewer after authentication or stop and preserve the durable profile;
8. complete P1-02.11 only when its real-page viewer/login criteria are evidenced.

Do not automatically retry with `vitreum_2`, `vitreum_customer`, a new account, another provider, another IP after challenge/restriction, or another browser runtime.

## 8. Later production route qualification

A future long-lived production/customer route still requires a stronger receipt appropriate to its intended lifetime, including:

- dedicated/shared classification;
- expected term and renewal behavior;
- stable exit identity across multiple stop/start cycles;
- DNS conclusion;
- IPv6 conclusion;
- WebRTC conclusion;
- geography/timezone consistency;
- no host-route leakage;
- profile continuity;
- fail-closed behavior.

Provider selection and procurement are separate decisions from the Chrome controller itself.

## 9. Receipt security

Receipts may contain non-secret route metadata such as public exit IP, ASN, geography and PASS/FAIL results.

Never record:

- proxy username/password;
- VLESS UUID;
- upstream secret endpoint material;
- API keys;
- cookies/session tokens;
- Instagram passwords or recovery material.
