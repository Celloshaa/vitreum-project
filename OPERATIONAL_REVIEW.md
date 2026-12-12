# Operational review — final Reel Studio flow

Architecture authority: `PLAN.md`.
This document is the concrete operator/user-journey view of that architecture.

## Central conclusion

Video Studio is not a fixed model pipeline and not a collection of independent MCPs. It is one Director-facing Reel Studio with one semantic DAG, one MCP, one Skill, one canonical SynthCut timeline and one persistent free Colab runtime.

The local machine is deliberately not a media-compute dependency.

## Exact start-to-finish user journey

Input example: one folder containing 5-10 large raw videos and a prompt such as:

> Start with the no-makeup state, show concise preparation, hit the finished reveal on the strongest music change, then use the best finished-look shots. Keep it polished and natural.

### 1. Local job creation — no media compute

The host only:

- enumerates the chosen files;
- records `{source_id, absolute_path, byte_size, mtime_ns}`;
- starts the read-only authenticated HTTP Range Source Gateway;
- after Colab allocation, starts the long-lived official Colab SSH reverse-loopback forward;
- stores compact job/DAG state.

It does not run ffprobe, FFmpeg decoding, proxy generation, model inference, SynthCut rendering or final encoding.

### 2. Start the one Colab before inspecting footage

Allocate `video-studio-gpu` T4 once and keep the same kernel alive until accepted output/cancel/provider termination.

Bootstrap once:

- ffmpeg/ffprobe;
- Video Studio model environment;
- SynthCut headless core/runtime.

### 3. Remote baseline inspection/index

Colab reads the originals by HTTP Range from a runtime-loopback URL carried through the official Colab SSH reverse forward to the host loopback Source Gateway.

Baseline DAG:

`source_inspection -> shot_structure -> semantic_index`

- `source_inspection`: remote ffprobe/FFmpeg obtains codec/rotation/audio/exact PTS/timebase evidence.
- `shot_structure`: TransNetV2 measures cuts/dissolves and maps them to authoritative PTS.
- `semantic_index`: Colab creates coverage samples, refines visually ambiguous/high-change spans, runs SigLIP2 SO400M/384 and YuNet only where face-state evidence improves retrieval.

No whole source folder is pre-uploaded. FFmpeg seeks/range-reads the bytes required by each operation.

### 4. Director refines the evidence DAG

The Director receives the user brief plus compact observed footage evidence and adds only capabilities with a present consumer.

Examples:

- speech affects story/captions -> ASR node;
- selected Persian caption range -> WhisperX alignment node;
- music controls reveal/pacing -> music structure node;
- two or more valid competing takes -> DOVER comparison node;
- alternatives need contextual/editorial judgment -> Qwen node;
- exact smile/reveal/action onset is unknown -> TimeLens node;
- selected shot needs tracked 9:16 crop -> SAM2/YuNet tracking node;
- selected dialogue is noisy -> DeepFilterNet node;
- user asks for changed voice -> Seed-VC node;
- requested generative add/remove/extend -> VACE node, only after its T4 profile is accepted.

A capability that has no consumer is absent from the DAG. It is not represented as a disabled task.

### 5. Candidate selection preserves alternatives

Semantic retrieval builds candidates by story role. Do not collapse to top-N.

DOVER is used only when multiple valid takes compete for one role. Qwen adds semantic/editorial evidence. Candidates remain available until evidence makes a decision; only invalid, genuinely redundant or unusable candidates are removed.

### 6. Exact timing and canonical timeline

TimeLens runs only for selected moments whose exact event interval is not already supplied by an authoritative source/shot boundary.

The Director then creates the Editorial DAG and exact source PTS schedule.

SynthCut headless core in the same Colab owns the one writable timeline. Original media is externally referenced; OTIO is interchange/portability only.

### 7. Assemble rough cut

SynthCut applies only the edit operations actually required:

- trim/ripple/story order;
- tracked/keyframed 9:16 reframe;
- stabilization;
- color/white-balance consistency/creative grade;
- J/L cuts and dialogue tightening;
- speed/keyframe work;
- captions/text/graphics available in the free path;
- music/ducking.

The rough-cut preview is rendered on Colab, not on the laptop.

### 8. Critic review and targeted correction

The same Director switches to Critic role and sees the assembled low-resolution Reel plus timeline/evidence summary.

It checks hook, comprehension, redundancy, take quality, reveal/payoff, pacing/music fit, transitions, framing, captions, dialogue/music balance and introduced artifacts.

A blocking issue creates only its owning correction branch.

Example:

`noisy dialogue -> dialogue_enhance -> timeline_edit -> rough_cut_render -> editorial_review`

Unrelated source indexing/retrieval/transcription is reused.

If the same blocker shows no measurable improvement after its owning correction, return `editorial_blocked`; do not loop by a fixed pass count.

### 9. Final render/QC

When no blocking editorial issue remains:

- run technical pre-render checks;
- render final Reel on Colab from original source range reads;
- run final FFmpeg/SynthCut media QC;
- download MP4 + project/OTIO + compact evidence/QC report;
- only then stop the SSH reverse-forward process, Source Gateway and Colab session.

## Exact runtime placement

| Work | Location |
|---|---|
| folder selection/enumeration | local host |
| source stat manifest | local host |
| Range Source Gateway | local host, I/O only |
| official `colab ssh --proxy-mode` bridge + OpenSSH reverse forward | local host transport process; Colab endpoint is loopback only |
| ffprobe / exact PTS | Colab |
| FFmpeg sample/proxy/audio/range decode | Colab |
| TransNetV2 | Colab |
| SigLIP2/YuNet | Colab |
| BuzzASR/faster-whisper/WhisperX | Colab |
| all-in-one-infer | Colab |
| DOVER | Colab |
| Qwen | Colab |
| TimeLens | Colab |
| SAM2 | Colab |
| NAFNet/Real-ESRGAN | Colab |
| RIFE | Colab |
| DeepFilterNet/Demucs | Colab |
| Seed-VC | Colab |
| VACE after accepted T4 profile | Colab |
| SynthCut timeline/render | Colab |
| final FFmpeg QC | Colab |
| compact DAG/evidence persistence | local host |
| final artifact save/UI | local host |

## Why CapCut is not the guaranteed core

CapCut can be excellent for human social editing, but the current automation path is not suitable for the guaranteed product contract:

- no stable official automation API for the chosen community MCP workflow;
- community integrations mutate proprietary draft state;
- desktop-local runtime conflicts with the no-local-media-compute guarantee;
- some advanced AI paths are Pro/credit based;
- a second writable timeline creates state divergence.

Therefore T8 must succeed without CapCut. A later explicit CapCut export/effect request can be a non-core extension after an accepted Reel exists.

## Why the DAG is not overengineering

The implementation does not add a workflow engine. It stores one small typed current-job DAG.

The method is evidence-backed:

- Lotus (IUI 2025): professional editors determine the goal, inspect footage for that goal, identify clips and sequence the story.
- EditDuet (SIGGRAPH 2025): video editing is treated as sequential edit/critique/revision decision making.
- VideoDiff (CHI 2025): preserving meaningful alternatives helps rough-cut decisions.
- BPMN 2.0.2/ISO 19510 contributes only standard task/dependency/gateway semantics.
- ISO/IEC/IEEE 42010:2022 supplies concern/authority/verification traceability.

No BPMN engine, agent swarm, event bus, workflow framework or generic capability registry is introduced.

## No self-imposed product limits

There is no fixed top-N, source count, source duration/MB, candidate MB, global FPS, 192/512/1024 generation ceiling, correction pass count or effect cadence.

The only accepted bounds come from actual user output requirements, media correctness, model context/runtime contracts or current free-provider capacity.
