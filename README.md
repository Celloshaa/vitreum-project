# Vitreum

**Verified onboarding entrypoint (product/domain, architecture, source map, protocol):** [`VITREUM_PRODUCT_ONBOARDING.md`](VITREUM_PRODUCT_ONBOARDING.md)

**Canonical product/system reference:** [`VITREUM_PROJECT_REFERENCE.md`](VITREUM_PROJECT_REFERENCE.md)

**Read order for active work:**
1. `VITREUM_PRODUCT_ONBOARDING.md` — verified map and continuation protocol
2. `VITREUM_PROJECT_REFERENCE.md` — canonical product intent/semantics (with latest owner decisions)
3. `.developer/PROJECT_POLICY.md` + injected GitRules, then `CLAUDE.md` / `.claude/rules/`
4. `HANDOFF_CURRENT.md` — current operational state
5. live Shrimp task + dependencies/acceptance
6. task-relevant architecture/ADR/source/tests and exact Git/CI/runtime evidence

`VITREUM_PROJECT_REFERENCE.md` is the single authority for product intent, capability semantics, OPEN/DECIDED state, operating scenarios, source-of-truth rules and product-drift control. `VITREUM_PRODUCT_ONBOARDING.md` is the verified onboarding map (subordinate to the Project Reference). `HANDOFF_CURRENT.md` is the current operational handoff; historical handoffs are archived under `docs/evidence/handoffs/`. Current implementation truth comes from code + exact hosted CI/live evidence + Shrimp/Handoff.

The Vitreum Python package is in `src/vitreum`. The .NET Social service uses
the packaged Python browser bridge and `vitreum.browser` to run the dedicated
Chromium session and manage its encrypted profile checkpoints.

The material below `Final architecture` documents the historical/ongoing **Goose Video Studio / Content substrate** and its technical implementation. It is useful engineering evidence, but it is not the whole Vitreum product definition and must not override the Project Reference.

## Final architecture

The user supplies a folder of raw videos and one Reel brief. The product exposes one `goose-video-studio` MCP and one `instagram-reel-producer` Skill.

### Weak-host guarantee

The local machine is storage/control only:

- source-folder enumeration and stat manifest;
- read-only authenticated HTTP Range Source Gateway;
- official Colab CLI SSH-over-WebSocket + OpenSSH reverse-loopback source forward (no public hostname/VPN);
- compact DAG/evidence persistence;
- UI/progress/final artifact storage.

The local machine does **not** run ffprobe, FFmpeg media processing, neural models, SynthCut rendering or final encoding.

### One persistent free Colab

One named `video-studio-gpu` Google Colab Free T4 session starts before source inspection and remains alive through:

- ffprobe/FFmpeg remote source reads;
- TransNetV2 shot structure;
- SigLIP2/YuNet index;
- speech/music evidence as needed;
- DOVER/Qwen/TimeLens as needed;
- SAM2/restoration/RIFE/audio/voice/generative capabilities as needed;
- SynthCut canonical rough cut, review renders and final render;
- final technical QC.

Model weights load/unload inside the same kernel. A second Colab is not required for correctness.

### Large source files are not blindly uploaded

Colab reads original local files over authenticated seekable HTTP Range requests from runtime loopback; those reads travel through the official Colab SSH reverse forward to the loopback-only host Source Gateway. Analysis proxies and samples are created on Colab. Final render also reads only the original source ranges required by the canonical timeline.

### Planning

The Director builds one evolving semantic DAG:

`brief -> source inspection -> footage evidence -> editorial choices -> rough cut -> critique -> targeted correction -> final QC`

Every job baseline is `source_inspection -> shot_structure -> semantic_index`; additional speech/music/take-comparison/temporal/tracking/restoration/audio/voice/generative capabilities are inserted only when observed evidence and the brief create a present consumer.

The architecture references ISO/IEC/IEEE 42010:2022, BPMN 2.0.2/ISO 19510 semantics, OpenTimelineIO, Lotus (IUI 2025), EditDuet (SIGGRAPH 2025) and VideoDiff (CHI 2025). See `PLAN.md`.

### Editing

SynthCut headless core is the sole writable timeline/render authority and runs in the same Colab session. OTIO is interchange only.

CapCut, Blender, Premiere and other NLEs are not required for production acceptance. CapCut can only be a later optional export/extension after an accepted Reel exists.

### No artificial product caps

There is no fixed source/candidate/top-N/MB/global-FPS/generation-token/correction-pass/effect-cadence limit. Real model/provider/media constraints are measured and enforced where they actually apply.

## Trend Coach

Trend Coach retains an internal scheduled lifecycle/state store, but it is exposed through the same final `goose-video-studio` MCP and governed by the same project Skill. No second public Trend Coach MCP/Skill is part of the final product.

## Documents

### Whole-product discovery authority

- `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md` — integrated product/system map, including Knowledge/RAG, Conversation, Booking, Coach→execution, Content, Community Growth, AI runtime, measurement and current architecture hypotheses
- `VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md` — systematic method for discovering hidden requirements/unknown-unknowns, evaluating architecture and proving technology choices instead of relying on founder intuition
- `VITREUM_PRODUCT_GAP_REGISTER.md` — explicit unresolved product/architecture/research gaps, including RAG, embeddings, booking, Colab, model selection, large-media ingest, community interaction, evals, cost and security
- `VITREUM_ARCHITECTURE_DISCOVERY_HANDOFF.md` — exact continuation point for the next phase; discovery/decision work first, implementation only after key gaps close

These four documents are the current authority before selecting new AI/knowledge/booking/content infrastructure. Choices such as RAG implementation, vector/graph database, model provider, Colab/GPU runtime, booking backend, and large-media storage must be derived from requirements and evidence rather than selected by intuition.

### Existing subsystem authorities

- `PLAN.md` — final Video Studio architecture authority
- `task_plan.md` — synchronized execution map
- `shrimp-rules.md` — mandatory implementation/verification rules
- `OPERATIONAL_REVIEW.md` — concrete end-to-end runtime flow
- `TREND_COACH_PLAN.md` — internal Trend Coach methodology/lifecycle
- `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md` — final provider authority: Zernio technical, product, business, pricing, white-label, reliability and capability decision
- `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md` — exact production implementation contract for identity, database, sessions, webhooks, events, actions, retention and operations
- `ZERNIO_REPLACEMENT_HANDOFF.md` — current live acceptance and continuation authority for the selected provider
- `INSTAGRAM_PRODUCT_STACK.md` — historical provider-boundary reasoning; superseded for provider selection by the Zernio authorities above
- `INSTAGRAM_CONNECTION_POC_HANDOFF.md` — historical Instagram connection decision trail and experiments
- `HOOKMYAPP_RUNTIME_HANDOFF.md` — preserved historical HookMyApp runtime/evidence reference; not the selected provider
- `HOOKMYAPP_DISCOVERY_PROTOCOL.md` — preserved HookMyApp discovery/reference corpus; not current production authority
- `UPSTREAM_SOURCE_LOCK.md` — pinned upstream behavior
- `RESEARCH.md` — research decisions/evidence
- `EDITORIAL_TOOLING_AUDIT_FINDINGS.md` — preserved tooling/editorial audit findings

### Product-discovery standards/tooling research

- PRODUCT_DISCOVERY_STANDARDS_AND_TOOLING_RESEARCH.md — current research snapshot for the free, standards-grounded multidisciplinary product-creation toolchain.
- PRODUCT_DISCOVERY_STANDARDS_AND_TOOLING_HANDOFF.md — exact continuation prompt/context for the next research chat.
