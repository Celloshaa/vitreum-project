# Vitreum GAP-009 — Android/Browser Cost & Provider Filter

Date: 2026-11-26
Status: CURRENT ECONOMICS / PROVIDER EVIDENCE; **practical test order is superseded by `VITREUM_GAP009_SHORTEST_PATH_ACCOUNT_SAFETY_QA_2026-11-30.md`.**
Scope: unsupported Instagram Community writes only (Follow / Like / Comment family). No private Instagram API. No live Instagram account action in this research turn.
Do not execute this file's historical first-wave provider matrix as the current next-work order. Preserve its pricing/provider research as evidence and use the 2026-11-30 shortest-path memo for execution order.

## 1. Decision objective

Vitreum needs to operate at most ~10 customer-owned Instagram accounts for a narrow set of unsupported writes. Safety/account continuity is first; total cost for ~10 customers is second.

The active architecture comparison remains:
- official Instagram Android app on persistent cloud-Android identities; versus
- persistent Browser profile per Instagram account.

A critical correction is now binding:

**Persistent identity != always-on compute.**

Usage-billed cloud-phone providers can retain 10 separate phone identities while only 1–2 phones run at a time. Therefore the previous cost optimization "2 Android phones x up to 5 Instagram accounts" is no longer automatically the preferred Android topology. A one-phone-identity-per-account topology may be affordable enough to become the safer Android baseline.

## 2. Android safety / operational evidence

### What structurally favors Android

Current real-world/open-source Instagram automation projects repeatedly choose the official Instagram Android app controlled through ADB/UIAutomator2/Appium instead of a private Instagram protocol:
- TAKTIK: official Android app, ADB + UIAutomator2, multi-device workflows; current releases stop a run at the first action refused by Instagram and impose a rest period in the desktop workflow.
- InstaAddict-AI: current maintained GramAddict fork; controls the official Android app via ADB/UIAutomator2 and supports emulators/Android fleets.
- GramAddict: historical Android UI automation project; it explicitly migrated away from web/browser-style Instagram automation because its maintainers observed browser actions becoming more restricted.
- instagram-android-appium: documents current Instagram Android custom/SurfaceView UI behavior and uses Appium clickGesture/page_source where plain UIAutomator hierarchy/clicks are insufficient.

This is **operational/community evidence, not proof of ban safety**. Old project claims that Instagram "cannot distinguish" automation are not accepted as factual guarantees.

Android's structural advantages for Vitreum:
- official Instagram client rather than an unofficial protocol;
- persistent app/login/device state;
- one durable device identity can be kept per customer;
- location/timezone/language can be kept coherent with a stable route;
- ADB/Appium/UIAutomator2 enable deterministic read/action/read-back;
- no need to expose Instagram credentials to the model;
- the execution engine can stop immediately on login/challenge/action-restriction states.

### What must remain stable per account

Preferred baseline:
- one persistent Android/cloud-phone identity;
- one Instagram app data/session lineage;
- one stable route / expected egress geography;
- consistent locale/timezone/language;
- no routine device-ID regeneration;
- no automatic IP rotation/failover after Instagram errors;
- no repeated automatic login/challenge retry;
- controlled app-version upgrades;
- low-volume longitudinal pilot before claiming safety.

### What Android cannot guarantee

No cloud-phone provider or automation method can guarantee no challenge/restriction/disable. Cloud Android may expose virtualization/container/device-integrity signals that differ by provider, and Instagram/platform enforcement can change. A short successful QA proves function, not long-term safety.

## 3. Provider price / boot / API filter — Android

### A. MoreLogin — highest-value usage-billed contender

Current official facts:
- pay-per-minute: **$0.006/minute**;
- daily cap: **$1.50 per cloud phone/day**;
- monthly device: **$23–25 / 30 days**;
- if a usage-billed phone is not started for 7 consecutive days: **$0.03/24h storage fee**;
- remote Open API exists for cloud-phone create/control/app/file/schedule/quota and ADB;
- Android 12–15+ models; app center and app-version control;
- proxy/location fields are first-class cloud-phone configuration;
- 100 free cloud-phone minutes are advertised for new-user trial flows.

