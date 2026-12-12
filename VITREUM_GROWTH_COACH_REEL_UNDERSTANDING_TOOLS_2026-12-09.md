# Vitreum Growth Coach — R6 Reel / Video Understanding Tools and AI Requirements

Date: 2026-12-10
Branch: `task/p1-07-1-growth-coach`
Shrimp: `63a481a0-0f9c-4e0c-8c49-68a0d5e78aa7`
Status: **research only — no production implementation, no provider purchase, no live Instagram writes, no dev/main mutation**

> **Current authority note — 2026-12-10:** Read this R6 artifact together with `VITREUM_GROWTH_COACH_MECHANISM_AI_BOUNDARY_REFINEMENT_2026-12-10.md` (R8B). R8B makes explicit that transcript/OCR/shot-detection names below are capability dimensions, not separate Phase-1 services; no local AI is allowed; a small Python Browser/Scout service is acceptable; and the exact external AI provider/model remains OPEN under P1-03.3.

---

## 1. Owner decision that constrains this task

The owner explicitly rejected fallback/multi-path architecture for Growth Coach.

For Phase-1 public Instagram acquisition, the selected path is already fixed:

```text
one disposable general-purpose Scout
  -> instagrapi/private-mobile structured acquisition only
```

R6 does not reopen that decision.

This task applies the same simplicity rule to media understanding:

> choose the smallest credible Reel-understanding path, not a chain of overlapping analyzers or fallback services.

Therefore the winning R6 design must avoid, unless absolutely necessary:

- one service for transcription;
- another service for OCR;
- another for cuts;
- another for video semantics;
- another for audio;
- local GPU inference;
- local Whisper as a second production path;
- model/provider fallback chains;
- MCP as an extra production layer when a direct API is enough.

---

## 2. Question

After Scout has acquired a candidate Reel/video and its Instagram metadata, what is the lightest credible way to understand the content well enough for Growth Coach to answer:

- what happens in the Reel?
- what is the hook?
- what is spoken?
- what text appears on screen?
- what is the shot/edit structure?
- how fast is the pacing?
- what scenario/template is being used?
- what visual grammar is repeated?
- what CTA is used?
- how is audio used?
- which parts are reusable as a pattern rather than copied content?
- what evidence/timestamps support those claims?

R6 also answers:

- which current tools/APIs/MCPs/open-source projects can do this;
- how reliable and complete they are;
- whether they require additional AI;
- what model class is needed;
- approximate tokens/media usage;
- estimated per-Reel and <=5-customer cost;
- which single path should Vitreum use.

---

## 3. Executive answer

### Selected Phase-1 media-understanding path

**One native-video multimodal model call through the central AI Runtime.**

Current strongest concrete candidate:

`Gemini 4 Hydrogen`

using:

- direct video input;
- audio + frames in the same request;
- configurable frame sampling;
- structured JSON output;
- no separate transcription API;
- no separate OCR API;
- no separate shot-detection API;
- no local model;
- no local GPU;
- no production MCP layer.

Conceptual path:

```text
instagrapi candidate
  -> acquired Reel media + Instagram metadata
  -> one Gemini 4 Hydrogen video request
  -> ReelUnderstandingV1 JSON
  -> Vitreum evidence store
  -> Trend/Content Intelligence
```

### Why it wins

Gemini's current video API can natively process:

- video frames;
- audio;
- transcript content;
- visible text;
- events;
- timestamps;

and can return JSON constrained by a schema.

For short videos under one minute and under 100 MB, current docs specifically support inline video input, so Vitreum can avoid a separate asset-ingestion/indexing product for ordinary Reels.

### What we deliberately give up for simplicity

Dedicated tools can be stronger at specific details:

- TwelveLabs Pegasus: video-native segmentation and timestamped metadata;
- Azure AI Video Indexer: deterministic OCR/transcript/shot/keyframe pipeline;
- Google Cloud Video Intelligence: explicit shot detection/OCR;
- AWS Rekognition: shot/technical segment detection;
- open-source FFmpeg/OpenCV pipelines: deterministic local cuts.

But adding those beside a native-video VLM creates exactly the multi-component architecture the owner rejected.

For Phase 1, Vitreum accepts:

- approximate rather than frame-perfect shot boundaries;
- model-derived OCR/transcript rather than separate specialist pipelines;
- one model evaluation surface.

If evaluation later proves a required quality floor cannot be met, that should become a new explicit owner architecture decision—not a prebuilt fallback.

---

# PART I — REQUIRED OUTPUT

## 4. Growth Coach does not need a generic video summary

The required output is a typed content fingerprint.

A useful Reel analysis must separate:

1. observed evidence;
2. inferred structure;
3. uncertainty.

It must not simply return prose such as:

> "This is a fast-paced salon transformation video."

That is too lossy for trend clustering.

---

## 5. Proposed `ReelUnderstandingV1`

Research contract proposal only; not a Gate-B freeze.

```text
ReelUnderstandingV1
  source
    platform
    media_id
    media_url_ref
    duration_ms
    observed_at

  language
    spoken_language
    on_screen_text_languages

  spoken_segments[]
    start_ms
    end_ms
    text

  on_screen_text[]
    start_ms
    end_ms
    text
    placement_hint

  shots[]
    start_ms
    end_ms
    description
    framing
    camera_motion
    transition_from_previous
    notable_overlay_or_effect

  hook
    start_ms
    end_ms
    modalities[]
      SPOKEN
      ON_SCREEN_TEXT
      VISUAL
      AUDIO
    observed_elements[]
    inferred_pattern
    confidence
    evidence_timestamps[]

  pacing
    qualitative_speed
    approximate_shot_count
    approximate_average_shot_duration_ms
    acceleration_pattern
    density_notes

  scenario
    label
    beats[]
    setup
    transformation_or_payoff
    proof
    CTA

  visual_grammar
    recurring_composition[]
    recurring_motion[]
    recurring_editing[]
    before_after_structure
    reveal_structure

  audio_role
    speech_present
    music_present
    rhythm_relation_to_edits
    notable_drop_or_transition_timestamps[]

  cta
    text
    type
    timestamp_ms

  uncertainty[]
    field
    reason

  model_provenance
    task_type
    model
    model_version
    prompt_version
    schema_version
    media_processing_mode
    fps
    media_resolution
    input_tokens
    output_tokens
    cost_usd
```

---

## 6. Audio identity is not an AI-video task

Exact Instagram audio identity should come from the already-selected acquisition path when available:

```text
instagrapi media metadata
  -> sound / track / clips metadata
  -> platform audio identity
```

The video-understanding model should describe the **role** of the audio:

- voiceover;
- dialogue;
- music bed;
- beat-synced cuts;
- sound effect;
- drop/reveal cue.

It should not be asked to hallucinate a song ID when platform metadata already exists.

This avoids adding:

- Shazam-like recognition;
- a music-fingerprinting provider;
- another API.

