# Goose Video Studio — Architecture Qualification Dossier

Status: NOT YET QUALIFIED
Qualification date target: before T7 architecture freeze is declared implementation-complete.
Architecture candidate under evaluation: `PLAN.md`.

This dossier is the evidence required to call the architecture decision-quality. `PLAN.md` states the intended architecture; this dossier proves or falsifies that architecture against the user's requirements, known alternatives, quality attributes, real free-T4 behavior and end-to-end output quality.

A plan is not qualified because it sounds coherent, because an LLM prefers it, or because its individual tools have strong papers. It is qualified only when all gates below pass.

## 1. Executable intent contract — what the user actually wants

One user supplies one folder containing several large raw videos (commonly 5-10, without a product count/duration/MB ceiling) and one natural-language Reel brief.

The product must:

1. expose one `goose-video-studio` MCP and one `instagram-reel-producer` Skill;
2. behave like a trained professional Reel editor, not a fixed effect recipe and not an unconstrained generic LLM;
3. create/refine one evidence-driven semantic DAG from the brief and observed footage;
4. invoke only capabilities with a present editorial consumer while preserving useful alternatives until evidence justifies selection;
5. keep one authoritative SynthCut timeline and original PTS/timebase provenance;
6. perform all media decode/transcode, neural inference, editing render and QC on free external compute, never relying on laptop CPU/GPU performance for product correctness;
7. start one `video-studio-gpu` Colab before source inspection and keep that same runtime alive until accepted output/cancel/provider termination;
8. avoid blind pre-upload of multi-GB source libraries by using authenticated random-access HTTP Range reads from originals;
9. provide professional capabilities including semantic retrieval, take comparison, exact temporal grounding, Persian/multilingual speech/captions, music structure, tracked reframe/masking, restoration/upscale/deblur, retiming/interpolation, dialogue enhancement, stem remix, explicit voice conversion and generative video edits when required;
10. render the final accepted Reel from original source ranges and run technical + editorial QC;
11. impose no arbitrary top-N, source-count, source-duration/MB, global FPS, independent token ceiling, effect cadence or correction-pass limit;
12. remain free-only and operational on the actual free Colab T4 target.

If any architecture element cannot be traced to this contract or another binding current requirement, it fails the Necessity Gate and must be removed/deferred.

## 2. Qualification method

### 2.1 ATAM architecture evaluation

Use CMU SEI Architecture Tradeoff Analysis Method concepts to evaluate the candidate architecture against concrete quality-attribute scenarios and identify risks, sensitivity points and tradeoff points.

Reference: https://www.sei.cmu.edu/library/architecture-tradeoff-analysis-method-atam/

The project does not implement an ATAM framework; ATAM is the evaluation method.

### 2.2 ISO/IEC 25010:2023 quality coverage

Use ISO/IEC 25010:2023 as the product-quality reference for verifying that requirements and acceptance are comprehensive rather than focused only on functional output.

Reference: https://www.iso.org/standard/78176.html

For this product the material evaluation concerns are: functional suitability, performance/resource efficiency, compatibility/interoperability, reliability/recoverability, maintainability/modifiability, and interaction/usability at the one-MCP/one-Skill boundary. Security is evaluated only at the actual Source Gateway/Tunnel trust boundary; no speculative security subsystem is added.

### 2.3 Project Necessity Gate

Every surviving architecture element must have:

`verified requirement -> present consumer -> single source of truth -> lifecycle owner -> observable output -> verification`

No speculative framework, registry, fallback, cache, policy, field, model or backend survives without this complete chain.

## 3. Search-closure rule — when research is enough

We cannot prove that no future tool/model will ever be invented. We can prove a dated, reproducible closure over currently known admissible alternatives.

Research is closed only when all conditions are true:

1. every semantic capability in `PLAN.md §8` has an alternatives ledger containing the selected backend and every materially credible current challenger found in official repos/model hubs, current literature and active agent-video/editor ecosystems;
2. every challenger is classified as `REJECTED_BY_HARD_CONSTRAINT`, `BENCHMARK_REQUIRED`, `SELECTED`, or `DOMINATED_AFTER_BENCHMARK`; no `MAYBE` remains;
3. every `BENCHMARK_REQUIRED` challenger has been run on the actual free-T4 target with the same representative input class as its selected competitor;
4. two independent fresh search passes, using different query formulations/source families, produce no new admissible undominated challenger in any capability class;
5. no unresolved architecture risk remains in the ATAM scenario table;
6. the real golden-corpus acceptance and T8 production E2E pass.

After these conditions pass, random repeated web searching is not a valid reason to reopen the architecture. Reopen only under the explicit triggers in §10.

## 4. Replacement rule — no attachment to current choices

A challenger replaces the selected backend when it:

- satisfies all hard constraints: zero-cost for the intended current use, usable on our one-free-T4 architecture, legally usable under its actual license for that use, automatable/headless enough for the unified backend, and no required local compute;
- materially improves the capability's actual consumer outcome on our corpus or removes meaningful operational complexity;
- introduces no unacceptable regression in temporal consistency, fidelity, runtime reliability, memory fit, provenance, or integration complexity.

Published benchmark superiority alone is not sufficient when the benchmark/task differs from our Reel use. Likewise, a slower/heavier model is not rejected merely for being slower if it fits the one-T4 contract and gives a material final-output quality gain.

