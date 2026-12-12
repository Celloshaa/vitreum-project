# Vitreum GAP-009 — Android vs Browser Decision Plan

Date: 2026-11-26
Status: STRUCTURAL / TWO-FAMILY DECISION EVIDENCE; **practical experiment order is superseded by `VITREUM_GAP009_SHORTEST_PATH_ACCOUNT_SAFETY_QA_2026-11-30.md`.**
Scope: unsupported Community writes only. This document supersedes earlier GAP-009 shortlist/routing conclusions where they conflict.
Preserve this document for Android-vs-Browser structural questions and historical evidence. Do not execute its broad parallel qualification checklist as the current next-work order.

Current Gate 0 evidence:
- `VITREUM_GAP009_GATE0_PROVIDER_RESEARCH_2026-11-26.md` — public provider/API/pricing/runtime research and local no-Instagram Chrome baseline.
- `VITREUM_GAP009_GATE0_LIVE_PROVIDER_TRIALS_2026-11-26.md` — live no-spend provider-account/trial evidence and exact current blockers. Where live provider behavior differs from public trial/pricing claims, the live-trial report controls operational next steps.

## 1. Decision boundary

Zernio/Meta official routes remain mandatory for every supported Admin, Coach, Content, DM, publishing, analytics and engagement capability.

This plan applies only to mandatory Community writes whose official route remains unavailable or unqualified:
- FOLLOW / UNFOLLOW relevant external Instagram accounts;
- LIKE external posts/reels/carousels;
- contextual COMMENT on relevant external content;
- LIKE external comments/replies where still required and unsupported officially.

The fallback remains narrow and must never replace an official route that is available.

## 2. Binding priorities

1. maximum practical customer-account safety;
2. lowest practical total cost for about 10 customer businesses;
3. autonomous one-time onboarding/reconnect UX;
4. operational simplicity and maintainability.

No candidate may be described as ban-proof or challenge-proof. Short QA proves function, not long-term safety.

## 3. Production shortlist — exactly two contenders

### A — Persistent Cloud Android using the official Instagram app

Target topology now has two Android sub-topologies to compare: **A1 — up to 10 persistent cloud-Android identities, one per customer Instagram account, with only 1–2 runtime slots active at a time**; and **A2 — the older low-fixed-cost reference of two VMOS V08 environments, each holding up to five Instagram accounts through Instagram's official account switching**. The dedicated-identity usage-billed topology is now the preferred safety baseline because persistent identity does not require always-on compute. Current economics authority: `VITREUM_GAP009_COST_PROVIDER_FILTER_2026-11-26.md`.

Meta/Instagram officially supports adding and switching between up to five Instagram accounts in the app without repeated logout/login. Meta has also described maintaining multiple Instagram accounts as normal/intended platform use.

Primary evidence:
- https://www.facebook.com/business/news/instagram/como-adicionar-e-trocar-de-contas-no-instagram/
- https://committees.parliament.uk/publications/53366/documents/298493/default/

Important limitation: official multi-account support does not prove that five unrelated customer accounts on one cloud device have zero cross-account correlation or enforcement risk.

Required execution flow:
Coach -> typed ActionPlan -> select Cloud Android cohort -> power on if needed -> select exact Instagram account -> verify expected identity immediately before write -> deterministic action -> read-back/idempotency/cleanup -> next queued account/action -> power off when empty.

The customer performs one-time login/2FA through a remote interactive cloud-Android session. Vitreum must not retain reusable plaintext Instagram password/OTP after onboarding.

### B — Persistent Browser profile per customer account

Target topology: ten distinct persistent browser profiles, with only one or two active Chrome/browser runtime slots. Each profile keeps its own cookies, storage, session and intended network identity and remains dormant when unused.

Requirements:
- persistent real Chrome/Chromium profile, not disposable sessions;
- encrypted durable profile/session state;
- exact expected-account check before every write;
- one-time remote login/2FA, then autonomous server-side operation;
- Playwright/CDP or equivalent deterministic automation;
- restart/session persistence;
- no customer device/browser online dependency;
- challenge/login/restriction/ambiguous-write => hard stop.

