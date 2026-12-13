# Vitreum Owner Console — Implementation Readiness, Control-Plane Design, and Observability Contract

**Date:** 2026-12-13
**Status:** PROPOSED OWNER-REVIEW DESIGN — documentation only; not yet implementation authority
**Branch reviewed:** `task/p1-07-1-growth-coach`
**Purpose:** define a useful, implementable Owner Console from current Vitreum source/task truth without inventing unavailable product state or creating a parallel authority.

---

## 1. Owner requirement captured

The desired product flow is one Vitreum application and one login model:

- the platform owner logs into Vitreum with the same personal Google identity used as their normal Vitreum identity;
- there is no separate "admin account" or separate owner login portal;
- the owner is still a normal Vitreum user with their own `UserId`, `TenantId`, ProductSession, AI usage and product activity;
- the same dashboard detects owner capabilities and exposes additional platform-owner views and controls;
- customers use the same application and same underlying product surfaces, but do not receive cross-tenant owner capabilities;
- the owner can see customers, connected Instagram state, AI usage/cost, Coach/Admin/Content/Social actions, failures, incidents and detailed operation traces;
- internal Vitreum Scout accounts appear as owner-managed internal assets;
- multiple Scout identities may exist as standby/fallback identities, while only one is active in the current one-slot browser runtime;
- future customer multi-account support remains a separate product decision and must not be accidentally implemented by reusing the Scout pool;
- every meaningful operation should become inspectable as a run with ordered steps, status, duration, safe input/output summary, source references, AI invocation links, provider request IDs and explicit failure/blocker information.

The Owner Console is therefore a **control plane and observability/read surface**, not a new source of truth for Coach, Admin, Social, AI, Content or Browser state.

---

## 2. Naming decision

Use **Owner Console** as the product/architecture name.

Do not call this surface merely "Admin Panel" because Vitreum already uses **Admin** for the customer-facing Admin/DM/CRM bounded context. The terms otherwise become ambiguous:

- **Owner Console** = platform-owner/operator control plane;
- **Admin** = customer conversation/DM/CRM intelligence and execution domain;
- **Growth Coach** = growth intelligence/recommendation/learning domain.

For authorization, prefer **PlatformOwner** over "root user". "Root" suggests bypassing normal tenancy/security rules. A PlatformOwner remains a normal Vitreum identity and receives explicit cross-tenant capabilities.

---

## 3. Current implementation reality

### 3.1 Identity — real modern backend capability

Current modern backend implements:

- `VitreumUser`
  - `Id`
  - `TenantId`
  - optional legacy `Username`
  - password hash for compatibility path
- `ExternalIdentity`
  - `UserId`
  - `Provider`
  - stable provider `Subject`
  - email metadata
  - email verification metadata
  - display-name metadata
- `ProductSession`
  - `Id`
  - `UserId`
- `VitreumPrincipal(UserId, TenantId)`

Google authentication is already implemented with server-side OAuth/OIDC flow, PKCE, nonce and validated Google ID token.

The authority key for a Google account is provider + stable Google `sub`, not email.

Repeated Google login resolves the same `ExternalIdentity` and therefore the same Vitreum user and tenant.

**Important gap:** there is currently no platform-owner role/capability model.

### 3.2 Current session API

Current `GET /api/auth/session` returns only:

```json
{
  "authenticated": true
}
```

The frontend therefore cannot currently know:

- user ID;
- tenant ID;
- Google display metadata;
- owner/platform capabilities;
- account type;
- permission set.

A richer current-user read model is required before a real Owner Console can be capability-gated correctly.

### 3.3 Frontend — good incremental implementation surface

Current frontend is a small Vite/React application with:

- Entry;
- Dashboard;
- Instagram callback;
- Advanced page;
- shared ProductShell/components.

There is no need for:

- a second frontend application;
- a second owner domain;
- a separate login page;
- an `/admin-login` flow.

The Owner Console can be added to the same application and product shell.

### 3.4 Social / Instagram — real modern backend capability

Current `InstagramAccountBinding` stores:

- tenant;
- provider profile ID;
- provider account ID;
- stable Instagram `PlatformUserId`;
- connected state.

Current database semantics include a unique index on `TenantId`.

**Therefore the current product supports one canonical Instagram binding per tenant.**

Today the correct customer-facing cardinality is:

`0 or 1 connected Instagram account per tenant`.

Do not show "3 connected accounts" for a customer until a separate multi-account product decision changes the Social model.

### 3.5 Modern backend scope today

Current ASP.NET backend bounded contexts are:

- `Vitreum.Identity`
- `Vitreum.Social`
- `Vitreum.Host`

Admin and Growth Coach do not yet exist as final modern ASP.NET product bounded contexts.

Existing Python/PoC Admin and Community implementations are valuable evidence/proof, but are not a good long-term Owner Console dependency.

Do not wire the new Owner Console directly to temporary `poc/zernio_connection/app.py` session/state APIs or SQLite internals merely to make screens look populated.

### 3.6 AI usage — Vitreum owns the accounting contract; providers are measurement inputs

Canonical P1-03 requires one Central AI/RAG/Agent/Usage foundation.

It explicitly requires every model, embedding and transcription invocation to have before execution:

- `tenantId`;
- `vitreumUserId`;
- `flowName`;
- `invocationId`.

The accounting identity must remain stable when Vitreum changes API vendors, reseller accounts, provider credentials or physical model routes.

**Decision:** usage accounting belongs to Vitreum. A provider is one source of raw usage/billing evidence, not the owner of Vitreum's historical usage numbers.

Current evidence already proves this is practical:

- the live Workers AI semantic receipt records measured `input_tokens` and `output_tokens` for real inference runs;
- current Workers AI text-generation API responses can expose `prompt_tokens`, `completion_tokens` and `total_tokens`;
- current Workers AI model pricing uses different physical units by modality: text/embeddings use token units, Whisper ASR uses audio duration, and Aura TTS uses input characters;
- Cloudflare may additionally map those units to its provider-specific Neuron billing system. Neurons must remain raw provider metadata, not Vitreum's universal usage unit.

Therefore the Central AI runtime should persist both:

1. **normalized Vitreum usage quantities** used consistently across provider changes; and
2. **raw provider usage/billing metadata** used for audit and reconciliation.

P1-03's `AiUsageLedger` remains the single authority. It must retain at minimum:

- model/provider/connector route;
- model/profile/prompt/schema versions;
- provider request/response IDs;
- normalized input, cached/cache-write, output and reasoning token quantities where applicable;
- embedding input token quantity where applicable;
- transcription audio duration where applicable;
- TTS input character quantity where applicable;
- other future modality-specific billable quantities without forcing them into fake "tokens";
- raw provider usage payload/fields in a safe normalized form;
- measurement source;
- latency;
- versioned price snapshot at invocation time;
- computed owner-accounting cost;
- provider-reported/billed cost when available as a separate field;
- usage kind;
- reconciliation state.

#### Measurement-source rule

Use the strongest available measurement source and record which one was used:

```text
PROVIDER_REPORTED
LOCAL_EXACT
LOCAL_ESTIMATE
RECONCILED_PROVIDER_BILLING
UNKNOWN
```

Rules:

- Provider-reported token usage is preferred for text billing reconciliation because server-side chat templates, caching and provider transformations can make a client-side token estimate differ from billed usage.
- Vitreum may count locally when the quantity is deterministic from the exact request artifact: for example audio duration for ASR or input characters for character-priced TTS.
- A model-specific tokenizer may be used for preflight/context budgeting and, only when proven equivalent to the billed tokenizer/serialization, as an exact local token source.
- Local estimates are useful for budgets before execution but must not silently become authoritative billed usage.
- Missing/unknown usage is `PENDING_RECONCILIATION`, never zero.

#### Owner-defined price profiles

Vitreum must not hard-code today's public provider price as the permanent accounting rule.

A versioned price profile should be assignable to the actual connector/account/route that was purchased.

The exact table/type/field names below are **proposal-only**, not a frozen implementation schema. The dev reviewer must reconcile them with P1-03 before implementation. What should remain stable is the behavior: versioned effective rates, explicit usage units, immutable historical price snapshots, and provider-independent aggregation.

Conceptually:

```text
AiPriceProfileVersion
  PriceProfileId
  Provider / ConnectorRef
  ModelOrUsageKind
  Currency
  EffectiveFrom
  EffectiveTo?
  PriceSource
    OWNER_DEFINED
    PROVIDER_LIST
    CONTRACT
  RateLines[]
    UsageUnit
    BasisQuantity
    Price
```

Examples:

```text
INPUT_TOKEN   1,000,000 units -> $6.00
OUTPUT_TOKEN  1,000,000 units -> $10.00

or, when the purchased API truly uses one blended rate:

TOTAL_TOKEN  10,000,000 units -> $10.00

or:

AUDIO_SECOND 60 units -> $0.000513
CHARACTER    1,000 units -> $0.03
```

The owner can therefore replace a provider/API tomorrow and assign a new price profile without changing historical usage semantics. Each invocation snapshots the price profile/rates actually effective at that time, so later edits never rewrite old cost.

This also separates two useful numbers:

- **Vitreum accounting cost** — computed from the owner-selected price profile;
- **provider billed/reconciled cost** — recorded separately when the provider exposes it.

They may differ intentionally, for example with prepaid credits, reseller markup, negotiated rates or free allowances.

P1-03 is currently pending, so the Owner Console must not create a competing usage store. It may expose only usage that already exists from authoritative evidence/runtime records; full per-user/model/cost accounting becomes live when the shared P1-03 meter exists.

### 3.7 Technical observability — partial foundation exists

The backend already has:

- OpenTelemetry ASP.NET instrumentation;
- HTTP client instrumentation;
- optional OTLP exporter;
- ABP correlation IDs;
- ABP auditing;
- provider request IDs;
- idempotency identities;
- safe exception behavior.

This is useful technical telemetry.

It is **not** sufficient as the Owner Console activity source because:

- OTLP export is optional;
- traces may be sampled/retained differently;
- raw spans are implementation-centric;
- business action status and user-facing blockers are not normalized.

The Owner Console needs a durable business-operation projection linked to technical trace IDs.

---

## 4. Owner identity and authorization design

### 4.1 Same Google account, no second admin identity

The desired owner flow is valid and should be the default:

```text
Google identity
  -> ExternalIdentity(provider=google, subject=<stable sub>)
  -> existing VitreumUser
  -> existing Tenant
  -> ProductSession
  -> server resolves PlatformOwner capability
  -> same /dashboard
  -> Owner Console features become visible
```

Do not create:

- a second "admin user";
- a separate owner password;
- a second tenant just for owner administration;
- an email-only `isAdmin` check;
- a client-side owner flag.

### 4.2 Proposed platform authorization record

A minimal durable shape:

```text
PlatformAccessGrant
  GrantId
  VitreumUserId
  Capability
  GrantedAt
  GrantedBy / GrantSource
  RevokedAt?
  MetadataVersion
```

Initial capability:

```text
PLATFORM_OWNER
```

Future capabilities can be added without changing authentication:

```text
PLATFORM_OPERATOR
PLATFORM_SUPPORT_READONLY
PLATFORM_FINANCE_READ
```

Do not implement those future roles until needed; the schema simply must not force a one-off boolean forever.

### 4.3 Owner bootstrap

Owner bootstrap must use stable identity, not mutable email.

Recommended initial sequence:

1. owner completes the existing real Google login once;
2. Vitreum has the verified Google `sub` -> `VitreumUserId` mapping;
3. an owner-approved server-side bootstrap/configuration or controlled migration grants `PLATFORM_OWNER` to that exact user;
4. grant is persisted and audited;
5. subsequent Google logins resolve the same user and the same grant.

A configuration bootstrap may key on the stable Google subject, but the durable platform grant should resolve to the Vitreum user.

Do not expose the owner's Google subject in normal UI.

### 4.4 Current-user projection

Prefer a richer endpoint such as:

```text
GET /api/me
```

or a versioned expansion of the current session API.

Proposed response:

```json
{
  "authenticated": true,
  "userId": "...",
  "tenantId": "...",
  "displayName": "...",
  "email": "...",
  "identityProvider": "google",
  "capabilities": [
    "PLATFORM_OWNER"
  ]
}
```

