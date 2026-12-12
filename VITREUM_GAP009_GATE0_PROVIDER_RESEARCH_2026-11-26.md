# Vitreum GAP-009 — Gate 0 Provider / Cost / Runtime Research

Date: 2026-11-26
Status: Historical public-document research snapshot plus the local no-Instagram Chrome benchmark. Managed-provider live trials were later executed; current outcomes are in `VITREUM_GAP009_GATE0_LIVE_PROVIDER_TRIALS_2026-11-26.md`.
Scope at the time of this snapshot: shared Cloud Android official Instagram app (2 x up to 5 accounts) vs persistent Browser per account. Current Android scope is A1 (up to 10 persistent account-isolated Cloud Android identities with 1–2 active runtimes) vs A2 (VMOS V08 2x5 cost reference), compared against persistent Browser per account.
**Supersession:** The initial provider ranking and next-step instructions in §§1, 7–10 are historical. Use `VITREUM_GAP009_COST_PROVIDER_FILTER_2026-11-26.md` for current economics/shortlists and `VITREUM_GAP009_GATE0_LIVE_PROVIDER_TRIALS_2026-11-26.md` for live provider outcomes.

## 1. Executive outcome

### Android first trial candidate: VMOS Cloud
Why:
- lowest transparent fixed-device price among the reviewed backend-controllable Android providers;
- one free new-user trial device;
- server OpenAPI 3.1, HMAC auth, cloud-phone lifecycle, ADB, screenshots, touch, app/task control and proxy APIs;
- H5 SDK provides browser-embedded remote cloud-phone UI/input suitable for one-time customer login/2FA;
- timed-device power-off API keeps the environment by default;
- PAYG and fixed plans make it possible to choose based on measured daily runtime.

### Android second trial candidate: DuoPlus
Why:
- very low published device/startup pricing;
- one-month cloud-phone trial plus startup minutes;
- OpenAPI, direct ADB/shell, UI-tree/screenshot/tap/text/swipe automation, proxy API and power controls;
- billing for temporary startup begins after startup completes and stops at shutdown.
Caveat: public pricing semantics are not clean enough to freeze two-device recurring TCO without trial/checkout.

### Android A/B laboratory / third production-cost candidate: MoreLogin
Why:
- remote Open API for both Cloud Phone and Cloud Browser;
- 100 free cloud-phone minutes;
- deterministic remote browser and Android orchestration in one vendor/control plane.
Caveat: fixed Android cost is materially higher than VMOS; PAYG may still be competitive for short daily batches.

### Browser first trial candidate: GoLogin Cloud Browser API
Why:
- true cloud Chrome runtime, not a local launcher;
- Playwright/Puppeteer over CDP;
- persistent cookies/session/fingerprint profile;
- Live View/manual takeover for one-time login/2FA;
- very low published runtime pricing;
- vendor documentation says the same profile returns with the same device and IP between runs.
Caveat: GoLogin's general anti-detect plan page and Cloud Browser API page expose different API-entitlement/package models. Trial must verify exactly which subscription is required for 10 persistent profiles + Cloud Browser API.

### Browser second candidate: MoreLogin Cloud Browser
Why:
- true remote Open API; no desktop client required;
- start/stop cloud runtime, poll RUNNING, obtain CDP URL plus browser-based access URL;
- same profile/proxy resources as MoreLogin Android.
Caveat: cloud-browser billing is 0.6 credits/min but public documentation does not expose a sufficiently clear current USD-per-credit conversion, so production TCO cannot be frozen from public docs alone.

### Browser third / hybrid candidate: Multilogin
Why:
- mature persistent browser profiles, API, Playwright/Puppeteer/Selenium, cloud profile storage;
- Pro 10 currently $11/month and includes API.
Major fit limitation:
- current official docs say browser-profile launch still requires the Multilogin desktop app or legacy agent/launcher on a machine. It is therefore not equivalent to GoLogin/MoreLogin true managed cloud browser runtime. It is a vendor-managed profile layer plus our server runtime.

## 2. Android provider evidence

### VMOS Cloud
Current official public facts:
- new user gets one free trial device;
- fixed 30-day standard devices: V08 $4.99, V06 $6.99, V04 $8.99, V03 $10.99;
- official pages currently disagree between $0.005/min and $0.006/min for timed/PAYG; daily cap shown as $1/device;
- timed environment retention: free for 7 days after power-off, then $0.20/week/device in the current MagicBox help page;
- timingPadOff keeps environment by default (`isBackUp=1`); power logs include startup request/completion and shutdown request/completion timestamps;
- OpenAPI exposes cloud-phone purchase/list/status, ADB, async commands, screenshot, touch, app operations, proxy services and other controls;
- H5 SDK exposes remote video/input, touch, text input, screenshots and ADB execution.

