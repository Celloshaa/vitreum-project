# Vitreum Architecture Lock

Status: **LOCKED / canonical architecture authority**
Effective: 2026-12-03
Updated: 2026-12-04

> **Reconciliation note — 2026-12-19 (Stage 1 onboarding audit; original lock text preserved):**
> 1. **PostgreSQL version contradiction — OPEN, requires owner/architecture decision.** This lock and the CI backend service name PostgreSQL 18, while the canonical Development artifact currently packages portable PostgreSQL 15 + pgvector 1.0.0 (`ops/development/run-stack.sh`, `.github/workflows/verify.yml`, `ready.json`/manifest). Stage 1 did not alter runtime or silently resolve the contradiction.
> 2. **Zustand/shared client workflow store — stale statement, source governs.** Current `frontend/src` has no `zustand` usage or `frontend/src/shared/appStore.ts`; `zustand` 5.1.0 is installed but unused. Current effective state ownership is TanStack Query (server state), React Router (URL state), and component-local React state (ephemeral UI). The Zustand store requirement below is not implemented and must be reconciled by the owner when this lock is next updated; see `VITREUM_PRODUCT_ONBOARDING.md` §6.3/§6.5.

This file is the final stack and architecture authority for the Vitreum rewrite. Feature work is not permission to reopen these decisions.

## 1. Governing rule

Vitreum optimizes for:

1. architecture that coding models are forced or strongly guided to follow;
2. one owner/source of truth for every state and contract;
3. centralized traceable errors and operational correlation;
4. minimal runtime/resource use on the production server;
5. fast hosted build/test feedback;
6. no ceremonial layers, duplicate components, duplicate state, unused fields/functions/classes, or speculative infrastructure.

If an element can be removed while preserving required behavior, architecture invariants, observability, and recovery, it must not exist.

## 2. Production shape

The production server runs only:

- one Vitreum ASP.NET Core/ABP control-plane process;
- PostgreSQL;
- static frontend assets;
- the already-required browser/media runtime boundaries when active.

The production server does **not** build, test, typecheck, bundle, package, or compile repository source. GitHub Actions owns executable verification and canonical builds.

No Redis, Kafka, RabbitMQ, NATS, Temporal, SSR server, Node application server, second Chrome, or microservice split exists without measured need and explicit owner approval.

## 3. Backend lock

### Stack

- C# 14
- .NET 10 LTS
- ASP.NET Core
- ABP Framework 10.7.x
- PostgreSQL 18
- EF Core 10 + Npgsql
- OpenTelemetry

### Architecture

Style: **lean ABP modular monolith**.

The ABP framework owns cross-cutting infrastructure wherever it already has a first-class implementation:

- dependency injection and module lifecycle;
- validation;
- authorization;
- multi-tenancy context/data filtering;
- Unit of Work / transaction boundaries;
- centralized exception handling;
- correlation IDs;
- audit logging;
- background jobs only where a generic persistent job is actually required.

Vitreum does not create parallel implementations of those concerns.

Bounded contexts are domain responsibilities, not ceremonial layer names. Current product contexts are:

- Identity
- Social
- Admin
- Community
- Content
- Browser

Only contexts with migrated/current consumers receive source projects. Empty future projects are forbidden.

Each active bounded context is one assembly and one ABP module. Types are internal by default; only current cross-module contracts are public. ProjectReference plus ABP module dependency declarations form the allowed dependency graph.

The executable Host is the only composition root.

### Backend project rules

Forbidden without a demonstrated present need:

- generic repository abstractions over EF Core/ABP;
- generic Service/Manager/Factory layers;
- MediatR/CQRS framework;
- AutoMapper merely to avoid explicit mapping;
- event bus for synchronous in-process calls;
- second error framework;
- second tracing/correlation system;
- second tenant-context implementation;
- catch-all Common/Utils/Helpers projects.

Interfaces exist only for real external/replaceable boundaries or a concrete substitution need.

### Error and trace path