Frontend rendering is based on these capabilities for UX, but every owner endpoint must independently authorize server-side.

---

## 5. Owner remains a normal Vitreum user

The owner should not be moved outside the normal product identity model.

The owner has:

- a normal `UserId`;
- a normal `TenantId`;
- normal ProductSessions;
- normal AI usage attribution;
- their own activity history;
- internal Scout assets associated with owner/platform operations;
- possibly future normal customer-like business capabilities.

The difference is explicit additional platform capability.

This allows one consistent question everywhere:

> Which Vitreum user initiated or owns this workload?

AI usage, actions and activity can still be attributed to the owner's `vitreumUserId`.

---

## 6. Connected accounts: one UI concept, separate domain authorities

The UI may use the friendly concept **Connected Accounts**, but the backend should not collapse all account types into one persistence table.

### 6.1 Customer official/social account

Authority:

`Vitreum.Social.InstagramAccountBinding`

Current purpose:

- customer-owned official Instagram connection;
- first-party reads;
- official social operations;
- stable platform identity;
- tenant-scoped binding.

Current cardinality:

`0..1 per tenant`.

### 6.2 Internal Scout account

Authority should be a dedicated internal asset registry, not `InstagramAccountBinding`.

Purpose:

- public research acquisition for Growth Coach;
- internal Vitreum identity;
- dedicated durable browser profile;
- route/session health;
- research evidence acquisition.

Current Scout behavior is read-only.

### 6.3 Why these must stay separate

A Scout is not:

- a customer's official connected account;
- proof of a customer resource grant;
- a Zernio customer binding;
- a customer DM account by default;
- a generic write identity.

Keeping the domain objects separate lets Vitreum safely add:

- multiple Scouts now;
- multi-account customers later;
- different authorization rules;
- different browser/session lifecycle;
- different replacement/retirement behavior;
- different failure policies.

The Owner Console can unify them visually through a **read projection**, not by unifying persistence authority.

---

## 7. Proposed Scout pool

### 7.1 Why multiple Scouts are feasible now

The existing `ChromeController` supports:

- arbitrary validated profile IDs;
- separate durable user-data directories;
- optional portable profile artifacts;
- profile switching;
- checkpoint on controlled stop;
- one active browser runtime slot.

Therefore many Scout profiles can be stored even though only one can be active at a time.

### 7.2 Proposed Scout registry

A minimal internal record:

```text
InternalScoutAccount
  ScoutId
  Label
  State
  Priority
  BrowserProfileId
  ExpectedPlatformUserId?
  ExpectedUsername?
  LastVerifiedPlatformUserId?
  LastVerifiedUsername?
  LastIdentityVerifiedAt?
  LastAuthenticatedAt?
  LastCheckpointAt?
  LastEvidenceRefreshAt?
  LastSuccessfulResearchRunAt?
  LastErrorCode?
  LastChallengeAt?
  LastRestrictionAt?
  CreatedAt
  RetiredAt?
```

Do not store:

- Instagram password;
- cookies;
- raw browser storage;
- proxy credentials;
- OTP/recovery codes.

Those remain in the appropriate secret/browser profile boundaries.

### 7.3 Scout states

Proposed operational state vocabulary:

```text
ACTIVE
STANDBY
PAUSED
REAUTH_REQUIRED
CHALLENGE_REQUIRED
DEGRADED
RESTRICTED
RETIRED
```

Only one Scout is selected `ACTIVE` for normal research scheduling in Phase 1.

### 7.4 Fallback safety rule

The business requirement is legitimate: one failed Scout should not unnecessarily halt all research.

However fallback must not become evasion.

Do not automatically rotate Scout identities to bypass:

- challenge;
- restriction;
- account lock;
- platform safety signal;
- ban;
- suspicious-login protection.

A safe initial policy is:

- infrastructure failure -> mark run failed/degraded and show owner;
- re-auth/challenge/restriction -> stop and require owner review;
- owner may explicitly promote a healthy standby;
- automated failover can be reconsidered later for clearly non-account-safety failures after a separate policy decision.

### 7.5 Scout writes

Current Scout contract is read-only.

Future ideas such as:

- Scout DM;
- Scout comment;
- Scout follow;
- Scout social interaction;

are **not current capabilities** and must not be pre-modeled as enabled controls.

If later approved, they require a separate authorization/action taxonomy and safety decision.

---

## 8. Owner Console information architecture

The Console should be useful for decisions, not a wall of metrics.

Recommended navigation:

1. **Overview**
2. **Users**
3. **Customer / Account 360**
4. **Connected Accounts**
5. **Activities / Runs**
6. **AI Usage**
7. **Scout Pool**
8. **Attention / Incidents**
9. **System / Audit**

The same `/dashboard` application can expose these owner-only sections when `PLATFORM_OWNER` is present.

Customers keep a simpler dashboard.

---

## 9. Overview — what should be visible first

The first screen should answer:

> Is Vitreum healthy, is anything blocked, what is costing money, and where do I need to act?

Recommended top strip:

- environment: Development / Production;
- deployed release/SHA when available;
- overall system health;
- current browser-slot owner;
- central AI runtime health;
- Social provider health.

Recommended decision cards:

- **Needs attention**
  - current incident count;
  - highest severity;
- **Customers**
  - total known users;
  - Instagram connected;
  - reconnect required;
- **AI**
  - cost today;
  - cost this month;
  - pending reconciliation;
- **Scout**
  - active Scout;
  - healthy standby count;
  - challenge/re-auth/restricted state;
- **Operations**
  - successful vs failed last 24h;
  - unknown outcomes;
- **Admin/Coach**
  - unresolved escalations / blocked actions when those domains are live.

Below cards:

- top attention queue;
- recent meaningful operations;
- recent high-cost AI flows;
- recent connection/session incidents.

Avoid vanity statistics that do not lead to a decision.

---

## 10. Users page

Recommended table columns:

- display name;
- email;
- user type badge: Owner / Customer;
- internal user ID (short display, copyable);
- tenant ID (short display, copyable);
- Instagram status;
- last activity when authoritative;
- open attention count;
- current/last Coach status when available;
- unresolved Admin items when available;
- AI cost this month when available.

