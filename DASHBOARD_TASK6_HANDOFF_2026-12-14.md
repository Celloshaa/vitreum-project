# Dashboard Task 6/6 Handoff — 2026-12-14

## Purpose

This is the durable continuation handoff for the Vitreum Dashboard/Owner Console work. A new chat should read this file first, then re-onboard on current repository policy, architecture, task authority, Git state, CI evidence, and current `dev` delta before changing code.

## Canonical branch and task

- Repository: `vitreum`
- Working branch: `task/78b91601-da3b-46a0-b21a-dca266b2e2e4-dashboard`
- Parent Dashboard Shrimp task: `78b91601-da3b-46a0-b21a-dca266b2e2e4`
- Current Dashboard task: `Dashboard 6/6 — Owner Console UI + integrated acceptance`
- Task 6 Shrimp ID: `01e9621e-b941-4927-a1f7-632d944e0b12`
- Do **not** merge/push to `dev` from this worker branch.
- Do **not** Production deploy.

## Exact current source state

Before this handoff-only commit:

- Verified source HEAD: `bfd6026ff074143f5962d570c15abdf007ba33ba`
- Worktree: clean
- Final full hosted Verify run: `49276611005`
- Final full Verify conclusion: **success**
- Final full Verify head SHA: `bfd6026ff074143f5962d570c15abdf007ba33ba`

The handoff file itself is committed on top of that verified source. In the new chat, distinguish the handoff-only commit from the verified source SHA above when evaluating exact-SHA evidence.

## Final hosted verification evidence

Verify Vitreum run `49276611005` succeeded end-to-end on source SHA `bfd6026ff074143f5962d570c15abdf007ba33ba`.

Backend succeeded with:

- restore
- build
- backend tests
- OpenAPI generation + exact contract verification
- NuGet lock verification
- live Zernio v2 contract drift verification
- Zernio Instagram typed projection completeness
- drift report upload

Product succeeded with:

- product verification
- Advanced FloeBrowser DOM projection

Frontend succeeded with:

- exact backend contract selection
- dependency install
- API type generation
- TypeScript typecheck
- frontend architecture lint
- frontend tests
- duplicated frontend implementation rejection
- npm lock verification

The packaging/build-artifact job was intentionally skipped because the run used `build_artifacts=false`.

## What Task 6 implemented

Owner Console was implemented in the same existing React product app, not as a second admin app.

Core implementation commits:

- `6b239a0` — `feat(owner): add same-app owner console`
- `057df73` — `fix(owner): replace non-null assertions`
- `83e1cdb` — `refactor(ui): share summary stat`
- `7fc298f` — `chore(api): canonicalize merged OpenAPI`

Architecture contract preserved:

- same authenticated product session
- owner navigation hidden from ordinary users
- no second Dashboard DB/bounded context
- Identity remains authorization/current-user authority
- `Vitreum.AI` remains the single AI meter/ledger/cache authority
- Social/Admin remain their own domain authorities
- no fabricated Scout/system/incident/workflow authority
- no fake provider cost/token values
- VST, physical units, provider evidence, cache evidence and reconciliation remain distinct
- no raw provider DTO/credential/arbitrary JSON leakage

## Owner backend endpoints consumed by Task 6

Base route: `/api/owner/dashboard`

- `GET /overview`
- `GET /users`
- `GET /customers/{tenantId}/{customerId}`
- `GET /instagram/accounts`
- `GET /users/{userId}/instagram`
- `GET /users/{userId}/browser`
- `GET /ai-usage`
- `GET /operations`
- `GET /audit/capabilities`

All require authenticated product session + `PlatformOwner`, use no-store semantics, and preserve bounded/live-read constraints.

## Zernio provider-contract history during Task 6

Zernio changed its live v2 OpenAPI repeatedly while final acceptance was running. The branch absorbed only verifier-proven authority changes and did not falsely claim runtime implementation.

Key commits:

- `93e58b0` — reviewed newly added `getAdAccountPartnershipContent`
- `fac2521` — refreshed canonical typed Instagram projection after live schema changes
- `9aba34b` — refreshed `conversation.referred` authority
- `bfd6026` — refreshed `conversion.delivered` authority

Final verified source was aligned to live provider version `2.20261214.112013`.

Important classifications:

- `getAdAccountPartnershipContent` remains `missing_must_implement`; do not represent it as implemented.
- It is excluded from the P1-04.5 typed operating-plane projection because Ads/add-on scope is still outside that typed Social operating plane until an authorized typed path exists.
- `conversation.referred` is `v2_only_requires_review`; it may describe Instagram conversation attribution but typed v2 ingestion/tenant projection is not implemented.
- `conversion.delivered`, `conversion.delivery_failed`, and related conversion lifecycle events are outside the Instagram interaction binding.

Authority/generation files:

- `research/p1-04-4-zernio-instagram-v2/instagram_customer_capability_matrix.json`
- `research/p1-04-4-zernio-instagram-v2/instagram_v2_webhook_event_manifest.json`
- `research/p1-04-4-zernio-instagram-v2/INSTAGRAM_CUSTOMER_CAPABILITY_MATRIX.md`
- `research/p1-04-5-zernio-completeness/zernio_instagram_operation_manifest.json`
- `research/p1-04-5-zernio-completeness/ZERNIO_FULL_PROJECTION_COVERAGE.json`
- `backend/src/Vitreum.Social/ZernioProviderModels.Generated.cs`
- `ops/verification/zernio_v2_contract_drift.py`
- `ops/verification/zernio_v2_projection.py`

