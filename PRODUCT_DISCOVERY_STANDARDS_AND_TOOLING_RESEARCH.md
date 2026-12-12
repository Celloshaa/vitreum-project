# Product Discovery Standards & Tooling Research

Status: **HISTORICAL RESEARCH SNAPSHOT — SUPERSEDED FOR CURRENT DECISIONS BY `PRODUCT_DISCOVERY_TOOLCHAIN_VALIDATION_AND_PILOT.md` + current Vitreum method**
Date: 2026-10-04
Scope: selecting a free, reliable, standards-grounded methodology/toolchain that can help transform the Vitreum idea into a complete commercial product across Business, Product, UX/UI, Architecture, Engineering, Security, QA, AI, Operations and implementation planning. Repository engineering tools are evaluated only as the downstream execution environment; they are not Vitreum product/runtime components.

> **Do not use this snapshot as the current execution plan.** Subsequent research selected the layered operating baseline, excluded Figma by owner decision, operationalized the selected Developer Skills, added the dynamic Technology Radar, and introduced Phase 0A/0B foundational discovery. Preserve this file as provenance for how the methodology was derived.

## 1. Why this research exists

The founder is an experienced software developer but is building a commercial product for the first time.

The process therefore **must not depend on the founder already knowing which questions to ask**.

Examples of concerns that the founder may not know to name in advance:

- whether RAG is actually needed;
- whether embeddings/vector retrieval are needed;
- whether a graph DB is justified;
- how booking state should be modeled;
- how AI conversation state should survive restarts;
- how a Coach plan becomes executable work;
- how UI/UX should be validated against standards rather than taste;
- how large customer media should be ingested;
- how model/runtime choices should be benchmarked;
- how security, abuse, privacy, reliability, accessibility, legal/platform constraints and cost should be discovered;
- how unknown-unknowns should be surfaced before implementation becomes expensive.

The desired experience is:

> The founder acts primarily as the customer/business owner. The AI/tooling behaves more like a multidisciplinary product team that actively discovers missing requirements, challenges assumptions, produces professional artifacts, and converts the idea into an implementation-ready product definition.

The system should proactively cover:

- Business analysis
- Product discovery/management
- Market/domain research
- Requirements engineering
- UX research
- UX/UI design
- Accessibility
- System architecture
- Software architecture
- Data/AI architecture
- Security/privacy
- Quality engineering
- Testing/evaluation
- Operations/reliability
- Cost/business viability
- Implementation planning
- Traceability from business need to code/test/evidence

## 2. Hard selection constraints

Any primary tool/framework selected for this role must satisfy:

1. **Free/open-source or genuinely free to use for this workflow.**
   - No required paid SaaS for the selected workflow.
   - **OWNER_DECISION — 2026-10-04:** internal third-party research/development tools do not need a commercially redistributable/OSI license merely because Vitreum may become a product. The owner declares the current use of those tools noncommercial/internal and they are not being sold, embedded or redistributed as part of Vitreum.
   - Therefore a noncommercial/source-available license is **not by itself a rejection reason** for an internal tool such as GitNexus. License/terms must instead be evaluated against the tool's actual intended use.
   - Any dependency that is embedded in, redistributed with, or operated as part of the customer-facing Vitreum product remains a separate product/runtime licensing question.
   - Optional paid integrations are acceptable only if the core workflow remains free for the intended use.

2. **Must support actual product creation, not only coding.**
   - Idea → research → problem framing → product definition → PRD/specs → UX → architecture → implementation plan → validation.

3. **Must be proactive.**
   - It should identify gaps and missing questions.
   - It should not simply convert the founder's exact words into tasks.

4. **Must cover or integrate all major disciplines.**
   - Business
   - Product
   - UX/UI
   - Technical architecture/engineering
   - AI/data
   - Security/privacy
   - QA/testing
   - Operations/reliability
   - Cost/business viability

5. **Must be standards-grounded.**
   - Tool/framework marketing claims are insufficient.
   - Its outputs/workflow must be mappable to recognized standards and professional methods.

6. **Must produce durable artifacts.**
   - Product Brief / business framing
   - PRD
   - requirements/specifications
   - UX research/design artifacts
   - architecture documents
   - ADRs
   - risk/gap register
   - acceptance criteria
   - test/evaluation plans
   - implementation tasks
   - traceability