Useful filters:

- owner/customer;
- connected/not connected/reconnect;
- needs attention;
- high AI spend;
- active/inactive once activity semantics are defined.

### Current data caveat

The current Identity entity does not expose a domain-level signup timestamp or last-login timestamp in the inspected model.

Do not fake these values.

If Owner Console needs them, add explicit lifecycle metadata/event projection:

- `FirstSeenAt`;
- `LastAuthenticatedAt`;
- `LastActivityAt`.

Historical values may be unknown/null if not safely backfillable.

"Active user" must have a defined time window before being shown.

---

## 11. Customer / Account 360

This should be the most useful drill-down screen.

### Header

- user display identity;
- Owner/Customer badge;
- tenant;
- current attention state;
- total AI cost current month;
- last meaningful activity.

### Identity

- Vitreum user ID;
- tenant ID;
- identity provider;
- verified email metadata;
- ProductSession summary;
- first/last auth timestamps once implemented.

### Connected accounts

For customer:

- canonical Instagram account;
- stable platform ID;
- connection health;
- reconnect status;
- Advanced authentication/profile state when available.

For owner:

- internal Scout pool summary;
- active Scout;
- own normal Social account if one exists separately in future.

### Coach

When product runtime exists:

- current plan/diagnosis;
- last canonical action;
- currently running/blocked action;
- recent A/B/C/D action history;
- evidence/reference drilldown;
- failures/NO_ACTION;
- result/learning state.

### Admin

When modern Admin runtime exists:

- conversations;
- automatic replies;
- escalations;
- unresolved owner attention;
- failed sends;
- business-truth approval dependencies.

### Content / Publish

When available:

- generated assets;
- scheduled/published items;
- failed runs;
- linked Coach recommendation;
- linked outcomes.

### AI

- monthly cost;
- calls;
- model/route distribution;
- highest-cost flow;
- pending reconciliation;
- transcription/embedding usage.

### Timeline

One merged operation timeline ordered by time, backed by domain-authoritative records.

---

## 12. AI Usage — real measurements only

The Owner Console must not treat AI usage as a provider dashboard mirror and must not show a fake model catalog.

The owner needs to understand:

- which logical AI capability/route was used;
- which physical provider/account/model actually handled the invocation;
- which Vitreum user/tenant/flow/resource caused it;
- what was actually measured;
- which unit was measured;
- what price profile was effective at that moment;
- computed Vitreum accounting cost;
- provider-reconciled cost when available;
- latency/failure/reconciliation state.

### 12.1 What can be shown before P1-03 exists

Today Vitreum has real Development proof that Workers AI requests can run and return usage on bounded text inference. Those receipts are evidence, not a continuous product usage ledger.

Therefore the first Owner Console implementation may truthfully show only a compact capability state such as:

```text
AI runtime evidence: AVAILABLE_IN_DEVELOPMENT
Current exercised provider: Cloudflare Workers AI
Continuous per-user usage ledger: NOT_AVAILABLE_YET
Reason: P1-03 pending
```

It must **not** synthesize lifetime/monthly token totals from proof fixtures or infer customer cost from a handful of smoke runs.

When P1-03 is implemented, the same surface can expand using authoritative ledger queries without changing the ownership model.

### 12.2 Summary after authoritative metering exists

Show:

- total accounting cost today/month;
- provider-reconciled cost when separately available;
- total invocations;
- text-generation input/output/cached/reasoning tokens;
- embedding input tokens;
- ASR audio duration;
- TTS input characters;
- other measured modality units only when actually used;
- pending reconciliation count;
- budget used;
- model/route error rate.

Do not collapse all modalities into a misleading `total tokens` number.

### 12.3 Model / route / connector table

Columns should be driven by actual ledger data:

- logical route/profile;
- provider;
- connector/account reference;
- actual model/version;
- calls;
- measured usage quantities by unit;
- measurement source;
- accounting cost;
- reconciled provider cost when available;
- active price-profile version;
- p50/p95 latency;
- error rate;
- pending reconciliation;
- last used.

The UI must distinguish logical route from physical provider/model/account so changing API vendors does not break history.

### 12.4 By user and resource

The stable aggregation path is:

```text
Vitreum user
  -> tenant
      -> flow
          -> resource/customer/Scout
              -> route/model
                  -> measured quantities / cost
```

For Scout attribution, invocation context may carry a resource correlation such as:

```text
resourceType = INTERNAL_SCOUT
resourceId = scout-...
```

The required P1-03 user/tenant attribution remains unchanged. This gives per-Scout accounting without a second usage ledger.

### 12.5 Invocation detail

Only real invocation records are drillable. Show:

- invocation ID;
- user;
- tenant;
- flow;
- linked operation run/resource;
- logical route;
- provider/connector/model;
- prompt/schema/model versions;
- normalized measured quantities;
- raw provider usage summary;
- measurement source;
- latency;
- price-profile snapshot/version;
- computed accounting cost;
- provider-reconciled cost if known;
- reconciliation state;
- provider request/response IDs when safe.

Do not display raw secrets or unredacted private prompt payloads by default.

### 12.6 Pricing UI

The owner should be able to register/edit a price profile for a connector/model/usage kind without changing code.

A practical UI can ask:

```text
Connector/account: [ ... ]
Model or usage kind: [ ... ]
Unit: [ input token / output token / total token / audio second / character / ... ]
Basis quantity: [ 1,000,000 ]
Price: [ 6.00 ]
Currency: [ USD ]
Effective from: [ ... ]
Source: [ Owner defined / Provider list / Contract ]
```

When a new API/provider is purchased, create a new effective price-profile version. Do not rewrite the old one.

If a reseller contract uses one blended rate, Vitreum can store that exact blended rule. If input/output rates differ, store separate rate lines. The UI should not force one universal price-per-million-tokens assumption.

---

## 13. Activity and complete traceability

The owner request is stronger than a flat audit list.

The useful unit is:

```text
Operation Run
  -> Step 1
  -> Step 2
  -> Step 3
  -> ...
```

Each step must show whether it:

- ran;
- succeeded;
- was skipped;
- was blocked;
- failed;
- produced an unknown outcome.

### 13.1 Proposed durable run projection

```text
OwnerOperationRun
  RunId
  TenantId
  VitreumUserId
  ResourceType?
  ResourceId?
  Domain
  ActionCode
  ActionDefinitionVersion
  Status
  StartedAt
  CompletedAt?
  ParentRunId?
  TriggerRef?
  CorrelationId?
  TraceId?
  Summary
  ErrorCode?
  ErrorClass?
  SafeErrorMessage?
  SourceRefs[]
```

### 13.2 Proposed step projection

```text
OwnerOperationStep
  StepId
  RunId
  StepCode
  StepDefinitionVersion
  Sequence
  OwnerDomain
  Status
  StartedAt?
  CompletedAt?
  Attempt
  ProviderRequestId?
  AiInvocationId?
  EvidenceRefs[]
  SafeInputSummary?
  SafeOutputSummary?
  ErrorCode?
  SafeErrorMessage?
  Retryability?
  NextAction?
```

These are operational/audit projections, not replacements for domain state.

### 13.3 Stable generic statuses

A small cross-domain vocabulary is useful:

```text
QUEUED
RUNNING
SUCCEEDED
PARTIAL
SKIPPED
BLOCKED
FAILED
CANCELLED
UNKNOWN_OUTCOME
```

Domain-specific details belong in error/blocker codes, for example:

- `INSUFFICIENT_EVIDENCE`;
- `REAUTH_REQUIRED`;
- `CHALLENGE_REQUIRED`;
- `ROUTE_MISMATCH`;
- `AI_EVIDENCE_REF_INVALID`;
- `AI_USAGE_PENDING_RECONCILIATION`;
- `PROVIDER_UNAVAILABLE`;
- `PROFILE_RESTORE_FAILED`.

### 13.4 Why not freeze every Coach substep now

The canonical 65 Coach actions are already stable:

- A01-A20 Intelligence;
- B01-B19 Prescription;
- C01-C14 execution/downstream;
- D01-D12 measurement/learning.

R9B also defines end-to-end requirements and failure/NO_ACTION semantics.

But the final runtime implementation of most actions is still dependency-blocked.

Therefore:

- freeze **action IDs** now;
- freeze the generic **run/step envelope** now;
- let each owning implementation define versioned `StepCode` values when it becomes real;
- do not invent fake internal steps merely to populate the Owner Console.

This gives full future traceability without locking an imaginary runtime architecture.

---

## 14. How a Coach action should look in the Owner Console

Example conceptual display:

```text
A10 — Diagnose current growth/content/community bottleneck
Customer: ...
Status: FAILED
Started: 10:42:10
Duration: 3.4s
Cost: $0.00

Steps
  1. Load Business Truth                    SUCCEEDED
  2. Load first-party evidence              SUCCEEDED
  3. Load public evidence                   BLOCKED
     error: SCOUT_REAUTH_REQUIRED
  4. Check evidence sufficiency              SKIPPED
  5. AI synthesis                            SKIPPED
  6. Validate typed result                   SKIPPED

Next action:
  Reauthenticate active Scout.
```

Another run:

```text
A20 — Explain rationale/evidence/uncertainty
Status: SUCCEEDED
AI: Luna / actual provider model
Input tokens: ...
Output tokens: ...
Cost: ...
Evidence refs: ...
Trace ID: ...
```

The user sees product meaning first; technical diagnostics remain drill-down.

---

## 15. Attention / Incidents

The Owner Console should have an operational inbox, not require constant manual scanning.

Proposed incident shape:

```text
OwnerIncident
  IncidentId
  Severity
  State
  Domain
  TenantId?
  UserId?
  ResourceType?
  ResourceId?
  RunId?
  StepId?
  ErrorCode
  Title
  SafeSummary
  FirstSeenAt
  LastSeenAt
  OccurrenceCount
  OwnerActionRequired
  SuggestedNextAction?
  ResolvedAt?
```

Useful incident examples:

- Instagram reconnect required;
- Advanced re-auth required;
- Instagram challenge;
- Scout restricted;
- durable profile checkpoint failed;
- provider outage;
- AI budget threshold reached;
- AI usage pending reconciliation;
- Admin escalation;
- Coach insufficient evidence;
- Content publish failure;
- unknown external write outcome.

Prioritize by owner decision need, not by log volume.

---

## 16. Scout Pool page

Recommended row/card:

- label;
- username snapshot;
- stable platform identity status;
- state;
- priority;
- active/standby badge;
- login/session health;
- browser profile health;
- durability/checkpoint state;
- route/Xray health;
- last identity verification;
- last evidence refresh;
- last successful research run;
- last challenge/restriction;
- AI cost current month;
- current browser-slot occupancy;
- open incidents.

Owner-only controls, enabled only when supported:

- Open login/recovery;
- Verify identity;
- Verify route;
- Promote to active;
- Demote/pause;
- Retire;
- Create/check checkpoint;
- View activity;
- View AI usage;
- View incidents.

Controls blocked by unfinished dependencies should render disabled with an explicit blocker, not disappear mysteriously.

---

## 17. System / Audit page

This page is for platform health, not customer growth metrics.

Useful information:

- environment;
- deployed release SHA/artifact identity;
- backend health;
- frontend release;
- Social provider health;
- AI runtime health;
- browser runtime slot;
- active browser profile;
- durable profile subsystem health;
- pending AI reconciliation;
- current background queues;
- recent deployment/system incidents;
- owner security-sensitive actions;
- owner grant changes.

Because all `7x0.ir` Vitreum domains are Development/Test infrastructure, environment must be prominent to prevent Development from being mistaken for Production.

---

## 18. Security and privacy requirements

PlatformOwner access is powerful and must not mean "show every secret".

Never expose in Owner Console:

- passwords;
- OTPs;
- recovery codes;
- cookies;
- browser local-storage payloads;
- raw access tokens;
- API keys;
- encryption keys;
- proxy credentials;
- raw credential bundle values.

Prefer safe summaries in activity rows.

Raw customer message/prompt content should be shown only in a domain-specific authorized detail view when necessary, with data-retention/privacy policy applied.

