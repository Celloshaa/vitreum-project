# Frontend work register — backend-first owner correction

Owner instruction, 2026-12-15: finish the useful Instagram/Zernio backend mappings and operational capability paths. Preserve existing frontend work. Further frontend implementation is deferred until the owner requests the corresponding product experience. This changes delivery sequencing, not provider coverage or tenant safety.

## Why frontend work was added

Earlier instructions explicitly required supported capabilities to be consumable through Admin/product paths. The implementation therefore added controls that invoke the existing typed backend; it did not create a second provider integration.

## Existing work retained

| Area | Existing frontend purpose | Canonical paths |
| --- | --- | --- |
| Official connection sessions and invitations | Connect using the provider's account-selection/code/invitation flow | `frontend/src/api/instagramConnections.ts` and existing connection components |
| Publishing and media | Upload/preparation, validation, compose/edit/history and supported publishing options | `frontend/src/features/instagram/InstagramPublishing*` and corresponding API modules |
| Inbox and engagement | Read conversations, inspect referrals, invoke typing/thread routing and supported messaging/comment actions | Existing Instagram inbox components and API modules |
| Analytics | Account/post/inbox metrics, tracking and metric definitions, including the tracking catalog | `frontend/src/features/instagram/InstagramMetrics.tsx` and related metric components |
| Automations | Kind selection, run inspection/events, lifecycle/recovery/manual-run/enrollment actions and explicit rewind | `frontend/src/features/instagram/InstagramCommentAutomations.tsx` and `InstagramAutomationRunInspector.tsx` |
| Automation jobs | Read progress and per-contact failures for a receipt bound to this tenant/account; explicit refresh | `frontend/src/features/instagram/InstagramAutomationJobStatus.tsx` |
| Advanced browser | Accepted FloeBrowser DOM projection baseline | Existing Advanced components; unchanged in this continuation |

## What is left for a later frontend phase

Design and implement any additional UI for backend capabilities completed from this point onward, including useful operator capabilities where an authorized operator interface is appropriate. No speculative UI, new browser work or removal of existing controls is authorized by this sequencing change. Existing frontend tests remain evidence for the existing behavior; backend contract changes must still preserve compatibility.

## Current backend truth

Backend parity is **not complete**. The machine-readable authority is `instagram_customer_capability_matrix.json`; operation and payload gaps remain, and useful operator-only classifications are not evidence of implementation. A mapping entry alone does not prove that the capability is operational. Typed execution, account/tenant isolation, prerequisites and verification are still required. Organic provider inbound acceptance and deployment evidence are separate from source-level mapping coverage.

Latest retained evidence: backend run **49384660621** at `938099847c0859405fea3b69c13cafab089bb571`; frontend run **49384501203** at `dacae9bd98b458d054b9684e2605719452b75148`. No new Development deployment is claimed.
