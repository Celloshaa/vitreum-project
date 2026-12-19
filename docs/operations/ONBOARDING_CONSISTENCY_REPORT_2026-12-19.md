# Vitreum Onboarding / Knowledge Consistency Report — 2026-12-19

**Scope:** Stage 1 onboarding, knowledge consolidation, implementation mapping, contradictions/authority reconciliation, operational handoff, memory, and Shrimp reconciliation. Stage 2 (Admin/RAG) and Stage 3 (Coaching) were not started; no product source, feature branches, services, or runtime state were changed.
**Baseline:** canonical checkout `/var/lib/developer/repositories/vitreum`, `dev` @ `f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0` (deployed Development baseline), `main` @ `14482dd02bc9875a75480ef4f753deacaa0d784e`. Stage 1 changes are documentation-only on `dev`; deployed artifact/runtime remains `f8feda9...`.
**Method basis:** ISO/IEC/IEEE 42010:2022 architecture views/correspondences, ISO/IEC/IEEE 29148:2018 requirements traceability/verifiability, ISO/IEC/IEEE 15289:2019 information-item purpose/content, ISO/IEC/IEEE 12207:2026 process framing (supersedes withdrawn 2017), ISO 10007:2017 configuration identification/status accounting/audit, arc42/C4 views, ADR decision/supersession structure, and Diátaxis document-purpose separation. Applied pragmatically; no certification claim.

## 1. Deliverables and locations

| # | Required deliverable | Delivered location |
|---|---|---|
| 1 | Verified authoritative onboarding entrypoint | `VITREUM_PRODUCT_ONBOARDING.md` (rewritten from compatibility pointer; status/baseline verified 2026-12-19); `README.md` top read order |
| 2 | Unified product/business domain description | `VITREUM_PROJECT_REFERENCE.md` v1.1.14 (authoritative) + `VITREUM_PRODUCT_ONBOARDING.md` §3 |
| 3 | Architecture/component relationship model | `VITREUM_PRODUCT_ONBOARDING.md` §4 (context, containers, module/component table, cross-cutting semantics); `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`; ADR-0001/0002; `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md` |
| 4 | Navigable implementation/source map | `VITREUM_PRODUCT_ONBOARDING.md` §4.3 and §5 (domain→capability→journey→component→implementation→dependencies→tests→status) |
| 5 | Reconciled requirements/decisions | `VITREUM_PROJECT_REFERENCE.md` §4/§9/§17.1/§18/§24 change log v1.1.14; `VITREUM_PHASE1_GATE_B_DECISION_PACKET_2026-12-09.md` (P1-03.3 amendment); `VITREUM_PHASE1_PRODUCT_TECH_EXECUTION_BASELINE_2026-12-09.md` (reconciled header/historical markers); onboarding §6 |
| 6 | Clear documentation authority/reference structure | `VITREUM_PRODUCT_ONBOARDING.md` §7; `VITREUM_PROJECT_REFERENCE.md` §4 authority map; `README.md` |
| 7 | Independent operational handoff | `HANDOFF_CURRENT.md` (rewritten; previous history moved to `docs/evidence/handoffs/HANDOFF_ARCHIVE_THROUGH_2026-12-18.md`) |
| 8 | Repeatable future-session onboarding protocol | `VITREUM_PRODUCT_ONBOARDING.md` §8; `README.md` read order; `CLAUDE.md`/`.claude/rules/` unchanged binding workflow |
| 9 | Consolidated persistent auto memory | `/var/lib/developer/.claude/projects/-var-lib-developer-repositories-vitreum/memory/session-checkpoint-2026-12-19.md` + `MEMORY.md` pointer |
| 10 | Updated Shrimp tasks/dependencies/status | Live Shrimp MCP reconciliation (see §5); no second tracker created; backing files untouched |
| 11 | Documentation consistency/traceability verification report | This file |
| 12 | Ready-to-use next-session continuation prompt | `VITREUM_PRODUCT_ONBOARDING.md` §9 (Stage 2-authorized prompt; stops before Stage 2 unless owner authorizes) |

## 2. Authority and content changes

