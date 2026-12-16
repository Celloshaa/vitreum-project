# CODEX HANDOFF — CLOSE TWO CRITICAL VITREUM GAPS

## Status update — 2026-12-16 15:35 UTC — Priority 2 deployed/accepted

- `dev` = `9c6d7f230971f6f8a396ca40476addfaaad96f49` (PR #7) deployed as canonical host-built artifact `17014134220`; hosted run `49830421084` success; service active.
- Real Instagram Advanced second login accepted live with persistent official-account binding, 0600 encrypted profile live checkpoint, Close-preserved source tab, restart-active status, and clean-target local encrypted artifact restore of the authenticated session without login. Evidence under `runtime/vitreum-development/acceptance/9c6d7f.../delivery-evidence.json`; P1-02.11 completed (score 92).
- Open: P1-02.13 separate-host shared-mount/key provisioning; controlled provider writes; organic inbound Task A; broader P1-04.6 live acceptance; QA restriction observation Dec 13 2026–Jan 12 2027 (not bypassed). Next priority: Coach canonical-action proof tests.

## Status update — 2026-12-16 — Priority 1 closed; controlled-QA deferral; Priority 2 ready (historical)

This update supersedes the 2026-12-15 counts and acceptance below where they conflict.

- **Task A backend capability/operational closure complete:** 6 tenant HTTP routes + 40 host-only `--social-provider-operator` operations wired (mutations require `--confirm-write`; private 0600 outputs; no tenant bypass/no UI). Current matrix **229 reviewed = 165 implemented / 35 deferred_outside_instagram_plan / 26 not_instagram / 3 provider_restricted**; live contract revision `2.20261216.131309`, sha256 `ea462f96ea2ad4be8acdb149d43b0bd0d54c388ae39633fe9d0c6e1fa9a5381c`; two new Ads operations deferred.
- **Verified/deployed:** full Verify Vitreum **49807911650** succeeded on `e2bb301f340718327c2aca16796760ca92de940e`; canonical artifact **17006460927** digest `sha256:b462e2b80e5e85caa909b7fffd1fbcbed28663c718c8aa8c0c329baab293b56d`; archive `sha256:da28c9ea48758c57e931424a21c52e3e2c5bff2b3832944eb6fa9883f0442fa6`; deployed same artifact, `ready.json`/`current` match, local/origin/public health `200 Healthy`. Deployed binary passed read-only live acceptance for `usage` (11-field typed JSON), `getConnectionSettings`, and `listProfiles` (8 profiles), provider HTTP 200 each, private 0600 outputs, no provider writes. Evidence: `runtime/vitreum-development/acceptance/e2bb301.../`.
- **Task A organic inbound remains open** (G3) — synthetic/negative fixtures are not organic delivery. **Controlled provider writes remain unexecuted** and require controlled QA fixtures + explicit owner authorization. **Task B** mobile `vitreum_1`/off-host restore acceptance remains open (G4), but off-host restore must be proven during Priority 2 (`P1-02.13`), not deferred indefinitely.
- **Owner-approved deferral policy:** remaining live proofs may be run as focused controlled QA at each consuming feature gate with explicit authorization before release; never first real customer data as first test. Contract/unit tests remain. P1-04.6 stays `in_progress` as a deferred acceptance gate.
- **Priority 2 status:** ready, NOT started — wait for explicit owner confirmation. Binding requirements from the 2026-12-16 top section of `HANDOFF_CURRENT.md`, ADR-0001 and `P1-02.11`: native Floebrowser 0.1.28 + `DOMBrowserView` with thinnest host layer; repair order upstream -> integration -> minimal patch -> stop/evidence; remove thick current dev patches (`patch-floebrowser.mjs`, password-shadow, BFCache/mobileViewport/touch/focus hooks); headless/Ozone-headless-safe normal identity without `xvfb-run`; preview-layer viewport adapts only while source Vitreum Browser viewport stays constant; presentation projection-only; natural browsing/password reveal-remask/human challenges without anti-detect or CAPTCHA bypass; authenticated lease bound to tenant/user/profile/session; login-once durable encrypted profile session; no raster fallback; no zero-ban claim. Reconcile unmerged `task/captcha-dom-projection-fidelity` (`66613e7`) in one clean branch.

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


Date: 2026-12-13
Repository: `vitreum`
Branch: `dev`

## RESUME UPDATE — 2026-12-14 — RETURN TO THE SAME CODEX SESSION

This section is the authoritative progress delta for resuming Codex session `01a26fe4-9ead-7ca1-95e4-447a64c92750`. It supersedes stale progress/status statements below, but **does not change** the frozen Task A/Task B architecture or completion criteria.

### Collision-safe session state

- The original Codex TUI was resumed at 2026-12-14 13:29 UTC with `codex --no-daemon resume 01a26fe4-9ead-7ca1-95e4-447a64c92750`.
- Its last actual turn remains `01a273bc-4924-7fe3-93d2-575ec8d57aaf`, which ended with **"Your workspace is out of credits. Add credits to continue."**
- After resume, persistent Codex logs contain only `thread/resume` / shell-snapshot initialization. There is **no later `turn_input` or source-mutating tool activity**.
- The resumed Codex process has no open Vitreum repository file descriptors. It is safe to resume from the repository state below after re-fetching `origin/dev`.

### Exact implementation state handed back to Codex

Before this documentation-only handoff update:

- `dev == origin/dev == 5ed113156f33b8222313ee63f0437e6a4753857d`;
- ahead/behind = `0/0`;
- the only dirty file is the pre-existing task authority `.developer/planner/tasks.json`;
- preserve that file exactly; do not reset, stash, clean, overwrite, absorb or stage it;
- canonical Task A `4500e18f-0ddf-4291-b8ac-9aa6522906f3` remains `in_progress`;
- canonical Task B `d7098941-99a8-4534-ae68-834f38a06784` remains `in_progress`.

ChatGPT took over after Codex stopped at `31b1acfd28adf36123a08b55259fa92d28dd40b0`. The following source commits were added on `dev` while Codex was unavailable:

1. `6e5bb1a6bf0067565cca0f8bfaf563f4f60da131` — Add Instagram media upload-link workflow
2. `55932c80e66bfde9dafdaa2216e4f0f0f060a5a4` — Sync Instagram upload-link OpenAPI contract
3. `35c18d249f53c02bfe3e49f357f05effe61d0658` — Review current Zernio request and webhook drift
4. `00d95f853ab5e2d455ae2b6519f0845714856313` — Refresh current Zernio request review
5. `3bb468d095538ed62785627374b5bc85a62ff8d8` — Review remaining Zernio request drift
6. `3a43f9f4ca7d9dd99dc0af44a73313edc7878726` — Refresh Zernio typed projection
7. `8ba30bcb1938e7d763b1fafcf30d7b9421e1afca` — Update Zernio projection fixtures
8. `cdc1c910d64072b49f3c4c7158aa888acc006651` — Add direct Instagram media upload workflow
9. `5ed113156f33b8222313ee63f0437e6a4753857d` — Narrow media upload ticket types

Current single capability matrix authority:

- 210 reviewed operations;
- 160 `customerUsable=true`;
- **55 implemented / 105 missing_must_implement**;
- adapter mappings: **106/160**;
- Admin reachability: **95/160**;
- product reachability: **75/160**;
- tests: **75/160**.

Compared with the `31b1acf` takeover point, this is **+4 implemented** and **-4 missing**, with product/test reachability **71 -> 75**. Adapter/Admin coverage is unchanged.

The media-upload work now committed as implemented is:

- `createMediaUploadLink`;
- `getMediaUploadLink`;
- `createMediaUpload`;
- `completeMediaUpload`.

`createMediaPreparation` was investigated during takeover but **was not committed** and remains `missing_must_implement` with no product reachability/tests. Treat the repository/matrix as authority; do not assume any transient uncommitted preparation experiment exists.

### Hosted evidence and current blocking failures

Reusable green evidence:

- `8ba30bcb...` targeted Verify Vitreum run **49288563144** succeeded: backend build/tests, generated OpenAPI, NuGet lock check, live Zernio v2 drift, typed projection completeness, and product Zernio verification all passed.
- On current implementation SHA `5ed113156f33b8222313ee63f0437e6a4753857d`, run **49293180740** has `product-verify=success`; its **Zernio verification step passed**.

The current source candidate is **not hosted-green yet**. Repair these two exact failures before implementing more capability rows:

1. Backend targeted run **49293180740** fails at `Build backend`:
   - `backend/src/Vitreum.Admin/InstagramPublishingController.cs(192,56)`
   - `CS1503: Argument 3: cannot convert from 'decimal?' to 'long?'`.
2. Frontend targeted run **49293189988** fails at `Typecheck frontend`:
   - `frontend/src/features/instagram/InstagramPublishingMedia.tsx(138,12)`
   - `TS2322: Type 'string | null | undefined' is not assignable to type 'string | undefined'`.
   - Run **49290748823** failed at the same frontend typecheck scope earlier.

Do **not** call the direct-upload batch accepted until those exact scopes are repaired and rerun successfully. Do not rerun the already-green unchanged Zernio/provider/projection gates just for reassurance.

### Exact continuation order

1. Re-fetch `origin/dev` and establish the true current HEAD. This handoff update itself is documentation-only and may advance `dev` beyond implementation SHA `5ed113156f33b8222313ee63f0437e6a4753857d`; do not confuse that docs commit with a new implementation candidate.
2. Preserve `.developer/planner/tasks.json` and the two canonical task identities.
3. Fix only the two proven current-head compile/type errors above, commit/push a minimal coherent repair, and rerun only the invalidated targeted backend/Zernio and frontend scopes.
4. Once the direct-upload batch is genuinely green, continue Task A from **`createMediaPreparation`** using the current live provider contract and existing publishing composer. Do not create a synthetic/generic media API or polling architecture.
5. Continue the remaining **105** customer-usable parity rows in small coherent batches with current provider evidence, typed/provider-neutral contracts, existing product/Admin reachability, focused tests and same-batch matrix updates.
6. Keep the existing organic real-Instagram interaction requirement for final Task A live acceptance; fixtures/provider tests do not replace it.
7. No Task B source implementation was changed during this ChatGPT takeover. Resume Task B from its existing accepted FloeBrowser evidence and open live-acceptance/off-host-restore criteria below; do not replay already-green browser qualification gates.
8. No final full Verify/build/deploy/live acceptance was completed during this takeover.


The owner authorizes Codex to work directly on `dev` for this mission.

This handoff has exactly two implementation scopes:

1. complete the inbound Zernio/Instagram event path into Admin beyond DM;
2. make Advanced Second Login in the Dedicated Vitreum Browser behave like a normal browser, including real challenge/reCAPTCHA interaction and durable session/profile continuity.

Do not expand this mission into unrelated product work.

## Architecture freeze for this mission

Task A architecture is already decided by `ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md`. Codex is expected to implement and verify it, not redesign it.

Do not add an abstraction, package, queue, broker, fallback parser, generic metadata store, compatibility layer, or parallel path unless direct source/provider evidence proves the frozen design cannot satisfy a required invariant. If such contradictory evidence appears, stop that part of implementation, record the evidence, and update the governing ADR explicitly before proceeding.

When a custom path is superseded by the accepted framework-native path, remove the superseded production path in the same coherent batch. Do not leave old and new implementations active together.

For Task B, the product contract and presentation architecture are frozen: preserve the prior FloeBrowser `DOMBrowserView` live DOM projection experience. The end user must feel they are directly using the website, not watching a remote desktop. A full-page raster/screenshot/video/screencast/canvas presentation is not an acceptable final architecture. Preserve the Vitreum-owned Chromium runtime/profile/session authority and repair the DOM projection in the priority order defined in Task B below. The browser's network route is a separate, replaceable concern; Xray is only a current Development route choice and is not part of FloeBrowser, DOM projection, or browser identity.

## 1. Onboard before mutation

Follow the repository's current authority, especially:

- `VITREUM_PROJECT_REFERENCE.md` §23;
- `.developer/PROJECT_POLICY.md` and effective GitRules;
- `HANDOFF_CURRENT.md`;
- current Shrimp state;
- `docs/architecture/ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md` as the binding Task A event contract;
- relevant browser ADR/architecture;
- current source, tests, Git state, CI/deployment evidence.

Docs are not enough. Build the mental model from current source/tests/configuration before changing code.

### Shrimp

Use the canonical project Shrimp authority.

Create and own two dedicated execution tasks for these two scopes if exact current equivalents do not already exist. If equivalent tasks already exist, reuse/update them instead of duplicating them.

Keep the two tasks explicit through implementation, verification and completion. Do not create a separate private planner/task system.

## 2. Delivery discipline

Use the repository's efficient continuous-delivery policy.

During implementation:

- inspect and implement a coherent batch before broad verification;
- local work is source inspection/editing, Git operations and cheap sanitation such as `git diff --check`;
- executable verification belongs in hosted CI when the repository provides it;
- use only the smallest invalidated hosted gate when new evidence is actually needed;
- do not rerun already-green gates that the new diff did not invalidate;
- after a failure, fix the proven cause and rerun only the affected gate/downstream evidence;
- do not take full verification after every small edit.

For the final candidate:

1. freeze the exact `dev` SHA;
2. run one final full hosted Verify Vitreum;
3. build the canonical artifact once from that accepted SHA;
4. deploy that same artifact to Development;
5. run one live acceptance pass for the behaviors that CI cannot prove.

Do not rebuild or retest source on the target. Do not touch `main` or Production.

Preserve unrelated dirty/untracked work.

---

# TASK A — COMPLETE INSTAGRAM/ZERNIO PRODUCT CAPABILITY + INBOUND EVENTS INTO ADMIN

## Completion invariant — no more "catalog-only means complete"

Task A is not allowed to close merely because inbound comments/mentions work. It also owns closure of the previously narrowed Zernio/Instagram completeness definition.

### Owner scope override — 2026-12-14

The implementation boundary is now the connected Instagram social-account capability set. Current Zernio pricing and live OpenAPI `2.20261214.155407` were reviewed operation-by-operation.

- Continue the **63** customer `missing_must_implement` rows that are usable through the connected Instagram account.
- Keep all Automation/Webhook completeness work in scope; the 25 current `catalog_only_explicit_role` rows are Automation/Webhook operations available under the social-account platform.
- Treat the **32** customer rows marked `deferred_outside_instagram_plan` as non-blocking and do not implement them unless the owner later expands scope. They require a separate Ads connection/add-on/provider entitlement, store connection, or creator-campaign extra-account surface.
- For shared multi-product endpoints, implement only the Instagram-applicable branch; unrelated product/network branches are deferred sub-scope.
- Do not remove already implemented behavior merely because it is outside this newly narrowed scope.

Binding completeness authority:

`research/p1-04-5-zernio-completeness/ZERNIO_GROWTH_COACH_HANDOFF.md`

The owner requirement is:

- every Instagram-relevant Zernio operation that is useful to Vitreum must be `implemented_consumable` in the appropriate real surface;
- customer-facing capabilities belong in the customer/product surface;
- useful provider-operator capabilities belong in an explicit Owner/Operator surface;
- `optional` does not mean implementation may remain catalog-only when the capability is still relevant;
- `catalog_only_explicit_role` is unresolved work, not Done;
- the current 33 catalog-only relevant capabilities must each become consumable unless the owner explicitly approves that exact operation as excluded;
- the existing 65 exclusions must be re-audited against current owner intent and provider evidence; an implementation agent may propose an exclusion but may not self-approve it as equivalent to completeness;
- completion requires zero owner-relevant catalog-only operations and zero unresolved/unapproved exclusions.

Do not turn this into implementation of all 1,262 Zernio OpenAPI operations. The boundary is the reviewed Instagram/Vitreum-relevant surface plus any newly discovered Instagram-relevant operation. But within that boundary, classification/catalog/schema generation alone never counts as implementation.

This completeness closure remains part of the existing Task A authority; do not create a third parallel task or a second capability matrix.

## What is already implemented

Do not reimplement the Zernio REST client or outbound Instagram operations.

Current Social ingress already accepts Zernio event families including messages, reactions, referrals, comments, mentions, conversation events, account events, publishing lifecycle and analytics events.

The missing part is downstream event interpretation.

Current source shows:

`backend/src/Vitreum.Social/ZernioEventNormalizer.cs`

fully validates and marks actionable inbound only for `social.message.received`.

Current:

`backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs`

requires normalized `ConversationId` and `SenderId`; otherwise it returns without creating/updating the Admin customer/conversation path.

So the gap is not "missing Zernio endpoints".

The gap is:

> raw webhook event received and stored -> correct typed internal event -> correct Admin/customer/activity state

That translation is complete for DM, but not complete for the other supported Instagram interaction events.

## Required result

Keep one canonical path and evolve the current implementation in place:

`Zernio webhook -> SocialIngressReceipt -> strict provider DTO -> typed canonical Social ETO -> ABP event bus -> domain handler`

`docs/architecture/ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md` revision 2 is binding for Task A.

Do not invent a competing event schema, consumer framework, queue store, generic metadata bag, fallback parser, or second event pipeline.

### Non-negotiable implementation consequences

- Replace the current message-shaped normalizer with strict event-family webhook DTOs.
- Use `System.Text.Json` strict unmapped-member rejection for the webhook path. An unknown property is `provider_schema_drift`; it is not copied into canonical storage.
- Do not add `ProviderExtensionsJson`, `UnknownFields`, `DetailsJson` or any raw/generic JSON field to canonical Social contracts.
- Keep raw provider JSON only inside the Social ingress receipt while pending/failed/schema-drift; clear it after successful processing.
- Treat every known provider DTO field explicitly as Canonical, TransportOnly, or Drop(reason). No speculative "store for future use" fields.
- Create one runtime `ZernioWebhookContractRegistry` (or equivalent) as the only supported-event/mapping authority used by ingress, canonicalization and tests.
- Canonical events are typed .NET ETOs. They must not expose raw JSON, `JsonElement`, `object`, arbitrary dictionaries or extension bags.
- Replace the custom `ISocialInboundConsumer` fan-out with ABP Event Bus handlers for Social -> Admin/module dispatch.
- Keep event handlers local-state only. They may persist/schedule later work, but must not call Zernio, AI providers or other long-running external services inside the ingestion transaction.
- Reuse ABP correlation/error/audit/unit-of-work infrastructure and the existing OpenTelemetry path. Do not create a Social-specific tracing/error framework.
- Keep PostgreSQL as the single durable receipt/retry authority.
- Remove the fixed two-second dequeue loop using the existing PostgreSQL/Npgsql stack: LISTEN/NOTIFY wake hint, startup/reconnect recovery drain, `FOR UPDATE SKIP LOCKED` claims, and a one-shot deadline for the earliest future retry.
- Do not move this queue to ABP Background Jobs; the default ABP job worker itself polls and would duplicate the durable queue/retry authority.
- Do not introduce Redis, RabbitMQ, Kafka, Hangfire, Quartz or another queue/broker for this task.
- Instagram/Zernio interaction discovery remains webhook/event-driven. Never poll the provider periodically to discover DMs, comments, mentions or other interactions.

### Event semantics

At minimum, implement the supported Instagram interaction families according to the real provider contract:

- messages/DMs;
- comments;
- mentions;
- reactions;
- referrals;
- relevant conversation/control events.

Account, publishing and analytics lifecycle events must also receive intentional typed handling, but they must not be forced into customer chat memory.

The stable Vitreum account identity is the existing account binding. Zernio account/profile identifiers remain provider routing/provenance, not a replacement business identity.

### Focused acceptance

Prove distinct properties, not redundant permutations:

- DM remains correct;
- comment and mention events map to the correct tenant/account/actor/resource and reach the intended Admin relationship/activity state;
- reaction/referral semantics match the provider and are not converted into synthetic DMs;
- lifecycle events remain deterministic and do not invoke AI merely because they arrived through the webhook;
- an unknown JSON property fails strict deserialization as schema drift and emits no canonical event;
- every strict provider DTO property has an explicit Canonical/TransportOnly/Drop(reason) policy;
- every supported provider event exists exactly once in the runtime registry;
- no production consumer outside the Social provider boundary reads raw ingress JSON;
- canonical ETOs contain no generic/raw JSON or arbitrary metadata bags;
- successful processing clears the raw body; failed/schema-drift processing keeps repair evidence under the existing owner-approved retention behavior;
- duplicate delivery is idempotent; same event id with a different payload hash is visible as an integrity conflict;
- tenant/account ambiguity fails closed;
- Admin consumes typed ABP ETOs, not provider JSON;
- correlation remains traceable through the existing ABP/OpenTelemetry path;
- a committed receipt wakes processing without a fixed polling interval;
- a missed notification during downtime is recovered by startup/reconnect drain;
- concurrent workers cannot double-claim work;
- retry deadlines wake without periodic database polling.

Do not declare Task A complete while supported interaction events are still only raw provider rows, while canonical contracts contain an escape-hatch JSON bag, while the custom Social consumer framework remains active, or while fixed-interval dequeue polling remains active.

---

# TASK B — MAKE ADVANCED SECOND LOGIN A NORMAL BROWSER EXPERIENCE

## Product requirement

The projected browser seen by the user must behave as naturally as the real website in a normal browser.

The source Vitreum-owned Chrome page is the authority.

Vitreum must not change Instagram/Meta page behavior merely to make projection easier.

The user should not need to understand that the page is being projected.

Inside the projected page there should be no Vitreum-specific cursor, duplicated site control, artificial input semantics, full-page status cover or other presentation layer that changes how the original website behaves.

Normal browser/page behavior must work:

- tap/click/pointer;
- focus/blur;
- text input and mobile IME;
- Backspace/Delete/Enter/paste;
- page and nested scrolling;
- same-origin and cross-origin iframes;
- modal/popup behavior used by the site;
- password eye reveal/hide;
- navigation and refresh;
- mobile viewport/keyboard resize;
- browser back/forward semantics as required by the product surface;
- naturally occurring Meta/Google challenge/reCAPTCHA.

No CAPTCHA automation, bypass or solving. The human owner solves the original challenge manually.

## Real incident to reproduce

On Android, the owner reached a Meta/Google reCAPTCHA screen inside Advanced Second Login and became effectively stuck.

The projected experience did not behave like a normal browser: the owner could not naturally progress/navigate through the challenge flow.

Also, Instagram's password eye toggle did not produce normal website behavior: the viewer continued to show bullets even when the real field should be revealed.

Treat these as real live acceptance blockers.

## Current source findings to validate/fix

### FloeBrowser password patch

`poc/instagram_connection/projection/patch_floebrowser.mjs`

currently patches FloeBrowser from:

`maskInputOptions: { password: true }`

to:

`maskInputOptions: { password: false }`

Do not keep a host-side plaintext projection patch merely to emulate the eye button.

The final behavior must be both source-faithful and secret-safe.

Passwords, OTPs, recovery codes and challenge answers must never be persisted or logged by Vitreum.

### Projection presentation

`advanced_projection_viewer.ts` uses FloeBrowser `DOMBrowserView`.

It also has a Vitreum projection-status layer; CSS can cover the projected page while status is shown.

Review all Vitreum-added viewer behavior and remove anything that unnecessarily changes or obscures the source page.

The target is not a Vitreum reimplementation of Instagram UI. It is the original browser experience faithfully presented and controlled.

### Projection authorization

`advanced_projection_server.mjs` currently attaches FloeBrowser with:

`authorize: () => true`

A random path token alone is not sufficient product authorization.

Bind the viewer lease to the authenticated Vitreum tenant/user/profile/session, allow only the authorized viewer, expire/revoke it correctly, and protect HTTP/WebSocket/resource access without exposing credentials.

### FloeBrowser DOM projection is the required final presentation

The owner explicitly requires the previous clean DOM-like FloeBrowser experience. Do not replace it with full-page pixels, screenshots, JPEG frames, video, screencast, canvas remote desktop, VNC-style presentation, or another rasterized browser surface.

Official FloeBrowser authority reviewed on 2026-12-13:

- `https://github.com/floegence/floebrowser`
- current upstream package version: `@floegence/floebrowser` `0.1.28`;
- current upstream runtime requirement: Node.js `>=26`;
- current upstream qualified rrweb family: `2.1.7`; do not independently upgrade `rrweb`, `@rrweb/record`, `@rrweb/replay`, `@rrweb/types`, `@rrweb/utils`, `rrdom` or `rrweb-snapshot` outside FloeBrowser's qualified pins;
- host and viewer must use the same FloeBrowser release/protocol version; version mismatch must fail closed rather than attempting compatibility replay;
- FloeBrowser describes itself as a DOM-based remote browser: the website executes in source Chromium; the client receives a live inert DOM projection and returns input to the source;
- it explicitly states there is no screen capture for the browser surface;
- the lower-level `DOMBrowserView` export is intended for products such as Vitreum that already provide their own product shell/browser chrome;
- current upstream documentation declares same-origin and cross-origin iframe DOM/styles/images/input/navigation, native text focus/carets, IME, paste, native selects, source scrolling, responsive viewport behavior, reconnect snapshots and user-operable DOM-based CAPTCHA widgets;
- cross-origin frames use rrweb's cross-origin mirror API plus source-frame sessions; input is mapped back to source coordinates after frame hit-testing;
- the source page remains authoritative; website JavaScript never runs in the viewer and the projected nested frames remain scriptless;
- password inputs intentionally retain rrweb masking; this is a security property to preserve, not a defect to disable;
- DOM projection can still require site-specific qualification: image CAPTCHA challenges and anti-automation/site admission are not guaranteed by FloeBrowser and must never be bypassed;
- full-screen raster capture is not the documented browser-surface architecture. Canvas/video element forwarding is element-scoped media support and must not be confused with replacing the whole page by pixels.

The prior Vitreum integration pinned `@floegence/floebrowser` `0.1.27`. Qualify `0.1.28` first against the exact Vitreum mobile acceptance matrix before writing or carrying any fork. Do not infer a FloeBrowser limitation from the old pin, from one Instagram flow, or from a Vitreum adapter defect.

Required implementation order:

1. Restore the prior `DOMBrowserView` architecture and qualify the current upstream FloeBrowser release with the Vitreum-owned existing Chromium target.
2. Fix Vitreum adapter/configuration/integration defects first.
3. If a concrete upstream FloeBrowser defect remains, implement the smallest maintainable FloeBrowser patch/fork required for that proven defect and keep the DOM architecture.
4. If a defect is still proven impossible to solve in FloeBrowser after the above evidence, **stop Task B and return the exact evidence to the owner**. Codex is not authorized to replace FloeBrowser on its own.
5. A same-class alternative live DOM/native-interaction projection library may be evaluated only after an explicit owner architecture decision. A Vitreum-owned DOM projection implementation may be considered only after a further explicit owner decision that no suitable library can satisfy the proven requirement.

Do not skip levels in this hierarchy. Do not infer a fundamental limitation from one failing site flow or from the old `0.1.27` pin. No implementation difficulty, deadline, test failure, provider challenge, or network-route issue authorizes raster/cast fallback or unilateral presentation redesign.

#### Password reveal contract

Do not restore the old `maskInputOptions: { password: false }` patch. Source-to-viewer password content stays masked.

The secure target behavior is:

- normal password input is forwarded to the source Chromium;
- only the currently authenticated viewer may keep the value it personally typed in ephemeral client memory;
- when the source website changes that exact field from `type=password` to `type=text`, the viewer may reveal only that local typed shadow value for that viewer;
- when the source changes it back to password, mask it again;
- if the value was not typed by this viewer, do not reveal it;
- never send source password plaintext through the projection stream;
- never persist, log, audit, telemetry-record, screenshot or broadcast password/OTP/recovery/challenge values;
- clear the client secret shadow on navigation, reload, document/target replacement, disconnect, viewer revoke, field removal, logout and session close.

Implement this at the narrowest FloeBrowser/Vitreum viewer-input boundary that preserves upstream masking and source authority.

#### Cross-origin challenge/reCAPTCHA contract

Use FloeBrowser's cross-origin frame recording, resource capture, source hit-testing/input mapping and scriptless nested iframe replay. First prove whether the old failure was caused by the Vitreum adapter or the old pinned version.

A naturally occurring Meta/Google challenge must remain a real human interaction. No challenge solving, automation, bypass or provider-detection evasion is allowed.

For a naturally occurring DOM-based challenge, the projected experience must allow the human to see, focus, tap/click, scroll and navigate it normally. Image challenges and provider anti-automation acceptance require real site qualification; if a concrete FloeBrowser defect is reproduced, fix/fork that defect while preserving DOM projection rather than falling back to raster screen streaming.

#### Presentation cleanliness

Use `DOMBrowserView` or the equivalent lower-level projection-only surface. Vitreum already owns the product shell; do not mount FloeBrowser standalone browser chrome or add a Vitreum Back/Forward/Reload toolbar over the website unless the owner explicitly requests it later.

Remove full-page status overlays that cover a usable projected page. Connection/recovery messaging may exist outside or unobtrusively around the projection without making the user feel they are operating a remote-desktop product.

Preserve the security/session/profile improvements already made by Codex: authenticated viewer lease, tenant/user/profile/session binding, one authorized controller, revoke/expiry, Dedicated Vitreum Chromium ownership, durable profile/checkpoint/recovery and fail-closed authorization.

Keep network routing orthogonal. The Dedicated Vitreum Browser may currently use Xray in Development, and may use another approved route later, without changing browser identity, profile/session semantics, or the FloeBrowser presentation architecture. FloeBrowser must not depend on Xray-specific behavior. Projection bugs must not be solved in the network layer, and network-route changes must not redesign presentation.

The current CDP JPEG/canvas screencast implementation is rejected as the final product presentation. Once DOM projection is restored and verified, remove the raster full-page presentation from the production path; do not keep it as a runtime fallback.

Do not keep two presentation implementations active.

## Durable session/profile requirement

Do not rewrite the existing browser/profile subsystem from scratch.

Reuse and harden the existing `PortableProfileStore`, controller/runtime/session model.

Current known issues include:

- controlled `stop()` checkpoints the profile;
- unexpected browser death in `ChromeController._reap()` currently just drops active state;
- local live profile and local encrypted artifact can share one machine/disk failure domain;
- local key mode can place the key beside the artifact.

Required end state:

- successful authentication is not considered durable until a consistent encrypted checkpoint is committed;
- artifact storage survives loss/replacement of the active server/disk;
- encryption key authority is independent of artifact storage;
- last-known-good/version/integrity are preserved;
- wrong tenant/profile/key/corrupt artifact fails closed;
- Customer and internal Scout profiles remain separate;
- one profile cannot be writable in two active runtimes;
- restore onto a clean compatible target/path is proven without password re-entry;
- exact Instagram identity is verified after restore.

Do not perform social writes for this browser acceptance.

## Browser live acceptance

Unit tests alone are insufficient.

After hosted verification/build/deploy, prove the deployed Development experience on real mobile behavior.

Use the normal product route and the real Dedicated Vitreum Browser.

A naturally occurring challenge may be completed manually by the owner; do not artificially provoke one.

Do not mark the browser task complete until the projected login/challenge experience is behaviorally equivalent to a normal browser for the required flow and the authenticated profile survives the required restart/clean-target restore evidence.

---

# FINAL REPORT

For each Shrimp task report:

- root cause;
- files changed;
- architecture decision;
- tests/evidence actually run;
- hosted CI run IDs;
- exact final SHA;
- canonical artifact ID/digest;
- Development deployment evidence;
- live acceptance evidence;
- remaining risk/blocker, if any.

For Task A explicitly state which Zernio inbound event families are now normalized and where they land.

For Task B explicitly state how FloeBrowser `DOMBrowserView` was restored/updated/fixed, which exact upstream or narrow fork version is used, and what live evidence proves the previous natural DOM-like browser experience. Do not report a replacement unless the repository contains a newer explicit owner architecture decision authorizing that replacement.

Do not report a finding as solved without evidence.
