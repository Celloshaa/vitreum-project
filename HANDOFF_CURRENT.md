# Vitreum — Current Handoff

Status date: 2026-12-04
Status: **CURRENT canonical continuation authority**

This is the single current handoff for Vitreum. Do not create a competing handoff. Historical documents remain evidence only unless this file, `.developer/PROJECT_POLICY.md`, current Shrimp state, or a newer owner decision explicitly reopens them.

The dedicated whole-product/repository onboarding Turn was completed on 2026-12-04. Ordinary continuation now starts from repository preflight plus the current Shrimp task. Do not repeat onboarding or reopen completed credential/governance work unless current evidence or a newer owner decision explicitly requires it.

---

## 1. Ordinary continuation preflight

Before any task execution:

1. open repository `vitreum` with Developer;
2. read `.developer/PROJECT_POLICY.md` fresh;
3. confirm branch/worktree/status rather than assuming it;
4. read current Shrimp state and select only the next dependency-ready task; never hardcode a previously completed task ID;
5. read this handoff's current execution section plus any authority files materially relevant to that task;
6. execute only that bounded task and stop before the next Shrimp work package unless the owner explicitly requests continuous execution.

Repository model currently intended:

- one private canonical repository: `Celloshaa/vitreum`;
- permanent branches only: `dev` = Development, `main` = Production;
- normal work integrates on `dev`;
- only accepted Development state is later promoted to `main`;
- no temporary branch/worktree workflow is part of normal Vitreum work;
- Shrimp is the execution/task-state authority; do not create a parallel task system.

---

## 2. Completed onboarding evidence standard — retained as reference

The dedicated onboarding Turn completed on 2026-12-04 using **whole-product + whole-repository evidence-based onboarding** rather than Markdown-only review. The methods below remain analysis references for later evidence-sensitive work; ordinary continuation does not repeat the onboarding ceremony.

Use the following established methods as complementary analysis lenses. They are not ceremonies and do not imply new software/frameworks:

1. **Business / Mission Analysis + Stakeholder Needs / Measures of Effectiveness** — system-concept discipline aligned with ISO/IEC/IEEE 15288 and the existing Vitreum discovery method. Start with why the product exists, customers, outcomes, constraints and success measures before code structure.
2. **Concept of Operations / Operational Concept (ConOps)** — aligned with ISO/IEC/IEEE 29148 and the repository's whole-product operating-concept research. Cover normal, degraded and off-nominal operation, actors, environment and human intervention.
3. **ISO/IEC/IEEE 42010 architecture description** — identify stakeholders, concerns, views, system boundary and architecture decisions.
4. **Domain-Driven Design strategic design** — bounded contexts, context map, ubiquitous language, aggregate/state ownership and explicit source-of-truth boundaries. This does **not** imply microservices.
5. **C4-style system/container/component/code mapping** — use it only to understand the current software shape and the rewrite/legacy boundary.
6. **N² interface matrix / systems interface analysis** — systematically inspect both directions between Admin, Coach, Content and shared contexts; an absent interface must be an explicit `NONE`, not an omission.
7. **Service Blueprinting** — map customer-visible actions, Vitreum frontstage, backstage/runtime/provider actions and support/recovery for the key journeys.
8. **BPMN 2.0 semantics** — use for waits, events, human approvals, retries, branching and continuation in important workflows; do not treat BPMN as the product model.
9. **ISO/IEC 25010 quality model** — check performance, reliability, security, maintainability, usability and other relevant quality requirements against current design.
10. **ATAM-style architecture risk/trade-off review** — identify sensitivity points, risks and trade-offs before changing architecture.
11. **Evidence-driven repository archaeology** — every important claim must be traced to actual code/tests/runtime configuration/Git history or explicitly labeled as a document-only decision/hypothesis.

### Required evidence labels

During onboarding, classify important findings with one of these states:

- `OWNER_LOCKED` — explicit current owner decision;
- `ARCH_LOCKED` — current architecture authority;
- `LIVE_PROVEN` — demonstrated against a real provider/runtime/account;
- `TEST_PROVEN` — covered by current automated tests but not necessarily live-proven;
- `IMPLEMENTED_LEGACY` — implemented in PoC/legacy code but not migrated to the clean rewrite;
- `IMPLEMENTED_REWRITE` — exists in the current `backend/` or `frontend/` rewrite;
- `DOC_ONLY` — specified/documented but not implemented/proven;
- `HYPOTHESIS` — current research/design hypothesis, not a commitment;
- `SUPERSEDED` — historical behavior/decision explicitly replaced;
- `OPEN_GAP` — deliberately unresolved.

Do not promote a `DOC_ONLY`, `HYPOTHESIS`, or old PoC behavior to a proven product fact.

---

## 3. Mandatory onboarding coverage — do not skip any category

The onboarding Turn is complete only after all of these are understood together:

### 3.1 Mission, customer value and business model

Understand:

- Vitreum is intended to help real customer businesses **grow and operate their social/Instagram presence through accountable AI-assisted workflows**, not merely generate posts or vanity engagement;
- business outcomes include meaningful relationships, qualified leads, bookings and other customer-defined outcomes;
- Phase-1 product anchor is **Admin Core**;
- **Growth Coach** and **Content Studio** are independently useful optional customer-facing modules;
- current supported product-configuration hypothesis is:
  - Admin;
  - Admin + Coach;
  - Admin + Content;
  - Full Growth (Admin + Coach + Content);
- shared identity/policy/knowledge/audit/model/measurement infrastructure is not a fourth commercial product;
- exact packaging/pricing/subscriptions remain product decisions unless explicitly closed elsewhere;
- Phase-A historical scale envelope was 10 active businesses then 50, but do not invent per-customer traffic volumes.

### 3.2 Product operating loop

Understand the whole loop:

`Observe -> Understand -> Decide -> Plan -> Execute -> Measure -> Learn -> repeat`

Roles/contexts in this loop include:

- Customer / Business Control Plane;
- Knowledge Studio;
- Conversation & Relationship Engine;
- Booking / Commerce Operations;
- Coach / Strategy;
- Plan Compiler / Orchestrator;
- Admin / Social Execution;
- Community Growth;
- Content System;
- Human / Owner Escalation;
- Measure / Attribution;
- AI Runtime / Model Gateway.

