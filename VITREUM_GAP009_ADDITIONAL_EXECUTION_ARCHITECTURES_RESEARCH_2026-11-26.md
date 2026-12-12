# Vitreum GAP-009 — Additional Execution Architectures Worth Testing

Date: 2026-11-26
Status: Research addendum only. **No candidate in this document is authorized for live Instagram execution by this record.**

## Why this addendum exists

The previous shortlist covered:

1. narrow private/mobile API;
2. persistent browser profile;
3. persistent cloud-Android/self-hosted phone identity;
4. physical Android mainly as a safety benchmark.

A broader pass across Android platform documentation, managed cloud-phone vendors, physical-device farms, and ARM-native self-host stacks identified additional architectures that are materially different enough to deserve explicit qualification before GAP-009 is frozen.

## Priority A — Android Multi-User / Work-Profile isolation on one Android runtime

### Core idea

Instead of:

```text
10 accounts -> 10 Android instances
```

test:

```text
1 persistent Android runtime/device
  |
  +-- Android user/profile A -> Instagram session A
  +-- Android user/profile B -> Instagram session B
  +-- ...
  +-- Android user/profile J -> Instagram session J

host scheduler switches foreground user and executes one queue at a time
```

### Why this is technically credible

Official Android documentation states:

- multiple Android users have distinct app data and some unique settings;
- secondary users can be explicitly switched and can retain network connectivity in background;
- Android 8+ `ANDROID_ID` is unique to the combination of app-signing key, user, and device;
- ADB supports creating/listing/switching users and per-user package operations;
- each Android user or work profile can run a different VPN;
- always-on VPN with lockdown can block traffic that does not use the configured VPN.

Primary references:

- https://source.android.com/docs/devices/admin/multi-user
- https://source.android.com/docs/devices/admin/multi-user-testing
- https://developer.android.com/reference/android/provider/Settings.Secure#ANDROID_ID
- https://developer.android.com/develop/connectivity/vpn
- https://developer.android.com/work/dpc/network-telephony
- https://source.android.com/docs/devices/admin/managed-profiles

### Why it matters for Vitreum

If supported reliably by the chosen runtime, this could reduce:

- cold-start count;
- persistent instance count;
- provider device-minute overhead;
- self-host RAM/CPU requirements.

It could preserve separate Instagram app data/session stores while sharing one kernel/runtime.

### Critical caveats

This is **not** equivalent to ten separate physical devices:

- hardware/build/kernel remain shared;
- some system-wide properties are shared;
- provider/OEM/user-count limits vary;
- only the foreground user has normal UI interaction;
- per-user network isolation must be verified rather than assumed;
- cloud-phone providers may disable or alter secondary-user support.

For different customers, cross-account correlation/isolation risk is therefore higher than full per-device identity. This must be treated as an experiment, not a safe assumption.

### Test priority

**High.** This is the most important newly identified cost architecture.

Gate should be entirely non-Instagram first:

1. create 3 secondary users on one test Android;
2. install a harmless app per user;
3. prove app-data separation;
4. prove `ANDROID_ID` differs per user for the same signed test app;
5. bind distinct always-on/lockdown VPN routes per user if feasible;
6. switch users with host-side ADB;
7. measure switch time, RAM and background-user resource use;
8. then decide whether an owner-authorized Instagram longitudinal QA is justified.

## Priority A — Managed native-ARM cloud-phone comparator: DuoPlus

MoreLogin remains a useful first managed provider, but DuoPlus is materially different enough to test as a comparator.

Official DuoPlus material currently states:

- free trial: one cloud phone for 30 days plus 30 minutes of startup time;
- public pricing around $0.0042/minute startup packages on the current pricing page;
- Android 10/11/12/15 options;
- provider describes the runtime as ARM-based/real ARM hardware;
- proxy configuration is required;
- OpenAPI is available;
- AI/automation API exposes UI tree/screen read, tap, text input, swipe, navigation and shell-command capabilities;
- ADB commands can be issued through API;
- RPA is included with device-usage billing.

References:

- https://www.duoplus.net/products/cloud-phone/
- https://www.duoplus.net/pricing/
- https://help.duoplus.net/docs/basic-introduction
- https://help.duoplus.net/docs/AIControlled-Cloud-Phone-API
- https://help.duoplus.net/docs/execute-the-adb-command/
- https://www.duoplus.net/features/rpa/
- https://www.duoplus.net/features/api/