Official technical references:
- https://playwright.dev/docs/api/class-browsertype
- https://developer.chrome.com/docs/chromium/headless

Modern Chrome headless uses the same Chrome implementation as regular Chrome; headless-vs-headed alone is not the safety decision. Relevant variables are profile/session continuity, network continuity, automation behavior, interaction pattern, account history and workload.

## 4. Explicitly removed from the active production path

- private-mobile APIs such as instagrapi/aiograpi;
- direct private Web/GraphQL Instagram endpoints;
- physical-device production farms;
- Android/iOS runtime on the customer's own device;
- Android Multi-User / ten secondary users in one Android runtime;
- ten permanently running Android VMs or one always-on runtime per customer as the default cost model.

**Dedicated persistent Cloud Android identity per customer is not removed.** It is active Android sub-topology **A1**: up to 10 durable account-isolated Android identities, with only 1–2 runtime slots active at a time. Persistent identity must not be confused with always-on compute. **A2** — two VMOS V08 devices with up to five accounts each — remains only the low-fixed-cost comparison/reference inside the Android branch. The Android-vs-Browser production decision remains open.

Historical private-mobile, Multi-User and physical-device research remains evidence/history only and must not be treated as current execution authority.

## 5. Safety evidence model

A short test can prove startup, login persistence, exact identity checks, action correctness, read-back/idempotency and measured cost. It cannot prove Meta will never later challenge/restrict an account.

Final selection therefore combines:
- official platform evidence;
- structural isolation/shared-state analysis;
- long-lived project/operator evidence;
- provider documentation for exact API/pricing/limits;
- conflicting community evidence retained as anecdote, not proof;
- longitudinal pilot evidence after functional qualification.

Evidence priority: official platform docs > long-lived open-source project evidence > independent measurements > vendor exact API/pricing docs > operator/community reports > vendor anti-ban marketing.

## 6. Android research questions that still matter

1. Provider choice for A1 dedicated identities: MoreLogin vs PhoneGrid vs Multilogin; VMOS V08 remains the A2 fixed-cost reference.
2. Exact 10-customer TCO at 3/5/10 active minutes per account/day, with base plan, runtime, idle-storage and network costs separated.
3. Backend API: create/start/stop/status, remote UI, ADB/Appium/UIAutomator2 control, app lifecycle, screenshot/touch.
4. Cold-start, warm-start and stop -> Instagram-ready latency.
5. Persistence of Instagram app/login/device state across normal provider stop/start.
6. Remote customer login/2FA UX without retaining plaintext credentials.
7. Exact expected-account verification before every write; for the A2 2x5 reference also measure account-switch latency/wrong-account prevention.
8. Stable network route behavior and ability to quarantine on unexpected egress change.
9. Longitudinal evidence for the chosen topology; do not infer long-term account safety from a short two-account functional test.

## 7. Browser research questions that still matter

The current Browser shortlist and live-test order are controlled by `VITREUM_GAP009_COST_PROVIDER_FILTER_2026-11-26.md` and the later Browser deep-qualification addendum in `VITREUM_GAP009_GATE0_LIVE_PROVIDER_TRIALS_2026-11-26.md`:

1. **Kernel** — first live managed test: persistent profile per account, stealth/managed auth, same-profile two-session fingerprint and network continuity.
2. **Hyperbrowser** — finish the already-created free account/runtime test: a real cloud Chrome session ran successfully with standard Stealth, but the same-profile two-session test remains incomplete; proxy/OS selection are paid and Ultra Stealth is Enterprise.
3. **Browserbase** — free Context/Identity test only after the owner completes its human reCAPTCHA.
4. **Browserless** — free Authenticated Profile test via email OTP; Google OAuth did not establish the cloud dashboard session in the Developer Browser.
5. **Self-hosted persistent Chrome** — low-compute control; must still qualify N1/N2 networking, fingerprint consistency, profile recovery and operator TCO.
6. **Browser Use Cloud** — research-only/low priority unless a per-profile stable fingerprint can be proven; current anti-detect material emphasizes per-session fingerprint randomization, which is not automatically suitable for a long-lived signed-in account.