Every owner write/control action should be auditable.

Cross-tenant reads must be server-authorized by platform capability; frontend hiding is not authorization.

---

## 19. What is genuinely implementable now

### 19.1 Ready soon — implement after Google-auth source is frozen/integrated

These are useful and should not create major rework:

1. **PlatformOwner authorization model**
   - same Google-backed Vitreum user;
   - stable-sub/user-based grant;
   - server-side permission checks.

2. **Richer current-user/session projection**
   - user/tenant/display metadata;
   - capabilities.

3. **Owner-aware frontend shell**
   - same app;
   - same login;
   - additional owner navigation;
   - capability-gated routes.

4. **Users read API**
   - Identity user;
   - ExternalIdentity display metadata;
   - tenant;
   - current Social connection state.

5. **Customer 360 — real initial view**
   - render current Identity/Social data that exists now;
   - for unavailable domains, show only a compact truthful capability state; do not build empty detailed sections.

6. **Connected Accounts owner read projection**
   - customer official Social account(s) from Social authority;
   - internal Scouts from separate registry.

7. **Internal Scout registry / pool metadata**
   - multiple stored Scout records;
   - one selected active Scout;
   - priority/state/browser profile ID;
   - health/last-verification metadata.

8. **Owner operation run/step contract**
   - stable generic envelope;
   - no fake Coach/Admin events;
   - adapters added as each domain becomes real.

9. **Attention/incident contract and UI shell**
   - start with real Identity/Social/Browser incidents;
   - extend later.

10. **System health page**
    - current health endpoint;
    - environment;
    - known service/provider/browser status where authoritative.

### 19.2 Real-data-only UI rule for incomplete domains

Do **not** build placeholder dashboards, fake tables, speculative cards or imaginary workflow steps for domains whose authoritative runtime/data contract does not exist yet.

For an incomplete domain, the first Owner Console may show only a compact truthful capability state inside the relevant customer/system view, for example:

```text
Coach: DATA_NOT_AVAILABLE_YET
Reason: product runtime not implemented

AI usage: METERING_NOT_AVAILABLE_YET
Reason: P1-03 pending
```

This status is not a placeholder feature. It is an explicit statement that Vitreum does not yet possess enough authoritative data to render that feature.

Rules:

- build a detailed UI only when the owning domain has real current data and a stable enough read contract;
- do not invent rows, totals, action steps, model usage or historical events;
- do not create temporary Owner-only databases to make a page look complete;
- do not predefine Coach substeps that are not present in the implemented Coach runtime;
- canonical Coach action IDs may be referenced where already frozen, but execution detail comes only from real run/step records;
- when a domain becomes real, add its UI from its authoritative read model without rewriting the shared owner identity/account/operation foundations.

For Phase 1, Identity/Social/Scout/System data can produce real detailed views. AI/Admin/Coach/Content/Measure detail appears only as each authoritative runtime lands.

### 19.3 Do not implement yet

Avoid these now:

- new private AI usage ledger;
- Owner Console reading directly from PoC Admin SQLite;
- Owner Console reading directly from dry-run Community scheduler as production truth;
- customer multi-Instagram migration;
- automatic Scout account rotation on challenge/restriction;
- Scout DMs/likes/comments/follows;
- claiming cross-host Scout durability before P1-02.13;
- production login/recovery controls before P1-02.11 acceptance;
- hard-coding Cloudflare Workers AI development models as production AI registry;
- inventing Coach internal substeps before their owning runtime exists.

---

## 20. Dependency-aware implementation sequence

### Phase OC-0 — design freeze

This document + owner decisions.

No runtime mutation.

### Phase OC-1 — identity and owner shell

Start only after Google-auth source overlap is clear/frozen.

Implement:

- PlatformOwner grant;
- richer current-user projection;
- owner authorization policy;
- owner-aware ProductShell/navigation;
- Users page;
- Customer 360 real Identity/Social view.

This immediately gives a real useful panel.

### Phase OC-2 — Scout registry and supported operations

Can be implemented independently of customer multi-account semantics.

Implement:

- InternalScoutAccount registry;
- multiple Scout records;
- active/standby selection;
- safe state transitions;
- browser profile references;
- read health;
- disabled/blocker-aware login/recovery controls until Advanced fix acceptance.

Do not silently fail over around platform safety signals.

### Phase OC-3 — business operation observability

Implement shared read-model envelope:

- OwnerOperationRun;
- OwnerOperationStep;
- OwnerIncident.

Wire modern Identity/Social/Browser events first.

Do not import temporary PoC history as if it were canonical.

### Phase OC-4 — AI usage integration

After P1-03:

- consume AiUsageLedger queries;
- user/tenant/model/flow/cost dashboard;
- Scout resource correlation;
- budgets/reconciliation.

No duplicate metering.

### Phase OC-5 — domain integrations

As modern domains land:

- Admin;
- Growth Coach;
- Content Studio;
- Measure/Attribution.

Each domain publishes/derives operation metadata into the same Owner projection contract.

### Phase OC-6 — future product decisions

Separately decide:

- customer multi-account semantics;
- operator/support roles;
- Scout write capabilities;
- automated Scout failover;
- owner impersonation/view-as-customer if ever required;
- billing/subscription controls.

---

## 21. Parallel-work recommendation

Do not start one giant Owner Console task.

Once current overlapping Google-auth work is safe, split implementation by source ownership:

### Workstream A — Identity / PlatformOwner

Owns:

- platform grant;
- authorization;
- current-user capability projection.

### Workstream B — Owner UI + Identity/Social read models

Owns:

- Owner Console shell;
- Users;
- Customer 360;
- current Social connection summaries.

Depends on A's contract.

### Workstream C — Scout Registry

Owns:

- internal Scout metadata/pool;
- state/priority/selection;
- integration contract to Vitreum Browser.

Must coordinate with P1-02.11/P1-02.13 for login/durability controls.

### Workstream D — Operations Observability

Owns:

- Run/Step/Incident projection contracts;
- Identity/Social/Browser adapters;
- no Coach/Admin fake adapters.

### Later integrations

P1-03, P1-04, P1-05, P1-06, P1-07 consume the common projection when they become real.

