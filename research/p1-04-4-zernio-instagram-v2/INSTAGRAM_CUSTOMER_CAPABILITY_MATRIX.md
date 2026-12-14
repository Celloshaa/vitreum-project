# Instagram customer capability inventory

The owner’s 2026-12-13 parity decision supersedes the narrower customer scope in the original onboarding report and projection inventory. Instagram features need operation, payload and product coverage. Each owner-relevant operation needs a customer or authorized operator path, or an explicit owner-approved exclusion.

[Operation and payload inventory](instagram_customer_capability_matrix.json) starts with the 129 curated operations and reconciles them against the newer projection inventory and live v2 OpenAPI. It includes earlier exclusions because automation, ads, catalog and provider access restrictions need individual evidence under the new scope. An operation marked `missing_must_implement` is open until customer reachability and every applicable field are proven. The matrix records existing adapter and field mappings separately, so a partially mapped operation cannot pass as customer parity. Fields without verified applicability or a mapping are open, including properties shared with other platforms that still need classification.

The hosted drift check verifies coverage of the source inventories, the current Instagram and shared publishing paths, and the adapter mappings recorded in the matrix. It reports operation counts by status. A completed operation must name its customer path and tests, and all its inventoried payload fields must have a disposition.

The current provider contract confirms Facebook Login restrictions on sounds, collaboration invites, post collaborators and hashtags. Instagram like/unlike is limited to Meta app roles with the provider's Standard Access permission. Published-post edits still omit Instagram from the v2 request discriminator. The conversation deletion endpoint erases Zernio's stored inbox copy and does not erase the Instagram thread. These differences affect eligibility and product wording.

## Coverage at commit `50694d95f4007ad523e18a0806e1798bbd10007f`

| Matrix status | Operations |
| --- | ---: |
| Implemented | 24 |
| Missing customer or operator coverage | 139 |
| Proposed operator-only classification | 28 |
| Other platforms | 16 |
| Provider-restricted | 2 |

The customer paths include the publishing composer, hashtag and Reel audio discovery, collaboration invites, post review, organic comments, and the Instagram inbox. The inbox path covers conversation search, message search, interactive replies, download-link refresh, reactions, archive, reopen, read receipts, and messaging-profile settings. Organic comment moderation respects the provider’s per-comment affordances. Meta ad comments are still open.

The 28 proposed operator classifications cover shared OAuth apps and redirect domains, provider profile containers, and team webhook administration. Each row has its operation ID and provider path in the JSON inventory. These classifications still require an authorized operator path or an explicit owner decision before closure.

[Webhook inventory](instagram_v2_webhook_event_manifest.json) distinguishes the v1 subscription contract used by Vitreum from v2 event names and documented events outside the subscription enums. The existing 35 runtime registrations remain the typed authority. Reconnect is an `account.connected` delivery with `account.reconnected=true`. The current delivery and failure events enumerate other platforms. A v2-only job or automation-run event requires a v2 envelope and account-scope review before it can count toward parity.

Provider evidence: [v1 OpenAPI](https://zernio.com/openapi.json), [v2 OpenAPI](https://zernio.com/openapi-v2.json), [Instagram platform reference](https://docs.zernio.com/platforms/instagram).
