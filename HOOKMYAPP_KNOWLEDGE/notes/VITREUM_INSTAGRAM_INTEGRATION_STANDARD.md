# Vitreum Instagram / HookMyApp Current Implementation Description

Status: current implementation description under independent product/integration verification  
Updated: 2026-10-01  
Scope: Vitreum customer Instagram signup/login, customer workspace ownership, connection events, message ingress, disconnect/logout, observability, and the current branding workaround.

Read before treating this implementation as an architecture decision:
- `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md` for the neutral product-fit/OAuth/white-label review frame;
- `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md` for the next independent verification mission;
- `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md` for experiment history, pricing/COGS and uncertainty;
- `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md` for Action accounting.

This file documents what the current code does. It does not establish that the current path is the best supported, most white-label, or final production architecture. The final fresh Instagram Allow acceptance is also still intentionally open.

## 1. Product identity

**Connect Instagram = Sign up / Sign in to Vitreum.**

Canonical ownership:

```text
Instagram professional account
    <-> Vitreum user
    <-> HookMyApp customer workspace (ws_)
    <-> exact Instagram channel (ch_)
```

A browser session is not a customer identity. A team workspace is not a customer workspace. Scout/private Instagram accounts are never customer transport.

If ten independent Instagram accounts connect, Vitreum must have ten independent customer identities/workspace mappings. Reads, writes, inbox data, comments, publishing and profile data must resolve through the authenticated user's exact persisted `workspaceId + channelId`.

## 2. Current HookMyApp mode used by the implementation

Vitreum is a SaaS whose end-customers connect their own Instagram accounts. The current code therefore uses HookMyApp SaaS customer onboarding rather than the own/team connection path.

Historical Agent Skill evidence distinguishes SaaS end-customer onboarding from `hookmyapp channels connect instagram` / own-team `/instagram/oauth/start`. The independent review must re-check whether that distinction and available surfaces are still current before treating this choice as final.

Evidence:
- Agent Skill explicitly says own/team and SaaS end-customer connect flows are distinct and not interchangeable:  
  `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/SKILL.md:22-28`
- MCP working order says: list customers -> create/choose customer -> create onboarding link for that customer -> list channels using that customer's `ws_`:  
  `.../references/mcp.md:194-200`
- Official SaaS overview: https://docs.hookmyapp.com/saas-mode/overview

## 3. Canonical signup/login sequence

### First connection

1. Vitreum creates/loads an anonymous browser session.
2. Vitreum allocates a provisional product `userId`.
3. Backend creates a HookMyApp **customer workspace** with the documented Customers API:
   `POST /organizations/{orgId}/customers`
   body:
   ```json
   {
     "name": "Vitreum Instagram",
     "externalId": "vitreum-user-<opaque-user-id>"
   }
   ```
4. Backend creates a **targeted** Instagram onboarding link for that exact customer workspace.
5. User completes official Meta/Instagram authorization.
6. HookMyApp sends the browser to Vitreum success/failure redirect.
7. Separately, HookMyApp POSTs a signed connection event to Vitreum.
8. The signed `channel.connected` event is the authoritative registration/login completion signal.
9. Vitreum verifies the event, validates that returned `workspaceId` equals the attempt's targeted workspace, loads the exact returned `channelPublicId`, and verifies `metaConnected=true`.
10. Vitreum binds the stable Instagram `metaResourceId`, exact workspace and exact channel to the product user.
11. Vitreum fetches the real profile/account snapshot and shows only that account.

This explicit customer-first flow is deliberately used instead of untargeted auto-customer creation because it matches HookMyApp's documented/agent working order and the CLI's explicit `--customer ws_...` behavior while making workspace ownership traceable before OAuth.

References:
- Customers: https://docs.hookmyapp.com/saas-mode/customers
- Local docs snapshot: `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt:7505-7535`
- MCP working order: `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/references/mcp.md:194-200`

## 4. Exact onboarding request

Official endpoint:

`POST /org/onboarding-links`

Vitreum request:

```json
{
  "channelType": "instagram",
  "label": "Vitreum Instagram",
  "targetWorkspaceId": "ws_XXXXXXXX",
  "externalId": "vitreum-mvp-<opaque-session-id>",
  "connectedNotificationUrl": "https://insta-test.7x0.ir/api/admin/instagram/connection-event/<opaque-session-id>/<opaque-attempt-id>",
  "successRedirectUrl": "https://insta-test.7x0.ir/instagram/connect/success",
  "failureRedirectUrl": "https://insta-test.7x0.ir/instagram/connect/failure"
}
```

