# Vitreum Owner Security & Visibility Register

Status: **CURRENT / owner-visible security and data-policy register**  
Effective: 2026-12-03
Updated: 2026-12-04

Purpose: make every security, encryption, redaction, access, retention, recovery and owner-visibility decision explicit. This file does not replace `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`; it records the owner-facing policy consequences of those decisions.

## 1. Decision authority

The owner decides product security/data policy. Engineering models may identify risk, explain trade-offs and recommend changes, but may not silently reduce owner visibility/control or introduce a new encryption/redaction/access/retention policy.

A new policy in these categories requires explicit owner approval before adoption:

- encryption-at-rest or envelope-encryption policy;
- secret/credential storage authority;
- data or log redaction beyond the fixed credential exclusions below;
- operator/owner access restrictions;
- retention/deletion periods;
- backup/recovery policy;
- exportability/portability restrictions;
- security-driven product behavior that changes what the owner can inspect or control.

Routine implementation of an already approved policy does not require repeated approval.

## 2. Fixed credential non-disclosure invariant

Credential values are never written to chat output, normal application logs, screenshots, fixtures, client-visible error details or public artifacts.

The owner-approved exception is the private canonical repository itself: recoverable **static product/provider credentials** may exist only as dedicated files under `private/credentials/`. That directory is the repository source of record for those credentials once P1-02.02 is complete. Developer Vault and GitHub Secrets, when actually required by a runtime/workflow, are operational mirrors rather than a second recovery authority.

The following remain excluded from Git even though the repository is private:

- OTP/verification codes;
- browser cookies, localStorage/IndexedDB and other session material;
- transient provider OAuth access/refresh tokens;
- browser-profile contents;
- private encryption/signing keys that are runtime-specific rather than provider credentials;
- machine/runtime-only derived secrets.

Markdown documents record credential identity, ownership and lifecycle, never the credential value itself.

## 3. Current known credential authorities

The approved recoverable credential set is intentionally small. When P1-02.02 closes, the private canonical repository is the source of record for these files:

- `private/credentials/cloudflare.owner`
- `private/credentials/instagram.vitreum_1`
- `private/credentials/instagram.vitreum_2`
- `private/credentials/instagram.vitreum_customer`
- `private/credentials/flame_trial_premium.json`
- `private/credentials/zernio.api_key`

Developer Vault/runtime copies remain the normal live operational access path. They may be refreshed from the repository source when needed.

P1-02.02 completed 2026-12-04: Cloudflare, three Instagram QA records, Flame trial route, and newly created valid Zernio API key were committed directly to `private/credentials/` on both `dev` and `main`. The authenticated Zernio API accepted the new key (HTTP 200). Developer credential registry now references the canonical repo key file. GitHub-App/Codex/CodeRabbit settings were left to the owner; none were changed or used as a completion blocker.

Explicit exclusions:

- `github.owner` is the GitHub bootstrap credential and is not stored inside the repository it unlocks;
- `instagram.test_bundle.key` is a legacy decrypt key, not a recoverable provider credential;
- browser/profile/session state is runtime data, not a repository credential;
- TLS origin private keys are deployment/runtime material, not part of the provider credential set;
- `workers_ai.backup` is not part of the current product dependency set.

## 4. Browser-session data

Instagram cookies, localStorage, IndexedDB and browser-session material are owned by the customer's durable browser profile.

Current approved policy:

- Vitreum does not copy raw browser cookies/session tokens into product logs or ordinary PostgreSQL rows;
- the profile lifecycle and profile identity are product-visible;
- one durable profile exists per customer;
- browser/profile state is runtime data, not source code and not part of `private/credentials/`;
- no encrypted GitHub recovery snapshot is part of the current design; cross-host profile portability must be proven later through the browser/profile lifecycle itself;
- cross-host profile restore remains a required acceptance gate and is not yet proven end-to-end on a replacement host.

Any future export restriction, retention limit or new backup/encryption storage policy requires owner review and approval.

## 5. Error diagnostics and owner visibility

