# Isolated local-loop pilot — 23 December 2026

**PASS — the bounded working-tree observation workflow is ready for use.** Loop stopped; task tab closed. This is **observed from working-tree source**, not canonical verification. No CI, commit, push, deployment or release. The renewed owner authority supersedes the earlier fail-stop report.

## Current acceptance

Sanitized receipts: `/var/lib/developer/instance/local-loop-pilot-2026-12-23/completion/`. Older root receipts are historical. All temporary product edits were restored exactly; pilot endpoints are absent from final source.

| Acceptance | Result | Exact evidence |
|---|---|---|
| New-process readiness, prepared dependencies/incremental outputs | PASS | `ready-before-edits.json`: 48.143s; `configured-ready.json`: 50.866s. |
| Complete clean prepare + first cold compile | PASS | `cold-measurement.json`: after `clean`, `prepare` 111.380s (peak 1,074,249,728 B) + cold `start` 269.895s (readiness peak 947,318,784 B) = 381.275s (~6m21s); post-stop lifecycle peak 1,037,139,968 B; `postgresStop=PASS`. Not canonical verification. |
| Frontend HMR | PASS | `frontend-hmr.json`: changed heading observed in shared Chrome in 0.933s; unchanged document time origin. |
| Backend method update | PASS | `backend-hot.json`, `backend-update.json`: native “C# and Razor changes applied in 4408ms”; fresh browser request returned changed status. |
| Startup edit requiring restart | PASS | `native-restart.json`, `native-restart-timing.json`: native “Restart is needed”, host exit, second “Application started.”; changed startup endpoint returned `200 {"status":"restart-observed"}`. Native inotify timing: save→Application started 59.240s (restart marker detected 8.594s after save; 50.646s from marker to Application started, including observed 22.52s build). Program.cs restored exactly. |
| Native EnvironmentFile | PASS | Configured start delivered fixture setting to endpoint; deliberately conflicting URL/database settings did not escape loopback/scratch isolation; port59999 absent. No real secret needed. |
| Session/cookie | PASS | `browser-session.json`, `browser-cleanup.json`:normal login200, authenticated session, HTTPOnly/SameSite=Lax/non-Secure local HTTP cookie; logout204, session false, cookie absent. |
| Session/origin counterexamples | PASS | `session-boundary.json`:no session401, wrong Origin400, cross-site400; same-origin reached expected scratch social.connect_attempt_missing403 before any provider call. |
| Live resource envelope | PASS | `final-live.json`:CPUQuota1s, MemoryHigh1073741824B, MemoryMax1342177280B, swap0, TasksMax256; readiness600s/runtime30min/stop10s. No OOM. |
| Lifecycle peak memory | PASS | HMR/hot-update/restart: 1,074,229,248 B (1024.5 MiB); configured lifecycle: 983,543,808 B (938 MiB). Readiness-only peaks are lower; use lifecycle peaks for capacity. |
| Port conflict/TCP reuse | PASS | `port-conflict.json`:actual occupied5173 refused in1.568s, no app build; closed TCP listener rebinds with SO_REUSEADDR. The negative check left a FAIL receipt at that time; current stopped-loop state is INACTIVE with last observation PASS from the clean cold-start run. |
| Both client guards | PASS | `guard-check.json`:28/28 actual Claude/Codex payload checks across global/project scripts; public forms allowed; relative env path/internal/extra forms and arbitrary local gates denied. Earlier52-case receipt remains historical. |
| Shutdown/scratch cleanup | PASS | `cleanup.json`:native PostgreSQL stopPASS; units stopped; ports5173/5056/55433 absent; scratch DB/socket/password/fixture/session-cookie files absent. |
| Shared Chrome | PASS | One task tab reused, logged out and closed; pre-existing New Tab remains; Chrome PID unchanged. No browser/profile launch/reconfiguration. |
| Development preserved | PASS | `baseline.json`, `after.json`, `final-cleanup.json`:same MainPID1142572, start/activation timestamps, release target, source HEAD and all five Development listeners. |
| Source restoration | PASS | `final-cleanup.json` and final follow-up:Program.cs, SystemStatusController.cs and EntryPage.tsx match HEAD exactly. |