---

# PART II — CURRENT NATIVE VIDEO MODELS

## 7. Candidate 1 — Gemini 4 Hydrogen

### Current capability

Current Google AI Studio documentation states Gemini models can process video and can:

- describe video;
- segment/extract information;
- answer questions about content;
- refer to timestamps.

Current input options include:

- inline data for small, short videos;
- Files API;
- Cloud Storage registration;
- YouTube URLs.

For ordinary short Reels, inline video is the simplest method when the file is under 100 MB and under about one minute.

### Processing modes

Current docs expose:

#### Static

- default;
- samples frames at 1 FPS unless configured;
- processes audio;
- timestamps every second;
- allows custom FPS from greater than 0 through 24;
- allows selecting content layers.

#### Agentic

- model dynamically loads transcript/frames/audio;
- useful for long video;
- can use fewer tokens on long-form content;
- can add overhead on short clips.

### R6 choice

For short Reels:

**Static mode.**

Reason:

- predictable;
- single pass;
- lower semantic complexity;
- no agent-navigation overhead;
- tunable FPS;
- better fit for 15–60 second media.

### Structured output

Current Gemini docs allow JSON Schema structured responses.

That means Vitreum can ask for exactly `ReelUnderstandingV1` rather than parse prose.

### Model class

Native multimodal video-language model.

No separate STT/Vision/OCR model required in the Phase-1 path.

### Why Hydrogen instead of Carbon/Neon

Current standard pricing:

- Hydrogen: $1.50/M input, $7.50/M output;
- Neon: $3/M input, $15/M output;
- Carbon: $4/M input, $20/M output.

The R6 task is structured extraction and moderate video reasoning, not frontier mathematical/scientific reasoning.

Hydrogen is therefore the cost/performance default to benchmark first.

### Reliability unknown

R6 does **not** claim production quality before an eval set.

Specific unknowns:

- Persian spoken transcript accuracy on noisy/music-heavy Reels;
- Persian burned-in text OCR;
- precise sub-second edit boundaries;
- very fast transition recognition;
- fine typography with low media resolution.

These are evaluation questions, not reasons to prebuild alternate services.

---

## 8. Gemini static-video token mechanics

Current Google documentation gives explicit tokenization for static video.

At 1 FPS:

- low media resolution: 66 visual tokens/frame;
- otherwise: 258 visual tokens/frame;
- audio: 32 tokens/second;
- metadata adds additional tokens.

Google summarizes this as approximately:

- 100 tokens/second at low media resolution;
- 300 tokens/second at higher/default detailed processing.

Custom FPS changes frame cost proportionally.

---

## 9. Recommended initial processing profile

R6 recommends one initial profile for evaluation:

```text
model: gemini-4-hydrogen
processing.type: static
fps: 2.0
content_layers: frames + audio
media_resolution: normal/default detailed tier
response_format: ReelUnderstandingV1 JSON Schema
```

Why 2 FPS:

- default 1 FPS can miss fast actions/quick edits;
- 2 FPS halves temporal gap;
- cost remains low;
- it avoids jumping immediately to a high-FPS expensive profile.

This is a tunable parameter inside one method, not a fallback architecture.

If the evaluation proves 2 FPS insufficient, adjust the same method's FPS.

---

## 10. Approximate Gemini cost model

### Assumptions

For a conservative detailed profile:

- 2 FPS;
- 258 tokens/frame;
- audio 32 tokens/sec;
- approximately 10% overhead buffer for metadata;
- prompt + JSON Schema: 1,500 input tokens;
- output:
  - 1,200 tokens for 15-second Reel;
  - 1,500 tokens for 30-second Reel;
  - 2,000 tokens for 60-second Reel;
- Hydrogen Standard:
  - $1.50 / 1M input tokens;
  - $7.50 / 1M output tokens.

### Media input estimate

Base per second:

```text
2 * 258 = 516 visual tokens/sec
+ 32 audio tokens/sec
= 548 tokens/sec
```

With 10% planning buffer:

`~603 tokens/sec`

This is a Vitreum planning estimate, not a Google invoice formula.

---

## 11. Approximate cost — 15-second Reel

Input:

```text
603 * 15 = 9,045 media tokens
+ 1,500 prompt/schema
= 10,545 input tokens
```

Input cost:

`10,545 / 1,000,000 * $1.50 ≈ $0.0158`

Output cost:

`1,200 / 1,000,000 * $7.50 = $0.0090`

Total planning estimate:

**~$0.025 per 15-second Reel**

---

## 12. Approximate cost — 30-second Reel

Input:

```text
603 * 30 = 18,090
+ 1,500
= 19,590 tokens
```

Input cost:

`~$0.0294`

Output:

`1,500 tokens ≈ $0.0113`

Total:

**~$0.041 per 30-second Reel**

---

## 13. Approximate cost — 60-second Reel

Input:

```text
603 * 60 = 36,180
+ 1,500
= 37,680 tokens
```

Input cost:

`~$0.0565`

Output:

`2,000 tokens ≈ $0.015`

Total:

**~$0.072 per 60-second Reel**

---

## 14. Lower-cost 1 FPS / low-resolution reference

Current Google docs estimate about 100 tokens/second for static low-resolution video at default 1 FPS.

A 30-second Reel would therefore contribute roughly:

`3,000 media tokens`

before prompt/schema/output.

That could reduce total analysis to roughly **$0.015–$0.020/Reel** under similar output assumptions.

R6 does not choose this as default because Growth Coach cares about:

- on-screen text;
- fast edits;
- shot order;
- visual hooks.

---

## 15. Monthly cost — <=5 customers

Assume:

- average shortlisted Reel = 30 sec;
- ~$0.041/Reel planning cost;
- only shortlisted candidates receive media understanding.

### 5 Reels/day/customer

Per customer:

```text
5 * 30 days * $0.041
≈ $6.15/month
```

Five customers:

**~$30.75/month**

### 10 Reels/day/customer

Per customer:

**~$12.30/month**

Five customers:

**~$61.50/month**

### 20 Reels/day/customer

Per customer:

**~$24.60/month**

Five customers:

**~$123/month**

### R6 interpretation

At startup scale, model cost is not the reason to build a local vision pipeline.

The bigger cost risk would be analyzing too many low-value candidates.

The efficient design is:

```text
metadata/outlier/recurrence shortlist
  -> only then one native-video AI call
```

---

# PART III — SPECIALIZED VIDEO UNDERSTANDING

## 16. Candidate 2 — TwelveLabs Pegasus 1.6

### Strengths

Pegasus 1.6 is purpose-built for video.

Current docs expose:

- native video analysis;
- audio + visual + spoken words + on-screen text;
- structured responses;
- timestamped segmentation;
- in-segment events;
- image/video analysis;
- direct URL/base64/asset inputs;
- synchronous analysis under one hour;
- asynchronous analysis;
- 261,120-token context window.

### Structured segmentation

