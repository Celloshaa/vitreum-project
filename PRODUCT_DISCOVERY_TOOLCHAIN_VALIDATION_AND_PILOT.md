# Product Discovery / Standards / Tooling — Validation, Coverage Matrix and Non-Destructive Vitreum Pilot

**Date:** 2026-10-04
**Status:** SELECTED OPERATING BASELINE — EVIDENCE-REVISABLE / NO PRODUCT IMPLEMENTATION YET
**Repository:** `/root/goose-video-studio`
**Authority relationship:** This document extends the research in `PRODUCT_DISCOVERY_STANDARDS_AND_TOOLING_RESEARCH.md`. It does not replace `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md`, `VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md`, or `VITREUM_PRODUCT_GAP_REGISTER.md`. The pilot below is deliberately non-destructive: no existing GAP was edited, closed, renumbered or reclassified.

---

## 1. Research question and acceptance bar

The question is not “which coding framework has the most prompts?”

The acceptance bar is whether a free/no-required-paid-dependency operating stack can let the founder remain primarily the customer/business owner while AI/tooling supplies enough multidisciplinary pressure and evidence discipline to behave like a coordinated. Open-source is preferred, but internal third-party tooling is evaluated against its actual intended use rather than a blanket commercial-redistribution test:

- Business team
- Product team
- User-research / UX team
- UI/design team
- Requirements engineering team
- Architecture team
- AI/Data team
- Security team
- Privacy team
- QA/test team
- Operations/reliability team
- Cost/FinOps team
- Implementation team

The process must:

1. discover missing requirements rather than merely format what the founder already knows;
2. surface unknowns and contradictions rather than silently fill them;
3. use current authoritative evidence for external facts;
4. preserve traceability from business need through implementation and verification;
5. remain usable by a solo founder instead of recreating enterprise bureaucracy;
6. fit the existing engineering environment without turning Developer, Shrimp, GitNexus or LSP into Vitreum product components or competing product-discovery authorities;
7. remain non-destructive to existing Vitreum discovery artifacts;
8. avoid arbitrary local caps, retry budgets, timeouts, policies or architecture constraints without provider/standard/product evidence.

---

## 2. Executive finding

### 2.1 No single candidate satisfies the whole requirement

No audited open-source candidate by itself covers the full path from vague founder intent through market evidence, product discovery, UX, requirements, architecture, AI/data, security/privacy, QA/operations/cost, implementation and verification.

The strongest evidence supports a **layered stack with one authority per concern**, not a “one magic framework” stack.

### 2.2 Strongest current methodology hypothesis after challenge

The strongest current **product-discovery/methodology** hypothesis is:

~~~text
Authoritative standards / open control catalogs
        ↓
BMAD official Skills
  - forge / deep-recon
  - product-brief / PRD
  - UX
  - architecture
  - advanced elicitation where useful
        ↓
Vitreum Whole-Product Completeness + Gap/Risk Gate
  - mandatory cross-discipline sweep
  - unknown != assumption != fact
  - no silent defaults
        ↓
GitHub Spec Kit official
  - assess for evidence-heavy product bets
  - specify / clarify / checklist for implementation slices
  - plan where useful
  - analyze/converge only when their task/artifact assumptions do not conflict
        ↓
Penpot official + official Penpot MCP
  + axe-core
  + manual WCAG/usability validation
        ↓
implementation-ready product/engineering slices
~~~

Separate **engineering execution environment — not Vitreum product architecture**:

~~~text
Shrimp
  = implementation task-state authority

Developer
  = repository/runtime/browser/tool execution

GitNexus + LSP
  = internal codebase understanding during implementation

tests / evals / security / accessibility / operational evidence
  = implementation verification
~~~

GitNexus has no direct functional relationship to Vitreum's Coach, Content, Admin, Conversation, Knowledge, Booking, Measure, or AI Runtime. It is only an internal engineering aid for understanding the brownfield repository.

This methodology is **not yet frozen**. The engineering workbench is not a reason to accept or reject a product-discovery framework.

### 2.3 Important changes to the starting hypothesis

1. **Figma decision update:** the earlier license-only reasoning was insufficient, but the owner has since rejected Figma for the current Vitreum baseline because its free-tier fit is inadequate for the intended workflow. This is now an explicit owner/product-cost decision, not a proprietary-vs-open ideological rule. Penpot remains the preferred free/open durable design-canvas candidate when such a canvas is actually needed; active UX/design work can use the currently enabled Stitch + Impeccable + UI/UX Pro Max + Build Web Apps stack.
2. **BMAD and Spec Kit must not both become full duplicate planning authorities.** Their useful roles are different:
   - BMAD: multidisciplinary discovery/elicitation/research/product/UX/architecture.
   - Spec Kit: independent evidence gate plus requirements-quality / engineering-slice discipline.
3. **BMAD `bmad-spec` and Spec Kit `specify` overlap.** Running both as whole-product sources of truth would create drift. The default path should avoid duplicate canonical requirement stores.
4. **OpenSpec is credible and well-maintained, but not a stronger whole-product discovery layer.** It is strongest as lightweight change-specification/change-verification infrastructure. In this repository, that overlaps both Spec Kit and Shrimp.
5. **gstack is a credible adversarial review factory**, especially for product/design/QA/security/release review, but it is not standards-grounded enough to become the product authority and substantially overlaps Developer + BMAD.
6. **Superpowers is excellent engineering discipline**, especially planning/TDD/debugging/review, but overlaps the existing Developer engineering workflow and does not solve upstream Business/Product/Privacy/AI/Data/Cost discovery.
7. **Agent OS is useful for codebase standards and spec shaping**, but is narrower than BMAD + Vitreum + Spec Kit for this goal.
8. **Community MCP wrappers for BMAD, Spec Kit and OpenSpec should not be trusted by default** when official Skills/CLI paths exist.

### 2.4 Repository / product-boundary audit — no cross-project contamination found

A focused audit was run because GitNexus appearing next to Vitreum could indicate mixed plans.

Result:

- VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md explicitly defines Vitreum as broader than Instagram/Admin, Video Studio and Trend Coach.
- PLAN.md is the dedicated Goose Video Studio architecture and remains relevant as the Content/editing foundation, not as the definition of the entire Vitreum product.
- TREND_COACH_PLAN.md explicitly marks itself historical/frozen relative to the newer Vitreum product model.
- COMMERCIAL_AI_PRODUCT_BRAINSTORM_HANDOFF_FA.md explicitly marks itself as historical AI/infra context and points forward to the Vitreum model.
- VITREUM_PRODUCT_GAP_REGISTER.md contains product/runtime gaps only; GitNexus is not a product gap or architecture dependency.
- Before the 2026-10-04 clarification note, the canonical Vitreum product architecture contained no GitNexus product role.
- No references to the separate Developer source repository, VPN/Zapret project, Agentic Intelligence Radar project, mobile Runner, or other unrelated project paths were found in the audited Vitreum/tooling authority set.

Therefore the repository is **historically layered, not cross-project mixed**. The confusion came from the methodology document presenting downstream engineering workbench tools in the same linear stack as product-discovery methods. That presentation has now been corrected by an explicit engineering-handoff boundary.

---

## 3. Evidence basis and pinned upstream snapshots

The following upstream repositories were cloned to a temporary audit directory, not into the project, and inspected at their current heads on 2026-10-03.

| Candidate | Pinned commit audited | Commit date | License found | Maintainer/reliability signals |
|---|---|---:|---|---|
| BMAD Method | `3cae711ea5274cf7c7cf6e173bb8d7f29cd71497` | 2026-10-03 | MIT | Active same-day commit; SECURITY.md; CONTRIBUTORS; official Skills and Codex plugin paths |
| GitHub Spec Kit | `ae5ade7234be5cb1d975f736c4e06dd46d1326d6` | 2026-10-03 | MIT | Active same-day commit; GitHub-owned; SECURITY/SUPPORT; tests; many official integrations |
| OpenSpec | `2500d6da971336167548b53731a35b2127df35ac` | 2026-10-02 | MIT | Active previous-day commit; SECURITY.md; MAINTAINERS.md; tests; first-party CLI and Skills |

Temporary audit path:

```text
/tmp/vitreum-tool-audit/
  bmad/
  spec-kit/
  openspec/
```

These clones are research evidence only. They do not change the project.

### 3.1 Additional challenger audit — 2026-10-04

The continuation pass deliberately searched for credible alternatives that could displace, simplify or materially improve the starting hypothesis rather than only confirming it.

| Challenger | Free/open-source status | Current maintenance/reliability signal | Strongest value | Why it does not displace the current hypothesis |
|---|---|---|---|---|
| MetaGPT | MIT | large established upstream; active official repository | one-line requirement to user stories, competitive analysis, requirements, data structures, APIs and implementation through product/architecture/engineering roles | strong software-company automation, but not an evidence/standards authority; no demonstrated whole-product privacy/security/cost/operations completeness or anti-invention contract; adds a multi-agent execution layer |
| GSD Pi | MIT | active current repository, tests/verification, local-first project memory | long-running autonomous planning/implementation/verification with milestones, slices and tasks | its project memory and task hierarchy would duplicate Shrimp/Developer authority; downstream engineering focus, not whole-product discovery |
| ChatDev 2.0 / DevAll | Apache-2.0 source | current 2.x release line; v1 software-company workflow retained as legacy | configurable zero-code multi-agent orchestration; legacy v1 models CEO/CTO/programmer-style software company roles | current product is an orchestration platform rather than a standards-grounded product methodology; legacy research assets/datasets require separate license care; high swarm/runtime complexity |
| cc-sdd | MIT | active 3.x release line in 2026; multi-agent/Skill support | boundary-first requirements -> design -> tasks -> implementation with approval and validation gates | excellent downstream SDD, but overlaps Spec Kit and creates its own task authority; does not cover broad Business/Privacy/AI/Data/Cost discovery |
| SpecDD | Apache-2.0 | young/small project; SECURITY.md and active public repository | small co-located specs for intent, boundaries, architecture and completion criteria | useful local contract pattern, but materially less mature and broad than Spec Kit/OpenSpec; optional local task state would duplicate Shrimp |