GoLogin is deprioritized because its authenticated trial required paid Cloud Launch/full API despite public free-run marketing. MoreLogin remains blocked on existing-account/application access. Multilogin remains a hybrid/profile reference because browser launch still requires a local agent/launcher.

For every managed candidate that advances, verify:
- API availability on the exact free/paid plan and backend control without a customer desktop client;
- durable profile/session storage and encrypted recovery/export;
- same-profile reuse across two independent sessions;
- cookies/localStorage/IndexedDB continuity;
- browser/device signals across sessions: webdriver, UA/UA-CH, platform, language, timezone, screen/DPR, hardwareConcurrency/deviceMemory, Canvas and WebGL;
- IP/ASN/country continuity and explicit N1 cohort-shared vs N2 per-account cost;
- cold/warm startup, concurrency, remote Live View/login/2FA UX and exact 10-profile TCO;
- real Instagram Web functional parity only after Gate 0 passes and the owner authorizes QA.

A generic stealth score or per-session fingerprint randomization is not a substitute for stable identity continuity.

## 8. Self-hosted Browser — sub-option of Browser only

Research only if it can materially beat managed Browser after network and operations are counted.

Measure:
- existing host capacity for one to two active Chrome slots;
- cold/warm startup;
- profile storage/backup/encryption/recovery;
- Chrome/Playwright update and selector maintenance burden;
- network cost;
- actual operator effort.

Do not prefer self-hosting merely because local compute is cheap.

## 9. Network identity remains an explicit research variable

Do not assume either one proxy/IP per account or one route per five accounts. Persistent account identity and network topology are separate variables.

Compare the same two network models for **both Android and Browser**:
- **N1 — cohort-shared stable egress:** a small cohort (up to about five accounts) shares one stable route, only if the structural/account-safety evidence supports that correlation.
- **N2 — per-account stable egress:** each customer account is bound to its own stable ISP/static-residential route.

For Android, evaluate N1/N2 against both A1 (10 persistent account-isolated Android identities with 1–2 active runtime slots) and the A2 VMOS V08 2x5 cost reference. For Browser, evaluate N1/N2 against 10 durable profiles with 1–2 active browser runtime slots.

Record the actual public IP, ASN, country/region and route persistence across normal stop/start; separate provider-provided egress from external proxy cost. Cloudflare Free does not provide exclusive stable per-account public egress.

Never auto-rotate, change country or silently migrate network identity after an Instagram restriction. Route failure or unexpected egress change => pause/quarantine and require explicit review.

## 10. Cloudflare conclusion

No current free Cloudflare architecture found in official documentation provides a unique stable per-account public egress identity.

Current official findings:
- default Zero Trust/WARP egress uses source-IP space shared across Zero Trust accounts;
- Dedicated Egress IPs are an Enterprise add-on;
- Source IP Anchoring can preserve an external ISP/cloud egress, but that external address remains the real egress identity;
- Workers VPC/Gateway does not turn free Cloudflare into exclusive per-account public egress.

References:
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/dedicated-egress-ips/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/egress-cloudflared/
- https://developers.cloudflare.com/workers-vpc/

Therefore self-hosted Browser is not justified by a claim of free Cloudflare per-account IPs. Reopen this only if Cloudflare's official product changes.

## 11. Historical public price snapshot — Android

The figures below preserve the initial public-document research snapshot. For the current provider order, latest trial entitlements, exact cost assumptions and 10-customer TCO, use `VITREUM_GAP009_COST_PROVIDER_FILTER_2026-11-26.md`; do not treat this historical snapshot as the current test ranking.

### VMOS Cloud
- new-user trial device;
- PAYG about $0.005–0.006/min in differing current official pages;
- fixed examples: V08 $4.99/month, V06 $6.99, V04 $8.99, V03 $10.99;
- example Zone-A standard static ISP IP about $2.29/IP/month where suitable/available;
- broad OpenAPI and remote-control surfaces.

