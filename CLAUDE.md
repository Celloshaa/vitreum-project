# Vitreum repository instructions

## Authority and state
- Read `.developer/PROJECT_POLICY.md`, `VITREUM_PROJECT_REFERENCE.md`, relevant ADRs/docs, and current source/tests before mutations. `HANDOFF_CURRENT.md` is continuity context only; it never overrides current Shrimp, Git, hosted CI/artifact or live evidence.
- Shrimp MCP is the single authority for task scope, dependencies, status, acceptance and progress. Never edit `.developer/planner/tasks.json` directly and never create a parallel task tracker/plan authority.
- Preserve existing/WIP state; never reset, stash, clean or reconstruct unrelated work. The repository is public by owner decision: never expose or commit credential values; credentials/encrypted bundles are server-only at their existing paths or Developer Vault.
- OPEN product decisions remain OPEN until the owner decides; do not silently convert them into assumptions.

## Stack and contracts
- Backend (`backend/`): C# 14, .NET 10, ASP.NET Core, ABP 10.7.x, EF Core 10, PostgreSQL.
- Frontend (`frontend/`): React 19, TypeScript 5.9.3, Vite 8, React Compiler, HeroUI v3, Tailwind v4, TanStack Query v5, Zustand v5, openapi-typescript/openapi-fetch, Vitest/RTL.
- API contract flow: backend-generated OpenAPI is the contract source of truth committed at `contracts/openapi.json`. CI copies it to the gitignored `frontend/openapi.json`, runs `npm run generate:api`, and checks generated `frontend/src/api/generated/schema.d.ts`; never hand-edit ignored/generated files or let contract drift.
- Zernio projection tooling: documented generator `ops/verification/zernio_v2_projection.py --write`; drift guard `ops/verification/zernio_v2_contract_drift.py`. Use checked-in generators for generated artifacts.

## Browser / account-safety invariants
- Advanced Second Login presentation is locked to FloeBrowser `DOMBrowserView` live semantic DOM projection of the real Vitreum-owned browser tab. Whole-page screenshot, MJPEG, video, WebRTC, CDP screencast, full-page canvas, VNC/remote-desktop or any rasterized browser-surface presentation is prohibited as final behavior and as a runtime fallback.
- Binding repair order: current upstream FloeBrowser + `DOMBrowserView` -> Vitreum integration/config fix -> smallest maintainable FloeBrowser patch/fork with reproducible evidence -> stop and return evidence to the owner. Replacing FloeBrowser or writing a Vitreum-owned equivalent requires an explicit owner architecture decision.
- Standard Chromium behavior only: no browser pool, anti-detect stack, fingerprint spoofing/randomization, stealth patches, CAPTCHA/challenge bypass or platform-detection evasion. Human-only challenges are stop conditions.
- Advanced uses one managed active runtime slot with durable per-customer profiles and session-scoped fail-closed routing; do not launch a second persistent Chrome/profile on this host (shared Chrome is driven via chrome-devtools MCP).

## Hosted CI and delivery
- Hosted GitHub Actions owns restore/build/typecheck/test/package/release verification. Do not run local build/test/run/restore/package commands; syntax-only checks are fine. A PreToolUse hook enforces this unless `.claude/allow-local-verify` exists (never create it yourself).
- `.github/workflows/verify.yml` is `workflow_dispatch` with inputs: `scope` in `full|backend|frontend|product|zernio|community|zernio-projections`, `build_artifacts` (boolean; canonical artifacts only after successful `full`), `refresh_dependencies` (boolean; only for an explicit manifest/lock change).
- Dispatch only the smallest hosted scope that proves the invalidated property; dispatch independent invalidated scopes in parallel; never rerun alive/green exact-SHA evidence. Batch coherent fixes before redispatching after failures.
- Wait for a run with ONE official background Bash (`run_in_background: true`) executing `gh run watch <id> --exit-status`, then end the turn; never sleep/poll in a loop. After notification, inspect only a bounded failure summary (`gh run view <id> --json jobs` or `gh run view <id> --log-failed | tail -n 60`).
- Done requires exact evidence: relevant scoped hosted CI on the exact SHA, canonical artifact/provenance, or live acceptance as applicable. A branch, merge or dispatch alone is not deployment.

## Branches and environments
- `dev` is shared Development integration/coordination; `https://vitreum-dev.7x0.ir` is Development/Test only. The entire `7x0.ir` space used by Vitreum is Development/Test, never the permanent Production origin. `main` is accepted Production source; Production promotion is a separate explicit Turn on `main`.
- Independent implementation uses a task branch from `dev` (including the Shrimp identity in `task/` names per policy). Workers operate only in their assigned Workspace/branch, never switch to or mutate `dev`, `main` or another worker branch, and never self-integrate or deploy. Direct `dev` changes are limited to integration, repository-governance/coordination work, or an explicit owner exception.
- Never force refs, silently rebase worker history, guess conflict resolutions or bypass GitRules; if publication/branch rules reject a change, fix the workflow rather than bypassing it.
