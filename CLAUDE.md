# Vitreum repository instructions — Claude Code

Claude Code project configuration lives in this file, `.claude/rules/`, `.claude/settings.json`, and `.claude/references/`. Do not create or edit files under `.developer/` (owned by another coding tool); put missing rules, settings, or evidence in Claude Code files instead.

## Authority

- `VITREUM_PROJECT_REFERENCE.md` governs product intent and semantics; relevant ADRs/architecture locks govern scoped decisions; explicit owner decisions override prior in-scope project decisions.
- Current source/tests/config, Git, hosted CI/artifacts, and live runtime evidence govern implementation/delivery claims. `HANDOFF_CURRENT.md` is continuity context only and never overrides them.
- `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md` governs browser product behavior and §7 live acceptance.

## Non-negotiables

- **Systemic root cause before code:** trace execution flow, state ownership, and boundaries; prove causal mechanism plus counterfactual; define invariants; fix at the owning abstraction layer. One authoritative owner per fact; no duplicated writable state, compensating flags, special cases, or temporary diagnostics left behind.
- **Native-first:** obtain status/readiness/completion/error from the owning native API/events (runtime, FloeBrowser projection, CDP, vendor API), never timers, polling, settle delays, or DOM-shape heuristics. Prove any gap against the exact pinned version/path/artifact, keep fallbacks isolated/version-pinned explicitly documented as non-native, and allow timeouts only as documented transport/resource/protocol bounds.
- **No dead-end states / recoverable flows:** every meaningful failure, interruption, timeout, or unexpected error provides recovery, retry, cancel, navigation, or escalation. Apply Nielsen Norman Group heuristics and WCAG 2.2; keep technical details, stack traces, internal job names, and raw diagnostics out of user-facing UI and in structured logs. Validate recovery paths end to end.
- **Verification:** hosted CI owns restore/build/typecheck/test/package/release verification; only local syntax/static checks are allowed and `.claude/allow-local-verify` must never be created. Gather a comprehensive evidence bundle before any diagnostic CI dispatch, fix demonstrated failures together, and dispatch only the smallest invalidated gate. Tests use native Playwright actionability/hit-target checks, never sleeps or coordinate assumptions.
- **Security and scope:** credentials/encrypted bundles are server-only (existing paths or Developer Vault) and must never be printed, logged, staged, or committed. No anti-detect/fingerprint spoofing, stealth, or zero-ban claims; no Instagram content writes in tests; no raster fallback. Use only the shared persistent Chrome (never a second persistent profile, never close the shared Chrome at turn/session end). Preserve unrelated dirty or unpublished work.
- **Browser architecture:** one Vitreum browser/projection per user across tabs; projection WebSocket viewers are presence; one 5-minute offline grace timer per user/browser; explicit cancel/success/wrong-account stop paths; FloeBrowser multi-observer views plus exclusive controller handoff; no legacy code even commented.

## Workflow and continuity

- Follow `.claude/rules/workflow.md` and `.claude/rules/engineering.md`; topic-scoped rules in `.claude/rules/` also load when working with matching files.
- Work only in the assigned worktree/branch; never switch to or mutate `dev`, `main`, or another worker branch. Maintain the authoritative auto-memory checkpoint at milestones and before context-loss risk with repo/worktree/branch/SHA, decisions, changed files, exact CI/artifact evidence, blockers, and next action.
- Use the built-in LSP tool first (load via ToolSearch once per session). If a workspace-rooted tool fails, fix the workspace or fall back once with bounded Read/Grep—never repeat identical failing calls. After compaction reload deferred MCP schemas via ToolSearch before use. Keep outputs bounded; never reread unchanged large files, logs, or transcripts.
- Long-form evidence and improvement plan: `.claude/references/2026-12-18-deep-engineering-retrospective.md`.