7. **Must support brownfield repositories.**
   - Vitreum already has substantial Video Studio, Trend Coach, Admin/Zernio and research assets.
   - The method must integrate existing work instead of assuming a greenfield project.

8. **Must stay lightweight enough for a solo founder.**
   - Avoid enterprise ceremony that does not change decisions.
   - Formality should exist because it catches risk, not because a template requires paperwork.

9. **Must be usable with Developer.**
   - Ideal: Skill/MCP/CLI.
   - Acceptable: repository-local open-source CLI/workflow that Developer can invoke.
   - A third-party MCP wrapper should not become authoritative unless audited.

10. **Must preserve evidence and traceability.**
    - The founder should not need to trust a single prose answer.
    - Important decisions need evidence, alternatives, rejection reasons and acceptance tests.

## 3. The target operating model

The desired end-to-end product process is approximately:

    Idea / Business Need
            ↓
    Structured Discovery
            ↓
    Challenge assumptions / identify unknowns
            ↓
    Market + domain + user research
            ↓
    Product Brief / PRFAQ / Problem Definition
            ↓
    PRD / Requirements
            ↓
    UX research + journeys + interaction design
            ↓
    Architecture + data/AI/security/operations decisions
            ↓
    Gap / risk / tradeoff analysis
            ↓
    Formal specifications
            ↓
    Clarification / checklist / consistency analysis
            ↓
    Implementation-ready work
            ↓
    [handoff to repository engineering environment]
            ↓
    Shrimp task state → Developer execution → GitNexus/LSP code understanding
            ↓
    Tests / evals / evidence
            ↓
    Convergence against original product intent

The process must maintain traceability:

    Business Need
    → Opportunity / Outcome
    → Product Requirement
    → UX Requirement
    → System Requirement
    → Architecture Decision
    → Technical Specification
    → Implementation Task
    → Test / Evaluation
    → Evidence
    → Production Outcome

## 4. Standards spine identified so far

No single product framework should replace professional standards.

The current research points toward using standards as the **quality/completeness spine** and an AI-native workflow framework as the orchestration layer.

### 4.1 Business / product / opportunity discovery

Relevant standards/professional bodies to verify and map:

- **IIBA BABOK** concepts for Business Analysis:
  - elicitation;
  - requirements lifecycle;
  - strategy analysis;
  - solution evaluation.
- **ISO 56000 family** for innovation-management vocabulary/processes and opportunity/innovation discipline.

The final research must verify which parts can be used without importing heavyweight enterprise bureaucracy.

### 4.2 System/product lifecycle

- **ISO/IEC/IEEE 15288**
  - system lifecycle processes;
  - stakeholder needs;
  - requirements;
  - architecture;
  - verification/validation;
  - transition/operation/maintenance.

- **ISO/IEC/IEEE 12207:2026**
  - software lifecycle processes;
  - acquisition/supply/development/operation/maintenance/support/disposal;
  - this 2026 edition supersedes the 2017 edition and is the current baseline for this research.

These are important because Vitreum is more than a coding project.

### 4.3 Requirements engineering

- **ISO/IEC/IEEE 29148**
  - stakeholder requirements;
  - system/software requirements;
  - requirements quality;
  - traceability.

This is a key standard for turning discovery into implementable specifications.

### 4.4 Architecture

- **ISO/IEC/IEEE 42010:2022**
  - stakeholders;
  - concerns;
  - viewpoints/views;
  - architecture descriptions.

Already consistent with the methodology in VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md.

### 4.5 Business/process modeling

- **BPMN 2.0.2 / ISO 19510**
  - tasks;
  - events;
  - branching;
  - timers;
  - human waits;
  - process continuation.

Use process semantics when useful. Do not add a BPM engine without a real need.

### 4.6 Product/software quality

- **ISO/IEC 25010:2023**
  - product quality model.

- **ISO/IEC 25030**
  - quality requirements.

- **ISO/IEC 25040**
  - evaluation process.

These can convert "good product" into explicit quality requirements/acceptance scenarios.

### 4.7 Software testing

- **ISO/IEC/IEEE 29119**
  - software testing processes/artifacts.

Use pragmatically, not as paperwork.

### 4.8 UX / Human-Centered Design

