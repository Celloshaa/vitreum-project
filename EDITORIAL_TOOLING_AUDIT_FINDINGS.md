# Editorial Tooling and Agentic Reel Production Audit — Findings Only

Status: research capture only; NOT an approved architecture decision and NOT a replacement for `PLAN.md`, Shrimp, or `task_plan.md`.
Research date: 2026-09-23.

## Purpose

Preserve the current findings from the Reel-production architecture/tooling audit before any plan changes are made. The next step is to review these findings, fill evidence gaps, and only then decide what belongs in the authoritative architecture.

## User requirements that govern the audit

- Production AI/model inference must not rely on the user's local hardware; free external compute is required for neural/model work.
- Do not add complexity merely because a tool, model, MCP, Skill, framework, or workflow exists.
- The model must not improvise professional video-production practice from generic preferences. It should reason from reliable professional craft guidance, platform constraints, current Reel evidence, actual footage evidence, and the capabilities of the tools that are really available.
- The model should behave like a trained professional editor selecting tools by need, not like a fixed pipeline that always invokes every tool.
- Installed/available tool does not imply required tool.
- Professional techniques such as J/L cuts, match cuts, stabilization, transitions, speed ramps, motion graphics, punch-ins, and effects are techniques to use when justified, not mandatory checklist items.
- Preserve the minimum-complexity principle: no additional planner, registry, policy engine, fallback maze, NLE, or specialist dependency unless a current requirement gains measurable value from it.

## Core architecture finding: adaptive planning is operationally plausible

The current evidence supports a light, adaptive planning model rather than either extreme:

1. not a blind fixed pipeline;
2. not an unconstrained agent that merely knows many tools.

A low-complexity structure is:

`intent / requested outcome`
→ `coarse evidence-needs plan`
→ `inspect only the evidence actually required`
→ `refine the same plan from observed footage`
→ `editorial/production actions`
→ `rough-cut review`
→ `local re-plan/correction only where needed`
→ `final QC/export`

Important: this should be ONE evolving plan, not separate Planner 1 / Planner 2 / Planner 3 systems.

The graph should contain semantic/editorial dependencies, not low-level tool calls. Example: `measure visual quality with DOVER` is one planning node; upload/load/infer/download/unload are adapter/runtime implementation details, not graph nodes.

### Research evidence for plan → inspect → revise

- Lotus (IUI 2025) studied long-form-to-short-form workflows with five professional editors averaging 11.6 years of experience. Editors first established the intended short-form goal, then inspected footage in relation to that goal and extracted usable moments. Their real workflows included Premiere Pro and After Effects. DOI/source: https://doi.org/10.1145/3708359.3712090
- Adobe Research EditDuet (SIGGRAPH 2025) models video editing as sequential decision making with editor/critic iteration rather than a one-shot fixed pipeline. Source: https://research.adobe.com/publication/editduet-a-multi-agent-system-for-video-non-linear-editing/
- VideoDiff (CHI 2025) used formative work with professional editors and found value in preserving alternatives during rough-cut/B-roll/effect decisions rather than collapsing immediately to one supposedly optimal answer. DOI/source: https://doi.org/10.1145/3706598.3713417
- Co-Edit (2026) reports benefits from combining natural-language editing control and tool/RAG support while preserving creative control. Source: https://www.tandfonline.com/doi/full/10.1080/10447318.2026.2695433

These sources do not prove that our exact DAG will succeed automatically; they support the operational premise that goal-directed inspection, structured edit planning, and iterative review are real professional/agentic patterns rather than purely theoretical complexity.

## The model must not be the source of professional craft truth

A prompt such as `use your best judgment to make a professional Reel` is insufficient. The preferred reasoning input is:

`professional editing principles`
+
`platform constraints`
+
`actual footage evidence`
+
`current Reel/trend evidence when relevant`
+
`actual tool capabilities`
→ `editorial decision`

Creative judgment still exists, but it should occur inside a documented professional framework instead of using generic model taste as authority.