## 5. Canonical capability qualification ledger

This table is the **only status authority** for capability/backend qualification. Later research sections provide evidence and history but MUST NOT be interpreted as a second status source. Update this table whenever evidence changes a decision.

| Capability | Current candidate | Strongest admissible challenger(s) | Canonical status | Exact remaining gate |
|---|---|---|---|---|
| source probe/timing/media engine | FFmpeg + ffprobe | none with material advantage | `SELECTED` | T7 private-range integration + T8 |
| shot structure | TransNetV2 | no admissible material challenger found in two passes | `SELECTED_PENDING_GOLDEN_CORPUS` | structural-boundary golden fixture |
| semantic retrieval | SigLIP2 SO400M/384 | no stronger admissible first-stage embedding path found | `SELECTED_PENDING_GOLDEN_CORPUS` | prior real-T4 fit already passed; golden retrieval coverage |
| face-state support | YuNet | none needed as standalone authority | `SELECTED` | exercised with face-state retrieval fixture |
| repeated-take quality | DOVER full | DOVER++ | `BENCHMARK_REQUIRED` | same repeated-take fixture, real T4, blind ranking + VRAM/runtime |
| Persian transcript | BuzzASR Persian | Whisper-large-v3/Qwen3-ASR/Omnilingual family reviewed | `SELECTED_PENDING_GOLDEN_CORPUS` | Persian noisy/clean transcription fixture |
| non-Persian/mixed transcript | faster-whisper large-v3-turbo | no material operational challenger found | `SELECTED_PENDING_GOLDEN_CORPUS` | mixed-language fixture |
| selected caption alignment | WhisperX | no stronger open forced-alignment path found | `SELECTED_PENDING_GOLDEN_CORPUS` | Persian + mixed word-timing fixture |
| music structure | all-in-one-infer | no single stronger permissive full-contract challenger found | `SELECTED_PENDING_GOLDEN_CORPUS` | BPM/downbeat/section fixture |
| semantic/editorial judge | Qwen3.5-9B 8-bit | InternVideo3-8B-Instruct | `SELECTED_PENDING_GOLDEN_CORPUS` | Qwen prior T4 fit passed; golden candidate/rough-cut reasoning; benchmark InternVideo3 only if a proven official/admissible T4 profile appears before closure |
| precise temporal grounding | TimeLens2-4B | TimeLens2-8B reviewed; no later stronger admissible family found | `SELECTED_PENDING_GOLDEN_CORPUS` | exact-event golden fixture |
| subject mask/track | SAM2 | SAM 3.1 | `BENCHMARK_REQUIRED` | real T4 install/VRAM + occlusion/fast-motion 9:16 crop stability |
| restoration/upscale/deblur | NAFNet + Real-ESRGAN by defect | BasicVSR++; RealBasicVSR | `BENCHMARK_REQUIRED` | temporally degraded Reel fixture, real T4, artifact/flicker/blind preference |
| restoration hard-rejected alternatives | — | SeedVR2; FlashVSR; RVRT/VRT | `REJECTED_BY_HARD_CONSTRAINT` | SeedVR2 official H100-class; FlashVSR current sm80/sm90 path vs T4 sm75; RVRT/VRT official non-commercial license |
| frame interpolation | Practical-RIFE | ATM-VFI Lite | `BENCHMARK_REQUIRED` | real T4 fast-motion/slow-motion fixture, temporal artifacts + runtime; AMT rejected by commercial-use permission condition |
| dialogue enhancement | DeepFilterNet | MossFormer2_SE_48K | `BENCHMARK_REQUIRED` | noisy Persian talking-head fixture, real T4, blind naturalness/intelligibility/artifacts |
| music stem remix | Demucs | MelBand-RoFormer | `BENCHMARK_REQUIRED` | real T4 stem-bleed/artifact/blind remix fixture |
| voice conversion | Seed-VC family | OpenVoice V2 reviewed | `SELECTED_PENDING_GOLDEN_CORPUS` | pin exact working Seed-VC revision; fork only if a concrete compatibility fix is required; Persian/cross-language speaker-similarity fixture |
| generative add/remove/replace/expand | Wan2.1-VACE-1.3B official profile | no more consolidated permissive T4 candidate found | `BENCHMARK_REQUIRED` | official single-GPU + offload profile must fit real T4 and pass masked edit/add/remove/expand fixture; third-party quantization is not accepted by assumption |
| canonical timeline/editor | SynthCut headless core | WeftCut/OpenCut reviewed | `SELECTED_PENDING_E2E` | same-Colab headless preview/final render + T8 |
| source transport | official Colab CLI SSH-over-WebSocket + OpenSSH reverse loopback forward + local Range Source Gateway | Cloudflare public/Quick Tunnel; WARP/Zero Trust client; ngrok/Tailscale/public port | `SELECTED_PENDING_INTEGRATION` | real hosted-Colab `ssh -R` loopback HEAD/range/ffprobe/seek/final-render proof |

### Hard-rejected transport alternatives

