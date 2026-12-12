# Content Studio Gate-A Decision Packet — 2026-12-09

Status: Gate-A research/benchmark only. This document is not a final Content implementation, does not freeze cross-domain contracts, does not create a production GPU/render stack, and must be reconciled in P1-03.2 with Coach, AI Runtime, Admin and Advanced execution.

Shrimp task: ead0a515-6d35-4828-9622-eb573def57a2
Branch: task/p1-05-1-content-studio

## 1. Owner recommendation

Choose a HYBRID Content architecture with Vitreum retaining editorial authority.

Recommended Phase-1 direction:

1. Vitreum owns one canonical editable project/timeline state, source PTS/timebase, asset lineage, rights/provenance, approval and QC.
2. Ordinary customer media uses direct resumable browser-to-object-storage ingest. Cloudflare R2 is the preferred first benchmark because multipart/presigned upload is supported and internet egress is free.
3. The application/control API never proxies multi-GB payloads through application memory.
4. Persian captions use a simplicity-first ladder: benchmark Shotstack auto-caption on GC07/GC08 first because the same Edit/render surface can generate word-level rich captions and currently documents auto-caption support across 99 languages. If Persian accuracy, Persian-English code-switching, timing or RTL presentation fails the Golden bar, use Deepgram Nova-3 as the first fallback/challenger. Do not self-host ASR by default.
5. Managed editing/rendering uses Shotstack as the first simplicity baseline. The same Edit JSON is used by its browser Studio SDK/Studio and cloud Edit API, avoiding a separate custom editor plus render engine. Vitreum still owns the project envelope, asset IDs, exact source ranges, rights/provenance, approval, QC and revision history. Do not build a generalized rich provider-neutral timeline abstraction in Phase-1 unless P1-03.2 proves it necessary; retain an adapter/export boundary so the render provider remains replaceable.
6. Managed short-form clipping is OFF by default. First use the shared AI Runtime over the transcript plus compact sampled-frame/shot evidence to propose candidate ranges. Add a Klap-class provider only if GC03 proves a material quality/time advantage worth another vendor and data path.
7. GPU infrastructure is OFF in the Phase-1 baseline. Do not integrate Modal, Runpod or permanent GPU capacity until a Golden job such as GC10/GC12 proves a specialist transform is necessary and materially better than the managed/default path.
8. SynthCut remains a research/reference challenger only, not a Phase-1 dependency. Reconsider it only if managed render/editor quality, cost, licensing or portability fails the Golden benchmark.
9. CapCut, Premiere and Resolve are not canonical backends. Premiere UXP and Resolve Studio can be optional professional finishing integrations only when a measured fidelity requirement justifies them.
10. ContentBrief, asset, EditableProject and PublishPackage semantics in this packet are PROPOSED only. P1-03.2 owns reconciliation and freeze.

This recommendation replaces the historical "Colab Free is the sole production compute and SynthCut is the mandatory production renderer" assumption. The historical methodology remains useful; the provider architecture does not.

### 1.1 Simplicity-first owner refinement — 2026-12-09

Owner priority order for this research is now explicit: minimize operational surface and infrastructure first, then minimize cost, while retaining acceptable Reel/Story quality, editability, provenance and a credible provider-exit path.

**Smallest practical Phase-1 service set:**

- Existing Vitreum application/control plane: brief/project/job state, rights/provenance, approval, QC and provider orchestration.
- Cloudflare R2: customer-owned original/final media storage through direct resumable browser upload and short-lived signed reads.
- Shotstack: browser editing surface + Edit JSON + managed rendering; use source media by short-lived signed R2 URL instead of duplicating originals into Shotstack Ingest by default.
- Shared AI Runtime: existing cross-product capability for brief interpretation, source/candidate reasoning and copy; Content must not introduce a private model stack.
- Deepgram is conditional, not baseline: add it only when a transcript is needed before render or when Shotstack fails the Persian Golden caption bar.

**Not in the default Phase-1 dependency graph:** Klap/OpusClip, Modal, Runpod, SynthCut, Remotion, Mux, Bunny Stream, Cloudflare Stream, Cloudinary, Premiere, Resolve or CapCut. They remain challengers/escape hatches, not things to deploy because they are available.

Proposed light flow:

```text
browser -> R2 direct multipart/presigned upload
        -> Vitreum asset/project envelope
        -> short-lived signed R2 source URLs
        -> Shotstack Studio SDK/Edit JSON for draft/review
        -> Shotstack Edit API render
        -> webhook
        -> copy final output to R2 + record checksum/QC/provenance
        -> approval
        -> Admin/Advanced publish
```

For sensitive sources, skip Shotstack Ingest, use direct signed source URLs, set render `cache=false`, and exclude long-lived Shotstack CDN hosting after Vitreum has copied the result. Current Shotstack documentation says URL-referenced source media is otherwise cached for 24 hours by default, while Ingest sources persist until deletion and are public-read to anyone with the URL.

**Illustrative render economics, before any AI-generation extras:** current Shotstack Pay As You Go is $0.20 per output minute. A 45-second Reel rendered once costs about $0.15; one rough plus one final render costs about $0.30. At 100 such Reels/month, that is about $30 of render usage. Five hundred 45-second Reels with two renders each equal 750 output minutes, matching the current $99/month Pro allowance. One thousand equal 1,500 output minutes, within the current $199/month Scale 2,000-minute allowance. These are planning examples, not measured end-to-end job costs.

This changes the practical baseline from "hybrid with several ready specialist integrations" to **"two media vendors at most, and usually one media processor"**: R2 owns bytes; Shotstack does human-editable composition and render; Deepgram appears only where the Golden Persian/transcript jobs require it. Serverless GPU and specialized clipping remain zero until proven necessary.

### 1.2 Why Shotstack is ahead of the current managed challengers for the simplicity goal

- Shotstack has Pay As You Go from $10/50 output minutes, while Creatomate's current lowest paid tier starts at $54/month; Creatomate's embedded JS Preview SDK starts on its Growth tier, documented at $129/month.
- Shotstack currently includes its Studio/white-label editor across pricing options and uses the same Edit JSON across browser editing and cloud rendering. This removes an entire custom timeline/editor implementation from the initial product path.
- Creatomate remains a credible template-automation challenger, especially for template-heavy marketing output, but its subscription floor and separate RenderScript path are less attractive for Vitreum's low-volume/early-stage cost objective.
- Mux, Bunny Stream and Cloudflare Stream can simplify video hosting/transcoding/stream delivery, but they do not replace the editable social-video timeline/render step. Adding one now would increase provider count without removing Shotstack/R2, so defer them until playback/transcoding volume itself becomes a measured bottleneck.
- Self-managed FFmpeg/SynthCut can reduce provider render fees but reintroduces workers, queues, codecs/fonts, retries, scaling, observability and patching. At the current managed render prices, that operational burden must be justified by measured cost, privacy or quality failure rather than assumed savings.

**Caveats before Gate-B:** Shotstack's Studio SDK is source-available under PolyForm Shield with a non-compete boundary, so commercial embedding needs an explicit licensing/legal acceptance. Current Shotstack processing is primarily in AWS Sydney with some US processing/subprocessors and no region pinning. Persian auto-caption quality is still U/unmeasured: the current docs say 99-language auto-captioning, but the retrieved material does not enumerate Persian explicitly. GC07 and GC08 must decide whether the one-provider caption path is acceptable or Deepgram remains necessary.

## 2. Evidence and confidence rules

Evidence classes used here:

- A: current first-party/official provider documentation or pricing.
- B: current upstream project documentation/release evidence.
- C: existing Vitreum source/tests proving historical behavior.
- D: architectural inference from A-C.
- U: unmeasured/unknown and must not be presented as proven quality.

No paid managed-provider visual bake-off was run because paid spend was not pre-authorized. Therefore managed provider visual quality is U until a trial/authorized run uses the same Golden Content jobs. Structural capability, price, privacy, editability and operations conclusions below are evidence-backed.

## 3. Golden Content benchmark v1

The machine-readable fixture is in research/content_golden_benchmark_v1.json.

Every architecture/provider must be tested on the same jobs:

| Job | Representative workload | Required evidence/output |
|---|---|---|
| GC01 | 12s single clip | precise trim, 9:16 frame, caption-safe composition, audio normalization, deterministic re-render |
| GC02 | 5-10 raw clips | select/assemble a coherent Reel without flattening source provenance |
| GC03 | 45-60 min talking-head/podcast | propose useful shorts, preserve transcript/source ranges, allow accept/modify/reject |
| GC04 | multi-GB media library | resumable direct ingest, no application proxying, restart/retry, checksums/identity |
| GC05 | before/process/reveal/after | story continuity and non-chronological candidate reasoning |
| GC06 | photo + video mixed sources | timeline can mix stills/video/audio without creating a second authority |
| GC07 | noisy colloquial Persian | transcript accuracy, punctuation, domain words, word timing, readable caption segmentation |
| GC08 | Persian-English code-switching | language switching without destructive normalization; word timing remains usable |
| GC09 | music-aware pacing | music structure only when useful; no mandatory beat-cut recipe |
| GC10 | moving subject in 9:16 | tracked crop/reframe with no face/subject loss |
| GC11 | basic correction | white balance/exposure/audio repair when defect evidence justifies it |
| GC12 | advanced correction request | explicit specialist route or honest unsupported result; never silent quality downgrade |

Scoring dimensions total 100 points:

- editorial/output quality 20
- editability and canonical-state fidelity 12
- deterministic repeatability 10
- ingest/storage fit 8
- Persian ASR/caption fit 8
- privacy/rights/provenance 10
- operational burden 10
- cost predictability 8
- failure/retry/recovery 7
- vendor-lock/portability 7

A provider is not accepted from feature claims alone. Each Golden run records: input manifest hash, provider/model/tool revision, project/timeline revision, source ranges, output hash, wall time, provider cost, storage/egress, retry count, QC failures, human score and rights/provenance state.

## 4. Architecture comparison

Scores below are architecture-fit priors, not measured visual-quality scores. 1=poor, 5=strong.

| Dimension | Self-managed | Managed renderer | Managed clipping | Hybrid |
|---|---:|---:|---:|---:|
| editorial authority/editability | 5 | 3 | 2 | 5 |
| deterministic repeatability | 5 | 4 | 2 | 5 |
| ingest/storage control | 4 | 3 | 2 | 5 |
| Persian caption fit | 4 | 3 | 3 | 5 |
| privacy/provenance control | 5 | 3 | 2 | 4 |
| operational burden | 2 | 5 | 5 | 4 |
| cost predictability | 3 | 4 | 3 | 4 |
| failure/recovery control | 4 | 4 | 3 | 4 |
| portability/vendor lock | 5 | 3 | 2 | 4 |
| best fit | privacy/high-control workloads | commodity exact rendering | long-form candidate proposals | Phase-1 default |

Decision: HYBRID wins because Vitreum can keep the high-value semantics (brief interpretation, source selection, exact ranges, timeline, rights, approval, QC) while buying commodity compute/render/transcription selectively.

## 5. Historical stack disposition

| Historical item | Gate-A disposition | Reason |
|---|---|---|
| exact PTS/timebase + FFmpeg/ffprobe | RETAIN | provider-independent correctness primitive |
| one canonical writable editorial state | RETAIN | prevents split-brain edits and supports human/AI review |
| source provenance + exact source ranges | RETAIN | required for editability, rights and reproducibility |
| by-need specialist evidence | RETAIN | avoids fixed expensive model pipeline |
| deterministic QC/export validation | RETAIN | product quality/recovery primitive |
| Source Gateway range reads | RETAIN AS ADVANCED OPTION | strong for private/very large local libraries; poor default customer UX |
| OTIO | RETAIN AS INTERCHANGE | useful portable editorial interchange; not sufficient for every effect/caption/motion field |
| Colab Free T4 as sole production compute | REJECT | availability/lifetime is not a production SLO; serverless GPU is now cheap enough to benchmark directly |
| no paid fallback / free-only architecture | REJECT | no longer a product requirement and distorts quality/reliability decisions |
| SynthCut mandatory production editor | REOPEN | current upstream is stronger/stable, but GPL/distribution and hosted SaaS fit need explicit acceptance |
| mandatory TransNetV2 + SigLIP2 baseline on every job | REOPEN | useful specialists, but should run only when a downstream consumer needs that evidence |
| BuzzASR as default Persian ASR | REJECT AS DEFAULT | current managed Persian/code-switch/word-timestamp APIs are operationally simpler; keep as historical benchmark only |
| faster-whisper + WhisperX | RETAIN AS SELF-MANAGED CHALLENGER | privacy/offline path and useful quality control benchmark |
| Qwen3.5/TimeLens as private Content provider stack | REJECT AS OWNERSHIP MODEL | capability should be requested from central AI Runtime or serverless specialist lane; Content must not create a private permanent provider stack |
| VACE/other generative specialist always installed | REOPEN | run only if a Golden job proves measured value |
| CapCut core automation | REJECT | proprietary desktop/draft-state and no accepted stable general-purpose headless core API for this product path |
| Resolve/Premiere mandatory dependency | REJECT | professional finishing is optional and should never become a second canonical writable timeline |

