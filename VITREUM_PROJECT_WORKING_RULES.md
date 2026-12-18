# Vitreum Project Working Rules

Status: **CURRENT / mandatory project-working authority**  
Updated: 2026-12-18

This file records durable owner rules for Vitreum engineering and Developer-assisted work. `HANDOFF_CURRENT.md` carries current execution state; this file carries rules that should survive handoff replacement.

## 1. Absolute minimality rule

Vitreum must contain **no unnecessary path, layer, field, function, class, state copy, fallback, wrapper, registry, manager, service, abstraction, dependency, or configuration**.

The rejection test is strict:

> If an element can be removed and the required product behavior, architectural invariant, observability, or verified recovery behavior remains the same, that element is redundant and must not exist.

This applies at every scale, including one unused field, one helper function, one duplicated button, one mirrored state value, one forwarding method, or one abstraction with only speculative future value.

No code is kept because it may become useful later. No architecture is added merely because it is common in enterprise systems. Every surviving element must have a present reason and a present consumer.

For every nontrivial element, be able to state:

`required behavior -> current consumer -> single owner/source of truth -> observable result -> verification`

If that chain is incomplete, remove or redesign the element.

## 2. Clean architecture without ceremonial layers

The rewrite must have explicit boundaries and ownership, but boundaries must correspond to real product responsibilities.

Required properties:

- one owner for each domain state;
- one source of truth for each value;
- no duplicated backend/frontend representations unless transport itself requires a representation;
- no duplicated business logic between API, browser control, persistence, and UI;
- no generic repository/service/manager/factory layers unless they remove a demonstrated duplication or isolate a real external boundary;
- no speculative extension points;
- no catch-all `utils` or generic state bags that hide ownership;
- small modules with one clear reason to change;
- names must describe domain responsibility, not implementation ceremony.

## 3. Frontend requirements for the final stack

The final frontend must be component-based and architecture-enforcing enough that repeated UI/state patterns are difficult to create accidentally.

Non-negotiable requirements:

- a reusable component is defined once; the same button/card/modal/input/status pattern is not reimplemented per page;
- one clear application-state model/store with domain slices or equivalent explicit ownership, not scattered mutable globals;
- server state and local UI state are distinguished instead of copied into multiple stores;
- one API-client boundary;
- one frontend error-normalization/reporting path;
- one session/auth state owner;
- one trace/context propagation path for browser-session operations;
- shared API contracts/types are derived from one canonical contract, not manually retyped independently in frontend and backend;
- no component, field, hook/store slice, or event exists without an active consumer.

The frontend stack is **LOCKED** by `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`: React + TypeScript + Vite + HeroUI v3, TanStack Query for server state, one Zustand store for shared client-only workflow state, React Router for URL state, generated OpenAPI types/client, and the performance/component-boundary rules defined there. Do not add or replace framework/state/UI layers from feature work.

## 4. Backend requirements for the final stack

The backend rewrite must provide explicit domain ownership without producing service-layer ceremony.

Required properties:

- one application entry/composition root;
- thin HTTP/websocket/SSE route handlers;
- domain/application logic outside route handlers;
- explicit external boundaries for Zernio, Developer Browser, proxy route, persistence, and later AI providers;
- one authoritative owner for customer/auth/browser-session state;
- one centralized backend error taxonomy/translation path;
- one request/session tracing path;
- typed request/response/domain contracts;
- no duplicate state store and no hidden fallback store;
- no function or field whose only reason is hypothetical future scale.

The backend stack is **LOCKED** by `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`: C#/.NET 10 LTS + ASP.NET Core + ABP Framework 10.7.x + PostgreSQL 18 + EF Core/Npgsql + OpenTelemetry, as a lean modular monolith. Python/FastAPI/SQLite remain migration evidence only for the product control plane; the existing Python media engine remains a separate specialized compute subsystem.

## 5. Error management

Errors must be centrally understandable, not formatted independently by every route/component.

Backend:

- domain/external failures map through one error model/translation boundary;
- routes do not each invent their own error shape;
- errors retain enough context to trace the failed operation without dumping credentials/session secrets.

Frontend:

- API/live-session failures pass through one normalization path;
- components render typed/normalized error state rather than parsing arbitrary backend strings independently;
- a feature may add a specific user message only when the user experience genuinely differs.

Do not create a large error framework. Use the smallest common model that covers real failures.

### 5.1 Owner visibility and security decision authority

`VITREUM_OWNER_SECURITY_AND_VISIBILITY_2026-12-03.md` is the canonical owner-facing register for encryption, credential storage, redaction, access restrictions, retention/deletion, recovery/backup, exportability and security-driven visibility decisions.

