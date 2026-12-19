# HANDOFF ARCHIVE through 2026-12-18 — Vitreum

> **HISTORICAL EVIDENCE ONLY — superseded by `HANDOFF_CURRENT.md` on 2026-12-19.** Retained for continuity/rationale and as provenance for earlier checkpoints. It contains stale operational state and at least one known false claim (the Zustand `frontend/src/shared/appStore.ts` store does not exist in current source). Never treat this file as current state, task authority, or workflow authority; use current Git, Shrimp MCP, hosted CI/artifact, live runtime evidence, and `HANDOFF_CURRENT.md`.

## Current continuation checkpoint — 2026-12-18 — Direct-to-dev workflow and Development integration

This section supersedes older checkpoints below where they conflict.

- **Workflow and branch state:** `dev` is the single active routine development branch (direct-to-dev) in the persistent canonical checkout `/var/lib/developer/repositories/vitreum`; `main` remains Production-only with explicit owner-controlled promotion. Existing feature branches and their worktrees (including Coach, Dashboard, Admin, and Instagram/API work) are preserved untouched. See current Git, hosted CI/artifact, live runtime evidence and the session auto-memory checkpoint for exact current SHA, verification, and deployment state. The 2026-12-17 checkpoint below is historical evidence of the preceding release.
- **Internal name:** `Vitreum Browser` / `VitreumBrowser` everywhere in backend, contracts, frontend, bridge, projection, runtime, ops, CI and documentation. Customer feature name: **Advanced Coaching** (route `/instagram-coaching`), with actions **Activate Advanced Coaching**, **Advanced Coaching is on**, and **Deactivate Advanced Coaching**. Authoritative product rules: `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md`.
- **Central architecture:** TanStack Query owns server state; one typed Zustand store (`frontend/src/shared/appStore.ts`) owns shared client workflow state with selector hooks; React Router owns URL state; local React state is limited to ephemeral UI. Shared loading primitives live in `frontend/src/shared/LoadingState.tsx`.
- **Central errors:** backend `VitreumExceptionToErrorInfoConverter` + `VitreumErrorCatalog` centralize safe client messages for `identity.*` and `social.*`; frontend `frontend/src/api/errors.ts` centralizes the matching catalog, `normalizeApiError`, `getErrorMessage` and `googleAuthErrorMessage`. Sensitive exception details and stack traces stay server-side.
- **Advanced Coaching login UX:** full-screen FloeBrowser DOM projection iframe with no Instagram top bar or Close button, clean full-height Instagram, `Secured by Vitreum` appended after the page (never overlaid), Escape cancels, generic loading indicator until the actual page is ready, automatic smooth close/handoff after authentication, top progress bar and success state, no customer-facing session/saved-session wording.
- **Deactivation separation:** deactivating Advanced Coaching removes only Instagram login cookies/origin storage from the customer browser profile while preserving the durable profile and encrypted checkpoint; the official Zernio/Instagram connection remains connected. The Vitreum shell sign-out removes only the Vitreum login.
- **Owner-intent alignment and token-efficiency audit (2026-12-18):** current testing-account authorization is reconciled in `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md` (known QA fixtures are not an exclusive allowlist; owner-provided accounts/resources are authorized for intended development/testing/verification; official-binding identity verification, fail-closed mismatches, credential secrecy, no Instagram writes, and human-only challenge stops remain). Harness rules were tightened for one-background-CI-watch/no-polling, batched deferred MCP schema loading, targeted reads/semantic lookup, and natural-boundary checkpoint/focused compaction. Full deliverables are in `.claude/references/2026-12-18-owner-intent-policy-and-token-audit.md`; no product code, settings, services, or deployment state changed by the audit.
- **Historical checkpoints below** remain evidence of earlier states; where they mention old names, routes, session wording or outdated behavior, the current sections/authorities and live code take precedence.

## Current continuation checkpoint — 2026-12-16 — Priority 1 closed, Priority 2 ready (historical)

This is the current continuation override. Older sections below remain historical evidence unless contradicted here.

