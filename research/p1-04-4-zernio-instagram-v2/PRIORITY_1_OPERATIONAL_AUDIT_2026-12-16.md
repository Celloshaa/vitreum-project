# Priority 1 — Zernio Instagram-plan operational audit (read-only, 2026-12-16)

## Closure update (2026-12-16, Priority 1)
- **G1 closed** — PR #1 (`4c2c9df`) wired all 46 mapped/tested operations: 6 tenant-authorized HTTP routes in `InstagramConnectionsController`/`InstagramMentionsController` and 40 host-only operator gateway operations through `--social-provider-operator`. Host operator writes require `--confirm-write`; every output is a new private 0600 file; no tenant HTTP bypass or new UI was added.
- **Contract refresh** — provider live contract moved during closure; reviewed revision `2.20261216.131309`, sha256 `ea462f96ea2ad4be8acdb149d43b0bd0d54c388ae39633fe9d0c6e1fa9a5381c` (1292 operations / 921 paths / 170 included / 64 excluded). Two new Ads operations (`createAdAccountRfPrediction`, `listPartnershipContent`) were classified `deferred_outside_instagram_plan`. Current matrix: **229 reviewed = 165 implemented, 35 deferred outside Instagram plan, 26 not Instagram, 3 provider-restricted**. Typed projection and drift tooling now ignore documentation-only keys (`description`, `example`, `examples`, `title`, `summary`) so prose changes do not create false drift while schema/field/constraint changes remain blocking. PR #2 merged to `dev` at `e2bb301f340718327c2aca16796760ca92de940e`.
- **Hosted verification** — full Verify Vitreum run `49807911650` succeeded on `dev` SHA `e2bb301...` with `scope=full, build_artifacts=true`: product job `153458221798`, backend job `153458222538` (including live drift + typed projection completeness), frontend job `153459342071`, build job `153459967371`. No frontend/browser source changed. Canonical artifact `17006460927` (`vitreum-e2bb301f340718327c2aca16796760ca92de940e`), GitHub digest `sha256:b462e2b80e5e85caa909b7fffd1fbcbed28663c718c8aa8c0c329baab293b56d`; downloaded archive checksum `sha256:da28c9ea48758c57e931424a21c52e3e2c5bff2b3832944eb6fa9883f0442fa6`, manifest SHA matched `e2bb301...`.
- **Deployment** — `ops/development/activate-release.sh` installed the same verified bundle; Development `current` and `ready.json` both point to `releases/e2bb301f340718327c2aca16796760ca92de940e`. Local `127.0.0.1:5055`, origin `127.0.0.1:8790`, and public `https://vitreum-dev.7x0.ir/health/ready` each returned `200 Healthy`. Nothing was rebuilt on target.
- **Read-only live acceptance** — on the deployed release binary: `--social-provider-report usage` exit 0 (provider HTTP 200, 11-field typed report), `--social-provider-operator getConnectionSettings` exit 0 (`state=succeeded`, provider HTTP 200), and `--social-provider-operator listProfiles` exit 0 (`state=succeeded`, provider HTTP 200, 8 profiles). All JSON outputs private 0600 and valid; sanitized log at `runtime/vitreum-development/acceptance/e2bb301f340718327c2aca16796760ca92de940e/provider-report.log`; evidence alongside in `provider-read-evidence.json` and `delivery-evidence.json`.
- **Read-only local state after activation** — 2 connected Instagram accounts across 2 tenants (2 distinct provider accounts, 2 distinct platform users); `VitreumSocialOutboundCommands` = **0** rows (no provider write executed); `VitreumSocialInboundEvents` = 40 rows: 36 processed (30 `social.analytics.synced`, 4 historical `social.message.received`, 2 `social.comment.received`) + 4 quarantined (2 comment schema-drift fixtures, 2 unknown acceptance events). No credentials or payload values were printed.
- **Boundaries retained** — provider writes remain unexecuted and require controlled QA fixtures plus explicit owner authorization; organic inbound acceptance, mobile `vitreum_1`/off-host restore acceptance, and customer UI for new controls are separate/open items. No fallback execution plane was introduced.

## Baseline (historical audit input, reused evidence, no re-verification)
- Source: `dev` at `1eff87d`; backend and `.github/workflows` are byte-identical to deployed SHA `aac6087e3d2f8f623aa74e6c5c533914d9eb3b7e` (`git diff aac6087..HEAD -- backend .github/workflows` empty; only research/checkpoint docs changed since).
- Deployment: Development `current -> releases/aac6087...`, `ready.json` SHA `aac6087...`; public ready endpoint HTTP 200.
- Hosted receipt: full Verify Vitreum run `49519270751` green on `aac6087...`; canonical artifact `16867353825`. No new verification run was made for this audit.
- Capability matrix (`instagram_customer_capability_matrix.json`): 227 reviewed operations = 165 implemented, 33 deferred outside Instagram plan, 26 not Instagram, 3 provider-restricted. Every implemented row has adapter mappings and tests. No customer code was changed and no provider write or credential output was performed.

## Runtime wiring audit
The matrix `implemented` status proves mapped/typed/tested backend code. Static route + call-graph audit against deployed source gives:

| Reachability | Count | Notes |
|---|---:|---|
| Tenant HTTP (existing controllers/operating plane) | 111 | 107 via `IInstagramOperatingPlane` + 4 official connection-session operations |
| Host read-only report CLI (`--social-provider-report`) | 5 | `getUsage`, `getUsageSpend`, `getBilling`, `getBillingCredits`, `exportCollectedContacts` |
| Invoked indirectly by official connection flow | 3 | `createProfile`, `updateConnectionSettings`, `listConnectionDomains` |
| **Mapped/tested but no production caller or route** | **46** | **Gap G1** |

### G1 — 46 implemented operations are not invocable from the deployed runtime
- **6 customer-plane operations** are mapped in `ZernioOperatingCapabilities.cs` and unit-tested, but no production controller/service constructs their request types:
  - reads: `listBusinessPartners`, `listBusinesses`, `listConnectionAdAccounts`, `listPageUsers`
  - writes: `createBusinessPartner`, `createMediaMentionReply`
- **40 host/operator gateway operations** are implemented on `ZernioRestV2Gateway` and unit-tested, but have no production caller; `IZernioConnectionAdministration` is registered in DI with no production consumer, and only 5 report-command reads + the 3 indirect connection-flow operations have a live path:
  - webhook/automation settings (12): `createWebhook`, `updateWebhook`, `deleteWebhook`, `getWebhook`, `listWebhooks`, `getWebhookCredentials`, `listWebhookDeliveries`, `listTeamWebhookDeliveries`, `createWebhookTest`, `createWebhookRedelivery`, `getAutomationSettings`, `updateAutomationSettings`
  - connection/OAuth/domain/profile admin (15): `createConnectionDomain`, `getConnectionDomain`, `updateConnectionDomain`, `deleteConnectionDomain`, `createConnectionDomainCheck`, `createOAuthApp`, `getOAuthApp`, `listOAuthApps`, `updateOAuthApp`, `deleteOAuthApp`, `createOAuthAppCheck`, `getConnectionSettings`, `getProfile`, `listProfiles`, `updateProfile`
  - qualification/lead forms/automation templates (7): `createAccountLeadForm`, `createLeadFormTestLead`, `getAutomationCatalog`, `createAutomationDryRun`, `getAutomationDryRunSample`, `getAutomationTemplate`, `listAutomationTemplates`
  - automation authoring (2): `startAutomationRun`, `updateAutomation`
  - workspace (3): `deleteAccount`, `purgeConversations`, `updateWorkspaceInboxSync`
  - post-job validation (1): `validatePostJob`

## Live runtime evidence (read-only local state)
- Development provider binding table: 2 connected Instagram accounts, one per tenant (`Connected=true`).
- Outbound command ledger (`VitreumSocialOutboundCommands`): **0** rows — no live provider write has been executed through the deployed system.
- Inbound events (`VitreumSocialInboundEvents`): 39 total = 35 processed + 4 quarantined:
  - processed: 29 `social.analytics.synced`, 4 historical `social.message.received`, 2 `social.comment.received`
  - quarantined by design: 2 `social.comment.received` carrying `futureContractField` (`provider_schema_drift`) and 2 `social.development.acceptance.unknown` (`unsupported_provider_event`)
- Only live provider read acceptance recorded on deployed SHA: `getUsage` (receipt retained at `runtime/vitreum-development/acceptance/aac6087.../provider-read-evidence.json`). All other 164 operations are not live-exercised; provider writes are entirely unexercised.

## Gap ledger
| ID | Gap | Status / next action |
|---|---|---|
| G1 | 46 mapped/tested operations lacked a production caller/route | **Closed in code and deployment** — 6 tenant HTTP routes + 40 host-only operator CLI operations merged in `4c2c9df`, included in deployed `e2bb301...`, verified by hosted backend tests/OpenAPI equality. |
| G2 | Live acceptance limited to `getUsage`; no write acceptance | **Read-only acceptance closed** — deployed `e2bb301...` passed bounded read-only smoke for `getUsage`, `getConnectionSettings`, and `listProfiles` (all provider HTTP 200, private 0600 evidence). Controlled provider write acceptance remains open by authorization boundary: requires controlled QA fixtures and explicit owner authorization. |
| G3 | ADR-0002 Task A organic inbound acceptance | **Open** — retain; do not treat synthetic/negative webhook fixtures or analytics sync as organic comment/DM proof. |
| G4 | Development mobile `vitreum_1` / off-host restore acceptance | **Open** — unchanged from 2026-12-13 checkpoint; separate from backend parity wiring. |
| — | 35 deferred, 3 provider-restricted, 26 not-Instagram | **Non-gaps by design** — excluded from Instagram-plan coverage; new customer UI is intentionally deferred. |

## Original next bounded action (completed)
1. Added tenant-authorized backend routes for the 6 previously unwired customer-plane operations (PR #1, `4c2c9df`).
2. Added host-authorized operator CLI surface for the 40 gateway operations, with explicit confirmation for mutating operations and no tenant bypass (PR #1).
3. Added route/wiring tests, passed full hosted Verify Vitreum run `49807911650` with canonical artifact `17006460927`, deployed the exact artifact to Development, and ran bounded read-only live acceptance on the deployed SHA. PR #2 refreshed the provider contract review/projection and merged at `e2bb301...`.
