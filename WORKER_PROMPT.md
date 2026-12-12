# Worker Handoff — Gate A: Content Studio / Media Production Research

## Assignment
- Branch: `task/p1-05-1-content-studio`
- Shrimp: `ead0a515-6d35-4828-9622-eb573def57a2`
- Phase: **Gate A — research / benchmark / owner decision packet**
- Downstream freeze: `P1-03.2` / `a8058d86-de89-4716-b915-a7163b7d4ab3`

This task does not implement the final Content Studio. It determines the best current production approach and proposed contracts, then stops for Gate B reconciliation.

## Mandatory onboarding
Follow Project Reference §23. Personally inspect the current Video Studio/source, historical research/PLAN/EDITORIAL tooling docs, tests, assets/timeline semantics, current product boundary and delivery workflow. Historical “final” tools are benchmark candidates, not defaults.

## Research mission
Give the owner a current, evidence-backed answer to:
1. What “professional enough for Phase 1” means for Reel and Story.
2. Which work Vitreum should own versus outsource.
3. Whether the best current architecture is self-managed, managed API, hybrid, or different per job.
4. Which editor/timeline/rendering approach preserves determinism/editability without unnecessary infrastructure.
5. How large-media ingest/storage should work.
6. Which Persian ASR/caption path is best.
7. What compute model is economically sensible.
8. Which rights/provenance/approval semantics are required.

## Golden Content benchmark
Use the same representative jobs across architectures:
- simple ~12s clip needing basic finishing;
- 5–10 clips requiring story/source selection;
- long talking-head/podcast → useful short;
- multi-GB raw source library;
- before/process/reveal/after;
- photo + video;
- noisy Persian speech;
- music-aware pacing;
- tracked 9:16 crop/reframe;
- basic edit vs advanced-correction case.

Score:
- editorial quality;
- source selection/story;
- hook/comprehension/continuity/pacing;
- caption/ASR quality;
- audio/framing/visual finish;
- editability and canonical project state;
- determinism/repeatability;
- render reliability/recovery;
- latency;
- cost/job and storage/egress;
- privacy/rights;
- operational/engineering complexity.

## Compare architecture classes

### Self-managed
Vitreum intelligence + selected specialist tools + canonical timeline/editor + own/serverless compute + deterministic QC.

### Managed rendering
Vitreum owns editorial decisions/timeline, managed renderer executes exact plan.

### Managed candidate generation
A service proposes clips/edits; Vitreum evaluates/accepts/modifies/rejects and retains canonical product state.

### Hybrid
Use managed commodity capabilities only where they improve economics/quality while Vitreum retains product/editorial authority.

Research current providers/tools from scratch. Historical SynthCut/FFmpeg/TransNetV2/SigLIP2/BuzzASR/WhisperX/VACE/etc. are not automatically retained. Likewise CapCut/Resolve/Premiere/AE and current managed video APIs are candidates only where relevant.

Verify current official pricing/limits/terms before final comparisons. Do not rely on stale historical pricing.

## Canonical editor/timeline
Determine whether Vitreum needs:
- its own headless canonical timeline/editor;
- an interchange format + managed renderer;
- a professional NLE integration;
- or a simpler Phase-1 representation.

One canonical writable editorial state is the default principle. Do not create two competing timelines merely because a vendor tool is attractive.

Evaluate timeline fidelity, core operations, deterministic rendering, portability, round-trip behavior, automation surface, licensing/runtime, failure recovery and maintenance.

## Persian speech/captions
Benchmark current Persian and multilingual ASR on real difficult Vitreum audio:
- colloquial Persian;
- domain/business words;
- noise/music;
- mobile speech;
- multiple speakers;
- Persian-English switching;
- punctuation;
- word timing;
- readable caption segmentation.

Historical BuzzASR/faster-whisper/WhisperX and newer Persian/current managed options are candidates. Choose by end-product caption quality, timing, cost and production fit—not clean WER alone.

## Large-media ingest/storage
Compare:
- direct browser → object storage multipart/presigned;
- tus/resumable abstraction where useful;
- advanced local Source Gateway for giant/privacy-sensitive libraries;
- hybrid.

The application server should not proxy multi-GB uploads through memory. Measure resumability, browser/mobile UX, customer bandwidth, storage/egress, deletion/revocation and operations.

## Compute
Free Colab is research/dev only unless current terms prove otherwise. Benchmark legitimate serverless GPU, managed inference/media APIs and pooled/dedicated compute only when representative jobs justify them.

Record cold start, load time, VRAM, runtime, retry/recovery, $/job and production/privacy terms. No idle GPU per customer.

## Asset/provenance/rights
Propose semantics for:
- original;
- proxy/analysis evidence;
- transcript/index;
- editable project/timeline;
- generated/derived asset;
- approved final;
- published external identity.

Track tenant ownership, checksums, source ranges, provenance, tool/model/revision, rights/license/music/likeness/consent, approval, retention and deletion propagation.

These are proposed Gate-B contracts, not final cross-domain schemas.

## Adjacent successful products
Study a bounded set of directly relevant editing/content products and APIs for professional UX/output/automation patterns. Compare them on Golden Content jobs rather than building a feature checklist.

## Required owner decision packet
Commit durable research containing:
1. Golden Content benchmark and scoring;
2. self-managed vs managed vs hybrid result matrix;
3. current provider/tool/API matrix with official price/limits/rights/privacy/ops;
4. editor/timeline decision options;
5. ingest/storage comparison;
6. Persian ASR/caption results;
7. compute economics;
8. Phase-1 Reel/Story quality bar;
9. cost per representative job/GB;
10. recommended and rejected options with reasons;
11. explicit owner choices required;
12. **proposed** ContentBrief / asset / provenance / approval / PublishPackage semantics;
13. requirements on shared AI and Coach;
14. OPEN questions.

Do not freeze cross-domain contracts yourself. P1-03.2 reconciles them.

## Allowed work in Gate A
Allowed: benchmark fixtures, small adapters, disposable provider/render prototypes, representative test media/eval definitions needed to produce evidence.

Not allowed:
- final Content product;
- permanent production GPU/render stack;
- final ContentBrief/PublishPackage API;
- final shared AI binding;
- shared Development deployment.

Unapproved paid provider spend requires owner approval first.

## Verification / completion
Executable benchmark/prototype changes use the smallest relevant hosted `verify.yml` scope. Temporary previews may be used only when useful and must be stopped; no persistent per-branch environment.

Complete when decision-quality evidence/options are committed, exact HEAD and verification evidence are reported, Shrimp is updated, proposed Gate-B inputs are explicit and the worker stops for P1-03.2. Do not merge to `dev`.