Important: claims such as “indistinguishable from a real physical phone” are provider marketing and must **not** be treated as proof.

### Why test it

It gives a managed ARM comparator against MoreLogin. If both support the same Vitreum ActionPlan and account/session persistence but differ materially in startup time, app compatibility, state continuity or longitudinal restriction rate, provider/runtime architecture is influencing the result.

### Test priority

**High**, but only after non-account provider capability checks. It can use the same no-Instagram Gate P0 and the same Vitreum AndroidActuator contract.

## Priority A/B — Physical phone farm as a real production candidate, not only a benchmark

The previous plan treated physical Android primarily as the safety benchmark. It should also be evaluated as a production topology for ~10 customers.

Possible stack:

```text
Vitreum scheduler
   |
   +--> Appium / UIAutomator2 / ADB
   |
   +--> DeviceFarmer / Zebrunner MCloud / lightweight farm manager
   |
   +--> owned low-cost Android phones
```

Evidence:

- DeviceFarmer/STF supports remote control, ADB connectivity and device inventory; the historical stack was built to manage large device collections.
- Zebrunner MCloud combines physical Android devices with Appium/grid access and remote UI.

References:

- https://github.com/DeviceFarmer/stf
- https://github.com/zebrunner/mcloud

### Why it may win for 10 customers

For only ~10 accounts:

- upfront low-end used-phone cost may be acceptable;
- no provider minute bill;
- genuine physical Android hardware;
- sessions remain on owned devices;
- only central orchestration/server is shared.

### Costs/operational negatives

- USB/power hubs and cabling;
- batteries/heat/swelling;
- physical failures/replacement;
- OS/app update drift;
- secure remote ADB/network design;
- rack/space.

### Test priority

**High/medium.** One or two owned physical devices can establish the operational burden before considering a ten-device rack.

## Priority A/B — Native ARM self-hosted Android on RK3588, not only x86 server redroid

This is distinct from generic self-hosted redroid.

Evidence:

- upstream redroid supports arm64 and many instances;
- `redroid-rk3588` has images tested on Orange Pi 5/5 Plus and documents GPU acceleration plus GApps support;
- current DuoPlus private-cloud material uses RK3588S arrays for ARM cloud-phone infrastructure.

References:

- https://github.com/remote-android/redroid-doc
- https://github.com/CNflysky/redroid-rk3588
- https://www.duoplus.io/

### Why it matters

A low-power ARM board may offer a middle ground:

```text
managed cloud phone
       vs
x86 server + translation/emulation
       vs
small native-ARM self-host appliance
```

For Vitreum's current target of ~10 customers, a 16/32GB RK3588 board or a small pair of boards could be cheaper and simpler than a large server **if measured density and Instagram compatibility are adequate**.

Do not infer ten-account capacity from marketing or community claims. Measure:

- one instance;
- two active instances;
- several stopped persistent identities;
- GMS/Instagram readiness;
- per-instance memory;
- startup time;
- GPU/UI stability;
- route isolation.

### Test priority

**Medium/high** after managed ARM Gate P0; managed DuoPlus can provide a useful behavioral comparator before buying hardware.

## Priority B — Official Instagram multi-account mode as a low-cost baseline

Meta's own Instagram-for-Business guidance states that the app can store/manage up to five Instagram accounts and switch between them without repeated logout/login.

Reference:
https://www.facebook.com/business/news/instagram/como-adicionar-e-trocar-de-contas-no-instagram/

Potential topology:

```text
Android identity A -> up to 5 logged-in Instagram accounts
Android identity B -> up to 5 logged-in Instagram accounts
```

This could theoretically cover 10 customer accounts with two Android identities.

### Why it deserves a test

It uses an official app feature rather than repeated login/logout and may be more representative of real agency/operator behavior.

### Why it is not a primary architecture yet

- all accounts in one app/device share the same device environment;
- per-account route binding becomes difficult because background accounts can still perform network activity;
- cross-customer isolation is weak;
- wrong-account action risk rises;
- a restriction affecting the app/device may impact several customers.

### Test priority

**Medium**, as a cost/safety baseline. Do not use real customer accounts before proving exact account-switch verification and route behavior with QA accounts.

## Priority B — Android Work Profile / managed profile

Work profiles give separate app data and accounts while sharing more of the parent device environment than full Android secondary users.

Official Android documentation states that:

- work-profile app data is segregated;
- profile accounts are unique to the profile;
- profile owner policy can enforce always-on VPN for work traffic.

