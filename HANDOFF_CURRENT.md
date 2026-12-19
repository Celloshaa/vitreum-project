# HANDOFF_CURRENT — Vitreum Operational Handoff

**Checkpoint:** 2026-12-19 (Stage 1 onboarding/knowledge consolidation complete; Stage 2 Admin/RAG and Stage 3 Coaching NOT started and require explicit owner instruction).
**Authority:** continuity input only. Current Git, source/tests/contracts, live Shrimp MCP, hosted CI/artifact, and live runtime evidence override this file where they conflict. Product meaning lives in `VITREUM_PROJECT_REFERENCE.md`, navigation/system map in `VITREUM_PRODUCT_ONBOARDING.md`; do not duplicate them here.
**Previous handoff:** all earlier operational checkpoints (through 2026-12-18) moved to `docs/evidence/handoffs/HANDOFF_ARCHIVE_THROUGH_2026-12-18.md` (historical evidence only; contains stale state and a known false Zustand `appStore.ts` claim).

## 1. Repository / Git / worktree state

- **Canonical checkout:** `/var/lib/developer/repositories/vitreum`, branch `dev`.
- **Accepted development baseline before this Stage 1 docs commit:** `dev` = `origin/dev` = `f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0`.
- **Production source branch:** `main` = `origin/main` = `14482dd02bc9875a75480ef4f753deacaa0d784e` (explicit owner promotion only; not changed by Stage 1).
- **Stage 1 working changes (docs-only, this change):** modified `README.md`, `VITREUM_PROJECT_REFERENCE.md`, `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md` (reconciliation note only), `VITREUM_PHASE1_GATE_B_DECISION_PACKET_2026-12-09.md`, `VITREUM_PHASE1_PRODUCT_TECH_EXECUTION_BASELINE_2026-12-09.md`, `VITREUM_PRODUCT_ONBOARDING.md`, `HANDOFF_CURRENT.md`; moved previous handoff to `docs/evidence/handoffs/HANDOFF_ARCHIVE_THROUGH_2026-12-18.md`; added `docs/operations/ONBOARDING_CONSISTENCY_REPORT_2026-12-19.md`. No source/test/contract/config/migration/runtime changes; no feature branch/worktree or service touched. Stage 1 documentation commit: `7fd1c3fa841dd8cf54abdf88643bb3b9b9e97853` (dev, 2026-12-19; followed by a small docs-only record update for this SHA/Shrimp state). Its runtime/deployed SHA remains `f8feda9...` because `**/*.md` paths are ignored by the push CI trigger and no artifact was built/redeployed.
- **Preserved unrelated dirty work (never edit/stage/reset):** `.developer/PROJECT_POLICY.md`, `.developer/planner/tasks.json` (owned by another coding tool). Working tree should otherwise be clean after the Stage 1 docs commit.
- **Branch/worktree model:** direct-to-dev; `dev` is the single active routine branch in this canonical checkout; no new task branches/worktrees unless explicitly justified; existing branches/worktrees below are preserved untouched.

### Preserved branches/worktrees (read-only inventory — do not merge/rebase/modify/delete without explicit owner instruction)