Encode dependencies in Shrimp; do not rely on informal branch coordination.

---

## 22. Data/API proposal — owner read surface

The exact API names remain implementation decisions, but a coherent shape is:

```text
GET /api/me

GET /api/owner/overview

GET /api/owner/users
GET /api/owner/users/{userId}

GET /api/owner/accounts
GET /api/owner/users/{userId}/accounts

GET /api/owner/scouts
GET /api/owner/scouts/{scoutId}
POST /api/owner/scouts/{scoutId}/promote
POST /api/owner/scouts/{scoutId}/pause
POST /api/owner/scouts/{scoutId}/retire

GET /api/owner/operations
GET /api/owner/operations/{runId}

GET /api/owner/incidents

GET /api/owner/ai/summary
GET /api/owner/ai/usage
GET /api/owner/ai/invocations/{invocationId}

GET /api/owner/system
```

Only implement endpoints whose backing authority exists.

For unavailable domains return an explicit capability state at the aggregate level rather than fake zero totals.

Example:

```json
{
  "coach": {
    "availability": "DATA_NOT_AVAILABLE_YET",
    "reason": "authoritative product runtime is not implemented"
  },
  "aiUsage": {
    "availability": "METERING_NOT_AVAILABLE_YET",
    "reason": "P1-03 shared usage meter is pending"
  }
}
```

A zero means measured zero. "Unavailable" means not measured/implemented. Keep those semantics distinct.

---

## 23. Connected-account read projection

A UI-oriented union can safely unify display without merging persistence:

```text
OwnerConnectedAccountView
  AccountRef
  AccountKind
    CUSTOMER_INSTAGRAM
    INTERNAL_SCOUT
  OwnerUserId?
  TenantId?
  Username?
  PlatformUserId?
  ConnectionState
  SessionState?
  BrowserProfileState?
  ActiveRole?
  LastVerifiedAt?
  OpenIncidentCount
```

This is a read projection only.

The source authority remains:

- customer Instagram -> Social;
- Scout -> internal Scout registry + Browser runtime/profile state.

---

## 24. Owner Console success criteria

A first useful Owner Console is successful when the owner can:

1. log in through the existing Google flow;
2. be recognized as PlatformOwner without a second account;
3. see their own normal Vitreum user/tenant record;
4. see all Vitreum users;
5. open a customer and inspect real Identity/Social state;
6. distinguish disconnected, connected and reconnect-required customers;
7. see the Scout pool and which Scout is active/standby/problematic;
8. see explicit blockers instead of fake "healthy" states;
9. inspect real operation runs and failed steps for the domains currently integrated;
10. see environment/system health;
11. later receive AI usage automatically from the shared P1-03 ledger without schema replacement;
12. later receive Coach/Admin/Content/Measure activity without redesigning the Console.

---

## 25. Non-goals for the first implementation

The first Owner Console is not:

- a generic BI dashboard;
- a replacement for domain databases;
- a raw OpenTelemetry viewer;
- a customer impersonation tool;
- a secret-management UI;
- a second AI runtime;
- a second Instagram account authority;
- a way to bypass Instagram challenges;
- a mechanism for automatic Scout ban/restriction rotation;
- a completed Coach/Admin implementation.

---

## 26. Current readiness matrix

| Capability | Current source reality | Owner Console treatment |
|---|---|---|
| Google login | Implemented/live accepted; provider branding task still open | Reuse |
| Same user as owner | Identity supports same stable user; role missing | Implement after auth work is frozen |
| Platform owner authorization | Missing | Implement |
| Current-user identity/capabilities API | Boolean only | Implement |
| Owner UI shell | Current dashboard is simple/modular | Implement incrementally |
| User list | Identity data exists; no owner query API | Implement read API |
| Customer Instagram state | Modern Social exists | Implement |
| Multiple customer Instagram accounts | Current DB says one per tenant | Wait for separate product decision |
| Multiple Scout profiles | Browser substrate supports many stored profiles | Implement Scout registry |
| Multiple simultaneous Scout browsers | Controller is one-slot | Do not imply |
| Scout login/recovery | Browser path exists but P1-02.11 fix pending | Show real state/blocker; enable controls only after authority accepts them |
| Scout cross-host durability | P1-02.13 pending | Show truthful blocker |
| AI per-user/model cost | Current Workers AI proof has bounded usage receipts; continuous P1-03 ledger pending | Show truthful metering status now; detailed usage only from central ledger |
| Admin production activity | Modern backend not integrated | Wait; no PoC coupling |
| Coach production activity | 65-action contract frozen; runtime incomplete | Reference canonical action IDs only; no fake history/substeps until real runtime records exist |
| Coach step detail | Runtime steps not final | Generic run/step schema only |
| Technical trace IDs | Correlation/OTel exists | Link as diagnostics |
| Durable business operation timeline | Missing unified projection | Implement generic read model |
| Incident/attention queue | Domain signals exist, no unified queue | Implement projection incrementally |
| Scout writes | Not approved/current | Do not implement |

---

## 27. Important source-backed constraints

1. Google identity authority is stable provider subject, not email.
2. Vitreum remains authority for User, Tenant, ProductSession and permissions.
3. Current Social schema is one Instagram binding per tenant.
4. Dedicated Vitreum Browser is separate from Developer Browser.
5. Vitreum Browser currently has one runtime slot but many durable profile IDs.
6. Scout is currently a read-only research identity.
7. P1-03 must own central AI usage/metering.
8. Coach canonical actions are frozen, but operational implementation is not complete.
9. PoC Admin/Community APIs are not the modern product owner API.
10. OpenTelemetry is supplemental diagnostics, not business-operation authority.
11. P1-02.11/P1-02.13 must finish before claiming login/recovery/disaster-recovery controls are reliable.
12. Development `7x0.ir` endpoints must never be represented as permanent Production identity.

---

## 28. Owner decisions still open

Before implementation, only a small number of product decisions remain:

### Decision 1 — Owner role name

Recommendation: `PLATFORM_OWNER`.

### Decision 2 — Owner bootstrap mechanism

Recommendation: stable Google subject -> Vitreum user -> persisted PlatformAccessGrant; no email-only authorization.