It can define segment schemas such as:

- scene;
- action;
- editorial metadata;

and return timestamped custom fields.

This is stronger than a generic VLM for exact "give me typed segments" workflows.

### Price

Current list/overage pricing:

- input video: $1.75/hour;
- output text: $7.50/M tokens.

For 30 seconds:

`$1.75 / 120 ≈ $0.0146 input video`

plus output text.

With 1,500 output tokens:

`~$0.0113`

Approximate:

**~$0.026 per 30-second Reel**

before storage/plan considerations.

### Major Vitreum problem: Persian

Pegasus 1.6 currently documents:

- full support: English;
- partial support: Arabic, Chinese, French, German, Italian, Japanese, Korean, Portuguese, Russian, Spanish, Thai, Vietnamese.

Persian/Farsi is **not listed**.

For Vitreum, this is a major product-fit gap.

### Complexity problem

TwelveLabs adds:

- another specialized vendor;
- assets/indexing concepts;
- another API key/account;
- another billing/control plane;
- potentially knowledge stores/Jockey if MCP/agent path is used.

Under the owner's single-stack rule, its strengths do not outweigh the additional dependency for Phase 1.

### R6 verdict

**Rank #2 technically. Do not select for Phase 1.**

---

## 17. TwelveLabs Jockey MCP

Current TwelveLabs has an official Jockey MCP for:

- knowledge stores;
- cross-video search;
- questions;
- cited clips;
- timelines/galleries/highlights.

This is useful for analyst workflows.

It is not needed for Vitreum production media understanding because:

- R6 needs one-video structured extraction;
- MCP adds another protocol layer;
- direct API is simpler;
- Coach has its own orchestration.

### Verdict

Do not put MCP between Vitreum and video understanding in Phase 1.

---

# PART IV — VIDEO INDEXING SUITES

## 18. Candidate 3 — Azure AI Video Indexer

### Strengths

Current Microsoft documentation says cloud Video Indexer runs 30+ AI models.

It can output JSON with timestamped insights including:

- transcription;
- translation;
- OCR;
- faces/people;
- topics;
- emotions;
- keywords;
- named entities;
- labels;
- objects;
- scenes;
- shots;
- keyframes;
- black frames;
- moderation;
- speakers.

Shots include:

- start time;
- end time;
- keyframes.

### Good fit for

- media archive indexing;
- deterministic-ish structural metadata;
- broadcast/media asset management;
- searchable transcript/OCR.

### Weakness for Growth Coach

It does not directly solve the product-semantic questions:

- "what is the hook?"
- "what scenario/template is this?"
- "what is the visual grammar?"
- "why is the reveal structured this way?"
- "what content pattern should the customer adapt?"

A generative VLM/LLM still has to interpret its output.

That produces:

```text
Video Indexer
  -> large metadata JSON
  -> another AI reasoning call
```

Exactly the two-stage stack the owner does not want.

### Pricing transparency

Azure currently exposes a free trial allowance, but the public pricing surface available in this R6 pass did not expose a reliable universal paid per-minute number.

R6 therefore does not invent one.

### Verdict

**Rank #3 for raw video indexing; reject as Phase-1 Coach stack because it still needs a second semantic model.**

---

## 19. Candidate 4 — Google Cloud Video Intelligence

### Capabilities

Current Google Cloud Video Intelligence supports distinct APIs for:

- shot change detection;
- label detection;
- speech transcription;
- object tracking;
- text detection/OCR;
- faces;
- people;
- logos;
- explicit content.

Text detection returns:

- visible text;
- frame location;
- timestamps.

Shot change detection returns abrupt shot boundaries.

### Current stored-video pricing

After current free allowance, current base pricing includes approximately:

- shot detection: $0.05/min;
- speech transcription: $0.048/min;
- label detection: $0.10/min;
- object tracking: $0.15/min;
- text detection: $0.15/min.

Each feature is separately metered.

### Why this becomes expensive in architecture, not dollars

For Growth Coach, we would need multiple features plus a generative model.

Example:

```text
shot detection
+ OCR
+ transcript
+ maybe labels
+ semantic VLM/LLM
```

For one 30-second Reel, Google rounds partial minutes for Video Intelligence pricing, so small Reels can be inefficient relative to one token-priced native VLM call.

### Verdict

**Excellent specialist, poor simplicity fit. Rank #4.**

---

## 20. Candidate 5 — AWS Rekognition Video

### Strength

Rekognition supports stored-video segment detection.

Current AWS examples price:

- shot detection around $0.05/min;
- technical cues around another $0.05/min;
- label/celebrity-style features around $0.10/min depending operation.

### Structural advantage

Shot detection is purpose-built and frame-oriented.

### Growth Coach problem

A complete Coach analysis would require other AWS services/components:

- Rekognition for video vision;
- Transcribe for speech;
- possibly OCR/text;
- an LLM/VLM for hook/scenario/visual grammar.

That is a multi-service pipeline.

### Verdict

**Rank #5. Not selected.**

---

# PART V — OPEN-SOURCE / SELF-HOSTED PROJECTS

## 21. Candidate 6 — `Hemanth-hexo/instagram-reel-mcp`

### What it actually does

Current repository describes:

- Python MCP server;
- Streamable HTTP;
- FFmpeg;
- shot and transition detection;
- Whisper;
- key frames;
- timestamped transcript;
- measured shots;
- cut times;
- transition types:
  - hard cut;
  - dissolve;
  - fade;
  - flash;
  - whip/wipe;
- in-shot titles/overlays/effects;
- pacing;
- motion;
- camera pan/tilt.

### Strength

This is the strongest open-source reference R6 found for **deterministic edit-structure extraction**.

It demonstrates that:

- cut/pacing signals can be measured locally;
- not every video property needs a VLM.

### Why not use it as Phase-1 production stack

It adds:

- FFmpeg;
- local CV processing;
- Whisper runtime/model;
- MCP server;
- download behavior;
- another deployable service/process.

It also still needs an AI model to infer:

- hook semantics;
- scenario;
- content grammar;
- adaptation logic.

### Important architecture lesson

The **output concepts** are useful:

- cuts;
- transitions;
- pacing;
- camera motion;
- overlays.

The implementation stack is not selected because of the owner's simplicity constraint.

### Verdict

**Best open-source reference for edit metrics; rank #6 overall; not selected.**

---

## 22. Candidate 7 — `social-media-skills/instagram-reel-to-script`

### Current behavior

The project turns saved short-form videos into:

- word-timed transcript;
- on-screen text per shot;
- shot/contact sheet;
- beat sheet:
  - hook;
  - setup;
  - payoff;
  - proof;
  - twist;
  - CTA.

It bundles a `video-eyes.py` workflow using:

- FFmpeg;
- optional local Whisper;
- an agent for higher-level interpretation.

### Strength

Its schema/content concepts are close to Growth Coach.

### Weakness

It is a skill/workflow, not a clean production inference service.

