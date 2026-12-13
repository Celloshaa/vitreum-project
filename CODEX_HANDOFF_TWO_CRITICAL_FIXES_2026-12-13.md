# CODEX HANDOFF — TWO CRITICAL FIXES ONLY

**Date:** 2026-12-13
**Target repository:** `vitreum`
**Target branch:** `dev`
**Owner directive:** work directly on `dev` for this mission only. This is an explicit owner-directed exception to the normal task-branch rule in `.developer/PROJECT_POLICY.md`. Do not generalize this exception to future work.

## 0. Mission

This handoff has exactly **two** implementation objectives, executed **serially**:

1. **Close the Instagram inbound completeness gap** so Admin is not DM-only on inbound events.
2. **Fix the Dedicated Vitreum Browser Advanced Second Login end-to-end** so real mobile login/challenge/password/session durability works safely and reliably.

Do **not** start the second objective until the first objective has been implemented cleanly enough that its code path and acceptance are understood.

This is **not** a general audit, architecture redesign, PWA mission, notification mission, WebAssembly investigation, frontend rendering investigation, Growth Coach task, or product UX redesign.

Do not create side quests.

---

# 1. Mandatory authority and onboarding order

Before meaningful mutation, follow the current repository onboarding authority, especially `VITREUM_PROJECT_REFERENCE.md` section **23 — Onboarding protocol**.

Read/use in this order:

1. `VITREUM_PROJECT_REFERENCE.md`
2. `.developer/PROJECT_POLICY.md` plus effective Developer GitRules
3. `HANDOFF_CURRENT.md`
4. live Shrimp task state/dependencies/acceptance
5. relevant architecture/ADR documents
6. current Git status/diff, current source/tests/configuration, hosted CI/artifact evidence, live Development evidence
7. external provider research only where required to close one of these two fixes

Docs/prompts alone are not onboarding. Inspect the actual source, tests, configuration, runtime boundaries and delivery path before editing.

Important current-path corrections:

- A historical draft referenced `WORKER_PROMPT.md` at repository root. It does **not** currently exist there. Do not depend on a nonexistent file.
- Historical browser docs mention Shrimp IDs for P1-02.11/P1-02.13. At handoff creation, the historical P1-02.11 UUID could not be resolved in the current Shrimp provider. Query live Shrimp **by task name** and reuse/update the canonical matching task. Do not create a duplicate task or a second planning system merely because an old UUID is stale.

Shrimp remains the task-state authority. This handoff is execution context, not a replacement task tracker.

---

# 2. Branch / Git / scope rules for this mission

The owner explicitly authorizes Codex to work directly on `dev` for these two fixes.

Therefore:

- stay on `dev`;
- do not create a task branch for this mission;
- do not touch `main`;
- do not create a PR merely to satisfy the normal worker-branch pattern;
- do not rewrite/rebase unrelated history;
- do not force-push;
- preserve unrelated dirty/untracked work;
- stage and commit only files belonging to these two fixes plus directly required authority/test/delivery updates;
- never discard, reset, stash, clean, overwrite or silently absorb unrelated user/model work.

Snapshot at handoff creation, for orientation only — re-check live Git because it may change:

- `dev` and `origin/dev` were both at `aba7e49e58cc24ca58d3212e84695bb310f070db`;
- unrelated local WIP existed in:
  - `.developer/planner/tasks.json`
  - `backend/src/Vitreum.Admin/AdminInstagramOperations.cs`

If these still exist, preserve them. Do not stage them accidentally unless current live evidence shows they have since become intentional accepted work.

---

# 3. Non-goals — do not broaden scope

Explicitly out of scope for this mission:

- PWA conversion;
- push-notification provider selection/implementation;
- React rendering architecture rewrite;
- WebAssembly exploration;
- general frontend performance optimization;
- general architecture audit;
- broad refactors unrelated to these two fixes;
- Growth Coach;
- content/product redesign;
- new AI model/provider work;
- new Instagram transport/client/SDK parallel to the existing Social operating plane;
- CAPTCHA automation/solving/bypass;
- anti-detect/fingerprint spoofing/evasion;
- social writes during the browser-login task.

