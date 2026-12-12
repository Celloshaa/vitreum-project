# HookMyApp Runtime Surface Matrix

Updated: 2026-09-30
Purpose: choose the simplest official HookMyApp surface for each Vitreum responsibility. This is a decision aid, not an imposed architecture.

| Surface | Official intended caller | Best-fit Vitreum use | Runtime dependency | Local resource shape | Current conclusion |
|---|---|---|---|---|---|
| SaaS customer workspaces + onboarding links | SaaS backend / operator | One isolated HookMyApp customer workspace per Vitreum tenant; customer Instagram connect | REST/API or one-off CLI/MCP | remote service | Required concept for Vitreum multi-tenancy |
| Public REST API `api.hookmyapp.com` + `hmok_` | Shipped backend code | create customers, mint onboarding links, resolve channels, webhook config, delivery logs, tokens/env, support/control-plane operations | HTTPS only | negligible client overhead | Canonical runtime control-plane per vendor docs |
| Gateway `gateway.hookmyapp.com/meta/...` + `hmat_` | Application data plane | Instagram/WhatsApp/Facebook outbound messages and raw Meta-compatible operations where documented | HTTPS only | negligible client overhead | Vendor-recommended path for new outbound integrations |
| Signed webhook destination | Deployed backend | Primary inbound DM/comment/event stream | public HTTPS endpoint | Vitreum web server + queue/store | Canonical deployed inbound path; event-first |
| Event subscriptions | Additional consumers | Extra independent event sink without replacing main webhook | public HTTPS endpoint | one more consumer endpoint | Use only when there is a real second-consumer need |
| Recent channel events | Operator/app read | reconciliation/sample/debug | REST/MCP | remote read | Not a history feed and not primary live transport |
| Delivery logs | Operator/app read | delivery diagnostics, response/status evidence | REST/CLI/MCP | remote read | Support/observability path |
| CLI `@gethookmyapp/cli` | Human/agent at terminal | login, local setup, channel inspection, billing/support, env/token operations, health | Node.js 20+ | current listener observed ~166 MB RSS plus Cloudflared ~38 MB RSS when tunneling | Dev/ops tool; not required on normal Vitreum request path |
| `channels listen` | Local dev / always-on self-hosted agent/server | deliver one real channel to localhost without owning public HTTPS ingress | CLI + Cloudflared | one long-running Node CLI + tunnel process per active channel path | Official and useful for dev/self-hosted; public webhook is simpler for centralized multi-tenant backend |
| Hosted operational MCP `api.hookmyapp.com/mcp` | MCP-capable agent | structured account operations without shell | hosted MCP client session | no HookMyApp server to host locally | Optional Developer/ops convenience, not customer runtime requirement |
| Docs MCP `docs.hookmyapp.com/mcp` | Agent/research | read-only product/docs discovery | hosted MCP | negligible | Discovery convenience |
| Agent Skill | Coding/ops agent | vendor-authored workflows, caveats, scripts/assets/references | none at product runtime | text/scripts on agent machine | Guidance/discovery surface; cross-check for drift |
| Official webhook starter kit | Developer reference / starter | example receiver, logs/chat/comments/publish/insights | Node.js 20+ Express app | small Node service | Reference implementation, not a requirement to replace Vitreum FastAPI |
| Dashboard | Human operator | OAuth observation, org/API key creation, billing settings, browser-only controls | browser | none on Vitreum backend | Operator surface; not customer product UI |
| Direct Meta API with own token | Existing direct integrations | bypass gateway when already owning Meta token lifecycle | Meta Graph API | app-managed token lifecycle | Supported by vendor but defeats part of HookMyApp's value for Vitreum customer onboarding; keep only as migration/exception path |

## Current official SaaS runtime flow

Vendor documentation explicitly describes:

1. Vitreum customer signup -> create HookMyApp customer.
2. Mint onboarding link -> customer connects their own account without a HookMyApp account.
3. Resolve the channel using the customer's workspace context.
4. Configure Vitreum public HTTPS webhook and verify HookMyApp HMAC.
5. Send outbound through the HookMyApp gateway with the channel-scoped token.

Treat this as the baseline because it is the vendor's own documented SaaS loop, not because Vitreum prefers REST or webhooks in the abstract.

## Event vs polling

Primary product traffic should be event-driven while HookMyApp offers signed webhook delivery. Recent-events and delivery-log APIs are for recovery, inspection and diagnostics. Do not create a polling loop to replace a working event surface.

## Surface drift / quality findings

- Current indexed operational MCP inventory contains 63 tools.
- Current vendor Skill prose still says the hosted MCP has 59 tools.
- Current vendor Skill instructs agents to call a top-level `status`, while installed CLI 0.14.27 has no top-level `status` subcommand and returns `UNKNOWN_SUBCOMMAND`.
- CLI, MCP, REST/OpenAPI and Skill therefore cannot be assumed to move in lock-step; version/parity checks are part of purchase quality evaluation.

## Resource implication for Vitreum

The centralized production shape does not require one HookMyApp daemon per tenant. A normal Vitreum backend needs:
- normal HTTPS client calls to HookMyApp REST/gateway;
- one public webhook ingress that routes by provider/channel/tenant;
- Vitreum's own queue/dedupe/audit/storage.

The local CLI tunnel is useful for development but would introduce avoidable per-channel long-running processes if used as the default centralized SaaS architecture.