No other field is sent by Vitreum's normal onboarding path.

Specifically, Vitreum does **not** send these per-link fields:
- `destinationWebhookUrl`
- `destinationVerifyTokenOverride`
- `verifyToken`
- `workspaceName`

Reason:
- CLI source creates a customer onboarding link with `label + channelType + targetWorkspaceId`:  
  `HOOKMYAPP_KNOWLEDGE/sources/github/cli/src/commands/customers.ts:171-198`
- CLI test asserts the same payload:  
  `.../src/__tests__/customers.test.ts:184-223`
- OpenAPI documents result callbacks as optional link fields, so Vitreum adds only the three result hooks plus `externalId` for correlation:  
  `HOOKMYAPP_KNOWLEDGE/sources/openapi.yaml:394-466`

Official onboarding docs:
https://docs.hookmyapp.com/saas-mode/onboarding-links

## 5. Message destination is organization-level

Inbound Instagram DMs/comments are not configured inside every onboarding link.

HookMyApp documentation says to set the **organization default destination once**, and every channel connected through an onboarding link inherits it automatically.

Vitreum organization destination:

`https://insta-test.7x0.ir/api/admin/instagram/webhook/org`

Configured through HookMyApp's official `set_org_destination` MCP operation using:
- `webhookUrl`
- a generated Verify Token

The public Vitreum endpoint implements the documented verification contract:
- GET with `X-HookMyApp-Probe: webhook-verification` -> exact Verify Token + HTTP 200
- unsigned empty POST verification probe -> 2xx
- real delivery -> HMAC-SHA256 verification over the raw body

After a channel connects, Vitreum reads that exact channel's webhook config and HMAC secret. If inheritance is unexpectedly absent, the documented per-channel webhook update API is used only as a corrective fallback to the same organization URL.

References:
- Onboarding docs message destination: `llms-full.txt:7790-7796`
- Instagram verification/HMAC: `llms-full.txt:5907-5929`
- Official docs: https://docs.hookmyapp.com/instagram/receive-webhooks

## 6. Connection event is authoritative

`connectedNotificationUrl` is separate from the message destination and is attempt-specific:

`/api/admin/instagram/connection-event/{tenantId}/{attemptId}`

This makes retries deterministic: a delayed event from an older authorization attempt cannot be mistaken for the current attempt.

Vitreum verifies:
1. the URL's attempt belongs to the URL's tenant and loads that exact onboarding link's `notificationSigningSecret`;
2. raw-body HMAC using that exact attempt secret;
3. `externalId` equals the Vitreum tenant correlation value;
4. `channelType == "instagram"`;
5. success `workspaceId` equals the pre-created target customer workspace;
6. `channelPublicId` exists in that workspace;
7. the exact channel is currently `metaConnected=true`.

On `channel.connected`, Vitreum persists the mapping and authenticates the user.

On `channel.connect_failed`, Vitreum records the documented reason verbatim and keeps the provisional customer available for retry. A delayed failure belonging to an older attempt is acknowledged but cannot overwrite a newer active attempt.

If a valid `channel.connected` races after the user explicitly cancelled that attempt, Vitreum disconnects that exact resulting channel and does not authenticate the user.

If HookMyApp's event arrives before the channel can be read, Vitreum returns non-2xx so HookMyApp's documented event retry behavior can retry it. Vitreum does not invent its own retry count or timing.

References:
- Connection event shapes: `llms-full.txt:7414-7450`
- Signature contract: `llms-full.txt:7452-7498`
- Provider retry behavior: `llms-full.txt:7500-7502`
- OpenAPI signing secret: `openapi.yaml:423-466`
- Official docs: https://docs.hookmyapp.com/saas-mode/connection-events

## 7. Browser redirect versus server truth

Browser success/failure pages are UX signals, not account ownership authority.

A browser success can precede the signed server event. In that case the Vitreum callback remains in "Finishing connection" while backend status is reconciled. The user is not shown another account and no channel is guessed.

A provider failure reason is surfaced from the documented reason set:
- `customer_cancelled`
- `permission_denied`
- `already_connected`
- `link_inactive`
- `temporary_failure`
- `service_error`
- other documented provider reasons when present

## 8. Current branding workaround and evidence conflict

The current code skips the visible initial HookMyApp `/connect/<token>` relay page.

A HookMyApp production frontend snapshot was inspected and the page was observed to perform:

`GET https://api.hookmyapp.com/org/connect/<token>/start -> { redirectUrl } -> navigate`

Vitreum currently reproduces only this first GET server-side, validates that the destination is Instagram/Meta, and leaves HookMyApp responsible for OAuth callback/finalize/account-selection/result behavior.

