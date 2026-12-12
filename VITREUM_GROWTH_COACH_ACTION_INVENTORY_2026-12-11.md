# Vitreum Growth Coach — Canonical Action Inventory

**Artifact:** `VITREUM_GROWTH_COACH_ACTION_INVENTORY_2026-12-11.md`
**Task:** P1-07.1-R9A — `8891eafd-08ef-4386-8b13-4086904d443c`
**Date:** 2026-12-11
**Branch:** `task/p1-07-1-growth-coach`
**Status:** **R9A semantic freeze independently re-audited by R9A2 for 100% coverage of the defined corpus; 65 positive canonical actions + 15 rejected/default-negative patterns; R9B/R10 not started**

---

## 0. Scope and stop condition

This document freezes the **semantic Coach Action universe v1** supported by the current R9A corpus. It does **not** freeze implementation architecture, provider/model, exact thresholds, quotas, cadence, timing formula, coordinator ownership, execution routing, or live-write policy.

R9A procedure used exactly once:

1. **Extraction pass** — every mandatory corpus item was read to EOF and action-bearing variants were extracted.
2. **Conceptual dedupe pass** — synonyms, product-specific names, UI labels, manual-coach scripts, and implementation variants were merged into canonical actions below.
3. **Completeness/source audit** — corpus presence, independent recurrence, manual-source frequency, numeric treatment, and source references are audited at the end.

No R9B or R10 work is included.

---

## 1. Evidence and recurrence rules

### 1.1 Independent market recurrence

The ten commercial products are the only units counted in `distinct_product_count`:

`Virlo, vidIQ, Socialinsider, Sprout Social, Hootsuite, Buffer, Metricool, Later, Flick/Iris, Predis.ai`.

R7B, R7C, R7D and each product dossier are multiple representations of those same ten products and **never create additional recurrence**.

The standardized R7D matrix defines:

- `S` = strong / first-class product capability;
- `P` = partial, paid, limited or secondary;
- `W` = weak / not central;
- `NV` = not verified;
- `NA` = not applicable.

Source: `VITREUM_GROWTH_COACH_COMPETITOR_KNOWLEDGE_BASE_2026-12-11.md:94-104`.

For this inventory:

- `distinct_product_count` = products marked **S or P** for the closest directly matching capability;
- `W` is preserved as **weak product support** but is not added to the primary recurrence count;
- if no cross-product row directly proves a fine-grained action, the count is conservatively `0` rather than inferred from adjacent product functionality.

The market matrices used for counts are `...COMPETITOR_KNOWLEDGE_BASE...md:169-206`.

### 1.2 Manual Coach recurrence

The six uploaded files are **one real Coach sample**, not six independent coaches.

Fields:

- `manual_sample_presence`: 0/1.
- `manual_sample_internal_frequency`: number of the six source files that directly contain that concept.

Manual sample status is `REAL_WORLD_SAMPLE / NON_AUTHORITY`; it proves a real operating workflow, not tactic efficacy. Source: `research-samples/growth-coach/manual-coach/README.md:1-80`.

### 1.3 Research corroboration

Independent corroboration is tracked separately from market recurrence:

- **R8** = Community Intelligence research.
- **R9** = Trend/Content Intelligence research.
- **R8A** = self-managed feasibility audit.
- **R8B** = mechanism / AI-boundary refinement.
- **R7B/R7C/R7D** = market/depth synthesis, not extra product units.

### 1.4 Action layers

- **A — Intelligence / decision:** observe, collect, baseline, diagnose, detect, rank, decide, experiment, abstain.
- **B — Prescription:** what to make/change/test/communicate; still a proposal.
- **C — Execution / downstream:** concrete external or asset mutation. Included for exhaustiveness but normally `NOT_COACH_OWNED`.
- **D — Measurement / learning:** capture outcome, attribute, review, update empirical memory, revise.

### 1.5 Status

`SUPPORTED`, `USEFUL/CONTEXTUAL`, `EXPERIMENT`, `OPEN_EVAL`, `REJECT_DEFAULT`, `NOT_COACH_OWNED`.

### 1.6 Priority

- **P0:** semantic foundation; strong recurrence and/or binding independent research.
- **P1:** high-value supported action.
- **P2:** contextual/experiment action.
- **P3:** inventory-only downstream or rejected pattern.

---

# 2. Ranked canonical action inventory

## A — Intelligence / decision actions

### A01 — Interpret persistent business context and objective
- **Operational definition:** read current Business Truth, objective, audience, geography/language, offer, capacity, exclusions and prior strategy state before producing growth advice.
- **Layer / actor:** A / Coach.
- **Trigger → intended outcome:** every strategy cycle or material business-context change → recommendations optimize the actual business objective rather than generic engagement.
- **distinct_product_count:** **10/10**; R7D persistent brand/business context row has S/P for all products.
- **Products:** Virlo, vidIQ, Socialinsider, Sprout, Hootsuite, Buffer, Metricool, Later, Flick/Iris, Predis.
- **Manual:** presence **1**; internal frequency **6/6** as customer-specific content/service context, but not as an explicit context-ingestion API.
- **Independent research:** R7B/R7C strong; R8/R9 strong; R8B binding.
- **Evidence class / strength:** product recurrence + Business Truth / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Fixed/variable treatment:** business facts are `BUSINESS_INPUT`; no fixed generic goal.
- **Exact sources:** R7D `:183-193`; R7C `:2050-2143`; R8 `:2104-2134`; R9 `:183-223`; R8B `:433-499`.
- **Variants / merge rationale:** brand hub, business hub, role/job setup, channel context, strategy state, customer profile → one persistent context action.
- **Caution:** context persistence is not permission to let AI own Business Truth.

### A02 — Refresh public niche / competitor / trend evidence
- **Definition:** collect current public evidence from relevant accounts, creators, posts/Reels, hashtags, locations, audio and competitor surfaces.
- **Layer / actor:** A / evidence acquisition feeding Coach.
- **Trigger → outcome:** scheduled/meaningful-change research cycle → current niche evidence.
- **distinct_product_count:** **9/10**; Buffer is W.
- **Products:** Virlo, vidIQ, Socialinsider, Sprout, Hootsuite, Metricool, Later, Flick/Iris, Predis; weak: Buffer.
- **Manual:** presence **1**, frequency **1/6** (source 01 Explore/hashtag browsing).
- **Research:** R8 and R9 strong; R8A feasible.
- **Evidence / strength:** verified public data + market recurrence / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** cadence `OPEN_EVAL`; evidence freshness is dynamic.
- **Sources:** R7D `:169-179`; Virlo dossier `:1-244`; R8 `:707-816`; R9 `:239-313`; R8A `:501-1000`; manual 01 `:1305-1314`.
- **Variants:** research job, listening query, competitor tracking, hashtag/location discovery, trend alert.
- **Caution:** one Scout/session is a personalized sample, not global Instagram truth.

### A03 — Refresh first-party account, content and outcome evidence
- **Definition:** read own-account performance, audience activity, content metrics and available business outcomes.
- **Layer / actor:** A / deterministic first-party adapter + Coach consumer.
- **Trigger → outcome:** strategy/review cycle → customer-specific truth.
- **distinct_product_count:** **10/10**.
- **Manual:** presence **0**, frequency **0/6** as explicit analytics ingestion.
- **Research:** R8/R9 strong; R8A feasible; R8B deterministic.
- **Evidence / strength:** CUSTOMER_FIRST_PARTY / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** facts are observed; timing/outcome estimates become `FIRST_PARTY_LEARNED`.
- **Sources:** R7D `:169-179`; R9 `:501-1000,1001-1500`; R8B `:433-499,616-640`.
- **Variants:** account analytics, post history, follower activity, response metrics, business outcome imports.
- **Caution:** raw engagement is evidence, not the business outcome.

### A04 — Normalize, deduplicate and preserve evidence provenance
- **Definition:** canonicalize IDs/URLs/entities, dedupe repeated observations and retain source/observed/published timestamps and provenance.
- **Layer / actor:** A / deterministic evidence layer.
- **Trigger → outcome:** every evidence ingest → auditable evidence set.
- **distinct_product_count:** **6/10** primary; weak support Buffer, Metricool, Flick/Iris, Predis.
- **Products:** Virlo, vidIQ, Socialinsider, Sprout, Hootsuite, Later.
- **Manual:** **0; 0/6**.
- **Research:** R8/R9/R8B strong.
- **Evidence / strength:** provenance contract / **HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** `TRUE_INVARIANT` that material claims remain traceable; provider fields are replaceable.
- **Sources:** R7D `:178-179`; R9 `:183-223`; R8B `:433-499`.
- **Merge rationale:** citations, evidence refs, source links, raw-result IDs all serve one provenance action.
- **Caution:** source-citation availability varies by product, so provenance is a Vitreum requirement rather than a copied UI.

### A05 — Compute customer/creator/competitor-relative baselines and outliers
- **Definition:** compare performance to a relevant entity/context baseline rather than universal thresholds.
- **Layer / actor:** A / deterministic analytics.
- **Trigger → outcome:** new content/evidence → identify unusually strong/weak items worth attention.
- **distinct_product_count:** **10/10**.
- **Manual:** **0; 0/6**.
- **Research:** R9 strong; R7B/R7C strong.
- **Evidence / strength:** empirical relative performance / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** formula and threshold `OPEN_EVAL`; historical 700K/5x rule is `SAMPLE_HEURISTIC`.
- **Sources:** R7D `:169-179`; R9 `:239-313`; R7B `:1-500`; R7C `:2001-2257`.
- **Variants:** viral score, outlier, top performer, creator-relative virality, anomaly versus baseline.
- **Caution:** one outlier is `VIRAL_EXAMPLE`, not a trend.

### A06 — Gate on evidence sufficiency / significance before recommendation
- **Definition:** decide whether evidence quantity, quality, independence and freshness justify a claim/action.
- **Layer / actor:** A / deterministic gate + Coach interpretation.
- **Trigger → outcome:** before a material recommendation → action, experiment or abstention with calibrated uncertainty.
- **distinct_product_count:** **9/10**; weak Predis.
- **Manual:** **0;0/6**.
- **Research:** R8/R9 strong.
- **Evidence / strength:** evidence-quality policy / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** exact minimums/confidence formula `OPEN_EVAL`.
- **Sources:** R7D `:178-179,185-193`; R8 `:822-903`; R9 `:465-1000,1001-1500`.
- **Variants:** significance gate, minimum evidence, confidence gate, Not Enough Data, insufficient evidence.
- **Caution:** do not turn product-specific 7-day/3-card or sample counts into Vitreum constants.

### A07 — Select high-value media for deeper semantic understanding
- **Definition:** after cheap metadata filters, choose only evidence whose visual/audio/semantic content can materially change the decision.
- **Layer / actor:** A / deterministic selector.
- **Trigger → outcome:** metadata survivor set → bounded media-analysis cost.
- **distinct_product_count:** **5/10**.
- **Products:** Virlo, vidIQ, Later, Flick/Iris, Predis.
- **Manual:** **0;0/6**.
- **Research:** R9/R8B strong.
- **Evidence / strength:** market + cost/quality mechanism / **HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** survivor count/budget `OPEN_EVAL`.
- **Sources:** R7D `:176`; R7B `:1-500`; R9 `:315-461`; R8B `:503-640`.
- **Merge rationale:** selected-media analysis, deep-tagging and multimodal diagnosis are one escalation decision.

### A08 — Understand selected media and extract reusable mechanism
- **Definition:** interpret hook, semantic theme, visual structure, audio role, format, CTA, tone and creative mechanism from selected media.
- **Layer / actor:** A / central AI `MEDIA_UNDERSTANDING` task.
- **Trigger → outcome:** selected media refs → structured observed/inferred semantic features.
- **distinct_product_count:** **5/10**.
- **Manual:** presence **1**, frequency **6/6** as asset-specific creative prescriptions, but no automated analysis.
- **Research:** R9/R8B strong.
- **Evidence / strength:** actual-media evidence / **HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** AI model/provider `OPEN_EVAL`; observed vs inferred must remain explicit.
- **Sources:** R7D `:176`; R9 `:315-461`; R8B `:503-640,756-787`; manual 02 `:12-41`; manual 03 `:18-39`.
- **Variants:** Reel diagnosis, deep tagging, scene/hook analysis, content understanding.
- **Caution:** AI does not own media IDs, metrics or provenance.

### A09 — Fingerprint repeated content/audio/format patterns and lifecycle
- **Definition:** canonicalize a pattern fingerprint, compute independent recurrence, recency/velocity and assign lifecycle state.
- **Layer / actor:** A / deterministic lifecycle engine with semantic fingerprint input.
- **Trigger → outcome:** repeated evidence → `VIRAL_EXAMPLE|REPEATED_PATTERN|EMERGING|RISING|SUSTAINED|DECLINING|EXPIRED_OR_STALE|INSUFFICIENT_EVIDENCE`.
- **distinct_product_count:** **7/10**; weak Buffer, Metricool, Predis.
- **Manual:** **0;0/6**.
- **Research:** R9 binding/strong.
- **Evidence / strength:** recurrent external pattern / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** recurrence minimum/windows/velocity/confidence/expiry `OPEN_EVAL`.
- **Sources:** R7D `:174-176`; R9 `:315-1000`; R7C `:2231-2257`.
- **Merge rationale:** trend state, audio trend, format trend and recurrence share the same lifecycle action.
- **Caution:** provider `is_trending` flags are evidence only.

### A10 — Diagnose the current growth/content/community bottleneck
- **Definition:** synthesize business context + first-party + public evidence to name the most important current bottleneck/opportunity.
- **Layer / actor:** A / central AI Coach reasoning.
- **Trigger → outcome:** evidence-ready strategy cycle → explicit diagnosis.
- **distinct_product_count:** **10/10**.
- **Manual:** presence **1**, frequency **6/6** only as implicit problem-specific advice.
- **Research:** R7B/R7C/R8/R9/R8B strong.
- **Evidence / strength:** multi-source synthesis / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** no fixed bottleneck taxonomy required; schema versioned.
- **Sources:** R7D `:185-193`; R7B `:1501-2000`; R7C `:2050-2143`; R8B `:503-640`.
- **Variants:** audit, anomaly interpretation, opportunity/risk classification, bottleneck diagnosis.
- **Caution:** diagnosis without traceable evidence is rejected generic AI advice.

### A11 — Benchmark own/peer/competitor patterns and identify content gaps
- **Definition:** compare own performance and content mix to relevant peers/competitors to locate missing themes/formats/positions.
- **Layer / actor:** A / deterministic comparison + Coach interpretation.
- **Trigger → outcome:** enough comparable evidence → gap/opportunity hypotheses.
- **distinct_product_count:** **9/10**; weak Buffer.
- **Manual:** **0;0/6**.
- **Research:** R9 strong.
- **Evidence / strength:** public + first-party comparative evidence / **HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** peer set and comparison window `OPEN_EVAL` / `BUSINESS_INPUT`.
- **Sources:** R7D `:171-177`; Predis dossier `:1-205`; R9 `:183-313`.
- **Variants:** competitor tracking, theme/format/hashtag comparison, content gap.

