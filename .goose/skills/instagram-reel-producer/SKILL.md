---
name: instagram-reel-producer
description: Produce a production Instagram Reel/Short through the single Goose Video Studio MCP using evidence-driven planning, one evolving semantic DAG, one persistent Colab runtime and a canonical SynthCut timeline.
---

# Instagram Reel Producer

This is the only project Skill required to plan, edit, review and export a Reel. Do not require another project/upstream Skill to complete the workflow.

## Professional operating model

Use this sequence, supported by the project architecture research:

`goal -> inspect footage for that goal -> preserve/select useful alternatives -> assemble coherent rough cut -> critique rendered sequence -> correct only owning defects -> final QC/export`

Do not turn techniques into mandatory style recipes. J/L cuts, transitions, speed ramps, punch-ins, stabilization, captions, graphics, effects and generative edits are available techniques and are used only when the story/footage/user requirement justifies them.

## Fixed product invariants

- One public MCP: `goose-video-studio`.
- One Director role; the same Director switches to Critic role during review.
- One canonical writable timeline: SynthCut.
- Original source PTS/timebase is the timing authority.
- One `video-studio-gpu` Colab session per active Reel job, started before source inspection and kept alive until final acceptance/cancel/provider loss.
- Laptop is storage/control only; do not run ffprobe, FFmpeg media processing, product models, SynthCut rendering or final render locally.
- Large originals are not blindly uploaded. Colab reads them from a runtime-loopback HTTP Range endpoint carried by the official Colab SSH reverse forward to the host loopback Source Gateway.
- Never introduce a fixed candidate count, shortlist size, source duration/MB, global model FPS, generation-token cap independent of model context, effect cadence or correction-pass limit.
- CapCut, Blender, Premiere and other secondary editors are not required for production acceptance and never own parallel timeline state.

## User journey

The normal user gives:

1. a folder containing the raw videos for this Reel;
2. a natural-language brief;
3. optional music/reference/style requirements.

Call `create_reel_job` once. The product owns transport/runtime/planning details after that.

## Brief compilation

Compile `EditorialIntent` from explicit user requirements only:

- story objective;
- must-include content;
- excluded/avoid content;
- requested duration only when explicitly supplied;
- requested aspect/resolution/fps only when supplied, otherwise Reel delivery defaults;
- caption language/style needs;
- speech/dialogue importance;
- supplied music and rhythm requirement;
- explicit style/effect constraints;
- explicit voice-conversion or generative-edit requirement.

Do not invent a cut count, effect frequency, target duration or social formula.

## One evolving semantic DAG

Each node contains only:

- `node_id`;
- `capability`;
- `depends_on`;
- typed `request`;
- `rationale`.

Do not create disabled/dormant branches. If evidence later creates a need, refine the current DAG and reuse completed valid evidence.

### Baseline nodes for every multi-source Reel job

1. `source_inspection`
2. `shot_structure`
3. `semantic_index`

These are baseline because every downstream Reel needs authoritative timing/source facts, structural coverage and searchable footage evidence.

### Add conditional capabilities only with a current consumer

- `speech_transcription`: speech content affects selection/dialogue/captions/search.
- `caption_alignment`: selected range will display timed captions.
- `music_structure`: music controls pacing/reveal/beat decisions.
- `candidate_retrieval`: required story/narrative slot needs source moments.
- `take_quality_comparison`: at least two semantically valid alternatives compete for the same role.
- `editorial_candidate_judgment`: valid alternatives require semantic/editorial comparison.
- `temporal_grounding`: exact event onset/end is not already determined by an authoritative source/shot boundary.
- `subject_track_or_isolate`: a selected shot needs tracked 9:16 framing, local masking or subject-specific effect.
- `video_restore_or_upscale`: a selected shot has a measured visual defect that restoration can address.
- `video_retime`: the edit requires a speed change whose temporal smoothness needs interpolation.
- `dialogue_enhance`: selected dialogue has measured noise/interference.
- `music_separate_or_remix`: edit requires stem-level control.
- `voice_convert`: user explicitly requests voice replacement/conversion.
- `generative_video_edit`: required pixel content does not exist and the requested add/remove/expand/edit is explicitly justified.

