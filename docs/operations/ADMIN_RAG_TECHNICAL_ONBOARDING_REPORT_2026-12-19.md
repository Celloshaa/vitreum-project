# Vitreum Admin / RAG — Deep Technical Onboarding and Architecture Report

**Date:** 2026-12-19  
**Mode:** strictly read-only research. No product code, Shrimp state, Cloudflare account/model/credential, runtime, or Git branch/worktree was changed. No build, test, deployment, or benchmark was run. Evidence is source/document inspection plus read-only inspection of the deployed Development runtime. Credential values and account IDs are not reproduced.

## Executive conclusions

1. **The Zernio/Social foundation is substantial, but provider availability, implemented integration, and operational product functionality are not the same thing.** The current reviewed Instagram scope is 170 operations from Zernio OpenAPI `2.20261218.142239`; 164 are mapped/tested in the matrix, 5 are excluded by provider/Instagram restrictions, and 1 is deferred. Only read-only provider smoke evidence exists on deployed `e2bb301`; provider writes are unexecuted and organic DM/comment acceptance is open.
2. **Deployed Development contains an early Admin AI runtime that is not an acceptable production baseline under the current architecture authority.** `AdminAgentRuntime` uses `Microsoft.Agents.AI` `ChatClientAgent` plus `ChatHistoryMemoryProvider`, lets the model invoke tools that directly write durable RelationshipFact/AdminFollowUp rows, and the coordinator sends plain model text to the provider without a typed `GroundedDecision`, evidence validation, policy gate, usage ledger, or approval path.
3. **There is a latent automatic-reply path in deployed `f8feda9`.** `AdminAiWorker` is hosted and polls PostgreSQL; a live actionable inbound message with AI ownership would trigger drafting and `SendMessage`. Current point-in-time data shows zero Admin conversations/messages/outbound commands, so the path has not fired in the observed data, but it is armed.
4. **Admin/RAG is not product-ready.** There are no Admin conversation/knowledge/AI HTTP endpoints, no Admin/RAG frontend paths, and no Admin AI/Knowledge tests. `BusinessKnowledgeService` auto-approves every upsert, embeds synchronously, and retrieves dense-only; the knowledge table is empty.
5. **Historical artifacts conflict with current authority and must not be implemented literally.** Gate-B/P1-03.3 defer provider/model/runtime/vector/embedding/fallback choices and do not authorize an agent framework; the current code, the pending P1-03 task text, and the scenario matrix contain obsolete or conflicting choices. Reconciliation and owner decisions are required before implementation.
6. **Cloudflare Workers AI is technically usable as a candidate, not an approved selection.** The configured models are documented and standard inference is zero-data-retention, but chat quality/tool behavior and Persian voice quality have not been evaluated here. Using the existing second Cloudflare account is defensible only as a legitimate ownership/isolation boundary, not to multiply free quotas or evade limits.
7. **Recommended immediate owner action:** place a hold on the deployed Admin AI auto-send path, or explicitly restrict it to controlled test state, until the architecture and safety decisions are approved. This report does not perform that change.

---

## 1. Verified current state

### 1.1 Repository and deployment baseline

| Item | Verified state |
|---|---|
| Canonical branch | `dev` |
| Current HEAD | `1d8e336a9c5ec3da695f7c934434188cd43119ad` |
| Deployed release | `f8feda9fa997fa0b93f98bb05a78ee4e8d8a3bc0` |
| Relevant code diff `f8feda9..HEAD` | None in `backend/src`, `backend/migrations`, `frontend`, `contracts`; only documentation changed |
| Live deployment acceptance | No §7 live acceptance directory/evidence for `f8feda9` was found; latest operational acceptance evidence is for `e2bb301...` |
| Pre-existing dirty files | `.developer/PROJECT_POLICY.md`, `.developer/planner/tasks.json`; untouched |
| Product reference | `VITREUM_PROJECT_REFERENCE.md` v1.1.14 |
| Shrimp state | P1-03 and P1-04 remain `pending`; P1-04.6 `in_progress`; P1-03.3 and P1-03.4 `completed`. P1-03/P1-04 implementation exists in deployed source despite pending task status. |

Deployment checked live via Git; the earlier read-only deployment inspection established `f8feda9` as current and `ready.json` matching. Development is `https://vitreum-dev.7x0.ir`; it is not a §7 acceptance proof for the Admin/RAG vertical.

### 1.2 Deployed runtime facts

Read-only database inspection on the deployed Development runtime showed:

- Admin/Knowledge migrations applied through `InitialAdmin`, `InitialKnowledge`, `AdminSocialActivities`, `AdminMessageLifecycle`.
- `AdminCustomers = 2`; `AdminConversations = 0`; `AdminMessages = 0`; `RelationshipFacts = 0`; `FollowUps = 0`; `AdminSocialActivities = 2`; `BusinessKnowledge = 0`.
- `VitreumSocialOutboundCommands = 0`: no Zernio provider write has been executed.
- Inbound records include `message.received processed=4`, `comment.received processed=2 / failed=2`, `analytics.synced=35`, `account.disconnected=1`; latest observed inbound timestamp `2026-12-18 12:38:44 UTC`.
- The four processed `message.received` events did not produce Admin conversations in the observed data. The cause was not established read-only; do not assume the current Admin consumer works from event counts alone.
- The observed backend log was approximately 739,932 lines / 37.5 MB, with more than 61,420 `VitreumAdminConversations` polling queries attributable to `AdminAiWorker`. No Cloudflare AI request or error was observed in that log.

### 1.3 Current Admin/RAG source

| Area | Source | Current behavior |
|---|---|---|
| Module composition | `backend/src/Vitreum.Admin/VitreumAdminModule.cs:18-38` | Registers EF/PostgreSQL, AI, Knowledge, Social; registers `AdminInstagramOperations`, `AdminAgentRuntime`, `RelationshipMemoryService`, `AdminConversationCoordinator`, and hosted `AdminAiWorker`; auto-runs migrations. |
| AI runtime | `backend/src/Vitreum.AI/VitreumAiModule.cs` | Requires `AI:Provider=cloudflare-workers-ai` plus account/token/chat/embedding/transcription configuration (`AiRuntimeOptions.cs`); registers OpenAI client, embedding generator, `AddPostgresVectorStore`, and transcription. Startup throws if required config is absent. |
| Agent | `backend/src/Vitreum.Admin/AdminAgentRuntime.cs:98`, `:125-166`, `:169-275` | Loads relationship facts; offers `remember_customer_fact` and `schedule_customer_follow_up` as in-process functions; constructs `ChatHistoryMemoryProvider` and `TextSearchProvider`; runs `ChatClientAgent`; returns plain text. No typed decision, evidence validation, policy gate, usage ledger, or failure taxonomy. |
| Coordinator | `backend/src/Vitreum.Admin/AdminConversationCoordinator.cs:21`, `:99-108`, `:139`, `:214` | Drafts and sends automatically; checks revision/ownership before sending, but performs provider I/O outside an atomic state transition. Direct human send path exists and correctly avoids AI, but has no production caller/HTTP endpoint. |
| Worker | `backend/src/Vitreum.Admin/AdminAiWorker.cs:37-40`, `:111` | Polls PostgreSQL with `FOR UPDATE SKIP LOCKED`; empty-queue `Task.Delay(250ms)`; catches and retries with bounded exponential delay; no feature flag, dead-letter, or owner attention state. |
| Memory | `backend/src/Vitreum.Admin/RelationshipMemoryService.cs` | Validates lengths/ranges and idempotency; directly creates/supersedes facts and follow-ups. No model/owner approval governance or evidence chain from the model tool call. |
| Inbound | `backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs` | Persists customers/conversations/messages; deduplicates provider/event IDs; schedules AI only for actionable live inbound under AI ownership (`:71-76`). Historical and non-actionable messages remain history. |
| Knowledge | `backend/src/Vitreum.Knowledge/BusinessKnowledgeService.cs:40-170` | `UpsertApprovedAsync` auto-supersedes and saves `Status="approved"`; embeds synchronously; deletes old vector; `SearchAsync` does dense-only top-`maxResults*2` then SQL re-filters tenant/approved/effective dates. No FTS, trigram, RRF, structured truth, approval workflow, chunks, citations-by-version, or conflict outcomes. |
| Knowledge model | `backend/src/Vitreum.Knowledge/BusinessKnowledgeItem.cs` | One mutable item per tenant/key/version with status/effective dates. `Supersede` sets `superseded` and effective end. Not sufficient for the full Gate-A knowledge/proposal governance model. |

**Critical safety finding:** The model can cause durable product-state writes through in-process function calls during generation. That directly conflicts with the accepted principle that AI outputs are proposals/decisions and AI has no direct durable state write authority. The automatic send path applies the same issue to customer-facing outbound messages.

---

## 2. Complete Zernio capability inventory

### 2.1 Authority and scope reconciliation

Authority: `research/p1-04-5-zernio-completeness/ZERNIO_OPENAPI_AUTHORITY.md:6-13,18,29`:

- Zernio OpenAPI version `2.20261218.142239`; SHA-256 `5ab3a903f23897840ca57977a959efa6f12959b6a97150d537dd77cf23c0c2df`.
- Provider server: `https://api.zernio.com/v2`.
- Live provider surface: 1,295 operations across 923 paths.
- Reviewed Instagram Social scope: **170 included operations** and **65 explicit exclusions**.
- Manifest: `research/p1-04-5-zernio-completeness/zernio_instagram_operation_manifest.json`.
- Full typed projection: `research/p1-04-5-zernio-completeness/ZERNIO_FULL_PROJECTION_COVERAGE.json` records 170 operations, 6,078 fields, and 183 raw fallback fields. Generated types are in `backend/src/Vitreum.Social/ZernioProviderModels.Generated.cs`.

The customer capability matrix `research/p1-04-4-zernio-instagram-v2/instagram_customer_capability_matrix.json` is broader and does not use the same denominator:

- **230 matrix rows:** 165 `implemented`, 36 `deferred_outside_instagram_plan`, 26 `not_instagram`, 3 `provider_restricted`.
- Intersection with the 170-operation manifest is all 170 manifest operations: **164 implemented**, 3 provider-restricted (`likePost`, `unlikePost`, `createPostPlatformDeletion`), 2 not Instagram (`deleteMessage`, `updateMessage`), 1 deferred (`createMetricReport`).
- One matrix-implemented operation, `exportCollectedContacts` (`GET /automations/collected-contacts/export`), is outside the 170 manifest. It is a host/provider-report contact export and must not be silently treated as part of the Instagram Social scope.
- The 36 deferred matrix rows include 35 deferred operations outside the manifest plus `createMetricReport` inside it.

Therefore the prior shorthand “170 implemented” / “165 implemented” conflates manifest scope and matrix status. The correct statement is: **170 reviewed manifest operations, of which 164 have typed integration/matrix records; 165 matrix-implemented rows including one out-of-manifest contact export.**

The Growth Coach matrix (`ZERNIO_GROWTH_COACH_CAPABILITY_MATRIX.json`, 136 capabilities) is a separate narrower consumer scope, not the 170-operation project manifest. Its recorded login eligibility is 95 true, 25 role-dependent/not product-facing, 6 requiring Facebook Login, 5 false, with `liveProof=None` for all 136. Material provider limitations include: private reply is one per eligible comment within a provider/platform 7-day window; external-target comment-reply semantics are unproven; liked moderation requires Facebook Login; ordinary story reads are eligible while the live-story variant is not.

### 2.2 Shared implementation, auth, evidence, and ownership rules for all 170

To avoid falsely implying 170 independently completed product features:

- **Auth:** all provider calls use a server-only Zernio Bearer API key through `ZernioV2Client`. Tenant-facing operations require an authenticated tenant principal and connected Instagram binding; tenant identity is supplied through `ICurrentTenant`/disposable call context, not ambient request state (`InstagramOperatingPlane.cs`, `AdminInstagramOperations.cs`). Host-only operator commands do not bypass tenant controllers; they are private 0600-output CLI operations.
- **Inputs/outputs:** every operation has an operation-specific typed request and success payload projected from the pinned OpenAPI into `ZernioProviderModels.Generated.cs`; the manifest and matrix retain method, path, cost class, idempotency requirement, pagination, area, role, and operation-specific schema references. Provider DTO/raw JSON does not cross the adapter boundary; duplicate raw payloads are not retained (`ZERNIO_OPENAPI_AUTHORITY.md:131-145`).
- **Execution and safety:** writes route through `SocialCommandExecutor` with durable command identity, immutable intent fingerprint, idempotency, and reconciliation. There are no automatic write retries. Ambiguous outcomes remain reserved for investigation rather than resend (`PROVIDER_ARCHITECTURE.md:7,9`). Requests pass `SocialRequestBudget`: tenant default 60 weighted units/minute, provider-global clamp from response headers/Retry-After.
- **Status legend used below:** `I` = implemented typed mapping/contract tests recorded in matrix, not live-exercised here; `D` = deferred outside plan; `N` = not Instagram; `R` = provider-restricted. `I` does not mean production UI/flow or live provider acceptance.
- **Operational evidence:** hosted verification on `e2bb301` passed; read-only live smoke succeeded only for `getUsage`, `getConnectionSettings`, and `listProfiles` (`research/p1-04-4-zernio-instagram-v2/PRIORITY_1_OPERATIONAL_AUDIT_2026-12-16.md:4-10`). G1 wiring is closed in code/deployment; provider write acceptance and organic inbound acceptance (G3) remain open (`:51-54`).
- **AI classification:** Zernio operations are **deterministic execution capabilities**, never free-form AI tools (P1-04 note). AI may propose a typed decision/reply/content that triggers a deterministic adapter or host operator flow; it must not call Zernio directly. Areas such as inbox/comments/mentions/publishing/media are “both” in the sense of AI-assisted proposal plus deterministic execution; connection/webhook/operator/business/automation configuration and provider reporting are deterministic/operator-only except where AI consumes read evidence.
- **Module ownership:** Social owns provider adapter, connection binding, command ledger, budget, webhook ingress, and typed capability contracts. Admin owns conversation/attention/decision use of inbox/comments/mentions. Content owns publishing/media/queue workflows. Measure owns metrics/reporting. Identity owns tenant/auth. Provider-operator and report operations remain host-only operational tooling.
- **Implementation location:** `ZernioOperatingCapabilities.cs` (operation mapping/filtering), `ZernioGateway*.cs` (typed gateway), `ZernioProviderModels.Generated.cs` (generated types), `InstagramOperatingPlane.cs` (tenant boundary), `SocialCommandExecutor.cs` (durable commands), `SocialProviderOperatorCommand.cs` (40 known host-only operations, explicit `--confirm-write` for writes), and `SocialProviderReportCommand.cs` (5 read reports).

### 2.3 Complete 170-operation inventory

Entries are `operationId — METHOD path — role/cost/status — purpose`.

#### account (26) — Admin connection/account management, Social; deterministic provider operations, not AI tools
- `createAccountHealthCheck` — POST `/accounts/{accountId}/health-checks` — core/live/I — check account health live.
- `createCollaborationInviteResponse` — POST `/accounts/{accountId}/collaboration-invites/{mediaId}/responses` — optional/write/I — accept/decline collaboration invite.
- `createWebhookSubscriptionRepair` — POST `/accounts/{accountId}/webhook-subscription/repairs` — core/write/I — repair platform webhook subscription.
- `deleteAccount` — DELETE `/accounts/{accountId}` — core/job/I — disconnect an account.
- `getAccount` — GET `/accounts/{accountId}` — core/readById/I — get account.
- `getAccountCapabilities` — GET `/accounts/{accountId}/capabilities` — core/readById/I — read account posting/inbox capabilities.
- `getAccountDailyPostUsage` — GET `/accounts/{accountId}/daily-post-usage` — core/readById/I — read daily post cap usage.
- `getAccountHealth` — GET `/accounts/{accountId}/health` — core/readById/I — read stored account health.
- `getAccountMention` — GET `/accounts/{accountId}/mentions/{mentionId}` — core/live/I — read a mention by provider ID.
- `getAccountRelationship` — GET `/accounts/{accountId}/relationships/{userId}` — core/live/I — read follow relationship.
- `getHashtag` — GET `/accounts/{accountId}/hashtags/{hashtag}` — optional/live/I — read hashtag top/recent posts.
- `getMessagingProfile` — GET `/accounts/{accountId}/messaging-profile` — core/readById/I — read messaging profile.
- `getProfileLookup` — GET `/accounts/{accountId}/profile-lookups` — core/live/I — look up profile through account.
- `getPublishingLimits` — GET `/accounts/{accountId}/publishing-limits` — core/live/I — read live publishing limits.
- `getSound` — GET `/accounts/{accountId}/sounds/{soundId}` — optional/live/I — read an audio asset.
- `getWebhookSubscription` — GET `/accounts/{accountId}/webhook-subscription` — core/readById/I — read webhook subscription state.
- `listAccountHealth` — GET `/account-health` — core/list/I — list stored account health.
- `listAccountMentions` — GET `/accounts/{accountId}/mentions` — core/live/I — list account mentions.
- `listAccountPosts` — GET `/accounts/{accountId}/posts` — core/live/I — list account posts live.
- `listAccountStories` — GET `/accounts/{accountId}/stories` — core/live/I — list current stories/live broadcasts.
- `listAccounts` — GET `/accounts` — core/list/I — list accounts.
- `listCollaborationInvites` — GET `/accounts/{accountId}/collaboration-invites` — optional/live/I — list pending collaboration invites.
- `listPostCollaborators` — GET `/accounts/{accountId}/posts/{postId}/collaborators` — optional/live/I — list post collaborators.
- `listSounds` — GET `/accounts/{accountId}/sounds` — optional/live/I — search/trending audio catalog.
- `updateAccount` — PATCH `/accounts/{accountId}` — core/write/I — update account.
- `updateMessagingProfile` — PATCH `/accounts/{accountId}/messaging-profile` — core/write/I — update messaging profile.