### A12 — Discover and classify community targets
- **Definition:** discover candidate direct peers, complementary businesses, local hubs, creators, partners/suppliers and customer communities; assign relationship class.
- **Layer / actor:** A / discovery + Coach classification.
- **Trigger → outcome:** community research cycle → candidate target graph.
- **distinct_product_count:** **9/10** public-discovery proxy; weak Buffer.
- **Manual:** presence **1**, frequency **1/6** (Technique-1500 target categories).
- **Research:** R8 strong.
- **Evidence / strength:** public discovery + independent Community research / **HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** shortlist size `OPEN_EVAL`; business exclusions are `BUSINESS_INPUT`.
- **Sources:** R7D `:171-177`; R8 `:707-816`; manual 01 `:1339-1405`.
- **Variants:** creator search, local partner search, complementary-business graph, target classes.

### A13 — Evaluate community eligibility, durable relevance and fresh opportunity
- **Definition:** apply hard exclusions first, then score durable target relevance separately from current opportunity.
- **Layer / actor:** A / deterministic gates + Coach ranking.
- **Trigger → outcome:** candidate target + fresh evidence → eligible target/opportunity grade or no action.
- **distinct_product_count:** **0 asserted** (no directly equivalent ten-product matrix row).
- **Manual:** presence **1**, frequency **1/6** as segmented target fit.
- **Research:** **R8 binding/strong**.
- **Evidence / strength:** independent Community research / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** score weights/thresholds `OPEN_EVAL`; exclusions `BUSINESS_INPUT|POLICY_OR_SAFETY_BOUND`.
- **Sources:** R8 `:822-951,2024-2064`; manual 01 `:1339-1405`.
- **Merge rationale:** eligibility, target grade and opportunity grade remain distinct substeps within one target decision action.
- **Caution:** route feasibility must not inflate semantic opportunity.

### A14 — Maintain relationship, cooldown and saturation state
- **Definition:** track prior interactions, relationship stage, pending/recent actions, cooldown/saturation and expiry.
- **Layer / actor:** A / deterministic state.
- **Trigger → outcome:** every community decision → avoid spam/repetition and time opportunities appropriately.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **0;0/6** as explicit state model.
- **Research:** R8 strong; R8B deterministic.
- **Evidence / strength:** independent Community research / **HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** exact cooldown/expiry `OPEN_EVAL`; platform hard limits `POLICY_OR_SAFETY_BOUND`.
- **Sources:** R8 `:2068-2187`; R8B `:433-499`.
- **Variants:** relationship stage, saturation, prior-touch state, cooldown.

### A15 — Prioritize the next action/opportunity
- **Definition:** rank candidate content/community/strategy interventions by expected business value, evidence confidence, relevance, freshness, capacity and risk.
- **Layer / actor:** A / Coach.
- **Trigger → outcome:** multiple eligible opportunities → small ordered decision set.
- **distinct_product_count:** **9/10**; weak Metricool.
- **Manual:** presence **1**, frequency **6/6** as prioritized weekly instructions.
- **Research:** R7B/R7C/R8/R9 strong.
- **Evidence / strength:** market recurrence + business relevance / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** ranking formula `OPEN_EVAL`.
- **Sources:** R7D `:185-193`; R7C `:1961-2000,2289-2308`; R8 `:907-912`; R9 `:791-1000`.
- **Caution:** do not optimize activity count.

### A16 — Adapt a public pattern/trend to the customer's business
- **Definition:** judge applicability and transform a mechanism into a customer-specific hypothesis without copying the source creative.
- **Layer / actor:** A / central AI Coach reasoning.
- **Trigger → outcome:** relevant pattern + Business Truth → original customer-specific adaptation or rejection.
- **distinct_product_count:** **8/10**; weak Buffer, Metricool.
- **Manual:** presence **1**, frequency **2/6** for explicit trend/use-case adaptation.
- **Research:** R9 strong; R8B AI-worthy.
- **Evidence / strength:** public pattern + business context / **HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** semantic adaptation variable; originality is invariant.
- **Sources:** R7D `:185-193`; R9 `:501-1000,1001-1500`; R8B `:756-787`; manual 01 `:1190-1207`.
- **Caution:** copying a viral creative is `REJECT_DEFAULT`.

### A17 — Define a controlled experiment
- **Definition:** state hypothesis, variable, audience/content/action variant, success metric, review condition and stop condition.
- **Layer / actor:** A / Coach.
- **Trigger → outcome:** uncertainty with actionable upside → bounded learning plan.
- **distinct_product_count:** **5/10**; weak Virlo, Socialinsider, Buffer, Metricool, Predis.
- **Products:** vidIQ, Sprout, Hootsuite, Later, Flick/Iris.
- **Manual:** presence **1**, frequency **2/6** for Close Friends/giveaway-like tests, but without rigorous measurement.
- **Research:** R8/R9 strong.
- **Evidence / strength:** controlled experiment / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** test values/horizon/thresholds `CONTROLLED_EXPERIMENT_VARIABLE`; global defaults `OPEN_EVAL`.
- **Sources:** R7D `:191`; Later dossier `:1-197`; R8 `:1502-1599`; R9 `:501-1000`; R7C `:2207-2227`.
- **Variants:** Trial Reel, controlled CTA/timing/content test, Close Friends experiment, selective giveaway experiment.

### A18 — Synthesize a bounded daily/weekly decision brief
- **Definition:** convert evidence into a small attention-ranked set: what changed, why it matters, what to do/test/measure.
- **Layer / actor:** A / Coach.
- **Trigger → outcome:** scheduled or meaningful-change cycle → concise decision surface.
- **distinct_product_count:** **8/10**; weak Metricool, Predis.
- **Manual:** presence **1**, frequency **6/6** as weekly operating plan.
- **Research:** R7B/R7C/R9 strong.
- **Evidence / strength:** market recurrence / **HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** exact daily count `OPEN_EVAL`; R7C's 0–3 is not frozen.
- **Sources:** R7D `:186`; R7C `:1516-1625,1961-2000`; R9 `:791-1000,1001-1500`.
- **Caution:** do not pad the list when nothing is worth doing.

### A19 — Observe / abstain / NO_ACTION
- **Definition:** explicitly return no action or observe when evidence, fit, freshness, capacity, safety or expected value is insufficient.
- **Layer / actor:** A / Coach.
- **Trigger → outcome:** weak/ambiguous/unsafe evidence → no fabricated recommendation.
- **distinct_product_count:** **5/10**; weak vidIQ, Buffer, Metricool, Flick/Iris, Predis.
- **Products:** Virlo, Socialinsider, Sprout, Hootsuite, Later.
- **Manual:** presence **1**, frequency **3/6** for intentional no-Story/lifestyle-only days; not formal evidence abstention.
- **Research:** R8/R9 strong.
- **Evidence / strength:** safety/evidence discipline / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** `TRUE_INVARIANT` that no-action is allowed; exact confidence cutoff `OPEN_EVAL`.
- **Sources:** R7D `:192`; R8 `:2443-2455,3101-3107`; R9 `:1001-1500`; manual 02 `:168-169`.
- **Variants:** Not Enough Data, silence, observe, hold, continue without change.

### A20 — Explain rationale, evidence and uncertainty
- **Definition:** state what/why, evidence refs, assumptions, uncertainty and missing evidence for each material recommendation.
- **Layer / actor:** A / Coach.
- **Trigger → outcome:** every material decision → auditable human-understandable reasoning.
- **distinct_product_count:** **6/10** primary; weak Buffer, Metricool, Flick/Iris, Predis.
- **Manual:** presence **1**, frequency **6/6** as explanatory rationale, though without formal evidence refs.
- **Research:** R7B/R7C/R8/R9 strong.
- **Evidence / strength:** provenance + product UX / **HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** evidence reference requirement is invariant; confidence formula `OPEN_EVAL`.
- **Sources:** R7D `:178-190`; R7C `:1516-1625`; R9 `:1001-1500`.
- **Caution:** no hidden chain-of-thought is required; concise rationale and evidence references are.

---

## B — Prescription actions

### B01 — Prescribe a content concept / idea
- **Definition:** propose a concrete customer-specific content concept tied to diagnosis/evidence.
- **Layer / actor:** B / Coach.
- **Trigger → outcome:** content opportunity → content intent suitable for Content Studio.
- **distinct_product_count:** **10/10**.
- **Manual:** **1; 6/6**.
- **Research:** R9 strong.
- **Evidence / strength:** market recurrence + sample corroboration / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** variable by business/evidence.
- **Sources:** R7D `:199-203`; R9 `:501-1000`; manual 01 `:1291-1299`; manual 02 `:99-160`; manual 06 `:55-75`.
- **Merge:** idea, content suggestion, topic suggestion, next post concept.

### B02 — Prescribe content pillars, mix and forward plan/calendar
- **Definition:** propose a bounded mix of themes/formats and forward content slots aligned to objective/capacity.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **10/10** planning; calendar primary **9/10**, weak Socialinsider.
- **Manual:** **1;6/6**.
- **Research:** R7B/R7C/R9 strong.
- **Evidence / strength:** high recurrence / **HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** frequency/cadence `BUSINESS_INPUT|CONTROLLED_EXPERIMENT_VARIABLE|OPEN_EVAL`, never universal.
- **Sources:** R7D `:199-203`; Flick dossier `:1-212`; R9 `:791-1000`; manual 01 `:1291-1299`.
- **Caution:** static calendar as authority is rejected.

### B03 — Prescribe hook, script, beat and shot structure
- **Definition:** specify opening/hook, narrative beats, scene/shot sequence, tone, script skeleton and CTA placement.
- **Layer / actor:** B / Coach → Content handoff.
- **distinct_product_count:** **5/10** directly grounded in multimodal/creative intelligence products.
- **Products:** Virlo, vidIQ, Later, Flick/Iris, Predis.
- **Manual:** **1;6/6**.
- **Research:** R9/R8B strong.
- **Evidence / strength:** actual-media + real sample / **HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** creative variable; no fixed duration.
- **Sources:** R7D `:176`; R7B `:1-500`; R9 `:315-1000`; manual 01 `:1001-1033`; manual 06 `:55-75`.
- **Caution:** historical/sample 15–20s duration is not a default.

### B04 — Prescribe a Story journey / sequence
- **Definition:** order Story frames into relationship, education, proof, interaction and conversion journeys.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **3/10** conservative direct-product support: Later, Flick/Iris, Predis.
- **Manual:** **1;6/6**.
- **Research:** R9 support.
- **Evidence / strength:** real sample + adjacent market / **HIGH**.
- **Status / priority:** **USEFUL/CONTEXTUAL / P1**.
- **Treatment:** sequence length/timing are variable.
- **Sources:** Later dossier `:1-197`; Flick dossier `:1-212`; Predis dossier `:1-205`; manual 02 `:9-169`; manual 03 `:9-199`; manual 04 `:9-221`; manual 05 `:9-166`; manual 06 `:9-178`.
- **Merge:** Story script, story sequence, daily story set, journey.

### B05 — Prescribe format / surface
- **Definition:** choose Reel, Story, carousel, static post, live/community surface or combination appropriate to objective/evidence.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **10/10** via content planning.
- **Manual:** **1;6/6**.
- **Research:** R9 strong.
- **Evidence / strength:** market recurrence / **HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** format is context-dependent.
- **Sources:** R7D `:199-203`; R9 `:501-1000`; manual 01 `:1291-1299`.

### B06 — Prescribe an interactive content mechanic
- **Definition:** use poll, question box, slider, keyword reply or similar mechanic when interaction itself serves a learning/relationship/conversion purpose.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;6/6**.
- **Research:** R8/R9 contextual support.
- **Evidence / strength:** real sample, mechanism-level support / **MEDIUM**.
- **Status / priority:** **USEFUL/CONTEXTUAL / P2**.
- **Treatment:** sticker ratio/count `SAMPLE_HEURISTIC`; mechanic choice variable.
- **Sources:** manual 01 `:1037-1070`; manual 02 `:45-90`; manual 03 `:45-65,80-88`; manual 04 `:95-108,163-175`; manual 05 `:13-37`; manual 06 `:122-139`.
- **Caution:** “80% of Stories use a sticker” is rejected as a default.

### B07 — Prescribe proof / testimonial / before-after evidence
- **Definition:** recommend customer proof, transformation, process/result comparison or testimonial when it reduces uncertainty and supports the objective.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;6/6**.
- **Research:** R9 business-specific content adaptation support.
- **Evidence / strength:** repeated real sample / **MEDIUM_HIGH**.
- **Status / priority:** **USEFUL/CONTEXTUAL / P1**.
- **Treatment:** proof format variable; truthfulness invariant.
- **Sources:** manual 01 `:1016-1023,1208-1210`; manual 02 `:54-81`; manual 03 `:18-21,50-75`; manual 04 `:119-146,193-213`; manual 05 `:78-114,120-137`; manual 06 `:87-118,153-172`.

### B08 — Prescribe CTA / conversion path
- **Definition:** specify a next step such as consultation, booking, qualified DM, keyword reply, contact or information request tied to business intent.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted** for CTA-specific semantics.
- **Manual:** **1;6/6**.
- **Research:** R9 outcome hierarchy strong.
- **Evidence / strength:** repeated real sample + business-outcome logic / **HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** CTA wording/channel `BUSINESS_INPUT` + context variable.
- **Sources:** manual 01 `:1083-1100,1258-1261`; manual 02 `:123-124`; manual 03 `:24-39,68-75,96-99`; manual 04 `:41-47`; manual 05 `:22-37,49-71`; manual 06 `:47-53,91-98`; R9 `:1001-1500`.

### B09 — Prescribe offer, objection-handling or educational angle
- **Definition:** propose education/myth-busting, objection handling, qualification or offer framing justified by audience/business context.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;6/6**.
- **Research:** R9/R8B adaptation support.
- **Evidence / strength:** repeated real sample / **MEDIUM_HIGH**.
- **Status / priority:** **USEFUL/CONTEXTUAL / P1**.
- **Treatment:** offer facts are `BUSINESS_INPUT`; claims require business truth/compliance.
- **Sources:** manual 01 `:1433-1458`; manual 02 `:22-41`; manual 03 `:54-75`; manual 04 `:18-47`; manual 05 `:49-71`; manual 06 `:9-53`.

### B10 — Recommend posting timing
- **Definition:** recommend customer-specific publish windows from first-party activity/history and observed outcomes, optionally using external priors only at cold start.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **4/10** direct timing references: Buffer, Metricool, Later, Predis.
- **Manual:** **1;6/6** with repeated fixed start times.
- **Research:** R9 binding.
- **Evidence / strength:** first-party timing hierarchy / **VERY_HIGH** for method; **LOW** for manual exact hours.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** own timing `FIRST_PARTY_LEARNED`; external studies `COLD_START_PRIOR`; test windows `CONTROLLED_EXPERIMENT_VARIABLE`; manual hours `SAMPLE_HEURISTIC`.
- **Sources:** Later dossier `:1-197`; Buffer `:1-198`; Metricool `:1-212`; Predis `:1-205`; R9 `:501-1000`; manual 02 `:9,45,84-96`; manual 03 `:9-12,92-94,166-169`; manual 04 `:90-91,152-155,185-186`; manual 05 `:9-10,39-42,74-75,147-148`.
- **Caution:** no universal best hour.