### 3.3 Actors and external systems

At minimum distinguish:

- business owner;
- employee/admin/operator;
- approver;
- external content creator/agency where relevant;
- end customer/follower/lead;
- Vitreum AI actor;
- Vitreum deterministic services;
- Zernio/Instagram;
- Developer Browser runtime;
- booking/calendar/commerce provider when configured;
- model/AI providers;
- storage/media/compute providers where relevant.

### 3.4 Product modules versus bounded contexts

Do not equate Admin/Coach/Content with one service or one bounded context.

Current product-module intent:

- **Admin Core — required**: social/customer operations, conversations, permitted actions, business knowledge projection, escalation, booking integration where configured, publishing/measurement as applicable.
- **Growth Coach — optional**: evidence-based diagnosis, hypotheses, experiments, plans and learning. Coach may propose scoped directives/briefs but does not silently overwrite permanent business truth or bypass authorization.
- **Content Studio — optional**: direct or Coach-generated briefs, asset ingest/generation/edit/QC/export/publishable packages. Video Studio is a substrate, not the whole Content product.

### 3.5 Bounded contexts and information authority

Understand the current source-of-truth rules:

- Vitreum identity/tenant/user/role/entitlement/provider mapping belongs to the **Customer / Business Control Plane**; no provider or model owns Vitreum identity.
- permanent business facts/policies/prices are not equivalent to Coach strategy, conversation state or historical text.
- **Conversation & Relationship Engine** owns durable multi-turn state; process/model restart must not lose workflow state.
- **Booking / Commerce** owns actual availability/commit truth; AI may interpret language but must never invent a slot.
- **Coach** owns strategy/hypotheses/plans, not provider execution or permanent business facts.
- **Admin / Social Execution** executes typed/authorized action intent through provider boundaries.
- **Measure / Attribution** links plans/actions/content/conversations to outcomes.
- AI/model memory is never durable product truth.

Stable semantic flow to recognize:

`InboundEvent -> ConversationState -> Evidence/Knowledge/Booking -> DecisionEvidence -> ActionIntent -> Policy/Authorization -> ProviderExecution -> ExecutionResult/Event -> Attribution`

and:

`BusinessGoal + Evidence -> GrowthPlan -> ExecutablePlan/DAG -> WorkItems -> Action/Content/Booking -> OutcomeMetrics -> Attribution -> next Coach cycle`

### 3.6 Key end-to-end service journeys

The onboarding Turn must reconstruct, from docs + code/tests where available, at least these journeys:

1. **Product login / customer identity** — Vitreum account/session independent of provider connection.
2. **Official Instagram connection** — customer inside Vitreum connects Instagram via Zernio; account mapping and expected identity are verified; provider disconnect does not delete Vitreum identity.
3. **Admin inbound DM** — verified provider event -> tenant routing/dedupe -> grounded decision -> authorized reply or escalation -> provider result -> audit.
4. **Unknown/unsafe answer** — insufficient/unauthorized truth -> owner escalation -> durable wait -> owner answer -> optional separately approved knowledge update.
5. **Booking** — natural-language request -> deterministic availability -> confirmation -> commit -> customer response.
6. **Advanced Community second login** — dashboard CTA -> real Instagram page through Developer Browser live view -> customer enters credentials/challenge directly into Instagram -> exact account verification -> durable profile persists -> viewer released.
7. **Community execution** — evidence/ranking/eligibility -> allowed route -> typed action or fail-closed unsupported result; current Community ranking/action vocabulary is test scaffolding unless otherwise proven.
8. **Coach** — evidence/business goals -> hypothesis/plan -> scoped Admin directive and/or Content brief/manual work -> outcome -> learning.
9. **Content direct path** — owner/customer brief may invoke Content without Coach; source can be raw/customer, existing, generated, hybrid or no-media brief depending on task.
10. **Measurement** — platform/conversation/booking/business outcomes link back to the originating plan/action/content identity.
11. **Provider/runtime failure** — durable resume/reconcile without duplicate external side effect.
12. **Cross-tenant adversarial case** — no message/knowledge/media/provider leakage.

### 3.7 Business/data gaps that remain open

Do not silently close these during onboarding:

- final product-wide knowledge/RAG implementation;
- booking provider/backend choice;
- full Conversation Engine implementation;
- owner-escalation product contract;
- final Coach output contract and UX;
- product-wide orchestration choice;
- long-term Community feasibility/policy beyond current Phase-1 path;
- final model/runtime selection;
- large-media ingestion/storage/product workflow;
- attribution/business-outcome sources;
- approval model breadth;
- data export/deletion/retention/recovery for runtime state;
- commercial packaging/pricing details not explicitly closed.

---

## 4. Repository archaeology map — inspect code, not only documents

The new chat must inspect representative code/test/history across **both** the clean rewrite and proven legacy/PoC.

### 4.1 Clean rewrite — current target architecture

Backend:

- `backend/Directory.Build.props`
- `backend/Directory.Packages.props`
- `backend/src/Vitreum.Host/Program.cs`
- `backend/src/Vitreum.Host/VitreumHostModule.cs`
- `backend/src/Vitreum.Host/SystemStatusController.cs`
- `backend/src/Vitreum.Host/Vitreum.Host.csproj`
- `contracts/openapi.json`

Frontend:

- `frontend/package.json`
- `frontend/src/api/client.ts`
- `frontend/src/api/errors.ts`
- `frontend/src/app/queryClient.ts`
- `frontend/src/app/errors/AppErrorBoundary.tsx`
- `frontend/src/app/App.tsx`
- `frontend/src/features/system/*`
- `frontend/src/main.tsx`

Current fact: rewrite is a **minimal real vertical slice**, not a migrated product. Customer/Auth/Tenant/PostgreSQL/Zernio/Admin/Browser product behavior is not yet broadly migrated into the new backend/frontend.

### 4.2 Proven Admin/provider/browser evidence — legacy/PoC substrate

Admin:

- `src/goose_video_studio/vitreum_admin/core.py`
- `src/goose_video_studio/vitreum_admin/zernio.py`
- `poc/zernio_connection/admin_runtime.py`