| Ref | Worktree | HEAD | State / unique work |
|---|---|---|---|
| `task/78b91601-da3b-46a0-b21a-dca266b2e2e4-dashboard` | `/var/lib/developer/instance/workspaces/repository-branch-9a1fe3be.../root` | `97058301c8b4e02750660a7904a67d694e8af97a` | Unmerged; last commit 2026-12-14; 52 unique files/55 branch-only commits vs dev; Owner Console/Dashboard, ADR-0003, Dashboard handoffs, AI usage ledger/DbContext/metering, owner controllers/services, frontend owner/advanced pages. Hosted full Verify run `49294121525` success with `build_artifacts=false`; never deployed. **Stage 2 (Admin/RAG) reconciliation candidate — inspect, do not blind merge.** |
| `task/p1-07-1-growth-coach` | `/var/lib/developer/instance/workspaces/repository-branch-d9c056c.../root` | `419f2132255062c1e10a0def063ab7f3398d983c` | Unmerged; disconnected history (base `4b4b1d4` +17 commits); 137 unique files: Growth Coach E2E proof, Scout/docs/fixtures. **Stage 3 only; preserve untouched.** |
| `task/p1-05-1-content-studio` | `/var/lib/developer/instance/workspaces/repository-branch-c9105c2.../root` | `13eb7ae4f9666dba175203745788cd1d45cc63c9` | Unmerged; disconnected history; 76 unique files; Content Studio Gate-A + legacy Python `vitreum_admin` prototype; last commit 2026-12-12. Preserve. |
| `task/captcha-dom-projection-fidelity` | `/var/lib/developer/instance/workspaces/repository-branch-b664789.../root` | local `66613e7acf0548b110408fe6275f62ec4e1bb675` (origin `5af6f8b`, differs) | Unmerged; 16 unique files. Preserve; reconcile only via a clean task later. |
| `main` | `/var/lib/developer/instance/workspaces/repository-branch-2c5035ce.../root` | `14482dd02bc9875a75480ef4f753deacaa0d784e` | Production-only worktree; untouched. |
| `task/p1-02-20` | `/var/lib/developer/repositories/vitreum-task-p1-04-6` | `783b10c8b21d45199f2c7b92ab9d811acb56472e` | Clean; fully merged into dev; preserve ref. |

Other preserved local refs (not exhaustive; inspect Git): `docs-handoff` `887652c`, `instagram-home-session` `e33fef0`, `native-dom-projection` `3fdd51c`, `connect-domain` `403f83f`, `contract-refresh-state` `ec45724`, `connect-ux` `5c0bbd0`, `disconnect-reconnect` `7f20101`, `contract-refresh` `f5316d5`, `p1-02-20` `783b10c`, `p1-04-6-writing`/wiring `7a28478`, `optional-query-refresh` `984696a`, `p1-04-7` `e2403ae`, `p1-04-8-closure` `d16f3ac`, `p1-04-8-handoff` `0b10ed1`. Remote `origin/task/vitreum-claude-md` `04427b5` exists.

## 2. Deployed version and verification evidence

- **Deployed Development baseline:** `f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0` (`environment_target=development`).
- **Hosted CI:** Verify Vitreum run `50394320467` on `f8feda9` — success for `backend-verify`, `frontend-verify`, `product-verify`, `build`, `deploy-development`; `zernio-updates`/`zernio-projections` skipped as configured.
- **Canonical artifact:** `vitreum-f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0`, size 267,355,580 bytes, GitHub digest `sha256:b153c9bd5243dfefaf7277b06edd1813bb784fd587aa2d8f39eaa22966e01cad`; built once and deployed.
- **Live runtime verified 2026-12-19:** `/var/lib/developer/runtime/vitreum-development/current` → `releases/f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0`; `previous` → `releases/2b4b11aa410d5de6c4efde7ccc82bd631f9e3f92`; `ready.json` and `releases/f8feda9.../manifest.json` agree: `git_sha=f8feda9...`, `environment_target=development`, `backend=self-contained-linux-x64`, `frontend=static-spa`, `postgresql=15-portable-debian12-pgvector-1.0.0`, `runtime_contract=1`, `vitreum_browser_bridge=packaged-source-preprovisioned-python-runtime`, `vitreum_browser_projection=floebrowser-0.1.28-dom-node26`; public `https://vitreum-dev.7x0.ir/health/ready` → HTTP 200 `Healthy`.
- **Acceptance history:** earlier accepted evidence dirs under `/var/lib/developer/runtime/vitreum-development/acceptance/`: `5bb3ebc...`, `9c6d7f...`, `aac6087e...`, `c61d973...`, `e2bb301...`. **There is no `f8feda9` acceptance directory.**
- **What is verified at f8feda9:** hosted source/contract tests, deployment, health, projection/anonymous-safe checks. **Not executed at f8feda9:** full `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md` §7 authenticated close-checkpoint/reopen/deactivation/fresh-reconnect/wrong-account/offline-grace live flows. Do not describe f8feda9 as fully live-accepted beyond the checks actually recorded.
- **Earlier read-only receipt:** provider read-only smoke at `e2bb301f340718327c2aca16796760ca92de940e` (usage/getConnectionSettings/listProfiles via deployed binary, no writes) remains prior evidence, not f8feda9 acceptance.

