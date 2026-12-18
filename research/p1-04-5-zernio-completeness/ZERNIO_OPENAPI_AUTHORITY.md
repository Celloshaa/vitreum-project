# P1-04.5 — Zernio OpenAPI Authority

## Current authority snapshot

- OpenAPI URL: `https://zernio.com/openapi-v2.json`
- API version: `2.20261218.142239`
- Retrieval time: `2026-12-18T14:57:07Z`
- SHA-256: `5ab3a903f23897840ca57977a959efa6f12959b6a97150d537dd77cf23c0c2df`
- Server: `https://api.zernio.com/v2`
- Live operation count: **1295**
- Live path count: **923**
- Reviewed Instagram Social operations: **170**
- Explicitly reviewed/excluded operations: **65**

The reviewed manifest is
`research/p1-04-5-zernio-completeness/zernio_instagram_operation_manifest.json`.

Revision `2.20261218.142239` keeps the operation and path counts unchanged: the owner-deferred creator-campaign metrics operation `getCreatorCampaignMetrics` gains an optional `period` query parameter (`lifetime`) for stored ads-day totals, and the shared `Usage` response schema gains required `isInvitedUser`, regenerated into `InstagramProviderUsage`. The included Instagram Social surface remains 170 operations with 65 explicit exclusions. Revision `2.20261216.142720` is a same-day additive refresh over `2.20261216.131309`: operation and path counts are unchanged, `listPosts` gained optional `createdBy`, `includeHidden` and `fields` query filters (wired into the typed operating request), deferred `listAdAccountAds` gained optional `accountId`, and the shared platform `PostLeg` response schemas gained `username` (including `instagramPostLeg`), which is regenerated into the typed projection. Revision `2.20261216.172224` keeps the operation and path counts unchanged: `listPosts` gained optional `search`, `tags` and `updatedSince` query filters (wired into `Posts.Search`, `Posts.Tags`, `Posts.UpdatedSince`) while its `sort` enum gained `status-asc` and `platform-asc` (the typed request continues to expose account-scoped scheduled sorts), and the shared `Post` response schema gained `queuedFromProfile` (regenerated into `InstagramProviderPost` and accepted by `Posts.Fields`). Revision `2.20261216.172224` keeps operation and path counts unchanged and adds optional `OrderEditJob.result.lineItems` (with nested unit price fields) to the shared response schema, regenerated into `InstagramProviderOrderEditJobResult` and two nested models. Revision `2.20261216.181225` adds one provider-global creator-campaign operation, `listCreatorCampaignSubmissionAds` (`GET /creator-campaigns/{campaignId}/submission-ads`, tag `Creators`), bringing the live provider to 1295 operations across 923 paths. It is explicitly excluded and owner-deferred as creator-campaign/extra creator-account surface outside the connected Instagram account scope; the reviewed Instagram Social included surface remains 170 operations with 65 explicit exclusions. The same refresh also adds optional automation response fields (`Automation.profileId`/`template`, `ActivatedAutomation.profileId`/`template`) and template summary fields (`name`, `version`, `latestVersion`), regenerating the typed projection; the differing `getAutomationTemplate` payload keeps the collision-suffixed `InstagramProviderAutomationTemplate7D7D3768` type. Revision `2.20261217.122132` keeps the operation and path counts unchanged: the webhook subscription event enum gains `automation.action.applied`, `automation.action.failed`, `automation.action.unknown`, `automation.check.completed` and `managed_ads.balance.low` (regenerated into the typed webhook request event enums), and the deferred Ads metrics operations `getAdMetrics`/`getCampaignMetrics` gain optional `connectionId` for live breakdowns; the included Instagram Social surface remains 170 operations with 65 explicit exclusions.

## Authorities checked

1. Live Zernio v2 OpenAPI above — normative request/response/path/schema authority.
2. Zernio official changelog: `https://requests.zernio.com/en/changelog`.
3. Zernio official December 10, 2026 product update:
   `https://zernio.com/blog/december-10-2026-product-updates`.
