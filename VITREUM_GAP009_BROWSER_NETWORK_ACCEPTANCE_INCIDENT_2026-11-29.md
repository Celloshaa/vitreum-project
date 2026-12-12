# Vitreum GAP-009 — Browser / Network Acceptance Incident and Egress Qualification

Date: 2026-11-29
Status: canonical evidence dossier for the current `vitreum_1` Browser qualification. This document records measured facts, not a guarantee that any browser/network topology prevents Instagram restrictions.

## 1. Why this dossier exists

The first live official-Zernio reconnect acceptance for `vitreum_1` reached the real Instagram login page but exposed two independent qualification problems that must be separated before further account testing:

1. the Developer Browser runtime had malformed display/window state on Linux no-display execution; and
2. the server/network path did not resemble an ordinary long-lived customer ISP route.

The purpose of this dossier is to preserve exact evidence so later work does not rediscover or misattribute the incident.

## 2. Live Instagram incident — measured facts

### Browser state before the retry

The real Instagram OAuth/login page was present inside the existing Developer Browser Work Session. Read-only classification showed username/password/submit controls and no 2FA/code field.

Historical measurements on the same Developer Browser family already showed malformed no-display geometry, including a `1x1` virtual screen in earlier inspection. During the live Instagram login request, Meta's `wd` cookie was observed as `168x1`. This is a Browser/runtime defect to fix, not evidence that modern Chrome Headless is inherently invalid.

The desired remediation target is a coherent, stable real Chrome desktop environment where the initial page, new tabs, popups and OAuth-created targets all inherit valid window/screen geometry, locale/timezone and rendering state automatically. Do not solve this by fingerprint randomization or stealth JavaScript.

### Login result

Exactly one owner-authorized uppercase-`S` password retry was submitted for `vitreum_1` after confirming the page was still the real login form. The network request reached:

`POST https://www.instagram.com/api/v1/web/accounts/login/ajax/`

Instagram returned HTTP `429` with a JSON response containing:

- `message: feedback_required`
- `spam: true`
- `feedback_title: Try Again Later`
- a message stating that Instagram limits how often certain actions can be performed
- `feedback_url: repute/report_problem/scraping/`

Therefore this response does **not** establish whether the password was correct or incorrect, and the flow did **not** reach 2FA. No retry loop or challenge-triggered proxy rotation is permitted.

The 429 response also expired browser/device-related cookies including `datr`, `ig_did`, `mid`, `wd` and `csrftoken`. Treat the account/browser path as throttled until a later controlled acceptance attempt, not as an ordinary bad-password result.

## 3. Current direct-server network baseline

Measured direct Linux server egress:

- provider / ASN: `AS218764 Cloud Software - FZCO`
- geography: Helsinki, Finland
- Cloudflare trace: `warp=off`

This is a hosting/datacenter route and must not be described as residential/mobile ISP egress.

## 4. Owner-provided VLESS route — exact measured result

The owner-provided VLESS route was tested in isolation with a temporary official Xray client. No Instagram traffic was generated.

Measured through the tunnel:

- Cloudflare trace: `warp=on`
- Cloudflare colo: `MCI`
- country: US
- public IPv4 observed repeatedly: `104.28.219.196`
- one independent diagnostic request observed neighboring `104.28.219.194`
- public IPv6 observed repeatedly: `2a09:bac1:76c0:460::2b6:4b`
- independent ASN/provider classification for the IPv4 addresses: `AS13335 Cloudflare, Inc.`
- geolocation: Kansas City, Missouri, US

Conclusion: this route is definitively **Cloudflare WARP egress**, not a residential/mobile ISP identity. It materially changes geography/provider relative to the direct Helsinki VPS, but it is still Cloudflare infrastructure and is not a dedicated static home/mobile line.

## 5. Browser acceptance requirements before the next Instagram request

The next Browser build/runtime must be rejected as not ready if any of the following recur:

- `screen.width` or `screen.height` effectively 1;
- `window.innerHeight`/`outerHeight` near zero;
- OAuth/new-window geometry such as `168x1`;
- popup/new target losing the canonical environment;
- unstable or incoherent timezone/locale relative to the intended route;
- unexpected browser-profile replacement;
- unknown/challenge/restriction state being handled by retries or model interpretation.

The target is a legitimate stable Chrome runtime, not anti-detect spoofing. CDP remains the deterministic control channel; the defect is runtime/window/target configuration.

## 6. Network acceptance requirements

The network route is part of customer execution state. For each account/profile, qualification must record:

- route identity and owner;
- public IPv4/IPv6;
- ASN/provider;
- country/region/timezone;
- whether the route is hosting, Cloudflare/VPN, ISP or residential/mobile;
- short-window and restart stability;
- DNS/IPv6 leak behavior where practical;
- fail-closed behavior if the intended route changes or becomes unavailable.

