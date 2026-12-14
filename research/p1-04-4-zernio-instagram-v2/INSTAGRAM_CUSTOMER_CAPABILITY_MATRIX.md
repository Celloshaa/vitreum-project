# Instagram customer capability inventory

The owner’s 2026-12-13 parity decision supersedes the narrower customer scope in the original onboarding report and projection inventory. Instagram features need operation, payload and product coverage. Each owner-relevant operation needs a customer or authorized operator path, or an explicit owner-approved exclusion.

[Operation and payload inventory](instagram_customer_capability_matrix.json) starts with the 129 curated operations and reconciles them against the newer projection inventory and live v2 OpenAPI. It includes earlier exclusions because automation, ads, catalog and provider access restrictions need individual evidence under the new scope. An operation marked `missing_must_implement` is open until customer reachability and every applicable field are proven. The matrix records existing adapter and field mappings separately, so a partially mapped operation cannot pass as customer parity. Fields without verified applicability or a mapping are open, including properties shared with other platforms that still need classification.

The hosted drift check verifies coverage of the source inventories, the current Instagram and shared publishing paths, and the adapter mappings recorded in the matrix. It reports operation counts by status. A completed operation must name its customer path and tests, and all its inventoried payload fields must have a disposition.

The current provider contract confirms Facebook Login restrictions on sounds, collaboration invites, post collaborators and hashtags. Instagram like/unlike is limited to Meta app roles with the provider's Standard Access permission. Published-post edits still omit Instagram from the v2 request discriminator. The conversation deletion endpoint erases Zernio's stored inbox copy and does not erase the Instagram thread. These differences affect eligibility and product wording.

## Current inventory

| Matrix status | Operations |
| --- | ---: |
| Implemented in source | 70 |
| Missing customer or operator coverage | 60 |
| Deferred outside the intended Instagram setup | 32 |
| Operator scope, disposition open | 30 |
| Other platforms | 17 |
| Provider-restricted | 3 |

The customer paths include the publishing composer, hashtag and Reel audio discovery, collaboration invites, post review, organic comments, and the Instagram inbox. The inbox path covers conversation search, message search, interactive replies, download-link refresh, reactions, archive, reopen, read receipts, and messaging-profile settings. Organic comment moderation respects the provider’s per-comment affordances. The publishing history offers retry on the existing Instagram destination, permanent hide, removal of unpublished provider posts, and comment controls on published posts. The provider says removing a live Instagram post returns HTTP 400, even though its shared request enum includes Instagram. Customers can inspect the bytes behind a public media URL before publishing, with Instagram size-limit feedback. The inbox additionally supports tag filters, oldest-first sorting, unread and total counts, and an Admin incremental read. Inbox ad attribution still needs a typed projection. Meta ad comments are still open.

The 65 legacy exclusions and 25 catalog-only rows were rechecked against v2 OpenAPI version `2.20261214.10925`. The JSON inventory records the current provider operation on each reviewed row. It keeps shared capabilities open when the provider supports an Instagram use, including branded-content permissions, paid Meta delivery, catalog sync, post import, and the Instagram automation lifecycle. The Google Ads and LinkedIn conversion-destination operation accepts only those ad platforms. Instagram repost scheduling now reaches the existing typed PATCH and DELETE mappings from Publishing, including interval, first eligible date, copy and date limits, and alternate captions.

The dashboard exposes account-owned post tracking and Instagram post and inbox metrics. Tracking accepts an owned native or stored post ID, or an Instagram link with a scoped import job. Post analytics supports scoped ID lookups, grouped metrics, publication filters, reading samples and authenticity, and a profile-bound change cursor. Inbox metrics supports provider grouping, source and date filters, cursor pagination, and provider or native conversation IDs after ownership checks. Conversation previews stay in Inbox.

The 30 operator rows cover shared OAuth apps and redirect domains, provider profiles, team webhooks, and the workspace-wide automation click-tracking setting. Operator work or an explicitly approved equivalent remains open. The provider’s team webhook endpoints can expose shared signing material or payloads and can change delivery for multiple profiles. The Instagram automation catalog, designs and run management remain open for customer consumption.

[Webhook inventory](instagram_v2_webhook_event_manifest.json) distinguishes the v1 subscription contract used by Vitreum from v2 event names and documented events outside the subscription enums. The existing 35 runtime registrations remain the typed authority. Reconnect is an `account.connected` delivery with `account.reconnected=true`. The current delivery and failure events enumerate other platforms. A v2-only job or automation-run event requires a v2 envelope and account-scope review before it can count toward parity.

Provider evidence: [v1 OpenAPI](https://zernio.com/openapi.json), [v2 OpenAPI](https://zernio.com/openapi-v2.json), [Instagram platform reference](https://docs.zernio.com/platforms/instagram).

2026-12-14 inbox milestone closes `getConversation`, `createTypingIndicator`, and `createThreadControlChange` through the selected conversation details. Typed participants and Instagram referrals are visible, typing reports the provider’s best-effort result, and routing supports release/take/pass/request with provider prerequisites. Media tickets and deletion/routing receipts retain their typed ledger results on retry, with account ownership checks on upload references. This hardening adds no parity rows. Focused backend [49353170066](https://github.com/Celloshaa/vitreum-project/actions/runs/49353170066) and frontend [49352730629](https://github.com/Celloshaa/vitreum-project/actions/runs/49352730629) passed. Both canonical tasks remain in progress. The next bounded family is account status, settings and relationship coverage.