#### analytics (10) — Measure/Admin insight; deterministic reads/jobs, AI may summarize evidence
- `createMetricReport` — POST `/metrics/jobs` — core/job/D — create async Meta Ads insights job; deferred because it depends on a separate Ads source.
- `createPostWindow` — POST `/metrics/post-windows` — core/write/I — open/get post tracking window.
- `deletePostWindow` — DELETE `/metrics/post-windows/{windowId}` — core/write/I — cancel tracking window.
- `getAccountMetrics` — GET `/metrics/accounts` — core/search/I — read account counters/totals.
- `getInboxMetrics` — GET `/metrics/inbox` — core/search/I — read inbox response/volume metrics.
- `getInsightsMetrics` — GET `/metrics/insights` — core/live/I — read live account/post insights.
- `getMetricsCatalog` — GET `/metrics/catalog` — core/readById/I — read metric catalog.
- `getPostMetrics` — GET `/metrics/posts` — core/search/I — read stored post metrics.
- `getPostWindow` — GET `/metrics/post-windows/{windowId}` — core/readById/I — read tracking window and stored metrics.
- `listPostWindows` — GET `/metrics/post-windows` — core/list/I — list tracking windows.

#### automation_primitives (20) — provider/operator configuration and product-controlled runs; deterministic, not AI tools
- `activateAutomation` — POST `/automations/{automationId}/activate` — provider_operator/write/I — activate automation.
- `createAutomation` — POST `/automations` — provider_operator/write/I — create automation.
- `createAutomationDryRun` — POST `/automations/{automationId}/dry-runs` — provider_operator/search/I — dry-run saved automation.
- `createAutomationEnrollment` — POST `/automations/{automationId}/enrollments` — core/write/I — enroll contacts.
- `deleteAutomation` — DELETE `/automations/{automationId}` — provider_operator/write/I — delete automation.
- `deleteAutomationEnrollment` — DELETE `/automations/{automationId}/enrollments/{contactId}` — core/write/I — remove contact enrollment.
- `duplicateAutomation` — POST `/automations/{automationId}/duplicate` — core/write/I — duplicate automation paused.
- `getAutomation` — GET `/automations/{automationId}` — provider_operator/readById/I — get automation.
- `getAutomationCatalog` — GET `/automations/catalog` — provider_operator/readById/I — read automation definition schema/catalog.
- `getAutomationRun` — GET `/automations/{automationId}/runs/{runId}` — provider_operator/readById/I — get automation run.
- `getAutomationSettings` — GET `/automations/settings` — provider_operator/readById/I — get automation settings.
- `listAutomationRunEvents` — GET `/automations/{automationId}/runs/{runId}/events` — provider_operator/list/I — list run events.
- `listAutomationRuns` — GET `/automations/{automationId}/runs` — provider_operator/list/I — list runs.
- `listAutomations` — GET `/automations` — provider_operator/list/I — list automations.
- `pauseAutomation` — POST `/automations/{automationId}/pause` — provider_operator/write/I — pause automation.
- `startAutomationManualRun` — POST `/automations/{automationId}/manual-runs` — core/write/I — manual workflow run.
- `startAutomationRun` — POST `/automations/{automationId}/run` — provider_operator/write/I — start run for conversation/contact/phone.
- `takeOverAutomation` — POST `/automations/{automationId}/take-over` — core/write/I — take over workspace automation.
- `updateAutomation` — PATCH `/automations/{automationId}` — provider_operator/write/I — update automation.
- `updateAutomationSettings` — PATCH `/automations/settings` — provider_operator/write/I — update automation link tracking settings.

#### automations (3) — provider template/dry-run support; deterministic/operator only
- `getAutomationDryRunSample` — GET `/automations/{automationId}/dry-runs/sample` — provider_operator/readById/I — sample dry-run body.
- `getAutomationTemplate` — GET `/automations/templates/{templateId}` — provider_operator/readById/I — get automation template.
- `listAutomationTemplates` — GET `/automations/templates` — provider_operator/list/I — list automation templates.

#### business (5) — Meta business/partner account administration; deterministic, not AI
- `createBusinessPartner` — POST `/accounts/{accountId}/business-partners` — core/write/I — share Page with partner business.
- `listBusinessPartners` — GET `/accounts/{accountId}/business-partners` — core/read/I — list partner businesses.
- `listBusinesses` — GET `/accounts/{accountId}/businesses` — core/read/I — list Meta/TikTok business portfolios.
- `listConnectionAdAccounts` — GET `/accounts/{accountId}/ad-accounts` — core/read/I — list reachable ad accounts.
- `listPageUsers` — GET `/accounts/{accountId}/pages/{pageId}/users` — core/read/I — list Page users.

#### comments (9) — Admin engagement; AI may draft a reply, deterministic execution only
- `createComment` — POST `/comments` — core/send/I — comment on a post.
- `createCommentPrivateReply` — POST `/comments/{commentId}/private-replies` — core/send/I — private DM reply to comment author; one per eligible comment within provider/platform 7-day window.
- `createCommentReply` — POST `/comments/{commentId}/replies` — core/send/I — reply in comment thread.
- `deleteComment` — DELETE `/comments/{commentId}` — core/write/I — delete comment.
- `likePost` — POST `/accounts/{accountId}/posts/{postId}/like` — optional/send/R — like post; limited to Meta app roles/Standard Access and Facebook Login connections.
- `listCommentedPosts` — GET `/comments/posts` — core/live/I — list posts with comments.
- `listPostComments` — GET `/comments` — core/live/I — list comments for post/ad.
- `unlikePost` — DELETE `/accounts/{accountId}/posts/{postId}/like` — optional/send/R — remove like; same provider restriction.
- `updateComment` — PATCH `/comments/{commentId}` — core/write/I — hide/like/pin/moderate a comment.

#### connection (22) — Social connection/OAuth/domain administration; deterministic/host-only, not AI
- `completeConnection` — POST `/connections/{connectionId}/complete` — core/write/I — complete connection selection.
- `createConnection` — POST `/connections` — core/write/I — connect an account.
- `createConnectionCode` — POST `/connections/{connectionId}/code` — core/write/I — connect from intercepted authorization code/state.
- `createConnectionDomain` — POST `/connections/domains` — core/write/I — add connect-link domain.
- `createConnectionDomainCheck` — POST `/connections/domains/{domainId}/checks` — core/live/I — check DNS records now.
- `createConnectionInvite` — POST `/connections/invites` — core/write/I — create connection invite link.
- `createOAuthApp` — POST `/connections/oauth-apps` — core/write/I — add own platform app.
- `createOAuthAppCheck` — POST `/connections/oauth-apps/{appId}/checks` — core/live/I — check own app keys.
- `deleteConnectionDomain` — DELETE `/connections/domains/{domainId}` — core/write/I — remove connect domain.
- `deleteConnectionInvite` — DELETE `/connections/invites/{inviteId}` — core/write/I — revoke unused invite.
- `deleteOAuthApp` — DELETE `/connections/oauth-apps/{appId}` — core/write/I — remove own app and disconnect accounts.
- `getConnection` — GET `/connections/{connectionId}` — core/readById/I — get connection state.
- `getConnectionDomain` — GET `/connections/domains/{domainId}` — core/readById/I — get domain status/DNS.
- `getConnectionInvite` — GET `/connections/invites/{inviteId}` — core/readById/I — get invite link/use.
- `getConnectionSettings` — GET `/connections/settings` — core/readById/I — get hosted connect-flow settings.
- `getOAuthApp` — GET `/connections/oauth-apps/{appId}` — core/readById/I — get own app.
- `listConnectionDomains` — GET `/connections/domains` — core/list/I — list connect domains.
- `listConnectionInvites` — GET `/connections/invites` — core/list/I — list invites.
- `listOAuthApps` — GET `/connections/oauth-apps` — core/list/I — list own apps.
- `updateConnectionDomain` — PATCH `/connections/domains/{domainId}` — core/write/I — enable/disable domain links.
- `updateConnectionSettings` — PATCH `/connections/settings` — core/write/I — update hosted connect flow.
- `updateOAuthApp` — PATCH `/connections/oauth-apps/{appId}` — core/write/I — update app label/keys/scopes.

#### external_posts (2) — Content/Admin sync and listing; deterministic
- `createExternalPostsSync` — POST `/accounts/{accountId}/external-posts/syncs` — core/job/I — sync externally published posts.
- `listExternalPosts` — GET `/accounts/{accountId}/external-posts` — core/list/I — list externally published posts.

