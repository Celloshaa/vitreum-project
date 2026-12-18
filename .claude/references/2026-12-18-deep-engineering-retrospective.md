# Deep Engineering Retrospective & Systemic Improvement — 2026-12-18

**Status:** retrospective complete; documentation and harness instruction changes only. No product functionality was changed, no service was restarted, and no CI/release/deployment was triggered.

**Authority:** repository workflow authority lives in Claude Code files: root `CLAUDE.md`, `.claude/rules/`, and `.claude/settings.json`; Shrimp remains the sole task/plan authority; Git, hosted CI/artifacts and live evidence remain the implementation/delivery authority. `.developer/` belongs to another coding tool and is not used by Claude Code (initially added standards were migrated to `.claude/rules/` and `.developer/` changes were reverted). This document is the durable evidence record and improvement plan, not a parallel planner.

## 0. Executive verdict

Vitreum's approved product architecture (one browser per user across tabs; WebSocket viewers as presence; one offline grace timer; explicit stop paths; server lease/identity/logging; recoverable UI) is directionally sound. The main engineering problem was not the absence of features, but **state ownership and verification discipline**:

- Projection readiness, input control and viewport fit were mixed in the client as parallel writable flags and custom heuristics, even though FloeBrowser 0.1.28 reports native readiness, control and responsive/fit viewport behavior.
- Presence (relay → bridge) allowed a failed notification to leave lifecycle state stale, and controller ownership was represented in several overlapping relay fields.
- The Chromium E2E test bypassed native Playwright actionability with a custom coordinate click and lacked hit-target assertions; a later diagnostic iteration added large trace payloads and repeated CI dispatches instead of resolving the test interaction model first.
- The agent spent significant context and hosted CI capacity on single-hypothesis patches (13 consecutive failing CI runs in 26 minutes on 2026-12-18) before gathering the evidence bundle that exposed the actual event flow.
- Tool/workspace mismatches (LSP rooted at the wrong worktree, deferred MCP schemas lost after compaction) repeatedly consumed calls; the correct workflow is to fix the workspace or use a bounded fallback once, not retry.

The lasting corrections are: derive each fact from one authoritative owner, write invariants before code, test the state machine/contract at the cheapest capable layer, collect one comprehensive evidence bundle before any diagnostic CI dispatch, use native test actionability, and checkpoint at natural phase boundaries.

## 1. Deep Session Retrospective

### 1.1 Evidence basis and baseline metrics

Targeted retrieval from the session transcript and saved evidence, not a full transcript reread:

- Session: `6719ee1d-3927-43f6-ac7e-bd4427c43835`; transcript `/var/lib/developer/.claude/projects/-var-lib-developer-repositories-vitreum/6719ee1d-3927-43f6-ac7e-bd4427c43835.jsonl` (274 MB, 56,542 records, 2026-12-16T11:50Z–2026-12-18T17:14Z).
- Active worktree: `/var/lib/developer/repositories/vitreum-task-p1-04-6`, branch `task/p1-02-20-dom-projection-ux`, product HEAD `22f13a4f010d80c823a16d2a38c88ea1c221556b`.
- Evidence inspected: Git commit history and diffs; projection viewer/server, Python bridge, backend lease/controller/service and frontend coordinator/page; Chromium test; FloeBrowser 0.1.28 README/dist in the exact release artifact; saved CI logs `/tmp/run-5034*.log`; existing policy/checkpoint; official and community research in §6.

| Metric | Measured baseline | Interpretation |
|---|---:|---|
| Tool calls | 11,234 | Large multi-day task; long-lived context |
| Automatic compactions | 95 | Repeated loss of working detail; checkpoint must be durable and current |
| Persisted large tool outputs | 364 | Outputs repeatedly exceeded context-friendly bounds |
| Hosted CI dispatch calls / watch calls | 107 / 97 | CI used for both verification and discovery |
| Failing CI runs on 2026-12-18 | 13 (`50340568369`…`50345555702`) | 16:42–17:08; most were followed by narrow trace/fix commits |
| Commits in that failure window | 7 (`d4654d9`…`22f13a4`) | Diagnostic/trace-heavy iteration |
| Bash / Edit / Read / chrome evaluate / screenshot | 6,395 / 1,856 / 1,368 / 509 / 138 | Shell and browser inspection dominated |
| Tool errors | 239 (~2.1%): Bash 147, LSP 18, Edit 16, click 15, evaluate 14 | Most repeatable classes were tool/workspace discipline issues |
| LSP failures | 18 diagnostics calls: `path outside workspace` | Session root was the primary repo, not the sibling worktree |
| Guard denials | 8 inline-write/shell-edit attempts blocked | Deterministic guard worked; behavior attempted an enforced shortcut |

No metric is treated as a success criterion by itself; §3.4 sets outcome-oriented targets.

### 1.2 Significant event timeline

1. Earlier iteration fixed a blank/partially rendered login surface and over-complex tab-inactivity behavior. The approved simplification removed per-tab ownership and adopted one browser per user with viewer presence and a single 5-minute offline grace period.
2. Commit `c8eabf5` implemented the shared-browser/viewer-presence architecture across backend, bridge, projection server/viewer, frontend and tests. It was a genuine systemic direction, but introduced/retained client-side lifecycle flags and overlapping control state that later surfaced under concurrency.
3. On 2026-12-18, CI runs `50340568369`–`50345555702` failed in Chromium projection verification: dialog-open timeouts, wide-desktop fit assertion, second-tab modal non-open, and one transient Chromium listener failure. The repeated modal failures ended with diagnostics showing the second viewer held control but the test clicked at `y≈-51` on root `HTML`, not the input surface.
4. The owner requested a root-cause audit before further implementation. The audit identified architecture corrections (control/readiness/fit duplication, visibility lifecycle remnants, relay controller state duplication, lossy presence propagation, brittle test helpers). The owner then requested this deeper retrospective and improvement cycle.
5. During this retrospective, evidence-source verification caught a prior citation drift: an earlier runtime path contained FloeBrowser **0.1.27**, while the project pins **0.1.28**. The pinned 0.1.28 artifact confirms native responsive/fit viewport ownership and shifts line references. The corrected source is recorded in §6.