4. Previous P1-04.4 authority and research under
   `research/p1-04-4-zernio-instagram-v2/`.

OpenAPI is authoritative when prose and schema differ. Product/blog/changelog material is supporting release context, not a substitute for operation/schema proof.

## Provider update checks

Live Zernio provider drift and live projection checks are not part of blocking CI.
Deterministic pinned contract, projection, backend, and product tests remain blocking.
When an update review is wanted, manually dispatch `Verify Vitreum` with
`scope=zernio-updates`; the job runs both live checks in advisory mode, writes
`.ci/zernio-provider-updates.md` to the workflow run summary, and uploads the
document plus JSON reports as `zernio-provider-updates-<sha>` without failing on
provider changes. No scheduled or automatic provider-refresh job is configured;
the pinned authority and generated projection are refreshed only when an update is
chosen for implementation.

## Delta from the previous P1-04.4 pinned authority

Previous P1-04.4 pinned authority:

- version `2.20261210.133404`
- SHA-256 `abb622d1c2dd7b08b5f4d2801fb1cf84653e593be1445a4c32b4a12b55b606e8`
- 1214 provider operations
- 129 reviewed Instagram operations

Current provider-global count is 1262, a net count increase of **48** from that pinned authority. The prior full 1214-operation OpenAPI file was not committed, so an exact provider-global operationId additions/removals list cannot be reconstructed without fabricating evidence. P1-04.5 therefore records only exact deltas that can be proven from retained artifacts.

Exact reviewed Instagram-surface delta:

### Added

- `createPostWindow`
- `getPostWindow`
- `listPostWindows`
- `deletePostWindow`

The already-curated webhook event `post.tracking_completed` is the normal completion signal. Deleting/cancelling an open window does not imply that completion event.

### Removed from the Instagram-included surface

- `createPostEdit`

The operation still exists in Zernio, but the current live request discriminator has no `instagram` mapping. It is therefore explicitly excluded rather than falsely presented as an Instagram capability.

Two additional automation-settings operations were first detected by the live unclassified-operation guard on the intermediate version `2.20261211.155626` and remain present in the `2.20261211.160629` snapshot:

- `getAutomationSettings` — `GET /automations/settings`
- `updateAutomationSettings` — `PATCH /automations/settings`

Both directly control settings used by comment automations and are classified as `provider_operator`.

Net reviewed Instagram Social surface at that point: 129 + 4 - 1 + 2 = **134**.

### 2026-12-12 live refresh

The exact hosted refresh on `2.20261212.171027` reports **no method/path/operationId drift** for the curated Social contract and no unclassified relevant operation. Two additional provider-operator operations first caught by the unclassified-operation guard are retained in the reviewed Social surface:

- `purgeConversations`
- `updateWorkspaceInboxSync`

`getAd` remains explicitly excluded because Paid Ads is outside the P1-04.5 Instagram Social operating-plane scope. The resulting reviewed surface is **136 included operations** with **65 explicit exclusions**.

The provider changed selected schema metadata/closures without changing the emitted Vitreum C# type surface. `ZERNIO_FULL_PROJECTION_COVERAGE.json` therefore refreshes the current schema and closure hashes while `ZernioProviderModels.Generated.cs` remains byte-identical.

### 2026-12-16 live refresh

The provider revision `2.20261216.131309` / SHA-256 `ea462f96ea2ad4be8acdb149d43b0bd0d54c388ae39633fe9d0c6e1fa9a5381c` contains 1292 live operations across 921 paths. Two new Ads-tagged operations were detected and explicitly excluded from the Instagram Social surface:

- `createAdAccountRfPrediction` — `POST /ad-accounts/{adAccountId}/rf-predictions`
- `listPartnershipContent` — `GET /accounts/{accountId}/partnership-content`