### Professional-craft source candidates

- Adobe Certified Professional / Premiere exam objectives explicitly include editorial concepts such as J/L cuts, match cuts, cut on action, jump cuts, sequencing, B-roll, transitions, framing, audio levels/mixing, compositing, rough-cut workflow, and delivery/QC concepts. Source: https://certifiedprofessional.adobe.com/premiere
- Blackmagic Design provides official training for editing, color, Fairlight/audio, and Fusion/VFX. Source: https://www.blackmagicdesign.com/products/davinciresolve/training
- Platform guidance should come from Meta/Instagram sources where a real platform constraint exists (e.g. vertical format/safe-zone/delivery requirements), not from invented engagement formulas.

Professional guidance should teach `when/why`, not convert techniques into mandatory recipes. For example, knowing match-on-action or J/L cuts is professional knowledge; requiring one in every Reel would be an artificial rule.

## Knowledge layers: do not hand-write everything

Three distinct sources of truth are preferable:

### 1. Tool capability authority

Use the connected MCP schemas, official upstream documentation, and authoritative upstream Skills to know what a tool can actually do.

Do not manually maintain a large duplicate capability database when the actual tool surface already exposes capabilities.

### 2. Professional craft authority

Use independent professional guidance (Adobe/Blackmagic and high-quality editing literature/research) for when a technique is editorially justified.

### 3. Instagram/current-style authority

Use Meta/Instagram platform guidance for real platform constraints and Trend Coach / actual current Reel evidence for contemporary style/trend signals.

Tool documentation answers `can it do this?`; craft knowledge answers `when/why should it be done?`; current evidence answers `is this relevant now for this audience/content?`.

## Current stack: important findings

The current intelligence/retrieval stack remains strongly justified in principle. Professional NLEs do not automatically replace its evidence roles:

- FFmpeg/ffprobe: exact timing/timebase and deterministic media operations.
- TransNetV2: shot/transition boundary specialist.
- YuNet: face evidence/crops.
- SigLIP2 SO400M/16 384: large-footage semantic retrieval authority.
- DOVER full: technical/aesthetic video-quality evidence for repeated-take selection.
- BuzzASR / faster-whisper / WhisperX: language/speech/caption evidence by need.
- all-in-one-infer: music structure/beat/downbeat/section evidence.
- Qwen3.5-9B: semantic/editorial multimodal judgment.
- TimeLens2-4B: precise temporal grounding for exact event intervals.

The important architectural correction is not necessarily to remove these specialists, but to stop treating all of them as an unconditional sequence. The planner should invoke only the evidence needed by the actual footage/task.

Example: a single 12-second clip requested only for vertical reframe + stabilization + captions should not be forced through TransNetV2 → SigLIP → DOVER → Qwen → TimeLens if those measurements have no present consumer.

A multi-hour source library with a before/process/reveal/after request can justify most or all of the intelligence stack.

## Tool planning finding

The current `ToolPlan` contract (`tool_names`, `finishing_backend`, `rationale`) is likely too weak for the desired professional behavior if it directly chooses tools before identifying the needed operation/capability.

Preferred conceptual order:

`what outcome/evidence/edit operation is required?`
→ `which capability can satisfy it?`
→ `which currently available tool provides the best fit/fidelity/efficiency?`

Do not make `tool installed` equivalent to `tool selected`.

Do not make `canonical timeline owner` equivalent to `best tool for every operation`.

This is a finding for later design review, not an approved schema change yet.

## SynthCut findings

Repository/project: `Relo-video/SynthCut`.

Current finding: SynthCut is unusually well suited to be an AI-native canonical timeline because it was designed around agent/MCP control rather than retrofitting a GUI-only human editor.

Observed/documented capabilities include:

- multi-track timeline/editing;
- trim/ripple-style operations;
- deterministic crop/reframe and subject tracking/keyframes;
- stabilization;
- color/white-balance/grading operations;
- J/L cuts and transcript-driven tightening;
- speed/keyframe work;
- captions/text;
- motion graphics through Remotion paths;
- rendered-frame/timeline inspection;
- render caching;
- OTIO export;
- final rendering/export.