This pass found **no stronger single free/open-source framework** that can replace the layered approach while preserving the founder-as-customer/business-owner operating model.

### 3.2 Owner licensing boundary for third-party tooling

**OWNER_DECISION — 2026-10-04**

The earlier continuation pass incorrectly treated “commercial-safe FOSS” as a universal gate for every tool mentioned in the workflow. That is not the owner's requirement.

The correct policy for this project is:

- internal research/development tools may have noncommercial or source-available licenses if they are free and acceptable for the owner's actual intended internal/noncommercial use;
- these tools are not automatically part of Vitreum merely because the AI engineer uses them while working on the repository;
- GitNexus is specifically **accepted** under this project policy and must not be demoted/replaced solely because its upstream license is PolyForm Noncommercial;
- Vitreum is not selling, embedding, or redistributing GitNexus as part of the product;
- the same reasoning applies to other third-party internal tools: evaluate the license against actual use, not against hypothetical redistribution;
- customer-facing/runtime dependencies that are embedded, redistributed, or operated as part of Vitreum remain a separate licensing/terms-of-use question.

Accordingly, the Joern/Serena detour introduced only to replace GitNexus for license reasons is **not part of the current recommendation**. Those tools may be researched later only if they solve an independent engineering need.

This is a project-scope/tooling decision, not a statement that every license permits every future use. If the intended use of a third-party tool changes materially, re-check that tool then.

---

## 4. Coverage matrix

Legend:

- **S** = strong first-class coverage
- **M** = meaningful but incomplete/secondary coverage
- **P** = partial/incidental coverage
- **—** = not a material capability
- **Composite** = expected coverage when the proposed layers are used with the mandatory Vitreum completeness gate

| Discipline | Standards + Vitreum Gate | BMAD | Spec Kit | OpenSpec | gstack | Superpowers | Penpot + axe | Shrimp | Engineering workbench (Developer / GitNexus / LSP) | Composite |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Business / opportunity | S | S | M | P | M | P | — | — | — | S |
| Product | S | S | S/M | M | S/M | M | — | P | P | S |
| UX research | S | S | P | — | M | P | P | — | — | S |
| UX / interaction | S | S | P | P | S | P | S | — | P | S |
| UI / visual system | M | S | — | — | S | — | S | — | P | S |
| Requirements | S | S | S | S | M | M | P | M | M | S |
| Architecture | S | S | S/M | M | S/M | M | — | P | S | S |
| AI | S | M | P | P | P | — | — | — | M | S |
| Data | S | M | M | P | P | — | — | — | S/M | S |
| Security | S | M | M | P | S/M | M | P | — | S/M | S |
| Privacy | S | M/P | M/P | P | P | — | P | — | P | S |
| QA / verification | S | M/S | S | S | S | S | M | M | S | S |
| Ops / reliability | S | M | M | P | S/M | M | — | P | S | S |
| Cost / FinOps | S | M | P | — | P | — | — | — | M | S |
| Implementation | M | S | S | S | S | S | — | S | S | S |

### 4.1 What the matrix means

No “S” in a tool column means the tool guarantees completeness. It means the capability is explicitly represented in that tool’s current workflow.

The **composite** reaches strong coverage only because:

- the Vitreum gate is mandatory and cross-discipline;
- unknowns remain explicit;
- standards/control catalogs drive the sweep;
- each downstream artifact must retain traceability;
- no individual framework is allowed to silently declare an omitted discipline “not applicable.”

### 4.2 Challenger delta matrix

This second matrix exists to show where the newly audited challengers are genuinely additive rather than hiding them in prose.

| Discipline | MetaGPT | GSD Pi | ChatDev 2.0 / legacy v1 | cc-sdd | SpecDD |
|---|---:|---:|---:|---:|---:|
| Business / opportunity | M | P | M/P | P | — |
| Product | M | M | M | M | P |
| UX research | P | P | P | P | — |
| UX / interaction | P | P | P | P | P |
| UI / visual system | P | P | P | — | — |
| Requirements | S/M | M | M | S | S |
| Architecture | S/M | M | M | S/M | M |
| AI | P | P | P | P | — |
| Data | P | P | P | P | — |
| Security | P | M/P | P | M/P | P |
| Privacy | — | — | — | — | — |
| QA / verification | M | S | M | S | M |
| Ops / reliability | P | M | P | M/P | P |
| Cost / FinOps | — | — | — | — | — |
| Implementation | S | S | S | S | M |

The pattern is consistent: these challengers are strongest **after** product intent is already shaped. None provides stronger first-class coverage of Business + UX research + Privacy + AI/Data governance + Cost + Operations than the proposed standards/BMAD/Vitreum combination.

---

## 5. Candidate-by-candidate audit

## 5.1 BMAD — retain as primary multidisciplinary discovery engine

### Verified strengths

The current BMAD Skills are materially stronger than the older “persona templates” impression of BMAD.

#### `bmad-forge-idea`

The audited Skill explicitly:

- pressure-tests half-formed ideas;
- challenges contradictions and weak assumptions;
- refuses vague terms;
- distinguishes user/buyer/payer instead of collapsing them;
- tells the agent to find discoverable answers itself;
- uses existing project files as evidence rather than accepting summaries;
- records decisions, assumptions, cracks, rejected ideas and locks;
- supports adversarial persona shifts;
- can end with an idea killed rather than always progressing to build.

This directly supports unknown-unknown discovery.

#### `bmad-deep-recon`

This is one of the strongest findings in the audit.

The Skill states, in substance:

- do not conclude from training data alone;
- retrieved/imported evidence is required for conclusions;
- project context may shape what to ask but is not external evidence;
- unsupported claims remain unverified beliefs/assumptions;
- freshness is part of truth;
- built-in research packs include market, domain, technical, competitive, user-voice and academic literature.

This strongly matches Vitreum’s evidence requirements.

#### `bmad-product-brief`

The Skill explicitly pushes on:

- what the founder may have forgotten;
- source materials before questioning;
- full-picture brain dump before premature detail;
- current web research;
- assumptions;
- product/domain stakes.

#### `bmad-prd`

Important verified behaviors:

- “elicitation, not direction”;
- no silent MVP/phase authorship;
- assumptions are tagged;
- open-ended “concern scan” includes compliance, integrations, operational SLAs, monetization and data governance;
- user journeys are grounded in named actors;
- phase-blocking unknowns are surfaced instead of hidden.

#### `bmad-ux`

The current Skill has two explicit peer contracts:

- `DESIGN.md`: visual identity;
- `EXPERIENCE.md`: information architecture, behavior, states, interactions, accessibility and journeys.

It also includes:

- accessibility floor;
- state patterns;
- key flows;
- concern scans for accessibility, i18n, dark mode, offline, notification and input modes;
- optional validation lenses.

#### `bmad-architecture`

Verified controls include:

- coaching by default;
- major structural choices shown to the user rather than silently selected;
- decisions, constraints, versions, assumptions and questions in an append-only memlog;
- “no placeholders; never invent to fill a gap”;
- every structural dimension must be decided, deferred or explicit as an open question;
- operations/environment is specifically called out as a dimension that cannot silently disappear.

#### `bmad-spec`

Current BMAD now includes a serious canonical-spec mechanism:

- five-field kernel: Why / Capabilities / Constraints / Non-goals / Success signal;
- stable CAP IDs;
- companion artifacts for load-bearing content;
- assumption/open-question tracking;
- self-validation;
- source-claim preservation;
- explicit prohibition on silently inventing content to make the spec look complete.

### Weaknesses

BMAD does **not** itself make its outputs conform to ISO/NIST/OWASP/WCAG. It is a workflow engine, not the standards authority.

Its role-specific concern scans are open and powerful, but an optional concern scan is still not a deterministic coverage guarantee.

### Decision

**Retain BMAD in the core hypothesis**, but use it as the multidisciplinary discovery/elicitation/research layer, not as the standards authority.

---

## 5.2 GitHub Spec Kit — retain selectively, not as a second whole-product PM system

### Verified unique strengths

The current official `assess` extension has a strong evidence pipeline:

```text
intake → research → define → shape → decide
```

The audited source requires:

- evidence for and against the idea;
- user/demand evidence;
- prior art;
- market/context evidence;
- relevant metrics and constraints;
- source/confidence tags;
- unsourced statements marked `ASSUMPTION`;
- unknowns marked `NEEDS CLARIFICATION`;
- problem definition before solution shaping;
- goals/non-goals/success metrics;
- cost of inaction;
- adequate evidence before a `go` outcome.

This is an excellent independent product-investment/evidence gate.

The core Spec Kit workflow also provides useful engineering discipline:

- `clarify` scans unresolved categories including scale, accessibility/i18n, observability, security/privacy and protocol/versioning;
- `checklist` can generate domain-specific requirements-quality checklists and explicitly searches for gaps, ambiguity, conflict and assumptions;
- `analyze` maps requirements and acceptance intent against plans/tasks;
- `converge` can compare implemented behavior against the intent inventory.

### Material negative finding

The default `specify` prompt allows a limited number of `NEEDS CLARIFICATION` markers and tells the agent to use reasonable defaults/informed guesses for other details, documenting them as assumptions.

That is not automatically unsafe because the assumptions are supposed to be documented. However, it does **not** satisfy Vitreum’s bar if a binding commercial, product, security, privacy, provider or architecture fact can be inferred and then disappear into prose.

Therefore:

- no Spec Kit inferred value may become a binding product fact unless it is explicitly tagged as an assumption or confirmed;
- high-impact unknowns must remain questions/blockers;
- the Vitreum gate must audit the resulting spec before it is implementation-authoritative.

