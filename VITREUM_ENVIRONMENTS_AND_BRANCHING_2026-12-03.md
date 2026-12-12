# Vitreum Environments and Branching Authority

Status: **CURRENT**
Updated: 2026-12-04

## Canonical repository

`Celloshaa/vitreum` is the single private canonical source repository.

No second active source repository, staging repository, or added recovery/encryption layer is part of the current architecture unless the owner explicitly requests one.

## Permanent branches

### `dev` — Development

- permanent Development integration branch;
- source for `https://vitreum-dev.7x0.ir`;
- normal feature/fix work integrates here first;
- Development qualification happens from this branch/artifact.

### `main` — Production

- permanent Production source branch;
- source for `https://vitreum.7x0.ir`;
- receives only Development-accepted work promoted from `dev`;
- Production build/deployment follows accepted `main`.

There is no staging environment.

Normal Vitreum work is committed directly to `dev`; no temporary branch or extra worktree workflow is part of ordinary delivery. A future exception requires an explicit task/policy reason and is not a parallel integration line.

## Delivery flow

```text
work -> dev -> hosted verify/build -> Development -> acceptance -> main -> hosted verify/build -> Production
```

GitHub-hosted verification runs automatically on pushes to both `dev` and `main`. Pull requests targeting `main` may also verify the proposed `dev` -> `main` promotion. Executable restore/build/test/typecheck/package work never moves to the deployment server.

Do not deploy unfinished `dev` work to Production. Do not independently implement the same change twice for `dev` and `main`; promotion carries the accepted integrated state forward.

## Existing work

Before unrelated work starts, inspect repository/worktree state. Existing changes must be continued, preserved, integrated, or deliberately reverted from evidence. Unknown work is never silently ignored or discarded.

## Environment isolation

Development and Production must not share writable application state, customer sessions, browser profiles, event stores, webhook state, databases, or environment-specific callback bindings.

The same Zernio provider account/API credential may be reused when necessary, but:

- Development public base is exactly `https://vitreum-dev.7x0.ir`;
- Production public base is exactly `https://vitreum.7x0.ir`;
- webhook names/URLs differ by environment;
- cross-environment public-base configuration fails startup;
- Development test customer/account state is not Production state.

## Execution authority

`.developer/PROJECT_POLICY.md` is the current Git/workflow authority loaded by Developer on repository open. GitHub-hosted CI owns executable verification/build/package work. Deployment servers do not run source builds/tests/typechecks/package operations.
