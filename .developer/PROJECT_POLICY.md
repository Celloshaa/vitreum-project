# Vitreum Repository Policy

This file defines Vitreum workflow and decision authority. Injected GitRules define branch shapes, creation bases, protection and publication. Do not duplicate GitRules here or edit `.git/developer/ruleset.json` manually.

## Authority map

- `VITREUM_PROJECT_REFERENCE.md` is the authority for product intent and product semantics.
- This policy plus the injected GitRules are the authority for repository workflow.
- Shrimp is the single shared authority for task scope, dependencies, status, acceptance criteria and execution progress. Do not create a second task tracker or parallel plan authority.
- `HANDOFF_CURRENT.md` records implementation continuity and exact resumption context; it is not allowed to override current Shrimp state, Git state, hosted CI evidence or live runtime evidence.
- Relevant ADRs and architecture locks govern architecture decisions within their scope.
- Current Git/source, hosted CI/artifact and live runtime evidence govern claims about what is actually implemented, built or deployed.
- Explicit owner decisions override prior project decisions within their scope and must be reflected in the appropriate authority when they materially change it.
- Never expose credential values in chat, ordinary logs, screenshots, client errors or public artifacts.
- Credentials and encrypted credential bundles are server-only inputs at their existing paths or in Developer Vault. Never stage or commit their values; repository visibility is public by owner decision.

## Mandatory onboarding before work

Before meaningful mutation, each coordinator/worker must self-onboard from current source, tests, configuration, Shrimp/task flow, Git and delivery evidence; docs/prompts alone are insufficient. Reconcile product intent, source-of-truth ownership, actual code/data/control flow, dependencies, quality/security/failure paths, OPEN vs DECIDED semantics and acceptance gates. Reuse valid existing implementation/evidence before researching or reimplementing. Record external provider/verification/approval blockers separately from source completion; they do not justify repeated source rework.

Follow `VITREUM_PROJECT_REFERENCE.md` §23 and every completeness lens it names. Docs/prompt-only onboarding or assuming docs match code is prohibited.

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

## Scope boundary

Developer provides generic Git/Workspace isolation, one live owner per branch, GitRules enforcement, credentialed publication and hosted-tool access. Vitreum-specific product meaning, Shrimp task structure, integration choices, review expectations and Development/Production decisions remain repository/owner authority.
