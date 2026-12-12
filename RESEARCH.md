# Research decisions

Research revalidated: 2026-09-25.
Architecture authority is `PLAN.md`; this file records evidence and tool/model-selection reasons.

## 1. Workflow/architecture evidence

### ISO/IEC/IEEE 42010:2022
https://www.iso.org/standard/74393.html

Used for architecture-description discipline: explicit concerns, authorities/viewpoints and traceable verification. We do not introduce an architecture framework runtime.

### BPMN 2.0.2 / ISO/IEC 19510
https://www.omg.org/spec/BPMN/

Used only for standard process semantics: task, dependency, exclusive branch, parallel-ready work and terminal outcomes. We do not install a BPMN engine or generic workflow product.

### OpenTimelineIO
https://opentimelineio.readthedocs.io/

OTIO represents editorial cut information while media remains externally referenced. This matches the requirement to retain large originals in the source folder while carrying compact timeline state. SynthCut remains the writable authority; OTIO is interchange only.

### Lotus — IUI 2025
https://doi.org/10.1145/3708359.3712090

Five professional editors with mean 11.6 years experience were observed transforming long-form video into short form. The reported common workflow is goal first, then footage review with that goal, identification of key clips and coherent sequencing. This supports brief -> evidence-needs planning -> observed-footage refinement rather than a fixed unconditional tool sequence.

### EditDuet — SIGGRAPH 2025
https://research.adobe.com/publication/editduet-a-multi-agent-system-for-video-non-linear-editing/

Treats non-linear editing as sequential decision making with an Editor producing a sequence and a Critic reviewing it. This supports rough-cut render -> critique -> targeted revision. Video Studio uses the same Director in Editor/Critic roles rather than permanent multiple agents.

### VideoDiff — CHI 2025
https://doi.org/10.1145/3706598.3713417

Professional-editor formative work and a user study support retaining/comparing alternatives through rough-cut decisions. This supports the no-fixed-top-N rule and evidence-based pruning only.

## 2. Large-source transport evidence

### FFmpeg HTTP seek/range support
https://ffmpeg.org/ffmpeg-protocols.html

FFmpeg HTTP inputs support seekability plus offset/range-style reads. Video Studio therefore serves the selected local originals through a loopback-only HTTP Range Source Gateway and lets remote ffprobe/FFmpeg request only the bytes required by the active operation.

### Official Colab SSH-over-WebSocket + OpenSSH reverse forwarding
https://github.com/googlecolab/google-colab-cli/blob/main/docs/06_ssh_access.md

The official Colab CLI exposes `colab ssh --proxy-mode` as an OpenSSH-compatible byte bridge. The selected production transport uses one standard OpenSSH reverse forward:

`Colab 127.0.0.1:<remote_port> -> official Colab SSH/WebSocket -> host 127.0.0.1:<gateway_port>`

Selected transport architecture:

- local read-only allowlisted HEAD/Range Source Gateway bound only to host loopback;
- one long-lived OpenSSH master using official `colab ssh --proxy-mode`;
- remote listener bound only to Colab loopback;
- Colab ffprobe/FFmpeg reads seekable `http://127.0.0.1:<remote_port>/source/{source_id}` URLs;
- all decoding, sampling, proxy/audio extraction and final media rendering happen on Colab;
- source `byte_size + mtime_ns` is rechecked before serving each range so changed files cannot silently invalidate provenance.

This removes local media-compute dependency and blind whole-library upload without introducing a public media endpoint, VPN client or third-party transfer service. The path remains `SELECTED_PENDING_INTEGRATION` until Q9 proves reverse forwarding and FFmpeg seek/range behavior on a real hosted Colab runtime.

### Rejected transport alternatives

Cloudflare public/Quick Tunnel, Cloudflare WARP/Zero Trust inside managed Colab, ngrok, Tailscale Funnel and manual public ingress were researched but are not production dependencies. They add public-service constraints, remote-proxy/VPN concerns, transfer limits or router/NAT requirements without improving the consumer outcome. Details remain in `ARCHITECTURE_QUALIFICATION.md`.

