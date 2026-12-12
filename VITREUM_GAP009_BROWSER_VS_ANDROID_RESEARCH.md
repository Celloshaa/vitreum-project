# Vitreum GAP-009 — Server-Side Browser vs Official-Android Execution Research

Date: 2026-11-26
Status: research comparison only. No new runtime benchmark and no Instagram action performed.

## 1. Comparison boundary

Both candidates are evaluated under the same Vitreum requirements:
- fully server-side autonomous execution after one-time customer activation;
- official Zernio first, fallback only for missing Community writes;
- approximately 10 customer accounts;
- shared/pool compute, with queued/serialized actions acceptable;
- per-account encrypted session/device/browser state;
- per-account pinned network route from RS3;
- hard stop on restriction/challenge/login-required/ambiguous write;
- no permanent VM/browser/emulator per customer by default.

A physical owner phone is not a production topology.

## 2. Candidate BROWSER — persistent Chrome/Chromium via Playwright

Primary sources:
- https://playwright.dev/docs/api/class-browsertype
- https://playwright.dev/docs/locators
- https://developer.chrome.com/docs/automation-and-testing/headless/
- https://www.chromium.org/developers/design-documents/multi-process-architecture/

### State model

Playwright `launchPersistentContext(userDataDir)` launches a browser using a persistent user-data directory. The directory stores browser session data such as cookies and local storage. Playwright states that the persistent launch returns the only context and that browsers do not allow multiple instances using the same user-data directory simultaneously.

Chrome's modern Headless mode is the same Chrome browser implementation as headful Chrome; the old separate headless implementation is now a different standalone shell.

For Vitreum, the production-shaped state is therefore:

```text
account A
  -> encrypted/persisted browser user-data directory
  -> pinned network route A

when action due:
  -> acquire account A lease
  -> mount/open profile A
  -> launch modern Chrome Headless
  -> perform one deterministic action
  -> read back result
  -> persist profile/audit
  -> close browser
```

No browser must remain running while the account is idle.

### Concurrency model

A persistent profile cannot be used by two browser instances at once. This is compatible with Vitreum's per-account serialization requirement.

For ten customers:
- 1 active browser slot can service all ten sequentially;
- 2 active slots can service two different account profiles concurrently;
- there is no technical need for ten permanently running browsers.

### Resource evidence

Chromium is multi-process: browser, renderer and other processes may be created, and new tabs/windows commonly introduce renderer processes.

Official Chrome/Playwright documentation does not publish a fixed RAM figure for one Instagram page/profile. Therefore this research does not invent one.

Resource hypothesis to measure later:
- one active persistent Chrome with one Instagram tab;
- two simultaneous account profiles;
- cold launch and warm-profile launch;
- idle profile on disk costs no browser RAM because the browser is closed.

### Maintenance surface

Browser automation depends on Instagram Web UI/DOM/accessibility structure.
Playwright recommends user-facing role/text locators or explicit test IDs when available, but Vitreum does not control Instagram's DOM and cannot add stable test IDs. DOM/ARIA changes can therefore break selectors.

Operational components:
- Chrome/Chromium version;
- Playwright version;
- per-account profile directory;
- page selectors/workflow;
- network route;
- no guest OS or ADB layer.

## 3. Candidate ANDROID-STANDARD — official Instagram Android app + Appium/UiAutomator2 + Android Emulator

Primary sources:
- https://appium.io/docs/en/latest/ecosystem/drivers/
- https://github.com/appium/appium-uiautomator2-driver
- https://developer.android.com/studio/run/emulator-snapshots
- https://developer.android.com/studio/run/emulator-commandline
- https://developer.android.com/studio/run/managing-avds

### State model

Android Emulator snapshots preserve the entire AVD state, including OS settings, application state and user data. Quick Boot restores saved device state rather than performing a full cold boot and Android documents that Quick Boot can start an AVD up to 10x faster than cold boot.

The official emulator also warns:
- snapshot load/save is memory-intensive;
- emulator/system-image/AVD configuration changes can invalidate saved snapshots.

Production-shaped topology:

```text
account A
  -> dedicated AVD/data/snapshot identity
  -> Instagram official app saved session
  -> pinned network route A

when action due:
  -> acquire account lease
  -> launch one Android worker slot with A state
  -> Appium/UiAutomator2 deterministic UI action
  -> read back result
  -> persist device state/audit
  -> stop slot
```

Again, ten stored account states do not require ten running emulators.

### Resource evidence

Android Emulator's command-line `-memory` option supports physical guest RAM values from 1536 MB to 8192 MB. This gives a documented minimum guest-RAM allocation of 1.5 GB for a standard emulator instance; host/emulator/GPU/Appium overhead is additional.

Existing Vitreum local evidence measured only the Appium Node server, not the Android device:
- Appium core ~96.63 MB Working Set / ~101.54 MB Private memory while idle.

That number must not be mistaken for the Android execution footprint.

For ten fully concurrent standard AVDs, the documented 1536 MB minimum alone implies at least ~15 GB of guest RAM allocation before host/emulator/app overhead. Vitreum does not require that topology; one or two serialized slots are the relevant Phase-1 shape.

### Maintenance surface

UiAutomator2 supports native resource ID, accessibility ID, class name, Android UiAutomator and XPath locator strategies. The driver is actively maintained and current releases were published in November 2026.

However Instagram owns the app UI. App releases can change resource IDs, accessibility descriptions, text and navigation. Android adds lifecycle surfaces that Browser does not:
- Android system image/AVD configuration;
- emulator version;
- GMS/app-install/update lifecycle;
- ADB;
- Appium server and UiAutomator2;
- snapshot validity.

