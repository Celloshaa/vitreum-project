# ADR-0002: Canonical Social Event Ingestion and Wake-Up

- Status: Accepted
- Date: 2026-12-13
- Scope: Vitreum Social inbound/provider events, beginning with Zernio Instagram events
- Owner decision: one canonical Vitreum event language, no provider polling, no permanent full-raw duplicate after successful normalization, no fixed-interval internal queue polling

## 1. Context

Vitreum already has a durable webhook ingress and a PostgreSQL-backed processing queue.

Current source proves:

- `ZernioWebhookIngress` verifies the signed raw body, deduplicates by provider event id and persists before asynchronous processing;
- `SocialInboundProcessor` claims pending rows with `FOR UPDATE SKIP LOCKED`;
- `ZernioEventNormalizer` currently provides complete semantic normalization only for `social.message.received`;
- `AdminSocialInboundConsumer` requires normalized conversation and sender identity, so non-DM interaction events can be durably received yet remain unusable by Admin;
- `SocialInboundWorker` currently wakes by checking the database every two seconds when idle;
- generated provider DTO infrastructure already uses `JsonExtensionData` so newly added Zernio fields can be retained until contracts are regenerated.

The problem is therefore not missing Zernio REST endpoints. The missing boundary is the complete, versioned translation from a provider event into Vitreum's own event language.

## 2. Evidence used for this decision

Repository evidence:

- `backend/src/Vitreum.Social/ZernioWebhookIngress.cs`
- `backend/src/Vitreum.Social/SocialInboundEvent.cs`
- `backend/src/Vitreum.Social/SocialInboundProcessor.cs`
- `backend/src/Vitreum.Social/ZernioEventNormalizer.cs`
- `backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs`
- `backend/src/Vitreum.Social/InstagramProviderPayload.cs`
- `research/p1-04-4-zernio-instagram-v2/instagram_v2_webhook_event_manifest.json`
- `research/p1-04-4-zernio-instagram-v2/FINAL_REPORT.md`

Provider authority reviewed on 2026-12-13:

- https://docs.zernio.com/webhooks
- https://docs.zernio.com/webhooks/inbox
- https://docs.zernio.com/webhooks/inbox/message-received
- https://docs.zernio.com/webhooks/inbox/comment-received
- https://docs.zernio.com/mentions/list-inbox-mentions

Relevant provider facts:

- webhook delivery is signed, at-least-once and may contain duplicates;
- Zernio says to persist first, answer 2xx quickly, then process in a background worker;
- `id` is stable across retry/redelivery and is the deduplication key;
- the top-level envelope includes `event`, `timestamp`, optional `profiles`, optional `test` and optional `truncated`;
- event payloads evolve and different event families have different resource identifiers;
- Zernio account ids can change across reconnects, so they are provider routing identifiers, not Vitreum business identity;
- Instagram comments and mentions are event/webhook driven;
- Instagram/Facebook attachment URLs may expire and Zernio explicitly says not to persist those URLs as durable identity.

PostgreSQL authority reviewed on 2026-12-13:

- LISTEN/NOTIFY is asynchronous inter-process notification;
- NOTIFY issued in a transaction is delivered only after commit;
- PostgreSQL recommends a LISTEN-then-initial-state-scan pattern to avoid the listener startup race;
- `FOR UPDATE SKIP LOCKED` is appropriate for multiple consumers of a queue-like table.

## 3. Decision summary

Vitreum will have one canonical event model: `SocialEventV1`.

Provider JSON is an ingress format, not a second product data model.

The processing lifecycle is:

```text
Zernio webhook
  -> verify HMAC over exact raw bytes
  -> resolve tenant/account binding
  -> dedupe on (provider, providerEventId)
  -> durably persist pending ingress event
  -> commit
  -> PostgreSQL wake notification
  -> return 2xx
  -> canonicalize into SocialEventV1
  -> clear successful transient ingress payload
  -> dispatch typed canonical event to consumers
```

