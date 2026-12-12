# Goose Video Studio — Final Production Architecture

Status: architecture re-freeze for unified adaptive Reel Studio
Research revalidated: 2026-09-24
Execution authority: live Shrimp tasks

## 1. Product and acceptance target

Goose Video Studio accepts:

- one local folder containing the source videos for one Reel job; normal target is 5-10 large raw videos but there is no product count/duration/MB cap;
- one natural-language Reel brief;
- optional user-supplied music/style/reference constraints.

It returns one production-grade Instagram Reel/Short plus its reusable project/timeline state.

The final user-facing product has exactly:

- one MCP server/surface: `goose-video-studio`;
- one project Skill: `instagram-reel-producer`;
- one Director model role visible to the workflow;
- one canonical editorial timeline authority;
- one persistent Google Colab Free product session per active Reel job.

Low-level specialist models are implementation details behind semantic capabilities. The Director never chooses model checkpoints, CLI commands, batch sizes, GPU devices or media-transfer mechanics.

Quality is the priority. Simplification means removing duplicate authorities and unused layers, not reducing model quality, evidence coverage or professional finishing.

## 2. Governing standards and evidence

This architecture deliberately uses established standards/research only where they solve a present problem; it does not introduce a standards framework or BPMN engine.

### 2.1 Architecture description — ISO/IEC/IEEE 42010:2022

Reference: https://www.iso.org/standard/74393.html

Use the standard's concern/viewpoint discipline for architecture documentation. Every runtime element in this plan must state:

`verified concern -> owner -> source of truth -> observable output -> verification`

This prevents undocumented duplicate authorities and hidden fallback paths.

### 2.2 Workflow semantics — BPMN 2.0.2 / ISO/IEC 19510

Reference: https://www.omg.org/spec/BPMN/

Use only the small subset of workflow semantics needed here:

- Task = one semantic capability with declared inputs/outputs;
- dependency = a task cannot run until required evidence exists;
- exclusive gateway = choose only the branch whose evidence predicate is true;
- parallel gateway = independent ready tasks may run concurrently, subject to the single-GPU residency rule;
- terminal failure = a required capability cannot produce valid evidence.

Do NOT add a BPMN runtime, generic workflow engine, message bus or orchestration framework. The product stores a typed DAG directly.

### 2.3 Editorial timeline interchange — OpenTimelineIO

Reference: https://opentimelineio.readthedocs.io/

OTIO's model of an editorial timeline containing clips/tracks/transitions while media remains externally referenced matches the product requirement: canonical edit decisions can remain compact while multi-GB originals remain in the source folder.

SynthCut remains the working timeline/render engine; OTIO is the interchange/portability representation, not a second writable timeline authority.

### 2.4 Professional short-form workflow evidence

Lotus, IUI 2025: https://doi.org/10.1145/3708359.3712090

Its formative study with five professional editors (mean 11.6 years experience) observed a consistent short-form workflow: determine the goal, review footage with the goal in mind, identify key clips, then sequence/edit them into a coherent story. Video Studio therefore plans evidence needs before deep analysis and refines the plan after observing real footage.

EditDuet, SIGGRAPH 2025: https://research.adobe.com/publication/editduet-a-multi-agent-system-for-video-non-linear-editing/

It formulates editing as sequential decision making with edit -> critique -> revision. Video Studio therefore performs an assembled rough-cut review and revises only the affected DAG branch instead of rerunning the pipeline.

VideoDiff, CHI 2025: https://doi.org/10.1145/3706598.3713417

Its professional-editor formative work and user study support preserving/editing alternatives through rough-cut decisions. Video Studio therefore discards candidates only for invalidity or true redundancy, not because of a fixed top-N shortlist.

### 2.5 Project anti-overengineering rule — Necessity Gate

This is a project rule derived from the explicit user requirement, not claimed as an external standard.

A node, dependency, state field, model, backend or retry exists only if:

1. a current Reel requirement consumes its output;
2. no existing authority already owns the same fact;
3. its output changes a downstream decision or verifies correctness;
4. its termination/failure behavior is explicit.