## 3. Completed / implemented summary

- **Product identity and boundaries:** canonical multi-tenant social/business operating platform; Reference v1.1.14 (2026-12-19) aligned with Google Sign-In, direct-to-dev, current snapshot, authority map, and P1-03.3 AI supersession.
- **Identity:** Google OIDC Sign-In/Sign-Up (`GoogleAuthController`, `GoogleOidcClient`, `VitreumIdentityService.GetOrCreateExternalUserAsync`, ExternalIdentities migration), pre-provisioned password login, product session/logout; no public password self-registration; Calendar scopes/runtime not implemented in normal sign-in.
- **Official Social / Zernio v2:** connection lifecycle routes/controllers, signed webhook ingress with durable event identity/dedupe/replay (`ADR-0002`, deployed), provider-neutral v2 gateway/ports/capabilities/costs/diagnostics/contract projection/drift guard, admin Instagram operation controllers under `/api/admin/instagram/*`, operator CLI; Priority-1 wiring merged historically. Current scope matrix counts must be read from current generated/provenance evidence and Shrimp, not a single old checkpoint.
- **Advanced / Vitreum Browser:** dedicated runtime/bridge, durable per-customer profiles, session-scoped route adapter, viewer start/stop/disconnect/projection access, FloeBrowser `0.1.28` `DOMBrowserView` live semantic projection (Node 26), deactivation separation (clears only Instagram login state; profile + official connection preserved), real-Instagram full-screen UX and customer wording. Cross-host restore (`P1-02.13`) and §7 live flows at f8feda9 remain open.
- **Admin / Knowledge / AI placeholders:** partial Admin foundation on dev (entities/workers/conversation coordinator/Instagram operation controllers); `BusinessKnowledgeItem` service/DbContext/migration; `VitreumAiModule` scaffolding with transcription. No Admin conversation HTTP execution surface or dedicated RAG tests on dev. AI/Knowledge authority reconciled 2026-12-19 to P1-03.3 (see §5).
- **Frontend:** mobile-only customer flow `/` entry/session, `/dashboard` connect, `/instagram/callback`, `/instagram/posts`, `/instagram/inbox`, `/instagram-coaching` Advanced, legal, system status; typed generated OpenAPI client and centralized error normalizer. Zustand is installed but unused; no `appStore.ts`.

## 4. Pending work, blockers, and owner decisions

