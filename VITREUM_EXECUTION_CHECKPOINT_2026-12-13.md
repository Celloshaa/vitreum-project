# VITREUM EXECUTION CHECKPOINT — 2026-12-13

## Priority 2 deployment and acceptance — 2026-12-16 15:35 UTC

- Exact deployed `dev`: `9c6d7f230971f6f8a396ca40476addfaaad96f49` (PR #7, based on `c61d973`); hosted verification/build run `49830421084` success; artifact `17014134220` archive sha256 `a3698d96627292e1a78655645bcc19ee37ea637a28f238e06a2cb68a3617a9b1`; canonical `vitreum-development.service` active.
- Live real Instagram Advanced login (same official Zernio-connected account, normalized username + session cookie/current-user check): real mobile login/challenge/home in pristine native FloeBrowser DOM projection; live encrypted profile checkpoint mode 0600 at 15:25:45Z; explicit Close preserved dedicated source tab; restart stayed authenticated/Active; clean-target local artifact restore preserved authenticated real home without login. Evidence: `acceptance/9c6d7f230971f6f8a396ca40476addfaaad96f49/delivery-evidence.json`.
- P1-02.11 completed in Shrimp (score 92). P1-02.13 still open for separate-host approved shared mount + independent key provisioning; local clean-target restore is proven. Pre-existing QA account restriction notice (Dec 13 2026–Jan 12 2027) recorded, not bypassed, zero Instagram writes. Display observations: restored white flash, video unable-to-play, Persian glyph tofu in rendered screenshot while DOM text present.
- Remaining deferred gates: controlled provider write acceptance (owner authorization), organic inbound ADR-0002 Task A/G3, broader P1-04.6 live criteria, P1-02.13 cross-host operational restore, new Zernio customer UI deferred. Next priority after Priority 2: Coach canonical-action proof tests.

## Priority 1 closure and controlled-QA deferral — 2026-12-16 (historical)

This update supersedes the 2026-12-15 progress counts, artifact, deployment and live-acceptance sections below.

- Exact implementation/deployment: `dev` targeted code SHA `e2bb301f340718327c2aca16796760ca92de940e` (PR #2); PR #1 wiring merge `4c2c9df`; docs-only closure PR #3 `db58d568c5ee31c0859a7205139f849ba298975f`.
- **Wiring closure:** all 46 previously unwired mapped/tested operations are now invocable — 6 tenant-authorized HTTP routes in `InstagramConnectionsController`/`InstagramMentionsController` (business-partners GET/POST, businesses GET, page users GET, ad-accounts GET, media mention reply POST) and 40 host-only operator CLI operations through `--social-provider-operator` (mutating operations require `--confirm-write`; outputs are new private 0600 files; no tenant HTTP bypass; no new UI).
- **Live contract refresh:** reviewed revision `2.20261216.131309`, sha256 `ea462f96ea2ad4be8acdb149d43b0bd0d54c388ae39633fe9d0c6e1fa9a5381c` (1292 operations / 921 paths / 170 included / 64 excluded); two new Ads operations (`createAdAccountRfPrediction`, `listPartnershipContent`) classified `deferred_outside_instagram_plan`. Matrix: **229 reviewed = 165 implemented / 35 deferred_outside_instagram_plan / 26 not_instagram / 3 provider_restricted**. Documentation-only OpenAPI keys (`description`, `example`, `examples`, `title`, `summary`) excluded from semantic drift hashing; schema/field/constraint changes remain blocking.
- **Hosted verification:** full Verify Vitreum run **49807911650** succeeded on `e2bb301...` with `scope=full, build_artifacts=true`: product `153458221798`, backend `153458222538` (live drift + projection completeness), frontend `153459342071`, build `153459967371`. Canonical artifact **17006460927**, GitHub digest `sha256:b462e2b80e5e85caa909b7fffd1fbcbed28663c718c8aa8c0c329baab293b56d`; downloaded archive checksum `sha256:da28c9ea48758c57e931424a21c52e3e2c5bff2b3832944eb6fa9883f0442fa6`; manifest matched. Same bundle activated at `/var/lib/developer/runtime/vitreum-development/releases/e2bb301...`; `current` and `ready.json` match; local/origin/public `/health/ready` all `200 Healthy`; `rebuiltOnTarget=false`.
- **Read-only live acceptance on deployed binary:** `--social-provider-report usage` exit 0 (provider HTTP 200, 11-field valid JSON; syntax is `<kind> <output>`, no `--output` flag), `--social-provider-operator getConnectionSettings` exit 0 (`state=succeeded`, provider HTTP 200), `--social-provider-operator listProfiles` exit 0 (`state=succeeded`, provider HTTP 200, 8 profiles). Outputs private 0600; no provider writes. Evidence at `runtime/vitreum-development/acceptance/e2bb301f340718327c2aca16796760ca92de940e/`.
- **Read-only local state after deployment:** 2 connected Instagram accounts across 2 tenants (2 provider accounts, 2 platform users); outbound commands 0; inbound events 40 = 36 processed (30 `social.analytics.synced`, 4 `social.message.received`, 2 `social.comment.received`) + 4 quarantined (2 comment schema-drift, 2 unknown).
- **Closure ledger and remaining gates:** `research/p1-04-4-zernio-instagram-v2/PRIORITY_1_OPERATIONAL_AUDIT_2026-12-16.md` records G1 closed and G2 read-only acceptance closed; G3 organic inbound, G4 mobile `vitreum_1`/off-host restore, and controlled provider write acceptance remain open. P1-04.6 remains `in_progress` as a deferred acceptance gate.
- **Owner-approved deferral policy:** controlled provider writes, organic-inbound acceptance, mobile `vitreum_1`, off-host restore, broader P1-04.6 criteria and new customer UI may be deferred to focused controlled QA when each consuming workflow is implemented, with explicit authorization before release and never first real customer data as the first test; contract/unit tests remain. Off-host durable restore must be proven during Priority 2 (`P1-02.13`); organic inbound must be proven with controlled QA before relying on it.
- **Next priority:** Priority 2 — repair dedicated Vitreum Browser DOM projection and complete Advanced second login with native Floebrowser/thinnest adapter, headless/Ozone-headless-safe normal identity without Xvfb, preview-only viewport adaptation, login-once durable session (`P1-02.11`). Not started; wait for explicit owner confirmation. Binding architecture/rules are in `docs/architecture/ADR-0001-DEDICATED-VITREUM-BROWSER.md`, `HANDOFF_CURRENT.md` (2026-12-16 top section), and `CODEX_HANDOFF_TWO_CRITICAL_FIXES_2026-12-13.md`.

## Backend coverage and Development delivery — 2026-12-15

This update supersedes earlier progress counts. The owner-directed delivery is **backend-only**; existing frontend and accepted FloeBrowser projection are preserved.

- Exact verified and deployed implementation: `aac6087e3d2f8f623aa74e6c5c533914d9eb3b7e`. Evidence-only documentation may be a descendant; the deployed artifact remains these verified bytes.
- Canonical matrix: **165 implemented / 0 missing_must_implement / 33 deferred_outside_instagram_plan / 26 not_instagram / 3 provider_restricted** (227 reviewed operations). No unexplained exclusion or missing payload field in an implemented row. All implemented rows carry final backend verification receipts.
- Final full [Verify Vitreum](https://github.com/Celloshaa/vitreum-project/actions/runs/49519270751) **success**: backend job 152454133697, frontend compatibility job 152455080022, product job 152454134547, canonical build job 152455622708. Both **live Zernio contract drift** and **Instagram typed-projection completeness** actually ran and passed; neither was skipped. The separate projection-generation job is intentionally not needed on this final run; previously hosted generated source is committed.
- Focused repair receipts: 49518598359 exposed a stale menu test index; 49518934822 passed all 215 Social tests and identified only the OpenAPI trailing newline. Both exact causes were fixed. Earlier 49516628946 correctly blocked stale provider request fingerprints/test references, and 49518289064 caught a culture-sensitive fixture timestamp. These failed receipts are not claimed as green.
- Canonical artifact **16867353825**, built once by the successful build job; Actions ZIP digest `sha256:09208a06686d5a842f185cdb8151704d9d527dcae0f147fe431995fbbfc64130`; canonical tar digest `sha256:376150032a51653bacf1576ccc3ce61438936ce4675343c402420972b67fb633`. Both verified before activation; manifest SHA matched. No server build, second artifact or Production deployment.
- Development activated with the canonical updater and service restart. `ready.json` records `aac6087e3d2f8f623aa74e6c5c533914d9eb3b7e`; both local and public `/health/ready` returned **200 Healthy**. A private pre-update PostgreSQL backup was saved before activation.
- Deployed backend live acceptance: existing authenticated provider `getUsage` read completed with exit 0, strict typed JSON output (11 top-level fields), mode 0600, no social writes or secret output. This proves an actual provider read through deployed code; it does **not** pretend all 165 provider endpoints were live-exercised. Private host receipt: `acceptance/aac6087e3d2f8f623aa74e6c5c533914d9eb3b7e/provider-read-evidence.json` under the Development runtime.
- Frontend rationale, retained controls and deferred UI are registered in `research/p1-04-4-zernio-instagram-v2/FRONTEND_WORK_REGISTER.md`.

### Backend capabilities closed in this continuation

Useful host/customer mappings now cover complete automation create/update/workflow execution, bulk post jobs and validation, private collected-contact CSV export, native DM media/heart stickers, complete publishing/edit/validation metadata, full typed OAuth/domain/profile administration and diagnostics. Final provider delta adds account metric origin, bounded post samples, authenticity score/date filters, ascending metric sorts, bound automation account/status filters and localized persistent-menu surface/webview/empty-button options. Existing transport, operating plane, command identities, account scope, strict provider projections and provider restrictions are preserved. No new UI or parallel Zernio integration was added.

Canonical boundaries: `backend/src/Vitreum.Social/ZernioOperatingCapabilities.cs`, `ZernioInstagramPayloads.cs`, `ZernioGateway.*.cs`, `InstagramOperatingRequests.cs`, `InstagramProviderContracts.cs`; existing Admin invocation remains `backend/src/Vitreum.Admin/AdminInstagramOperations.cs`. Host-only provider DTOs never become tenant application raw-data bags. New/materially touched mappings retain exact operationId/method/path/purpose/prerequisite/official-reference comments.

### Remaining acceptance — both canonical tasks stay in_progress

- Task A `4500e18f-0ddf-4291-b8ac-9aa6522906f3`: backend coverage/verification/deployment complete; organic owner-authorized Instagram delivery through signed ingress, durable receipt, typed ABP event and correct Admin activity is still not evidenced. Synthetic fixtures/provider test probes do not count as organic delivery. A safe authorized external QA interaction is required; no browser social write was performed.
- Task B `d7098941-99a8-4534-ae68-834f38a06784`: no projection reimplementation. Real mobile `vitreum_1` acceptance requires the existing connected workspace's authenticated product session/local sign-in authority (the known shared session belongs to a disconnected workspace). Manual challenge handling remains human-only. An approved independent off-host durable mount/key authority is not available in the runtime; restore acceptance remains open and no replacement secrets architecture was invented. These are deferred by the backend-first owner correction.
- Registry coverage unchanged and live-drift verified: **35 typed events + 6 explicitly validated/quarantined events**, from a reviewed 195-event catalog. The remaining catalog is classified outside this Instagram binding or as v2 subscription/transport review/defer; exact event reasons are in the single webhook manifest. Unknown/schema-drift signed input is observable quarantine, never silently normalized. Reconnect uses `account.connected` with `reconnected=true`.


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
