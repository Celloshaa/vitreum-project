# Vitreum Proxy Provider Accounts and Route Decision — 2026-11-30

Status: **CURRENT operational authority for proxy-provider account state, observed dashboard pricing, preserved trial/credit state, and immediate route selection**

Scope: provider accounts, observed dashboard pricing, preserved trial/credit state, and future route procurement reference. Browser/runtime control is defined separately in `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md`.

## 1. Security and evidence boundary

- No provider password, token, proxy credential, API key, cookie, recovery value, or payment data belongs in this repository.
- Provider accounts were created/authenticated through the owner's persistent Chrome profile using Google SSO where available.
- Authenticated sessions for the provider dashboards have been verified and preserved.
- Prices below are dashboard/account observations from 2026-11-30/2026-12-01 and can change; re-read live checkout/stock before any purchase.

## 2. Vital Data

Account state:
- account exists and dashboard session persists;
- ISP dashboard opens authenticated;
- current ISP state: **0 IPs, 0 plans, $0 monthly subscription cost**;
- dashboard shows **Free trial available** with a separate **Claim your trial** action;
- the trial remains **unclaimed/inactive**.

Observed free-trial/product facts:
- 1 Dedicated Static ISP proxy;
- 45-minute trial;
- no card required;
- dedicated / never-shared;
- HTTP, HTTPS and SOCKS5;
- the 45-minute window has not started because the claim action has not been used.

Observed paid ISP shop:
- from **$1.40/IP/month**;
- dedicated static ISP IP;
- unlimited bandwidth;
- 30-day access;
- HTTP / HTTPS / SOCKS5;
- one-time or monthly billing.

Observed location prices in the authenticated shop on 2026-11-30:
- Ashburn, Virginia — $1.40/IP;
- New York — $1.40/IP;
- United Kingdom — $1.40/IP;
- Germany — $1.40/IP;
- France — $1.40/IP;
- Canada — $1.40/IP;
- Spain — $1.40/IP;
- Poland — $1.40/IP;
- Italy — $1.40/IP;
- Japan — $3.00/IP;
- Australia — $3.00/IP;
- Hong Kong — $3.00/IP.

2026-12-01 public re-check:
- Vital's official ISP page still lists dedicated, never-shared static ISP IPs from **$1.40/IP/month** with unlimited bandwidth and a 30-day term;
- checkout supports a one-time 30-day purchase or monthly renewal;
- the public pages checked do **not** explicitly promise that paid checkout can never trigger identity/account verification, so no-KYC must be confirmed at the live checkout before payment;
- the previously authenticated Vitreum account had no KYC gate during the 2026-11-30 inspection.

Current role:
- **monthly fallback/baseline** if Flame's cheaper US ISP inventory is not available;
- prefer a one-time 30-day purchase over the 45-minute trial for this qualification so route continuity is not constrained by a short timer.

## 3. FlameProxies

Canonical provider-specific authority:

`VITREUM_FLAMEPROXIES_PROVIDER_REFERENCE_2026-12-01.md`

Current live account state verified through the authenticated persistent Chrome profile on 2026-12-01:
- authenticated dashboard session is working;
- balance: **$0.00**;
- free trial is **active**, not unclaimed;
- active trial packages: **0.10 GB Residential + 0.10 GB Premium Residential**;
- unused trial bandwidth expires **2026-12-04 11:10:56 GMT**;
- purchased Residential/Premium bandwidth does not expire;
- official site states **no KYC** for standard purchases.

Current live ISP state:
- special **USA Monthly $0.99/IP/30 days** remains a real product but current stock is **0** and checkout is disabled;
- generic ISP catalog currently has **US Ashburn 1,430 in stock** and **US-ZAYO 859 in stock**;
- generic one-month ISP price is **$3.00/IP**;
- US Ashburn was selected read-only and the live order summary confirmed **1 IP / 1 month / $3.00 total**;
- no purchase or checkout was started.

