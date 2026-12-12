# Zernio vs HookMyApp Question-Parity Matrix

Status: 2026-10-02. Goal: ensure every material question asked during the HookMyApp investigation has an explicit Zernio answer or an OPEN acceptance item.

Evidence labels:
- LIVE_PROVEN: observed against the real Zernio account / public Vitreum PoC.
- CURRENT_OFFICIAL_DOC: current Zernio documentation.
- CURRENT_OPENAPI: current official Zernio OpenAPI snapshot.
- CURRENT_GITHUB: official zernio-dev repositories.
- OPEN: still requires live acceptance or vendor clarification.

| Topic | Zernio answer | Status |
|---|---|---|
| Customer/SaaS tenancy | Official model is one free Zernio Profile per customer/user. Persist profileId and accountId; one profile holds at most one account per platform. | CURRENT_OFFICIAL_DOC |
| Vitreum user identity | Use Instagram platformUserId as the stable Vitreum identity. Never use Zernio accountId, profileId, username or browser cookie as product identity. | LIVE_PROVEN / CODE_OBSERVED |
| Signup/login | First Instagram OAuth proves platformUserId and creates/binds the Vitreum user. The current PoC then uses provider-independent Vitreum username/password for recurring login; login/logout do not control the Instagram connection. | LIVE_PROVEN |
| Cold login from a new device | Current acceptance path is normal Vitreum username/password, so a returning user does not need Instagram OAuth. Zernio Verify WhatsApp remains a future adapter; no documented free Verify path exists. | LIVE_PROVEN PoC / production auth hardening OPEN |
| Supported OAuth contract | GET /v1/connect/instagram with profileId, loginMethod=instagram_login, redirect_url and selected scopes. Returned authUrl is the supported contract. | CURRENT_OPENAPI + LIVE_PROVEN |
| First visible hop | Returned authUrl goes directly to Instagram. No Zernio-branded page is required for Instagram Login. | LIVE_PROVEN |
| Meta consent identity | Instagram displays **Social Media Connector**. It does not display Zernio, but it also does not display Vitreum. | LIVE_PROVEN |
| Instagram BYOK / own Meta app | No current public Zernio OpenAPI/docs/GitHub contract was found for custom Instagram Meta App credentials. Public BYOK evidence applies to other surfaces (not Instagram). | CURRENT_OFFICIAL_DOC/GITHUB; no supported path found |
| Full Vitreum Meta identity without App Review | Not supported by current public evidence. Making the Meta app identity Vitreum would require a Vitreum-owned Meta app, which reintroduces Meta App Review/Advanced Access for third-party customers. | CLOSED limitation |
| Custom/CNAME provider onboarding domain | Not needed for default Instagram Login because the visible start is Vitreum and authUrl is Instagram. Provider callback remains zernio.com internally/inside Meta app registration. | LIVE_PROVEN |
| Connect completion truth | Browser query is correlation only; backend re-reads exact account/profile and account health before authenticating Vitreum user. | IMPLEMENTED / LIVE_PROVEN |
| Cancel/race | Vitreum keeps attemptId and cancel state. Zernio supplies request_id/stage/error on OAuth redirects. Success is server-verified. | IMPLEMENTED; more race stress testing OPEN |
| Disconnect | `DELETE /v1/accounts/{accountId}` is command-only locally; signed `account.disconnected` is the provider-truth transition. LIVE UI test preserved the Vitreum user and later password login while disconnected. | LIVE_PROVEN event-first |
| Reconnect | `reconnectAccountId` is documented. Separate reconnect of `vitreum_1` succeeded; signed `account.connected` projected the same Vitreum identity back to connected. Historical event replay is bounded by the current OAuth attempt. | LIVE_PROVEN event-first |
| Token/session invalidation | Signed `account.disconnected` + health are recovery signals; normal disconnect/reconnect lifecycle is LIVE. Forced token revocation remains an optional non-blocking incident test. | LIVE_PROVEN normal lifecycle / optional forced revoke OPEN |
| Signed inbound events | Raw-body HMAC-SHA256 verification, durable stable-id dedupe and SSE are LIVE publicly. Real routed `analytics.synced`, `account.connected`, `account.disconnected`, and 13 `post.external.created` events are in the acceptance DB. | CURRENT_OFFICIAL_DOC + LIVE_PROVEN real events |
| Webhook race | account.connected may arrive before Vitreum callback bind. Event is persisted first and late-bound to the account/user after identity reconciliation. | LIVE_PROVEN race + IMPLEMENTED fix |
| DM inbound/read | Existing conversation/history reads and mark-read are LIVE. A genuinely fresh signed `message.received` is intentionally OPEN for the `vitreum_2` task so the 24h messaging window is real. | PARTIAL LIVE / fresh inbound OPEN |
| DM outbound | Normal text/attachments/reactions are in the current contract. Fresh-window normal send/reaction remains OPEN for `vitreum_2`. LIVE HUMAN_AGENT attempt returned Meta 403 because the managed app lacks that permission; HookMyApp current app has the same limitation. | CURRENT_OFFICIAL_DOC + LIVE limitation; fresh normal send OPEN |
| Comments | List plus public reply, private reply, hide, unhide and delete are LIVE on account one. Comment-like remains limited-release and is not credited as general parity. A fresh `comment.received` event is not present in the current event DB. | LIVE_PROVEN writes / inbound event OPEN |
| Mentions / story replies | Mentions API and story-reply/comment-to-DM automation surfaces exist. | CURRENT_OPENAPI/DOC |
| Profile/media reads | Account metadata/profileData + analytics/external post sync provide profile/content data. | LIVE_PROVEN |
| Analytics | Generic post analytics plus Instagram account insights, follower history, demographics, live/final Story metrics. | CURRENT_OFFICIAL_DOC; generic analytics LIVE_PROVEN |
| Publishing | Image/feed, Reel, Story and carousel all published LIVE. Scheduling and extra creation options remain contract-backed. Provider/platform quota is read from provider rather than imposed locally. | LIVE_PROVEN core publishing |
| Unsupported Instagram features | No personal-account posting, live video, Guides, Story stickers/link stickers, filters or product tags; location search is not provided. | CURRENT_OFFICIAL_DOC |
| API surface | REST base https://zernio.com/api/v1; current snapshot version 1.196.0, 614 paths / 939 operations. | CURRENT_OPENAPI |
| CLI | Official @zernio/cli, browser login or API key, JSON output, account/inbox/post/analytics/usage/etc commands. | CURRENT_GITHUB/DOC |
| MCP | Hosted authenticated account MCP + public docs MCP. Account MCP uses a context-efficient core/lazy-discovery model. | CURRENT_OFFICIAL_DOC + captured tools/list |
| Skills | Official API Skill, CLI Skill and social-media integration best-practices Skill are public. | CURRENT_GITHUB |
| SDKs | Official Node, Python, Go, Ruby, Java, PHP, .NET and Rust SDKs from the same OpenAPI. | CURRENT_GITHUB/DOC |
| Rate limits | 0-2 accounts 60 req/min; 3-2000 600 req/min; 2001+ 1200 req/min; analytics has derived per-second caps. Respect headers/Retry-After. | CURRENT_OFFICIAL_DOC |
| Instagram posting limit | 100 posts/rolling 24h according to current Instagram/Zernio docs; query publishing-limit rather than hardcode in product. | CURRENT_OFFICIAL_DOC |
| Logs/observability | Unified logs for publishing/connections/webhooks/messaging/API requests, current docs say 90-day retention; X-Request-Id/request_id correlation is documented. | CURRENT_OFFICIAL_DOC |
| Pricing unit | Connected-account-days / 30 with graduated tiers and $12 monthly account credit. Profiles free. | CURRENT_OFFICIAL_DOC |
| Connected account pricing | 1-2 free; gross units 1-10 $6, 11-100 $3, 101+ $1, then $12 monthly account credit. 10 full-month accounts = $48 net; 20 = $78. | CURRENT_OFFICIAL_DOC |
| Publishing billing | No Zernio per-post charge under current self-serve connected-account pricing; platform limits still apply. | CURRENT_OFFICIAL_DOC |
| Messaging billing | First 10,000 outbound messages/team/month free, then $0.0001/message. Reads/inbound are not this outbound meter. | CURRENT_OFFICIAL_DOC |
| Payment | Self-service card-on-file. Live dashboard exposes Stripe-secured Add Card flow; up to 3 cards. Billing details/address for invoice; VAT/tax ID optional. | LIVE_PROVEN + CURRENT_OFFICIAL_DOC |
| Legal entity / KYC | No company/KYC requirement found for normal Instagram API self-service. KYC in docs applies to regulated phone-number products. | CURRENT_OFFICIAL_DOC / LIVE signup |
| Procurement | No sales call, quote or contract required for self-service at current published scale. Enterprise is optional. | CURRENT_OFFICIAL_DOC |
| Support/SLA | Dashboard support chat exists; Enterprise offers dedicated Slack/engineering. No public contractual self-service SLA was found. Marketing uptime claims are not treated as an SLA. | ANSWERED with limitation |
| Security/compliance | Trust Center currently reports SOC 2 Type II and GDPR, DPA/security documents available via trust portal. | CURRENT_OFFICIAL |
| SaaS / white-label product use | Official Build-a-Platform guide and customer examples explicitly target SaaS/agencies with one profile per customer and headless OAuth. | CURRENT_OFFICIAL_DOC |
| Reseller legal wording | Technical SaaS use is explicitly documented; public Terms do not separately enumerate a special “reseller license”. A formal contractual resale opinion would require legal/vendor confirmation, not technical inference. | PARTIAL legal wording |
| Workspace/account scale | Profiles are unlimited on current self-service usage pricing; connected accounts self-service past 2,000 at published $1 rate, subject to API/rate limits. | CURRENT_OFFICIAL_DOC |
| Lock-in / migration | Product-owned user identity must be Instagram platformUserId, not provider ids. Core data can be read through API, but OAuth grants/tokens are provider-managed and are not portable; switching providers requires reauthorization. | ARCHITECTURE conclusion |
| Extra AI/CRM/automation | Zernio offers contacts, sequences, workflows, ads, commerce, telephony and AI-agent surfaces. Vitreum should not depend on them for its own AI/knowledge/CRM domain logic. | CURRENT_OFFICIAL_DOC |
| Scout/public trends | Not a transport-provider requirement. Keep Scout/public trend discovery outside the Zernio dependency. | PRODUCT boundary |

## Remaining acceptance items before provider replacement decision

Blocking:
1. `vitreum_2` must bind to a second Vitreum user/profile/account with no cross-tenant data/event/session leakage.
2. A fresh inbound DM on `vitreum_2` must produce the signed inbound event and permit a normal reply + mark-read + reaction inside Meta's 24-hour window.

Explicitly non-blocking / not to manufacture:
- A forced token-revocation incident may be tested later; normal event-first disconnect/reconnect already passed.
- A fresh comment-received event is not manufactured merely to fill the event DB because account-one comment write/moderation parity is already LIVE.
- Public self-service support incident behavior remains observational; do not contact Zernio merely to manufacture evidence.

## Decision-relevant delta vs HookMyApp

Zernio removes the unsupported first-hop workaround: the documented API already returns a direct Instagram authorization URL. Its pricing is per connected account rather than pooled Actions, profiles are free, and outbound-message overage is extremely small after a 10k free pool. It still cannot make the Meta consent app identity say “Vitreum” on the current self-service Instagram path.