Primary URLs:
- https://www.vmoscloud.com/help/how-to-buy-cloud-phone-on-vmoscloud.html
- https://www.vmoscloud.com/help/How-to-Purchase-and-Renew-Cloud-Phones.html
- https://www.vmoscloud.com/help/magicbox/how-to-buy-cloud-phone-on-vmoscloud.html
- https://cloud.vmoscloud.com/vmoscloud/doc/en/server/OpenAPI.html
- https://cloud.vmoscloud.com/vmoscloud/doc/en/server/openapi-spec.html
- https://cloud.vmoscloud.com/vmoscloud/doc/en/client/h5/h5-sdk.html

Planning arithmetic:
- two V08 fixed devices = $9.98/month before networking;
- fixed/PAYG break-even for one V08 is about 832–998 minutes/month depending on whether the real PAYG rate is $0.006 or $0.005, i.e. about 28–33 minutes/day/device;
- with five customer accounts per device this corresponds to roughly 5.6–6.7 active minutes/account/day before fixed V08 becomes cheaper than pure PAYG, ignoring one-time startup effects.

Unknowns requiring trial:
- actual cold/warm startup;
- actual environment restore latency;
- exact current PAYG rate in checkout/API;
- current proxy SKU price/stock for the intended region;
- Instagram app compatibility and preservation of official multi-account state across stop/start.

### DuoPlus
Current official public facts:
- new users: one cloud phone for one month plus free startup allowance;
- product page currently states temporary startup around $0.0045/min/device; another current pricing surface shows $0.0042/min;
- pricing surface also shows a low per-unit monthly device price and a separate startup-subscription product, but the exact package semantics must be confirmed in checkout;
- temporary startup billing begins when startup is complete and stops at power-off;
- API base: https://openapi.duoplus.net; 1 QPS per interface;
- cloud-phone list/status includes power state, IP/region, proxy ID and ADB state;
- AI-Controlled Cloud Phone API supports screen/UI reads, screenshots, selector-first tap, text input, swipe, navigation and shell commands;
- proxy is part of normal phone initialization; SOCKS5/HTTP/HTTPS supported.

Primary URLs:
- https://www.duoplus.net/products/cloud-phone/
- https://www.duoplus.net/pricing/
- https://help.duoplus.net/docs/Introduction
- https://help.duoplus.net/docs/power-on-off
- https://help.duoplus.net/docs/AIControlled-Cloud-Phone-API
- https://help.duoplus.net/docs/proxy-list/

Unknowns requiring trial:
- exact recurring two-device price under our low-volume use;
- real cold/warm startup;
- state retention after normal power-off/on;
- whether OpenAPI access is immediately enabled for trial accounts;
- exact proxy requirement and stable-route behavior.

### MoreLogin Cloud Phone
Current official public facts:
- Free account: 2 browser profiles + 100 cloud-phone minutes;
- PAYG $0.006/min/device, $1.50/day cap;
- fixed cloud phone about $25/30 days (pricing page shows $23–25 range);
- PAYG phone inactive for 7 consecutive days incurs $0.03/24h storage;
- start charging when phone starts; stop charging when turned off;
- remote Open API manages cloud phones from any server; ADB/app/file/live-stream control exposed;
- money-saving mode can auto-shut down an inactive phone after 15 minutes.

Primary URLs:
- https://www.morelogin.com/pricing
- https://support.morelogin.com/en/articles/10198915-create-cloud-phone-profiles
- https://guide.morelogin.com/api-reference/cloud-phone
- https://guide.morelogin.com/api-reference/getting-started

Planning arithmetic:
- two fixed phones ≈ $50/month;
- fixed-vs-PAYG break-even at $25 / $0.006 is about 4,167 minutes/month ≈ 139 minutes/day/device;
- for our queued five-account cohort, PAYG is therefore likely cheaper unless each phone is active for roughly >2.3 hours/day.

## 3. Browser provider evidence

### GoLogin Cloud Browser
Current official public facts:
- true cloud Chrome; Playwright/Puppeteer connect over CDP/WebSocket;
- profile persists cookies, local storage, fingerprint and proxy state;
- Cloud Browser page says same profile returns with same device and IP between runs;
- Live View allows human takeover for 2FA or interactive login;
- free Cloud Browser API offer: 15 minutes, 3 parallel sessions, no card;
- Professional: $4.50/month, 50 browser hours, 1 parallel, $0.09/hour overage;
- Business: $8/month, 100 hours, 2 parallel, $0.08/hour overage;
- dedicated static IP: $5/month/IP, unlimited traffic;
- normal profile synchronization saves state when profile is closed correctly.

