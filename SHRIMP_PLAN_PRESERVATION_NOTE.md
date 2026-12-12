# Shrimp Plan Preservation Note

Date: 2026-10-03
Updated: 2026-11-30
Status: **HISTORICAL PRESERVATION NOTE — NOT CURRENT TASK AUTHORITY**

## Why this note remains

This file exists only to preserve evidence that earlier Video Studio / Content / Trend Coach execution plans were not intentionally erased when later Shrimp snapshots focused on Zernio/provider work.

Historical plan sources remain:
- `task_plan.md` — historical T1–T13 execution map;
- `PLAN.md` — Video Studio / Reel-production architecture history;
- `TREND_COACH_PLAN.md` — historical Trend Coach plan/research;
- `shrimp-rules.md` — historical implementation/verification rules;
- Git history and completed acceptance evidence.

Do **not** treat this file, `task_plan.md`, or old planner snapshots as current Shrimp task state. When Shrimp is healthy, the live Shrimp store is the canonical task-state authority.

## Current Shrimp runtime blocker — 2026-11-30

During the 2026-11-30 documentation consolidation, both `shrimp__list_tasks` and `shrimp__get_task_detail` failed before returning task data with:

`EACCES: permission denied, mkdir '/opt/developer/releases/f90b6ff6a10d32145fd0d8974acebca276332722/components/runtime/tooling/node_modules/mcp-shrimp-task-manager/.developer'`

This is a Shrimp/Developer runtime permission failure. It was **not** bypassed by editing release/runtime files, and no Shrimp task was mutated in this turn.

The Developer repository open-state still exposed the last known critical-path task:

- `6ce5b5c6-3dc2-4552-a602-1b51e3f1b720` — `Phase 1E-R4 — Qualify persistent Browser per-account contender` — `in_progress`.

Its visible remaining-gate description is stale relative to current 2026-11-30 repository decisions because it still references the older managed-Browser shortlist/provider matrix. Current docs instead select self-hosted persistent Chrome + stable static ISP as the primary path, with Android conditional only on a browser-specific failure.

Because the Shrimp store could not be read, **do not assume** there are no other pending/in-progress tasks and do not clear/rebuild the task store from documentation alone.

## Required Shrimp reconciliation after runtime repair

When the Shrimp provider works again:

1. Read the entire live task list and the full detail of every incomplete task.
2. Preserve completed task history/evidence.
3. Reconcile the active/incomplete GAP-009 tasks against:
   - `HANDOFF_CURRENT.md`;
   - `VITREUM_GAP009_SHORTEST_PATH_ACCOUNT_SAFETY_QA_2026-11-30.md`;
   - `VITREUM_PROXY_PROVIDER_ACCOUNT_STATE_2026-11-30.md`;
   - `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`.
4. Update/supersede stale managed-Browser/Cloud-Android matrix instructions only after reading their actual task dependencies and verification criteria.
5. Do not create a parallel plan store to compensate for Shrimp downtime.
6. Do not reconstruct or re-add historical T1–T13 tasks unless the owner explicitly asks to resume that historical product work and the current Shrimp store has first been inspected.

## Current product-state distinction

The existing Community Coach scheduler/dry-run implementation and ranking fixtures are test scaffolding only. Their existence must not be used to close final Coach product/output tasks in Shrimp. Final Coach behavior, schema, output, scheduler semantics and action strategy remain open product-discovery work.

This note is intentionally **not a handoff**. The only current continuation authority is root `HANDOFF_CURRENT.md`.