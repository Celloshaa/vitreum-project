# DASHBOARD FOUNDATION HANDOFF — 2026-12-13

Status: reviewed and ready for implementation in a new chat. No Dashboard implementation was performed while preparing this handoff.

## 0. Work identity

- Repository: `vitreum`
- Canonical Shrimp task: `78b91601-da3b-46a0-b21a-dca266b2e2e4`
- Task name: `Dashboard & Owner Console — central AI usage foundation`
- Branch: `task/78b91601-da3b-46a0-b21a-dca266b2e2e4-dashboard`
- Branch base at creation: `dev@17c3587e167f31129dc90358f7cd4015f247305f`
- Shrimp continuity note: this task ID was created in the preparation workspace, but a later branch-owned workspace could not resolve that record. Do not create a duplicate task merely to repair tool-store visibility; reconcile the canonical Shrimp store at implementation start and preserve this branch/task identity.
- Historical research copied unchanged for provenance:
  `research/owner-console/VITREUM_OWNER_CONSOLE_IMPLEMENTATION_READINESS_2026-12-13.md`
- Historical research source commit:
  `419f2132255062c1e10a0def063ab7f3398d983c`

The historical Owner Console document is evidence and prior research, not current implementation authority. This handoff is the reviewed execution contract for the Dashboard/Owner Console workstream.

`docs/architecture/ADR-0003-CENTRAL-AI-METERING-AND-CACHE.md` is binding for all AI usage, token measurement, provider evidence, pricing authority and AI cache behavior. Dashboard/Owner Console consumes that single shared AI authority; it must never create a private usage meter.

## 1. First action in the implementation chat

Before mutation, follow `VITREUM_PROJECT_REFERENCE.md` §23 and current `.developer/PROJECT_POLICY.md`.

Then:

1. fetch current `origin/dev`;
2. compare it with this branch base;
3. inspect any new Codex commits touching Social, Admin, Identity, Host or frontend contracts;
4. reconcile this task branch with the latest accepted contracts according to project Git policy before editing overlapping code;
5. do not overwrite or revert Codex's Social/Advanced Browser work.

Codex is concurrently changing the Social/Browser path on `dev`. The Dashboard worker owns only this task branch and must not integrate itself into `dev`.

## 2. Review verdict on the historical Owner Console proposal

### Keep

The following decisions remain correct:

- one product application and one Google login;
- owner/operator is the same authenticated Vitreum user with additional server-authorized capability;
- no separate admin login or second frontend app;
- real data only;
- current Social truth is one Instagram account binding per tenant;
- dashboard/customer state and owner state must be explicit and authorization-safe;
- owner access must never be inferred from email;
- frontend must not receive provider secrets or internal provider credentials.

### Current source has advanced beyond the historical document

The historical statements below are stale:

- "modern Admin does not exist" — false now; `Vitreum.Admin` has real customer, conversation, message, relationship, follow-up and social-activity state;
- Google sign-in is not a Dashboard blocker; Google OIDC/ProductSession is implemented and is the current product login;
- Social has materially more typed Zernio/Instagram read/write capability than the historical document assumed;
- current `dev` contains new typed Social inbound/Advanced Browser work from Codex.

### Still true and must be fixed by this task

- current session read is still essentially `authenticated: bool`;
- there is no current PlatformOwner authorization mechanism;
- DashboardPage is still a minimal Instagram connection card rather than a useful product home;
- Admin has no public Dashboard read surface;
- AI has runtime/provider configuration but no authoritative AI usage/cost ledger.

### Owner Console scope correction

The earlier preparation over-applied the no-placeholder rule. The correct rule is:

> build the stable owner/customer control-plane structure now; activate each view with real authoritative data only; never fabricate unavailable domain state.

The same application must support both the normal customer experience and the additive Platform Owner experience.

Current Owner Console scope includes, where backed by real current data/contracts:

- Overview / attention;
- Users and Customer 360;
- connected Instagram/account health;
- Admin/customer/conversation/follow-up activity;
- AI Usage from the single `Vitreum.AI` ledger defined by ADR-0003;
- real Social/Browser/Scout operational state that exists after latest-dev reconciliation;
- real operation/activity trace and failures needed to answer what happened and why;
- System/Audit information already supported by current platform authorities.

Do not create fake Coach substeps, fake Scout instances, fake incidents, fake costs or placeholder cards merely to fill navigation.

Still defer only what has no real current consumer or owner decision, including:

- billing/customer charging;
- owner price-rate UI until the owner defines actual pricing rules;
- speculative Coach internals not represented by current runtime contracts;
- any generic framework whose only purpose is hypothetical future use;
- a Dashboard database or Dashboard bounded context.

Navigation may be structured for the intended Owner Console, but a page with no real data/actions should not be shipped as an empty placeholder.

## 3. Current module ownership — do not blur it

Dashboard is a composition/read experience, not a new domain.

- `Vitreum.Identity`: authenticated user identity and PlatformOwner decision.
- `Vitreum.Social`: Instagram connection/account/provider profile, health, posts, metrics, inbox metrics and other provider reads.
- `Vitreum.Admin`: customers, conversations, messages, relationship facts, follow-ups and social activity/attention.
- frontend: composes stable read models from those domains.
- Advanced Browser remains owned by current Social/Browser work; this task must not redesign it.
- `Vitreum.AI` is the single AI usage/accounting authority. This task implements the missing shared ledger from ADR-0003; Dashboard/Owner Console only reads that authority.

No cross-domain "DashboardStore" or duplicated aggregate persistence.

## 4. PlatformOwner — same identity, persistent server capability

Platform Owner is the same Google-authenticated `VitreumUser`, not a separate login or app.

Authorization must be attached server-side to stable `VitreumUser.Id` and persist independently of email/provider-subject presentation.

Implement the smallest durable capability model that satisfies the real requirement now. A narrow grant model with a closed capability such as `PlatformOwner` is preferred over hard-coding one user UUID in deployment configuration and over importing a large generic role-management stack.

Requirements:

- stable `VitreumUser.Id` is the subject of the grant;
- capability values are a closed typed contract, not arbitrary user-provided strings;
- never authorize by email;
- never authorize directly by Google subject;
- never expose Google subject to frontend;
- every owner API rechecks server-side capability;
- ordinary ProductSession remains the only login/session mechanism;
- granting/revoking PlatformOwner is auditable and cannot be performed by a normal tenant user;
- no separate owner credential store or owner session.

Do not build a full role-management product merely for this capability. Expand roles/capabilities only when real operator roles exist.

## 5. Current-user projection

Replace the frontend's boolean-only understanding of the session with one authenticated current-user read model. Reuse current ProductSession and ExternalIdentity.

A stable response should contain only product-useful fields such as:

```text
authenticated
userId
tenantId
displayName
email
platformOwner
```

Rules:

- no Google subject;
- no cookie/session token data;
- email/display name come from existing linked external identity when available;
- no second authentication mechanism;
- preserve current sign-out/session semantics.

Exact route naming should follow current backend conventions; `/api/me` is preferred if it does not conflict with a current route.

## 6. Dashboard UX contract

The Dashboard is the logged-in home, not an Instagram settings screen.

External UX research is directional only:

- ManyChat Home currently combines connected channels, activity/contact insight and clear "start here" actions.
- Meta Business Suite Home prioritizes business overview, alerts/tasks, content and actions requiring attention.
- Meta emphasizes consolidated notifications/comments/mentions and content publishing.
- Do not copy their visual design or unsupported features.

References reviewed:
- https://help.manychat.com/en/articles/17741954-home-tab-overview
- https://cb-iq.facebook.com/business/learn/lessons/introduction-meta-business-suite
- https://business-auth.facebook.com/business/tools/meta-business-suite/tips

### 6.1 Disconnected user

The dashboard must feel intentional, not empty.

Show:

- current user's greeting/identity;
- clear Instagram disconnected state;
- one dominant Connect Instagram CTA using the existing connection flow;
- concise explanation of what connection enables, but only for user-facing capabilities that actually exist in current Vitreum;
- existing account/session controls.

Do not show:

- zero-value performance cards;
- fake recent activity;
- empty charts;
- fake follower/contact numbers;
- placeholder Coach/AI/Scout cards.

Unavailable data is not zero.

Disconnected dashboard must not call provider metrics/content endpoints.

### 6.2 Connected user

Information order:

1. account identity and connection health;
2. anything needing attention;
3. useful performance summary;
4. recent real activity/content;
5. current valid quick actions.

#### Account identity

The current Zernio account contract can provide:

- username;
- display name;
- profile picture when present;
- profile URL when present;
- account/platform status.

Use the real value when present. If profile picture is absent, use a deterministic UI fallback such as a monogram; do not manufacture an avatar.