- Cloudflare public hostname / Quick Tunnel: public large-video path conflicts with current free-plan service constraints; Quick Tunnel is development/testing only.
- Cloudflare WARP/Zero Trust client inside Colab: managed Colab explicitly prohibits connecting to remote proxies; current WARP/Mesh paths also require additional client/daemon or TUN/network privileges that add unnecessary failure surface.
- ngrok Free: transfer allowance is far below normal multi-GB source sets.
- Tailscale Funnel/Personal: beta/public-path and plan suitability do not give the unrestricted production foundation required here.
- manual public port/NAT forwarding: makes user router/NAT configuration and public ingress part of correctness.

### Qualification queue order once T4 allocation returns

Run all GPU-dependent gates in **one** persistent `video-studio-gpu` session, unloading each model before the next incompatible profile:

1. official Colab SSH reverse-loopback Range transport smoke first, because every later real-source benchmark depends on remote source access;
2. DOVER vs DOVER++;
3. SAM2 vs SAM3.1;
4. DeepFilterNet vs MossFormer2_SE_48K;
5. Demucs vs MelBand-RoFormer;
6. NAFNet/Real-ESRGAN vs BasicVSR++/RealBasicVSR;
7. Practical-RIFE vs ATM-VFI Lite;
8. official Wan2.1-VACE-1.3B offload/T4 fit + generative edit fixture;
9. golden-corpus passes for already-selected Qwen/TimeLens/ASR/music/voice/editor paths.

Each benchmark terminates with exactly one production winner. Losing challengers are removed from the production dependency plan; no runtime model-selection matrix survives qualification.

## 6. ATAM-style quality-attribute scenarios

Every scenario below must have an observable pass/fail result before qualification.

### QA-1 Functional quality / editorial correctness

Stimulus: user supplies 5-10 large, mixed-quality source videos plus a natural-language Reel brief with transformation/story requirements.
Expected: the Director constructs/refines a valid DAG, finds required story moments, preserves alternatives, produces a coherent rough cut, critiques it and renders an accepted final Reel from original source ranges.
Evidence: golden-corpus output + blind editorial review + T8.

### QA-2 Weak-host independence

Stimulus: host has no usable GPU and limited CPU/RAM.
Expected: no ffprobe/FFmpeg media processing, neural inference, SynthCut render or final encode executes on host; product correctness is unchanged.
Evidence: process/telemetry assertion in T8 and one weak-host run.

### QA-3 Large-source efficiency without quality truncation

Stimulus: several multi-GB videos.
Expected: no blind pre-upload of the full library; Colab can probe/seek/sample/final-render through authenticated Range reads; no fixed byte/candidate/source cap drops required evidence.
Evidence: Range logs + source byte-transfer accounting + complete story coverage.

### QA-4 One-runtime operability

Stimulus: a job requires multiple specialists plus rough-cut/final rendering.
Expected: the same `video-studio-gpu` kernel survives model load/unload cycles, editor/render and QC; no second Colab/distributed worker is required.
Evidence: stable runtime/session identity + resource logs.

### QA-5 Planner/tool-selection correctness

Stimulus: fixtures that individually require or do not require ASR, DOVER, music analysis, TimeLens, tracking, restoration, retime, voice conversion and generative edit.
Expected: exact required nodes are inserted and irrelevant ones are absent; every node has a current consumer/rationale.
Evidence: typed DAG fixture tests plus execution logs.

### QA-6 Targeted recovery

Stimulus: planted noisy-dialogue, framing, or temporal-boundary defect after rough cut.
Expected: only owning correction branch and affected timeline/render/review nodes run; unrelated evidence is reused.
Evidence: DAG diff + cache/execution trace.

### QA-7 Provider/transport/source failure

Stimulus: Colab unavailable/terminated, tunnel interrupted, source mutated.
Expected: explicit documented error/state; no local/paid/silent lower-quality fallback; valid compact state is preserved where defined.
Evidence: fault-injection tests.

### QA-8 Maintainability without genericity

Stimulus: replace one qualified backend (e.g. DOVER -> DOVER++) without changing Director-facing Skill/DAG vocabulary.
Expected: only capability backend/adapter and relevant tests/revision metadata change; no public MCP/Skill/timeline contract change.
Evidence: impact analysis and replacement test.

## 7. Golden corpus — output-quality proof

The qualification corpus is an evaluation fixture, not a product limit. It must cover materially different Reel problems:

1. transformation/beauty: repeated before/process/reveal/after takes + music reveal;
2. Persian talking head: noisy speech, captions, dialogue tightening;
3. mixed-language/tutorial: semantic selection + captions + continuity;
4. fast-motion Reel: tracked reframe + retime/interpolation;
5. degraded/low-light footage: restoration decision and artifact control;
6. generative-edit fixture: object remove/expand/add only if generative capability is part of release acceptance.

Where applicable each fixture should use several large raw source files, not pre-curated short clips.

For each output preserve:

- brief;
- source manifest;
- DAG revisions and rationale;
- selected alternatives and rejected reasons;
- model/backend revisions;
- Colab GPU/VRAM/runtime logs;
- rough cut + final output;
- QC report;
- blind reviewer result.

## 8. Backend benchmark protocol

For every `BENCHMARK_REQUIRED` row:

1. same input and exact consumer request;
2. same T4 session class;
3. selected current backend vs strongest challenger;
4. record install/bootstrap reliability, peak VRAM, runtime and failure behavior;
5. use objective task metrics where meaningful;
6. use blinded pairwise human/editor preference on final consumer output where objective metrics do not capture perceptual/editorial quality;
7. inspect temporal consistency/artifacts, not only one-frame metrics;
8. retain the winner only; remove losing production dependency/path.

Do not create permanent runtime bake-offs or model-selection matrices. Qualification competition ends at architecture freeze.

## 9. Evidence package / what counts as the proof

The final proof is not one prose document. The qualification package is:

- `ARCHITECTURE_QUALIFICATION.md` — requirements, alternatives, risks, decisions and verdict;
- `PLAN.md` — qualified target architecture;
- live Shrimp T7/T8 — executable implementation/acceptance obligations;
- pinned model/tool revisions in repository authority files;
- real T4 benchmark logs/artifacts for every challenger gate;
- golden-corpus outputs + blind evaluation results;
- T8 production E2E artifacts/logs/QC.

A reader must be able to trace every selected capability backend from requirement -> alternative search -> evidence -> decision -> implementation owner -> acceptance evidence.

## 10. Reopen triggers after qualification

After status becomes `QUALIFIED`, do not re-run broad research merely because someone asks 'maybe there is something newer'. Reopen only when one of these occurs:

- a selected dependency becomes unavailable, paid, incompatible, unmaintained enough to break operation, or changes license materially;
- Colab Free hardware/runtime contract changes enough to invalidate a proven profile;
- a concrete new tool/model presents credible evidence of material superiority for one of our current capability consumers while satisfying all hard constraints;
- T8/production reveals a quality or reliability defect not covered by the current architecture;
- user requirements materially change.

A reopen is local to the affected capability/quality scenario unless evidence proves architecture-wide impact.

## 11. Final qualification verdict

Current verdict: **NOT YET QUALIFIED**.

The overall architecture shape is strongly supported by requirements and professional/editorial research, but the fresh adversarial search found unresolved backend challengers. At minimum DOVER++, SAM 3.1, MossFormer2_SE_48K and BS/MelBand-RoFormer require focused qualification against the currently selected backends; temporal restoration also requires closing the gap between high-quality modern temporal models and the actual free-T4 constraint.

The architecture may be declared `QUALIFIED` only after:

- all challenger-ledger rows have terminal decisions;
- all ATAM-style scenarios pass or have explicitly accepted unavoidable provider limitations;
- the golden corpus meets output-quality acceptance;
- T8 passes on the real unified system.

Until then, claiming 'best possible' would be stronger than the evidence supports.

## 12. Current qualification infrastructure blocker — 2026-09-24

Real free-T4 challenger benchmarks are temporarily blocked by the official Colab CLI/session backend, not by repository code or missing OAuth scopes.

Observed evidence on the qualification host:

- upgraded `google-colab-cli` from 0.6.0 to current 0.7.2;
- `colab whoami` succeeds and current OAuth scopes include `colaboratory`, `cloud-platform`, `userinfo.email`, `openid` and related identity scopes;
- `GET https://colab.research.google.com/tun/m/assignments?authuser=0` returns a raw Google HTTP 404;
- direct `colab new -s video-studio-gpu --gpu T4` through the installed 0.7.2 client also reaches a raw Google 404 on the research `/tun/m/assign` path;
- current upstream CLI documentation is inconsistent about assignment host: parts document the production research host while current session-management documentation shows sandbox assignment/unassignment paths;
- an isolated qualification-host patch adding documented `authuser=0&nsa=1` did not restore allocation;
- an isolated qualification-host patch routing only assign/unassign to the documented sandbox host produced HTTP 403 permission denial;
- local Colab logs prove this same environment successfully used and released a T4 session on 2026-09-23, so this is a current endpoint/provider/CLI regression rather than evidence that the project architecture can never use Colab.

The experimental patches above are outside the repository and are NOT product implementation or architecture decisions.

Qualification consequence:

- do not mark any new T4 challenger benchmark complete while allocation is unavailable;
- do not substitute local compute, a paid provider or an unqualified alternate provider;
- continue all source/document/license/architecture qualification work and prepare exact benchmark fixtures/scripts;
- when official T4 allocation becomes available again, run the pending benchmark queue in one persistent `video-studio-gpu` session before changing this dossier to `QUALIFIED`.

Status of T4-dependent challenger rows remains `BENCHMARK_REQUIRED`, not failed and not selected by assumption.

## 13. Second independent challenger-search pass — 2026-09-24

This pass intentionally used different query/source families from the first pass: current official/Hugging Face model cards, inference-focused packages, current release pages and current architecture repositories rather than only original paper/repository discovery queries.

### 13.1 DOVER++ — executable challenger confirmed

The official DOVER project states that DOVER and DOVER++ weights were uploaded to Hugging Face. A current downstream production integration points specifically to `teowu/DOVER/DOVER_plus_plus.pth`, so DOVER++ is not merely a paper/training idea.

The DIVIDE-MaxWell page reports DOVER++ SROCC 0.8071 / PLCC 0.8126 / KROCC 0.6136 on its fine-tuned split, while DOVER 0.7477 / 0.7546 / 0.5510 shown on that page is zero-shot and therefore not an apples-to-apples proof of superiority for our consumer.

