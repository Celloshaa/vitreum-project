# Vitreum Repository Policy

This file defines Vitreum workflow and decision authority. Injected GitRules define branch shapes, creation bases, protection and publication. Do not duplicate GitRules here or edit `.git/developer/ruleset.json` manually.

## Authority map

- `VITREUM_PROJECT_REFERENCE.md` is the authority for product intent and product semantics.
- This policy plus the injected GitRules are the authority for repository workflow.
- Shrimp is the single shared authority for task scope, dependencies, status, acceptance criteria and execution progress. Do not create a second task tracker or parallel plan authority.
- `HANDOFF_CURRENT.md` records continuity/resumption context but never overrides current Shrimp, Git, hosted CI/artifact or live runtime evidence.
- Relevant ADRs/architecture locks govern their scoped architecture decisions.
- Current Git/source, hosted CI/artifact and live runtime evidence govern implementation/build/deployment claims.
- Explicit owner decisions override prior project decisions in scope and must be reflected in the appropriate authority when material.
- Never expose credential values in chat, ordinary logs, screenshots, client errors or public artifacts.
- Credentials and encrypted credential bundles are server-only inputs at their existing paths or in Developer Vault. Never stage or commit their values; repository visibility is public by owner decision.

## Mandatory onboarding before work

Before meaningful mutation, each coordinator/worker must onboard from current source, tests, configuration, Shrimp, Git and delivery evidence, following `VITREUM_PROJECT_REFERENCE.md` §23. Docs/prompts alone are insufficient. Reconcile product intent, source-of-truth ownership, actual code/data/control flow, dependencies, quality/security/failure paths, OPEN vs DECIDED semantics and acceptance gates. Reuse valid existing implementation/evidence. Track external provider/verification/approval blockers separately from source completion; they do not justify repeated source rework.

## Branch roles

- `dev` is the shared Development coordination and integration branch. The current Development/Test endpoint is `https://vitreum-dev.7x0.ir`.
- `main` is accepted Production source. The Production public domain is not assigned yet and will use a different domain when Production is launched.
- The entire `7x0.ir` domain space used by Vitreum is Development/Test infrastructure only. `https://vitreum.7x0.ir` must not be treated as the permanent or canonical Production product origin.
- Public base URLs, OAuth origins/callbacks, homepage/privacy/terms URLs and domain-verification settings are environment/provider configuration. They must not be hard-coded as permanent product values; Production must provide its own domain-specific configuration.
- There is no staging environment. Development and Production keep separate writable runtime state.
- Normal independent implementation work does not happen directly on `dev`; it uses a task branch from `dev`. Direct `dev` changes are limited to explicit integration, repository-governance/coordination work, or an owner-directed exception.
- Production hotfix work is exceptional and requires explicit owner authorization; it uses a hotfix branch from `main`.

## Shrimp and parallel work

- One independently executable workstream is one Shrimp task. A parent/epic that only coordinates child work normally has no source branch.
- The model coordinating on `dev` may decompose work into Shrimp tasks, define dependencies and acceptance criteria, and create the task branches/Workspaces handed to worker models.
- Only tasks that are independent in dependencies and source/contract ownership may run in parallel. If tasks overlap or one needs another's result, encode the dependency in Shrimp and serialize them instead of relying on informal coordination.
- A source-changing worker task uses exactly one assigned branch/Workspace. For allowed `task/` and `hotfix/` branches, include the Shrimp identity in the branch name: use the normalized human task key when available, otherwise the first eight lowercase hex characters of the Shrimp UUID, followed by a short stable slug.
- A worker operates only in its assigned Workspace, commits and publishes only its own branch, and does not switch to or mutate `dev`, `main` or another worker branch.
- A worker does not self-integrate or deploy a shared environment. Its completion output is reviewed source, exact HEAD SHA, verification evidence, blockers/risks and updated Shrimp state ready for integration.
- If a worker discovers a blocker, dependency or conflicting task boundary, update Shrimp and stop speculative cross-task work rather than silently expanding scope.

## Integration and promotion

- Development integration is a separate explicit Turn on `dev` and accepts ready worker branches one at a time.
- Before integration, close/stop the source worker Turn, record the worker HEAD SHA, review that exact SHA, and recheck it immediately before merge. If it moved, review again.
- Integrate against current accepted `dev` explicitly. Do not silently rebase worker history, force refs, guess conflict resolutions or combine unrelated tasks during integration.
- After integration, update Shrimp with the actual result/evidence. Shared Development verification/build/deployment belongs to the explicit integration/delivery flow, not to the worker branch itself.
- Production promotion is a separate explicit Turn on `main` and promotes accepted Development source; Production is never a separate reimplementation of the same change.
- For an authorized hotfix: create the hotfix from `main`, review/integrate it into `main`, then synchronize the same accepted fix back into `dev`. Do not let main/dev drift silently around a hotfix.