Production runtime examples for all 10 accounts combined:
- 3 min/account/day -> 900 min/month -> **$5.40 runtime/month**;
- 5 min/account/day -> 1500 min/month -> **$9.00 runtime/month**;
- 10 min/account/day -> 3000 min/month -> **$18.00 runtime/month**.

These runtime totals allow 10 persistent phone profiles while only paying when phones run. Network/proxy cost is separate.

Boot/startup: official docs expose asynchronous powerOn/status states but do not state a reliable startup duration. **Must be measured live.**

Current live blocker in this project: the Google identity is already registered and MoreLogin directs existing users through the application; live entitlement/runtime has not yet been measured.

Verdict for testing: **KEEP — top Android contender if existing-account access is resolved.**

Sources:
- https://www.morelogin.com/pricing
- https://support.morelogin.com/en/articles/10198915-create-cloud-phone-profiles
- https://guide.morelogin.com/api-reference/cloud-phone
- https://support.morelogin.com/en/articles/10204340-cloud-phone-app

### B. PhoneGrid — very low-cost API contender

Current official facts:
- Free: **2 profiles / 100 minutes**;
- Base starts **$3/month** on current annual-billing display for 5 profiles (the dynamic page supports 10+ profiles; exact 10-profile price must be read live, not guessed);
- included Base usage shown for 5 profiles: 50 min/month;
- after allowance: **$0.006/minute**, capped at **$1.50/profile/day**;
- Open API supports create/start/stop and ADB control;
- local API exposes ADB/proxy/location/device management;
- **PhoneGrid does not provide proxy service; cloud phones need a user-configured proxy for internet access.**

At 1500 total runtime minutes/month, usage component is roughly $9 before included minutes, plus the exact 10-profile base subscription and proxy cost.

Boot/startup: no authoritative fixed startup duration found. **Must be measured live.**

Verdict for testing: **KEEP — cost is low enough that exact 10-profile price + persistence deserve a free trial.**

Sources:
- https://www.phonegrid.com/en/pricing
- https://www.phonegrid.com/en/docs/product-helps/overview
- https://www.phonegrid.com/en/docs/api-reference/open-api/index
- https://www.phonegrid.com/en/docs/api-reference/local-api/index

### C. Multilogin Cloud Phones — strongest explicit one-phone-per-account design evidence

Current official facts:
- Free plan: 5 profiles, max one cloud phone at a time, **30 one-time mobile minutes + 200MB one-time proxy traffic**;
- Pro 10: **$11/month monthly** or **$85/year (~$7.08/mo equivalent)**;
- Pro 10 includes 10 profiles, 60 mobile minutes/month, 1GB premium proxy traffic/month;
- add-on mobile minutes: current 2,000-minute pack is **$16.80 (~$0.0084/min)**; pricing page advertises bulk rates down to ~$0.0067/min at high volume;
- mobile API/automation available on Pro 10+;
- ADB available on supported plans/devices;
- provider explicitly recommends **one cloud phone = one social profile**;
- public proxy is required to create/use a cloud phone;
- built-in proxy traffic is included, but sticky residential/mobile is not the same as a permanent static ISP route; stable ISP routing may cost extra.

Approximate Pro 10 cost using the prior $0.0073/min planning rate should be treated as superseded by current pack pricing. Using the current 2,000-minute pack:
- base monthly $11 + a 2,000-minute pack $16.80 = $27.80 when that pack is needed;
- annual base equivalent ~$7.08 + $16.80 = ~$23.88/month-equivalent in a month requiring the pack.
Unused purchased minutes roll over per current pricing copy.

Boot/startup: no authoritative fixed boot duration found. **Must be measured live.**

Verdict for testing: **KEEP — not the cheapest, but strongest explicit account-isolation operating model and integrated network/profile design.**

Sources:
- https://multilogin.com/pricing/
- https://multilogin.com/help/how-to-create-mobile-profiles/
- https://multilogin.com/help/cloud-phones-api/
- https://multilogin.com/help/adb-in-cloud-phones

### D. VMOS Cloud V08 — this is the remembered ~$5/month option

Official billing:
- timed V06: **$0.006/minute**;
- Standard V08: **$4.99/device/month**;
- V06: $6.99; V04: $8.99; V03: $10.99;
- Premium/High-end Real Devices: **$13.99/device/month**;
- static ISP residential proxy, cheapest listed Zone A Standard: **$2.29/IP/month**;
- static datacenter: $4/IP/month.