#### inbox (18) — Admin conversation/Inbox transport; AI may propose reply/decision, deterministic sends
- `createConversationRead` — POST `/conversations/{conversationId}/reads` — core/write/I — mark conversation read.
- `createMessageReaction` — POST `/conversations/{conversationId}/messages/{messageId}/reactions` — core/send/I — react to message.
- `createThreadControlChange` — POST `/conversations/{conversationId}/thread-control` — core/send/I — take/pass/release/request thread control.
- `createTypingIndicator` — POST `/conversations/{conversationId}/typing-indicators` — core/send/I — show typing indicator.
- `deleteConversation` — DELETE `/conversations/{conversationId}` — optional/write/I — delete conversation and stored messages.
- `deleteMessage` — DELETE `/conversations/{conversationId}/messages/{messageId}` — core/send/N — provider contract says Instagram returns 400; do not call for Instagram.
- `deleteMessageReaction` — DELETE `/conversations/{conversationId}/messages/{messageId}/reactions` — core/send/I — remove reaction.
- `getConversation` — GET `/conversations/{conversationId}` — core/live/I — get conversation.
- `getMessageAttachment` — GET `/conversations/{conversationId}/messages/{messageId}/attachments/{index}` — core/live/I — get attachment URL.
- `listConversationMessages` — GET `/conversations/{conversationId}/messages` — core/list/I — list messages.
- `listConversations` — GET `/conversations` — core/list/I — list conversations.
- `purgeConversations` — POST `/conversations/purge` — provider_operator/write/I — permanently purge stored conversation data.
- `searchConversations` — GET `/conversations/search` — core/search/I — search account conversations by contact.
- `searchMessages` — GET `/messages/search` — core/search/I — search message text in time window.
- `sendMessage` — POST `/messages` — core/send/I — send message/start conversation; requires idempotency.
- `updateConversation` — PATCH `/conversations/{conversationId}` — core/write/I — archive/reopen conversation.
- `updateMessage` — PATCH `/conversations/{conversationId}/messages/{messageId}` — core/send/N — provider limits edit to Telegram/iMessage; Instagram returns 400.
- `updateWorkspaceInboxSync` — PATCH `/workspaces/{workspaceId}/inbox-sync` — provider_operator/write/I — enable/disable shared inbox sync.

#### jobs (1) — shared async job read; deterministic support capability
- `getJob` — GET `/jobs/{jobId}` — core/readById/I — get job state/result reference.

#### lead_forms (2) — provider/operator lead-form management; deterministic, not Admin AI
- `createAccountLeadForm` — POST `/accounts/{accountId}/lead-forms` — provider_operator/write/I — create Page ad lead form.
- `createLeadFormTestLead` — POST `/lead-forms/{formId}/test-leads` — provider_operator/write/I — submit test lead.

#### media (6) — Content media pipeline; deterministic, AI may generate content but not call operations
- `completeMediaUpload` — POST `/media/uploads/{uploadId}/complete` — core/readById/I — confirm media upload.
- `createMediaPreparation` — POST `/media/preparations` — core/job/I — prepare media for platform.
- `createMediaUpload` — POST `/media/uploads` — core/write/I — start media upload.
- `createMediaUploadLink` — POST `/media/upload-links` — core/write/I — create upload link.
- `getMediaUploadLink` — GET `/media/upload-links/{uploadLinkId}` — core/readById/I — get upload link/files.
- `validateMedia` — POST `/media/validations` — core/live/I — validate media URL against platform limits.

#### mentions (4) — Admin/Social mention handling; deterministic replies, optional AI draft
- `createMediaMentionReply` — POST `/mentions/replies` — core/write/I — reply to Instagram mention by media/comment ID.
- `createMentionReply` — POST `/mentions/{mentionId}/replies` — core/send/I — reply to mention on media/comment.
- `listMentions` — GET `/mentions` — core/list/I — list platform mentions.
- `syncMentions` — POST `/mentions/syncs` — core/job/I — backfill missed mentions.

#### profile (4) — Social profile mapping/administration; deterministic
- `createProfile` — POST `/profiles` — core/write/I — create profile.
- `getProfile` — GET `/profiles/{profileId}` — core/readById/I — get profile.
- `listProfiles` — GET `/profiles` — core/list/I — list profiles.
- `updateProfile` — PATCH `/profiles/{profileId}` — core/write/I — update profile.

#### provider_operations (4) — host-only billing/usage/reporting; deterministic, no tenant UI
- `getBilling` — GET `/billing` — provider_operator/read/I — billing snapshot.
- `getBillingCredits` — GET `/billing/credits` — provider_operator/read/I — remaining credits.
- `getUsage` — GET `/usage` — provider_operator/read/I — team usage counters; live-smoke verified on `e2bb301`.
- `getUsageSpend` — GET `/usage/spend` — provider_operator/read/I — billed spend by product/profile/account.

#### publishing (24) — Content publishing engine; AI-assisted content is separate, execution deterministic
- `createPost` — POST `/posts` — core/write/I — create post.
- `createPostJob` — POST `/post-jobs` — core/write/I — CSV import/delete/queue reshuffle job.
- `createPostPlatformDeletion` — POST `/posts/{postId}/platform-deletions` — core/job/R — delete published post; Instagram returns 400 per provider description.
- `createPostRetry` — POST `/posts/{postId}/retries` — core/write/I — retry failed platforms.
- `createPostReview` — POST `/posts/{postId}/reviews` — optional/write/I — approve/reject post awaiting approval.
- `createQueue` — POST `/profiles/{profileId}/queues` — core/write/I — create queue.
- `deletePost` — DELETE `/posts/{postId}` — core/write/I — delete unpublished post.
- `deletePostRecycling` — DELETE `/posts/{postId}/recycling` — core/write/I — stop recycling.
- `deleteQueue` — DELETE `/profiles/{profileId}/queues/{queueId}` — core/write/I — delete queue preserving post times.
- `deleteQueues` — DELETE `/profiles/{profileId}/queues` — core/write/I — delete all profile queues preserving times.
- `getNextQueueSlot` — GET `/profiles/{profileId}/queues/{queueId}/slots/next` — core/read/I — next free slot.
- `getPost` — GET `/posts/{postId}` — core/readById/I — get post.
- `getPostPoll` — GET `/posts/{postId}/poll` — core/readById/I — poll results for published Instagram post.
- `getQueue` — GET `/profiles/{profileId}/queues/{queueId}` — core/read/I — get queue.
- `hidePost` — POST `/posts/{postId}/hide` — core/write/I — hide in Zernio only.
- `listPosts` — GET `/posts` — core/list/I — list posts.
- `listQueueSlots` — GET `/profiles/{profileId}/queues/{queueId}/slots` — core/read/I — preview upcoming slots.
- `listQueues` — GET `/profiles/{profileId}/queues` — core/list/I — list profile queues.
- `updatePost` — PATCH `/posts/{postId}` — core/write/I — update post.
- `updatePostCommentSettings` — PATCH `/posts/{postId}/comment-settings` — core/live/I — enable/disable published Instagram comments.
- `updatePostRecycling` — PATCH `/posts/{postId}/recycling` — core/write/I — change recycling.
- `updateQueue` — PATCH `/profiles/{profileId}/queues/{queueId}` — core/write/I — update queue.
- `validatePost` — POST `/posts/validations` — core/live/I — validate post without creating.
- `validatePostJob` — POST `/post-jobs/validations` — provider_operator/write/I — validate CSV of posts via job.

#### webhooks (10) — provider integration/operator administration; deterministic, not AI
- `createWebhook` — POST `/webhooks` — provider_operator/write/I — create webhook.
- `createWebhookRedelivery` — POST `/webhooks/{webhookId}/deliveries/{deliveryId}/redeliveries` — provider_operator/send/I — redeliver delivery.
- `createWebhookTest` — POST `/webhooks/{webhookId}/tests` — provider_operator/send/I — send test event.
- `deleteWebhook` — DELETE `/webhooks/{webhookId}` — provider_operator/write/I — delete webhook.
- `getWebhook` — GET `/webhooks/{webhookId}` — provider_operator/readById/I — get webhook.
- `getWebhookCredentials` — GET `/webhooks/{webhookId}/credentials` — provider_operator/readById/I — read signing secret/custom headers when authorized; secret may be null.
- `listTeamWebhookDeliveries` — GET `/webhook-deliveries` — provider_operator/list/I — list team deliveries.
- `listWebhookDeliveries` — GET `/webhooks/{webhookId}/deliveries` — provider_operator/list/I — list webhook deliveries.
- `listWebhooks` — GET `/webhooks` — provider_operator/list/I — list webhooks.
- `updateWebhook` — PATCH `/webhooks/{webhookId}` — provider_operator/write/I — update webhook.

**Out-of-manifest matrix row:** `exportCollectedContacts` — GET `/automations/collected-contacts/export` — matrix `implemented`, tied to host report CLI, returns collected contacts; privacy-sensitive contact export, not part of the 170 Instagram Social manifest and not approved as a tenant product feature.

### 2.4 Operational status and limitations for the whole surface

- **Implemented and live-exercised:** only bounded read-only smoke: `getUsage`, `getConnectionSettings`, `listProfiles` (on `e2bb301`).
- **Implemented/mapped/test-covered, not live-exercised:** the remaining 161 manifest `I` rows and the out-of-manifest contact export, subject to matrix evidence; hosted tests/contracts must be re-verified on the eventual implementation SHA.
- **Provider-restricted:** like/unlike and platform post deletion for Instagram.
- **Not Instagram:** message edit/delete; provider returns 400.
- **Deferred:** `createMetricReport` and 35 other Ads/creator/store capabilities outside the Instagram plan.
- **Still unproven:** provider write execution; organic inbound DM/comment acceptance (G3); Development mobile `vitreum_1`/off-host restore (G4); product UI for all new controls; AI/Admin flows.
- **Limits/dependencies:** provider account binding and connected Instagram permission; per-comment private-reply windows; Facebook-Login-only functions; platform 400 behavior must not be retried as ambiguous success; process-local budget coordination is not sufficient for horizontal scale; provider write acceptance needs controlled QA fixtures and explicit owner authorization (`PROVIDER_ARCHITECTURE.md:7-17`).