## 6. Ingest and storage

### Recommended default: direct browser -> R2

Flow:

browser
-> create upload intent in Vitreum control API
-> short-lived presigned multipart operations or temporary scoped credentials
-> direct multipart upload to R2
-> server-side completion/verification
-> asset identity + checksum/size/content-type recorded
-> proxies/evidence generated asynchronously as required

Rules:

- no multi-GB body through Vitreum app memory;
- multipart/resume and retry are mandatory;
- upload intent is tenant-scoped and short-lived;
- original is immutable after acceptance; corrections create a new asset version;
- final checksums are recorded before analysis;
- generated proxies and evidence are separate assets with parent lineage;
- storage location never defines rights/retention policy.

Current Cloudflare R2 evidence:
- Standard storage is $0.015/GB-month on 2026-12-09; Cloudflare announced $0.0185/GB-month for new PAYG Standard pricing from 2027-01-01, with transition rules for existing customers.
- Internet egress remains free.
- Multipart upload supports large objects and parallel/resumable parts; object maximum is approximately 5 TiB.
- Presigned URLs are bearer credentials and can be short-lived; Content-Type/CORS should be constrained.

Representative storage:
- 10 GB for one month at current R2 Standard rate: about $0.15 before requests.
- At announced 2027 new rate: about $0.185.
- Multipart request charges are negligible compared with storage for ordinary Phase-1 volumes.

S3 remains a valid challenger when other workloads are already AWS-local, but R2's zero-egress model is simpler for media preview/render/download traffic.

Local Source Gateway remains an advanced path for privacy-sensitive or giant local libraries where uploading originals is undesirable. It must not be the default onboarding experience.

## 7. Persian ASR/caption decision

### Preferred first benchmark: Deepgram Nova-3

Why:
- current Nova-3 multilingual supports Persian (fa);
- code-switching can operate within one multilingual model and returns per-word language tags;
- responses include per-word start/end timing;
- keyterm/domain prompting is available;
- current Nova-3 Pay As You Go pricing is $0.0048/min monolingual and $0.0058/min multilingual; optional features such as keyterm prompting, redaction or diarization can add cost;
- mip_opt_out=true excludes the request from model improvement and provides zero content retention after the response.

Representative current base cost:
- 60 min monolingual: about $0.288.
- 60 min multilingual: about $0.348.

### Challenger: OpenAI gpt-transcribe

Strengths:
- current recommended OpenAI file transcription model;
- $0.0045/min;
- context/keyword and multiple language hints support multilingual/code-switching.

Caption limitation:
- current word/segment timestamp examples rely on deprecated whisper-1; timestamp_granularities is only supported for whisper-1, which is scheduled to shut down 2027-02-26.
- file upload limit is 25 MB, requiring audio extraction/chunking for long media.

Conclusion: strong transcript-quality challenger, but not the default caption-timing path until current non-deprecated word timing exists or a separate aligner is justified.

### Challenger: ElevenLabs Scribe

- 99 languages;
- word- and character-level timestamps;
- up to 32 speakers;
- file size up to 3 GB;
- optional zero-retention/enterprise residency controls;
- much higher effective per-hour price than Deepgram on published self-serve plans.

Use as a quality challenger, not the default cost path.

### Google Cloud

Chirp 3 has word timestamps/diarization and regional processing, but the current supported-language table retrieved for Persian showed fa-IR on Chirp 2 rather than a clear Chirp 3 row. Do not claim Chirp 3 Persian support until an exact location/model query confirms it.

### Self-managed challenger

faster-whisper large-v3-turbo + an accepted alignment path remains the privacy/offline benchmark. It should run on scale-to-zero GPU, not a persistent Colab/per-customer GPU.

ASR acceptance is not WER alone. Score colloquial Persian, beauty/business terms, mobile mic, noise/music, multiple speakers, fa/en code-switch, punctuation, word timing and final caption segmentation.

