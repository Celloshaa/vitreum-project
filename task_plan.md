# Goose Video Studio execution map

Status: synchronized implementation map
Execution authority: live Shrimp T1-T13
Architecture authority: `PLAN.md` + `TREND_COACH_PLAN.md`
Pinned upstream authority: `UPSTREAM_SOURCE_LOCK.md`
Agent development rules: `shrimp-rules.md`

T1-T6 acceptance is durable historical evidence. T7 is the single owner of the final architecture correction and supersedes older T1-T6 wording that allowed host-dependent heavy work or described model stages as an unconditional product sequence. Do not reopen completed acceptance merely to rewrite history.

## Current execution DAG

```text
T1 -> T4 -> {T2,T3} -> T5 -> T6 -> T7 -> T8
T8 -> T9 -> T10 -> T11 -> T12 -> T13
```

## Final product boundary after T7

Externally there is one product:

- one public MCP: `goose-video-studio`;
- one project Skill: `instagram-reel-producer`;
- one Director model role;
- one canonical SynthCut timeline;
- one persistent product Colab session per active Reel job: `video-studio-gpu`.

Trend Coach remains an internally distinct scheduled subsystem because its lifecycle differs, but T9-T13 expose it through the same final `goose-video-studio` MCP rather than a second public MCP product.

## Exact runtime placement

### Local host — allowed operations only

- select/enumerate the source folder;
- create `{source_id, absolute_path, byte_size, mtime_ns}` manifest;
- run read-only HTTP Range Source Gateway;
- maintain one official Colab SSH-over-WebSocket/OpenSSH reverse-loopback forward after runtime allocation;
- persist compact job/DAG/evidence state;
- show UI/progress and save returned final artifacts.

### Local host — forbidden product compute

Do not run locally:

- ffprobe or FFmpeg decode/transcode/proxy/frame extraction;
- SynthCut render/preview encode;
- any pretrained/neural model;
- audio separation/restoration;
- generative video processing;
- final Reel rendering.

There is no host capability detector and no local-heavy-work fallback.

### `video-studio-gpu` Colab — exact responsibilities

The single persistent Colab starts before source media inspection and remains alive until final output/QC/cancel. It runs:

- ffprobe + FFmpeg probe/decode/sample/proxy/range extraction;
- TransNetV2;
- YuNet;
- SigLIP2 SO400M/16-384;
- DOVER full;
- BuzzASR / faster-whisper / WhisperX;
- all-in-one-infer;
- Qwen3.5-9B 8-bit;
- TimeLens2-4B;
- SAM2 when a selected shot needs subject isolation/tracking;
- NAFNet / Real-ESRGAN when selected footage needs restoration/upscale;
- Practical-RIFE when retiming needs interpolation;
- DeepFilterNet when selected dialogue needs enhancement;
- Demucs when stem-level music control is needed;
- Seed-VC only on explicit voice-conversion requirement;
- VACE 1.3B only after its T4 profile is verified and a generative edit is required;
- SynthCut headless core + FFmpeg for canonical preview/final rendering.

Models load/unload sequentially inside the same kernel. A second Colab is never a correctness requirement.

## Source-media transfer contract

Full multi-GB source files are not pre-uploaded.

1. Local Source Gateway exposes only allowlisted files with `HEAD` and authenticated HTTP `Range GET`.
2. After `video-studio-gpu` allocation, host OpenSSH uses the official `colab ssh --proxy-mode` bridge and establishes a loopback-only `-R` from Colab `127.0.0.1:<remote_source_port>` to host `127.0.0.1:<gateway_port>`. No public hostname, VPN/WARP or third-party transport service is used. Forward failure => `source_transport_unavailable`, with no public-tunnel/local-decode/paid/full-upload fallback.
3. Colab ffprobe/FFmpeg reads seekable source URLs and pulls only container metadata, GOP/keyframe neighborhoods and media byte ranges demanded by the active operation.
4. Analysis proxies/samples/audio are created on Colab, not locally.
5. Final render reads the selected original source ranges/handles through the same gateway.
6. If source `byte_size` or `mtime_ns` changes, stop with `source_changed` before stale provenance is used.

No artificial byte quota is introduced; the non-full-upload guarantee is achieved by random access rather than by lowering analysis quality.

