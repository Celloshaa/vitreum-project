# P1-04.4 Instagram v2 onboarding and gap report

Date: 2026-12-10
Branch: `task/p1-04-4-zernio-instagram-v2`
Shrimp: `8627fb2d-5c80-43aa-b39f-12b0833f0bb3`

## Contract authority and P1-04.4C drift refresh

- Live OpenAPI: `https://zernio.com/openapi-v2.json`
- OpenAPI title: `Zernio API v2`
- Server: `https://api.zernio.com/v2`
- Task-start audited baseline: API `2.20261210.33541`, SHA-256 `def4cffe5229c37e5437b5843253e8e78ff88108d085537fffe01a10eb5d81a8`, 1211 operations.
- Pre-CI P1-04.4C refresh: API `2.20261210.132307`, SHA-256 `d473c946e01f2f8af9d7b3f704e7fe928b558baa39d93f2a2fb0692061534dea`, 1213 operations.
- Run 138 then observed API `2.20261210.133404`, SHA-256 `abb622d1c2dd7b08b5f4d2801fb1cf84653e593be1445a4c32b4a12b55b606e8`, 1214 operations, while **all 129 curated Instagram operations remained present with unchanged `operationId + method + path`** and no duplicate/malformed contract evidence. The curated manifest was consciously repinned to this reviewed revision.
- Provider revision/version/hash churn is now reported as evidence without blocking CI by itself. The guard fails on actual curated contract/server/integrity drift. The live spec remains provider authority; `instagram_v2_operation_manifest.json` is only Vitreum's reviewed Instagram subset and does not mirror all provider operations.

Official v2 guidance says new integrations use `/v2`; v1 receives no new features after 2026-12-07. v2 uses the same Bearer API key, opaque cursor pagination, typed errors, required idempotency on marked writes, and jobs for long-running work. The `Zernio` .NET NuGet `0.0.1597` reviewed at task start was incomplete for this contract and was removed from the active Vitreum Social runtime in 4A.

## Personal current-code onboarding checkpoint

### Product/business outcome

Vitreum needs a stable Instagram operating plane for Admin: connect one tenant-owned Instagram Business/Creator account through Zernio, receive and act on DMs/comments/events, publish and inspect Instagram media, read analytics, and recover provider failures without letting Zernio own Vitreum's tenant/business state or product logic.

### Current bounded-context ownership

- `Vitreum.Social` owns the tenant/provider binding and Social provider boundary.
- Zernio owns provider authorization/token lifecycle and execution against Meta.
- Vitreum owns tenant identity, stable Instagram binding, durable inbound events, durable command identity/idempotency, product decisions and customer-visible behavior.
- PostgreSQL/EF Core is the current durable Social state; no extra broker/database is introduced by this task.

### Current source/data/control flow

1. `InstagramConnectionService` owns tenant/account binding and calls the provider-neutral Instagram connection port; provider choice is isolated in `VitreumSocialModule` through `Social:Provider` and currently resolves to Zernio.
2. `ZernioV2Client` is the single direct REST v2 transport. Zernio DTOs, operation IDs, rate headers and provider errors stay behind infrastructure adapters; no Zernio SDK/CLI/MCP is a production dependency.
3. `IInstagramOperatingPlane` is the shared consumer-facing Social application surface for account capabilities/limits, media, publishing, external posts, inbox, comments, mentions, metrics and jobs. Admin is one consumer of this provider-neutral surface rather than the owner of provider wiring.
4. Side-effecting operations reserve a durable `SocialOutboundCommand` in PostgreSQL before provider I/O. Stable idempotency keys, immutable intent fingerprints, persisted results/request IDs, duplicate suppression, ambiguous-state suppression and explicit reconciliation prevent blind replay.
5. `ZernioWebhookIngress` verifies the signed raw request, resolves the tenant from the canonical connected account, persists raw JSON + SHA-256 and dedupes provider/event identity. `SocialInboundWorker` normalizes the 30 curated Instagram event families asynchronously with PostgreSQL row locking, restart safety, bounded retry/backoff and historical/actionability suppression.
6. The current Development topology runs one `Vitreum.Host` process. Tenant/provider rate coordination is therefore process-wide today; PostgreSQL-backed shared coordination is a documented prerequisite before horizontal replicas share the same provider budget.