Therefore **$4.99 is the Android device price, not necessarily all-in**.

Examples:
- old shared topology 2 x V08 = **$9.98/month device cost**;
- if two Zone-A Standard static ISP routes are used, add **$4.58**, giving about **$14.56/month before tax/other charges**;
- 10 dedicated V08 identities = **$49.90/month device cost**, before network, so VMOS fixed rental is less attractive for one-device-per-account than usage-billed MoreLogin/PhoneGrid.

Technical:
- full OpenAPI;
- device/property/app/proxy/timezone/language/GPS operations;
- ADB/SDK support in the product ecosystem;
- standard VMOS cloud devices are virtualized ARM cloud Android, while the $13.99 tier is marketed as higher-end/real-device inventory.

Startup:
- official material exposes initialization/restart state and a smart-IP restart timeout up to 5 minutes;
- first provisioning/initialization is separate from ordinary restart;
- marketing references fast/second-level startup, but there is no defensible exact resumed-boot measurement in the evidence set.
**Measure actual stop -> Instagram-ready time live.**

Verdict for testing:
- **KEEP as low fixed-cost 2x5 reference/control**;
- **do not make it the dedicated 10-account baseline** unless usage-billed providers fail;
- $13.99 real-device tier is too expensive for initial Vitreum economics and is filtered out unless virtual-cloud integrity becomes a blocker.

Sources:
- https://cloud.vmoscloud.com/vmoscloud/doc/en/system/billing.html
- https://cloud.vmoscloud.com/vmoscloud/doc/en/server/OpenAPI.html
- https://cloud.vmoscloud.com/proxy

### E. GeeLark — viable but currently behind cheaper equivalents

Current official facts:
- cloud-phone runtime **$0.007/minute**;
- Base includes API, profile transfer/roles and ADB;
- free plan supports 2 profiles; paid plans start with bonus minutes;
- monthly cloud-phone rental quoted elsewhere in current provider material around $29.90/device;
- proxies/network are separate.

At 1500 runtime minutes/month, runtime alone is ~$10.50, plus Base-plan subscription and proxy cost. Current dynamic pricing page did not expose an authoritative exact 10-profile Base dollar amount in parsed text, so do not invent it.

Verdict for testing: **HOLD as fallback**. It does not currently beat MoreLogin/PhoneGrid on raw runtime cost nor Multilogin on explicit one-phone/account evidence enough to justify first-wave effort.

Sources:
- https://www.geelark.com/pricing/

### F. DuoPlus — live trial exists, but cost/network model is less attractive now

Official/runtime facts:
- Temporary Startup **$0.06/10 minutes/device = $0.006/minute**, capped $1.20/device/day;
- Subscription Startup: **$19.90/month per concurrent startup slot**;
- multiple phones may take turns on one subscription startup slot;
- **proxy is mandatory**: without a configured proxy the cloud phone remains not initialized / has no network;
- our live trial already claimed one 30-day phone and exposed API entitlement, but no valid stable proxy was available for zero-cost start.

The provider has also documented a >20-second "Connecting" failure threshold that prompts a route switch; that is not a guaranteed boot time.

Verdict for testing: **DEPRIORITIZE**, not because it failed, but because PhoneGrid/MoreLogin now provide the same ~$0.006/min economics with a cleaner path to 10 persistent identities and DuoPlus adds mandatory proxy + phone/startup billing layers.

Sources:
- https://help.duoplus.net/docs/what-is-temporary-startup-and-subscription-startup/
- https://help.duoplus.net/docs/Proxy-Introduction-and-Common-Issues-with-Proxy-Configuration

### G. GoLogin Cloud Android — cost attractive, backend control currently disqualifies it

Current official facts:
- separate Android profiles retain apps/data;
- startup can take **up to 2 minutes**;
- proxy recommended but not mandatory; without it the phone uses GoLogin server IP;
- Cloud Android is included in paid plans / trial eligibility.

But current GoLogin Cloud Android material does not provide the production backend-control surface Vitreum requires; API/AI automation for Cloud Android is not yet a dependable current capability in our evidence set, and lower plans' REST API access is limited.

Verdict: **FILTER OUT for now** until Cloud Android server-side API automation is clearly production-available.