- **`VITREUM_PRODUCT_ONBOARDING.md`:** replaced 2026-12-04 “superseded pointer” with the single verified entrypoint, standards basis, one-product domain model, C4-style context/runtime/component map, traceability matrix, confirmed decisions vs verified vs unverified vs pending, explicit contradiction/gap register, docs authority map, onboarding protocol, continuation prompt.
- **`VITREUM_PROJECT_REFERENCE.md` (v1.1.14, 2026-12-19):** current snapshot updated to `dev` f8feda9, hosted run `50394320467`, canonical artifact/activation/health, §7 gaps; §0/§4 authority map updated; §9 S01 aligned to owner-authorized Google Sign-In/Sign-Up + pre-provisioned password flow (Calendar excluded from normal sign-in); §17.1 direct-to-dev clarified; §18 replaced with current accepted capability snapshot; §24 documentation index updated; change log records Stage 1; no product implementation/runtime change.
- **`VITREUM_PHASE1_GATE_B_DECISION_PACKET_2026-12-09.md`:** amended AI/Knowledge authority 2026-12-19 per P1-03.3: P1-03.1 Gate-A SHA `7b2af66dd32153e4943d40bfa6bb1b92887adcf1`; active files `AI_CAPABILITY_REQUIREMENTS.md` + `ADR_DEFER_AI_PROVIDER_AND_ARCHITECTURE.md`; purchased external AI APIs only; local/self-hosted out of scope; provider/model/reseller/runtime/vector/embedding/fallback OPEN/deferred; provider-neutral typed contracts, deterministic authority boundaries, RAG safety order preserved; local-Qwen/PG-first/thin-runtime removed as active selection authority; unrelated Admin/Content/Coach unchanged.
- **`VITREUM_PHASE1_PRODUCT_TECH_EXECUTION_BASELINE_2026-12-09.md`:** added reconciliation header (direct-to-dev supersedes old task-branch sections; AI P1-03.3 supersession; current state pointer); marked §1.2–§1.4, §2, Part VIII historical/superseded; reconciled §19/§24/§28/§40.1/§51 AI sections to P1-03.3; preserved historical provenance explicitly.
- **`VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`:** added dated reconciliation note (original locked text preserved) flagging PostgreSQL 18 vs deployed portable PostgreSQL 15 contradiction OPEN, and stale Zustand/`appStore.ts` statement (source has no store; package unused; current state ownership Query/Router/local state).
- **`README.md`:** top replaced with verified read order and document roles (onboarding map → Reference → policy/rules → handoff → live Shrimp → task evidence); Goose Video Studio historical section untouched.
- **`HANDOFF_CURRENT.md` + archive:** previous 448-line cumulative handoff (through 2026-12-18, containing stale checkpoints and false Zustand claim) moved by `git mv` to `docs/evidence/handoffs/HANDOFF_ARCHIVE_THROUGH_2026-12-18.md` with a historical-only warning; new handoff contains exact Git/worktree/branch state, deployed/CI evidence, completed summary, pending/blockers/constraints, ordered next actions, document refs, precautions, and Stage 1 record.
- **Memory:** new `session-checkpoint-2026-12-19.md` with current baseline, docs/owner decisions, Shrimp/memory pointers, next action; `MEMORY.md` index line updated (existing memory retained; no duplicate project facts).
- **No new parallel plan/task tracker:** Shrimp remains task authority; `.developer/*` untouched and preserved as WIP.

## 3. Contradictions and discrepancies handled

### Resolved or explicitly marked historical in authoritative docs

