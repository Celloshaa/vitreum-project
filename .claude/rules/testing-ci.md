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
- Never use sleeps, arbitrary settle timers, coordinate assumptions, or weakened assertions as correctness logic. Use Playwright native locators/actionability; when projected coordinates are required, assert the target is visible within viewport bounds and `elementFromPoint` hit belongs to the intended projection input surface before dispatching. Keep diagnostics small, content-free, opt-in, and remove temporary scaffolding after root cause resolution.
- Hosted verification only: do not run local build/test/typecheck/restore/package commands; only syntax/static checks are allowed. Never create `.claude/allow-local-verify`.
- Before another diagnostic CI dispatch, collect a comprehensive evidence bundle in one pass (bounded logs, exact failing assertion/event sequence, pinned native source version/lines, excluded hypotheses, related scenarios); fix all demonstrated failures together, inspect related new tests for the same defect, then dispatch the smallest invalidated gate. Never iterate with single-hypothesis trace commits. Treat confirmed infrastructure transients separately.
- Maintain an invalidation mindset: do not rerun green exact-SHA gates; inspect the current workflow before assuming branch auto-build/deploy; use the smallest gate that proves the invalidated property; independent invalidated gates may run in parallel.
- Waiting for CI: launch one background `gh run watch <id> --exit-status`, end the turn, and inspect only a bounded failure summary after it exits. Do not poll with repeated `gh run view`/`gh run list` or shell `sleep` loops, and do not start a second wait for the same run.
- Tests for user-facing recovery must validate retry, cancel, navigation, disconnect, and failure paths end to end while keeping technical details out of user copy.
