# ADR — Defer AI Provider, Model and Runtime Architecture Selection

Status: **Accepted owner decision for this Gate-A scope**
Date: 2026-12-09
Task: P1-03.1

## Context

P1-03.1 originally explored current model/provider options, retrieval technology and a minimal shared AI runtime. The owner has now clarified the procurement and decision order:

- Vitreum will consume AI through purchased external APIs, potentially through Plati.Market or another API marketplace/reseller.
- Local/self-hosted AI is not part of the desired research scope.
- The immediate product question is which AI capability each Vitreum area actually needs.
- Overall AI runtime/provider/topology decisions should be discussed later, after the product capability requirements and purchasable APIs are known.

## Decision

This Gate-A lane will **not** select or recommend:

- local/self-hosted models,
- a specific model family,
- a specific provider or reseller,
- a final central AI Runtime topology,
- a final vector-store topology,
- a cross-provider fallback architecture,
- a final embedding provider/dimension,
- a final media-generation stack.

Instead, P1-03.1 freezes only:

1. per-product AI capability requirements,
2. provider-neutral quality/evaluation requirements,
3. Business Knowledge/RAG safety invariants,
4. proposed consumer contracts and failure semantics needed for later reconciliation,
5. deterministic boundaries that AI must not own.

## Consequences

Benefits:
- avoids premature lock-in to whichever API happens to be available today;
- lets the owner procure APIs from any marketplace/provider later;
- keeps Admin, Coach, Content and Knowledge requirements explicit before architecture is chosen;
- makes purchased APIs replaceable if they satisfy the same capability contract.

Tradeoff:
- provider/model cost, quality and exact runtime topology remain intentionally OPEN and must be evaluated after candidate APIs are actually available.

## Follow-up

P1-03.2 should reconcile the capability requirements with Admin/Coach/Content Gate-A outputs, then evaluate the APIs the owner can procure against the committed Vitreum fixtures before any provider/model/runtime architecture is frozen.
