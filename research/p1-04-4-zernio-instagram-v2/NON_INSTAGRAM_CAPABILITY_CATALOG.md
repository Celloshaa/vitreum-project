# Zernio capability catalog outside the Instagram runtime

Source: `../p1-04-3-zernio-capabilities/capability_groups.json`. Every entry below is NOT IMPLEMENTED / catalog only in this work package. Shared provider families may have a separate curated Instagram subset; this catalog does not authorize their general runtime surface.

| Provider family | Classification | Description |
| --- | --- | --- |
| API keys | NOT IMPLEMENTED / catalog only | Create, list, inspect and revoke API credentials for a team/workspace. |
| Account groups | NOT IMPLEMENTED / catalog only | Organize connected accounts into reusable groups for targeting and operations. |
| Accounts | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Manage connected channel accounts, platform settings, capabilities, limits, health and account-level resources. |
| Address book | NOT IMPLEMENTED / catalog only | Search people and groups live from connected Google or Microsoft address books. |
| Ads | NOT IMPLEMENTED / catalog only | Full ad infrastructure: managed businesses, ad accounts, campaigns, ad sets, creatives, assets, targeting, budgets, recommendations, billing setup and platform-specific controls. |
| Auth | NOT IMPLEMENTED / catalog only | Inspect the current API key/OAuth token, its owner/team, access restrictions and rate-limit context. |
| Automations | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Create and operate automation templates and automation logic including workflow, sequence and comment/engagement automation capabilities. |
| Balance | NOT IMPLEMENTED / catalog only | Read and fund the prepaid balance, preview charges and manage top-up lifecycle. |
| Blogs | NOT IMPLEMENTED / catalog only | Manage blogs and articles on connected commerce/CMS platforms, including drafts, publishing and scheduling. |
| Branded calling | NOT IMPLEMENTED / catalog only | Register businesses and branded caller identities so supported calls can display verified brand information. |
| Broadcasts | NOT IMPLEMENTED / catalog only | Create, schedule, send, cancel and measure bulk message broadcasts and recipient delivery. |
| Business agent | NOT IMPLEMENTED / catalog only | Configure Meta/WhatsApp Business Agent onboarding, business knowledge, settings, handoff, audiences and AI budgets. |
| CRM records | NOT IMPLEMENTED / catalog only | Read and modify contacts/leads/deals in connected CRMs and log CRM activities. |
| Calendar events | NOT IMPLEMENTED / catalog only | Create, read, update and delete connected-calendar events, recurring instances and RSVPs. |
| Calendars | NOT IMPLEMENTED / catalog only | List connected calendars, query free/busy time and find multi-participant availability. |
| Calls | NOT IMPLEMENTED / catalog only | Place and inspect phone/WhatsApp calls, estimate cost, manage WebRTC browser calling and call permissions. |
| Comments | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Read social comments, post/reply, send private replies and perform supported moderation actions. |
| Commerce | NOT IMPLEMENTED / catalog only | Operate connected stores: products, variants, inventory, collections, orders, fulfillment, returns, locations and sales channels. |
| Connected apps | NOT IMPLEMENTED / catalog only | List and revoke authorized OAuth/AI applications that still hold access to the Zernio account. |
| Connections | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Connect channels and mailboxes, configure hosted connect, custom OAuth apps and platform-specific authorization flows. |
| Contacts | NOT IMPLEMENTED / catalog only | Maintain Zernio-native contacts, channels, tags and custom fields, including bulk/contact-enrichment workflows. |
| Conversations | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Unified inbox infrastructure for conversations, messages, attachments, sending, editing, read/archive state and channel-specific messaging. |
| Creator portal | NOT IMPLEMENTED / catalog only | Creator-facing portal flows for campaign joining, account connection, submissions, drafts, samples, earnings and payout setup. |
| Creators | NOT IMPLEMENTED / catalog only | Run creator/influencer campaigns, invitations, participants, submissions, approvals, earnings and campaign lifecycle. |
| Discord | NOT IMPLEMENTED / catalog only | Operate Discord server resources such as members, roles, channels and supported community/message actions. |
| Email | NOT IMPLEMENTED / catalog only | Operate connected email inboxes: threads/messages, labels, attachments, sending and mailbox state. |
| External posts | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Read and synchronize posts that were published outside Zernio. |
| Feedback | NOT IMPLEMENTED / catalog only | Submit structured product feedback or bug reports to Zernio support infrastructure. |
| Files | NOT IMPLEMENTED / catalog only | Upload, inspect, retrieve and manage files used by other Zernio capabilities. |
| Google Business | NOT IMPLEMENTED / catalog only | Operate Google Business locations and related profile data, media, reviews, menus/services and place actions. |
| Jobs | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Poll and retrieve results of asynchronous long-running API operations. |
| Logs | NOT IMPLEMENTED / catalog only | Read developer/request execution logs exposed by Zernio. |
| Media | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Validate media and run upload/complete-upload workflows for publishable files. |
| Mentions | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Read supported social mentions and mention-related resources. |
| Metrics | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Read normalized and platform-specific analytics for accounts, posts, ads, audiences and reporting catalogs. |
| Operations | NOT IMPLEMENTED / catalog only | Search/discover the current API operation catalog itself. |
| Payouts | NOT IMPLEMENTED / catalog only | Manage creator-campaign payout ledgers, balances, payables, batch previews and payout batches. |
| Phone numbers | NOT IMPLEMENTED / catalog only | Search, purchase, port, inspect, configure and release phone numbers and regulatory/carrier state. |
| Posts | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Create, validate, schedule, publish, update, retry, inspect and delete supported social posts. |
| Profiles | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Group accounts and resources into profiles and move profile-owned resources across workspaces. |
| Queues | NOT IMPLEMENTED / catalog only | Create recurring publishing queues and inspect/manage their schedule slots. |
| RCS | NOT IMPLEMENTED / catalog only | Register RCS brands/agents, configure agents and submit carrier launch requests. |
| Reviews | NOT IMPLEMENTED / catalog only | Read and reply to supported Google Business/Facebook reviews. |
| SMS | NOT IMPLEMENTED / catalog only | Manage SMS sender identities, carrier lookups, opt-outs, registrations and messaging compliance infrastructure. |
| Support | NOT IMPLEMENTED / catalog only | Run and inspect Zernio's support-assistant jobs. |
| Team | NOT IMPLEMENTED / catalog only | Manage members, roles, invitations, join requests and team-management audit history. |
| Tracking | NOT IMPLEMENTED / catalog only | Server-side conversion/event infrastructure: event ingestion, forwarding rules/destinations, attribution, consent, tracking sites and custom endpoint tests. |
| Usage and billing | NOT IMPLEMENTED / catalog only | Read usage/billing and manage billing/payment-method/plan operations where credential type permits. |
| Verify | NOT IMPLEMENTED / catalog only | Send and verify one-time codes over supported SMS or WhatsApp channels. |
| Webhooks | General family catalog-only beyond the [curated Instagram subset](instagram_v2_operation_manifest.json); optional automation primitives deferred | Create event subscriptions, manage signing credentials, test delivery, inspect logs/events and redeliver where supported. |
| WhatsApp | NOT IMPLEMENTED / catalog only | WhatsApp infrastructure including sandbox, templates, account setup, flows, calling and related platform controls. |
| Workspaces | NOT IMPLEMENTED / catalog only | Create and manage workspaces and workspace-scoped API credentials. |
| X | NOT IMPLEMENTED / catalog only | Use supported X/Twitter read and engagement actions such as search, retweet, bookmark and follow. |
| iMessage | NOT IMPLEMENTED / catalog only | Provision and manage iMessage senders, registration, opt-in links, branding/contact-card and sender lifecycle. |