Important: SynthCut provides an upstream `video-editor-pro` Skill using an inspect → plan → edit → verify → export operating loop and contains craft-oriented usage instructions. This is stronger than merely exposing RPC names.

However, its Skill is still tool-maintainer guidance, not an independent industry-standard craft authority. It should be paired with independent professional editing knowledge rather than treated as the sole definition of `professional`.

Current finding: keeping SynthCut as the default/canonical AI-native timeline remains defensible.

## CapCut findings

Multiple CapCut MCP implementations and Skills exist.

Important examples found:

- `JmsLdrn/capcut-mcp` includes a `capcut-reels` Skill.
- Current planned secondary package: `nguyenph88/Media-Editor-MCP@1295a6a85cb5ae8e544ebf97dbe28c326b681981/packages/capcut-mcp`.
- Its ecosystem includes Reel/effects-oriented Skills such as `cc-create-reel` and `cc-add-effects`.

Capabilities include large catalogs of filters/effects/transitions/animations, text/captions, and social-style finishing operations.

Important caution: some of these Skills encode opinionated recipes such as beat-driven slices, beat-punch animations, section filters, transitions, or loop patterns. They are not neutral professional standards. They can be useful references/capability guides but should not govern every Reel.

CapCut MCPs also rely on CapCut draft/project structures rather than a stable official public editing API; upstream format/application changes can therefore affect integration stability.

Current routing rule in the project is probably too conservative if it requires SynthCut to be incapable before CapCut can be selected. A future decision may allow operation-specific CapCut use when it gives materially better fidelity/efficiency and a safe round-trip exists, while preserving one canonical timeline. This is a finding, not yet an approved plan change.

## DaVinci Resolve findings before the dedicated Free-vs-Studio audit

DaVinci Resolve is a major professional post-production environment combining:

- Edit/Cut NLE;
- Color;
- Fusion motion graphics/compositing/VFX;
- Fairlight audio editing/mixing/repair;
- vertical/social editing features and delivery.

Blackmagic provides official Editor, Colorist, Fairlight, and VFX/Fusion training.

A substantial current community MCP exists: `samuelgursky/davinci-resolve-mcp`.

Observed claims/features from that project include:

- a small default compound-tool surface plus a much larger granular tool surface;
- extensive Resolve API coverage and reported live testing against actual Resolve;
- a main AI Skill reference;
- specialized editing/color/conform/delivery/media-analysis Skills/guides;
- editorial decision guidance and color decision guidance.

The project's editorial guide reportedly prioritizes story/emotion, clarity, rhythm, eye trace, continuity, and coverage, and treats scene detection as a guardrail rather than the editor.

Important integration finding: Resolve is attractive as an optional professional finishing environment, especially for advanced color, Fairlight audio, Fusion/VFX, and conform/delivery. It should not automatically become another mandatory canonical NLE simply because it is professionally powerful.

SynthCut's OTIO export creates a potentially low-complexity handoff path to Resolve after picture lock when Resolve-specific finishing is justified.

A dedicated current audit of Resolve Free vs Resolve Studio is required before deciding whether it is compatible with the user requirement that all tools be free. That audit is the next research step and is intentionally not resolved in this file yet.

## Adobe Premiere findings

Premiere remains a major professional NLE with current features including media intelligence, frame-accurate editing, Text-Based Editing, Auto Reframe/social workflows, audio tools, and export/delivery support.

The agent ecosystem is more mature than initially assumed:

- one current Premiere MCP exposes a curated default surface (~72 tools) over a much larger schema and includes specialized workflow Skills for dialogue cutting, captions, social reframe, transition recipes, look/effects, proxy conform, and batch delivery;
- another current Premiere MCP reports a much larger direct tool surface.

