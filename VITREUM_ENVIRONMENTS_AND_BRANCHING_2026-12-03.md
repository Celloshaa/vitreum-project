# Vitreum Environments and Branching Authority

Status: **CURRENT**
Updated: 2026-12-18

## Canonical repository

`Celloshaa/vitreum-project` is the single canonical public source repository by owner decision.

No second active source repository, staging repository, or added recovery/encryption layer is part of the current architecture unless the owner explicitly requests one.

## Permanent branches

### `dev` — Development

- single active routine development branch;
- source for the current Development/Test endpoint `https://vitreum-dev.7x0.ir`;
- routine work is committed directly to `dev` in one persistent canonical checkout/worktree;
- a push to `dev` triggers full hosted verification, canonical artifact build, and automatic Development deployment only after all required gates pass.

### `main` — Production

- permanent Production source branch only; never used for routine development;
- Production public domain is not assigned yet and will use a different domain from the current `7x0.ir` test space;
- receives only Development-accepted work promoted from `dev` through an explicit owner-controlled release;
- Production build/deployment follows accepted `main` with its own environment-specific public-origin configuration.

There is no staging environment.

## Direct-to-dev workflow

- Work directly on `dev` in the persistent canonical checkout; do not create task-specific branches or worktrees by default.
- A short-lived branch is justified only for high-risk changes that require hosted pre-merge verification without auto-deploying; integrate it promptly and delete only that exception branch after verification.
- Preserve all existing feature branches and their worktrees untouched unless the owner explicitly authorizes cleanup. Existing work is continued, preserved, integrated, or deliberately reverted from evidence, never silently ignored or discarded.
- Push only coherent, complete changes to `dev`; a green push auto-deploys Development. Do not push incomplete WIP. Failed hosted verification never deploys and leaves the previous ready release active.
- Branch safeguards block accidental deletion and force-pushing of `dev` and `main` while still permitting normal direct commits to `dev`. Mandatory pull requests are not required for routine `dev` development. Production promotion remains explicitly owner-controlled.

## Delivery flow

```text
work -> dev push -> hosted verify (backend/frontend/product) -> build canonical artifact -> automatic Development deploy -> live acceptance -> owner promotion -> main -> hosted verify/build -> Production
```

GitHub-hosted verification runs automatically on pushes to both `dev` and `main`. Pull requests targeting `main` may also verify the proposed `dev` -> `main` promotion. Executable restore/build/test/typecheck/package work never moves to the deployment server.

Do not deploy unfinished `dev` work to Production. Do not independently implement the same change twice for `dev` and `main`; promotion carries the accepted integrated state forward.

## Existing work

Before unrelated work starts, inspect repository/worktree state. Preserve all existing feature branches and their worktrees, including Coach, Dashboard, Admin, Instagram/API work and any unmerged commits or dirty changes, unless the owner explicitly authorizes cleanup. Unknown work is never silently ignored or discarded.

## Environment isolation

Development and Production must not share writable application state, customer sessions, browser profiles, event stores, webhook state, databases, or environment-specific callback bindings.

The same Zernio provider account/API credential may be reused when necessary, but:

- the current Development/Test public base is `https://vitreum-dev.7x0.ir`;
- `7x0.ir` is test/development infrastructure only and must never be treated as permanent Production product identity;
- Production must supply its own future public base/domain through environment/provider configuration rather than inheriting a `7x0.ir` value;
- webhook names/URLs, OAuth origins/callbacks, homepage/privacy/terms URLs and domain-verification settings differ by environment;
- cross-environment public-base configuration fails startup;
- Development test customer/account state is not Production state.

## Execution authority

Claude Code repository instructions live in `CLAUDE.md`, `.claude/rules/`, `.claude/settings.json`, and `.claude/references/`; `.developer/` belongs to another coding tool and is not edited from Claude Code, while Shrimp MCP is the task/plan interface. GitHub-hosted CI owns executable verification/build/package work. Deployment servers do not run source builds/tests/typechecks/package operations.