## 8. Editing, timeline and rendering

### Canonical state recommendation

Vitreum should own a provider-neutral editable project state containing at minimum:
- project/revision identity;
- canvas/aspect/frame-rate intent;
- ordered tracks/layers;
- original asset IDs and exact source PTS/timebase ranges;
- transforms/reframe/keyframes;
- caption tokens/segments with timing;
- audio/music/ducking decisions;
- transition/effect intent;
- approval and QC state;
- render profile;
- complete lineage to sources and generated derivatives.

OTIO is recommended as an interchange/export format, not the complete product state, because OTIO handles editorial cuts/tracks/timing/transitions/markers/metadata while rich effects/captions/motion may need Vitreum metadata.

### Managed renderer benchmark: Shotstack

Current pricing:
- Pay-as-you-go: 50 render minutes / $10 = $0.20 per output minute.
- Starter: 250 / $39 = about $0.156/min.
- Pro: 750 / $99 = about $0.132/min.
- Scale: 2,000 / $199 = about $0.10/min.
- higher plans reduce unit price further.

Representative 45s Reel:
- one PayGo render: about $0.15;
- rough + final: about $0.30, excluding any optional extras/storage.

Privacy/operations:
- source URL media can be fetched without long-lived ingest persistence; cache can be disabled;
- do not use Shotstack Ingest API for sensitive originals because current documentation says ingested source URLs are public-read while they exist;
- route outputs to Vitreum-owned storage and exclude default CDN hosting when privacy requires it;
- current processing is primarily Australia with some US subprocessors and no region pinning.

Decision: strongest first managed-render benchmark, not canonical state.

### Self-managed benchmark: SynthCut/FFmpeg

Current upstream:
- SynthCut v1.0.5 is presented as stable;
- headless core + MCP + non-destructive timeline;
- FFmpeg rendering, captions, reframe, grading, effects, OTIO import/export;
- GPL-3.0-or-later;
- optional Remotion motion path has separate commercial licensing considerations.

Decision: useful self-managed benchmark/reference and potentially a separate deployable component, but do not copy/freeze it into production before legal/distribution and hosted-operational review.

### Remotion

Useful for deterministic programmable motion graphics/rendering and can render on AWS Lambda, but current commercial automation license is $0.01/render with a $100/month minimum when the free small-company license does not apply. It is not "free infrastructure" by default.

### Professional NLEs

- Premiere UXP provides current JavaScript/DOM extensibility but requires Premiere as the host application.
- DaVinci Resolve 21.1 lists scripting API as Studio; Studio is the stable automation target.
- These are professional finishing paths, not headless Phase-1 canonical backends.
- Never maintain an independent writable NLE project as a second source of truth. Export/conform after picture lock when justified.

## 9. Managed candidate generation

### Klap

Current API:
- $0.44 per input video;
- $0.32 per generated short;
- $0.48 per export;
- one input -> 10 generated shorts -> export all 10 = $8.44;
- export only best 3 = $5.08.

Good fit:
- GC03 long talking-head/podcast candidate discovery;
- active-speaker reframe/caption proposal;
- rapid experimentation.

Poor fit:
- multi-source story assembly;
- exact cross-source provenance/editorial authority;
- rights/approval semantics;
- deterministic repeatability as the canonical project.

Privacy:
- current policy stores content in US infrastructure until deletion/account deletion, with up to 30 days in backups.

Decision: optional proposer only.

### OpusClip pattern

Useful adjacent-product evidence: successful long-form-to-short UX, edit/reframe/caption workflow and NLE export. API access is tied to higher/business plans with less transparent public API economics than Klap, so it is not the primary Phase-1 API benchmark.

## 10. Compute/GPU

Reject permanent idle GPU capacity in Phase-1.

Use scale-to-zero execution for specialist work only.

Modal current per-second examples:
- L4: $0.000206/s ~= $0.01236 per GPU-minute;
- A10: $0.000275/s ~= $0.0165/min;
- L40S: $0.000553/s ~= $0.03318/min;
- H100: $0.001192/s ~= $0.07152/min.

Runpod current serverless examples:
- L4/A5000-class: about $0.75/hr ~= $0.0125/min;
- L40S: about $1.89/hr ~= $0.0315/min;
- A100 80GB: about $2.99/hr ~= $0.0498/min;
- H100: about $5.89/hr ~= $0.0982/min.