## Professional planning method implemented in T7

`PLAN.md` cites the following authorities:

- ISO/IEC/IEEE 42010:2022 for concern/owner/source-of-truth/verification traceability;
- BPMN 2.0.2 / ISO/IEC 19510 task/dependency/gateway semantics, used only as semantics rather than a workflow-engine dependency;
- OpenTimelineIO for compact external-media editorial timeline interchange;
- Lotus (IUI 2025): goal -> inspect footage with that goal -> identify clips -> sequence coherent short form;
- EditDuet (SIGGRAPH 2025): editing as sequential decision making with edit -> critique -> revision;
- VideoDiff (CHI 2025): preserve meaningful alternatives through rough-cut decisions instead of premature top-N collapse.

The implementation uses one typed evolving DAG. It does not install BPMN software or a generic planner framework.

## T1-T6 — completed historical acceptance

The completed work remains valid evidence for contracts, Colab control, retrieval, speech/music adapters, DOVER, Qwen orchestration and TimeLens mapping. Where older task text says deterministic heavy work may run locally or describes a fixed stage sequence, T7's final architecture supersedes that runtime policy.

No T1-T6 full acceptance rerun is required. Only a changed model/revision/adapter/runtime protocol invalidates its relevant focused evidence.

## T7 — implement unified adaptive Reel Studio — in progress

### A. Public surface and contracts

- Replace tool-oriented public flow with one unified `goose-video-studio` Reel surface.
- Keep low-level T1-T6 APIs internal where code reuse/tests need them.
- Add typed `EditorialIntent`, semantic DAG contracts and capability-specific request payloads.
- DAG node fields are exactly: `node_id`, `capability`, `depends_on`, typed `request`, `rationale`.
- Do not add dormant conditional nodes, generic metadata bags or generic workflow DSL fields.

### B. Prompt -> evolving DAG

1. Compile the user brief into `EditorialIntent` without inventing duration/effect/cut rules.
2. Baseline DAG always contains `source_inspection -> shot_structure -> semantic_index` because every multi-source Reel consumes exact timing, coverage units and searchable footage evidence.
3. Execute baseline inspection remotely on Colab through source Range URLs.
4. Refine the DAG from observed evidence. Add only capabilities whose outputs have present editorial consumers.
5. Preserve alternatives; discard only semantically invalid, truly redundant or technically unusable choices.
6. Convert chosen evidence into Editorial DAG and canonical original-PTS ranges.
7. Assemble rough cut.
8. Review rendered rough cut with the same Director in Critic role.
9. Build a targeted Correction DAG for each blocking defect; reuse unaffected evidence.
10. Run final technical QC and final original-media render on Colab.

### C. Capability routing

Exact capability/backend rules are authoritative in `PLAN.md §8`. The Director requests semantic capabilities, never model names.

Mandatory baseline indexing:

- exact source inspection -> ffprobe/FFmpeg Colab;
- structural shot boundaries -> TransNetV2 Colab;
- searchable semantic index -> SigLIP2 SO400M/384 Colab;
- YuNet only where face-state evidence improves retrieval.

Conditional capabilities include speech/caption/music, DOVER comparison, Qwen editorial comparison, TimeLens grounding, SAM2, restoration, RIFE, DeepFilterNet, Demucs, Seed-VC and VACE according to explicit evidence predicates in `PLAN.md`.

### D. Remove self-imposed limits

- replace old SigLIP B/16-256 with validated SO400M/16-384 revision `fec784dabb3081a5f101fc74eefaf9d1ed08237b`;
- no global Qwen 2-fps rule;
- no product `max_new_tokens=192/512/1024` rule; generation allowance derives from actual model context remaining after measured input tokens/schema needs;
- no fixed shortlist/candidate/source/duration/MB/correction/effect/caption-line limits;
- no fixed model execution order beyond true evidence dependencies;
- no deliberate Colab stop/restart during an active successful job.

### E. Editing and free-only toolchain

- SynthCut headless core runs in the same Colab session for production preview/final render.
- SynthCut remains the sole writable timeline authority; OTIO is interchange, not another writable authority.
- use reframe/tracking, stabilization, color, J/L cuts, captions, keyframes, music/ducking and other capabilities only when the DAG requires them.
- Remotion cannot be an acceptance-critical dependency because the required product toolchain must remain unconditionally free.
- CapCut is removed from the guaranteed production path. It may only be a later non-core export/extension after an accepted Reel already exists; T8 cannot depend on it.
- Blender is not part of the Reel production path.

