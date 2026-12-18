# Vitreum repository instructions

Claude Code project configuration lives in `CLAUDE.md`, `.claude/rules/`, `.claude/settings.json`, and `.claude/references/`. `.developer/` is owned by another coding tool: do not create or edit files under it from Claude Code. Shrimp MCP is the task/plan interface; never edit its backing files directly.

## Authority and state

- `VITREUM_PROJECT_REFERENCE.md` governs product intent and semantics; relevant ADRs/architecture locks govern scoped decisions; explicit owner decisions override prior in-scope project decisions.
- Current source/tests/config, Git, hosted CI/artifacts, and live runtime evidence govern implementation/delivery claims. `HANDOFF_CURRENT.md` is continuity context only and never overrides them.
- `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md` governs browser product behavior and §7 live acceptance.
- Shrimp MCP is the single authority for task scope, dependencies, status, acceptance, and progress; never create a parallel task tracker or plan authority.
- Preserve existing/WIP state; never reset, stash, clean, or reconstruct unrelated work. The repository is public by owner decision: never expose or commit credential values; credentials/encrypted bundles are server-only at existing paths or Developer Vault.
- OPEN product decisions remain OPEN until the owner decides; do not silently convert them into assumptions.

## Stack and contracts

- Backend (`backend/`): C# 14, .NET 10, ASP.NET Core, ABP 10.7.x, EF Core 10, PostgreSQL.
- Frontend (`frontend/`): React 19, TypeScript 5.9.3, Vite 8, React Compiler, HeroUI v3, Tailwind v4, TanStack Query v5, Zustand v5, openapi-typescript/openapi-fetch, Vitest/RTL.
- API contract flow: backend-generated OpenAPI is the contract source of truth committed at `contracts/openapi.json`. CI copies it to the gitignored `frontend/openapi.json`, runs `npm run generate:api`, and checks generated `frontend/src/api/generated/schema.d.ts`; never hand-edit ignored/generated files or let contract drift.
- Zernio projection tooling: documented generator `ops/verification/zernio_v2_projection.py --write`; drift guard `ops/verification/zernio_v2_contract_drift.py`. Use checked-in generators for generated artifacts.

## Non-negotiables

- **Systemic root cause before code:** trace execution flow, state ownership, and boundaries; prove causal mechanism plus counterfactual; define invariants; fix at the owning abstraction layer. One authoritative owner per fact; no duplicated writable state, compensating flags, special cases, or temporary diagnostics left behind.
- **Native-first:** obtain status/readiness/completion/error from the owning native API/events (runtime, FloeBrowser projection, CDP, vendor API), never timers, polling, settle delays, or DOM-shape heuristics. Prove any gap against the exact pinned version/path/artifact, keep fallbacks isolated/version-pinned explicitly documented as non-native, and allow timeouts only as documented transport/resource/protocol bounds.
- **No dead-end states / recoverable flows:** every meaningful failure, interruption, timeout, or unexpected error provides recovery, retry, cancel, navigation, or escalation. Apply Nielsen Norman Group heuristics and WCAG 2.2; keep technical details, stack traces, internal job names, and raw diagnostics out of user-facing UI and in structured logs. Validate recovery paths end to end.
- **Verification:** hosted CI owns restore/build/typecheck/test/package/release verification; only local syntax/static checks are allowed and `.claude/allow-local-verify` must never be created. Gather a comprehensive evidence bundle before any diagnostic CI dispatch, fix demonstrated failures together, and dispatch only the smallest invalidated gate. Tests use native Playwright actionability/hit-target checks, never sleeps or coordinate assumptions.
- **Security and scope:** credentials/encrypted bundles are server-only (existing paths or Developer Vault) and must never be printed, logged, staged, or committed. No anti-detect/fingerprint spoofing, stealth, or zero-ban claims; no Instagram content writes in tests; no raster fallback. Preserve unrelated dirty or unpublished work.
- **Browser architecture:** one Vitreum browser/projection per user across tabs; projection WebSocket viewers are presence; one 5-minute offline grace timer per user/browser; explicit cancel/success/wrong-account stop paths; FloeBrowser multi-observer views plus exclusive controller handoff; no legacy code even commented.

