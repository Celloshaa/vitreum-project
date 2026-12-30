# Engineering execution, state ownership, and evidence

The owner simplicity and performance policy in the project instructions is binding. Add only requested behavior and direct correctness essentials, with a named consumer for each field/state/stage. Prefer direct current-row edits; no speculative instruction lifecycle, archive/crypto/security layer or duplicate validation/verification. New mechanisms need a demonstrated failure/invariant and owner authorization. No arbitrary caps/limits/thresholds/timeouts/retry numbers: use native/provider/API facts or actual user/owner inputs. Existing owner-frozen Advanced behavior, including its approved 300-second grace timer, stays unchanged. Documentation-only work does not authorize executable verification.

Apply this workflow to every non-trivial change:

1. **Understand** the user-visible contract, acceptance criteria, and existing evidence before proposing code.
2. **Trace** the actual execution flow, state ownership, and component boundaries end to end; record every writable copy of each state and every cross-process/transport transition.
3. **Root cause** the failure and classify it (product architecture, test harness, tooling, or environment); state the causal mechanism and a counterfactual check. Audit earlier fixes for case-specific patches versus systemic corrections.
4. **Define invariants** before implementation: one authoritative owner per fact; no duplicated writable state; explicit legal transitions; atomic/idempotent/ordered cross-boundary updates; native lifecycle ownership; recovery paths. Derive tests from them.
5. **Smallest correct fix** at the owning abstraction level; reuse native/framework capability first; remove superseded flags, patches, competing sources, and temporary diagnostics. Do not introduce abstractions or refactors without demonstrated necessity.
6. **Verify** with allowed syntax/static checks and the smallest hosted CI gate that proves the invalidated invariant, including contract/state-machine tests and failure injection at the cheapest capable layer. For behavior-changing work, the warm local loop is the default development feedback path: its lifecycle hooks auto-start it on the first behavior-changing source edit, keep it warm across coherent batches, and stop it at true session end; do not start/stop it per edit. Observe each coherent batch of related changes in Chrome/API; it never replaces these gates (see `ops/development/LOCAL-LOOP.md`).
7. **Test integration and real user flows** including failure/interruption/recovery and related scenarios, using native actionability and asserting intended targets/outcomes.
8. **Release** only from an exact frozen SHA through hosted verification, canonical artifact, and live acceptance.

For harness changes, record client → event/payload → guard/parser → feedback delivery under the global claim-closure policy. Use the project verification-review reference only when review is warranted. Synthetic harness fixtures do not authorize local product tests.

State-ownership rules:

- Presence, readiness, control, viewport, and error state each have one authoritative owner; other layers derive or observe them. Do not mirror writable state across processes, tabs, React refs, or local flags.
- Exclusive input control and viewport sizing use one serialized state machine with explicit intent, ownership, epoch/idempotency, and handoff rules; presentation/transport events never implicitly steal control.
- Cross-process lifecycle facts (e.g. viewer presence driving offline grace) require an ordered/idempotent sync contract with acknowledgement and reconciliation; fire-and-forget updates must not decide stop/continue behavior.
- Prefer the installed dependency's native contract (including viewport, readiness, control) before app-side geometry/DOM heuristics. A proven gap gets a minimal, isolated, version-pinned adapter documented as non-native, kept outside native readiness/control paths.
- Preserve no-dead-end recovery paths in the same design: every failure/transition has retry/cancel/navigation/escalation, and tests prove recovery.

Evidence and debugging rules:

- On hosted CI failure, gather one comprehensive evidence bundle in one pass (bounded logs, exact failing assertion/event sequence, native source/API version and lines, excluded prior hypotheses, related scenarios) before the next dispatch. Do not iterate with single-hypothesis diagnostic-only commits.
- Fix all demonstrated failures together, inspect related newly added cases for the same defect, then dispatch the smallest invalidated gate. Treat confirmed infrastructure transients separately from product/test defects.
- Every dependency-behavior citation records exact package version, source path, and release/artifact identity. Tests select recorded calls by operation/identity rather than incidental order and compare contents by value; never weaken assertions or alter production behavior merely to satisfy a mistaken test.
- Remove temporary diagnostic instrumentation once the root cause is resolved and keep meaningful assertions/logs.
- External blockers: follow the project no-idle rule and current owner scope. Continue independent work; do not substitute a manual provider/embedding path, replay the whole matrix or broaden live-account actions to work around a blocked dependency.
