# Zernio OpenAPI Index

Authority: exact byte-for-byte snapshot of `https://zernio.com/openapi.yaml`.

- OpenAPI: 3.1.0
- Zernio API version: 1.196.0
- Paths: 614
- Operations: 939
- Base documented API: `https://zernio.com/api/v1`

Important product areas:
- Profiles: tenant/brand grouping.
- Accounts: list/get/update/disconnect/health.
- Connect: OAuth and platform connection flows.
- Posts/Media/Validate: publishing and media preparation.
- Messages/Comments/Mentions: unified inbox and moderation.
- Analytics + Inbox Analytics: first-party performance.
- Webhooks: signed event delivery.
- Usage/Billing: spend and metering.
- API Keys: scoped credential lifecycle.

Instagram-specific plus generic surface includes:
- Instagram account insights, follower history and demographics.
- active Stories and per-Story insights.
- publishing limit and optional audio catalog operations.
- feed, carousel, Story and Reel publishing through generic Posts.
- DMs through generic Inbox conversations/messages.
- comments/replies/delete/hide/unhide/private reply through generic Comments.
- Instagram ice breakers.
- comment-to-DM automation.
- account health and reconnect state.

Do not equate the number of paths containing the word “instagram” with coverage: most Instagram posting and inbox operations are intentionally platform-agnostic generic endpoints.