If you notice another issue, record it briefly as a remaining risk only if material. Do not implement it unless it is required to make one of the two named fixes correct.

---

# 4. Global implementation rule: one canonical path, no hidden fallback architecture

Within the touched subsystems, remove accidental duplicate/parallel/fallback execution paths where they create ambiguity.

This does **not** mean Vitreum cannot have two legitimate account connection mechanisms:

- official/background account connection through Zernio;
- Advanced Second Login through the Dedicated Vitreum Browser.

Those are two intentional product capabilities and are not duplicate architecture.

What is forbidden in this mission is introducing or retaining two competing ways to perform the **same** internal responsibility, such as:

- two webhook ingress pipelines for the same Zernio event;
- two normalizers with overlapping truth;
- two browser runtimes for the same Advanced session;
- two profile artifact authorities;
- two projection transports kept as silent fallback paths after one is chosen;
- a second Instagram client beside the existing Social operating plane;
- a second deployment path.

If a current chosen implementation is fundamentally incapable of satisfying acceptance, replace/supersede it explicitly and update the relevant ADR. Do not retain an ambiguous fallback maze.

---

# 5. FIX 1 — COMPLETE INBOUND INSTAGRAM ADMIN PIPELINE

## 5.1 Confirmed current source gap

Current source at handoff creation proves:

`backend/src/Vitreum.Social/ZernioWebhookIngress.cs` already accepts a broad event set including:

- account connected/disconnected/reconnected/restricted/recovered;
- message received/sent/edited/deleted/read;
- reaction received;
- referral received;
- comment received;
- mention received;
- conversation started/control changed;
- publishing lifecycle events;
- external post lifecycle events;
- analytics synced.

But current:

`backend/src/Vitreum.Social/ZernioEventNormalizer.cs`

fully schema-validates and marks actionable inbound only for:

`social.message.received`

The code currently special-cases message fields and computes inbound only when:

- event type is `social.message.received`;
- direction is `incoming`;
- platform is `instagram`.

There is currently no backend test coverage containing `comment.received`.

Therefore the existing raw ingress is broader than the normalized/actionable Admin path.

This is a real completeness bug. Do not call Admin Instagram-complete while this remains true.

## 5.2 Required architecture

Do **not** build another webhook receiver or another Admin ingress.

Keep one canonical flow:

`Zernio webhook -> ZernioWebhookIngress -> durable SocialInboundEvent -> ZernioEventNormalizer -> ISocialInboundConsumer -> Admin consumer/state/memory`

Extend/harden this path.

Raw event durability/dedupe/retry already exists and should be reused.

## 5.3 Required bounded completeness pass

Review the exact current Zernio supported event contract and classify every supported inbound event family intentionally.

Completeness does **not** mean every event becomes an AI reply trigger.

Completeness means each supported event has an explicit normalized meaning and consumer/actionability policy instead of silently falling through a message-shaped parser.

At minimum distinguish:

### Customer interaction / relationship events

- `message.received`
- `comment.received`
- `mention.received`
- `reaction.received`
- `referral.received`
- relevant conversation-start/control events

These must be connected to the correct customer/account/conversation/activity relationship model where provider evidence supports it.

### Message lifecycle events

- sent
- edited
- deleted
- read
- reaction lifecycle as applicable

These must reconcile existing message/activity state rather than create duplicate customer conversations.

### Publishing lifecycle events

- scheduled
- pending approval
- published
- partial
- failed
- cancelled
- platform published/failed/deleted
- external post created/updated/deleted
- tracking completed

These belong to publishing/activity/status truth. Do not force them into customer semantic memory.

### Account / analytics lifecycle

- account connection/restriction/recovery
- analytics synced