- **Priority 1 closure — implemented, hosted-verified, deployed, read-only accepted.** PR #1 (`4c2c9df`) wired all 46 previously unwired mapped/tested operations: **6 tenant-authorized HTTP routes** in `InstagramConnectionsController`/`InstagramMentionsController` (business-partners GET/POST, businesses GET, page users GET, ad-accounts GET, media mention reply POST) and **40 host-only operator CLI gateway operations** via `--social-provider-operator` (writes require `--confirm-write`; every output is a new private 0600 file; no tenant HTTP bypass; no new UI). PR #2 refreshed the live Zernio contract and typed projection and merged to `dev` at `e2bb301f340718327c2aca16796760ca92de940e`. Reviewed live contract revision `2.20261216.131309`, sha256 `ea462f96ea2ad4be8acdb149d43b0bd0d54c388ae39633fe9d0c6e1fa9a5381c` (1292 operations / 921 paths / 170 included / 64 excluded); two new Ads operations (`createAdAccountRfPrediction`, `listPartnershipContent`) were classified `deferred_outside_instagram_plan`. Current matrix: **229 reviewed = 165 implemented / 35 deferred_outside_instagram_plan / 26 not_instagram / 3 provider_restricted**. Documentation-only OpenAPI keys (`description`, `example`, `examples`, `title`, `summary`) are excluded from semantic drift hashing; schema/field/constraint changes remain blocking.
- **Hosted verification and canonical deployment.** Full Verify Vitreum run **49807911650** succeeded on `dev` SHA `e2bb301f340718327c2aca16796760ca92de940e` with `scope=full, build_artifacts=true`: product job `153458221798`, backend job `153458222538` (live drift + typed projection completeness actually ran and passed), frontend job `153459342071`, build job `153459967371`. Canonical artifact **17006460927** (`vitreum-e2bb301f340718327c2aca16796760ca92de940e`), GitHub digest `sha256:b462e2b80e5e85caa909b7fffd1fbcbed28663c718c8aa8c0c329baab293b56d`; downloaded archive checksum `sha256:da28c9ea48758c57e931424a21c52e3e2c5bff2b3832944eb6fa9883f0442fa6`; manifest SHA matched. Same verified bundle activated at `/var/lib/developer/runtime/vitreum-development/releases/e2bb301f340718327c2aca16796760ca92de940e`; `current` and `ready.json` match; local `5055`, origin `8790`, and public `https://vitreum-dev.7x0.ir/health/ready` all returned `200 Healthy`; `rebuiltOnTarget=false`. Safe artifact copy retained at `/var/lib/developer/runtime/vitreum-artifacts/e2bb301f340718327c2aca16796760ca92de940e/`.
- **Bounded read-only live acceptance on the deployed binary.** `Vitreum.Host --social-provider-report usage "$OUT"` (syntax is `<kind> <output>`; there is no `--output` flag) exited 0 with provider HTTP 200 and a valid 11-field typed JSON report; `--social-provider-operator getConnectionSettings --output "$OUT"` exited 0 with `state=succeeded`, provider HTTP 200; `--social-provider-operator listProfiles --output "$OUT"` exited 0 with `state=succeeded`, provider HTTP 200, 8 profiles. All outputs were valid JSON, private mode 0600, with **no provider writes** (`socialWrites:false`). Private evidence: `/var/lib/developer/runtime/vitreum-development/acceptance/e2bb301f340718327c2aca16796760ca92de940e/` (`delivery-evidence.json`, `provider-read-evidence.json`, `provider-report.log`, private JSON/logs).
- **Read-only local state after activation.** 2 connected Instagram accounts across 2 tenants (2 distinct provider accounts, 2 distinct platform users); `VitreumSocialOutboundCommands` = **0** rows; `VitreumSocialInboundEvents` = **40** rows = 36 processed (30 `social.analytics.synced`, 4 historical `social.message.received`, 2 `social.comment.received`) + 4 quarantined (2 comment schema-drift fixtures, 2 unknown acceptance events). No credentials or payload values were printed.
- **Priority-1 documentation merged.** Closure ledger `research/p1-04-4-zernio-instagram-v2/PRIORITY_1_OPERATIONAL_AUDIT_2026-12-16.md` and matrix counts merged via docs-only PR #3 at `db58d568c5ee31c0859a7205139f849ba298975f` (workflow `paths-ignore` covers `**/*.md` and `.developer/**`). Gap ledger: G1 closed in code/deployment; G2 read-only acceptance closed; G3 organic inbound, G4 mobile `vitreum_1`/off-host restore, and controlled provider write acceptance remain open. P1-04.6 stays `in_progress` honestly as a deferred acceptance gate.
- **Owner-approved controlled-QA deferral policy.** Defer to focused controlled QA at the consuming feature gate: controlled provider writes until a workflow needs them; organic-inbound acceptance until feature integration; mobile `vitreum_1` and off-host restore for now; broader P1-04.6 criteria and new customer UI. Each consuming feature must get focused controlled-QA verification with explicit authorization before release, never first real customer data as the first test; existing contract/unit tests remain. Not deferred indefinitely: off-host durable restore is a core Browser/Advanced promise and must be proven during Priority 2 (`P1-02.13`); organic inbound must be proven with controlled QA before relying on it.
- **Priority 2 — ready, NOT started; wait for explicit owner confirmation.** Start `P1-02.11` (`d7098941-99a8-4534-ae68-834f38a06784`) only after confirmation. Keep the three independent layers (dedicated runtime/profile/session, replaceable network route adapter, presentation/projection) separate. Use `@floegence/floebrowser` `0.1.28` (Node >=26, rrweb `2.1.7`) natively with `DOMBrowserView`; no raster/screenshot/MJPEG/video/WebRTC/CDP-screencast/canvas/VNC fallback. Binding repair order: upstream Floebrowser -> Vitreum integration/config fix -> smallest maintainable Floebrowser patch/fork with reproducible evidence -> stop and return evidence to owner; no replacement library or Vitreum-owned DOM projection without explicit owner decision. Current dev is not accepted: `ops/development/run-stack.sh:226` launches `xvfb-run -a ... advanced_browser_bridge.py`; `poc/instagram_connection/projection/patch-floebrowser.mjs` applies a thick stack over 0.1.28 (password-mask/reveal override + `password-shadow.mjs`, BFCache hook, `mobileViewport` source resize/device-metrics at `advanced_projection_server.mjs:165`, custom touch protocol/engine + `touch-input.mjs`, viewer focus/type hooks); `advanced_projection_viewer.ts` uses `DOMBrowserView` and `setViewportMode("responsive")`. Run dedicated browser headless without Xvfb/display using an evaluated safe option (normal Chrome `--ozone-platform=headless` or pinned full Chromium modern headless), sandbox enabled, normal UA/client-hints, no automation/stealth/fingerprint/anti-detect flags, documenting honest residual limits and making no zero-ban claim. **Preview-layer viewport only** adapts to the customer device; the real source Vitreum Browser viewport stays constant. Presentation must be projection-only (no Floebrowser standalone chrome or Vitreum overlay covering usable page). Preserve natural pointer/touch/keyboard/IME/selection/copy/forms/frames/scroll/popup/navigation/password reveal-remask behavior and human-only Meta/Google challenges. Password contract: forward input to real Chrome; source-to-viewer content stays masked; only an authenticated viewer revealing the exact field it personally typed may reveal that ephemeral local shadow when the source toggles `password`->`text`, remask on toggle back, never stream/persist/log/audit/screenshot/broadcast source plaintext, clear on navigation/reload/document replacement/disconnect/revoke/field removal/logout/session close. Viewer lease must bind to authenticated tenant/user/profile/session with expiry and revocation protecting HTTP/WS/resources. Durable profile: one active runtime slot; one durable profile per customer; encrypted checkpoint committed before auth is durable; fail closed wrong tenant/profile/key/corrupt artifact; Customer/Scout separate; no writable profile in two runtimes; restore without password re-entry and verify exact expected Instagram identity. Off-host restore remains `P1-02.13` and must be proven during Priority 2. Reconcile unmerged `task/captcha-dom-projection-fidelity` (`66613e7`) in one clean branch, not blind merge.