### Verification surface

`.github/workflows/verify.yml` runs locked .NET restore/build/test with PostgreSQL and generated OpenAPI verification. P1-04.4C extends explicit `scope=zernio` so it also runs the .NET backend path, then compares the current live Zernio OpenAPI with the reviewed curated manifest and uploads a machine-readable drift report. Provider revision/version/hash changes are recorded as non-blocking metadata drift; server changes, missing/changed curated operation tuples, duplicate operation IDs or malformed manifest entries block CI. Existing Python/PoC Zernio checks remain in the product verification job; the new guard does not make those legacy paths production dependencies.

## Current Vitreum -> current Zernio v2 -> final status

| Area | Final Vitreum status | Current Zernio v2 capability / remaining gap |
|---|---|---|
| Connection + branding | **Implemented in 4A** through direct REST v2: hosted connect settings, Instagram/Facebook login modes, reconnect, account binding/health/capabilities, OAuth-app administration, invites and branded connect domains. | Live-customer production default remains the Zernio-owned OAuth app. A Vitreum Meta app is technically supported for direct Instagram Login but intentionally deferred until Meta review/verification is pursued. |
| Account limits/capabilities | **Implemented in 4B** behind provider-neutral Social contracts. | Provider capability/eligibility remains authoritative at runtime; unsupported features fail as provider errors rather than being guessed. |
| Media + publishing | **Implemented in 4B** for validation/upload/preparation and feed/carousel/story/reel publishing lifecycle, update/delete/retry/platform deletion. | Provider payloads and platform-specific fields remain internal to the Zernio adapter. |
| External posts | **Implemented in 4B** as bounded read/sync operations. | No provider polling loop or provider-owned product truth. |
| Inbox/history/actions | **Implemented in 4B** for conversation list/search/get/status, bounded message history, send/read/typing/thread control, edit/delete, reactions and attachments. Historical/bootstrap rows are explicitly non-actionable. | Message edit remains capability/platform dependent. |
| Message requests | **Explicit provider gap.** No distinct message-request acceptance operation appears in live `2.20261210.132307`; conversation list/send and comment private reply are separate primitives. | Do not silently revive v1 or fabricate an acceptance action. |
| Comments/private reply/moderation | **Implemented in 4B** for list/create/reply/private reply/update/delete and supported like/moderation actions. | Meta/provider windows and capability restrictions remain provider-enforced. |
| Mentions | **Implemented in 4B** for bounded list/sync/reply. | Capability dependent. |
| Analytics + jobs | **Implemented in 4B** for catalog/account/post/inbox/insight reads, report creation and provider jobs. | Provider rate semantics and source freshness remain external evidence, not Vitreum business truth. |
| Provider automations | **Deliberately not a Vitreum product workflow surface.** | General Zernio automation/workflow families are catalogued but remain outside runtime product logic; only narrow provider primitives may be added later under an explicit product decision. |
| Webhook ingestion/normalization | **Implemented in 4B** for the exact 30-event Instagram manifest with signed raw persistence, dedupe, async normalization, restart safety and historical suppression. | Other Zernio event families are outside this bounded context. |
| Observability/rate/idempotency/pagination | **Implemented in 4B** with safe provider correlation, 60 weighted-units/minute default tenant budget + overrides, provider-global dynamic clamp, `Retry-After`, durable command identity, ambiguous-write suppression and opaque bounded cursors. | Numeric provider in-flight caps were not invented; horizontal scale requires shared PostgreSQL budget coordination first. |
| Non-Instagram Zernio families | **Not implemented. Documentation only.** | `NON_INSTAGRAM_CAPABILITY_CATALOG.md` records provider-wide capabilities for future planning without wiring them into production runtime. |

## Event normalization boundary

