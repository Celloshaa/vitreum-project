# Vitreum GAP-009 — Shortest-Path Account-Safety QA Plan

Date: 2026-11-30  
Status: **HISTORICAL / SUPERSEDED FOR ACTIVE BROWSER IMPLEMENTATION**
Scope: preserved decision rationale from the earlier self-hosted Browser path. It does not define the current development/test Browser implementation. Current authority is `HANDOFF_CURRENT.md` + `VITREUM_WP1_ROUTE_QUALIFICATION_RUNBOOK_2026-11-30.md` + current provider references.

## 1. Executive decision

Do **not** run a large Browser × Android × Psiphon × ISP matrix.

Use a sequential stop-when-sufficient path:

1. **Primary path: self-hosted persistent Chrome profile + stable static ISP route.**
   - Developer Browser acceptance is now green enough to establish that ordinary Chrome/Xvfb can be coherent.
   - Vitreum should use a separate persistent customer profile, not the Developer owner's signed-in profile.
   - Route is bound to that customer profile at browser launch, not system-wide.
   - Start with one fresh QA account dedicated to this condition.
2. **Android is a challenger, not a parallel mandatory test.**
   - Test official Instagram Android + the same class of stable ISP route only if Browser produces a browser-specific failure that the Android app could plausibly remove.
   - Use a different fresh QA account. Never move the Browser account to Android for the comparison.
3. **Psiphon is not an initial production decision gate.**
   - Existing measured Psiphon exits were DigitalOcean and Psiphon can change exit servers.
   - Keep it as a cheap diagnostic/back-up route because the owner has positive historical experience, but do not burn a QA Instagram account on it unless the Browser+ISP result leaves a specific unanswered question.
4. **Do not infer “safe forever” from a short successful test.**
   - The test selects the most defensible architecture; it cannot prove Meta will never later restrict an account.
   - Longitudinal evidence continues after the architecture is selected and should not block the next product work.

This memo supersedes the earlier broad test-matrix/test-order framing where it conflicts. It does **not** modify or replace the owner-created Shrimp tasks.

## 2. What we are actually trying to decide

There are two separate questions and they must not be mixed:

### Q1 — Environment / account identity

Can Vitreum operate one customer through a durable, ordinary environment with:

- persistent first-party session;
- stable device/browser state;
- stable intended network route;
- correct customer isolation;
- one active runtime slot;
- clean stop/start/reopen;
- no repeated login;
- deterministic control and recovery?

This is the Browser-vs-Android infrastructure question.

### Q2 — Unsupported engagement automation

Even with a perfect environment, does fully automated Follow/Like/Comment carry unacceptable policy/enforcement risk?

Meta has explicitly described third-party generated inauthentic likes, follows and comments as violating Community Guidelines/Terms and says it uses machine learning to identify such activity.

Therefore a good IP/browser/device can reduce environment/security friction, but it cannot make unsupported engagement automation “official” or guarantee account safety.

These two questions need different evidence.

## 3. What “success” means

### 3.1 Infrastructure success

A candidate environment passes when one dedicated QA account demonstrates all of the following:

1. one login/2FA activation;
2. exact expected account identity verified;
3. expected static route verified by public IP + ASN + geo;
4. three clean stop/start/reopen cycles without re-login;
5. no cookie/storage/profile leakage from another customer profile;
6. Instagram search/browse works normally;
7. one controlled Like, one Follow and one contextual Comment each execute exactly once and are read back;
8. no challenge/checkpoint/login-required/action-block/restriction occurs during that bounded qualification;
9. any unknown or restriction state hard-stops immediately;
10. measured startup/switch/runtime cost is acceptable for ~5–10 customers with one active runtime.

Passing this gate means **the environment is technically qualified for a pilot**. It does not mean ban-proof.

### 3.2 Decision success

The architecture decision is successful when we have enough evidence to choose a default without continuing to test alternatives.

Default rule:

- If Browser + static ISP passes the infrastructure gate and has no browser-specific friction, **select Browser and stop environment comparison**.
- Test Android only if Browser fails for a reason attributable to web/browser environment, session continuity, feature availability or repeated browser-specific security friction.
- If a restriction appears only after unsupported automated engagement, classify it first as **behavior/policy risk**, not proof that Browser is the wrong device class. Repeating the same automation on Android is not a valid automatic “fix”.

### 3.3 What success does not mean

None of these are valid claims:

- “No ban in one day means production-safe.”
- “Android passed, therefore Android can never be challenged.”
- “Static ISP passed, therefore the IP is the reason.”
- “One other account was banned, therefore the environment caused it.”

Different accounts have different history/reputation. Short QA is functional/structural evidence only.

## 4. Why Browser + static ISP is first

The shortest path is Browser first because:

- Vitreum already has encrypted persistent Chrome-profile storage and one-slot profile switching work.
- The current Developer Browser work established an ordinary Chrome/Xvfb baseline with normal geometry, popup lifecycle, WebGL/WebGL2, fonts, UA/UA-CH and persistent Chrome behavior.
- Browser requires no additional Android-provider runtime for the first decision.
- The market pattern for multi-account browser products is one durable environment/profile per account with profile-bound proxy/network configuration.
- Current dedicated/static ISP pricing is low enough that network cost is not a reason to avoid per-account isolation if the final evidence favors it.

Product/vendor evidence:
- Multilogin: one browser/cloud-phone profile per social account, with its own session/network/history.
  https://multilogin.com/help/multiple-accounts-best-practices/
- GoLogin: separate profile cookies/settings plus profile-bound proxies; current docs recommend static/dedicated IPs for long-lived logged-in account workflows.
  https://support.gologin.com/en/articles/14839273-faq-profiles
  https://support.gologin.com/en/articles/15030057-how-gologin-proxies-work
- GeeLark: one cloud phone per social account and per-device proxy binding for the Android version of the same isolation model.
  https://www.geelark.com/product/cloud-phone/

Vendor claims are supporting structural evidence, not proof of Instagram safety.

## 5. Static ISP route — procurement and use

### 5.1 What we want

For the production candidate:

- static ISP / static-residential class;
- stable IP;
- HTTP/HTTPS or SOCKS proxy endpoint;
- one route can be bound to one Vitreum customer profile;
- no system-wide VPN/routing;
- explicit failure if the expected route is unavailable;
- no silent rotation after a challenge.

A typical provider gives:

- proxy host;
- proxy port;
- username;
- password;
- assigned public exit IP/location.

Vitreum launches that customer's Chrome profile through that endpoint. Other server traffic remains direct.

### 5.2 Current verified provider order — 2026-11-30

Current provider/account authority:

`VITREUM_PROXY_PROVIDER_ACCOUNT_STATE_2026-11-30.md`

**Current monthly procurement order — owner update 2026-12-01**

1. **FlameProxies US Static ISP — first choice only if live stock exists.**
   - official public price remains **$0.99/IP/month**;
   - official site explicitly states **no KYC is required**;
   - dedicated/static ISP with unlimited bandwidth and standard proxy protocols;
   - prior authenticated dashboard inspection showed US special stock at `0`, so live inventory must be re-confirmed before purchase.
2. **Vital Data ISP — fallback/baseline.**
   - official public price remains **$1.40/IP/month**;
   - dedicated, never-shared, static for a 30-day term with unlimited bandwidth;
   - one-time 30-day purchase or monthly renewal is available;
   - prior account inspection showed no KYC gate, but the public site does not explicitly guarantee that paid checkout can never request verification, so confirm checkout before payment.
3. **Oxylabs — excluded from this no-KYC path.**
   - the current account is verification/KYC-gated;
   - dedicated ISP is materially more expensive at the observed small tier;
   - preserve the $5 welcome budget untouched.