---

## 3. Previous research and decision reconciliation

### 3.1 Settled decisions that remain authoritative

From `VITREUM_PHASE1_GATE_B_DECISION_PACKET_2026-12-09.md:10,24-28,31,291-345,643-706`, Gate-A, and P1-03.3:

- Vitreum consumes purchased external AI APIs; local/self-hosted AI research is out of scope.
- PostgreSQL remains the durable authority for Business Knowledge metadata, structured facts/rules, provenance, version/effective time, approval, and governance. The retrieval safety order starts with deterministic structured lookup and tenant/approval/trust/effective-time gates before ranking.
- AI runtime is a provider-neutral capability contract: invocation policy, schema validation, trace/usage/cost/latency, failure/fallback semantics, and eval hooks. It owns no domain state, Business Truth, conversation state, or external action.
- No separate vector database baseline; Phase 1 does not provision Qdrant. Whether pgvector or another dense topology is used remains OPEN.
- AI output is a proposal/decision, never authorization or a direct durable write. `GroundedDecision` classes, `OwnerQuestion`, and `KnowledgeChangeProposal` governance remain required.
- Strict explicit approval for answerable Business Truth changes in Phase 1; owner answer during escalation defaults to customer/conversation-only; separate proposal/approval makes permanent knowledge; PMU/medical/suitability/adverse-event ambiguity escalates; high-impact approver is tenant owner or explicitly authorized manager; wrong-answer correction preserves original audit history and creates a new reply plus proposal.
- Model memory is never canonical conversation state. Conversation, provider ingress, and outbound delivery are separate durable state machines.
- No generic agent framework is authorized by Gate-B; exact AI runtime/provider/model/reseller/vector/embedding/fallback topology is OPEN/deferred by P1-03.3.

### 3.2 Conflicts requiring reconciliation

| Conflict | Authority | Problem | Required resolution |
|---|---|---|---|
| Agent framework in source | Gate-B says no agent framework authorized; P1-03 task notes prescribe Microsoft.Extensions.AI + Microsoft Agent Framework primitives; current `AdminAgentRuntime` uses `ChatClientAgent`/`ChatHistoryMemoryProvider` | Current implementation and pending task text conflict with Gate-B/P1-03.3 | Owner decides framework vs thin typed orchestration; revise P1-03/P1-04 task descriptions before implementation |
| Model/provider fixed in code/config | P1-03.3 defers provider/model/runtime/embedding/vector/fallback; current config uses Cloudflare Qwen/Whisper | Configuration is not an approved architecture decision; P1-03.3 says no production AI wiring introduced, but deployed `f8feda9` hosts AI runtime | Decide candidate evaluation/procurement and status of existing wiring |
| `ChatHistoryMemoryProvider` | Scenario matrix explicitly says it is not baseline; current code constructs it | Embeds/history-memory provider is in the live path without an accepted memory architecture | Remove from baseline or require explicit decision; keep canonical history in Admin DB, rebuildable summaries separate |
| Owner-authored knowledge activation | Scenario matrix candidate says owner-authored Knowledge active after Send/no second approval queue; Gate-A/Gate-B require explicit approval for answerable truth and separate proposals | Candidate weakens governance | Use one-click approval with impact/conflict preview; no second queue only for low-risk non-answerable notes, never for answerable Business Truth |
| RAG retrieval composition | Gate-B says lexical baseline and dense/fusion/rerank only when purchased API proves value; P1-03.4 evidence supports pg_trgm and dense for hard cases; current code is dense-only | P1-03.4 recommendations are strong evidence but provider/vector choices are superseded by P1-03.3 | Keep provider-independent gates/structured/FTS baseline; run purchased-API eval before enabling dense fusion or reranker; fix dense-only current behavior |
| Model names/date | Scenario matrix contains dated `gpt-6-luna`/`gpt-6.2-sol` and 136-operation Zernio baseline | Stale design candidate; not procurement authority | Do not implement names; evaluate actual purchasable APIs against committed corpus |
| Zernio counts | Manifest has 170; matrix has 230 rows/165 implemented; audit has 229/165; Growth Coach has 136 | Different denominators and one out-of-manifest export | Freeze scope/denominator explicitly; reconcile matrix/manifest before calling 170 implemented |
| Direct AI memory writes | Gate-B says AI no direct durable writes; `RelationshipMemoryService` callable from model tools | Model function invocation persists facts/follow-ups directly | Replace with typed proposals/deterministic validation/approval; block direct model writes |
| Deployment/task status | P1-03/P1-04 pending; P1-03.3/P1-03.4 complete; deployed code contains early AI vertical and `f8feda9` lacks §7 acceptance | Task state and deployed behavior diverge | Owner decides hold/remove/gate or formally scope existing work after approval |

### 3.3 Status classification for implementation planning

- **Operational evidence:** Zernio read-only smoke; durable Social command ledger/tests and deployed connection/inbound plumbing; no provider writes, no organic acceptance.
- **Implemented but unverified for product:** Instagram typed adapters for 164 manifest operations; most lack live proof and product callers.
- **Partial/unacceptable baseline:** Admin entity/worker/agent/knowledge code; exists but violates safety/governance invariants and lacks UI/API/tests.
- **Research complete, not implemented:** Gate-A knowledge UX/governance, P1-03.4 retrieval evaluation/recommendation, Admin decision/owner-question model, usage ledger design.
- **Architectural decision required:** provider/model/runtime/embedding/vector/fallback, agent orchestration, privacy retention, approval policy, second-account allocation, UI release scope.
- **Externally/operationally blocked:** provider write acceptance, organic inbound acceptance, mobile/off-host acceptance, purchased-API evaluation/procurement.

---

## 4. Admin/RAG product definition

**Admin is the tenant’s Instagram customer-operations and governed-answer workspace.** It is not a generic chatbot over a database, not a content scheduler, and not a model with tool access to business state. Its product outcomes are:

1. **Never miss a customer need:** live actionable DMs/comments/mentions surface in a durable Inbox/Attention view with provider truth and status.
2. **Answer only from governed truth or explicit owner input:** deterministic policy and approved Business Knowledge/Customer context produce a reply; missing, conflicting, sensitive, high-impact, or uncertain cases become an owner question or human handoff.
3. **Prepare, not authorize:** AI produces a structured `GroundedDecision` with reply candidate, evidence references, missing facts, questions, and action proposals. Deterministic policy and the tenant’s authorization decide whether anything is sent or changed.
4. **Preserve human control:** direct human replies bypass AI and consume zero AI tokens; AI ownership is explicit and reversible; an owner answer can remain conversation-only or become a separately approved knowledge proposal.
5. **Make knowledge governable:** owners can update knowledge via structured forms, natural-language quick update, documents/URLs, or voice; every change is previewed against current truth, conflict/risk checked, approved by an authorized human, versioned, and auditable.
6. **Make AI usage accountable:** every model invocation is attributable, metered, and reconcilable; no unmetered invocation; no silent spend or hidden failure.
7. **Provide no dead ends:** failures, low confidence, missing media, disconnections, ambiguous sends, and permission errors each have retry, cancel, navigation, or escalation.

**Primary users:** tenant owner, authorized manager/approver, operator/agent. **Primary objects:** Conversation, Message, AttentionItem, GroundedDecision, OwnerQuestion, KnowledgeRecord/Version, KnowledgeChangeProposal, Source, Invocation/UsageLedger, AuditEvent. **Out of Phase-1 product scope:** generic autonomous agents, arbitrary Zernio API tool use, unapproved automatic Business Truth mutation, and direct provider access from the browser.

---

## 5. Backend architecture assessment

### 5.1 What can be reused

- Modular monolith/ABP composition and existing modules (`Identity`, `Social`, `Admin`, `Knowledge`, `AI`, `Host`) are the right integration boundary; no new microservice/bus is justified by current evidence.
- `InstagramOperatingPlane` + typed Zernio gateway + `SocialCommandExecutor` + `SocialRequestBudget` provide a defensible deterministic provider boundary and durable command semantics.
- Admin PostgreSQL entities and migrations provide a starting persistence shape for conversations, messages, facts, follow-ups, and social activities, but not the full governance model.
- Direct-human path (`DirectHumanSendAsync`) already preserves the zero-AI principle in structure, although it lacks an API/UI/caller.

### 5.2 Defects that must not be carried forward