Only events in `instagram_v2_webhook_event_manifest.json` are normalized. The initial set covers account lifecycle/health, message receive/send/edit/delete/read, reaction, referral, comment, mention, conversation lifecycle/control, post/platform lifecycle, external-post lifecycle and analytics sync. Other Zernio event families remain raw/ignored by this bounded context.

Historical/bootstrap data is not a webhook event and must be inserted with an explicit historical origin. Historical or replay-only normalized events are never eligible to create an outbound command.

## Operation manifest boundary

`instagram_v2_operation_manifest.json` is the explicit curated provider contract for P1-04.4. It intentionally selects the Instagram-relevant cross-cutting v2 groups instead of mirroring all 1213 live provider operations. `runtimeRole=provider_operator` marks provider administration/automation primitives that are available without becoming product-domain workflow logic; `optional` marks supported but non-core Instagram affordances.

## Rate/retry design decision

- Tenant ceiling: 60 requests/minute by default, centrally configurable, fixed per tenant.
- Provider gate: observes both `RateLimit-*` and legacy `X-RateLimit-*`, `Retry-After`, operation cost class and in-flight class limits.
- Current topology: one backend process, so a process-wide scheduler is sufficient today. The code must fail-safe/document that horizontal scaling requires moving provider budget coordination to the existing PostgreSQL shared state rather than adding a new broker.
- Zernio-scoped 429 with a documented scope may retry after `Retry-After` because the operation was refused before execution.
- Network errors, timeout, 5xx and platform-owned rate limits after a write are ambiguous; the write is recorded ambiguous and must be reconciled by a read/state query before any new attempt.

## Decisions deliberately not frozen

- Whether Vitreum product UI exposes custom OAuth apps, branded domains, invites, native automations, collaboration invites, hashtag/audio discovery or destructive conversation deletion.
- Any Coach/Content AI model/provider architecture.
- Horizontal backend scaling. Current deployment is one backend process; shared rate-state migration is required before replicas share the same Zernio budget.

## Implementation status

### P1-04.4A complete — v2 transport, connect/account, maximum-branding foundation

Implemented on `task/p1-04-4-zernio-instagram-v2`:

- Removed the active `Zernio` NuGet `0.0.1597` dependency from `Vitreum.Social` and migrated the Instagram connect/account path to an internal direct REST v2 client at `https://api.zernio.com/v2`.
- Preserved the existing `IZernioGateway` boundary and `InstagramConnectionService` tenant/domain ownership, so current tenant binding, reconnect and callback behavior remains Vitreum-owned.
- Added typed v2 provider errors with HTTP status, provider code, provider request id, retryability, provider error detail and operation id; provider credentials/raw bodies are not exposed in domain contracts.
- Implemented profile creation, Instagram connection creation, reconnect, account lookup, account health, account capabilities, connection get/complete, and provider disconnect on REST v2.
- Added both `instagram_login` and `facebook_login`. Standard Facebook Login keeps Zernio's hosted secondary Page/account selection, so the existing Vitreum callback contract remains valid.
- Added Instagram-only provider administration for hosted-connect settings, custom OAuth apps/checks, delegated connection invites and branded connect domains/DNS checks. CLI/MCP is not used by production runtime.
- Hosted welcome branding is applied before a new connection URL is issued. Safe defaults use the Vitreum name/copy. Logo, colors, privacy/terms URLs, login method and custom OAuth app id are configuration-driven because the repository currently contains no authoritative public logo URL/legal URLs and credentials/DNS must not be invented.
- The first hosted build exposed CA1861 only; it was corrected by using a static Instagram scope set. Force-evaluate restore produced canonical lockfiles and removed the old Zernio package/transitive lock entries.

Maximum-branding result:

- **REST v2 covers the required white-label surfaces** used in this task: hosted welcome-screen brand/copy/theme/legal links, custom OAuth apps, connection invites, and custom connect domains. No essential branding capability found in the CLI requires a production CLI dependency.
- **Direct Instagram Login can use Vitreum's own configured OAuth app** and a branded connect domain, which is the strongest white-label path currently exposed by Zernio.
- **Provider limitation:** Zernio v2 explicitly does not allow `oauthAppId` for Instagram through `facebook_login`. The Vitreum-hosted pre/post flow and custom connect domain can still be branded, but Meta's Facebook Login consent step may identify the Zernio/Meta app rather than a Vitreum custom OAuth app. This is a provider limitation, not silently hidden by the implementation.
- Custom OAuth credentials, branded hostname/DNS, logo URL, legal URLs and optional visual colors remain operator-supplied configuration; the implementation does not fabricate them.