Primary URLs:
- https://gologin.com/cloud-browser/
- https://gologin.com/pricing/
- https://api.gologin.com/docs
- https://support.gologin.com/en/articles/14404855-profile-synchronization
- https://support.gologin.com/en/articles/15030059-how-much-proxy-traffic-do-i-need

Important pricing/API ambiguity:
- the separate Cloud Browser API product advertises API access at $4.50/month;
- the general GoLogin profile subscription page shows REST API/SDK only at much larger profile tiers;
- trial must confirm which entitlement governs 10 persistent profiles controlled from Vitreum backend.

Network/TCO scenarios:
- if the included profile IP truly remains stable across stop/start/days as documented, browser cost could stay near $4.50/month for up to 50 hours with one active slot;
- if 10 dedicated IPs are required: +$50/month => about $54.50/month plus plan;
- if a two-cohort N1 design is acceptable and two dedicated IPs can be shared intentionally: +$10/month => about $14.50/month plus plan;
- 50 hours/month equals 100 minutes/day average across the whole fleet, which is enough for ten accounts at about 10 minutes/account/day if serialized.

### MoreLogin Cloud Browser
Current official public facts:
- Browser Pro 10: $9/month current monthly list price (annual/promo can show $5.40);
- remote Open API needs no desktop client;
- Open API can create/manage profiles, proxies, groups/tags and start/stop cloud browser runtime;
- connect returns a short-lived CDP URL plus a browser-based remote desktop access URL;
- cloud runtime requires a configured reachable proxy;
- billing starts after loading reaches 100% and is 0.6 credits/min;
- persistent profile contains fingerprint, proxy and cookies; same resources can be shared with MoreLogin Cloud Phone APIs.

Primary URLs:
- https://www.morelogin.com/pricing
- https://guide.morelogin.com/api-reference/browser
- https://guide.morelogin.com/api-reference/browser/open-api
- https://support.morelogin.com/en/articles/16244845-cloud-browser

Blocking unknown:
- current USD price of cloud-browser credits is not clear enough in public docs to freeze TCO. Dashboard/trial observation is required.

### Multilogin
Current official public facts:
- Free plan: 5 cloud profiles, API access, one-time proxy/mobile allowances;
- Pro 10: $11/month monthly (or $7.08/month annual), 10 cloud mobile/browser profiles, API access, 1GB monthly proxy allowance, 60 mobile minutes;
- browser profile keeps cookies/session/proxy/fingerprint separately; cloud storage syncs state;
- Playwright/Puppeteer/Selenium supported on Pro 10+;
- API automation rate limit for Pro 10 is 50 RPM;
- integrated static ISP proxies cost $4.99/IP/30 days but are only available on Pro 50+.

Major fit finding:
- browser launch requires the Multilogin desktop app or legacy agent/launcher on a machine; cloud API alone does not start a remote managed browser runtime. For Vitreum this means we still operate the browser host.

Primary URLs:
- https://multilogin.com/pricing/
- https://multilogin.com/help/subscription-plan-comparison/
- https://multilogin.com/help/how-to-connect-the-agent-in-multilogin/
- https://multilogin.com/help/log-in-automatically/
- https://multilogin.com/help/playwright-automation-example/
- https://multilogin.com/help/buy-isp-proxies/

Disposition:
- keep as a mature profile-management reference/hybrid option;
- do not rank it ahead of GoLogin/MoreLogin for a zero-desktop-client managed cloud runtime.

## 4. Self-hosted persistent Chrome — local non-Instagram benchmark

Machine: current Windows development Runner only. This is not a production-server benchmark and did not navigate to any external site.
Method:
- installed Google Chrome;
- separate temporary user-data directory;
- `--headless=new`, background networking/component updates/sync disabled;
- page = `about:blank`;
- readiness = fresh `DevToolsActivePort` creation;
- temporary profile deleted after measurement.

Corrected result:
- cold startup to DevTools readiness: 401 ms;
- warm startup with the same profile: 385 ms;
- processes: 11;
- cold working set ≈ 501.8 MB; private memory ≈ 258.5 MB;
- warm working set ≈ 481.8 MB; private memory ≈ 254.9 MB;
- resulting empty-profile disk footprint ≈ 11.5 MB.