1. **Google S01 contradiction:** Reference previously implied password-only signup; owner-authorized 2026-12-11/12 Google task doc and implemented `GoogleAuthController`/`GoogleOidcClient`/`GetOrCreateExternalUserAsync` prove Google OIDC Sign-In/Sign-Up with first-login auto-provisioning; pre-provisioned password login remains; no public password self-registration; Calendar scopes/runtime not part of normal sign-in. Corrected in Reference §9 and documented here.
2. **AI authority drift:** Gate-B/baseline still presented old P1-03.1 SHA `39eb474...` and local-Qwen/PostgreSQL-pgvector/thin-runtime material as frozen. Reconciled to `7b2af66...`, purchased external API direction, OPEN/deferred list; historical text retained and labelled.
3. **Task-branch workflow drift:** baseline Part VIII/§1.2–§1.4 described old task-branch workflow; marked HISTORICAL/SUPERSEDED with direct-to-dev pointer.
4. **Stale operational checkpoints:** old `HANDOFF_CURRENT.md` mixed 2026-12-05 through 2026-12-18 state and claimed `frontend/src/shared/appStore.ts` existed. Archived; new handoff accurate; false Zustand claim corrected in onboarding/lock note.
5. **Generated schema path wording:** onboarding initially called `frontend/src/api/generated/schema.d.ts` committed. Verified absent from clean checkout (gitignored/generated by CI); corrected onboarding to say CI copies `contracts/openapi.json` to ignored `frontend/openapi.json` and generates/checks schema drift.
6. **Exclusive QA account wording:** old P1-02.14 task/verification/notes said `vitreum_1` only and `flame_trial_premium` fixed; reconciled in Shrimp to owner-intent authorization (owner-provided accounts/resources authorized; inventory not exclusive allowlist; official-binding expected identity/fail-closed/no-write/challenge-stop preserved) and Xray/route adapter as replaceable network layer.
7. **FloeBrowser naming/current browser scope:** corrected typo; noted P1-02.20 owner-confirmed independent on-demand profile runtimes/per-profile lock replacing older global one-slot plan, with live code/Shrimp governing deployed behavior.

### Unresolved / owner-decision items (explicitly flagged, not guessed)

1. **PostgreSQL 18 vs PostgreSQL 15:** lock/CI service say 18; canonical artifact/runtime/manifest `ready.json` package portable PG 15 + pgvector 1.0.0. Owner/architecture decision required; runtime not changed.
2. **Zustand architecture lock text:** original lock still describes a shared typed Zustand store/selectors although source has none; reconciliation note preserves lock text and marks it stale; owner should update lock when authorized.
3. **AI/Knowledge open choices:** provider/model/reseller, AI Runtime topology, vector-store topology (including pgvector/Qdrant), embedding provider/dimension, fusion/rerank, cross-provider fallback; purchased external APIs only, local out of scope. Preserved as OPEN/deferred.
4. **Provider matrix count drift:** historical notes report different counts at different dates/authorities (31/55/67/83/135/165 etc.); onboarding avoids freezing one number and points to current generated/provenance evidence + Shrimp notes.
5. **Live-acceptance gap at baseline:** full browser product rules §7 authenticated flows not executed for f8feda9; no f8feda9 acceptance dir; prior acceptance dirs are earlier SHAs. Recorded in onboarding/handoff/Reference.
6. **Feature branches:** Dashboard/Admin candidate, Coaching, Content Studio, captcha branches preserved with disconnected/unmerged status; Stage 2/3 reconciliation explicitly deferred to later owner authorization.
7. **Other OPEN product decisions:** Admin autonomy/UX, Coach, Content, Conversation, booking authority, measurement/attribution, commercial packaging/SLO/cost remain OPEN per Reference/Gate-B.

## 4. Static validation executed (no builds/tests)

| Check | Command / method | Result |
|---|---|---|
| Working tree scope | `git status --short` | Only intended docs modified/moved plus preserved unrelated `.developer/PROJECT_POLICY.md`, `.developer/planner/tasks.json`; no source/config/generated files changed |
| Whitespace/conflict sanitation | `git diff --check` | Clean (no output) |
| Markdown local links | Python check over edited root docs for `[..](local)` targets | 2 local links checked, 0 missing |
| Key referenced paths | existence checks over docs/architecture/source/test/ops paths in onboarding | All existing except two generated/ignored files (`frontend/openapi.json`, `frontend/src/api/generated/schema.d.ts`) and the report itself at check time; onboarding wording corrected to describe them as CI-generated/ignored |
| Stale-term audit | `rg` for `39eb474`, `local Qwen`, `Qdrant`, `PostgreSQL 18/15`, `appStore`, `Zustand`, exclusive `vitreum_1` wording across active docs | Only intentional historical/deferred/flagged mentions remain; active AI authority has no old SHA/local-Qwen selection; contradictions flagged |
| Runtime/deployed evidence | inspected earlier 2026-12-19 from `/var/lib/developer/runtime/vitreum-development/{ready.json,current,releases/f8feda9.../manifest.json}` and public health | Matches f8feda9; no service restart/redeploy performed by Stage 1 |
| Hosted CI policy | `.github/workflows/verify.yml` triggers ignore `**/*.md` | Docs-only commit does not invalidate or rerun hosted code gates; runtime/artifact identity remains f8feda9 |