This makes the standard Android stack operationally broader even though the actuator talks to the official Instagram app.

## 4. Candidate ANDROID-CONTAINER — redroid as a lightweight Android-hosting challenger

Primary source:
- https://github.com/remote-android/redroid-doc

redroid is an open-source Android-in-Cloud runtime designed to run many Android instances on Linux via Docker/Podman/Kubernetes. Its public docs support:
- persistent `/data` volume per instance;
- shared base/private data overlays;
- Android versions through current modern releases;
- explicit network proxy configuration;
- optional GMS integration;
- ADB-based automation access.

Potential advantage:
- avoids the full VM-style standard emulator topology and may fit a pooled Linux server more naturally.

Important caveats:
- redroid requires Linux kernel features and commonly privileged containers;
- GMS is optional/integrated separately;
- public docs do not provide a trustworthy per-instance RAM figure suitable for this decision;
- Instagram app compatibility, session trust and restriction behavior on redroid are unqualified;
- using a containerized Android environment is not equivalent to proof that Instagram sees a normal physical phone.

Disposition: credible Android infrastructure challenger for later QA/resource benchmarking, not a production selection.

## 5. Browser vs Android — evidence matrix

| Dimension | Persistent Chrome | Standard Android Emulator | redroid-style Android |
| --- | --- | --- | --- |
| Customer online required | No | No | No |
| Persistent account state | user-data directory | AVD data/snapshot | persistent /data volume |
| On-demand execution | Yes | Yes via boot/snapshot | Yes via container lifecycle |
| One permanent runtime/account | Not required | Not required | Not required |
| Explicit documented RAM floor | None published for this workload | 1536 MB guest RAM + overhead | no trustworthy figure found |
| State invalidation on runtime update | Browser/profile compatibility must be tested | snapshots explicitly invalidated by some emulator/system/AVD updates | data/runtime compatibility must be tested |
| UI locator surface | third-party DOM/ARIA | native resource/accessibility/text | same native UI layer |
| Runtime layers | Chrome + Playwright | Android + emulator + ADB + Appium + UIA2 + app | Linux kernel + container + Android + ADB + Appium + app |
| Modern real platform implementation | modern Headless is real Chrome implementation | official Instagram APK on virtual Android | official APK can run if compatible, Android runtime is third-party |
| Account-safety winner proven? | No | No | No |

## 6. What can be concluded on resources now

### Standard Android Emulator

It has the clearest documented resource floor: 1.5 GB guest RAM per active AVD before overhead. Therefore a ten-concurrent-AVD design is inconsistent with the low-cost Phase-1 goal unless a measured account-safety advantage later justifies it.

One or two active AVD slots remain plausible.

### Browser

It has no comparable published fixed RAM allocation and can be shut down completely between actions while retaining the profile directory. This makes it structurally compatible with a very small serialized worker pool.

However no exact Browser-vs-Android RAM ratio is claimed until the same server performs a controlled benchmark.

### redroid

It is structurally promising for density because it is containerized Android with persistent data volumes/overlay support, but resource density and Instagram compatibility remain measurement gates.

## 7. Reliability / maintenance conclusion

### Browser strengths
- fewer runtime layers;
- direct persistent profile;
- quick process start/stop model;
- modern Headless is the real Chrome implementation;
- easy server/container deployment.

### Browser liabilities
- Instagram Web DOM/UI is third-party and can change;
- browser profile compatibility and Chrome updates must be managed;
- no evidence yet that browser automation has lower account risk than private-mobile or official-app Android.

### Android strengths
- exercises the official Instagram Android application UI;
- device/app session state can persist;
- native locators can use resource/accessibility identifiers;
- standard emulator snapshots are a mature Android testing facility.

### Android liabilities
- more runtime/lifecycle layers;
- standard AVD has a material guest-RAM floor;
- snapshot invalidation after emulator/system/AVD changes is explicitly documented;
- GMS/app lifecycle and ADB/Appium add operations;
- no evidence that running the official app inside an emulator/container yields a lower restriction rate than Browser/private-mobile.

## 8. Phase-1 topology candidates to benchmark later

### Browser
```text
10 encrypted profiles on disk
10 pinned network-route records
1-2 Chrome worker slots
queue -> profile lease -> launch -> action/readback -> close
```

### Standard Android
```text
10 isolated AVD/data states on disk
10 pinned network-route records
1 Android emulator slot initially, optionally 2
queue -> AVD/account lease -> snapshot/boot -> action/readback -> save/stop
```

### redroid
```text
shared Android base image
10 private /data or overlay states
10 pinned network-route records
1-2 active containers
queue -> data lease -> container start -> action/readback -> stop
```

## 9. RS4 decision

Research alone does not justify declaring Android safer merely because it drives the official app.

For the next controlled comparison:
1. Persistent modern Chrome must be a first-class candidate, not contingency-only.
2. Standard Android official-app automation remains the safety-reference candidate but should use one serialized worker slot first, not ten emulators.
3. redroid is worth a non-Instagram infrastructure benchmark as a possible lower-density-cost Android host before considering it for account QA.
4. Private-mobile from RS2 remains the lightest backend-native architecture candidate.

Before production selection, the top candidates must be measured on the same machine/network assumptions for:
- cold/warm start;
- RAM/CPU active and after close;
- state/session restart persistence;
- action latency/read-back;
- maintenance breakage;
- challenge/restriction behavior on authorized QA accounts.

No account-safety winner is selected by RS4.