These are compute-only unit rates. Per-job cost must use measured runtime from Golden jobs; do not invent a real-time factor.

Recommended first benchmark:
- Modal for simplest scale-to-zero developer/operations path.
- Runpod as price/GPU availability challenger.
- no permanent provider choice until Golden workloads establish runtime and cold-start behavior.

## 11. Rights, provenance and deletion

Every asset or derivative must preserve:

- tenant/owner;
- immutable asset ID + content checksum;
- source/origin type: customer upload, previous post, licensed stock, partner/creator, AI-generated, platform import;
- exact source range/PTS for media-derived outputs;
- parent asset IDs;
- tool/model/provider + revision/version for generated/processed derivatives;
- operation parameters sufficient to reproduce the transform where legally/safely retainable;
- music/audio license source, territory/platform restrictions, expiry and proof reference;
- likeness/creator/partner consent state and proof reference when relevant;
- approval state and approver;
- retention class, deletion request/state and derived-asset cascade;
- publish destinations/external IDs after publish.

Fail closed:
- unknown music rights;
- missing required creator/likeness consent;
- deleted/revoked parent source;
- unresolved ownership conflict;
- final output whose source lineage cannot be reconstructed.

Provider storage deletion is not equivalent to Vitreum rights revocation. Both must be represented independently.

## 12. Phase-1 Reel/Story quality bar

The content system does not need Premiere/CapCut feature parity. It must reliably produce a professional publishable package.

Minimum acceptance:
- 9:16 full-screen target when requested;
- H.264/MP4-compatible output path with progressive scan, square pixels and AAC audio for common Instagram delivery;
- captions readable in safe zones and traceable to transcript words;
- sound present when the brief requires it, without clipping;
- no accidental black runs, frozen frames, duplicate source ranges or offline media;
- selected source ranges preserve original timing/provenance;
- one editable canonical project remains available after render;
- rights/provenance/approval pass before package becomes publishable;
- deterministic technical QC produces pass/fail reasons;
- Story sequences preserve card order and intentional split points rather than relying blindly on platform auto-splitting.

Current Meta advertising guidance provides a conservative platform-safe benchmark: 9:16, 1440x2560 recommended, H.264, fixed frame rate, progressive scan, stereo AAC 128kbps+, captions recommended, 4GB max; Stories under 16s play as a complete card while longer ad videos may be split. Organic/publishing constraints must still be checked by the Advanced/Admin publishing lane at execution time.

## 13. Proposed Gate-B semantics — NOT FINAL CONTRACTS

### Proposed ContentBrief

- brief_id / tenant_id / requester
- objective and desired business/customer outcome
- audience/language/geography if relevant
- requested formats or allowed format choices
- CTA/copy intent
- source asset references or source-acquisition requirement
- mandatory/excluded claims, people, brands, music and visual treatments
- rights/consent constraints
- quality/acceptance constraints
- target date and budget/cost ceiling
- evidence/context references from Coach when present
- measurement intent
- approval requirement

Content must also work when Coach is absent.

### Proposed AssetRecord

- asset_id / tenant_id / version
- role: original, proxy, evidence, transcript/index, editable-project resource, generated derivative, approved final
- immutable checksum/size/media metadata
- storage locator
- parent lineage + exact source ranges
- transformation/tool/model provenance
- rights/license/consent
- approval
- retention/delete state

### Proposed EditableProject

- project_id / revision / tenant
- brief reference
- canonical timeline/track/layer state
- source ranges and transforms
- caption/audio/music state
- render intent
- QC history
- lineage
- human/AI edit history sufficient for review/replay

### Proposed PublishPackage

- stable package ID + project revision
- one or more final assets
- format/dimensions/duration
- caption/copy/cover/alt text if applicable
- rights/provenance summary
- QC result
- approval state
- scheduling hints, not a publish command
- cost/usage summary
- source/project lineage
- publication constraints

Admin/Advanced owns deterministic authorization and external publishing. Content never converts a package into a live write by itself.

## 14. Requirements on shared AI Runtime

Content must not create a private permanent provider stack.