4. **Cloudflare — not equivalent.**
   - dedicated egress IPs are a Zero Trust Enterprise add-on, provisioned as Cloudflare egress/datacenter addresses rather than one dedicated static ISP/residential route;
   - leased Cloudflare Static IPs are for CDN ingress and do not solve the Browser customer-egress requirement.

Production cost implication:
- per-account dedicated static ISP remains economically plausible for Phase-1 scale;
- Flame $0.99/IP/month is the best current public no-KYC price if live inventory exists;
- Vital $1.40/IP/month is the current fallback;
- cost alone is not a reason to share one egress across all customers.

## 6. Current Instagram account allocation

Current owner-authorized accounts are defined in `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`:
- `vitreum_1`;
- `vitreum_2`;
- `vitreum_customer`.

Do not assume these identities are interchangeable for safety conclusions. Historical state remains account-specific.

### Next live Instagram step — `vitreum_1` only, **after WP1 passes**

`vitreum_1` has historical restriction evidence including a prior `429 feedback_required`. Because the current runtime has no stored Instagram session/profile and returns `login_required`, a new direct-route login is no longer treated as a clean read-only baseline. The owner changed the sequence on 2026-12-01.

Before this account check, acquire and qualify one 30-day dedicated static ISP route through WP1. Then:

- login `vitreum_1` once through the qualified customer profile/route;
- verify the expected account and expected route;
- do not perform Like/Follow/Comment during the account-health check;
- hard-stop on challenge/checkpoint/`login_required`/`feedback_required`/action restriction/ambiguous recovery or unexpected-route state;
- if the account remains restricted, preserve the evidence and return to the owner;
- if the state is clear, the owner decides whether `vitreum_1` is suitable for B1 and whether `vitreum_2`, `vitreum_customer`, or a new account should be allocated later.

### Browser B1 account

The B1 account is not predeclared as a fresh identity anymore. It is whichever owner-authorized account is explicitly selected **after** the `vitreum_1` state check and before the controlled run. It receives:
- one persistent Vitreum Chrome profile;
- one stable dedicated/static ISP route;
- exactly one bounded environment condition.

### Android challenger account

Create/use only if Browser produces a browser-specific reason to test Android and the owner explicitly allocates a different account. Never move the Browser B1 identity to Android just to retry the same failure.

Public-page discovery and write-free Coach simulation do not require logging in any of these QA accounts.

If the owner provides five accounts, keep extras unused/reserved rather than inventing additional test conditions.

## 7. Coach simulation — better than the proposed first test

The proposed niche is good: Persian-language beauty/health pages give a coherent target domain.

But **10 likes + 10 comments + 3 follows per account is not the right first qualification**.

Why:
- it mixes infrastructure validation with a relatively high visible engagement workload;
- comments are more semantically/spam-sensitive than a Like;
- if a restriction occurs, we learn less about whether the cause was the environment or the behavior;
- Meta explicitly treats third-party generated inauthentic engagement as a policy/enforcement concern.

Use two stages.

### Stage A — environment qualification

For B1 only:

1. S0 searches Persian beauty/health content and creates a candidate pool.
2. Simulated Coach selects:
   - 1 relevant post/reel to Like;
   - 1 relevant public account to Follow;
   - 1 relevant post/reel for one genuine contextual Comment.
3. Executor runs those three actions exactly once.
4. Read back each result.
5. Stop.

The goal is to prove the full execution path without making volume the main variable.

### Stage B — realistic owned-account pilot after an environment is selected

A more useful initial daily plan is:

- up to 10 Likes on relevant content;
- up to 3 Follows of relevant accounts;
- about 2–3 contextual Comments on high-quality opportunities.

Do **not** make ten comments/day the default QA workload merely because ten Likes are reasonable. Comment quality and repetition are different risk surfaces.

If the future real Coach genuinely needs ten Comments/day, increase to that workload later on an owned test account after the lower-volume workflow is stable. Treat that as behavior-policy qualification, not environment qualification.