Decision: remain `BENCHMARK_REQUIRED` against DOVER full on our repeated-take consumer. Do not select DOVER++ from paper numbers alone.

### 13.2 SAM 3.1 — admissible but operationally more constrained

Current official facts:

- SAM 3.1 released 2026-03-27;
- Object Multiplex adds shared-memory joint multi-object tracking and the published checkpoint family improves VOS results on most reported benchmarks;
- requires Python 3.12+, PyTorch 2.7+, CUDA 12.6+;
- checkpoints are gated on Hugging Face and require acceptance/contact sharing;
- license is Meta's SAM License: royalty-free limited rights rather than Apache/MIT.

Decision: `BENCHMARK_REQUIRED`. It satisfies the free-cost requirement but must beat SAM2 enough on real Reel tracking/reframe to justify gated provisioning, custom license and newer CUDA/PyTorch constraints.

### 13.3 MossFormer2_SE_48K — clean admissible speech-enhancement challenger

Current official model repo is Apache-2.0, checkpoint size about 222 MB with SHA256-addressable artifact. ClearerVoice-Studio itself is Apache-2.0 and exposes NumPy-to-NumPy inference in the current toolkit.

The toolkit's own VoiceBank+DEMAND 48 kHz comparison reports MossFormer2_SE_48K above DeepFilterNet in PESQ (3.15 vs 3.03), COVL (3.64 vs 3.55), CSIG (4.23 vs 4.20), SI-SDR (19.36 vs 15.71) and SNR (19.22 vs 15.66), while DeepFilterNet remains slightly higher in some metrics such as SRMR/SSNR.

Decision: `BENCHMARK_REQUIRED`; same noisy Persian/talking-head fixture, blind naturalness/intelligibility and artifact check decide.

### 13.4 MelBand-RoFormer — operational music-separation challenger strengthened

`openmirlab/melband-roformer-infer` is MIT, inference-only, pip-installable, explicit CUDA device selectable, has a lifecycle API (`load/release/close`), and uses SHA256-verified checkpoint download. Its recommended Kimberley Jensen vocal checkpoint is currently MIT and about 913 MB with published SHA256.

This is operationally better suited to our hidden-backend model than a GUI/UVR stack because it has no GUI/training dependency and can explicitly free resident model state between stages.

Decision: `BENCHMARK_REQUIRED` against Demucs for the exact stem/remix consumer. If quality is materially better and T4 memory/runtime fit, replace Demucs rather than keeping both production paths.

### 13.5 FlashVSR — official path rejected for T4

FlashVSR requires the MIT-HAN-Lab Block-Sparse-Attention backend. Current official FlashVSR documentation reports testing on A100/A800/H200 and says other GPU compatibility is unknown. More decisively, the current Block-Sparse-Attention build shown in its own issue logs generates `sm80` and `sm90` kernels; current source logic is written around sm8x/sm80/sm90. A Tesla T4 is compute capability 7.5 (`sm75`).

Decision: official FlashVSR profile = `REJECTED_BY_HARD_CONSTRAINT` for the one-free-T4 architecture. Do not add a community low-VRAM port as a silent substitute because that would qualify a different implementation/quality profile.

### 13.6 Temporal restoration challengers that remain admissible

BasicVSR++ and RealBasicVSR official repositories both ship inference paths and Colab demos; BasicVSR++ includes pretrained video SR/deblur/denoise paths and RealBasicVSR targets real-world video super-resolution. These are older than diffusion VSR methods but operationally far closer to the actual T4 constraint.

RVRT/VRT are not admissible for an unconditionally free production dependency because their official project license is CC-BY-NC even though some dependencies are permissive.

Decision:

- BasicVSR++/RealBasicVSR: `BENCHMARK_REQUIRED` against the current NAFNet/Real-ESRGAN path on temporally sensitive degraded Reel footage;
- RVRT/VRT: no longer hard-rejected solely for CC-BY-NC. Keep `BENCHMARK_REQUIRED` if a T4-fit official profile is operational; if it wins materially, selection requires resolving whether the actual intended use is allowed by that license;
- FlashVSR: `REJECTED_BY_HARD_CONSTRAINT` on current T4 architecture.

### 13.7 Qwen3.5-9B second-pass challenge

InternVideo3-8B-Instruct remains the strongest clearly relevant video-specialist challenger found. Current Hugging Face checkpoint size is about 18.7 GB and Apache-2.0; current official family focuses on long-horizon video reasoning/agents. Qwen3.5-9B is also Apache-2.0 and about 19.3 GB full-precision, but this project already proved its 8-bit profile on a real T4 (~11.68 GB peak historical evidence).

Decision: Qwen remains `SELECTED_PENDING_GOLDEN_CORPUS`. InternVideo3 does not currently displace it because no official/proven T4 quantized profile has been established and the product already narrows large footage to candidate windows before semantic judging. If an actual T4-compatible InternVideo3 profile is later demonstrated during the still-open qualification window, it must be benchmarked on the same candidate/rough-cut reasoning fixture before final `QUALIFIED` status.

### 13.8 TimeLens2 second-pass challenge

Current TimeLens repository itself identifies TimeLens2 (2026-07) as the next-generation generalist family after TimeLens CVPR 2026. The second independent search found no later open-source temporal-grounding family with a stronger documented combination of short/long video, repeated events, question/descriptive queries and released models under our current constraints.