### B11 — Prescribe original trend/mechanism adaptation
- **Definition:** turn a validated pattern into an original hook/format/audio/use-case adapted to the customer.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **8/10**; weak Buffer, Metricool.
- **Manual:** **1;2/6** explicit trend references.
- **Research:** R9 strong.
- **Evidence / strength:** market + trend research / **HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** creative details variable.
- **Sources:** R7D `:189`; R9 `:501-1000`; manual 01 `:1190-1207`; manual 02 `:137-144`.
- **Caution:** mechanism adaptation, not copying.

### B12 — Recommend repeat / repurpose / repost of proven content
- **Definition:** identify a prior winning mechanism and propose a justified repeat, update or repurpose.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **5/10** conservative: vidIQ, Buffer, Later, Flick/Iris, Predis.
- **Manual:** **1;1/6**.
- **Research:** R9 supports outcome learning.
- **Evidence / strength:** own-performance evidence / **HIGH** when first-party.
- **Status / priority:** **USEFUL/CONTEXTUAL / P1**.
- **Treatment:** repeat interval `OPEN_EVAL`.
- **Sources:** Buffer dossier `:1-198`; R9 `:1001-1500`; manual 01 `:1291-1299`.

### B13 — Recommend profile/content conversion & discoverability-surface optimization
- **Definition:** recommend changes to profile fields and existing-content presentation metadata — including bio/name/category/contact/highlights/profile positioning, old-post hashtag metadata, Alt Text, and pinned content/comments — when conversion or discoverability friction is diagnosed.
- **Layer / actor:** B / Coach proposal.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;2/6**.
- **Research:** R8/R9 contextual; business truth required.
- **Evidence / strength:** real sample / **MEDIUM**.
- **Status / priority:** **USEFUL/CONTEXTUAL / P2**.
- **Treatment:** exact copy/facts/metadata are `BUSINESS_INPUT`; downstream mutation remains permissioned.
- **Sources:** manual 01 `:99-103,1083-1093,1115-1134`; manual 05 `:22-32`.
- **Caution:** Coach recommends the change; B13 never mutates the account/content surface directly.

### B14 — Recommend creator / local / complementary-business collaboration
- **Definition:** propose a high-fit collaborator, reason, mutual-value concept and measurement plan.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted** from the standardized matrix.
- **Manual:** **1;1/6**.
- **Research:** R8 **strong**.
- **Evidence / strength:** independent Community research / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** target fit/business value variable; outreach volume not fixed.
- **Sources:** R8 `:364-396,537-581,1274-1358`; manual 01 `:1339-1414`.
- **Variants:** creator collab, local micro-creator, cross-promotion, complementary-business collab, educational collab.

### B15 — Recommend a contextual relationship interaction
- **Definition:** propose a meaningful comment/reply/Story interaction only when it adds contextual relationship value.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6**.
- **Research:** R8 strong.
- **Evidence / strength:** Community research / **HIGH**.
- **Status / priority:** **USEFUL/CONTEXTUAL / P1**.
- **Treatment:** no quota; context/relationship dependent.
- **Sources:** R8 `:917-1029,1362-1407`; manual 01 `:1339-1405`.
- **Caution:** generic visibility comments/random likes are rejected defaults.

### B16 — Recommend a strategic follow
- **Definition:** propose following a target only for durable monitoring/relationship value.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6**.
- **Research:** R8 strong but conditional.
- **Evidence / strength:** Community research / **MEDIUM_HIGH**.
- **Status / priority:** **USEFUL/CONTEXTUAL / P2**.
- **Treatment:** no fixed follow quota; action must pass authorization/cooldown.
- **Sources:** R8 `:1033-1122`; manual 01 `:1305-1337,1390-1405`.
- **Caution:** follow-back farming and literal manual quotas are rejected.

### B17 — Recommend warm DM / follow-up / mention / UGC permission
- **Definition:** propose relationship continuation when prior interaction/inbound context creates a legitimate reason.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6** for collaboration follow-up.
- **Research:** R8 strong for inbound/warm/user-initiated, conditional for cold.
- **Evidence / strength:** Community research / **HIGH**.
- **Status / priority:** **SUPPORTED** for inbound/warm; cold is **EXPERIMENT / P2**.
- **Treatment:** bulk send quotas rejected; recipient/context variable.
- **Sources:** R8 `:1126-1270,1411-1451`; manual 01 `:1402-1414`.

### B18 — Recommend a controlled relationship/content experiment
- **Definition:** propose Trial Reel, Close Friends, selective giveaway or high-fit cold outreach as a bounded test with success/review/stop semantics.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **1/10** direct platform-experiment specialist: Later; broader experiment primitive is A17.
- **Manual:** **1;2/6**.
- **Research:** R8/R9 strong.
- **Evidence / strength:** controlled-experiment logic / **HIGH**.
- **Status / priority:** **EXPERIMENT / P2**.
- **Treatment:** exact cohort, duration, reward, threshold `CONTROLLED_EXPERIMENT_VARIABLE`.
- **Sources:** Later `:1-197`; R8 `:1182-1219,1502-1599`; R9 `:501-1000`; manual 01 `:1331-1337`; manual 04 `:94-97`.

### B19 — Emit typed proposed execution/content intent
- **Definition:** package what/why/target/evidence/content/action/timing/measurement/review/stop into a proposal for the correct downstream bounded context.
- **Layer / actor:** B / Coach.
- **distinct_product_count:** **0 asserted** for Vitreum's exact typed contract.
- **Manual:** **0;0/6** as typed system contract.
- **Research:** R7B/R7C/R8/R9/R8B binding.
- **Evidence / strength:** architecture/domain authority / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** schema/version finalization belongs to later integration; semantic separation is invariant.
- **Sources:** R7B `:1501-2000,2001-2483`; R7C `:2050-2143`; R8 `:1805-2000,2674-2728`; R9 `:501-1000`; R8B `:433-640`.
- **Caution:** proposed intent is not authorization or dispatch.

---

## C — Execution / downstream actions (inventory-complete, normally not Coach-owned)

### C01 — Generate/edit/render content asset
- **Definition:** produce final caption/script/image/video/Story/Reel/carousel asset.
- **Layer / actor:** C / Content Studio or shared AI + deterministic media pipeline.
- **distinct_product_count:** **9/10**; weak Socialinsider.
- **Manual:** presence **1;6/6** as prescribed asset creation.
- **Research:** R8B explicitly separates content generation from Coach control.
- **Status / priority:** **NOT_COACH_OWNED / P3**.
- **Treatment:** provider/model `OPEN_EVAL`; business constraints variable.
- **Sources:** R7D `:199-206`; R8B `:503-640,756-787`; all six manual source files.
- **Merge:** write caption, generate post, render Story, edit Reel = downstream creation.

### C02 — Schedule / publish content
- **Layer / actor:** C / Official Social Plane.
- **Definition:** create scheduled publish job or perform publish.
- **distinct_product_count:** **8/10**; weak Virlo, Socialinsider.
- **Manual:** **1;6/6** via literal posting/Story schedules.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Treatment:** exact schedule is authorized execution; recommendation timing stays B10.
- **Sources:** R7D `:195-206`; manual 01 `:1291-1300`; manual 02 `:9-10`; manual 04 `:90-91`; manual 05 `:9-10`.
- **Merge rationale:** scheduling and publishing are one execution capability, distinct from timing recommendation.

### C03 — Respond to / acknowledge owned comments and inbound DM
- **Definition:** reply to or explicitly acknowledge a customer-owned comment (including lightweight comment-like acknowledgement) or respond to an inbound message/message request.
- **Layer / actor:** C / authorized official or Advanced executor.
- **distinct_product_count:** **3/10** conservative operational comparators: Sprout, Hootsuite, Metricool.
- **Manual:** **1;5/6** (reply/Q&A/DM handling appears in sources 01–05; lightweight owned-comment acknowledgement appears in source 01).
- **Research:** R8 strong semantic support for owned-comment/inbound response.
- **Status:** **NOT_COACH_OWNED / P3**; recommendation may be Coach-owned.
- **Sources:** R8 `:917-951,1126-1153,2674-2728`; manual 01 `:574-580,1323-1324`; manual 03 `:80-90`; manual 04 `:41-47`; manual 05 `:35-37`.

### C04 — Story reply / reaction
- **Layer / actor:** C / authorized executor.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6**.
- **Research:** R8 contextual.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** R8 `:1388-1407`; manual 01 `:537-540,574-580`.

### C05 — Mention/tag acknowledgement, UGC permission or reshare
- **Layer / actor:** C / authorized executor.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6** collaboration follow-up.
- **Research:** R8 strong/contextual.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** R8 `:1411-1451`; manual 01 `:1411-1414`.

### C06 — Like or comment on external target content
- **Layer / actor:** C / Advanced or other authorized executor.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6**.
- **Research:** R8: like contextual/lightweight; comment contextual; generic/mass rejected.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** R8 `:955-1029`; manual 01 `:1305-1337,1345-1375`.

### C07 — Follow target / unfollow for hygiene
- **Layer / actor:** C / Advanced executor.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6**.
- **Research:** R8 strategic follow conditional; unfollow hygiene only; follow-back mechanics rejected.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** R8 `:1033-1122`; manual 01 `:1305-1337,1390-1405`.

### C08 — Send outbound DM / collaboration outreach
- **Layer / actor:** C / authorized executor or human.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6**.
- **Research:** R8 warm supported; high-fit cold experiment; bulk rejected.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** R8 `:1157-1241,1274-1358`; manual 01 `:1381-1414`.

### C09 — Apply profile/content/audience-surface mutation
- **Definition:** perform an authorized account-surface change: profile fields (username/name/category/bio/contact/photo/Highlights), existing-post discoverability/presentation metadata (hashtags, Alt Text, pins), or audience-list membership such as Close Friends.
- **Layer / actor:** C / account/profile/content owner plane.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;2/6**.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** manual 01 `:99-103,1083-1093,1115-1134,1331-1337`; manual 05 `:22-32`; R8 `:1502-1529`.
- **Caution:** Coach may recommend B13/B18 semantics, but account/content/audience mutation is downstream and permissioned.

### C10 — Execute deterministic trigger/action workflow
- **Layer / actor:** C / workflow/operating plane.
- **distinct_product_count:** **9/10**; weak Socialinsider.
- **Manual:** **0;0/6** as a software workflow.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** R7D `:197-206`; Metricool `:1-212`; R8B `:433-499`.
- **Caution:** retries/delays/rate limits/idempotency are execution semantics.

### C11 — Perform security/account-ownership chores
- **Definition:** selfie verification, 2FA, recovery email/phone, backup codes.
- **Layer / actor:** C / account owner/Admin.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6**.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** manual 01 `:522-535`.
- **Merge rationale:** these were extracted for completeness but are account-security tasks, not growth actions.

### C12 — Capture real-world raw asset/input
- **Definition:** obtain owner/customer photos, process video, before/after, testimonial, location, service facts or reference media required by a plan.
- **Layer / actor:** C / human/business input, not automated Coach.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;6/6**.
- **Research:** R8B supports AI only after required inputs exist.
- **Status:** **NOT_COACH_OWNED / P3**; Coach may request missing input.
- **Treatment:** `BUSINESS_INPUT`.
- **Sources:** manual 02 `:12-41`; manual 03 `:18-39`; manual 04 `:29-47`; manual 05 `:22-32`; manual 06 `:55-75`; R8B `:503-640`.

### C13 — Execute booking / consultation / lead handoff
- **Layer / actor:** C / business CRM/human/Admin/official messaging.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;5/6**.
- **Research:** R8/R9 business-outcome hierarchy.
- **Status:** **NOT_COACH_OWNED / P3**.
- **Sources:** manual 01 `:1083-1100`; manual 03 `:24-39,96-99`; manual 04 `:41-47`; manual 05 `:22-32,49-71`; manual 06 `:47-53,91-98`.

### C14 — Curate / tune internal Scout research feed and reference set
- **Definition:** apply Interested/Not Interested equivalents or save/bookmark/Collection-style curation on a disposable/internal research identity to improve the research sample and preserve useful references.
- **Layer / actor:** C / internal research tooling.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **1;1/6** as customer-page instruction; retained only as the generalized research-curation job.
- **Research:** R8 explicitly limits feed tuning to internal Scout control.
- **Status:** **NOT_COACH_OWNED / P3** for customer engagement; acceptable internal research operation.
- **Sources:** R8 `:1783-1801`; manual 01 `:31-33,99-101,1305-1309,1319`.
- **Caution:** customer-account saves/Collections are not adopted as a growth-hack default; the preserved semantic job is research curation.

---

## D — Measurement / learning actions

### D01 — Capture first-party content/account result
- **Definition:** persist reach/engagement/profile/action metrics and relevant content/account result after a recommendation/publish.
- **Layer / actor:** D / deterministic Measure + first-party adapters.
- **distinct_product_count:** **10/10**.
- **Manual:** **0;0/6** as formal measurement.
- **Research:** R9 strong.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** observed facts; metric window `OPEN_EVAL`.
- **Sources:** R7D `:172`; R9 `:1001-1500`; R8B `:830-861`.

### D02 — Capture community / relationship result
- **Definition:** record reply, conversation progression, collaboration acceptance, relationship stage change or other Community outcome.
- **Layer / actor:** D / Measure + deterministic relationship state.
- **distinct_product_count:** **0 asserted**.
- **Manual:** **0;0/6** formally.
- **Research:** R8 strong.
- **Status / priority:** **SUPPORTED / P0**.
- **Sources:** R8 `:1968-2020,2068-2100`; R8B `:433-499`.

### D03 — Capture business conversion outcome
- **Definition:** persist qualified inquiry, booking, lead, purchase/revenue or other business objective evidence.
- **Layer / actor:** D / Measure, possibly manual/external input.
- **distinct_product_count:** **4/10** primary; weak Virlo, vidIQ, Socialinsider, Buffer, Flick/Iris, Predis.
- **Products:** Sprout, Hootsuite, Metricool, Later.
- **Manual:** **0;0/6** formal outcome capture.
- **Research:** R8/R9 strong.
- **Evidence / strength:** business outcome / **VERY_HIGH**.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** objective definition `BUSINESS_INPUT`.
- **Sources:** R7D `:193`; R8 `:2104-2134`; R9 `:1001-1500`.
- **Caution:** engagement is not a substitute for conversion outcome.

### D04 — Attribute recommendation → execution → outcome lineage
- **Definition:** join plan/recommendation/action/content identities to observed outcomes without pretending causal certainty.
- **Layer / actor:** D / deterministic Measure/Attribution.
- **distinct_product_count:** **4/10** closed-learning proxy.
- **Manual:** **0;0/6**.
- **Research:** R8/R9/R8B strong.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** lineage persistence is invariant; causal estimator `OPEN_EVAL`.
- **Sources:** R7D `:193`; R8 `:2001-2020`; R9 `:1001-1500`; R8B `:830-861`.

