# Vitreum Development deployment contract

For isolated working-tree iteration without deploying or touching this environment, see [LOCAL-LOOP.md](LOCAL-LOOP.md). That loop supplies development observations, not canonical verification or deployment evidence.

This directory defines the target-side activation contract for the isolated Development environment.

## Environment

- current public Development/Test hostname: `https://vitreum-dev.7x0.ir`
- hosted Instagram connect domain: `connect.vitreum-dev.7x0.ir` (`ZERNIO_CONNECT_DOMAIN`; must exist in Zernio as an active, ownership-verified, connect-enabled custom domain with its DNS CNAME/TXT records)
- `7x0.ir` is test/development infrastructure only; it is not the Production product domain. Production will use a different domain supplied through environment/provider configuration.
- source branch: `dev`
- Development state root: `/var/lib/developer/runtime/vitreum-development`
- public origin port: `8790`
- backend loopback port: `5055`
- browser bridge loopback port: `1811`
- authenticated upstream adapter loopback port: `1807`
- PostgreSQL loopback port: `55432`

Production remains a separate environment and is not activated by this contract.

## Artifact contract

The GitHub-hosted canonical artifact contains:

- `backend/`: self-contained Linux x64 Vitreum.Host publish;
- `frontend/`: exact static React build;
- `runtime/`: packaged Vitreum Browser projection runtime and Node runtime (the browser bridge is the `Vitreum.Host --browser-bridge` mode of `backend/Vitreum.Host`);
- `postgres/root/`: portable PostgreSQL 15 Debian 12 runtime;
- `deployment/`: this target runtime configuration;
- `manifest.json`: exact Git SHA and runtime-contract metadata.

`verify-release-artifact.py` is the shared artifact verification contract for CI
and deployment: it validates the archive basename for the expected SHA, the
single-line bare-filename SHA-256 checksum, safe archive member paths, the
required root entries, and the root `manifest.json` exact Git SHA and
environment target. The `build` job runs
it before uploading the canonical artifact, and `deploy-development` runs it
again on the downloaded artifact before SSH deployment; target-side
`deploy-release.sh` retains its independent extraction-safety checks.

The deployment target does not restore, compile, typecheck, test, build, package, or install repository source.

## External runtime state and secrets

The artifact does not contain plaintext provider/account secrets. Runtime secrets are read from the existing owner-authorized credential sources. Development PostgreSQL data, product sessions, browser profiles, event state, bridge/webhook secrets, and logs live under the Development state root and therefore remain separate from Production state.

Google Sign-In uses one owner-authorized provider credential bundle, not per-release or state-root plaintext copies. The canonical Development source is `/var/lib/developer/repositories/vitreum/private/credentials/google.oauth-web.json`, registered in Developer credential storage as `google.vitreum_oauth_web`; it must remain owner-only (`0600`) and must never enter the repository artifact. Override the path only with `VITREUM_GOOGLE_OAUTH_CREDENTIAL_FILE` when moving the same credential contract to another authorized host. In this Development/Test environment, `run-stack.sh` currently binds `GoogleAuth__PublicOrigin` to `https://vitreum-dev.7x0.ir`, and the Development Google OAuth client authorizes that origin and callback `https://vitreum-dev.7x0.ir/api/auth/google/callback`. These are environment-specific Development values, not permanent product constants. Production must supply its own future domain, public origin, OAuth origin/callback and related public URLs through environment/provider configuration.

## Activation, readiness, and rollback

1. Obtain the exact GitHub artifact produced after full hosted verification.
2. Verify its SHA-256 checksum and exact Git SHA manifest.
3. Activate through:
   `ops/development/deploy-release.sh <archive|-> <expected-sha> <archive-sha256>`
   or for a pre-extracted artifact:
   `ops/development/activate-release.sh <artifact-dir> <expected-sha>`
4. `activate-release.sh` validates the artifact manifest, stages into the same
   filesystem, moves the complete release directory into `releases/<sha>` atomically,
   points `previous` at the prior release, and atomically replaces the `current`
   symlink. Re-activating the same SHA is idempotent and does not discard `previous`.
5. `deploy-release.sh` holds `deploy.lock`, verifies checksum/archive safety/manifest,
   signals the single `run-stack.sh` service process, waits for a new service process
   and matching `ready.json` plus `/health/ready` and `/` on the Development origin,
   and invokes `rollback-release.sh` plus readiness verification if the new release
   fails. `rollback-release.sh` atomically swaps `current` and `previous` for explicit
   operator rollback.