These belong to account/health/metrics truth, not customer chat memory.

## 5.4 Provider schema rule

Do not invent payload property names.

For `comment.received`, `mention.received`, reaction/referral and other non-message events, obtain field shapes from authoritative evidence in this order:

1. current generated Zernio/provider contracts in the repo;
2. current OpenAPI/provider docs/source;
3. existing captured QA fixtures/evidence;
4. if still necessary, a safe owner-authorized real Development webhook sample.

The fix is not complete merely because raw JSON is preserved. Required event families must have typed/validated normalized semantics based on real evidence.

If live Instagram activity is required solely to generate an event sample, stay within owner-authorized QA rules and do not perform unrelated writes. Never fabricate a “passed” live acceptance from mocks.

## 5.5 Data/security rules

For customer interaction events, preserve as applicable:

- tenant/account identity;
- provider event id;
- provider resource/message/comment/mention ids;
- actor/customer identity;
- conversation/thread linkage where the provider actually supplies it;
- referenced post/media/comment linkage;
- text/content where permitted;
- observed/provider timestamp;
- history/replay/live origin;
- actionability;
- raw payload provenance/hash for audit/replay.

Do not store secrets.

Do not auto-promote arbitrary Instagram text into global Business Knowledge.

Do not duplicate Admin customers/conversations on event retry/replay.

## 5.6 Admin behavior requirement

After the fix, Admin must be able to intentionally process the Instagram interaction surface supported by Zernio, including inbound comments and mentions, instead of being effectively DM-only.

AI actionability remains deterministic:

- event classification/tenant/ownership/idempotency first;
- only eligible customer-facing events enter AI;
- lifecycle/account/publishing events update deterministic state/activity;
- human ownership and revision/stale guards remain authoritative.

Do not put provider-side action execution inside the AI agent.

## 5.7 Tests required for Fix 1

Add focused regression coverage for the current supported event contract, including at least:

- valid incoming Instagram DM;
- historical/replayed DM is not incorrectly actioned;
- comment received normalized with correct actor/resource/linkage;
- mention received normalized with correct actor/resource/linkage;
- reaction/referral behavior according to provider contract;
- lifecycle events classified non-AI where appropriate;
- malformed required payload fails/retries deterministically;
- retry/replay does not duplicate customer/conversation/message/activity;
- tenant isolation;
- unknown/unsupported event fails or is handled explicitly according to current ingress contract — no silent message-shaped interpretation.

Do not write dozens of redundant tests for equivalent branches. Cover distinct contracts/failure modes.

## 5.8 Definition of Done for Fix 1

Fix 1 is done only when:

- all currently supported Zernio event families are intentionally classified;
- comment/mention are no longer silently non-actionable because of a DM-only normalizer;
- customer-relevant events enter the same canonical Admin relationship pipeline;
- non-customer lifecycle events go to their correct deterministic state/activity path;
- payload fields come from evidence, not guesses;
- retry/replay and tenant isolation are proven;
- focused hosted verification is green when required;
- no second ingress/normalizer/provider path has been introduced.

Only then continue to Fix 2.

---

# 6. FIX 2 — DEDICATED VITREUM BROWSER ADVANCED SECOND LOGIN

## 6.1 Product boundary

This work belongs to Advanced Browser/Auth/Platform, not Growth Coach.

Preserve the accepted dedicated-browser decision:

- Vitreum owns the browser runtime lifecycle;
- one logical active browser runtime slot in Phase 1;
- one durable profile identity per Instagram account/customer;
- normal Chromium-compatible behavior;
- source Chrome/profile/proxy/CDP lifecycle remains authoritative;
- no anti-detect/evasion/CAPTCHA bypass;
- customer authenticates on the real Instagram/Meta site;
- official Zernio connection and Advanced Second Login remain two legitimate separate product capabilities.

Do not replace the Dedicated Vitreum Browser with Developer Browser.

## 6.2 Required authority/source read before mutation