Current role:
- free Premium Residential + Sticky is useful only for short neutral proxy-quality tests;
- do **not** use Rotating Residential/Premium for Instagram login/session work;
- for a stable account route, use dedicated Static ISP;
- immediate no-KYC Flame option: generic US Ashburn at **$3/month**;
- cheaper $0.99 special US SKU is preferred only when stock returns;
- Vital remains a lower-price alternative only if its live checkout still satisfies the no-KYC requirement.

## 4. Oxylabs

Account state:
- account exists and dashboard session persists;
- plan: Free;
- **$5 welcome budget** is present;
- spent: **$0 / $5**;
- no product instance has been created.

Verification gate:
- dashboard requires a short account-verification form within 72 hours;
- product/create controls were disabled while verification was pending;
- the verification/KYC flow was **not** started in this work.

Observed ISP pricing:
- **ISP Proxies (semi-dedicated/shared class): from $1.50/IP**, up to 10 IPs at the first displayed tier;
- **Dedicated ISP Proxies: from $3.30/IP**, up to 4 IPs at the first displayed tier;
- the earlier assumption that $1.50 bought a dedicated ISP route is therefore incorrect.

Welcome-credit rule observed in dashboard FAQ:
- registration welcome credits do not expire while the account remains on the Free tier;
- after upgrading, unused welcome credit remains for that billing cycle and expires on paid-plan renewal.

Current role:
- **not the first B1 choice** because product creation is verification-gated and the $1.50 tier is not the dedicated route we want;
- keep the $5 budget untouched unless the owner later chooses to complete verification and the product/target restrictions are acceptable.

## 5. Cloudflare — not an equivalent static-ISP procurement path

2026-12-01 official Cloudflare documentation check:
- Cloudflare dedicated egress IPs are available only as an add-on to **Zero Trust Enterprise** plans;
- Cloudflare provisions at least two dedicated egress IPs in different cities and requires account-team involvement;
- those addresses are Cloudflare egress/datacenter addresses, not a single dedicated static residential/ISP proxy route;
- Cloudflare leased Static IPs for CDN ingress are also an Enterprise add-on and solve inbound/reverse-proxy addressing, not this Browser customer-egress requirement.

Therefore Cloudflare is **not** a simpler substitute for the one-customer/one-static-ISP route Vitreum is qualifying here.

## 6. Current route decision

The immediate development/test route is already qualified and is not a provider purchase:

- route label: `owner_vless_test_route_1`;
- observed exit during qualification: `104.28.219.196`;
- observed location/network: United States / Missouri / Cloudflare AS13335;
- browser-local routing, persistent profile continuity and fail-closed behavior passed;
- exact route credentials remain outside Git/docs.

This route is used for the next `vitreum_1` read-only account-health check only if the recreated route still exits through exactly `104.28.219.196`.

Flame/Vital/Oxylabs remain procurement references for a later long-lived production/static-route decision. No purchase or KYC flow is required before the immediate `vitreum_1` read-only step.

Current execution authorities:

- `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md` — generic Chrome profile/proxy control;
- `VITREUM_WP1_ROUTE_QUALIFICATION_RUNBOOK_2026-11-30.md` — route qualification receipt and recreate-before-account gate;
- `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md` — account allocation.

## 7. Instagram account allocation dependency

Provider availability does not choose the Instagram QA identity. Current account authority is:

`INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`

The next Instagram step uses **`vitreum_1` only** after recreating `owner_vless_test_route_1` and confirming the browser exit is still exactly `104.28.219.196`. It is one login/read-only account-health check through that exact profile/route, then stop for owner decision.

No Instagram action is authorized by this provider document itself.

## 8. Related current authorities

- `HANDOFF_CURRENT.md`
- `VITREUM_FLAMEPROXIES_PROVIDER_REFERENCE_2026-12-01.md`
- `VITREUM_WP1_ROUTE_QUALIFICATION_RUNBOOK_2026-11-30.md`
- `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`
- `VITREUM_PRODUCT_GAP_REGISTER.md`

`VITREUM_GAP009_SHORTEST_PATH_ACCOUNT_SAFETY_QA_2026-11-30.md` is historical decision rationale only. Older proxy-provider research remains historical evidence; current live authenticated dashboard evidence wins for stock/account state.