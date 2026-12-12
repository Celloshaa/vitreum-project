# Vitreum FlameProxies Provider Reference — 2026-12-01

Status: CURRENT provider-specific authority for FlameProxies during the Vitreum development/test phase.
Last live refresh: **2026-12-05**.

Scope: live account state, product types, free-trial behavior, proxy/session controls, API surface, current ISP stock/pricing, and the exact recommended usage for Vitreum. This document contains no proxy password, API key, cookie, token, payment data, or generated proxy line.

## 1. Live account state

Reverified through the authenticated persistent Chrome profile on 2026-12-04 after owner-completed Cloudflare verification:

- account session is active;
- wallet balance: **$0.00**;
- the original free-package records still appear **Active** in account history:
  - **Residential — 0.10 GB**, but detail page shows **0.00 GB remaining**;
  - **Premium Residential — 0.10 GB**, but detail page shows **0.00 GB remaining**;
- the authenticated `New Proxies` page does **not** offer a repeat/free-trial option to this existing account;
- public marketing still advertises 100 MB Residential + 100 MB Premium Residential for **new accounts**, but that is not a reusable entitlement for this account;
- purchased Residential/Premium bandwidth remains a separate paid product and does not expire under the current public policy;
- no Customer API key was observed as active during the prior account review.

Separate short-term QA route supplied by the owner on 2026-12-05:

- a new-account **Premium Residential** trial route is available independently of the exhausted original account above;
- current QA targeting: **United States / Sticky / Standard / HTTP(S) / quantity 1 / UDP disabled**;
- credential/session material remains outside Git/docs and is intentionally omitted here;
- this route is authorized for the current short P1-02.11 test only; it does not convert Premium Residential into a dedicated/static route.

The dashboard creates separate package/sub-user identities for Residential and Premium Residential. Their credentials stay in the provider/dashboard/runtime secret path and must never be copied into Git or documentation.

## 2. Product families

### Residential

Official/public and dashboard facts:

- real residential/home IP pool;
- large general-purpose pool;
- 180+ countries;
- country/city targeting; public product material also advertises ASN/network targeting for Residential;
- Rotating or Sticky sessions;
- Sticky can retain the same IP for **up to 24 hours**;
- HTTP/S and SOCKS5;
- UDP available through SOCKS5;
- unlimited concurrent sessions/threads for Residential;
- bandwidth is metered by GB;
- purchased GB does not expire;
- current small-quantity dashboard price: **$0.50/GB**;
- current public volume price reaches **$0.45/GB** at 1 TB+.

Primary fit: research, scraping, automation, and cases where a stable IP longer than 24 hours is not required.

### Premium Residential

Official/public and dashboard facts:

- separate, smaller residential pool from ordinary Residential;
- positioned by FlameProxies for strict targets and IP-reputation-sensitive sites;
- official examples include **social platforms**, checkout, travel and finance;
- same gateway/tooling model as Residential;
- country and city targeting;
- Rotating or Sticky;
- Sticky can retain one IP for **up to 24 hours**;
- HTTP/S and SOCKS5;
- bandwidth is metered by GB;
- free trial provides **0.10 GB**.

Primary fit: short-lived tests where Residential reputation quality matters more than lowest cost.

Important: Premium Residential is still a pool product, not a dedicated static IP. A Sticky session is stable only within the session window and is not equivalent to a month-long account identity route.

### Static Residential / ISP

Live dashboard facts:

- dedicated IP;
- never shared;
- static for the purchased term;
- unlimited bandwidth;
- renewable;
- 1-day, 7-day, 1-month and 3-month durations are available in the general catalog;
- HTTP/S and standard proxy authentication are supported by the provider family;
- special USA Monthly SKU is 30-day access;
- the special USA Monthly page currently shows UDP disabled.

This is the correct product class for long-lived logged-in account work because the IP does not rotate during the purchased term.

## 3. Residential/Premium generator controls

Live generator controls on the Premium Residential trial:

- Targeting mode: Country;
- Country default: Random;
- City default: All;
- Port Type default: HTTP/S;
- Proxy Type:
  - Rotating;
  - Sticky;
- Format default: IP:Port:User:Pass;
- Pool:
  - Standard;
  - Performance;
  - Ultra;
- dashboard explicitly says **Standard is recommended**;
- UDP:
  - Disabled;
  - UDP;
- Quantity: 1–1000 generated lines; default UI value is 50.

The same provider product family exposes equivalent generator concepts for Residential.

## 4. Product vs Pool — do not confuse them

Two different concepts exist:

1. **Product**
   - Residential
   - Premium Residential

2. **Internal pool**
   - Standard
   - Performance
   - Ultra

Premium Residential is not the same thing as choosing the internal `Premium` pool — there is no such internal pool name. Premium Residential is a separate product/package, and that product still exposes Standard/Performance/Ultra routing pools.

