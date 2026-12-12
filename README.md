# Goose Video Studio

Free, evidence-driven production of professional Instagram Reels/Shorts from large local source folders.

> **Current Vitreum development authority:** read `HANDOFF_CURRENT.md` first for current state, finalized decisions, mandatory open work and the exact development test-runtime runbook. For Zernio backend/tunnel startup details, use `poc/zernio_connection/README.md`. Historical drafts/research are evidence, not current handoff authority.

## Vitreum — original product vision and three coordinated products

**Owner intent (product-level authority).** Vitreum is being built as an affordable, reliable commercial system that helps businesses grow through their customer-owned Instagram/social accounts and turn attention and conversations into meaningful business outcomes—qualified inquiries, relationships, appointments, orders and revenue where applicable. A salon is one illustrative customer, not a hardcoded vertical; online shops and other service/product businesses should be configurable without rebuilding the platform. Growth is **not** synonymous with follower count, posting frequency or indiscriminate automated engagement.

The owner chose **three complementary customer-facing product capabilities**, not three mandatory chained agents, three isolated applications or three prescribed microservices:

| Product | Purpose | Composition decision |
| --- | --- | --- |
| **Admin Core** | The operational foundation: connect and manage customer social accounts; manage DMs/comments and authorized actions; use tenant-specific business knowledge, human escalation and booking/business operations where configured; execute approved publishing and collect outcomes. Zernio is the final selected social transport provider, not the entire Admin product. | **Required in Phase 1 and in every currently defined Vitreum configuration.** |
| **Growth Coach** | Evidence-driven strategy, diagnosis, experiments and versioned growth plans informed by trends, account/customer data, capacity and business goals; propose approved, scoped actions for Admin and optionally content briefs for Content Studio. | **Optional; useful with Admin even if Content Studio is absent.** |
| **Content Studio** | Create, edit and prepare publishable content—Stories, Reels, images, carousels, captions, motion graphics and other justified formats—from customer video/photos/audio, prior/stock assets, AI generation, or no customer media when appropriate. | **Optional; useful with Admin even if Growth Coach is absent.** |

**Why this composition:** Admin supplies the minimum operational/customer-value foundation and a controlled execution path; Coach is a specialized growth decision capability; Content is a specialized creative production capability. Bundling all three into a forced Coach → Content → Admin sequence would unnecessarily block customers who only need account operations, a growth plan without new content, or content creation without ongoing coaching. The modules coordinate through explicit typed, scoped and authorized contracts; they must also work independently within their supported configurations.

Supported initial compositions: **Admin only**, **Admin + Coach**, **Admin + Content**, and **Admin + Coach + Content (Full Growth)**. These are capability/configuration rules, **not yet final pricing or package names**. A shared Vitreum platform for tenant identity, authorization, business knowledge, durable state, AI/model routing, audit and measurement supports all three; it is not a fourth commercial product.

Example integrated lifecycle: a customer/business owner supplies expertise as text, voice, documents and annotated image examples → Admin uses approved knowledge to handle a DM and consult a deterministic booking service when needed → Coach may independently define a growth experiment and plan → Content may produce requested creative assets → Admin executes permitted and approved social actions/publishing through Zernio → actual business outcomes feed measurement and future Coach decisions. If a model does not know, it asks or escalates rather than inventing business truth. Human control, platform rules, tenant isolation, measurable quality and minimum sustainable cost govern the system.

**Stage boundary:** the Zernio provider choice and acceptance evidence are settled; this does **not** mean all of Admin is production-built. The owner chose Admin as the Phase 1 product priority, while whole-product Operating Concept, cross-module contracts, gaps, infrastructure choices and implementation still require evidence-based discovery. Do not start by buying GPUs, hardcoding a model/Graph DB or assuming autonomous third-party Instagram engagement is officially supported.

This section states the original business intention. The technical implementation details below are the historical **Video Studio / Content foundation**, not the definition of the full Vitreum product. For current development state and open work, use `HANDOFF_CURRENT.md`; for product architecture and operating concept, use `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md` and `VITREUM_WHOLE_PRODUCT_OPERATING_CONCEPT_RESEARCH.md`.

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
