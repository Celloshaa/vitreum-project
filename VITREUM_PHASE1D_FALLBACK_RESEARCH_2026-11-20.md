# Vitreum Phase 1D — Limited Private/Mobile Fallback Research and 50/100-Customer TCO

Date: 2026-11-20
Scope: Research and architecture selection only. No customer deployment and no private/mobile write was executed in this phase.

## 1. Decision

**Select the maintained instagrapi/aiograpi private-mobile family as the primary candidate for the narrowly isolated fallback.**

For the next live qualification (Phase 1E), use the existing hardened Mode A path with current `instagrapi` first because Vitreum already has live QA evidence and session/device/network pinning around it. Do not change library and account/network identity in the same test.

For a production implementation after live qualification, benchmark current `aiograpi` against the same acceptance set. Its active async runtime is a better natural fit for a small action worker if parity is proven. Do not migrate merely for async ergonomics before equivalence is measured.

**Do not select headless-browser automation as the primary fallback.** Keep it only as a contingency comparison if the private/mobile route loses a required action or becomes operationally less safe.

**Do not select a hosted private-API vendor as the current write executor.** Current hosted/public-data services do not satisfy the required customer-identity write surface, while newer hosted signer/simulator products have weaker procurement maturity, no usable public enterprise price, and additional supplier lock-in.

**Preserve a NO_FALLBACK outcome.** If Phase 1E shows unacceptable challenge/restriction/recovery incidence for an action/account cohort, Vitreum must disable that fallback action rather than force automation.

## 2. Exact fallback boundary

The selected official provider remains Zernio.

The fallback exists only for official gaps such as:
- Instagram Follow / Unfollow;
- arbitrary external top-level Comment when no official path exists;
- Instagram Like / comment-like only while the official Zernio path is unavailable to the relevant customer/account because its current Like surface is limited release/not generally usable.

The fallback must not handle:
- DMs or conversation history;
- comment moderation on the customer's own media when Zernio supports it;
- publishing;
- Stories;
- analytics/insights;
- provider events/webhooks;
- account lifecycle for the official transport;
- scheduling/planning/business knowledge/audit/Coach logic.

Vitreum owns the decision and policy. The fallback is only an execution adapter.

## 3. Historical repository evidence

Existing Mode A live evidence already proved, on authorized QA accounts:
- durable saved-session reuse;
- passwordless restore when the saved session remained trusted;
- media Like;
- external Comment;
- comment Like;
- DM send/read/reply;
- post/Reel/Story publishing;
- realtime Direct MQTT;
- challenge/account-state handling;
- encrypted session and event state;
- device/session/network profile pinning;
- fail-closed behavior on unexpected profile/egress drift.

The historical weakness was not feature coverage. It was account trust/challenge behavior. One QA account entered a verification/suspension state while the other stayed healthy.

Owner update on 2026-11-20: `vitreum_1` has been restored by the owner and is no longer considered retired. This is owner-reported state, not yet a fresh private-session health proof. Phase 1E must validate the existing session/account safely before any fallback write.

## 4. Current ecosystem refresh — 2026-11-20

### 4.1 instagrapi

Current status:
- actively maintained;
- release 3.2.15 published 2026-11-16;
- recent releases contain live-validation notes and current Android/CAA/private-transport fixes;
- broad private-mobile write/read surface;
- saved-session, device, proxy and challenge handling are first-class;
- current best-practices documentation explicitly recommends stable session/device/network identity and, whenever practical, one stable proxy/IP per account.

Important current warning from the project itself:
- private API automation is operationally fragile;
- account trust, proxy reputation, device state, challenges and rate limits can change independently of the library;
- official APIs should remain primary wherever they cover the product requirement.

Assessment: **best proven fit for Phase 1E because Vitreum already has a hardened live implementation around it.**

### 4.2 aiograpi

Current status:
- actively maintained async fork/family;
- PyPI 2.1.19 published 2026-11-19 with verified GitHub Actions provenance;
- supports the private-mobile feature family, saved sessions, challenges and 2FA;
- better concurrency ergonomics for a narrow Python service than a synchronous client.