### Duplication risk

Running:

```text
BMAD product brief
BMAD PRD
BMAD bmad-spec
Spec Kit specify
OpenSpec proposal/spec
Shrimp tasks
```

for the same scope would be bureaucratic and create multiple truth stores.

### Decision

**Retain Spec Kit, but selectively.**

Recommended default:

- use `assess` when a product bet needs external evidence;
- use `specify/clarify/checklist/plan` for an implementation slice;
- do not create a parallel whole-product canonical store if BMAD/Vitreum already own the upstream product truth;
- if Spec Kit tasks are generated, they must not supersede Shrimp’s task-state authority.

---

## 5.3 OpenSpec — credible alternative, not default core

### Verified strengths

The current OpenSpec Skills are well-designed for change management.

`openspec-propose` explicitly:

- clarifies material ambiguity;
- records minor assumptions;
- grounds changes in existing code;
- distinguishes observed behavior, assumptions and proposed additions;
- surfaces conflicts instead of silently deciding;
- creates proposal/specs/design/tasks.

`openspec-verify-change` checks:

- completeness;
- requirement implementation mapping;
- scenario coverage;
- design adherence;
- code-pattern coherence;
- missing evidence as “not verified,” not a false pass.

### Weaknesses relative to this goal

OpenSpec does not have first-class:

- market research;
- user demand evidence;
- business model discovery;
- broad UX research;
- privacy lifecycle;
- AI/data lifecycle;
- cost modeling.

Those concerns can be added to its specs, but the framework does not proactively guarantee them.

### Integration finding

OpenSpec currently has first-party CLI and first-party Skills for Codex/`.agents`. A first-party MCP is not the primary supported path; community wrappers are not needed.

OpenSpec also has anonymous command/version telemetry enabled by default unless disabled. The documentation says arguments, paths and content are not sent, and `OPENSPEC_TELEMETRY=0` or `DO_NOT_TRACK=1` disables it.

### Decision

**Do not put OpenSpec in the default core while Spec Kit + Shrimp already exist.**

Keep it as a credible alternative if the project later prefers OpenSpec’s delta/change lifecycle over Spec Kit. Do not run both by default.

---

## 5.4 gstack — high-quality adversarial reviewer, not product authority

Current gstack presents 23 specialist workflows including CEO/product, designer, engineering manager, QA, security and release roles.

It is:

- MIT;
- large and actively visible;
- especially strong for design review, browser QA, security review and release review.

But:

- it is strongly opinionated around a coding/review workflow;
- it does not provide the same evidence firewall as BMAD deep-recon / Spec Kit assess;
- it is not a requirements-engineering or standards-conformance system;
- it overlaps Developer’s engineering verification and BMAD’s multidisciplinary review.

**Decision:** optional red-team/review inspiration, not mandatory core.

---

## 5.5 Superpowers — excellent engineering methodology, too overlapping for core

The current official repository has Codex plugin metadata and MIT licensing.

Strengths:

- brainstorming before implementation;
- explicit alternatives/tradeoffs;
- implementation planning;
- TDD;
- systematic debugging;
- code review;
- disciplined branch completion.

Weaknesses for this problem:

- no broad Business/Privacy/AI/Data/Cost discovery;
- no standards mapping;
- substantial overlap with Developer’s `engineering-workflow`, LSP, GitNexus and verification obligations.

**Decision:** not default core. Consider only if Developer’s implementation discipline is later proven insufficient.

---

## 5.6 Agent OS — useful standards/spec shaper, but narrower

Agent OS is MIT and focuses on:

- discovering codebase standards;
- deploying standards;
- shaping specs;
- indexing codebase standards.

It is useful for codebase consistency but is not a full multidisciplinary product discovery system.

**Decision:** not default core.

---

### 5.6.1 MetaGPT — serious software-company automation challenger, not the discovery authority

MetaGPT is a credible challenger because the official project explicitly turns a one-line requirement into user stories, competitive analysis, requirements, data structures, APIs and other software artifacts using product-manager, architect, project-manager and engineer roles.

Strengths:

- MIT;
- large and established project;
- explicit multidisciplinary software-delivery roles;
- unusually strong end-to-end automation from idea to implementation.

Why it does not win this selection:

- the role simulation is not itself an authoritative evidence or standards framework;
- it does not provide the same external-evidence firewall verified in BMAD Deep Recon / Spec Kit Assess;
- no equivalent mandatory Privacy / secure-SDLC / AI-risk / service-operations / cost-completeness gate was found;
- its multi-agent software-company runtime duplicates orchestration responsibilities already intentionally kept simple in Developer/Vitreum;
- using it as another planning/execution authority would violate the one-authority-per-concern rule.

**Decision:** reject as default core; retain as a benchmark for how much automation a future Vitreum workflow may safely offer after requirements are authoritative.

### 5.6.2 GSD Pi — strong autonomous engineering loop, direct authority conflict

GSD Pi is a local-first coding agent that plans, implements, verifies and tracks project work, storing project requirements, decisions, plans and validation evidence under its own project memory and decomposing work into milestones, slices and tasks.

That is useful engineering automation, but it conflicts directly with:

- Shrimp as the sole implementation task-state authority;
- Developer as the engineering/runtime authority;
- the requirement to avoid duplicate project memory and planning state.

**Decision:** not core. Its context-engineering ideas are worth learning from, but adopting the runtime would add more authority than capability.

### 5.6.3 ChatDev 2.0 / legacy ChatDev — orchestration platform, not a standards-grounded methodology

ChatDev 2.0 has moved from the original virtual software company into DevAll, a general zero-code multi-agent orchestration platform. The legacy v1 software-company flow still demonstrates role-based CEO/CTO/programmer planning, coding, review and testing.

Important license distinction:

- the current 2.0 source declares Apache-2.0;
- legacy ChatDev research materials have historically included datasets under CC BY-NC, so no legacy corpus/model/data should be imported into a commercial workflow without an artifact-specific license audit.

**Decision:** not core. It provides orchestration machinery, not stronger whole-product evidence, standards mapping or traceability discipline.

### 5.6.4 cc-sdd — strong boundary-first SDD, but downstream and duplicative

cc-sdd is one of the stronger newly audited alternatives. Its current workflow explicitly treats specs as delivery/revalidation units, distinguishes specification boundaries from implementation design, supports discovery, requirements, design, tasks, implementation and validation, and recommends human approval gates for production work.

It is also actively maintained and MIT licensed.

However:

- it owns requirements, design, task and implementation/status artifacts;
- its long-running autonomy is centered around its own task harness;
- adopting it alongside Spec Kit + Shrimp would recreate the duplicate-authority problem;
- its broadest strengths begin after product discovery, not before it.

**Decision:** credible alternative to the downstream Spec Kit slice workflow, not an additional mandatory layer. If a future pilot shows cc-sdd materially outperforms Spec Kit for boundary-heavy changes, compare them head-to-head and choose one.

### 5.6.5 SpecDD — elegant local contracts, currently too narrow/young

SpecDD keeps small human-readable specifications close to the code and makes intent, architecture, boundaries, constraints, dependencies, completion criteria and optional local tasks explicit.

That is a useful anti-drift pattern, but the current project is much younger/smaller than Spec Kit/OpenSpec and has no demonstrated whole-product discovery advantage.

**Decision:** not core. Revisit only if co-located executable/local specifications become a proven need that the selected stack cannot meet simply.

---

## 5.7 Penpot / Figma design-surface decision — current owner decision excludes Figma; Penpot remains conditional preferred durable canvas

**Current owner decision supersedes the earlier candidate framing in this historical audit:** do not introduce Figma into Vitreum's baseline unless the owner explicitly revisits the decision. The deciding concern is free-tier/workflow suitability and cost discipline, not proprietary status alone. Penpot is optional rather than mandatory: use it only if a durable owner-controlled visual design source-of-truth is actually needed.

Penpot is currently the strongest open/self-hosted fit because:

- Penpot itself is open source;
- its design model is suitable for reusable components/tokens;
- there is an official Penpot MCP;
- the former standalone official MCP repository was archived after its contents were integrated into the main Penpot repository;
- current official docs support both remote and local MCP modes;
- local MCP can be launched with the Penpot MCP package and connected to an MCP client.

Important operational behavior:

- the Penpot plugin must be open/connected for the MCP session;
- local MCP is the safest zero-lock-in route;
- version matching between Penpot and the MCP package must be respected.

**Current decision:** keep Penpot as the preferred free/open durable design surface **only when a persistent canvas is needed**. Figma is excluded from the current baseline by owner decision because the free-tier/workflow fit is insufficient; do not spend further evaluation effort on it unless that owner decision changes. Active UX/design assistance uses the enabled Stitch + Impeccable + UI/UX Pro Max + Build Web Apps capabilities and must still pass rendered usability/accessibility verification.

---

## 5.8 axe-core — retain for automated accessibility evidence, never as the only accessibility test

axe-core is:

- open source;
- MPL-2.0;
- actively maintained;
- designed for automated web accessibility testing.

Automated accessibility cannot prove complete WCAG conformance. Therefore the UX gate must combine:

- axe-core automation;
- keyboard/focus/manual checks;
- screen-reader-relevant semantics where applicable;
- manual flow/usability evaluation;
- explicit WCAG success-criteria mapping.

**Decision:** core validation tool for web UI, but only one layer of accessibility evidence.

---

## 5.9 OWASP Threat Dragon — optional high-risk tool

OWASP Threat Dragon is:

- free/open source;
- Apache-2.0;
- OWASP Production status;
- supports multiple threat-modeling methods including STRIDE and LINDDUN.

It is useful when a dataflow/system-threat model materially improves understanding.

It should **not** be mandatory for every small feature. A Markdown threat model may be sufficient for bounded changes.

