# ADR-0002: Canonical Social Event Ingestion and Wake-Up

- Status: Accepted
- Date: 2026-12-13
- Revision: 2 — engineering audit for AI-only development
- Scope: Vitreum Social provider events, beginning with Zernio Instagram

This revision supersedes the first 2026-12-13 wording.

The first revision correctly established one Vitreum event language and event-driven processing, but two ideas are rejected after deeper review:

1. a permanent canonical unknown-field / extension-data bag;
2. storing every documented provider field merely because it exists.

Both increase ambiguity and long-term data/code growth. Vitreum instead uses strict provider contracts, explicit field purpose, framework-native module dispatch, data minimization, and schema-drift quarantine.

## 1. Engineering rules

These rules are binding because Vitreum is developed by AI agents and the architecture must resist accidental layering.

1. One authority per concept.
2. Provider transport format is not a domain model.
3. Canonical Social contracts are closed, typed .NET contracts.
4. No arbitrary metadata bag exists in canonical Social contracts.
5. Unknown provider structure is a contract-drift failure, not future data to store.
6. Every known provider field has an explicit purpose: canonical, transport-only, or deliberately dropped with a reason.
7. "Maybe useful later" is not a persistence purpose.
8. Existing .NET/ABP/EF Core/PostgreSQL/OpenTelemetry facilities are preferred when their semantics match the requirement.
9. A framework feature is not used merely because it exists; it must reduce custom infrastructure without weakening correctness or resource efficiency.
10. Architecture-critical rules are enforced by types/tests/constraints where practical, not only prose.

These rules refine, not replace, the existing project authorities:

- `VITREUM_PROJECT_WORKING_RULES.md`
- `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`
- `VITREUM_OWNER_SECURITY_AND_VISIBILITY_2026-12-03.md`
- `.developer/PROJECT_POLICY.md`

## 2. Evidence

Repository evidence:

- `backend/src/Vitreum.Social/ZernioWebhookIngress.cs`
- `backend/src/Vitreum.Social/SocialInboundEvent.cs`
- `backend/src/Vitreum.Social/SocialInboundProcessor.cs`
- `backend/src/Vitreum.Social/ZernioEventNormalizer.cs`
- `backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs`
- `backend/src/Vitreum.Social/InstagramProviderPayload.cs`
- `ops/verification/zernio_v2_contract_drift.py`
- `research/p1-04-4-zernio-instagram-v2/instagram_v2_webhook_event_manifest.json`

Current source shows:

- signed webhook ingress and provider-event dedupe already exist;
- the database row is already the durable retry authority;
- `FOR UPDATE SKIP LOCKED` already claims work safely;
- the current normalizer is effectively message-shaped;
- `AdminSocialInboundConsumer` only mutates local Admin database state and schedules later AI work; it does not need a custom consumer framework;
- the current worker sleeps two seconds when idle;
- generic generated provider REST DTOs currently use `JsonExtensionData`;
- current Zernio OpenAPI drift verification checks operation identities/paths, not webhook payload-field schemas.

Provider evidence reviewed on 2026-12-13:

- https://docs.zernio.com/webhooks
- https://docs.zernio.com/webhooks/inbox
- https://docs.zernio.com/webhooks/inbox/message-received
- https://docs.zernio.com/webhooks/inbox/comment-received
- https://docs.zernio.com/mentions/list-inbox-mentions

Framework/runtime evidence reviewed on 2026-12-13:

- ABP Event Bus documentation: modular-monolith module communication should use ABP event bus; the distributed abstraction works in-process by default until an external broker is configured.
- ABP Background Jobs documentation: the default persistent worker polls its store at fixed intervals.
- ABP Correlation ID/Audit infrastructure propagates correlation through framework event handling/audit/logging.
- .NET System.Text.Json supports `JsonUnmappedMemberHandling.Disallow`.
- PostgreSQL `LISTEN/NOTIFY` provides asynchronous wake-up, while committed database rows remain the durable authority.
- PostgreSQL `FOR UPDATE SKIP LOCKED` is appropriate for queue-like multi-consumer claiming.

Provider contract findings during implementation:

- The existing ingress and the Vitreum Zernio integration standard use the v1 signed webhook envelope. Zernio publishes a distinct v2 webhook envelope. The REST client version does not identify which webhook envelope a subscription delivers.
- Zernio documents reconnect as `account.connected` with `account.reconnected` on the account object. The standalone `account.reconnected` name in the legacy ingress allowlist and research manifest has no entry in either provider webhook OpenAPI document.
- V1 sequence enrollment and workflow run deliveries can originate from Instagram messaging automations. These envelopes contain profile and workflow references but no platform account identifier. The parser validates these contracts and retains the signed receipt in quarantine. A profile association alone cannot authorize an Instagram domain event.
- Aggregate publishing deliveries such as `post.published` carry the target account IDs in `post.platforms[]` and can cover multiple accounts. The existing receipt and dedupe contract identifies one delivery and one tenant/account binding. Resolve a unique Instagram binding before dispatch. A delivery that spans several Vitreum tenant/account bindings is ambiguous under the accepted receipt model and must fail closed. Cross-binding dispatch requires an explicit ADR decision.

Sources: [Zernio v1 OpenAPI](https://zernio.com/openapi.json), [Zernio v2 OpenAPI](https://zernio.com/openapi-v2.json), [account.connected](https://docs.zernio.com/webhooks/accounts/account-connected), [post.published](https://docs.zernio.com/webhooks/social/post-published).

## 3. Boundary model

The flow is:

```text
Zernio webhook
  -> verify exact signed body
  -> resolve tenant/account binding
  -> dedupe provider delivery
  -> persist SocialIngressReceipt (raw body only while pending/failed)
  -> commit
  -> PostgreSQL wake hint
  -> 2xx

worker
  -> strict provider DTO deserialize
  -> typed provider-to-canonical mapping
  -> publish typed canonical Social ETO through ABP event bus
  -> deterministic module handlers update domain state
  -> mark receipt processed and clear raw body
```

There is no permanent canonical JSON event blob and no second semantic store.

## 4. SocialIngressReceipt is transport state, not business truth

The current `SocialInboundEvent` table/entity should evolve in place into a transport-oriented receipt/queue concept such as `SocialIngressReceipt`.

It owns only provider-delivery and processing facts:

- internal receipt id;
- tenant id once deterministically resolved;
- stable Vitreum account binding id when resolved;
- provider;
- provider event id;
- exact provider event name;
- provider account/profile routing identifiers when needed;
- provider-generated timestamp;
- Vitreum received timestamp;
- payload SHA-256;
- processing state;
- attempt count;
- last attempt;
- next retry deadline;
- processed timestamp;
- stable error stage/code;
- ABP correlation id;
- exact ingress JSON only while processing is pending/failed/schema-drift.

A successful receipt does not retain the provider body.

The provider body is inaccessible to Admin/AI/Activity/Publishing domain code. It exists only inside the Social provider boundary.

Retention/deletion duration for failed/quarantined raw receipts is not selected by this ADR because the owner security register requires explicit owner approval for retention periods. Until a retention policy is approved, do not silently add a cleanup period or indefinite-retention promise; preserve current runtime behavior and keep the data outside product-domain access.

## 5. Strict webhook contracts: no unknown-field storage

Webhook parsing must not reuse an open-ended extension-data contract.

For the Zernio webhook path:

- define internal, event-family-specific provider DTOs;
- deserialize with `System.Text.Json`;
- use `JsonUnmappedMemberHandling.Disallow` or equivalent type-level/source-generated configuration;
- use a source-generated `JsonSerializerContext` where practical;
- required provider fields are represented as required typed members;
- open provider enum values remain explicit open string/enum wrappers only where the provider actually defines an extensible enum.

If a webhook contains a property not represented by the reviewed DTO:

```text
strict deserialize
  -> JsonException / provider_schema_drift
  -> receipt remains failed/quarantined with exact ingress evidence
  -> no canonical event is emitted
  -> contract is reviewed and consciously revised
```

There is no `ProviderExtensionsJson`, `UnknownFields`, arbitrary dictionary, or generic JSON bag in canonical storage.

The existing `InstagramProviderObject.ExtensionData` used by generic generated provider REST models is not authority for webhook canonicalization. Do not propagate that pattern into the webhook domain path. Do not modify unrelated generated REST models unless evidence shows they should also become strict.

## 6. One runtime webhook contract registry

Create one runtime authority, e.g. `ZernioWebhookContractRegistry`.

Ingress, canonicalization and tests use this registry rather than maintaining separate hard-coded event lists.

Each registry entry binds:

- exact provider event name;
- strict provider DTO type / serializer metadata;
- canonical ETO type;
- canonical area/kind;
- mapper;
- destination semantics.

The existing research webhook manifest remains research/evidence unless implementation deliberately replaces it with generated documentation from this runtime registry. It must not become a second runtime authority.

Unknown event names fail as unsupported provider contract/drift; they are not accepted into a generic fallback handler.

## 7. Explicit field purpose

Every property on a strict webhook provider DTO must be classified in code as one of:

- **Canonical** — mapped into a typed canonical ETO because a current consumer or reconciliation invariant requires it.
- **TransportOnly** — required to verify/route/resolve/enrich the event but not persisted in the canonical domain.
- **Drop(reason)** — intentionally discarded because it has no approved product/operational/audit purpose, duplicates another authoritative value, is ephemeral, or violates data-minimization requirements.

Use a small domain-specific attribute/metadata mechanism plus reflection tests if needed; do not add a third-party mapping framework solely for this.

The classification is documentation and a CI fitness function. It must not become another runtime data store.

Examples:

- signed CDN URL: TransportOnly or Drop after durable asset promotion;
- provider event id: Canonical processing identity/receipt identity;
- duplicate display snapshot with no consumer: Drop with reason;
- comment text used by Admin: Canonical;
- field with no current consumer: Drop with reason, not "store just in case".

## 8. Canonical Social contracts are typed .NET ETOs

Do not persist `DetailsJson` or a generic `SocialEventV1` JSON document.

Canonical events are typed .NET event-transfer objects. Use a small closed family of contracts, for example:

- `SocialMessageEventEto`
- `SocialCommentReceivedEto`
- `SocialMentionReceivedEto`
- `SocialReactionReceivedEto`
- `SocialReferralReceivedEto`
- `SocialConversationEventEto`
- `SocialAccountEventEto`
- `SocialPublishingEventEto`
- `SocialAnalyticsEventEto`

Each ETO contains only typed fields required by current domain behavior/reconciliation.

No canonical ETO may expose:

- `JsonElement`
- `JsonDocument`
- `object`
- arbitrary dictionary/metadata bags
- raw provider payload
- provider-specific extension data

Provider identifiers are included only where they are required for identity, reconciliation, idempotency or later provider operations.

The stable Vitreum account identity is `InstagramAccountBinding.Id`; a Zernio account id remains provider routing/provenance and may change after reconnect.

## 9. Use ABP Event Bus for module dispatch

The existing custom `ISocialInboundConsumer` fan-out is not needed as a parallel framework.

After strict canonicalization, publish the typed canonical ETO using ABP's event-bus abstraction.

For the current lean modular monolith:

- use ABP's in-process/default distributed-event-bus behavior for Social -> Admin/module communication;
- handlers implement ABP event-handler contracts;
- handlers use ABP unit-of-work semantics;
- do not add RabbitMQ/Kafka/Redis/Rebus merely for this path;
- do not add ABP outbox/inbox now because the provider receipt already supplies durable pre-dispatch retry and adding another durable queue would duplicate responsibility.

If Vitreum later genuinely moves this boundary out of process, the existing ABP event-bus abstraction is the migration seam. At that future point, an external bus and ABP outbox/inbox can be evaluated from evidence.

Current event handlers must remain local-state handlers. Do not call Zernio, AI providers, or other long-running external services inside the ingestion transaction. They may record/schedule later work in domain state.

## 10. Use ABP/.NET cross-cutting infrastructure

Do not create a Social-specific tracing/error framework.

Use:

- ABP correlation id as the operation correlation identifier;
- existing ABP exception/error translation for API-facing failures;
- ABP audit/entity-change infrastructure where already enabled and appropriate;
- existing OpenTelemetry tracing;
- EF Core/Npgsql persistence and transactions;
- ABP unit of work;
- existing multi-tenancy/account-binding authority.

The Social receipt may add stable processing error stage/code because that is domain state required for retry/operator diagnosis. It must not invent a second exception shape or generic diagnostics bag.

No raw request/provider body is emitted into OpenTelemetry, normal logs or ABP audit custom properties.

## 11. Queue wake-up: use the existing PostgreSQL stack, not ABP Background Jobs

The durable work authority remains the existing PostgreSQL receipt table.

Do not move this provider-ingress queue into ABP Background Jobs:

- ABP's default persistent background-job worker polls its job store at fixed intervals;
- moving the same receipt into a second job store would duplicate queue identity/retry state;
- no current requirement justifies Hangfire/RabbitMQ/Quartz.

Instead use Npgsql/PostgreSQL, already part of the locked stack:

### New work

In the transaction that inserts a pending receipt, issue a lightweight `NOTIFY` after the row write. PostgreSQL delivers it after commit.

The notification is only a wake hint; it is never work authority.

### Worker lifecycle

The worker:

1. opens its dedicated Npgsql listener connection;
2. issues and commits `LISTEN`;
3. drains all currently due receipt rows;
4. waits for notification, nearest retry deadline, or shutdown.

On listener reconnect, repeat LISTEN + recovery drain.

### Claims/retries

- keep transactional `FOR UPDATE SKIP LOCKED`;
- after a wake, drain all due work;
- future retries use one one-shot wait to the earliest `NextAttemptAt`;
- no fixed two-second database polling loop remains;
- no provider polling is introduced.

This uses PostgreSQL/Npgsql capabilities already selected by Vitreum and adds no third-party queue authority.

## 12. Idempotency and failure semantics

Unique delivery identity is `(Provider, ProviderEventId)`.

- duplicate id + same payload hash: acknowledge, do not process again;
- duplicate id + different payload hash: integrity conflict;
- strict JSON/property mismatch: `provider_schema_drift`;
- unsupported provider event name: `unsupported_provider_event`;
- account/tenant ambiguity: fail closed;
- malformed required provider field: contract failure;
- transient handler/database failure: retry according to receipt retry policy.

Processing error stages remain a small closed set:

- signature
- envelope
- tenant_binding
- provider_contract
- canonicalize
- dispatch
- consumer

Do not create per-event error taxonomies.

## 13. Resource and data-growth rules

The hot path should have bounded work and bounded representations:

- one raw provider body while pending/failed;
- zero raw provider body after success;
- no permanent canonical JSON blob;
- one typed in-memory canonical ETO per dispatch;
- domain tables persist only domain facts that have current consumers;
- one durable receipt/retry authority;
- one event-dispatch abstraction;
- one tracing/correlation path;
- no broker or cache added for this flow.

Do not persist duplicate provider snapshots merely for hypothetical future AI features.

If a later feature needs a field that Vitreum deliberately dropped, that feature changes the reviewed contract going forward. It does not justify speculative retention today.

## 14. Machine-enforced anti-entropy checks

Task A must add focused hosted tests/architecture fitness functions using the existing test stack; do not add an architecture-test package unless existing facilities are insufficient.

At minimum prove:

1. strict webhook DTOs reject an unknown property;
2. every provider DTO property has an explicit Canonical/TransportOnly/Drop(reason) policy;
3. every supported provider event name is represented exactly once in the runtime registry;
4. ingress accepts only registry event names;
5. canonical ETO public properties contain no raw/generic JSON or arbitrary metadata bags;
6. Admin consumes typed ABP ETOs rather than parsing provider payloads;
7. no production consumer outside the Social provider boundary reads raw ingress JSON;
8. successful processing clears the raw provider body;
9. failed/schema-drift processing preserves the receipt evidence under the existing retention policy;
10. duplicate delivery is idempotent and hash conflict is visible;
11. ABP correlation id is retained across ingress processing/handler logging where framework support allows;
12. committed receipts wake the listener;
13. missed notifications are recovered by startup/reconnect drain;
14. concurrent workers cannot double-claim a receipt;
15. retry deadlines wake without fixed interval polling;
16. no periodic Zernio/Instagram discovery polling exists.

These tests are guardrails for future AI developers, not a second architecture authority.

## 15. Explicitly rejected designs

### Permanent unknown-field / extension bag in canonical data

Rejected. It becomes an unowned shadow schema and invites later code to depend on unreviewed provider structure.

### Permanent full raw payload plus typed canonical data

Rejected. It duplicates semantics and creates a bypass path.

### Persist every documented provider field

Rejected. It conflicts with data minimization and produces data/model growth without a current consumer.

### Drop unknown provider fields silently

Rejected. Strict deserialization must surface schema drift.

### Generic JSON canonical event store

Rejected. Vitreum uses typed .NET contracts and domain tables, not event-sourcing-by-accident.

### Custom Social consumer framework

Rejected where ABP Event Bus already provides module event dispatch.

### ABP Background Jobs for this ingress queue

Rejected for this use case because the default worker polls and would duplicate the existing durable receipt/retry authority.

### New broker

Rejected until there is a demonstrated cross-process requirement that the ABP in-process event-bus seam cannot satisfy.

### Fixed interval receipt polling

Rejected. Use PostgreSQL/Npgsql wake-up plus recovery drain and deadline waits.

### Provider polling for Instagram interactions

Rejected. Interaction discovery remains webhook/event driven.

## 16. Open owner-policy item

Retention/deletion duration for failed or schema-drift raw provider receipts remains OPEN because the current owner security register requires explicit owner approval for retention periods.

This OPEN item must not block Task A correctness. Task A preserves current retention behavior, prevents domain access to raw payloads, and does not invent a cleanup duration.
