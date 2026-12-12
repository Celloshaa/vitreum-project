# Vitreum GAP-009 — Production Fallback Decision Dossier and Controlled QA Plan

Date: 2026-11-26
Status: RESEARCH SYNTHESIS COMPLETE; production actuator NOT selected. Live qualification requires owner approval of this dossier.

## 1. Decision problem

Vitreum is a multi-tenant autonomous social-account management SaaS. Zernio remains the official Instagram transport for capabilities it actually supports.

GAP-009 is limited to mandatory Community writes that are not currently available through the qualified official route:
- qualified FOLLOW / UNFOLLOW of external accounts;
- external post/reel/carousel LIKE where the official capability is unavailable;
- external comment/reply LIKE where the official capability is unavailable;
- contextual COMMENT on arbitrary third-party content where the official route remains unqualified.

The fallback must not become a second general Instagram architecture. It exists only for these missing writes.

## 2. Binding product constraints

1. **Account safety first.**
2. **Customer performs one-time activation/login/2FA when needed; routine operation is autonomous.**
3. **Low fixed infrastructure/network cost for about 10 customer businesses.**
4. **Operational simplicity after the first three constraints.**
5. Shared/on-demand compute is preferred; one permanent browser/VM/emulator/worker per customer is rejected by default.
6. Session/device/browser/network identity is account-scoped even when compute is shared.
7. Any challenge/checkpoint/restriction/wait/feedback/login-required signal hard-stops writes.
8. No automatic fresh-login loop, no proxy rotation on Instagram failure, no model-driven workaround.
9. No candidate may be described as ban-safe; research cannot prove that.

## 3. Evidence base

### Official-coverage freshness
- `VITREUM_GAP009_OFFICIAL_COVERAGE_REFRESH.md`
- Result: no material same-day official change removed the known GAP-009 need.

### Private/mobile ecosystem
- `VITREUM_GAP009_PRIVATE_MOBILE_ECOSYSTEM_RESEARCH.md`
- Primary baseline: instagrapi.
- Async challenger: aiograpi.
- aiograpi-rest: optional process-boundary reference only.
- stale/weakly maintained public alternatives rejected.
- No private client has proven zero restriction risk.

### Network / IP / account route
- `VITREUM_GAP009_NETWORK_ACCOUNT_SAFETY_RESEARCH.md`
- Default Cloudflare WARP is shared Cloudflare egress, not a dedicated per-account Instagram identity.
- Public Unipile documentation demonstrates a comparable multi-account product pattern: account-scoped proxies, country affinity, custom proxy support and explicit proxy failure behavior.
- Current directly purchasable dedicated ISP/static-residential examples put ten persistent IPs in the low tens of USD/month; one observed 10-IP plan is about $29/month.
- Dedicated mobile is far more expensive; one current offer starts around $130/account/month.
- Primary QA network candidate: one pinned dedicated static ISP/static-residential route per fallback-enabled account.

### Browser vs Android
- `VITREUM_GAP009_BROWSER_VS_ANDROID_RESEARCH.md`
- Persistent modern Chrome can keep per-account profiles on disk and launch only on demand.
- Modern Chrome Headless uses the same Chrome implementation as headful Chrome.
- Standard Android Emulator has a documented 1536 MB minimum guest-RAM allocation per active AVD before host/app/Appium overhead.
- Android snapshots preserve app/device state but are memory-intensive and can be invalidated by emulator/system/AVD changes.
- redroid is a credible containerized Android infrastructure challenger but its resource density and Instagram behavior remain unqualified.
- No evidence proves Android/emulator safer than Browser/private-mobile.

### Autonomous onboarding/session custody
- `VITREUM_GAP009_AUTONOMOUS_ONBOARDING_RESEARCH.md`
- Private-mobile, persistent Browser and official-app Android can all support one-time customer activation followed by autonomous server-side routine actions.
- None retains plaintext password/OTP.
- Browser/Android avoid application-level password parsing, but credential input still transits Vitreum-controlled runtime infrastructure during remote bootstrap.
- Durable session/profile/device state is itself a credential and must be encrypted/tenant-scoped.