Otherwise remove it. No generic plugin registry, planner framework, provider matrix, duplicated editor or speculative fallback is permitted.

## 3. Hardware and execution boundary — exact, not host-dependent

### 3.1 Local machine is storage/control only

The laptop/desktop performs exactly these product operations:

1. user selects the source folder and submits the Reel brief;
2. enumerate allowed source files;
3. record immutable-for-this-job file identity as `{source_id, absolute_path, byte_size, mtime_ns}`;
4. start the local read-only Source Gateway;
5. maintain the official Colab SSH reverse-forward process for that gateway after the runtime is allocated;
6. persist small JSON/SQLite job state, DAG state and returned evidence;
7. display progress/preview/final output and save the returned final MP4/project data.

The local machine MUST NOT run:

- ffprobe;
- FFmpeg decode/transcode/proxy/frame extraction;
- image/audio decoding for analysis;
- any neural model;
- SynthCut rendering/preview encoding;
- final video render;
- audio restoration/separation;
- generative video processing;
- model-side hashing/indexing that requires reading the whole media payload.

There is no host capability detector and no local-vs-remote heavy-work branch.

### 3.2 Source immutability without full-file hashing

The product does not read an entire multi-GB file locally merely to hash it.

For the lifetime of a job, `{absolute_path, byte_size, mtime_ns, source_id}` is the source identity. The Source Gateway re-checks `byte_size` and `mtime_ns` before serving every range request. If either changes, that source becomes `source_changed` and the job stops before using stale timing/provenance.

This is sufficient for one-job provenance without forcing a full local read or a full remote upload.

### 3.3 Local Source Gateway

The Source Gateway is a read-only HTTP service with exactly:

- `HEAD /source/{source_id}`;
- `GET /source/{source_id}` with HTTP `Range` support;
- bearer token scoped to one active Reel job;
- an allowlist containing only that job's selected source files.

It performs no decode, transcoding, thumbnails, proxy generation, compression, analysis or mutation. It reads requested byte ranges and returns them.

### 3.4 Source transport — official Colab SSH reverse forwarding

Production source transport uses the official Google Colab CLI SSH-over-WebSocket bridge, not a public tunnel, VPN, WARP client or third-party transfer service.

The host starts the Source Gateway on loopback only (`127.0.0.1:<gateway_port>`). After `video-studio-gpu` exists, the host opens one long-lived OpenSSH connection whose `ProxyCommand` is the official `colab ssh --proxy-mode -s video-studio-gpu` bridge and requests one remote forward:

`127.0.0.1:<remote_source_port> -> 127.0.0.1:<gateway_port>`

From inside Colab, ffprobe/FFmpeg therefore read `http://127.0.0.1:<remote_source_port>/source/{source_id}`. Source bytes travel host -> official Colab SSH/WebSocket connection -> runtime loopback. There is no public media URL and Colab does not install/connect to a VPN or remote proxy service.

Authoritative current references:
- official Colab CLI `colab ssh --proxy-mode` is an OpenSSH `ProxyCommand`-compatible WebSocket/stdin bridge intended for plain SSH and SSH-based tooling: https://github.com/googlecolab/google-colab-cli/blob/main/docs/06_ssh_access.md
- Colab managed-runtime policy prohibits connecting to remote proxies; this is why the earlier WARP/Zero Trust client design is rejected: https://research.google.com/colaboratory/faq.html

#### Per-job transport lifecycle

1. start Source Gateway bound only to host loopback;
2. allocate `video-studio-gpu`;
3. establish the official Colab SSH bridge and OpenSSH remote forward with `ExitOnForwardFailure=yes`;
4. keep the SSH forwarding process alive for the complete job;
5. before ffprobe, from Colab issue an authenticated `HEAD` and explicit byte `Range` request against runtime loopback and require correct source metadata / HTTP 206 behavior;
6. perform all remote source probe/seek/sample/final-render reads through that loopback URL;
7. after accepted output/cancel, terminate the forwarding SSH process and Source Gateway, then stop the Colab session once.