A coding model may identify a risk and recommend a safer design, but it must not silently reduce owner visibility/control or adopt a new security/data policy on the owner's behalf.

Any new or changed policy in those categories must be documented with what/why/where/access/recovery/export consequences and owner-approved before adoption. Routine implementation of an already approved invariant does not require repeated approval.

Outside the explicit owner-approved `private/credentials/` exception for recoverable static product/provider credentials, passwords, OTPs, cookies, provider tokens, proxy credentials and private keys are never written to Git, chat, normal logs or client error details. The repository exception does not extend to transient cookies/OAuth/session state, TLS/runtime private keys, or arbitrary credential copies. This non-disclosure rule protects credential material without hiding policy, storage authority, lifecycle, recovery path or operational diagnostics from the owner.

Client-safe error responses and owner-visible diagnostics are different concerns. Server stack traces/raw infrastructure details are not sent to ordinary browser clients, but correlated diagnostics must remain available through owner-authorized log/audit/trace surfaces.

## 6. Session and trace management

Vitreum Browser work must be traceable from customer action to the active browser runtime and resulting state.

There must be one clear lifecycle owner for a Vitreum Browser login:

`requested -> interactive/authenticating -> authenticated/active -> persisted/stopped`

Only states that are actually required by product behavior may exist.

Trace identifiers/fields must exist only when a concrete consumer uses them for routing, debugging, lifecycle ownership, or verification. Do not add generic metadata bags or unused telemetry fields.

## 7. Current browser/network invariants

- The Dedicated Vitreum Browser is the product runtime for Advanced Coaching/Second Login customer sessions; Developer Browser remains valid only for general Developer/operator web work and is not the customer product runtime.
- Do not launch a second Community Chrome/Xvfb runtime.
- Vitreum owns customer profile/session/network policy through a generic browser boundary; product logic must not depend on Developer-specific internals.
- one durable Chrome profile per customer;
- customer browser session should remain logged in while Instagram keeps the session valid;
- profile state is persisted while inactive and ultimately must be restorable on another compatible runtime/server; cross-host restore remains an acceptance gate until proven;
- current purchased/shared proxy route may serve multiple customers, but is bound only to the active Vitreum Browser login profile, never host-wide;
- host traffic and unrelated Developer Browser work remain on native networking;
- per-customer IP allocation is deferred until measured evidence requires it.

## 8. Current Instagram Coaching login UX invariant

“Instagram Coaching” is the customer-facing name of the optional Vitreum Browser Instagram login/activation surface. The retired “Advanced Interaction” label referred to the same surface and must not be confused with a second coaching product, a second Growth Coach workflow, or another coaching feature.

The customer first connects Instagram officially through Zernio.

For Instagram Coaching, the customer authenticates separately through a short-lived interactive Vitreum Browser projection showing the **real Instagram page**.

Do not build Vitreum-owned duplicate username/password/OTP forms. Do not clone/mirror Instagram HTML. Do not directly iframe Instagram itself. The customer interacts with the real `instagram.com` page in the browser live view, so future Instagram login/challenge UI changes do not require Vitreum to re-create those forms.

After successful authentication: verify exact identity -> close interactive view -> persist durable profile -> release interactive runtime resources.

## 9. Current scope discipline

Do not add capacity systems before measured need.

Current test-phase assumptions:

- assume the server has sufficient capacity for the small test cohort;
- no interactive-session queue yet;
- no browser-pool orchestration yet;
- no A/B account testing yet;
- no login-UX experiment matrix;
- no per-customer proxy allocation;
- no multi-customer scaling subsystem.

When scale becomes a real constraint, re-measure and redesign only the constrained part.

## 10. QA credential operating rule

The known Instagram QA accounts are deliberately easy-to-reuse test fixtures. Do not add extra security ceremony that forces repeated owner input or creates another secret store.

Known QA fixture credential identities:

- `instagram.vitreum_1`
- `instagram.vitreum_2`
- `instagram.vitreum_customer`

This list is **not an exclusive account allowlist**. The owner's explicit authorization (2026-12-18) covers owner-provided accounts, test credentials, and resources for their intended Vitreum development, testing, and verification purposes. Additional owner-authorized accounts use their existing registered credential source or official authorization/binding; the authoritative expected identity for each test is the official binding/identity record. Verify exact identity and fail closed on mismatch.

