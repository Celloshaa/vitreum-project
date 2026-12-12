# Vitreum Phase 1 First-Release Roadmap — 2026-12-02

Status: **CURRENT Phase 1 first-release roadmap authority**
Updated: 2026-12-04

This document defines the headline path to the first customer-deliverable Vitreum release. It does not replace detailed architecture authorities; it links them. Shrimp remains the canonical execution/task-state authority.

Current delivery/governance authority comes from `.developer/PROJECT_POLICY.md`, `HANDOFF_CURRENT.md`, and current Shrimp state. This capability roadmap does not override the permanent `dev`/`main` branch model, Development/Production mapping, credential authority, or one-task-at-a-time execution order.

## Phase 1 release definition

The first release must deliver a usable Vitreum built around:

1. official Instagram transport and identity;
2. Admin Core for real customer conversations and authorized social operations;
3. a separately qualified advanced Community interaction path for the few required actions not reliably available through the official provider;
4. an operational Phase-1 Coach focused on social/community growth;
5. practical Content/Reels capability plus Story support;
6. shared knowledge, measurement, durable state, security, AI/runtime and production operations sufficient for a pilot.

## Headline roadmap and current status

**P1-02 source-backed rewrite status (2026-12-04):** The canonical per-capability matrix is `HANDOFF_CURRENT.md` section 12.2. Previous `LIVE_PROVEN` receipts for Zernio, Vitreum identity and Admin describe accepted **legacy/PoC** behavior only, not migration to the current ABP/React rewrite. The rewrite currently implements only the system/status vertical slice. No customer, Zernio, Admin or Advanced Browser product flow has been migrated.

| # | Phase 1 capability | Current status |
|---|---|---|
| 1 | Zernio official Instagram/social transport | **PROVEN_LEGACY** — accepted provider PoC; not migrated into rewrite |
| 2 | Vitreum login, identity, sessions and tenant isolation | **PROVEN_LEGACY** — identity/session PoC; not migrated into rewrite |
| 3 | Admin Core realtime DM intelligence | **PROVEN_LEGACY** — accepted event-first PoC; not migrated into rewrite |
| 4 | Advanced Community login/session + browser/proxy actuator | **NOT_MIGRATED** — legacy profile/proxy tests only; no rewrite integration |
| 5 | Measured multi-customer Community interaction simulation | **NOT_MIGRATED** — no rewritten live/calibration acceptance |
| 6 | Real Phase-1 Social Interaction Coach | **OPEN; current Coach is test scaffolding only** |
| 7 | Business Truth / Knowledge / RAG | **OPEN shared product foundation** |
| 8 | Conversation escalation + booking/business-operation truth | **OPEN shared product foundation** |
| 9 | Reels Studio practical editor/production path | **PARTIALLY BUILT / qualification and product integration remain** |
| 10 | Phase-1 Story production path | **OPEN implementation task; reusable coordinator code exists** |
| 11 | Measurement / attribution | **OPEN** |
| 12 | Production data/storage/jobs/queue/secrets/retention | **OPEN** |
| 13 | AI runtime/model/provider allocation by capability | **OPEN; must be benchmark-driven** |
| 14 | Customer onboarding / product UI / approvals | **OPEN** |
| 15 | Cost / security / legal / reliability / packaging | **OPEN** |
| 16 | Final multi-tenant pilot and production release | **OPEN** |

---

# Item 1 — Zernio official transport

**Outcome:** Vitreum has one selected official Instagram transport for connection, lifecycle, DM, comments, publishing, Stories/Reels, analytics and signed events.

**Status:** **PROVEN_LEGACY**. Historic Zernio provider/SDK and live acceptance receipts remain valid for PoC behavior; `backend/` has no rewritten Social/Zernio integration. Do not infer product migration from this completed provider-selection history.

## Authority documents

- `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md`
- `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`
- `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`
- `ZERNIO_KNOWLEDGE/notes/FEATURE_PARITY_DECISION.md`
- `ZERNIO_KNOWLEDGE/notes/PRODUCTION_SECURITY_DATA_POLICY.md`

## Evidence / code artifacts