The remote forward binds only to Colab loopback. `GatewayPorts` is neither needed nor permitted. The local gateway binds only to host loopback. The bearer token and per-job file allowlist remain required so the transport channel is not itself treated as authorization.

If the official SSH connection or remote forward cannot be established, return `source_transport_unavailable`. The product MUST NOT fall back to a public tunnel, WARP/VPN, blind full-source upload, paid transfer service or local media compute.

T7 must prove on a real hosted Colab runtime that its sshd permits this reverse loopback forwarding and that FFmpeg can seek/range-read through it. Until that smoke passes, transport status is `SELECTED_PENDING_INTEGRATION`, not qualified.

### 3.5 Why private HTTP Range solves the large-source problem

Colab FFmpeg/ffprobe reads source URLs over HTTPS. FFmpeg's HTTP protocol supports seekable resources, byte offsets and ranged requests. Therefore Colab can probe, seek, sample and extract selected ranges without uploading whole source files first.

Reference: https://ffmpeg.org/ffmpeg-protocols.html

Compressed codecs may require nearby keyframe/GOP bytes and container metadata; the system allows those required range reads. The invariant is `remote random-access reads only what the active operation needs`, not an artificial byte quota.

## 4. Colab lifecycle — one session from start to final acceptance

For every Reel job:

1. validate the source folder manifest locally;
2. start the Source Gateway on host loopback;
3. allocate/reuse exactly one named Google Colab Free T4 session: `video-studio-gpu`;
4. establish the official Colab SSH reverse-loopback forward from runtime loopback to the host gateway;
5. bootstrap the complete Video Studio runtime once in that kernel and keep the same kernel + SSH transport alive for source inspection, evidence acquisition, planning refinements, editing, preview review, correction, final render and QC;
6. load only the model required by the current ready capability; unload its weights before loading an incompatible next model;
7. never create a second required Colab session and never require distributed inference;
8. after accepted final output or explicit cancel, download the final artifacts, terminate the SSH forwarding process and gateway, then stop the Colab session once.

If Colab cannot allocate the required GPU, return `provider_unavailable`. There is no paid fallback and no silent local model fallback.

Colab resource availability/lifetime is provider-controlled and dynamic. No product rule claims a 24-hour provider lifetime.

### 4.1 Long-session CLI credential continuity

The Colab VM/session is the product runtime authority; a short-lived CLI runtime-proxy credential MUST NOT be mistaken for VM termination. Current official Colab CLI issue #106 documents ~3600-second runtime-proxy token expiry while the server-side assignment remains alive. T7 must therefore qualify a Colab CLI build that, on 401/404 proxy-auth failure, refreshes the token/URL from the still-listed assignment and preserves the same session/kernel. This requirement applies to `exec`, file operations and `ssh --proxy-mode`, because the source reverse-forward depends on SSH continuity.

Current upstream candidates are open PR #123 (minimal exec/session recovery) and PR #109 (broader exec/file/SSH credential recovery). Neither is merged into the installed official `main` as of this audit. Production may use only: (a) an official release/main revision containing equivalent behavior, or (b) an exact pinned reviewed candidate revision after the same-runtime T4 qualification proves it. Do not copy a private API or create a second session as a token-refresh workaround.

The CLI `--timeout` is only a client-side code-execution wait budget. Video Studio passes an unbounded wait (`inf`) so it does not create an independent product timeout; provider termination, explicit cancellation or operation failure remains authoritative.

## 5. One unified MCP, one Skill, one Director

### 5.1 Public MCP surface

The final `goose-video-studio` MCP exposes semantic operations only:

- `create_reel_job(folder, brief, optional_inputs)`
- `inspect_sources(job_id)`
- `plan_reel(job_id)`
- `run_plan(job_id)`
- `review_reel(job_id)`
- `export_reel(job_id)`
- `get_reel_status(job_id)`
- Trend Coach operations from the same public MCP surface after T9-T13 are integrated.

Existing lower-level T1-T6 tools may remain internal Python APIs for implementation/tests but are not separate user-facing MCP products.

