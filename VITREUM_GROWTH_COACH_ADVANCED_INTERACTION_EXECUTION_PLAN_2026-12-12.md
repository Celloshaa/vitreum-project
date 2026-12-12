# Vitreum Growth Coach — Advanced Interaction Execution Plan

**Date:** 2026-12-12
**Branch:** `task/p1-07-1-growth-coach`
**Status:** **PLANNING FROZEN / IMPLEMENTATION PENDING**
**Primary implementation task:** `P1-02.14A — Build deterministic Advanced Community actuator`
**Live-write qualification gate:** `P1-02.15`

---

## 1. Purpose and scope

This document freezes the current Phase-1 execution plan for Instagram actions that must run through Vitreum Advanced Interaction rather than the official social-provider path.

It is an implementation-path checkpoint, not a replacement for the frozen Growth Coach semantic action contract.

The canonical semantic authority remains:

- `VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md`
- `VITREUM_GROWTH_COACH_ACTION_COMPLETENESS_AUDIT_2026-12-11.md`

R9A2 certified the defined corpus at **65 positive canonical actions + 15 rejected/default-negative patterns**. This execution plan must never silently change those semantics.

---

## 2. Cross-workstream boundary

Zernio and Advanced Interaction are separate execution concerns.

The Zernio workstream owns only current provider truth and complete provider implementation: supported operations, schemas, prerequisites, login/account requirements, implementation/projection status and provider proof.

The Advanced workstream owns browser-backed execution for the action kinds assigned to the Advanced plane.

The Zernio worker does **not** design browser execution, the second login, fallback or alternate routing.

Growth Coach/R9B later consumes final Zernio provider evidence and Advanced capability evidence to maintain the one-action/one-route contract. There is no runtime provider/browser fallback.

Current Advanced planning baseline covers the external community mutation family represented by the frozen Coach semantics, including:

- external media like/unlike;
- strategic follow/unfollow;
- contextual comment on external target media;
- reply to a specific external target comment when required by the frozen action contract.

Customer-owned media comment management remains a distinct provider capability family and must not be conflated with external community interaction.

---

## 3. Core execution model

Advanced Interaction is **not** an AI browser agent.

The execution chain is:

`Coach decision -> authorized typed command -> customer queue -> global one-slot scheduler -> Dedicated Vitreum Browser -> deterministic playbook -> semantic read-back -> audit/result`

AI may participate before authorization in analysis, recommendation or approved comment drafting. AI does not choose targets, rewrite text, navigate, click or decide execution steps after the command is authorized.

Every side effect is performed by a bounded deterministic playbook.

---

## 4. Browser/runtime decision

Phase 1 uses the existing **Dedicated Vitreum Browser** authority:

- one logical active managed runtime slot;
- one durable browser profile per customer;
- the separate Advanced Instagram login is stored only in that customer profile;
- inactive customers do not require always-running browsers;
- route/proxy binding remains session-scoped and separate from customer identity;
- no second browser runtime is launched for the actuator.

The browser lifecycle/profile/route authority remains the existing Vitreum browser layer (`ChromeController` / `AdvancedBrowserSession` and the backend boundary). The actuator attaches above that layer and must not duplicate it.

---

## 5. UI automation driver decision

The **first implementation path** is:

`existing Vitreum Chromium -> Playwright attached over CDP -> Vitreum AdvancedUiDriver -> versioned Instagram playbooks`

Reasons:

- semantic user-facing locators;
- built-in actionability checks;
- automatic waiting for real UI readiness;
- strong read-back/screenshot/debug/test support;
- less brittle than hand-written low-level CDP click/select logic;
- avoids a second browser.

This choice has one explicit qualification gate: Playwright documents `connectOverCDP` as lower fidelity than its native protocol. Before implementation is considered qualified, Vitreum must prove that attaching Playwright to the existing Dedicated Vitreum Browser preserves the required profile/session/tab behavior and supports the exact Instagram playbooks reliably.

If that bounded qualification fails, the fallback **architecture decision** is not runtime fallback. A separate implementation decision may select a minimal Vitreum-owned Manifest-V3 extension/local bridge attached to the same browser session. External automation extensions are reference material only and are not current dependencies.

---

## 6. Natural UI principle

The goal is ordinary, minimal, auditable browser interaction — not detection evasion.

Required behavior:

- use the real customer browser profile/session;
- use normal `instagram.com` pages;
- navigate directly to a known canonical target URL when available;
- interact with user-visible controls using semantic role/text/label/accessibility locators;
- use normal click/fill/keyboard actions;
- scroll only when functionally required to reveal or resolve the target/control;
- verify visible semantic state before and after every side effect.

Prohibited design patterns:

- reverse-engineered/private Instagram APIs;
- DOM/application-state mutation as a substitute for UI interaction;
- anti-detect/fingerprint spoofing;
- stealth patches;
- CAPTCHA/challenge bypass;
- random mouse jitter;
- fake browsing detours;
- decorative/random scrolling;
- random sleeps whose purpose is to mimic a human;
- proxy rotation or browser-identity changes intended to evade detection.

No browser automation design can validly claim zero ban/restriction risk.

---

## 7. Authorized command contract

Coach never emits a script.

Upstream orchestration produces an `AuthorizedAdvancedActionCommand` containing enough deterministic evidence to execute exactly one intended action.

Minimum common fields:

- `commandId` / durable idempotency key;
- tenant/customer/profile identity;
- expected Instagram account identity;
- typed `actionKind`;
- typed target reference;
- exact approved comment/reply text where applicable;
- authorization/policy evidence;
- `notBefore`;
- `expiresAt` / freshness boundary;
- correlation/audit identifiers;
- required browser profile and route expectation.

Target contracts:

### Profile target

- expected username;
- canonical Instagram profile URL;
- any stable visible identity evidence required to avoid wrong-target execution.

### Media target

- canonical post/Reel permalink;
- expected author username;
- media shortcode/identifier only when obtained from permitted evidence; it must not depend on a reverse-engineered private API.

### Comment target

- parent media permalink;
- expected comment author;
- exact visible comment text;
- additional visible disambiguators/time evidence when necessary.

If the visible UI cannot resolve the target uniquely, the action fails closed.

If the frozen action contract later requires liking a specific comment, that must be a separate typed action and target contract; it must not be conflated with media like.

---

## 8. Versioned playbooks

Phase-1 playbook families:

- `FOLLOW_PROFILE`
- `UNFOLLOW_PROFILE`
- `LIKE_MEDIA`
- `UNLIKE_MEDIA`
- `COMMENT_ON_EXTERNAL_MEDIA`
- `REPLY_TO_EXTERNAL_COMMENT`

Each playbook follows the same bounded state shape:

`AUTHORIZED`
-> `ELIGIBLE`
-> `QUEUED`
-> `ACQUIRE_GLOBAL_SLOT`
-> `ACTIVATE_CUSTOMER_PROFILE`
-> `VERIFY_SESSION_ROUTE`
-> `VERIFY_EXACT_INSTAGRAM_IDENTITY`
-> `NAVIGATE_EXACT_TARGET`
-> `VERIFY_TARGET`
-> `PRECHECK_CURRENT_STATE / DEDUP`
-> `EXECUTE_ONE_UI_ACTION`
-> `READ_BACK_SEMANTIC_OUTCOME`
-> `PERSIST_RESULT / AUDIT`
-> `CHECKPOINT_PROFILE`
-> `RELEASE_SLOT`

There is no model call inside this state machine.

---

## 9. Simple customer-batch scheduler

Phase 1 intentionally avoids complex fairness/interleaving logic.

Use a fixed customer order.

When the global Advanced slot is free:

1. select the next customer in the fixed order that has at least one currently-due eligible command;
2. activate that customer's durable profile/session once;
3. execute **all commands for that customer that are currently due and eligible** in deterministic order;
4. checkpoint/release that customer profile;
5. move to the next customer;
6. after the customer list completes, future work is handled on a later scheduler cycle.

Do **not** switch customers in the middle of a customer's active due batch merely for fairness.

Do **not** hold the slot waiting for that customer's next future command. If the next action is due hours later, finish the current batch and continue to the next customer.

Within one customer batch, sort commands deterministically by `notBefore`, then stable creation/command ID as tie-breaker.

A future scheduler may evolve only if measured operational evidence proves the simple model insufficient.

---

## 10. Timing, pacing and volume

No universal Instagram-safe action rate is treated as product truth.

The scheduler does not manufacture activity from a quota. A command exists because Coach/business logic found a contextual reason and assigned an eligible time window.

Phase-1 engineering capacity may assume low-single-digit meaningful Advanced actions per customer/day for sizing, but this is **not** a ban-safe policy threshold and must not become a hidden quota.