P1-03.2 should ensure the central AI Runtime can offer provider-neutral capabilities for:
- structured multimodal reasoning over compact frame/transcript/evidence bundles;
- candidate ranking and explanation;
- vision understanding;
- copy/caption generation;
- optional media generation/edit capability when approved;
- structured outputs with schema validation;
- model/provider revision provenance;
- per-request cost/latency accounting;
- privacy/retention policy selection;
- fallback only when policy permits it.

Provider conversation state is never canonical Content memory. The editable project/evidence store is authoritative.

## 15. Owner decisions requested for P1-03.2

Recommended defaults are in bold.

1. Architecture: self-managed / managed-first / **hybrid**.
2. Ordinary ingest/store: S3 / **R2 direct multipart/presigned** / other.
3. Very-large/private local libraries: disable / **keep Source Gateway as advanced option**.
4. Persian captions: **Shotstack auto-caption GC07/GC08 first; Deepgram Nova-3 only if Persian/code-switch/timing fails or a pre-render transcript is required** / self-host privacy challenger / other.
5. Managed editing/rendering: **Shotstack Studio SDK + Edit API as the simplicity baseline, behind a replaceable provider boundary** / Creatomate challenger / self-managed only.
6. Long-form candidate generation: **shared AI Runtime over transcript + compact frame/shot evidence first; Klap only if GC03 proves material advantage** / off entirely / mandatory managed clipping.
7. GPU: **off in the Phase-1 baseline; scale-to-zero specialist only after GC10/GC12 proves need** / dedicated / pooled.
8. Self-managed editor: **off in the baseline; keep SynthCut/FFmpeg as research/reference challenger only** / freeze SynthCut / reject entirely.
9. Professional NLE: mandatory / **optional finish/export only**.
10. Canonical edit authority: provider-native only / NLE-native / **Vitreum-owned project envelope + revisioned provider edit document; do not build a generalized rich cross-provider timeline in Phase-1 unless P1-03.2 requires it**.
11. Cross-domain contract status: **proposed now, frozen only in P1-03.2**.
12. Paid mini-bakeoff: authorize a small capped trial budget after these structural decisions / **defer spend until owner approves an exact cap**.

## 16. Deferred/rejected alternatives

Reject for Phase-1 production baseline:
- Colab Free as sole production compute;
- persistent GPU per customer;
- application-proxied multi-GB upload;
- managed clipping as editorial authority;
- provider-native timeline as cross-domain truth;
- two writable canonical timelines;
- CapCut community draft mutation as required backend;
- silent fallback to lower-quality media processing;
- installing/running every specialist on every job;
- fixed global FPS/top-N/cut/effect cadence rules;
- freezing ContentBrief/PublishPackage before P1-03.2.

Deferred until measured demand:
- full professional NLE round-trip;
- generative pixel editing as a baseline requirement;
- advanced restoration/interpolation/voice conversion;
- dedicated GPU fleet;
- permanent multi-provider render failover.

## 17. Exact current evidence register

Accessed 2026-12-09 unless noted.

### Repository authority/evidence
- WORKER_PROMPT.md
- VITREUM_PROJECT_REFERENCE.md §23 and Content open-decision register
- HANDOFF_CURRENT.md
- VITREUM_PHASE1_PRODUCT_TECH_EXECUTION_BASELINE_2026-12-09.md §§30-37, 45, 51
- PLAN.md
- RESEARCH.md
- EDITORIAL_TOOLING_AUDIT_FINDINGS.md
- src/goose_video_studio/config.py
- src/goose_video_studio/contracts.py
- src/goose_video_studio/source_gateway.py
- src/goose_video_studio/speech/asr.py
- tests matching goose_video_studio + tests/integration/test_source_gateway_colab.py