## Current continuation checkpoint — 2026-12-14 — official connection sessions

- Source: `1efcd524e153be93ac322abcd03c90a2e5888774`; same `dev`, existing task IDs, inherited dirty policy/planner state preserved.
- Newly verified: `createConnection`, `getConnection`, `completeConnection`, `createConnectionCode`; existing service/port, typed options and callback selection, tenant-scoped provider preflight, existing verified identity binding. Separate from Advanced Second Login.
- Customer matrix: **83 implemented / 47 missing / 32 deferred**. Operator dispositions remain open.
- Focused backend **49374874648** green (tests + generated OpenAPI equality). Reuse frontend **49373885646** on `dc9fb775abc47ffc5e6d71370c0b36ef7749b09c`; later source changes were backend fixtures only.
- Both tasks remain `in_progress`. No full verification, canonical artifact or deployment for this checkpoint. Organic inbound, real mobile `vitreum_1` acceptance and approved off-host restore remain open. Preserve accepted FloeBrowser projection.
- Continue remaining useful capabilities immediately; bounded families are internal checkpoints.


Date: 2026-12-13
Branch: `dev`
Status: **P1-02.12 ACCEPTED — P1-02.11 DEPLOYED / CURRENT / MOBILE TOUCH FIXED; TEMP PSIPHON US ACTIVE**

## Current transfer override — 2026-12-14 — Zernio Instagram-plan scope correction

- Owner scope is now the **connected Instagram social account**, not every Zernio capability that happens to mention Instagram. Implement capabilities available with that account; defer separate purchased/connected product surfaces.
- Live Zernio OpenAPI review `2.20261214.155407` and current pricing/connection docs produced **32 owner-approved deferred customer rows**: 25 Ads, 5 Ads/creator metrics, 1 store catalog sync, 1 creator-campaign ad launch.
- Customer matrix after classification: **67/162 implemented, 63 `missing_must_implement`, 32 `deferred_outside_instagram_plan`**.
- Automations and Webhooks remain required: the provider-operator completeness matrix is **111 implemented-consumable / 25 catalog-only**, with all 25 catalog-only rows in Automation/Webhook families. Usage metering does not make these a separate plan.
- Shared multi-product endpoints are required only for their Instagram-applicable branch; unrelated Ads/WhatsApp/store/Drive/other-network branches are deferred sub-scope.
- Unique outstanding required operation IDs across customer + operator authorities are **75** (63 customer rows + 12 operator-only rows; 13 automation IDs overlap).
- No backend/frontend implementation was added or removed by this classification. Preserve the existing Codex WIP and continue only in-scope capability batches.
- Do not implement a `deferred_outside_instagram_plan` row unless the owner later explicitly expands scope. Do not delete already implemented out-of-scope behavior merely to conform to this decision.

## Current transfer override — 2026-12-14 — back to Codex

This section is the current implementation-continuity override. Older browser/live sections below remain evidence unless contradicted here.

- Original Codex session: `01a26fe4-9ead-7ca1-95e4-447a64c92750`. It is resumed in the TUI but idle: its last actual turn failed for credits, and there is no post-resume `turn_input` or source-mutating activity.
- Implementation state before this documentation-only handoff commit: `dev == origin/dev == 5ed113156f33b8222313ee63f0437e6a4753857d`, with only `.developer/planner/tasks.json` dirty. Preserve that planner file.
- Both delegated tasks remain `in_progress`: Task A `4500e18f-0ddf-4291-b8ac-9aa6522906f3`; Task B `d7098941-99a8-4534-ae68-834f38a06784`.
- Task A matrix is now **55/160 implemented, 105 missing**, adapter **106**, Admin **95**, product **75**, tests **75**.
- ChatGPT added the upload-link and browser-direct upload customer paths plus current Zernio request/webhook/projection refreshes after the prior `31b1acf` Codex stop point.
- Implemented media rows: `createMediaUploadLink`, `getMediaUploadLink`, `createMediaUpload`, `completeMediaUpload`.
- `createMediaPreparation` remains **missing_must_implement**; no preparation implementation is committed.
- Reusable green baseline: `8ba30bcb...` run **49288563144** passed backend/tests/OpenAPI/live Zernio drift/typed projection/product-Zernio.
- Current implementation SHA `5ed113156f33b8222313ee63f0437e6a4753857d` is **not green**:
  - run **49293180740**: product/Zernio verification green, backend build fails `InstagramPublishingController.cs(192,56)` with `decimal?` -> `long?` CS1503;
  - run **49293189988**: frontend typecheck fails `InstagramPublishingMedia.tsx(138,12)` with nullable-string TS2322.
- First Codex action: repair only those two proven failures and rerun only the invalidated scopes. Then continue Task A with `createMediaPreparation` and the remaining 105 customer parity rows.
- Task B was not modified during this takeover. Preserve all existing FloeBrowser `DOMBrowserView` qualification evidence; real `@vitreum_1` mobile acceptance and off-host durable restore remain open.
- No final full Verify, canonical build, Development deployment or final live acceptance was performed during this takeover.


## Architecture override — 2026-12-13

This section supersedes any older contradictory browser-presentation wording later in this Handoff.