Assessment: **best production-runtime challenger inside the same family**, but must pass Vitreum action/session/recovery parity before replacing the already-proven instagrapi path.

### 4.3 aiograpi-rest

Current status:
- maintained HTTP wrapper around aiograpi;
- useful when the main application stack should not import Python directly;
- introduces another service/API boundary but does not reduce Instagram account risk.

Assessment: **optional packaging boundary, not a fundamentally safer fallback.** Prefer direct library use in a narrow Python worker unless cross-language separation materially simplifies the product.

### 4.4 Legacy Node/Python clients

The older `dilame/instagram-private-api`, `ping/instagram_private_api`, and similar legacy clients no longer offer a stronger maintenance/risk position than the current instagrapi/aiograpi family.

Assessment: **reject as primary candidate.**

### 4.5 New private-mobile implementations: molkex and igpapi

Current `molkex/instagram-private-api` advertises current Android/iOS protocol emulation, Follow/Unfollow, Like/Comment, session reuse and a managed/local signer. It also explicitly states that anti-abuse/session survival remains the real boundary. Public commercial pricing is not available; higher-volume/private signer arrangements are handled privately.

Current `igpapi` is an actively documented Node simulator with per-account session/seed/proxy isolation and current mobile-protocol modeling. Access requires a licence token; the core package is closed/obfuscated and public pricing is not available.

Assessment:
- technically credible challengers;
- useful for a future escape hatch if instagrapi/aiograpi loses protocol compatibility;
- **not selected now** because Vitreum has no live evidence on them and their licensing/procurement/supplier dependency is currently less transparent.

### 4.6 Hosted/public Instagram APIs

HikerAPI is useful for public Instagram data/discovery and manages its own sessions/throttling, but its current public service does not provide the customer-owned authenticated private write executor Vitreum needs for Follow/Comment/Like.

Assessment: **discovery/data candidate only, not fallback execution.**

### 4.7 Headless browser / Playwright

Headless can execute UI actions but adds:
- browser process memory/CPU;
- DOM/selector maintenance;
- browser-profile/cookie persistence;
- browser automation/fingerprint surface;
- screenshot/navigation/retry complexity;
- no capability advantage for Follow/Comment/Like over a working private-mobile session.

Current Browserless pricing also makes a managed headless fleet materially more expensive than a narrow HTTP/private-mobile worker before proxy cost.

Assessment: **reject as primary fallback.** Retain only as a controlled contingency if a required action becomes unavailable in private-mobile libraries and a browser test proves lower real account risk.

## 5. Selected runtime architecture

```text
Community Coach
  -> CommunityActionIntent
  -> Vitreum policy / authorization / cooldown / evidence gate
  -> Official Zernio adapter if officially executable
  -> otherwise NarrowFallbackAdapter
       -> per-account execution lease
       -> encrypted saved private-mobile session
       -> pinned device/locale/timezone profile
       -> pinned stable per-account egress
       -> one requested LIKE / COMMENT / FOLLOW action
       -> immediate read-back when supported
       -> normalized typed result
  -> audit + outcome
```

### 5.1 On-demand, not always-on

The fallback does not need Mode A's full realtime Admin runtime.

For fallback-enabled accounts:
- persist session/device/network state durably;
- load the account state only for an authorized Community action or health/recovery check;
- serialize fallback writes per account;
- execute the smallest action;
- persist result/read-back;
- release worker state.

This avoids one permanent browser/process per account and keeps Zernio as the only always-on social transport.

### 5.2 Session and secret storage

Treat a reusable private-mobile session as a high-sensitivity credential with broad account authority.

Production requirements:
- envelope-encrypt serialized session/device state with Vitreum-managed KMS/secret-store keys;
- keep proxy credentials separate from session records;
- never persist the Instagram password after successful bootstrap;
- never log password, OTP, sessionid/cookies, authorization headers, challenge payload secrets or proxy credentials;
- store the minimum stable device/network profile needed for identity continuity;
- rotate application/KMS keys without forcing Instagram relogin when technically possible;
- customer/account deletion must erase reusable private sessions and fallback bindings.