At minimum inspect current versions of:

- `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md`
- `docs/architecture/ADR-0001-DEDICATED-VITREUM-BROWSER.md`
- `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`
- relevant P1-02 sections of `VITREUM_PHASE1_PRODUCT_TECH_EXECUTION_BASELINE_2026-12-09.md`
- `HANDOFF_CURRENT.md`, but treat old operational lines as historical when live evidence differs
- current Shrimp tasks matching P1-02.11 and P1-02.13 by **name**, not stale UUID assumptions

And inspect actual code/tests/configuration, including at least:

- `poc/instagram_connection/advanced_projection_server.mjs`
- `poc/instagram_connection/advanced_projection_viewer.ts`
- `poc/instagram_connection/advanced_projection_viewer.css`
- `poc/instagram_connection/projection/package.json`
- `poc/instagram_connection/projection/patch_floebrowser.mjs`
- `poc/instagram_connection/advanced_browser_bridge.py`
- `src/goose_video_studio/vitreum_browser/controller.py`
- `src/goose_video_studio/vitreum_browser/runtime.py`
- `src/goose_video_studio/vitreum_browser/profile_store.py`
- `src/goose_video_studio/vitreum_browser/session.py`
- `ops/development/run-stack.sh`
- `tests/unit/test_advanced_browser_bridge.py`
- `tests/unit/test_vitreum_browser_control.py`
- `tests/unit/test_vitreum_browser_profile_store.py`
- current backend/frontend routes controlling `/advanced`, viewer start/status/stop and authenticated product session.

## 6.3 Real incident to reproduce

Owner observed this on Android in the deployed Advanced projection:

- Meta/Google reCAPTCHA explanatory page appeared;
- the challenge/widget was not usable and login was effectively stuck;
- password was masked initially;
- tapping Instagram's eye/reveal control did not make the actual typed password visible in the mirrored viewer; it remained bullets/dots.

Treat both as real acceptance blockers.

Do not close them with unit mocks only.

## 6.4 Confirmed current source findings

At handoff creation, source confirms all of the following:

### Password projection patch

`poc/instagram_connection/projection/patch_floebrowser.mjs`

rewrites FloeBrowser:

`maskInputOptions: { password: true }`

to:

`maskInputOptions: { password: false }`

This is security-sensitive and must not remain the final design merely to make eye-reveal work.

### Projection authorization

`advanced_projection_server.mjs` attaches FloeBrowser with:

`authorize: () => true`

The server also uses a random URL token, but URL unguessability alone is not sufficient product-session authorization.

### Unexpected browser exit

`ChromeController._reap()` currently clears `_active` when the browser is dead but does not checkpoint the profile.

Controlled `stop()` does checkpoint.

### Existing portable profile foundation

`PortableProfileStore` already:

- archives the Chrome profile after stop/quiescence;
- excludes known transient locks/caches;
- encrypts the artifact with Fernet;
- writes through a temporary file then replaces the local artifact atomically;
- validates decryption/archive traversal during restore.

Do not rewrite this from scratch.

However, when no external key is supplied it may keep `profile_master.key` under the same local `artifacts_root`, and the current development profile/artifact roots can share the same host/disk failure domain. That is not production-grade cross-host durability.

## 6.5 Password / secret interaction contract

Required end state:

- customer still interacts with the **real Instagram password field**, not a Vitreum credential form;
- source Chrome -> viewer projection must not expose persisted/logged plaintext password;
- password, OTP, recovery code and challenge response must not appear in logs, telemetry, database, audit payload, support artifacts, screenshots/debug dumps or broadcasts to another viewer;
- user input may exist only ephemerally where necessary to transmit it to source Chrome;
- if Instagram changes the input type from `password` to `text` after the real eye toggle, the authorized viewer may display its own locally entered value for that same viewer/session only;
- local secret shadow state must be erased on disconnect, reload, revoke, logout, viewer replacement and close;
- never solve this by permanently disabling password masking in the host recorder stream.