Verified semantics:

- dashboard recommends Standard;
- official public material describes the three pools as alternatives to test against the target;
- official public material explicitly describes **Performance** as balanced speed and reach;
- no authoritative current definition was found that justifies assigning a stronger specific claim to Ultra.

Therefore Vitreum should start with **Standard** and change pools only from measured evidence.

## 5. Rotating vs Sticky

Current official material is internally inconsistent on maximum Sticky duration:

- the current Support FAQ describes Residential sticky sessions in a **1–30 minute** range;
- Premium Residential marketing separately describes longer sticky continuity, including language up to 24 hours.

Live Vitreum evidence therefore controls the current QA setting:

- the owner-generated `time-500` configuration initially worked but later returned repeated upstream HTTP 502;
- changing only the session identifier while retaining `time-500` still reproduced HTTP 502 on neutral direct-upstream requests;
- a fresh **30-minute** Sticky session recovered immediately and passed the earlier neutral HTTPS + dedicated-browser qualification;
- on 2026-12-05 a later owner-supplied Premium/US `time-600` line was isolated carefully: the exact supplied sticky session was dead/stale (plain HTTP 410 and HTTPS failure), but the same account/package/password with a fresh session ID succeeded both at `time-30` and at `time-600`;
- a fresh `time-600` session then held the same US exit across repeated direct requests, the real Vitreum adapter, and two production-topology browser cycles. This proves the current gateway/account accepts the `time-600` duration even though the public Support FAQ still says Residential Sticky is 1–30 minutes and other current product pages advertise Sticky up to 24 hours;
- current short-term Vitreum setting is therefore the **fresh, neutrally qualified Sticky `time-600` session**, not the dead owner-supplied session identifier;
- do not rotate sessions/IPs silently during an Instagram account step. If the session expires or fails before account contact, neutrally qualify a new session first; if failure/challenge occurs during account contact, stop rather than switching IP.

Sticky remains a shared residential-pool route, not a dedicated monthly IP. For long-lived stable account operation, dedicated Static ISP remains the preferred route class.

## 6. Protocols and gateway

Official public documentation:

- Residential/Premium HTTP/S gateway: `proxy.flameproxies.com:8989`;
- SOCKS5 gateway uses port **1080**;
- UDP is available over SOCKS5;
- Residential and Premium use the same gateway family, with package/pool/session/targeting encoded in provider authentication configuration;
- Static ISP is delivered as a fixed endpoint with IP/port/authentication.

Do not store real generated usernames/passwords in this repository.

## 7. Targeting

Current supported targeting relevant to Vitreum:

- Residential:
  - country;
  - city;
  - public material also advertises ASN/network targeting;
- Premium Residential:
  - country;
  - city;
- Static ISP:
  - fixed purchased location/network.

For the current US test path:

- Country: **United States**;
- for free Residential/Premium qualification, use **City = All** unless a specific known account geography must be preserved;
- do not rotate country/city after an Instagram challenge or restriction.

## 8. Current Premium Residential short-test configuration for Vitreum

The owner explicitly authorized a Premium Residential trial route for the current short P1-02.11 real-login acceptance. It is **not** the long-lived production route decision.

Current verified configuration:

- Product: **Premium Residential**;
- Country: **United States**;
- City: **All**;
- Proxy Type: **Sticky**;
- Pool: **Standard**;
- UDP: **Disabled**;
- Protocol: **HTTP/S**;
- Session Duration: **`time-600` on the currently qualified fresh session**;
- Quantity: **1** logical session/route.

Operational interpretation: the generated proxy line is `host:port:username:password`. Residential/Premium uses `proxy.flameproxies.com:8989` for HTTP/S; package, geo, sticky-session identity and duration are encoded in the username. In the current generator semantics, `time-30` corresponds to the 30-minute setting; therefore `time-600` is treated as a 600-minute sticky request when the gateway accepts it. Do not rely on that duration merely from marketing copy: qualify the exact generated session before use because Flame's current public duration statements are inconsistent.

Historical prepared state — 2026-12-01:
- one free Premium Residential proxy line was generated with the Standard configuration above;
- no traffic was sent through it at that time.