### 5.3 Per-account stable network identity

Current instagrapi guidance and Vitreum's historical evidence align on the same baseline:

**one stable proxy/IP per fallback-enabled account whenever practical.**

Do not:
- rotate IPs between ordinary actions;
- change country/city/ASN during a challenge;
- share a noisy rotating pool across many unrelated customer accounts;
- convert a proxy/network failure into a fresh login.

The proxy/IP is part of the persisted account connection profile.

### 5.4 Recovery state machine

Required typed states:
- `healthy`;
- `temporarily_limited`;
- `verification_required`;
- `session_invalid`;
- `network_identity_drift`;
- `fallback_disabled`.

Error handling:
- transport timeout -> bounded transport retry only when action idempotency/read-back makes it safe;
- 429 / PleaseWaitFewMinutes -> pause, do not hammer;
- FeedbackRequired/action restriction -> disable affected action and cool down;
- ChallengeRequired/checkpoint -> stop automation, preserve identity, require official Instagram verification if necessary;
- LoginRequired -> one controlled same-identity recovery path; no repeated fresh-login loop;
- ambiguous mutation result -> read back before repeating.

Do not invent fixed action quotas in Phase 1D. Pacing/cooldowns must be derived from Phase 1E measurements and account outcomes.

## 6. Observability

Per account, proxy and action type record:
- action attempted / succeeded / failed;
- provider/private error class;
- read-back success;
- latency;
- 429;
- PleaseWaitFewMinutes;
- FeedbackRequired;
- ChallengeRequired/checkpoint;
- LoginRequired/session invalidation;
- proxy/connectivity error;
- network/device/profile drift;
- recovery/manual-verification incidence;
- session age and last successful validation;
- fallback-disabled reason.

Never log secret material.

The key production metric is not raw action throughput. It is **successful business-relevant actions per account without restriction/challenge/recovery cost**.

## 7. Cost model assumptions

This is an **incremental fallback TCO**, not whole-product TCO.

Shared Vitreum components already required for the official product are reused:
- PostgreSQL/durable jobs;
- KMS/secret management;
- audit;
- metrics/logging/tracing.

Therefore those shared platform costs are not double-counted here.

Network assumption is evidence-backed rather than arbitrary:
- one stable ISP/static-residential IP per fallback-enabled account;
- current Decodo dedicated static residential pricing: 50 IPs = **$135/month**, 100 IPs = **$260/month**, before tax/VAT.

Worker reference price:
- Hetzner CX23 current price: **$6.49/month** excluding IPv4;
- Primary IPv4: **$0.60/month**;
- one worker node reference = **$7.09/month** before tax.
- worker count is not treated as proven throughput capacity. One node is a cost floor; two nodes are an availability/maintenance envelope, not a claim that two are required for 100 accounts.

The fallback is on-demand and does not run one permanent process/browser per account.

## 8. Recommended private-mobile TCO envelope

### 8.1 Dedicated static ISP proxy architecture — recommended

| Scale | Dedicated stable proxy/IP | 1 worker floor | 2-worker availability envelope | Incremental monthly total |
|---:|---:|---:|---:|---:|
| 50 accounts | $135.00 | $7.09 | $14.18 | **$142.09 – $149.18** |
| 100 accounts | $260.00 | $7.09 | $14.18 | **$267.09 – $274.18** |

Approximate incremental cost/customer:
- 50 accounts: **$2.84 – $2.98/customer/month**;
- 100 accounts: **$2.67 – $2.74/customer/month**.

Not included:
- tax/VAT;
- whole-product database/KMS/observability already required by Vitreum;
- future support labor;
- any extra worker nodes required by measured Phase 1E load;
- customer/account recovery labor.

Each extra CX23+IPv4 worker adds about **$7.09/month** at current reference pricing.

### 8.2 One cheap VPS per account — isolation upper bound, not recommended