Verification evidence:

- Research baseline commit: `5a42fd68ea281b5eb2b60c8d33b091b81087c3e9`.
- v2 transport/connect/branding implementation commit: `423e59a83e7abd6acc00c9c196c9ef700a626ff7`.
- analyzer + hosted-refreshed dependency locks commit: `6437f773b3c89f7640d2e8fda04798eb50ace46f`.
- Initial refresh run `48517990869` successfully restored dependencies and produced lock artifact `16391241893` (SHA-256 `b77939964f08bbf74c0843f607d1563e09c1ebb572a2a66828bc121150317da5`); its build then failed only on CA1861 and was superseded by the fix.
- Locked verification run `48518524422` / run 134 / backend job `149054865894` completed **success** on exact source SHA `6437f773b3c89f7640d2e8fda04798eb50ace46f`: locked restore, build, backend tests, generated OpenAPI verification and committed NuGet-lock verification all passed.

P1-04.4B work (publishing/inbox/comments/event worker/rate limiting/durable command idempotency) is intentionally **not started** in 4A.

## P1-04.4B complete — provider-neutral Instagram operating plane and reliability

Implemented and hosted-verified on `task/p1-04-4-zernio-instagram-v2`:

- Replaced application/business dependencies on Zernio-named gateway models with provider-neutral Instagram connection and operating contracts. `Social:Provider` owns provider selection and fails closed for unsupported providers; `ZernioOperatingPort` is the only direct implementation of the internal operating port. Admin and future consumers depend on shared Social application contracts, so replacing Zernio requires an adapter plus registration/configuration rather than consumer rewrites.
- Implemented the curated Instagram operating plane across account capabilities/limits, media validation/upload/preparation, publishing lifecycle, external posts, inbox/history/send/read/typing/thread control/edit/delete/reactions/attachments, comments/replies/private reply/moderation, mentions, Instagram analytics/report jobs, and provider jobs. Provider DTOs, paths, headers and raw payload shapes remain inside the Zernio adapter.
- Implemented bounded opaque cursors, manifest-derived operation costs, a configurable 60 weighted-units/minute default tenant budget with per-tenant overrides, provider-global dynamic clamps from standard/legacy rate headers and `Retry-After`, and safe provider request-id/error metadata. The current single-process coordinator is intentional; horizontal scaling requires moving shared provider-budget coordination into PostgreSQL before adding replicas.
- Added a durable provider-neutral outbound command ledger with stable idempotency keys, immutable intent fingerprints, duplicate suppression, ambiguous-write suppression, persisted result/request-id metadata and explicit reconciliation. Side-effecting operating operations use the shared command executor; ambiguous or crash-pending writes are never blindly replayed.
- Split webhook ingress from normalization. Signed ingress now accepts exactly the 30 curated Instagram event families, resolves the tenant from the canonical provider-account binding, persists raw payload/SHA with provider-event dedupe, and returns without downstream normalization. PostgreSQL-backed processing uses `FOR UPDATE SKIP LOCKED`, bounded retry/backoff, restart-safe processing state, historical/actionability markers, and never makes historical/bootstrap data actionable.
- Added additive Social migrations and regression coverage for connection/provider neutrality, rate budgets/header clamps, stable idempotency and command conflicts, ambiguous replay suppression, opaque cursors, representative capability mappings, signed/duplicate/conflicting/unbound webhooks, non-message persistence, restart processing, historical suppression, actionable live inbound messages and migration presence.
- The general Zernio capability surface outside the curated Instagram subset remains documentation-only in `NON_INSTAGRAM_CAPABILITY_CATALOG.md`; no unrelated runtime endpoint family was added. Live customer connection continues to use the Zernio-owned OAuth app. A Vitreum Meta OAuth app remains deferred until Meta review/verification is intentionally undertaken.

