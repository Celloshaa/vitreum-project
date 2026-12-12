# P1-04.4 Agent Handoff — Latest Zernio REST API v2 for Instagram

## Assignment

- Shrimp task: `8627fb2d-5c80-43aa-b39f-12b0833f0bb3`
- Task name: `P1-04.4 — Implement latest Zernio REST API v2 for Instagram`
- Assigned branch: `task/p1-04-4-zernio-instagram-v2`
- Branch base: `dev`
- Do not work on `dev`.
- Do not merge or deploy.
- This branch is pre-seeded with the complete P1-04.3 Zernio provider research under `research/p1-04-3-zernio-capabilities/`.

## Mandatory first action

Open the repository on the assigned branch and follow the repository-native onboarding gate before meaningful mutation.

The authority order is:

1. `VITREUM_PROJECT_REFERENCE.md`
2. `.developer/PROJECT_POLICY.md` + injected GitRules
3. `HANDOFF_CURRENT.md`
4. live Shrimp task `8627fb2d-5c80-43aa-b39f-12b0833f0bb3`, dependencies and acceptance criteria
5. relevant architecture locks/ADRs/supporting docs
6. current Git status/diff + hosted/live evidence
7. external current research only where the decision needs it

Read and obey `VITREUM_PROJECT_REFERENCE.md` §23. Docs-only or prompt-only onboarding is explicitly prohibited.

Before coding, personally inspect current source, tests and configuration and be able to explain from evidence:

- repository/module map and real entrypoints;
- current Social/Zernio call/data/control flow;
- bounded contexts and source-of-truth ownership;
- current connection/auth/token boundaries;
- persistence/durable event state;
- current signed webhook ingress/dedupe/replay behavior;
- provider adapters/contracts and any legacy Python/.NET/package/CLI usage;
- test/fixture coverage;
- configuration/secrets boundaries;
- CI/build/deploy verification path;
- overlap/dependencies with other live tasks;
- failure/recovery/tenant-isolation paths.

Do not assume the research artifacts are identical to current code.

## Provider onboarding

After codebase onboarding, read all P1-04.3 artifacts:

- `research/p1-04-3-zernio-capabilities/ZERNIO_INFRASTRUCTURE_CAPABILITY_CATALOG_2026-12-10.md`
- `research/p1-04-3-zernio-capabilities/ACCESS_SURFACES_2026-12-10.md`
- `research/p1-04-3-zernio-capabilities/CAPABILITY_GROUPS.md`
- `research/p1-04-3-zernio-capabilities/capability_groups.json`
- `research/p1-04-3-zernio-capabilities/catalog_metadata.json`
- `research/p1-04-3-zernio-capabilities/openapi_v2_live_endpoints.json`
- `research/p1-04-3-zernio-capabilities/authenticated_dashboard_surface_sanitized.json`

These are a baseline, not timeless authority.

At the start of your work, refresh the current official Zernio authority:

- live OpenAPI v2: `https://zernio.com/openapi-v2.json`;
- official API-v2 docs;
- official changelog;
- current rate-limit docs;
- current webhook docs;
- current SDK/package versions only as comparison evidence.

Record the exact live OpenAPI version and SHA-256 used for implementation.

At the 2026-12-10 audit baseline:
- live v2 had 1211 operations / 862 paths / 54 groups;
- Node SDK 0.3.146 and Python SDK 1.5.112 covered all 1211 live operationIds;
- hosted MCP v2 was live-spec-driven;
- CLI 1.0.0 covered 1001/1211 and lagged by 210;
- NuGet Zernio 0.0.1597 was not current-complete for v2.

Re-verify all of those before relying on them.

## Required analysis before implementation

Create a branch-resident report such as:

`research/p1-04-4-zernio-instagram-v2/INSTAGRAM_V2_ONBOARDING_GAP_REPORT.md`

It must map:

`current Vitreum capability -> current Zernio v2 capability -> gap -> implementation/migration/retain decision`.