Using current Hetzner CX23 + Primary IPv4 as a simple reference:
- about **$7.09/account/month**;
- 50 accounts: **$354.50/month**;
- 100 accounts: **$709.00/month**.

Benefits:
- simple IP-level failure domain;
- one stable public IP per account.

Weaknesses:
- datacenter ASN remains a trust risk;
- 50/100 VMs create disproportionate patching, monitoring and incident burden;
- materially more expensive than static ISP proxies;
- no evidence shows the extra VM isolation improves account survival enough to justify the cost.

Do not select this topology without Phase 1E evidence that static ISP proxies are materially worse.

### 8.3 Managed headless envelope — rejected primary path

Current Browserless public annual-billing reference:
- Prototyping: $25/month, 10 concurrent browsers;
- Starter: $140/month, 40 concurrent;
- Scale: $350/month, 100 concurrent.

Adding the same dedicated static proxy pool:
- 50 accounts: **$160 – $485/month** depending on measured browser concurrency plan;
- 100 accounts: **$285 – $610/month**.

This range is deliberately not converted into a claimed required plan because fallback concurrency has not been measured. Headless also carries higher software maintenance/fingerprint risk and provides no required action advantage today.

## 9. Risk comparison

| Approach | Required actions | Maintenance | Account-risk surface | Security/secret burden | Cost clarity | Decision |
|---|---|---|---|---|---|---|
| Current instagrapi Mode A | Proven Like/Comment/comment-like; Follow API exists and needs current live proof | Medium, but existing Vitreum code/evidence | High inherent private-API risk; known challenge model | High-value saved session | High | **Phase 1E primary** |
| aiograpi | Broad equivalent private-mobile surface | Medium; actively maintained async | Same inherent private-API class | High-value saved session | High | **Production challenger after parity** |
| aiograpi-rest | Same underlying capability via HTTP sidecar | Medium+ | Same inherent risk | Session + service auth | High | Optional packaging |
| molkex/instagram-private-api | Follow/Like/Comment and broad writes documented | Unknown/newer | Same inherent private-API class; anti-abuse still acknowledged | Session + signer/API key | Low public commercial clarity | Watch/secondary |
| igpapi | Like/Comment and broad simulator surface; follow model available | Medium/newer licensed core | Same inherent private-API class | Session + licence token | No public price | Watch/secondary |
| HikerAPI/public hosted data | Public discovery/read | Low | No customer write session | API key only | High | **Not an executor** |
| Headless/Playwright | UI can theoretically cover actions | High | Browser/DOM/fingerprint + login/session risk | Browser profile/cookies | Medium | **Reject primary** |
| No fallback | No unsupported write | Lowest | Lowest | None | Lowest | **Required safety option** |

## 10. Production recommendation

Proceed to Phase 1E with these constraints:

1. Use **only the narrow fallback action surface** needed after Zernio selection.
2. Start from the existing hardened instagrapi Mode A implementation, updated deliberately to a current supported release only if session/profile compatibility is preserved.
3. Treat the owner's restored `vitreum_1` as available for QA only after a non-destructive saved-session/account health validation.
4. Validate Follow/Unfollow first because it is the clearest official gap.
5. Re-test external Like/Comment/comment-like only where still required after Zernio limited-release availability is accounted for.
6. Keep each account on stable saved session/device/network identity.
7. Use one stable dedicated ISP/static-residential egress per QA account for the representative production topology when available; do not rotate during the test.
8. Measure challenge/restriction/recovery incidence instead of inventing safe quotas.
9. If risk is unacceptable, record **NO_FALLBACK for that action/account class** rather than forcing execution.
10. Do not deploy to customers from this research result.

## 11. Sources refreshed on 2026-11-20

Primary/current project sources:
- https://github.com/subzeroid/instagrapi
- https://github.com/subzeroid/instagrapi/releases
- https://subzeroid.github.io/instagrapi/latest/usage-guide/best-practices/
- https://pypi.org/project/aiograpi/
- https://subzeroid.github.io/aiograpi/
- https://github.com/subzeroid/aiograpi-rest
- https://github.com/molkex/instagram-private-api
- https://docs.igpapi.com/
- https://hikerapi.com/
- https://hikerapi.com/faq