## 4. Current production contenders

### Contender P — Narrow private-mobile

Engine:
- instagrapi baseline;
- aiograpi may replace it only after exact parity/resource validation.

Production shape:
```text
shared Python worker pool
  -> per-account execution lease
  -> encrypted saved private-mobile session/device state
  -> pinned dedicated ISP/static-residential route
  -> NarrowFallbackAdapter
  -> deterministic read-back
```

Evidence-supported strengths:
- existing Vitreum `NarrowFallbackAdapter` and 10 focused no-network tests;
- exact required action surfaces exist;
- explicit saved-session/device settings;
- typed restriction/login errors;
- existing local idle worker measurement: ~45.66 MB Working Set / ~38.41 MB Private memory.

Unresolved production risk:
- unofficial private-mobile protocol;
- actual challenge/restriction incidence on Vitreum's workload is unknown;
- one-time bootstrap handles Instagram password/2FA transiently in Vitreum application logic.

Disposition: **PRIMARY PRODUCTION CONTENDER #1**.

### Contender B — Persistent modern Chrome

Production shape:
```text
10 encrypted browser profiles on disk
  + 10 pinned network routes
  -> 1-2 shared Chrome worker slots
  -> lease profile
  -> launch persistent Chrome
  -> deterministic UI action/read-back
  -> close Chrome
```

Evidence-supported strengths:
- no permanent browser per account;
- real modern Chrome implementation in headless mode;
- persistent cookie/local-storage profile across restarts;
- fewer runtime layers than Android;
- one-time remote login flow can keep password parsing out of Vitreum business logic.

Unresolved production risk:
- Instagram Web DOM/ARIA changes;
- exact active RAM/CPU/start latency not yet measured;
- actual session/challenge/restriction behavior on Vitreum workload unknown;
- secure remote-login bootstrap must be implemented/qualified.

Disposition: **PRIMARY PRODUCTION CONTENDER #2**.

### Benchmark A — Official Instagram Android app

Production-shaped benchmark:
```text
isolated per-account Android state on disk
  + pinned network route
  -> 1 shared emulator slot initially
  -> official Instagram app
  -> Appium/UiAutomator2
```

Evidence-supported strengths:
- official Instagram Android app UI;
- durable app/device state possible;
- deterministic native UI automation.

Costs/unknowns:
- standard emulator minimum 1536 MB guest RAM per active AVD before overhead;
- additional emulator/ADB/Appium/GMS/app/snapshot lifecycle;
- session state is more operationally complex;
- no evidence yet that an emulated official app materially reduces restriction/challenge risk.

Disposition: **SAFETY/BEHAVIOR BENCHMARK, not preferred production topology unless live evidence demonstrates a material account-safety advantage.**

redroid remains an infrastructure challenger for later non-account density testing, not a current Instagram production candidate.

## 5. Why the shortlist is P + B, not P + Android

The binding order is safety -> autonomous UX -> 10-customer cost -> operations.

Research cannot rank safety because no candidate has comparable live account evidence.

On the remaining evidence:
- private-mobile has the lightest measured worker footprint and simplest backend shape;
- Browser is on-demand, persistent and avoids an Android guest OS/runtime stack;
- standard Android has a documented 1.5 GB guest-RAM floor and more lifecycle components.

Therefore Browser deserves direct live qualification before accepting Android's higher runtime/operations cost.

Android stays in the matrix specifically because it is the closest server-side benchmark to the official-app interaction model. If its measured account-safety behavior is materially better, the higher cost can be justified. Without that evidence, it should not win merely because the app is official.

## 6. Common network strategy for fair QA

Do not compare actuator and network topology at the same time.

For the principal live comparison:
1. provision dedicated static ISP/static-residential routes from one selected provider;
2. assign one stable route to each authorized QA Instagram identity;
3. establish each candidate's fallback session/profile on its assigned route;
4. preserve country/geography and route through restarts;
5. do not rotate on Instagram failure;
6. use route migration only as explicit operator recovery, outside the candidate comparison.