- **Dedicated Vitreum Browser runtime**, **network route**, and **presentation/projection** are three independent layers. Do not merge their responsibilities.
- Xray, Psiphon, Flame or any later route is only a replaceable network adapter for the active browser session. It is not part of Vitreum Browser identity/profile/session semantics and is not part of the user-facing presentation architecture.
- Advanced Second Login presentation is frozen to the previous FloeBrowser `DOMBrowserView` live DOM experience. The source is the real Vitreum-owned Chromium tab; the user-facing surface is a live inert DOM projection with input returned to that source.
- Full-page screenshot, MJPEG, video, WebRTC screen stream, CDP screencast, full-page canvas, VNC/remote-desktop or any rasterized browser-surface presentation is prohibited as final behavior **and prohibited as a runtime fallback**.
- Repair order is binding: current upstream FloeBrowser + `DOMBrowserView` -> Vitreum integration/config fix -> smallest maintainable FloeBrowser patch/fork. If this still cannot satisfy a required invariant with reproducible evidence, the Agent stops and asks the owner. Tool replacement or Vitreum-owned equivalent DOM-projection implementation requires a new explicit owner architecture decision.
- Current official FloeBrowser authority is `@floegence/floebrowser` `0.1.28`, Node `>=26`, with the rrweb family pinned to `2.1.7`; host/viewer versions must match. Do not independently upgrade rrweb components.
- Zernio/Instagram completeness is not satisfied by catalog/schema coverage. Every owner-relevant Instagram operation must be implemented-consumable in its product/operator surface or explicitly excluded by the owner with concrete reason/provider evidence; an Agent may propose but may not self-approve exclusions.

## Latest live override — 2026-12-05

This section supersedes older contradictory operational lines later in this Handoff; retain those only as historical evidence.

- P1-02.12 is formally **ACCEPTED/completed** in Shrimp. The current Development executable is exact SHA `947364a8dcde7ca020be52b57d0004a0b899301a`; targeted frontend run `47565605294` and full Verify/build run `47565691495` succeeded. Canonical artifact `15951617891` (`sha256:8c64624b4b2438969d9cfbe039b921fb630c417d194bab90d3c45cf122b17d3d`) was exact-verified/activated. Local/public health is Healthy and public frontend bytes match the activated artifact (`sha256:679e25c6bb345e497dc2642dcf8b2ca619c2cf394615a57f3fe2b418e1b18063`).
- The user-reported mobile viewer interaction defect is confirmed and fixed. Pre-fix `AdvancedPage.tsx` used only `onMouseDown/onMouseUp`; mobile taps could refresh the screenshot without reaching the real browser. 947364a uses `onPointerDown/onPointerUp` plus `touch-none` while preserving natural-frame coordinate scaling and the existing backend CDP mouse contract. Hosted regression coverage proves touch-coordinate relay.
- Public owner-surface acceptance is explicit on `https://vitreum-dev.7x0.ir/advanced`: a fresh 390x844 DPR3/touch Dev tab started the viewer through the normal `Open real Instagram page` CTA; baseline XHR/fetch contained no viewer-input POSTs; one harmless touch pointerdown/up on the empty Instagram username field produced exactly two HTTP 200 POSTs to `/api/social/advanced/viewer/input` (request IDs `113` and `114`). No credential, OTP, resend, Continue or login submit was involved. Developer Preview URLs under `p-*.developer.7x0.ir` are static render/preview surfaces only and are not interactive Vitreum acceptance surfaces.
- Required mobile UX review remains complete. The bound product session is official `Connected` as `@vitreum_1`; Development remains isolated on PostgreSQL `55432`, bridge `1811`, backend `5055`, Caddy `8790`, with Production/legacy separate and untouched. Existing P1-02.12 official-binding and signed-event evidence remains valid.
- Flame trial remains unusable: fresh `time-30`/`time-600` sessions fail and direct upstream CONNECT returns `403`. The owner explicitly authorized **Psiphon headless US only as a temporary fallback**. The temporary sidecar is currently loopback-only on HTTP `18080` / SOCKS `18081`. After controlled ownership-transfer restart it neutrally qualified on current US exit `206.189.189.32`, distinct from host egress, and remains compatible with the existing Vitreum route adapter. Psiphon exit IP is not assumed sticky across sidecar restarts; country must remain US and neutral qualification is required before resumed account steps.
- The encrypted runtime route bundle is **temporarily** substituted so the existing route id points to local Psiphon. The recoverable Flame source-of-record is untouched. A byte-for-byte encrypted Flame backup is preserved at `/var/lib/developer/runtime/vitreum-development/qa/psiphon-temp/flame-canonical-backup.enc`; do not commit the temporary bundle and restore the Flame bundle when this temporary acceptance session ends.
- `vitreum_1` credential storage remains verified complete/exact. The pre-fix Psiphon login reached Instagram WhatsApp verification. The owner-supplied OTP was entered once and was not accepted; one `Get a new code` resend was attempted and no new code arrived. Do **not** reuse the prior OTP or spam resend.
- The 947364a deployment restart reset the interactive browser to a normal empty Instagram login form. A fresh viewer is currently active over the temporary Psiphon route for direct owner interaction. Owner testing must use `https://vitreum-dev.7x0.ir/advanced`, not any `p-*.developer.7x0.ir` preview URL. Public Dev has no service worker and loads a hashed frontend asset; an already-open stale tab can keep old JavaScript until it is reloaded or closed/reopened. Close old preview/Dev tabs if needed, then open/reload the public Dev URL; taps on the viewer now relay through Pointer events. Any further login/WhatsApp flow must restart from the current login page and retain the existing challenge/restriction/wrong-account hard-stop rules.
- Live Shrimp P1-02.11 is the current task authority. Older pre-947364a, pre-Psiphon, mouse-only, or pre-restart WhatsApp-page instructions below are historical unless explicitly reasserted.