1. **Stage 2 — Admin/RAG (NOT started; next only with explicit owner instruction).** Inspect preserved Dashboard branch and its unique work (ADR-0003, owner console, AI usage ledger/metering, owner controllers/services) against current `dev`; reconcile by evidence; do not blind-merge or overwrite newer dev work; update Shrimp within authorized task scope. Do not begin in the Stage 1 session.
2. **Stage 3 — Coaching (NOT started; after Admin and explicit owner instruction).** Preserve `task/p1-07-1-growth-coach`; reconcile against latest canonical baseline by evidence; do not assume overwrite.
3. **Advanced/deployment live gaps:** §7 live acceptance flows on f8feda9; P1-02.13 cross-host durable profile restore; P1-02.14 read-only qualification; P1-02.14A deterministic actuator; P1-02.15 separately authorized controlled write; P1-02.16 five-customer calibration; P1-02.17 foundation promotion; P1-02.21 remaining fixed/non-native cleanup; P1-02.20 work package status in Shrimp (do not infer completion from docs).
4. **Admin/inbound gaps:** ADR-0002 is implemented/deployed but controlled organic inbound acceptance remains pending; provider writes/read-only compatibility are deferred to consuming feature gates under owner-approved controlled-QA deferral, requiring explicit authorization before any Instagram write.
5. **AI/Knowledge decisions OPEN/deferred:** purchased external AI APIs only; local/self-hosted out of scope; provider/model/reseller/AI Runtime topology/vector-store topology/embedding provider-dimension/cross-provider fallback OPEN/deferred (P1-03.3). Preserve provider-neutral capability contracts, typed semantics, RAG safety order, deterministic authority boundaries.
6. **Unresolved contradiction — PostgreSQL:** architecture lock says PostgreSQL 18; CI backend service uses pg18; canonical Development artifact packages PostgreSQL 15 portable + pgvector 1.0.0. Requires owner/architecture decision; do not change runtime or silently rewrite lock.
7. **Stale architecture statement:** Zustand/`appStore.ts` claim in architecture lock/old handoff is false in current source; correct only when docs/lock update is authorized.
8. **Provider matrix count drift:** old checkpoints report different counts by date/authority (31/55/67/83/165 etc.). Use current generated/provenance evidence and live Shrimp task notes; do not quote an isolated old count as current.
9. **OPEN product decisions:** final Admin autonomy/UX, Coach output, Content workflow, Conversation state machine, booking authority, measurement/attribution, commercial packaging/SLO/cost, Community/Advanced write semantics, inbound relationship behavior remain OPEN per Reference/Gate-B; no implementation assumption closes them.

## 5. Ordered next actions

1. **If this is a new session:** read `VITREUM_PRODUCT_ONBOARDING.md` §1/§8, `VITREUM_PROJECT_REFERENCE.md` relevant sections, `CLAUDE.md`/`.claude/rules/`, this handoff, then live Shrimp for the authorized task. Do not reload archived handoffs/transcripts.
2. **Verify actual world:** in canonical checkout run focused `git status --short`, `git branch --show-current`, `git rev-parse HEAD`, compare `origin/dev`; confirm `.developer/*` remains preserved WIP and no feature branch/worktree was altered. For delivery claims, inspect the exact hosted run/artifact + `ready.json`/manifest + health.
3. **Obtain explicit scope from owner before Stage 2 Admin/RAG.** Once authorized: read current Shrimp Admin/RAG tasks, inspect `dev` vs `task/78b91601...-dashboard` unique files (`ADR-0003`, Dashboard handoffs, metering/ledger, owner controllers/frontend) and determine evidence-based relevance/divergence; preserve unrelated branch/worktree; plan smallest coherent integration/continuation without merging outdated branch blindly; run only smallest invalidated hosted gates; update Shrimp/handoff/memory at milestones.
4. **Only after Admin/RAG and a later explicit owner instruction:** start Stage 3 Coaching, preserving the Coaching branch and reconciling with latest canonical baseline.
5. **Resolve or escalate the PG18-vs-PG15 contradiction** when it blocks the authorized task; owner/architecture decision required. Similarly request owner decision for any OPEN product/AI topology question rather than guessing.
6. **Close §7 Advanced live-acceptance gaps only within an authorized task**, using real browser/account rules, explicit authorization for any write, no credential logging, human-challenge hard stops, and exact SHA/artifact/live evidence.
7. **Before every handoff/milestone:** update Shrimp via MCP only, this handoff, and auto-memory checkpoint with the same facts; run relevant docs static validation; never run local build/test/restore/package commands.

## 6. Authoritative references