No local build/test/restore/package commands were run. No `.claude/allow-local-verify` was created.

## 5. Shrimp reconciliation (MCP only)

- Inspected full task hierarchy/status/dependencies via Shrimp MCP; summary counts before reconciliation: 19 pending / 6 in_progress / 78 completed; after reconciliation: 18 pending / 6 in_progress / 79 completed.
- **P1-03.3** (`a6bc0717-c3ae-4875-ad37-40c0987a7b19`): documentation reconciliation executed in Gate-B/baseline + onboarding/handoff/report; verification criteria checked (authority SHA `7b2af66...`, active files, OPEN/deferred list, deterministic/typed/RAG boundaries, unrelated decisions unchanged, no implementation/deploy, docs sanitation); marked completed via MCP with evidence summary citing docs-only commit `7fd1c3fa841dd8cf54abdf88643bb3b9b9e97853`.
- **P1-02.14** (`a9631785-eb9a-437a-bb5f-4961acd5e0b6`): description/implementation guide/verification/notes reconciled to current owner-intent policy (owner-provided authorized accounts/resources, inventory not exclusive allowlist, fail-closed official binding identity, replaceable route adapter such as Xray/current route; no fixed-route/product authority), preserving pending status and recorded 2026-12-16 restriction observation; P1-02.11 is completed/deployed in task history, while P1-02.13 cross-host restore and explicit owner authorization remain open (dependency IDs unchanged).
- **Google Sign-In / Calendar verification kickoff** (`cabf3152-1680-433f-a524-2a5a959546f0`): added 2026-12-19 reconciliation note — Sign-In/Sign-Up backend/UI/CI/deployment/live acceptance recorded as complete in existing notes; Calendar runtime/scopes intentionally excluded from normal sign-in; 24-hour ownership/branding wait has elapsed but no new repository evidence of Branding re-verification/submission outcome at 2026-12-19, so status remains in_progress pending external/provider evidence/owner follow-up; source/runtime unchanged.
- **ADR-0002 task** (`4500e18f-0ddf-4291-b8ac-9aa6522906f3`), **P1-04.6**, **Dashboard 6/6**, **P1-02.20**, **P1-02 epic**: left honest in_progress/pending statuses; current notes remain authoritative historical detail; handoff/onboarding explicitly record ADR-0002 implementation+deployment and pending controlled organic inbound, P1-04.6 deferred acceptance gate, preserved Dashboard/Admin branch, and P1-02.20 deployed baseline caveat. No task dependencies were invented or reordered; P1-03.3 completion closes its governance gate without unblocking implementation or deployment.
- No parallel tracker/task list created; no Shrimp backing files edited directly. See live Shrimp for final hierarchy/counts.

## 6. Memory ↔ handoff ↔ Shrimp consistency

- Auto-memory checkpoint records exact baseline `f8feda9`, docs commit pointer, Authority map/ai supersession, pending stage boundaries, and next action (Stage 2 after explicit owner authorization; inspect Dashboard branch read-only first).
- `HANDOFF_CURRENT.md` records the same baseline, deployed artifact/run, preserved branches/worktrees, blockers, and ordered next actions; it does not duplicate product knowledge and points to onboarding/Reference.
- Shrimp statuses are the task authority; handoff and report describe P1-03.3 documentation completion and keep implementation/acceptance tasks honest (P1-02.14 pending, P1-02.13/15/16/17 pending, ADR-0002/P1-04.6/Google/Dashboard/P1-02.20 in_progress, Stage 2/3 not started).
- Stage 2/3 remain unstarted; no Admin/RAG or Coaching code/integration/benchmark ran in this session.

## 7. Verification conclusion

Stage 1 deliverables 1–12 are complete to the extent authorized: documentation authority is consolidated, traceability and source/component maps are verified against the f8feda9 tree, outdated claims are corrected or labelled historical, unresolved contradictions are explicitly flagged with the owning decision required, operational handoff and memory are independent and consistent, and Shrimp was reconciled via MCP without creating a second task authority. Remaining open items are owner decisions, external provider evidence, or later-stage implementation/acceptance gates explicitly listed above.
