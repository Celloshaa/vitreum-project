# P1-04.4 final report — Zernio REST API v2 for Instagram

Date: 2026-12-10
Branch: `task/p1-04-4-zernio-instagram-v2`
Parent Shrimp task: `8627fb2d-5c80-43aa-b39f-12b0833f0bb3`

## Outcome

P1-04.4 replaces the previous incomplete Zernio .NET SDK path with an internal direct REST v2 integration for the Instagram operating plane while keeping Vitreum's application/domain boundary provider-neutral. Zernio is the current infrastructure adapter, not a product-domain authority. Admin and future consumers use shared Social contracts and do not contain Zernio switch logic.

Runtime scope is deliberately Instagram-only. Provider-wide Zernio capability families outside the curated Instagram subset are documented in `NON_INSTAGRAM_CAPABILITY_CATALOG.md` and remain unimplemented.

## Provider contract authority

Provider authority remains the live OpenAPI at `https://zernio.com/openapi-v2.json` with server `https://api.zernio.com/v2`.

- Task-start reviewed baseline: `2.20261210.33541`, SHA-256 `def4cffe5229c37e5437b5843253e8e78ff88108d085537fffe01a10eb5d81a8`, 1211 operations.
- Pre-CI P1-04.4C review: `2.20261210.132307`, SHA-256 `d473c946e01f2f8af9d7b3f704e7fe928b558baa39d93f2a2fb0692061534dea`, 1213 operations.
- Run 138 then reviewed live `2.20261210.133404`, SHA-256 `abb622d1c2dd7b08b5f4d2801fb1cf84653e593be1445a4c32b4a12b55b606e8`, 1214 operations. Provider revision metadata changed again, while all 129 tracked Instagram `operationId + method + path` tuples remained present and unchanged and all integrity checks were empty.
- `instagram_v2_operation_manifest.json` is pinned to the latest consciously reviewed revision and intentionally contains only the curated Vitreum subset; the full provider specification is not mirrored into the repository.
- `ops/verification/zernio_v2_contract_drift.py` performs a credential-free, read-only live comparison and emits a machine-readable JSON report. API version/hash-only revision drift is recorded as `metadata_drift`; server changes, missing/changed curated operations, duplicate operation IDs or malformed manifest entries are `contract_drift` and fail CI.

## Implemented architecture

### Provider-neutral application boundary

- `Vitreum.Social` owns tenant binding, durable commands/events and Social application semantics.
- Public/shared Instagram application contracts are provider-neutral.
- `Social:Provider` selects the infrastructure adapter and fails closed for unsupported providers.
- Zernio DTOs, operation IDs, rate headers, request/response payloads and provider error shapes remain inside the Zernio adapter/transport.
- Replacing Zernio requires a new adapter plus DI/configuration rather than rewrites of Admin or other consumers.

### Connection and maximum branding

P1-04.4A implemented direct v2 profile/connection/account flows, Instagram Login and Facebook Login, health/capability reads, disconnect, hosted-connect branding settings, OAuth-app administration, invites and branded connect domains.

Current product decision: production customer connection uses the Zernio-owned OAuth app while Vitreum maximizes branding on the hosted/domain layers it controls. A Vitreum-owned Meta OAuth app remains an optional future path only if Meta review/verification is intentionally completed. Facebook Login does not accept a custom Instagram `oauthAppId` in Zernio v2.

### Instagram operating plane

P1-04.4B implemented provider-neutral support for account capabilities/limits, media validation/upload/preparation, publishing lifecycle, external posts, inbox/history/send/read/typing/thread control/edit/delete/reactions/attachments, comments/replies/private reply/moderation, mentions, analytics/report jobs and provider jobs.

The current v2 catalog still exposes no distinct Instagram message-request acceptance operation. Vitreum does not revive v1 or fabricate such an action.

### Reliability and durable processing

- Per-tenant default budget: 60 weighted units/minute with validated overrides.
- Provider-global clamp observes standard/legacy rate headers and `Retry-After`.
- Current single-process coordination is intentional. Before horizontal replicas share one provider budget, coordination must move into shared PostgreSQL; no new broker is required by the current architecture.
- Durable outbound command records provide stable idempotency, immutable intent fingerprints, persisted provider result/request IDs, duplicate suppression, ambiguous-write suppression and explicit reconciliation.
- Opaque provider cursors are bounded but never parsed or synthesized.
- Signed webhook ingress persists raw payloads and dedupes before asynchronous work.
- Exactly 30 curated Instagram event families are normalized through restart-safe PostgreSQL-backed processing with bounded retry/backoff and historical/actionability suppression.

## CI and contract-drift control