Historical qualification update — 2026-12-02:
- the initial **Standard** pool route authenticated successfully but repeated HTTPS CONNECT attempts were recorded by Flame Request Analytics as `upstream_err`; Standard was therefore rejected for this test;
- one **Performance** pool route was generated with the same United States / City All / Sticky / HTTP-S / 1440-minute / quantity-1 settings;
- the current route id `flame_trial_premium` is stored inside the encrypted **route-only proxy bundle** `poc/instagram_connection/test_credentials/instagram_test_accounts.enc`; QA account usernames/passwords are not stored in that file;
- Vitreum's own local adapter is implemented at `src/goose_video_studio/vitreum_browser/proxy_adapter.py` and launcher `poc/instagram_connection/flame_route_runtime.py`;
- the local endpoint is `http://127.0.0.1:1807`;
- direct host egress during qualification was `13.140.199.254`;
- three consecutive neutral HTTPS requests through the adapter used the same proxy exit `37.20.217.82`;
- direct host egress remained unchanged after proxied traffic;
- stopping the adapter caused proxy traffic to fail closed rather than fall back to the host route.
- the package still shows **0.10 GB remaining**;
- no purchase, balance top-up, or checkout occurred.

Current qualification update — 2026-12-05:
- the owner-supplied Premium route was re-tested on the current dedicated Vitreum Browser path;
- the earlier `time-500` setting had returned repeated upstream HTTP 502 independently of Vitreum;
- the later owner-supplied `time-600` line used a stale/dead sticky session identifier: exact-line plain HTTP returned 410 and HTTPS failed; shortening that same session to `time-30` still returned 502;
- keeping the same authorized account/package/password but generating a fresh session identifier restored service immediately: fresh `time-30` returned HTTPS 200, and fresh `time-600` also returned HTTPS 200;
- the currently retained fresh `time-600` session passed three consecutive direct HTTPS requests with one stable exit, Cloudflare country `US`, and then passed the real Vitreum adapter with the same exit distinct from host egress;
- current recoverable source: `private/credentials/flame_trial_premium.json`;
- current encrypted route-only runtime bundle: `poc/instagram_connection/test_credentials/instagram_test_accounts.enc`, route id `flame_trial_premium`;
- both sources are synchronized to the same qualified fresh `time-600` route credential; the bundle key is registered separately as `instagram.test_bundle_key` and is not stored in docs;
- current fully qualified browser exit: `140.177.186.50` (US); host direct egress remains separate;
- production-topology browser acceptance ran two route-bound cycles with `proxy_enabled=true`, the same browser-visible exit `140.177.186.50`, successful `example.com` load, durable profile marker continuity, route teardown after each cycle, zero Chrome residue, and closed temporary route port;
- the route remains a sticky shared-pool session, not a dedicated static IP. Re-check the live exit immediately before any Instagram account contact and never rotate during a challenge/restriction/account step.

Why:

- Premium is the provider's stricter-target/social-platform residential product;
- Sticky is required for login/session continuity;
- Standard is the dashboard-recommended internal pool;
- city-wide targeting avoids unnecessarily shrinking the pool before evidence requires it;
- UDP is not required for ordinary Instagram web browsing;
- one route is enough for the single-account development/test phase.

Do not use Rotating for Instagram account login/session work.

## 9. Current Static ISP catalog — live rechecked 2026-12-04

### Special USA Monthly

Live dashboard:

- price: **$0.99/IP**;
- duration: **1 month / 30 days**;
- dedicated;
- never shared;
- static for full term;
- unlimited bandwidth;
- renewable monthly;
- current stock: **8**;
- `Continue Checkout` is enabled; no checkout or purchase was started.

Therefore the special $0.99 SKU is currently available for purchase, subject to explicit owner authorization before checkout.

### Generic ISP catalog

Current live stock includes:

- **US Ashburn — 1,430 in stock**;
- **US-ZAYO — 859 in stock**;
- **VERIZON ISP — 3,008 in stock**;
- France — 178;
- Germany — 53;
- United Kingdom — 129;
- Netherlands — 190;
- and additional listed locations.

Live one-month generic ISP price:

- **$3.00/IP/month**.

US Ashburn was selected read-only and the live order summary confirmed:

- quantity: 1;
- duration: 1 month;
- price per IP: **$3.00**;
- total: **$3.00**.

No checkout or payment was started.

## 10. Long-term procurement implication

No proxy purchase is required before the current owner-authorized short P1-02.11 acceptance.

If/when the project moves from this short shared-residential test route to a long-lived stable account route:

1. Flame special **USA Monthly at $0.99/IP/month** remains the preferred in-provider dedicated Static ISP option while stock remains available;
2. the last authenticated stock evidence showed **8 IPs**;
3. purchase must still require explicit owner authorization at that future point;
4. after purchase, qualify the actual assigned exit plus browser-local/host-separate/fail-closed behavior before making it the long-lived account route;
5. Flame generic US ISP remains a higher-cost fallback; Vital Data remains an external alternative only if its live checkout still satisfies the no-KYC requirement.

The owner's no-KYC requirement means current live checkout evidence is more important than headline price.

## 11. Customer API

Live dashboard API documentation:

Authentication:

- Bearer token or `x-api-key`;
- no active API key currently exists on this account.

General customer API limit:

- **120 requests/minute per customer key**.

API-supported product slugs:

- `residential`;
- `premium_residential`.

Available API capabilities include:

- list package catalog;
- read wallet balance;
- list owned packages;
- read package usage;
- read order history;
- create wallet-funded orders;
- add/remove unused GB;
- generate Residential/Premium proxy lines.

Proxy generation through the API does not itself debit wallet balance.

### ISP API

Separate endpoint family:

- `/api/customer/isp-aio`.

Behavior:

- GET: live ISP catalog, stock and selling prices;
- POST: purchase, renew, or reconcile;
- purchase/renew supports idempotency keys;
- pending confirmation may return HTTP 202 with an `operation_id`;
- ISP API limits shown in dashboard:
  - 60 reads/minute;
  - 10 writes/minute.

No API purchase was attempted.

## 12. Vitreum integration role

FlameProxies is a route provider reference; it is not part of the Vitreum Chrome controller.

Vitreum browser control is defined in `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md` and accepts a Chrome-native proxy endpoint or a local adapter endpoint without provider-specific code.

For authenticated upstreams such as the generated Flame Residential/Premium line, Vitreum now uses its own small adapter:

`src/goose_video_studio/vitreum_browser/proxy_adapter.py`

Runtime launcher:

`poc/instagram_connection/flame_route_runtime.py`

The recoverable provider-route credential is `private/credentials/flame_trial_premium.json`. The transitional Fernet-encrypted **route-only** bundle `poc/instagram_connection/test_credentials/instagram_test_accounts.enc` stores that route under id `flame_trial_premium`; it does not store the three QA Instagram account passwords. The adapter authenticates upstream and exposes `http://127.0.0.1:1807` to the normal Chrome controller. Chrome itself is not patched or provider-aware.

```text
Flame authenticated upstream
  -> Vitreum AuthenticatedHttpProxyAdapter
  -> http://127.0.0.1:1807
  -> ChromeController ProxyBinding
  -> persistent customer Chrome profile
```

The previously qualified `owner_vless_test_route_1` and the 2026-12-02 Performance/1440-minute Premium route remain **historical** route-control evidence only. The current qualified short-test route is Flame **Premium Residential / US / Sticky / Standard / HTTP-S / 30-minute**, with last fully qualified exit `104.138.225.199`. It is not a dedicated production IP.

## 13. Vitreum decision

Current execution:

- use the generic Vitreum Chrome controller unchanged for profile/proxy lifecycle;
- use the Vitreum-owned authenticated-upstream adapter on `127.0.0.1:1807`;
- load route id `flame_trial_premium` from the synchronized canonical JSON/encrypted bundle; do not rebuild the credential from chat text;
- current short-test route is Premium Residential **US / Sticky / Standard / HTTP-S / 30 minutes**;
- last fully qualified proxy exit is `104.138.225.199`; verify the live exit immediately before Instagram because the 30-minute session can expire;
- if the session expired and a new exit is assigned, neutrally qualify it before account contact; never rotate after challenge/restriction or during an active account step;
- the next real step is P1-02.11 `vitreum_1` real-page login/viewer acceptance;
- no purchase is required before that short acceptance;
- dedicated Static ISP remains the later long-lived production/stable-account route decision.

Provider selection and browser runtime packaging remain separate decisions.

## 14. Sources checked

Authenticated FlameProxies dashboard on 2026-12-01:

- Dashboard;
- Proxy Generator;
- Premium Residential package generator;
- Customer API docs;
- New Proxies catalog;
- ISP all-locations pricing;
- USA Monthly ISP pricing.

2026-12-04 authenticated refresh:

- existing Residential and Premium Residential free packages each show **0.00 GB remaining**;
- existing account receives no repeat trial offer in `New Proxies`;
- USA Monthly Static ISP remains **$0.99/IP for 1 month**, unlimited bandwidth, dedicated/never shared/static for the term, with **8 IPs in stock**;
- no checkout or purchase was started.

Official public pages checked on 2026-12-01:

- https://www.flameproxies.com/
- https://www.flameproxies.com/pricing
- https://www.flameproxies.com/proxies/residential
- https://www.flameproxies.com/proxies/premium-residential
- https://www.flameproxies.com/support

2026-12-02 official public refresh:

- Premium Residential still advertises a separate cleaner pool for strict targets including social platforms;
- rotating and Sticky remain supported, with Sticky holding one exit for up to 24 hours;
- HTTP/S and SOCKS5 remain supported;
- the integration page still documents the Residential/Premium gateway and authenticated username/package model;
- Static Residential/ISP remains the dedicated fixed-IP product class.

No authenticated dashboard mutation, purchase, traffic use, or credential extraction was performed during this refresh.

Repository authority rule: when live dashboard evidence and older/public marketing material differ, use the latest authenticated dashboard evidence for current stock/account state.