- **ISO 9241-210**
  - human-centered design activities.

- **WCAG 2.2**
  - accessibility requirements for web UI.

This is important because UI/UX must not be accepted merely because an AI/model thinks it "looks good."

The final workflow needs UX-specific research, user journeys, information architecture, interaction design, usability evaluation and accessibility validation.

### 4.9 AI governance / risk / lifecycle

Relevant standards/frameworks identified:

- **NIST AI RMF 1.0**
- **NIST Generative AI Profile**
- **ISO/IEC 42001** — AI management systems
- **ISO/IEC 23894** — AI risk management
- **ISO/IEC 5338** — AI system lifecycle processes
- **ISO/IEC 25059** — AI-system quality model
- **ISO/IEC 5259 family** — data quality for analytics/ML

Use them to ensure model selection and AI architecture are not reduced to "which model is smartest/cheapest."

### 4.10 Security / privacy

Relevant baseline candidates:

- **NIST Secure Software Development Framework (SSDF)**
- **OWASP ASVS**
- **OWASP SAMM**
- **OWASP GenAI / LLM security guidance**
- **ISO/IEC 27001**
- **ISO/IEC 27701**

The final stack must explicitly include:
- threat modeling;
- tenant isolation;
- prompt injection/tool abuse;
- sensitive-data handling;
- identity/auth;
- data retention/deletion;
- secure SDLC;
- production operations.

### 4.11 Architecture tradeoff / risk discovery

- **SEI ATAM**
  - quality-attribute scenarios;
  - architectural risks;
  - sensitivity points;
  - tradeoffs.

ATAM-style analysis is particularly valuable for finding issues the founder did not know to ask about.

### 4.12 Traceability / machine-readable contracts

Candidates identified for appropriate layers:

- ReqIF concepts for requirements interchange/traceability.
- BPMN for process semantics.
- OpenAPI for HTTP contracts.
- AsyncAPI where asynchronous API/event contracts need formalization.
- JSON Schema for structured artifacts/contracts.
- CloudEvents concepts for event metadata.
- ADRs for architecture decisions.
- ArchiMate may be evaluated for architecture modeling, but must not be adopted unless it provides real value to a solo-founder workflow.

## 5. Preliminary tool/framework findings

### 5.1 BMAD Method — strongest current discovery/product candidate

Preliminary status: **HIGH-VALUE CANDIDATE; needs final standards mapping and reliability audit.**

Why it looks relevant:

- explicit brainstorming/discovery;
- idea challenge/pressure testing;
- deep research;
- Product Brief / PRFAQ;
- PRD;
- UX workflow;
- architecture workflow;
- epics/tasks;
- testing/implementation workflows;
- AI-native multi-role process.

This is much closer to the founder's desired experience than a coding-only framework.

Desired role if selected:

    BMAD
    = discovery / business-analysis / product / PRD / UX / architecture orchestration

Important caution:

BMAD itself is not a formal standards body.

We must verify:
- artifact completeness;
- assumptions/challenge behavior;
- brownfield handling;
- UX depth;
- business viability depth;
- evidence/research rigor;
- security/AI/operations coverage;
- mapping to the standards spine above.

Prefer **official BMAD repository/skills** over an unofficial community MCP wrapper unless the wrapper is audited.

### 5.2 GitHub Spec Kit — strongest current specification/consistency candidate

Preliminary status: **HIGH-VALUE COMPLEMENT; not a replacement for full product discovery.**

Current relevant workflow concepts discovered:

    constitution
    → specify
    → clarify
    → checklist
    → plan
    → tasks
    → analyze
    → implement
    → converge

Particularly useful roles:

- specification quality;
- clarification;
- "unit tests for requirements" style checklists;
- cross-artifact consistency analysis;
- implementation convergence against specification.

The official assess extension/workflow is especially relevant for pre-spec idea assessment:
- intake;
- research;
- define;
- shape;
- decide;
- evidence/assumption tracking.

Desired role if selected:

    Spec Kit
    = formal specification / clarification / consistency / implementation-convergence layer

Important caution:

Do not mistake Spec Kit for a complete multidisciplinary product team. It is strongest after or around product definition/specification.

Prefer the official GitHub project/CLI. Its official MCP capability must be rechecked because earlier research indicated the MCP surface may still be experimental/limited.