## Git and GitHub responsibility

- Source work uses Git in the assigned Developer Workspace. Developer manages Git authentication and same-branch publication; models do not need `gh`, raw GitHub tokens or manual GitHub API source writes.
- GitRules are authoritative for branch validity, allowed creation bases, protected branches and same-branch/fast-forward publication. If Developer rejects a branch or publication, fix the repository/task workflow rather than bypassing the rule.
- GitHub MCP is for hosted delivery and collaboration: Actions/workflows/runs/jobs/logs/artifacts/releases, PR/issue collaboration and repository inspection. It is not a second source-mutation path.
- Developer's pre-push hook is a client safety guard and `--no-verify` is not a supported workflow.
- Never silently discard, reset, stash, clean, overwrite or ignore inherited dirty/unpublished work. Preserve unrelated changes and stage/commit only the intended scope.
- Delete a completed work branch only after its changes are safely integrated/preserved and no live work depends on it.
- Turn finalization records semantic results; it does not imply commit, push, merge, branch selection, publication or deployment.

## Verification and delivery

- Executable restore/build/typecheck/test/package/release verification runs in GitHub-hosted CI when the repository provides that path. Developer/target servers do not rebuild or retest repository source.
- During implementation, use only the smallest hosted gate that provides new evidence. For a final delivery candidate, freeze the exact SHA, run the required full hosted verification, build the canonical artifact once, deploy/promote that same artifact, and perform live acceptance.
- A branch name or successful merge is not proof of deployment. Claim Development or Production only from environment-correct hosted artifact evidence, canonical activation/update evidence and live acceptance.
- Always inspect the current workflow before assuming a branch automatically builds or deploys; this policy defines the intended operating model, not fictional CI behavior.

## Native capabilities and standard interfaces first

- Treat authoritative external status as a contract exposed by the owning subsystem or standard protocol, not as an inference from incidental UI structure. For browser and projection work, the source of truth is the Vitreum Browser runtime, the FloeBrowser projection API/events, and Chrome DevTools Protocol lifecycle/network events.
- Before implementing or keeping a local workaround, inspect the installed dependency/protocol surface for an official API, event or status. Use it directly. Do not add app-side polling intervals, close/settle delays, readiness deadlines, DOM heuristics or "settle" timers to approximate a state the source already reports.
- Loading and readiness must be derived from native lifecycle signals (for example process/browser state and native projection state/status including usable paint readiness), not from elapsed time or guesses about when rendering "should" be complete. A generic loading indicator may cover launch, initialization, navigation and teardown while those native signals are not terminal; it must not invent success at a timeout.
- Error display must be confirmed against the authoritative backend when transport/session signals could reflect an expected lifecycle transition. A transport disconnect or socket close is not by itself proof of a product failure.
- Timeouts are acceptable only as explicit transport, resource-safety or protocol-mandated bounds (for example HTTP client transport bounds, socket authorization intervals, OAuth state TTLs), with a documented basis. They must never encode product readiness, completion or dismissal behavior. Do not hard-code session lease expiry where possession and explicit lifecycle events are the contract.
- If no official capability exists, state the gap with evidence (installed version, inspected API surface, observed behavior), keep the fallback minimal and isolated, pin/verify the dependency version, and report the limitation. Site-specific automation against a third-party UI (Instagram DOM selectors, internal endpoints) is inherently unofficial and must be isolated, fail-closed and documented as such. Never present a fallback as native behavior.

## Product-wide policy: no dead-end states and recoverable user flows

This policy applies to every user-facing flow in Vitreum, including frontend, backend, authentication, browser lifecycle and critical journeys.

- Design every meaningful state around a recoverable path forward. Failures, interruptions, timeouts, unexpected errors and unavailable dependencies must never leave a user trapped without an actionable recovery, retry, cancellation, navigation or escalation path.
- Apply Nielsen Norman Group usability heuristics (visibility of system status, user control and freedom, recognition/diagnosis/recovery from errors) and WCAG 2.2. Users must always understand what is happening and what to do next without technical knowledge.
- Maintain explicit state management, graceful error handling, safe retry and fault-recovery strategies. A failed operation must never become an unexplained or unrecoverable experience.
- Keep technical implementation details, stack traces, correlation IDs, internal job names and raw diagnostics out of user-facing UI. Preserve them in structured server logs instead.
- Validate recovery paths through end-to-end checks, including failure and interruption scenarios, before claiming a flow complete.

## Scope boundary

Developer owns Workspace/Git isolation, one live branch owner, GitRules, credentialed publication and hosted-tool access. Vitreum product meaning, Shrimp structure, integration/review and Development/Production decisions remain repository/owner authority.