Finding: Premiere should not be dismissed for lack of automation/Skills. However, there is not yet evidence that making it another mandatory NLE improves the current product enough to justify the extra application/runtime/state complexity beside SynthCut.

## After Effects findings

After Effects remains an industry-standard motion-graphics/compositing/VFX specialist and is used in real professional short-form workflows.

Community MCP + companion Skill projects exist and expose composition/layer/keyframe/expression/effect/render operations.

Current finding: the available agent integration is less mature than the stronger Resolve/SynthCut paths, and SynthCut/Remotion already covers current motion-graphics needs. After Effects should remain a potential specialist capability, not a mandatory dependency, unless a concrete fidelity requirement appears that the present stack cannot satisfy.

## Final Cut Pro finding

Final Cut Pro remains a professional Mac NLE with social/vertical tooling such as Smart Conform, but its automation ecosystem is less directly suited to the current non-Mac/agent architecture, often relying on FCPXML/community automation rather than a comparable current MCP control surface.

Current finding: no demonstrated present requirement justifies adding it.

## Qwen video-edit Skill finding

The official `QwenLM/Qwen-MM-Plugins` repository includes `qwen-mm-plugins-video-edit` with domain guidance covering footage review, art direction, pacing/rhythm, transitions, audio-first cutting, beat sync, sound mix, grading, scene planning, and final review.

This is useful evidence that a model-specific video-edit Skill can encode substantial production knowledge.

Important caution: the Skill is opinionated. It reportedly includes fixed design expectations/gates such as opening/transition/body/ending structures and other mandatory design assumptions for many deliverables. That conflicts with the project's requirement to avoid arbitrary style formulas.

Current finding: use it as a research/craft reference, not as the governing Reel workflow wholesale.

## Research-supported principle: preserve alternatives until evidence justifies collapse

Professional editing often has multiple valid cuts/takes/structures. Current research (including VideoDiff) supports preserving alternatives through rough-cut stages instead of prematurely reducing every choice to a single score winner.

This reinforces existing project ideas such as coverage preservation and judging all useful non-redundant candidates required by the story rather than imposing a small fixed finalist count.

## Platform constraints vs style formulas

Reliable platform constraints can be encoded when sourced (for example, vertical 9:16 delivery and keeping important visual/text content inside safe areas). Meta has published Reels-oriented evidence on vertical/audio/safe-zone combinations, especially in ad experiments.

Do not convert ad-study findings into unsupported universal organic-Reel engagement laws.

Do not encode arbitrary style formulas such as:

- punch zoom every N seconds;
- transition every N seconds;
- fixed number of captions/lines/cuts;
- fixed beat-sync frequency;
- mandatory animation/effect family;
- mandatory J/L cut, match cut, speed ramp, or motion graphic.

The model should know these techniques and the conditions that justify them.

## Current architecture direction suggested by the evidence — NOT YET APPROVED

A minimal future direction for discussion is:

1. Keep hard invariants small and explicit: authoritative source PTS/timebase, provenance, one canonical timeline, free external neural compute, no redundant recomputation while evidence is valid.
2. Use one adaptive semantic DAG/plan that begins coarse and is refined by evidence.
3. Let MCP schemas/upstream Skills describe real tool capabilities rather than manually duplicating every RPC capability.
4. Add a small independent professional-craft knowledge layer sourced from reliable professional guidance, not generic model taste.
5. Use Trend Coach/current Reel evidence for contemporary platform/style context, without copying a single reference Reel or turning trends into fixed rules.
6. Select capabilities first, then tools.
7. Keep SynthCut as the strongest current candidate for default AI-native canonical timeline.
8. Keep CapCut operation-specific/social-finishing capable rather than mandatory.
9. Treat DaVinci Resolve as a potentially valuable optional professional finishing environment pending the dedicated free-version/scripting audit.
10. Do not add Premiere, After Effects, Final Cut, DaVinci, or any other application merely because professionals use it; add a runtime dependency only for a demonstrated present quality/capability gain.

## Evidence quality / unresolved items