**Decision:** risk-triggered tool, not always-on bureaucracy.

---

## 5.10 Community MCP wrappers — audit outcome

### BMAD wrapper

A community BMAD MCP wrapper exists, but BMAD already provides official Skills and an official Codex plugin path.

Risks of adding the wrapper:

- extra version surface;
- extra interpretation layer;
- smaller maintenance base;
- potential drift from official workflows.

**Decision:** reject as default authority.

### Spec Kit wrappers

Third-party MCP wrappers exist, but official Spec Kit already provides CLI/Skills. The official experimental MCP surface observed in the current repository is not yet a complete replacement for the CLI/Skills workflow.

**Decision:** use official CLI/Skills, not third-party MCP.

### OpenSpec wrappers

OpenSpec’s first-party path is CLI + generated Skills. Community MCPs add no proven whole-product advantage.

**Decision:** do not add a wrapper.

---

## 6. Standards mapping

### 6.1 Critical licensing caveat

“Standards-grounded” and “completely free/open-source” are compatible only if carefully defined.

Many ISO/IEC/IEEE normative standards are copyrighted and paid. Therefore a zero-cost/open-source workflow must **not**:

- redistribute paid ISO text;
- pretend public abstracts are the full normative requirements;
- claim formal ISO conformance/certification merely because a checklist is “inspired by” a standard.

The practical zero-cost model is:

1. use public metadata/abstracts to map lifecycle responsibilities;
2. use freely accessible standards/control catalogs such as NIST, OWASP and W3C for executable detailed controls;
3. preserve ISO cross-references;
4. state “aligned/mapped to” rather than “conformant/certified” unless the normative standard has actually been obtained and assessed.

WCAG is a notable exception: WCAG 2.2 is freely available from W3C and has also been approved as ISO/IEC 40500:2025.

ISO/IEC 29100:2024 is also currently listed by ISO at CHF 0.

### 6.2 Standards/control map

| Standard / framework | Current version/status used in this research | Primary coverage in the method | Concrete artifact/gate |
|---|---|---|---|
| ISO/IEC/IEEE 15288 | 2023 | whole system lifecycle, stakeholder needs, transition/operation/support/retirement | whole-product lifecycle coverage gate |
| ISO/IEC/IEEE 12207 | **2026** — replaces 2017 | software lifecycle: acquisition, supply, development, operation, maintenance, support, disposal | lifecycle/release/ops/support checklist |
| ISO/IEC/IEEE 29148 | 2018, confirmed current in 2024; DIS replacement pending | requirements engineering, stakeholder/system/software requirements, traceability | requirements contract + traceability ledger |
| ISO/IEC/IEEE 42010 | 2022 | architecture description, stakeholders, concerns, viewpoints | architecture spine + ADR/decision links |
| ISO 9241-210 | 2019, confirmed current in 2025 | human-centred design lifecycle | UX research / usability evidence |
| ISO/IEC 25010 | 2023 | product quality model | quality-attribute requirement sweep |
| ISO/IEC 25030 | 2019, confirmed current in 2025 | quality requirements | measurable quality requirements |
| ISO/IEC 25040 | 2024 | quality evaluation process | verification/evaluation plan |
| ISO/IEC/IEEE 29119 series | current series | software testing processes, documentation, techniques | QA/test strategy + evidence |
| NIST AI RMF | AI RMF 1.0; revision activity must be monitored | Govern / Map / Measure / Manage AI risk | AI risk register + eval plan |
| NIST AI 600-1 | GenAI Profile, 2024 | GenAI-specific AI RMF guidance | GenAI risk/evaluation checklist |
| ISO/IEC 42001 | 2023 | AI management system | AI governance responsibility / evidence |
| ISO/IEC 23894 | 2023 | AI risk management | AI risk identification/treatment |
| ISO/IEC 5338 | 2023 | AI lifecycle processes | AI lifecycle gate |
| ISO/IEC 25059 | 2023; replacement work should be watched | AI system quality model | AI quality attributes |
| ISO/IEC 5259 family | parts updated 2024–2026 | data quality and data-quality governance for analytics/ML | data quality profile + dataset evidence |
| NIST SSDF SP 800-218 | v1.1 | secure SDLC | secure-development gate |
| NIST CSF | 2.0 | cyber governance, protection, detection, response, recovery | security/ops readiness |
| OWASP ASVS | stable 5.0.0 | application security verification requirements | application-security requirement checklist |
| OWASP Top 10 | 2025 | critical web app risk awareness | security threat/risk sweep |
| OWASP SAMM | 2.2.0 | software assurance maturity | process-level security maturity, used proportionally |
| OWASP GenAI Security Project | **2026 LLM Top 10** + Agentic Top 10 + **Agent Control Standard (ACS), 2026** | prompt injection, excessive agency, agent/tool misuse, identity/governance/testing and runtime agent control | AI security threat sweep + runtime agent-control review where agentic execution exists |
| ISO/IEC 29100 | 2024 | privacy framework, actors, principles, safeguards | privacy actor/data-purpose inventory |
| ISO/IEC 27701 | 2025 | privacy information management system | privacy governance/accountability map |
| NIST Privacy Framework | **PF 1.0 is the stable baseline; PF 1.1 remains Initial Public Draft and final is pending as of 2026-10-04** | privacy risk management | privacy risk/profile artifact |
| WCAG | 2.2 | accessible web content | accessibility acceptance criteria |
| ISO/IEC 40500 | 2025 | ISO publication of WCAG 2.2 | same accessibility baseline |
| WAI-ARIA / APG | current web guidance | semantic interaction patterns | component/interaction acceptance |
| BPMN | 2.0.2 | process modeling | business/operational process views where useful |
| C4 | current open modeling convention | architecture communication | context/container/component views where useful |

### 6.3 Standards do not imply automatic artifact proliferation

A standard reference becomes mandatory output only when it changes a design, risk, acceptance criterion or evidence obligation.

For example:

- 15288 does not mean “write every 15288 document”;
- 29119 does not mean “create enterprise test paperwork”;
- 42001 does not mean “pretend a solo startup has a certification management system”;
- SAMM does not mean “maximize maturity.”

The method must extract the **minimum sufficient control/evidence** appropriate to product risk.

### 6.4 Minimal risk-triggered executable standards sweep

This is the small executable subset requested by the freeze criteria. It is a **concern trigger**, not a demand to create one document per line.

| Trigger | Minimum question that must be answered | Evidence/control source |
|---|---|---|
| New product/capability | Who has the problem, what outcome changes, what evidence supports/contradicts it? | Vitreum + BMAD/Assess; 15288 lifecycle framing |
| Human-facing workflow | What user/task evidence, states, recovery, usability and accessibility acceptance apply? | ISO 9241-210 mapping; WCAG 2.2 / WAI guidance |
| New/changed requirement | Is the source, assumption/open question, measurable acceptance and downstream trace link explicit? | 29148 mapping |
| Architecture boundary | What owns truth/state, what fails, how does it recover, and which quality scenario governs the tradeoff? | 42010 + 25010/25030 mapping |
| AI/model/agent/retrieval | What data/provenance/eval risks exist, what may the AI do, and how is behavior measured/controlled? | NIST AI RMF / AI 600-1; ISO 23894/5338 mapping; OWASP GenAI/ACS |
| Data used for AI/analytics | What quality, provenance, isolation, freshness, correction and lifecycle properties are required? | ISO 5259 family mapping + project evidence |
| Authentication/authorization or exposed app surface | What identity, permission, input/output and application-security requirements apply? | OWASP ASVS / Top 10 |
| Software/dependency/release change | How are provenance, secrets, vulnerabilities, build/release integrity and patching handled? | NIST SSDF + OWASP SAMM |
| Personal/customer data | What data, purpose, role, disclosure, retention/deletion and privacy-risk obligations apply? | ISO 29100/27701 mapping + NIST PF 1.0 |
| Stateful/external production dependency | How is it observed, supported, recovered, migrated/rolled back and exited/replaced? | 12207/15288 mapping + CSF 2.0 |
| Paid/usage-sensitive capability | What product-unit cost and failure/cost exposure changes? | Vitreum GAP-028 + owner/provider evidence |
| Implementation begins | Can the accepted intent be traced to Shrimp task(s), code/config and falsifiable test/eval evidence without another task store? | Vitreum traceability + Developer verification |

If a trigger is irrelevant, mark it not applicable with a reason. If relevant evidence is missing, keep it open; do not invent a default to make the checklist pass.

---

## 7. Anti-invention / evidence contract

This contract is necessary because no LLM workflow is safe merely because its README says “clarify.”

Every material statement in a discovery/requirements artifact must be distinguishable as one of:

1. **Founder decision** — an explicit business/product choice.
2. **Project fact** — observed in repository/config/runtime evidence.
3. **External fact** — supported by current authoritative external evidence.
4. **Derived analysis** — a conclusion whose input facts and reasoning are visible.
5. **Assumption** — provisional, explicit, with impact and validation path.
6. **Open question** — unresolved and intentionally blocking/deferred.
7. **Non-applicable concern** — explicitly evaluated and rejected with reason.

Rules:

- A high-impact unknown must not be replaced by a “reasonable default.”
- A low-impact default is permitted only when explicitly labeled and easy to reverse.
- Conflicting sources are not silently reconciled.
- Provider/product limits require provider/product evidence.
- “Not mentioned” is not equivalent to “not required.”
- Every risk-relevant deferral gets an owner or revisit condition.
- Any implementation slice must link back to its product capability and acceptance evidence.

This policy is the necessary guard around Spec Kit’s default assumption behavior and around any future framework that tries to “complete” a template.

---

## 8. Traceability model

The recommended traceability chain is:

```text
Evidence / Founder decision
    ↓
Opportunity / problem
    ↓
Product capability
    ↓
UX / quality / security / privacy requirement
    ↓
System / software requirement
    ↓
Architecture decision or explicit no-decision
    ↓
Implementation slice
    ↓
Shrimp task(s)
    ↓
Code / config / migration
    ↓
Test / eval / accessibility / security / operational evidence
    ↓
Release evidence
    ↓
Production outcome / learning
```

### 8.1 Stable IDs

The exact schema should remain minimal, but the chain needs stable identifiers.

Suggested families for later implementation:

- `EVD-` — evidence item
- `CAP-` — product capability
- `REQ-` — requirement
- `QAR-` — quality-attribute requirement
- `ADR-` — architecture decision
- existing `GAP-` — Vitreum gap/risk
- `TSK-` or Shrimp-native task ID — execution work
- `TST-` / `EVAL-` — verification evidence

No new ID family should be introduced if an existing authoritative artifact already provides stable IDs.

---

## 9. Solo-founder complexity / bureaucracy analysis

### 9.1 Main bureaucracy hazard

The largest process risk is **duplicate authorities**, not missing tools.

A naive stack could create:

- BMAD brief
- BMAD PRD
- BMAD spec
- Spec Kit assessment
- Spec Kit spec
- Spec Kit plan
- Spec Kit tasks
- OpenSpec proposal
- OpenSpec spec
- OpenSpec design
- OpenSpec tasks
- Shrimp tasks
- separate architecture docs
- separate QA docs

That would make the founder maintain the process rather than the product.

### 9.2 Rule: one authority per concern

Recommended authority model:

| Concern | Authority |
|---|---|
| Founder business/product decisions | founder-confirmed BMAD/Vitreum artifact |
| External research evidence | BMAD Deep Recon / Spec Kit Assess evidence artifact |
| Whole-product gaps/risks | Vitreum Gap/Risk process |
| UX interaction contract | BMAD UX + Penpot artifact |
| Architecture decisions | Vitreum/BMAD architecture artifact + ADR links |
| Implementation-slice requirements | Spec Kit feature spec, linked upstream |
| Implementation task state | **Shrimp only** |
| Code truth | repository |
| Code topology/impact evidence | GitNexus + LSP when available |
| Engineering verification | Developer engineering-workflow + tests/evidence |
| Accessibility evidence | axe + manual WCAG/usability checks |
| Security requirement catalog | ASVS / SSDF / OWASP risk models |
| AI risk/eval | NIST AI RMF + Vitreum AI evaluation artifacts |

### 9.3 Proportional workflow tiers

#### Tier 0 — trivial/reversible maintenance

Use:

- existing requirement/acceptance evidence;
- Developer;
- direct tests;
- Shrimp only if task tracking is useful.

Do not run full discovery.

#### Tier 1 — bounded feature

Use:

- short BMAD forge/product clarification if needed;
- Vitreum cross-discipline concern sweep;
- Spec Kit specify/clarify/checklist;
- UX/security/privacy/ops checks only where triggered;
- Shrimp;
- Developer verification.

#### Tier 2 — new product capability or cross-cutting change

Use:

- BMAD forge/deep-recon as needed;
- Product Brief / PRD;
- UX;
- architecture;
- mandatory Whole-Product Completeness Gate;
- Spec Kit assessment when external evidence matters;
- Spec Kit implementation slice;
- Penpot/a11y where UI exists;
- threat/privacy/data/ops/cost artifacts as triggered;
- Shrimp + Developer.

#### Tier 3 — high-risk AI/security/privacy/financial/provider change

Tier 2 plus:

- explicit threat model;
- ASVS/SSDF;
- OWASP GenAI/Agentic threats;
- NIST AI RMF;
- privacy/data inventory;
- failure/recovery/incident evidence;
- cost exposure;
- rollback/recovery proof;
- independent adversarial verification.

The tier is based on consequence/reversibility/cross-cutting impact, not arbitrary file count or effort thresholds.

---

## 10. Exact integration path with Developer

### 10.1 Developer behavior verified from its current source

The current Developer Runner does **not** automatically load arbitrary repository `.agents/skills` through its native `load_skill` tool.

Verified current behavior:

- `runtime.json` is the project/server/skill configuration authority.
- native `load_skill` reads from the Runner configuration’s `skills/<skill>/SKILL.md`.
- a non-core Skill must be enabled in the project’s skill membership.
- the active Runner process was observed with configuration directory:
  `/root/.config/repository-runtime/instances/developer`
- therefore its current optional-skill store is:
  `/root/.config/repository-runtime/instances/developer/skills/<skill>/SKILL.md`

This was verified against the current Developer source, not guessed.

The project currently does **not** have BMAD, Spec Kit or OpenSpec enabled as Developer optional Skills; test calls to `load_skill` returned “not enabled for this project.”

### 10.2 Minimal integration principle

Do not add an MCP wrapper merely to make a Skill callable.

Preferred deployment pattern:

1. use the project’s **official** installer/CLI to obtain the official Skill files;
2. keep those Skill files version-pinned/updateable;
3. expose the exact official Skill directory to Developer’s native skill store;
4. enable the Skill name for this project in `runtime.json`;
5. call it through native `load_skill`.

This is a deployment adaptation, not a new reasoning/runtime layer.

### 10.3 BMAD

Official acquisition path verified in upstream README:

```bash
npx skills add bmad-code-org/BMAD-METHOD
```

The official repository also documents named Skill installation and an official Codex plugin marketplace.

For Vitreum, do **not** install every BMAD Skill blindly.

Candidate minimum set:

- `bmad`
- `bmod-core-tools`
- `bmod-method`
- `bmad-forge-idea`
- `bmad-deep-recon`
- `bmad-product-brief`
- `bmad-prd`
- `bmad-ux`
- `bmad-architecture`
- `bmad-advanced-elicitation`
- optionally `bmad-spec` only if it is selected as a canonical spec layer

The official BMAD `bmad setup` step can then create/refresh its project state.

No BMAD installation was performed during this research.

### 10.4 Spec Kit

Official Spec Kit supports a Generic integration specifically for agents that are not one of its preconfigured targets.

Verified form:

```bash
specify integration install generic \
  --integration-options="--commands-dir <project-relative-dir> --skills"
```

or the equivalent generic integration during project initialization.

That produces `speckit-<name>/SKILL.md` directories.

For Developer, the later integration should:

1. generate official skills in a project-relative staging directory;
2. expose those exact directories to Developer’s native skill store;
3. enable the relevant names for `goose-video-studio`;
4. prefer only the required subset rather than the full catalog.

Candidate subset:

- assess intake/research/define/shape/decide
- specify
- clarify
- checklist
- plan
- analyze/converge only if their artifact/task assumptions fit the chosen authority model

The official experimental Spec Kit MCP should **not** replace this today because its current surface is not the full workflow.

### 10.5 OpenSpec

If OpenSpec is selected later as an alternative change layer, use its first-party CLI/Skills.

The official CLI installs Skills for Codex/`.agents` targets. No community MCP is needed.

OpenSpec is not proposed for default installation now.

### 10.6 Penpot MCP

Current first-party Penpot documentation supports:

- hosted remote MCP; and
- local MCP.

For the strict open-source/self-host path, use self-hosted Penpot plus the matching official MCP version.

Current docs show local launch using the official package form:

```bash
npx -y @penpot/mcp@<matching-version>
```

Developer can host a configured child MCP server; therefore Penpot should be added as a child MCP only when the UX workflow actually needs live design-file access.

Do not keep a design MCP permanently enabled if it adds no value to the current task.

### 10.7 Engineering-workbench boundary: GitNexus

GitNexus belongs here only because this research includes the final handoff from product definition to implementation against the existing repository.

Its role is narrow:

- inspect codebase structure/relationships;
- support impact analysis and repository understanding;
- help the engineering agent make safer implementation decisions.

It is **not**:

- a Vitreum bounded context;
- a runtime dependency;
- a customer-facing capability;
- a product-discovery methodology;
- a source of product requirements;
- something Vitreum sells or embeds.

On 2026-10-04 the repository was indexed with the official GitNexus CLI and live graph queries resolved the current repository. Freshness can drift while these research documents are being edited; that is an engineering-maintenance detail, not a product-methodology decision.

**OWNER_DECISION — 2026-10-04:** GitNexus remains fully acceptable for this project's internal/noncommercial engineering use. Its noncommercial license is not considered a blocker for this workflow. Do not introduce replacement tooling merely to satisfy a commercial-redistribution criterion that is outside the intended use.

---

## 11. Non-destructive Vitreum pilot

### 11.1 Inputs

The pilot used the current contents of:

- `PRODUCT_DISCOVERY_STANDARDS_AND_TOOLING_RESEARCH.md`
- `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md`
- `VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md`
- `VITREUM_PRODUCT_GAP_REGISTER.md`
- `VITREUM_ARCHITECTURE_DISCOVERY_HANDOFF.md`

The existing gap register contains GAP-001 through GAP-037.

### 11.2 Pilot method

The pilot did not install BMAD/Spec Kit/OpenSpec into the project and did not edit any authority document.

Instead it applied the **actual current upstream workflow contracts** from the pinned repositories as independent review lenses:

1. BMAD forge/deep-recon/product/PRD/UX/architecture concern scans.
2. Spec Kit assess evidence/problem/decision requirements.
3. Spec Kit clarify/checklist requirements-quality lenses.
4. OpenSpec ambiguity/scenario/verification rules.
5. Standards lifecycle/quality/security/privacy/accessibility sweeps.
6. Comparison against every existing GAP-001..GAP-037 to avoid counting a renamed duplicate as a “new discovery.”

### 11.3 Pilot result

The current architecture/gap work is strong on AI, knowledge, conversation, booking, provider execution, orchestration, media, eventing, tenant isolation, model evaluation, cost units and provider failures.

However the broader product-development stack surfaced several concerns that are **not explicit first-class GAP entries** today.

They fall into two groups:

- clearly new gap candidates;
- broader requirements that may be better modeled as expansions/cross-cutting gates rather than new GAP numbers.

No GAP numbers are assigned in this pilot.

---

## 12. Clearly new gap candidates discovered by the pilot

### PILOT-GAP-A — Customer / Problem / Demand Evidence

**Why new:** The current docs describe product capabilities and business intent, but the GAP register has no explicit evidence record for:

- who has the problem;
- how severe/frequent it is;
- observed vs stated demand;
- current alternatives/workarounds;
- evidence against the proposed product direction;
- evidence confidence;
- cost of inaction.

**Discovered strongly by:** Spec Kit Assess + BMAD Deep Recon.

**Artifact proposed:** `PRODUCT_EVIDENCE_DOSSIER` or equivalent, not necessarily a new long document.

**Why it matters:** Otherwise architecture can become internally coherent while solving an insufficiently evidenced commercial problem.

---

### PILOT-GAP-B — Product Success / Business Outcome Contract

**Why new:** GAP-023 covers attribution and GAP-028/GAP-029 cover cost/packaging, but there is no explicit product-level definition of:

- customer outcome;
- founder/business outcome;
- activation/value moment;
- measurable success/failure;
- baseline;
- cost of doing nothing.

**Discovered strongly by:** Spec Kit Define/Decide, BMAD Product Brief/PRD.

**Relation to existing gaps:** complements rather than duplicates attribution/cost.

---

### PILOT-GAP-C — UX Research, Usability and Accessibility Acceptance

**Why new:** The research document says these are required, but the GAP register has no first-class requirement for:

- user/task research;
- IA validation;
- error/empty/loading/recovery states;
- keyboard/focus interaction;
- WCAG 2.2 acceptance;
- usability evaluation;
- mobile/responsive interaction behavior where applicable.

**Discovered strongly by:** BMAD UX + ISO 9241-210 + WCAG + axe.

**Artifact proposed:** `EXPERIENCE.md` + measurable accessibility/usability evidence.

---

### PILOT-GAP-D — Requirements Traceability / Change / Assumption Control

**Why new:** The research doc demands traceability, but the product GAP register does not currently define an operational contract for:

- stable requirement/capability IDs;
- source evidence;
- assumptions;
- open questions;
- architecture links;
- task links;
- test/eval evidence;
- change/supersession history.

**Discovered strongly by:** ISO/IEC/IEEE 29148 + BMAD spec/memlog + Spec Kit analysis model.

**Why it matters:** Without it, a correct gap register can still lose intent during implementation.

---

### PILOT-GAP-E — Product Identity / Authentication / Account Lifecycle

**Why new:** Whole-product architecture says Vitreum owns tenant/workspace identity, roles and entitlements, but there is no explicit GAP for:

- sign-up/invite;
- authentication;
- session lifecycle;
- account recovery;
- MFA/passkey/SSO decisions where relevant;
- authorization role model;
- account disable/delete;
- admin/recovery controls;
- security-event behavior.

**Discovered strongly by:** 15288/12207 lifecycle sweep + OWASP ASVS/Top 10.

**Relation to existing gaps:** GAP-020 is AI tool authorization and GAP-022 is tenant isolation; neither is the customer/product identity lifecycle.

---

### PILOT-GAP-F — Secure SDLC / Dependency / Supply-Chain / Vulnerability Management

**Why new:** Existing security gaps focus on AI prompt injection and tenant/tool policy. There is no whole-software lifecycle GAP for:

- dependency provenance;
- vulnerability scanning/triage;
- secret handling;
- security review gates;
- patch/update process;
- build/release integrity;
- software supply-chain risk.

**Discovered strongly by:** NIST SSDF + OWASP Top 10 2025 + OWASP SAMM.

---

### PILOT-GAP-G — Release, Migration, Compatibility and Rollback Contract

**Why new:** Current docs contain runtime/provider recovery concepts but no first-class product/software change lifecycle covering:

- schema/data migration;
- backwards compatibility;
- rollout;
- rollback;
- feature/config migration;
- release evidence;
- recovery from a bad deployment.

**Discovered strongly by:** ISO/IEC/IEEE 12207:2026 + quality/ops sweep.

---

### PILOT-GAP-H — Customer Support / Service Operations

**Why new:** Human escalation in the current architecture is primarily part of customer-facing social conversation/booking execution. It is not the same as operating Vitreum as a commercial service.

Missing explicit service concerns include:

- customer support entry point;
- product/account/billing incident handling;
- operator tooling;
- customer communication;
- support evidence/audit;
- escalation ownership;
- operational handoff.

**Discovered strongly by:** 12207 lifecycle/support processes + whole-product service review.

---

### PILOT-GAP-I — Supplier / External Dependency Register and Exit Strategy

**Why new:** Individual provider gaps exist, especially Zernio and Colab, but no cross-product supplier/dependency artifact answers for every critical external dependency:

- owner;
- supported contract/API;
- data held;
- cost;
- SLA/availability assumptions;
- failure behavior;
- portability/export;
- replacement/exit path;
- legal/privacy role.

**Discovered strongly by:** lifecycle/acquisition-supply view + privacy/security/cost sweep.

**Why it matters:** This prevents each new provider from becoming a one-off architectural blind spot.

---

## 13. Existing gaps that should probably be broadened rather than duplicated

### PILOT-EXPAND-1 — GAP-027 / GAP-031 → Full Privacy Governance

Current retention/deletion and legal/content-rights coverage is necessary but does not yet explicitly cover:

- personal-data inventory;
- purpose;
- controller/processor roles;
- consent/legal basis where applicable;
- data-subject access/export/deletion flows;
- subprocessors;
- cross-border/data-residency constraints;
- privacy incident obligations;
- privacy-by-design review.

Strong triggers:

- ISO/IEC 29100:2024;
- ISO/IEC 27701:2025;
- NIST Privacy Framework.

---

### PILOT-EXPAND-2 — GAP-030 / GAP-019 / GAP-025 → Observability + Incident + Recovery + DR

Existing SLOs/provider-failure/queue recovery are necessary but a commercial operations contract still needs:

- logging/metrics/tracing;
- alerting;
- service health;
- incident detection;
- runbooks;
- backup/restore;
- data recovery;
- RPO/RTO where product consequences justify them;
- disaster recovery validation.

These should not automatically become arbitrary numeric SLOs. Values must derive from business/customer/provider requirements.

---

### PILOT-EXPAND-3 — GAP-023 / GAP-028 / GAP-029 → Business Economics

Current attribution, unit cost and packaging gaps can be extended to cover:

- gross-margin assumptions;
- plan economics;
- cost sensitivity;
- free-tier/provider limits only when evidenced;
- usage-to-value relationship;
- cost anomaly exposure.

No arbitrary commercial target should be invented.

---

### PILOT-EXPAND-4 — Cross-cutting Quality Attribute Baseline

The current gap register contains individual reliability/security/cost concerns, but there is no explicit quality-attribute baseline derived from ISO/IEC 25010 / 25030.

A lightweight quality profile should force each major capability to consider relevant attributes and explicitly mark non-applicable ones.

This is better modeled as a **gate/artifact** than dozens of separate GAPs.

---

## 14. New artifacts discovered beyond the current gap register

The pilot suggests the methodology needs the following artifact classes. These are conceptual roles; they can be merged into existing documents if that reduces bureaucracy.

### 14.1 Evidence dossier

Minimum fields:

- claim/question;
- source;
- date/freshness;
- confidence;
- evidence for;
- evidence against;
- implication;
- assumption/open question.

### 14.2 Stakeholder / actor map

Must distinguish at minimum where relevant:

- founder/business owner;
- buyer/payer;
- product user;
- social-account owner;
- end customer interacting through social DMs/comments;
- operator/support role;
- external provider;
- AI actor/tool boundary.

### 14.3 Product outcome contract

Contains:

- problem;
- customer outcome;
- business outcome;
- baseline;
- success signal;
- non-goals;
- cost of inaction.

### 14.4 Whole-product traceability ledger

Connects:

- evidence;
- capabilities;
- requirements;
- GAPs;
- architecture decisions;
- implementation slices;
- Shrimp task IDs;
- tests/evals;
- production outcomes.

### 14.5 UX/accessibility contract

Can be BMAD `EXPERIENCE.md` plus:

- Penpot reference;
- interaction states;
- WCAG mappings;
- manual/axe evidence;
- usability findings.

### 14.6 Security/privacy/data inventory

A compact shared inventory can cover:

- assets/data;
- trust boundaries;
- purposes;
- privacy roles;
- threats;
- security controls;
- retention/deletion;
- external processors/providers.

### 14.7 Operational readiness pack

Only as needed:

- SLO/SLI rationale;
- observability;
- incident flow;
- backup/restore;
- release/rollback;
- runbooks;
- owner/contact;
- provider failure modes.

### 14.8 Supplier register

One row per critical external dependency.

This is especially important because Vitreum already relies on multiple external providers and may add more.

---

## 15. What each candidate added in the pilot

| Candidate/lens | New value beyond current Vitreum gap register |
|---|---|
| BMAD Forge | systematic challenge of vague actors, assumptions, contradictory business/product intent |
| BMAD Deep Recon | evidence firewall, freshness, market/domain/competitive/user-voice research |
| BMAD Product Brief / PRD | forgotten concerns, monetization/data-governance/service concerns, product outcome framing |
| BMAD UX | IA, state patterns, interaction primitives, accessibility floor, explicit UX contract |
| BMAD Architecture | “decide/defer/open-question every structural dimension,” including operational envelope |
| Spec Kit Assess | evidence against the idea, confidence, cost of inaction, problem-before-solution |
| Spec Kit Clarify/Checklist | missing NFR/security/privacy/a11y/observability/scale dimensions |
| OpenSpec Verify | explicit “not verified” state and scenario/test/design adherence |
| 12207/15288 lifecycle sweep | release, support, maintenance, supplier, retirement/exit concerns |
| NIST SSDF / OWASP | secure SDLC, supply-chain, IAM/application verification gaps |
| ISO 29100 / 27701 / NIST Privacy | broader privacy governance beyond retention |
| 9241-210 / WCAG / axe | usability + accessibility as acceptance evidence, not visual preference |
| 25010/25030/25040 | explicit quality requirements/evaluation instead of ad-hoc NFRs |