However, `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_281.md` explicitly records vendor support saying:
- `/org/connect/:token/start` is internal to HookMyApp's frontend;
- it is not a supported backend integration contract;
- the supported production pattern is to open the supplied onboarding URL;
- no supported custom-domain/CNAME/reverse-proxy/BYO-Meta-app path was available in the investigated SaaS Mode.

Therefore this workaround is a current code behavior with a known support-status conflict, not a settled production standard.

The independent reviewer must re-check the current HookMyApp docs/dashboard/API/CLI/MCP/commercial surface and decide from current evidence whether:
- a supported equivalent now exists;
- the supplied onboarding URL remains the only supported SaaS entry;
- any white-label/custom-domain/BYO-app option has appeared;
- the current workaround should remain, change, or be removed.

Do not infer the outcome from this file.

## 9. Session and identity

The browser cookie is an authenticated product session only after signed connection success.

Persistent product identity is keyed by stable Instagram/Meta account identity (`metaResourceId`) and stores:
- Vitreum `userId`
- Instagram ID
- username/profile snapshot
- exact HookMyApp customer `workspaceId`
- exact HookMyApp `channelId`

Fresh browsers never scan HookMyApp customer workspaces and never adopt "the first connected Instagram channel."

## 10. Disconnect / logout and provisional workspaces

For an authenticated user, Disconnect:
1. resolves the current user's exact workspace + channel;
2. calls HookMyApp disconnect only for that exact channel;
3. marks the Vitreum user disconnected;
4. makes the current browser session unauthenticated;
5. returns the UI to Connect Instagram;
6. does not affect any other customer workspace/user.

Before the first successful Instagram connection, the HookMyApp customer workspace is **provisional infrastructure**, not a registered Vitreum user. A failed/cancelled attempt revokes its onboarding link; retry in the same browser reuses the same provisional workspace and creates a fresh attempt/link.

HookMyApp's official MCP exposes `delete_workspace` for explicit workspace deletion/deprecation, but the public REST/CLI customer-connect path used by Vitreum does not expose a documented runtime delete verb for this cleanup. Vitreum therefore does not add an MCP dependency solely to delete a provisional workspace during the login request. Operational QA cleanup uses the official MCP operation explicitly. This keeps the customer runtime on the documented REST SaaS path without inventing an undocumented delete endpoint.

## 11. Observability

Trace file:

`poc/instagram_connection/.state/hookmyapp/connection-trace.jsonl`

It records structured events such as:
- customer create begin/success;
- HookMyApp API path/method/status;
- provider error code + `requestId`;
- onboarding create begin/success;
- cosmetic launch / relay failure;
- connection event received/failure/success;
- workspace mismatch;
- channel-not-ready;
- webhook verification/capture;
- disconnect/cancel.

It deliberately never records API keys, hmat tokens, onboarding tokens, OAuth URLs/codes, cookies, connection signing secrets, webhook HMAC secrets, verify tokens, or raw customer webhook bodies.

## 12. QA/QC evidence completed

### Live HookMyApp contract QA
- clean baseline: 0 customer workspaces, 0 active onboarding links;
- explicit customer create -> HTTP 201;
- targeted onboarding link -> HTTP 201;
- exact link target equals the created customer workspace;
- per-link destination fields confirmed null;
- success/failure redirect URLs confirmed Vitreum;
- cancel revokes the active link;
- retry reuses the same provisional workspace instead of creating another;
- organization destination was set using official `set_org_destination`;
- real public verification GET with `User-Agent: HookMyApp-Webhook-Verifier` -> HTTP 200 and exact Verify Token;
- verification POST -> 2xx;
- cosmetic first hop -> HTTP 303 directly to `www.instagram.com`, with no `app.hookmyapp.com` navigation in browser history;
- QA customer workspaces/links were removed after testing.

### Browser QA
Mobile 390x844 plus responsive desktop checks:
- fresh browser: no profile leak;
- no HookMyApp text in Vitreum UI;
- no horizontal overflow;
- exactly one visible primary Connect CTA in disconnected state;
- Vitreum V mark remains visible;
- Connect opens a branded holding window before authorization;
- first external hop resolves directly to `www.instagram.com`;
- closing the authorization window before server confirmation does not auto-cancel the attempt;
- delayed server confirmation transitions the parent UI to Connected;
- browser success arriving before the signed event remains on `Finishing connection`, polls server truth, and returns to Vitreum only after `connected`;
- two isolated browser contexts render only their own profile;
- Disconnect posts exactly once, removes the profile, and restores Connect Instagram;
- no console errors in the verified cases.