It requires local media processing and agent runtime.

### R6 use

Use it as a **taxonomy/evaluation reference**, not infrastructure.

### Verdict

**Good output-design reference; not production dependency.**

---

## 23. Candidate 8 — `juspay/dopamine`

### Why it matters

Current project uses:

- Instagram collection;
- `instagrapi`;
- video download;
- `ffprobe`;
- Gemini;
- structured knowledge extraction.

This independently validates the basic direction:

`Instagram structured acquisition -> video -> Gemini`

### Why not copy it

Its broader product has a large multi-step knowledge-management pipeline.

Vitreum does not need:

- its dashboard;
- saved-video organization;
- link resolution;
- research verification pipeline;
- separate knowledge-product structure.

### R6 lesson

Direct Gemini video understanding is not an exotic architecture; current open-source systems already use it successfully as their semantic layer.

---

## 24. Candidate 9 — Gemini video MCP projects

Current open-source MCP projects include:

- Gemini video MCP servers for YouTube/local video;
- Instagram/YouTube video analyzers powered by Gemini.

They prove:

- Gemini API is easy to wrap;
- video can be exposed to agent clients.

They do **not** justify adding MCP to Vitreum's production call path.

Direct central AI Runtime invocation is simpler.

---

## 25. Candidate 10 — PySceneDetect

### Current status

Current open-source PySceneDetect is an actively maintained Python/OpenCV scene-cut detector.

Current release observed in R6 research:

- v0.7.4;
- 2026-12-05.

### Strength

- local CPU;
- deterministic cut/scene extraction;
- no API bill;
- good for scene boundaries.

### Weakness

It cannot provide:

- transcript;
- OCR semantics;
- hook;
- scenario;
- visual grammar;
- CTA;
- narrative beats.

It would have to be paired with AI.

### Verdict

Do not add it to Phase 1.

---

# PART VI — GENERAL AI PROVIDERS WITHOUT NATIVE VIDEO

## 26. OpenAI current flagship models

Current OpenAI model documentation for GPT-6/GPT-6.2 shows:

- text input/output;
- image input;
- structured output;
- audio not supported on flagship reasoning model input;
- video not supported.

OpenAI also has dedicated transcription APIs.

### To analyze a Reel with OpenAI today

Vitreum would have to build:

```text
video
  -> frame extraction
  -> audio extraction
  -> transcription model
  -> multiple image inputs
  -> GPT visual reasoning
  -> merge
```

That is not one method.

### Cost

Transcription alone is inexpensive, but system complexity dominates.

### Verdict

**Strong reasoning models, poor direct-video simplicity fit for R6.**

Not selected.

---

## 27. Anthropic Claude current API

Current Claude Platform docs describe:

- text;
- image input;
- vision;
- multilingual text;
- no native video input path documented.

Animated GIF processing uses the first frame only.

### To understand a Reel

Would require:

- frame extraction;
- separate audio transcription;
- image sequence reasoning;
- merge.

### Verdict

Not selected for the one-path Phase-1 video-understanding method.

---

# PART VII — CAPABILITY MATRIX

## 28. Matrix

Legend:

- **Native** — one service directly handles the modality/task.
- **Good** — strong direct capability.
- **Derived** — generative inference rather than deterministic specialist output.
- **Extra** — another model/service/component is needed.
- **No** — not the intended capability.

| Candidate | Transcript | OCR/on-screen text | Shots/cuts | Hook | Pacing | Scenario | Visual grammar | Audio role | Structured output | One-service fit |
|---|---|---|---|---|---|---|---|---|---|---|
| Gemini 4 Hydrogen | Native/derived | Native/derived | Derived with timestamps | Native inference | Native inference | Native inference | Native inference | Native | JSON Schema | **Excellent** |
| TwelveLabs Pegasus 1.6 | Native | Native | Native segmentation | Inference | Inference | Inference | Inference | Native | JSON/schema | **Excellent**, Persian gap |
| Azure Video Indexer | Native | Native | Native | Extra | Extra | Extra | Extra | Partial | JSON | Poor for Coach alone |
| Google Video Intelligence | Native feature | Native | Native | Extra | Extra | Extra | Extra | Extra | API JSON | Poor alone |
| AWS Rekognition Video | Extra Transcribe | feature-dependent | Native | Extra | Derived from shots | Extra | Extra | Extra | API JSON | Poor alone |
| instagram-reel-mcp | Local Whisper | overlay detection | Strong local | Extra agent | Strong local | Extra agent | Extra agent | Partial | MCP result | Multi-component |
| reel-to-script skill | local Whisper/agent | frame/agent | local | agent | derived | agent | agent | partial | files/text | Multi-component |
| PySceneDetect | No | No | Strong | No | Derived | No | No | No | structured cuts | Component only |
| OpenAI GPT current | Separate STT | images | frame preprocessing | Good after preprocessing | Good after preprocessing | Good | Good | separate | JSON Schema | Multi-component |
| Claude current | Separate STT | images | frame preprocessing | Good after preprocessing | Good after preprocessing | Good | Good | separate | structured text/JSON patterns | Multi-component |

---

# PART VIII — RELIABILITY AND OUTPUT QUALITY

## 29. What "reliable" means for Growth Coach

Reliability is not only uptime.

It means:

- same schema every run;
- no invented timestamps;
- explicit unknowns;
- stable language handling;
- reproducible analysis at similar prompt/model version;
- traceable model version;
- cost bounded;
- enough temporal sampling;
- no silent fallback.

---

## 30. Gemini reliability strengths

- one API;
- one model;
- one schema;
- one prompt;
- native media;
- direct JSON Schema;
- explicit token accounting;
- configurable FPS;
- configurable media resolution;
- current 1M context family;
- short Reel inline input.

---

## 31. Gemini reliability weaknesses

### Generative timestamps are not frame-perfect

A VLM is not the same as an exact shot-boundary detector.

Therefore fields should be named/treated as:

- approximate shot boundaries;
- approximate overlay windows;
- evidence timestamps.

Do not claim frame-accurate editing reconstruction.

### Frame sampling can miss very fast events

Current Google docs explicitly warn default 1 FPS may miss rapid motion/quick scene changes.

This is why R6 starts at 2 FPS.

### OCR is generative/vision-based

Tiny text can be harder.

Media resolution matters.

### Model updates

Managed models can change behavior.

Vitreum must persist:

- exact model ID;
- prompt version;
- schema version;
- evaluation version.

---

# PART IX — PERSIAN REQUIREMENTS

## 32. Persian is not optional for Vitreum

R6 treats Persian as a first-class eval dimension.

Do not select a provider solely from English demos.

---

## 33. TwelveLabs language risk

Pegasus 1.6's official supported-language list does not include Persian/Farsi.

That is an explicit negative fit signal.

---

## 34. Gemini Persian evidence