Both are Paid Ads/add-on capabilities and are recorded as deferred outside the connected-Instagram-account implementation scope. All curated Social operation method/path tuples remained unchanged.

The reviewed request/response projection regenerated `ZernioProviderModels.Generated.cs` and `ZERNIO_FULL_PROJECTION_COVERAGE.json` for additive provider schema fields (including creative-test job variants, automation-run workflow/start details, additional CommentedPost/PostDeleteFilters/WebhookTest fields, and additional createWebhookTest event values). Newly optional `InstagramProviderComment` flags/replies are defaulted safely at the two existing consumer boundaries. Both `ops/verification/zernio_v2_contract_drift.py` and `ops/verification/zernio_v2_projection.py` now exclude documentation-only schema prose/examples from semantic hashes so provider wording edits are reported as revision churn rather than false contract drift.

## Relevant semantic/prerequisite findings

- `createComment` explicitly allows a connected account to comment on a post it did **not** publish. This proves provider support for a top-level external-target comment; it must not be inferred to prove every other external-comment subtype.
- `createCommentPrivateReply` is eligibility/time-window constrained: one private reply per eligible comment within the provider/platform window; retry semantics differ by provider response.
- Instagram post LIKE/UNLIKE requires **Facebook Login** under the current authority and is not currently eligible under Vitreum's `instagram_login` product baseline.
- The `liked` mutation within comment update is likewise Facebook-Login constrained; other comment moderation fields are not conflated with that sub-capability.
- `getAccountMention`, `listAccountMentions`, and `getProfileLookup` are Facebook-Login constrained for Instagram under the current authority.
- ordinary Story reads remain available, while the `type=live` Story variant is Facebook-Login constrained.
- account webhook-subscription read/repair is specifically relevant to Instagram Login and must not be generalized to every login method.
- current Vitreum product baseline remains `instagram_login`. Provider-supported Facebook-Login-only capabilities remain implemented/evidenced where applicable but are marked product-ineligible rather than rerouted elsewhere.

## Classification rationale

An operation is included only when it is an Instagram Social primitive in one of these bounded families:

- connection/account health and capabilities;
- posts/media/publishing;
- inbox/conversations/messages;
- comments/mentions;
- metrics/analytics/Post Windows;
- Instagram supporting discovery (sounds/hashtags/collaboration);
- narrow webhook/provider-operator support already owned by the Social/Zernio integration.

Paid Ads, Commerce, conversion Tracking, and unrelated provider domains are excluded from this task even when the prose contains the word “Instagram.”

The projection verifier also applies a repeatable candidate rule. Any future operation in strong Social tags, any operation whose live metadata explicitly mentions Instagram, and relevant comment/conversation/message automations must be either included or explicitly excluded. An unclassified candidate fails verification.

## Projection authority

`ops/verification/zernio_v2_projection.py` walks every included operation's documented request body and every successful response schema. Generated source:

`backend/src/Vitreum.Social/ZernioProviderModels.Generated.cs`

Field-level evidence:

`research/p1-04-5-zernio-completeness/ZERNIO_FULL_PROJECTION_COVERAGE.json`

Rules:

- documented constrained fields are typed;
- nested objects and arrays are typed recursively;
- documented string enums use open-enum value types so a new provider value is retained rather than rejected;
- generated objects use `JsonExtensionData` so new fields are retained before regeneration;
- normal consumer results return exactly one operation-specific typed payload; a duplicate full raw response is not retained;
- generated objects retain only fields unknown to the pinned schema through `JsonExtensionData`;
- recognized union variants retain only the typed variant, while a raw `Unknown` value is retained only when a future union shape matches none of the reviewed variants;
- unconstrained `JsonElement` remains only where the OpenAPI schema itself is genuinely unconstrained.

## Proof boundary

P1-04.5 performs component/contract proof. It does not perform destructive live writes and does not claim component proof as live provider proof. Read-only runtime QA belongs to P1-04.6 when separately authorized.