- Product meaning/scenarios/OPEN vs DECIDED: `VITREUM_PROJECT_REFERENCE.md` (v1.1.14, 2026-12-19).
- Navigation/system map/traceability/protocol: `VITREUM_PRODUCT_ONBOARDING.md`.
- Documentation consistency/verification report: `docs/operations/ONBOARDING_CONSISTENCY_REPORT_2026-12-19.md`.
- Current task/dependencies/acceptance: live Shrimp MCP only (never edit backing files; no second tracker).
- Architecture: `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`, `docs/architecture/ADR-0001-DEDICATED-VITREUM-BROWSER.md`, `docs/architecture/ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md`, `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md`.
- AI/Knowledge: `VITREUM_PHASE1_GATE_B_DECISION_PACKET_2026-12-09.md` (amended 2026-12-19), `VITREUM_PHASE1_PRODUCT_TECH_EXECUTION_BASELINE_2026-12-09.md` (reconciled header), active Gate-A files `AI_CAPABILITY_REQUIREMENTS.md` + `ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md` @ `7b2af66dd32153e4943d40bfa6bb1b92887adcf1`.
- Engineering/workflow/security: `CLAUDE.md`, `.claude/rules/workflow.md`, `.claude/rules/engineering.md`, `.claude/rules/native-first.md`; session-injected `.developer/PROJECT_POLICY.md` + GitRules (read-only).
- Historical handoffs/evidence: `docs/evidence/handoffs/` and `docs/evidence/` — historical only.

## 7. Precautions

- **Credentials/secrets:** never print, log, stage, or commit credential values or encrypted bundle contents. Runtime credentials/bundles remain server-only at existing paths/Developer Vault. Repository is public.
- **Preserve WIP/branches:** never reset, clean, stash, discard, force-push, delete branches, or rewrite shared history; preserve `.developer/*` and every feature branch/worktree. Stage/commit only intended docs scope.
- **Stage boundary:** Stage 1 done; do not begin Admin/RAG or Coaching implementation until the next session and explicit owner instruction. Do not perform speculative optimization, benchmarks, builds, or product changes in Stage 1.
- **Verification economy:** hosted CI owns build/test/package; no local build/test commands; `.claude/allow-local-verify` must never be created; wait for CI with one background `gh run watch <id> --exit-status`; only static/syntax checks locally.
- **Security/account safety:** standard Chromium only; no anti-detect/fingerprint spoofing, stealth, CAPTCHA/challenge bypass; no Instagram writes in tests; human-only challenges are stop conditions; verify exact expected identity from official binding and fail closed.
- **Native-first/no-dead-end:** use native lifecycle/readiness signals, no timers/polling as product logic; every failure/recovery path must remain navigable; root-cause fixes at owning abstraction with one authoritative owner per fact.
- **Shrimp:** update via MCP only; never edit planner/backing files directly; keep honest statuses (pending/in_progress/completed/blocked) and evidence-linked notes.

## 8. Stage 1 reconciliation record

- Stage 1 completed documentation reconciliation: onboarding entrypoint/map, Reference v1.1.14 snapshot/authority/S01, direct-to-dev historical marking in baseline, P1-03.3 AI authority correction in Gate-B/baseline, architecture-lock contradiction note, archived previous handoff, this independent operational handoff, consistency report, auto-memory checkpoint, and live Shrimp reconciliation. Primary Stage 1 docs commit: `7fd1c3fa841dd8cf54abdf88643bb3b9b9e97853` (docs-only on dev; runtime stays f8feda9). Shrimp final reconciled state: P1-03.3 marked completed with commit evidence; P1-02.14 wording/notes aligned to owner-intent authorization and replaceable route adapter (status pending); Google task notes updated (Sign-In deployed; 24h wait elapsed, no new re-verification evidence, status in_progress); all other in-progress/pending statuses kept honest and unchanged; counts 18 pending / 6 in_progress / 79 completed. Details and static validation results are in `docs/operations/ONBOARDING_CONSISTENCY_REPORT_2026-12-19.md`.