If FloeBrowser cannot satisfy this contract safely, do not keep the insecure patch as a fallback.

## 6.6 reCAPTCHA / challenge requirement

Never automate, bypass or solve CAPTCHA/challenges.

The requirement is that the real account owner can manually complete the original challenge inside the same Vitreum-owned browser session.

Prove, using the real source browser and real presentation path:

- cross-origin challenge iframe is visible;
- checkbox/widget receives touch/click;
- focus is correct;
- iframe resize/DOM mutation sync works;
- challenge modal/images, when naturally presented, are usable;
- page and nested/iframe scrolling work;
- keyboard works if the challenge needs it;
- completion reaches the source browser;
- subsequent navigation does not break the viewer/session.

Do not deliberately trigger suspicious Meta behavior simply to force a challenge.

If a challenge appears naturally, owner/manual interaction is the solver.

## 6.7 Projection architecture decision rule

Current architecture prefers a semantic projection attached to the existing Vitreum-owned Chromium target for login/challenge/recovery.

Do a bounded root-cause determination:

- our adapter bug;
- pinned FloeBrowser version/usage bug;
- safely fixable upstream/fork issue;
- fundamental limitation of semantic projection for hostile/complex cross-origin challenge UI.

If it is fixable within the same architecture, fix it cleanly.

If the semantic projection is fundamentally unable to present real challenge/recovery interaction faithfully, replace/supersede the **presentation transport for login/challenge/recovery** with one source-faithful interactive presentation.

But preserve:

- the same Vitreum-owned Chromium target;
- the same profile identity;
- the same route/proxy ownership;
- the same CDP/browser lifecycle authority;
- the one logical active runtime slot.

Do not keep semantic projection plus a second hidden fallback transport. Choose the canonical path.

If this supersedes the current semantic-projection decision, update the relevant ADR/architecture authority explicitly.

## 6.8 Projection access security

Fix the product-session binding, not just token entropy.

Required properties:

- projection lease binds to authenticated Vitreum product session;
- tenant/user/profile/account identity binding;
- authorization on initial HTML/resource access and WebSocket;
- origin validation;
- one authorized viewer per lease;
- bounded expiry;
- immediate revoke on authenticated success, close, error, profile switch or explicit stop;
- replay resistance;
- no credential in query string;
- no sensitive value in URL/referrer/history/logs;
- no-store/no-cache/referrer-safe response policy for sensitive projection surfaces;
- unauthorized/second viewer fails closed.

Review/remove the effective trust implied by `authorize: () => true`.

## 6.9 Mobile interaction acceptance

Real mobile behavior matters.

At minimum prove the distinct interaction classes that can break login:

- tap/click/pointer down/up;
- normal page scroll;
- nested/iframe scroll;
- text input;
- IME/mobile keyboard;
- Backspace/Delete;
- Enter;
- paste;
- focus/blur;
- password eye reveal/hide;
- checkbox/radio;
- buttons;
- native select if encountered;
- popup/modal;
- same-origin iframe;
- cross-origin iframe;
- reCAPTCHA/challenge iframe when naturally presented;
- navigation;
- refresh;
- responsive viewport;
- keyboard open/close;
- relevant viewport/orientation resize.

Do not claim these passed solely from mocks.

If physical Android owner interaction is required for the final manual challenge proof, deploy the verified candidate, stop at the exact safe manual step, and ask the owner to perform/confirm that step. Do not simulate owner proof.

## 6.10 Browser/profile identity

Each Instagram account must map to exactly one durable Vitreum profile identity.

Never merge CUSTOMER and VITREUM_INTERNAL_SCOUT profiles.

Profile metadata must be traceable to:

- owner type;
- tenant/customer id;
- stable Instagram/Meta account identity when known;
- expected username/display identity;
- internal profile id;
- artifact version;
- last verified account identity;
- last successful login;
- last durable checkpoint;
- browser/runtime version;
- session health;
- current challenge/re-auth state.

