# Zernio Knowledge Base

Current knowledge base for the **final selected Vitreum social provider, Zernio**. Discovery/acceptance is complete for the current Instagram core; production authority lives in `../ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md` and `../ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`.

## Final provider status

Zernio is the owner-selected production provider after the completed HookMyApp comparison and live two-tenant acceptance. HookMyApp material remains historical evidence only and must not be deleted or treated as an automatic fallback.

## Authority order

Use sources in this order when they disagree:

1. `sources/openapi.yaml` and current `docs.zernio.com` corpus.
2. Live API/MCP behavior captured during this evaluation.
3. Current GitHub repositories and SDKs.
4. CLI/Skill prose snapshots.

The CLI and Skill still contain older platform-count wording in places, so do not let those stale counts override the current OpenAPI/docs surface.

## Snapshot

- OpenAPI: v1.196.0
- OpenAPI operations: 939
- OpenAPI tags: 76
- Docs pages indexed from `llms.txt`: 1,132
- Sitemap URLs: 1,131
- Public GitHub repositories in the official org snapshot: 27
- Live authenticated MCP `tools/list`: 52 tools
- Public Docs MCP: 3 tools
- Official API Skill snapshot: 25 files
- CLI command forms indexed from the official README: 64

Machine-readable indexes live in `indexes/`.

## Final focused production evidence

- `notes/REVOCATION_COMMENT_ACCEPTANCE.md` — live fresh-comment webhook and real Meta-side token-revocation/recovery evidence.
- `notes/VERIFY_PRICING_AND_BRANDING_CLOSURE.md` — definitive public Verify-pricing disposition and Instagram white-label/BYO Meta-app boundary.
- `notes/PRODUCTION_SECURITY_DATA_POLICY.md` — standards-grounded production session, abuse-control, retention and PostgreSQL baseline.
- `notes/FEATURE_PARITY_DECISION.md` — final Instagram capability/live-evidence matrix.
- `notes/CONSTRAINT_ARCHITECTURE_AUDIT.md` — no-arbitrary-constraints/event-first audit plus production policy closure.

## Vitreum-relevant connection model

Zernio's documented SaaS model maps cleanly to Vitreum:

`Vitreum customer -> Zernio Profile -> one or more connected social accounts`

Profiles are free. For Vitreum, use one Profile per customer and persist the `profileId` on the Vitreum tenant.

For Instagram, the preferred connection mode is the default `instagram_login` flow:

`Vitreum -> instagram.com OAuth -> Vitreum redirect_url`

No Facebook Page is required. The supported scopes needed by Vitreum are:

- `instagram_business_basic`
- `instagram_business_content_publish`
- `instagram_business_manage_insights`
- `instagram_business_manage_comments`
- `instagram_business_manage_messages`

Use `scopes=posting,analytics,comments,messaging`; do not request ads for the current Vitreum product.

## Live proof captured 2026-10-01

A real Zernio account was created self-service using the existing Google session.

A real authorized current Instagram test account completed the Zernio Instagram connection flow. The browser moved directly from Zernio's dashboard to an official `www.instagram.com/oauth/...` page. No Zernio-branded intermediate authorization page was observed.

The callback returned success and server-side `GET /v1/accounts` subsequently returned exactly one connected Instagram account. The initial list had a short eventual-consistency delay; the account appeared on the next reads. Browser redirect alone is therefore not treated as connection truth.

A separate Vitreum-branded PoC under `poc/zernio_connection/` now creates a tenant-specific Profile and obtains a documented official Instagram `authUrl`. Its local launch route was verified to redirect to `https://www.instagram.com/oauth/authorize`.

## Pricing snapshot

Connected-account pricing is graduated and prorated daily:

- accounts 1-2: free, no card required
- accounts 3-10: $6/account/month
- accounts 11-100: $3/account/month
- accounts 101+: $1/account/month

Profiles are free. All connected accounts include publishing, analytics, inbox and ads APIs. Posts are not separately metered by Zernio.

Outbound messages: first 10,000/month free, then $0.0001/message. Incoming messages, reads, comment replies and failed sends do not consume this message meter.

Paid usage is self-service with a card on file. The live Billing UI exposed an ordinary Add card flow and no required sales call, company onboarding, or Instagram-specific KYC. The KYC references in the docs apply to regulated phone-number provisioning, not Instagram.

## Developer surfaces

- REST/OpenAPI: one current OpenAPI 3.1 contract
- CLI: `@zernio/cli`, JSON-first, browser auth or API key
- Hosted MCP: `https://mcp.zernio.com/mcp`
- Public Docs MCP: `https://docs.zernio.com/api/mcp`
- Official Skill: `zernio-dev/zernio-api`
- CLI also ships its own `SKILL.md`
- SDKs: Node, Python, Go, Ruby, PHP, Rust, .NET, Java

The hosted MCP exposes a curated core set directly and a long-tail discovery mechanism through `search_tools` / `call_tool`.

## Webhook contract

For endpoints configured with a secret:

`X-Zernio-Signature = lowercase hex HMAC-SHA256(raw request body, endpoint secret)`

Compare before parsing the JSON body. Delivery is at least once; deduplicate by payload `id`. Return 2xx within five seconds.

Important Vitreum events include:

- `account.connected`
- `account.disconnected`
- `message.received`
- `message.sent`
- `message.delivered`
- `message.read`
- `message.failed`
- `reaction.received`
- `referral.received`
- `comment.received`
- `analytics.synced`
- `post.platform.published`
- `post.platform.failed`

## Extra Zernio product surface

Zernio also exposes higher-level products that Vitreum does not need to adopt for the provider boundary:

- contacts/CRM
- broadcasts
- sequences
- event-driven workflows
- comment-to-DM automations
- ads APIs
- commerce/catalogs
- phone/SMS/WhatsApp/iMessage/RCS
- Meta Business Agent APIs with knowledge files, websites, FAQs, skills, MCP connectors, tools, budgets and evals

These are optional provider capabilities, not part of Vitreum's required Instagram transport contract.

## Security

Never store or print the Zernio API key, Instagram credentials, OAuth state, webhook secret or callback tokens in plaintext project documents.

The local Zernio PoC stores secrets under `poc/zernio_connection/.state/`, encrypted at rest. That directory is ignored by Git.