## Retained failures and corrections

These are historical failures, not current approval blockers:

1. Locked dependency prepare passed in 104.212s, peak 1,053,356,032 B (1004.6 MiB). First watch failed after 2.848s: SDK interpreted redundant `-p:UseArtifactsOutput=true` as another project option. Final launcher uses native flags including `--artifacts-path` directly.
2. Corrected cold attempt exceeded 180.025s while compiler remained active. Eventual full C# compilation took 199.44s with zero warnings/errors. Readiness is now bounded at 600s; no analyzer suppression or CPU/memory increase.
3. Next host launch failed CoreCLR HRESULT 0x8007000E: actual pids.max=128/pids.peak=128/pids.events.max=3, zero OOM events. TasksMax=256 resolved the measured thread ceiling (observed peaks 163–168); CPU=1/high=1G/max=1280M unchanged.
4. Temporary observer expected different Hot Reload wording and timed out despite changed HTTP behavior. Native4408ms plus actual browser response close the claim; observer silence never counts as success.
5. First configured restart failed pre-readiness with OSError. Errno was not retained: TIME_WAIT is a hypothesis, not a proved cause. Standard SO_REUSEADDR plus secret-safe errno reporting now distinguish restart semantics from an actual occupied listener. Subsequent configured start passed. Startup receipts reset, so precondition failure cannot leave stale PASS.
6. KillMode=control-group signalled PostgreSQL before ordered supervisor shutdown, leaving the old pg_ctl-stop receipt UNVERIFIED despite cgroup cleanup. Native KillMode=mixed signals the supervisor first, retaining group-wide SIGKILL after the deadline. Actual final pg_ctl shutdown and scratch cleanup passed.

The clean dependency-plus-cold-compile route is now measured PASS in `cold-measurement.json` under the same caps. Cold compilation is not instant (269.895s cold ready); normal method/UI iteration is much faster. Real provider/OAuth/projection integration was not exercised; use actual compatible server-only configuration when a task needs it. These limitations do not block the bounded default loop.

## Installed basis and owning changes

.NET SDK 10.0.405/runtime 10.0.16, Node 26.15.0, Python 3.11.2, systemd 252.22. Private npm 12.2.3 is SHA-512 pinned in the launcher (official registry package, Artistic License 2.0). PostgreSQL 15 binaries come from the packaged Development artifact, never its live database.