References:
- https://cloud.vmoscloud.com/vmoscloud/doc/en/system/billing.html
- https://www.vmoscloud.com/help/how-to-buy-cloud-phone-on-vmoscloud.html
- https://cloud.vmoscloud.com/vmoscloud/doc/en/server/OpenAPI.html

Two V08 devices = $9.98/month. Two example $2.29 ISP routes = $4.58/month. Rough raw planning base = $14.56/month before taxes/other service. This is arithmetic planning, not a safety recommendation.

### DuoPlus
Free trial, API/ADB/RPA and aggressive public promotional/startup pricing. Public pricing/help semantics are not fully consistent, so trial/checkout must establish the real recurring two-device price, API availability, startup, persistence and network behavior.

References:
- https://www.duoplus.net/pricing/
- https://help.duoplus.net/docs/Introduction
- https://help.duoplus.net/docs/execute-the-adb-command

### MoreLogin Cloud Phone
- about $0.006/min;
- roughly $23–25/30-day fixed phone;
- 100 free Cloud Phone minutes for new users;
- same provider also exposes Cloud Browser APIs, making it a useful Android-vs-Browser A/B laboratory.

References:
- https://www.morelogin.com/pricing
- https://www.morelogin.com/developers
- https://guide.morelogin.com/api-reference/cloud-phone

Two fixed phones are roughly $46–50/month before network. PAYG can be cheaper for low daily runtime and must be evaluated using measured startup/action minutes.

## 12. Historical public price snapshot — Browser

The figures below preserve the initial public-document research snapshot. The current Browser shortlist and live entitlements are controlled by `VITREUM_GAP009_COST_PROVIDER_FILTER_2026-11-26.md` and `VITREUM_GAP009_GATE0_LIVE_PROVIDER_TRIALS_2026-11-26.md`; in particular, the authenticated GoLogin trial required a paid plan for Cloud Launch/full API, while Hyperbrowser free runtime has already been launched successfully.

### GoLogin Cloud Browser
Current public material advertises persistent cloud Chrome, CDP/Playwright/Puppeteer, Live View, free trial runs, Professional around $4.50/month with 50 browser hours/1 parallel, Business around $8/month with 100 hours/2 parallel, and dedicated static IP around $5/IP/month.

References:
- https://gologin.com/cloud-browser/
- https://gologin.com/pricing
- https://gologin.com/proxies/

If ten dedicated IPs are actually required, network alone is about $50/month. If provider-assigned persistent profile IPs remain stable enough without dedicated-IP purchase, cost may remain near plan + traffic. Trial must verify this.

### Multilogin
Current public example: Pro10 around $11/month, 10 browser/mobile profiles, proxy allowance and API; browser profiles do not consume mobile minutes. Static ISP pricing is around $4.99/IP/30 days where plan-eligible.

References:
- https://multilogin.com/pricing/
- https://multilogin.com/help/choose-profile-type/
- https://multilogin.com/help/multiple-accounts-best-practices/

### MoreLogin Browser
Browser Pro10 public reference is around $9/month, with lower promotional/annual figures sometimes shown. Cloud Browser runtime is billed in credits; public material states 0.6 credits/min, but exact current dollar-per-credit conversion is not sufficiently clear for a frozen TCO. Trial/dashboard observation is required.

References:
- https://www.morelogin.com/pricing
- https://support.morelogin.com/en/articles/16244845-cloud-browser
- https://guide.morelogin.com/api-reference/browser

## 13. Ten-customer cost formulas

Android:
A1 dedicated usage-billed identities = up to 10 persistent cloud-phone profiles + 1–2 active runtime slots + network routes + base/API fees + runtime/idle-storage where applicable. A2 reference = 2 VMOS V08 devices + 2 stable cohort routes + fixed device rental. Compare both; do not assume either wins.

Browser managed:
10 persistent profiles + 1–2 active runtime slots + N1 two cohort routes OR N2 ten per-account routes + runtime/API fees.