## 3. Free compute provider

Google Colab Free through official colab-cli remains the only Video Studio production compute provider.

- one named `video-studio-gpu` session per active Reel job;
- T4 is the proven free compatibility target;
- session starts before source media inspection;
- same kernel remains alive through media probe, models, editing, review, final render and QC;
- models load/unload sequentially;
- no required second Colab, distributed worker or paid/local fallback;
- Colab lifetime/GPU availability are provider-controlled and dynamic; client timeout is not provider lifetime.

Kaggle free GPU remains documented capacity but is intentionally not a fallback because it creates another lifecycle without demonstrated quality gain.

## 4. Baseline indexing stack

### FFmpeg + ffprobe

Authority for remote source probe, exact PTS/timebase, remote decode/sampling/proxies/audio extraction, selected original-range reads and technical render QC.

All production media processing runs inside `video-studio-gpu`; local host no longer executes FFmpeg/ffprobe.

### TransNetV2

Shot-boundary specialist on Colab. Kept in every baseline multi-source Reel index because shot/cut/dissolve structure is consumed by coverage and prevents retrieval windows from blindly crossing editorial discontinuities.

PySceneDetect is not kept as a second boundary authority.

### SigLIP2 SO400M/16 384

Use `timm/ViT-SO400M-16-SigLIP2-384` at Hugging Face revision `fec784dabb3081a5f101fc74eefaf9d1ed08237b`.

A real free-Colab Tesla T4 audit succeeded for image/text embeddings:

- output dimension: 1152;
- peak allocated VRAM: `4,633,221,632` bytes.

This proved the previous B/16-256 selection unnecessarily conservative. Only SigLIP embedding caches invalidate after the change; unrelated source/shot/transcript evidence remains valid.

There is no global product FPS. Coverage is per shot/continuous span and visually ambiguous/high-change spans are refined based on evidence, not an arbitrary universal frame rate.

### YuNet

Face-state support only for samples where visible-face crops improve requested semantic retrieval. Runs on Colab; it is not an unconditional separate identity subsystem.

## 5. Candidate/evidence specialists

### DOVER full

Technical/aesthetic video-quality evidence for genuine competing takes. Run only when two or more semantically valid alternatives compete for the same editorial role. It is not a universal stage and does not replace Qwen semantic reasoning.

### Persian/multilingual speech

All runs on Colab:

- Persian text: BuzzASR Persian;
- non-Persian/mixed: faster-whisper large-v3-turbo;
- displayed selected captions needing word alignment: WhisperX; Persian uses `fa` alignment.

No relevant speech consumer -> no transcription node.

### all-in-one-infer

Music BPM/beat/downbeat/section evidence when music actually controls pacing, reveal or structure. It is not mandatory merely because an audio track exists.

## 6. Semantic/temporal reasoning

### Qwen3.5-9B

Use Qwen/Qwen3.5-9B in the already proven 8-bit bitsandbytes T4 profile.

Roles:

- semantic state/action/expression understanding;
- story fit/composition/transition suitability;
- comparison among semantically valid alternatives;
- assembled-Reel Critic review of hook, continuity, redundancy, payoff, pacing and transition fit.

Do not impose a global 2-fps product rule.

Do not encode `max_new_tokens=192`, `512`, `1024` or any other independent fixed product ceiling. The executor derives generation allowance from the actual model context capacity after measured input/prompt/schema use. If a real context limit is reached, split by semantic unit rather than truncate candidates.

### TimeLens2-4B

Exact natural-language temporal grounding for selected moments whose onset/end is not already authoritative.

Published average mIoU reported by the project is 47.7 for 4B vs 48.0 for 8B. Under the free T4 target, 4B remains the quality/compute optimum rather than an MVP downgrade.

No fixed 512/1024 generation limit is a product requirement.

## 7. Additional DaVinci-equivalent capability backends