### 1.3 Root-cause, causal, counterfactual and prevention analysis

#### F1. Readiness and control were derived from duplicated client state, not the native contract

- **What happened:** Viewer mount requested control from `onStatus('live')` and used a one-shot `requestedControlForMount` latch after an older tab reclaimed control. Local `usablePainted` could be reset while FloeBrowser emits `usable_paint` once per selected target view, creating a possible readiness deadlock. The white-page symptom earlier was also a readiness-model failure: loading was not tied to the complete native painted/prepared state.
- **Evidence:** `poc/instagram_connection/vitreum_browser_projection_viewer.ts`: `requestedControlForMount` L27/345/372/417; `usablePainted` L28/378/395/400/430/435; `reportReadyIfPresented` combines local flags; `runFit` L232+; `setViewportMode("fit")` L441. FloeBrowser 0.1.28 `dist/viewer/client.js`: snapshot `ready=false` L594; presentation `ready=true` L667; `live` emitted at L611, L679, L1240; `usable_paint` emitted once at L680–682 and reset on target selection L1610; `mousedown` rejects input unless controlled and ready at L1356; `webSocketConnection` documents no auto reconnect/replay at L1737.
- **Immediate cause:** repeated `live` events were treated as a control-intent signal; a local one-shot latch was added to mask stale mounts.
- **Root cause (product architecture):** presentation/transport state and user input intent were conflated, and a second writable copy of readiness was maintained in the app. The corrective latch did not remove the competing source of truth.
- **Counterfactual:** if control requests were explicit user/mount intent handled by one server-authoritative serialized controller, and readiness were a pure derivation from native events, repeated `live` notifications would be harmless and first-click ownership would be deterministic.
- **Smallest systemic correction:** define one client view model derived from native `ready`, status/trace and lifecycle events; remove writable readiness flags and local resets; trigger control acquisition only from explicit activation/control-intent events (with server arbitration and handoff); do not reset once-per-view native signals. Verify repeated `live`, navigation, remount and handoff sequences.
- **Verification:** contract/model test replaying native event sequences (snapshot → live → presentation → usable_paint → repeated live → navigation → handoff) asserting no spurious control request and correct ready transitions; Chromium E2E asserting first projected click after handoff reaches the source input surface.

#### F2. Custom viewport fitting duplicated/raced FloeBrowser's native viewport model