Browser self-hosted:
incremental server compute/storage + Chrome operations/maintenance + N1 or N2 network.

Do not compare Android with shared network against Browser with ten dedicated IPs without explicitly labeling the extra isolation/cost.

## 14. Common functional qualification

Gate 0, no Instagram touch: API availability, cold/warm startup, start/stop, dummy persistence, resource footprint where measurable, network/egress, remote-login feasibility and exact billing.

Gate 1: one-time login/2FA, exact identity, no retained plaintext password/OTP, full stop/restart and session persistence.

Gate 2 Android: switch the two authorized QA accounts inside the same official Instagram app and prove exact identity immediately before every write. Gate 2 Browser: separate QA profiles and prove no cookie/storage/profile leakage.

Gates 3–5: controlled FOLLOW, LIKE and COMMENT on QA-owned/authorized targets, plus comment-like if still product-required and unsupported officially; pre-read, write once, read-back, idempotency and cleanup.

Gate 6: naturally occurring login-required/challenge/checkpoint/wait/feedback/action restriction/unexpected logout/route mismatch/ambiguous mutation => stop/pause; no repeated login, retry loop, proxy rotation, country switch or model workaround.

Gate 7: cold/warm startup, account/profile switching, action latency, queued ten-customer elapsed time, paid runtime, state storage, recovery steps and current provider/network monthly cost.

## 15. Longitudinal qualification

After functional qualification, observe a stable low-volume pilot with persistent identities/routes, repeated stop/start, app/browser updates, session aging, natural challenge/restriction/login-required events, recovery burden, wrong-account/cross-profile incidents and automation breakage.

Final reporting must separate official/platform evidence, structural risk, project/community evidence, short QA and longitudinal pilot evidence.

## 16. Decision rule

1. Reject any contender that fails identity isolation, durable session, hard-stop, deterministic read-back/idempotency or practical autonomous onboarding.
2. Compare structural safety: official Android app + official multi-account behavior versus Browser per-account isolation and persistent real Chrome.
3. Weigh project/community/longitudinal evidence without turning anecdotes into proof.
4. Compare measured ten-customer TCO and startup/latency.
5. Compare operations and vendor lock-in.
6. If neither reaches an acceptable risk threshold, choose NO_FALLBACK rather than reintroducing private APIs.

## 17. Finite remaining research checklist

Android: MoreLogin vs PhoneGrid vs Multilogin dedicated identities; VMOS V08 2x5 reference; exact base/runtime/network price; API/ADB; startup; stop billing/storage; per-account app/session persistence; remote login; route stability; support/reliability.

Browser historical checklist: managed-provider items (Kernel / Hyperbrowser / Browserbase / Browserless) are retained only as fallback evidence. Current practical order is self-hosted B1 Browser + static ISP from `VITREUM_GAP009_SHORTEST_PATH_ACCOUNT_SAFETY_QA_2026-11-30.md`; reopen managed providers only after a demonstrated self-hosted requirement failure.

Self-hosted Browser: actual compute/ops TCO; profile backup/encryption/recovery; N1/N2 network; stable fingerprint; whether it materially beats managed Browser.

Cloudflare: reopen only if official docs add a free feature providing stable exclusive per-account public egress.

## 18. Shrimp authority mapping

The active GAP-009 graph is exactly:
- **R1A — Android:** `779da979-2840-4e32-9416-16f31d7bcc26`, comparing A1 (up to 10 persistent account-isolated cloud-Android identities with 1–2 active runtimes) against A2 (two VMOS V08 devices, up to five accounts each, fixed-cost reference).
- **R4 — Browser:** `6ce5b5c6-3dc2-4552-a602-1b51e3f1b720`, one durable Browser profile per customer account with 1–2 active runtimes.
- **R3 — final selection/freeze:** `e26bad10-0d65-4ce5-8fdd-50b34a932fcb`, pending and dependent only on R1A + R4.

The former private-mobile R2 is removed from the active task graph. The former physical/standard Android R1 is not the current Android task. Their qualification reports remain historical evidence only. Phase 1H remains pending/blocked on R3.