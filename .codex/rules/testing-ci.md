---
paths:
  - "tests/**"
  - "backend/tests/**"
  - "frontend/src/test/**"
  - ".github/**"
  - "ops/verification/**"
---

# Testing, verification, and hosted CI

- Derive tests from invariants and contracts at the cheapest capable layer: state-machine/contract tests and failure injection for concurrency, stale epochs, reconnect, restart, and failure/interruption/recovery scenarios; then integration and real Chromium E2E for user-visible flows.
- Focused local development tests (owner authorization 2026-12-28): with the loop active/ready, `python3 ops/development/local-loop.py test --project backend/tests/<project>/<project>.csproj --class Exact.Namespace.Class [--restore]` runs one affected deterministic class using native .NET 10 MTP/xUnit filters. Explicit `--restore` materializes locked test dependencies only when needed. This is bounded working-tree evidence; no live-provider test, full suite, arbitrary direct CLI gate, package or release work. LOCAL-LOOP.md defines resources/private outputs. Reuse passing results until relevant source/inputs change.
- Never use sleeps, arbitrary settle timers, coordinate assumptions, or weakened assertions as correctness logic. Use Playwright native locators/actionability; when projected coordinates are required, assert the target is visible within viewport bounds and `elementFromPoint` hit belongs to the intended projection input surface before dispatching. Keep diagnostics small, content-free, opt-in, and remove temporary scaffolding after root cause resolution.
- Canonical verification and final exact-SHA delivery run in hosted CI. Local feedback uses the managed launcher only: warm frontend/backend observation, its bounded dependency preparation/compilation, the focused deterministic test action above, and affected conversation-core/real-scenario observations through the existing product API. Record scenarios, actual provider/model tokens, latency and pass/fail for real-model observations; missing counts/cost remain unknown. No arbitrary local builds/restores/tests/typechecks/package/publish. Do quickly testable affected work locally rather than waiting for CI, without repeating unchanged cases or the whole matrix. Development evidence never replaces canonical delivery.
- Before another diagnostic CI dispatch, collect a comprehensive evidence bundle in one pass (bounded logs, exact failing assertion/event sequence, pinned native source version/lines, excluded hypotheses, related scenarios); fix all demonstrated failures together, inspect related new tests for the same defect, then dispatch the smallest invalidated gate. Never iterate with single-hypothesis trace commits. Treat confirmed infrastructure transients separately.
- Maintain an invalidation mindset: do not rerun green exact-SHA gates; inspect the current workflow before assuming branch auto-build/deploy; use the smallest gate that proves the invalidated property; independent invalidated gates may run in parallel.
- Waiting for CI follows the active environment's native wait mechanism; retain one wait handle through completion, then inspect one bounded failure summary. No polling loops or duplicate waits.
- Tests for user-facing recovery must validate retry, cancel, navigation, disconnect, and failure paths end to end while keeping technical details out of user copy.
- External blockers: follow the project no-idle rule and current owner scope. Continue independent work; do not substitute a manual provider/embedding path, replay the whole matrix or broaden live-account actions to work around a blocked dependency.