These are hidden implementation backends behind the unified Video Studio capability layer, not separate Director-visible tools.

### SAM2
Subject isolation/tracking when a selected shot needs tracked reframe/mask/local effect.

### NAFNet + Real-ESRGAN
Selected-shot restoration/deblur/upscale only when a measured defect has a current consumer. Do not process all source footage speculatively.

### Practical-RIFE
Frame interpolation only when requested retiming/speed work needs smoother intermediate frames.

### DeepFilterNet
Dialogue denoise/isolation when selected dialogue has measured noise/interference.

### Demucs
Music stem separation/remix only when stem-level control is required.

### Seed-VC
Voice conversion only when the user explicitly requests voice replacement/conversion.

### VACE 1.3B
Unified generative add/remove/replace/expand/video-edit backend candidate. It is production-enabled only after T7 proves its selected execution profile on the actual free T4 target. Until that evidence passes, ordinary Reel production remains fully operational without generative pixel creation.

The project does not add separate models for each generative edit subtype when one accepted backend can own the capability family.

## 8. Editor selection

### SynthCut

Canonical timeline/render authority.

Pinned upstream research commit:
`Relo-video/SynthCut@96b1ca0e8b9935cc0d9561a3bc020f29bf9e88a0`

Useful capabilities include trim/ripple, keyframes/reframe, stabilization, grading, dialogue editing, captions/text, rendered-frame/timeline inspection and render cache.

Production architecture now requires the headless core/render path to run in the same Colab session; the laptop is not a rendering fallback.

The upstream `video-editor-pro` Skill remains a useful research/craft reference but is not a second required project Skill. Relevant craft rules are absorbed into the single `instagram-reel-producer` Skill.

Remotion is not acceptance-critical because the final product must have an unconditionally free path for required text/motion output.

### CapCut — researched but not guaranteed production backend

CapCut is strong for human social editing and its community MCPs expose large effects/transition/animation catalogs. It is excluded from T8's guaranteed core because:

- the relevant community automation modifies proprietary draft structures rather than a stable official editing API;
- CapCut Desktop is local and conflicts with the no-local-media-compute guarantee;
- some AI functionality is Pro/credit based;
- a second writable timeline introduces state divergence.

Historical research pin remains:
`nguyenph88/Media-Editor-MCP@1295a6a85cb5ae8e544ebf97dbe28c326b681981/packages/capcut-mcp`

This pin is reference evidence only, not a production dependency. A later explicit CapCut export/effect may be an extension after the accepted Reel already exists.

### Blender / Premiere / other NLEs

Excluded from the guaranteed Reel path because current required Reel/VFX/editorial capabilities can be satisfied without another writable editor/runtime. Add no second NLE merely because it is professionally capable.

## 9. Unified model/tool visibility

The Director must not see model/tool sprawl.

Public product:

- one `goose-video-studio` MCP;
- one `instagram-reel-producer` Skill;
- semantic capabilities and typed DAG nodes only.

Backend names/checkpoints/CLI/install/runtime details stay inside the capability layer.

The same Director performs Editor planning and Critic review against the same authoritative DAG/timeline state.

## 10. Trend Coach public boundary

Trend Coach keeps separate internal schedule/state/Colab lifecycle where required, but it is not a second public MCP or Skill. User-facing operations register on `goose-video-studio` and use the same project Skill.

Its Qwen survivor-analysis runtime may remain `trend-coach-gpu` because it belongs to a different scheduled job lifecycle; this does not change the one-Colab-per-active-Reel requirement.

## 11. Verification policy

- T1-T6 successful evidence remains durable unless the exact model revision/adapter/runtime contract it proves changes.
- T7 proves the Range Gateway + official Colab SSH reverse-forward transport, all-remote media compute, semantic DAG, additional capability routes and remote SynthCut core with focused tests/smokes.
- T8 is the sole full 5-10-source Reel Studio production E2E.
- T13 is the sole live Trend Coach E2E.
- no model bake-off, provider fallback maze or repeated full-stack test matrix.
