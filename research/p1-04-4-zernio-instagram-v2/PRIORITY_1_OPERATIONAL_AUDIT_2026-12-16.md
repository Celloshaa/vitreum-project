# Priority 1 — Zernio Instagram-plan operational audit (read-only, 2026-12-16)

## Baseline (reused evidence, no re-verification)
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
| G1 | 46 mapped/tested operations lack a production caller/route | **Open** — wire the 6 tenant-plane operations to backend routes or host-authorized surface; decide/expose the 40 operator gateway operations through a host-authorized backend command/surface (no new UI; mutating operator operations remain host-only). |
| G2 | Live acceptance limited to `getUsage`; no write acceptance | **Open** — after G1 wiring and hosted verification, run bounded read-only live smoke on the deployed SHA; live writes require controlled QA fixtures and explicit owner authorization. |
| G3 | ADR-0002 Task A organic inbound acceptance | **Open** — retain; do not treat synthetic/negative webhook fixtures or analytics sync as organic comment/DM proof. |
| G4 | Development mobile `vitreum_1` / off-host restore acceptance | **Open** — unchanged from 2026-12-13 checkpoint; separate from backend parity wiring. |
| — | 33 deferred, 3 provider-restricted, 26 not-Instagram | **Non-gaps by design** — excluded from Instagram-plan coverage; new customer UI is intentionally deferred. |

## Proposed next bounded action
One backend-only implementation batch, no new frontend:
1. Add tenant-authorized backend routes for the 6 unwired customer-plane operations where the operation is tenant/account-bound (no UI work).
2. Add a host-authorized operator backend surface for the 40 gateway operations (read-only diagnostics first; explicit host authority for mutating operations; no tenant bypass).
3. Add route/wiring tests and run only the smallest invalidated hosted gate (`backend` or `zernio`), then a single full verify + artifact build on the final SHA for the canonical deployment; deploy/promote the same artifact and perform one bounded live read-only acceptance pass.