### D05 — Review an experiment at its review condition
- **Definition:** compare observed outcome to success/stop criteria and mark continue/stop/revise.
- **Layer / actor:** D / Coach interpretation over deterministic outcome data.
- **distinct_product_count:** **5/10** primary; five weak.
- **Manual:** **0;0/6** rigorous.
- **Research:** R8/R9 strong.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** review horizon/threshold `CONTROLLED_EXPERIMENT_VARIABLE`.
- **Sources:** R7D `:191`; R8 `:1502-1599,2001-2020`; R9 `:501-1000,1001-1500`.

### D06 — Compare performance by context / format / time / segment / action
- **Definition:** maintain comparable empirical buckets and relative estimates instead of one global average.
- **Layer / actor:** D / deterministic analytics.
- **distinct_product_count:** **10/10** relative-baseline proxy.
- **Manual:** **0;0/6** formal analytics.
- **Research:** R8/R9 strong.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** segmentation/buckets `OPEN_EVAL`.
- **Sources:** R7D `:173`; R8 `:2001-2020`; R9 `:1001-1500`.

### D07 — Update customer-specific timing estimates
- **Definition:** update expected performance of time windows from own outcomes and first-party activity.
- **Layer / actor:** D / deterministic learner.
- **distinct_product_count:** **4/10** direct timing references.
- **Manual:** **0;0/6** as learning; exact hours appear in all six only as prescribed sample.
- **Research:** R9 binding.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** `FIRST_PARTY_LEARNED`; test windows `CONTROLLED_EXPERIMENT_VARIABLE`.
- **Sources:** R9 `:501-1000,1001-1500`; R8A `:1001-1500`; Later `:1-197`.

### D08 — Update empirical tactic / target / content estimates
- **Definition:** update observed success estimates by action, target class, relationship stage, content pattern and context.
- **Layer / actor:** D / deterministic empirical memory.
- **distinct_product_count:** **4/10** primary closed-learning support; six weak.
- **Manual:** **0;0/6** formal.
- **Research:** R8/R9/R8B strong.
- **Status / priority:** **SUPPORTED / P0**.
- **Treatment:** Phase-1 method is empirical memory; bandits/RL `OPEN_EVAL`, not default.
- **Sources:** R7D `:193`; R8 `:2001-2020,2618-2670`; R9 `:1001-1500`; R8B `:830-861`.

### D09 — Synthesize daily/weekly learning
- **Definition:** summarize what worked/failed/changed and the most decision-relevant evidence since the prior review.
- **Layer / actor:** D / Coach synthesis.
- **distinct_product_count:** **4/10** primary outcome-learning products; broader proactive-feed support is 8/10.
- **Manual:** **0;0/6** formal.
- **Research:** R7B/R7C/R9 strong.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** cadence `OPEN_EVAL`; meaningful-change trigger may supersede clock cadence.
- **Sources:** R7C `:2012-2046`; R9 `:1001-1500`; R7D `:186,193`.

### D10 — Revise the next recommendation from observed outcomes
- **Definition:** use learned empirical evidence to change future prioritization/prescription or keep the current plan.
- **Layer / actor:** D→A / Coach.
- **distinct_product_count:** **4/10** primary closed-learning support.
- **Manual:** **0;0/6** formal.
- **Research:** R8/R9/R8B strong.
- **Status / priority:** **SUPPORTED / P0**.
- **Sources:** R7D `:193`; R8 `:2001-2020`; R9 `:1001-1500`; R8B `:830-861`.

### D11 — Expire / suppress a stale recommendation
- **Definition:** invalidate a proposal when source evidence, opportunity window, relationship state or business context is stale.
- **Layer / actor:** D/A / deterministic lifecycle + Coach.
- **distinct_product_count:** **7/10** lifecycle proxy; weak Buffer, Metricool, Predis.
- **Manual:** **0;0/6**.
- **Research:** R8/R9 strong.
- **Status / priority:** **SUPPORTED / P1**.
- **Treatment:** expiry values `OPEN_EVAL`; hard platform limits `POLICY_OR_SAFETY_BOUND`.
- **Sources:** R7D `:175`; R8 `:2024-2187`; R9 `:501-1000`.

### D12 — Capture explicit user feedback on a recommendation
- **Definition:** persist accepted/rejected/helpful/not-relevant feedback as evidence for future prioritization.
- **Layer / actor:** D / product + Coach learning.
- **distinct_product_count:** **1/10** direct strong reference: Sprout.
- **Manual:** **0;0/6**.
- **Research:** R7B/R7C supports feedback-to-learning.
- **Status / priority:** **USEFUL/CONTEXTUAL / P2**.
- **Treatment:** feedback is evidence, not ground truth.
- **Sources:** Sprout dossier `:1-213`; R7B `:501-1500`; R7C `:1501-2000`.

---

# 3. Explicit rejected/default-negative action patterns

These were extracted but do **not** become positive Coach defaults.

| ID | Pattern | Disposition | Exact evidence |
|---|---|---|---|
| R01 | Generic external comments for visibility | `REJECT_DEFAULT` | R8 `:955-994,2411-2439` |
| R02 | Random/mass likes | `REJECT_DEFAULT` | R8 `:1002-1029,2411-2439` |
| R03 | Follow-back farming / fixed follow quotas | `REJECT_DEFAULT` | R8 `:1033-1122`; manual 01 `:1305-1337,1390-1405` |
| R04 | Unfollow because target did not follow back | `REJECT_DEFAULT` | R8 `:1064-1122` |
| R05 | Bulk cold DMs / mechanical send-to-N | `REJECT_DEFAULT` | R8 `:1182-1241,1455-1477` |
| R06 | Bought engagement / engagement pods | `REJECT_DEFAULT` | R8 `:1603-1629` |
| R07 | Static calendar/cadence as authority | `REJECT_DEFAULT` | R7B `:1501-2000`; R7C `:1629-1685` |
| R08 | Copy a viral creative | `REJECT_DEFAULT` | R7B `:1501-2000`; R9 `:1001-1500` |
| R09 | Universal “best posting time” | `REJECT_DEFAULT` | R9 `:501-1000` |
| R10 | Rank target mainly by follower count | `REJECT_DEFAULT` | R8 `:400-432,843-871` |
| R11 | Generic AI advice without evidence | `REJECT_DEFAULT` | R7C `:1629-1685,2189-2227`; R8B `:616-640` |
| R12 | Content-generation volume or long checklist as “intelligence” | `REJECT_DEFAULT` | R7B `:1501-2000`; R7C `:1428-1500,1629-1685` |
| R13 | Customer-page Interested/Not Interested as growth engagement tactic | `REJECT_DEFAULT` for customer; internal Scout only | R8 `:1783-1801`; manual 01 `:1305-1309` |
| R14 | Fixed/bulk platform-sensitive interaction or audience-mutation quotas/pacing as product defaults | `REJECT_DEFAULT` | R8 `:1502-1521,2124-2187,2411-2439,2443-2455`; manual 01 `:1305-1414` |
| R15 | Engagement-bait / forced share-send prompts disconnected from recipient or content value | `REJECT_DEFAULT` | R8 `:1481-1498` |

---

# 4. Numeric / timing / quota / cadence adjudication

No literal number becomes a Vitreum default unless its evidence class justifies it.

| Observed parameter/rule | Source example | Taxonomy | R9A disposition |
|---|---|---|---|
| Material claims must retain provenance | R9 `:183-223` | `TRUE_INVARIANT` | Keep invariant |
| NO_ACTION must be possible | R8 `:2443-2455,3101-3107` | `TRUE_INVARIANT` | Keep invariant |
| External writes require authorization | Project Reference + R8 `:1982-1995,2674-2728` | `POLICY_OR_SAFETY_BOUND` | Keep outside Coach decision |
| Platform hard limits / safety stops | R8/R8A | `POLICY_OR_SAFETY_BOUND` | Runtime policy; never heuristic |
| Customer objective, capacity, budget, geography, language, exclusions | Business Truth | `BUSINESS_INPUT` | Required context |
| Own follower-active windows / own historical timing | R9 `:501-1000` | `FIRST_PARTY_LEARNED` | Primary timing method |
| Own content/action/business outcome estimates | R8/R9 learning | `FIRST_PARTY_LEARNED` | Update from outcomes |
| Experiment cohort, review horizon, variable, success threshold | R8 `:1502-1599`; R9 `:501-1000` | `CONTROLLED_EXPERIMENT_VARIABLE` | Set per test, not globally |
| External generic timing studies | R9 timing hierarchy | `COLD_START_PRIOR` | Replace with first-party evidence |
| Manual “20 min before Story” | manual 01 `:537-540,574-580` | `SAMPLE_HEURISTIC` | Do not freeze |
| Manual “80% interactive stickers” | manual 01 `:540-541,577-578` | `SAMPLE_HEURISTIC` | Do not freeze |
| Manual “+20% activity on posting day” | manual 01 `:518,654,736,818,900,997` | `SAMPLE_HEURISTIC` | Do not freeze |
| Manual 30–45m follow/unfollow spacing | manual 01 `:516,652,734,816,898,994` | `SAMPLE_HEURISTIC` | Reject as product default; safety runtime separate |
| Manual target “1500 following” | manual 01 `:902-915,1339-1386` | `SAMPLE_HEURISTIC` | Keep segmentation idea, reject literal target |
| Manual follow/unfollow counts (5/10/15/20/25/30/40/50–70) | manual 01 `:1305-1414` | `SAMPLE_HEURISTIC` | `REJECT_DEFAULT` |
| Manual Story reactions 30–35/day | manual 01 `:574-580` | `SAMPLE_HEURISTIC` | `REJECT_DEFAULT` quota |
| Manual exact Story starts 09:00/10:00/11:00/12:00 etc. | manual 02 `:9,45,84-96`; 03 `:9-12,92-94,166-169`; 04 `:90-91,152-155,185-186`; 05 `:9-10,39-42,74-75,147-148` | `SAMPLE_HEURISTIC` | Do not generalize |
| Manual fixed posting days/content schedule | manual 01 `:1291-1300` | `SAMPLE_HEURISTIC` unless owner capacity makes it `BUSINESS_INPUT` | No global cadence |
| Manual 5–7 Q-box answers | manual 01 `:1063-1070`; manual 02 `:84-91` | `SAMPLE_HEURISTIC` | No default |
| Manual 3–5 lifestyle Stories | manual 06 `:122-124` | `SAMPLE_HEURISTIC` | No default |
| R8 shortlist “3–10” examples | R8 `:436-452` | `SAMPLE_HEURISTIC` | No quota |
| R8 daily outputs examples 0/2/7 | R8 `:2443-2455` | `SAMPLE_HEURISTIC` illustration | Principle = quality can be zero |
| R8 48–72h-like experiment examples | R8 experiment sections | `CONTROLLED_EXPERIMENT_VARIABLE` | Test-specific only |
| R7C “0–3 decisions/day” | R7C `:1961-2000` | `OPEN_EVAL` | Attention budget not frozen |
| Sprout 7-day baseline / max-three highlights | Sprout dossier `:1-213` | `OPEN_EVAL` | Competitor mechanism only |
| Socialinsider Today/This Week grouping | Socialinsider `:1-183` | `OPEN_EVAL` | UX grouping only |
| Virlo daily/weekly/monthly/Smart/cron | Virlo `:1-244` | `OPEN_EVAL` | Provider cadence variants |
| Historical 700K + 5x viral gate | historical Trend research summarized by R9/R7 | `SAMPLE_HEURISTIC` | Rejected universal gate |
| Trend recurrence minimum | R9 `:465-1000` | `OPEN_EVAL` | Must calibrate |
| Trend lifecycle windows / velocity / confidence | R9 `:501-1000` | `OPEN_EVAL` | Must calibrate |
| Opportunity/recommendation expiry | R8/R9 | `OPEN_EVAL` | Context-dependent |
| Community cooldown exact values | R8 `:2140-2187` | `OPEN_EVAL` unless hard policy | Context-dependent |
| Model/provider/effort/pricing | R8B / shared AI boundary | `OPEN_EVAL` | Not an action default |
| Daily/weekly Coach cadence itself | R7B/R7C/R9 | `OPEN_EVAL` | May be clock- or change-triggered |
| Exact rank/confidence formulas | R8/R9 | `OPEN_EVAL` | Must be evaluated |

---

# 5. Manual Coach internal-frequency audit

The six manual files are one independent Coach. Frequency below means “number of source files containing the concept,” not six independent endorsements.

| Concept | Frequency | Exact source evidence |
|---|---:|---|
| Asset-specific Story/content programming | **6/6** | 01 `:1001-1070`; 02 `:9-169`; 03 `:9-199`; 04 `:9-221`; 05 `:9-166`; 06 `:9-178` |
| Specific hook/script/copy | **6/6** | same six source ranges |
| Interactive poll/question/slider/keyword mechanic | **6/6** | 01 `:1037-1070`; 02 `:17-29,84-91`; 03 `:45-65,80-88`; 04 `:95-108,163-175`; 05 `:13-37`; 06 `:122-139` |
| Consultation/booking/DM/contact CTA | **6/6** | 01 `:1083-1100,1258-1261`; 02 `:123-124`; 03 `:24-39,68-75,96-99`; 04 `:41-47`; 05 `:22-37,49-71`; 06 `:47-53,91-98` |
| Before/after/process/proof content | **6/6** | 01 `:1016-1023`; 02 `:54-81`; 03 `:18-21,50-75`; 04 `:119-146,193-213`; 05 `:78-114,120-137`; 06 `:87-118,153-172` |
| Exact Story/post start time or literal cadence | **6/6** | 01 `:999-1037,1101-1137`; 02 `:9,45,84-96`; 03 `:9-12,92-94,166-169`; 04 `:90-91,152-155,185-186`; 05 `:9-10,39-42,74-75,147-148`; 06 `:77-84` |
| Raw photo/video/service asset requirement | **6/6** | all six source files |
| Educational/myth/objection angle | **6/6** | 01 `:1433-1487`; 02 `:22-41`; 03 `:54-75`; 04 `:18-47`; 05 `:49-71`; 06 `:9-53` |
| Personal/lifestyle/relationship Story | **6/6** | 01 `:1032-1033`; 02 `:44-64`; 03 `:42-47,77-90`; 04 `:90-103,159-165`; 05 `:9-19`; 06 `:80-85,122-139` |
| Trend-specific adaptation | **2/6** | 01 `:1190-1207`; 02 `:131-144` |
| Profile/Highlight conversion optimization | **2/6** | 01 `:1083-1093,1115-1134`; 05 `:22-32` |
| Collaboration / partner / micro-creator outreach | **1/6** | 01 `:1339-1414` |
| External engagement quotas / follow-unfollow regimen | **1/6** | 01 `:1301-1414` and repeated earlier blocks |
| Close Friends relationship experiment | **1/6** | 01 `:1331-1337` |
| Reply-based giveaway experiment | **1/6** | 04 `:94-97` |
| Security/account-recovery chores | **1/6** | 01 `:522-535` |
| Internal Explore Interested/Not Interested tuning | **1/6** | 01 `:1305-1309` |

**Interpretation:** high within-sample repetition increases confidence that these were core elements of this coach's operating system; it does **not** increase independent market recurrence or prove efficacy.