### Managed render/editor
- Shotstack pricing: https://shotstack.io/pricing/
- Shotstack security/data handling: https://help.shotstack.io/en/articles/16938397-security-compliance-faq-soc-2-iso-27001-data-handling
- Shotstack commercial/data handling: https://help.shotstack.io/en/articles/16948369-using-shotstack-in-a-commercial-product-licensing-white-labelling-and-data-handling
- Shotstack personal data pipeline: https://help.shotstack.io/en/articles/14054465-personal-data-in-the-rendering-pipeline
- Shotstack reliability/region: https://help.shotstack.io/en/articles/16843594-reliability-status-page-sla-faq
- Shotstack Studio SDK: https://shotstack.io/docs/guide/studio-sdk/
- Shotstack rich captions/auto-caption: https://shotstack.io/docs/guide/architecting-an-application/captions/
- Shotstack source caching controls: https://shotstack.io/docs/guide/architecting-an-application/caching/
- Shotstack Ingest/direct signed URL behavior: https://help.shotstack.io/en/articles/16938396-understanding-the-ingest-api
- Creatomate pricing: https://creatomate.com/pricing
- Creatomate pricing mechanics: https://creatomate.com/docs/account/how-does-the-pricing-work
- Creatomate limits/concurrency: https://creatomate.com/docs/api/reference/limits-and-concurrency
- Mux pricing: https://www.mux.com/pricing
- Bunny Stream pricing: https://bunny.net/pricing/stream/
- Cloudflare Stream pricing: https://developers.cloudflare.com/stream/pricing/
- SynthCut upstream: https://github.com/Relo-video/SynthCut
- SynthCut releases: https://github.com/Relo-video/SynthCut/releases
- OTIO docs: https://opentimelineio.readthedocs.io/en/latest/
- Remotion licensing: https://www.remotion.dev/docs/license/pricing
- Premiere UXP: https://developer.adobe.com/premiere-pro/uxp/
- DaVinci Resolve 21.1 feature matrix: https://documents.blackmagicdesign.com/SupportNotes/DaVinci_Resolve_Studio_21_Features.pdf
- Blackmagic current release notes: https://www.blackmagicdesign.com/support/

### Candidate generation
- Klap API: https://docs.klap.app/
- Klap API pricing: https://docs.klap.app/pricing
- Klap current privacy policy: https://klap.app/privacy-policy
- OpusClip pricing/product pattern: https://www.opus.pro/pricing

### ASR
- Deepgram Nova-3 language prompting: https://developers.deepgram.com/docs/nova-3-language-prompting
- Deepgram pre-recorded response/limits: https://developers.deepgram.com/docs/pre-recorded-audio
- Deepgram data/zero retention: https://developers.deepgram.com/trust-security/your-data
- Deepgram pricing: https://deepgram.com/pricing
- OpenAI file transcription: https://developers.openai.com/api/docs/guides/speech-to-text
- OpenAI gpt-transcribe model/pricing: https://developers.openai.com/api/docs/models/gpt-transcribe
- Google Chirp 3: https://docs.cloud.google.com/speech-to-text/docs/models/chirp-3
- Google supported languages: https://docs.cloud.google.com/speech-to-text/docs/speech-to-text-supported-languages
- ElevenLabs STT: https://elevenlabs.io/speech-to-text
- ElevenLabs API STT: https://elevenlabs.io/speech-to-text-api

### Storage/ingest
- Cloudflare R2 pricing: https://developers.cloudflare.com/r2/pricing/
- Cloudflare R2 presigned URLs: https://developers.cloudflare.com/r2/api/s3/presigned-urls/
- Cloudflare R2 multipart uploads: https://developers.cloudflare.com/r2/objects/multipart-objects/
- Cloudflare R2 limits: https://developers.cloudflare.com/r2/platform/limits/
- Cloudflare R2 2026-12-08 pricing change: https://developers.cloudflare.com/changelog/2026-12-08-r2-pricing-update/
- AWS S3 pricing: https://aws.amazon.com/s3/pricing/

### Compute/GPU
- Modal pricing: https://modal.com/pricing
- Runpod serverless pricing: https://www.runpod.io/serverless-gpu

### Output constraints
- Meta Instagram Reels video guidance: https://business-auth.facebook.com/business/ads-guide/update/video/instagram-reels/outcome-engagement/instagram
- Meta Instagram Stories video guidance: https://business-auth.facebook.com/business/ads-guide/update/video/instagram-story

## 18. Gate-A conclusion

The historical Video Studio proved valuable implementation primitives, but its production architecture optimized for an obsolete "free-only Colab T4" constraint. The strongest 2026 Phase-1 baseline is a hybrid system where Vitreum owns the brief interpretation, canonical edit project, source provenance, rights, approval and QC; ordinary media goes directly to object storage; managed ASR/rendering are replaceable commodity adapters; candidate-generation services only propose; and expensive specialists run on scale-to-zero compute only when evidence requires them.

No final Content implementation or permanent infrastructure is authorized by this packet. P1-03.2 must reconcile the proposed contracts and owner choices before P1-05 implementation begins.