Sources:
- https://support.gologin.com/en/articles/18182820-cloud-android-overview
- https://support.gologin.com/en/articles/18182810-faq-cloud-android

### H. PhoneUse — technically impressive but too expensive for this use case

Current public facts:
- cloud phone: **$0.024/minute**;
- always-on cloud Android: from **$20/month**;
- advertised boot: **~4 seconds**;
- API/MCP/CLI;
- persistent apps/logins on monthly cloud phones.

At 1500 runtime minutes/month, usage billing is **$36/month** before any network consideration. This is materially above MoreLogin/PhoneGrid for the same narrow workload.

Verdict: **FILTER OUT on cost** unless later we need its specific device/runtime characteristics.

Source:
- https://www.phoneuse.com/

## 4. Android shortlist after cost filtering

### First-wave live tests
1. **MoreLogin** — best current usage-economics + mature remote Open API/ADB; resolve existing-account/app access.
2. **PhoneGrid** — low cost + 100 free minutes + Open API/ADB; first verify exact 10-profile price and persistence.
3. **Multilogin Cloud Phone** — best explicit one-phone-per-social-account operating model; free runtime can test device/session behavior before paying Pro 10.
4. **VMOS V08** — cheap fixed-cost reference and full API; useful to compare a 2x5/shared-device model against dedicated usage-billed identities.

### Hold / fallback
- GeeLark.

### Deprioritize / filter out
- DuoPlus — currently weaker cost/network simplicity than MoreLogin/PhoneGrid.
- GoLogin Cloud Android — backend Cloud Android automation/API not ready enough for Vitreum.
- VMOS premium/real-device tier — $13.99/device is too expensive for the initial design.
- PhoneUse — $0.024/min or $20/month is too expensive for the narrow workload.

## 5. Cost scenarios for 10 customers

Assume each account needs total active Android runtime of:
- low: 3 min/day = 900 device-min/month across 10 accounts;
- medium: 5 min/day = 1500 device-min/month;
- high: 10 min/day = 3000 device-min/month.

| Provider/model | Low 900 min | Medium 1500 min | High 3000 min | Network/base extras |
| --- | ---: | ---: | ---: | --- |
| MoreLogin usage | $5.40 | $9.00 | $18.00 | proxy + possible idle storage; no 10x monthly device rent required |
| PhoneGrid usage | ~$5.40 usage | ~$9.00 usage | ~$18.00 usage | exact 10-profile plan + own proxy; included minutes reduce slightly |
| GeeLark usage | $6.30 runtime | $10.50 runtime | $21.00 runtime | Base plan + proxy |
| VMOS V08 2x5 | $9.98 fixed | $9.98 fixed | $9.98 fixed | 2 network routes; two cheapest listed VMOS ISP IPs add $4.58 |
| VMOS V08 10 dedicated | $49.90 fixed | $49.90 fixed | $49.90 fixed | 10 routes if per-account |
| DuoPlus runtime only | $5.40 | $9.00 | $18.00 | phone entitlement/base + mandatory proxy |
| PhoneUse | $21.60 | $36.00 | $72.00 | filtered on cost |

Multilogin has a subscription + minute-pack model rather than a simple exact per-minute rate at this scale; Pro 10 is $11/month monthly (or ~$7.08/mo annual equivalent) plus mobile-minute packs/add-ons, with 60 monthly bonus minutes and 1GB proxy traffic included.

## 6. Network cost can dominate the Android decision

The cheap cloud phone itself is not the whole account-safety architecture.

Possible network models:
- N1: stable route shared by a small cohort of accounts;
- N2: one stable route per Instagram account.

For reference only, VMOS lists its cheapest static ISP residential IP at $2.29/IP/month:
- two IPs: $4.58/month;
- ten IPs: $22.90/month.

This does **not** establish VMOS proxy quality as the production network choice; it demonstrates that per-account egress can cost more than the runtime itself.

Binding rule remains:
- route failure -> PAUSE/QUARANTINE;
- never silently rotate to another country/IP;
- never use an Instagram error as an IP-rotation signal.

## 7. Browser cost filter