Do not stop for approval after writing the report unless a genuine owner/security/billing decision is required. Continue the task.

The report must identify every Instagram-relevant capability, including cross-cutting groups when they apply to Instagram. At minimum inspect:

### Connection / authorization
- hosted connect;
- generic connection lifecycle;
- Instagram Login;
- Facebook Login where Meta requires it;
- reconnect/recovery;
- account binding and health;
- custom OAuth applications;
- branded/custom connect domains;
- connection invites;
- authorization-code completion;
- any account-selection/connection-completion flow;
- which token/OAuth responsibilities belong to Zernio versus Vitreum.

### Account / settings / health
- account list/get/update where Instagram-relevant;
- health and live health checks;
- capabilities;
- publishing limits/daily quota state;
- provider error/disconnect reason;
- Instagram-specific settings such as ice breakers/persistent menu where current v2 exposes them;
- stories/mentions/reactions/follower/follow-state capabilities if currently exposed.

### Media / publishing
- media validation;
- upload/complete-upload;
- post validation;
- drafts;
- create/schedule/publish;
- update/edit;
- retry;
- delete where supported;
- external-post synchronization;
- Instagram Feed/Carousel/Story/Reel behavior and platform constraints.

### Inbox / conversations
- list/search/get conversations;
- bounded history/bootstrap;
- messages;
- send;
- read state;
- archive/reopen;
- attachments/media;
- quote/reply/story/referral context;
- edit/delete/reactions/typing/thread-control only where Instagram v2 currently supports and the product can safely use them.

### Comments / engagement
- list commented posts;
- list comments;
- create/reply;
- private reply/comment-to-DM;
- hide/unhide/delete/moderate;
- like/unlike and pin/unpin where supported;
- referral/reaction/comment webhook context;
- one-private-reply/time-window/platform restrictions.

### Analytics
- account/post metrics and catalogs;
- Instagram-specific metrics;
- caching/staleness metadata;
- sync lifecycle/events.

### Instagram automation primitives
Analyze current Zernio v2 primitives relevant to Instagram, including comment-to-DM, story reply/mention/live-comment, keyword/referral/postback/quick-reply/button/follow gates or equivalents where current v2 exposes them.

Do not turn Vitreum into a provider flow-builder. Vitreum owns product logic; Zernio transports/provider-executes.

### Webhooks/events
Enumerate the Instagram-relevant event types currently available and map them to Vitreum durable event normalization.

Include account lifecycle, message/conversation lifecycle, comments, reactions, referrals, analytics/external-post lifecycle, rate/health events and any automation lifecycle required by the product.

Do not normalize unrelated provider event families.

## Production integration rule

Production backend must use **REST API v2 directly or an internal typed client generated/maintained from the current v2 contract**.

Do not make CLI or MCP a production dependency.

CLI/MCP may be used only for:
- research;
- developer/operator tooling;
- current contract discovery;
- diagnostics.

If current production code uses v1/legacy generated clients/CLI paths for Instagram, migrate the Instagram path to v2 and preserve behavior with regression tests.

Do not leak generated Zernio DTOs/models into Vitreum domain contracts.

Prefer a narrow provider adapter plus an explicit manifest of the Instagram-relevant Zernio v2 operationIds. Add a coverage check so future live-spec changes can reveal newly added/removed Instagram operations.

## Event-driven architecture

Vitreum must react to provider events, not poll everything.

Preserve or improve the existing durable webhook ingress:

1. verify signature against the raw body;
2. resolve provider binding/tenant safely;
3. persist raw event + provider event id + hash durably;
4. dedupe at-least-once delivery;
5. return 2xx within Zernio's current documented deadline;
6. process downstream asynchronously/restart-safely;
7. normalize only required Instagram events;
8. correlate conversation/action/provider results;
9. historical/bootstrap/replayed history must **never trigger historical auto-replies**.