ABP's built-in exception infrastructure is the single backend request/application error pipeline. Vitreum does not add a second ProblemDetails/error framework or per-route try/catch formatting.

The wire contract is ABP's standard remote-service error envelope plus HTTP status and the framework-owned `X-Correlation-Id` response header. The frontend normalizes that once into:

- stable `code` when the failure is a known business/application error;
- safe user/operator `message`;
- HTTP `status`;
- `traceId` equal to the ABP correlation identifier.

Known domain/provider/browser failures must be translated once at their owning boundary into typed ABP/business exceptions with stable error codes. Validation, authorization and entity-not-found failures use ABP's standard mappings. Unexpected exceptions remain internal 500-class failures and are logged by the framework; routes never invent fallback error JSON.

Client responses do **not** receive server stack traces or raw infrastructure details. This is transport exposure control, not owner concealment: full diagnostics remain available to the owner through the server log/audit/trace path correlated by the same identifier.

Request/application errors use ABP's exception pipeline. Background-job/worker failures use the corresponding ABP/host lifecycle and the same logging/telemetry sink. Process/startup failures necessarily occur outside the HTTP exception filter and are captured by the host/runtime log path. Do not build a fake giant catch-all that hides these distinct lifecycle boundaries.

Provider/browser/database errors are normalized once at their boundary. Routes/components do not invent error shapes. Credentials, cookies, OTPs, provider tokens, and proxy secrets never enter error details or telemetry.

Every operational request must be correlatable from frontend request -> backend request -> application operation -> provider/browser/database outcome.

### Persistence ownership

PostgreSQL is the durable product system of record.

Provider state remains provider-owned. Browser cookies/session storage remain browser-profile-owned. Vitreum stores only product state and the references/lifecycle data it actually consumes.

### Owner visibility and security governance

The owner is the decision authority for product security/data policies. A coding model may identify risk and recommend a safer design, but it must not silently substitute its own judgment for owner visibility or control.

Any new or changed policy that affects encryption, redaction, secret storage, access restriction, data retention/deletion, backup/recovery, exportability, audit visibility, or owner access must be:

1. documented in the canonical owner security/visibility register;
2. explicit about what is protected or hidden, why, where it is stored, who/what can access it, and how it is recovered/exported;
3. explicit about operational and security trade-offs;
4. approved by the owner before the policy is adopted.

Routine implementation of an already approved invariant does not require repeated approval. Examples: never writing passwords, OTPs, cookies, provider tokens, proxy credentials or private keys into Git/chat/logs; keeping client-visible errors free of server stack traces; and using the already approved credential authority.

"Not sent to a browser/client" must never mean "hidden from the owner." Sensitive server diagnostics remain available through owner-authorized operational logs/audit/trace surfaces while credential material itself remains redacted.

The canonical register is `VITREUM_OWNER_SECURITY_AND_VISIBILITY_2026-12-03.md`.

## 4. Frontend lock

### Stack

- React 19.3.x
- TypeScript 5.9.3 strict — current supported compiler for the locked ESLint/typescript-eslint toolchain. TypeScript 7 is not adopted until the selected lint toolchain officially supports it and the exact upgrade passes hosted verification.
- Vite 8.x
- React Compiler
- React Router 8 in declarative routing mode
- HeroUI v3
- Tailwind CSS v4 as required by HeroUI
- TanStack Query v5
- Zustand v5 for shared **client-only workflow state**
- openapi-typescript + openapi-fetch
- Vitest + React Testing Library
- Playwright only for critical cross-page journeys

### State ownership

There are exactly four state classes:

1. server state -> TanStack Query;
2. shared client/workflow state -> one typed Zustand application store with named slices;
3. URL/navigation state -> React Router;
4. ephemeral component-local UI state -> React state.

A server entity is never copied into Zustand. Shared workflow state is not duplicated in local component state. URL-semantic state is not mirrored into another store.

Zustand subscriptions must use selectors. Whole-store subscriptions in rendering components are forbidden.

### Component ownership