Exact source paths, authorization scope, identity verification, and allocation rules are in `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`. The owner intentionally keeps the known QA passwords synchronized. Use registered credentials directly when needed; do not ask the owner to re-supply available credentials merely because a new Turn started, and never print credential values.

The only approved Git copy of these recoverable static QA credentials is the dedicated source-of-record file under `private/credentials/` in the private canonical repository. Do not duplicate plaintext values into documentation, chat output, logs, screenshots, fixtures, ad-hoc files, or any other Git path.

## 10.1 Repository authority

Claude Code repository instructions live in `CLAUDE.md`, `.claude/rules/`, `.claude/settings.json`, and `.claude/references/`; `.developer/` belongs to another coding tool and is not edited from Claude Code. Shrimp MCP is the task/plan authority.

Fixed rules:

- `Celloshaa/vitreum-project` is the single canonical public product source repository by owner decision;
- `dev` is the single active routine Development branch and `main` is the permanent Production source branch;
- routine development uses direct-to-dev in one persistent canonical `dev` checkout/worktree; task-specific branches/worktrees are not created by default, and a short-lived branch is justified only for high-risk changes requiring hosted pre-merge verification without auto-deploying;
- existing feature branches and their worktrees (including Coach, Dashboard, Admin, Instagram/API work) are preserved untouched unless the owner explicitly authorizes cleanup;
- a complete push to `dev` runs hosted verification, builds the canonical artifact, and auto-deploys Development only after all required gates pass; failed verification never deploys;
- production promotion is an explicit owner-controlled release from accepted `dev`, never a separate reimplementation;
- no staging environment exists;
- no second active source repository or added recovery/encryption layer is introduced without explicit owner approval;
- approved recoverable static product/provider credentials use `private/credentials/` as the repository source of record; Developer Vault and GitHub Secrets are operational mirrors only when needed. Browser/session/OAuth state, runtime `.state` data, TLS/runtime private keys and other transient secrets never belong in Git history;

## 11. Developer live-session interaction rule

When a Developer Turn is active, treat it as a continuous live working session.

If owner input is needed during active work:

1. use the Turn's `owner-input` / Live Guidance channel;
2. keep the same Turn/runtime/repository/browser context alive;
3. continue all independent useful work while waiting;
4. consume the owner reply in the same Turn and continue;
5. repeat as many owner-agent exchanges as needed;
6. wait only when nothing useful can proceed without the reply;
7. do **not** finalize merely because owner input is pending.

The owner should not need to say "use live guidance". This is the default interaction model for active Developer work.

Do not ask again for information already available in current context, project authority, registered credentials, or the active Turn.

## 12. Architecture lock and rewrite gate

The final stack and architecture are selected and documented in `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`.

Rewrite work may proceed only inside that lock. The implementation must preserve:

- component-based frontend architecture with one reusable implementation per semantic component;
- explicit frontend state ownership by state class;
- explicit backend module/state ownership;
- one generated API contract/type source;
- centralized frontend/backend error handling and trace correlation;
- traceable Vitreum Browser login lifecycle;
- framework/compiler/lint-enforced conventions that coding models cannot casually bypass;
- low production runtime/resource overhead;
- GitHub-hosted build/test/typecheck/package work;
- no ceremonial layers or speculative dependencies.

Rewrite cleanly rather than layering the new architecture on top of the monolithic PoC. Migrated behavior must move to the new owner and superseded PoC paths must be removed when migration is proven.

`VITREUM_ENVIRONMENTS_AND_BRANCHING_2026-12-03.md` is the detailed delivery/environment reference and `CLAUDE.md` / `.claude/rules/` are the Claude Code instructions: `dev` is the single active Development branch (direct-to-dev), `main` is Production-only, existing feature branches/worktrees are preserved, and Git publication is an explicit project workflow action rather than a Turn-finalization side effect.

## 13. Current execution priority

1. **Follow Shrimp serially: one dependency-ready P1-02 work package per owner Turn; do not reopen branch/recovery/tooling cleanup without a concrete defect.**
2. **GitHub-hosted verification is the executable verification authority for both `dev` and `main`; Development qualification begins from accepted `dev`.**
3. **After delivery/governance normalization, perform the evidence-only rewrite truth audit before implementing migration gaps.**
4. **Implement only audit-proven migration gaps on `dev`, then qualify the isolated Development environment and the required browser/provider flows.**
5. **Only accepted Development state is later promoted to `main`; any live Instagram write remains separately owner-authorized.**

For every new task, inspect Git/worktree state first. Existing changes must be continued, preserved, integrated, or deliberately reverted from evidence; they are never simply ignored because a different task arrived.