Interpretation:
- raw Chrome startup overhead is negligible relative to minute-scale cloud-phone boot concerns;
- one/two active slots appear operationally cheap on this host at `about:blank`;
- this does **not** measure Instagram memory/CPU, provider network, production Linux behavior or account safety;
- separate user-data directories isolate cookies/storage, but standard self-hosted Chrome does not by itself create distinct hardware/browser fingerprints. That structural difference is important when comparing with managed anti-detect profiles.

## 5. Cloudflare free-egress conclusion

Current official documentation still does not provide a free exclusive stable per-account public egress identity:
- default Zero Trust/Gateway egress uses shared Cloudflare source-IP ranges;
- Dedicated Egress IPs are an add-on to Zero Trust Enterprise;
- Workers VPC is free while in beta, but public-Internet egress goes through Gateway; dedicated egress still requires the Enterprise add-on;
- Source IP Anchoring can preserve an external egress, but that external ISP/cloud IP is still the real identity and cost.

Primary URLs:
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/dedicated-egress-ips/
- https://developers.cloudflare.com/workers-vpc/
- https://developers.cloudflare.com/workers-vpc/configuration/vpc-networks/

Disposition:
- do not select self-hosted Browser on the assumption that Cloudflare Free provides per-account stable IPs;
- keep Browser network models N1 (two stable cohort routes) and N2 (ten stable per-account routes) as explicit cost/safety alternatives.

## 6. Community/reliability evidence — low weight

Recent public operator reports remain mixed and are anecdotal:
- one 2026 MoreLogin user reported a prolonged cloud-phone outage and poor compensation/communication;
- VMOS user reports include both acceptable performance and complaints about proxy/service quality;
- anti-detect-browser users commonly describe Multilogin as mature/stable but expensive, GoLogin as easy/low-cost, and MoreLogin as cheaper/automation-heavy;
- community reports also repeatedly emphasize that proxy/network quality and persistent session handling can dominate device/browser choice.

These reports are not used as safety proof. They only justify trialing reliability and network persistence rather than trusting vendor marketing.

## 7. Gate 0 ranking after public research

### Android
1. VMOS — first trial.
2. DuoPlus — second trial if VMOS fails or DuoPlus checkout proves materially cheaper with equivalent persistence/control.
3. MoreLogin — best controlled A/B laboratory with Browser; production Android only if measured TCO/reliability justifies higher cost.

### Browser
1. GoLogin Cloud Browser API — first managed-cloud trial.
2. MoreLogin Cloud Browser — second, especially for direct A/B against MoreLogin Android.
3. Multilogin — hybrid/local-runtime reference, not first managed-cloud choice.
4. Raw self-hosted Chrome — cost benchmark only until network and fingerprint/isolation strategy is defensible.

## 8. What Gate 0 still requires live provider access

Public research cannot measure these without creating a provider account/API key and launching a trial runtime:

Android:
- actual cold/warm startup and restore latency;
- exact trial/checkout price and stock;
- persistent environment after stop/start;
- exact remote UI/API credentials and rate limits under the trial account;
- stable egress observed before/after restart.

Browser:
- exact GoLogin Cloud Browser API entitlement for 10 profiles;
- actual GoLogin profile-IP persistence across multiple stop/start cycles/days;
- actual MoreLogin credit-to-USD cost and startup latency;
- real profile persistence/CDP/remote-login behavior;
- actual N1/N2 network behavior.

No Instagram account is needed for these measurements.

## 9. Recommended next non-Instagram live trials

1. Create VMOS trial account/device; measure start, power-off-with-backup, restore, H5/ADB control and egress persistence. No Instagram install/login.
2. Create GoLogin Cloud Browser API trial; create two dummy persistent profiles, start/stop/restart, record profile/IP/fingerprint persistence and CDP/Live View behavior. No Instagram.
3. Only if the comparison remains ambiguous, create MoreLogin free account and use its 100 Cloud Phone minutes plus free browser profiles/Cloud Browser to A/B both runtimes under one control plane.
4. Use DuoPlus only if VMOS fails or its checkout confirms a materially cheaper stable two-device production plan.

## 10. Gate 0 conclusion

On current public evidence, the economically strongest pair to test first is:
- Android: VMOS shared 2x5 topology;
- Browser: GoLogin persistent profile-per-account topology.

MoreLogin is retained as the best cross-runtime laboratory, not as the current raw-cost winner.
Multilogin is not eliminated, but its browser runtime requires our own agent/launcher host and therefore it should be compared against self-hosted/hybrid Browser, not treated as a pure managed-cloud runtime.

No provider has yet passed live Gate 0. No account-safety conclusion or production selection is authorized from this document alone.