## 0. Mandatory onboarding for the next chat

Developer already injects the current `.developer/PROJECT_POLICY.md` and effective GitRules when this repository is opened. Before changing source or delegating work, read/use the remaining authorities by scope:

1. `VITREUM_PROJECT_REFERENCE.md` for product meaning;
2. live Shrimp task graph for scope, dependencies, status and acceptance;
3. the latest current section of this Handoff for implementation continuity;
4. relevant ADRs/architecture locks;
5. current Git status/source, hosted CI/artifact evidence and live runtime evidence.

Do not continue from memory alone. If this Handoff conflicts with live Shrimp/Git/CI/runtime evidence, follow the live evidence and update the Handoff rather than preserving stale instructions. Repository branching/integration rules live in `PROJECT_POLICY.md` plus injected GitRules and are not redefined here.

## 1. Product anchor

Vitreum's current foundation objective is still capability proof, not final intelligence definition.

Current kernel:

```text
Vitreum Identity / Tenant
        +
Official Social Plane (Zernio/API)
        +
Advanced Plane (authorized customer browser session)
        =
Account Operating Plane
```

Final definitions of Admin / Coach / Content remain **OPEN**. Do not freeze them while completing the browser/account-control foundation.

**Phase-1 UX decision:** customer-facing Vitreum is **mobile-view only**. Desktop-view is not a Phase-1 product/UX acceptance target. After Development is live, the current second-login UX is a working baseline to be reviewed openly against all Vitreum/Zernio/browser capabilities before real Instagram acceptance.

## 2. Accepted executable baseline

Latest full-green executable checkpoint:

- executable code SHA: `60f7e77c81b55ab20e175ddbc591ed48e4b3783c`;
- targeted frontend GitHub-hosted `Verify Vitreum` run `47507955653` — **success** on the exact same SHA;
- final full GitHub-hosted `Verify Vitreum` run `47508023955` — **success** across legacy, backend and frontend on the exact same SHA;
- earlier browser/network hardening runs `47504391766`, `47505046909`, `47505870382` remain historical supporting evidence.

This is the final executable checkpoint for the new-chat handoff. **Do not rerun CI unless executable source changes.**

Accepted P1-02 work through:

- P1-02.05 — foundation/locks/contracts;
- P1-02.06 — Customer/Identity/session/tenant/PostgreSQL;
- P1-02.07 — official Zernio account lifecycle;
- P1-02.08 — trusted signed Social event ingress/dedupe/replay;
- P1-02.09 — real React identity/official-connect/Advanced Coaching entry shell;
- P1-02.10 — dedicated Vitreum Browser runtime, durable profiles and session-scoped route.

`P1-02.12` is the **current active gate**. The canonical Development deployment artifact is already hosted-built and target-consumption was attempted, but the modern stack is **not online yet**: first real target startup stopped at PostgreSQL Unix-socket creation before backend/bridge/Caddy. Cloudflare still routes `vitreum-dev.7x0.ir` to the legacy 8787 origin. `P1-02.11` implementation remains hosted-green, but final real Instagram acceptance still waits on completed online Development acceptance.

## 3. Accepted P1-02.10 evidence

The accepted implementation at `e3b4b00...` builds on the earlier hosted-green lifecycle evidence and adds/proves:

- `VitreumBrowserRuntime` composes exactly one `NativeChromeBackend`, one `ChromeController` and one `VitreumBrowserSession`;
- the Chromium-compatible executable remains replaceable and can be explicitly selected with `VITREUM_CHROME_EXECUTABLE`;
- normal Chrome/Chromium executable names are the fallback runtime target;
- generic `ChromeController` profile/runtime policy remains runtime-independent;
- one logical active browser runtime slot is reused while per-customer profile directories remain durable on disk;
- `VitreumBrowserSession` owns the Vitreum Browser route lifecycle outside the controller;
- only loopback local route endpoints are accepted by that composition;
- required-route startup/liveness failure stops the browser slot fail-closed;
- separate/unrelated browser control remains native/direct in the composition evidence;
- `AuthenticatedHttpProxyAdapter` has explicit liveness and safe dead-thread shutdown behavior;
- `FlameRouteAdapter` remains the reusable qualified-route lifecycle;
- ordinary Chromium launch defaults contain no anti-detect/fingerprint-spoofing/stealth/evasion/headless behavior added by Vitreum;
- no Instagram contact occurred during P1-02.10;
- targeted run `47461308302` and final full run `47461406880` both succeeded on code SHA `e3b4b0001b4c3a25edba41a6cf44f4015e6f5d82`.

## 4. Superseded path: Developer Browser

A real read-only Developer Browser probe succeeded and the Developer source was inspected read-only.

The finding was:

- model-facing Browser tools intentionally hide raw profile/user-data/CDP/proxy-server/lifecycle controls;
- Linux persistent/default mode is the owner's existing signed-in browser profile;
- isolated mode uses ephemeral CDP browser contexts;
- neither gives Vitreum the required isolated, named, durable per-customer browser profile plus Vitreum-controlled session route.

This was previously recorded as an upstream blocker.

**Owner decision now supersedes that path:** Vitreum will not spend more project time adapting/fixing Developer Browser for this product need.

Developer Browser is no longer the target runtime for Vitreum Browser logins.

**Scope clarification — important:** this decision applies **only** to the product-owned browser runtime used for Vitreum customer browser logins. It does **not** retire or prohibit Developer Browser as a general tool for the model/Developer. Developer Browser remains available and appropriate for ordinary operator/web workflows such as navigating websites, using authorized logged-in admin/provider sessions, obtaining API keys when authorized, inspecting dashboards, testing web flows, and other browser-assisted project work. The dedicated Vitreum Browser exists specifically for isolated, durable customer runtime/profile requirements inside the product.