Do not rotate egress because Instagram returns a challenge/restriction. A route migration is a deliberate operator event.

## 7. Current comparison baseline

| Route | Measured public identity | Stable enough for short diagnostic window? | Ordinary residential/mobile ISP? | Current disposition |
| --- | --- | --- | --- | --- |
| Direct Linux server | AS218764 Cloud Software - FZCO, Helsinki | Yes in short window | No | cheapest control only |
| Owner VLESS | AS13335 Cloudflare WARP, Kansas City | short-window stable, but not dedicated | No | useful routing comparator; not residential identity |
| Psiphon direct | AS14061 DigitalOcean, Clifton NJ | yes across five samples | No | reject as primary account identity |
| Owner VLESS/WARP -> Psiphon | AS14061 DigitalOcean, San Francisco CA | yes across five samples | No | reject; WARP only changes Psiphon's upstream path, not final exit class |
| Mysterium residential | residential pool is a real product mode, but no live tunnel was authorized on this Runner | exact IP is not guaranteed/reserved | Potentially yes when a genuine residential node is selected; must verify every chosen exit | research/QA challenger only, not the stable baseline |
| Dedicated static ISP per account | public-market research only so far | designed to be persistent | ISP-class, not necessarily a literal home modem | strongest current production network candidate pending paid QA |

## 8. Psiphon empirical qualification — 2026-11-29

The official Psiphon Linux tunnel core was run temporarily from `/tmp`; no system installation and no Instagram traffic occurred. Public bootstrap metadata was read from public client/community tooling without executing third-party bootstrap code.

### 8.1 Direct Psiphon

A US Psiphon tunnel established successfully in roughly 5–8 seconds. Psiphon identified the direct client-side origin as ASN 218764 and selected a US server.

Final destination measurements through Psiphon's local SOCKS proxy:

- public IPv4: `209.97.154.245` in five consecutive samples;
- independent provider classification: `AS14061 DigitalOcean, LLC`;
- geography: Clifton, New Jersey, US;
- Cloudflare trace: `warp=off`;
- `api64.ipify.org` returned the same IPv4 in the observed samples; no separate IPv6 egress was observed.

Resource sample for the actual Psiphon child after connection/diagnostic traffic:

- RSS: about 43.6 MiB;
- PSS: about 42.2 MiB;
- short active-window CPU reading: about 3.1%.

Conclusion: Psiphon was lightweight and operationally usable, but this selected exit was ordinary **hosting/datacenter DigitalOcean**, not residential/mobile ISP egress.

### 8.2 Psiphon using the owner VLESS/WARP route as upstream

Psiphon core supports an upstream SOCKS proxy. A temporary chain was therefore tested as:

`Linux VPS -> owner VLESS/Xray -> Cloudflare WARP -> Psiphon -> diagnostic destination`

Before Psiphon was started, the Xray SOCKS endpoint independently returned `warp=on`, US/MCI. After Psiphon connected through that upstream, Psiphon itself reported the client region as US and client ASN as 13335, proving the Psiphon transport really traversed WARP.

Final destination measurements through the chained Psiphon SOCKS endpoint:

- public IPv4: `162.243.144.193` in five consecutive samples;
- provider: `AS14061 DigitalOcean, LLC`;
- geography: San Francisco, California, US;
- Cloudflare trace at the final destination: `warp=off`.

Short active resource sample:

- Xray/VLESS/WARP component: about 43.4 MiB PSS, about 0.9% CPU;
- Psiphon component: about 44.5 MiB PSS, about 4.6% CPU;
- combined tunnel-process PSS: about 88 MiB, excluding Chrome.

Conclusion: **putting Psiphon after WARP does not turn the route into residential/mobile Internet.** The final destination sees the Psiphon server exit. In this live sample that exit was again DigitalOcean. Reversing the order so WARP is the final tunnel would make the final destination see Cloudflare WARP instead. Neither composition provides a pinned residential identity.

Psiphon is therefore useful as a censorship/connectivity transport comparator, but it is not accepted as the production per-account identity route. Its server-selection model can also choose another exit after reconnect/failure, which conflicts with Vitreum's account-pinned route requirement.

Relevant public sources:
- https://github.com/Psiphon-Labs/psiphon-tunnel-core
- https://github.com/Psiphon-Labs/psiphon-tunnel-core/tree/master/psiphon/common/upstreamproxy
- https://psiphon.ca/en/faq.html

## 9. Mysterium qualification — 2026-11-29

### 9.1 What is real and useful

Mysterium now has an official Linux CLI (`mystvpn`) using WireGuard and explicitly exposes `residential` versus `hosting` exit types plus country/city selection. The official network/product material states that residential exits come from independent node operators rather than one central server farm.