Browser/profile/proxy:

- `src/goose_video_studio/vitreum_browser/controller.py`
- `src/goose_video_studio/vitreum_browser/proxy_adapter.py`
- `poc/instagram_connection/route_vault.py`
- `poc/instagram_connection/flame_route_runtime.py`
- `poc/zernio_connection/community_browser.py` — historical profile-vault/separate-runtime evidence, **not** current runtime authority.

Current acceptance app / Zernio behavior:

- `poc/zernio_connection/app.py`
- `poc/zernio_connection/actions.py`
- `poc/zernio_connection/password_auth.py`
- `poc/zernio_connection/secure_state.py`
- `poc/zernio_connection/zernio_client.py`
- `poc/zernio_connection/ui.py`
- `poc/zernio_connection/community_browser_ui.py` — old custom-login UX, **superseded**.

### 4.3 Tests/evidence that must be read during onboarding

At minimum:

- `tests/unit/test_vitreum_admin.py`
- `tests/unit/test_vitreum_admin_live_runtime.py`
- `tests/unit/test_vitreum_admin_zernio.py`
- `tests/unit/test_vitreum_browser_control.py`
- `tests/unit/test_vitreum_proxy_adapter.py`
- `tests/unit/test_zernio_connection_hardening.py`
- `tests/unit/test_vitreum_community.py`

Known evidence these tests currently support:

- provider event dedupe and durable ingest;
- grounded business-truth reply path;
- historical style/examples do not automatically become approved truth;
- low-confidence/unapproved facts escalate without sending;
- retryable provider outage reuses idempotency intent without duplicate model decision;
- unverified provider events are rejected before persistence;
- Zernio event normalization and official SDK send/idempotency mapping;
- Development/Production Zernio public-base separation and cross-environment fail-fast;
- durable profile directory reuse/switch semantics;
- proxy binding can be applied/cleared while keeping the same logical profile;
- proxy credentials are not inserted into Chrome command-line arguments;
- route vault remains route-only;
- current acceptance identity/reconnect code has explicit mapping/guard logic.

These tests are evidence of behavior, **not approval to copy the legacy structure** into the rewrite.

### 4.4 Git/history/runtime/config evidence

Also inspect:

- recent Git history around rewrite/CI/env/Zernio/browser decisions;
- `.github/workflows/verify.yml`;
- current runtime/service configuration relevant to the active app without exposing secrets;
- current Shrimp task graph;
- repository status and actual branches;
- runtime/credential **names/paths only** during onboarding; do not expose values.

---

## 5. Product/architecture decisions that are currently locked

Do not reopen these in onboarding unless source evidence shows a newer owner decision:

### 5.1 Backend

- C# 14 / .NET 10 LTS;
- ASP.NET Core;
- ABP Framework 10.7.x;
- lean resource-conscious modular monolith;
- PostgreSQL 18 + EF Core/Npgsql when first real durable rewritten consumer is migrated;
- ABP correlation/audit/error/UoW/validation/multi-tenancy facilities rather than parallel custom frameworks;
- OpenTelemetry for traces/HTTP instrumentation;
- one canonical OpenAPI contract for frontend types;
- no ceremonial layers/projects without current consumers.

### 5.2 Frontend

- React 19 + strict TypeScript + Vite;
- HeroUI v3 + Tailwind v4;
- TanStack Query owns server state;
- Zustand only when a real shared client-only workflow-state consumer exists;
- one generated OpenAPI type source and one `openapi-fetch` client;
- centralized frontend API error normalization and top-level render Error Boundary;
- React Compiler + lint/boundary/duplicate implementation gates;
- React Router only when real routes require it;
- no duplicated server state in client stores.

### 5.3 Absolute rewrite invariant

If any field/function/class/component/hook/store slice/endpoint/layer/fallback/dependency can be removed while preserving required product behavior, architecture invariant, observability and recovery, it is redundant and must be removed.

Every surviving element must have:

`required behavior -> current consumer -> single owner/source of truth -> observable result -> verification`

No abstraction “for later”. No empty future projects. No duplicate state owner. No copied component/logic merely because another AI wrote it differently.

---

## 6. Browser / Advanced Community decisions that are final for the current path

### 6.1 Runtime

- **Developer Browser is the only current browser runtime.**
- Do not launch a second Community Chrome/Xvfb/runtime.
- Vitreum must keep a generic browser/runtime boundary so Developer Browser can later be replaced without changing product semantics.

### 6.2 Durable profile

- one logical durable Chrome profile per customer;
- successful Instagram auth state belongs in that browser profile;
- stop/start/switch should not force routine re-login while Instagram accepts the session;
- cross-host restore is a later acceptance gate and is not yet proven.

### 6.3 Network route

Current purchased route id: `flame_trial_premium`.

- route applies only to the active Advanced browser session/profile;
- never proxy the host globally;
- host and unrelated Developer Browser traffic remain native;
- no per-customer dedicated IP yet;
- actual egress is verified before live Instagram testing;
- failure is fail-closed.

### 6.4 Second-login UX

Final current UX:

1. user is inside Vitreum and has official Zernio connection;
2. user enables Advanced Community;
3. Vitreum exposes a short-lived interactive view of that customer's **Developer Browser** session;
4. the view shows the real `instagram.com` page;
5. credentials/OTP/challenges are entered directly into Instagram by the user;
6. Vitreum does not implement a duplicate Instagram username/password/OTP form;
7. after success, Vitreum verifies the exact expected Instagram identity, closes the viewer and retains the durable profile.

Old custom-login/community-browser UI is superseded evidence only.

---

## 7. Zernio / official provider model

Zernio is the first/selected **official social transport/control-plane**, not Vitreum's product truth.

Vitreum owns:

- Vitreum user/customer/tenant/workspace identity;
- product authentication/session;
- entitlement/permission/policy;
- business knowledge;
- provider/account mapping;
- product UI/dashboard;
- conversation/business logic;
- action intent/authorization;
- audit/trace/measurement and cross-provider identity.

Zernio/provider owns its external provider objects and external platform state. A provider ID alone is never Vitreum identity.

Product login and Instagram connection are separate lifecycle concepts:

- logging out of Vitreum must not implicitly disconnect Instagram;
- disconnecting/reconnecting Instagram must not delete the Vitreum user/customer;
- returning users retain their product identity and provider mappings;
- expected Instagram identity is verified during connection/recovery.

Development and Production use distinct public bases/callback/webhook identities and independent writable state. They may use the same Zernio account during current development, but must never share environment-specific session/event/database/profile state accidentally.

---

## 8. Environment, Git and delivery model

Canonical mapping:

- `dev` -> Development -> `https://vitreum-dev.7x0.ir`
- `main` -> Production -> `https://vitreum.7x0.ir`

Current intended delivery:

- changes first integrate on `dev`;
- hosted GitHub Actions perform restore/build/test/typecheck/package/canonical artifact work;
- deployment server should not become a source-build/test machine;
- Development uses independent writable DB/session/browser/profile/event/provider callback state;
- only accepted `dev` state is promoted to `main`;
- Production remains stable/frozen while new work is qualified in Development.

Continuation must inspect the **actual** current `verify.yml` and GitHub evidence rather than assuming the intended delivery model is already implemented.

---

## 9. Credential/security authority — current owner decision

Recoverable **static product/provider credentials** may be stored only under `private/credentials/` in the private canonical repository. Credential values must never appear in Markdown, chat, ordinary logs, screenshots, fixtures or client-visible error text.

Approved recoverable static credential set:

- `private/credentials/cloudflare.owner`
- `private/credentials/instagram.vitreum_1`
- `private/credentials/instagram.vitreum_2`
- `private/credentials/instagram.vitreum_customer`
- `private/credentials/flame_trial_premium.json`
- `private/credentials/zernio.api_key`

Current state as of 2026-12-04 (P1-02.02 completed):

- All six approved static credentials plus `README.md` are committed under `private/credentials/` on both `dev` and `main`, with identical Git blobs.
- Developer Browser used the already-authenticated owner Google/Zernio session to create a new `Vitreum Canonical Recovery 2026-12-04` API key, captured without exposing its value. Read-only Zernio API `/v1/profiles` returned HTTP 200.
- Developer credential ID `zernio.api_key` references the private repository source file. Other Developer/runtime records remain operational mirrors.
- Existing Instagram accounts `vitreum_1` and `vitreum_2` were listed by the Zernio API with `isActive=True`; `vitreum_customer` was not in the connected-account list. No Instagram write actions were performed.
- `github.owner` bootstrap, browser/profile/session state, transient OAuth tokens, runtime keys, TLS origin keys and future AI credentials remain excluded.
- The saved Flame trial proxy credential is retained; trial expiry and present proxy reachability have NOT been retested. It is not a permanent owned IP.
- Git receipt: `dev` `5d1dd5c`; `main` `d9ca6c4` (credential-only cherry-pick, no product code promotion).

Owner decision 2026-12-04:

- **Codex/ChatGPT Connector/CodeRabbit/GitHub-App settings are owner-managed and outside ordinary Vitreum execution unless the owner explicitly reopens them.**

---

## 10. Current rewrite versus legacy reality

Do not confuse these:

### Clean rewrite currently implemented

A real but minimal foundation exists:

- ABP/.NET host;
- central correlation/UoW/audit pipeline;
- OpenTelemetry HTTP tracing;
- readiness;
- `/api/system/status`;
- canonical OpenAPI contract;
- React/HeroUI shell;
- one generated API client;
- TanStack Query;
- centralized API error normalization;
- top-level frontend Error Boundary;
- initial tests/lint/duplication enforcement.

### Not yet migrated broadly into rewrite

- durable Customer/Vitreum Identity/Tenant/PostgreSQL model;
- official Zernio lifecycle;
- Admin event/DM engine;
- real customer dashboard/onboarding;
- Developer Browser product integration;
- Advanced live-view second login;
- browser profile portability;
- most product-wide Coach/Knowledge/Booking/Content/Measure domains.

### Legacy/PoC role

Legacy/PoC is **behavioral evidence**. Migrate proven semantics, not old structure. Examples:

- the ~large FastAPI `poc/zernio_connection/app.py` is not the target architecture;
- giant embedded `ui.py` is not the target frontend;
- old separate Chrome/custom login PoCs are superseded;
- Admin/Zernio/browser tests contain valuable behavioral contracts that the rewrite should preserve where still current.

---

## 11. Completed onboarding deliverable — retained as evidence

The onboarding Turn completed on 2026-12-04 and produced one coherent synthesis before execution began. This section records the evidence coverage that was required; ordinary continuation does not create a parallel onboarding document or repeat the gate unless explicitly reopened.

The synthesis must include:

1. **Mission + Measures of Effectiveness** — what Vitreum is for and what business outcomes matter.
2. **Actor/external-system map**.
3. **Product-module/configuration matrix** — Admin/Coach/Content and valid combinations.
4. **Bounded-context/source-of-truth map**.
5. **Key end-to-end journeys/service blueprints** including nominal/degraded/failure paths.
6. **N²-style interface summary** for Admin/Coach/Content/shared contexts, explicitly marking absent/unresolved interfaces.
7. **Repository/code map** — rewrite vs legacy/PoC vs tests vs docs vs runtime/config.
8. **Implementation/evidence matrix** using the evidence labels from section 2.
9. **State ownership map** — backend durable state, frontend server/client state, provider state, browser/profile state, route state, credential authority.
10. **Error/trace/audit path** — backend, frontend, provider event/action and Advanced browser session.
11. **Environment/Git/CI/deployment map** from actual files/config, including any mismatch with intended authority.
12. **Security/credential boundary** without reading secret values.
13. **Rewrite-gap map** — what is migrated, partial, not migrated, superseded or deliberately open.
14. **Risk/trade-off summary** — architecture sensitivity points and immediate risks; do not reopen locked decisions without evidence.
15. **Exact current execution state** — query Shrimp for the present active execution task and use only the current task, never stale Handoff assumptions.

### Historical onboarding completion rule

The onboarding Turn was considered complete only after the model could explain the product from customer/business outcome down to bounded-context/state ownership and concrete code/test evidence **without relying on handoff prose alone**.

During that completed onboarding Turn, implementation, provider action, API-key retrieval, live Instagram action, deployment and broad refactor were intentionally excluded.