### Kernel — KEEP, first Browser live test
Current published free tier: $0 subscription + $5 monthly credits, 5 concurrent browsers, profiles, stealth, managed auth (limited free connections), live view.
Published benchmark/pricing material shows very low create latency (~tens of milliseconds) and low runtime pricing; headful planning rate around $0.48/hour and headless around $0.06/hour in current Kernel material.

For Vitreum's low runtime, Kernel may cost only single-digit dollars/month after free credits if profile/network continuity passes.

**KEEP — highest-value Browser test.**

### Hyperbrowser — KEEP only because free live test is already working
Live project evidence:
- 5,000 free credits;
- real managed Chrome runtime launched;
- standard Stealth works on free;
- paid plan required for proxy/OS selection; Ultra Stealth Enterprise.
Public paid entry is ~$30/month, which is likely too expensive for Vitreum compared with Kernel if paid service is required.

**KEEP for finishing free same-profile A/B fingerprint test; do not buy yet.**

### Browserbase — free A/B test only
Current free entry includes a small browser-hour allowance; Developer plan is around $20/month.
Contexts/auth persistence are architecturally strong.
Live signup reached human reCAPTCHA.

**KEEP only for free test after human CAPTCHA; do not pay unless Kernel fails and Browserbase proves materially better.**

### Browserless — free A/B test only
Free: 1,000 units/month, 2 concurrent browsers, 2-minute max sessions.
Prototyping: $25/month annual-billing display.
Authenticated Profiles and browser identity persistence are useful, but paid base is above Kernel for this workload.

**KEEP only for free OTP/profile test; do not buy yet.**

### Browser Use Cloud — research-only / low priority

Current anti-detect material emphasizes randomizing Canvas, WebGL, fonts and navigator/browser fingerprint surfaces per session. That may help generic scraping/bot-evasion benchmarks, but it is not automatically suitable for Vitreum's long-lived signed-in Instagram identity model. Keep it below Kernel/Hyperbrowser unless official docs and a live test prove that a durable profile can pin a sufficiently stable fingerprint across independent sessions. Do not rank a vendor by a self-authored benchmark alone.

**HOLD — research only; no live account/runtime test until per-profile fingerprint stability is established.**

### Self-hosted Chrome — control
Already measured ~401ms cold / ~385ms warm to DevTools readiness on the Windows Runner. Runtime infrastructure cost is negligible relative to managed services, but network/fingerprint operational responsibility remains ours.

**KEEP as control, not production winner yet.**

## 8. Browser shortlist after cost filtering

First wave:
1. Kernel
2. Hyperbrowser (finish already-started free test)

Second wave only if needed:
3. Browserbase free Context test
4. Browserless free Authenticated Profile test
5. self-hosted persistent Chrome network/fingerprint qualification

Do not spend on GoLogin/Browserbase/Browserless/Hyperbrowser paid tiers before Kernel and free tests fail or show a material safety/continuity advantage.

## 9. Current decision direction

Current evidence **leans Android structurally**, because:
- execution uses the official Instagram Android app;
- mature community projects independently converged on Android UI automation;
- dedicated cloud-phone identity per customer is now economically plausible under usage billing.

But this is not a final winner.

The most important new comparison is no longer:
- 2 shared Androids x 5 accounts vs 10 Browser profiles.

It is:
- **10 persistent Android identities, 1–2 active at a time**
  versus
- **10 persistent Browser identities, 1–2 active at a time**.

This removes much of Android's prior cross-customer isolation disadvantage while keeping runtime cost low.

## 10. Exact next live tests

Android:
1. MoreLogin: access existing account/app, measure start -> usable Android, stop/start state, exact proxy requirement, API/ADB, free-minute entitlement.
2. PhoneGrid: create free account, confirm 100 minutes, exact 10-profile plan price, one stable proxy requirement, start/stop persistence, Open API/ADB.
3. Multilogin: free cloud phone with included proxy traffic, measure start/stop/app/login-state persistence and network behavior; do not purchase Pro 10 until needed for API test.
4. VMOS: complete human CAPTCHA only if still needed after the first three; benchmark V08 stop/start and compare fixed-cost 2x5 architecture.

Browser:
1. Kernel same-profile two-session fingerprint/network test.
2. finish Hyperbrowser same-profile test.
3. only if these fail: Browserbase/Browserless free tests.

No Instagram login/write is required to complete these Gate 0 runtime/identity/network measurements.