The official standalone Linux CLI `mystvpn 0.3.2` was downloaded and executed from `/tmp` without installation. Local `status` completed in about 7 ms and peaked at about 10.6 MiB RSS. The binary itself was about 7.2 MiB. This is only CLI overhead, not a live WireGuard tunnel measurement.

### 9.2 Why a live residential tunnel was not opened on this Runner

A real connection requires all of the following:

- Mysterium user authentication through browser approval;
- an eligible/subscribed account for residential inventory;
- WireGuard tooling and network-management dependencies;
- privilege to create/manage WireGuard interfaces and routing rules.

On the current Developer Runner:

- `countries --ip-type residential` returned `authentication required`;
- `mystvpn connect` documentation explicitly requires authentication and WireGuard interface privileges;
- the Runner user is non-root with `NoNewPrivs=1`;
- `wg` / `wg-quick` and related required networking tools are not installed.

Changing the production host's network privilege/dependency stack or purchasing/authenticating a subscription solely for this diagnostic was intentionally not done.

### 9.3 Stability / same-IP limitation

Mysterium's 2026 Favorite IP feature is important but **not equivalent to a static or dedicated IP**. Official documentation states:

- a previously used residential/high-speed IP may be saved as a Favorite;
- Plus/Pro can save up to 10 Favorite IPs per device;
- the app attempts to reconnect to that exact saved IP;
- the IP remains a shared resource and is not reserved/exclusive;
- if the saved IP is unavailable, the product may connect to the closest available alternative;
- Mysterium currently does not offer a true static/dedicated IP in this product.

The current Linux CLI command surface does not expose a Favorite-IP/specific-IP pin operation; it exposes profile, country, city and `residential|hosting` selection. `refresh` reuses the WireGuard keypair, but the public CLI documentation does not guarantee the same exit IP.

This conflicts with Vitreum's fail-closed rule: an account must **pause** when its intended route disappears, not silently move to another IP. A future Mysterium adapter would therefore need an API/CLI capability that requests an exact saved node/IP and rejects fallback. That capability was not demonstrated in the current Linux CLI.

Community/GitHub reports also contain anecdotal disconnect/reconnect and node-availability complaints. These are not treated as universal truth, but they align with the structural fact that independent residential nodes can go offline. One historical GitHub feature request explicitly describes individual nodes as less stable than centralized commercial VPN endpoints and asks for same-node reconnect behavior.

Relevant public sources:
- https://github.com/mysteriumnetwork/mysteriumvpncli
- https://help.mysteriumvpn.com/en/articles/16844864-favorite-ips
- https://www.mysteriumvpn.com/blog/mysterium-vpn-favorite-ips
- https://github.com/mysteriumnetwork/mysterium-vpn-desktop/issues/221

### 9.4 Current Mysterium disposition

Mysterium remains a **valuable no-datacenter residential QA challenger**, because unlike WARP/Psiphon it can genuinely select residential exits. It is **not selected as the production baseline** because exact-IP availability and fail-closed same-route semantics are not guaranteed by the current product/CLI surface.

If it is tested later with an owner-approved subscription and an isolated privileged network namespace/VM, acceptance must require:

1. verify the chosen exit's ASN/type independently, not from Mysterium marketing alone;
2. bind one Vitreum test profile to one exact intended Mysterium exit where technically possible;
3. repeat disconnect/reconnect/reboot tests;
4. reject any silent fallback to a different exit;
5. measure live WireGuard resource usage and latency;
6. never use an Instagram challenge as a trigger to change nodes.

## 10. Safety rules for the current acceptance sequence

- Do not contact Instagram again until the Developer Browser geometry/target-lifecycle fix is deployed and the current 429 throttle has cleared.
- Do not use `vitreum_2` until the `vitreum_1` gate is complete.
- Do not retry-loop passwords, 2FA or challenge states.
- Do not rotate proxy/network identity in response to Instagram restriction signals.
- Keep credentials/session secrets out of AI/model context and repository logs beyond the separately owner-authorized QA fixture policy already documented in `HANDOFF_CURRENT.md`.
- One stable profile should map to one intended stable route for normal operation.

## 11. Current decision from this evidence

For the next clean `vitreum_1` acceptance attempt:

1. fix Developer Browser geometry/new-target inheritance first;
2. allow the existing Instagram throttle to clear before another login request;
3. do not expect Psiphon, WARP, or WARP+Psiphon to provide residential identity;
4. Mysterium is worth a later isolated residential-route experiment, but not as a fail-open production route;
5. the strongest production network baseline remains one account-pinned dedicated static ISP/static-residential route per customer, subject to paid QA and independent ASN/route verification.

All temporary Psiphon, Xray and Mysterium processes, local SOCKS listeners and `/tmp` diagnostic files used for this qualification were removed after measurement.