---

## 12. P1-02.04 — Rewrite truth audit and exact migration matrix — COMPLETED 2026-12-04 (Shrimp 97/100)

### 12.0 Prior governance completion receipt — P1-02.03

Shrimp task `3cacdaf7-f06a-453e-8e25-8c6007e7508f` completed at 94/100. Governance outcome: the remote repository has only `dev`/`main`; current authority files are synchronized across both branches; `verify.yml` automatically verifies pushes to `dev` and `main` and PRs to `main`; executable verification remains GitHub-hosted only.

Execution evidence:

1. `dev` candidate `a491942c7029cdef6b1e1f306a16d816799825fe` automatically triggered GitHub Actions run `47367871356` and passed backend, legacy and frontend verification.
2. `main` initially exposed an older workflow-condition divergence: push run `47368412532` triggered but all jobs skipped. `main` workflow was then aligned byte-for-byte with the accepted `dev` workflow in commit `655ae1c33c3bc06192eab2c5bf31a8771d632e69`.
3. Corrected `main` run `47368517926` executed real jobs. Backend restore succeeded, then build failed on pre-existing source drift: `Microsoft.OpenApi.Models` on `main` versus the already-fixed `Microsoft.OpenApi` on `dev` (dev history commit `8694ffc`). No product code was promoted in P1-02.03 to hide this defect.
4. Workflow, Handoff, Working Rules, Environment/Branching, Owner Security, QA inventory, Phase-1 roadmap and Shrimp task-state blobs were verified identical across `dev` and `main` before closure. The stale-marker scan found no current onboarding-only, temp-branch, old-credential or staged-key authority contradictions.
5. No local/server build/test path, private-ruleset workaround, temporary branch/worktree, extra repository, or Codex/CodeRabbit/GitHub-App change was introduced.

The `P1-02.03` next-task pointer was fulfilled: P1-02.04 was audited and closed in the subsequent owner Turn. Its findings on `main` source drift are retained in section 12.2 for the eventual relevant implementation/promotion gate.

### 12.1 Prior completion receipt — P1-02.02 credential normalization

Shrimp task `11f5e23e-0c6d-4b49-84a0-08e6b731c2c4` has completed its bounded credential recovery and normalization scope. Do not repeat this work unless new evidence demonstrates a credential problem.

Execution evidence:

1. The one bounded prior-key check found no immediately recoverable key in registered Developer credentials or the approved staging set; only an unusable historical encrypted artifact remained.
2. Developer Browser opened Zernio with the owner's existing Google session. Zernio existing keys were one-time visible only, so a new key named `Vitreum Canonical Recovery 2026-12-04` was created. No old keys were revoked.
3. The one-time value was saved directly through Developer Browser file-output into a local staging file, validated structurally without printing, and the temporary JSON was deleted. Read-only authenticated Zernio API `/v1/profiles` returned HTTP 200.
4. The approved six-file set and README exist in both private permanent branches. `dev`: `5d1dd5c`; `main`: `d9ca6c4`. Blob identity matched all six names. Only credential files were cherry-picked to `main`.
5. Developer credential registry now has `zernio.api_key` referencing the canonical repository path. Legacy `vitreum-zernio.service` remained running; no deployment/restart was needed for this credential storage task.
6. Zernio `/v1/accounts` returned `vitreum_1` and `vitreum_2` with `isActive=True`. This is account metadata, not a live Instagram action qualification. The third QA credential is stored but the third account was not listed as connected.
7. No Codex, ChatGPT Connector, CodeRabbit or GitHub-App settings were changed. The owner manages them independently. No new secret manager, encryption scheme, separate recovery repository, temporary branch or worktree was introduced.

P1-02.02, P1-02.03 and P1-02.04 are completed. This Turn performed an evidence-only audit and authority-document corrections, without implementation, hosted verification reruns, Zernio/Instagram calls, browser action or deployment. P1-02.05 is the sole next pending work package; it has not been started.

### 12.2 Canonical P1-02 rewrite truth and migration matrix — evidence audit 2026-12-04

**Evidence boundary.** This table describes the `dev` source at `8a642061080480342bf4e82e7c86a9267e719cda` and the existing tested legacy/PoC substrate, not a rewritten production service. `PROVEN_LEGACY` means source/tests or historical acceptance support the legacy behavior **only**, never that it has moved to .NET/React. Historical `LIVE_PROVEN` references are not new live tests. `MIGRATED` means present in the clean rewrite; `PARTIAL` means a real foundation exists but the named capability is incomplete; `NOT_MIGRATED` means no target implementation; `DELETE` means a superseded path that must not be transplanted. Disposition `RETAIN` keeps accepted rewrite code, `MIGRATE` ports required semantics or builds a missing capability in the named owner, `DELETE` retires obsolete paths after coverage/acceptance. All statuses are exclusive.