#### Attention

Use deterministic current authorities only, for example:

- reconnect/connection problems;
- account health problems represented by current Social state/read contract;
- human-owned conversations;
- due/pending follow-ups;
- recent Admin social activity that has a real attention meaning.

Do not invent generic incidents.

#### Performance

Before implementing metric cards, use the owner-authorized connected Development Vitreum test account to inspect:

- `MetricCatalog`;
- representative `AccountMetrics`;
- representative `InboxMetrics`;
- `Insights` only if it supplies a clearly useful stable card.

Record the observed metric keys in implementation evidence and whitelist a small reviewed set.

Do not:

- expose the provider `Dictionary<string, decimal?> Metrics` directly to frontend;
- dynamically render arbitrary provider keys;
- guess metric names;
- display missing data as zero.

The default UX should use a clear period such as 7 or 30 days and expose its freshness/as-of time.

#### Recent activity/content

Use real sources only:

- Admin social activity and existing customer/conversation/follow-up state;
- a small page of current account posts/content where it improves the home experience.

Keep lists short on Home. Deeper browsing belongs to dedicated pages if/when they exist.

#### Quick actions

Render only actions/routes that actually exist at implementation time.

Examples may include current Instagram account/settings flow, reconnect, existing Advanced Interaction route, or existing publish/inbox route if that route is genuinely present.

No disabled "coming soon" feature grid.

## 7. Provider call budget

"Real data" does not mean a burst of provider calls on every render.

Current `SocialRequestBudget` is the budget authority.

Design one provider-neutral Social overview response instead of exposing many raw provider calls to the client.

Initial page-load target:

- one account identity/health read;
- only the reviewed metrics/inbox reads needed by visible cards;
- one small recent-content read if visible.

Keep the normal connected overview intentionally small; approximately four provider reads or fewer is the design ceiling unless current provider evidence proves a different minimum is required.

Rules:

- all calls use existing Social budget/rate-limit handling;
- no client-side direct Zernio API;
- no generic proxy endpoint;
- no polling loop for Dashboard;
- use React Query's ordinary freshness/refetch behavior rather than frequent interval refetch;
- no new Redis/cache/store merely for Dashboard;
- if latency becomes material, measure before adding cache infrastructure.

## 8. Domain-owned read APIs

### Social

Add a provider-neutral customer overview read model owned by `Vitreum.Social`.

It should expose only the stable fields consumed by Dashboard, for example:

- connection state;
- account identity/display fields;
- health/status;
- reviewed metrics with explicit period/freshness;
- small recent content summary;
- explicit unavailable/partial states.

Do not expose:

- generated Zernio DTOs;
- `JsonElement`;
- arbitrary metrics dictionaries;
- provider secrets;
- internal account/profile credentials.

### Admin

Add a small read-only Dashboard summary from existing Admin entities.

Potential currently-supported facts include:

- customer count;
- active/current conversation counts if query semantics are defined from existing state;
- human-owned conversation count;
- due follow-up count;
- recent Admin social activity.

Only expose fields with a precise current query definition and a UI consumer.

### AI Usage — first-class Owner Console surface

Implement the shared metering authority in `Vitreum.AI` according to ADR-0003 as part of this workstream, because the Dashboard/Owner Console has a real current consumer for it and RAG/Admin already use the shared AI path.

Requirements:

- one `AiUsageLedger` in `Vitreum.AI`;
- one central meter around shared chat/embedding/transcription abstractions;
- VST-v1 internal token counts for text/embeddings;
- exact physical units for audio and future non-text modalities;
- explicit user/tenant/system/flow attribution;
- Cloudflare as provider adapter #1;
- provider-reported usage stored on the same ledger row when available;
- no provider usage requirement for internal accounting;
- no cost values until a real owner-defined rate profile exists;
- cache hit/provider-cache evidence stored in the same ledger;
- normal user reads only own/tenant-authorized usage;
- Platform Owner can aggregate by user, tenant, flow, logical model and provider.

The Owner Console must label Vitreum-measured values and provider-reported values separately rather than forcing one to equal the other.

### Operations / attention trace

Do not invent fake run/substep/incident data. However, real operations and failures already have current consumers: Social ingress, AI invocation, Admin activity and Browser/session work.

The owner experience must expose the real trace/status already available from those authorities and may add the smallest shared correlation/read projection required to answer "what happened, for whom, where did it fail?". Do not build a speculative workflow engine or duplicate domain state merely to populate this view.

