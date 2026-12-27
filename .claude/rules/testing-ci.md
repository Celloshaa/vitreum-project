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
- Canonical verification is hosted-only. Local tests/typechecks/package/publish and arbitrary builds/restores remain prohibited. The only compilation/restore exception is the owner-approved isolated source-observation launcher in `ops/development/LOCAL-LOOP.md`; for behavior-changing work it is the default warm feedback loop for the session (start once per coding session, observe each coherent batch of related changes, stop at session end), and its results are not verification receipts.
- Before another diagnostic CI dispatch, collect a comprehensive evidence bundle in one pass (bounded logs, exact failing assertion/event sequence, pinned native source version/lines, excluded hypotheses, related scenarios); fix all demonstrated failures together, inspect related new tests for the same defect, then dispatch the smallest invalidated gate. Never iterate with single-hypothesis trace commits. Treat confirmed infrastructure transients separately.
- Maintain an invalidation mindset: do not rerun green exact-SHA gates; inspect the current workflow before assuming branch auto-build/deploy; use the smallest gate that proves the invalidated property; independent invalidated gates may run in parallel.
- Waiting for CI follows the client's native wait mechanism (Codex adapter: `AGENTS.md`); retain one wait handle through completion, then inspect one bounded failure summary. No polling loops or duplicate waits.
- Tests for user-facing recovery must validate retry, cancel, navigation, disconnect, and failure paths end to end while keeping technical details out of user copy.
