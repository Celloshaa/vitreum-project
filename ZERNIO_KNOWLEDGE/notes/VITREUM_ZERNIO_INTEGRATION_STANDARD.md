# Vitreum × Zernio Instagram Integration Standard

Status: FINAL CURRENT integration standard. Zernio is the selected production provider. Production persistence/security authority: `../../ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`.

## Product mapping

One Vitreum customer/session maps to one Zernio **profile**. The exact connected Instagram account is stored by Zernio `accountId` and verified against that profile.

```
Vitreum tenant
  -> Zernio profile
    -> Instagram account connection
```

Profiles are free under current pricing and are the documented multi-tenant grouping primitive.

## Connection

1. Establish Vitreum test session.
2. Create/reuse exact Zernio profile for that session.
3. Call public `GET /v1/connect/instagram`.
4. Use `loginMethod=instagram_login`.
5. Request only areas Vitreum needs: `posting,analytics,comments,messaging`.
6. Set final `redirect_url` to Vitreum's own public callback/result URL.
7. Redirect browser to the returned `authUrl`; current live behavior is direct Instagram.
8. On success, treat browser query params as UX/correlation only.
9. Verify the exact returned `accountId` server-side using Zernio Accounts/Health and require its `profileId` to match the expected tenant.
10. Persist account/profile mapping encrypted and update the account index used by webhooks.

## Disconnect / reconnect

- Disconnect only the exact saved account with `DELETE /v1/accounts/{accountId}`.
- Reconnect through the normal public connect endpoint against the same Zernio profile.
- LIVE_PROVEN in the initial quick test: immediate reconnect preserved the same Zernio account id and returned to healthy state.

## Webhooks

Public endpoint: Vitreum-owned URL, separate from HookMyApp.

Register through `POST /v1/webhooks/settings` with a Vitreum-generated secret. Verify raw-body HMAC-SHA256 from `X-Zernio-Signature`.

Minimum subscription set for the acceptance PoC:
- `account.connected`
- `account.disconnected`
- `message.received`
- `message.sent`
- `message.read`
- `reaction.received`
- `comment.received`
- `post.platform.published`
- `post.platform.failed`
- `post.published`
- `post.partial`
- `post.failed`
- `analytics.synced`

Delivery is at-least-once. Deduplicate by stable event id / `X-Zernio-Event-Id`. The event's top-level id is not an account id; route account-scoped events by `account.accountId`.

## Customer-facing boundary

Vitreum owns:
- connection UI before redirect;
- final success/failure UI;
- inbox, contact model, rules/automation/knowledge/handoff;
- product analytics and billing model.

Zernio is evaluated as Instagram transport/control plane:
- OAuth/token lifecycle;
- account health/reconnect;
- DMs/comments;
- publishing;
- first-party analytics;
- signed events.

Zernio also exposes CRM, workflows, automations, ads, telephony and other features. They are optional evidence, not required dependencies of Vitreum.

## Final acceptance state

LIVE_PROVEN:
- signup and exact stable `platformUserId` binding;
- API-key/official-SDK runtime;
- Instagram connection with real 2FA/consent;
- exact account/profile verification and health;
- logout independent of provider connection;
- official disconnect and reconnect;
- two-account tenant isolation;
- signed webhook HMAC, durable dedupe/routing and SSE event delivery;
- `account.connected` / `account.disconnected`;
- fresh `message.received`, outbound reply, mark-read, reaction, `message.sent`, `message.read`;
- fresh signed `comment.received` on the final webhook plus comment moderation/replies/delete;
- image/Reel/Story/carousel publishing;
- analytics/readback;
- event-before-callback late binding;
- anonymous stale `profile_not_found` recovery;
- real Instagram-side token revocation detection through account health and successful restoration of the same provider account/identity.

No blocking acceptance item remains for the current Admin/Coach first-party/Content-delivery/Publishing/Measure transport scope. Exact Verify unit pricing is publicly unspecified and Verify is therefore not enabled by default; that is a commercial dependency with a defined disabled behavior, not an implementation ambiguity.