QA also found and fixed one real UI defect: the original Disconnect button embedded a dynamic username inside an inline `onclick` attribute, which produced invalid quoting. The runtime now uses a data attribute plus delegated click handling; the regression test passes.

### Backend contract matrix
- organization webhook routes two different Instagram account IDs to two independent workspace/channel mappings;
- each inbound delivery verifies with that channel's own HMAC secret;
- wrong HMAC -> HTTP 401;
- correctly signed public delivery -> HTTP 200;
- A and B use independent customer workspaces/users;
- signed success event authenticates exact account;
- workspace mismatch -> HTTP 409 and no authentication;
- documented provider failure remains unauthenticated with reason preserved;
- disconnect B leaves A connected;
- reconnect B uses its same workspace/user;
- delayed failure from an older attempt leaves the newer attempt intact;
- success after explicit Cancel disconnects the raced channel and does not authenticate;
- normal signed success clears the current attempt, records it as the last completed attempt, and binds exact workspace/channel/profile;
- a duplicate correctly signed success delivery for the same attempt remains accepted after the browser intent has already been cleared;
- stable Instagram `metaResourceId` persists as the product identity key and the account profile snapshot is saved.

### Final clean baseline after QA (rechecked after the last browser/backend tests)
- HookMyApp customer workspaces: 0;
- active onboarding links: 0;
- connected customer channels: 0;
- live Vitreum product tenant/user/workspace/attempt files: 0;
- backend credential and organization webhook configuration are preserved;
- QA-only browser/session state was archived under encrypted/local `.state/hookmyapp/archive/` rather than silently discarded;
- the next real **Connect Instagram** is therefore the first fresh customer attempt after QA.

### Runtime
- Python compile passes under project runtime;
- real runtime imports pass from `.venv`;
- public uvicorn is listening on 127.0.0.1:7800;
- LSP's global interpreter reports only missing third-party imports because it is not pointed at the project `.venv`; this is an LSP environment issue, not a runtime import or syntax failure.

## 13. Remaining human-only acceptance test

The official Agent Skill explicitly states browser channel-connect steps require human completion. There is no logged-in Instagram browser session attached to the Developer runner, so the final real Instagram **Allow** click cannot be impersonated by QA.

The next real acceptance test is exactly one clean user action:
1. open Vitreum;
2. Connect Instagram;
3. approve Instagram access.

After that, the trace provides an exact audit trail of:
customer -> onboarding link -> OAuth launch -> signed result -> workspace/channel -> webhook inheritance -> profile -> authenticated Vitreum user.

## Evidence classification

- **OPENAPI / DOCUMENTED:** customer creation, onboarding fields, success/failure redirects, signed connection notification, channel/webhook APIs.
- **CLI_CONFIRMED:** customer creation and targeted onboarding semantics/payload.
- **SKILL_CONFIRMED:** SaaS end-customer flow is distinct from own/team channel connect.
- **MCP_CONFIRMED:** organization default destination and explicit workspace deletion/deprecation tooling.
- **LIVE_PROVEN:** customer create, targeted onboarding, organization webhook verification, direct first hop to Instagram, signed failure handling, retry/cancel, link revocation, mobile UI state machine.
- **CONTROLLED_QA:** signed-success binding, workspace mismatch rejection, duplicate-event acceptance, popup-close race, callback race, session-isolated rendering, Disconnect UI.
- **NON-PUBLIC EXCEPTION:** only the cosmetic `/org/connect/<token>/start` relay used to hide the initial provider page. It is not treated as a public HookMyApp contract.

## References

Official HookMyApp:
- https://docs.hookmyapp.com/saas-mode/overview
- https://docs.hookmyapp.com/saas-mode/customers
- https://docs.hookmyapp.com/saas-mode/onboarding-links
- https://docs.hookmyapp.com/saas-mode/connection-events
- https://docs.hookmyapp.com/instagram/receive-webhooks

Canonical local snapshots:
- `HOOKMYAPP_KNOWLEDGE/sources/openapi.yaml:394-535`
- `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt:7390-7535`
- `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt:7749-7796`
- `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt:5834-5929`
- `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/SKILL.md:22-31`
- `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/skills/integrate-hookmyapp/references/mcp.md:194-211`
- `HOOKMYAPP_KNOWLEDGE/sources/github/cli/src/commands/customers.ts:144-225`
- `HOOKMYAPP_KNOWLEDGE/sources/github/cli/src/__tests__/customers.test.ts:184-223`