### 5.3 OpenSpec — candidate requiring deeper comparison

Preliminary status: **NEEDS DEEPER RESEARCH.**

Reason for interest:
- spec-driven workflows;
- potential flexibility around durable specs/changes.

Need to compare directly with Spec Kit on:
- product discovery support;
- standards traceability;
- brownfield workflows;
- artifact consistency;
- implementation verification;
- maintenance/change workflow;
- Developer integration.

Do not select merely because it is newer/simpler.

### 5.4 Requirements Engineering MCP/skills

Preliminary status: **POSSIBLE VALIDATOR, NOT PRIMARY PRODUCT FRAMEWORK.**

Some community tools explicitly reference requirements-engineering literature/methods and may be useful to validate:
- requirement quality;
- user stories;
- acceptance criteria;
- ambiguity/completeness.

Need source/audit review before using in an authoritative role.

### 5.5 ADR MCPs / architecture helpers

Useful as focused utilities for:
- ADR creation;
- architecture decision tracking;
- codebase impact analysis.

Not sufficient for whole-product creation.

### 5.6 Penpot / Figma / UX tooling

Penpot is currently the strongest open/self-hostable design candidate because it is open source and has an official MCP. However, **Figma is not rejected on licensing/proprietary status alone** under the 2026-10-04 owner decision. It remains a valid candidate if its free tier and official integration satisfy the actual workflow without introducing a paid dependency or unacceptable lock-in.

Neither Penpot nor Figma is a UX methodology by itself.

The desired workflow must ensure:
- product/user research;
- journeys;
- task flows;
- information architecture;
- wireframes;
- interaction design;
- design system;
- accessibility;
- usability validation;
- implementation/design parity.

Potential tooling:
- official Penpot MCP as the current preferred open/self-hosted design integration;
- official Figma tooling may remain a candidate/optional surface and must be judged on actual free-tier capability, integration quality, exportability and workflow fit rather than license category alone;
- accessibility tooling such as axe-core;
- Storybook/accessibility checks where applicable;
- manual WCAG/usability validation because automated checks alone are insufficient.

UI must be validated against explicit usability/accessibility/product requirements, not just aesthetics.

### 5.7 Shrimp

Keep.

Desired role:

    Shrimp
    = durable accepted execution plan / task state

It should receive already-researched, already-decided work rather than being the primary discovery method.

### 5.8 Engineering execution environment — Developer + GitNexus

Keep, but **outside the Vitreum product/methodology core**.

Desired roles:

    Developer
    = repository/runtime/browser/tool execution environment used by the AI engineer

    GitNexus
    = internal codebase understanding / graph / impact-analysis capability used while working on the repository

These are engineering workbench capabilities. They are **not Vitreum bounded contexts, runtime services, customer-facing dependencies, product requirements, or discovery frameworks**.

GitNexus appears in this research only because the requested end-to-end workflow includes the eventual implementation step against the real brownfield repository. It has no direct functional relationship to Vitreum's Coach, Content, Admin, Conversation, Knowledge, Booking, Measure, or AI Runtime product architecture.

**OWNER_DECISION — 2026-10-04:** GitNexus's noncommercial license is not a blocker for this project/tooling selection. The owner states that GitNexus is used internally/noncommercially and is not sold, embedded, or redistributed as part of Vitreum. Do not replace or demote GitNexus merely to satisfy a commercial-redistribution license criterion that does not apply to this internal tooling use.

## 6. Current likely layered operating model

The strongest current direction is **not one MCP**.

Likely architecture of the methodology:

    Recognized standards / professional methods
            ↓
    define what complete / good / safe means

    BMAD (if final audit passes)
            ↓
    discovery / business / product / PRD / UX / architecture

    Vitreum Gap Register + ATAM/NIST/OWASP reviews
            ↓
    force unknowns, risks and cross-domain gaps to surface

    Spec Kit or best verified spec framework
            ↓
    formal specification / clarification / checklist / consistency

    Shrimp
            ↓
    accepted executable task plan

    ── engineering handoff boundary ──

    Developer + GitNexus/LSP
            ↓
    implementation against the real repository

    Tests / evals / accessibility / security / evidence
            ↓
    convergence back to original product intent

This layered model is currently more credible than expecting one MCP to embody every professional discipline.