Google's current ecosystem has explicit Farsi `fa-IR` support in its current speech/transcription language surfaces, and Gemini is broadly multilingual.

However, R6 has **not live-benchmarked Persian Reel video understanding** on Hydrogen.

Therefore:

`PERSIAN_VIDEO_QUALITY = MUST_EVAL`

not "proven perfect."

---

## 35. Required Persian test set

Future evaluation should include at least:

- Persian salon voiceover;
- music under Persian speech;
- colloquial Persian;
- Persian burned-in captions;
- mixed Persian/English beauty terms;
- fast before/after Reel;
- no-speech text-only Reel;
- Persian CTA;
- noisy salon environment;
- rapid cuts.

---

# PART X — THE SINGLE REQUEST

## 36. One-call analysis principle

For every shortlisted Reel:

1. acquisition has already produced the video/media;
2. pass the video directly to Hydrogen;
3. ask for `ReelUnderstandingV1`;
4. validate JSON;
5. store result and provenance.

No separate preprocessor is required in the production architecture.

---

## 37. Suggested system instruction intent

The model should be told:

- observe before inferring;
- use timestamps;
- do not invent unseen text;
- return unknown when uncertain;
- separate observed hook elements from inferred hook pattern;
- do not infer exact song identity;
- preserve spoken/on-screen text language;
- classify scenario in reusable structural terms;
- avoid copying exact creative wording as a recommendation;
- output schema only.

---

## 38. Output validation

Validate:

- JSON Schema;
- timestamps within media duration;
- shot segments ordered;
- no negative duration;
- language fields present;
- enum validity;
- no empty "high confidence" claims without evidence timestamps.

This is normal schema validation, not another AI/fallback.

---

## 39. Deterministic post-processing allowed

The owner rejected alternative acquisition/analyzer paths, not ordinary deterministic computation.

After one model response Vitreum may safely compute:

- shot count;
- average shot duration;
- cut density;
- hook duration;
- number of text overlays;
- beat counts.

This does not add another inference stack.

---

# PART XI — AI TASK TYPE

## 40. Central AI Runtime task

Recommended task taxonomy:

`MEDIA_UNDERSTANDING`

or more specifically:

`SHORT_FORM_VIDEO_UNDERSTANDING`

Input:

```text
video bytes/ref
instagram metadata
schema version
processing profile
customer language context
```

Output:

`ReelUnderstandingV1`

---

## 41. No model credentials in Coach

Coach should not know:

- Gemini API key;
- Google project;
- provider billing;
- provider SDK object.

Central AI Runtime owns:

- credential;
- call;
- cost;
- tracing;
- model version;
- response validation.

This keeps Coach domain logic stable without adding fallback routing.

---

## 42. Provider-neutral runtime does not imply fallback

Important owner-decision interpretation:

A clean internal interface is allowed.

What is rejected is:

- automatic multi-provider fallback;
- runtime route switching to another provider;
- parallel duplicate model calls.

The interface can still isolate vendor code.

Phase-1 runtime configuration should resolve to one selected media-understanding implementation.

---

# PART XII — MODEL EFFORT

## 43. Reasoning level

This task is mostly:

- extraction;
- classification;
- temporal interpretation;
- moderate structural inference.

It does not need maximum reasoning on every video.

Recommended benchmark starting point:

- Hydrogen default/low-to-medium thinking appropriate to the API;
- structured schema;
- strong prompt examples.

Do not pay Carbon-level reasoning costs before eval evidence.

---

## 44. When deeper reasoning is actually useful

Hard examples:

- non-linear meme scenario;
- subtle before/after reveal;
- ironic spoken text;
- multiple visual layers;
- deliberately misleading hook;
- dense educational Reel.

The desired solution is still to tune the **same model/profile first**, not add another fallback model.

---

# PART XIII — LATENCY

## 45. Gemini

Current docs support synchronous interaction and recommend background/streaming for long-running video tasks.

For short Reels, R6 expects the direct short-video path to be operationally simpler than asset-indexing systems.

However:

**R6 found no current official p50/p95 latency SLA for a 30-second Hydrogen video request.**

Do not invent seconds.

Benchmark it.

---

## 46. TwelveLabs

Current docs allow synchronous analysis for videos under one hour and async tasks for longer/segmented workflows.

Again, exact p95 for 30-second short-form workloads is not guaranteed in the public docs inspected.

---

## 47. Azure / GCP / AWS

These indexing/annotation APIs often operate as media-processing jobs rather than a single chat-style inference.

That is acceptable for archive processing but increases lifecycle machinery for Growth Coach.

---

# PART XIV — WHY NOT USE SPECIALIST CUT DETECTION TOO?

## 48. The strongest argument for adding it

Dedicated cut detection can provide:

- more exact shot boundaries;
- reliable cut count;
- transition measurements.

This is real value.

---

## 49. Why R6 still rejects it

The owner's requirement is architectural simplicity.

The Coach does not need frame-perfect NLE/editor metadata to recommend:

- hook;
- scenario;
- pacing;
- reveal structure;
- adaptation.

An approximate shot sequence from a native video VLM is likely sufficient for Phase-1 coaching if evaluation confirms it.

If it does not, that is evidence for a future explicit change.

---

# PART XV — WHY NOT LOCAL WHISPER?

## 50. It solves only one slice

Whisper/local STT gives transcript.

It does not give:

- visual hook;
- text overlays without OCR;
- shots;
- scenario;
- visual grammar;
- CTA structure.

Then more components are needed.

---

## 51. It adds infrastructure

Even "free" local STT means:

- model weights;
- CPU/GPU time;
- dependency versions;
- FFmpeg;
- job resource management.

The user explicitly wants low infrastructure and no local-model stack.

Reject for Phase 1.

---

# PART XVI — WHY NOT A FULL VIDEO INDEXER?

## 52. Indexers optimize for libraries

Azure/TwelveLabs indexing strengths matter when you have:

- large archives;
- search across many hours;
- asset management;
- video retrieval;
- persistent embeddings.

Growth Coach has a different job:

- shortlist fresh candidates;
- understand short videos;
- cluster patterns;
- prescribe action.

A one-call VLM is a better fit.

---

# PART XVII — RANKING

## 53. Ranking dimensions

Each candidate ranked on:

1. single-service completeness;
2. short-Reel fit;
3. structured output;
4. temporal understanding;
5. Persian fit/evidence;
6. maintenance;
7. infra burden;
8. cost;
9. Growth Coach semantic quality;
10. owner simplicity constraint.

---

## 54. Final ranking

### #1 — Gemini 4 Hydrogen direct native-video analysis

Why:

- one request;
- video+audio native;
- custom FPS;
- timestamps;
- structured JSON;
- low cost;
- no local inference;
- no separate transcript/OCR service;
- direct fit for central AI Runtime.

### #2 — TwelveLabs Pegasus 1.6

Why high:

- video-native;
- timestamped segmentation;
- structured metadata;
- competitive cost.

Why not selected:

- Persian not listed as supported;
- dedicated video vendor/assets;
- more service complexity than necessary.

### #3 — Azure AI Video Indexer

Why:

- extremely complete mechanical metadata;
- transcript/OCR/scenes/shots/keyframes.

Why not selected:

- needs second AI for Coach semantics.

### #4 — Google Cloud Video Intelligence

Why:

- strong shot/OCR/transcription APIs.

Why not selected:

- feature-by-feature services;
- second semantic model required.

### #5 — AWS Rekognition Video stack

Why:

- strong structural video services.

Why not selected:

- multi-service composition required.

### #6 — instagram-reel-mcp open-source

Why:

- impressive edit measurements;
- strongest reusable edit taxonomy.

Why not selected:

- local FFmpeg/CV/Whisper/MCP;
- semantic AI still needed.

### #7 — instagram-reel-to-script skill

Why:

- useful content taxonomy.

Why not selected:

- local skill pipeline, not lean production inference.

### #8 — OpenAI current models for this exact task

Why:

- excellent vision/reasoning and structured output;
- dedicated STT exists.

Why rank lower:

- current flagship reasoning models do not natively accept video/audio;
- requires frame + audio decomposition.

### #9 — Claude current models for this exact task

Why:

- strong image reasoning;
- multilingual;
- large image inputs.

Why lower:

- current API is image vision, not native video;
- requires preprocessing/transcription.

### #10 — PySceneDetect

Why:

- excellent component for scenes.

Why last for full task:

- not a Reel-understanding system.

---

# PART XVIII — OUTPUT QUALITY TEST PLAN

## 55. Golden cases

Use the existing Growth Coach golden-case philosophy and add media-specific cases.

Minimum test categories:

### Transformation Reel

- before;
- process;
- reveal;
- CTA.

Expected:

- hook mode;
- reveal timestamp;
- scenario;
- shot density.

### Talking-head educational Reel

Expected:

- spoken transcript;
- on-screen title;
- myth/problem hook;
- proof;
- CTA.

### Text-only/no-speech Reel

Expected:

- on-screen text;
- shot timing;
- no fabricated transcript.

### Fast-cut fashion/beauty Reel

Expected:

- shot sequence;
- transition notes;
- pace.

### Meme/scenario Reel

Expected:

- scenario beats;
- role changes;
- punchline/payoff.

### Persian salon Reel

Expected:

- Farsi transcript;
- Persian overlays;
- beauty terminology.

---

## 56. Evaluation dimensions

Score each field separately:

```text
spoken_transcript_accuracy
on_screen_text_accuracy
timestamp_accuracy
shot_boundary_usefulness
hook_observation_accuracy
hook_pattern_quality
scenario_accuracy
pacing_usefulness
visual_grammar_quality
cta_accuracy
unknown_abstention_quality
json_schema_validity
latency
input_tokens
output_tokens
cost
```

---

## 57. Acceptance philosophy

Do not require one global "AI accuracy" percentage.

A model may be:

- excellent at transcript;
- good at scenario;
- approximate at cut time.

Product decisions should reflect field-specific quality.

---

# PART XIX — MINIMUM QUALITY BARS

## 58. Schema

Target:

- 100% parseable after bounded retry?

But owner rejects fallback. A schema validation retry to the **same model/request method** can be treated as request repair, not alternate architecture.

Still, preferred goal:

- first-response schema compliance near 100%.

---

## 59. Transcript

For Persian:

- evaluate word-error-like accuracy manually/with labeled set;
- preserve unknown speech rather than inventing.

No fixed threshold frozen in R6.

---

## 60. On-screen text

Need enough accuracy to recover:

- hook text;
- CTA;
- labels;
- price/offer text where relevant.

Fine typography can be marked uncertain.

---

## 61. Shot/pacing

Need product-useful structure, not frame-perfect editing metadata.

Success means the model correctly identifies:

- slow vs fast;
- major shot changes;
- reveal transition;
- editing rhythm.

---

# PART XX — STRUCTURED OUTPUT SCHEMA DETAILS

## 62. Observed vs inferred

Every semantic field should be traceable.

Example:

```json
{
  "hook": {
    "observed_elements": [
      {
        "modality": "ON_SCREEN_TEXT",
        "text": "فکر می‌کنی این رنگ بهت نمیاد؟",
        "start_ms": 0,
        "end_ms": 1800
      }
    ],
    "inferred_pattern": "objection_challenge",
    "confidence": "HIGH",
    "evidence_timestamps": [0, 1800]
  }
}
```

Observed text and inferred category are different.

---

## 63. Unknown state

Example:

```json
{
  "audio_role": {
    "music_present": true,
    "speech_present": true,
    "rhythm_relation_to_edits": "UNCERTAIN"
  }
}
```

Do not force labels.

---

## 64. Exact track metadata

Example from Instagram acquisition:

```json
{
  "platform_audio": {
    "source": "INSTAGRAM_METADATA",
    "audio_id": "...",
    "title": "...",
    "artist": "..."
  }
}
```

Keep this outside the generative model's responsibility.

---

# PART XXI — COST CONTROL

## 65. Never analyze every collected Reel

Acquisition can collect many candidates cheaply.

AI analysis should occur after:

- recency;
- metadata validity;
- creator-relative performance;
- duplicate removal;
- recurrence prefilter.

---

## 66. Cache by media identity + analysis version

Suggested key:

```text
platform_media_id
+ media_content_hash if available
+ model_id
+ prompt_version
+ schema_version
+ processing_profile
```

If unchanged, do not pay again.

---

## 67. Reanalysis triggers

Only reanalyze when:

- media changed;
- schema changed materially;
- prompt/model change is part of controlled eval;
- previous analysis failed.

Not every daily Coach cycle.

---

# PART XXII — MONTHLY STARTUP BUDGET

## 68. Example lean profile

Five customers.

Five new AI-analyzed Reels/day/customer.

Average 30 seconds.

At ~$0.041 planning cost:

**~$31/month**

---

## 69. Example normal profile

Ten analyzed/day/customer.

**~$62/month**

---

## 70. Example heavy profile

Twenty analyzed/day/customer.

**~$123/month**

This is still far below the operational cost of a local GPU/video-model system for a five-customer startup.

---

## 71. Output-token discipline

Avoid verbose natural-language output.

Structured extraction should keep output compact.

Do not ask the model for:

- long essays;
- generic social-media advice;
- repeated summary text.

Generate Coach advice later from structured evidence.

---

# PART XXIII — DATA RETENTION

## 72. Short-lived analysis media

For ordinary Reel analysis:

- use inline input when size permits;
- avoid building a permanent third-party video library unless needed;
- persist Vitreum evidence/output, not unnecessary duplicate media indefinitely.

Final retention rules belong to product/privacy architecture, not R6.

---

# PART XXIV — WHY MCP IS NOT THE PRODUCTION INTERFACE

## 73. MCP is valuable for research