## Alternatives and selection

Preserve useful alternatives for each story role. Do not select a winner just because it has the highest single score.

Discard a candidate only when:

- it does not satisfy the semantic role;
- it is the same event/range with no meaningful editorial difference;
- evidence proves it technically unusable for the requested role.

Use DOVER only among genuine competing takes. Use Qwen for semantic/editorial comparison. These are complementary signals.

## Backend knowledge is hidden

Do not ask the Director to choose model names. The unified MCP internally maps capabilities to the frozen backends in `PLAN.md`.

Examples:

- Persian speech -> BuzzASR;
- non-Persian/mixed speech -> faster-whisper large-v3-turbo;
- displayed selected captions -> WhisperX alignment;
- competing take quality -> DOVER;
- exact event interval -> TimeLens;
- subject mask/track -> SAM2/YuNet path;
- slow-motion interpolation -> RIFE;
- dialogue cleanup -> DeepFilterNet;
- voice conversion -> Seed-VC.

The Director reasons about the editorial need, not the implementation model.

## Rough-cut assembly

After evidence is sufficient:

1. choose story order and exact original PTS ranges;
2. create/update the SynthCut canonical timeline;
3. default Reel canvas is 1080x1920 unless the user requested another valid output;
4. apply only justified edit capabilities: trim/ripple, tracked reframe, stabilization, grade/white balance, J/L cuts, speed/keyframes, captions/text/graphics, music/ducking;
5. keep originals externally referenced; analysis proxies are never final-render authority;
6. render a low-resolution assembled Reel in the same Colab session.

## Caption rules

- Use already produced speech evidence; do not re-transcribe selected Persian footage in the editor.
- Persian selected caption ranges use BuzzASR text + WhisperX `fa` word alignment.
- Preserve logical-order UTF-8 Persian/Arabic text; never reverse strings manually.
- Caption layout must remain inside platform-safe visual areas and avoid important faces/hands/content.
- Two lines can be a readability preference, never a content-truncation rule.
- Word highlighting or karaoke styling is used only when requested/justified.

## Critic review

Switch the same Director into Critic role over the actual rendered rough cut plus timeline/evidence summary.

Check at minimum:

- hook clarity;
- story/comprehension continuity;
- redundancy;
- selected-take quality relative to retained alternatives;
- reveal/payoff timing;
- pacing and music fit;
- transition motivation;
- framing/subject visibility;
- caption legibility/safe area;
- dialogue/music intelligibility;
- visible artifacts introduced by restoration/generation/editing.

Warnings/preferences do not cause automatic rerender. Blocking defects do.

## Targeted correction

For each blocking finding, add only the owning capability and its affected timeline/render/review dependencies.

Do not rerun source indexing, ASR, DOVER, Qwen comparison or another unrelated completed capability when its inputs remain valid.

Continue while the specific blocker changes/improves. If the same blocker remains after its owning correction with no measurable progress, return explicit `editorial_blocked`; do not loop using an arbitrary pass count.

## Final QC and export

When no editorial blocker remains:

1. validate timeline/source availability and authoritative PTS provenance;
2. validate requested aspect/resolution/fps and duration against the timeline within one output frame;
3. detect unexpected black runs/duplicate ranges;
4. validate captions and safe placement;
5. validate clipping/true peak/loudness/dialogue balance;
6. render final MP4 from original source ranges in Colab;
7. run final deterministic render QC;
8. download final MP4 + project/OTIO + compact evidence/QC report;
9. only then stop the SSH reverse-forward process, Source Gateway and Colab session.

A tool success message is never final acceptance; the rendered MP4 and QC evidence are the acceptance artifact.

## Trend Coach integration

When Trend Coach is implemented, it is reached through the same `goose-video-studio` MCP and this same Skill. Treat trend evidence as contextual evidence for planning, not as a mandatory template or effect recipe. Current trend evidence may influence hook/structure/audio/style decisions but never overrides explicit user intent or professional continuity/quality evidence.
