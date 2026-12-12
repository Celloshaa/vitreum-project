# Vitreum GAP-009 — Android Multi-User Managed Provider Selection

Date: 2026-11-26
Status: Research decision record. **No provider signup, purchase, Cloud Phone start, Instagram login or live QA is authorized by this document.**

## Priority decision

Android Multi-User is now the first architecture to falsify before assuming one managed Cloud Phone instance per customer.

Target topology:

```text
Vitreum Coach
   -> typed ActionPlan
   -> select customer/account
   -> select Android user
   -> power on one Cloud Phone runtime if needed
   -> switch to that Android user
   -> verify exact Instagram identity
   -> execute deterministic command batch
   -> verify results
   -> switch/stop user
   -> if queue empty, power off Cloud Phone
```

Each customer should complete a one-time Instagram login for this fallback domain. Preferred onboarding UX is **remote interactive login inside the cloud Android UI embedded in Vitreum**, rather than collecting/storing the Instagram password in the Vitreum backend.

## Non-negotiable Multi-User gate

No reviewed managed provider currently documents support for "10 Android secondary users inside one Cloud Phone".

Android itself supports secondary users only when the device image/OEM enables it. Therefore the provider winner is conditional on a trial probe.

Required commands on a trial Cloud Phone, with Instagram not installed/logged in:

```sh
pm get-max-users
pm get-max-running-users
pm list users
pm create-user vitreum_qa_01
am switch-user <id>
am get-current-user
```

Then create enough test users to prove **at least 10 customer users plus the system/owner user** are supported and persist after power-off/power-on.

Reject the provider for this architecture if:

- max supported users is below the required count;
- secondary users cannot be created/switch without modifying the system image;
- root/device mutation is required merely to enable Multi-User;
- user state disappears across normal stop/start;
- app data leaks between users;
- user switching is unreliable;
- a distinct per-user fail-closed network route cannot be implemented or verified.

Root must not be enabled for Instagram merely to make this architecture work.

## Current provider ranking

### 1. VMOS Cloud — first trial candidate

Why it currently leads for Vitreum:

- official OpenAPI with lifecycle, cloud-phone purchase/list/status, ADB, async commands, screenshots, app/task operations and other backend controls;
- machine-readable OpenAPI 3.1 specification;
- Android/Web/Windows SDKs;
- H5 SDK exposes remote cloud-phone UI/input capabilities, which is valuable for customer one-time login inside the Vitreum panel;
- ADB can be enabled remotely;
- official API exposes ROOT control, but production Multi-User should not depend on ROOT;
- supports Android 10–17 in current product documentation;
- vendor states ARM-server infrastructure;
- provider has static/dynamic proxy products and API surface;
- one new-user trial device is documented;
- standard fixed monthly devices currently start around $4.99/month;
- current standard monthly tiers include approximately 4GB, 5.4GB, 8GB and 10.7GB RAM device classes;
- pay-as-you-go is also available for occasional usage.

Primary references:

- https://www.vmoscloud.com/open-api
- https://cloud.vmoscloud.com/vmoscloud/doc/en/server/OpenAPI.html
- https://cloud.vmoscloud.com/vmoscloud/doc/en/server/openapi-spec.html
- https://cloud.vmoscloud.com/vmoscloud/doc/en/client/h5/h5-sdk.html
- https://cloud.vmoscloud.com/vmoscloud/doc/en/system/billing.html
- https://www.vmoscloud.com/help/how-to-buy-cloud-phone-on-vmoscloud.html

Important caveats:

- Android Multi-User capacity is **not documented** and must be measured.
- Official VMOS pricing/help pages currently disagree slightly on PAYG rate ($0.005 vs $0.006/min); fixed monthly pricing is clearer.
- Public user reviews are mixed and include stability/support complaints; trial validation is mandatory.
- provider marketing claims about anti-ban / physical-phone equivalence are not accepted as evidence.

### 2. DuoPlus — second trial candidate / ARM comparator

Strengths:

- free trial: one Cloud Phone for 30 days plus 30 startup minutes;
- current startup-time pricing around $0.0042/min;
- Android 10/11/12/15;
- 4GB RAM / 32GB storage documented;
- direct ADB connectivity;
- OpenAPI and an endpoint that executes shell/ADB commands;
- API-side UI inspection/tap/text/swipe/screenshot capabilities;
- HTTP/HTTPS proxy support;
- provider positions the product as ARM cloud phones.

References:

- https://www.duoplus.net/pricing/
- https://help.duoplus.net/docs/Introduction
- https://help.duoplus.net/docs/execute-the-adb-command
- https://help.duoplus.net/docs/AIControlled-Cloud-Phone-API
- https://help.duoplus.net/docs/adb
- https://www.duoplus.net/changelog/

Caveats:

- older official documentation states API access may require support/whitelisting; current trial must verify whether API is immediately available.
- QPS is documented as 1 per interface.
- Multi-User support is not documented.
- no equivalent first-party H5 integration surfaced in this pass for embedding a customer login session in our own UI.
- provider "real ARM / indistinguishable" claims remain marketing until independently measured.

### 3. MoreLogin — strongest developer tooling, but materially more expensive fixed device

Strengths:

- 100 free Cloud Phone minutes for new users;
- Local API and remote Open API;
- OAuth2 remote server-to-server API;
- create/start/stop/restart/reset;
- proxy management;
- ADB remote debugging;
- direct Open API shell command execution;
- headless local service mode;
- cloud-phone event webhook capability;
- Android 12–15/17-beta product line;
- explicit API/CLI/MCP/RPA developer surface.

References:

- https://www.morelogin.com/developers
- https://guide.morelogin.com/api-reference/cloud-phone
- https://guide.morelogin.com/api-reference/cloud-phone/open-api/adb/executeshellcommand
- https://guide.morelogin.com/api-reference/getting-started/local-vs-open-api
- https://support.morelogin.com/en/articles/10204639-instructions
- https://www.morelogin.com/pricing

Pricing:

- about $0.006/min;
- fixed monthly around $23–25 per Cloud Phone.

Disposition:

Excellent engineering fallback for the trial if VMOS/DuoPlus fail Multi-User, but much less attractive for one persistent runtime because VMOS fixed pricing is far lower.

### 4. GeeLark — capable API, but product model conflicts with our hypothesis

Official docs expose API, ADB, start/stop, task automation and proxy controls.

However GeeLark explicitly promotes **one account per Cloud Phone** for social multi-account operations.

References:

- https://help.geelark.com/API-2f50be7d9e4180358f4ee14f4c958889
- https://help.geelark.com/ADB-1600be7d9e418006b80cf649bcdc80ad
- https://www.geelark.com/product/cloud-phone/

Disposition: not first-line for testing one Cloud Phone with 10 Android users.

### 5. Multilogin — mature automation surface, but poor fit for this first experiment

Strengths:

- API can create/start/stop cloud phones;
- API ADB setup;
- Appium supported;
- free plan includes one mobile profile and 30 minutes.

Limitations:

- automation/API access is documented for Pro 10+ rather than the free tier;
- recent public feedback contains material outage/support concerns;
- more expensive/packaged around profile-per-environment operation.

References:

- https://multilogin.com/help/cloud-phones-api/
- https://multilogin.com/help/multilogin-api-beginners-guide/
- https://multilogin.com/pricing/

## Why VMOS is the first provider to test

For the exact Vitreum requirement, VMOS currently has the best combination of:

1. **lowest fixed persistent-device price** among the deeply documented API candidates;
2. **full backend OpenAPI** rather than desktop-only control;
3. **ADB and command execution** needed to probe Android Multi-User;
4. **SDK/H5 integration** useful for secure customer onboarding inside Vitreum;
5. **trial device** before purchase;
6. enough device tiers to test whether one runtime can store ten isolated user states;
7. optional provider network/proxy products while still allowing us to keep network policy as a Vitreum concern.

This is conditional. VMOS is not the winner until it passes the Multi-User gate.

## Preferred customer onboarding

Do **not** make the normal UX a Vitreum username/password form that permanently stores Instagram credentials.

Preferred:

```text
Customer opens Vitreum -> Community fallback setup
   |
   v
Vitreum obtains/opens secure VMOS cloud-phone remote session
   |
   v
switch to customer's Android user
   |
   v
Instagram official app shown inside controlled remote UI
   |
   v
customer types username/password/2FA directly into Instagram UI
   |
   v
Vitreum verifies expected Instagram identity
   |
   v
persistent Android user/app data retained
```

The Vitreum backend stores:

- cloud-phone ID;
- Android user ID;
- expected Instagram account identity;
- route ID/network policy;
- encrypted provider/API secret references;
- connection/session metadata needed for orchestration.

It should not store reusable plaintext Instagram password/OTP after onboarding.

VMOS H5 SDK is especially attractive here because it exposes browser/web embedding and cloud-phone input/control primitives.

## Runtime scheduling model

For each account ActionPlan:

1. enqueue typed commands;
2. if Cloud Phone off, start it;
3. wait for runtime/ADB readiness;
4. assert expected route;
5. switch foreground Android user;
6. assert Android user ID;
7. launch Instagram;
8. verify exact IG account before any write;
9. execute the customer's command batch;
10. read back/idempotency verification;
11. stop noncurrent user where practical;
12. execute next queued customer's plan;
13. if queue empty, power off Cloud Phone.

The cloud phone is shared compute; **Android user/app state remains customer-scoped**.

## First trial — non-Instagram only

The first VMOS trial must not log into Instagram.

Measure:

1. obtain trial device and API key;
2. query device and Android version/model;
3. run:
   - `pm get-max-users`
   - `pm get-max-running-users`
   - `pm list users`
4. attempt creation of secondary users without ROOT;
5. reach at least 10 customer users;
6. switch users through host-side ADB/API;
7. install one harmless test APK and prove per-user data isolation;
8. verify a stable user identifier and user-scoped app data;
9. power off/power on and verify all users/state persist;
10. test per-user VPN/route feasibility and direct-egress blocking;
11. measure switch time and resource behavior.

Only if this passes should Instagram onboarding be proposed.

## Cost hypothesis if one VMOS runtime supports ten Android users

A single standard monthly VMOS device is currently documented from roughly:

- V08: $4.99/month;
- V06: $6.99/month;
- V04: $8.99/month;
- V03: $10.99/month.

For ten customer identities inside one runtime, the device portion could therefore remain **single-digit to low-double-digit dollars per month**, plus networking/proxy costs.

Do not select the smallest tier before measuring:

- Android-user maximum;
- persistent storage usage;
- foreground Instagram memory;
- background-user behavior;
- UI latency.

The safest initial capacity experiment is likely a mid-tier device rather than committing to the cheapest tier.

## Decision rule after trial

- VMOS passes 10+ users + persistence + per-user route + API control -> promote VMOS to primary managed QA provider.
- VMOS fails only Multi-User -> test DuoPlus with the same exact command gate.
- DuoPlus fails -> test MoreLogin with its 100 free minutes.
- all managed images cap users at 1 or require risky system modification -> move Android Multi-User to self-hosted redroid/RK3588, where `config_multiuserMaximumUsers` is under our control.