Decision: TimeLens2-4B remains `SELECTED_PENDING_GOLDEN_CORPUS`; its 4B vs 8B published gap is still only 47.7 vs 48.0 average mIoU in the previously audited table.

### 13.9 Persian ASR second-pass challenge

BuzzASR Persian's current EMNLP 2026 model card explicitly compares against Whisper-large-v3, Omnilingual 1B/7B, MMS, Qwen3-ASR and Cohere Transcribe and reports the lowest open-system combined FLEURS + Common Voice CER: 4.71%, versus 11.98% for Whisper-large-v3 zero-shot. A separate current Persian Whisper-large-v3 fine-tune reports WER 26.54 on its evaluation set and does not present stronger cross-dataset evidence.

Decision: BuzzASR Persian = `SELECTED_PENDING_GOLDEN_CORPUS`; no second-pass challenger currently justifies a production bake-off.

### 13.10 Frame interpolation second-pass challenge

ATM-VFI (ICASSP 2025) has released Base/Lite checkpoints and is integrated into current frame-interpolation tooling. EMA-VFI and AMT remain credible alternatives, but AMT's official code requires permission for commercial use, violating the unrestricted-free-toolchain requirement. RIFE remains operationally mature and permissive in the existing plan.

Decision:

- AMT: do not hard-reject solely because commercial use requires permission. If an official T4-fit profile is practical, include it in the interpolation benchmark; if it wins materially, license/use becomes a real product decision;
- ATM-VFI Lite: `BENCHMARK_REQUIRED` against Practical-RIFE when T4 allocation returns, because it is lightweight (~12M parameters) and newer enough to be a credible quality challenger;
- EMA-VFI: no evidence in this pass that it materially dominates the selected/newer candidates for our retime consumer; keep as `REJECTED_NO_MATERIAL_ADVANTAGE` unless later evidence changes.

### 13.11 Voice conversion second-pass challenge

Seed-VC's original repository is archived, but its published evaluation compares directly with OpenVoice and CosyVoice and reports stronger speaker-similarity/intelligibility results; current maintained forks continue the same model family and retain T4-specific fine-tuning evidence. OpenVoice V2 is MIT and useful for cross-lingual tone/style cloning, but no fresh evidence found in this pass shows it dominates Seed-VC for the explicit voice-conversion consumer.

Decision: Seed-VC remains `SELECTED_PENDING_GOLDEN_CORPUS`; pin a maintained inference fork/revision before release rather than depending on the archived upstream HEAD.

### 13.12 Music structure second-pass challenge

The current `all-in-one-infer` package is a maintained 2026 inference-focused repackaging of the original All-In-One research, preserving tempo, beats, downbeats, functional segment boundaries and labels while removing obsolete NATTEN/compiler dependency and adding model caching/GPU cleanup. No second-pass model was found that covers this full exact output contract more strongly with a simpler permissive production path.

Decision: all-in-one-infer remains `SELECTED_PENDING_GOLDEN_CORPUS`.

### 13.13 Canonical editor second-pass challenge

- SynthCut currently advertises stable status, one persistent core/timeline source of truth, headless core + MCP and broad edit surface.
- WeftCut is a credible agent-first NLE challenger but explicitly states it is still under active development before v1.0.0 and is primarily a real desktop NLE with localhost MCP.
- OpenCut's current rewrite explicitly lists Editor API, MCP server and headless mode as *coming*, not present production capabilities.

Decision: SynthCut remains `SELECTED_PENDING_E2E`; WeftCut/OpenCut do not currently satisfy the same production/headless maturity contract strongly enough to justify replacing it before T8.

### 13.14 Second-pass closure status

Second independent search has now been executed across the main capability classes. It found new real challengers (ATM-VFI Lite, BasicVSR++/RealBasicVSR) and converted several uncertainties into hard rejections (FlashVSR official T4 path, RVRT/VRT license, AMT commercial-use restriction).

Research closure is still NOT complete because all `BENCHMARK_REQUIRED` rows need real T4 evidence once the current Colab provider/CLI allocation regression clears.

## 14. Source transport qualification correction — official Colab SSH reverse forwarding

Transport was adversarially re-evaluated after the Cloudflare private-route proposal. The goal is not to preserve a previous transport choice; it is to satisfy the actual product requirement with the fewest independent systems: large originals stay on the host, the host performs storage I/O only, Colab performs all media compute, no complete source library is blindly uploaded, and no public/paid transport becomes part of correctness.

### 14.1 Rejected public-tunnel paths

Cloudflare public hostname / Quick Tunnel remains `REJECTED_BY_HARD_CONSTRAINT` for the large-source production path. Quick Tunnel is a development/testing mechanism and the public-hostname path adds service-specific large-video constraints. ngrok/Tailscale Funnel/manual public ingress add independent public-service limits, public exposure or router/NAT dependency without improving the consumer outcome.

### 14.2 Rejected WARP / Zero Trust client inside Colab