The existing `verify.yml` `zernio` scope previously exercised legacy Python/PoC checks only. P1-04.4C extends it so an explicit `scope=zernio` also runs the .NET backend verification path: locked restore, Release build, backend tests, generated Vitreum OpenAPI verification and committed lock checks. It then runs the live Zernio v2 drift check and uploads its JSON result as a CI artifact. Provider revision/version/hash churn is preserved as non-blocking evidence; actual curated contract/server/integrity drift blocks the job. Existing Python Zernio checks remain separate supporting evidence and are not production runtime dependencies.

The live provider call made by the drift gate is read-only OpenAPI retrieval and requires no Zernio credential. No message, comment, post, webhook redelivery or other external write is performed by the drift gate.

## Project Reference §23.6 drift check

- Product meaning changed: **No.** 4C adds verification/governance and refreshes provider evidence only.
- Canonical Project Reference update required: **No.** No L0/L1 product semantics or bounded-context ownership changed.
- OPEN decision silently frozen: **No.** Custom Meta OAuth, optional provider automation exposure and horizontal scaling remain explicitly open/deferred.
- Implementation-specific provider concept leaked into domain: **No.** Zernio remains behind the provider-neutral Social boundary.
- Duplicate source of truth created: **No.** The live OpenAPI is provider authority; the committed manifest is only the reviewed Instagram subset and the final report is an evidence record.
- Decision reconciled with real code/evidence: **Yes.** Current source, manifests, live OpenAPI, hosted CI receipts and Shrimp state were reconciled before closeout.

## Verification history

### P1-04.4A

- Research baseline: `5a42fd68ea281b5eb2b60c8d33b091b81087c3e9`
- v2 transport/connect/branding: `423e59a83e7abd6acc00c9c196c9ef700a626ff7`
- analyzer + refreshed locks: `6437f773b3c89f7640d2e8fda04798eb50ace46f`
- Locked hosted verification: run `48518524422` / #134, backend job `149054865894`, success on exact SHA `6437f773b3c89f7640d2e8fda04798eb50ace46f`.

### P1-04.4B

- Main implementation: `95a5076506299ca03d5b16ec54153f9c86b483e8`
- Security pin for `Microsoft.Bcl.Cryptography 10.0.16`: `9da5cb398bd59c4422ed109a3935a9663a8eb06a`
- Analyzer fixes: `b55e1ce9ece9900c010d83f3eeacac9a468eeb6a`
- Authoritative refreshed locks / final tested implementation SHA: `7964cc985242cd831af9df88d0bddfe86b4d2813`
- Locked hosted verification: run `48553237051` / #137, backend job `149175524385`, success on exact SHA `7964cc985242cd831af9df88d0bddfe86b4d2813`.
- Evidence closeout: `9b0dc1915b3b07201bcaaff4e5142dcff19b2a90`

### P1-04.4C

Candidate `cfdb6196af480512b9ec596408b447e5c91fbc8c` extended `scope=zernio` to the .NET backend and added the live drift artifact. Run `48559925549` / #138 passed product Zernio verification, locked backend restore, Release build, backend tests, Vitreum OpenAPI and committed lock checks. Its first drift-gate execution intentionally failed on metadata-only provider revision drift and uploaded artifact `16412367872` (digest `968fa2357d74bc0c0792f2be00f35620bcf992a76af91afa7c848930108868e9`), proving live `2.20261210.133404` / `abb622...` / 1214 operations with no missing or changed curated operations. That evidence drove the refined rule that provider revision metadata is reported while curated contract drift is blocking. Refinement commit `ecf63d2814f360068e5477ea7f12f7d860077719` was then verified by run `48561369527` / #139: product job `149204323773` and backend job `149204323041` both succeeded on the exact SHA. Locked restore, Release build, backend tests, generated Vitreum OpenAPI, committed lock checks and the live Zernio drift gate all passed. The final drift report was `status=ok`, `blocking=false`, with live and manifest both at `2.20261210.133404`, SHA-256 `abb622d1c2dd7b08b5f4d2801fb1cf84653e593be1445a4c32b4a12b55b606e8`, 1214 live operations and 129 curated operations, with all drift/integrity arrays empty. Artifact `16413510859` has digest `5ac920a37e16d5cafeb3b4d608840e0ea9104cc4362445772abca79614ec298d`.

## Remaining risks and explicit non-goals

- Credentialed live-platform acceptance depends on real provider/customer accounts and remains an operational acceptance concern, not a safe automated CI write test.
- Provider feature availability can vary by account/login/capability; adapter failures remain typed provider evidence rather than being guessed by Vitreum.
- The provider may publish new OpenAPI revisions frequently. Version/hash-only churn is recorded in the drift artifact without failing CI; any server change, missing/changed curated operation tuple, duplicate operation ID or malformed manifest entry blocks the explicit `zernio` gate until reviewed.
- Horizontal backend scaling requires PostgreSQL-backed shared provider-budget coordination before multiple replicas share the same provider workspace budget.
- General non-Instagram Zernio endpoint families remain documentation-only.
- No merge, `dev` mutation or deployment is part of P1-04.4C.
