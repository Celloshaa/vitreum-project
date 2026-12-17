# Vitreum Development deployment contract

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
- `runtime/`: packaged Vitreum Browser bridge, projection runtime and product-owned browser runtime source;
- `postgres/root/`: portable PostgreSQL 15 Debian 12 runtime;
- `deployment/`: this target runtime configuration;
- `manifest.json`: exact Git SHA and runtime-contract metadata.

The deployment target does not restore, compile, typecheck, test, build, package, or install repository source.

## External runtime state and secrets

The artifact does not contain plaintext provider/account secrets. Runtime secrets are read from the existing owner-authorized credential sources. Development PostgreSQL data, product sessions, browser profiles, event state, bridge/webhook secrets, and logs live under the Development state root and therefore remain separate from Production state.

Google Sign-In uses one owner-authorized provider credential bundle, not per-release or state-root plaintext copies. The canonical Development source is `/var/lib/developer/repositories/vitreum/private/credentials/google.oauth-web.json`, registered in Developer credential storage as `google.vitreum_oauth_web`; it must remain owner-only (`0600`) and must never enter the repository artifact. Override the path only with `VITREUM_GOOGLE_OAUTH_CREDENTIAL_FILE` when moving the same credential contract to another authorized host. In this Development/Test environment, `run-stack.sh` currently binds `GoogleAuth__PublicOrigin` to `https://vitreum-dev.7x0.ir`, and the Development Google OAuth client authorizes that origin and callback `https://vitreum-dev.7x0.ir/api/auth/google/callback`. These are environment-specific Development values, not permanent product constants. Production must supply its own future domain, public origin, OAuth origin/callback and related public URLs through environment/provider configuration.

## Activation

1. Obtain the exact GitHub artifact produced after full hosted verification.
2. Extract it into a temporary artifact directory.
3. Run:
   `ops/development/activate-release.sh <artifact-dir> <expected-sha>`
4. Start the returned release through Developer `manage_execution`:
   `VITREUM_RELEASE_ROOT=<release-dir> <release-dir>/deployment/run-stack.sh`
5. Require local readiness on the Development origin before changing the Cloudflare Development origin rule.
6. Change only the `vitreum-dev.7x0.ir` origin rule to port 8790.
7. Verify the public mobile product journey. Production and Developer infrastructure ports remain untouched.

The Phase-1 customer UI is mobile-view only. Desktop rendering is not a Phase-1 UX acceptance target.

## Build retention

After local readiness succeeds, `run-stack.sh` removes superseded release directories
and consumed copies under `incoming`, `downloads`, and `artifact-downloads`. It keeps
the current ready release and transfers newer than that readiness boundary. Cleanup
does not touch databases, browser profiles, secrets, logs, or other application state.
There is no timer or separate housekeeping service.

After uploading a successful application build, hosted CI retains the latest
successful canonical artifact for each of `dev` and `main`, plus its contract/lock
outputs. Superseded build outputs are removed; artifacts from ongoing runs and
unrecognized artifact types are preserved. Artifact deletion uses the workflow's
repository-scoped Actions permission, not another credential authority.