Managed Colab's current FAQ explicitly lists **connecting to remote proxies** among prohibited activities. Cloudflare One Client/WARP is a remote network tunnel/proxy client, so using it inside the managed runtime cannot be the production contract. Current Cloudflare Mesh container guidance also requires `NET_ADMIN`, `NET_RAW` and `/dev/net/tun`; this is extra privileged-network machinery that is unnecessary if the official Colab transport can carry the source connection itself.

Decision: Cloudflare WARP/Zero Trust client inside Colab = `REJECTED_BY_HARD_CONSTRAINT`.

References:
- Colab restricted activities: https://research.google.com/colaboratory/faq.html
- Cloudflare headless client: https://developers.cloudflare.com/cloudflare-one/tutorials/deploy-client-headless-linux/
- Cloudflare Mesh container privileges: https://developers.cloudflare.com/mesh/guides/run-mesh-in-containers/

### 14.3 Selected candidate — official Colab SSH bridge + reverse loopback forward

The current official `google-colab-cli` exposes `colab ssh --proxy-mode` as an OpenSSH `ProxyCommand`-compatible WebSocket/stdin bridge. Its design explicitly says the bridge is transport that SSH-based tools can drive; current integration tests exercise a real SSH remote command through the bridge. Standard OpenSSH therefore becomes the only additional local process needed to request a remote loopback forward.

Candidate topology:

`local source file -> loopback Source Gateway -> local OpenSSH client -> official colab ssh WebSocket bridge -> runtime sshd -> Colab 127.0.0.1:<remote_source_port> -> ffprobe/FFmpeg`

Properties:

- no public hostname, DNS record or Internet-visible media endpoint;
- no WARP/VPN/proxy client inside Colab;
- no Cloudflare/Tailscale/ngrok account or daemon;
- Source Gateway remains loopback-only on the host and read-only;
- reverse forward binds loopback-only inside Colab, so `GatewayPorts` is not needed;
- existing per-job bearer token + source allowlist remain the authorization layer;
- source data is transferred only when Colab ffprobe/FFmpeg issues HTTP Range reads;
- one long-lived SSH forwarding process is lifecycle-owned by the Reel job and terminates before the one Colab shutdown.

Reference: https://github.com/googlecolab/google-colab-cli/blob/main/docs/06_ssh_access.md

Status: `SELECTED_PENDING_INTEGRATION`.

Required T7 proof before qualification:

1. fresh hosted Colab session created through the official CLI exposes the documented SSH-over-WebSocket endpoint;
2. OpenSSH using `ProxyCommand=colab ssh --proxy-mode -s video-studio-gpu` can establish `-R 127.0.0.1:<remote>:127.0.0.1:<gateway>` with `ExitOnForwardFailure=yes`;
3. the remote listener exists only on runtime loopback;
4. authenticated `HEAD` and explicit byte `Range` requests from Colab return correct metadata/HTTP 206 through the forward;
5. ffprobe and FFmpeg seek multiple offsets without pre-uploading the complete source;
6. measured gateway byte counts show demand-driven reads, not an implicit full copy;
7. final render can read selected original ranges through the same forward;
8. killing the SSH forwarding process produces explicit `source_transport_unavailable` / `source_unreachable` and never activates a public, VPN, paid, full-upload or local-compute fallback.

The official CLI currently has an upstream assignment-endpoint regression on the qualification host, so these live assertions remain pending rather than assumed.

### 14.4 Transport decision rule

Do not create a runtime transport matrix. If the official reverse-forward smoke passes, it is the sole production source transport. If the hosted runtime's sshd forbids reverse loopback forwarding or the current Colab service contract makes this path invalid, reopen only this transport row and choose the next solution against the same hard constraints; do not silently retain Cloudflare WARP or a public tunnel.

## 15. Runtime composition qualification — one Colab VM, minimum necessary environment isolation

The hard product requirement is one persistent `video-studio-gpu` Colab VM/session from pre-inspection through final acceptance. It is **not** a requirement that every specialist share one Python site-packages environment if their binding dependencies are mutually incompatible.

### 15.1 Default architecture

Prefer one shared remote Python environment because it has the least bootstrap time, mutable state and failure surface. Before the first model import, the session bootstrap freezes the shared core runtime versions required by all selected compatible backends. During an active job, no stage may silently upgrade/downgrade core `torch`, `torchaudio`, `torchvision`, `numpy`, `transformers` or CUDA-bound packages underneath an already-running kernel.

Lazy specialist installation is allowed only for packages that do not mutate the frozen shared core runtime.

### 15.2 Verified current conflict

Current upstream requirements create one concrete incompatibility among qualification candidates:

- WhisperX 3.8.7rc1 requires `numpy>=2.1.0` and a PyTorch 2.8-family stack;
- SAM 3.1 requires `numpy>=1.26,<2` and documents Python 3.12+, PyTorch 2.7+ and CUDA 12.6+.

Therefore WhisperX 3.8.7rc1 and SAM 3.1 cannot coexist in one standards-compliant Python environment because their NumPy ranges do not intersect.

This does **not** justify multiple Colab sessions.

### 15.3 Necessity-gated isolation rule

A stage-specific isolated Python environment/process inside the same Colab VM is permitted only when all conditions are true:

1. the backend materially wins its qualification consumer against the simpler compatible backend;
2. the conflict is a real package/runtime incompatibility, not a hypothetical future concern;
3. the isolated environment is created once during session bootstrap or immediately before its first use and then reused for that job;
4. it has exactly one lifecycle owner and one capability consumer;
5. it does not create another MCP, planner, timeline, provider or Colab session;
6. model/media inputs remain in the same Colab filesystem and outputs return through the existing typed capability contract;
7. unload/termination semantics are explicit and verified.

If SAM 3.1 does not materially beat SAM2 for actual Reel tracking/reframe, keep SAM2 and do **not** introduce the isolated environment.

No generic environment registry, plugin environment manager, container orchestration layer or per-model venv is allowed.

### 15.4 Qualification consequence

Runtime composition is now a qualification gate. A backend cannot be selected merely because it fits VRAM independently; its installation/runtime contract must coexist with the selected stack inside the same persistent Colab VM without mutating another selected stage's environment unexpectedly.

The final selected stack must prove:

- shared-core bootstrap is deterministic;
- installed core package versions remain unchanged throughout a full sequential capability run;
- each selected model can load, infer and unload in turn;
- CUDA memory returns to the expected post-unload baseline between incompatible resident models;
- any approved isolated stage environment is justified by a benchmark winner and does not restart the Colab VM/kernel used by the shared orchestration state.

## 14. Long-running Colab client qualification — 2026-09-25

A second operational issue was found independently of the current allocation outage: Google Colab CLI issue #106 documents that `RuntimeProxyInfo.token` expires independently of the VM assignment at roughly 3600 seconds. Stock/current main code can treat the resulting 401/404 as a lost session and prune the local binding even while `list_assignments()` still reports the same live VM.

Current upstream remediation candidates:

- googlecolab/google-colab-cli PR #123, head `386f3c10f354aebb224b680c6967ae397c435930`: minimal reactive recovery before pruning. It is open/unmerged. Independent A/B validation reported a patched 0.6.0 session continuing to ~190 minutes through three token expiries, but file operations remained dependent on a preceding refreshed exec.
- googlecolab/google-colab-cli PR #109, head `5c3c7866d0d4ac815719e4224e1f125abb17fc5f`: broader refresh/retry across exec, file operations, automation, console and SSH plus endpoint-guarded state writes. It is also open/unmerged and currently not present in the installed official main build.

Product impact: this is a **qualification requirement**, not permission to restart Colab hourly. The same server-side assignment/kernel must survive proxy-credential renewal. Because Video Studio uses `colab ssh --proxy-mode` for the reverse source forward, qualification must cover SSH reconnection as well as exec and download/upload paths.

Decision: add a `COLAB_CLIENT_CONTINUITY` gate. It passes only when a specific Colab CLI revision is pinned and a real hosted session proves, without VM replacement:

1. initial T4 allocation and kernel identity capture;
2. exec before and after at least one runtime-proxy credential refresh/expiry event;
3. file operation after refresh;
4. SSH proxy-mode/reverse-forward establishment or re-establishment after refresh;
5. identical assignment endpoint and preserved kernel state;
6. no local binding deletion while control plane still lists that endpoint.

If upstream merges/releases equivalent behavior before qualification, use that official revision. Otherwise the only admissible temporary candidate is an exact reviewed/pinned upstream PR commit that passes this gate. Do not maintain a project-local fork unless a concrete unmerged compatibility defect forces it.

### Allocation outage clarification — 2026-09-25

The current qualification host cannot allocate **either CPU or T4** sessions: both PyPI 0.7.2 and official `main` build `0.7.3.dev1+g6235a672c` receive raw HTTP 404 on `colab.research.google.com/tun/m/assign`; `colab sessions` likewise receives raw HTTP 404 from `/tun/m/assignments`. OAuth `whoami` and scopes are valid, and this same environment used a real T4 successfully on 2026-09-23.

Network-path qualification now rules out the Copula direct route as the explanation for that 404. Developer itself is healthy over its direct Cloudflare path (`reachable=true`, HTTP 200, tunnel healthy), so Aether was kept out of Developer. Aether 2.1.0 was then qualified independently: country probing produced no reachable measured country; Psiphon-only exposed a listener but failed the required end-to-end SOCKS check; Tor-only via built-in obfs4 did pass a real Cloudflare HTTPS request on `127.0.0.1:1819`. Running the same official Colab CLI through that proven Tor egress still returned the identical `/tun/m/assignments` HTTP 404. Thus the failure is not specific to the host's direct public egress.

The current official Colab CLI `main` head is the same installed `6235a672c` build and still hard-codes `https://colab.research.google.com` as the production session domain. Its session-management notes mention `colab.sandbox.google.com` for the allocation HAR, but a one-off bearer-auth request to that host returned generic HTTP 403 and therefore does not justify a product/client patch. Aether `--tor-reverse` was also tested only as an external qualification route, not as product architecture: obfs4 brought Tor up, but all remembered MASQUE gateways failed and one complete 120-second balanced fresh scan found no usable MASQUE gateway. The automatic second scan was stopped rather than repeated.

Therefore the present blocker is a Colab frontend/session-backend or current official-client/backend contract issue, not evidence of exhausted T4 quota, a Video Studio architecture failure, or a Copula routing failure. Aether is stopped after qualification, Developer remains direct and healthy, and no local/paid compute fallback or Aether dependency is introduced into Video Studio.
