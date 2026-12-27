# Vitreum Codex project instructions

Use `CLAUDE.md` as the shared project authority: read it at task entry. Its product, architecture, security, branch, owner-decision and delivery requirements apply to Codex unchanged. Do not copy volatile Claude memory into another checkpoint; use the shared Shrimp task for execution state and verify current source/CI evidence.

Follow CLAUDE.md’s **Owner simplicity and performance policy** and .claude/rules/engineering.md: requested behavior, necessary consumers and one writer only; no speculative lifecycle/security/verification layers or arbitrary numbers. Preserve owner-frozen Second Login/Advanced, including the approved 300-second grace timer. This is a shared project policy, not a Codex-specific override.

For behavior-changing frontend/backend work, the warm local loop is the default development feedback path: follow the shared Verification rule and `ops/development/LOCAL-LOOP.md` (including current readiness). Its lifecycle hooks announce status at session start, auto-start the managed loop on the first behavior-changing source edit and wait for native readiness, keep it warm across coherent batches, and stop it automatically at true session end for the owning session; do not start/stop it per edit. Observe each coherent batch of related changes in shared Chrome/API before continuing; if auto-start fails, fix the shown cause then run `start` manually. Non-behavioral docs/config-only edits need no loop. This is the routine procedure for both clients, not an optional decision left to the model.

Read `.claude/rules/workflow.md`, `.claude/rules/engineering.md` and `.claude/rules/native-first.md` for substantive work. Load other shared rules only when their scope applies:
- `.claude/rules/testing-ci.md`: tests, verification, workflow/build/package changes.
- `.claude/rules/browser-projection.md`: browser, projection and connection work.
- `.claude/rules/recovery-ux.md`: frontend and user-facing recovery work.

Claude-specific ToolSearch syntax, slash commands, built-in LSP and background-Bash syntax are not Codex mechanisms. Codex uses its native deferred-tool `tool_search` for shared MCP servers (exact-name discovery; loaded schemas may disappear after context loss), native execution/`apply_patch`, and resumable sessions. Global Codex policy owns tool economy and native hooks; project rules add no duplicate automatic checks.

For browser work follow the global single-shared-Chrome rule and scoped `.claude/rules/browser-projection.md`.

CI triggers require checking existing runs first, matching exact source SHA and scope, and reusing pending/green evidence. Never start overlapping delivery runs or repeat a scope for one SHA. For a waiting run, execute one Codex-native `exec_command` running `gh run watch <id> --exit-status` with the supported initial yield (up to 30000 ms). If it yields a session ID, use `write_stdin` on that same session with a long supported wait; resume that handle until completion rather than launching new status commands. Then inspect one bounded failure summary. Never loop over `gh run view`/`gh run list`, `sleep`, or repeated short session-output checks. Hosted CI owns executable verification; use the approved source-observation launcher only for development feedback and do not bypass guards. A request to inspect or edit configuration does not authorize CI dispatch, commits, pushes or deployment.

Scoped verification is diagnostic evidence, not permission to skip the full verification required by a push to `dev`. Global evidence reuse does not override repository delivery gates. Claude's auto-memory checkpoint is continuity context for Codex, not a second writable execution plan.
