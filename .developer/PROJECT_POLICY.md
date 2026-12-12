# Vitreum Repository Policy

This file is the current repository-owned Git and delivery authority. Developer loads it whenever this repository is opened.

## Repository

- `Celloshaa/vitreum` is the single canonical Vitreum repository.
- The repository is private.
- Source, project documentation, repository workflow authority, and recoverable Vitreum-owned credentials live in this repository.
- Recoverable credential files live under `private/credentials/`.
- Developer Vault and GitHub Secrets may contain runtime/workflow copies of those credentials, but the private repository is the recoverable source of record.
- Credential values are not printed to chat, normal logs, screenshots, client-visible errors, or public artifacts.
- Session cookies, browser profiles, databases, and transient runtime state are runtime data and are not repository credential files.

## Permanent branches

### `dev` — Development

- `dev` is the permanent Development integration branch.
- Development deploys from `dev` to `https://vitreum-dev.7x0.ir`.
- Normal feature, fix, migration, and integration work enters `dev` first.
- The Development environment is used to qualify the integrated `dev` state.

### `main` — Production

- `main` is the permanent Production source branch.
- Production deploys from `main` to `https://vitreum.7x0.ir`.
- Only work already accepted in Development is promoted from `dev` to `main`.
- Production build and deployment use the accepted `main` state.

There is no staging environment.

## Working flow

The normal delivery flow is:

```text
work -> dev -> hosted verification/build -> Development
     -> acceptance -> main -> hosted verification/build -> Production
```

- A model starts by inspecting the current branch, Git status, relevant task authority, and current handoff.
- Existing work is always classified and dispositioned before unrelated work begins.
- Existing work is continued, committed/preserved, integrated, or deliberately reverted when evidence shows it is obsolete.
- Unknown work is never silently ignored, overwritten, or indefinitely stashed.
- Normal product work is committed directly to `dev`; no temporary branch or extra worktree is part of the normal Vitreum workflow.
- After Development acceptance, the accepted `dev` state is promoted directly to `main`; Production is not a separate reimplementation.

## Git and GitHub

- The active model owns Git decisions under this policy.
- Developer provides local Git operations, Developer GitHub MCP, and Developer Runner `gh`.
- Developer GitHub MCP is the primary GitHub interface.
- Developer Runner `gh` is used when the MCP does not expose the required GitHub operation.
- `github.owner` in Developer Vault is the GitHub credential authority used by these Developer paths.
- Git publication is explicit. Turn finalization does not imply commit, push, merge, branch selection, or publication.
- Repository access by third-party GitHub Apps requires explicit owner approval.
- `dev` and `main` are persistent branches and are not force-pushed or deleted during normal work.

## Verification and deployment

- Executable restore/build/typecheck/test/package/release work runs on GitHub-hosted CI.
- Deployment servers do not run source builds, tests, typechecks, or package operations.
- A candidate is deployed to Development only after the required hosted verification/build for that candidate succeeds.
- A Production candidate is built and deployed only after Development acceptance and promotion to `main`.

## Environment separation

Development and Production use the same source architecture and separate runtime state.

- Development public base: `https://vitreum-dev.7x0.ir`
- Production public base: `https://vitreum.7x0.ir`
- Development and Production do not share writable databases, customer sessions, browser profiles, event state, webhook state, or other writable application state.
- The same Zernio provider account/API credential may be used by both environments.
- Zernio callback URLs, webhook identity, account bindings, product sessions, event state, and browser state remain environment-specific.
- A Development process configured with the Production public base, or a Production process configured with the Development public base, is a startup configuration error.
