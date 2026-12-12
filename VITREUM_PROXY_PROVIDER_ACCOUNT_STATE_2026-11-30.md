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

Current live account state reverified through the authenticated persistent Chrome profile on 2026-12-04 after owner-completed Cloudflare verification:
- authenticated dashboard session is working;
- balance: **$0.00**;
- the original free-package records still appear **Active** in purchase history, but both are exhausted:
  - **Residential — 0.10 GB package / 0.00 GB remaining**;
  - **Premium Residential — 0.10 GB package / 0.00 GB remaining**;
- the authenticated `New Proxies` page does **not** offer a repeat/free-trial option to this existing account;
- public marketing still advertises 100 MB Residential + 100 MB Premium Residential for new accounts only;
- official site still states **no KYC** for standard purchases.

Current live ISP state reverified on 2026-12-04:
- special **USA Monthly $0.99/IP/30 days** is available with **8 IPs in stock**;
- it is dedicated, never shared, static for the full term, renewable monthly and unlimited-bandwidth;
- `Continue Checkout` is enabled;
- no purchase or checkout was started;
- the generic ISP catalog remains a higher-cost fallback if the $0.99 stock disappears.

Current role:
- the original account's free Residential/Premium packages remain exhausted at **0.00 GB**, but the owner separately supplied a new-account Premium Residential trial route for the current short P1-02.11 test;
- current short-term route class: **Premium Residential / United States / Sticky / Standard**, with **30-minute** sticky sessions verified live;
- the earlier `time-500` setting is rejected for this test after repeated provider-side HTTP 502 reproduced independently of Vitreum; fresh `time-30` recovered immediately and passed full neutral qualification;
- do **not** use Rotating Residential/Premium for Instagram login/session work, and do not silently switch session/IP during an account step;
- dedicated Static ISP remains the owner-confirmed **long-term stable-account route direction**; the preferred current Flame purchase option remains USA Monthly at $0.99/month if/when the owner chooses to move beyond the short trial test;
- Vital remains an external fallback only if its live checkout still satisfies the no-KYC requirement.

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

For the **current short P1-02.11 development/acceptance test**, the owner explicitly authorized the supplied FlameProxies Premium Residential route rather than purchasing Static ISP now.

Current short-term route:
- provider/product: FlameProxies **Premium Residential**;
- target/mode/pool: **United States / Sticky / Standard**;
- verified sticky duration: **30 minutes**;
- current qualified exit: `104.138.225.199` — United States / Charter Communications AS11426;
- host direct IPv4 during qualification: `13.140.199.254`, separately stable;
- route class: shared residential pool, **not dedicated/static**;
- full neutral dedicated-runtime qualification passed DNS/WebRTC/IPv6 leak checks, profile/fingerprint continuity, WebGL/WebGL2 and fail-closed no-direct-fallback behavior.

Provider-specific finding: `time-500` became unusable and fresh `time-500` sessions reproduced upstream HTTP 502; `time-30` recovered immediately. Use 30 minutes for this test. Never rotate to another exit automatically after challenge/restriction or during an active account step.

Long-term decision remains unchanged: a provider-backed dedicated Static ISP is the preferred stable-account route class after the short test proves the product path. `owner_vless_test_route_1` remains historical QA evidence only.

Current execution authorities:

- `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md` — generic Chrome profile/proxy control;
- `VITREUM_WP1_ROUTE_QUALIFICATION_RUNBOOK_2026-11-30.md` — current neutral qualification receipt plus historical route receipts;
- `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md` — account allocation.

## 7. Instagram account allocation dependency

Provider availability does not choose the Instagram QA identity. Current account authority is:

`INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`

The next Instagram step uses **`vitreum_1` only**. Immediately before account contact, confirm the current Premium time-30 browser exit is still the qualified session exit and host routing remains separate. If the session expired or the exit changed before contact, stop and neutrally qualify the new session first; once account contact begins, never switch IP in response to a challenge/restriction. Then resume the existing P1-02.11 login/live-view acceptance and hard-stop on any challenge, restriction or identity ambiguity.

No Instagram action is authorized by this provider document itself.

## 8. Related current authorities

- `HANDOFF_CURRENT.md`
- `VITREUM_FLAMEPROXIES_PROVIDER_REFERENCE_2026-12-01.md`
- `VITREUM_WP1_ROUTE_QUALIFICATION_RUNBOOK_2026-11-30.md`
- `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`
- `VITREUM_PRODUCT_GAP_REGISTER.md`

`VITREUM_GAP009_SHORTEST_PATH_ACCOUNT_SAFETY_QA_2026-11-30.md` is historical decision rationale only. Older proxy-provider research remains historical evidence; current live authenticated dashboard evidence wins for stock/account state.