## 9. Owner experience — same app, additive only

A Platform Owner sees the normal customer dashboard plus the owner control-plane navigation in the same application.

The Owner Console should be structurally complete enough for the real current operator use cases, while each screen is populated only from real authorities.

Initial real surfaces include:

- Overview / attention;
- Users / Customer 360;
- Instagram account/connection health;
- Admin/customer activity and follow-ups;
- AI Usage from ADR-0003;
- real Browser/Scout operational status supported by the reconciled latest source;
- real operation/failure trace;
- System/Audit information supported by current platform data.

Use local authoritative database facts for cross-tenant summaries wherever possible, such as total users, tenants, connected accounts, Admin attention and AI ledger aggregates.

Do not run one live Zernio or AI-provider call per tenant merely to render owner Home. Provider reads belong to targeted drill-down or bounded current-account summaries.

Each domain owns its owner-safe read endpoint. Do not create a cross-domain owner database just to render cards.

All owner endpoints:

- require authenticated ProductSession;
- re-check PlatformOwner server-side;
- fail closed for normal users;
- apply explicit tenant-filter bypass only inside the owner-authorized query;
- return no provider credentials/secrets.

## 10. Existing frontend to reuse

Refactor in place:

- `frontend/src/features/dashboard/DashboardPage.tsx`
- `frontend/src/shared/ProductShell.tsx`
- `frontend/src/api/queries.ts`
- existing Instagram connection/status flows.

Do not add a second Dashboard implementation.

UI quality requirements:

- mobile-first/responsive;
- good loading skeletons, not layout jumps;
- explicit partial/unavailable/error states;
- accessible controls and readable hierarchy;
- concise cards; avoid a wall of widgets;
- account identity remains visually obvious;
- attention state should be more prominent than vanity metrics;
- navigation should remain simple;
- owner additions must not clutter ordinary customer UX.

At implementation acceptance, inspect real rendered desktop and mobile screenshots, not only unit tests.

## 11. Four implementation batches on this one task branch

### Batch A — Identity/current user / PlatformOwner

- minimal durable typed PlatformOwner capability tied to `VitreumUser.Id`;
- server authorization helper;
- richer current-user projection;
- frontend session/current-user query;
- owner navigation gating;
- focused Identity/API tests.

### Batch B — central AI metering and cache

Implement ADR-0003 in `Vitreum.AI` before building AI Usage UI:

- central `AiUsageLedger` lifecycle;
- explicit attribution context;
- VST-v1 via pinned Microsoft tokenizer;
- Cloudflare provider-usage adapter;
- embedding and transcription metering;
- opt-in exact chat cache + exact embedding cache using the MEAI cache abstractions and one Postgres-backed `IDistributedCache` if hosted verification confirms compatibility;
- provider prefix-cache evidence where Cloudflare reports it;
- usage read APIs for tenant/user and PlatformOwner aggregates;
- focused metering/cache tests.

Do not add Redis, 9Router, OmniRouter, LiteLLM or another AI gateway for this batch.

### Batch C — real domain read models / owner observability

- Social provider-neutral Dashboard overview;
- Development evidence for selected metric keys;
- request-budget/freshness behavior;
- Admin local attention/activity summary;
- Users/Customer 360 owner-safe reads;
- real Browser/Scout/system/audit reads supported by latest reconciled source;
- smallest evidence-backed operation/failure read projection needed by Owner Console;
- focused backend/API tests.

Do not touch Advanced Browser implementation internals.

### Batch D — Dashboard / Owner Console UX

- refactor existing DashboardPage;
- disconnected state;
- connected account/attention/performance/activity state;
- normal-user own AI Usage view where product policy exposes it;
- Platform Owner Overview, Users/Customer 360, AI Usage, Attention/Operations and real System/Audit/Scout surfaces supported by actual data;
- responsive/mobile polish;
- loading/error/partial states;
- no empty/fake placeholder pages;
- focused frontend tests and rendered visual acceptance.

## 12. Parallel-work safety

Codex is concurrently changing `dev`, primarily Social/Advanced Browser.

At the start of the new implementation chat and before Batch B:

- fetch current `dev`;
- inspect changes since branch base;
- reconcile any contract changes;
- never revert Codex fixes;
- keep Advanced Browser internals outside this task.

If Codex changes a Social read contract used by Dashboard, adapt to the accepted new contract rather than reintroducing an older abstraction.