Rules:

- no mass engagement;
- no automatic catch-up burst after downtime;
- stale commands expire instead of being dumped later;
- no mandatory like+follow+comment sequence;
- no repeated generic comments;
- no follow-back farming;
- no blind retry after a restriction or ambiguous write.

---

## 11. Idempotency and result semantics

LIKE/FOLLOW-family actions precheck visible current state. If already satisfied, return `ALREADY_SATISFIED` without another side effect.

COMMENT/REPLY actions use durable command idempotency before execution. After submission, the actuator must verify the exact expected customer identity/text in the visible UI.

If a submit may have succeeded but the UI/network outcome is ambiguous:

- persist `UNKNOWN_OUTCOME`;
- do not submit the same write again automatically;
- require read-only reconciliation or operator review.

The actuator never assumes success merely because a click completed.

---

## 12. Stop conditions

The current customer's remaining batch stops immediately on any of these conditions:

- Instagram challenge;
- suspicious-automation/action restriction warning;
- action block / try-again-later restriction;
- login/re-auth wall;
- wrong customer Instagram identity;
- route/profile mismatch;
- ambiguous target;
- unsupported or drifted UI contract;
- ambiguous side-effect outcome;
- account/status evidence requiring review.

Persist the blocker, checkpoint/release the slot, and do not automatically work around the restriction.

Another customer's independent batch may proceed if its own account/session/route health is valid.

---

## 13. Shared route policy

Current Phase-1 browser authority permits one approved shared session-scoped route across customer sessions.

This is a qualification hypothesis, not a claim that one shared IP is universally safe.

Requirements:

- only one customer Advanced browser session is active at a time;
- the route is applied only to the active Advanced browser session, never host-wide;
- customer profile identity remains independent from route identity;
- persist per-account/session/route restriction telemetry;
- do not rotate routes to evade platform detection.

If measured evidence later shows the shared route is inadequate for session continuity/account safety, create a separate owner architecture decision for stable per-customer routing. Do not silently change the controller policy.

---

## 14. Observability

Persist at least:

- command/action ID;
- tenant/customer/profile;
- expected and actual Instagram identity;
- action kind;
- target permalink/username/comment evidence;
- exact approved text where applicable;
- playbook/Instagram-adapter version;
- start/end timestamps;
- pre-state;
- result state;
- read-back evidence;
- restriction/challenge/login signals;
- browser/session/route correlation IDs;
- screenshot/DOM evidence where policy-safe;
- `UNKNOWN_OUTCOME` cases;
- failure reason/blocker.

Never persist passwords, OTPs or provider secrets in the action audit.

---

## 15. Proof sequence

P1-02.14A implementation must be proven in this order:

1. local Instagram-like fixture pages for target resolution, UI contracts, playbook state machines and failure states;
2. hosted browser integration using the real Dedicated Vitreum Browser lifecycle/profile interface;
3. Playwright-over-CDP compatibility qualification against that existing browser;
4. read-only real Instagram identity/navigation/target-resolution qualification;
5. no real side-effect write in P1-02.14A;
6. first controlled real write only in P1-02.15 with fresh owner authorization.

---

## 16. Current decision summary

The current Phase-1 path is frozen as:

`typed authorized Coach action`
-> `simple per-customer queue`
-> `fixed-order customer due-batch scheduler`
-> `one global Advanced slot`
-> `existing Dedicated Vitreum Browser + durable customer profile`
-> `Playwright-over-CDP first implementation path`
-> `versioned deterministic Instagram UI playbook`
-> `semantic read-back + idempotent result/audit`

No AI in execution. No private Instagram API. No second browser. No external automation extension dependency. No runtime provider/browser fallback. No anti-detection/evasion layer.

---

## 17. Branch/workflow checkpoint

This document records the planning state before the current Growth Coach branch is later merged into `dev`.

Current owner workflow intent:

1. preserve this Growth Coach branch and its canonical artifacts now;
2. do not push or merge as part of this checkpoint;
3. after parallel workstreams are integrated, merge this branch to the then-current `dev` under owner control;
4. clean up obsolete feature branches so `dev` and `main` remain the long-lived branches;
5. start the next Growth Coach workflow from a fresh branch cut from updated `dev`, not by continuing implementation on this historical branch.

The next worker must always verify live Git/Shrimp state before relying on this checkpoint.