- `poc/zernio_connection/`
- `src/goose_video_studio/vitreum_admin/zernio.py`
- `tests/unit/test_vitreum_admin_zernio.py`
- `tests/unit/test_vitreum_admin_live_runtime.py`
- `tests/unit/test_vitreum_admin.py`

## Shrimp receipts

- `7bd150ab-e106-4d03-9711-76980bf266f3` — Phase 1C provider freeze — **completed**
- `1a0d5fb8-b9f4-4462-9cac-6a776d7870e3` — Zernio feature parity — **completed**
- `52fd7d0c-15e5-45fa-8b34-4fc16c46e600` — final provider authority — **completed**
- `f46380c4-4b7c-48ac-99ac-8b4d9822fcac` — production unknowns closure — **completed**

---

# Item 2 — Vitreum login / identity / tenant isolation

**Outcome:** product identity is separate from provider connection; logout does not disconnect Instagram; disconnect does not delete the Vitreum user; tenants and provider accounts cannot leak across customers.

**Status:** **PROVEN_LEGACY**. Vitreum identity, session rotation, tenant/account binding and guarded reconnect exist in `poc/zernio_connection/app.py`; no Customer/Identity/Session/PostgreSQL module is yet migrated to ABP.

## Authority documents

- `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`
- `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md`
- `ZERNIO_KNOWLEDGE/notes/ZERNIO_MULTI_CHANNEL_MAP.md`
- `ZERNIO_KNOWLEDGE/notes/PRODUCTION_SECURITY_DATA_POLICY.md`

## Evidence / code artifacts

- `poc/zernio_connection/admin_runtime.py`
- `poc/zernio_connection/app.py`
- `tests/unit/test_vitreum_admin_live_runtime.py`
- current QA credential authority: `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md` and `private/credentials/instagram.vitreum_1`, `instagram.vitreum_2`, `instagram.vitreum_customer` in the private canonical repository; Developer records are operational mirrors. The Flame trial credential is separately retained as `private/credentials/flame_trial_premium.json`.

## Shrimp receipts

- `2df983c4-cd18-4478-9b34-39b692151bb9` — universal provider/auth contract — **completed**
- `8992de09-219c-4b97-9610-608ee5ab044d` — account-one auth lifecycle — **completed / LIVE_PROVEN**
- `9a26de03-2190-4716-9436-e8271bca4653` — second-account isolation — **completed / LIVE_PROVEN**
- `4b1936c8-02ed-4c38-8532-059283e088de` — temporary login fallback decision — **completed**

---

# Item 3 — Admin Core realtime DM intelligence

**Outcome:** a real inbound Instagram DM can be routed to the correct tenant, grounded in customer knowledge/context, replied to or escalated, with durable/event-first behavior.

**Status:** **PROVEN_LEGACY**. The older FastAPI/SQLite Admin/Zernio slice and historical live acceptance are evidence, not a migrated ABP Admin module; event storage, approved truth, retries and escalation still require target migration.

## Authority documents

- `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md`
- `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`
- `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md`

## Evidence / code artifacts

- `src/goose_video_studio/vitreum_admin/`
- `poc/zernio_connection/`
- `tests/unit/test_vitreum_admin.py`
- `tests/unit/test_vitreum_admin_live_runtime.py`
- `tests/unit/test_vitreum_admin_zernio.py`

## Shrimp receipt

- `e1ef3922-4b63-4947-9685-666fe6e55fa5` — Phase 1G Admin Core realtime DM intelligence — **completed / LIVE_PROVEN**

---

# Item 4 — Advanced Community login/session + browser/proxy actuator

**Outcome:** in the dashboard the customer first connects Instagram through Zernio as the official provider connection. If Advanced Community interaction is enabled, the customer then performs a separate Instagram authentication into one durable Chrome profile. Developer Browser is the current browser runtime; no second Chrome is part of the current architecture. Vitreum persists/restores that customer profile and later uses it only for the missing Community actions behind deterministic policy, queueing, account-health gates and read-back. The current purchased/shared route is reused across customer sessions but is bound only to the active logical Advanced browser session, never host-wide; per-customer routing is optional later if evidence requires it.