All Admin, AI, Activity, Publishing and future consumers use `SocialEventV1` or typed projections derived from it. They do not parse Zernio JSON directly.

## 4. Canonical event envelope

A successfully normalized event has these first-class fields.

| Field | Contract |
| --- | --- |
| `Id` | Vitreum UUID. Stable internal event identity. |
| `SchemaVersion` | Canonical Vitreum event schema version. Starts at `1`. |
| `NormalizerVersion` | Version of the provider-to-Vitreum mapping that produced the row. |
| `TenantId` | Resolved Vitreum tenant. Never inferred by an AI model. |
| `Provider` | Provider identifier, currently `zernio`. |
| `ProviderEventId` | Exact Zernio webhook `id`; unique together with `Provider`. |
| `ProviderEventType` | Exact provider event name, e.g. `comment.received`. |
| `Type` | Vitreum canonical type, e.g. `social.comment.received`. |
| `Area` | Stable domain area such as `account`, `message`, `comment`, `mention`, `conversation`, `publishing`, `analytics`. |
| `Kind` | Stable semantic class: `customer_inbound`, `outbound_result`, `mutation`, `receipt`, `engagement`, `lifecycle`, `handoff`, or `health`. |
| `Platform` | Platform when defined, e.g. `instagram`. |
| `AccountBindingId` | Stable Vitreum `InstagramAccountBinding.Id` when the event maps to one connected account. |
| `ProviderAccountId` | Zernio account id for provenance/routing. It is not the durable Vitreum identity. |
| `ProviderProfileId` | Zernio profile id when present/resolved. |
| `PlatformAccountId` | Stable platform account/user id from the Vitreum account binding when known. |
| `PrimaryResourceType` | Primary resource class: message/comment/mention/conversation/post/account/etc. |
| `ProviderResourceId` | Zernio/internal provider resource id when one exists. |
| `PlatformResourceId` | Platform-native resource id when one exists. |
| `OccurredAt` | Domain occurrence time from the resource when available; otherwise provider event timestamp. |
| `OccurredAtSource` | `resource` or `provider_event`, so ordering provenance is explicit. |
| `ProviderGeneratedAt` | Zernio top-level `timestamp`. |
| `ReceivedAt` | Time Vitreum received the webhook. |
| `Origin` | `live_webhook`, `historical_import`, or `recovery_import`. Retry/redelivery is not a new origin; it deduplicates to the same event. |
| `Test` | Zernio test-event flag. |
| `Truncated` | Zernio truncation flag. |
| `Completeness` | `complete`, `provider_truncated`, `provider_unavailable`, or `awaiting_enrichment`. |
| `DetailsJson` | Versioned event-family detail document containing every documented durable field not already in the common envelope. |
| `ProviderExtensionsJson` | Only provider fields not yet represented by the typed contract. Must not repeat mapped fields. |
| `PayloadSha256` | SHA-256 of the exact signed ingress body for integrity/conflict evidence. |
| `IngressPayloadJson` | Transient exact ingress body while pending/failed. Cleared after successful canonicalization. |
| `ProcessingState` | `pending`, `processed`, or `failed`. |
| `ProcessingAttempts` | Number of canonicalization/dispatch attempts. |
| `LastAttemptAt` | Last processing attempt time. |
| `NextAttemptAt` | Next retry deadline when retryable. |
| `ProcessedAt` | Successful terminal processing time. |
| `ProcessingErrorStage` | Stable stage, if failed. |
| `ProcessingErrorCode` | Stable machine-readable error code, if failed. |

The physical table may be migrated from the current `VitreumSocialInboundEvents`, but there must be one authoritative event store, not old and new stores in parallel.

## 5. Event-family detail contracts

`DetailsJson` is not arbitrary JSON. It is serialized from a versioned typed record selected by `Type`.

The initial family records are:

- `MessageEventDetailsV1`
- `CommentEventDetailsV1`
- `MentionEventDetailsV1`
- `ReactionEventDetailsV1`
- `ReferralEventDetailsV1`
- `ConversationEventDetailsV1`
- `AccountEventDetailsV1`
- `PublishingEventDetailsV1`
- `AnalyticsEventDetailsV1`

For every supported Zernio event, every documented payload field must have exactly one disposition:

1. common canonical envelope field;
2. typed event-family detail field;
3. deliberately transient transport value replaced by a durable reference;
4. `ProviderExtensionsJson` because the provider added a field not yet in the reviewed Vitreum contract.

There is no fifth category named "ignored".

### Message details

Persist the documented durable message/conversation/account context, including:

- Zernio message id;
- conversation id;
- platform message id;
- direction;
- text/content retention state;
- sender stable platform id, contact id when supplied, display snapshot and Instagram relationship snapshot when supplied;
- sent time and read state;
- attachment descriptors: array index, type, original type, MIME type, unavailable reason and durable resolver coordinates;
- message metadata such as standby, reply/quote, interactive response, referral and story/share context when supplied;
- conversation and account context required to interpret the event.

Do not persist Instagram/Facebook signed CDN URLs as durable event facts. Store stable resolver coordinates. If the provider documents an attachment as non-recoverable after URL expiry, promote the asset through the existing Vitreum durable-media authority before clearing the transient ingress payload, subject to the product's content-retention policy.

### Comment details

Persist all documented durable comment context, including:

- platform comment id;
- optional Zernio post id;
- platform post id;
- text;
- author platform id, username/name snapshot, own-account tri-state and Instagram relationship snapshot when supplied;
- created time;
- reply flag and parent comment id;
- Instagram live-comment flag when supplied;
- ad context when supplied;
- stable post context and permalink when supplied;
- connected account context.

Do not treat an absent optional Instagram author profile as false; it means unknown.

### Mention details

Zernio documents `mention.received` as carrying the same fields as List mentions items. Preserve:

- mention document id;
- platform;
- mention type;
- media id/post id/comment id as applicable;
- account id and account username;
- content and content-retention state;
- author ids/name/username snapshot where the platform supplies them;
- organizational entity;
- published and created timestamps;
- permalink when supplied.

Platform absence is data, not an empty identity. For example, Instagram comment mentions can legitimately omit the commenter identity.

### Reaction details

Preserve the documented reaction action and emoji, referenced message ids, sender identity, conversation/account context and reaction occurrence time.

A reaction is its own engagement event and must not be converted into a synthetic inbound DM.

### Referral details

Preserve the documented referral object, sender, conversation/account context and provider occurrence timestamp.

A referral accompanying a message remains message metadata; only standalone referrals use `social.referral.received`.

### Conversation details

Preserve the provider conversation identity, participant/contact context, account context and control/handoff state. `conversation.started` is lifecycle, not a synthetic message.

### Account, publishing and analytics details

Preserve every documented durable event field in the matching typed family record. These events update deterministic account/publishing/analytics truth. They do not enter customer chat memory merely because they came through the same webhook endpoint.

## 6. Forward compatibility without dirty duplication

Permanent storage of both a complete raw provider document and the same mapped canonical data is rejected as two representations of the same semantics.

Instead:

1. The exact raw body is needed at ingress for HMAC verification and durable asynchronous processing.
2. While an event is `pending` or `failed`, `IngressPayloadJson` retains the exact JSON so no event is lost when code or provider schema is wrong.
3. Normalization uses typed provider contracts that follow the existing `InstagramProviderObject.ExtensionData` pattern.
4. All known documented fields are written into the canonical envelope/details.
5. Unknown fields are moved, path-preserving, into `ProviderExtensionsJson`.
6. In the same successful transaction that marks the event processed, `IngressPayloadJson` is cleared.
7. `PayloadSha256` remains as immutable integrity/conflict evidence.
8. Failed/unrecognized events keep their ingress payload until they can be reprocessed or intentionally dead-lettered under retention policy.

