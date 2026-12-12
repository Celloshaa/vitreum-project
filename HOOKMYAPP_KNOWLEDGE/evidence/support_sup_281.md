# Evidence — Vendor support: onboarding, billing, scale limits

Date: 2026-09-30
Evidence: SUPPORT_CONFIRMED
Ticket: sup_281

Non-secret findings confirmed by HookMyApp support:

- No custom onboarding domain/CNAME on any current plan.
- No custom onboarding branding settings (name/logo/colors) on any current plan.
- Instagram consent uses HookMyApp's Meta app identity; dedicated/BYO Vitreum app identity is not available in SaaS Mode today.
- Official customer integration pattern: open the onboarding URL as a full page or new tab and return with successRedirectUrl/failureRedirectUrl.
- No HookMyApp JS SDK or special popup mode.
- connectedNotificationUrl provides a signed server-side connection-completion signal.
- Scale: $24/month or $240/year for 15,000 Actions/month.
- Actions are pooled across the organization.
- Channels are unlimited.
- Customer workspaces are capped at 100 per organization today.
- Quota default is hard-stop; auto top-up and auto-upgrade are available with a card.
- No manual one-off overage purchase.
- Upgrades are immediate and prorated; downgrades apply at period end.
- Rate limits are per connection/account rather than pooled across tenants; support cited 600 requests/minute per connection.
- No SLA is currently offered; production support is ticket-based.

Follow-up questions about DPA/subprocessors/security attestations/Instagram log retention/SLA tiers and official Meta-partner verification remain unanswered in the current reply.


## Follow-up — server-side start relay / hidden domain

HookMyApp support explicitly confirmed on 2026-09-30:

- `GET /org/connect/:token/start` is **internal to HookMyApp's frontend** and is **not a supported integration contract** for customer backends.
- Vitreum should use the onboarding link URL as provided.
- The Instagram OAuth callback must go through HookMyApp.
- There is no supported CLI, REST, MCP, SDK, custom-domain, reverse-proxy, or BYO-Meta-app path that hides the HookMyApp domain throughout customer connection.
- Supported production pattern remains: open the onboarding link, then use `successRedirectUrl` / `failureRedirectUrl` to return the customer to Vitreum.

This supersedes the earlier hypothesis that the frontend-observed `/org/connect/:token/start` endpoint could be adopted as a stable Vitreum server-side relay. The endpoint was technically live-proven but is rejected for production because the vendor explicitly classifies it as internal/unsupported.