Infrastructure/pricing:
- https://decodo.com/proxies/isp-proxies/pricing
- https://docs.hetzner.com/general/infrastructure-and-availability/price-adjustment/
- https://docs.hetzner.com/cloud/servers/primary-ips/overview/
- https://www.browserless.io/pricing

Secondary/community evidence:
- current instagrapi GitHub issues and release validation notes;
- recent public Playwright/webscraping community discussions about Instagram DOM/fingerprint/proxy scaling;
- current provider/library disclaimers and anti-abuse guidance.

## 12. Phase disposition

Phase 1D is research-complete when Shrimp verification accepts this decision and the gap register/handoff agree.

No customer deployment or fallback action was executed in Phase 1D.

## 13. Addendum — single-login UX and session reuse — 2026-11-26

Status: research only. No fallback architecture is selected or implemented here.

### 13.1 What remains after official Zernio OAuth

There are three distinct states:

- Zernio credential state: Zernio retains the Meta/Instagram OAuth credential. Its public account/health contract exposes IDs, health, permissions, token-validity/expiry metadata and login method, but no raw Instagram access token, refresh token or private/mobile session that Vitreum can export and reuse.
- Vitreum product session: authenticates the customer to Vitreum only; it is not an Instagram credential.
- Customer browser Instagram session: live QA proved that after vitreum_1 completed the official Zernio OAuth + Instagram 2FA flow, the same browser profile later opened Instagram Direct already authenticated as vitreum_1 without another login.

The third fact matters for UX, but it does not give the Vitreum backend a reusable Instagram credential. Normal web code cannot read or transfer instagram.com cookies/storage across origins.

### 13.2 Current official coverage of the required Community actions

| Action | Current qualification | Product classification |
| --- | --- | --- |
| FOLLOW / UNFOLLOW another Instagram account | Zernio exposes follow-status/check only. No Instagram follow/unfollow write endpoint was found in current Zernio or Meta professional API surfaces. | OFFICIAL GAP |
| LIKE external post/reel/carousel | Zernio has Like endpoints that can target native post IDs, but Instagram support is limited release, requires Facebook Login plus instagram_manage_engagement, and ordinary customer accounts receive PLATFORM_BETA_RESTRICTED while Zernio has only Standard Access. | OFFICIAL SURFACE EXISTS, NOT GENERALLY AVAILABLE |
| LIKE external comment/reply | Same limited-release and Facebook-Login boundary as post Like. | OFFICIAL SURFACE EXISTS, NOT GENERALLY AVAILABLE |
| COMMENT on arbitrary external Instagram media | Zernio has a generic top-level/reply endpoint that accepts native post IDs, but Meta documentation does not guarantee arbitrary third-party media commenting. Controlled QA qualification on 2026-11-26 did not produce a successful official-path external read: five recent vitreum_1 media candidates returned platform permission/object-access errors when accessed as vitreum_2; a live target permalink was separately confirmed in Instagram, and no successful provider qualification was obtained. | UNQUALIFIED / DO NOT PROMISE AS SUPPORTED |

Until Zernio explicitly confirms arbitrary third-party Instagram Comment support or a controlled official-path test succeeds, Vitreum must treat external Comment as an official gap for product planning.

### 13.3 Login-method implication

The selected onboarding uses Instagram Login. Zernio's current Instagram Like feature requires Facebook Login. Switching the default to Facebook Login today would add Facebook consent + linked-Page selection, would not solve FOLLOW, and still would not make Likes generally available until Zernio obtains the required Meta Advanced Access. Existing connections also cannot silently switch login method.

Therefore Facebook Login is a future-readiness option, not today's single-login solution.

### 13.4 UX / architecture options for later selection

A. Official-only, one Instagram authorization
- Use Zernio for every supported action.
- Unsupported actions are unavailable or become guided/manual actions.
- Best security/trust and simplest onboarding.
- Does not provide autonomous FOLLOW and currently does not provide general-customer Like or qualified external Comment.