### Backend/API errors

ABP is the single request/application exception pipeline.

Client/API responses expose:

- safe error code/message;
- HTTP status;
- `X-Correlation-Id`.

Server stack traces and raw infrastructure exception details are not returned to ordinary browser clients. They remain available in owner-authorized server logs/audit/traces correlated by the same identifier.

This is an exposure boundary, not owner concealment.

### Frontend errors

API/transport failures are normalized in the single frontend API error path.

React render failures are caught by the single top-level Error Boundary. Production remote reporting of client-render failures must not be added until the reporting destination, retained fields, redaction policy, access policy and retention period are documented here and owner-approved.

Network failures that prevent reaching the backend cannot receive a server trace ID; they must use a client-visible local error reference if/when that behavior has a current consumer.

## 6. Current telemetry policy

Current approved telemetry scope is intentionally minimal:

- backend request/HTTP-client tracing through OpenTelemetry;
- ABP correlation IDs;
- ABP audit/error infrastructure where enabled by the active module set;
- hosted CI logs for build/test/type/lint failures.

Forbidden from telemetry:

- credential values listed in Section 2;
- arbitrary request/response bodies by default;
- browser cookies/session storage;
- generic metadata bags with no current operational consumer.

Adding a telemetry vendor, browser telemetry SDK, production log collector or additional retained fields requires a concrete consumer and owner approval of the visibility/retention implications.

## 7. Current recovery/security-control policy

The current baseline is deliberately simple:

- one private canonical repository, `Celloshaa/vitreum`;
- `private/credentials/` is the recoverable source of record for the approved static product/provider credential set;
- Developer Vault and GitHub Secrets are runtime/workflow mirrors only when actually needed;
- no added encryption layer, recovery repository, secret-store framework, retention controller or parallel credential authority is introduced without an explicit owner decision;
- transient OAuth/session/browser state and runtime-specific private keys remain outside Git.

The following remain **not yet decided** and must not be silently selected by a coding model:

- production PostgreSQL encryption-at-rest policy beyond the hosting/platform baseline;
- backup/recovery cadence for runtime data such as databases and browser profiles;
- application/audit/error-log retention period;
- long-term telemetry backend/vendor;
- owner-facing log/trace UI versus infrastructure-native access;
- hosting-provider/provisioning authority needed for zero-touch creation of a replacement server.

When any becomes necessary, present the owner with the concrete need and alternatives before implementation.

## 8. Change record

- **2026-12-03:** Owner explicitly required centralized traceable errors and full visibility into security/encryption/redaction/access decisions. This register was created to make that requirement durable and auditable.

- **2026-12-03:** Owner approved GitHub as Vitreum's disaster-recovery authority: public source stays free of credentials/runtime state; `Celloshaa/vitreum-recovery` privately stores encrypted recovery releases; `RECOVERY_MASTER_PASSPHRASE` is held as GitHub Actions secret in both repositories; Developer Vault remains the live-server access copy. Recurring retention and replacement-server provisioning remain separate pending decisions.
- **2026-12-04 (superseded later the same day):** Owner requires `Celloshaa/vitreum` to remain the single private active canonical repository. The temporary recovery/quarantine repositories created during the public-source transition must be consolidated and retired only after their unique accepted recovery material is copied and verified under the private canonical repository. Non-disclosure rules remain unchanged: secret/browser/runtime state never belongs in Git history, even in the private repository.
- **2026-12-04 (current):** Owner explicitly rejected added encryption/recovery/control layers without a new explicit request. The active baseline is one private canonical repository with permanent `dev`/`main`; approved static provider credentials use `private/credentials/` as the recoverable source of record, with Developer Vault/GitHub Secrets only as operational mirrors. Transient session/OAuth/browser state remains outside Git.

- **2026-12-04 (execution receipt):** With explicit owner direction, the six approved static credential files were persisted on both permanent private branches without new encryption or recovery infrastructure. Zernio key issuance and validation used Developer Browser and a read-only API check; credentials were not printed.