- **What happened:** The viewer used `setViewportMode("fit")` plus a custom DOM scan (`measureReplayOverflow`), two-RAF waits, up to four resize attempts and manual `viewport` dispatch to enlarge the source viewport; fit completion gated readiness. CI runs `50342100872` and `50342350556` failed with “Wide desktop content did not expand the fitted source viewport”; receiver/observer updates repeatedly reset fit state.
- **Evidence:** Viewer L161–307 and L441; FloeBrowser 0.1.28 README L48 (automatic source viewport sizing, fit-to-window, actual-size), L250 (“Observers fit the authoritative viewport and cannot race its controller's size”), L566 (responsive sizing settles before interactive; first click cannot race initial fit), L668–677 (`setViewportMode('responsive'|'fit'|'actual')`, coalescing, controller-owned sizing). CI logs `/tmp/run-50342100872-failed.log`, `/tmp/run-50342350556-failed.log`.
- **Immediate cause:** custom overflow measurement and viewport dispatch raced native layout/controller sizing and depended on local readiness flags.
- **Root cause (product architecture/native-first violation):** an app-side heuristic approximated geometry the installed native module already owns, and tied that heuristic to the readiness path.
- **Counterfactual:** using the native responsive/fit mode that matches the owner's viewport requirement, with the active controller authorized to resize the source tab, eliminates app-side DOM scanning and fit-readiness coupling.
- **Smallest systemic correction:** prove the product viewport requirement against native `responsive`/`fit` behavior in 0.1.28; use the native mode directly. Only if a specific requirement is proven unsupported, keep an isolated, version-pinned adapter outside readiness/control, with explicit completion/failure and no cross-controller mutations.
- **Verification:** native-contract test for viewport size on first presentation and resize; Chromium tests for desktop/mobile widths, navigation without reload and observer tabs not racing controller size.

#### F3. Presence propagation was lossy across the relay → bridge boundary

- **What happened:** `notifyBridgeViewerState` serialized calls but logged and swallowed failures. A failed `0` update could leave the offline grace timer unstarted and the browser indefinitely open; a failed `>0` update could let a stale timer close an active browser.
- **Evidence:** `poc/instagram_connection/vitreum_browser_projection_server.mjs` L148–182; bridge `DEFAULT_IDLE_TIMEOUT_SECONDS = 300.0` and grace/session lifecycle in `vitreum_browser_bridge.py` L125, L722–967, L1254, L1330–1362, strict viewer-state route L1813–1825.
- **Immediate cause:** fire-and-forget state notification with no retry, revision or reconciliation.
- **Root cause (distributed state ownership):** the browser lifecycle depends on a cross-process fact that has no reliable delivery or ordering contract.
- **Counterfactual:** if the bridge applies monotonic revisioned viewer state and the relay reconciles unacknowledged state until acknowledged/resynchronized, a transient HTTP failure cannot invert the timer decision.
- **Smallest systemic correction:** define one ordered, idempotent viewer-state sync contract (monotonic revision/session epoch, explicit acknowledgement, bounded transport retry/backoff, resync on reconnect/startup); bridge rejects stale revisions; relay reconciles pending desired state and does not claim presence is applied until acknowledged. Keep the 5-minute grace timer as owner-defined product lifecycle behavior, not a readiness heuristic.
- **Verification:** bridge/relay tests injecting failure on `0` and `>0`, out-of-order/stale revisions, restart during pending transition and viewer reconnect before expiry; assert exactly one timer and correct browser stop/keep state.

#### F4. Relay controller ownership had multiple writable representations and release paths

- **What happened:** Controller state existed as `viewer.controlled`, `session.controllerViewerId`, `session.controllerRelease`, `controlChain`, `controlRequested` and per-viewer release callbacks; outbound control messages mutated `viewer.controlled`; close/handoff paths each touched subsets. The one-shot viewer latch addressed a symptom of this ambiguity.
- **Evidence:** `vitreum_browser_projection_server.mjs` L257–324, L326–373, L905, L966–967; FloeBrowser host `dist/host/engine.js` exclusive controller `hasController`/`this.viewer` L114, L694–712.
- **Immediate cause:** asynchronous handoff/release interleaved with stale callbacks and outbound acknowledgements.
- **Root cause (state machine boundary):** server relay mirrored a native exclusive-controller state machine without a single transition function or one authoritative controller identity.
- **Counterfactual:** one serialized state machine (`controllerViewerId` plus explicit transition table/queue) where notifications are derived outputs, stale releases are ignored by identity/epoch, and close cancels/rejects pending transitions, would make handoff deterministic.
- **Smallest systemic correction:** consolidate into one relay controller authority and transition queue; derive viewer flags from it; route viewport and input authorization through the same controller rule; add stale-epoch/idempotency checks.
- **Verification:** model/unit tests for acquire, concurrent request, release-while-handoff, stale release after reassignment, viewer disconnect during handoff, close during pending request; Chromium handoff test.

#### F5. Chromium test interaction bypassed native actionability; diagnostics arrived after repeated guesses

- **What happened:** `stableBoundingBox` waited two RAF frames and `clickOn` called `page.mouse.click` at the bounding-box center without ensuring the target was scrolled into view or checking the hit target. Runs `50343802652`–`50345555702` failed “Second tab modal did not open”; diagnostics showed second viewer held control, no pointer actions were sent, and `pointerdown/mousedown` occurred at `x≈187, y≈-51` on `HTML#`, outside `.floe-input-surface`. One run (`50344558340`) was an infrastructure transient where Chromium did not start its loopback listener.
- **Evidence:** `tests/unit/vitreum_browser_projection_chromium.test.mjs` L267–283 (window event diagnostics), L389–404 (`stableBoundingBox`/`clickOn`), L822–833 (large failure payload); `/tmp/run-50345555702-failed.log`. Playwright official actionability contract in §6.
- **Immediate cause:** raw mouse click at a computed off-screen coordinate; no visibility/receives-events/hit-target check.
- **Root cause (test architecture):** a custom helper reimplemented a subset of browser action semantics and assumed layout geometry, bypassing Playwright's native checks. When it failed, large diagnostics were bolted into the product test instead of fixing the interaction model and isolating test support.
- **Counterfactual:** using Playwright locator actionability (or explicit scroll-into-view plus resolved target/hit assertion within the projection input surface) and a targeted diagnostic on first unexplained failure would have shown the off-screen target without four more modal-failure runs.
- **Smallest systemic correction:** replace custom coordinate click with native locator/actionability where applicable; for projected coordinates, assert target visibility in viewport and `elementFromPoint` hit inside the intended projection input; keep diagnostics small, content-free, opt-in and remove scaffolding once resolved; separate transient infrastructure retry from test assertions.
- **Verification:** Chromium test exercises second-tab handoff through real user-visible interaction and asserts the modal opens; add a focused helper test for off-screen targets; run hosted Chromium gate once per coherent batch.

#### F6. Hosted CI was used as a diagnostic loop instead of a verification gate

- **What happened:** On 2026-12-18, 13 failing CI runs occurred from 16:42 to 17:08 with 7 commits in 16:44–17:06, several explicitly named “Trace…”, “Diagnose…”, “Add… diagnostics”. Evidence in installed source and saved logs was available earlier; comprehensive payload appeared only late.
- **Evidence:** commit list `d4654d9`, `185eba8`, `0755dca`, `aa5137c`, `22f13a4`; saved logs; global policy already required evidence bundle before diagnostic dispatch but it was not followed.
- **Immediate cause:** host-only local verification policy prevented running tests locally, and the agent substituted narrow CI probes for static/source reasoning.
- **Root cause (workflow/agent):** verification constraint was applied correctly, but discovery was not separated from verification: missing hypothesis elimination before dispatch, missing saved-log/native-contract analysis, and commit-per-guess behavior.
- **Counterfactual:** treating hosted CI as a verifier and using installed source, saved logs, local static/syntax inspection and a written causal table would have reduced dispatches to coherent batches.
- **Smallest systemic correction:** enforce the existing evidence-bundle gate with a deterministic expectation: no diagnostic-only commit or CI dispatch until the current hypothesis includes native source line evidence, exact failing event/state, and why previous hypotheses are excluded; fix all demonstrated failures in one batch; retry only genuine infrastructure transients.
- **Verification:** measure future failure clusters by CI runs per fixed root cause and diagnostic-only commits; review any >2-run cluster.

#### F7. Session/harness workspace, deferred schema and context failures

- **What happened:** LSP calls failed with `path outside workspace` because the session root was `/var/lib/developer/repositories/vitreum` while work was in the sibling worktree; 95 compactions dropped deferred MCP schemas, causing click/evaluate input-schema errors; 364 large outputs were persisted; the checkpoint was created only after the owner requested it.
- **Evidence:** transcript metrics; LSP tool results; community reports in §6 (issue #111915 for deferred schemas after compaction; issues #110430/#76371 for worktree LSP rooting).
- **Root cause (harness/environment + agent discipline):** workspace-scoped tools resolve against session root; deferred tool references are removed with compacted history; the agent did not checkpoint at phase boundaries and overproduced shell output.
- **Counterfactual:** launching or assigning the session in the worktree (or configuring workspace roots) would make LSP work; reloading selected schemas via ToolSearch after compaction and maintaining a milestone checkpoint would eliminate repeated failures and lost state.
- **Smallest correction:** choose the assigned worktree as session/workspace root; after any compaction reload deferred tools before use; stop retrying structurally failing tools; bounded outputs; update checkpoint at each phase boundary; use subagents only for isolated broad search/log analysis.
- **Verification:** future sessions record workspace root, zero repeated LSP path failures, zero schema-validation errors, checkpoint updated at milestones.

#### F8. Evidence-source version drift

- **What happened:** The previous checkpoint cited FloeBrowser source under `incoming/codex.hUiSi39t/...`, whose `package.json` is **0.1.27**, while `poc/instagram_connection/projection/package.json` pins **0.1.28** and CI/release artifacts contain 0.1.28. Line references shifted (for example `ready=true` is L667 in 0.1.28 vs L651 in the earlier copy; `webSocketConnection` note is L1737 vs L1609).
- **Root cause (verification evidence discipline):** a convenient runtime path was treated as the pinned dependency without checking its package version.
- **Counterfactual:** checking `package.json` + artifact SHA before citing source would have caught the mismatch immediately.
- **Smallest correction:** every dependency-behavior citation records the exact package version, path and artifact/release identity; prefer the release bundle for the deployed/task SHA.
- **Verification:** this document and updated checkpoint cite the 0.1.28 release path; future citations include version check.

#### F9. Frontend coordinator complexity is a latent risk, not a demonstrated defect

`AdvancedCoachingCoordinator.tsx` contains many mirrored refs/latches (`gatesRef`, `intentRef`, `intentSnapshotRef`, `statusRef`, `failureRef`, `startingRef`, `mayBeActiveRef`, `stopRequestedRef`, `statusRefreshRequestedRef`, `statusRefreshLatchRef`, `disconnectRequestedRef`, `disconnectStateRef`, `reconcilingRef`, `reconcileAgainRef`). Current tests cover retry/cancel/stop/disconnect and the UI has recovery paths. React's official guidance recommends deriving state rather than duplicating/synchronizing it, but no failing scenario was demonstrated here. **Decision:** keep this as a P1 bounded consolidation evaluation after the projection contract stabilizes; do not refactor speculatively.

### 1.4 What worked and should be retained

- Single-browser-per-user product decision, explicit stop paths, server lease/auth checks, Zernio identity binding, profile isolation and structured correlation logs are the right boundaries.
- Native-first inspection of FloeBrowser source was decisive once done; the pinned 0.1.28 README exposes more native capability (responsive/fit viewport, observer sizing, controller exclusivity) than the custom client used.
- The deterministic `guard-bash.py` hook blocked 8 unsafe/in-policy-violating shell-edit attempts; the hosted-CI-only rule prevented local build/test drift.
- Failure UI has retry/navigate/cancel/disconnect recovery and keeps technical diagnostics out of user copy.
- The agent stopped product edits during the audit, preserved WIP, and did not weaken security or anti-detect constraints.

## 2. Product Engineering Improvement Plan

### 2.1 Target invariants (design-by-contract)

1. **Presence/grace:** For each user/session, the projection relay viewer set is the single source of online presence. Bridge receives a monotonic revisioned viewer state; stale duplicates cannot change state. Exactly one 5-minute offline grace timer exists when confirmed count is 0 from startup/orphan or last-viewer departure; viewer reconnect cancels it; expiry checkpoints and stops; explicit cancel/verified success/wrong account stop immediately.
2. **Control:** At most one viewer controller per session. Controller acquisition/release/handoff is serialized by one state machine; input and viewport authorization derive from it. Transport/presentation events never implicitly steal control; explicit user intent and server arbitration do.
3. **Readiness:** Loading is true until authoritative native/browser/projection/input readiness is present; only native lifecycle signals (snapshot/presentation/ready, usable paint, source status, explicit error) establish terminal state. No writable mirrored readiness flags; no reset of once-per-view native signals; timeouts only transport/resource/protocol bounds.
4. **Viewport:** Use FloeBrowser 0.1.28 native responsive/fit/actual viewport ownership first. No app DOM-scan fit heuristic racing the controller; if a proven gap requires an adapter, isolate it, pin version, document as non-native, and keep it off readiness/control.
5. **Lifecycle/transport:** Presence is server WS viewer count; client Page Visibility/pagehide must not decide product presence. Reconnection may wrap the library's documented no-auto-reconnect transport contract, but creates a fresh view and never replays commands.
6. **Recovery:** Every failure/transition state has retry/cancel/navigate/escalation; errors are confirmed against authoritative backend when transport could be expected lifecycle; technical details stay in structured server logs.
7. **Security/identity:** Credentials/secrets server-only; profile isolation and Zernio identity binding unchanged; no stealth/spoofing/zero-ban claims; tests perform no Instagram content writes.
8. **Test determinism:** Tests assert invariants at the correct layer, inject transport/persistence failures, use native actionability and hit-target validation, and never add sleeps or coordinate assumptions as correctness logic.

### 2.2 Architecture corrections

**A. Projection viewer (readiness/control/fit)**
- Build one derived view model from FloeBrowser 0.1.28 native signals: selection/target, snapshot/presentation `ready`, `onStatus`, one `usable_paint` trace per selected view, control state, source status. Do not store a second writable ready flag or reset a once-per-view signal.
- Remove `requestedControlForMount` after replacing automatic `onStatus('live')` acquisition with explicit mount/user activation intent and server policy. Visibility events should not suppress/trigger product control; rely on native host visibility authorization and explicit lifecycle.
- Verify native `responsive`/`fit` behavior against owner viewport requirements; remove `measureReplayOverflow`/RAF fit loops or isolate them as a documented version-pinned non-native adapter if the requirement truly exceeds native behavior. Never make fit completion part of native readiness.
- Confirm reconnect contract (fresh view, no replay) and keep reconnect logic isolated as transport adapter around FloeBrowser's documented behavior.

**B. Projection relay controller state machine**
- Replace overlapping fields/release callbacks with one serialized controller state machine: `{controllerViewerId, epoch/sequence, pendingTransition}` and explicit transitions; derive outbound flags from committed state; ignore stale release/ack by viewer+epoch; close cancels pending transitions.
- Make viewport authorization and input routing use the same controller rule; observers cannot resize/control source.

**C. Presence sync and bridge**
- Replace fire-and-forget `notifyBridgeViewerState` with idempotent revisioned sync, acknowledgement and retry/reconciliation; bridge applies only newer revisions per session/epoch. On relay/bridge restart or reconnect, resynchronize from authoritative viewer state.
- Bridge lifecycle remains one grace timer per session with identity check under profile lock; add explicit tests for failure injection on both 0→ and >0 transitions, stale revisions, startup orphan, reconnect-before-expiry, double stop, and shutdown.

**D. Frontend coordinator**
- After A–C stabilize, evaluate replacing mirrored refs/latches with derived state/reducer for reconciliation. Only proceed if tests demonstrate reduced state and preserved recovery/cancel/retry/disconnect behavior; avoid speculative redesign.

**E. Diagnostics/testability**
- Keep structured server logs with correlation IDs for lifecycle stages; expose content-free native trace hooks/events for tests. Remove large ad-hoc `__vitreumWindowEvents`/WS dumps and diagnostic commits once the test interaction model is fixed; gate opt-in debug payloads behind test-only helper support.

### 2.3 Engineering workflow, testing and release changes

**Evidence-driven workflow:** Understand user contract/acceptance → trace execution/state ownership/boundaries → root cause with causal + counterfactual statement → write invariants → smallest correct fix at owner layer → static/syntax checks and smallest hosted gate → integration/real user flow validation → exact-SHA release.

**Risk-based test matrix:**

| Risk/change | Cheapest proof | Higher-layer proof |
|---|---|---|
| Native event interpretation/readiness | Recorded event-sequence contract tests (repeated live, single usable_paint, navigation, reconnect) | Chromium E2E loading→ready→interaction |
| Controller/exclusive input & handoff | State-machine model/unit tests (concurrent/stale/close/disconnect) | Two-tab Chromium handoff and first click |
| Presence sync/grace timer | Relay/bridge failure-injection tests (0/>0 failures, stale revisions, restart) | Live/recovery scenario |
| Viewport/fit | Native contract tests + geometry assertions | Desktop/mobile Chromium and live acceptance |
| Frontend recovery states | Reducer/component tests for all gates/errors/cancel/retry/disconnect | Real browser flow |
| Backend lease/auth/identity/logout | Service/API tests | Hosted integration/live acceptance |

**Debugging rule:** when CI fails, gather one bundle in a single pass: exact failing assertion/line, bounded log, saved artifacts, relevant installed-source version/lines, event/state sequence, related scenarios, and ruling out prior hypotheses. Fix all demonstrated failures in one coherent batch; dispatch only the smallest invalidated gate. Never add trace-only commits without a new discriminating hypothesis.

**Test interaction standard:** use Playwright locators/actionability and assertions; if projected coordinates are required, assert visible viewport bounds and `elementFromPoint` hit belongs to the intended input surface before dispatch; avoid custom stability loops where native actionability suffices; no sleeps; assertions compare values by operation identity.

**Release standard:** after correction, remove diagnostics, review diff/scope, freeze exact SHA, run required hosted verification once, build canonical artifact once, deploy/promote same artifact, perform live Development acceptance (including recovery/failure paths and no Instagram writes), then record evidence.

## 3. Agent & Harness Improvement Plan

### 3.1 Agent behavior self-audit

| Observed pattern | Evidence | Better response next time |
|---|---|---|
| Patched symptoms before native contract inspection | control latch, fit heuristics, repeated handoff fixes | Inspect exact pinned dependency source/README (`package.json` version + artifact path) before any custom logic |
| Used hosted CI as discovery loop | 13 failing runs / 7 commits / 26 min; 10 diagnostic handoff commits | Write causal/counterfactual evidence bundle first; batch fixes; one smallest gate per batch; no diagnostic-only commits |
| Repeated structurally failing tool calls | 18 LSP diagnostics failures in wrong workspace | Check session/workspace root up front; launch in worktree or fall back once; do not retry |
| Called deferred tools after compaction without schema | schema-validation errors after 95 compactions | Reload needed tools via ToolSearch after compaction; keep checkpoint current |
| Over-large/duplicated output and late checkpoint | 364 persisted outputs, 95 compactions, checkpoint only on request | Bounded reads/searches; save logs to files and read ranges; checkpoint at each milestone |
| Bypassed native test actionability | custom coordinate click at off-screen `y≈-51` | Use native locators/actionability; assert hit target; add diagnostics only with hypothesis |
| Cited stale evidence path | 0.1.27 path cited while project pinned 0.1.28 | Record exact version + artifact/release identity with every dependency citation |

### 3.2 Optimal minimal-cost harness design

- **Keep the existing deterministic PreToolUse guard** (`guard-bash.py`: hosted-CI-only verification, no shell edits, no direct Shrimp planner edits). It has demonstrated enforcement with low cost. Add `onFailure: "block"` to the hook config so a crashed/timed-out guard fails closed instead of silently allowing prohibited local verification; verify valid JSON and expected deny output.
- **Keep authoritative rules short in always-loaded instructions and detailed in project policy.** Official Claude Code docs: CLAUDE.md is model guidance, not a guarantee; keep roughly under 200 lines; imports still cost context; hooks/deny/managed settings are deterministic; put no-exception rules in hooks and multi-step/path-specific procedures in skills/path-scoped rules. Therefore integrate concise rules into root `CLAUDE.md` and detailed standards into `.claude/rules/` (always-loaded rules without `paths` plus path-scoped rules with `paths`); avoid parallel authority files and other coding tools' folders.
- **Fix workspace root at session start** for worktree-based work (launch/enter the assigned worktree so session cwd, project settings, path-scoped rules, built-in LSP and hooks resolve there; configure auxiliary MCP LSP roots or let them inherit). Community reports confirm LSP root/filter bugs with worktrees; official tooling does not auto-reroot reliably in all cases. Completed: session entered via `EnterWorktree`, built-in LSP verified, and `mcpls` workspace roots set to the repositories parent for future launches.
- **Context/checkpoint procedure:** update the durable checkpoint at milestone boundaries, before any risky batch, and after verification evidence (repo/worktree/branch/SHA, decisions, changed files, exact CI/artifact IDs, blockers, next action). Use auto-memory as the index; `CLAUDE.md` remains instructions, not session notes.
- **Bounded tool use:** prefer Read/Grep/Edit/Write and semantic tools; use Bash for git/gh/inspection; save large logs to files and search ranges; avoid inline interpreter writes; use subagents only when broad isolated search/log analysis justifies context separation (Anthropic context-engineering findings support isolated exploration with condensed summaries, but do not delegate decisions blindly).
- **Metrics review:** track CI runs per root cause, diagnostic-only commits, repeated structural tool failures, schema errors, compactions/persisted outputs, checkpoint freshness, and release evidence on exact SHA. Review after each substantial task.

### 3.3 Implemented low-risk changes in this cycle

- During the retrospective, expanded `.developer/PROJECT_POLICY.md` with the engineering execution/state-ownership/testing/evidence/checkpoint standards (§4). On the owner's later instruction, migrated all Claude Code material to canonical Claude Code paths: detailed standards are now in `.claude/rules/{workflow,engineering,native-first,recovery-ux,browser-projection,testing-ci}.md`, the retrospective is in `.claude/references/`, `.claude/settings.json` denies edits to `.developer/**`, and `.developer/PROJECT_POLICY.md` was restored to HEAD.
- Updated root `CLAUDE.md` with concise execution/state/testing guidance linked to `.claude/rules/`.
- Updated global `/var/lib/developer/.claude/CLAUDE.md` to require exact pinned-version evidence for native behavior, milestone checkpoint maintenance, Claude Code-only paths (never `.developer/`), and worktree-rooted sessions for workspace tools.
- Hardened global PreToolUse hook config with `onFailure: "block"` (validated JSON; no product effect).
- Updated the authoritative auto-memory checkpoint with retrospective results, corrected FloeBrowser source path/version, and exact continuation point.
- Preserved all product source unchanged; no commit/push/restart/deploy/CI was performed.

### 3.4 Measured baseline and future success criteria

| Criterion | Baseline | Target / measurement |
|---|---|---|
| Hosted CI runs per fixed root cause | 13 failing runs / ~4 failure clusters; 10 diagnostic handoff commits | ≤2 runs per coherent fix; 0 diagnostic-only commits without new discriminating evidence; track run IDs/logs |
| Root-cause evidence before code | fit/control patches before native inspection | 100% of behavior fixes cite pinned dependency/protocol source (version + path) or official docs |
| Repeated structural tool failure | 18 LSP path failures; repeated schema errors | 0 repeated failures: stop after first, fix workspace or bounded fallback |
| Context/output hygiene | 95 compactions, 364 persisted outputs | Checkpoint updated at every milestone; no full transcript/log rereads; output bounded per policy |
| Deterministic guard | 8 denied shell-edit attempts; fail-open on hook crash | 0 attempted prohibited edits; hook configured fail-closed and verified |
| Test reliability | off-screen custom click caused 4+ CI failures | E2E tests use actionability/hit assertions; no sleeps/coordinate assumptions |
| Completion claims | policy-registered | 100% tied to hosted CI exact SHA/artifact or live acceptance evidence |
| Recovery validation | policy-registered; UI tests exist | Every user flow change validated for retry/cancel/navigate/failure paths E2E |

## 4. Permanent Engineering Standards — integration into authority hierarchy

Detailed authority is `.claude/rules/` (path-scoped rules load on matching files); concise always-loaded summary is root `CLAUDE.md`; deterministic restrictions are in `.claude/settings.json` and the global PreToolUse hook; global working policy is `/var/lib/developer/.claude/CLAUDE.md`. No parallel planner or competing authority file was created, and `.developer/` is left to its owning tool.

**Project standards additions (`.claude/rules/workflow.md`, `engineering.md`, `native-first.md`, `recovery-ux.md`, `browser-projection.md`, `testing-ci.md`):**
- **Engineering execution and state-ownership standard:** numbered Understand→Trace→Root cause→Invariants→Smallest correct fix→Verify→Integrate→Real user flow→Release workflow; one authoritative source per state; no duplicated writable state; explicit transitions/idempotent ordered boundary updates; native lifecycle truth; require state/contract/failure tests before higher-level gates; test automation uses native actionability/hit assertions and no sleeps/coordinate assumptions; remove diagnostics after resolution; evidence bundle before diagnostic CI dispatch.
- **Continuity checkpoint and tool discipline:** milestone/context-risk checkpoints; exact repo/worktree/SHA/evidence/next action; workspace-root correctness; fail-once/fallback rule for structurally failing tools; no repeated transcript/large-file rereads; bounded outputs.
- Existing native-first, No Dead-End/Recovery, Systemic root-cause, verification/delivery and credential policies retained and cross-referenced.

**Root `CLAUDE.md` additions:** concise contract to trace state ownership/root cause before coding, define invariants and test lowest layer, use native actionability, no sleeps/coordinate assumptions, evidence bundle before CI dispatch, remove diagnostics, checkpoint/continuity link.

**Global `CLAUDE.md` refinements:** exact pinned-version native evidence; milestone checkpoint maintenance; existing tool-selection, CI-economy, browser, security and compaction rules preserved.

**Harness config:** PreToolUse guard stays active and fails closed (`onFailure: "block"`); no new custom scripts were added.

## 5. Prioritized Action Plan

| Priority | Action | Impact | Risk | Cost | Dependencies | Acceptance / verification |
|---|---|---|---|---|---|---|
| P0-1 | Refactor projection viewer to single derived readiness/control model; explicit control intent; remove one-shot latch and visibility gating; settle viewport using native responsive/fit | Critical correctness/user UX; removes deadlock and handoff races | Medium‑High (refactor) | L | FloeBrowser 0.1.28 contract proof; product viewport requirement | Contract tests for repeated live/one usable_paint/navigation/reconnect; Chromium first-click and two-tab handoff; no duplicate readiness flags |
| P0-2 | Consolidate relay controller into one serialized state machine | Eliminates stale release/control ambiguity | Medium | M | P0-1 event contract | Model tests concurrency/stale/close/disconnect; E2E handoff |
| P0-3 | Reliable revisioned presence sync + bridge reconciliation | Prevents stale timer closing active browser or browser left open | Medium | M | Bridge/relay contract | Failure-injection tests 0/>0/stale/restart/reconnect; exactly one timer invariant |
| P0-4 | Replace Chromium test custom coordinate click with native actionability/hit-target assertions; remove trace scaffolding | Deterministic verification; reduces CI waste | Low | S‑M | P0-1/P0-2 behavior | Chromium E2E modal/handoff; helper off-screen test; clean diff |
| P1-1 | Risk-based contract/model test suite for native event sequences, controller state machine and presence sync | Prevents regressions at cheapest layer | Low | M | Stable public seams from P0 | Tests fail on injected invariant violations; hosted scoped gates |
| P1-2 | Evaluate frontend coordinator simplification (derived state/reducer) against existing recovery tests | Reduces mirrored state/ref risk | Medium (no proven bug) | M | P0 stable; keep recovery UX | Only proceed if tests preserve retry/cancel/stop/disconnect; otherwise document retained complexity |
| P1-3 | Fix session/LSP workspace root for worktree tasks; enforce checkpoint milestones | Removes repeated tool failures/context loss | Low | S | Worktree launch/EnterWorktree; MCP LSP roots config | Built-in LSP verified in worktree; checkpoint fresh; zero repeated structural failures (current `mcpls` process picks up roots at next launch) |
| P2-1 | Release exact corrected SHA through hosted full verification, canonical artifact, live Development acceptance | Proves user flow/artifact | Medium | L | P0/P1 complete | Exact SHA hosted evidence + artifact identity + live acceptance incl. recovery and no Instagram writes |
| P2-2 | Monitor harness metrics and CI cluster efficiency; disk capacity (96% used, 1.7 GB free) | Sustains improvement | Low | S | Ongoing | Metrics reviewed per task; disk risk reported to owner |

**Immediate next action after this retrospective:** implement P0-1/P0-2/P0-3 as one root-cause design change with tests derived from the invariants above, not further trace patches; then P0-4 and hosted verification. No product code changed during this retrospective.

## 6. Evidence & References

### 6.1 Local session/code/CI evidence

- Transcript: `/var/lib/developer/.claude/projects/-var-lib-developer-repositories-vitreum/6719ee1d-3927-43f6-ac7e-bd4427c43835.jsonl`; metrics analyzed via targeted JSONL aggregation.
- Worktree/HEAD: `/var/lib/developer/repositories/vitreum-task-p1-04-6`, `22f13a4f010d80c823a16d2a38c88ea1c221556b`; commits `c8eabf5`, `d4654d9`, `ced7588`, `7f2b016`, `34a4f08`, `185eba8`, `d5b1f5f`, `0755dca`, `2061e13`, `aa5137c`, `ce96aad`, `22f13a4`.
- CI logs: `/tmp/run-50340568369-failed.log`, `50341315332`, `50342100872`, `50342350556`, `50342614870`, `50342969039`, `50343336752`, `50343802652`, `50344164754`, `50344558340`, `50344797393`, `50345057792`, `50345555702` (all in `/tmp/` with `run-<id>-failed.log`).
- FloeBrowser pinned dependency: `poc/instagram_connection/projection/package.json` (`@floegence/floebrowser 0.1.28`, `playwright 1.63.0`, `ws 8.22.0`). Verified 0.1.28 release artifact path: `/var/lib/developer/runtime/vitreum-development/releases/80a3f1e74723d4e9d002eb5704223147c55b4265/runtime/projection/node_modules/@floegence/floebrowser/` (`package.json` version 0.1.28; README L48/L54/L250/L566/L668–677; `dist/viewer/client.js` L594/L611/L667/L679–682/L1240/L1356/L1610/L1737; `dist/host/engine.js` L114/L694–712). Note: the earlier cited `incoming/codex.hUiSi39t/...` copy is 0.1.27 and was corrected here.
- Product code inspected: `vitreum_browser_projection_viewer.ts` (L27–495), `vitreum_browser_projection_server.mjs` (L148–373, L456–458, L733–752, L839–967), `vitreum_browser_bridge.py` (L125, L722–967, L1254, L1330–1362, L1813–1825), backend lease/controller/service/session handler/model, `AdvancedCoachingCoordinator.tsx` (L95–110), `AdvancedCoachingPage.tsx`, `vitreumBrowser.ts`, `errors.ts`, Chromium test (L267–283, L389–404, L822–833), browser product rules (`docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md` §7).
- Policy/checkpoint artifacts (current paths): root `CLAUDE.md`, `.claude/rules/{workflow,engineering,native-first,recovery-ux,browser-projection,testing-ci}.md`, `.claude/settings.json`, `.claude/references/2026-12-18-deep-engineering-retrospective.md`, `/var/lib/developer/.claude/CLAUDE.md`, `/var/lib/developer/.claude/hooks/guard-bash.py`, `/var/lib/developer/.claude/settings.json`, `/var/lib/developer/.config/mcpls/mcpls.toml`, memory checkpoint `session-checkpoint-2026-12-18.md`.

### 6.2 External research (official guarantees vs recommendations)

| Source | URL | Type | Key finding / application |
|---|---|---|---|
| Anthropic Claude Code — Memory/CLAUDE.md | https://code.claude.com/docs/en/memory | Official documentation; recommendations + product behavior | CLAUDE.md is instructions; per-file size target <200 lines; imports still cost context; path-scoped `.claude/rules/` and skills reduce always-loaded noise; auto memory is separate. Applied: concise root CLAUDE, detailed policy on demand. |
| Anthropic Claude Code — Hooks | https://code.claude.com/docs/en/hooks | Official docs; **guaranteed harness behavior** | PreToolUse JSON `permissionDecision: deny` or exit 2 blocks calls; `onFailure: "block"` makes crash/timeout block; silence is not approval; exit 1 alone not enforcement. Applied: fail-closed guard config. |
| Anthropic Claude Code — Best practices | https://code.claude.com/docs/en/best-practices | Official recommendations | Instructions are non-deterministic model guidance; hooks/deny rules are deterministic for rules with no exceptions; provide a check to run; keep CLAUDE.md short; report evidence, not claims. Applied: guard for no-exception policy; policy for judgment. |
| Anthropic — Effective context engineering for AI agents | https://www.anthropic.com/research/effective-context-engineering-for-ai-agents | Official research findings (not product guarantee) | Compaction trades recall/precision and can erase subtle context; structured notes/checkpoints preserve state; subagents suit isolated broad exploration with condensed summaries. Applied: milestone checkpoints, bounded subagents, no full transcript rereads. |
| Google SRE Book — Postmortem Culture | https://sre.google/sre-book/postmortem-culture/ | Authoritative practice/literature | Blameless contributing-cause analysis; action items with priority/owners; review completeness; “an unreviewed postmortem might as well never have existed.” Applied: causal/counterfactual analyses, prioritized actions, verification. |
| Playwright — Actionability | https://playwright.dev/docs/actionability | Official docs; **documented action checks** | `click()` waits for visible, stable, receives-events, enabled, not-inert checks and fails on timeout; `force` bypasses checks. Applied: custom `page.mouse.click` bypassed these guarantees; replace with native actionability/hit assertions. |
| React — You Might Not Need an Effect | https://react.dev/learn/you-might-not-need-an-effect | Official guidance | Don't duplicate derivable state; compute during render or lift state; Effects are for external synchronization. Applied cautiously as P1 evaluation only (no demonstrated defect). |
| FloeBrowser 0.1.28 README + dist source (installed release artifact) | Local pinned path in §6.1 | Authoritative installed-dependency contract | One active controller per page; reconnection gets fresh snapshot and never resends commands; observers fit authoritative viewport and cannot race controller; native responsive/fit/actual modes, coalesced viewport sizing; `ready`/`live`/`usable_paint` event semantics; input rejected unless controlled+ready. Applied to F1/F2/F4. |
| Community issue reports: anthropics/claude-code #111915; #110430 / #76371 | https://github.com/anthropics/claude-code/issues/111915 ; https://github.com/anthropics/claude-code/issues/110430 ; https://github.com/anthropics/claude-code/issues/76371 | Community bug reports, not official guarantee | Deferred ToolSearch schemas revert to deferred after compaction and produce the exact “input schema was not in your prompt” error; LSP server/filtering can remain rooted at old cwd for git worktrees. Corroborates harness mitigations (reload via ToolSearch; launch in worktree/fix roots). |

## 7. Verification Report

### 7.1 Performed checks and results

- Documentation/config edits only; product source untouched (worktree `git status --short` shows only `M CLAUDE.md` and `?? .claude/`; `.developer/` clean and untouched; primary repo WIP left untouched).
- Verified pinned dependency version vs cited source path; corrected 0.1.28 references and documented version drift.
- Validated global settings JSON after adding `onFailure: "block"` (`python3 -m json.tool`) and exercised `guard-bash.py` with a prohibited local-test command to confirm deny JSON, plus a benign command to confirm allow/no-decision; validated project `.claude/settings.json` and global settings JSON.
- Ran `git diff --check` and reviewed diffs for root CLAUDE and global CLAUDE; confirmed migrated rules/references/checkpoint files exist and contain required guidance.
- Entered the assigned worktree for the session and verified built-in `LSP` document symbols on a projection viewer file resolve in the worktree; updated `mcpls.toml` workspace roots for future launches.
- No local build/test/typecheck (hosted CI only policy), no service restart, no deployment, no product behavior change.

### 7.2 Not performed / limitations

- No hosted CI or live Development acceptance was run for this retrospective (prohibited and unnecessary for documentation/harness changes).
- Built-in LSP works in the worktree-rooted session; the already-running auxiliary `mcpls` process retains its pre-edit workspace root until the session/MCP server restarts, so its `path outside workspace` calls should not be retried in this session. Future sessions read the updated `mcpls.toml`.
- The latest Chromium CI failure is established as a test-helper off-screen click, not a product input failure; product root-cause corrections remain unimplemented by design until after this retrospective.
- Frontend coordinator complexity is a latent risk without a proven failure; action is evaluate-only.
- Root filesystem capacity warning (96% used, 1.7 GB free at audit) remains an environment risk for the owner/ops.

### 7.3 Exact continuation point

1. Read this document (§2, §5) and the updated checkpoint before any product edit.
2. Implement P0-1 (single derived native readiness/control/viewport model; explicit control intent), P0-2 (one relay controller state machine) and P0-3 (revisioned reliable presence sync + bridge reconciliation) with the invariant/contract tests in §5.
3. Refactor P0-4 test interaction and remove diagnostic scaffolding; run static checks and the smallest hosted gate once per coherent batch; then full exact-SHA verification/artifact/live acceptance per `VITREUM_BROWSER_PRODUCT_RULES.md`.
