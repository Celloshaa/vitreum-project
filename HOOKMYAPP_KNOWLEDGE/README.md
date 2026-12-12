# HookMyApp Knowledge Base — Start Here

Updated: 2026-10-01

This directory is the durable local evidence base for Vitreum's HookMyApp evaluation. It contains official-source snapshots, generated indexes, experiment notes, and non-secret live evidence.

## New-agent read order

Start outside this directory with:

1. `../VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`
   - neutral review of product fit, OAuth alternatives, white-label evidence/conflicts, and Admin/Coach/Studio coverage.

2. `../VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md`
   - handoff for an agent that must re-verify the evidence independently and must not inherit a predetermined conclusion.

3. `../HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`
   - consolidated technical + product + business report;
   - explains what we think we learned, how we implemented it, what failed, what changed, pricing/Actions, per-customer COGS, and open questions;
   - deliberately avoids treating current conclusions as immutable.

4. `notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md`
   - description of the current implementation for signup/login, workspaces, connection events, inbound webhooks, session isolation, disconnect and logging; the internal first-hop branding workaround is now explicitly under review because support evidence classified it as unsupported.

5. `indexes/BILLING_ACTION_INDEX.md`
   - plan prices, Action ledger, live deltas, cost-allocation examples, unresolved top-up economics.

6. `../HOOKMYAPP_CAPABILITY_MAP.md`
   - provider capability inventory and historical live proofs.

7. `../HOOKMYAPP_SURFACE_GAPS.md`
   - current acceptance/commercial gaps plus historical gap detail.

8. `../HOOKMYAPP_DISCOVERY_HANDOFF.md`
   - chronology/provenance. Read its 2026-10-01 header before older sections.

## Evidence classes

When answering from this repository, preserve the evidence level:

- `DOCUMENTED`: official HookMyApp docs / Agent Skill.
- `OPENAPI`: official OpenAPI surface.
- `CLI_CONFIRMED`: official CLI source/help/tests.
- `MCP_CONFIRMED`: official HookMyApp MCP surface.
- `GITHUB_CONFIRMED`: official source/tests.
- `LIVE_PROVEN`: successful real-account execution.
- `CONTROLLED_QA`: verified in our runtime with controlled browser/event tests, not necessarily the final real Instagram Allow.
- `HISTORICAL_SUPPORT`: older support evidence stored locally; do not contact Support again without explicit product-owner permission.
- `DERIVED`: our arithmetic/COGS allocation, not a vendor tariff.
- `WORKING_HYPOTHESIS`: plausible interpretation needing re-check.
- `OPEN`: unresolved.

Do not upgrade a lower evidence class merely because an older handoff phrases it confidently.

## Current test accounts

Operational authority: `../INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`.

Only `vitreum_1` and `vitreum_2` are current for new live tests. Historical account aliases in old evidence are not current login targets. Credentials remain only in the encrypted vault and the current accounts have no email login/recovery path.

## Current connection status

Historical real-account tests proved broad Instagram Admin transport and representative publishing/billing behavior.

The latest customer signup implementation was rebuilt after several architecture experiments. Current code uses:
- explicit HookMyApp customer workspace;
- targeted SaaS onboarding link;
- organization-level message destination;
- attempt-specific signed connection result;
- exact Vitreum user -> workspace -> channel mapping;
- no shared customer workspace;
- no own/team CLI OAuth for Vitreum end customers;
- an internal first-hop branding workaround to skip the initial HookMyApp relay page.

Important: historical support evidence classifies that first-hop endpoint as internal/unsupported. It is now an independent-review subject, not a settled integration invariant.

The latest exact rebuilt flow still needs one fresh real Instagram `Allow` acceptance. Do not write that acceptance as completed until the trace proves it.

## Commercial snapshot

Current official billing evidence:
- Build: $1/month or $10/year, 200 Actions/month.
- Scale: $24/month or $240/year, 15,000 Actions/month.
- Business: $97/month or $970/year, 100,000 Actions/month.
- subscription and Action pool are organization-scoped.
- documented billable classes include sends, comment replies, hide/unhide, final publishes.
- documented free classes include inbound events, reads/insights, comment delete, failed sends, uploads/drafts before final publish.

Open commercial items:
- exact auto-top-up unit and price;
- revalidation of historical 100-customer-workspace/org ceiling;
- Custom-plan economics;
- compliance/security/procurement items if required.

Never convert provider allowances into arbitrary Vitreum product limits.

## Directory map

```text
sources/   official snapshots: llms, OpenAPI, GitHub repos, npm/site inventories
indexes/   generated lookup/cross-surface/billing indexes
notes/     current technical standards plus research notes
evidence/  concise non-secret live/support evidence
```

## Safety / operating rules

- Never print or copy credentials, OAuth codes, tokens, cookies, HMAC secrets, verify tokens, or raw private customer message bodies.
- Do not repeat billable live writes just to re-prove old findings.
- Do not contact HookMyApp Support unless the product owner explicitly authorizes it.
- Do not reset/clean unrelated repository work.
- If current provider behavior conflicts with a local conclusion, trust current evidence after verification and update the authority docs with date + evidence class.