### Decision 3 — Scout promotion

Recommendation: one explicit ACTIVE Scout, N STANDBY Scouts; owner-controlled promotion initially.

### Decision 4 — Auto-failover

Recommendation: defer. Never auto-switch to evade challenge/restriction. Revisit only for narrowly classified infrastructure failures.

### Decision 5 — Customer multi-account

Recommendation: defer. Do not change current one-account Social model just to implement Owner Scouts.

### Decision 6 — Owner operation retention

Need later retention/privacy policy for detailed step history and customer content.

### Decision 7 — Future operator roles

Not needed for first owner-only implementation; keep grant model extensible.

---

## 29. Recommended next implementation handoff

After owner accepts this design and current Google-auth source overlap is clear, create dedicated Shrimp tasks/branches rather than implementing on the Growth Coach branch.

The first implementation prompt should require:

1. §23 source onboarding;
2. exact current Google auth/Identity state;
3. PlatformOwner grant on same existing Google-backed user;
4. server-side owner authorization;
5. richer current-user projection;
6. same `/dashboard` app, owner-only navigation;
7. real Users + Customer 360 from Identity/Social only;
8. no fake Coach/Admin/AI data;
9. Scout registry separated from customer Social binding;
10. operation Run/Step/Incident contracts;
11. explicit unavailable/dependency states;
12. hosted verification and exact-SHA delivery per repository policy.

---

## 30. Source evidence reviewed

Primary current sources reviewed for this design:

- `backend/src/Vitreum.Identity/IdentityModel.cs`
- `backend/src/Vitreum.Identity/VitreumIdentityService.cs`
- `backend/src/Vitreum.Identity/VitreumIdentityDbContext.cs`
- `backend/src/Vitreum.Identity/VitreumSessionController.cs`
- `backend/src/Vitreum.Identity/GoogleAuthController.cs`
- `backend/src/Vitreum.Identity/GoogleOidcClient.cs`
- `backend/src/Vitreum.Social/VitreumSocialDbContext.cs`
- `backend/src/Vitreum.Social/InstagramConnectionModel.cs`
- `backend/src/Vitreum.Host/VitreumHostModule.cs`
- `frontend/src/app/App.tsx`
- `frontend/src/api/session.ts`
- `frontend/src/features/dashboard/DashboardPage.tsx`
- `src/goose_video_studio/vitreum_browser/controller.py`
- `src/goose_video_studio/vitreum_browser/profile_store.py`
- `src/goose_video_studio/vitreum_admin/core.py`
- `poc/zernio_connection/app.py`
- `VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md`
- `VITREUM_GROWTH_COACH_E2E_REQUIREMENTS_2026-12-11.md`
- `VITREUM_GROWTH_COACH_SCOUT_ACQUISITION_DECISION_2026-12-13.md`

Canonical tasks reviewed:

- Google Sign-In / Sign-Up + Calendar verification kickoff
  `cabf3152-1680-433f-a524-2a5a959546f0`
- P1-03 — Shared AI, evaluation and knowledge technology foundation
  `36794669-3098-4890-83da-62da2431ca1c`
- P1-02.11 — Advanced real Instagram second-login/viewer
  `d7098941-99a8-4534-ae68-834f38a06784`
- P1-02.13 — durable profile continuity / cross-host restore
  `98a6e181-334c-4a98-9fb1-cf240021332a`

---

## 31. Final recommendation

**Yes: build the Owner Console foundation relatively early, but only the parts whose authority is stable.**

The most valuable early implementation is:

```text
same Google user
  + PlatformOwner capability
  + richer /me
  + owner-aware existing dashboard
  + Users / Customer 360 using real Identity + Social
  + separate multi-Scout registry
  + generic Run / Step / Incident observability envelope
```

This creates a useful operational foundation and forces Vitreum domains to become observable without fabricating missing product behavior.

Do **not** wait until every Coach/Admin/AI feature is complete to build the real owner foundation; also do not prebuild fake detailed pages for capabilities that have no authoritative data yet.

Also do **not** fill the shell with temporary adapters that will be deleted later.

The stable approach is:

```text
domain truth
  -> normalized owner read projections
  -> Owner Console
```

As P1-03/P1-04/P1-05/P1-06/P1-07 become real, they populate the already-defined owner projections instead of forcing a new dashboard architecture each time.


---

## 32. Review-only handoff to the dev coordinator

This document is intentionally ready for an **independent review before implementation**.

Exact published source:

```text
branch: task/p1-07-1-growth-coach
document: research/owner-console/VITREUM_OWNER_CONSOLE_IMPLEMENTATION_READINESS_2026-12-13.md
```

The model/coordinator working on `dev` should **not implement from this document yet**. It should:

1. read this exact document from the published task branch;
2. onboard independently from current `dev` source, Shrimp, tests and current authorities under §23;
3. compare this proposal with facts that may exist on `dev` but not on this branch;
4. re-check Identity/Google auth, Social cardinality, Vitreum Browser/Scout state, P1-03 AI usage authority and current Coach/Admin implementation reality;
5. specifically challenge any field/UI/action that is not backed by current authority;
6. report contradictions, stale assumptions, missing dependencies and suggested corrections;
7. make **no Owner Console implementation mutation** until the owner gives a separate explicit implementation instruction.

AI-usage evidence that should be included in that review:

- `fixtures/growth_coach/P1_WORKERS_AI_SEMANTIC_RECEIPT_2026-12-13.json` — real bounded text inference with returned input/output token usage;
- `fixtures/growth_coach/P1_WORKERS_AI_COACH_PROFILE_2026-12-13.json` — current Development model/modality cost units;
- P1-03 Shrimp `36794669-3098-4890-83da-62da2431ca1c` — canonical future shared meter/ledger authority;
- Cloudflare Workers AI API reference — current text-generation usage response includes prompt/completion/total token fields;
- Cloudflare Workers AI pricing/model pages — current modality units include tokens, audio duration and TTS characters.

The review must preserve the central rule: **Vitreum owns normalized usage/accounting semantics; provider responses and bills are evidence/reconciliation inputs, and price profiles are versioned snapshots rather than permanent provider hard-codes.**