## 5. Current owner decision — dedicated Vitreum Browser

P1-02.10 has now delivered the accepted **dedicated Vitreum Browser runtime**.

Canonical intent:

- normal Chromium-compatible browser under Vitreum control;
- exact binary/distribution remains replaceable behind `RuntimeBackend`;
- one logical active managed browser runtime slot in Phase 1;
- one durable browser profile per customer;
- customer profiles are safely switched into the active slot;
- inactive customers do not require running browsers;
- normal browser-owned cookies/localStorage/IndexedDB/session state are preserved;
- Flame/local route binds only to the active Advanced runtime;
- host traffic remains native;
- no host-global proxy;
- no browser pool or always-on browser per customer in Phase 1.

Architecture authority: `docs/architecture/ADR-0001-DEDICATED-VITREUM-BROWSER.md`.

## 6. Account-safety / normal-browser policy

The browser should behave like a normal stable browser because account continuity and user safety matter. This is **not** an anti-detection/evasion project.

Required direction:

- standard stable Chromium-compatible behavior;
- minimal necessary control flags/modifications;
- stable customer profile identity rather than fingerprint randomization;
- real website UI for customer authentication;
- credentials/OTP/challenges entered directly into the real site by the customer;
- no Vitreum Instagram password/OTP form;
- no credential/challenge logging;
- exact account/profile/network verification before later writes;
- stop on challenge/restriction/identity ambiguity;
- conservative rate/cooldown/eligibility policies for later automation;
- empirical calibration before scaling;
- no zero-ban guarantee.

Do not add by default:

- anti-detect browser stacks;
- fingerprint spoofing/randomization;
- stealth patches intended to hide automation;
- CAPTCHA/challenge bypass;
- platform-detection evasion.

## 7. Resource policy

Resource efficiency is explicit:

- Phase 1 = one active logical Vitreum Browser runtime slot;
- normal Chromium may create normal renderer/helper child processes; that is not a browser pool;
- each customer gets durable stored profile state, not a permanently running browser;
- switch = gracefully stop/detach current profile, preserve it, then activate next profile;
- no per-customer always-on process;
- no concurrency/pool complexity until real measured demand requires it;
- no second product browser runtime merely for isolation.

## 8. Network policy

Current Advanced network shape is provider-independent:

```text
Vitreum Browser active customer profile
        -> localhost route endpoint
        -> credential-aware route adapter
        -> approved upstream route
```

Rules:

- credentials never go in browser command-line proxy arguments;
- route applies only to the active Advanced runtime;
- host and unrelated traffic remain native;
- route failure is fail-closed;
- per-customer dedicated IP/proxy remains evidence-driven, not a Phase-1 default;
- the owner has explicitly authorized **FlameProxies Premium Residential / United States / Sticky / Standard** for the current short-term P1-02.11 test; use a **30-minute sticky session**, not the previously generated `time-500` configuration;
- live provider evidence showed `time-500` later produced repeated upstream HTTP 502 even with fresh session IDs, while a fresh `time-30` session recovered immediately and passed full neutral qualification; Flame's current public/support material is internally inconsistent on maximum sticky duration, so **30 minutes is the verified operating setting for this test**;
- the currently qualified short-term session exited at `104.138.225.199` (US / Charter Communications AS11426); host egress remained separately at `13.140.199.254`; do not silently switch the account to a different exit during an account step;
- dedicated Static ISP remains the preferred **long-term stable-account route class**, but it is not the immediate blocker for this owner-authorized short test;
- credentials never enter Git/docs/logs, and route/session failure remains fail-closed with no direct fallback.

## 8.1 Credential and QA identity authority

> Historical 2026-12-05 evidence. Current account authorization, identity verification, and allocation authority is `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md` as reconciled to the owner's explicit 2026-12-18 authorization. The closed three-account list and `vitreum_1`-only allocation in this historical section are not current restrictions.

At the 2026-12-05 checkpoint, three Instagram QA accounts were recorded:

- `vitreum_1`
- `vitreum_2`
- `vitreum_customer`

Recoverable repository credential sources:

- `private/credentials/instagram.vitreum_1`
- `private/credentials/instagram.vitreum_2`
- `private/credentials/instagram.vitreum_customer`

Developer runtime mirrors:

- `instagram.vitreum_1` -> `/var/lib/developer/instance/credentials/instagram.vitreum_1`
- `instagram.vitreum_2` -> `/var/lib/developer/instance/credentials/instagram.vitreum_2`
- `instagram.vitreum_customer` -> `/var/lib/developer/instance/credentials/instagram.vitreum_customer`

All three are owner-authorized QA accounts with the same synchronized test password. **Do not ask the owner for them again** while these sources are available, and never print their values.

Historical 2026-12-05 proxy-route authority:

- recoverable source: `private/credentials/flame_trial_premium.json`;
- encrypted runtime bundle: `poc/instagram_connection/test_credentials/instagram_test_accounts.enc`;
- route id: `flame_trial_premium`;
- registered bundle key: `instagram.test_bundle_key` -> `/var/lib/developer/instance/credentials/instagram.test_bundle.key`;
- source JSON and encrypted bundle are synchronized to the same owner-authorized **Premium Residential / US / Sticky / 30-minute** route; do not reconstruct the proxy username/password from chat text.

Last fully qualified exit: `104.138.225.199`; host direct egress during that qualification: `13.140.199.254`. Because the route is only 30-minute Sticky, treat `104.138.225.199` as the **last fully qualified exit**, not as a permanent IP guarantee. Re-check immediately before Instagram.

## 8.2 Advanced Coaching implementation and login persistence

Owner-facing routes in the current frontend:

- `/dashboard` — official Instagram connection status and shell entry to the product;
- `/instagram-coaching` — **Advanced Coaching** login activation/status and the interactive real-page projection.