| P1-02 capability / work package | Status | Actual source of truth / evidence | Target rewrite owner | Disposition |
|---|---|---|---|---|
| Core host, readiness and status UI (`P1-02.05`) | MIGRATED | `backend/src/Vitreum.Host/{Program.cs,VitreumHostModule.cs,SystemStatusController.cs}`; `frontend/src/features/system/*`; `contracts/openapi.json`; CI dev run `47367871356` | Host/System + React/System | RETAIN — real system/status slice only |
| Canonical API/OpenAPI and dependency locks (`P1-02.05`) | PARTIAL | `contracts/openapi.json` exposes only `/api/system/status`; `backend/Directory.Build.props`, `Directory.Packages.props`, `frontend/package.json`, `.github/workflows/verify.yml`; no tracked NuGet/npm lock files | Platform/Contracts + Host + React/API | MIGRATE — capture hosted locks, retain one generated contract, exact SHA hosted gate |
| ABP error, correlation, OTel and frontend error boundary | PARTIAL | `VitreumHostModule.cs` ABP errors/correlation/UoW/audit/OTel; `frontend/src/api/{client.ts,errors.ts}`, `app/errors/AppErrorBoundary.tsx`; only status consumer | Platform/Diagnostics + React/API | MIGRATE — apply stable typed codes/trace to actual provider/background jobs as they arrive; no second pipeline |
| Vitreum customer and product identity (`P1-02.06`) | PROVEN_LEGACY | `poc/zernio_connection/app.py` `read_user`, `save_user`, local user indexes; `password_auth.py`; `tests/unit/test_zernio_connection_hardening.py` | Customer/Identity (.NET ABP) | MIGRATE — independent Vitreum identity, not Instagram identity |
| Session login/logout/rotation and owner access (`P1-02.06`) | PROVEN_LEGACY | `poc/zernio_connection/app.py` `new_session`, `rotate_authenticated_session`, `require_authenticated_session`, `/api/auth/*`; encrypted files | Identity/Session (.NET ABP) | MIGRATE — server-owned lifecycle, no old file session store |
| Tenant isolation and account->customer bindings (`P1-02.06/07`) | PROVEN_LEGACY | `poc/zernio_connection/app.py` `read_account_index`, `bind_identity_after_oauth`, `bind_account`; `tests/unit/test_zernio_connection_hardening.py` | Customer/Identity + Social/Zernio | MIGRATE — DB-enforced tenant/provider mapping; verify exact platform identity |
| PostgreSQL product state and EF Core (`P1-02.06`) | NOT_MIGRATED | `backend/src/Vitreum.Host/Vitreum.Host.csproj`, `backend/Directory.Packages.props` have no EF/Npgsql; `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md` chooses PostgreSQL18/EF10 | Platform/Persistence + owning bounded contexts | MIGRATE — durable customer/session/account/conversation tables and migrations only for live owners |
| Official Zernio OAuth/connect/reconnect/disconnect (`P1-02.07`) | PROVEN_LEGACY | `poc/zernio_connection/{app.py,zernio_client.py}` connect/callback/recovery/move/health; `tests/unit/test_zernio_connection_hardening.py`; historical live receipts | Social/Zernio Integration | MIGRATE — official provider auth, retain Vitreum customer identity on disconnect |
| Signed provider webhook verification (`P1-02.07/08`) | PROVEN_LEGACY | `poc/zernio_connection/app.py` `/api/zernio/webhook` HMAC SHA256 of raw bytes + constant-time comparison | Social/Zernio Ingress | MIGRATE — verify before dispatch, reject invalid signatures |
| Webhook event store, dedupe and tenant route (`P1-02.07/08`) | PROVEN_LEGACY | `poc/zernio_connection/app.py` `ensure_event_db`, `INSERT OR IGNORE`, account->tenant route, encrypted payload; `src/goose_video_studio/vitreum_admin/core.py` | Social Events + Conversation/PostgreSQL | MIGRATE — durable event/idempotency, explicit route/error ownership |
| Zernio inbound DM normalize / official outbound send (`P1-02.08`) | PROVEN_LEGACY | `src/goose_video_studio/vitreum_admin/zernio.py`; `tests/unit/test_vitreum_admin_zernio.py` event contract, SDK idempotency, fail-closed messageId | Admin + Social/Zernio Adapter | MIGRATE — typed event/send contract; no unsupported Instagram `replyTo` send option |
| Event-first Admin DM workflow, retry and audit (`P1-02.08`) | PROVEN_LEGACY | `src/goose_video_studio/vitreum_admin/core.py` `SQLiteAdminStore`, `AdminCore.process_next`; `tests/unit/test_vitreum_admin.py` durable reopen/dedupe/command replay | Admin + Conversation + Jobs/PostgreSQL | MIGRATE — event-first worker with stable command and retry ownership; replace SQLite store |
| Business Truth, style history, approval/escalation (`P1-02.08`) | PROVEN_LEGACY | `vitreum_admin/core.py` `business_truth`, `add_style_example`, `approve_candidate`, `escalate`; `tests/unit/test_vitreum_admin.py`; `test_vitreum_admin_live_runtime.py` | Knowledge/Business Truth + Human Escalation + Admin | MIGRATE — approved facts authoritative; unapproved candidates/low confidence never auto-send |
| QA deterministic reply model | DELETE | `poc/zernio_connection/admin_runtime.py` `QASafeResponseModel` explicitly acceptance-only; no final Coach/AI decision contract | Admin Model Port + later AI Runtime | DELETE — retain test fixtures/proof, not production answer logic |
| Actual React customer dashboard/auth/Zernio/Admin (`P1-02.09`) | NOT_MIGRATED | `frontend/src/app/App.tsx` renders only SystemStatusCard; PoC dashboard `poc/zernio_connection/{ui.py,app.py}` is legacy | React/features/{identity,social,admin} | MIGRATE — minimal real product journeys; remove old embedded UI once accepted |
| Generic browser profile and single-active-slot control (`P1-02.10`) | PROVEN_LEGACY | `src/goose_video_studio/vitreum_browser/controller.py`; `tests/unit/test_vitreum_browser_control.py` stable directory, switch, session-scoped binding | Browser policy/controller + Developer Browser adapter | MIGRATE — preserve generic policy; Developer Browser alone owns runtime |
| Separate Chrome, raw CDP and custom Instagram credential forms | DELETE | `poc/zernio_connection/{community_browser.py,community_browser_cdp.py,community_browser_ui.py}` login/OTP; historical `instagram_recovery_ui.py` used for PoC recovery UX | Browser adapter + React/live-view | DELETE — retire direct Chrome/CDP/password-entry UI after replacing; retain provider recovery semantics, not the UI |
| Durable profile save/restore test substrate (`P1-02.10/13`) | PROVEN_LEGACY | `poc/zernio_connection/community_browser.py` `ProfileVault`; `tests/unit/test_community_browser.py` simulated isolation/key portability; not live cross-host proof | Browser/Profile Lifecycle | MIGRATE — profile ownership/restore behavior without introducing unapproved recovery/encryption layers |
| Flame proxy adapter, route vault and isolated egress (`P1-02.10`) | PROVEN_LEGACY | `src/goose_video_studio/vitreum_browser/proxy_adapter.py`; `poc/instagram_connection/{route_vault.py,flame_route_runtime.py}`; `tests/unit/test_vitreum_proxy_adapter.py` and historical route qualification | Browser/SessionScopedRoute | MIGRATE — active-session-only proxy, native host traffic, fail-closed; trial validity currently unknown |
| Second Instagram login via real-page live view (`P1-02.11`) | NOT_MIGRATED | `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md` and owner decision; no equivalent backend/frontend implementation; PoC forms are superseded | Browser + React/Advanced Login | MIGRATE — show genuine `instagram.com` inside temporary Developer Browser live view, no owned credential/OTP form |
| Community planner, route gates, scheduler and dry-run | PROVEN_LEGACY | `src/goose_video_studio/vitreum_community/{coach.py,contracts.py,scheduler.py,dry_run.py}`; `tests/unit/test_vitreum_community.py`; `dry_run_only=True` | Coach Strategy + Community + Orchestrator | MIGRATE — only measured policy/queue semantics; do not treat simulation as final Coach |
| Real Community browser actuator, read-back and allowed writes (`P1-02.10/15`) | NOT_MIGRATED | No rewrite actuator; legacy `SimulatedCommunityCoach` never executes social writes; owner permits writes only by later separate authorization | Community Actuator + Browser policy | MIGRATE — deterministic action intent, safety gates and read-back when authorized |
| Development/Production state, webhook and callback isolation (`P1-02.12`) | PARTIAL | `poc/zernio_connection/app.py` environment checks; `tests/unit/test_zernio_connection_hardening.py`; `.developer/PROJECT_POLICY.md`; rewrite has no env-specific customer DB/webhook path | Platform/Environment + Social/Callbacks | MIGRATE — independent writable state and fail-fast public-base validation in rewrite |
| Hosted verify and artifact-to-Development deployment (`P1-02.12`) | PARTIAL | `.github/workflows/verify.yml` dev/main verify; dev run `47367871356` green; no evidence of rewritten Development artifact activation/updater/live acceptance | Platform/Delivery + canonical target updater | MIGRATE — verified exact SHA -> one hosted artifact -> isolated Dev, no server builds |
| Real cross-host profile continuity (`P1-02.13`) | NOT_MIGRATED | `ProfileVault` mocked/unit evidence only; no replacement-host acceptance proof; Browser contract requires portability | Browser/Profile + Runtime | MIGRATE — real replacement-host restore and account/session continuity test |
| Rewritten `vitreum_1` read-only qualification (`P1-02.14`) | NOT_MIGRATED | `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`; Zernio API previously listed `vitreum_1` active; no rewritten Advanced path read-only test | Community QA + Browser | MIGRATE — explicit route/identity/session/restriction evidence, no social writes |
| Owner-authorized single controlled write (`P1-02.15`) | NOT_MIGRATED | Shrimp work package pending; no authorization/test receipt for rewritten actuator | Community QA + Policy/Approval | MIGRATE — separate owner permission and measured single write/read-back only |
| Five-customer calibrated Community interaction (`P1-02.16`) | NOT_MIGRATED | Legacy scheduler/simulated data cannot prove live multi-customer throughput; no rewritten batch acceptance | Coach/Community + Measure | MIGRATE — metrics from 5 customers, correct tenant/profile/route isolation |
| Accepted dev -> main promotion and Production activation (`P1-02.17`) | PARTIAL | Git branches/CI configured; `main` run `47368517926` failed old `Microsoft.OpenApi.Models` source; no accepted rewrite release artifact/promoted live proof | Platform/Delivery + Release | MIGRATE — promote only Development-accepted integrated source/artifact; reconcile main drift at proper gate |

