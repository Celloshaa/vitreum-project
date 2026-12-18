# Engineering execution, state ownership, and evidence

Apply this workflow to every non-trivial change:

1. **Understand** the user-visible contract, acceptance criteria, and existing evidence before proposing code.
2. **Trace** the actual execution flow, state ownership, and component boundaries end to end; record every writable copy of each state and every cross-process/transport transition.
3. **Root cause** the failure and classify it (product architecture, test harness, tooling, or environment); state the causal mechanism and a counterfactual check. Audit earlier fixes for case-specific patches versus systemic corrections.
4. **Define invariants** before implementation: one authoritative owner per fact; no duplicated writable state; explicit legal transitions; atomic/idempotent/ordered cross-boundary updates; native lifecycle ownership; recovery paths. Derive tests from them.
5. **Smallest correct fix** at the owning abstraction level; reuse native/framework capability first; remove superseded flags, patches, competing sources, and temporary diagnostics. Do not introduce abstractions or refactors without demonstrated necessity.
6. **Verify** with allowed syntax/static checks and the smallest hosted CI gate that proves the invalidated invariant, including contract/state-machine tests and failure injection at the cheapest capable layer.
7. **Test integration and real user flows** including failure/interruption/recovery and related scenarios, using native actionability and asserting intended targets/outcomes.
8. **Release** only from an exact frozen SHA through hosted verification, canonical artifact, and live acceptance.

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
