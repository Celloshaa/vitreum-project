# Vitreum GAP-009 — Safety-First Non-Physical Execution Options

Date: 2026-11-26
Status: Research decision record only. No live QA, provider signup, purchase, proxy change, Instagram login, or write is authorized by this document.

## Owner constraints

Production candidates must be server-side/non-physical. Excluded:

- physical phone farm as production architecture;
- any Android or iOS app/runtime installed on the customer device;
- dependence on the customer device/browser remaining online.

Allowed families:

1. Cloud Android / official Instagram Android app;
2. API/unofficial protocol transport;
3. persistent/headless browser.

Decision priority:

1. account safety / minimum avoidable restriction risk;
2. cost and infrastructure efficiency;
3. operational simplicity.

## Architecture ranking

### Tier 0 — Official-first hybrid (binding baseline)

Use the existing official/Zernio route for every capability it can perform. Use an unofficial fallback only for the specific missing capability.

Why: this minimizes the surface exposed to unofficial automation.

This is an architecture rule, not a separate fallback actuator.

### Tier 1A — Cloud Android, official Instagram app, dedicated account environment

One persistent cloud-phone/profile per Instagram account.

Strengths:
- official Instagram Android app;
- strongest customer-to-customer isolation among cloud-Android variants;
- provider-side proxy/profile separation;
- easiest identity/session reasoning.

Weaknesses:
- higher device/runtime cost than sharing one Android;
- provider guidance often assumes this model.

GeeLark and Multilogin currently describe one social account per cloud-phone profile/environment.

### Tier 1B — Cloud Android Multi-User

One Cloud Android runtime hosts multiple Android secondary users; each customer has separate app data/session and, if feasible, a user-scoped fail-closed route.

Target:
- at least 10 customer Android users on one runtime;
- foreground queue, one active customer at a time;
- stop runtime when queue is empty.

Important: this is the best cost-optimization experiment, not yet the safest architecture. No reviewed managed provider documents support for 10 Android secondary users in one Cloud Phone.

Current first managed trial candidate: VMOS Cloud.

Why VMOS:
- one free trial device for new users;
- fixed standard cloud devices from about $4.99/month;
- $0.006/min timed device class;
- remote OpenAPI;
- ADB enable/connection and async ADB command execution;
- app lifecycle APIs;
- screenshots/touch;
- proxy/network APIs;
- timed-device power-off that can keep the environment;
- H5/SDK surfaces useful for customer interactive onboarding.

Critical gate:
- pm get-max-users / get-max-running-users;
- create 10+ secondary users without root/system-image mutation;
- switch users reliably;
- persist users/app data over normal power off/on;
- prove route isolation/fail-closed behavior.

If this fails, Multi-User remains a self-hosted experiment rather than a managed-provider production candidate.

### Tier 1C — Official Instagram multi-account mode inside Cloud Android

Meta documents management of up to five Instagram accounts in one Instagram app with account switching without repeated logout/login.

Potential topology for 10 customers:
- Cloud Android A: up to 5 accounts;
- Cloud Android B: up to 5 accounts.

Why test:
- uses an official Instagram app feature;
- only two cloud-phone environments may cover ten customers;
- no repeated login/logout.

Safety caveats:
- five customers share one device/app/network environment;
- exact account must be re-verified before every write;
- per-account route binding is difficult/impossible while sharing one app runtime;
- cross-customer blast radius is larger than dedicated environments.

This is a high-information safety/cost baseline, not an assumed winner.

### Tier 2A — Managed persistent cloud browser profile

Use a persistent browser profile on provider infrastructure and control it by Playwright/Puppeteer/Selenium over CDP/API.

Strong candidates:
- MoreLogin: remote Open API for cloud browser and cloud phone, persistent fingerprint/proxy/cookie profiles, Playwright/Puppeteer/Selenium support, free 2 profiles and 100 cloud-phone minutes.
- Multilogin: browser + cloud-phone profiles, API, Playwright/Selenium/Puppeteer, free profile/mobile trial allowance.

Why test:
- official instagram.com UI;
- no mobile private API;
- fully server-side;
- cheap persistent profiles;
- same provider can support cloud Android and browser A/B testing.

Caveats:
- browser automation/fingerprint/DOM risk;
- web behavior differs from the mobile app;
- no evidence it is safer than the official Android app.

Prefer persistent profile + full Chrome runtime; compare modern headless versus unattended headed/virtual-display execution only if needed.

### Tier 2B — Self-hosted persistent Chrome

One encrypted persistent Chrome user-data directory per account, shared compute slots, Playwright/CDP orchestration.

Pros:
- lowest vendor dependency;
- inexpensive at ~10 customers;
- precise control of persistence/networking.

Cons:
- we own browser version/profile/selector/recovery lifecycle;
- safety evidence must be longitudinal.

### Tier 3 — Private mobile API

Current candidate family:
- instagrapi;
- aiograpi;
- equivalent maintained mobile-protocol libraries.

Pros:
- cheapest compute;
- fastest actions;
- direct typed Follow/Like/Comment;
- saved sessions/device state.

Cons:
- reverse-engineered private API;
- highest protocol-emulation burden;
- current instagrapi documentation explicitly describes private API production automation as fragile and recommends official APIs where available;
- challenge/rate-limit/device-state behavior changes independently of the library.

Keep as a narrow fallback challenger, not the default if account safety dominates.

### Tier 4 — Private web API / authenticated GraphQL calls

Use saved web session/cookies and call Instagram's internal web endpoints directly instead of driving the UI.

Pros:
- very low compute;
- faster than browser UI.

Cons:
- undocumented internal endpoints/doc IDs;
- combines browser-session risk with private endpoint maintenance;
- weaker long-term stability than UI browser automation;
- little reason to prefer it over private mobile API or persistent browser.

Disposition: research/reference only unless a specific capability forces it.

## Control-path variants inside Cloud Android

Cloud Android can be driven three ways:

1. Provider-native RPA/Phone-Use API;
2. provider API + ADB/Appium/UIAutomator2;
3. provider screen/touch API.

For account safety, prefer the least invasive deterministic control path that still gives exact state verification. Do not assume ADB/Appium is safer or riskier until measured.

## Provider note

For the specific **one Cloud Android + 10 Android users** experiment:

1. VMOS Cloud — first trial candidate;
2. DuoPlus — second trial/ARM comparator;
3. MoreLogin — strongest unified Android + cloud-browser developer platform, but higher fixed cloud-phone price;
4. GeeLark / Multilogin — strong mature account/profile products, but their public model is primarily one account per cloud-phone/profile rather than one phone with 10 Android users.

No provider is production-selected until the Multi-User gate passes.

## Recommended qualification order

1. VMOS non-Instagram Multi-User gate.
2. In parallel conceptually, official Instagram 5-account-per-app architecture as a two-cloud-phone baseline.
3. Dedicated cloud-phone/account benchmark on the same action set.
4. Managed persistent browser profile.
5. Self-hosted persistent Chrome.
6. Private mobile API.
7. Private web API only if still justified.

The final decision must use longitudinal evidence; a one-off successful Follow/Like/Comment proves functionality, not account safety.
