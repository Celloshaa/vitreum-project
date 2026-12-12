> Current consolidated authority: `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`
> Current acceptance delta: `HOOKMYAPP_VALIDATION_SUBPLAN.md`

## 2026-10-01 discovery status

The exhaustive-discovery mission described below has substantially been executed: official docs/OpenAPI/CLI/Agent Skill/MCP/GitHub/dashboard/support/live evidence were inventoried and indexed. This protocol is now methodology/provenance, not a blocking gate that must be restarted.

Do not re-run discovery mechanically. Re-open a source when:
- current behavior contradicts the consolidated report;
- HookMyApp version/docs changed;
- a new product capability is being evaluated;
- a commercial assumption needs current validation.

Do not contact HookMyApp Support without explicit product-owner authorization.

## 2026-09-29 purchase-plan sequencing override

`HOOKMYAPP_PURCHASE_DECISION_PLAN.md` is the execution-order authority. This discovery protocol defines evidence completeness, not a rigid chronological blocker. Run exhaustive discovery after or alongside higher-priority P0 purchase questions when doing so is efficient. Do not delay white-label/UX, two-customer verification, critical Admin round trips, Action economics, reliability, or vendor-support questions merely to finish cataloging every surface first.

## 2026-09-29 operational override — goal first

This protocol is evidence guidance, not a rigid workflow. The operational objective is to determine whether HookMyApp works for our product and to understand its useful surface completely. Use any healthy controlled test account. If an account is suspended, challenged, stale, or otherwise distracts from the HookMyApp question, remove it from the test path and continue with another healthy account. Historical account-specific constraints are not product blockers. Viability is tested first; exhaustive discovery follows only after a real channel connects.

# HookMyApp Complete Discovery Protocol

Status: HISTORICAL DISCOVERY METHODOLOGY — substantially executed; use for provenance/re-checks, not as a gate to restart  
Updated: 2026-10-01

## Goal

Build a complete, source-backed model of HookMyApp before deciding how our product should use it. Do not treat HookMyApp as merely an Instagram send/reply API.