## 8. How the simulated Coach should work

No Coach product exists yet, so the model can simulate the planning role while execution remains deterministic.

Workflow:

1. **Discovery**
   - search public Persian beauty/health accounts/content;
   - collect candidate pages/posts/reels;
   - exclude private/ambiguous/inappropriate targets.
2. **Coach plan**
   - choose opportunities relevant to the hypothetical customer;
   - provide exact target account/post;
   - action type;
   - exact drafted Comment where applicable;
   - reason for relevance.
3. **Typed action plan**
   - freeze the target/action/comment before execution.
4. **Scheduler**
   - queue one customer at a time;
   - spread customer jobs through the normal business day according to the product schedule;
   - no simultaneous customer runtimes.
5. **Deterministic executor**
   - restore/start exact customer profile;
   - start/verify exact customer route;
   - verify expected Instagram account;
   - navigate to exact target;
   - execute typed action once;
   - read back result;
   - audit;
   - stop/save profile.
6. **Hard stop**
   - challenge;
   - checkpoint;
   - login_required;
   - feedback_required;
   - action restriction;
   - unexpected account;
   - unexpected route;
   - ambiguous mutation result.

The executor does not improvise a different target/comment and does not retry a restricted action.

Do not add artificial “human-like” randomization as an evasion mechanism. Scheduling should follow the Coach/business plan and normal page-load/UI requirements.

## 9. Automation risk — the decision that infrastructure cannot solve

Meta's official position is material:

- Instagram says third-party generated inauthentic Likes, Follows and Comments violate its Community Guidelines and Terms.
- The current Instagram API surface provides official publishing/comments/messages capabilities for supported professional-account workflows, but it does not provide a general official Follow/Like-arbitrary-third-party-content route for this product requirement.

Official evidence:
- https://en-gb.facebook.com/business/news/instagram/reducing-inauthentic-activity-on-instagram/
- https://developers.facebook.com/docs/instagram/platform/instagram-api/changelog/
- https://developers.facebook.com/docs/instagram-platform/reference/instagram-media/v21.0/

Therefore:

**A perfect Browser/Android/IP configuration cannot make unsupported autonomous engagement zero-risk.**

If losing a customer account is commercially catastrophic, the lowest-risk product posture is:

- official APIs for every supported action;
- AI/Coach discovery and drafting;
- human-in-the-loop/manual final execution for unsupported engagement.

If fully autonomous unsupported Follow/Like/Comment remains a binding product requirement, it must remain an explicitly accepted residual-risk feature and be qualified only with owned QA accounts before customer use.

## 10. What community experience tells us — and what it does not

Community evidence is anecdotal and conflicting, but a few recurring patterns are useful:

1. Social-media managers often operate multiple client accounts through the native app or official management/scheduler tools.
2. Multi-account operators commonly separate persistent profiles/environments and network routes.
3. Reports of action blocks exist even for manual users who perform repeated/high-volume actions; therefore an action block is not proof that automation was detected.
4. Follow/unfollow and low-value bulk engagement are widely reported as less useful than in prior years.

Examples:
- recent social-manager discussion: multiple client accounts on phones, Meta Business Suite and schedulers are common;
  https://www.reddit.com/r/socialmedia/comments/1y1b4l0/how_do_you_handle_multiple_social_media_accounts/
- current marketing discussion: follow/unfollow is described as low-value/dead by practitioners;
  https://www.reddit.com/r/InstagramMarketing/comments/1x8avt3/methods_to_grow_client_accounts_on_ig_these_days/
- current action-block reports include users who claim they were not automating;
  https://www.reddit.com/r/Instagram/comments/1uufbi6/any_solution_for_this_happening_for_seemingly_no/
  https://www.reddit.com/r/Instagram/comments/1wkiywn/feedactivity_log_the_only_thing_blocked/