Never store Instagram password/OTP/recovery answers in this metadata.

Proxy secrets are not profile business metadata.

## 6.11 Durable profile storage / disaster recovery

Reuse `PortableProfileStore`; extend it.

A successful login must not be considered durably stored until a consistent encrypted profile artifact is committed to storage independent of the live server/disk failure domain.

Required:

- live Chrome user-data-dir may remain local runtime state;
- canonical portable encrypted artifact must be off-host/off-disk relative to the active runtime failure domain;
- encryption key must be in an independent secret authority, not stored only beside the artifact;
- use existing Vitreum storage/secrets authority if suitable;
- do not introduce a new vendor just because it is convenient;
- atomic/versioned upload;
- artifact version/integrity hash;
- last-known-good retention;
- failed/corrupt/incomplete checkpoint must not replace last-known-good;
- strict tenant/profile isolation;
- wrong tenant/profile restore fails closed;
- compatible browser/runtime version metadata;
- clear same-major/upgrade/downgrade compatibility policy;
- no silent destructive profile migration.

## 6.12 Checkpoint lifecycle

Correct the lifecycle beyond controlled `stop()`.

At minimum define/implement:

- successful authentication -> consistent durable checkpoint before declaring fully stored;
- controlled viewer close when profile state may have changed;
- controlled runtime stop;
- profile switch;
- clean service shutdown;
- normal automated Advanced session completion when state may have changed;
- unexpected process death -> recover from last-known-good durable artifact;
- server/disk loss -> restore from durable artifact on compatible clean target.

Never snapshot an actively mutating Chrome profile unsafely. If consistency requires stopping/quiescing Chrome before artifact capture, do that explicitly.

## 6.13 Cross-host / clean-target restore acceptance

P1-02.13-style proof is required before claiming server/disk-independent persistence.

Prove:

On source target:

1. real owner-authorized Instagram login;
2. exact account identity verification;
3. durable encrypted checkpoint;
4. artifact version/hash recorded.

On a clean compatible target/path:

1. no existing local profile directory;
2. artifact retrieved from durable store;
3. encryption key retrieved independently from secret authority;
4. profile materialized;
5. Chrome launched through the allowed route;
6. Instagram opened;
7. exact authenticated account identity verified;
8. no password re-entry;
9. no social write.

If no genuinely independent clean target is available, do not fake this with a same-directory restart and do not mark cross-host acceptance done.

## 6.14 Profile concurrency

A profile must never be writable-active in two browser runtimes at once.

Profile lease/lock must be:

- server-side;
- tenant/profile bound;
- crash recoverable;
- stale-lease aware;
- observable;
- released/revoked safely during profile switch/recovery.

No active/active profile corruption across hosts.

## 6.15 Session state model

Keep infrastructure/session failure distinct from provider invalidation.

Use the existing typed model or a single equivalent model covering states such as:

- AUTHENTICATED
- REAUTH_REQUIRED
- CHALLENGE_REQUIRED
- WRONG_ACCOUNT
- SESSION_INVALIDATED
- RESTRICTED
- PROFILE_RESTORE_FAILED
- ROUTE_UNAVAILABLE

Do not report a Meta-revoked cookie/password-change/suspicious-login challenge as “Vitreum persistence failed”.

## 6.16 Browser task safety

During this fix:

- no LIKE;
- no COMMENT;
- no FOLLOW;
- no DM;
- no POST;
- no artificial challenge generation;
- no repeated CAPTCHA retries;
- no CAPTCHA solver;
- no anti-detect/evasion.

Browser acceptance is login/challenge/profile/session/read-only identity only.

Customer and Scout must remain isolated in profile/session/authorization/artifact/audit state even if they share a network adapter implementation.

Psiphon is not to be reintroduced merely because old historical handoff text mentions it. Follow current live network authority.

---

# 7. Execution order and verification discipline

## 7.1 Serial implementation order