6. `run-stack.sh` rejects startup below `VITREUM_MIN_FREE_DISK_MB` (default 1024 MiB),
   writes `ready.json` atomically, and excludes duplicate stacks with `runtime.lock`.
7. Require local readiness on the Development origin before changing the Cloudflare
   Development origin rule. Change only the `vitreum-dev.7x0.ir` origin rule to port
   8790 when bootstrapping.
8. Verify the public mobile product journey. Production and Developer infrastructure
   ports remain untouched.

The Phase-1 customer UI is mobile-view only. Desktop rendering is not a Phase-1 UX acceptance target.

## Automated Development deployment

Routine development is direct-to-dev in the persistent canonical `dev` checkout. A
push to `dev` triggers full hosted verification, canonical artifact creation, and
automatic Development deployment only when all required gates pass. Existing feature
branches and their worktrees are preserved untouched; short-lived branches are used
only when a high-risk change needs hosted pre-merge verification without deployment.

The `build` job in `.github/workflows/verify.yml` produces the canonical artifact for
`dev` as well as `main`. The `deploy-development` job runs only after a successful
build for `dev` (or a manual `dev` full dispatch with build artifacts) inside the
protected `development` environment. It runs on GitHub-hosted runners only (never
self-hosted runners or pull requests), downloads the exact `vitreum-<sha>` artifact
from the same workflow run, verifies the GitHub artifact checksum and embedded
manifest SHA, and sends the archive over SSH with only
`deploy <sha> <sha256>` as the remote command. The target's restricted
`ssh-deploy-command.sh` validates that exact command shape and starts
`deploy-release.sh`, which verifies checksum/manifest, activates atomically, restarts
the single service, waits for matching `ready.json` and health, and rolls back on
failure. Concurrency is serialized per Development environment; a new deployment
waits rather than cancelling an active activation. Target credentials live only in
the protected `development` environment and target-side secret storage; they are
never printed, written to the repository, or exposed to untrusted pull requests.

Required protected environment variables: `VITREUM_DEPLOY_HOST`,
`VITREUM_DEPLOY_USER`, `VITREUM_DEPLOY_KNOWN_HOSTS`, and optional
`VITREUM_DEPLOY_PORT`. The only required protected environment secret is
`VITREUM_DEPLOY_SSH_KEY`; non-sensitive target host details remain configuration,
not secrets. Host provisioning must install the `ops/development`
deployment scripts under the Development state root `deployment/` directory, authorize
the dedicated key only through `authorized_keys` with
`command="/var/lib/developer/runtime/vitreum-development/deployment/ssh-deploy-command.sh",restrict`,
and restrict the `development` environment deployment branch policy to `dev`. The
target account must have a valid login shell (for example `/bin/bash`) so OpenSSH
can execute the forced command; its password remains locked and only the restricted
key is authorized. The workflow fails closed with a clear error when required
configuration, secret, or target authorization is absent.

## Build retention and disk bounds

After local readiness succeeds, `run-stack.sh` runs `prune-builds.py` against the
ready.json boundary and keeps both the current ready release and the `previous`
rollback release. It removes older recognized release/staging directories, raw
SHA transfers, `artifact-<sha>`/`extracted-<sha>`/`vitreum-<sha>.tar.gz` transfers,
Codex temporary directories, short-SHA `artifact-downloads`, and old diagnostic
artifacts. Transfers newer than readiness are left alone because they may belong to
the next deployment; symlinks are never followed or removed. Cleanup does not touch
databases, browser profiles, secrets, logs, `qa`, `acceptance`, `backups`, or other
application state. There is no timer or separate housekeeping service.

Artifact extraction and activation use bounded temporary directories under
`incoming` with cleanup traps, so interrupted transfers do not accumulate. A
bounded free-disk gate (`VITREUM_MIN_FREE_DISK_MB`, 1024 MiB default for runtime;
`VITREUM_DEPLOY_MIN_FREE_DISK_MB`, 2048 MiB default for deployment) fails closed
instead of letting the host fill.

After uploading a successful application build, hosted CI retains the latest
successful canonical artifact for each of `dev` and `main`, plus its contract/lock
outputs. Superseded build outputs are removed; artifacts from ongoing runs and
unrecognized artifact types are preserved. Artifact deletion uses the workflow's
repository-scoped Actions permission, not another credential authority.