The following still require explicit decision-quality verification before plan changes:

- Exact current DaVinci Resolve Free vs Studio feature/API/scripting differences under the all-tools-must-be-free requirement.
- Whether a free Resolve automation path is stable enough for production, not merely technically possible.
- Whether Resolve adds measurable quality over SynthCut for our expected Reel tasks often enough to justify optional integration.
- Exact upstream Skill availability/versioning/licensing for every tool we might depend on.
- Whether any professional video-production knowledge source can be consumed directly as a Skill, or whether a small project Skill must summarize validated craft principles with traceable sources.
- How much of tool-capability discovery Goose can obtain dynamically from connected MCP descriptions/Skills without adding a duplicate registry.
- Final policy for operation-specific CapCut/Resolve finishing while preserving one canonical timeline and avoiding round-trip state divergence.

## Source list captured so far

- Lotus / IUI 2025: https://doi.org/10.1145/3708359.3712090
- EditDuet / Adobe Research / SIGGRAPH 2025: https://research.adobe.com/publication/editduet-a-multi-agent-system-for-video-non-linear-editing/
- VideoDiff / CHI 2025: https://doi.org/10.1145/3706598.3713417
- Co-Edit / 2026: https://www.tandfonline.com/doi/full/10.1080/10447318.2026.2695433
- Adobe Certified Professional Premiere: https://certifiedprofessional.adobe.com/premiere
- Blackmagic Resolve training: https://www.blackmagicdesign.com/products/davinciresolve/training
- Blackmagic Resolve product/features: https://www.blackmagicdesign.com/products/davinciresolve
- Blackmagic Resolve Studio: https://www.blackmagicdesign.com/products/davinciresolve/studio
- SynthCut: https://github.com/Relo-video/SynthCut
- DaVinci Resolve MCP: https://github.com/samuelgursky/davinci-resolve-mcp
- Qwen MM Plugins video-edit Skill: https://github.com/QwenLM/Qwen-MM-Plugins
- Current CapCut effects-first MCP repository: https://github.com/nguyenph88/Media-Editor-MCP
- JmsLdrn CapCut MCP: https://github.com/JmsLdrn/capcut-mcp


## DaVinci Resolve Free vs Studio audit — 2026-09-23

This section records current evidence only; it is not yet an architecture decision.

### Official Free capabilities

Blackmagic's current Resolve 21 product pages state that DaVinci Resolve Free supports virtually all 8-bit formats up to 60 fps at Ultra HD 3840x2160 and includes editing, color, Fusion visual effects/motion graphics, Fairlight audio/post-production, collaboration, and HDR grading. For the target Reel class (typically 1080x1920 at 30/60 fps), the basic editorial/color/audio/VFX envelope of Free is therefore not the main limitation.

Official source:
- https://www.blackmagicdesign.com/products/davinciresolve
- https://www.blackmagicdesign.com/products/davinciresolve/studio

### Studio-only or Studio-enhanced capabilities relevant to our audit

Blackmagic's current Studio page says Studio adds over 100 advanced features including the DaVinci AI Neural Engine, additional Resolve FX, temporal/AI spatial noise reduction, text-based editing, Magic Mask, film grain/optical blur and other effects; supports 10-bit video up to 120 fps and resolutions beyond 4K; supports multiple GPUs and accelerated H.264/H.265 hardware encoding/decoding; adds AI voice isolation, music remixer, dialogue separator, HDR/Dolby workflows, and the remote scripting API.

For our product, the highest-impact difference is not ordinary timeline editing. It is automation/API access and some AI/finishing features. Much of the product intelligence we already own outside Resolve (semantic retrieval, speech analysis, temporal grounding, subject evidence), so Studio-only AI features are not automatically required.

Official source:
- https://www.blackmagicdesign.com/products/davinciresolve/studio

### Free-edition MCP automation evidence

Current `samuelgursky/davinci-resolve-mcp` documentation states that Blackmagic gates external scripting to Studio. The project provides an in-app authenticated loopback bridge for Free editions so a script running inside Resolve can expose the live Resolve object to the MCP server.