Duplicate events, restarts and redelivery must not create duplicate outbound actions.

## Rate limiting

Implement a professional hierarchical limiter.

### Tenant/customer limiter
Every Vitreum tenant/customer receives a configurable fixed request ceiling.

Default:

`60 requests/minute per tenant`

This default does not increase just because Vitreum has more customers.

The value must be centrally configurable without source changes and support future per-tenant overrides if the existing configuration model permits it.

### Provider/global safety gate
A tenant-level 60 rpm ceiling is not enough if many tenants share a Zernio workspace/provider budget.

Also enforce provider/workspace/global headroom:
- observe and honor `X-RateLimit-Limit`;
- `X-RateLimit-Remaining`;
- `X-RateLimit-Reset`;
- `Retry-After`;
- any current provider/endpoint-specific rate limits.

The global gate must dynamically prevent aggregate tenant traffic from exceeding provider headroom.

Do not trust the old audited rate table if current docs changed.

### Multi-instance correctness
Inspect current deployment/runtime topology.

The effective limiter must be correct for the actual number of app instances. Do not silently build a per-process limiter if multiple instances can oversubscribe the same provider budget. Prefer existing shared infrastructure; do not introduce a new distributed system casually.

### Fairness
One noisy tenant must not starve other tenants. Event-triggered customer-visible work should have bounded, predictable scheduling under load.

## Retry / idempotency

- Vitreum owns canonical command idempotency.
- Use stable Zernio `Idempotency-Key` values derived from durable command identity for writes that support/require them.
- Honor current retryability semantics.
- Honor `Retry-After`.
- Safe GET/idempotent operations may retry with bounded backoff/jitter.
- Never blindly replay an ambiguous write after timeout/lost response/5xx.
- Query outcome/state first when write result is ambiguous.
- Preserve opaque cursors; never parse or synthesize them.
- Bound all history/resync pagination.

## Observability

Capture, without secrets/tokens:
- Zernio operationId;
- HTTP status;
- provider error code/type;
- retryable flag;
- providerError details where safe;
- Zernio requestId;
- latency;
- retry attempt;
- rate remaining/reset/retry-after;
- tenant id / provider binding correlation using safe internal identifiers;
- durable event id / command id correlation;
- usage/cost observations where relevant.

No raw token, OAuth secret, API key or private credential may enter logs.

## Tests / verification

At minimum cover:

- v2 request/response serialization and contract drift;
- auth headers/config;
- tenant rate limiter at default 60 rpm;
- central config override;
- fairness across tenants;
- provider-global clamp;
- 429 + Retry-After;
- 503/transient network failure;
- stable write idempotency;
- ambiguous-write handling;
- cursor pagination;
- signed webhook verification;
- duplicate webhook delivery;
- restart/replay;
- historical bootstrap suppression;
- wrong tenant/provider binding;
- account disconnect/health;
- provider error correlation;
- no duplicate outbound external action.

Run a read-only live compatibility smoke only if safe credentials already exist and policy permits it. Do not perform destructive/live sends/publishing/comments merely for testing.

## Scope boundary

Implement the **Instagram account operating plane**, not all of Zernio.

Do not implement unrelated:
- general Ads control plane;
- Commerce;
- Creator;
- Phone/SMS/RCS/iMessage/WhatsApp;
- generic CRM/calendar/email;
- generic billing;
- generic provider MCP/CLI runtime.

If an apparently cross-domain endpoint is genuinely required for an Instagram capability, document why and keep the boundary narrow.

## Completion

Before completion:
- run the repository drift check from Project Reference §23.6;
- update the Instagram-v2 gap report with actual implementation state;
- preserve exact live OpenAPI version/hash;
- pass targeted and hosted verification required by the repository;
- update Shrimp with evidence;
- commit and publish only `task/p1-04-4-zernio-instagram-v2`;
- report exact HEAD SHA, verification evidence, residual risks/open owner decisions.

Do not merge to `dev` and do not deploy.