---

# 6. Dedupe ledger

This is the single conceptual merge pass applied after extraction.

| Extracted variants | Canonical merge | Why merged |
|---|---|---|
| listening, trend research, competitor discovery, hashtag/location search, research jobs | A02 | all refresh current public evidence |
| account analytics, post analytics, follower activity, own performance | A03 | all first-party evidence refresh |
| citations, evidence refs, provider IDs, source links | A04 | one provenance/dedupe responsibility |
| viral score, anomaly, top performer, outlier | A05 | all compare against relevant baseline |
| significance gate, enough data, confidence gate, Not Enough Data | A06 | same evidence sufficiency decision |
| multimodal diagnosis, deep tagging, selected-Reel analysis | A07+A08 | select first, understand second |
| repeated audio, repeated hook, format trend, lifecycle, momentum | A09 | one recurrence/lifecycle mechanism |
| audit, risk/opportunity class, bottleneck, diagnosis | A10 | same business-relevant diagnosis |
| competitor comparison, theme/format gap, own-vs-peer benchmark | A11 | one comparative gap action |
| creator/local/complementary discovery + target class | A12 | one target graph discovery/classification action |
| hard gate + target grade + fresh opportunity grade | A13 | preserved as ordered substeps, not separate user-facing actions |
| prior interaction, saturation, cooldown, relationship stage | A14 | one relationship-state action |
| highlight ranking, next best action, attention budget | A15 | one prioritization action |
| trend adaptation, “make this fit my brand,” originalize pattern | A16/B11 | A16 decides applicability; B11 states the content prescription |
| Trial Reel, controlled CTA test, timing test, Close Friends test | A17/B18 | A17 defines experiment; B18 is the specific prescribed experiment |
| daily brief, weekly brief, proactive insight feed | A18/D09 | A18 decides now; D09 summarizes learned outcomes |
| silence, observe, hold, Not Enough Data, no change | A19 | one valid abstention family |
| what/why, evidence drilldown, source citation, uncertainty | A20 | one explanation contract |
| idea/topic/post concept | B01 | one content-concept action |
| pillars, mix, cadence, calendar, forward plan | B02 | one planning prescription; cadence remains variable |
| hook/script/scenes/shot list/beat | B03 | one creative-structure prescription |
| Story script, Story sequence, Story journey | B04 | one Story-specific prescription |
| Reel/Story/carousel/static | B05 | one surface/format choice |
| poll/question/slider/keyword reply | B06 | one interactive-mechanic family |
| before-after/testimonial/customer proof/process proof | B07 | one proof family |
| DM/booking/contact/keyword/consultation CTA | B08 | one conversion-path prescription |
| myth-bust/education/offer/objection/qualification | B09 | one audience-framing prescription |
| best time/posting window | B10 | one customer-specific timing action |
| repeat/repost/repurpose winning content | B12 | one reuse action |
| bio/name/category/highlights + old-post hashtag metadata/Alt Text/pins | B13/C09 | one conversion/discoverability-surface family; recommend vs execute kept separate |
| Close Friends experiment + audience membership mutation | B18/C09 | experiment recommendation stays separate from authorized audience-list mutation |
| save/bookmark/Collection for research curation | A02/A04/C14 | collect/normalize evidence and curate the internal research reference set; not adopted as customer engagement gaming |
| creator/local/complementary collaboration | B14 | one collaboration prescription family |
| comment/reply/like relationship touch | B15 | one semantic interaction recommendation; execution separated |
| inbound/warm DM/mention/UGC continuation + natural contextual share/send | B17/C08 | one legitimate relationship-continuation family; execution separated |
| generated caption/image/video + edit/render | C01 | downstream content production |
| scheduled publish + immediate publish + optional Broadcast/Notes surface | C02 | downstream publish capability after B05/B06 surface choice |
| owned comment reply/acknowledgement + inbound DM/message-request reply | C03 | owned inbound interaction execution |
| external like/comment | C06 | external interaction execution |
| follow + hygiene unfollow | C07 | account-graph mutation execution |
| warm/cold/collab outreach send | C08 | outbound execution |
| workflow trigger/delay/status/retry | C10 | execution engine, never Coach intelligence |
| metrics + action/content result | D01 | content/account result |
| reply/collab/relationship stage result | D02 | community result |
| lead/booking/revenue | D03 | business outcome |
| recommendation→execution→outcome join | D04 | lineage/attribution |
| experiment result review | D05 | formal experiment learning |
| segmented comparisons | D06 | empirical comparison |
| timing learner | D07 | timing-specific empirical update |
| tactic/target/content estimates | D08 | general empirical memory |
| revise/continue/stop next recommendation | D10 | closed learning decision |

No second canonicalization pass was performed.

---

# 7. Market recurrence / contribution audit

## 7.1 Standardized ten-product matrix

| Product | Counted once? | Dossier fully read | Main independently recurring contributions |
|---|---|---|---|
| Virlo | yes | `competitors/growth-coach/virlo.md:1-244` | public research, relative outliers, trends, selected-media semantics, diagnosis/prescription, adaptive refresh |
| vidIQ | yes | `competitors/growth-coach/vidiq.md:1-251` | research, audit/diagnosis, ideas, outliers, multimodal analysis, jobs/follow-up |
| Socialinsider | yes | `competitors/growth-coach/socialinsider.md:1-183` | own+competitor evidence, meaningful-change gate, proactive insights, NO_ACTION |
| Sprout Social | yes | `competitors/growth-coach/sprout-social.md:1-213` | listening, anomaly/significance, bounded attention, evidence drilldown, feedback |
| Hootsuite | yes | `competitors/growth-coach/hootsuite.md:1-193` | connected intelligence, citations, cross-context recommendations, governance |
| Buffer | yes | `competitors/growth-coach/buffer.md:1-198` | first-party analytics, Takeaways, top-post pattern, repeat/repost, creation handoff |
| Metricool | yes | `competitors/growth-coach/metricool.md:1-212` | analytics, competitor observation, planning, deterministic workflow |
| Later | yes | `competitors/growth-coach/later.md:1-197` | first-party timing, trends/lifecycle, pillars, Trial Reel, approval, iteration |
| Flick/Iris | yes | `competitors/growth-coach/flick-iris.md:1-212` | persistent strategy context, pillars/mix/calendar, trend adaptation, approval |
| Predis.ai | yes | `competitors/growth-coach/predis-ai.md:1-205` | competitor analysis, content generation, timing, calendar, approval/publish |

Cross-product recurrence authority: `VITREUM_GROWTH_COACH_COMPETITOR_KNOWLEDGE_BASE_2026-12-11.md:94-104,169-206`.

Depth evidence used without extra recurrence:
- `VITREUM_GROWTH_COACH_HANDS_ON_COMPETITOR_MASTERY_2026-12-10.md:1-2483`
- `VITREUM_GROWTH_COACH_DEEP_COMPETITOR_MASTERY_REFRESH_2026-12-10.md:1-2747`
- `VITREUM_GROWTH_COACH_COMPETITOR_KNOWLEDGE_BASE_2026-12-11.md:1-710`

## 7.2 Primary recurrence ranking

This ranking is based first on S/P independent-product count, then evidence authority/business relevance. Fine-grained R8/R9 actions can outrank higher recurrence when their evidence authority is materially stronger.

**Tier 1 — pervasive market recurrence (10/10 primary):**
- A01 business context
- A03 first-party evidence
- A05 relative baselines/outliers
- A10 diagnosis
- B01 content idea
- B02 planning/mix
- B05 format/surface
- D01 first-party result capture
- D06 contextual relative comparison

**Tier 2 — very broad market recurrence (8–9/10 primary):**
- A02 public discovery (9)
- A06 evidence gating (9)
- A11 competitor/peer benchmark (9)
- A15 prioritization/prescription (9)
- A16 customer-specific trend adaptation (8)
- A18 proactive/decision synthesis (8)
- B11 trend adaptation (8)
- C01 content generation (9; not Coach-owned)
- C02 publish/schedule (8; not Coach-owned)
- C10 trigger/action automation (9; not Coach-owned)

**Tier 3 — specialized but recurrent (4–7/10 primary):**
- A04 provenance/source grounding (6)
- A07/A08 selected-media understanding (5)
- A09 lifecycle (7)
- A17 experiment primitive (5)
- A19 explicit NO_ACTION (5)
- A20 evidence-grounded explanation (6)
- B03 creative structure (5)
- B10 timing (4 direct)
- B12 repurpose/repost (5)
- D03/D04/D08/D10 closed business-outcome learning (4)
- D05 experiment review (5)
- D07 timing learner (4)
- D11 expiry/lifecycle (7)

**Tier 4 — independent research / real-sample strong despite low market count:**
- A12 community target discovery/classification
- A13 eligibility/relevance/opportunity separation
- A14 relationship/cooldown/saturation
- B06 interactive mechanic
- B07 proof/testimonial
- B08 conversion CTA
- B09 offer/objection education
- B13 profile conversion recommendation
- B14 collaboration
- B15 contextual relationship interaction
- B16 strategic follow
- B17 warm relationship continuation
- B18 controlled relationship/content experiment
- B19 typed proposed handoff
- D02 community outcome
- D12 explicit feedback

These are retained because R8/R9 and/or the manual sample provide stronger semantic/business evidence than raw competitor recurrence alone.

---

# 8. Completeness audit

## 8.1 Mandatory corpus checklist

| Corpus item | Fully read in extraction pass? | Used in dedupe/audit? |
|---|---:|---:|
| Virlo dossier | yes, `:1-244` | yes |
| vidIQ dossier | yes, `:1-251` | yes |
| Socialinsider dossier | yes, `:1-183` | yes |
| Sprout Social dossier | yes, `:1-213` | yes |
| Hootsuite dossier | yes, `:1-193` | yes |
| Buffer dossier | yes, `:1-198` | yes |
| Metricool dossier | yes, `:1-212` | yes |
| Later dossier | yes, `:1-197` | yes |
| Flick/Iris dossier | yes, `:1-212` | yes |
| Predis.ai dossier | yes, `:1-205` | yes |
| R7B hands-on competitor mastery | yes, `:1-2483` | yes, depth only; no extra recurrence |
| R7C deep competitor refresh | yes, `:1-2747` | yes, depth only; no extra recurrence |
| R7D competitor KB | yes, `:1-710` | yes, recurrence anchor |
| R8 Community Intelligence | yes, `:1-3113` | yes |
| R9 Trend/Content Intelligence | yes, `:1-1551` | yes |
| R8A feasibility audit | yes, `:1-1747` | yes |
| R8B mechanism/AI boundary | yes, `:1-1250` | yes |
| Manual README | yes, `:1-80` | yes |
| Manual SOURCE_MANIFEST | yes, `:1-34` | yes |
| Manual NORMALIZED_DOSSIER | yes, `:1-338` | yes, extraction index only |
| Manual AUTOMATION_MAP | yes, `:1-85` | yes, ownership index only |
| Manual EVIDENCE_COMPARISON | yes, `:1-133` | yes, authority/caution index |
| Manual source 01 | yes, `:1-1487` | yes |
| Manual source 02 | yes, `:1-169` | yes |
| Manual source 03 | yes, `:1-199` | yes |
| Manual source 04 | yes, `:1-221` | yes |
| Manual source 05 | yes, `:1-166` | yes |
| Manual source 06 | yes, `:1-178` | yes |

## 8.2 Required semantic-domain coverage

| Domain | Canonical coverage |
|---|---|
| Business context/objective | A01 |
| Public discovery | A02, A11, A12 |
| First-party evidence | A03 |
| Provenance/dedupe | A04 |
| Baselines/outliers | A05 |
| Evidence sufficiency | A06 |
| Media understanding | A07-A08 |
| Trend/audio/format lifecycle | A09 |
| Diagnosis/prioritization | A10, A15 |
| Content opportunity/adaptation | A11, A16, B01-B12 |
| Community target/opportunity | A12-A14 |
| Experimentation | A17, B18, D05 |
| Daily/weekly brief | A18, D09 |
| NO_ACTION | A19 |
| Explainability | A20 |
| Conversion/profile/collaboration | B08-B17 |
| Typed handoff | B19 |
| Execution boundary | C01-C14 |
| Content/account outcomes | D01 |
| Community outcomes | D02 |
| Business outcomes | D03 |
| Attribution/lineage | D04 |
| Empirical learning | D06-D10 |
| Expiry/feedback | D11-D12 |
| Rejected spam/folklore | R01-R14 |
| Numeric/timing taxonomy | Section 4 |

## 8.3 Completeness conclusions

- **All 10 products:** checked exactly once for independent recurrence.
- **All 6 manual source extracts:** checked to EOF; manual internal frequency recorded separately.
- **R8 Community:** checked; strong/conditional/experiment/rejected tactic dispositions represented.
- **R9 Trend/Content:** checked; outlier/fingerprint/lifecycle/timing/content/learning represented.
- **R8A:** checked; feasibility does not redefine semantic ownership.
- **R8B:** checked; AI/deterministic/control boundary represented.
- **C-layer operations:** retained for exhaustive extraction but marked `NOT_COACH_OWNED`.
- **Weak/manual numbers:** explicitly classified rather than silently adopted.
- **No action family found in the mandatory corpus remains intentionally outside the canonical groups without a rejection or non-owned disposition.**

---


## 8.4 Normalized per-action record schema

The rich records in Sections 2–3 are human-readable. This appendix is the **field-complete normalized representation required by the R9A handoff**. Each line uses the exact schema keys. `exact_source_refs` points to the evidence used for the canonical decision; the richer record above contains additional refs.