Evidence found:
- Free 21.0.3.7 was directly measured by the project on macOS.
- Windows 11 Free 21.0.1/21.0.3 bridge paths were subsequently confirmed by user reports/issues.
- Linux Free 20.3.2.9 was confirmed end-to-end on Fedora.
- Resolve 21.1 changed Python scripting availability: on Free 21.1 `.py` scripts are no longer listed from Workspace > Scripts in the reported configuration; the project therefore says to treat the bridge as a 21.0.x path until another launch path is measured.

Sources:
- https://github.com/samuelgursky/davinci-resolve-mcp
- https://github.com/samuelgursky/davinci-resolve-mcp/blob/main/docs/SKILL.md
- https://github.com/samuelgursky/davinci-resolve-mcp/issues/109
- https://github.com/samuelgursky/davinci-resolve-mcp/issues/129

### Current practical implication for a prototype

There are three materially different experimental routes:

1. **Resolve Free 21.0.x + in-app MCP bridge** — fully free, historically demonstrated end-to-end, sufficient to test whether Resolve's editing/color/Fusion/Fairlight surface materially improves our Reel workflow. Its weakness is that it depends on a version-specific bridge path that Blackmagic can close and that already changed in 21.1.
2. **Current Resolve Free 21.1+** — still strong as a human editor, but the currently documented Python MCP bridge launch path is not yet a reliable production assumption.
3. **Resolve Studio feature surface** — gives the official external/remote scripting API plus Studio-only finishing/AI features. This is the relevant target if the experiment specifically needs to evaluate whether Studio-level automation/finishing materially improves the product.

The important finding is that Free is not inadequate for Reel editing quality itself. The strongest reason to evaluate Studio is reliable external automation/API access and specific Studio-only finishing capabilities.

## Modified/cracked DaVinci Studio — experimental-branch finding

The existence of unofficial modified/cracked DaVinci Resolve Studio builds is verified at a high level. Public malware-sandbox records include files distributed under names such as `DaVinci Resolve Studio ... Crack.exe`; at least one analyzed sample was classified as malicious and delivered credential-stealing/RAT behavior. Public web material also documents binary-patching approaches to bypass Studio licensing, demonstrating that modified variants exist in the wild.

This audit intentionally does not record download locations, patch offsets, crack instructions, keys, or license-bypass procedures. Those details are not required to answer the product question: whether Studio-level functionality is worth buying after a prototype.

Security evidence:
- ANY.RUN public malware analysis for a file presented as a DaVinci Resolve Studio crack reported malicious activity including RedLine/credential-stealing behavior: https://any.run/report/7b44bb3af8fe606c13d35d92b8251c43951f2c64cfa28d2f1c698498b1b91b43/2448866b-10a1-48f4-87c1-ef2f350f3c76
- Malwarebytes 2026 threat research documents active campaigns using fake/mod/crack software downloads to deliver loaders and stealers: https://www.malwarebytes.com/blog/threat-intel/2026/07/fake-games-spread-stealers-with-renpy-loader-msbuild-and-etherhiding
- Kaspersky 2026 reports RenEngine distribution through pirated software, including graphics editors, with Lumma/ACR/Vidar stealers observed: https://me-en.kaspersky.com/about/press-releases/kaspersky-identifies-renengine-loader-distributed-through-pirated-games-and-software
- A National University of Singapore/Microsoft study found substantial malware exposure in tested pirated-software channels and downloads: https://news.microsoft.com/source/asia/2017/06/21/nus-study-cybercriminals-exploit-pirated-software-fuel-malware-infections-asia-pacific/

### Experimental interpretation

For research purposes, a hypothetical Studio-capability branch is relevant because Studio's official remote scripting/API and finishing features are exactly what we need to evaluate before paying for it. However, an unofficial modified build is a poor source of evidence for production reliability because a modification can change binaries, break rendering, affect scripting behavior, or contain malware. A successful test on a modified build would therefore establish only that the Studio feature surface is potentially useful; it would not validate deployment, security, update behavior, licensing stability, or reproducibility.