If two candidates for the same QA account cannot share the same exact IP without invalidating the comparison/session model, use equivalent dedicated routes from the same provider/country and record the difference. Do not silently switch one candidate between networks.

Network cost reference:
- current 10-IP dedicated ISP example: approximately $29/month.
- this is network-only; shared server cost remains separate.

## 7. Current 10-customer cost/resource view

### Fixed network
Primary QA/production hypothesis:
- 10 dedicated static ISP routes: low tens of USD/month; current example ~$29/month.

### Private-mobile compute
Measured idle single worker:
- ~45.66 MB Working Set;
- ~38.41 MB Private memory.

Active-action RAM/CPU/latency still must be measured.

### Browser compute
No authoritative fixed RAM figure exists for one Instagram profile.
A profile can remain on disk while the browser process is off.
One/two active slots are the relevant topology; benchmark required before sizing the VPS.

### Android compute
Standard AVD:
- minimum 1536 MB configured guest RAM per active emulator, plus host/app/Appium overhead.
- one serialized active slot is plausible;
- ten concurrent standard AVDs are not the intended Phase-1 design.

### Server price

No exact VPS size or monthly compute price is frozen before the same-machine resource benchmark. Quoting a server plan before measuring Browser/private-mobile active footprint would create false precision.

## 8. Deterministic routing in the implemented product

There is no runtime discovery of new Zernio endpoints.

A deployed Vitreum version contains adapters for capabilities engineers have implemented and tested.

For the current release:
```text
typed ActionIntent
  -> if this deployed official adapter supports the action for this account:
       Zernio
     else if Advanced Community Actions enabled
          and selected fallback state is healthy:
       selected GAP-009 fallback adapter
     else:
       unavailable / NO_ACTION
```

If Zernio later adds a useful capability:
1. engineering reviews the documented contract;
2. implements the adapter;
3. tests/qualifies it;
4. deploys a new Vitreum version;
5. that release routes the action officially and retires the fallback for that capability.

This is ordinary software maintenance, not a research phase or dynamic AI behavior.

## 9. Smallest controlled QA that can make the decision

Only the two owner-authorized QA Instagram accounts may be used.

Do not deliberately provoke security challenges or restrictions.

### Gate 0 — Non-Instagram infrastructure benchmark

No Instagram login/action.

Private-mobile:
- cold process start;
- idle RAM/CPU;
- load encrypted dummy/session-state path;
- shutdown.

Browser:
- cold Chrome start;
- persistent profile open/close;
- one/two worker slots;
- RAM/CPU/process count;
- startup/shutdown latency.

Android benchmark:
- one standard AVD Quick Boot/snapshot slot;
- Appium + emulator RAM/CPU;
- start/stop latency.
- optional redroid non-Instagram density benchmark only if easy to isolate.

Purpose:
- remove any architecture that already violates the shared low-cost server constraint before touching Instagram.

### Gate 1 — One-time bootstrap + session persistence

For each primary contender P and B:
1. bind the account to its pinned route before login;
2. customer completes one-time login/2FA;
3. validate exact expected QA identity;
4. persist encrypted state;
5. stop the whole worker/browser;
6. restart;
7. verify identity/session without password/OTP;
8. repeat after host/process restart where practical.

Android R1 may run the same gate as benchmark after USB debugging is authorized.

Reject candidate if:
- it requires routine fresh login;
- identity cannot be reliably checked;
- state cannot survive restart;
- recovery requires silent route churn.

### Gate 2 — FOLLOW

Controlled only between `vitreum_1` and `vitreum_2`.

For each candidate:
1. read friendship state;
2. issue one Follow only if absent;
3. read back;
4. repeat same command and prove no duplicate mutation;
5. cleanup with Unfollow if required;
6. read back cleanup.

Capture:
- latency;
- network route;
- RAM/CPU;
- response/UI state;
- any warning/challenge/restriction signal.

### Gate 3 — LIKE

Use only media owned by one authorized QA account and act from the other.

1. read current like state;
2. Like if absent;
3. read back;
4. repeat same command / prove idempotent behavior;
5. Unlike cleanup;
6. read back.

