# DASHBOARD FOUNDATION HANDOFF — 2026-12-13

Status: reviewed and ready for implementation in a new chat. No Dashboard implementation was performed while preparing this handoff.

## 0. Work identity

- Repository: `vitreum`
- Canonical Shrimp task: `78b91601-da3b-46a0-b21a-dca266b2e2e4`
- Task name: `Dashboard Foundation — customer home and owner-aware overview`
- Branch: `task/78b91601-da3b-46a0-b21a-dca266b2e2e4-dashboard`
- Branch base at creation: `dev@17c3587e167f31129dc90358f7cd4015f247305f`
- Historical research copied unchanged for provenance:
  `research/owner-console/VITREUM_OWNER_CONSOLE_IMPLEMENTATION_READINESS_2026-12-13.md`
- Historical research source commit:
  `419f2132255062c1e10a0def063ab7f3398d983c`

The historical Owner Console document is evidence and prior research, not current implementation authority. This handoff is the reviewed execution contract for the Dashboard Foundation task.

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

### Explicitly defer from Dashboard Foundation

Do not implement these from the historical Owner Console proposal:

- generic `PlatformAccessGrant` / arbitrary capability strings;
- owner role-management UI;
- `OwnerOperationRun`;
- `OwnerOperationStep`;
- generic `OwnerIncident`;
- generic operation/run correlation database;
- Internal Scout registry / Scout Pool UI;
- Growth Coach cards or runtime controls;
- AI token/cost/price-profile UI;
- billing/pricing;
- broad multi-page Owner Console;
- a Dashboard database or Dashboard bounded context;
- placeholder pages/cards for any of the above.

They do not have current authoritative consumers.

## 3. Current module ownership — do not blur it

Dashboard is a composition/read experience, not a new domain.

- `Vitreum.Identity`: authenticated user identity and PlatformOwner decision.
- `Vitreum.Social`: Instagram connection/account/provider profile, health, posts, metrics, inbox metrics and other provider reads.
- `Vitreum.Admin`: customers, conversations, messages, relationship facts, follow-ups and social activity/attention.
- frontend: composes stable read models from those domains.
- Advanced Browser remains owned by current Social/Browser work; this task must not redesign it.
- AI usage/accounting is not a Dashboard authority until a real ledger exists.

No cross-domain "DashboardStore" or duplicated aggregate persistence.

## 4. PlatformOwner — deliberately minimal

Current product requirement has one Platform Owner/operator.

Do not create a grant table or generic permission subsystem for a single current owner.

Use one server-authoritative configured stable `VitreumUser.Id`, following existing .NET configuration conventions, e.g. an Identity option such as `PlatformOwnerUserId`.

Requirements:

- parse/validate as the stable Vitreum user UUID;
- compare only on the server against the authenticated `VitreumPrincipal.UserId`;
- never authorize by email;
- never authorize by Google subject;
- never expose Google subject to frontend;
- frontend `platformOwner` is display/navigation information only; every owner API rechecks server-side authorization;
- missing/invalid owner configuration fails closed for owner surfaces, not for ordinary user login.

Do not add persistence now. If the product later gains multiple owners/operators or roles, that is the real consumer that can justify a grant/role model.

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

Do not create a generic activity/run/incident framework.

## 9. Owner experience — same app, additive only

A Platform Owner sees the normal customer dashboard plus an owner-only section/navigation entry.

Phase-1 owner overview is intentionally compact.

Use local authoritative database facts for cross-tenant summaries wherever possible, such as:

- total users;
- total tenants represented by users;
- connected Instagram binding count;
- Admin local attention counts that can be computed without provider fan-out.

Do not run one live Zernio health/metrics call per tenant on owner Home.

If the owner drills into one specific account later, a targeted provider read is acceptable through Social.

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

## 11. Three implementation batches on this one task branch

### Batch A — Identity/current user

- server-configured single PlatformOwner user id;
- server authorization helper;
- richer current-user projection;
- frontend session/current-user query;
- owner navigation gating;
- focused Identity/API tests.

### Batch B — real domain read models

- Social provider-neutral Dashboard overview;
- Development evidence for selected metric keys;
- request-budget/freshness behavior;
- Admin local attention/activity summary;
- compact owner-safe local aggregate reads;
- focused backend/API tests.

Do not touch Advanced Browser implementation internals.

### Batch C — Dashboard UX

- refactor existing DashboardPage;
- disconnected state;
- connected account/attention/performance/activity state;
- additive owner section;
- responsive/mobile polish;
- loading/error/partial states;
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
- ordinary authenticated user => `platformOwner=false`;
- configured stable owner user id => `platformOwner=true`;
- wrong/missing/invalid owner configuration never grants access;
- email/Google subject cannot grant owner access;
- owner endpoint direct HTTP access is denied for normal user;
- Google subject is absent from response.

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
- disconnected and connected states are deliberately designed;
- connected account identity/health/selected metrics/activity are real and resource-bounded;
- current Platform Owner can use the same app with server-authorized additive overview;
- no speculative Owner Console subsystems were created;
- module boundaries remain intact;
- no Dashboard database/bounded context exists;
- no fake numbers/placeholders exist;
- the task branch has focused evidence and one final hosted exact-SHA verification;
- Shrimp task contains the final SHA/evidence/remaining risks.