This demonstrates that the candidate stack discovers material concerns beyond GAP-001..GAP-037.

### 15.1 Second challenge pass — 2026-10-04

The risk-triggered sweep above was then applied again after adding MetaGPT, GSD Pi, ChatDev, cc-sdd, SpecDD and the current 2026 OWASP agent-control material.

**Result:** the second pass found materially fewer unmodeled concerns than the first pass. It did **not** justify a tenth new top-level pilot GAP.

The new evidence instead strengthens three existing/first-pilot areas:

1. **Agent runtime inspectability and control** — OWASP ACS requires agents to be inspectable/traceable/instrumentable and controllable at runtime. This broadens GAP-020, GAP-021, GAP-018 and PILOT-GAP-F rather than creating a duplicate security gap.
2. **Memory/context as an attack surface** — current OWASP agentic guidance reinforces explicit testing/governance of durable memory, retrieved context and knowledge-update paths. This is already owned by GAP-018, GAP-021, GAP-026 and GAP-034.
3. **Planning/task authority is itself an integration risk** — GSD Pi, cc-sdd and SpecDD each introduce project/task state. That validates the one-authority-per-concern rule; it is a tooling/process risk, not a Vitreum product requirement.

This is positive disconfirming evidence for the first pilot: once the nine new candidates/expansions were surfaced, another independent challenger/standards pass mostly **mapped into existing concerns rather than manufacturing new ones**.

---

## 16. Disconfirming evidence / reasons not to freeze yet

The stack should not be frozen until the following are proven by a second pilot or implementation-free integration test.

### D1 — Developer Skill registration

We have proven how Developer loads optional Skills, but have not yet installed the official BMAD/Spec Kit Skill sets into the Developer Runner.

Need to validate:

- version-pinned official Skill acquisition;
- no broken relative assets/scripts;
- update path;
- no unintended global side effects.

### D2 — BMAD project-state overhead

BMAD has a richer project state/output model.

Need to ensure it does not:

- duplicate authoritative Vitreum docs;
- create excessive output;
- force every task through unnecessary ceremony.

### D3 — Spec Kit authority boundary

Need to prove a constrained Vitreum policy where:

- assumptions remain explicit;
- `NEEDS CLARIFICATION` limits do not hide material unknowns;
- Spec Kit output references upstream capability IDs;
- Shrimp remains task-state authority.

### D4 — Traceability path

Need to demonstrate one real slice:

```text
founder need
→ evidence
→ CAP
→ requirement
→ architecture decision
→ Shrimp task
→ code
→ test/eval evidence
```

without duplicate state.

### D5 — Penpot MCP operational fit

Need to validate:

- local/self-host path;
- current Developer child-MCP connection;
- plugin connection lifecycle;
- whether the UI workflow remains usable for the founder;
- whether exported design evidence can be versioned without making Penpot a hidden source of truth.

### D6 — GitNexus engineering readiness (non-blocking)

Status on 2026-10-04: **ENGINEERING DETAIL — NOT A METHODOLOGY FREEZE BLOCKER.**

The official GitNexus index-only analysis path completed successfully and live graph queries resolve this repository. Any remaining stale signal caused by edits to these research documents should be refreshed once the documents stabilize. This affects engineering-code intelligence only; it does not affect whether the Vitreum discovery methodology is sound.

### D7 — Standards executable subset

Status on 2026-10-04: **PARTIALLY CLOSED.**

Section 6.4 now converts the standards map into a **small risk-triggered checklist**, not a giant compliance document, and the second non-destructive pass in §15.1 demonstrated low artifact proliferation: it produced no new top-level GAP and only broadened existing concerns.

Before freezing the workflow, it should still be exercised on at least one future real bounded capability/change and show that it:

- finds real gaps;
- has low false-positive bureaucracy;
- does not demand irrelevant artifacts.

---

## 17. Current recommendation — selected operating baseline, still revisable by evidence

> **2026-10-05 update:** Developer has since been repaired so the selected BMAD / Spec Kit / UX / Stitch skill baseline is automatically visible in a fresh Vitreum lease, cross-skill Stitch dependencies load, GitNexus readiness is truthful, browser/Stitch/Git/Shrimp are live, and GitHub auth is discoverable. Two minor Developer diagnostics remain for later (`git_auth.configured` projection and irrelevant rust-analyzer workspace noise), but they are not current Vitreum discovery blockers.

> The methodology also gained **Phase 0A Outcome/Domain Effectiveness** and **Phase 0B Product Operating Concept / Capability Composition** after the non-destructive pilot exposed that broad multidisciplinary coverage alone could still miss business-effectiveness, product-variation, pairwise-interface and off-nominal operating questions. See `VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md`.

### Methodology / product-discovery core

1. **Vitreum Whole-Product Completeness / Gap/Risk Gate**
2. **BMAD official Skills** for discovery/research/product/UX/architecture
3. **GitHub Spec Kit official** for evidence-heavy assessment and implementation-slice requirements quality
4. **Stitch + Impeccable + UI/UX Pro Max + Build Web Apps** for active design/implementation assistance; **Penpot** is the preferred free/open durable design canvas only when a persistent owner-controlled canvas/source-of-truth is actually needed
5. **Lighthouse/available automated accessibility evidence + manual WCAG/usability validation**; add axe-core only when it closes a demonstrated automation gap
6. **NIST / OWASP / W3C open control sources**
7. **ISO/IEC/IEEE cross-mapping** without pretending paid normative text is free or automatically satisfied

### Existing engineering execution environment — outside the Vitreum product architecture

- **Shrimp** — sole implementation task-state authority.
- **Developer** — repository/runtime/browser/tool execution.
- **GitNexus + LSP** — codebase understanding and impact analysis while implementing.
- direct tests/evals/security/accessibility/operational evidence — implementation verification.

These engineering tools support the team that builds Vitreum; they are not Vitreum features or runtime dependencies.

### Risk-triggered, not always-on

- OWASP Threat Dragon
- full Spec Kit Assess
- deep BMAD research
- AI RMF/GenAI full risk pass
- privacy PIMS-depth review
- full operational readiness pack
- gstack-style independent review

### Not default core

- OpenSpec, while Spec Kit + Shrimp already fill the overlapping change/task lifecycle
- Superpowers, while Developer already owns engineering discipline
- Agent OS, while BMAD/Vitreum/Developer cover broader needs
- MetaGPT, because its multi-agent software-company runtime adds execution/orchestration authority without stronger whole-product evidence controls
- GSD Pi, because its milestone/slice/task/project-memory model conflicts with Shrimp/Developer authority
- ChatDev 2.0, because it is an orchestration platform rather than the standards-grounded methodology this goal requires
- cc-sdd as an additional layer; it remains a credible **alternative** to Spec Kit for a future head-to-head downstream SDD pilot
- SpecDD, because its local-spec pattern is currently narrower and much less mature than the selected spec candidates
- community BMAD/SpecKit/OpenSpec MCP wrappers
- **Figma is rejected for the current Vitreum baseline by owner decision because its free-tier fit is insufficient for the intended workflow. Do not reintroduce it unless the owner explicitly revisits that decision.**

---

## 18. Freeze criteria

The stack may be frozen only after all of the following are evidenced:

1. A founder can start with an incomplete idea and the workflow surfaces missing Business/Product/UX/Requirements/Architecture/AI/Data/Security/Privacy/QA/Ops/Cost concerns without the founder naming those disciplines.
2. Material unknowns remain visible rather than being silently completed.
3. External claims carry current evidence.
4. One canonical owner exists for each artifact class.
5. Product capabilities are traceable to implementation/test evidence.
6. Shrimp remains the single task-state authority.
7. Developer can load the selected official Skills directly without a community wrapper.
8. The selected design/accessibility workflow is free/very-low-cost for the intended use, operationally reliable and exportable enough for repository evidence; current owner decision excludes Figma and prefers Penpot only when a durable canvas is needed.
9. The process is proportionate: bounded changes do not receive enterprise ceremony.
10. The second pilot finds materially fewer unmodeled concerns than the first.
11. No retained local constraint exists without founder/provider/standard/legal evidence.
12. The founder can understand the unresolved business decisions without having to become a software architect first.
13. Third-party tooling is evaluated against its actual intended use. Internal/noncommercial engineering tools such as GitNexus are not rejected solely because they are not commercially redistributable; customer-facing/runtime dependencies are audited separately.

Until those are proven, this document remains a research result rather than a frozen process.

---

## 19. Reproducible official-source register

Last checked: 2026-10-04.

### Tool/framework sources

- BMAD official repository: https://github.com/bmad-code-org/BMAD-METHOD
- BMAD official Skills source: repository `skills/`
- GitHub Spec Kit official repository: https://github.com/github/spec-kit
- Spec Kit integrations reference: official repository `docs/reference/integrations.md`
- Spec Kit assessment reference: official repository `docs/reference/agentic-assessment.md`
- OpenSpec official repository: https://github.com/Fission-AI/OpenSpec
- Penpot official repository: https://github.com/penpot/penpot
- Penpot official MCP: https://github.com/penpot/penpot/tree/develop/mcp
- axe-core official repository: https://github.com/dequelabs/axe-core
- OWASP Threat Dragon: https://github.com/OWASP/threat-dragon
- gstack official repository: https://github.com/garrytan/gstack
- Superpowers official repository: https://github.com/obra/superpowers
- Agent OS official repository: https://github.com/buildermethods/agent-os
- MetaGPT official repository: https://github.com/FoundationAgents/MetaGPT
- GSD Pi official repository: https://github.com/open-gsd/gsd-pi
- ChatDev official repository: https://github.com/OpenBMB/ChatDev
- cc-sdd official repository: https://github.com/gotalab/cc-sdd
- SpecDD official repository: https://github.com/specdd/specdd
- Shrimp Task Manager official repository: https://github.com/cjo4m06/mcp-shrimp-task-manager
- GitNexus official repository: https://github.com/abhigyanpatwari/GitNexus