HeroUI v3 is the canonical primitive/accessibility layer.

A HeroUI primitive is never reimplemented. A Vitreum reusable semantic component is defined once and exported from one owner.

A wrapper around HeroUI is allowed only when it adds a current Vitreum semantic, repeated product behavior, or policy. Pass-through wrappers are forbidden.

Shared Vitreum UI lives in `shared/ui` only after it has more than one real feature consumer. Feature-specific components stay with their feature.

Compound components are preferred for multi-part reusable UI when they preserve composability and avoid prop explosions.

### Rendering/performance

- React Compiler is enabled;
- manual memoization is added only from measured need;
- TanStack Query selectors/tracked properties are used for narrow subscriptions;
- Zustand selectors are mandatory;
- rapidly changing state is not placed in broad Context;
- routes/features are lazy-loaded;
- unbounded lists are paginated/incremental/virtualized;
- HeroUI virtualization is used for genuinely large supported list/table surfaces;
- no JS animation library is added; HeroUI v3 CSS animation is the default.

Performance on representative mid-range Android hardware/profile is an acceptance gate. Establish the first measured baseline from the rewritten product, then prevent regressions in bundle/startup/interaction/memory.

### API and frontend errors

Canonical contract flow:

```
ABP/ASP.NET typed API
-> OpenAPI
-> openapi-typescript generated types
-> single openapi-fetch client
-> TanStack Query
-> components
```

Components never call raw fetch and never manually duplicate backend request/response types.

All transport/API failures pass through one frontend error normalizer. Render crashes use a top-level Error Boundary; API/domain failures do not.

## 5. Repository target shape

```
backend/
  Directory.Build.props
  Directory.Packages.props
  src/
    Vitreum.Host/
    Vitreum.Identity/
    Vitreum.Social/
    Vitreum.Browser/
  tests/
    Vitreum.ArchitectureTests/

frontend/
  src/
    app/
    api/
    features/
    shared/
```

Admin, Community, and Content projects are created only when their behavior is migrated into the rewrite.

## 6. Hosted delivery lock

`VITREUM_ENVIRONMENTS_AND_BRANCHING_2026-12-03.md` is the environment/branch authority.

Current delivery model:

- `dev` -> Development/Test -> current endpoint `https://vitreum-dev.7x0.ir`;
- `main` -> Production source; the Production public domain is not assigned yet and will be different from the current `7x0.ir` test space;
- all Vitreum `7x0.ir` hostnames are Development/Test infrastructure only, not permanent Production identity;
- public base URLs, OAuth origins/callbacks and provider/domain verification are environment/provider configuration, not permanent hard-coded product values;
- no staging environment.

All new product work starts on `dev`. Production promotion happens only after the development candidate is healthy.

All executable verification/build/package work runs in GitHub Actions.

Iteration uses the smallest invalidated hosted scope. A candidate receives the required full exact-SHA hosted verification before its environment artifact is built. Environment-specific URL, database, secrets, browser profile and runtime state are runtime configuration/state; there are no dev/prod source forks.

The target runtime consumes already-built backend/frontend artifacts. It does not restore packages, compile, test, run Node tooling, or build source.

## 7. Architecture enforcement

CI must reject:

- forbidden project/module dependencies;
- public implementation types outside approved module surfaces;
- dependency cycles;
- direct raw fetch outside the frontend API boundary;
- feature-to-feature internal imports;
- duplicate hand-written API types;
- TypeScript unused/unsafe code under the locked strict config;
- C# warnings/analyzer violations under the locked build config;
- stale generated API contracts;
- copied frontend component implementations detected by the configured duplication gate.

No architecture test may become a second custom framework.

## 8. Change control

A locked framework/state manager/database layer/UI kit/router/error/tracing architecture may change only if:

1. a concrete measured limitation exists;
2. the current stack cannot reasonably meet it;
3. the alternative is compared against this same minimality/enforcement/performance standard;
4. migration and duplication risk are explicit;
5. the owner approves the architecture change.