If live drift changes again:

1. Read exact verifier output/log first.
2. Classify only the concrete changed/new operation or webhook.
3. Preserve conservative status; never claim implementation without runtime evidence.
4. Run `zernio_v2_projection.py --write` only if projection verifier proves generated-output drift.
5. Require both Zernio verifiers green together before committing.
6. Re-run exact-SHA hosted Verify.

## Advanced FloeBrowser acceptance work discovered during Task 6

Full verification exposed an inherited Advanced projection harness problem that previous `dev` verification had mostly skipped. Task 6 did not originally change product projection behavior, but full-scope acceptance exposed test-harness races.

Repair commits:

- `bc7c5e0` — bound retry helper by wall-clock deadlines instead of attempt count
- `e51619f` — inspect restored same-origin source frame through Chromium CDP after BFCache/history restore
- `b56be24` — stabilize native touch assertions with current source CDP scroll state and target visibility
- `3afe5a6` — reacquire the current projected touch frame after viewer reload instead of reusing a detached frame locator

Important rule: after BFCache/history-forward and viewer reload, stale Playwright page/frame handles were unreliable for source/projection observation. Final harness uses current Chromium CDP state and fresh projection frame resolution where needed. Do not revert to broad timeouts or stale handle reuse.

Final full run `49276611005` proved Advanced projection green on the final verified source candidate.

## Shared Development environment acceptance — still separate

Desktop/mobile browser acceptance against the **shared Development environment** is not yet valid for this exact task SHA.

During the previous Turn, machine provenance showed active shared Development runtime at:

`/var/lib/developer/runtime/vitreum-development/releases/210857828288a008acd5ccd86205359ab7f2e940`

That was not the task branch candidate. Repository policy forbids a worker branch from self-integrating or deploying shared Development.

Therefore:

- Do not claim Development desktop/mobile acceptance for `bfd6026...` from this worker Turn.
- Do not deploy shared Development from this worker branch.
- Environment-level acceptance belongs to a separate explicit `dev` integration/delivery Turn after accepted source/artifact is integrated and activated there.
- Once the exact accepted source/artifact is active in Development, perform desktop/mobile `/owner` acceptance with the authorized browser/CDP path and existing authenticated session only; never invent credentials or bypass auth.

## Task boundary / `dev` reconciliation history

Task 6 performed its one standard boundary reconciliation at the start and merged accepted `origin/dev` into the task branch in:

- `a16bf0b` — `Merge remote-tracking branch 'origin/dev' into task/78b91601-da3b-46a0-b21a-dca266b2e2e4-dashboard`

The Task 6 source baseline was then frozen while the task was executed.

In the new chat:

1. Open a new Developer Turn on `vitreum`.
2. Read this handoff and required project/policy/architecture docs before mutation.
3. Confirm current branch/HEAD/worktree and recent commits.
4. Load exact Shrimp Task 6 detail/status before changing anything.
5. Fetch/inspect latest `origin/dev` and determine what changed since the frozen Task 6 baseline.
6. **Do not blindly merge `dev` just because a new chat started.** Follow `.developer/PROJECT_POLICY.md` and task-boundary rules. If still continuing Task 6, preserve the frozen boundary unless policy/explicit integration scope requires otherwise. If the owner explicitly starts the separate `dev` integration/delivery Turn, use that Turn's integration rules instead.
7. Check whether accepted `dev` changes materially conflict with Owner Console, Zernio authority, browser projection, Identity/AI/Admin/Social contracts, or generated OpenAPI before deciding next action.

## Required docs to re-read in the new chat

At minimum:

- `.developer/PROJECT_POLICY.md`
- `DASHBOARD_FOUNDATION_HANDOFF_2026-12-13.md`
- `docs/architecture/ADR-0003-CENTRAL-AI-METERING-AND-CACHE.md`
- `VITREUM_PROJECT_REFERENCE.md` §23
- `DASHBOARD_TASK6_HANDOFF_2026-12-14.md`

Also inspect current OpenAPI and the existing Owner/UI/verification files structurally before editing.

## Standard continuation rules

- Use Developer MCP for software work.
- Hosted CI is authoritative; do not use local build/test/restore as correctness authority.
- Exact-SHA verification is required after source changes.
- If OpenAPI changes, use the exact generated artifact rather than hand-editing the contract.
- If Zernio live drift changes, update only evidence-backed authority and regenerate typed projection only when verifier requires it.
- Keep work on the dashboard branch unless the owner explicitly starts the separate `dev` integration/delivery Turn.
- Never Production deploy from this flow.
- Do not mark Task 6 complete in Shrimp until its exact current status is loaded and all acceptance criteria belonging to that task/Turn are truthfully satisfied.

## New-chat first actions

1. Open repository and establish exact branch/HEAD/worktree.
2. Read this handoff and required policy/architecture docs.
3. Load Shrimp Task 6 detail/status.
4. Inspect recent branch history and final Verify run `49276611005`.
5. Fetch/inspect latest `origin/dev` and compare it to the frozen Task 6 baseline; do not auto-merge.
6. Re-check live Zernio drift only if current verification/freshness requires it.
7. Determine whether the next action is:
   - finish/record Task 6 worker-branch state in Shrimp, or
   - start a separate explicit `dev` integration/delivery Turn for Development deployment + desktop/mobile acceptance.