The cleanest comparison experiment, if we want decision-quality evidence before purchase, is conceptually:

`same source footage + same Reel brief + same evidence plan`
→ `SynthCut/default path`
vs.
`Resolve professional-finishing path`

Compare only measurable differences: edit fidelity, color consistency, audio quality, motion/VFX capability actually used, automation reliability, round-trip/state cost, render correctness, and total complexity. Do not compare by feature count.

No plan change has been made from this finding yet.

## Final architecture decision capture — 2026-09-24

The tooling audit has now been converted into an operational architecture decision in `PLAN.md` and live Shrimp T7/T8. This section preserves the final synthesis so the earlier exploratory alternatives are not mistaken for current runtime authority.

### Final external product shape

- one public `goose-video-studio` MCP;
- one `instagram-reel-producer` Skill;
- one Director model role that plans/edits and later critiques the rendered rough cut;
- one canonical writable SynthCut timeline;
- one persistent `video-studio-gpu` Google Colab Free T4 session per active Reel job.

Trend Coach keeps separate internal schedule/state/runtime ownership where required but shares the same public MCP and Skill.

### Weak-host decision

The local machine is storage/control only. It may enumerate source files, hold the read-only Range Source Gateway, run cloudflared, persist compact job/DAG state and save final artifacts. It may not run ffprobe/FFmpeg media processing, product models, SynthCut rendering or final encoding.

### No-full-upload decision

A one-time installation prerequisite is one free Cloudflare account + named production Tunnel/hostname. The local Source Gateway serves only authenticated HTTP HEAD/Range requests for allowlisted job sources. Colab FFmpeg/ffprobe performs seekable HTTPS random access to the originals. Missing tunnel configuration/connectivity fails as `source_transport_unavailable`; there is no local decode/full-upload fallback.

### Planning decision

Use one evolving typed semantic DAG, not a generic workflow engine. Node fields are exactly `node_id`, `capability`, `depends_on`, typed `request`, `rationale`. Every multi-source Reel starts with `source_inspection -> shot_structure -> semantic_index`; subsequent capabilities are inserted only when observed evidence/user intent creates a present consumer.

Architecture/professional references now embedded in `PLAN.md`:
- ISO/IEC/IEEE 42010:2022;
- BPMN 2.0.2 / ISO/IEC 19510 semantics only;
- OpenTimelineIO;
- Lotus IUI 2025;
- EditDuet SIGGRAPH 2025;
- VideoDiff CHI 2025;
- FFmpeg HTTP protocol documentation;
- Cloudflare Tunnel documentation.

### Editor/tool decision

SynthCut remains the guaranteed canonical editor and must run headlessly inside the persistent Colab production session. CapCut is no longer a guaranteed backend: it remains useful research/optional post-acceptance export material but cannot be required because the current community automation depends on proprietary local draft state, CapCut Desktop runs locally, and some advanced AI paths are paid/credit based. Blender/Premiere/other NLEs are also outside the guaranteed Reel path.

### Model/capability decision

Low-level models are hidden behind semantic capabilities. Baseline remote inspection/index uses FFmpeg/ffprobe, TransNetV2 and SigLIP2 SO400M/384; YuNet is used only where face-state evidence improves retrieval. Conditional backends include BuzzASR/faster-whisper/WhisperX, all-in-one-infer, DOVER, Qwen3.5-9B, TimeLens2-4B, SAM2, NAFNet/Real-ESRGAN, Practical-RIFE, DeepFilterNet, Demucs, Seed-VC and VACE after real T4 acceptance.

No fixed top-N/source count/source duration/MB/global FPS/192-512-1024 generation ceiling/correction count/effect cadence exists as product policy. Bounds come only from explicit output requirements, actual model context/runtime, provider capacity or media correctness.
