# Vitreum WP1 Route Qualification Runbook

Status: **CURRENT**
Updated: 2026-12-01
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

Route label: `owner_vless_test_route_1`

Adapter during qualification:

- temporary Xray;
- local HTTP proxy on loopback;
- owner-supplied VLESS/WebSocket/TLS upstream;
- upstream credentials/config remain outside Git.

Observed route:

- exit IPv4: `104.28.219.196`;
- country/region: United States / Missouri;
- ASN/network: Cloudflare AS13335;
- five repeated neutral requests returned the same exit during the initial tunnel check;
- the managed persistent Chrome returned the same exit when routed through the adapter;
- host networking remained on its separate direct route;
- authenticated browser profile state survived proxied and direct restarts;
- proxy shutdown produced `ERR_PROXY_CONNECTION_FAILED` and did not fall back direct.

Verdict for current development QA: **PASS**.

This receipt proves test-route plumbing and continuity for the next read-only account check. It does not claim a dedicated monthly Static ISP or long-term production route.

## 6. Recreate-before-account rule

Because the current test route is not a purchased dedicated static route, the next chat must recreate it and re-check the exit before Instagram.

Required pre-account gate:

- browser exit must equal `104.28.219.196`;
- host route must remain direct and separate;
- browser must be using the intended persistent `vitreum_1` profile;
- if the route IP differs, stop before Instagram and report the change.

No silent IP substitution is allowed for this first check.

## 7. Exact next account step

After the recreate-before-account gate passes:

1. use `vitreum_1` only;
2. login once if required using the secure credential path;
3. verify exact account identity;
4. perform read-only account-health/restriction inspection;
5. do not Like, Follow, Comment, publish, message, or perform another write;
6. hard-stop on challenge, checkpoint, `login_required`, `feedback_required`, recovery ambiguity, action restriction, wrong account, wrong route, or any unclear state;
7. report evidence and stop for owner decision.

Do not automatically retry with `vitreum_2`, `vitreum_customer`, a new account, another IP, or another browser runtime.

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