### 5.2 One project Skill

`instagram-reel-producer` is the only project Skill the Director needs for Reel production. It contains:

- professional editorial decision principles;
- Instagram/Reel delivery rules;
- the semantic capability vocabulary;
- DAG construction/refinement rules;
- review/correction policy;
- evidence standards for accepting/rejecting an edit decision.

It does not teach model checkpoint names, Colab commands or backend-specific implementation details.

### 5.3 Director role

There is one Director model role. The same Director performs:

- Planner/Editor reasoning before and during assembly;
- Critic reasoning on rendered rough-cut evidence.

Do not introduce permanent Planner/Editor/Critic agents with separate state. Role changes are prompts over the same authoritative job/DAG state.

Specialist models are capability executors, not agents.

## 6. Typed semantic DAG — exact schema and lifecycle

The DAG is not a generic workflow language. It contains only current job tasks.

Each node contains exactly:

- `node_id`: stable ID inside the job;
- `capability`: one value from the fixed capability set below;
- `depends_on`: node IDs whose evidence is required;
- `request`: typed capability-specific request payload;
- `rationale`: editorial/verification reason this node has a present consumer.

Execution state is maintained by the job executor, not duplicated inside the plan object.

There are no dormant conditional nodes. A branch that is not currently needed is absent. When new evidence creates a need, the Director replaces the current DAG with a new valid DAG that reuses completed evidence by cache key. Old completed evidence is not recomputed unless its inputs/model revision became invalid.

### 6.1 Fixed semantic capability set

- `source_inspection`
- `shot_structure`
- `semantic_index`
- `speech_transcription`
- `caption_alignment`
- `music_structure`
- `candidate_retrieval`
- `take_quality_comparison`
- `editorial_candidate_judgment`
- `temporal_grounding`
- `subject_track_or_isolate`
- `video_restore_or_upscale`
- `video_retime`
- `dialogue_enhance`
- `music_separate_or_remix`
- `voice_convert`
- `generative_video_edit`
- `timeline_edit`
- `rough_cut_render`
- `editorial_review`
- `technical_qc`
- `final_render`

No backend/model name is a DAG capability.

## 7. Prompt -> DAG planning algorithm

### Stage A — compile the brief

The Director converts the user prompt into one `EditorialIntent` containing only facts needed by a downstream decision:

- story objective / transformation / tutorial / highlight / product / narrative goal;
- explicit must-include content;
- explicit exclude/avoid content;
- requested duration only if user specified one;
- output aspect/resolution/fps if specified, otherwise Reel delivery defaults;
- caption language/style request;
- speech/dialogue importance;
- music/rhythm request and supplied music;
- explicit visual/style/effect constraints;
- explicit voice-conversion/generative-edit requirements.

The Director must not invent mandatory effects, cut cadence, shot count or duration.

### Stage B — create Initial Evidence DAG

Every Reel job begins with these three nodes because every downstream edit consumes their output:

1. `source_inspection`
2. `shot_structure` depends on source inspection
3. `semantic_index` depends on source inspection + shot structure

No other capability is automatically inserted.

Why these three are baseline rather than optional:

- source inspection owns exact codec/rotation/audio/PTS/timebase facts;
- shot structure prevents retrieval windows from blindly crossing real edits/transitions and provides coverage units;
- semantic index is the searchable representation required to discover story moments across the user's 5-10 large sources without uploading each full file into the Director context.

### Stage C — remote source inspection on Colab

`source_inspection` executes on Colab:

- ffprobe reads every source through the HTTPS Range Gateway;
- build authoritative timebase/PTS metadata;
- detect audio streams and duration/rotation/color metadata;
- create Colab-resident low-resolution analysis media only as needed by later model operations;
- return only compact metadata/evidence to the host MCP.

`shot_structure` executes TransNetV2 on Colab for all source spans. It returns shot/cut/dissolve boundaries mapped to authoritative source PTS.

`semantic_index` executes on Colab:

- coverage samples are generated inside Colab from source URLs;
- sampling covers every shot and continuous span;
- ambiguous/high-change spans are refined until adjacent evidence no longer hides distinct retrievable states; there is no global FPS ceiling;
- YuNet is executed only for samples containing visible-face content that can improve face-state retrieval;
- SigLIP2 SO400M/16-384 encodes full frames and applicable face crops;
- embeddings + exact source PTS/provenance are returned/stored as compact evidence.

### Stage D — refine Evidence DAG from observed footage

After baseline inspection/indexing, the Director receives the brief plus compact source evidence and adds only capabilities with a present editorial consumer:

- add `speech_transcription` when speech content is relevant to story selection, dialogue editing, captions or user search;
- add `caption_alignment` only after ranges intended for displayed captions are selected;
- add `music_structure` when supplied/source music controls pacing, reveal or beat-synced decisions;
- add `candidate_retrieval` for each required narrative/story slot;
- add `take_quality_comparison` only when two or more semantically valid alternatives compete for the same story slot;
- add `editorial_candidate_judgment` when semantic/editorial comparison among valid alternatives is required;
- add `temporal_grounding` only when exact event onset/end cannot be taken directly from a source/shot boundary;
- add restoration, tracking, retime, dialogue enhancement, music separation, voice conversion or generative edit only when the selected footage/brief creates that requirement.

### Stage E — preserve alternatives, then make editorial choices

Candidate retrieval preserves story/source coverage and useful alternatives. Candidates are removed only when:

- they fail the semantic requirement;
- they are the same source event/range with no meaningful editorial difference;
- later evidence proves them technically unusable for the requested role.

There is no top-N product rule.

The Director creates the `Editorial DAG` from evidence: story order, selected original PTS ranges, audio/caption/music decisions and only the finishing capabilities actually needed.

### Stage F — assemble rough cut

`timeline_edit` creates/updates the one canonical SynthCut timeline using original-media references and exact source PTS.

SynthCut timeline state and OTIO representation are the editorial source of truth. No CapCut/Premiere/secondary timeline is created.

### Stage G — render and critique

`rough_cut_render` executes in the same Colab session using the canonical timeline and source URLs/range reads. No laptop render is used.

`editorial_review` gives the Director the assembled low-resolution Reel plus timeline/evidence summary. The Critic role checks at minimum:

- hook clarity;
- story/comprehension continuity;
- redundancy;
- selected-take quality relative to available alternatives;
- reveal/payoff timing;
- pacing relative to content/music;
- transition motivation/fit;
- framing/subject visibility;
- caption legibility/safe-area placement;
- dialogue/music intelligibility;
- visible technical artifacts introduced by edit/restoration/generation.

### Stage H — targeted correction DAG

For every blocking finding, add only the node(s) that own the defect, then their affected timeline/render/review dependencies.

Examples:

- noisy dialogue -> `dialogue_enhance -> timeline_edit -> rough_cut_render -> editorial_review`;
- bad 9:16 subject framing -> `subject_track_or_isolate -> timeline_edit -> rough_cut_render -> editorial_review`;
- poor slow motion -> `video_retime -> timeline_edit -> rough_cut_render -> editorial_review`;
- wrong moment boundary -> `temporal_grounding -> timeline_edit -> rough_cut_render -> editorial_review`.

Do not rerun semantic indexing, ASR, DOVER or unrelated model stages for a local correction whose inputs remain valid.

Correction continues while the specific blocking finding changes/improves. If the same blocker persists after the owning correction with no measurable change, fail that finding explicitly instead of looping by an arbitrary pass count.

### Stage I — final render/QC

When editorial review has no blocking findings:

1. `technical_qc` validates timeline/media availability, requested resolution/fps/aspect, duration against the timeline within one output frame, unexpected black runs, duplicate source ranges, caption placement, clipping/true peak/loudness and provenance;
2. `final_render` executes on Colab from original source ranges through the Source Gateway, not from analysis proxies;
3. run final deterministic QC on the rendered MP4;
4. download final MP4 + project/OTIO + compact evidence/QC report to the host;
5. stop the SSH reverse-forward process, Source Gateway and Colab session once.

