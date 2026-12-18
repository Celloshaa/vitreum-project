# Frontend work register — backend-first owner correction

Owner instruction, 2026-12-15: finish the useful Instagram/Zernio backend mappings and operational capability paths. Preserve existing frontend work. Further frontend implementation is deferred until the owner requests the corresponding product experience. This changes delivery sequencing, not provider coverage or tenant safety.

## Why frontend work was added

Earlier instructions explicitly required supported capabilities to be consumable through Admin/product paths. The implementation therefore added controls that invoke the existing typed backend; it did not create a second provider integration.

## Existing work retained

| Area | Existing frontend purpose | Canonical paths |
| --- | --- | --- |
| Official connection sessions and invitations | Connect using the provider's account-selection/code/invitation flow | `frontend/src/api/instagram.ts` and existing connection components |
| Publishing and media | Upload/preparation, validation, compose/edit/history and supported publishing options | `frontend/src/features/instagram/InstagramPublishing*` and corresponding API modules |
| Inbox and engagement | Read conversations, inspect referrals, invoke typing/thread routing and supported messaging/comment actions | Existing Instagram inbox components and API modules |
| Analytics | Account/post/inbox metrics, tracking and metric definitions, including the tracking catalog | `frontend/src/features/instagram/InstagramMetrics.tsx` and related metric components |
| Automations | Kind selection, run inspection/events, lifecycle/recovery/manual-run/enrollment actions and explicit rewind | `frontend/src/features/instagram/InstagramCommentAutomations.tsx` and `InstagramAutomationRunInspector.tsx` |
| Automation jobs | Read progress and per-contact failures for a receipt bound to this tenant/account; explicit refresh | `frontend/src/features/instagram/InstagramAutomationJobStatus.tsx` |
| Vitreum Browser | Accepted FloeBrowser DOM projection baseline | Instagram Coaching login components; unchanged in this continuation |

## What is left for a later frontend phase

Design and implement any additional UI for backend capabilities completed from this point onward, including useful operator capabilities where an authorized operator interface is appropriate. No speculative UI, new browser work or removal of existing controls is authorized by this sequencing change. Existing frontend tests remain evidence for the existing behavior; backend contract changes must still preserve compatibility.

## Current backend truth

Backend source coverage now records **165 implemented / 0 missing_must_implement / 33 deferred_outside_instagram_plan**, plus 26 separate-platform and 3 provider-restricted operations in the same machine-readable authority, `instagram_customer_capability_matrix.json`. This includes useful internal operator capabilities; no customer UI was added for them in this phase. Final hosted contract/typed-projection verification and Development delivery evidence are recorded in the handoff/checkpoint when available. Source coverage does not claim that every provider endpoint has been exercised live against the team's connected account.

## Deferred frontend work for the completed backend

- Provide product controls for newly supported native messaging, persistent-menu and publishing options where useful; preserve existing controls.
- Expose the newer analytics origin/sample/authenticity filters and workflow/sequence status filters in a later UX pass.
- Design an authorized operator interface, if needed, for automation authoring, bulk publishing jobs, workspace configuration and diagnostic/report operations. The existing typed internal gateway and host report command are the current backend execution paths; these do not become tenant-facing administrative APIs.
- Do not expose provider secrets or billing/team authority to ordinary tenants. Account scope and deterministic commands remain enforced by the existing operating plane.

No frontend source or browser projection was changed in this completion batch. Organic provider inbound acceptance, real mobile Instagram acceptance and approved off-host restore remain distinct acceptance obligations; backend fixtures do not satisfy them.