```text
A01 | canonical_name=Interpret persistent business context and objective | operational_definition=read Business Truth/objective/audience/offer/capacity/exclusions before advice | action_layer=A | actor=Coach | trigger_context=strategy cycle or material business change | intended_outcome=business-specific recommendations | distinct_product_count=10 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R7B,R7C,R8,R9,R8B | evidence_authority=BUSINESS_TRUTH+MARKET | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=business facts BUSINESS_INPUT; no generic fixed goal | exact_source_refs=R7D:183-193;R7C:2050-2143;R8B:433-499 | source_variants=brand hub/business hub/role-job/strategy state | merge_rationale=all represent persistent customer context | contradictions_or_caution=AI does not own Business Truth | candidate_priority=P0
A02 | canonical_name=Refresh public niche/competitor/trend evidence | operational_definition=collect current public accounts/content/topics/hashtags/locations/audio/competitor evidence | action_layer=A | actor=Evidence acquisition feeding Coach | trigger_context=research cycle or meaningful-change trigger | intended_outcome=fresh public evidence | distinct_product_count=9 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8,R9,R8A | evidence_authority=VERIFIED_PUBLIC_DATA | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=cadence OPEN_EVAL | exact_source_refs=R7D:169-179;R8:707-816;R9:239-313 | source_variants=listening/research job/hashtag-location search/trend alert | merge_rationale=all refresh public evidence | contradictions_or_caution=Scout sample is personalized not global truth;Buffer only W | candidate_priority=P0
A03 | canonical_name=Refresh first-party account/content/outcome evidence | operational_definition=read own account/content/audience and available outcome data | action_layer=A | actor=First-party adapter+Coach consumer | trigger_context=strategy/review cycle | intended_outcome=customer-specific truth | distinct_product_count=10 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9,R8A,R8B | evidence_authority=CUSTOMER_FIRST_PARTY | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=observed facts;derived estimates FIRST_PARTY_LEARNED | exact_source_refs=R7D:169-179;R9:501-1500;R8B:433-499 | source_variants=account analytics/post history/follower activity/outcomes | merge_rationale=all are first-party evidence refresh | contradictions_or_caution=engagement is signal not business success | candidate_priority=P0
A04 | canonical_name=Normalize/dedupe/preserve evidence provenance | operational_definition=canonicalize identities,dedupe observations,preserve source and timestamps | action_layer=A | actor=Deterministic evidence layer | trigger_context=evidence ingest | intended_outcome=auditable non-duplicated evidence | distinct_product_count=6 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9,R8B | evidence_authority=PROVENANCE_CONTRACT | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=traceability TRUE_INVARIANT;provider shape replaceable | exact_source_refs=R7D:178-179;R9:183-223 | source_variants=citations/evidence refs/provider IDs/source URLs | merge_rationale=one provenance responsibility | contradictions_or_caution=4 products only W | candidate_priority=P0
A05 | canonical_name=Compute relative baselines and outliers | operational_definition=compare item/account performance to relevant entity/context baseline | action_layer=A | actor=Deterministic analytics | trigger_context=new performance/public evidence | intended_outcome=identify unusual candidates | distinct_product_count=10 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R9,R7B,R7C | evidence_authority=FIRST_PARTY+VERIFIED_PUBLIC_DATA | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=formula/threshold OPEN_EVAL;700K+5x SAMPLE_HEURISTIC | exact_source_refs=R7D:169-179;R9:239-313 | source_variants=viral score/anomaly/top performer/outlier | merge_rationale=same relative-performance decision | contradictions_or_caution=outlier alone is not trend | candidate_priority=P0
A06 | canonical_name=Gate on evidence sufficiency/significance | operational_definition=decide if evidence quality,independence,freshness justify claim/action | action_layer=A | actor=Deterministic gate+Coach | trigger_context=before material recommendation | intended_outcome=act/experiment/abstain with calibrated uncertainty | distinct_product_count=9 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9 | evidence_authority=EVIDENCE_POLICY | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=minima/confidence OPEN_EVAL | exact_source_refs=R7D:178-193;R8:822-903;R9:465-1000 | source_variants=significance/enough-data/confidence/Not Enough Data | merge_rationale=one evidence gate | contradictions_or_caution=Predis W;competitor fixed windows not defaults | candidate_priority=P0
A07 | canonical_name=Select media for deeper understanding | operational_definition=select only metadata survivors whose semantics can change decision | action_layer=A | actor=Deterministic selector | trigger_context=metadata-filtered survivor set | intended_outcome=bounded deep-analysis cost | distinct_product_count=5 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R9,R8B | evidence_authority=VERIFIED_PUBLIC_DATA | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=survivor budget OPEN_EVAL | exact_source_refs=R7D:176;R9:315-461;R8B:503-640 | source_variants=selected-media/deep-tagging/multimodal escalation | merge_rationale=all decide what deserves deep analysis | contradictions_or_caution=do cheap filters first | candidate_priority=P1
A08 | canonical_name=Understand selected media and reusable mechanism | operational_definition=extract hook,theme,visual/audio structure,format,tone,CTA from selected media | action_layer=A | actor=Central AI media-understanding task | trigger_context=selected media refs | intended_outcome=structured observed/inferred features | distinct_product_count=5 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9,R8B | evidence_authority=ACTUAL_MEDIA | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=model/provider OPEN_EVAL;observed-vs-inferred explicit | exact_source_refs=R7D:176;R9:315-461;R8B:503-640 | source_variants=Reel diagnosis/deep tagging/scene-hook analysis | merge_rationale=one media-understanding action | contradictions_or_caution=AI does not own IDs/metrics | candidate_priority=P0
A09 | canonical_name=Fingerprint patterns and assign lifecycle | operational_definition=canonicalize pattern and compute recurrence,recency,velocity,lifecycle | action_layer=A | actor=Deterministic lifecycle engine+semantic fingerprint | trigger_context=repeated evidence observations | intended_outcome=typed trend state | distinct_product_count=7 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R9 | evidence_authority=RECURRENT_PUBLIC_PATTERN | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=recurrence/windows/velocity/confidence/expiry OPEN_EVAL | exact_source_refs=R7D:174-176;R9:315-1000;R7C:2231-2257 | source_variants=audio trend/format trend/hook recurrence/lifecycle | merge_rationale=same recurrence-lifecycle mechanism | contradictions_or_caution=Buffer/Metricool/Predis W;provider trending flag is evidence only | candidate_priority=P0
A10 | canonical_name=Diagnose growth/content/community bottleneck | operational_definition=synthesize context+first-party+public evidence into current bottleneck/opportunity | action_layer=A | actor=Coach reasoning | trigger_context=evidence-ready strategy cycle | intended_outcome=explicit evidence-grounded diagnosis | distinct_product_count=10 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R7B,R7C,R8,R9,R8B | evidence_authority=MULTI_SOURCE_SYNTHESIS | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=taxonomy/version variable | exact_source_refs=R7D:185-193;R7C:2050-2143;R8B:503-640 | source_variants=audit/anomaly/risk-opportunity/bottleneck | merge_rationale=same diagnosis decision | contradictions_or_caution=generic unsupported diagnosis rejected | candidate_priority=P0
A11 | canonical_name=Benchmark own/peer/competitor patterns and identify gaps | operational_definition=compare own mix/performance to relevant peers to locate missing themes/formats/positions | action_layer=A | actor=Analytics+Coach | trigger_context=enough comparable evidence | intended_outcome=gap/opportunity hypotheses | distinct_product_count=9 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R9 | evidence_authority=FIRST_PARTY+VERIFIED_PUBLIC_DATA | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=peer set/window OPEN_EVAL or BUSINESS_INPUT | exact_source_refs=R7D:171-177;R9:183-313 | source_variants=competitor tracking/theme-format comparison/content gap | merge_rationale=same comparative-gap action | contradictions_or_caution=Buffer W | candidate_priority=P1
A12 | canonical_name=Discover and classify community targets | operational_definition=find candidate peers,complements,local hubs,creators,partners,communities and assign class | action_layer=A | actor=Discovery+Coach | trigger_context=community research cycle | intended_outcome=candidate target graph | distinct_product_count=9 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=VERIFIED_PUBLIC_DATA+COMMUNITY_RESEARCH | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=shortlist OPEN_EVAL;exclusions BUSINESS_INPUT | exact_source_refs=R7D:171-177;R8:707-816;manual01:1339-1405 | source_variants=creator/local/complementary target search | merge_rationale=one target graph discovery action | contradictions_or_caution=Buffer W | candidate_priority=P1
A13 | canonical_name=Evaluate community eligibility,relevance,opportunity | operational_definition=apply hard exclusions then durable target relevance then fresh opportunity | action_layer=A | actor=Gate+Coach | trigger_context=candidate target+fresh evidence | intended_outcome=eligible graded opportunity or no action | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=weights/thresholds OPEN_EVAL;exclusions BUSINESS_INPUT/POLICY_OR_SAFETY_BOUND | exact_source_refs=R8:822-951,2024-2064 | source_variants=hard gate/target grade/opportunity grade | merge_rationale=ordered substeps of one target decision | contradictions_or_caution=route feasibility cannot inflate opportunity | candidate_priority=P0
A14 | canonical_name=Maintain relationship/cooldown/saturation state | operational_definition=track prior interactions,relationship stage,pending/recent actions,cooldown,saturation,expiry | action_layer=A | actor=Deterministic state | trigger_context=community decision | intended_outcome=avoid spam/repetition and preserve timing context | distinct_product_count=0 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R8B | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=cooldown/expiry OPEN_EVAL;hard limits POLICY_OR_SAFETY_BOUND | exact_source_refs=R8:2068-2187;R8B:433-499 | source_variants=relationship stage/saturation/cooldown/prior-touch | merge_rationale=one relationship-state action | contradictions_or_caution=no universal cooldown | candidate_priority=P1
A15 | canonical_name=Prioritize next action/opportunity | operational_definition=rank eligible interventions by business value,evidence,relevance,freshness,capacity,risk | action_layer=A | actor=Coach | trigger_context=multiple eligible opportunities | intended_outcome=small ordered decision set | distinct_product_count=9 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R7B,R7C,R8,R9 | evidence_authority=MARKET+BUSINESS_RELEVANCE | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=ranking formula OPEN_EVAL | exact_source_refs=R7D:185-193;R7C:1961-2000;R8:907-912 | source_variants=highlight ranking/next-best-action/attention budget | merge_rationale=same prioritization action | contradictions_or_caution=Metricool W;do not optimize action count | candidate_priority=P0
A16 | canonical_name=Adapt public pattern to customer business | operational_definition=judge applicability and transform mechanism into original customer-specific hypothesis | action_layer=A | actor=Coach reasoning | trigger_context=relevant pattern+Business Truth | intended_outcome=adapted hypothesis or rejection | distinct_product_count=8 | manual_sample_presence=1 | manual_sample_internal_frequency=2 | independent_research_corroboration=R9,R8B | evidence_authority=PUBLIC_PATTERN+BUSINESS_TRUTH | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=creative adaptation variable;originality invariant | exact_source_refs=R7D:185-193;R9:501-1500;R8B:756-787 | source_variants=brand adaptation/applicability/originalization | merge_rationale=one applicability-adaptation decision | contradictions_or_caution=Buffer/Metricool W;no copying | candidate_priority=P0
A17 | canonical_name=Define controlled experiment | operational_definition=state hypothesis,variable,cohort/surface,success metric,review and stop | action_layer=A | actor=Coach | trigger_context=material uncertainty with bounded upside | intended_outcome=learning plan | distinct_product_count=5 | manual_sample_presence=1 | manual_sample_internal_frequency=2 | independent_research_corroboration=R8,R9 | evidence_authority=CONTROLLED_EXPERIMENT | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=values/horizon CONTROLLED_EXPERIMENT_VARIABLE;global thresholds OPEN_EVAL | exact_source_refs=R7D:191;R8:1502-1599;R9:501-1000 | source_variants=Trial Reel/CTA/timing/Close Friends/giveaway tests | merge_rationale=all bounded experiments | contradictions_or_caution=five additional products W only | candidate_priority=P0
A18 | canonical_name=Synthesize bounded daily/weekly decision brief | operational_definition=produce ranked what-changed/why/what-to-do-test-measure summary | action_layer=A | actor=Coach | trigger_context=scheduled or meaningful-change cycle | intended_outcome=small attention-efficient decision surface | distinct_product_count=8 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R7B,R7C,R9 | evidence_authority=MARKET+RESEARCH | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=decision count/cadence OPEN_EVAL | exact_source_refs=R7D:186;R7C:1516-1625,1961-2000;R9:791-1500 | source_variants=daily brief/weekly brief/proactive feed | merge_rationale=same attention-synthesis action | contradictions_or_caution=do not pad;Metricool/Predis W | candidate_priority=P0
A19 | canonical_name=Observe/abstain/NO_ACTION | operational_definition=return no action when evidence,fit,freshness,capacity,safety or value insufficient | action_layer=A | actor=Coach | trigger_context=weak/unsafe/ambiguous opportunity | intended_outcome=avoid fabricated activity | distinct_product_count=5 | manual_sample_presence=1 | manual_sample_internal_frequency=3 | independent_research_corroboration=R8,R9 | evidence_authority=EVIDENCE_POLICY | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=no-action availability TRUE_INVARIANT;cutoff OPEN_EVAL | exact_source_refs=R7D:192;R8:2443-2455,3101-3107;R9:1001-1500 | source_variants=silence/observe/hold/not-enough-data/no-change | merge_rationale=one abstention family | contradictions_or_caution=five products only W | candidate_priority=P0
A20 | canonical_name=Explain rationale,evidence,uncertainty | operational_definition=state what/why,evidence refs,assumptions,unknowns for material decision | action_layer=A | actor=Coach | trigger_context=material recommendation/diagnosis | intended_outcome=auditable understandable advice | distinct_product_count=6 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R7B,R7C,R8,R9 | evidence_authority=PROVENANCE+COACH_SYNTHESIS | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=evidence refs TRUE_INVARIANT;confidence formula OPEN_EVAL | exact_source_refs=R7D:178-190;R7C:1516-1625;R9:1001-1500 | source_variants=what-why/drilldown/citation/uncertainty | merge_rationale=one explanation contract | contradictions_or_caution=concise rationale not hidden chain-of-thought | candidate_priority=P0
B01 | canonical_name=Prescribe content concept/idea | operational_definition=propose concrete customer-specific content concept tied to evidence/diagnosis | action_layer=B | actor=Coach | trigger_context=content opportunity | intended_outcome=content intent for Content Studio | distinct_product_count=10 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9 | evidence_authority=MARKET+SAMPLE | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=context variable | exact_source_refs=R7D:199-203;R9:501-1000 | source_variants=idea/topic/post concept | merge_rationale=same content-intent action | contradictions_or_caution=must connect to objective | candidate_priority=P0
B02 | canonical_name=Prescribe pillars/mix/forward plan/calendar | operational_definition=propose bounded themes/formats and forward slots aligned to capacity/objective | action_layer=B | actor=Coach | trigger_context=planning cycle | intended_outcome=coherent content program | distinct_product_count=10 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R7B,R7C,R9 | evidence_authority=MARKET+BUSINESS_INPUT | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=frequency BUSINESS_INPUT/CONTROLLED_EXPERIMENT_VARIABLE/OPEN_EVAL | exact_source_refs=R7D:199-203;R9:791-1000 | source_variants=pillars/mix/calendar/forward plan | merge_rationale=one planning prescription | contradictions_or_caution=static calendar is not authority | candidate_priority=P1
B03 | canonical_name=Prescribe hook/script/beat/shot structure | operational_definition=specify opening,narrative beats,shots,tone,script skeleton,CTA placement | action_layer=B | actor=Coach->Content | trigger_context=chosen content concept/media mechanism | intended_outcome=actionable creative brief | distinct_product_count=5 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9,R8B | evidence_authority=ACTUAL_MEDIA+SAMPLE | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=creative variable;duration not fixed | exact_source_refs=R7D:176;R9:315-1000 | source_variants=hook/script/scenes/shot list/beat | merge_rationale=one creative-structure action | contradictions_or_caution=15-20s examples not defaults | candidate_priority=P1
B04 | canonical_name=Prescribe Story journey/sequence | operational_definition=order frames into relationship,education,proof,interaction,conversion journey | action_layer=B | actor=Coach | trigger_context=Story objective | intended_outcome=coherent Story sequence | distinct_product_count=3 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9 | evidence_authority=REAL_WORLD_SAMPLE+ADJACENT_MARKET | evidence_strength=HIGH | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=length/timing variable | exact_source_refs=manual02:9-169;manual03:9-199;manual04:9-221;manual05:9-166;manual06:9-178 | source_variants=Story script/daily Story set/journey | merge_rationale=same Story prescription | contradictions_or_caution=no fixed daily sequence | candidate_priority=P1
B05 | canonical_name=Prescribe format/surface | operational_definition=choose Reel,Story,carousel,static or other surface fit for objective/evidence | action_layer=B | actor=Coach | trigger_context=content opportunity | intended_outcome=appropriate content surface | distinct_product_count=10 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9 | evidence_authority=MARKET+SAMPLE | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=context variable | exact_source_refs=R7D:199-203;R9:501-1000 | source_variants=Reel/Story/carousel/static | merge_rationale=one surface-choice action | contradictions_or_caution=none universal | candidate_priority=P1
B06 | canonical_name=Prescribe interactive mechanic | operational_definition=propose poll,question,slider,keyword reply when it serves learning/relationship/conversion | action_layer=B | actor=Coach | trigger_context=interaction objective | intended_outcome=purposeful audience response | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R8,R9 | evidence_authority=REAL_WORLD_SAMPLE+MECHANISM_RESEARCH | evidence_strength=MEDIUM | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=ratios/counts SAMPLE_HEURISTIC | exact_source_refs=manual01:1037-1070;manual06:122-139 | source_variants=poll/question/slider/keyword | merge_rationale=one interactive-mechanic family | contradictions_or_caution=80pct sticker rule rejected | candidate_priority=P2
B07 | canonical_name=Prescribe proof/testimonial/before-after | operational_definition=propose truthful transformation/process/testimonial proof to reduce uncertainty | action_layer=B | actor=Coach | trigger_context=trust/conversion need | intended_outcome=credible proof | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9 | evidence_authority=REAL_WORLD_SAMPLE+BUSINESS_TRUTH | evidence_strength=MEDIUM_HIGH | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=format variable;truthfulness invariant | exact_source_refs=manual01:1016-1023;manual04:119-146;manual06:87-118 | source_variants=before-after/testimonial/process proof | merge_rationale=one proof family | contradictions_or_caution=no fabricated proof | candidate_priority=P1
B08 | canonical_name=Prescribe CTA/conversion path | operational_definition=specify consultation,booking,qualified DM,keyword/contact next step | action_layer=B | actor=Coach | trigger_context=content/community conversion opportunity | intended_outcome=business-relevant next action | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9 | evidence_authority=REAL_WORLD_SAMPLE+BUSINESS_OUTCOME_LOGIC | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=CTA channel/wording BUSINESS_INPUT+context variable | exact_source_refs=manual01:1083-1100;manual05:22-37;manual06:47-53 | source_variants=consultation/booking/DM/keyword/contact | merge_rationale=one conversion-path prescription | contradictions_or_caution=must match real business route | candidate_priority=P1
B09 | canonical_name=Prescribe offer/objection/education angle | operational_definition=propose education,myth-busting,objection handling,qualification or offer framing | action_layer=B | actor=Coach | trigger_context=audience friction/offer context | intended_outcome=better comprehension/qualification/conversion | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9,R8B | evidence_authority=REAL_WORLD_SAMPLE+BUSINESS_TRUTH | evidence_strength=MEDIUM_HIGH | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=offer facts BUSINESS_INPUT | exact_source_refs=manual01:1433-1487;manual05:49-71;manual06:9-53 | source_variants=myth-bust/education/offer/objection | merge_rationale=one audience-framing prescription | contradictions_or_caution=claims require truth/compliance | candidate_priority=P1
B10 | canonical_name=Recommend posting timing | operational_definition=derive customer-specific publish window from first-party activity/history/outcomes | action_layer=B | actor=Coach | trigger_context=content ready/timing decision | intended_outcome=better customer-specific timing choice | distinct_product_count=4 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R9,R8A | evidence_authority=CUSTOMER_FIRST_PARTY | evidence_strength=VERY_HIGH_METHOD | status=SUPPORTED | fixed_variable_treatment=FIRST_PARTY_LEARNED;external COLD_START_PRIOR;manual hours SAMPLE_HEURISTIC | exact_source_refs=R9:501-1000;Later:1-197;manual05:9-10,39-42,74-75 | source_variants=best time/posting window | merge_rationale=one timing recommendation | contradictions_or_caution=no universal hour | candidate_priority=P0
B11 | canonical_name=Prescribe original trend/mechanism adaptation | operational_definition=translate validated pattern to original hook/format/audio/use-case for customer | action_layer=B | actor=Coach | trigger_context=A16 applicability accepted | intended_outcome=original trend-aware content prescription | distinct_product_count=8 | manual_sample_presence=1 | manual_sample_internal_frequency=2 | independent_research_corroboration=R9 | evidence_authority=PUBLIC_PATTERN+BUSINESS_TRUTH | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=creative variable | exact_source_refs=R7D:189;R9:501-1000 | source_variants=trend adaptation/originalization | merge_rationale=one content-level adaptation prescription | contradictions_or_caution=no copying;Buffer/Metricool W | candidate_priority=P0
B12 | canonical_name=Recommend repeat/repurpose/repost | operational_definition=propose justified reuse/update of previously winning mechanism | action_layer=B | actor=Coach | trigger_context=own outcome evidence supports reuse | intended_outcome=exploit proven pattern without blind repetition | distinct_product_count=5 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R9 | evidence_authority=CUSTOMER_FIRST_PARTY | evidence_strength=HIGH | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=repeat interval OPEN_EVAL | exact_source_refs=Buffer:1-198;R9:1001-1500 | source_variants=repeat/repost/repurpose | merge_rationale=one reuse action | contradictions_or_caution=must remain context-relevant | candidate_priority=P1
B13 | canonical_name=Recommend profile/content conversion & discoverability-surface optimization | operational_definition=propose profile-field or existing-content metadata/pin changes when conversion/discoverability friction is diagnosed | action_layer=B | actor=Coach | trigger_context=profile/content conversion or discoverability bottleneck | intended_outcome=clearer conversion/discoverability surface | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=2 | independent_research_corroboration=R8,R9 | evidence_authority=REAL_WORLD_SAMPLE | evidence_strength=MEDIUM | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=copy/facts/metadata BUSINESS_INPUT | exact_source_refs=manual01:99-103,1083-1093,1115-1134;manual05:22-32 | source_variants=bio/name/category/highlights/contact/old-post hashtags/Alt Text/pins | merge_rationale=one profile/content conversion-discoverability prescription | contradictions_or_caution=mutation is C09 | candidate_priority=P2
B14 | canonical_name=Recommend creator/local/complementary collaboration | operational_definition=propose high-fit collaborator,mutual-value concept,measurement | action_layer=B | actor=Coach | trigger_context=eligible high-fit relationship opportunity | intended_outcome=qualified partnership/referral/reach | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=target/offer variable;outreach volume not fixed | exact_source_refs=R8:364-396,537-581,1274-1358 | source_variants=creator/local/complementary/cross-promotion collab | merge_rationale=one collaboration family | contradictions_or_caution=no follower-count shortcut | candidate_priority=P1
B15 | canonical_name=Recommend contextual relationship interaction | operational_definition=propose meaningful comment/reply/Story touch only when contextual value exists | action_layer=B | actor=Coach | trigger_context=fresh relevant relationship opportunity | intended_outcome=relationship progression | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=HIGH | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=no quota;context variable | exact_source_refs=R8:917-1029,1362-1407 | source_variants=meaningful comment/reply/like/Story touch | merge_rationale=one semantic interaction recommendation | contradictions_or_caution=generic comments/random likes rejected | candidate_priority=P1
B16 | canonical_name=Recommend strategic follow | operational_definition=propose following only for durable monitoring/relationship value | action_layer=B | actor=Coach | trigger_context=high-fit durable target | intended_outcome=relationship/monitoring value | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=MEDIUM_HIGH | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=no fixed quota;authorization/cooldown required | exact_source_refs=R8:1033-1122 | source_variants=strategic follow | merge_rationale=separate semantic follow from execution C07 | contradictions_or_caution=follow-back farming rejected | candidate_priority=P2
B17 | canonical_name=Recommend warm DM/follow-up/mention/UGC permission | operational_definition=propose relationship continuation when prior/inbound context justifies it | action_layer=B | actor=Coach | trigger_context=inbound/warm/meaningful prior interaction | intended_outcome=progress relationship/permission/conversation | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=HIGH | status=SUPPORTED_WARM;EXPERIMENT_COLD | fixed_variable_treatment=recipient/context variable;bulk quota rejected | exact_source_refs=R8:1126-1270,1411-1451 | source_variants=warm DM/followup/mention/UGC permission | merge_rationale=one relationship-continuation family | contradictions_or_caution=bulk cold DM rejected | candidate_priority=P2
B18 | canonical_name=Recommend controlled relationship/content experiment | operational_definition=propose Trial Reel,Close Friends,selective giveaway or high-fit cold outreach as bounded test | action_layer=B | actor=Coach | trigger_context=appropriate experiment opportunity | intended_outcome=learn with bounded risk | distinct_product_count=1 | manual_sample_presence=1 | manual_sample_internal_frequency=2 | independent_research_corroboration=R8,R9 | evidence_authority=CONTROLLED_EXPERIMENT | evidence_strength=HIGH | status=EXPERIMENT | fixed_variable_treatment=cohort/duration/reward/threshold CONTROLLED_EXPERIMENT_VARIABLE | exact_source_refs=Later:1-197;R8:1182-1219,1502-1599;R9:501-1000 | source_variants=Trial Reel/Close Friends/giveaway/cold-collab test | merge_rationale=one prescribed experiment family | contradictions_or_caution=no universal threshold | candidate_priority=P2
B19 | canonical_name=Emit typed proposed execution/content intent | operational_definition=package what/why/target/evidence/timing/measurement/review/stop for downstream context | action_layer=B | actor=Coach | trigger_context=approved semantic recommendation ready for handoff | intended_outcome=reviewable non-executing typed proposal | distinct_product_count=0 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R7B,R7C,R8,R9,R8B | evidence_authority=DOMAIN_AUTHORITY | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=schema/version later integration;proposal-vs-auth TRUE_INVARIANT | exact_source_refs=R7C:2050-2143;R8:1805-2000,2674-2728;R8B:433-640 | source_variants=content handoff/action card/directive intent | merge_rationale=one typed proposal boundary | contradictions_or_caution=not authorization/dispatch | candidate_priority=P0
C01 | canonical_name=Generate/edit/render content asset | operational_definition=produce final caption/script/image/video/Story/Reel/carousel asset | action_layer=C | actor=Content Studio/shared AI/media pipeline | trigger_context=authorized content intent | intended_outcome=finished asset | distinct_product_count=9 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R8B | evidence_authority=MARKET_EXECUTION_CAPABILITY | evidence_strength=HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=provider/model OPEN_EVAL | exact_source_refs=R7D:199-206;R8B:503-640,756-787 | source_variants=generate/write/edit/render | merge_rationale=one downstream content-production family | contradictions_or_caution=Socialinsider W | candidate_priority=P3
C02 | canonical_name=Schedule/publish content | operational_definition=create publish job or perform publish | action_layer=C | actor=Official Social Plane | trigger_context=authorized publish package | intended_outcome=external content publish | distinct_product_count=8 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R8B | evidence_authority=MARKET_EXECUTION_CAPABILITY | evidence_strength=HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=schedule authorized;timing rec separate | exact_source_refs=R7D:195-206 | source_variants=schedule/publish/post | merge_rationale=one publish execution family | contradictions_or_caution=Virlo/Socialinsider W | candidate_priority=P3
C03 | canonical_name=Respond to/acknowledge owned comments and inbound DM | operational_definition=reply to or acknowledge customer-owned comments and respond to inbound messages/message requests | action_layer=C | actor=Authorized official/Advanced executor | trigger_context=authorized response/acknowledgement intent | intended_outcome=external owned-interaction response | distinct_product_count=3 | manual_sample_presence=1 | manual_sample_internal_frequency=5 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH+EXECUTION_CAPABILITY | evidence_strength=HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=authorization POLICY_OR_SAFETY_BOUND | exact_source_refs=R8:917-951,1126-1153,2674-2728;manual01:574-580,1323-1324;manual03:80-90;manual04:41-47;manual05:35-37 | source_variants=comment reply/owned-comment acknowledgement/inbound DM/message-request reply/Q&A response | merge_rationale=owned inbound interaction execution | contradictions_or_caution=semantic recommendation remains Coach-side | candidate_priority=P3
C04 | canonical_name=Story reply/reaction | operational_definition=send Story reaction/reply | action_layer=C | actor=Authorized executor | trigger_context=authorized contextual interaction | intended_outcome=external relationship touch | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=MEDIUM_HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=no quota;authorization bound | exact_source_refs=R8:1388-1407;manual01:537-540 | source_variants=Story reaction/reply | merge_rationale=one Story interaction execution | contradictions_or_caution=mass reactions rejected | candidate_priority=P3
C05 | canonical_name=Mention/tag acknowledgement or UGC permission/reshare | operational_definition=acknowledge mention/tag or request permission/reshare UGC | action_layer=C | actor=Authorized executor | trigger_context=authorized relationship/UGC intent | intended_outcome=external acknowledgement/permission | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=permission POLICY_OR_SAFETY_BOUND | exact_source_refs=R8:1411-1451 | source_variants=mention/tag/UGC request/reshare | merge_rationale=one external UGC/mention execution family | contradictions_or_caution=permission required where applicable | candidate_priority=P3
C06 | canonical_name=Like/comment on external target content | operational_definition=perform external like or contextual comment | action_layer=C | actor=Advanced/authorized executor | trigger_context=authorized semantic interaction intent | intended_outcome=external relationship signal | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=MEDIUM_HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=no quota;authorization/cooldown bound | exact_source_refs=R8:955-1029 | source_variants=like/contextual comment | merge_rationale=external target-content interaction execution | contradictions_or_caution=generic/mass variants rejected | candidate_priority=P3
C07 | canonical_name=Follow target/unfollow for hygiene | operational_definition=mutate follow graph for authorized strategic follow or hygiene | action_layer=C | actor=Advanced executor | trigger_context=authorized B16 or hygiene intent | intended_outcome=follow-graph mutation | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=MEDIUM_HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=no fixed quota;policy/cooldown bound | exact_source_refs=R8:1033-1122 | source_variants=follow/relationship hygiene unfollow | merge_rationale=one graph-mutation family | contradictions_or_caution=follow-back/unfollow retaliation rejected | candidate_priority=P3
C08 | canonical_name=Send outbound DM/collaboration outreach | operational_definition=send warm/cold/collaboration outreach | action_layer=C | actor=Authorized executor/human | trigger_context=authorized outreach intent | intended_outcome=external conversation/collaboration attempt | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=COMMUNITY_RESEARCH | evidence_strength=HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=bulk quota rejected;recipient/context variable | exact_source_refs=R8:1157-1241,1274-1358 | source_variants=warm DM/cold experiment/collab outreach | merge_rationale=one outbound-send execution family | contradictions_or_caution=bulk cold DM rejected | candidate_priority=P3
C09 | canonical_name=Apply profile/content/audience-surface mutation | operational_definition=change profile fields, existing-post metadata/pins, or authorized audience-list membership such as Close Friends | action_layer=C | actor=Account owner/profile/content plane | trigger_context=authorized B13/B18 or equivalent downstream intent | intended_outcome=updated account/content/audience surface | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=2 | independent_research_corroboration=R8 | evidence_authority=REAL_WORLD_SAMPLE+COMMUNITY_RESEARCH | evidence_strength=MEDIUM | status=NOT_COACH_OWNED | fixed_variable_treatment=fields/facts BUSINESS_INPUT;audience mutation POLICY_OR_SAFETY_BOUND | exact_source_refs=manual01:99-103,1083-1093,1115-1134,1331-1337;manual05:22-32;R8:1502-1529 | source_variants=bio/name/category/contact/highlights/old-post hashtags/Alt Text/pins/Close Friends membership | merge_rationale=one account/content/audience-surface mutation family | contradictions_or_caution=Coach recommends via B13/B18 only | candidate_priority=P3
C10 | canonical_name=Execute deterministic trigger/action workflow | operational_definition=run triggers,delays,status,retry/idempotency/routing around action | action_layer=C | actor=Workflow/operating plane | trigger_context=authorized workflow definition | intended_outcome=reliable execution state machine | distinct_product_count=9 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8B | evidence_authority=EXECUTION_ARCHITECTURE | evidence_strength=HIGH | status=NOT_COACH_OWNED | fixed_variable_treatment=rate/cooldown/policy deterministic | exact_source_refs=R7D:197-206;R8B:433-499 | source_variants=trigger/action/delay/status/retry | merge_rationale=one execution engine responsibility | contradictions_or_caution=Socialinsider W;never Coach intelligence | candidate_priority=P3
C11 | canonical_name=Perform security/account-ownership chores | operational_definition=2FA,recovery contacts,backup code,selfie verification | action_layer=C | actor=Account owner/Admin | trigger_context=security/account requirement | intended_outcome=account security/recovery | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=none | evidence_authority=REAL_WORLD_SAMPLE | evidence_strength=LOW_FOR_COACH | status=NOT_COACH_OWNED | fixed_variable_treatment=POLICY_OR_SAFETY_BOUND | exact_source_refs=manual01:522-535 | source_variants=2FA/recovery/selfie/backup code | merge_rationale=one account-security family | contradictions_or_caution=not a growth Coach action | candidate_priority=P3
C12 | canonical_name=Capture real-world raw asset/input | operational_definition=obtain owner/customer photos,process video,proof,location,service facts/reference media | action_layer=C | actor=Human/business | trigger_context=plan requires unavailable input | intended_outcome=required source material | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=6 | independent_research_corroboration=R8B | evidence_authority=BUSINESS_INPUT | evidence_strength=HIGH_INPUT_REQUIREMENT | status=NOT_COACH_OWNED | fixed_variable_treatment=BUSINESS_INPUT | exact_source_refs=manual02:12-41;manual03:18-39;manual04:29-47;manual05:22-32;manual06:55-75 | source_variants=photo/video/before-after/testimonial/location/service fact | merge_rationale=one missing-input acquisition family | contradictions_or_caution=Coach may request but cannot capture physical-world asset | candidate_priority=P3
C13 | canonical_name=Execute booking/consultation/lead handoff | operational_definition=perform CRM/human/contact operation that fulfills conversion CTA | action_layer=C | actor=Business CRM/human/Admin | trigger_context=qualified inbound conversion | intended_outcome=lead/booking/consultation progression | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=5 | independent_research_corroboration=R8,R9 | evidence_authority=BUSINESS_OPERATION | evidence_strength=HIGH_BUSINESS_RELEVANCE | status=NOT_COACH_OWNED | fixed_variable_treatment=BUSINESS_INPUT+authorization | exact_source_refs=manual01:1083-1100;manual05:22-32,49-71;manual06:47-53,91-98 | source_variants=booking/consultation/contact/lead handoff | merge_rationale=one conversion execution family | contradictions_or_caution=Coach prescribes/measure outcome only | candidate_priority=P3
C14 | canonical_name=Curate/tune internal Scout research feed and reference set | operational_definition=apply feed controls or save/bookmark/Collection-style curation to an internal/disposable research identity | action_layer=C | actor=Internal research tooling | trigger_context=research-feed/reference-set tuning | intended_outcome=better research sample and retained references | distinct_product_count=0 | manual_sample_presence=1 | manual_sample_internal_frequency=1 | independent_research_corroboration=R8 | evidence_authority=INTERNAL_RESEARCH_CONTROL | evidence_strength=MEDIUM | status=NOT_COACH_OWNED | fixed_variable_treatment=research-only control | exact_source_refs=R8:1783-1801;manual01:31-33,99-101,1305-1309,1319 | source_variants=Interested/Not Interested/feed tuning/save/bookmark/Collection | merge_rationale=one internal research-curation/control family | contradictions_or_caution=not a customer engagement/growth-hack recommendation | candidate_priority=P3
D01 | canonical_name=Capture first-party content/account result | operational_definition=persist relevant account/content metrics after recommendation/publish | action_layer=D | actor=Measure+first-party adapter | trigger_context=result window available | intended_outcome=observed performance evidence | distinct_product_count=10 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R9,R8B | evidence_authority=CUSTOMER_FIRST_PARTY | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=metric window OPEN_EVAL | exact_source_refs=R7D:172;R9:1001-1500;R8B:830-861 | source_variants=post/account/result metrics | merge_rationale=one first-party result capture | contradictions_or_caution=metrics not business outcome by themselves | candidate_priority=P0
D02 | canonical_name=Capture community/relationship result | operational_definition=record reply,conversation progression,collab acceptance,relationship stage change | action_layer=D | actor=Measure+relationship state | trigger_context=community action/outcome occurs | intended_outcome=relationship evidence | distinct_product_count=0 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R8B | evidence_authority=COMMUNITY_OUTCOME | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=relationship model variable;state deterministic | exact_source_refs=R8:1968-2020,2068-2100 | source_variants=reply/conversation/collab/stage result | merge_rationale=one community-outcome family | contradictions_or_caution=not equivalent to lead/revenue | candidate_priority=P0
D03 | canonical_name=Capture business conversion outcome | operational_definition=persist qualified inquiry,lead,booking,purchase,revenue or objective-specific result | action_layer=D | actor=Measure/manual-external input | trigger_context=business outcome occurs | intended_outcome=North-Star evidence | distinct_product_count=4 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9 | evidence_authority=BUSINESS_OUTCOME | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=objective BUSINESS_INPUT | exact_source_refs=R7D:193;R8:2104-2134;R9:1001-1500 | source_variants=lead/booking/revenue/purchase | merge_rationale=one business-outcome capture | contradictions_or_caution=six products weak;engagement not substitute | candidate_priority=P0
D04 | canonical_name=Attribute recommendation-execution-outcome lineage | operational_definition=join plan/recommendation/action/content identity to outcome without false causality | action_layer=D | actor=Measure/Attribution | trigger_context=execution and outcome records exist | intended_outcome=traceable learning lineage | distinct_product_count=4 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9,R8B | evidence_authority=ATTRIBUTION_LINEAGE | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=lineage TRUE_INVARIANT;causal estimator OPEN_EVAL | exact_source_refs=R7D:193;R8:2001-2020;R9:1001-1500 | source_variants=plan-action-outcome join/attribution | merge_rationale=one lineage responsibility | contradictions_or_caution=correlation not causation | candidate_priority=P0
D05 | canonical_name=Review experiment at review condition | operational_definition=compare observed outcome to success/stop criteria and decide continue/stop/revise | action_layer=D | actor=Coach over Measure facts | trigger_context=experiment review condition met | intended_outcome=bounded learning decision | distinct_product_count=5 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9 | evidence_authority=CONTROLLED_EXPERIMENT | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=horizon/threshold CONTROLLED_EXPERIMENT_VARIABLE | exact_source_refs=R7D:191;R8:1502-1599,2001-2020;R9:501-1500 | source_variants=experiment review/continue-stop-revise | merge_rationale=one formal experiment review | contradictions_or_caution=five products weak only | candidate_priority=P0
D06 | canonical_name=Compare performance by context/format/time/segment/action | operational_definition=maintain comparable empirical buckets and relative estimates | action_layer=D | actor=Deterministic analytics | trigger_context=new result evidence | intended_outcome=context-sensitive empirical comparison | distinct_product_count=10 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9 | evidence_authority=FIRST_PARTY_EMPIRICAL | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=segments/buckets OPEN_EVAL | exact_source_refs=R7D:173;R8:2001-2020;R9:1001-1500 | source_variants=relative baseline/context segmentation | merge_rationale=one empirical comparison action | contradictions_or_caution=avoid one global average | candidate_priority=P0
D07 | canonical_name=Update customer-specific timing estimates | operational_definition=update expected time-window performance from own outcomes/activity | action_layer=D | actor=Deterministic learner | trigger_context=new timing/outcome observations | intended_outcome=better future timing recommendation | distinct_product_count=4 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R9,R8A | evidence_authority=CUSTOMER_FIRST_PARTY | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=FIRST_PARTY_LEARNED;test windows CONTROLLED_EXPERIMENT_VARIABLE | exact_source_refs=R9:501-1500;R8A:1001-1500 | source_variants=timing learner/window estimate | merge_rationale=one timing-specific update | contradictions_or_caution=manual fixed hours do not train default | candidate_priority=P0
D08 | canonical_name=Update empirical tactic/target/content estimates | operational_definition=update observed success estimates by action,target class,stage,content pattern,context | action_layer=D | actor=Deterministic empirical memory | trigger_context=new linked outcomes | intended_outcome=customer-specific learned estimates | distinct_product_count=4 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9,R8B | evidence_authority=OBSERVED_OUTCOME | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=FIRST_PARTY_LEARNED;RL/bandit OPEN_EVAL not default | exact_source_refs=R7D:193;R8:2001-2020,2618-2670;R8B:830-861 | source_variants=tactic/target/content empirical memory | merge_rationale=one empirical-update family | contradictions_or_caution=six market products weak only | candidate_priority=P0
D09 | canonical_name=Synthesize daily/weekly learning | operational_definition=summarize what worked,failed,changed and decision-relevant evidence since prior review | action_layer=D | actor=Coach | trigger_context=review cycle or meaningful outcome change | intended_outcome=learning brief | distinct_product_count=4 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R7B,R7C,R9 | evidence_authority=OBSERVED_OUTCOME+MARKET | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=cadence OPEN_EVAL | exact_source_refs=R7C:2012-2046;R9:1001-1500 | source_variants=daily/weekly learning summary | merge_rationale=one outcome-learning synthesis | contradictions_or_caution=broader proactive feed recurrence is 8 but not all outcome-closed | candidate_priority=P1
D10 | canonical_name=Revise next recommendation from outcomes | operational_definition=change future prioritization/prescription or continue plan based on learned evidence | action_layer=D->A | actor=Coach | trigger_context=linked outcome evidence reviewed | intended_outcome=closed learning loop | distinct_product_count=4 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9,R8B | evidence_authority=OBSERVED_OUTCOME | evidence_strength=VERY_HIGH | status=SUPPORTED | fixed_variable_treatment=customer-specific learned decision | exact_source_refs=R7D:193;R8:2001-2020;R9:1001-1500 | source_variants=revise/continue/stop recommendation | merge_rationale=one closed-learning decision | contradictions_or_caution=no RL required | candidate_priority=P0
D11 | canonical_name=Expire/suppress stale recommendation | operational_definition=invalidate proposal when evidence/opportunity/relationship/business context is stale | action_layer=D/A | actor=Lifecycle state+Coach | trigger_context=expiry or material evidence change | intended_outcome=no stale action execution | distinct_product_count=7 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R8,R9 | evidence_authority=LIFECYCLE_STATE | evidence_strength=HIGH | status=SUPPORTED | fixed_variable_treatment=expiry OPEN_EVAL;hard limits POLICY_OR_SAFETY_BOUND | exact_source_refs=R7D:175;R8:2024-2187;R9:501-1000 | source_variants=expire/suppress/stale opportunity | merge_rationale=one stale-state action | contradictions_or_caution=three products W | candidate_priority=P1
D12 | canonical_name=Capture explicit user feedback on recommendation | operational_definition=persist accepted/rejected/helpful/not-relevant feedback as evidence | action_layer=D | actor=Product+Coach learning | trigger_context=user feedback event | intended_outcome=additional learning signal | distinct_product_count=1 | manual_sample_presence=0 | manual_sample_internal_frequency=0 | independent_research_corroboration=R7B,R7C | evidence_authority=USER_FEEDBACK | evidence_strength=MEDIUM | status=USEFUL/CONTEXTUAL | fixed_variable_treatment=observed signal;not ground truth | exact_source_refs=Sprout:1-213;R7C:1501-2000 | source_variants=helpful/not relevant/accept-reject | merge_rationale=one explicit-feedback action | contradictions_or_caution=feedback can be biased | candidate_priority=P2
```