**Status:** **IN PROGRESS.**

This is separate from Zernio. Zernio remains the official transport for everything it supports.

## Current components already prepared

### A. Generic browser/profile control — current authority

Authority:
- `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md`

Code/evidence:
- `src/goose_video_studio/vitreum_browser/controller.py`
- `src/goose_video_studio/vitreum_browser/__init__.py`
- `tests/unit/test_vitreum_browser_control.py`
- `poc/zernio_connection/community_browser.py` (`ProfileVault` evidence)

Current architecture:
- customer enters the Vitreum dashboard and connects Instagram officially through Zernio first;
- Advanced Community is a separate optional browser authentication, not a replacement for Zernio;
- Developer Browser is the current development/test Chrome runtime on the co-located Developer+Vitreum host; no second Chrome is current authority;
- Vitreum owns the generic profile/session/control policy and must not hard-code Developer-specific behavior;
- one logical Chrome profile belongs to each customer;
- profiles are persisted while inactive and switched into the active browser runtime as needed;
- normal stop/start/profile switching should not require re-login while the Instagram session remains valid;
- durable customer profile portability to a compatible replacement host remains a requirement and is **not yet proven**; historical `ProfileVault` encryption tests do not authorize another unrequested encryption/recovery layer;
- the same purchased/shared route may be reused across customer sessions, but Vitreum scopes it only to the active Advanced browser session/profile; host and unrelated browser traffic remain native.

### B. QA account/session authority

- `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`
- canonical recoverable Flame trial record: `private/credentials/flame_trial_premium.json`; the three QA credentials are separately stored under `private/credentials/instagram.*`. Old encrypted PoC bundles are historical artifacts, not current credential authority.

The active first qualification account remains `vitreum_1` unless the owner explicitly changes allocation.

### C. Previous route qualification evidence

- `VITREUM_WP1_ROUTE_QUALIFICATION_RUNBOOK_2026-11-30.md`
- `HANDOFF_CURRENT.md`

Historical qualified route:
- `owner_vless_test_route_1`
- browser-local Xray adapter
- observed exit during qualification: `104.28.219.196`
- credentials intentionally absent from Git/docs

This remains evidence that the Chrome/profile/route architecture works. It is not a purchased/dedicated production ISP route.

### D. FlameProxies trial route — historical qualification; current validity unverified

Provider authority:
- `VITREUM_FLAMEPROXIES_PROVIDER_REFERENCE_2026-12-01.md`
- `VITREUM_PROXY_PROVIDER_ACCOUNT_STATE_2026-11-30.md`

Historical qualification evidence from November/December 2026 (not proof of current trial validity):
- Premium Residential free trial was active during the recorded qualification; it may now be expired and has **not** been rechecked in this audit;
- Standard pool was tested first and rejected after repeated provider-side HTTPS CONNECT `upstream_err`;
- working route: **US / Sticky / Performance / HTTP-S / 1440 minutes / quantity 1**;
- route id `flame_trial_premium` now has its approved recoverable record under `private/credentials/flame_trial_premium.json`; old encrypted route-only bundle references are superseded;
- Vitreum-owned adapter is implemented in `src/goose_video_studio/vitreum_browser/proxy_adapter.py` with runtime launcher `poc/instagram_connection/flame_route_runtime.py`;
- historical local endpoint: `http://127.0.0.1:1807` (not evidence of a currently live route or integrated rewrite);
- neutral qualification: direct host `13.140.199.254`; three proxied HTTPS requests `37.20.217.82`; direct host unchanged; fail-closed passed.

Important product distinction:
- Premium Residential Sticky is useful current route/adaptor evidence;
- it is **not** part of the durable customer identity contract;
- the same purchased/shared route may serve multiple customer sessions initially;
- route application is session-scoped to the active Advanced browser session/profile, never host-wide;
- a dedicated/static IP per customer is **not a current requirement** and should be introduced only if measured safety/continuity evidence later justifies it.

### E. Second-login presentation — decided

