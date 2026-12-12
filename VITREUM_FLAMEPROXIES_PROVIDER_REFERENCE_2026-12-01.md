# Vitreum FlameProxies Provider Reference — 2026-12-01

Status: CURRENT provider-specific authority for FlameProxies during the Vitreum development/test phase.

Scope: live account state, product types, free-trial behavior, proxy/session controls, API surface, current ISP stock/pricing, and the exact recommended usage for Vitreum. This document contains no proxy password, API key, cookie, token, payment data, or generated proxy line.

## 1. Live account state

Verified through the authenticated persistent Chrome profile on 2026-12-01:

- account session is active;
- wallet balance: **$0.00**;
- free trial: **active**;
- active free packages:
  - **Residential — 0.10 GB**;
  - **Premium Residential — 0.10 GB**;
- unused free-trial bandwidth expires on **2026-12-04 11:10:56 GMT**;
- purchased Residential/Premium bandwidth does not expire;
- no Customer API key is currently active.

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

Official provider behavior:

- **Rotating**: new residential IP on each request;
- **Sticky**: same exit IP across requests for the chosen session, up to 24 hours.

For any login/account workflow:

- do not use Rotating;
- use Sticky only for short neutral/account-simulation tests where 24-hour continuity is enough;
- do not treat Sticky Residential/Premium as a substitute for a dedicated monthly static ISP route.

For a real long-lived Instagram account route, Static ISP remains the preferred class.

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

## 8. Recommended free-trial configuration for Vitreum

Use the free trial only for **neutral connectivity/quality testing**, not as the final Instagram account route.

Recommended configuration:

- Product: **Premium Residential**;
- Country: **United States**;
- City: **All**;
- Proxy Type: **Sticky**;
- Pool: **Standard**;
- UDP: **Disabled**;
- Protocol: **HTTP/S** for ordinary Browser/web testing;
- Session Duration: **1440 minutes (24 hours)**;
- Quantity: **1** logical session/route is enough for the current test.

Initial prepared state on 2026-12-01:
- one free Premium Residential proxy line was generated with the Standard configuration above;
- no traffic was sent through it at that time.

Live qualification update — 2026-12-02:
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

Why:

- Premium is the provider's stricter-target/social-platform residential product;
- Sticky is required for login/session continuity;
- Standard is the dashboard-recommended internal pool;
- city-wide targeting avoids unnecessarily shrinking the pool before evidence requires it;
- UDP is not required for ordinary Instagram web browsing;
- one route is enough for the single-account development/test phase.

Do not use Rotating for Instagram account login/session work.

## 9. Current Static ISP catalog — live 2026-12-01

### Special USA Monthly

Live dashboard:

- price: **$0.99/IP**;
- duration: **1 month / 30 days**;
- dedicated;
- never shared;
- static for full term;
- unlimited bandwidth;
- renewable monthly;
- current stock: **0**;
- checkout disabled while stock is zero.

Therefore the special $0.99 SKU cannot be purchased right now.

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

## 10. Procurement implication

If the goal is a stable US route immediately and no KYC:

1. Flame special USA Monthly at $0.99 is preferred **only when stock exists**.
2. Right now it has no stock.
3. Flame generic **US Ashburn at $3/month** is available now and is the immediate in-provider stable option.
4. Vital Data remains a cheaper alternative at about $1.40/month only if its live checkout still has no verification/KYC gate.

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

The route credentials live under `flame_trial_premium` in the same Fernet-encrypted QA bundle used for the Instagram test-account credentials. The adapter authenticates upstream and exposes `http://127.0.0.1:1807` to the normal Chrome controller. Chrome itself is not patched or provider-aware.

```text
Flame authenticated upstream
  -> Vitreum AuthenticatedHttpProxyAdapter
  -> http://127.0.0.1:1807
  -> ChromeController ProxyBinding
  -> persistent customer Chrome profile
```

The previously qualified `owner_vless_test_route_1` remains historical route-control evidence only. The current qualified short-test route is Flame **Premium Residential / US / Sticky / Performance / HTTP-S / 1440-minute** with observed exit `37.20.217.82`. It is not a dedicated production IP.

## 13. Vitreum decision

Current execution:

- use the generic Vitreum Chrome controller unchanged for profile/proxy lifecycle;
- use the Vitreum-owned authenticated-upstream adapter on `127.0.0.1:1807`;
- load route id `flame_trial_premium` from the existing encrypted QA bundle;
- current qualified route is Premium Residential **US / Sticky / Performance / HTTP-S / 1440 minutes**;
- Standard was rejected for this run only after measured provider `upstream_err`;
- Performance passed route separation, three-request Sticky continuity and fail-closed qualification;
- current observed proxy exit is `37.20.217.82`;
- the next real step is `vitreum_1` read-only account-health/session qualification;
- no purchase is required before that step;
- dedicated Static ISP remains the later long-lived production route decision.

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