## 7. What "complete coverage" must mean

Before selecting the final framework, create a coverage matrix and verify every row:

| Domain | Required outputs/capabilities |
|---|---|
| Business | problem/opportunity, customer, market/domain, value proposition, business-model assumptions, costs, risks |
| Product | Product Brief, outcomes, personas/users, JTBD/use cases, PRD, scope, prioritization, success metrics |
| UX Research | user needs, journeys, task analysis, pain points, usability risks |
| UX/UI | IA, flows, wireframes, interaction states, design system, accessibility, usability tests |
| Requirements | stakeholder/system/software requirements, acceptance, traceability, ambiguity checks |
| Architecture | context, boundaries, data, integrations, runtime, deployment, decisions/tradeoffs |
| AI/Data | model/RAG/data needs, evaluation, risk, model routing, cost, failure/fallback |
| Security | threat model, auth, tenant isolation, secrets, secure SDLC, abuse |
| Privacy | data inventory, purpose, retention, deletion, consent/roles |
| Reliability/Ops | SLOs, observability, incident/recovery, backups, jobs/queues |
| QA | test strategy, unit/integration/E2E, quality scenarios, evals, regression |
| Business viability | infrastructure economics, unit costs, provider costs, packaging assumptions |
| Implementation | specs, ADRs, tasks, dependency order, migration, rollout |
| Validation | traceability, requirements conformance, UX validation, test/eval evidence |

A candidate framework that leaves entire rows to founder intuition is insufficient as the primary methodology.

## 8. The "unknown unknown" requirement

This is a non-negotiable selection criterion.

The chosen process must actively perform:

- assumption extraction;
- gap analysis;
- contradiction detection;
- stakeholder/actor discovery;
- failure pre-mortems;
- quality-attribute scenarios;
- platform/legal constraint research;
- security/threat modeling;
- data lifecycle analysis;
- operational failure analysis;
- cost analysis;
- alternative architecture evaluation;
- explicit OPEN/ASSUMPTION states.

The tool should not silently convert missing information into invented facts.

## 9. Practical examples of proactive derivation

Founder says:

> "The salon owner teaches the AI with text, voice and example hair images. The AI should answer professionally."

The methodology must derive, without the founder naming them:

- tenant-specific knowledge model;
- provenance/versioning;
- owner approval;
- structured vs unstructured knowledge;
- RAG need;
- lexical vs semantic retrieval;
- embedding candidate;
- multimodal retrieval candidate;
- object storage;
- knowledge evaluation set;
- visual expertise evaluation;
- prompt-injection/data-poisoning concerns;
- owner escalation;
- cost/latency;
- retention/deletion.

Founder says:

> "Coach decides Tuesday at 19:00 to publish a Reel."

The methodology must derive:

- typed Growth Plan;
- scheduler;
- durable workflow;
- asset dependencies;
- content generation/editing;
- approval policy;
- idempotent publish action;
- failure/retry semantics;
- measurement/attribution;
- model/compute cost;
- notification/escalation.

Founder says:

> "AI should visit important pages in each niche and interact."

The methodology must derive:

- niche taxonomy/model;
- discovery source;
- ranking;
- Meta/Zernio platform feasibility;
- automation policy;
- anti-spam/account-risk controls;
- human approval possibility;
- terms/legal implications;
- measurable growth outcomes.

This level of proactive derivation is the actual target.

## 10. Research still required before final selection

The next agent must continue, not restart, this research.

### A. Deep-audit each primary candidate

For BMAD, Spec Kit, OpenSpec and any materially stronger newly discovered candidate:

- official repository/docs;
- license/free status;
- activity/maintenance;
- releases;
- authorship/governance;
- brownfield support;
- artifacts produced;
- research/evidence behavior;
- gap/ambiguity behavior;
- Product coverage;
- Business coverage;
- UX coverage;
- technical architecture;
- AI/data;
- security/privacy;
- QA/evaluation;
- operations;
- traceability;
- implementation integration;
- Developer integration.

### B. Search for additional credible candidates

Search broadly across:
- official MCP registries/ecosystem;
- GitHub;
- agent skills;
- spec-driven development projects;
- requirements-engineering tools;
- product-management AI frameworks;
- architecture assistants;
- UX/HCD tools;
- software-lifecycle frameworks.