1. **Model tool writes:** `remember_customer_fact` and `schedule_customer_follow_up` execute durable service writes during model generation (`AdminAgentRuntime.cs:125-166`). This violates proposal-vs-state separation, lacks approval/evidence/authorization, and can be manipulated by prompt-injected content.
2. **Plain-text auto-send:** `AdminConversationCoordinator.DraftAndSendAsync` treats arbitrary model text as the reply and calls Zernio `SendMessage`. No structured decision, evidence verification, policy enforcement, owner-question path, or usage ledger exists.
3. **Revision/send race:** revision and ownership are checked at `AdminConversationCoordinator.cs:99-103`, then provider I/O occurs at `:105-108`. A new inbound event or ownership change between those steps can send a stale draft. State transition and outbound command reservation must be atomic, with typed command identity and reconciliation.
4. **Worker polling and lifecycle gaps:** `AdminAiWorker` polls every 250 ms on an empty queue, generates substantial database/log load, and lacks feature gating, dead-letter, and owner attention. Social already demonstrates durable PostgreSQL `LISTEN/NOTIFY` patterns (`SocialInboundProcessor.cs:135-193`); Admin can use the same native mechanism rather than polling.
5. **Knowledge auto-approval and dense-only retrieval:** `UpsertApprovedAsync` creates `Status="approved"` with no proposal/approver separation; arbitrary content is embedded synchronously; failed embedding leaves state-dependent partiality; search has no lexical/structured/effective-time-before-ranking path.
6. **Tenant isolation is enforced late:** vector search filters by tenant string and then re-filters SQL; tenant and governance gates must be applied before candidate retrieval/ranking so cross-tenant and stale data cannot be returned even transiently.
7. **Missing provider-neutral AI contract:** no typed request/result/usage/failure/trace, no schema validation, no timeout/fallback policy, no circuit/backpressure, no cost accounting, no evaluation hooks.

### 5.3 Target backend boundaries

- **Conversation Coordinator** owns legal state transitions, revision/CAS checks, attention items, and owner questions.
- **Deterministic Reply Executor** accepts only a validated/authorized outbound intent, writes an outbox/command reservation atomically with conversation state, and uses the Social boundary. Provider I/O is never performed while holding an uncommitted “checked” state.
- **AI Gateway** is provider-neutral and side-effect free with respect to domain stores: it returns typed decisions/results, trace, usage/failure. It cannot call Social or write Admin/Knowledge tables directly.
- **Knowledge governance service** owns versions, approval, retrieval evidence, indexing lifecycle, and source/provenance. Indexing is asynchronous/rebuildable and never authorizes retrieval by itself.
- **Usage ledger** records every invocation and non-model activity (including zero-token direct-human activity) with tenant/user/flow/conversation/customer, model/profile/schema versions, provider IDs, token classes, cost snapshot, and reconciliation state. Unknown usage is `PENDING_RECONCILIATION`, not zero.
- **Failure/recovery:** explicit timeouts only for transport/resource/protocol bounds; product failure states come from authoritative command/result state. Ambiguous provider sends remain unresolved and reconcilable, never auto-resent.

---

## 6. RAG and memory architecture

### 6.1 Knowledge model and retrieval

The following is the smallest architecture consistent with Gate-A/B and P1-03.4 evidence; provider/dense choices remain OPEN until owner/procurement approval.

**Durable PostgreSQL authority:**

- `KnowledgeRecord`/`KnowledgeVersion`: tenant, information class A–F, stable key/aliases, kind, canonical normalized content, source/provenance, trust/approval state, effective-from/until, version/supersedes, author/approver, created/approved timestamps, checksum.
- `KnowledgeChangeProposal`: explicit lifecycle `DRAFT → NEEDS_REVIEW → APPROVED/REJECTED/SUPERSEDED → APPLIED`; no model or quick-update path may bypass approval for answerable Business Truth.
- Optional derived `KnowledgeChunk`/`KnowledgeEmbedding`: tenant-scoped, profile/model/dimension/version/hash, rebuildable; not authority. Superseding/deletion invalidates derived rows; SQL gates still exclude stale/unapproved records even while vector cleanup is pending.
- `OwnerQuestion`: `OPEN/ANSWERED/SUPERSEDED/CANCELLED`, linked to conversation/revision and optionally a separate proposal.
- `GroundedDecision`, `AiInvocationTrace`, `AiUsageLedger`, and audit events linked by correlation ID.

**Retrieval pipeline — gates before ranking:**

1. Resolve calling tenant/conversation authorization and allowed information classes.
2. Apply tenant, approval, trust, class, and effective-time predicates in SQL **before** ranking. Proposed/pending knowledge never appears as authoritative evidence.
3. Deterministic Persian/mixed-language normalization (Unicode variants, digits, spacing/ZWNJ and tenant aliases handled consistently).
4. Exact structured current-truth lookup for known keys; authoritative structured values take precedence.
5. PostgreSQL lexical FTS over normalized content as the provider-neutral baseline.
6. Add trigram fuzzy matching only as justified by the accepted hard-case corpus; P1-03.4’s hard-case evidence makes this a strong candidate, subject to schema/extension verification.
7. Dense retrieval/fusion only after a tested purchased embedding API proves value on the Vitreum corpus. P1-03.4 recorded `pgvector`/Qwen embeddings; `Qwen3-Embedding-0.6B`, 1024-d, achieved semantic Recall@5 1.0 and hybrid MRR 0.9417 on that corpus. This is evidence for evaluation, not final provider selection (P1-03.3).
8. RRF fusion of enabled rankings; structured current truth prepended as authoritative; return at most about six deduplicated evidence records with provenance/version. No reranker in baseline; no separate vector database unless a later owner decision proves necessity.
9. Return explicit insufficient-evidence/conflict outcomes rather than fabricating an answer. Evidence is data; prompt-like content cannot change policy/auth.

**Acceptance targets from P1-03.4 §18:** cross-tenant forbidden retrieval 0; stale/unapproved/untrusted/effective-time gate violations 0; structured truth accuracy 1.0; overall Recall@5 ≥ 0.98; high-risk expected evidence in top 5 = 1.0; prompt-like evidence cannot mutate policy/authorization; proposed knowledge never authoritative; hybrid MRR ≥ 0.90. If a purchased serving path misses, evaluate only the approved bounded alternatives rather than unrestricted model search.

### 6.2 Memory layers

- **Canonical conversation memory:** Admin conversation/message rows; exact, tenant-scoped, revisioned. Provider history model context is a bounded projection of this, never authoritative and never a second writable copy.
- **Structured customer memory (RelationshipFact):** useful, but in target it is **governed**: deterministic or proposed extraction with source message/evidence, confidence, validation, and retention. It cannot be written directly by a model function. Facts that answer customers as Business Truth require policy/approval; low-risk contextual notes may be persisted with explicit source and no authoritative-retrieval status.
- **Derived summaries/semantic memory:** rebuildable from canonical data; non-authoritative; must not leak across tenants/conversations. `ChatHistoryMemoryProvider` is not baseline; if semantic memory is later justified, it becomes an isolated, evaluated, version-pinned component with tenant gating and deletion.
- **Voice:** tenant-bound raw audio artifact → retention marker → ASR transcript/language → candidate normalized changes → conflict/impact review → explicit approval → version. ASR prose is a proposal, not truth. Raw voice retention duration remains OPEN (Gate-B O6); minimize raw retention and preserve approved structured truth/audit separately.

---

## 7. Cloudflare Workers AI assessment

Evidence: official Cloudflare Workers AI documentation accessed 2026-12-19, non-secret configuration inspection, and current source. No Cloudflare account/model/credential/infrastructure was modified.

### 7.1 Configured candidate surface

Non-secret configuration path: `/var/lib/developer/instance/workers-ai.json` (mode 0600), with keys `backups`/`primary`/`schema`/`state`; state `active_with_backup`; primary credential reference `cloudflare.owner`; one backup credential reference `workers_ai.backup`; **two distinct account IDs** (not printed). `ops/development/run-stack.sh:250-283` requires exactly one `workers_ai.backup` entry, reads the server-only token, exports `AI__Provider=cloudflare-workers-ai`, account ID, and the candidate models: chat `@cf/qwen/qwen3.8-27b`, embedding `@cf/qwen/qwen3-embedding-0.6b` with 1024 dimensions, transcription `@cf/openai/whisper-large-v3-turbo`.

Two Cloudflare MCP servers (`cloudflare-arsham1991d`, `cloudflare-arshamdadvand`) exist; no mutating calls were made and their account identities were not treated as authority for configuration changes.

### 7.2 Documented model capability and constraints

| Item | Verified external documentation | Assessment |
|---|---|---|
| Chat `@cf/qwen/qwen3.8-27b` | Text generation, Cloudflare-hosted, batch, function calling, reasoning, vision; context 262,144 tokens; input $0.45/M, output $3.20/M, cached input $0.05/M; tools/parallel tool calls listed; zero data retention shown | Candidate only; no Vitreum chat quality, Persian policy adherence, structured-output, latency, or tool-behavior evaluation exists. Function calling support in model page does not replace a bound compatibility test. |
| Embedding `@cf/qwen/qwen3-embedding-0.6b` | Context 8,192 tokens; $0.0118/M input; zero data retention; optional task instructions; dimensions not shown on the inspected model page | P1-03.4 measured Qwen3-Embedding-0.6B at 1024-d with strong corpus results. Re-run the committed corpus against the exact API/model path before production binding; configuration alone is not evaluation. |
| ASR `@cf/openai/whisper-large-v3-turbo` | Transcribe/translate; $0.000513/audio minute; zero data retention; no explicit full language/audio-limit list found on the model page | Candidate for Persian/mixed voice intake; no Vitreum Persian ASR benchmark evidence here. `CloudflareWorkersTranscriptionService` posts raw audio to `/ai/run/{model}` and parses `result.text`; no typed failure/resilience/tests were found. |
| API surface | OpenAI-compatible base `https://api.cloudflare.com/client/v4/accounts/{account_id}/ai/v1`; Bearer API token; Chat Completions and Embeddings; limited Responses API (`gpt-oss` only, non-streaming) documented | Current `VitreumAiModule` uses `OpenAIClient` + `IChatClient` with function invocation. Verify exact tool-call/structured-output behavior against this endpoint and a pinned model version; do not assume Responses-only features. |