Native references: [dotnet watch](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-watch), [isolated artifacts](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-run), [Vite proxy/HMR](https://vite.dev/config/server-options), [systemd mixed shutdown](https://www.freedesktop.org/software/systemd/man/latest/systemd.kill.html#KillMode=). Installed execution supports PASS claims, not documentation alone.

- Global Codex AGENTS and Claude CLAUDE permit the bounded repository launcher while preserving canonical hosted verification/arbitrary-gate restrictions.
- CLAUDE/AGENTS discover one on-demand LOCAL-LOOP runbook. Shared workflow owns direct-to-dev/final hosted delivery. The obsolete `.developer` directory and its policy were removed by the owner's subsequent direct instruction; execution state was preserved outside the repository, not retained as policy.
- Obsolete planner-path Claude permission entries were removed. Both clients configure the same external Shrimp store. The shared guard protects execution-state writes through MCP, permits public launcher forms including private absolute `start --env-file`, and still denies arbitrary executable gates. Internal launcher modes validate the managed cgroup.
- Systemd owns resources/readiness/lifetime/cleanup; Vite/.NET own reload. No automatic per-turn launcher, monitor daemon, duplicate syntax check, new framework or custom skill. Explicit task start/stop prevents idle memory use and competing clients; native signals/watchers automate activity within the session.
- Five official skills, model/effort/context/compaction configuration, shared MCP installations, deployed services and unrelated WIP unchanged. Existing workflow WIP preserved.

## Next use

Prepared private dependencies/tooling and ignored frontend node_modules remain for reuse. Stop removes scratch state/credentials; clean also removes private caches after preserving receipts. No loop unit, task tab, scratch DB, fixture/session credentials or private configuration fixture remains.

Agent discovery: CLAUDE/AGENTS → shared Verification rule → LOCAL-LOOP → current Shrimp task. Follow cold-start/conflict/stale-state/reload/restart/cleanup procedure. After a coherent fix and local observation, freeze candidate and, **only when separately authorized**, use one final dev push for hosted full verification/build/deploy. No redundant full dispatch before that push. Local observations never authorize release.

Review was self-review plus deterministic/live checks; no independent fresh reviewer available. No owner decision or technical blocker remains for the bounded default loop. Hosted exact-SHA delivery and unrelated integrations have not been claimed.

## Owner addendum: obsolete directory removal

The entire repository `.developer` directory is deleted. Existing task/history bytes were relocated unchanged to `/var/lib/developer/instance/planner/vitreum`; they are execution records only. Codex and Claude MCP configuration now targets that path. Old stdio children holding the retired path were stopped without stopping either client. Active sessions must reconnect their native MCP connection; no background migration process or compatibility directory is installed. Removed obsolete workflow path ignores and global/project references treating Developer policy as authority. Historical retrospectives remain historical, not instructions.

The pilot launcher and application source did not change in this addendum, so its successful live observations above remain valid. No expensive duplicate pilot/build was run merely for policy removal. Addendum evidence is saved in `completion/developer-removal.json`, `completion/planner-runtime.json`, and `completion/addendum-check.json`; the current source manifest supersedes earlier instruction-file hashes.

## Owner follow-up: completion measurements and fresh Codex session

- Claude closed the stopped Codex TUI (usage-limit state) and opened fresh Codex sessions in the owner-managed tmux pane. A fresh session's `/mcp` inventory reported all 11 servers connected, including `shrimp` (15 tools, external planner path) and `chrome-devtools` (32 tools). Startup initially showed one warning because combined global/project instructions (16,342 bytes) exceeded `project_doc_max_bytes=12000`; raising only that setting to `20000` in `~/.codex/config.toml` and reopening removed the warning. Final fresh session is running at the repository root; no product turn was requested.
- Clean-state measurement: `clean` then `prepare` (111.380s, peak 1,074,249,728 B), then cold `start` (269.895s, readiness peak 947,318,784 B; combined 381.275s). `stop` removed all local units, ports 5173/5056/55433, and scratch DB/socket/credential files; `postgresStop=PASS`; final lifecycle peak 1,037,139,968 B. Development PostgreSQL 55432 remained listening and shared Chrome CDP `127.0.0.1:46201` remained healthy.
- Automatic restart latency measured from a temporary Program.cs startup edit: source save→native “Restart is needed” detection 8.594s; marker→“Application started.” 50.646s; total save→Application started 59.240s. The new endpoint returned HTTP 200 with `{"status":"restart-observed"}`; Program.cs was restored and matches HEAD; loop is inactive. Evidence: `completion/cold-measurement.json`, `completion/native-restart-timing.py`, `completion/native-restart-timing.json`. No commit, push, CI, deployment or release was performed.

## Owner addendum 2026-12-27: session-lifetime policy

The owner made the warm local loop the default development feedback path for behavior-changing frontend/backend work: start once per coding session, keep warm across coherent batches of related changes, observe the real consequences in shared Chrome/API after each batch, and stop at session end. Because only one coding session works on this project at a time, the launcher no longer sets a 30-minute `RuntimeMaxSec`; the historical `runtime30min` measurement above remains as measured on 2026-12-23. Resource caps (1 CPU core, MemoryHigh 1 GiB, MemoryMax 1280 MiB, swap 0, TasksMax 256) and all earlier readiness/HMR/Hot-Reload/cleanup measurements are unchanged. Hosted CI remains the sole authority for tests, typecheck, build, canonical artifact and deployment.