## 8. Capability -> exact backend -> exact execution location

| Capability | Backend | Execution location | Invocation rule |
|---|---|---|---|
| source inspection / exact PTS | FFmpeg + ffprobe | Colab | every job |
| shot structure | TransNetV2 | Colab GPU | every job baseline indexing |
| semantic index/search | SigLIP2 SO400M/16-384 | Colab GPU | every job baseline indexing |
| face-state evidence | YuNet | Colab GPU | only samples where face evidence improves requested retrieval |
| Persian transcription | BuzzASR Persian | Colab GPU | relevant Persian speech |
| non-Persian/mixed transcription | faster-whisper large-v3-turbo | Colab GPU | relevant non-Persian/mixed speech |
| caption word alignment | WhisperX | Colab GPU | only selected ranges that will display captions |
| music map | all-in-one-infer | Colab GPU | music affects editorial timing/structure |
| repeated-take technical/aesthetic comparison | DOVER full | Colab GPU | >=2 semantically valid competing takes for one role |
| semantic/editorial candidate judgment | Qwen3.5-9B 8-bit | Colab GPU | alternatives require contextual/editorial reasoning |
| precise natural-language event interval | TimeLens2-4B | Colab GPU | exact onset/end not already authoritative |
| subject mask/track | SAM2 + YuNet evidence as applicable | Colab GPU | selected shot requires tracked reframe/mask/local effect |
| upscale/restoration/deblur | NAFNet + Real-ESRGAN as required by defect type | Colab GPU | selected shot fails visual-quality requirement and restoration can address the measured defect |
| frame interpolation | Practical-RIFE | Colab GPU | requested retime creates insufficient temporal smoothness |
| speech denoise/isolation | DeepFilterNet | Colab GPU/CPU inside Colab | selected dialogue has measured noise/interference |
| music stem separation/remix | Demucs | Colab GPU | edit requires stem-level music control |
| voice conversion | Seed-VC | Colab GPU | user explicitly requests voice conversion/voice replacement |
| generative add/remove/expand/edit | VACE 1.3B | Colab GPU | prompt/selected correction requires generative pixel creation and T4 profile has passed T7 acceptance |
| timeline/edit/captions/color/keyframes | SynthCut headless core | same Colab session | every assembled Reel; features only when used by plan |
| preview/final encode + technical media QC | SynthCut + FFmpeg | same Colab session | rough cut/final output |

No row has a local compute fallback.

## 9. Model quality and no self-imposed product limits

### 9.1 SigLIP2

Use `timm/ViT-SO400M-16-SigLIP2-384` revision `fec784dabb3081a5f101fc74eefaf9d1ed08237b`. A real free-T4 smoke already proved image/text embedding at 1152 dimensions and about 4.63 GB peak allocated VRAM.

Only embedding caches invalidate when this model changes; source PTS/shot/transcript evidence is not recomputed without an input/revision dependency.

### 9.2 Qwen

Use Qwen/Qwen3.5-9B 8-bit. Do not impose a global input FPS. Frame/video evidence density follows source/candidate temporal change and the model's actual context capacity.

Do not encode `192`, `1024` or another fixed `max_new_tokens` as a product rule. For structured generation, calculate the generation allowance from the model context window minus the measured input-token use and reserve only the tokens required by the prompt/schema. The output terminates naturally on EOS/valid complete schema. If valid output cannot fit the model's actual context window, split the request by semantic unit; never drop candidates to satisfy an arbitrary output cap.

### 9.3 TimeLens2

Use TimeLens2-4B because its published average mIoU is 47.7 vs 48.0 for 8B; the small reported difference does not justify making the product depend on a larger model under the free T4 constraint.

Do not encode a fixed 512/1024 output ceiling as a product limit. Use the model context/contract requirement.

### 9.4 General no-limit rule

There is no product-level fixed:

- number of source files;
- source duration;
- candidate count;
- shortlist size;
- candidate MB total;
- frames/FPS for all videos;
- correction-pass count;
- number of effects;
- cut cadence;
- caption line count;
- generation-token count independent of model context;
- number of Colab restarts (normal value is zero during an active successful job).