Cloudflare Workers AI platform limits (docs updated 2026-12-11): default text generation 300 req/min per task/account; text embeddings 3,000/min (bge-large 1,500); ASR 720/min; documented paid-plan per-account per-model limits can be 20 req/min standard or 50/min with prepaid AI Gateway credits; local-development inferences also count. Pricing (updated 2026-12-14): 10,000 Neurons/day free on Free and Paid plans; overage requires Workers Paid; $0.011 per 1,000 Neurons; resets 00:00 UTC; over-quota operations fail; some frontier models require paid method/prepaid AI Gateway credits. Data usage (metadata updated 2026-10-16): standard non-stateful inference has zero data retention; no training on Customer Content; Customer Content ownership stays with the customer; stateful features (AI Gateway logging/cache, R2/KV/DO/Vectorize, async/batch) store according to configuration; operational metadata and legal/security exceptions apply.

### 7.3 Second Cloudflare account recommendation

**Recommendation:** use a **single dedicated Workers AI Cloudflare account** for this workload only if the owner confirms it is a genuinely separate, legitimately owned and billed account with least-privilege Workers AI credentials, the same privacy/ZDR/legal acceptance, and clear ownership. The existing second account referenced by `workers_ai.backup` can serve that isolation role in principle; the current stack already selects the backup credential path. Do not create or rotate multiple accounts to combine free quotas, bypass per-account rate limits, or run unapproved account-level fallback.

Cloudflare Self-Serve terms prohibit attempts to circumvent service-specific usage limits/quotas (§2.2.1(c)), automated scripts to produce multiple accounts (§2.2.1(e)), and signing up/renting on behalf of a third party (§2.2.1(a)); credentials remain the customer’s responsibility (§2.3). A second account is defensible for **blast-radius/billing/ownership isolation**, not quota multiplication. There is no per-tenant account allocation in the current design; a single account is a provider billing boundary, while Vitreum remains responsible for per-tenant usage attribution, quotas, and isolation. Cross-account “fallback” is not an approved architecture and does not replace a provider-neutral fallback policy.

### 7.4 Operational conclusion

The current configuration satisfies `VitreumAiModule` startup requirements and names documented models, but it has **no observed live AI invocation**, no usage ledger, no circuit breaker/backpressure, no rate-limit handling evidence, and no chat/ASR evaluation. Treat it as an unapproved candidate implementation, not a production binding. Before enabling, require: owner provider/privacy/spend decision; exact endpoint/model compatibility test; Persian/chat/ASR evals; usage/cost reconciliation; timeout/failure policy; single-account confirmation and least-privilege token.

---

## 8. Minimal UI and complete UX specification

The UI is not deferred merely because the backend is incomplete. The first usable Admin UI can be small, but it must be a complete governed workflow. No Admin/RAG frontend route or API exists today.

### 8.1 Information architecture

1. **Conversations / Inbox** — list and detail view with filters, unread/attention indicators, provider/account context, customer timeline, ownership state (`AI active`, `Human handling`, `Waiting for owner/media`, `Handoff`), message sources, AI-generated labels, evidence links, and composer.
2. **Needs You / Attention Center** — owner questions, missing information, conflicts, policy escalations, failed/ambiguous sends, ASR/index failures, provider disconnects, and pending approvals. Each item states why it needs a human, the exact customer-visible consequence, available actions, and a safe recovery path.
3. **Knowledge Studio** — approved knowledge list, search/test query, version/effective-time/status, source/provenance, conflict/impact view, Quick update, structured form, document/URL source intake, voice intake, proposal queue, approve/reject/edit, and deletion/disable.
4. **Activity & Usage** — per-tenant/user invocation and cost view, token/trace status, `PENDING_RECONCILIATION`, failed invocations, and audit trail. Usage is visible, never raw credential/config data.
5. **PWA/mobile shell** — installable shell with attention deep links and offline-safe read/review; no auto-send while offline. Push notification infrastructure is an owner/product decision; at minimum an accessible in-app attention badge is always present.

### 8.2 Core journeys and states

**Automatic grounded reply:** inbound appears → AI draft in progress → either sent with visible explanation/evidence or routed to Attention Center. States: `Queued`, `Drafting`, `Awaiting policy check`, `Sending`, `Sent`, `Ambiguous — checking delivery`, `Needs you`, `Human handling`, `Failed with retry/escalation`. The UI must show the customer message, account, revision/duplicate status, and AI ownership; it must not show internal job names or stack traces. If delivery is ambiguous, never present a resend button as safe until reconciliation reports no delivery; offer “Check delivery” and escalation.

**Direct human reply:** composer explicitly switches/enters Human handling; sends without AI/tokens; shows direct-send state and idempotency warning for duplicate clicks; preserves draft on failure; supports retry only when the state is provably safe, otherwise “checking provider state.” Switching back to AI requires explicit owner action and must not be triggered by an incoming message.

**Owner question:** show the customer context, what is missing/conflicting/high-risk, suggested answer if present, and three explicit choices: `Answer this customer only`, `Answer + propose knowledge update`, `Continue AI / edit draft`. On submit, show durable saved state and resumed conversation outcome. The answer never silently becomes permanent knowledge. Multiple incoming messages while waiting remain in timeline; later messages do not overwrite or discard the owner’s pending answer.

**Knowledge Quick update:** owner enters natural language → parse into normalized candidate fields → show old truth, proposed change, affected customers/answers, conflicts, risk and effective time → approve/reject/edit. Low-risk notes may be saved as non-answerable notes; answerable Business Truth requires explicit approval by an authorized role. **Structured form:** same validation/preview/confirmation. **Sources:** upload/link with tenant binding, validation, processing state, last sync/failure, provenance, disable/re-index/version/contradiction view. **Voice:** record/upload → tenant-bound artifact and retention notice → transcription/language → normalized candidate changes → conflict/impact review → explicit approval; ASR failure offers retry, replace audio, or type manually.

**Approvals and destructive actions:** show exact tenant, account/customer, customer-visible text, effective time, and permission requirement. Require explicit confirmation for sending, approving answerable knowledge, disabling/deleting knowledge or source, revoking connection, exporting contacts, and purging conversation data. High-impact approvals are restricted to owner/authorized manager; UI reflects backend authorization, not cosmetic gating.

### 8.3 States, recovery, permissions, accessibility

- Every screen has explicit empty, loading, validation, permission-denied, session-expired, offline/reconnecting, conflict/concurrent-edit, partial-failure, and completed states. No dead ends: retry, cancel, back/navigation, edit, escalation, or support code is available as appropriate. Errors use plain language and a correlation/support code; technical details stay in structured logs.
- Provider disconnect: show account scope and reconnect CTA; do not silently route to another account or claim success. Knowledge indexing pending: saved content is visible with honest index state; retrieval does not present it as searchable until eligible. AI failure: preserve conversation, allow human takeover, retry only when policy permits, and show attention item.
- Roles: owner; authorized manager/approver; operator/agent. Operators can reply as human and create proposals; approval of answerable/high-impact truth is owner/authorized manager. Backend enforces every transition and records actor/time/evidence. No host-operator CLI controls in tenant UI; no cross-tenant links.
- Accessibility: WCAG 2.2 AA, full keyboard operation, visible focus, correctly ordered headings, screen-reader live announcements for async state changes, no color-only status, sufficient contrast, reduced-motion support, touch targets, RTL/Persian layout and mixed-direction text handling. Native Playwright actionability/visibility/hit-target checks in tests; no sleeps or coordinate assumptions.
- AI transparency: label AI drafts and generated suggestions; show evidence/source titles and knowledge version where permitted; allow edit/takeover; do not present model confidence as certainty; preserve an audit trail of wrong-answer correction.

---

## 9. Shared capability boundaries

| Capability | Owns | Must not own / duplicate |
|---|---|---|
| Identity | Tenant membership, auth principal, roles, session | Business Knowledge, conversation state |
| Social | Provider connection/binding, Zernio gateway, typed capability plane, command ledger, budget, signed webhook ingress | Admin policy, Business Truth, customer-visible approval |
| Admin | Conversations/messages, AI ownership/handoff, AttentionItem, OwnerQuestion, deterministic reply decisions, Admin policy execution | Provider transport implementation, canonical Knowledge records, model provider credentials |
| Knowledge | Knowledge records/versions, approval/governance state, provenance/effective time, retrieval evidence, source/index lifecycle | Conversation ownership, external sends |
| AI | Provider-neutral typed gateway, invocation policy hooks, schema validation, trace/usage/failure, eval hooks | Domain state, authorization, Business Truth, conversation memory, external actions |
| Content | Posts/media/queues/publishing lifecycle and approval | Admin conversations/owner questions |
| Coach/Strategy | Plans, recommendations, strategy proposals, consumption of shared evidence/outcomes | Writing Admin truth or bypassing approvals |
| Measure | Analytics, attribution, provider metrics, outcome evidence | Editing operational conversations |
| Booking/Commerce/Human handoff | Deterministic domain adapters/action boundaries | Free-form AI execution |