Advanced Community uses a short-lived interactive live view of the customer's Developer Browser session showing the real `instagram.com` page. The customer enters credentials/challenges directly into Instagram. Vitreum must not own duplicate username/password/OTP forms, mirror Instagram HTML, or use a direct Instagram iframe. After exact-account verification, close the viewer and persist the durable customer profile. The live-view transport implementation is chosen during the rewrite and must be the minimum needed to preserve this UX.

## Exact secret-safe usage pattern for the Flame trial

The Vitreum Chrome controller does **not** accept credentials in Chrome command-line proxy arguments.

Use this boundary:

```text
Flame generated Premium Residential credentials
        ↓  secure runtime secret only
local credential-aware proxy adapter
        ↓  loopback HTTP/SOCKS endpoint without credentials in Chrome args
ChromeController ProxyBinding
        ↓
persistent vitreum_1 Chrome profile
        ↓
verify actual browser exit + account identity + account health
```

Required rules:
1. retrieve the generated Flame proxy line only from the authenticated provider/secret path;
2. use approved recoverable static Flame credentials only from `private/credentials/flame_trial_premium.json` or a required operational mirror; never print/log values or duplicate them elsewhere;
3. adapter authenticates to Flame upstream and exposes a local loopback endpoint to Chrome;
4. `ChromeController` receives only the credential-free local endpoint;
5. verify browser exit before any Instagram request;
6. host networking must remain direct;
7. keep the same persistent Chrome profile;
8. stop on route change, login ambiguity, challenge/checkpoint, restriction, recovery flow or wrong account;
9. first account step is read-only health/session qualification;
10. only after that evidence may a separately authorized controlled write benchmark begin.

## Official Flame references

The provider authority records authenticated dashboard inspection and public documentation. Current public documentation was rechecked on 2026-12-02 and confirms:
- Premium Residential is intended for stricter targets including social platforms;
- rotating or sticky sessions are supported;
- sticky can hold one exit up to 24 hours;
- HTTP/S and SOCKS5 are supported;
- Residential/Premium use the Flame gateway and authenticated username/package/session configuration;
- Static Residential/ISP is the dedicated/fixed product class.

Canonical repository record:
- `VITREUM_FLAMEPROXIES_PROVIDER_REFERENCE_2026-12-01.md` §2, §5, §6, §8, §12–14.

## Item-4 Shrimp authority

Current active epic:
- `f9e12c70-ec58-4376-99c4-5fbcaa7d29ad` — **P1-02 — Rewrite, Advanced Community actuator, qualification and calibration**.

The current execution source of truth is Shrimp and the completed 2026-12-04 P1-02.04 audit matrix in `HANDOFF_CURRENT.md` section 12.2. P1-02.04 is **COMPLETED**; the next unstarted work package is P1-02.05 lock/contract/hosted baseline, followed in separate owner Turns by .06 Customer/Identity/PostgreSQL, .07 Zernio lifecycle, .08 Admin, .09 React dashboard, .10 Developer Browser/profile/session-bound Flame, .11 real Instagram live view, .12 isolated Development deployment, .13 cross-host profile restore, .14 `vitreum_1` read-only qualification, .15 one separately owner-authorized write, .16 measured 5-customer calibration, and finally .17 accepted dev->main promotion. Do not repeat architecture selection, run Instagram qualification prematurely, create a second Chrome, add new credential controls or skip task order.

---

# Phase 1 task hierarchy rule

Shrimp should contain a small number of **large Phase 1 epics**. Each epic owns detailed work packages, acceptance gates and references. Completed historical qualification tasks remain preserved as evidence and are not recreated.

Recommended epic sequence:

1. **P1-01 Official Social + Identity + Admin Baseline** — evidence/history only; already completed.
2. **P1-02 Advanced Community Actuator + 5-Customer Calibration**
3. **P1-03 Real Phase-1 Social Interaction Coach**
4. **P1-04 Knowledge + Conversation + Booking Foundations**
5. **P1-05 Reels Studio + Story Productization**
6. **P1-06 Measurement + Learning Loop**
7. **P1-07 Production Platform + AI Runtime**
8. **P1-08 Onboarding + Commercial/Operational Readiness**
9. **P1-09 Final Pilot + Release**

The active execution critical path begins at **P1-02**.