A real provider/model/media constraint may impose a runtime bound. That bound must be derived from the current model/provider contract and measured runtime evidence, not chosen as a stylistic/product restriction.

## 10. Canonical editing authority and CapCut decision

SynthCut remains the sole canonical timeline/edit/render authority and runs headlessly in `video-studio-gpu` for production jobs.

Required by-need capabilities include:

- source trim/ripple/story ordering;
- 9:16 crop/reframe with tracked keyframes;
- stabilization;
- white-balance/color consistency and creative grade;
- speed/keyframe work;
- dialogue tightening and J/L cuts where editorially justified;
- captions/text/graphics that can be produced by the free stack;
- music/ducking;
- rendered-frame/timeline inspection;
- cache reuse;
- final MP4 render.

Remotion is not a required product dependency because the product requirement is an unconditionally free toolchain. Motion/text design must have a free SynthCut/FFmpeg path for acceptance.

CapCut is not in the guaranteed production path. Reasons:

- no stable official automation API for the selected MCP workflow;
- community MCPs mutate proprietary draft state and can break with CapCut updates;
- CapCut Desktop is a local application and would violate the no-local-compute/runtime guarantee;
- some advanced AI capabilities require Pro/credits, conflicting with the free-only requirement;
- a second writable timeline would create state divergence.

If a user later explicitly requests a CapCut project/effect, it may be handled as a non-core export/extension after the accepted Reel exists. T8 acceptance cannot depend on CapCut.

## 11. Failure/recovery behavior

- `provider_unavailable`: Colab GPU allocation failed; do not silently run locally.
- `source_transport_unavailable`: the official Colab SSH bridge/reverse forward cannot be established or maintained; do not fall back to a public tunnel, VPN/WARP, local decode, paid transfer or full-source upload.
- `source_unreachable`: Colab cannot read the active Source Gateway; preserve job state and report transport failure.
- `source_changed`: source size/mtime changed after job start; stop before using stale provenance.
- `model_output_invalid`: structured model output cannot be validated/repaired with progress; fail the owning node only.
- `capability_failed`: required backend cannot produce its promised evidence/output; preserve completed independent evidence.
- `editorial_blocked`: review identifies a blocker and its owning correction makes no progress; return the exact blocker.
- `provider_terminated`: persist compact local DAG/evidence state; a later explicit resume may allocate a new session and reuse host-side valid evidence, but the normal flow never deliberately restarts Colab.

There is no alternate paid provider, alternate local-model path or silent lower-quality model.

## 12. Verification and production acceptance

T7 verifies the architecture change with focused unit/component tests and only real runtime smokes whose adapter/profile is new or invalidated.

T8 runs exactly one production E2E with a folder containing 5-10 large raw source videos and a realistic Reel brief. It must prove:

- one public MCP and one project Skill;
- local machine performs only folder/storage/gateway/SSH-transport/state/UI duties;
- Colab is allocated before source media inspection and stays alive through final QC;
- ffprobe/FFmpeg decode/proxy/sample/model/render work never runs locally;
- full multi-GB source files are not pre-uploaded;
- Colab performs seekable HTTP Range reads from originals through the official SSH reverse-forwarded loopback Source Gateway;
- baseline source inspection + shot structure + semantic indexing cover all sources;
- prompt becomes a typed DAG with explicit reasons/dependencies;
- evidence causes only justified capability nodes to be added;
- repeated-take alternatives are preserved without top-N truncation;
- canonical SynthCut timeline uses authoritative original source PTS;
- rough-cut review creates a targeted correction DAG for a planted blocking issue;
- unrelated successful evidence is reused, not recomputed;
- final render is built from original source ranges on Colab;
- final technical and editorial QC pass;
- the SSH reverse forward and gateway stop only after accepted output, immediately before the single Colab shutdown.

Do not add another full E2E, model bake-off or provider matrix after this acceptance unless a later change invalidates the evidence.