R6 found current MCP examples:

- TwelveLabs Jockey MCP;
- Instagram Reel MCP;
- Gemini video MCP servers.

Useful for:

- analyst exploration;
- interactive demos;
- manual research.

---

## 74. MCP is unnecessary in core inference

Vitreum already has:

- backend jobs;
- central AI Runtime;
- typed contracts.

Adding MCP between backend and model would add:

- protocol;
- tool discovery;
- server process/remote endpoint;
- extra failure surface.

Use direct provider SDK/API inside central AI Runtime.

---

# PART XXV — COMPARISON TO VIRLO DATA INTELLIGENCE

## 75. Virlo

R2 found Virlo can provide precomputed semantic fields for videos.

That remains useful research evidence.

But owner has now explicitly excluded managed trend-data providers from the Phase-1 Coach acquisition path.

For media understanding, adding Virlo merely to avoid one direct VLM call would:

- reintroduce vendor coupling;
- mix trend provider semantics into Coach evidence;
- create another billing/service dependency.

Not selected.

---

# PART XXVI — WHAT WE SHOULD COPY FROM OTHER TOOLS

## 76. From TwelveLabs

Copy concepts, not service dependency:

- timestamped custom fields;
- segment-oriented schema;
- explicit event windows;
- structured response.

---

## 77. From Azure Video Indexer

Copy taxonomy ideas:

- scenes;
- shots;
- keyframes;
- OCR instances;
- transcript instances.

Do not copy its large multi-model architecture.

---

## 78. From Instagram Reel MCP

Copy taxonomy ideas:

- hard cut;
- dissolve;
- fade;
- flash;
- whip/wipe;
- title/overlay changes;
- pacing;
- motion;
- camera movement.

Ask native VLM to classify these where visible.

---

## 79. From reel-to-script skill

Copy content beat taxonomy:

- hook;
- setup;
- payoff;
- proof;
- twist;
- CTA.

---

# PART XXVII — WHAT NOT TO BUILD

## 80. Reject Phase-1 local media stack

Do not add:

- local Whisper;
- Tesseract;
- OpenCV shot service;
- PySceneDetect production service;
- local VLM;
- GPU worker.

---

## 81. Reject cloud multi-service stack

Do not compose:

```text
Video Intelligence
+ Speech-to-Text
+ OCR
+ LLM
```

or AWS/Azure equivalents.

---

## 82. Reject multi-model routing

Do not create:

```text
Hydrogen
  -> if uncertain Neon
  -> if fail Carbon
  -> if fail TwelveLabs
```

Owner explicitly rejected fallback complexity.

---

# PART XXVIII — FAILURE POLICY

## 83. Model/API failure

If the one selected media-understanding call fails:

- mark analysis job failed/retryable according to normal job policy;
- retry same method only under bounded retry rules;
- do not switch provider.

---

## 84. Schema failure

If response violates schema:

- bounded same-model repair/retry is acceptable;
- if still invalid, fail the analysis;
- preserve raw response for diagnostics where permitted.

---

## 85. Ambiguous media

If the video is too blurry/noisy:

- return unknown fields;
- do not call a second analyzer.

---

# PART XXIX — MODEL CHANGE POLICY

## 86. Version upgrades are not fallbacks

If Google replaces/updates Hydrogen later, a deliberate tested model migration can occur.

That is:

- version management;
- controlled upgrade.

It is not:

- request-level fallback.

---

## 87. Required migration gate

Before changing the selected model:

- run golden media evals;
- compare schema validity;
- compare Persian;
- compare timestamps;
- compare cost/latency;
- approve migration.

---

# PART XXX — FINAL R6 DECISION

## 88. Selected method

**Native video understanding in one multimodal model request.**

---

## 89. Selected current candidate

**Gemini 4 Hydrogen.**

---

## 90. Initial profile

```text
short Reel
-> inline video when <100 MB and <1 minute
-> static processing
-> 2 FPS
-> audio + frames
-> normal/default detailed resolution
-> ReelUnderstandingV1 JSON Schema
```

---

## 91. What is NOT in the stack

- TwelveLabs;
- Azure Video Indexer;
- Google Cloud Video Intelligence;
- AWS Rekognition;
- Whisper;
- PySceneDetect;
- Tesseract;
- MCP;
- alternate VLM;
- provider fallback.

---

## 92. Exact responsibility split

### instagrapi

Owns:

- Instagram acquisition;
- media metadata;
- platform audio identity where available.

### central AI Runtime / Hydrogen

Owns:

- transcript extraction from candidate media;
- on-screen text understanding;
- approximate shot/edit structure;
- hook;
- pacing;
- scenario;
- visual grammar;
- audio role;
- CTA;
- uncertainties.

### Vitreum deterministic code

Owns:

- schema validation;
- derived counts/durations;
- persistence;
- provenance;
- clustering;
- trend lifecycle;
- cost accounting.

---

## 93. Does R6 require a second AI model?

**No.**

The smallest credible Phase-1 stack is one native-video VLM.

---

## 94. Does R6 require an MCP?

**No.**

Direct API through central AI Runtime is simpler.

---

## 95. Does R6 require local AI?

**No.**

Explicitly rejected.

---

## 96. Cost conclusion

For a typical 30-second shortlisted Reel at the proposed 2 FPS detailed profile:

**planning estimate ~ $0.04/Reel**

At 10 analyzed Reels/day/customer and five customers:

**planning estimate ~ $60–$65/month**

before any future provider price changes and excluding unrelated acquisition/hosting costs.

This is affordable enough that architectural simplicity should dominate over micro-optimizing model spend.

---

## 97. Quality conclusion

The only material reason to add a specialized video service later would be if controlled evaluation proves that the one native-video model cannot meet a product-critical accuracy floor.

Per owner decision, that would require a new explicit architecture choice.

Do not prebuild it.

---

# PART XXXI — R6 ACCEPTANCE CHECKLIST

## 98. Transcript

Selected stack:

- native video/audio VLM;
- no separate STT.

Status:

**covered, must Persian-evaluate.**

---

## 99. OCR/on-screen text

Selected stack:

- native video vision.

Status:

**covered, must evaluate fine Persian text.**

---

## 100. Shots/cuts

Selected stack:

- model temporal analysis at 2 FPS.

Status:

**covered approximately, not frame-accurate.**

---

## 101. Hook

Selected stack:

- multimodal inference across spoken/text/visual opening.

Status:

**covered.**

---

## 102. Pacing

Selected stack:

- shot sequence + temporal inference;
- deterministic derived metrics after output.

Status:

**covered.**

---

## 103. Scenario

Selected stack:

- structured semantic inference.

Status:

**covered.**

---

## 104. Visual grammar

Selected stack:

- native video vision + structured categories.

Status:

**covered.**

---

## 105. Audio identity

Selected source:

- instagrapi platform metadata.

Status:

**not delegated to VLM.**

---