B. Guided Open in Instagram action
- Because the customer's first-party browser/app session may already be authenticated after OAuth, Vitreum opens the target profile/post and asks the customer to confirm Follow/Like/Comment in Instagram.
- Preserves one Instagram login and captures no private credential.
- Not autonomous; requires customer confirmation.

C. Browser extension or local companion
- A user-installed extension/local agent can operate on instagram.com using the customer's existing first-party browser session, subject to explicit host permissions.
- A safer design should act in the Instagram tab rather than exporting cookies.
- Potentially preserves one Instagram login while enabling unsupported actions.
- Costs: installation friction, strong permission/trust burden, fragile DOM automation, client-device availability, and separate platform/security qualification.
- Treat as separate client-software architecture, not a small backend adapter.

D. Optional one-time private/mobile bootstrap for Advanced Community Actions
- Official Zernio OAuth remains normal onboarding.
- Only customers who require unsupported autonomous actions perform one additional Instagram bootstrap.
- Persist encrypted private session/device/network identity; never retain plaintext password after bootstrap.
- Existing Phase 1D/1E evidence shows saved-session reuse can avoid repeated logins while the session remains trusted.
- Broadest automation coverage, but highest credential, challenge/restriction and recovery burden.

E. Facebook Login from first onboarding
- Eligible customers with a linked Facebook Page can use a single Facebook-based initial authorization.
- Future-proofs the login-method prerequisite for official Likes if Zernio gets Advanced Access.
- Adds Page-selection UX and does not solve FOLLOW or the current external-Comment uncertainty.

F. Capability negotiation
- Track per-account capabilities such as follow_write, external_comment_write, post_like_write and comment_like_write.
- Prefer Zernio whenever a capability is officially available.
- Apply the selected fallback policy only to missing capabilities.
- Automatically retire fallback paths as Zernio/Meta coverage improves.

### 13.5 Non-solutions

- Zernio headless connect controls UX but its temporary selection tokens are not durable Instagram credentials.
- QR/mobile OAuth handoff can reduce login friction but still returns a Zernio connection rather than a private/mobile session to Vitreum.
- Vitreum cookies cannot authorize Instagram.
- Ordinary Vitreum web JavaScript cannot read instagram.com session storage/cookies across origins.
- A remote headless browser does not inherit the customer's local Instagram session unless a separate sensitive session-transfer/bootstrap mechanism is introduced.

### 13.6 Research position before final architecture choice

1. Prefer official Zernio capability whenever available.
2. If a guided customer-confirmed action is acceptable, Open in Instagram is the cleanest way to preserve the one-login promise for official gaps.
3. If unattended automation is mandatory, compare two separate architectures: browser extension/local companion using the existing first-party session versus optional private/mobile one-time bootstrap with encrypted session reuse.
4. Keep NO_FALLBACK available where security/account-risk/UX cost is unjustified.
5. Re-check Zernio Advanced Access for instagram_manage_engagement before building any Like fallback.
6. Do not promise external Comment through Zernio until the provider confirms it or a live official qualification succeeds.

Primary current sources: Zernio Connecting Accounts, Instagram platform page, Zernio changelog, pinned local OpenAPI, current Meta Instagram platform/webhook docs, MDN same-origin policy, and Chrome extension cookie/scripting permission docs.

## 14. Final continuation point — actuator qualification + Phase-1 cost gate — 2026-11-26

Status: **research refined; production actuator not yet selected.**

### 14.1 Human-admin analogy: useful behavioral prior, not a safety guarantee

The owner's prior experience manually managing customer Instagram accounts from a real phone is useful evidence for the desired behavior model: genuine account, stable session/device, low-volume contextual interactions, no quota farming, and no repeated login/proxy churn. It is **not** proof that private API or UI automation has zero platform/restriction risk. Any automated fallback remains subject to platform/policy and anti-abuse behavior and must be qualified empirically.

### 14.2 Phase-1 AI boundary is now settled separately from actuator choice

