# Paste-ready prompt for the worker agent

You are the implementation owner for Shrimp task `8627fb2d-5c80-43aa-b39f-12b0833f0bb3`: **P1-04.4 — Implement latest Zernio REST API v2 for Instagram**.

Work only on branch:

`task/p1-04-4-zernio-instagram-v2`

This branch was created directly from `dev` and already contains the complete P1-04.3 Zernio research. Never work on `dev`, never merge, and never deploy.

Before any meaningful code mutation, complete Vitreum's mandatory onboarding gate exactly as defined in `.developer/PROJECT_POLICY.md` and `VITREUM_PROJECT_REFERENCE.md` §23. Personally inspect current source, tests, configuration, task flow, provider boundaries, durable state, CI/verification, failure/recovery and tenant isolation. Do not treat documents or this prompt as sufficient onboarding.

Authority read order:
1. `VITREUM_PROJECT_REFERENCE.md`
2. `.developer/PROJECT_POLICY.md` + injected GitRules
3. `HANDOFF_CURRENT.md`
4. live Shrimp task `8627fb2d-5c80-43aa-b39f-12b0833f0bb3`
5. relevant architecture/ADR/supporting docs
6. current source/tests/config/Git/hosted evidence
7. external current provider research when needed

Then read every artifact under `research/p1-04-3-zernio-capabilities/`. Treat them as baseline evidence, not timeless truth. Refresh the current official Zernio v2 OpenAPI from `https://zernio.com/openapi-v2.json`, current docs, changelog, webhook docs and rate-limit docs. Record the exact OpenAPI version and SHA-256 you implement against.

Your goal is to implement **all Zernio REST API v2 capabilities relevant to Vitreum's Instagram account operating plane**, and no unrelated Zernio domains.

First create an evidence-backed `research/p1-04-4-zernio-instagram-v2/INSTAGRAM_V2_ONBOARDING_GAP_REPORT.md` mapping current Vitreum -> current Zernio v2 -> gaps -> implementation/migration/retain decision. Analyze connection/OAuth/hosted connect, account health/capabilities/settings, media/posts, inbox/history/send, comments/private replies/moderation, mentions/stories/referrals/reactions, Instagram automation primitives, analytics, external posts, webhooks/events and provider observability. Continue implementation after the report; do not stop for confirmation unless a real owner/security/billing decision is required.

Production runtime must use direct REST API v2 or an internal typed client generated/maintained from the current v2 contract. CLI and MCP are research/operator tooling only and must not be production transport. Migrate any Instagram runtime path still using v1/legacy/CLI. Do not leak generated provider DTOs into Vitreum domain contracts.

Use event-driven processing. Preserve signed raw-body webhook verification, durable persistence, provider-event dedupe, tenant resolution and fast 2xx acknowledgement. Process downstream restart-safely. Historical/bootstrap/replayed messages must never trigger historical auto-replies. Duplicate/redelivered events must never cause duplicate external actions.

Implement a hierarchical request limiter:
- configurable default **60 requests/minute per Vitreum tenant/customer**, fixed regardless of how many total customers Vitreum has;
- centrally configurable and capable of future per-tenant override;
- plus provider/workspace/global protection that dynamically honors current Zernio `X-RateLimit-*` headers, `Retry-After` and endpoint/provider limits;
- fair scheduling so one tenant cannot starve others;
- correct across the actual deployment topology; do not silently rely on a per-process limiter if multiple instances can oversubscribe provider headroom.

Vitreum owns durable command idempotency. Use stable Zernio Idempotency-Key values for writes. Honor retryability and Retry-After. Never blindly replay ambiguous writes; query outcome/state first. Keep cursor pagination opaque and bounded.

Add structured observability for operationId, requestId, status/error/retryability, providerError where safe, latency, retries, rate remaining/reset/retry-after, tenant/provider/event/command correlations, without logging secrets.

Add comprehensive tests for current v2 contracts, auth/config, 60-rpm tenant limiting, config overrides, fairness/global clamp, 429/503/network failure, idempotency/ambiguous writes, cursor pagination, signed webhooks, duplicate/replay/history suppression, wrong tenant, disconnect/health and no duplicate outbound action. Only use read-only live compatibility smoke tests when safe existing credentials permit it.

Do not implement unrelated Ads, Commerce, Creator, Phone/SMS/RCS/iMessage/WhatsApp, generic CRM/calendar/email/billing, or generic CLI/MCP runtime. If a cross-domain operation is genuinely required for Instagram, document why.

Use Shrimp as the single task authority. Retrieve/execute the assigned task before implementation and update it with actual evidence. At completion, run the project drift check, update the gap report, commit/publish only this branch, and report exact HEAD SHA plus verification evidence and remaining risks. Do not merge to dev and do not deploy.