References:

- https://source.android.com/docs/devices/admin/managed-profiles
- https://developer.android.com/work/dpc/network-telephony

### Disposition

Test only if full secondary users are unsupported by the chosen cloud-phone runtime. Full Android users are the stronger isolation experiment.

## Priority B/C — Self-hosted physical-farm control layer

Open-source options such as DeviceFarmer/STF, Zebrunner MCloud and newer ADB/scrcpy farm projects are useful as orchestration/reference layers.

Examples:

- https://github.com/DeviceFarmer/stf
- https://github.com/zebrunner/mcloud
- https://github.com/viandwi24/enkaku

These are not account-safety mechanisms. They solve device inventory, ADB access, remote control and scheduling.

## Priority C — Genymotion cloud/desktop as a neutral Android lab

Genymotion currently offers:

- 30-day Desktop Pro trial;
- cloud pay-as-you-go around $0.06/minute per running virtual device;
- virtual-device APIs/cloud deployment;
- documented method to enable Android multiple users by ADB even though it is not integrated in the UI.

References:

- https://www.genymotion.com/pricing/
- https://support.genymotion.com/hc/en-us/articles/360002738417-How-to-enable-multiple-users-in-Android-virtual-devices

### Disposition

Useful for proving Android multi-user mechanics quickly if necessary, but too expensive/test-oriented to prioritize as the production runtime when MoreLogin/DuoPlus/self-host alternatives exist.

## Reject as production persistent-account runtime — public real-device test clouds

AWS Device Farm is designed for testing/remote-access sessions. AWS warns that public device fleet sessions are cleaned/reset and recommends not entering sensitive account credentials because logs/video are captured and data may persist unexpectedly between sessions.

References:

- https://docs.aws.amazon.com/devicefarm/latest/developerguide/sessions.html
- https://docs.aws.amazon.com/devicefarm/latest/developerguide/data-protection.html

Disposition: useful for app compatibility testing, **not** for persistent customer Instagram sessions.

## Execution-method addendum: selector-first + visual fallback

This is not a separate account/runtime architecture.

For official-app automation, prefer:

1. accessibility/UI selectors;
2. deterministic coordinate actions only when necessary;
3. screenshot/CV recognition as a bounded fallback for state recognition;
4. no free-form model agent as the authority for irreversible writes.

DuoPlus's current automation API itself recommends reading UI before and after actions and using selectors first, with coordinates for controls not identifiable otherwise.

Reference:
https://help.duoplus.net/docs/AIControlled-Cloud-Phone-API

## Network experiments that should be kept separate from runtime selection

Do not assume “one dedicated proxy per account” is proven safest. It is a current QA hypothesis.

Longitudinal comparison may eventually include:

1. pinned dedicated static ISP route per account;
2. stable shared regional egress for accounts intentionally sharing one official Instagram device;
3. dedicated mobile/cellular egress only if cost and stability justify it.

The runtime and network variables should not be changed simultaneously during safety qualification.

## Recommended expanded qualification set

Before GAP-009 production freeze, the meaningful test set is now:

### Must test / high information value

1. MoreLogin managed cloud phone — current free managed baseline.
2. DuoPlus managed ARM cloud phone — managed ARM comparator.
3. Self-host redroid/Xenoid — current general self-host baseline.
4. Android Multi-User on one runtime — highest-value cost/isolation optimization.
5. Physical Android — both safety benchmark and possible production topology.

### Test if the above leaves uncertainty

6. Native ARM self-host on RK3588.
7. Official Instagram multi-account mode (up to five accounts) as low-cost baseline.
8. Work Profile if full multi-user is unavailable.

### Do not prioritize

- AWS/public real-device test clouds for persistent sessions;
- Genymotion as production runtime;
- generic proxy-pool auto-rotation;
- vision/LLM agent as autonomous write authority.

## Important planning consequence

The next execution plan should **not** assume “one cloud phone instance per account” until Android Multi-User is measured.

The strongest low-cost topology now worth trying to falsify is:

```text
10 persistent Instagram account sessions
        |
        +-- small number of persistent Android runtimes
        |      each containing isolated Android users/profiles
        |
        +-- per-user/profile fail-closed network route where supported
        |
        v
1-2 active foreground execution slots
        |
        v
same Vitreum typed ActionPlan -> deterministic actuator
```

This can only be accepted if session isolation, account identity verification, network isolation, restart persistence and longitudinal account behavior remain acceptable.