**Source-of-truth allocation:** Vitreum identity, tenant/session bindings, conversations, approvals, action intents and audited business state -> Vitreum-owned PostgreSQL/ABP modules; Zernio accounts/tokens/social delivery -> Zernio provider with Vitreum-owned references; browser cookies/logged-in state -> customer Chrome profile managed through the single Developer Browser runtime; approved Business Truth -> Knowledge owner; external availability/booking confirmation -> deterministic Booking/Commerce source, not model output. `TanStack Query` owns remote frontend server state, Router owns URL state when added, Zustand owns only actual shared client workflow state when it has a consumer, and local React owns local UI state.

**Current dependency/contract drift:** `frontend/package.json` pins React 19.3.1, HeroUI 3.2.8, TanStack Query 5.108.4, Vite 8.4.1 and TypeScript **5.9.3** versus locked TypeScript **7.x**. React Router 8 and Zustand 5 are not installed and must not be added without their first real consumer. Backend references ABP 10.7.1 and OTel 1.21.0 but no EF Core/Npgsql despite lock for PostgreSQL 18/EF Core 10. No tracked `frontend/package-lock.json` or `backend/**/packages.lock.json`; `contracts/openapi.json` has only `GET /api/system/status`. These are P1-02.05 inputs, not evidence of an implemented product. `main` retains the older `Microsoft.OpenApi.Models` import and failed CI run `47368517926`, while `dev` passed hosted run `47367871356`. Do not promote source just to mask that drift.

**Provider-contract caution for `P1-02.07`:** `tests/unit/test_zernio_connection_hardening.py` verifies the current SDK `get_connect_url` signature and explicitly asserts the legacy PoC does **not** pass `oauth_app_id`, `force_reauth`, `expected_platform_user_id` or `expected_username` as SDK arguments; instead `poc/zernio_connection/app.py` enforces expected platform identity after callback and via local mapping. Older provider prose suggesting these SDK flags may be stale. Reconfirm the official supported SDK/request shape during migration; never weaken identity guards or blindly copy old documentation.

**Do not copy obsolete structure:** Retire the monolithic FastAPI app and giant embedded dashboard after each replacement is accepted; migrate provider/identity/DM contracts and tests, not Python framework state, duplicate SQLite/file stores, a second Chrome launcher, raw CDP, direct Instagram login/OTP widgets, outdated custom credential encryption or simulated QA model. Preserve existing legacy files as evidence until replacement qualification proves safe deletion; cleanup belongs to the corresponding migration task, not this audit. No provider account/session/browser, server or GitHub configuration was changed during this evidence audit.