A feature counts as known only after it appears in \`HOOKMYAPP_CAPABILITY_MAP.md\` with its source, invocation surface, constraints, billing behavior when documented, and product relevance.

## Why multiple sources are mandatory

HookMyApp exposes capabilities across several surfaces that do not perfectly duplicate each other:

- official documentation corpus;
- OpenAPI specification;
- current CLI command tree;
- installed vendor Agent Skill plus references/scripts/assets;
- hosted MCP server;
- public REST API;
- Meta-compatible gateway/token model;
- dashboard/browser-only flows;
- SaaS Mode/customer onboarding;
- sandboxes;
- webhooks and secondary event subscriptions;
- delivery logs/recent events;
- health, notifications and alerts;
- billing/action metering;
- organization/workspace/customer/channel lifecycle;
- agent credentials;
- built-in support/feedback workflows;
- WhatsApp, Instagram and Facebook.

Discovery is incomplete until these surfaces are reconciled.

## Capability-map schema

Every capability row must record:

1. area/platform;
2. exact capability;
3. surfaces: Dashboard / CLI / MCP / REST / Gateway / bundled script;
4. exact command/tool/endpoint where applicable;
5. authentication/credential type;
6. organization/workspace/customer/channel scope;
7. read-only vs mutating;
8. inbound event availability;
9. billing/action behavior when documented;
10. upstream Meta constraints;
11. unavoidable customer-visible steps;
12. product relevance: Admin / Coach / Video Studio / operations / possible new idea / currently irrelevant;
13. evidence level;
14. exact source/reference;
15. unknown/question/support-ticket status.

Do not collapse several operations into generic labels such as "messaging" or "webhooks".

## Source 1 — full official docs

Use the complete vendor corpus:

- https://docs.hookmyapp.com/llms.txt
- https://docs.hookmyapp.com/llms-full.txt
- read-only docs MCP: https://docs.hookmyapp.com/mcp

Enumerate the full index, not only Instagram pages. Categorize every indexed item or explicitly exclude it with a reason.

## Source 2 — OpenAPI

Official spec:

- https://docs.hookmyapp.com/api-reference/openapi.yaml

Parse every operation and capture method, path, operation/summary, auth/scopes, request/response shape, destructive/idempotent semantics, documented errors and provider applicability.

Reconcile:
- operation present in OpenAPI but missing from prose;
- prose capability missing from OpenAPI;
- API-key variants versus channel-token variants;
- duplicate/alternate routes.

## Source 3 — installed vendor Agent Skill

Installed at:

\`/root/.agents/skills/integrate-hookmyapp/\`

Read:
- \`SKILL.md\`;
- every file in \`references/\`;
- inventory every file in \`scripts/\`;
- inventory every file in \`assets/\`.

This vendor-authored skill already exposes important operational behavior not obvious from marketing pages, including gateway tokens, own-channel vs end-customer flows, tunnel vs public webhook routing, health/notifications, safe retry rules, token rotation and support workflows.

## Source 4 — complete CLI command tree

Current installed CLI at handoff: \`hookmyapp 0.14.27\`.

Recursively traverse \`--help\` for every command and subcommand until leaves are reached.

Top-level areas currently include:
- login/logout;
- credentials;
- mcp;
- agent;
- channels;
- whatsapp;
- instagram;
- facebook;
- doctor;
- billing;
- alerts;
- workspace;
- customers;
- support;
- feedback;
- notifications;
- org;
- config;
- sandbox.

For every leaf record:
- full invocation and flags;
- JSON output support;
- browser/human checkpoint;
- destructive behavior;
- REST/MCP equivalent;
- capability not evident elsewhere.

Do not mutate live state merely to discover a command.

## Source 5 — hosted MCP

After a fresh/restarted agent session, if HookMyApp MCP is exposed, enumerate every tool and its full schema plus any resources/prompts.

Live service:
\`https://api.hookmyapp.com/mcp\`

Build a surface-gap matrix:
- CLI only;
- MCP only;
- REST only;
- Dashboard/browser only;
- available on multiple surfaces.

If MCP is unavailable in the current ChatGPT/Developer surface, discovery must continue via docs/OpenAPI/CLI; do not block.

## Source 6 — dashboard/browser

After the machine-readable inventory exists, traverse the authenticated HookMyApp dashboard top-down and record browser-only capabilities and UX:

- organization/company settings;
- customers/workspaces;
- onboarding;
- channel connect flows;
- branding/customization;
- health;
- webhooks;
- logs/events;
- billing/usage;
- team/roles;
- alerts/notifications;
- support;
- experiments/features absent from docs.

Do not mutate sensitive settings just for exploration.

## Source 7 — actual account/read-only state

Safe reads include:

\`hookmyapp doctor\`  
\`hookmyapp billing status --json\`  
\`hookmyapp workspace list --json\`  
\`hookmyapp customers list --json\`  
\`hookmyapp channels list --json\`  
\`hookmyapp notifications --json\` when supported.

At discovery start, inspect notifications. Relay meaningful open notifications before acknowledging them according to the vendor skill.

## Source 8 — built-in support as a research surface

Where docs/surfaces disagree or product-contract questions remain, use HookMyApp's built-in support ticket mechanism rather than guessing.

Questions especially worth escalating when unresolved:
- white-label/branding;
- action pooling across SaaS customer workspaces;
- customer/channel limits;
- SLA/retention;
- hidden plan restrictions;
- exact webhook retry semantics;
- feature differences by Instagram connection type.

## Required domain maps

### Instagram

Inventory individually:
- OAuth/connect;
- every DM content type;
- quick replies/cards;
- reactions;
- typing/read state;
- inbox/history/sender profile;
- ice breakers and chat menus;
- every inbound event type;
- primary webhook routing;
- secondary event subscriptions;
- recent channel events;
- delivery logs;
- media-container lifecycle and publishing;
- comments/moderation;
- mentions;
- own media/profile;
- insights;
- quota/health;
- sandbox;
- token/env lifecycle.

Do not stop at our current Admin requirements. Surface anything that could create a new product idea.

### SaaS / multi-tenancy

Inventory:
- team vs customer workspaces;
- customer creation/listing/external IDs;
- onboarding-link create/list/update/deactivate/regenerate;
- connection success/failure events;
- customer channels;
- moving channels across workspaces;
- organization-level vs channel routing;
- channel tokens and rotation;
- webhook verification and HMAC-secret lifecycle;
- additional event subscriptions;
- delivery logs/recent events;
- API-key scopes;
- agent credentials.

### Operations / observability

Inventory:
- doctor;
- channel health;
- quality indicators where exposed;
- delivery logs;
- notifications and ack semantics;
- alert phone;
- usage-limit/disconnect/webhook-failure alerts;
- webhook retries;
- troubleshooting/health pass;
- support tickets and waiting for replies;
- feedback command;
- retry/idempotency guidance.

### WhatsApp and Facebook

Even though V1 is Instagram-first, inventory them far enough to reveal adjacent product opportunities.

Important examples already visible in official docs:
- WhatsApp templates, buttons, lists, media, documents, location, contacts, OTP/auth templates and business profile;
- Facebook Messenger, Page posts/reels/comments/insights;
- linked Facebook Page plus linked Instagram channel behavior.

Do not implement these automatically. Present them as optional opportunities.

## Mandatory gap analysis

The final discovery report must explicitly list:

1. Capabilities we need and HookMyApp provides.
2. Capabilities HookMyApp provides that we never asked for.
3. Capabilities we need that HookMyApp does not provide.
4. Capabilities whose support is uncertain and require live test/support.
5. Operational capabilities we should adopt instead of rebuilding.
6. Things HookMyApp already owns reliably that we should deliberately not build ourselves.

## Product-idea pass

Only after factual extraction, run a separate ideation pass:

"What new product/service ideas become possible because this capability exists?"

Examples to evaluate, not automatically adopt:
- omnichannel Admin;
- WhatsApp customer support;
- Messenger support;
- guided DM menus/ice breakers;
- comment-to-DM workflows;
- agency/multi-client operations;
- customer connector-health dashboard;
- automatic connection incident alerts;
- publishing workflows;
- cross-channel inbox/context;
- per-customer analytics.

Keep factual capability evidence separate from ideas.

## Evidence ladder

Use these labels:

1. \`DOCUMENTED\` — official prose docs.
2. \`OPENAPI\` — official OpenAPI.
3. \`CLI_EXPOSED\` — installed CLI.
4. \`SKILL_CONFIRMED\` — vendor Agent Skill.
5. \`MCP_EXPOSED\` — live MCP schema.
6. \`DASHBOARD_OBSERVED\` — seen in current UI.
7. \`LIVE_PROVEN\` — executed successfully in our trial.

Do not call a feature production-proven before level 7 where practical.

## Discovery completion gate

Do not start the two-real-account acceptance test until:

- every \`llms.txt\` item is categorized or excluded with reason;
- every OpenAPI operation is accounted for;
- every CLI leaf command is accounted for;
- every installed HookMyApp reference/script/asset is inventoried;
- MCP is reconciled when available;
- dashboard is traversed for browser-only surfaces;
- surface differences are listed;
- unknowns have a live-test or support-ticket plan;
- \`HOOKMYAPP_CAPABILITY_MAP.md\` exists;
- \`HOOKMYAPP_SURFACE_GAPS.md\` exists;
- a "previously unknown useful capabilities / new ideas" section exists;
- our Admin/Coach/Video-Studio requirements are mapped against the inventory.

Only then call the discovery inventory complete. Live P0 acceptance may proceed earlier when directed by `HOOKMYAPP_PURCHASE_DECISION_PLAN.md`.

## Safety

Never persist or print:
- \`hmok_\` API keys;
- \`hmat_\` channel tokens;
- webhook HMAC secrets;
- Instagram passwords;
- OTPs;
- private sessions/cookies.

Prefer read-only discovery. Do not rotate tokens, reroute webhooks, disable channels, regenerate active onboarding URLs or change billing merely to confirm that the capability exists.

## Required outputs

The discovery phase must create:
1. \`HOOKMYAPP_CAPABILITY_MAP.md\`
2. \`HOOKMYAPP_SURFACE_GAPS.md\`
3. evidence-backed updates to \`INSTAGRAM_PRODUCT_STACK.md\`
4. updated discoveries/unknowns in \`INSTAGRAM_CONNECTION_POC_HANDOFF.md\`

Do not touch Shrimp for this discovery phase.
