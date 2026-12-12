# Zernio Access Surfaces and Freshness — 2026-12-10

This document describes **how the current Zernio infrastructure can be accessed**, without deciding which surface Vitreum should use.

## Current authority

| Surface | Current audited version/source | Coverage against live API v2 | Notes |
|---|---|---:|---|
| Live REST API v2 | `https://api.zernio.com/v2`, OpenAPI `2.20261210.33541` | **1211 / 1211** | Freshest endpoint authority. Live spec: `https://zernio.com/openapi-v2.json`. |
| Node SDK | `@zernio/node 0.3.146` | **1211 / 1211** | Current generated v2 client contains every live operationId. Node >=18. |
| Python SDK | `zernio-sdk 1.5.112` | **1211 / 1211** | Current typed v2 client contains every live operationId. Python >=3.10. |
| Hosted MCP v2 | `https://mcp.zernio.com/v2/mcp` | **live-spec-driven** | 23 common pinned operations plus `search_operations` and `call_operation`; reachability is filtered by credential scopes/resource groups/API-key-only rules. |
| CLI | `@zernio/cli 1.0.0` | **1001 / 1211** | One command per operation in the spec it was generated from, but this package currently trails the live spec by 210 operations. It bundles `@zernio/node 0.3.5`. |
| .NET NuGet | `Zernio 0.0.1597` | **not current-complete** | OpenAPI-generated legacy surface; several defining current v2 operations are absent from its XML API docs. |
| Local Python MCP extra | `zernio-sdk[mcp]` | Depends on installed SDK/spec | Requires the optional FastMCP dependency. The older Developer-server venv does not currently have that extra installed. |
| Dashboard UI | Authenticated `zernio.com/dashboard` | Product UI, not endpoint-complete | First-class surfaces include Connections, Posts, Analytics, Inbox, Ads, Conversions, Automations, Commerce, Creators, WhatsApp, iMessage, Phone, Webhooks and Logs. |
| Webhooks | API v2 + dashboard | Event push | Signed at-least-once delivery; use for realtime lifecycle/event ingestion rather than polling everything. |

## REST API v2

The live API is the canonical current infrastructure surface.

- Base URL: `https://api.zernio.com/v2`.
- Live OpenAPI: `https://zernio.com/openapi-v2.json`.
- Current audited spec version: `2.20261210.33541`.
- 862 paths, 1211 operations, 54 capability groups.
- 508 GET, 420 POST, 134 PATCH and 149 DELETE operations.
- 169 cursor-paginated operations.
- 46 job-class asynchronous operations.
- 211 operations require idempotency keys.
- 8 operations are API-key-only.
- 1124 operations explicitly replace one or more v1 routes.

REST exposes new operations as soon as they appear in the live spec, before packaged clients necessarily catch up.

## Node SDK

`@zernio/node 0.3.146` is currently generated from the v2 OpenAPI and contains all 1211 live operationIds.

It provides:
- typed v2 request/response models;
- generated namespace methods;
- pagination helpers;
- job waiting;
- v2 error types;
- direct request helpers.

Its package has generation scripts that fetch `https://zernio.com/openapi-v2.yaml`.

## Python SDK

`zernio-sdk 1.5.112` currently contains all 1211 live operationIds in its typed v2 client.

It provides:
- synchronous and asynchronous calls;
- typed v2 namespaces/models;
- cursor pagination helpers;
- job waiting;
- v2 errors and request transport;
- optional local MCP server via `pip install zernio-sdk[mcp]`.

Important freshness distinction: the typed client is current-complete at this audit, while the wheel's bundled fallback MCP spec snapshot contains only 946 operations. The MCP server attempts the live spec first and falls back to that snapshot only if fetching the live spec fails.

## Hosted MCP v2

Canonical endpoint:

`https://mcp.zernio.com/v2/mcp`

The server exposes 23 common operations as direct tools:

`listPosts`, `getPost`, `createPost`, `deletePost`, `validatePostJob`, `createPostRetry`, `listProfiles`, `listAccounts`, `getAccount`, `listConversations`, `listConversationMessages`, `sendMessage`, `listPostComments`, `listCommentedPosts`, `createCommentReply`, `getPostMetrics`, `getAccountMetrics`, `getMetricsCatalog`, `getJob`, `getJobResult`, `validateMedia`, `createMediaUpload`, `completeMediaUpload`.

Everything else is reachable through:

- `search_operations`: searches the live operation catalog by name, summary, path or tag.
- `call_operation`: schema-validates arguments and executes an operation by operationId.

Access is filtered by OAuth scopes, resource groups, read/write permissions and API-key-only constraints.

## CLI

Current package: `@zernio/cli 1.0.0`.

Core behavior:
- command names are `<group>:<action>`;
- path parameters are positionals;
- query/body fields become flags;
- `--body` accepts complete JSON bodies;
- `--cursor`, `--limit`, `--all` handle cursor pagination;
- `--wait` waits for asynchronous jobs;
- `--idempotency-key` controls safe write retries;
- `media:upload-file` provides a one-step local upload workflow;
- errors are JSON on stderr with fields including `code`, `retryable`, `issues`, and `requestId`.

Authentication:
- `zernio auth:login`;
- `zernio auth:set`;
- `zernio auth:check`;
- or `ZERNIO_API_KEY`.

The package currently maps 1001 live operationIds. 210 operations added to the live API after its generation are not in CLI 1.0.0.

Legacy compatibility:
- `zernio v1 <command>`;
- v1 support is documented until **2027-03-07**.

## .NET NuGet

Current NuGet: `Zernio 0.0.1597`, net8.0, OpenAPI-generated.

It exposes a large legacy API-class surface, but its package XML docs do not contain several defining current-v2 operations such as:

- `listOperations`;
- `createWorkspace`;
- `listTeamMembers`;
- `createTrackingEvents`;
- `listConversations`;
- `sendMessage`;
- `createCommentPrivateReply`;
- `listManagedBusinesses`.

Therefore the current NuGet package must not be assumed to represent the full live v2 surface.

## Webhooks

Current official docs describe:

- signed JSON POST events;
- `X-Zernio-Signature` verification;
- event-id deduplication;
- response with any 2xx within 5 seconds;
- at-least-once delivery and possible duplicates;
- retries, dead-letter handling and redelivery tooling;
- broad event families including account lifecycle, messages/conversations, comments/reactions/referrals, analytics/external posts, ads lifecycle, contacts/sequences, workflow/automation alerts, WhatsApp, files/calendar events and tracking-site changes.

Webhooks are the push/event surface; REST/SDK/MCP/CLI are request/response surfaces.

## Rate-limit and retry infrastructure

Current official rate-limit documentation says:

- up to 2 connected accounts: 60 requests/minute;
- up to 1000 accounts: 600 requests/minute;
- beyond 1000: capacity grows by 0.6 requests/minute per account up to 10,000;
- beyond 10,000: capacity grows by 0.3 requests/minute per additional account, with no stated ceiling;
- workspace keys share the workspace budget;
- OAuth/dashboard and some platform/provider endpoints have additional independent limits;
- response headers include `X-RateLimit-Limit`, `X-RateLimit-Remaining`, `X-RateLimit-Reset`;
- 429 may include `Retry-After`;
- provider-specific limits still apply independently.

## Auth and authorization surfaces

The live v2 spec exposes per-operation metadata for:
- OAuth scopes;
- resource groups;
- API-key-only operations;
- read/write restrictions.

The current auth verification response also reports access restrictions so a caller can discover disabled/read-only resource groups.

## Freshness conclusion

At the exact audit point:

1. **Live REST v2** is the freshest source of endpoint truth.
2. **Current Node 0.3.146** and **Python 1.5.112 typed clients** match the live 1211-operation surface.
3. **Hosted MCP v2** is live-spec-driven and can discover/dispatch the current operation catalog, subject to credential permissions.
4. **CLI 1.0.0** is v2-first but trails the live API by 210 operations.
5. **NuGet 0.0.1597** is not current-complete for v2.

This is a coverage/freshness statement only; it does not decide which integration surface Vitreum should choose.