## 13. Verification and delivery discipline

Follow project efficient delivery policy.

During implementation:

- no local full build/test loops when hosted gates are authoritative;
- implement coherent batches first;
- run only the smallest invalidated hosted gate when evidence is needed;
- do not rerun already-green unchanged scopes;
- fix only proven failures.

Before task completion:

1. cheap source/Git sanitation;
2. exact branch SHA freeze;
3. one final full hosted Verify Vitreum for that exact SHA;
4. collect UI screenshots/real Development-data evidence as allowed by the task environment;
5. report all evidence in Shrimp.

This worker must not:

- merge itself into `dev`;
- deploy Production;
- absorb unrelated Codex or dev WIP.

## 14. Required test/evidence matrix

### Identity

- unauthenticated current-user request fails/returns correct unauthenticated contract;
- ordinary authenticated user without capability => `platformOwner=false`;
- user with durable `PlatformOwner` capability => `platformOwner=true`;
- capability survives ordinary session re-login because it belongs to the stable Vitreum user;
- email/Google subject cannot grant owner access;
- normal tenant user cannot grant/revoke owner capability;
- owner endpoint direct HTTP access is denied for normal user;
- Google subject is absent from response.

### AI metering/cache

- VST-v1 has deterministic Persian, English, mixed-language and tool-schema fixture counts;
- the same canonical text has the same VST-v1 count regardless of Cloudflare/future provider route;
- chat, embedding and transcription all create one ledger lifecycle through the central meter;
- paid provider dispatch does not occur before durable `PENDING` accounting intent;
- Cloudflare usage is normalized into provider-evidence fields when present;
- a provider fixture with no usage response still has complete Vitreum internal measurement;
- provider token counts never overwrite VST-v1 counts;
- transcription records exact audio duration;
- missing final ledger update leaves `PENDING_RECONCILIATION` rather than losing the invocation;
- user/tenant/system attribution is explicit and does not leak across concurrent requests;
- exact embedding cache avoids a provider call and records the hit in the same ledger;
- only explicitly cache-safe chat requests use exact response cache;
- tool/live-state/Admin conversation requests bypass response cache by default;
- provider prefix-cache evidence and Vitreum cache hits remain distinguishable;
- no raw prompt/response content is persisted merely for usage accounting.

### Social

- disconnected overview makes no provider metric/content calls;
- connected overview returns stable provider-neutral DTO;
- account mismatch/needs-reconnect states remain fail-safe;
- SocialRequestBudget still governs calls;
- selected metric keys are backed by real Development provider evidence;
- missing metric is unavailable, never fabricated as zero;
- provider DTO/JsonElement/arbitrary metric dictionary does not leak to frontend contract.

### Admin

- tenant user sees only own Admin summary;
- summary counts follow documented query semantics;
- owner aggregate queries require PlatformOwner;
- cross-tenant owner queries do not leak message bodies/secrets unless explicitly needed by a current UI consumer.

### Frontend

- disconnected state;
- connected healthy state;
- reconnect/partial/unavailable state;
- loading and API error states;
- profile-picture missing fallback;
- ordinary user cannot see owner navigation;
- owner sees additive owner overview;
- mobile viewport acceptance;
- no placeholder/fake widgets.

## 15. Definition of Done

This task is ready for review when:

- the logged-in Home is a useful real Dashboard rather than a connection card;
- disconnected and connected customer states are deliberately designed;
- connected account identity/health/selected metrics/activity are real and resource-bounded;
- Platform Owner uses the same product identity/session with durable server-side capability and a useful owner control plane;
- AI Usage is backed by the single central `Vitreum.AI` ledger from ADR-0003;
- all current chat/embedding/transcription usage is metered centrally before/after provider dispatch;
- Vitreum internal usage remains available even when provider usage is absent;
- Cloudflare provider usage/cache evidence is shown separately where available;
- exact embedding/cache optimizations are centralized and do not change conversational/live-state correctness;
- real Users/Customer 360, Attention/Operations, Social/Admin and supported System/Audit/Scout data are exposed without fake state;
- no fake Coach substeps, fake incidents, fake costs or empty placeholder pages exist;
- module boundaries remain intact;
- no Dashboard database/bounded context or second AI meter exists;
- no fake numbers/placeholders exist;
- the task branch has focused evidence and one final hosted exact-SHA verification;
- Shrimp task contains the final SHA/evidence/remaining risks.