### F. Verification for T7

Run focused verification only for the changed contracts/orchestration/runtime boundaries. Real runtime work required by a newly introduced/changed adapter must be proven once on the actual free T4 target and then reused.

Required T7 evidence before verification:

- Source Gateway serves correct authenticated HTTP ranges and rejects non-allowlisted/changed sources;
- Colab ffprobe/FFmpeg can seek a real source through the SSH reverse-loopback forward without pre-uploading the full file;
- same live Colab kernel handles at least two sequential specialist model loads/unloads plus SynthCut headless preview render;
- SO400M/384 cache invalidation rebuilds embeddings only;
- context-derived Qwen/TimeLens output allowance replaces old fixed token ceilings;
- DAG planner inserts/skips capabilities for deterministic fixtures according to evidence predicates;
- a planted review blocker yields only its owning correction branch;
- no local FFmpeg/model/render path remains as a production fallback;
- qualified Colab CLI/client behavior preserves the same server-side assignment across runtime-proxy token expiry for exec/file/SSH paths; no token-refresh event may allocate a replacement VM;
- client execution wait is unbounded and is not misrepresented as provider/session lifetime.

## T8 — one complete production acceptance

Use one realistic folder with 5-10 large raw videos plus a natural-language Reel brief.

The single E2E must demonstrate in order:

1. folder selection and local source manifest;
2. Source Gateway loopback start -> Colab allocation -> official SSH reverse-loopback forward -> HEAD + explicit Range proof;
3. one `video-studio-gpu` T4 allocation before media inspection;
4. remote source inspection/shot structure/semantic indexing via HTTP Range;
5. compact evidence returned to the Director;
6. typed evidence-driven DAG creation/refinement with selection rationale;
7. conditional capability routing and explicit proof that irrelevant capabilities are absent;
8. alternatives retained until evidence justifies selection;
9. canonical SynthCut rough cut from original PTS references;
10. remote low-res render;
11. Director Critic review;
12. targeted correction DAG for a planted blocking issue;
13. reuse of unaffected completed evidence;
14. final original-range render on Colab;
15. final technical/editorial QC;
16. download MP4 + project/OTIO + compact QC/evidence report;
17. stop the SSH reverse-forward process, Source Gateway and Colab session exactly after acceptance.

Acceptance fails if any neural/FFmpeg/render operation relies on laptop compute, full source libraries are blindly uploaded, multiple public MCPs/Skills are required, or a fixed product cap truncates evidence.

## T9-T13 — Trend Coach inside the same final public MCP

Trend Coach retains a separate internal lifecycle/state namespace because scheduled discovery is operationally different from an active Reel job, but it is not a second user-facing MCP or Skill.

### T9

- implement internal Trend Coach module/process/state/scheduler;
- register Trend Coach semantic operations on the existing `goose-video-studio` MCP;
- extend the same `instagram-reel-producer` Skill with the minimum Trend Coach usage/hand-off guidance needed by the Director;
- default monitored language `fa`; language scope only in V1;
- scheduled acquisition may remain lightweight host/network work; any Trend Coach neural inference uses Colab and never host models.

### T10-T12

Preserve the existing pinned acquisition/outlier/TrendRadar/Qwen/MABWiser methodology. Do not introduce arbitrary scan, evidence-count or timing-window caps. Qwen survivor analysis remains batched remote inference.

### T13

One live `fa` acceptance must prove Trend Coach operations are reachable through the same final MCP and their handoff into Reel planning does not require another public MCP/Skill.

## Development method

1. Evidence/requirement first; no speculative abstraction.
2. One authority for each fact/state.
3. Focused verification after local changes.
4. Real Colab smoke once per changed frozen runtime/model/adapter profile.
5. Reuse durable acceptance evidence.
6. Full Video Studio E2E only T8; full Trend Coach E2E only T13.
7. Fix the owning stage and resume cached work after failure; do not restart unrelated stages.
8. No provider fallback maze, model bake-off, duplicate timeline or generic orchestration framework.