Shared mechanisms must be single-owner and consumed once: one Knowledge authority and retrieval contract; one AI gateway/usage ledger; one correlation/lineage/audit spine; one tenant/authorization enforcement point; one provider command ledger. Admin, Coaching, Content, Measure, and Community must not create parallel vector stores, memory databases, usage meters, or provider clients. Cross-module integration uses typed application contracts/events with tenant and correlation IDs; provider capabilities remain behind Social.

---

## 10. Derived target architecture

```text
React PWA / Admin UI
        │ typed tenant-authorized HTTP (OpenAPI contract)
        ▼
Host composition ↔ Identity / Social / Admin / Knowledge / AI / Content / Measure modules
        │
        ├─ Admin Conversation Coordinator ── Admin PostgreSQL state (conversation, revision, attention)
        │        │ valid typed decision + policy + evidence
        │        ├─ Knowledge service ── PostgreSQL knowledge/proposals/provenance
        │        ├─ AI Gateway ── provider-neutral typed invocation/usage/trace ── external AI API
        │        └─ Social operating plane ── durable command ledger ── Zernio v2 ── Instagram
        │
        ├─ Admin AI/queue worker (PostgreSQL durable queue + LISTEN/NOTIFY, no tight polling)
        ├─ Knowledge indexer (async, rebuildable derived embeddings)
        ├─ Social inbound consumer / webhook ingress
        └─ Outbound reconciler / attention generator
```

Key invariants: domain state is written only by owning domain services; AI returns typed proposals and usage; outbound intent reservation and conversation revision transition are atomic; provider supply is declarative per tenant and never implicit; direct-human path never touches AI; feature/kill switch exists before enabling automation; provider writes require command identity/idempotent reconciliation; worker failures become durable attention, not silent retries. No new infrastructure is required beyond PostgreSQL and the existing provider/monolith unless purchased-provider evaluation or owner topology decision proves it.

---

## 11. Implementation dependencies and acceptance criteria

| Stage | Dependency | Required implementation | Acceptance criteria |
|---|---|---|---|
| 0. Governance/safety hold | Owner decision on deployed `f8feda9` AI path | Disable/gate automatic AI send and direct model writes, or formally authorize a controlled replacement; reconcile P1-03/P1-04 task text with P1-03.3 | No unintended live AI auto-send; zero-token direct-human path reachable; owner decision recorded; no hidden runtime change |
| 1. Contracts and state foundation | Stage 0; provider-neutral requirements | Typed `GroundedDecision`, OwnerQuestion, proposal, invocation/usage/failure/trace contracts; atomic conversation/outbound state; feature flag; LISTEN/NOTIFY or native durable queue; tests for revision race/duplicate delivery/recovery | Duplicate/conflicting intent rejected; stale revision cannot send; ambiguous delivery reconciled without resend; failure has retry/cancel/escalation; every invocation has usage or pending reconciliation |
| 2. Knowledge governance and retrieval | Approval policy; provider/vector decision for dense, if used | Knowledge versions/proposals/effective-time/source/provenance; approval enforcement; normalization, structured truth, SQL gates, lexical baseline; conditional trigram/dense/fusion per eval; async indexer; voice pipeline with retention | P1-03.4 §18 gates; 0 cross-tenant/forbidden/stale retrieval; proposal never authoritative; owner/manager approval required; failed indexing cannot authorize stale/unsafe results; Persian/voice tests |
| 3. Minimal complete Admin UX/API | Stages 1–2; role model; WCAG/PWA scope | Tenant APIs and screens for Inbox, Attention, Knowledge Studio, proposals, direct human, owner questions, usage/audit; OpenAPI/contract generation; Playwright journeys | Every required journey including failure/recovery/offline/permission; WCAG 2.2 AA/RTL; no technical internals in UI; no dead ends; backend authorization tests; exact-SHA hosted verification |
| 4. Provider/live acceptance | Owner-authorized QA fixtures and account assignment; organic acceptance plan; stage 1–3 | Controlled Zernio read/write acceptance; organic DM/comment ingestion; failure/reconciliation; live §7 acceptance | Exact-SHA hosted CI; canonical artifact/provenance; read/write evidence with no credentials; organic acceptance; mobile/off-host restore where in scope |
| 5. Shared module integration | Stable shared contracts from stages 1–3 | Coach/Content/Measure consume shared Knowledge/AI/usage/evidence boundaries; no duplicate stores | Cross-module tenant/correlation/authorization tests; no direct provider/model bypass; bounded eval and coverage |

**Feasibility and risks:** Zernio integration is the strongest reusable asset but provider writes and real inbound remain unproven. Admin/RAG UI, governance, usage accounting, and retrieval are largely new development. Highest risks are premature auto-send, model-initiated durable writes, tenant/data leakage, unapproved provider/privacy choices, quota/cost surprises, stale task/plan authority, and confusing provider availability with product readiness. The work is feasible within the modular monolith if Stage 0 is resolved before further wiring.

---

## 12. Decisions requiring owner confirmation

These are explicitly OPEN; none is silently assumed by this report.

1. **Immediate deployed AI path:** hold/disable automatic AI send and direct model tool writes in Development, or authorize a controlled replacement? What is the disposition of the early Admin AI/Knowledge implementation deployed in `f8feda9` while P1-03/P1-04 tasks remain pending?
2. **Agent orchestration:** reject Microsoft Agent Framework for Phase 1 and use a thin typed orchestration layer over provider-neutral AI contracts, or explicitly authorize Agent Framework primitives? If authorized, approve only the specific primitives and reject `ChatHistoryMemoryProvider` as baseline.
3. **AI provider/model/reseller:** which purchasable external APIs and procurement channels are approved for evaluation/production; which capability model matrix and spend ceilings apply? Cloudflare configuration is not a frozen choice.
4. **Embedding, dense index, fusion/rerank:** approve which embedding provider/dimension/profile and whether pgvector is the dense index; confirm lexical baseline and conditional trigram/dense/RRF only after the accepted corpus eval; confirm no Qdrant/reranker baseline.
5. **Fallback and failure policy:** is cross-provider fallback disabled until an equivalent candidate passes the same eval/privacy profile, or what bounded fallback is authorized? Confirm timeout/circuit/backpressure behavior.
6. **Cloudflare account allocation:** confirm ownership, billing, least-privilege credentials, and privacy/ZDR applicability of the existing second account (`workers_ai.backup`) versus the primary account; confirm it is used for isolation, not quota circumvention; confirm which single account serves tenant data.
7. **Privacy/retention:** approve production AI privacy tier, permitted tenant data categories, cross-border/processor terms, and exact raw voice/audio retention period (Gate-B O1/O6); define transcript/embedding/evidence retention and deletion.
8. **Knowledge approval policy:** confirm one-click approval with impact/conflict preview for answerable truth; define what is a low-risk non-answerable note versus governed Business Truth; define information-class rules, high-impact approver roles, conflict resolution, and effective-time behavior. Explicitly reject or approve the scenario-matrix “owner-authored Send without approval” proposal.
9. **Relationship memory:** may AI propose RelationshipFact/FollowUp changes automatically with deterministic validation, or must every durable fact require owner approval? Define source/PII/retention and which facts may influence customer answers.
10. **Automatic-send policy:** whether initial release auto-sends AI replies for low-risk cases or requires draft review; quiet/burst behavior and evidence for any timing policy; human-handoff thresholds and PMU/medical/safety escalation rules.
11. **Voice and booking/commerce/Human handoff scope:** exact voice intake UX/retention; which deterministic booking/commerce actions exist in Phase 1 and their owner/domain adapter; how ASR failure and missing-media waits recover.
12. **Usage/spend governance:** per-tenant/user budgets, alert thresholds, over-budget behavior, reconciliation source-of-truth, and whether pending/unknown invocations block or continue.
13. **Zernio scope:** explicit owner authorization and QA fixtures for provider writes; assignment of connected accounts to test tenants; treatment of `exportCollectedContacts` outside the manifest; acceptance of provider restrictions (message edit/delete, like/unlike, post deletion, private-reply window, Facebook-login-only features); and which capabilities are product features versus host-only tooling.
14. **Minimal UI/release scope:** confirm PWA/push/notification investment, priority of Inbox/Attention/Knowledge, approval roles, and whether any Admin UI is released before provider write/live acceptance is complete.
15. **Task and deployment governance:** revise P1-03/P1-04 task scope to match P1-03.3 before implementation; define §7 live acceptance requirements for the eventual Admin/RAG release. No implementation should start until these decisions are approved.

**Stop condition:** this report is delivered; no implementation, branch/worktree change, Shrimp update, runtime action, build/test, or Cloudflare change has been performed. The next action requires explicit owner approval and should begin with the Stage 0 safety/governance decision.