Do not bias the answer toward BMAD/Spec Kit merely because they were found first.

### C. Standards mapping

Create a matrix:

    Workflow stage / artifact
    → applicable recognized standard or professional method
    → selected tool support
    → missing coverage
    → external validation/gate required

### D. Reliability / trustworthiness audit

A framework is not reliable because its README says so.

Evaluate:
- deterministic artifacts;
- evidence citation;
- explicit assumptions;
- validation steps;
- version-control friendliness;
- reproducibility;
- inspectability;
- active maintenance;
- test coverage where available;
- safety of MCP/skill execution;
- ability to run locally/free;
- failure behavior.

### E. Solo-founder complexity audit

The final stack must be comprehensive but not bureaucratic.

For every process/artifact ask:
- Does it reveal a risk or change a decision?
- Is it required for traceability?
- Is there a lighter equivalent?
- Can AI generate/maintain it cheaply?
- Does it become stale?

### F. Trial on Vitreum

Before final adoption, perform a non-destructive pilot:

1. feed existing Vitreum architecture/gap docs;
2. run discovery/assessment only;
3. compare new gaps against VITREUM_PRODUCT_GAP_REGISTER.md;
4. see whether it finds important omissions;
5. evaluate quality of Product/Business/UX/technical artifacts;
6. do not overwrite existing authority docs;
7. choose/freeze methodology only after measured value.

## 11. Preliminary conclusion — not final

Current strongest **methodology/product-discovery** hypothesis after the 2026-10-04 boundary audit:

    Standards / open control spine
    + BMAD official for multidisciplinary discovery/research/product/UX/architecture
    + Vitreum whole-product completeness + gap/risk methodology
    + GitHub Spec Kit official, used selectively for evidence assessment and engineering-slice requirements quality
    + Penpot official + axe-core + manual WCAG/usability validation

Existing **engineering execution environment, outside the Vitreum product architecture**:

    Shrimp = implementation task-state authority
    Developer = repository/runtime/tool execution
    GitNexus + LSP = codebase understanding during engineering

Potential role split:

    Standards
    = definition of quality/completeness

    BMAD
    = multidisciplinary product discovery/planning orchestration

    Vitreum Gap Register + ATAM/NIST/OWASP
    = force hidden risks/gaps to surface

    Spec Kit
    = independent evidence assessment plus implementation-slice specification/clarification/checklist rigor; not a duplicate whole-product authority

    Penpot + axe-core + manual accessibility/usability checks
    = OSS-core UX/UI artifact execution and validation

    Shrimp
    = durable accepted execution tasks

    Developer + GitNexus/LSP
    = downstream engineering workbench against the real codebase; not part of Vitreum itself

This is still a **research hypothesis**, not yet the final approved toolchain.

The comprehensive official-source audit, coverage matrix, standards map, Developer integration analysis and non-destructive Vitreum pilot are now recorded in:

- `PRODUCT_DISCOVERY_TOOLCHAIN_VALIDATION_AND_PILOT.md`

That continuation audit also records the disconfirming evidence that must be resolved before freezing the methodology: BMAD/Spec Kit authority overlap, Spec Kit's documented default-assumption behavior, Developer Skill registration for the selected official Skills, Penpot MCP fit, and traceability proof. GitNexus indexing/readiness is an engineering-workbench concern and must **not** block or shape Vitreum product-discovery methodology selection. A second challenger pass also evaluated MetaGPT, GSD Pi, ChatDev 2.0, cc-sdd and SpecDD; none displaced the layered hypothesis, primarily because their strongest value is downstream orchestration/spec-to-implementation and would add overlapping planning/task authority.

## 12. Existing Vitreum context that the research must preserve

Read before continuing:

- VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md
- VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md
- VITREUM_PRODUCT_GAP_REGISTER.md
- VITREUM_ARCHITECTURE_DISCOVERY_HANDOFF.md
- PLAN.md
- TREND_COACH_PLAN.md
- COMMERCIAL_AI_PRODUCT_BRAINSTORM_HANDOFF_FA.md
- ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md
- ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md

Zernio provider selection is finished. Do not divert this research back into provider selection or Zernio productionization.

The current mission is the **methodology/toolchain for turning the whole Vitreum idea into a production-grade commercial product**.