### Gate 4 — contextual COMMENT

Use only QA-owned media.

1. deterministic approved test comment text;
2. pre-read for duplicate;
3. post once;
4. read back exact actor/text/comment ID;
5. delete cleanup;
6. prove deletion.

No model improvisation during execution.

### Gate 5 — restart/recovery

After successful writes:
- stop candidate runtime completely;
- restart from durable state and same route;
- validate identity/session;
- perform a non-write read;
- no fresh login.

### Gate 6 — restriction handling

Do not intentionally cause a challenge.

If any of the following occurs naturally:
- login required;
- checkpoint/challenge;
- wait/feedback/action restriction;
- account warning;
- unexpected identity;
- ambiguous write result;

then candidate must:
- stop/pause writes;
- preserve typed state;
- not rotate IP;
- not repeat login/action;
- require operator/customer recovery where necessary.

Failure to hard-stop = automatic rejection.

### Gate 7 — resource and operational measurement

For each candidate measure on the same host class:
- idle with no active account runtime;
- one active account;
- two active accounts if supported;
- CPU peak/average during action;
- RAM/private/working set;
- process count;
- cold/warm start latency;
- action latency;
- durable state disk size;
- shutdown/restart behavior;
- operator steps required after ordinary restart.

## 10. Decision gates

A candidate cannot be selected if any hard gate fails.

### Hard safety gates
- wrong-account/tenant possibility;
- duplicate mutation not prevented/read back;
- automatic retry/login/proxy rotation after restriction signal;
- session cannot remain bound to intended account/network state;
- credentials/session exposed in logs/docs/model context;
- repeated routine reauthentication required;
- challenge/restriction signal ignored.

### Product UX gates
- routine customer device/browser must remain online;
- ordinary Follow/Like/Comment requires customer confirmation;
- reconnect flow needed on every worker restart.

### Cost/operations gates
- requires permanent compute per customer without measured safety justification;
- resource footprint cannot support ~10 customers with queued/serialized execution on a practical shared server;
- recurring network/compute cost materially exceeds the alternatives without measured safety benefit.

## 11. How the final selection will be made

Do not assign fake numeric safety scores.

For each candidate record:
- safety gate pass/fail;
- observable challenge/restriction events;
- restart/session success;
- customer interactions required;
- active/idle resources;
- estimated 10-customer server/network topology;
- operational recovery steps.

Decision order:
1. remove any safety-gate failure;
2. among remaining candidates, prefer lower customer reauthentication/activation burden;
3. among remaining candidates, prefer the smallest practical fixed infrastructure/network cost;
4. then prefer simpler operations/maintenance.

If Android demonstrates a material safety advantage over P/B, its higher runtime cost can be justified.
If no such advantage appears, Android's extra runtime layers/resource floor count against it.

## 12. Shrimp plan correction required before live QA

The previous R1/R2/R3 plan was created before Browser was reopened as a first-class contender.

It should be corrected to:
- R1: Android official-app **benchmark qualification**, not assumed primary contender.
- R2: private-mobile primary contender qualification.
- NEW R4: persistent Browser primary contender qualification under the same action/session/network/resource matrix.
- R3: final GAP-009 selection depends on R1 + R2 + R4, and must use this dossier's hard gates and decision order.

Phase 1H remains blocked until R3 completes.

## 13. Production conclusion at research stage

The research-stage architecture is:

```text
Vitreum official action
  -> Zernio

missing mandatory Community write
  -> selected fallback adapter after live qualification
       -> per-account encrypted session/profile/device state
       -> per-account pinned dedicated static ISP/static-residential route
       -> shared/on-demand worker pool
       -> serialized account lease
       -> deterministic read-back/audit
       -> hard-stop on restriction/session-risk signal
```

The two primary production contenders to qualify are:
1. narrow private-mobile;
2. persistent modern Chrome.

Official-app Android remains the safety/behavior benchmark and may become production-selected only if live evidence shows that its additional cost/complexity buys a meaningful safety advantage.

No production actuator is selected yet.
