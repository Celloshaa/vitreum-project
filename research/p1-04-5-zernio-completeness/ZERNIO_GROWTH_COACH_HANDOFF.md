# P1-04.5 — Zernio Growth Coach Handoff

## State

- Task-branch lineage: `task/p1-04-4-zernio-instagram-v2`
- Integration target: `dev`
- Exact accepted source SHA and hosted run are recorded in Shrimp/GitHub after publication; this artifact intentionally does not self-reference its own commit SHA.
- Task: `P1-04.5 — Harden Zernio v2 Instagram completeness and lossless provider evidence`
- Task ID: `539b425e-f777-4ad8-b26c-5958a771ab16`

Google work and the Zernio aggregation lineage are consolidated into `dev`. P1-04.5 acceptance still requires an exact-SHA hosted `scope=zernio` result; failed or stale runs are evidence of prior drift, not PASS evidence.

## Current official authority

- OpenAPI: `https://zernio.com/openapi-v2.json`
- API version: `2.20261212.171027`
- Retrieval: `2026-12-12T17:51:51Z`
- SHA-256: `c9b96ade33cbe288dcb49810ccf218468a407a3315add3a19b5ad7394019bea0`
- Server: `https://api.zernio.com/v2`
- Provider operations: **1262**
- Provider paths: **897**
- Reviewed Instagram Social operations: **136**
- Explicit reviewed exclusions: **65**

The live guard has repeatedly prevented silent drift. Earlier it caught `getAutomationSettings` and `updateAutomationSettings`; the later refresh caught `purgeConversations`, `updateWorkspaceInboxSync`, and the Paid-Ads `getAd` candidate. The first four are classified in the Social/provider-operator surface where applicable; `getAd` is explicitly excluded. No relevant candidate is left unclassified.

## Completeness model

The reviewed manifest is the selected Instagram Social provider surface, not the whole Zernio API.

For every one of the 136 included operations:

- method/path are pinned from live OpenAPI;
- request schema is generated/typed where a request body exists;
- successful response schema is generated/typed;
- nested objects/arrays are generated recursively;
- documented open enums preserve known values while accepting future values;
- operation-level schema hashes are recorded in `ZERNIO_FULL_PROJECTION_COVERAGE.json`;
- future relevant operations that are neither included nor explicitly excluded cause verification failure.

Current runtime-role counts:

- core: 99
- optional: 10
- provider_operator: 27

Core consumability audit previously reached zero catalog-only core gaps. Optional/provider-operator status is explicit rather than silently presented as customer-facing behavior.

## Owner scope override — 2026-12-14 — connected Instagram account only

This decision supersedes the broader interpretation below wherever it would require a separate Zernio product/account/connection. The current implementation boundary is the capability surface usable with the connected Instagram social account under the normal Zernio usage-based account model.

- Keep implementing every Instagram-applicable capability available through that connected social account, including publishing, account/inbox/comments/analytics, Webhooks and Automations. Metered Automation/message usage does **not** make those a separate product and therefore does not defer them.
- Defer capabilities that require a separate Meta Ads/Ads connection or Ads add-on, a separate connected store, creator-campaign extra-account surface, or a provider-gated Ads entitlement/private beta. They remain inventoried and are **not** treated as implemented or deleted.
- Shared multi-product endpoints remain required only for the Instagram-applicable branch. Ads/WhatsApp/store/Drive/other-network branches of those shared contracts do not expand the current implementation scope.
- Do not spend time removing an already implemented capability merely because it later falls outside this scope.
- The canonical customer matrix now records **67 implemented, 63 `missing_must_implement`, and 32 `deferred_outside_instagram_plan`** among 162 customer-usable rows.
- The Growth Coach completeness matrix still has **111 `implemented_consumable` and 25 `catalog_only_explicit_role`** rows. All 25 catalog-only rows are Automation/Webhook provider-operator capabilities and therefore remain required. Thirteen overlap the customer matrix; total unique outstanding required operation IDs across both authorities are **75**.
- Deferred rows do not block the current Instagram-plan completeness gate; they require a later explicit owner decision before implementation or deletion.
- Scope review used the live Zernio OpenAPI `2.20261214.155407` plus current Zernio pricing/connection documentation.

## Owner-corrected completeness invariant

The owner requirement is broader than the historical `core`-only consumability rule. The intended requirement has always been: implement all Zernio capabilities relevant to Vitreum's Instagram product, not merely classify or generate them.

Therefore, from this revision forward:

- `catalog_only_explicit_role` is **not a Done state** for an owner-relevant Instagram capability;
- generated request/response types, registry/catalog presence and schema coverage are evidence of understanding, not evidence of product implementation;
- every included Instagram-relevant operation must become `implemented_consumable` through the appropriate Vitreum surface;
- customer-facing capabilities belong in the customer/product surface;
- provider-operator capabilities that are useful to operate Vitreum belong in an explicit Owner/Operator surface rather than being left catalog-only;
- `optional` means optional for a product/user workflow, not optional for implementation when the capability is still relevant to Vitreum;
- an operation may remain unimplemented only when it is explicitly recorded as an **owner-approved exclusion** with a concrete reason and provider evidence;
- an AI agent or implementation task may propose an exclusion but may not self-approve it as equivalent to completeness;
- the existing 65 reviewed exclusions must be re-audited against owner intent before the Zernio/Instagram implementation can be declared complete;
- the current 33 `catalog_only_explicit_role` capabilities are unresolved implementation work unless the owner explicitly excludes a specific operation;
- completion requires zero owner-relevant catalog-only operations and zero unresolved/unapproved exclusions.