### 8.5 Exact manual-source registry

The completeness audit uses the source files themselves, not only the derived manual analysis files. Octofs-visible line extents include the final non-newline-terminated line.

| Manual source | Exact repository path | Exact visible extent |
|---|---|---:|
| 01 | `research-samples/growth-coach/manual-coach/source-extracts/01-2.txt` | `:1-1487` |
| 02 | `research-samples/growth-coach/manual-coach/source-extracts/02-sample-pdf-1.txt` | `:1-169` |
| 03 | `research-samples/growth-coach/manual-coach/source-extracts/03-sample-pdf-2.txt` | `:1-199` |
| 04 | `research-samples/growth-coach/manual-coach/source-extracts/04-sample-pdf-3.txt` | `:1-221` |
| 05 | `research-samples/growth-coach/manual-coach/source-extracts/05-sample-pdf-4.txt` | `:1-166` |
| 06 | `research-samples/growth-coach/manual-coach/source-extracts/06-sample-pdf-5.txt` | `:1-178` |

# 9. Semantic freeze declaration for R9A

The v1 semantic Coach Action universe frozen by R9A is:

1. **A:** evidence/context → baseline/gate/understand/lifecycle → diagnose/target/rank/adapt/experiment/decide/abstain/explain;
2. **B:** concrete but still proposed content/conversion/timing/collaboration/relationship/test/handoff prescriptions;
3. **C:** extracted downstream operations retained for completeness, but external/account/content mutation is not Coach ownership;
4. **D:** observable result → lineage/experiment review → segmented empirical learning → revised recommendation.

The following remain explicitly **OPEN_EVAL** and are **not frozen by R9A**:

- exact daily decision count;
- outlier formula and threshold;
- trend recurrence minimum;
- lifecycle windows/velocity/confidence formula;
- recommendation/opportunity expiry;
- community cooldown values;
- experiment cohort/horizon/success threshold;
- timing estimator parameters;
- generic content/posting cadence;
- model/provider/effort/pricing;
- final coordinator/orchestration ownership;
- final cross-domain schema names/transport.

R9A freezes **what the Coach can semantically decide/recommend/learn**, not **how the future system implements it**.

**R9B and R10 were not started.**