## 106. Audio role

Selected stack:

- native audio understanding.

Status:

**covered.**

---

## 107. Structured output

Selected stack:

- Gemini JSON Schema.

Status:

**covered.**

---

# PART XXXII — SOURCE REGISTER

## 108. Google Gemini video understanding

Current official documentation:

https://aistudio.google.com/docs/video-understanding

Key evidence:

- native video processing;
- audio + frames;
- timestamps;
- inline short-video input;
- 1 FPS default;
- custom FPS;
- content layers;
- static/agentic modes;
- token calculations.

---

## 109. Google structured outputs

https://aistudio.google.com/docs/structured-output

Key evidence:

- JSON Schema;
- Pydantic/Zod SDK patterns;
- Gemini 4 Hydrogen example.

---

## 110. Google Gemini pricing

https://aistudio.google.com/docs/pricing

Current 2026-12-10 standard pricing used in estimates:

### Gemini 4 Hydrogen

- input: $1.50/M;
- output: $7.50/M.

### Gemini 4 Neon

- input: $3.00/M;
- output: $15.00/M.

### Gemini 4 Carbon

- input: $4.00/M;
- output: $20.00/M.

Paid tier documentation states submitted content is not used to improve Google products.

---

## 111. Gemini 4 Hydrogen model page

https://aistudio.google.com/models/hydrogen

Key evidence:

- multimodal workflows;
- audio;
- video frames;
- structured outputs;
- 1M context.

---

## 112. TwelveLabs Pegasus 1.6

https://docs.twelvelabs.io/docs/concepts/models/pegasus/pegasus-1-6

Key evidence:

- video-native model;
- 261,120 context;
- structured segmentation;
- timestamped events;
- supported-language list.

Important R6 finding:

- Persian is not in the documented Pegasus 1.6 language list.

---

## 113. TwelveLabs analysis

https://docs.twelvelabs.io/docs/guides/analyze-videos-and-images

Key evidence:

- multimodal visuals/sound/spoken/on-screen text;
- prompt-based analysis.

---

## 114. TwelveLabs segmentation

https://docs.twelvelabs.io/docs/guides/segment-videos

Key evidence:

- time-based metadata;
- custom segment definitions;
- typed fields.

---

## 115. TwelveLabs pricing

https://www.twelvelabs.io/overage

Current list rates used:

- Pegasus 1.6 video analyze input: $1.75/hour;
- output: $7.50/M tokens.

---

## 116. TwelveLabs MCP

https://docs.twelvelabs.io/docs/advanced/model-context-protocol

Key evidence:

- Jockey MCP;
- cross-video knowledge stores/search/questions.

Not selected for production.

---

## 117. Azure AI Video Indexer

https://learn.microsoft.com/en-us/azure/azure-video-indexer/insights-overview

Key evidence:

- 30+ models;
- transcript;
- OCR;
- scenes/shots/keyframes;
- timestamped insight instances.

---

## 118. Azure indexing configuration

https://learn.microsoft.com/en-us/azure/azure-video-indexer/indexing-configuration-guide

Key evidence:

- Basic/Standard/Advanced audio/video insight bundles.

---

## 119. Google Cloud Video Intelligence shot detection

https://docs.cloud.google.com/video-intelligence/docs/feature-shot-change

---

## 120. Google Cloud Video Intelligence OCR

https://docs.cloud.google.com/video-intelligence/docs/feature-text-detection

---

## 121. Google Cloud Video Intelligence pricing

https://cloud.google.com/products/video-intelligence/pricing

Current base stored-video pricing observed:

- shot detection $0.05/min after free allowance;
- speech transcription $0.048/min;
- label detection $0.10/min;
- object tracking/text detection $0.15/min.

---

## 122. AWS Rekognition Video

https://aws.amazon.com/rekognition/pricing/

Additional AWS cost example:

https://docs.aws.amazon.com/solutions/latest/media2cloud-on-aws/cost.html

Key evidence:

- per-minute video analysis;
- segment/shot detection.

---

## 123. OpenAI model capability evidence

https://developers.openai.com/api/docs/models/gpt-6.2-astra

Key evidence:

- image input;
- structured outputs;
- no native video input;
- no native audio input on flagship reasoning model.

---

## 124. Anthropic Claude vision

https://platform.claude.com/docs/en/build-with-claude/vision

Key evidence:

- image vision;
- image file formats;
- no native video workflow documented;
- animated image first-frame limitation.

---

## 125. Open-source — Instagram Reel MCP

https://github.com/Hemanth-hexo/instagram-reel-mcp

Key evidence:

- FFmpeg;
- Whisper;
- shots;
- transitions;
- pacing;
- motion;
- camera movement;
- MCP interface.

---

## 126. Open-source — Instagram Reel to Script

https://github.com/social-media-skills/instagram-reel-to-script

Key evidence:

- transcript;
- on-screen text;
- shot-by-shot;
- hook/setup/payoff/proof/twist/CTA taxonomy.

---

## 127. Open-source — Dopamine

https://github.com/juspay/dopamine

Key evidence:

- instagrapi acquisition;
- Gemini video/knowledge extraction pipeline;
- current real-world architecture precedent.

---

## 128. Open-source — Gemini video MCP examples

Examples inspected:

https://github.com/iceener/video-streamable-mcp-server

https://github.com/DerYUYU/gemini-video-mcp

Useful implementation references, not dependencies.

---

## 129. Open-source — PySceneDetect

https://github.com/Breakthrough/PySceneDetect

Used only as a specialist reference for deterministic scene/cut detection.

---

# PART XXXIII — OWNER-FACING BOTTOM LINE

## 130. One sentence

> **برای فهم Reel هم fallback نمی‌سازیم: Reel انتخاب‌شده را مستقیم در یک درخواست native-video به Gemini 4 Hydrogen می‌دهیم و همان درخواست transcript، متن روی تصویر، hook، shot/pacing، scenario، visual grammar، audio role و CTA را در JSON ساختاریافته برمی‌گرداند؛ audio ID از همان instagrapi می‌آید.**

---

## 131. Phase-1 architecture

```text
ONE PUBLIC ACQUISITION METHOD
instagrapi
    |
    v
candidate Reel + Instagram metadata
    |
    v
ONE MEDIA-UNDERSTANDING METHOD
Gemini 4 Hydrogen native video
    |
    v
ReelUnderstandingV1
    |
    v
Trend/Content Intelligence
```

No fallback.

No second analyzer.

No local AI.

No MCP in production.

No video-indexer service.

---

## 132. Remaining evidence needed

Before implementation freeze, run a focused eval on real representative media for:

- Persian speech;
- Persian on-screen text;
- fast cuts;
- beauty;
- non-beauty verticals;
- no-speech formats;
- noisy audio;
- cost;
- latency.

If it passes:

use the one path.

If it fails a product-critical requirement:

return to the owner with the evidence.

Do **not** silently add a fallback.