### Standards/control sources

- ISO/IEC/IEEE 15288:2023: https://www.iso.org/standard/81702.html
- ISO/IEC/IEEE 12207:2026: https://www.iso.org/standard/90219.html
- ISO/IEC/IEEE 29148:2018: https://www.iso.org/standard/72089.html
- ISO/IEC/IEEE 42010:2022: https://www.iso.org/standard/74393.html
- ISO 9241-210:2019: https://www.iso.org/standard/77520.html
- ISO/IEC 25010:2023: https://www.iso.org/standard/78176.html
- ISO/IEC 25030:2019: https://www.iso.org/standard/72116.html
- ISO/IEC 25040:2024: https://www.iso.org/standard/83467.html
- NIST AI RMF: https://www.nist.gov/itl/ai-risk-management-framework
- NIST GenAI Profile (AI 600-1): https://www.nist.gov/publications/artificial-intelligence-risk-management-framework-generative-artificial-intelligence
- NIST SSDF SP 800-218: https://csrc.nist.gov/pubs/sp/800/218/final
- NIST CSF 2.0: https://www.nist.gov/cyberframework
- NIST Privacy Framework: https://www.nist.gov/privacy-framework
- OWASP ASVS: https://owasp.org/www-project-application-security-verification-standard/
- OWASP Top 10:2025: https://top10.owasp.org/2025/
- OWASP SAMM: https://owasp.org/projects/samm
- OWASP GenAI Security Project: https://genai.owasp.org/
- OWASP Agent Control Standard: https://genai.owasp.org/resource/agent-control-standard-acs/
- NIST Privacy Framework 1.1 status: https://www.nist.gov/privacy-framework/new-projects/privacy-framework-version-11
- WCAG 2.2: https://www.w3.org/TR/WCAG22/
- ISO/IEC 29100:2024: https://www.iso.org/standard/85938.html
- ISO/IEC 27701:2025: https://www.iso.org/standard/27701

Where a referenced ISO URL exposes only metadata/preview text, this research does not treat that preview as the complete normative standard.


## 20. Dynamic technology radar — 2026-10-05 owner correction

The owner explicitly requires Vitreum technology selection to account for fast-moving tools/models discovered outside the existing research set, while prioritizing real output quality, operability and minimum sustainable cost over novelty. Community/news signals are inputs to discovery, never automatic architecture decisions.

### 20.1 Selection principle

For any material capability, compare plausible **execution paradigms**, not just vendors inside one paradigm. In particular, a mature non-AI tool controlled precisely by a strong model through MCP/API/CLI can outperform an AI-native generator on editability, reproducibility, quality control and cost. The reverse can also be true when a new AI-native tool produces materially better results with less work.

`VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md §11A` is the canonical gate; this section records current market signals only.

### 20.2 Verified current signals

| Signal | Verified current evidence | Vitreum interpretation | State |
| --- | --- | --- | --- |
| NVIDIA Nemotron Labs VoiceChat | NVIDIA's current `NeMo-Speech.cpp` supports full-duplex local VoiceChat with realtime audio, transcripts and tool calling; recommended Q4_K_M path requires NVIDIA CUDA and at least 16 GB GPU-accessible memory. Official docs: https://github.com/NVIDIA/NeMo-Speech.cpp and `/docs/s2s/README.md`. | Serious future local voice candidate, especially where privacy/locality matters. Do **not** adopt until Persian/desired-language quality, hardware cost, concurrency and production license/terms are tested. It does not justify buying/operating GPU infrastructure by itself. | `CANDIDATE` for future voice eval |
| TypeSafe Jev / System One | TypeSafe launched Jev for typed probabilistic decisions rather than generated prose. Official launch positions it for fast structured automation; an independent 2026 benchmark reports 346,009 requests for under $10 across 37 datasets. Official: https://typesafe.ai/blog/introducing-system-one-models-and-jev ; benchmark: https://arxiv.org/abs/2609.37647 | Strong candidate for high-volume bounded decisions such as routing, relevance, moderation/policy gates, confidence triage or cheap file/document screening. It is **not** a replacement for generative replies/plans. Vitreum-specific Persian and domain evaluation is mandatory. | `CANDIDATE` for bounded-decision eval |
| `imajev` / Jev-Omni style open multimodal decision models | `imajev` publishes Apache-2.0 2B/4B/9B multimodal typed-decision models; Jev-Omni is an independent Apache-2.0 Gemma-4-12B based classifier for text/image/audio/video. These are independent projects, not TypeSafe releases. Sources: https://github.com/mohit67890/imajev and https://huggingface.co/akhilaaa3/Jev-Omni | Interesting for low-cost visual decision gates, e.g. “does asset satisfy condition?”, “is expected field/signature visible?”, “does image contradict record?”. Current benchmark claims are not enough for adoption; hardware fit, calibration and Vitreum error costs need direct testing. | `SIGNAL` -> benchmark only if a real capability needs it |
| Borumi + MCP | Borumi added an MCP in v0.29.0 and continues fixing/expanding it through current v0.31.x. It exposes scripting/edit/export and transcript/clip operations to MCP-compatible AI clients, with project version history. Current pricing is $79 lifetime early-adopter / $99 list, free to try, export requires purchase. Sources: https://borumi.com/changelog/ and https://borumi.com/pricing/ | Direct evidence for “strong model operates a conventional editor” as a serious Content-System strategy. It may provide more controllable editing than generation-first systems. Must benchmark against existing Video Studio and AI-native alternatives on real Vitreum content jobs; desktop/headless/batch automation and licensing scope must be checked. | `CANDIDATE` for content-editing benchmark |
| Runway Dev + MCP/API | Runway Dev exposes generation via API plus MCP surfaces and model routing/recipes. API requires purchased credits; current setup requires minimum $10 and generation is usage-priced. Sources: https://docs.dev.runwayml.com/ and `/guides/pricing/`, `/guides/mcp/`. | Strong AI-native quality candidate for image/video generation and high-value final assets, but not free-first infrastructure. Compare cost per accepted asset against local/editing pipelines rather than cost per raw generation. | `CANDIDATE` for quality-tier / fallback benchmark |
| Kaggle T4x2 notebooks | Official Kaggle docs expose free GPU notebook sessions, including T4x2 availability; sessions are currently 12 hours and GPU quota is around 30 hours/week or sometimes higher depending on demand/resources. Sources: https://www.kaggle.com/docs/notebooks and `/docs/efficient-gpu-usage`. | Valuable opportunistic batch/eval GPU like Colab. Not an always-on product API or durable job authority. A Cloudflare tunnel demo does not convert notebook quota into production hosting. | `CANDIDATE` for batch/eval compute |
| Community Claude skills such as Caveman/Vibe-style packs | Current examples are primarily prompt/agent behavior packages; quality and token-saving claims vary and are not product-runtime evidence. | Treat as engineering-workbench experiments only if independently useful. Do not let social popularity or claimed token percentages change Vitreum product architecture. | `SIGNAL`, generally non-product |

### 20.3 Immediate effect on Phase B

Before closing each Tier-0/Tier-1 gap that selects technology, Phase B must run a fresh candidate sweep and then benchmark only the plausible challengers. Examples:

- Conversation routing/safety: deterministic rules vs small decision model (e.g. Jev-class) vs generative model.
- Visual form/media decisions: deterministic metadata/computer-vision checks vs small multimodal decision model vs frontier vision API vs human escalation.
- Content editing: existing Video Studio vs agent-controlled conventional editor such as Borumi vs AI-native generation/editing such as Runway, including hybrid flows.
- Voice: conventional ASR + reasoning + TTS vs end-to-end local duplex models such as Nemotron VoiceChat vs hosted realtime voice APIs.
- Batch AI compute: Colab/Kaggle free capacity vs low-cost hosted/serverless/direct API based on measured completion cost and interruption recovery.

No candidate is selected merely because it appears in this radar.


## 21. Current methodology authority update — 2026-10-05

The current operating baseline is now sufficiently selected to proceed with Vitreum discovery; do not restart framework selection as the next task. It remains evidence-revisable rather than dogmatically permanent.

Canonical sequence:

1. Phase 0A — Outcome / Domain Effectiveness (`FOUNDATION-GAP-001`).
2. Phase 0B — Product Operating Concept / Capability Composition (`FOUNDATION-GAP-002`).
3. Phase A — reconcile/freeze whole-product architecture.
4. Phase B — close real capability gaps with fresh Technology Radar candidate sweeps and Vitreum-specific benchmarks.
5. Phase C/D/E — ADRs, integrated Shrimp plan, then vertical implementation.

Current tooling roles:

- BMAD = multidisciplinary discovery/research/product/UX/architecture capability.
- Vitreum method/gap/operating-concept authorities = product-specific completeness and truth.
- Spec Kit = selective evidence/requirements-quality lens, not a duplicate product authority.
- Shrimp = sole task-state authority.
- Developer = execution harness; GitNexus/LSP = engineering code-understanding aids.
- Stitch/Impeccable/UI-UX Pro Max/Build Web Apps = UX/design implementation assistance.
- Penpot = optional durable free/open design canvas when needed.
- Figma = excluded by current owner decision.

The dynamic technology radar applies to **Vitreum product/runtime capability choices** and to material workbench/design-tool challengers when they plausibly change outcome quality/cost; it is not a standing polling system.