Use community reports to identify patterns/questions, not to infer a safe action limit.

## 11. The shortest decision tree — current 2026-12-01 sequence

### Step 1 — neutral direct control — PASS

The pre-purchase network/browser control is complete:
- `doctor` + three-cycle `direct-smoke` passed on 2026-12-01;
- profile persistence, direct-route stability/separation, fingerprint stability, `webdriver=false`, WebGL/WebGL2, IPv6, WebRTC and DNS checks passed;
- no Instagram request and no provider spend occurred.

### Step 2 — acquire and qualify one 30-day dedicated static ISP route

- prefer a paid one-time 30-day route over a 45-minute trial so testing is not timer-constrained;
- choose FlameProxies US ISP at $0.99/month only if live stock is available; otherwise use Vital at $1.40/month after confirming checkout has no KYC/verification gate;
- bind the route at the exact customer Browser/profile launch level, not OS-wide;
- run the full neutral WP1 public-IP/ASN/geo/timezone/DNS/IPv6/WebRTC/profile-persistence qualification;
- do not contact Instagram until WP1 passes.

### Step 3 — `vitreum_1` read-only account-health check on the qualified route

- login once through the qualified customer profile/route;
- verify exact expected account and expected route;
- determine whether the historical restriction/`feedback_required` condition is still present;
- do not Like/Follow/Comment;
- hard-stop and report any challenge, checkpoint, `login_required`, recovery ambiguity, `feedback_required`, action restriction, wrong account or wrong route;
- stop for the owner's account-allocation decision.

**Coach is not simulated in Steps 1-3.** These steps isolate infrastructure and account state.

### Step 4 — minimal Browser B1, separately authorized only

Only after the owner selects/authorizes the B1 account:
- use the exact qualified profile/route;
- preserve session/profile continuity and verify expected account/route;
- normal browse first;
- if the owner separately authorizes the bounded write gate, a narrow **non-final Coach simulation** may select the exact public targets and draft the one contextual Comment before deterministic execution;
- execute no more than the separately authorized minimal actions and read them back;
- hard-stop on any safety signal.

### Step 5 — make the environment decision

**If B1 passes:** select Browser as the initial environment and stop Android comparison.

**If B1 fails for a browser-specific reason before unsupported engagement:** open the Android challenger with a different owner-allocated account.

**If the only failure is an engagement restriction:** classify policy/behavior risk first. Do not automatically retry on Android or another account.

### Step 6 — later multi-customer scheduler/Coach simulation

Only after the environment question is sufficiently resolved:
- use separate persistent profiles/environments for test customers;
- use stable per-account routes if that remains the selected network policy;
- run the current Coach/scheduler implementation as a **test simulation only**;
- measure active minutes, profile/route switch latency, wrong-account isolation and audit behavior.

The simulation does **not** finalize Coach behavior, output structure, action mix, action counts, queue ordering, timing or production policy.

No other environment test should start until B1 produces a reason for it.

## 13. Evidence hierarchy for the final decision

Use this order:

1. Meta official policy/API capability;
2. direct project measurements;
3. structural product design evidence from established profile/cloud-phone products;
4. current provider contract/pricing;
5. community/operator reports;
6. vendor “anti-ban/safe” marketing last.

This prevents one lucky/unlucky QA account from dominating the architecture decision.

## 14. Work packages — current docs-only decomposition, not Shrimp mutation

These work packages explain the current sequence. They do not create/edit/reorder Shrimp tasks. Shrimp read-only access is functional again as of 2026-12-01, but the active R4/R1A task descriptions still contain older matrix assumptions; reconcile those tasks deliberately rather than letting them override this current sequence.

### WP0 — superseded direct account-state precheck

The original WP0 assumed `vitreum_1` could be restored without a new login. The 2026-12-01 evidence showed no stored Instagram session/profile and `login_required`, so the owner retired the direct-route account precheck. Do not perform a new direct Instagram login merely to preserve the old WP0 order.

