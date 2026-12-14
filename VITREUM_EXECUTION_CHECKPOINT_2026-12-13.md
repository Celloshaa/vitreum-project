# VITREUM EXECUTION CHECKPOINT — 2026-12-13

## Current continuation checkpoint — 2026-12-14 — official connection sessions

- Source: `1efcd524e153be93ac322abcd03c90a2e5888774`; same `dev`, existing task IDs, inherited dirty policy/planner state preserved.
- Newly verified: `createConnection`, `getConnection`, `completeConnection`, `createConnectionCode`; existing service/port, typed options and callback selection, tenant-scoped provider preflight, existing verified identity binding. Separate from Advanced Second Login.
- Customer matrix: **83 implemented / 47 missing / 32 deferred**. Operator dispositions remain open.
- Focused backend **49374874648** green (tests + generated OpenAPI equality). Reuse frontend **49373885646** on `dc9fb775abc47ffc5e6d71370c0b36ef7749b09c`; later source changes were backend fixtures only.
- Both tasks remain `in_progress`. No full verification, canonical artifact or deployment for this checkpoint. Organic inbound, real mobile `vitreum_1` acceptance and approved off-host restore remain open. Preserve accepted FloeBrowser projection.
- Continue remaining useful capabilities immediately; bounded families are internal checkpoints.


Status document only. This file records where the work stands; it is not a second architecture authority.

Authoritative architecture/task sources remain:

- `VITREUM_PROJECT_REFERENCE.md`
- `.developer/PROJECT_POLICY.md`
- `HANDOFF_CURRENT.md`
- `docs/architecture/ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md`
- `CODEX_HANDOFF_TWO_CRITICAL_FIXES_2026-12-13.md`
- live Shrimp task state
- current source/Git/CI/Development evidence

## 2026-12-14 continuation checkpoint — ChatGPT -> original Codex session

This checkpoint supersedes the old **progress baseline** below, not the architecture authorities.

- Original Codex session: `01a26fe4-9ead-7ca1-95e4-447a64c92750`; resumed but idle/no post-resume turn after the prior out-of-credits failure.
- Pre-handoff-doc implementation SHA: `5ed113156f33b8222313ee63f0437e6a4753857d`; `dev == origin/dev`; only `.developer/planner/tasks.json` dirty.
- Canonical tasks `4500e18f-0ddf-4291-b8ac-9aa6522906f3` and `d7098941-99a8-4534-ae68-834f38a06784` both remain `in_progress`.
- Task A matrix: **55 implemented / 105 missing** of 160 customer-usable; adapter 106, Admin 95, product 75, tests 75.
- Takeover added nine source commits after `31b1acf`, ending at `5ed113156f33b8222313ee63f0437e6a4753857d`; the committed customer media delta closes upload-link create/read and direct upload create/complete.
- `createMediaPreparation` remains open/uncommitted.
- Provider/projection baseline is green at `8ba30bcb...` run **49288563144**.
- Current candidate still has two localized hosted blockers:
  - backend **49293180740**: `InstagramPublishingController.cs(192,56)` CS1503, `decimal?` cannot convert to `long?`;
  - frontend **49293189988**: `InstagramPublishingMedia.tsx(138,12)` TS2322, nullable string not assignable to `string | undefined`.
- On **49293180740**, product/Zernio verification itself is green.
- Task B source was not changed during takeover; reuse its existing qualification evidence.
- No final full verify/build/deploy/live acceptance was performed.
- Exact resume: fix the two current candidate failures first; rerun only their invalidated scopes; then continue Task A from `createMediaPreparation`, remaining customer parity, organic live acceptance, and finally the existing Task B closure path.


## 1. Current baseline

At the start of this checkpoint:

- branch: `dev`
- source SHA: `ceae03cf04e3e50718c4d85652410fe1ea0c235e`
- `dev` and `origin/dev` matched
- no later Codex implementation commit was visible on `dev`
- unrelated local WIP remained present and must not be absorbed accidentally:
  - `.developer/planner/tasks.json`
  - `backend/src/Vitreum.Admin/AdminInstagramOperations.cs`

The documentation changes in this checkpoint may advance `dev`; the Git commit containing this file is the authoritative checkpoint revision.

## 2. What has been established

### A. Zernio capability is not the missing layer

The project already has broad Zernio REST/outbound Instagram capability.

The critical gap discovered is downstream inbound event interpretation:

`Zernio webhook -> durable provider receipt -> strict provider contract -> typed Vitreum event -> domain handler`

Current source before Codex implementation still showed the normalizer/consumer path effectively complete for DM but not for all supported inbound Instagram interaction families such as comment/mention/reaction/referral.

Therefore Task A is not a Zernio client rewrite. It is completion and cleanup of the existing inbound event boundary.

### B. Canonical Social event architecture is frozen

`ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md` revision 2 is binding.

Key decisions:

- strict typed webhook DTOs using the existing .NET stack;
- unknown JSON properties are schema drift, not canonical data;
- no `UnknownFields`, `ProviderExtensionsJson`, generic metadata bags, `DetailsJson`, or permanent raw JSON in canonical Social contracts;
- every provider field has an explicit purpose: Canonical, TransportOnly, or Drop(reason);
- one runtime Zernio webhook contract registry is the event/mapping authority;
- canonical module events are typed .NET ETOs;
- Social -> Admin/module dispatch uses ABP Event Bus rather than a custom parallel consumer framework;
- reuse ABP correlation/unit-of-work/error/audit facilities and the existing OpenTelemetry path;
- PostgreSQL remains the single durable ingress receipt/retry authority;
- fixed interval dequeue polling is replaced by PostgreSQL/Npgsql wake-up plus recovery drain, `FOR UPDATE SKIP LOCKED`, and one-shot retry deadlines;
- ABP Background Jobs are intentionally not used for this ingress queue because their default worker polls and would duplicate queue/retry responsibility;
- no new broker/queue vendor is introduced;
- Instagram/Zernio interaction discovery remains event/webhook-driven.

Task A should implement this architecture, not redesign it unless direct source/provider evidence contradicts a required invariant.

### C. Dedicated Vitreum Browser product contract is frozen

The owner requirement is source-faithful browser behavior.

The user should experience the projected Instagram/Meta page as naturally as a normal browser:

- no Vitreum-added behavioral hacks;
- no unnecessary overlay obscuring the original page;
- real tap/focus/input/scroll/navigation/iframe behavior;
- real password eye reveal/hide behavior without leaking secrets;
- naturally occurring challenge/reCAPTCHA remains manual human interaction;
- no CAPTCHA automation or bypass.

FloeBrowser is an implementation detail, not an architectural requirement.

If it can satisfy the contract without unsafe/behavior-changing patches, keep it. If it cannot, replace the projection layer with one canonical source-faithful implementation while preserving the existing Vitreum-owned Chrome/profile/session/network authority.

Known source concerns that Codex must validate/fix include:

- current FloeBrowser build patch changes password masking behavior;
- projection authorization currently has an unconditional `authorize: () => true` path that must not be the final product authorization model;
- unexpected browser death does not currently checkpoint the profile in the same way as controlled stop;
- current portable profile storage foundation should be hardened/reused, not rewritten without evidence.

## 3. What Codex owns now

Codex is delegated exactly two implementation scopes on `dev`.

### Task A — inbound Instagram events

Implement ADR-0002 end to end:

- strict provider contracts;
- all supported inbound event families intentionally mapped;
- comments/mentions/reactions/referrals integrated into the proper Admin/activity/domain state;
- lifecycle events kept deterministic and out of chat memory where appropriate;
- ABP Event Bus module dispatch;
- no canonical raw/unknown-field escape hatch;
- no fixed interval dequeue polling;
- focused anti-entropy tests and hosted evidence.

### Task B — Advanced Second Login / Dedicated Vitreum Browser

Make the deployed mobile login/challenge path behave like a normal browser and prove:

- password presentation and secret handling are correct;
- reCAPTCHA/challenge is manually usable when naturally presented;
- viewer authorization/lease/session binding is correct;
- profile durability/checkpoint/recovery is correct;
- clean compatible restore works without password re-entry;
- Customer and Scout remain isolated;
- one canonical projection implementation remains.

Codex should create or reuse exactly two canonical Shrimp execution tasks for these scopes and keep their evidence/status current.

## 4. What is not yet proven

As of this checkpoint, do not assume the delegated work is complete.

Still awaited from Codex:

1. source implementation commits on `dev`;
2. focused hosted evidence for invalidated gates during iteration;
3. one final exact-SHA full Verify Vitreum after both scopes stabilize;
4. one canonical build artifact from that accepted SHA;
5. deployment of the same artifact to Development;
6. live acceptance for inbound event behavior and the real mobile browser flow;
7. owner/manual interaction if a real Meta/Google challenge naturally appears;
8. final Shrimp verification/status and exact run/artifact/SHA evidence.

No Codex implementation commit was visible on `dev` at checkpoint start, so this document records delegation and architecture readiness, not successful completion.

## 5. One intentionally open owner-policy item

The retention/deletion duration for raw provider bodies retained only because processing failed or provider schema drift occurred remains OPEN.

Reason:

- raw provider bodies are not canonical product data;
- successful processing clears them;
- failed/schema-drift receipts need enough evidence for repair;
- the existing owner security authority requires retention periods to be explicitly approved rather than invented by an implementation agent.

Until the owner chooses a retention duration, implementation must not create a new indefinite-retention promise or silently invent a cleanup interval.

## 6. Parallel work boundary from this checkpoint

The owner requested a future branch named `dashboard`, but the repository GitRules reject that literal branch name. The policy requires source-changing worker branches to use the canonical `task/<Shrimp-identity>-<slug>` shape.

Therefore no policy-bypassing remote `dashboard` branch is created at this checkpoint.

When the owner supplies the dashboard task:

1. create or reuse its canonical Shrimp task;
2. create the allowed worker branch from the then-current accepted `dev`, using the Shrimp identity and a stable `dashboard` slug;
3. run that task only in its assigned branch/workspace;
4. keep it independent from Codex's `dev` work until explicit integration.

This avoids freezing the dashboard work on a stale source baseline before its task/dependencies are even known.

No dashboard implementation is defined by this checkpoint. The owner will provide that task separately.