Current flow:

1. the Vitreum session is authenticated;
2. the official Zernio Instagram binding must be `connected`; its username becomes the expected Instagram identity;
3. `VitreumBrowserService` derives the product browser profile from the Vitreum tenant (`tenant-{TenantId}`), not from proxy IP or Instagram password;
4. the one active Vitreum Browser slot opens real `https://www.instagram.com/` with that durable profile and the session-scoped route;
5. the real page is presented through the FloeBrowser live semantic DOM projection iframe (`/vitreum-browser-projection/...`) with no Instagram top bar or Close button and a subtle bottom `Secured by Vitreum`; touch, pointer, keyboard and scrolling are handled by the FloeBrowser adapter; Vitreum has no username/password/OTP/challenge form and does not persist those values as product state;
6. the bridge reports only high-level states such as `reauth_required`, `viewer_active`, `challenge_required`, `authenticated`, `wrong_account`, `closed`;
7. when an Instagram session cookie exists, the bridge reads the visible profile identity and compares it with the official expected username;
8. wrong account -> Instagram auth/storage is cleared and the runtime closes fail-closed;
9. correct account -> state becomes `authenticated`, the bridge checkpoints the encrypted profile, retires the projection lease, closes the dedicated browser, and the page shows the top progress line then “Advanced Coaching is on”;
10. “Deactivate Advanced Coaching” clears only Instagram login cookies/origin storage from the profile, removes `.vitreum-browser-auth.json`, preserves the durable profile directory/encrypted checkpoint, and does not disconnect the official Zernio/Instagram account.

Persistence truth:

- **implemented/proven now:** each customer profile is a persistent Chrome `user-data-dir`; Chrome-owned cookies/localStorage/IndexedDB/session data survive ordinary viewer/runtime stop/start because the runtime stop path checkpoints the encrypted artifact and preserves the profile directory; the dedicated browser is closed after authentication;
- **not yet proven:** machine/server-independent restore. `P1-02.13` is the explicit pending cross-host acceptance gate and must prove the same logical profile can restore on a clean compatible target without machine-specific path dependence. Do not claim server independence before that gate passes.

## 8.3 Owner online testing entry

The owner tests the deployed Development product at `https://vitreum-dev.7x0.ir`: sign in to Vitreum, confirm the official Instagram account is connected, open `/instagram-coaching`, and use **Activate Advanced Coaching** for the real Instagram login. Deactivating Advanced Coaching signs out of Instagram on this device while keeping the official Instagram account connected to Vitreum. The mobile projection uses natural sizing/touch behavior and closes automatically after authentication.

## 9. Exact stop point / active task

Live Shrimp authority:

`P1-02.12 — Deploy the operational foundation candidate to isolated Development`

ID: `ffb2802e-90ea-4307-a391-db59a96c7128`

Status: **IN_PROGRESS — canonical artifact is built/published and was target-verified/activated, but first real startup failed at PostgreSQL socket creation; no Development cutover occurred**

Current deployment evidence — verified from live Git/runtime/GitHub/Cloudflare on 2026-12-05:

- `dev` / `origin/dev` HEAD is `a6bef2f58776835ac609c9adbb65087413490359`; working tree clean;
- GitHub-hosted `Verify Vitreum` run `47511372466` completed **success** on that exact SHA;
- canonical artifact `15929347392` (`vitreum-a6bef2f58776835ac609c9adbb65087413490359`) exists, size `174656445` bytes, GitHub digest `sha256:4a5ef69c01b611dd47822983db7ab1e02b52c5afaf9c244952c38bbbb74cf43d`;
- the artifact was pulled to the target; its inner archive SHA sidecar, manifest SHA/target/runtime contract and required components were verified; release `/var/lib/developer/runtime/vitreum-development/releases/a6bef2f58776835ac609c9adbb65087413490359` was activated;
- `initdb` completed successfully, proving the portable PostgreSQL runtime and writable Development PGDATA are valid;
- first real stack startup then failed at PostgreSQL with `FATAL: could not create lock file "/var/run/postgresql/.s.PGSQL.55432.lock": No such file or directory`;
- exact cause: Debian PostgreSQL defaults its Unix socket to `/var/run/postgresql`; this rootless target must instead use a writable socket directory under Development state;
- current target state: `ready.json` absent; ports `8790`, `5055`, `1811`, `55432` are down; backend/local-origin health fails;
- Cloudflare Development origin rule for `vitreum-dev.7x0.ir` still points to **8787**; no 8790 cutover occurred;
- legacy `vitreum-zernio.service` is still **active/running** on 8787 and continues to serve the old origin;
- public `/` currently responds through that legacy origin, while `/dashboard` and `/advanced` are not the modern deployed product.
Implemented/verified behavior:

- one product-owned dedicated Vitreum Browser active slot and durable per-customer profile;
- short-lived viewer lifecycle over the same active runtime/profile;
- typed backend/frontend viewer API with no Vitreum username/password/OTP/challenge form;
- low-level viewer input path is non-audited and credentials/challenge values are not product state;
- exact expected-identity mismatch fails closed in hosted tests;
- viewer stop releases interactive/browser/route resources while preserving the profile.

Live/neutral acceptance evidence:

- earlier P1-02.11 viewer acceptance used owner-authorized `vitreum_1`, one stock `google-chrome-stable` runtime under Xvfb, reached `viewer_active` with `profileStored=true`, and then stopped cleanly without credential entry;
- current route-safety qualification made **no Instagram request** and entered no Instagram username/password/OTP/challenge value;
- `time-500` was rejected as an operating setting after direct-upstream neutral tests reproduced repeated HTTP 502 independently of Vitreum; `time-30` recovered immediately;
- two dedicated-runtime cycles on the qualified `time-30` session held the same browser exit `104.138.225.199`, while host direct IPv4 remained `13.140.199.254`;
- final geo evidence: United States / Midway, North Carolina / Charter Communications AS11426; provider-reported route timezone `America/New_York`;
- durable profile marker persisted; `webdriver=false`; geometry/fingerprint were stable; WebGL and WebGL2 were available;
- DNS probe reported `DNS is not leaking.` with Charter resolvers; browser IPv6 did not expose host; external-origin WebRTC exposed **no public host candidate** after the official Chromium `disable_non_proxied_udp` profile policy was applied;
- stopping the route never produced direct host fallback and session state stopped the browser fail-closed;
- browser JavaScript timezone remained `UTC`; this is **not auto-spoofed to the proxy geo**. If product timezone becomes required, it must come from explicit real customer/account context rather than IP-driven fingerprint manipulation;
- safe qualification receipt: `/var/lib/developer/runtime/vitreum/premium-route-qa/receipt.json`.

Exact continuation — do not redo earlier work:

1. patch **only** `ops/development/run-stack.sh` so it creates `PGSOCKET="$STATE_ROOT/postgres-socket"`, applies `chmod 700 "$PGSOCKET"`, and starts PostgreSQL with `-k "$PGSOCKET"` in the existing server options;
2. run only `bash -n ops/development/run-stack.sh` and `git diff --check`; do **not** add a targeted CI gate for this tiny demonstrated runtime fix;
3. commit/push the one-file fix on `dev`;
4. run **exactly one** final GitHub-hosted full `Verify Vitreum` with `build_artifacts=true` for the new frozen SHA;
5. target-side pull only that exact successful artifact with `manage_execution`/`gh`, verify its generated SHA sidecar + manifest SHA/Development target/runtime contract, and activate it; do not restore/build/test/package/install source on target;
6. start the Development stack and require listeners/readiness on PostgreSQL `55432`, bridge `1811`, backend `5055`, origin `8790`;
7. only after local readiness is green, change **only** the Cloudflare Development origin from `8787` to `8790`; Production and Developer ingress stay untouched;
8. run public **mobile-only** P1-02.12 acceptance on `https://vitreum-dev.7x0.ir`: modern shell/API/product login/official Zernio connect/signed event ingress/browser-profile-route smoke, with **no Instagram contact**;
9. when P1-02.12 is actually accepted, sync Shrimp/Handoff/docs and return to P1-02.11;
10. first P1-02.11 action is an open mobile UX review of real deployed `/dashboard` -> `/advanced`; only after choosing the best second-login UX should the real online `vitreum_1` acceptance contact Instagram;
11. hard-stop on challenge/restriction/identity ambiguity, route failure or unexpected exit change; P1-02.13 remains the later cross-host profile-continuity gate. Production remains untouched until Development acceptance and promotion to `main`.

**P1-02.12 is CURRENT / IN PROGRESS. P1-02.11 final online acceptance is waiting on it.**

## 10. P1-02 sequence after this point

```text
P1-02.10 dedicated Vitreum Browser runtime      <- ACCEPTED
        ↓
P1-02.12 isolated Development deployment        <- IN PROGRESS / CURRENT
        ↓
P1-02.11 mobile UX review + real online login   <- IMPLEMENTED / HOSTED-GREEN / ACCEPTANCE PENDING
        ↓
P1-02.13 restart + cross-host profile continuity
        ↓
P1-02.14 owner-authorized read-only qualification
        ↓
P1-02.15 one explicitly authorized controlled write
        ↓
P1-02.16 five-customer calibration
        ↓
P1-02.17 accept/promote foundation baseline
```

Do not redo already-accepted P1-02.11 implementation/route work while P1-02.12 can be satisfied by the canonical hosted build + Development activation path.

## 11. Important product boundaries still OPEN

Do not use browser implementation work to define these prematurely:

- final Admin product/job/UX/autonomy;
- final Coach product/job/output contract/model;
- final Content product breadth/workflow/stack;
- Business Knowledge/RAG implementation;
- Conversation Engine state machine;
- final AI model/provider allocation;
- final booking source of truth;
- final measurement/attribution model;
- final commercial packaging/SLO/cost model.

## 12. Repository workflow authority

Repository workflow follows current repository instructions (`CLAUDE.md`, `.claude/rules/workflow.md`, `VITREUM_ENVIRONMENTS_AND_BRANCHING_2026-12-03.md`) and owner decisions. `.developer/` belongs to another coding tool and is not edited from Claude Code; Shrimp MCP is the shared task/dependency/status interface. This Handoff records continuity and evidence only; historical branching statements elsewhere in this file are not workflow authority.

Current workflow is direct-to-dev: `dev` is the single active routine development branch in the persistent canonical checkout; task-specific branches/worktrees are not created by default; a short-lived branch is justified only for high-risk changes requiring hosted pre-merge verification without auto-deploying. Push only coherent complete changes to `dev`; a green push auto-verifies, builds the canonical artifact, and deploys Development only after all required gates pass. Failed verification never deploys. `main` is Production-only and promoted explicitly by the owner from accepted `dev`. Preserve all existing feature branches and their worktrees untouched unless the owner authorizes cleanup.

## 13. New-chat success condition

A new chat is correctly onboarded when it can state the current product goal from the Project Reference, identify current Git state on `dev` under the direct-to-dev workflow, understand that existing feature branches/worktrees are preserved, and identify the exact hosted/live evidence required for the next action.

Do not require memorizing historical receipts in this file before useful work. Read the detailed historical sections only when they are relevant to the active Shrimp task or needed to verify a claim.

## 14. Resume rule

There is intentionally no static ready-to-paste continuation prompt in this Handoff. Resume from the Developer-injected repository policy/GitRules, live Shrimp state, latest Handoff continuity, current Git state and current hosted/live evidence. This prevents an old prompt from becoming a second workflow authority.