Verification and remediation evidence:

- Main 4B implementation commit: `95a5076506299ca03d5b16ec54153f9c86b483e8`.
- Initial locked run `48551699208` / run 135 / backend job `149170123223` stopped at restore because the existing transitive `Microsoft.Bcl.Cryptography 10.0.2` became subject to high-severity advisory `GHSA-jhxf-6qff-p2jg` and `NU1903` is treated as an error. The advisory was **not suppressed**.
- Security remediation commit `9da5cb398bd59c4422ed109a3935a9663a8eb06a` enabled central transitive pinning and pinned the patched `Microsoft.Bcl.Cryptography 10.0.16`.
- Dependency-refresh run `48552232491` / run 136 / backend job `149172009834` restored successfully and produced canonical lock artifact `16408640757` with digest `b75a2720c3562ed106d975b3be705b1f641a500da590c58c0b4c4e1de93b8c7a`. Structural comparison showed the five backend lockfiles changed only `Microsoft.Bcl.Cryptography`, from transitive `10.0.2` to central-transitive `10.0.16`.
- Run 136 then exposed only analyzer findings; commit `b55e1ce9ece9900c010d83f3eeacac9a468eeb6a` corrected invariant `DateOnly` formatting, `LoggerMessage` usage and the concrete update-body return type. Commit `7964cc985242cd831af9df88d0bddfe86b4d2813` imported the authoritative refreshed locks.
- Final locked verification run `48553237051` / run 137 / backend job `149175524385` completed **success** on exact source SHA `7964cc985242cd831af9df88d0bddfe86b4d2813`: locked restore, Release build, backend tests, generated OpenAPI verification/upload, committed NuGet-lock verification and post-job cleanup all passed.
- Post-edit GitNexus indexing was current over 779 files. Focused impact analysis found exactly one direct implementation of `IInstagramProviderOperatingPort` (`ZernioOperatingPort`) inside `Vitreum.Social`, with LOW structural risk.

## P1-04.4C complete — contract drift, CI and final closeout

- Candidate `cfdb6196af480512b9ec596408b447e5c91fbc8c` added `scope=zernio` backend verification plus the live drift artifact. Run `48559925549` / #138 passed product Zernio checks, locked restore, Release build, backend tests, Vitreum OpenAPI and committed lock checks, then intentionally surfaced metadata-only provider revision drift. Artifact `16412367872` (digest `968fa2357d74bc0c0792f2be00f35620bcf992a76af91afa7c848930108868e9`) showed live `2.20261210.133404` / `abb622...` / 1214 operations with zero missing/changed curated operations.
- Refinement commit `ecf63d2814f360068e5477ea7f12f7d860077719` distinguishes non-blocking provider revision metadata from blocking curated contract/server/integrity drift.
- Final hosted verification run `48561369527` / #139 succeeded on exact source SHA `ecf63d2814f360068e5477ea7f12f7d860077719`. Product job `149204323773` and backend job `149204323041` both completed successfully: locked restore, Release build, backend tests, generated Vitreum OpenAPI, committed NuGet locks, existing Zernio product verification, live Zernio v2 drift verification and report upload all passed.
- Final drift report: `status=ok`, `blocking=false`; live and manifest both `2.20261210.133404`, SHA-256 `abb622d1c2dd7b08b5f4d2801fb1cf84653e593be1445a4c32b4a12b55b606e8`; 1214 live operations, 129 curated operations, and all metadata/contract/operation/integrity drift arrays empty. Artifact `16413510859`, digest `5ac920a37e16d5cafeb3b4d608840e0ea9104cc4362445772abca79614ec298d`.
- Project Reference §23.6 was reconciled: 4C changes verification/provider evidence only and does not change product meaning, freeze OPEN decisions, leak Zernio into domain contracts or create a second provider source of truth.

Credentialed live-platform acceptance remains an operational/provider-environment concern rather than a CI gate; no production CLI/MCP dependency or v1 fallback was introduced.
