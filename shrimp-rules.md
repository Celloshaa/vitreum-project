# Goose Video Studio implementation rules

These rules are subordinate to `PLAN.md` and live Shrimp but are mandatory for future implementation agents.

## 1. Final product surface

- One public MCP only: `goose-video-studio`.
- One project Skill only: `instagram-reel-producer`.
- One Director role owns planning/editorial reasoning. Specialist models are executors, not separate agents.
- Trend Coach may have separate internal state/scheduler lifecycle but MUST surface through the same final MCP and Skill.

## 2. Exact host/Colab boundary

Local host may only:

- enumerate the selected source folder;
- persist `{source_id, absolute_path, byte_size, mtime_ns}`;
- run the read-only authenticated HTTP Range Source Gateway;
- maintain the official Colab SSH-over-WebSocket/OpenSSH reverse-loopback forward after runtime allocation;
- persist compact job/DAG/evidence state;
- display progress and receive/save final artifacts.

Never run locally:

- ffprobe;
- FFmpeg decode/transcode/proxy/frame extraction;
- SynthCut preview/final render;
- any pretrained/neural model;
- restoration/separation/generative processing;
- final media QC requiring decode.

There is no host-performance detector and no local heavy-work fallback.

## 3. One persistent product Colab

- Allocate exactly one `video-studio-gpu` Google Colab Free T4 session before source inspection.
- Keep that same kernel alive until final Reel acceptance/cancel/provider termination.
- Run all media/model compute there: ffprobe/FFmpeg, TransNetV2, YuNet, SigLIP2, DOVER, speech stack, all-in-one-infer, Qwen, TimeLens, SAM2, restoration, RIFE, DeepFilterNet, Demucs, Seed-VC, validated VACE and SynthCut headless rendering.
- Load/unload model weights sequentially; do not require a second Colab or distributed inference.
- No paid/cloud/local fallback.

## 4. Large-source movement

- Never pre-upload the complete multi-GB source folder.
- Source Gateway supports only HEAD and authenticated HTTP Range GET for allowlisted job files.
- Production source transport is the official Colab CLI SSH-over-WebSocket bridge driven by OpenSSH `-R` loopback forwarding. Source Gateway binds only host loopback; the remote listener binds only Colab loopback. No public hostname, VPN/WARP, Cloudflare/Tailscale/ngrok or router port is in the production path. Prove authenticated HEAD + HTTP 206 Range through the forward before ffprobe. Failure is `source_transport_unavailable` and never triggers public/local/paid/full-upload fallback.
- Colab ffprobe/FFmpeg reads the source URLs as seekable HTTP inputs and fetches only metadata/GOP/keyframe/range bytes needed by the active operation.
- Local gateway does no decode/transcode/thumbnail/proxy work.
- Re-check byte_size and mtime_ns before serving; any change means `source_changed`.
- No arbitrary byte quota: quality determines required reads.

## 5. Planning/DAG rules

Use `PLAN.md` references and semantics:

- ISO/IEC/IEEE 42010:2022 traceability;
- BPMN 2.0.2/ISO 19510 task/dependency/gateway semantics only, no BPMN engine;
- OTIO as compact external-media timeline interchange;
- Lotus IUI 2025 goal->inspect->select->sequence;
- EditDuet SIGGRAPH 2025 edit->critique->revision;
- VideoDiff CHI 2025 preserve meaningful alternatives.

DAG node fields are exactly:

- node_id;
- capability;
- depends_on;
- typed request;
- rationale.

No generic metadata bag, dormant branch node, generic planner framework, message bus or duplicated status source.

Every Reel baseline is:

`source_inspection -> shot_structure -> semantic_index`

because exact timing, structural coverage and searchable footage evidence are consumed by every multi-source Reel.

After baseline evidence, insert only capabilities with a current consumer. Missing branches are absent, not represented as disabled nodes.

## 6. Capability/backend authority

Director sees semantic capabilities only. Backend model names remain internal.

- source inspection/exact PTS -> ffprobe/FFmpeg on Colab;
- shot structure -> TransNetV2;
- semantic retrieval -> SigLIP2 SO400M/16-384;
- face-state support -> YuNet only where useful;
- Persian ASR -> BuzzASR;
- other/mixed ASR -> faster-whisper large-v3-turbo;
- selected displayed caption alignment -> WhisperX;
- music structure -> all-in-one-infer;
- competing-take quality -> DOVER full only when >=2 semantically valid competitors exist;
- semantic/editorial comparison -> Qwen3.5-9B 8-bit;
- exact event boundary -> TimeLens2-4B only when source/shot boundary is insufficient;
- subject mask/track -> SAM2/YuNet path;
- restore/upscale -> NAFNet/Real-ESRGAN by measured defect;
- retime interpolation -> Practical-RIFE only when needed;
- dialogue enhancement -> DeepFilterNet only when selected dialogue is degraded;
- stem remix -> Demucs only when stem-level control is needed;
- voice conversion -> Seed-VC only on explicit requirement;
- generative pixel creation -> VACE only after actual T4 profile acceptance;
- timeline/render -> SynthCut headless + FFmpeg in the same Colab.

## 7. Canonical timeline

- SynthCut is the sole writable timeline/project authority.
- Original source PTS/timebase remains media timing authority.
- OTIO is interchange/portability only.
- No CapCut, Premiere, Blender or second writable NLE in the guaranteed production path.
- CapCut can only be a later optional export/extension after an accepted Reel already exists.
- Remotion is not acceptance-critical because the final toolchain must remain unconditionally free.

## 8. Alternatives and quality

- Do not enforce top-N candidate/shortlist limits.
- Preserve useful alternatives until evidence selects among them.
- Discard only semantically invalid, genuinely redundant or technically unusable candidates.
- DOVER does not replace Qwen; Qwen does not replace DOVER.
- Review the assembled rough cut, not only individual clips.
- Same Director acts as Critic over rendered evidence; do not create permanent extra agents.

## 9. No self-imposed product limits

Never encode a product-wide fixed:

- source count/duration/MB;
- candidate count/shortlist size;
- Qwen input FPS;
- 192/512/1024 or other independent `max_new_tokens` ceiling;
- correction pass count;
- effect/cut cadence;
- caption line count;
- deliberate Colab restart count.

Generation allowance comes from the actual model context window minus measured input/schema needs. Split by semantic unit if a real context limit is reached; never truncate candidates merely to satisfy a chosen constant.

## 10. Correction/recovery

- A rough-cut blocking issue creates only the owning correction branch plus affected timeline/render/review dependencies.
- Reuse unaffected cached evidence.
- Continue correction while the specific blocker changes/improves.
- Same blocker + no measurable progress after its owning correction => explicit failure; do not loop by pass count.
- Provider loss preserves compact host DAG/evidence state; normal flow never intentionally restarts Colab.
- Never silently downgrade model/provider/output quality.

## 11. Development verification

- T1-T6 acceptance is durable historical evidence; T7 supersedes stale runtime wording without rerunning their entire acceptance.
- Run the smallest focused test/check that proves changed behavior.
- Run one real free-T4 smoke only when a model revision, adapter protocol, runtime bootstrap/profile or prior failure invalidates existing evidence.
- T8 is the sole full Reel Studio production E2E.
- T13 is the sole live Trend Coach E2E.
- Do not run model bake-offs, repeated full suites, speculative security layers, fallback mazes or generic framework migrations.

## 12. Necessity gate

Before adding any field/model/backend/state/retry/dependency ask:

`Which current verified requirement fails if this is absent?`

If there is no concrete present consumer and verification path, remove/defer it.