The model/Coach may interpret evidence, rank targets, choose a proposed Community action, and draft contextual comment text. Authentication, credential/session state, authorization, capability routing, cooldown/rate guards, scheduling, idempotency, challenge/restriction handling, retries/recovery, execution, read-back and audit are deterministic application responsibilities. LIKE and FOLLOW require no model at execution time. COMMENT may use AI to draft exact text, but posting that approved text is deterministic. See `VITREUM_PRODUCT_GAP_REGISTER.md` GAP-020.

### 14.3 Two primary actuator candidates for the next controlled QA

**Candidate A — official Instagram Android app via Appium/UiAutomator2**
- Purpose: safety-first benchmark closest to the owner's successful human-admin-on-phone operating model at the official-app/session layer.
- Must use a stable saved app/device/account session and deterministic UI commands only; no model drives the UI.
- Must prove FOLLOW, LIKE and contextual COMMENT execution/read-back, restart/session persistence, challenge/restriction behavior and recovery.
- Production acceptance requires a low-cost pooled/serialized topology. A design that needs one permanently running emulator/device/VM per customer is **not acceptable for Phase 1** unless measured safety benefit justifies the fixed cost.

**Candidate B — narrow private-mobile adapter (`instagrapi` / `aiograpi`)**
- Purpose: server-efficient challenger with the strongest existing Vitreum implementation evidence.
- Use only the minimum missing write surface behind `NarrowFallbackAdapter`.
- Persist encrypted per-account session/device/network identity; execute through shared/on-demand workers and serialize writes per account.
- Must prove the same action/read-back/session/restart/challenge/recovery acceptance criteria as Candidate A.

**Headless Chrome/Playwright** remains a contingency, not a primary candidate, because it adds browser RAM/CPU, browser-profile lifecycle, DOM/selector maintenance and fingerprint surface without a required-action advantage over A/B. Reconsider only after a concrete failure of both primary candidates.

### 14.4 Binding Phase-1 infrastructure/cost envelope

The production target for this decision is approximately **10 active customer businesses**, not thousands of simultaneous accounts.

Required architecture properties:
- prefer one modest general-purpose production server plus pooled/on-demand workers;
- no GPU requirement for Community interaction execution;
- heavy/stateful work may be queued and serialized rather than run concurrently across all customers;
- do not allocate one permanent VM, browser, emulator or worker process per customer by default;
- per-account isolation should be durable encrypted state, execution leases and stable session/network identity, not permanent compute allocation;
- measure CPU, RAM, idle footprint, active-action footprint, action latency and restart/recovery behavior during QA;
- include any required proxy/network identity cost explicitly in the 10-customer monthly envelope;
- reject any candidate whose fixed server/hardware cost is materially excessive for 10 customers unless it provides a measured and necessary account-safety advantage.

No exact VPS size is frozen before measurement. The acceptance target is **the smallest practical shared production topology that safely covers 10 customers**, with sequential scheduling allowed.

### 14.5 Next-chat controlled comparison protocol

Run only on the two owner-authorized QA accounts. No customer deployment.

For each Candidate A/B, measure the same matrix:
1. one-time bootstrap/login UX and 2FA behavior;
2. saved-session persistence without repeated login;
3. restart/recovery without session loss;
4. FOLLOW + read-back;
5. LIKE + read-back;
6. contextual COMMENT + read-back and cleanup where appropriate;
7. deterministic idempotency/no duplicate write behavior;
8. hard-stop behavior on `429`, wait/feedback/checkpoint/challenge/login-required or equivalent restriction signals;
9. no proxy rotation or login loop during restriction/challenge;
10. CPU/RAM/idle/active footprint and whether pooled serialized execution can cover 10 customers;
11. operational complexity and recovery burden;
12. onboarding friction and whether extra activation is one-time and reusable.

Selection rule: **account safety first, then onboarding/session UX, then lowest practical fixed infrastructure cost for 10 customers.** A candidate must pass all three dimensions; cheap-but-risky and safe-but-unaffordable topologies are both rejected.