## Browser / account-safety invariants

- Advanced Second Login presentation is locked to FloeBrowser `DOMBrowserView` live semantic DOM projection of the real Vitreum-owned browser tab. Whole-page screenshot, MJPEG, video, WebRTC, CDP screencast, full-page canvas, VNC/remote-desktop or any rasterized browser-surface presentation is prohibited as final behavior and as a runtime fallback.
- Binding repair order: current upstream FloeBrowser + `DOMBrowserView` -> Vitreum integration/config fix -> smallest maintainable FloeBrowser patch/fork with reproducible evidence -> stop and return evidence to the owner. Replacing FloeBrowser or writing a Vitreum-owned equivalent requires an explicit owner architecture decision.
- Standard Chromium behavior only: no browser pool, anti-detect stack, fingerprint spoofing/randomization, stealth patches, CAPTCHA/challenge bypass or platform-detection evasion. Human-only challenges are stop conditions.
- Advanced uses one managed active runtime slot with durable per-customer profiles and session-scoped fail-closed routing. Use only the shared persistent Chrome via chrome-devtools MCP; never launch a second persistent profile and never close the shared Chrome (close only task tabs).

## Branches, delivery, and continuity

- **Direct-to-dev:** `dev` is the single active routine development branch. Work directly in one persistent canonical `dev` checkout/worktree; do not create task-specific branches or worktrees by default. A short-lived branch is justified only for high-risk changes that require hosted pre-merge verification without auto-deploying, then integrated promptly. Preserve existing feature branches and their worktrees untouched unless the owner explicitly authorizes cleanup.
- **Push discipline:** push coherent, complete changes to `dev` only when ready for hosted verification and deployment. A successful `dev` push automatically runs full hosted verification, builds the canonical artifact, and deploys Development only after all required gates pass; failed verification never deploys. Do not push incomplete WIP.
- **Production:** `main` is accepted Production source only; promotion is an explicit owner-controlled release from accepted `dev`, never a separate reimplementation. `7x0.ir` is Development/Test only and never a permanent Production origin; Development and Production have separate writable runtime state. No staging environment.
- **Workflow details:** follow `.claude/rules/workflow.md`, `.claude/rules/engineering.md`, and topic rules in `.claude/rules/`. Never force-push or delete shared branches, silently rebase shared history, guess conflict resolutions, or bypass branch rules.
- **Hosted CI/CD:** `.github/workflows/verify.yml` runs on push to `dev`/`main`, pull requests targeting `main`, and `workflow_dispatch` (`scope`: `full|backend|frontend|product|zernio|community|zernio-updates|zernio-projections`, `build_artifacts`, `refresh_dependencies`). `deploy-development` runs only on `dev` after successful `backend-verify`, `frontend-verify`, `product-verify`, and `build`, inside the protected `development` environment. Dispatch only the smallest invalidated scope; batch coherent fixes; never rerun green exact-SHA evidence.
- **CI waiting:** wait with ONE background Bash (`run_in_background: true`) running `gh run watch <id> --exit-status`, then end the turn; after notification inspect a bounded summary once. Never poll or sleep in a loop.
- **Done evidence:** done requires exact-SHA hosted verification, canonical artifact/provenance, and live acceptance as applicable; a branch, merge, or dispatch alone is not deployment.
- **Continuity and tools:** maintain the authoritative auto-memory checkpoint at milestones with repo/worktree/branch/SHA, decisions, changed files, exact CI/artifact evidence, blockers, and next action. Use the built-in LSP tool first (load via ToolSearch once per session); if a workspace-rooted tool fails, fix the workspace or fall back once with bounded Read/Grep. After compaction reload deferred MCP schemas via ToolSearch. Keep outputs bounded; never reread unchanged large files or logs.
- Long-form evidence and improvement plan: `.claude/references/2026-12-18-deep-engineering-retrospective.md`.