1. Onboard fully.
2. Fix **Inbound Instagram Admin completeness**.
3. Reconcile its focused tests/source.
4. Then fix **Advanced Second Login browser**.
5. Do not start PWA/WebAssembly/notification/frontend-architecture work.

## 7.2 No build/test spam

Follow repository efficient continuous delivery:

- inspect/edit first;
- local work is limited to source inspection, Git operations and cheap non-executable sanitation such as `git diff --check`;
- do not run repository builds/tests locally when GitHub-hosted verification exists;
- do not build after every edit;
- do not repeatedly run broad CI suites.

During implementation:

- use the smallest hosted gate only when it provides new evidence needed to continue safely;
- do not rerun green gates that the current change did not invalidate;
- after a failure, fix only the proven cause and rerun only the affected hosted scope;
- if no intermediate hosted gate is needed, finish the coherent implementation before dispatching one.

Final delivery:

1. finalize both fixes;
2. freeze exact `dev` SHA;
3. run exactly one final full hosted `Verify Vitreum` for that SHA;
4. build canonical artifact once from that accepted SHA;
5. deploy/promote **that same artifact** to Development;
6. do not rebuild/test/package on the target;
7. run one live acceptance pass covering the two fixes;
8. record exact run/job/artifact/SHA/live evidence.

No “one more full run just to be safe”.

## 7.3 Development deployment

The owner explicitly wants Codex to finish through Development deployment for these two fixes.

Deployment must still obey repository delivery authority:

- verified exact SHA;
- canonical hosted artifact;
- target updater/activation path;
- same artifact promoted;
- environment-correct health check;
- no parallel deployment script/path;
- no Production change;
- no `main` change.

---

# 8. Required final evidence/report

Do not say “fixed” without evidence.

At the end report exactly:

## Fix 1

- root cause;
- normalized event architecture after fix;
- provider payload evidence used for comment/mention/etc.;
- supported event classification table;
- files changed;
- regression tests added/changed;
- hosted gate evidence;
- live/replay evidence;
- remaining provider limitations, if any.

## Fix 2

- root cause of reCAPTCHA/challenge failure;
- root cause of password eye/reveal mismatch;
- final presentation architecture;
- whether FloeBrowser stayed, was safely fixed/forked/upgraded, or was superseded;
- projection authorization/security changes;
- secret-handling proof;
- profile identity model;
- durable storage design;
- encryption-key separation;
- checkpoint/recovery semantics;
- cross-host/clean-target restore evidence;
- Chrome compatibility policy;
- profile concurrency/lease behavior;
- automated-test evidence;
- hosted CI run IDs;
- exact commit SHA;
- artifact ID/digest;
- Development deployment evidence;
- real mobile/manual acceptance evidence;
- Shrimp task status;
- remaining risks.

---

# 9. Definition of Done for the whole mission

This mission is done only when both are true.

### Inbound Instagram

Admin is no longer effectively DM-only on inbound Zernio events. Supported interaction events are intentionally normalized/classified and routed to the correct existing Admin/customer/activity/publishing/account state, with comment/mention covered by evidence and regression tests.

### Advanced Second Login

A real owner can use the deployed Vitreum Advanced browser on mobile to authenticate on real Instagram, manually complete a naturally occurring challenge/reCAPTCHA when presented, use password reveal correctly without server-side plaintext leakage, preserve the exact account session in a durable isolated profile, close/restart safely, and restore the encrypted profile on a clean compatible target without password re-entry.

Do not declare complete while either statement is false.

---

# 10. First instruction to Codex after opening the repository

Read this file, then perform the mandatory §23 onboarding against **current** source/Shrimp/Git/CI/runtime before making changes.

Do not copy this document's snapshot values over live evidence.

Work only on the two fixes above, in order, directly on `dev` under this owner-authorized exception, preserve unrelated work, and finish through exact-SHA hosted verification, canonical Development deployment, and real acceptance evidence.