### WP1 — monthly dedicated static ISP acquisition and neutral qualification

Entry:
- the neutral three-cycle direct-smoke control has passed;
- the owner prefers one 30-day route over a short trial;
- live checkout must satisfy the no-KYC requirement before payment.

Work:
- acquire one 30-day dedicated/static ISP route: Flame US ISP at $0.99/month if live stock exists, otherwise Vital at $1.40/month after checkout verification;
- capture route endpoint/auth only through secure runtime handling;
- bind the route browser/profile-locally, never system-wide;
- verify exit IP, ASN, geo, timezone, DNS/IPv6/WebRTC route safety, fingerprint/profile persistence and restart continuity;
- perform no Instagram request during WP1.

Exit:
- one usable dedicated static ISP route is qualified on neutral diagnostics; or
- failed/unknown route evidence is preserved and returned without automatic rotation/retry.

### WP2A — `vitreum_1` read-only account-health check on the qualified route

Entry:
- WP1 passed.

Work:
- bind exact `vitreum_1` -> persistent customer profile -> qualified dedicated route;
- login once through that route;
- verify exact account and exact route;
- inspect current restriction/account-health state with **no Like/Follow/Comment**;
- hard-stop on challenge/checkpoint/`login_required`/recovery ambiguity/`feedback_required`/action restriction/wrong-account/wrong-route state.

Exit:
- report the account-health result and stop for owner allocation/B1 decision.

### WP2B — B1 persistent Browser qualification, separately authorized only

Entry:
- WP2A produced a state the owner accepts for B1;
- the owner explicitly selects/authorizes the B1 Instagram account.

Work:
- use the exact selected account -> persistent customer profile -> already-qualified dedicated route;
- preserve/restore the authenticated session;
- three stop/save/start cycles;
- expected-account and route checks;
- normal browse;
- optional bounded write gate only with explicit owner authorization;
- if that write gate is authorized, a narrow **non-final Coach simulation** may freeze exact public targets/action/comment before deterministic execution;
- read-back/audit;
- hard-stop on any safety signal.

Exit:
- PASS => Browser selected; Android challenger skipped;
- browser-specific FAIL => open WP3;
- engagement-only restriction => policy-risk review, not automatic environment/account retry.

### WP3 — Android challenger, conditional only

Entry:
- B1 produced a browser-specific failure that Android could plausibly remove;
- owner allocates a different account.

Work:
- persistent Android environment + official Instagram app;
- same class of stable ISP route;
- repeat only the minimum evidence needed to answer the specific Browser failure.

Exit:
- choose Browser or Android from the resolved failure, cost and operations;
- do not restart a broad Android/provider matrix.

### WP4 — Community Coach/scheduler **test simulation only**

Entry:
- enough environment/runtime evidence exists to make the simulation useful.

Work:
- use real public Instagram evidence for discovery where appropriate;
- use customer/profile/relationship/outcome state that is synthetic when real state is unavailable;
- run the existing provisional 1–10 capacity model only as stress/test input, never as a quota or final behavior;
- serialize one customer runtime at a time in the current test scheduler;
- measure isolation, queue/lease behavior, timing eligibility, switching cost and auditability;
- perform no customer Instagram write unless a separate live-test authorization exists.

Exit:
- simulation evidence identifies product/runtime questions; it **does not** close the final Coach output, behavior, scheduler or growth model.

### WP5 — Product risk decision for unsupported autonomous engagement

Entry:
- environment is technically qualified.

Question:
- Is the business willing to accept the residual policy/enforcement risk of fully autonomous unsupported Follow/Like/Comment?

Outputs:
- if no: keep official APIs autonomous and make unsupported writes human-finalized;
- if yes: keep autonomous unsupported writes explicitly experimental/risk-accepted until longer owned-account evidence exists.

This business-risk decision cannot be delegated to an IP, Browser or Android test.