**Exact input/output sequence for next task `P1-02.05` (not started):** Input: this matrix, `.developer/PROJECT_POLICY.md`, `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`, `backend/Directory.Build.props`, `backend/Directory.Packages.props`, `frontend/package.json`, `contracts/openapi.json`, `.github/workflows/verify.yml` and the prior dev hosted verification receipt. Output: tracked NuGet/npm locks obtained from existing GitHub-hosted artifacts (not local/server package execution), one canonical backend-generated OpenAPI contract equal to the committed copy, explicit evidence-based supported TypeScript/dependency-version decision, and one exact-SHA green full GitHub-hosted `dev` verify. No unconsumed Router/Zustand/EF modules, speculative ABP assembly, source deployment, Instagram test or product migration inside P1-02.05. P1-02.06+ consume their corresponding rows in task order.

**Audit verification:** source inventory, representative code/test cases, package manifests, lock/contract inventory, committed CI workflow, dev/main diff, Shrimp chain and read-only runtime service status were inspected. Tests were **not executed** in this task; prior CI receipts are historical provenance. Do not claim a migrated customer, provider, Admin or browser workflow until its rewrite code and hosted/live acceptance exist.

---

## 13. Subsequent serialized roadmap — context only, do not jump ahead

With P1-02.04 now closed, the existing Shrimp chain continues one dependency-ready work package per new owner Turn:

- P1-02.03 — GitHub delivery and authority normalization — **COMPLETED 2026-12-04**;
- P1-02.04 — evidence-only rewrite truth audit / migration matrix — **COMPLETED 2026-12-04**;
- P1-02.05 — rewrite foundation closure / locks / contract / exact hosted baseline;
- P1-02.06 — Customer / Identity / session / tenant / PostgreSQL;
- P1-02.07 — official Zernio connection lifecycle;
- P1-02.08 — Admin Core event-first DM behavior;
- P1-02.09 — React product shell;
- P1-02.10 — Developer Browser + durable profile + session-scoped Flame route;
- P1-02.11 — real-Instagram Advanced live-view authentication;
- P1-02.12 — isolated Development deployment;
- P1-02.13 — profile continuity / cross-host restore;
- P1-02.14 — `vitreum_1` read-only qualification;
- P1-02.15 — one separately owner-authorized Community write benchmark;
- P1-02.16 — measured 5-customer calibration without speculative infrastructure;
- P1-02.17 — accepted `dev` -> `main` promotion.

Then Phase 1 proceeds serially through Coach, Business Truth/Booking, Reels/Story, Measurement, Production Platform/AI Runtime, Onboarding/Operational Readiness and Final Pilot/Release as already represented in Shrimp.

Do not jump ahead of the current Shrimp task. Completed work stays closed unless concrete new evidence demonstrates a defect.

---

## 14. Current scope prohibitions

Do not spend time on these unless a concrete current task explicitly reopens them:

- Codex/ChatGPT Connector/GitHub-App settings — owner-managed now;
- old Android/provider/browser matrices;
- a second Chrome/runtime;
- custom Vitreum Instagram username/password/OTP forms;
- host-wide proxying;
- A/B login experiments;
- browser pool;
- interactive-session queue;
- per-customer dedicated IP;
- Redis/Kafka/workflow engine/microservices without measured need;
- speculative vector/graph infrastructure;
- 5-customer simulation before its scheduled gate;
- live Instagram retest/write before the rewritten path reaches its gates;
- copying old FastAPI/embedded-HTML structure into the clean rewrite;
- adding abstraction/layer/dependency “for later”.

---

## 15. Read order for the onboarding Turn

Do not only read documents; use this as a navigation order and validate each layer against code/tests/runtime/history.

### Repository/workflow authority

1. `.developer/PROJECT_POLICY.md`
2. current Shrimp task/detail + pending graph
3. `HANDOFF_CURRENT.md`
4. `VITREUM_PROJECT_WORKING_RULES.md`
5. `VITREUM_ENVIRONMENTS_AND_BRANCHING_2026-12-03.md`
6. `.github/workflows/verify.yml`
7. recent Git history

### Whole-product/business/domain authority

8. `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md`
9. `VITREUM_WHOLE_PRODUCT_OPERATING_CONCEPT_RESEARCH.md`
10. `VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md`
11. `VITREUM_PRODUCT_GAP_REGISTER.md`
12. `VITREUM_PHASE1_FIRST_RELEASE_ROADMAP_2026-12-02.md`

### Locked technical architecture / provider / browser

13. `VITREUM_ARCHITECTURE_LOCK_2026-12-03.md`
14. `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md`
15. `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`
16. `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md`
17. `VITREUM_OWNER_SECURITY_AND_VISIBILITY_2026-12-03.md`
18. `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`
19. `VITREUM_FLAMEPROXIES_PROVIDER_REFERENCE_2026-12-01.md`

### Code/test evidence

20. clean rewrite files in `backend/`, `frontend/src/`, `contracts/`;
21. Admin evidence in `src/goose_video_studio/vitreum_admin/` + related tests;
22. browser/proxy evidence in `src/goose_video_studio/vitreum_browser/`, `poc/instagram_connection/route_vault.py`, `flame_route_runtime.py` + related tests;
23. current Zernio acceptance implementation in `poc/zernio_connection/` + hardening tests;
24. relevant runtime/service config and Git history without exposing secrets.

The exact file list in section 4 is the minimum evidence set, not a limit. Follow references when a claim materially depends on another source.

---

## 16. Definition of successful continuation

A new chat has correctly continued Vitreum only if it:

- completes the onboarding gate before execution;
- understands the customer/business mission, not just the codebase;
- distinguishes product modules, bounded contexts, implementation components and external providers;
- distinguishes locked decisions from evidence, hypotheses, legacy PoC and open gaps;
- understands state/source-of-truth ownership and the end-to-end customer/service flows;
- understands the clean rewrite versus legacy evidence boundary;
- keeps the locked .NET/ABP + React architecture and zero-redundancy invariant;
- treats Developer Browser as the current browser runtime and real-Instagram live view as the second-login UX;
- treats Zernio as official transport rather than product identity/truth;
- does not waste time on Codex/GitHub-App settings unless owner reopens them;
- recognizes the completed 2026-12-04 Zernio credential recovery and does not repeat it without new evidence;
- reads current Shrimp state each Turn and executes only the next dependency-ready task instead of relying on a stale task ID;
- never prints secret values.