This invariant supersedes any earlier interpretation that `core` consumability plus explicit optional/provider-operator cataloging was sufficient for full Instagram/Zernio completeness.

## Optimized response contract

The previous implementation returned duplicate representations:

1. a typed payload plus the complete raw provider JSON;
2. for list reads, separately projected items plus the full root list response that already contained the same `data[]`.

That design has been removed.

Current normal consumer contract:

```csharp
public sealed record InstagramProviderResult(
    string OperationId,
    IInstagramProviderPayload Payload,
    string? Id = null,
    string? CorrelationId = null);
```

A read returns exactly one operation-specific typed response. A generated list response owns its own `Data`, `Pagination`, metadata and nested data once.

Forward compatibility does not duplicate the complete response:

- generated objects use `JsonExtensionData` only for fields unknown to the pinned schema;
- a recognized generated union stores only its typed option;
- only a union shape that matches no reviewed variant retains a raw `Unknown` `JsonElement`;
- unconstrained `JsonElement` remains only where the provider OpenAPI schema itself is unconstrained.

Legacy convenience adapters such as `ListPostsAsync` now read the generated typed list payload directly.

## Connection / URL behavior

### No hard-coded Vitreum domains

The legacy `ZernioEnvironmentContract` hard-coded:

- `vitreum-dev.7x0.ir`
- `vitreum.7x0.ir`

Those runtime hard-codes are removed.

`ZERNIO_PUBLIC_BASE` is now the configured Vitreum HTTPS origin. It must be an absolute HTTPS origin with no path/query/fragment. The stable application route remains:

`/instagram/callback`

Therefore changing Vitreum's public domain is a configuration change rather than a code change.

### Custom connect domain is mandatory

Current product connection policy requires `ZERNIO_CONNECT_DOMAIN`.

The value is a DNS hostname from configuration; no hostname is hard-coded.

Before a connection URL is created, the gateway verifies through Zernio that the exact hostname exists and is:

- `status=active`
- `ownershipVerified=true`
- `connectEnabled=true`

The successful readiness check is cached once per gateway instance. The runtime does not create domains, alter DNS, or mutate provider domain configuration on each user connection.

If configuration/domain readiness is missing:

- `connect_domain_not_configured`
- `connect_domain_not_found`
- `connect_domain_not_ready`

After `createConnection`, the returned `authUrl` must be absolute HTTPS on exactly the configured custom domain. Otherwise the flow fails closed with:

`connect_domain_auth_url_mismatch`

There is no silent fallback to `zernio.com`.

Official live Zernio OpenAPI documents the custom connection-domain mechanism and states that active, connect-enabled custom domains are used for new connect links.

### CLI removal did not cause provider-hosted auth URLs

Git history of the pre-REST-v2 implementation was inspected. It already called Zernio SDK `GetConnectUrl` and returned the provider-generated `AuthUrl`. The application-owned `redirectUrl` remained the Vitreum callback.

Therefore the REST-v2/CLI change did not newly transfer URL ownership to Zernio. The product URL invariant is now stronger because branded custom-domain use is mandatory and verified.

## OAuth app identity

Official live `createConnection` OpenAPI describes `oauthAppId` as optional and specifically for choosing one of **your own OAuth apps under your own brand**.

Current product flow deliberately omits `oauthAppId`. This prevents the connection flow from selecting a custom Vitreum OAuth app and leaves app identity to Zernio's managed/default connector behavior.

A stale `ZERNIO_INSTAGRAM_OAUTH_APP_ID` configuration fails closed for both `instagram_login` and `facebook_login`.

Provider-level custom OAuth app capability is **not removed**:

- OAuth app CRUD/check operations remain implemented on `IZernioConnectionAdministration`;
- generated Zernio request contracts retain provider support for `oauthAppId`.

The exact UI display label “Social Media Connector” is not asserted from OpenAPI because the API description does not guarantee that literal label. It can be operationally confirmed later in credentialed UI/live acceptance.

## Login / provider restrictions

Current product baseline remains `instagram_login` unless deliberately configured otherwise.

Current live authority restrictions recorded in the capability matrix include, among others:

- post LIKE/UNLIKE require Facebook Login;
- account mention reads/profile lookup are Facebook-Login constrained;
- Story `type=live` is Facebook-Login constrained;
- comment `liked` mutation is separated from other moderation semantics;
- account webhook-subscription read/repair is specifically relevant to Instagram Login.

No Advanced/browser fallback is designed in this workstream.

## Comment semantics

The matrix explicitly separates:

- `OWNED_MEDIA_FIRST_COMMENT`
- `OWNED_MEDIA_COMMENT_REPLY`
- `OWNED_MEDIA_COMMENT_MODERATION`
- `OWNED_MEDIA_PRIVATE_REPLY`
- `MENTION_REPLY`
- `EXTERNAL_TARGET_COMMENT`
- `EXTERNAL_TARGET_COMMENT_REPLY`

Provider evidence proves `createComment` can create a top-level comment on a post the connected account did not publish.

External-target **reply** semantics are not inferred from that fact and remain unproven unless provider evidence explicitly establishes them.

## Post Windows

Implemented/current:

- `createPostWindow`
- `getPostWindow`
- `listPostWindows`
- `deletePostWindow`

`post.tracking_completed` remains the relevant completion event.

## Relevant source changes

Key files include:

- `backend/src/Vitreum.Social/InstagramProviderPayload.cs`
- `backend/src/Vitreum.Social/ZernioProviderModels.Generated.cs`
- `backend/src/Vitreum.Social/InstagramProviderContracts.cs`
- `backend/src/Vitreum.Social/InstagramOperatingPlane.cs`
- `backend/src/Vitreum.Social/ZernioOperatingCapabilities.cs`
- `backend/src/Vitreum.Social/ZernioGateway.cs`
- `backend/src/Vitreum.Social/ZernioV2Client.cs`
- `backend/src/Vitreum.Social/ZernioEnvironmentContract.cs`
- `ops/verification/zernio_v2_projection.py`
- `.github/workflows/verify.yml`

## Component tests authored/updated

Coverage includes:

- typed nested response projection;
- unknown object-field preservation;
- known union variants stored typed-only;
- raw `Unknown` only for unmatched future union shapes;
- list/pagination projection;
- lifecycle profile/account/connection-code routes;
- comment subtype separation;
- Post Window operation mapping;
- dynamic public callback origin validation;
- mandatory custom connect domain;
- domain readiness caching;
- missing/not-ready/mismatched-domain fail-closed behavior;
- `oauthAppId` omission in product connections;
- stale custom OAuth app product configuration rejection for both login methods.

Existing transport/reliability suites continue to cover provider errors, rate/retry behavior, webhook signature/dedupe/replay, command recovery/idempotency and connection flows.

## Verification performed in this working tree

### PASS — current typed projection generation

`python3 ops/verification/zernio_v2_projection.py --write`

Generated current 136-operation contracts/coverage successfully.

### PASS — live completeness/projection verifier

`python3 ops/verification/zernio_v2_projection.py`

The generated projection/coverage evidence is refreshed against Zernio `2.20261212.171027`. The live refresh changed coverage hashes but did not change the emitted generated C# type surface. Exact-SHA hosted acceptance is recorded externally in Shrimp/GitHub and must be green before this task is marked complete.

It verifies:

- every included operation still exists at the reviewed method/path;
- generated source matches selected current request/response schemas;
- constrained schemas do not degrade to generic raw fallback;
- future relevant candidates must be included or explicitly excluded;
- output coverage remains deterministic.

The guard demonstrated this behavior across successive provider revisions by detecting `getAutomationSettings`, `updateAutomationSettings`, `purgeConversations`, `updateWorkspaceInboxSync`, and the explicitly excluded Paid-Ads `getAd` candidate.

### Hosted exact-source acceptance contract

Required workflow:

`Verify Vitreum` with `scope=zernio`.

The workflow now runs both:

- live Zernio contract drift verification;
- typed projection/completeness verification.

Only a green `scope=zernio` run on the exact published source SHA satisfies this gate. Run receipts are kept in Shrimp/GitHub so this provider handoff does not become stale by self-referencing a later commit.

## Live proof boundary

P1-04.5 does not perform destructive live writes.

Current proof status:

- official live OpenAPI/docs evidence: current;
- deterministic live schema/completeness verifier: must be green on the exact published SHA;
- source/static invariant checks: covered by the same hosted gate;
- hosted exact-source C# tests: acceptance evidence is recorded in Shrimp/GitHub;
- credentialed UI/live provider acceptance: not performed in P1-04.5.

Do not claim production completion until the later required gates are executed.

## Mandatory artifacts

All five exist under `research/p1-04-5-zernio-completeness/`:

1. `ZERNIO_OPENAPI_AUTHORITY.md`
2. `zernio_instagram_operation_manifest.json`
3. `ZERNIO_FULL_PROJECTION_COVERAGE.json`
4. `ZERNIO_GROWTH_COACH_CAPABILITY_MATRIX.json`
5. `ZERNIO_GROWTH_COACH_HANDOFF.md`

## Acceptance rule

P1-04.5 is PASS only after the final source is published, `scope=zernio` is green on that exact SHA, run/job/artifact evidence is recorded in Shrimp, and the five artifacts above remain internally consistent. Failed runs remain historical evidence and are never promoted to PASS.

## Explicit non-scope

This workstream does not implement or redesign:

- the retired “Advanced Interaction” label (it referred only to the Instagram Coaching login/activation surface, not a second coaching feature);
- the Instagram Coaching login/activation flow (second Instagram login for the Vitreum Browser profile);
- Vitreum Browser;
- browser automation;
- alternate execution/fallback planes;
- Growth Coach orchestration.