Product consumers must never branch on `IngressPayloadJson` or `ProviderExtensionsJson`. Extensions are for contract evolution/reprocessing/diagnostics only until promoted into a reviewed canonical field.

This gives forward compatibility without a second business-truth path.

## 7. Tenant and account routing

Tenant/account resolution is deterministic and fail-closed.

- Resolve the current provider account to the existing `InstagramAccountBinding`.
- Persist `AccountBindingId` as the stable Vitreum reference.
- Keep Zernio `accountId` and profile ids as provider provenance.
- When `profiles[].externalId` is present, use it as additional routing evidence and require it to agree with the resolved Vitreum tenant/binding policy.
- A provider account/profile mismatch, cross-tenant conflict, or ambiguous multi-tenant target is a terminal routing error, not an AI decision.
- Reconnect may change provider account ids; it must not create a new Vitreum customer/account identity when the underlying bound platform identity is the same and the connection flow has verified it.

## 8. Dedupe and ordering

- Unique provider delivery identity: `(Provider, ProviderEventId)`.
- A duplicate with the same payload hash is acknowledged and not processed again.
- The same provider event id with a different hash is a conflicting duplicate and must be surfaced as an integrity error.
- Resource id is not the event id.
- `OccurredAt` orders domain events where the provider supplies a resource time.
- `ProviderGeneratedAt` records when Zernio built the webhook.
- `ReceivedAt` is transport/operations timing only.

## 9. Truncation and ephemeral data

A webhook with `truncated=true` is never silently marked complete.

- set `Completeness=provider_truncated`;
- perform a single event-triggered enrichment read when the provider exposes a stable resource read and product policy permits it;
- this read is not polling;
- if the full content cannot be recovered, preserve the explicit incomplete state.

Ephemeral signed URLs are transport capabilities, not durable business facts. Persist stable ids/resolver coordinates or a Vitreum-owned durable asset reference instead.

## 10. Central processing errors

All event-processing failures use one error vocabulary.

Stages:

- `signature`
- `envelope`
- `tenant_binding`
- `canonicalize`
- `enrichment`
- `dispatch`
- `consumer`

Each failure records:

- internal event id;
- provider event id;
- stage;
- stable error code;
- retryable/terminal classification;
- attempt count/timestamps;
- sanitized correlation/diagnostic data.

Never persist credentials, webhook secrets, authorization headers or sensitive exception payloads in error fields.

Schema/contract drift must be distinguishable from transient provider/network failure.

## 11. Consumer policy

Canonicalization describes what happened. It does not let an AI model decide what happened.

Consumers derive behavior from `Type`, `Kind`, event details, tenant policy and ownership.

Baseline semantics:

| Event family | Canonical destination |
| --- | --- |
| inbound message | customer relationship/conversation; AI candidate only after standby/history/ownership policy |
| comment received | customer/engagement relationship and activity; reply policy is downstream |
| mention received | customer/engagement relationship and activity where actor identity exists; reply policy downstream |
| reaction received | relationship/activity signal; not a synthetic DM |
| referral received | relationship/conversation context signal |
| message mutation/read | reconcile existing message/activity state |
| conversation lifecycle/control | conversation lifecycle/ownership state |
| account lifecycle/health | account state/activity |
| publishing lifecycle | publishing state/activity |
| analytics synced | analytics state/activity |

A missing actor on a provider event does not justify inventing one or forcing it into a customer conversation.

## 12. Internal queue wake-up

Fixed-interval database polling is not the baseline.

PostgreSQL remains the durable work authority.

### New work

Within the same transaction that durably inserts/enqueues a new event, issue a lightweight PostgreSQL `NOTIFY` on a dedicated channel after the row write. PostgreSQL delivers the notification only if the transaction commits.

The notification payload is only a wake hint, preferably the internal event id or simply "work available". The event data stays in PostgreSQL.

### Worker startup/reconnect

A worker:

1. opens a dedicated PostgreSQL connection;
2. executes and commits `LISTEN`;
3. immediately drains due rows from the durable table;
4. then waits for notifications.

This order follows PostgreSQL's documented startup-race rule.

If the LISTEN connection drops, reconnect, LISTEN, then recovery-drain again.

### Claiming work

Continue to claim due rows with transactional `FOR UPDATE SKIP LOCKED`.

This remains the concurrency authority and keeps multi-instance consumers safe.

### Retry deadlines

A retry row may have a future `NextAttemptAt`. Notifications alone cannot guarantee a wake at that future instant.

Therefore the worker waits for whichever happens first:

- a PostgreSQL notification;
- a one-shot delay to the earliest known `NextAttemptAt`;
- cancellation/shutdown.

This is a deadline wake-up, not periodic polling.

After either wake source, drain all currently due work before waiting again.

There is no fixed 2-second provider or database polling loop.

### Why no broker

No Kafka/RabbitMQ/Redis queue is introduced for this phase.

PostgreSQL already owns durability and locking. LISTEN/NOTIFY adds low-latency wake-up without creating another delivery authority.

## 13. Implementation consequences for the current code

Task A must evolve the existing path rather than add another one.

Expected changes are bounded to the current Social event subsystem and consumers:

- replace the partial DM-shaped normalization contract with `SocialEventV1`;
- evolve/rename `SocialInboundEvent` as needed so the domain model no longer implies every provider event is an inbound message;
- migrate the single existing event table instead of creating a second parallel event store;
- make event-family details typed/versioned;
- use existing generated provider extension-data conventions;
- clear successful transient ingress payload after canonicalization;
- retain failed ingress payload for recovery;
- replace `Actionable` boolean with deterministic downstream policy derived from canonical event semantics;
- replace ambiguous `ObservedAt` with explicit occurrence/provider-generated/received timestamps;
- replace the fixed idle delay loop with the PostgreSQL wake-up design above;
- keep `FOR UPDATE SKIP LOCKED` and durable retry state;
- update the event manifest to map every supported Zernio event to canonical `Type`, `Area`, `Kind`, detail contract and consumer destination.

Do not leave old and new normalizers active together.

## 14. Verification contract

The implementation is not accepted until evidence proves:

- every currently subscribed/supported Zernio event has one intentional canonical mapping or a deliberate terminal unsupported classification;
- no documented field is silently dropped;
- unknown newly introduced fields survive in provider extensions;
- a successfully normalized event no longer retains a duplicate full ingress payload;
- a failed normalization retains enough exact ingress evidence to be repaired/reprocessed;
- provider duplicate/redelivery is idempotent;
- conflicting duplicate is visible;
- tenant/account mismatch fails closed;
- comment/mention/message/reaction/referral fixtures map to the correct typed detail contracts;
- lifecycle events do not accidentally enter chat memory;
- notification wake-up processes a committed row promptly;
- a notification lost during worker downtime is recovered by the startup/reconnect drain;
- multi-worker claims do not double-process rows;
- future retry wakes at its deadline without a fixed polling loop;
- no Zernio/Instagram polling is introduced to discover interactions.

## 15. Rejected alternatives

### Permanent full raw JSON plus canonical fields

Rejected as the steady-state model because it creates two overlapping representations and encourages product code to bypass the canonical contract.

Raw JSON remains only transiently for pending/failed processing.

### Canonical fields only, dropping unknown provider fields

Rejected because Zernio webhook schemas evolve and future use cases would lose information before Vitreum regenerates its typed contracts.

### Fixed interval PostgreSQL dequeue polling

Rejected because PostgreSQL can wake workers asynchronously while still retaining durable rows and recovery semantics.

### Separate message broker

Rejected for this phase because it adds a second infrastructure/delivery authority without a demonstrated need.

### Provider polling for comments/messages/mentions

Rejected. Instagram interaction ingestion remains event/webhook driven.
