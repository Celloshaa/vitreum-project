# Vitreum Whole-Product Operating Concept Research

> **Authority note (2026-12-04):** supporting research/evidence document. `VITREUM_PROJECT_REFERENCE.md` is canonical for current product meaning. Findings here remain evidence/hypotheses unless promoted into the Project Reference.


**Date:** 2026-10-05
**Status:** RESEARCH / EVIDENCE DOSSIER — NOT A SECOND PRODUCT AUTHORITY
**Canonical authorities remain:** `VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md`, `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md`, `VITREUM_PRODUCT_GAP_REGISTER.md`.

## 1. Research question

The problem is broader than defining an Instagram Coach, a Content generator, or an Admin independently.

The whole-product question is:

> What is Vitreum as an operational product, which outcomes and capabilities does it own, which product configurations are valid, how do Admin / Coach / Content / shared capabilities interact or remain independent, what inputs and external systems are required, and which normal/degraded/off-nominal operating scenarios must work before architecture is considered complete?

The owner specifically raised unknowns around:

- whether Coach / Admin / Content have been defined from the real business-growth mission rather than from assumed feature chains;
- whether Coach can operate without customer media;
- whether Content can operate without Coach;
- whether Admin can operate independently;
- what Coach may legitimately influence in Admin behavior/knowledge;
- where raw customer media comes from and whether multi-GB upload is practical;
- whether content may be generated without raw customer assets;
- whether image sets should become video or another format;
- what happens when an expected input/capability is unavailable;
- whether the product has a recognized, systematic method for discovering these unanswered cases without relying on the founder to think of every question.

## 2. Executive finding

The concern is valid.

The current Vitreum work already has strong domain decomposition, a whole-product architecture, a gap register and an evidence-oriented discovery method. However, it moved too quickly from **product mission/effectiveness** into **bounded contexts/architecture** without first fully baselining a **Concept of Operations / Product Operating Concept**.

That missing layer is a recognized systems-engineering concern, not an invented ceremony.

A strong lightweight combination for Vitreum is:

~~~text
Business / Mission Analysis
        ↓
Stakeholder Needs + Measures of Effectiveness
        ↓
Product Operating Concept / ConOps
        ↓
Capability + Product-Variation Model
        ↓
Operational Scenarios (normal + degraded + off-nominal)
        ↓
N² Interface Matrix + Context Map
        ↓
Service Blueprints for customer-facing journeys
        ↓
Requirements / Architecture / Gap closure
~~~

Use these as **analysis lenses**, not as separate bureaucracy or software frameworks.

## 3. Why this method is established

### 3.1 Business / Mission Analysis comes before system definition

SEBoK's current System Concept Definition guidance, grounded in ISO/IEC/IEEE 15288, says Concept Definition starts before formal system definition and first answers **why** a solution is needed and **what** it must accomplish before deciding **how** it will be implemented.

Business or Mission Analysis identifies the problem/opportunity, mission, goals, objectives, measures of success, stakeholders, life-cycle concepts and candidate solution classes. Stakeholder Needs then establishes the integrated set of capabilities needed to accomplish that mission.

Sources:
- https://sebokwiki.org/wiki/System_Concept_Definition
- https://sebokwiki.org/wiki/Business_or_Mission_Analysis
- https://sebokwiki.org/wiki/Stakeholder_Needs_Definition
- https://www.iso.org/standard/81702.html (`ISO/IEC/IEEE 15288:2023`)

### 3.2 ConOps / Operational Concept is specifically intended to expose modes, interfaces and environment

ISO/IEC/IEEE 29148:2018 defines a Concept of Operations / Operational Concept as an overall verbal/graphic picture of intended operations. Its public terminology states that ConOps helps bound the operating space, capabilities, interfaces and environment and captures how human and technological resources are employed to achieve outcomes.

Source:
- https://www.iso.org/obp/ui#iso:std:iso-iec-ieee:29148:ed-2:v1:en
- https://www.iso.org/standard/72089.html

NASA's ConOps guidance requires operational scenarios covering both nominal and off-nominal conditions and says the scenarios should collectively cover expected functions and capabilities. Off-nominal scenarios deliberately expose extra safeguards/capabilities required by failures, low performance, unexpected conditions and operator errors.

Source:
- https://www.nasa.gov/reference/system-engineering-handbook-appendix/

This is directly applicable to questions such as:

- customer has no media;
- customer has 80 GB of media;
- Coach enabled, Content disabled;
- Content enabled, Coach disabled;
- AI generation provider unavailable;
- Admin still receives DMs while Coach is paused;
- a plan calls for an action not officially executable through the provider;
- business inventory/capacity changes after a plan was created;
- owner rejects a content draft;
- customer deletes or revokes rights to a source asset.

### 3.3 Product-line variability is a recognized engineering problem

ISO/IEC 26550:2015 is a current product-line engineering reference model and explicitly treats variability as a first-class concern: common and variable assets/capabilities are defined during domain engineering and selected for a particular product/configuration during application engineering.

Source:
- https://www.iso.org/standard/69529.html

For Vitreum this is a better model than assuming every capability is always chained:

~~~text
required shared platform
+ required Admin product capability
+ optional Coach capability
+ optional Content capability
+ optional Booking/Commerce / Community / paid-growth capabilities when selected
~~~

The exact commercial packaging remains a product decision; the important engineering rule is that **valid configurations and their dependencies must be explicit**.

### 3.4 Capability and business-outcome modeling is now standardized at OMG level

OMG's Business Architecture Core Metamodel (BACM) v1.1 became a formal specification in September 2026. It provides a high-level vocabulary around capability, process, product, strategy, value, customer journey and outcomes. It explicitly distinguishes high-level business architecture from lower-level process/implementation models.

Sources:
- https://www.omg.org/spec/BACM/1.1
- https://www.omg.org/spec/BACM/1.0/PDF

Vitreum does not need a BACM tool/runtime. The useful discipline is to avoid conflating:

- a **capability** (what value/outcome the product can provide),
- a **process** (how work flows),
- a **product module/package** (what a customer has enabled), and
- an **implementation component** (code/service/model/provider).

This distinction is essential for Admin / Coach / Content.

### 3.5 Pairwise interface completeness has a known systems-engineering technique

NASA systems engineering uses N² diagrams/matrices to systematically map inputs and outputs between every pair of functions/components. A blank cell explicitly means no interface.

Sources:
- https://ntrs.nasa.gov/api/citations/19930011999/downloads/19930011999.pdf
- https://www.nasa.gov/reference/6-3-interface-management/

For Vitreum an N²-style matrix is valuable because it forces us to ask both directions for every pair:

- Coach -> Admin: what, if anything?
- Admin -> Coach: what, if anything?
- Coach -> Content?
- Content -> Coach?
- Content -> Admin?
- Admin -> Content?

A missing interface is then a conscious `NONE`, not an omission.

### 3.6 Dynamic customer-facing services need a service blueprint, not only software architecture

Service Blueprinting is a recognized service-design technique grounded in the customer experience. It maps customer actions, frontstage actions, backstage actions and supporting processes and is specifically useful for revealing interdependencies and service breakdowns.

Sources:
- Bitner, Ostrom, Morgan (2008), California Management Review: https://doi.org/10.2307/41166446
- https://cmr.berkeley.edu/2008/05/50-3-service-blueprinting-a-practical-technique-for-service-innovation/
- https://www.nngroup.com/articles/service-blueprinting-template/

For Vitreum this exposes things architecture diagrams alone can miss, e.g. “customer needs to upload 8 GB from a phone on bad Wi-Fi”, “owner must approve an AI-generated likeness”, or “staff member needs to answer an escalation while the owner is unavailable”.

### 3.7 BPMN remains useful for behavior, not as the product model

OMG BPMN 2.0.2 provides semantics for tasks, events, gateways, waits and human interactions. It remains appropriate for key operational flows after capabilities/configurations are known; it should not be used to decide what the capabilities are.

Source:
- https://www.omg.org/spec/BPMN/

## 4. Correct abstraction: product modules are not bounded contexts

A central correction is to separate **customer-facing product capabilities/modules** from internal architectural bounded contexts.

Current owner decision:

- **Admin is always present** in a Vitreum customer product configuration.
- Coach may be enabled/disabled.
- Content may be enabled/disabled.

This does **not** mean “Admin” maps to one bounded context.

### 4.1 Provisional product modules

#### Admin Core — mandatory product capability

Purpose: operate the customer's social/customer relationship presence.

Likely consumes shared internal contexts:

- Customer / Business Control Plane
- business knowledge projection
- Conversation & Relationship Engine
- Admin / Social Execution
- Human Escalation
- minimal Measure / Attribution
- AI Runtime where AI responses/classification are enabled
- Booking/Commerce when configured

Admin can exist without Coach and without Content.

#### Growth Coach — optional product capability

Purpose: diagnose, strategize, design growth experiments, coordinate interventions and learn from outcomes.

Likely consumes:

- Business Control Plane
- selected business knowledge
- account/content/conversation/booking/business outcome analytics
- Coach / Strategy
- Measure / Attribution
- Plan Compiler / Orchestrator when plans are executed through Vitreum
- AI Runtime

Coach can exist when Content is disabled: it may recommend manual/external content, collaborations, profile changes, DM/booking/conversion changes, campaigns or capture briefs.

Coach should not require Admin's conversational AI in order to reason. Admin remains the execution/relationship plane.

#### Content Studio — optional product capability

Purpose: turn ideas/briefs/assets into publishable content packages.

It can be invoked by:

- Coach `ContentBrief`;
- customer direct brief;
- campaign workflow;
- repurposing request;
- Admin/Measure signal that suggests a content opportunity (subject to product policy).

Content does not require Coach. A customer can directly ask for a Reel/edit/carousel while Coach is disabled.

Content does not require Admin to create/export an asset, but Admin/social execution is the natural Vitreum path for scheduled publishing when enabled.

### 4.2 Shared product platform is not an optional commercial module

Some internal capabilities remain shared substrate even when the founder conceptually says “Admin / Coach / Content”:

- tenancy/identity/authorization;
- knowledge/data governance;
- model gateway;
- asset metadata/object lifecycle when Content/assets exist;
- audit/observability;
- measurement/event identities;
- policy/approval;
- cost/usage accounting.

These should remain implementation/product-platform concerns rather than being sold as fake user-facing modules unless product packaging later justifies it.

## 5. Provisional valid product configurations

This is a research hypothesis to validate, not final packaging.

| Configuration | Admin | Coach | Content | Expected behavior |
| --- | ---: | ---: | ---: | --- |
| Admin Core | required | off | off | DMs/comments/customer operations/knowledge/booking where configured; no automated strategic plan or production pipeline required. |
| Admin + Coach | required | on | off | Coach diagnoses/plans/learns; content tasks may be assigned to customer/external creator/manual workflow. |
| Admin + Content | required | off | on | Customer/direct briefs can create/edit content; Admin can publish/schedule; no autonomous growth strategy required. |
| Full Growth | required | on | on | Coach can request Content, Admin can execute approved plan, Measure closes the loop. |

Potential future add-ons (booking/commerce, paid media, community discovery, influencer/collaboration, social listening) should be modeled the same way rather than hardwired into all customers.

**Product-line rule:** a module being optional does not imply its data/events are invisible to other modules. Interactions must be explicit contracts and capability/permission dependent.

## 6. Admin / Coach / Content interface matrix

This matrix is intentionally semantic. It states what should cross a boundary; it does not imply a network service.

| Producer -> Consumer | Admin | Coach | Content |
| --- | --- | --- | --- |
| **Admin** | Internal conversation/action lifecycle | aggregated conversation/lead/booking/outcome evidence; recurring objections/questions; execution feasibility | optional content-opportunity signals and customer-approved material from conversations; never raw private conversations by default |
| **Coach** | approved/scoped `CampaignDirective`, `ResponsePolicyProposal`, `ActionPlan`, target/CTA intent; never silently rewrite core business truth | strategy/experiment lifecycle | typed `ContentBrief`: objective, audience, hypothesis, format options, CTA, evidence, constraints, source requirements |
| **Content** | `PublishableContentPackage`: asset(s), caption/copy, format, provenance/rights, QC, approval status, schedule hints | production result/cost/status + content identity so later outcome can be attributed to the hypothesis/plan | asset/project/edit lifecycle |

### 6.1 The important Coach -> Admin distinction

Coach should **not** directly become the Admin user or mutate the Admin's permanent knowledge base merely because a strategy changed.

Separate at least these semantic layers:

1. **Business Knowledge** — facts, prices, services, policies, tone baseline, constraints. Owner/authorized source-of-truth.
2. **Growth Strategy / Experiment** — hypotheses, goals, target segments, current campaign priorities.
3. **Scoped Operational Directive** — campaign/time/context-specific instruction such as “for campaign X, qualifying leads should be offered consultation CTA Y”.
4. **Conversation State** — what this end-customer has said/done and what is currently pending.
5. **Action Authorization** — whether Admin may actually send/publish/book/spend/do the action.

A Coach recommendation may create/propose layer 2 or 3. It does not automatically overwrite layer 1. The Admin/Conversation Engine may consume an active approved layer-3 directive only where its scope applies.

This is the clean answer to “can Coach tell Admin how to answer?”: **yes, potentially, through explicit scoped policy/directive contracts — not through hidden prompt mutation or by pretending Coach and Admin are one agent.** Whether this feature is necessary for V1 remains evidence-driven.

## 7. Content is not synonymous with raw video

A Content System must model both **source type** and **deliverable type** independently.

### 7.1 Source classes

A content job may begin from:

1. no customer media — idea/text/offer/knowledge only;
2. customer raw video;
3. customer photos/images;
4. customer audio/voice;
5. existing customer asset library / previous campaigns;
6. already-published social content selected for repurposing;
7. stock/licensed assets;
8. AI-generated image/video/audio;
9. creator/influencer/partner-delivered assets;
10. a hybrid of any of the above.

Buffer's current Create product is one market example showing content ideas can exist before a target channel or media asset, and can later pull media from Dropbox/Google Drive/Canva or use stock/AI assistance. This is not Vitreum's architecture authority, but it confirms that “content starts with uploaded raw video” is unnecessarily narrow.

Sources:
- https://buffer.com/create
- https://support.buffer.com/en-us/articles/creating-ideas-in-buffer-7gu7n0Hyyq

### 7.2 Deliverable classes

A Coach/Content decision may result in:

- Reel / short video;
- static image post;
- carousel / multi-image post;
- Story sequence;
- text/caption/copy package;
- infographic/design;
- UGC/creator collaboration brief;
- shoot/capture brief for the customer;
- ad creative when paid media is in scope;
- no content at all — another intervention may be higher leverage.

Therefore `photos -> video` must never be a hardcoded transformation rule. The Growth hypothesis and content-format evidence decide the deliverable.

### 7.3 No-media scenario

Lack of raw footage does **not** make Coach inert.

Coach can still:

- diagnose account/business funnel;
- propose profile/offer/CTA changes;
- recommend collaboration/community experiments;
- change conversation/lead/booking strategy through approved directives;
- propose static/text/AI-generated content where appropriate;
- create a detailed shoot/capture brief and asset request;
- propose paid/organic tests where in scope;
- analyze past published performance;
- plan experiments that are manually executed outside Vitreum.

Content execution becomes `BLOCKED_ON_ASSET` only when the selected intervention specifically requires unavailable customer evidence/media. It should not fabricate proof-based before/after/testimonial content to avoid the block.

## 8. Customer media acquisition: multi-GB upload is technically realistic, but must be a product workflow

Multi-gigabyte browser upload is not inherently unrealistic. Mature object-storage protocols support multipart/resumable upload specifically for this case.

AWS recommends multipart upload for objects around 100 MB+ because parts can upload independently/in parallel and failed parts can be retried without restarting the whole file. Cloudflare R2 currently supports multipart upload for large files with resumability/parallel parts, up to 5 TiB per object. The open `tus` protocol is another mature HTTP resumable-upload option.

Sources:
- https://docs.aws.amazon.com/AmazonS3/latest/userguide/mpuoverview.html
- https://developers.cloudflare.com/r2/objects/upload-objects/
- https://tus.io/protocols/resumable-upload

### 8.1 Candidate ingestion modes

Do not force one mode for every customer:

#### A. Direct browser/mobile upload -> object storage

Best default SaaS candidate for normal asset sets.

~~~text
Vitreum creates scoped upload authorization
  -> client uploads directly to object storage
  -> multipart/resume/checksum
  -> completion event/manifest
  -> ingest/index/proxy jobs
~~~

The application API should not proxy gigabytes through the control-plane server merely to receive the file.

Cloudflare R2 currently supports browser-compatible presigned/temporary credential patterns and multipart operations; R2 temporary credentials can be restricted to specific object keys/prefixes and multipart actions.

Sources:
- https://developers.cloudflare.com/r2/api/s3/presigned-urls/
- https://developers.cloudflare.com/r2/api/s3/temporary-credentials/

#### B. Cloud-source import

Customer may already keep media in Dropbox/Drive/Canva/another DAM. Current products such as Sprout and Buffer integrate external asset sources; this is evidence that “download to laptop then upload again” is not the only viable UX.

Sources:
- https://sproutsocial.com/features/social-media-publishing/
- https://buffer.com/create

Vitreum should research provider-native imports only when customer evidence shows the need; do not build every connector speculatively.

#### C. Local connector / source gateway

The existing Video Studio architecture already contains a read-only local Source Gateway with HTTP range access, designed specifically to avoid blindly copying multi-GB source files before remote analysis. This is a serious candidate for very large libraries or privacy-sensitive workflows.

It is not automatically the SaaS default: customer-machine availability, installation, network reachability, mobile UX and recovery need product validation.

#### D. Hybrid

Normal photos/small videos upload to object storage; giant source libraries can use staged/local/cloud-import paths. This may provide the best UX/cost without making every customer install a connector.

### 8.2 Media lifecycle that must be specified

For every asset distinguish:

- immutable/authoritative original where needed;
- lightweight analysis proxy/derivative;
- extracted metadata/transcript/shot/index evidence;
- editable project/timeline state;
- generated/derived assets;
- approved final deliverables;
- published platform identifiers;
- provenance/rights/consent;
- retention/archive/delete state.

Cloudflare R2, for example, currently exposes object lifecycle rules for expiration/storage-class transitions. That makes lifecycle technically feasible, but **retention duration is a product/privacy decision, not an R2 default.**

Source:
- https://developers.cloudflare.com/r2/buckets/object-lifecycles/

The existing Video Studio design already follows a valuable professional pattern: compact semantic/edit state and proxies/evidence can remain separate from original media, with final rendering referring back to original source ranges. Whole-product ingest should preserve that principle rather than forcing destructive compression at upload.

## 9. Content provenance, rights and AI generation are separate from storage

A technically valid upload is not automatically a legally/operationally valid asset.

Content assets may require:

- ownership/license basis;
- customer authorization;
- likeness/model consent where relevant;
- music/audio rights;
- partner/creator usage terms;
- AI-generated / AI-edited provenance;
- platform disclosure requirements;
- deletion/revocation propagation to derived assets where required by policy.

C2PA currently provides a standardized technical framework for media provenance / Content Credentials. Meta also uses industry indicators including C2PA/IPTC for AI-content transparency and requires disclosure for certain realistic synthetic/altered audio/video cases.

Sources:
- https://spec.c2pa.org/specifications/
- https://about.fb.com/news/2024/02/labeling-ai-generated-images-on-facebook-instagram-and-threads/
- https://about.fb.com/news/2026/07/meta-is-signing-the-eu-ai-act-code-of-practice-on-transparency-of-ai-generated-content/

C2PA does not replace rights/consent policy; provenance and legal permission remain separate concerns.

## 10. Content editing intelligence: preserve the proven foundation, broaden the product boundary

The repository's existing Video Studio architecture already contains substantial evidence-backed work for raw-video editing:

- goal-first footage review;
- shot structure and semantic indexing;
- transcript/audio evidence when needed;
- typed evidence DAG;
- alternative-preserving editorial choice;
- rough cut -> critique -> targeted correction;
- one canonical timeline;
- original-media final render;
- compact model outputs rather than feeding entire videos into one LLM.

That remains a strong **video-editing implementation substrate**.

The whole-product correction is that Content Studio must sit above it and decide whether a job even needs that pipeline. Static, carousel, design, caption, AI-generated, creator-collaboration or no-content interventions should not be forced through a Reel DAG.

Technology Radar still applies inside each content capability: existing Video Studio, agent-controlled conventional editors, local/open generation and hosted AI-native generation compete by accepted-output quality/cost, not novelty.

## 11. Coach can work without Content; Content can work without Coach; Admin can work without either

This is not a compromise; it should be a deliberate product invariant unless later evidence disproves it.

### 11.1 Admin-only

Examples:

- answer inbound DMs/comments;
- qualify leads;
- query business knowledge;
- book appointments where configured;
- escalate uncertainty;
- publish customer-prepared assets if publishing is part of Admin;
- record customer interaction/outcome signals.

No Coach plan or generated content is required.

### 11.2 Coach without Content

Examples:

- diagnose and create a growth experiment;
- produce a shoot list for the owner;
- recommend collaboration/outreach that a human executes;
- recommend changes to profile/offer/CTA;
- create an approved scoped response directive for Admin;
- compare performance and decide the next experiment.

Content tasks may be exported/manual/external.

### 11.3 Content without Coach

Examples:

- customer says “turn these clips into one Reel”;
- customer supplies a direct campaign brief;
- customer wants carousel assets from 5 photos;
- customer requests repurposing of an older post;
- Admin/user needs one publishable creative with no strategic planning cycle.

### 11.4 Full system

The powerful case is **not** a mandatory linear chain. It is a closed loop of independently useful capabilities:

~~~text
Coach hypothesis / plan
    -> optional Content brief
    -> optional Admin action/publish
    -> conversations / platform metrics / bookings / business outcomes
    -> Measure / Attribution
    -> Coach learns and revises
~~~

Any step may be external/manual when that capability is not enabled or provider execution is unavailable, provided the product records the handoff/outcome needed for traceability.

## 12. Market evidence supports modularity rather than a mandatory chain

Current social-management products expose separate creation, media library, publishing, inbox/engagement, approvals and analytics capabilities:

- Later: scheduling, media library, social inbox, analytics, Link in Bio, AI ideas and approval workflows.
- Buffer: channel-agnostic Ideas, media imports, AI assistance, publishing, engagement and analytics.
- Sprout: asset library, approval workflows, campaign planner, publishing, tracking and social engagement.

Sources:
- https://help.later.com/hc/en-us/articles/360043246993-Getting-Started-With-Later-Social
- https://buffer.com/create
- https://sproutsocial.com/features/social-media-publishing/

This does not prove Vitreum should copy their architecture. It is disconfirming evidence against assuming that strategy, asset creation and social inbox must be one inseparable pipeline.

## 13. Market direction also reveals a missing business-data layer

Meta's September 29, 2026 Muse for Small Business is especially relevant competitive evidence. Meta describes an assistant that can combine sales, campaigns and social data, connect to tools including Shopify, Stripe and QuickBooks, produce growth plans, improve ads/content and consult trends. Meta also states that publishing/sending/spending actions remain under user approval.

Source:
- https://about.fb.com/news/2026/09/introducing-muse-small-business/

Meta Business Agent similarly spans answering business-specific questions, product recommendations, booking appointments, lead qualification and sales, with enterprise connectors and guardrails.

Source:
- https://about.fb.com/news/2026/06/meta-business-agent/

Implication for Vitreum:

**If the Coach's objective is actual business growth, Instagram metrics alone are insufficient for many customers.** Vitreum eventually needs a controlled way to observe downstream business truth such as bookings, lead qualification, sales/orders, capacity/inventory or other customer-defined outcomes. This can come from Vitreum-native state, provider integrations, imports or manual outcome recording — not necessarily dozens of connectors in V1.

This expands the existing Attribution gap; it does not mandate Shopify/Stripe/QuickBooks integrations now.

## 14. Missing / under-specified product questions discovered by this pass

The following are either new gaps or explicit expansions of existing gaps.

### A. Whole-product operating modes and configuration legality

- Which product modules are mandatory vs optional?
- Which combinations are supported?
- What happens when a module is paused/unavailable?
- Which shared platform capabilities are still required under each configuration?
- Which operations remain useful when AI is disabled?

### B. Actor / role model

Beyond “customer”:

- business owner;
- employee/admin/operator;
- external content creator/agency;
- approver;
- end customer/follower;
- Vitreum AI actor;
- provider/external system.

Permissions and approvals can differ materially.

### C. Business objective / capacity model

Coach needs more than “grow Instagram”:

- business goal;
- offer/product/service;
- target customer and geography;
- opening hours / booking capacity / inventory;
- campaign/seasonality;
- acceptable cost/lead or acquisition economics;
- hard exclusions/brand risks.

### D. External business outcome truth

What counts as success and where does it come from?

- booking;
- qualified lead;
- sale/order;
- revenue;
- repeat customer;
- website conversion;
- manual outcome.

### E. Content-source acquisition model

- raw upload;
- cloud import;
- local connector;
- platform repurpose;
- external creator handoff;
- AI-generated;
- stock/licensed;
- no source.

### F. Capture-direction workflow

If a strategy needs original customer footage that does not exist, Content/Coach should be able to issue a structured `CaptureBrief` / shot list instead of simply failing or fabricating material.

### G. Content-format decision model

Do not default to Reel. Decide among video/image/carousel/story/copy/creator brief/etc. based on the growth hypothesis, source material, effort/cost and platform evidence.

### H. Asset lifecycle / rights / provenance

Originals, derivatives, generated material, consent, rights, retention, deletion, export and provenance need explicit policy.

### I. Strategy-to-operation contract

Define exactly whether/how an approved Coach experiment can influence:

- Admin reply style/CTA;
- lead qualification;
- booking offer;
- publish schedule;
- community tasks;
- content priorities.

It must be scoped/versioned/approved and separate from permanent business facts.

### J. Manual / external execution as a first-class outcome

Some recommended actions may be:

- not officially automatable on Instagram;
- better done by the owner;
- executed by an external editor/creator;
- blocked pending approval.

The plan must be able to emit a human/external work item and later capture the result without inventing an automation path.

### K. Approval model

Separate decisions such as:

- send DM automatically?;
- publish automatically?;
- spend ad money?;
- use/alter customer likeness?;
- add an owner answer to permanent knowledge?;
- activate a Coach response directive?;
- use AI-generated media?;

Current market products commonly expose explicit approval workflows; this is a product-governance concern, not only UI.

### L. Degraded/off-nominal modes

Must explicitly cover at least:

- no raw media;
- upload interruption;
- media deleted/revoked;
- no AI/GPU provider;
- Zernio/social provider outage;
- booking provider outage;
- Coach disabled;
- Content disabled;
- Admin AI disabled but human operation continues;
- plan asks for unsupported platform action;
- owner does not approve;
- analytics missing/late;
- business outcome unavailable;
- contradictory/outdated knowledge;
- cross-tenant access attempt.

### M. Product feedback granularity

Do not feed every raw event directly into Coach. Define normalized observations/outcomes and evidence windows so Coach learns from useful signals rather than noisy platform events.

### N. Experiment governance / small-sample risk

At 10 then 50 customer businesses, individual accounts may have sparse/noisy data. Coach must distinguish weak observational evidence from meaningful changes and avoid claiming causality from one viral post or a short window.

### O. Exportability / exit

Customer should have a defined story for export/deletion of business knowledge, source assets, generated content, timeline/project state and audit/history where applicable. Supplier lock-in/exit already exists as a discovery concern but needs product-mode scenarios.

## 15. Recommended Vitreum completeness gate

Before Phase A architecture is considered frozen, require one compact **Product Operating Concept Pack** inside the existing authority set, not a new planning bureaucracy:

1. **Mission / Measures of Effectiveness** — what customer/business success means.
2. **Actors and external systems**.
3. **Product capability/module map** — customer-facing capabilities vs internal contexts.
4. **Variability/configuration matrix** — required/optional modules and legal combinations.
5. **Operating modes/states** — active, disabled, paused, degraded, manual/external.
6. **N² interface matrix** — every important capability pair, both directions, including explicit `NONE`.
7. **Key service blueprints** — customer-visible journeys with backstage/support actions.
8. **Nominal and off-nominal scenario catalogue**.
9. **Information authority map** — business facts vs strategy vs conversation vs assets vs outcomes vs authorization.
10. **Input/source model** — knowledge, media, business outcomes, external providers.
11. **Approval/authorization map**.
12. **Exit/retention/recovery concepts**.
13. **Open-gap traceability** into existing GAP IDs / foundational gaps.

This is the mechanism that reduces dependence on the founder remembering every question.

## 16. Proposed immediate product model

The current strongest whole-product hypothesis is:

~~~text
                         VITREUM
                            │
                ┌───────────┴───────────┐
                │ Shared Product Platform│
                │ identity / policy      │
                │ knowledge / assets     │
                │ AI gateway / measure   │
                └───────────┬───────────┘
                            │
             ┌──────────────┼───────────────┐
             │              │               │
        Admin Core      Growth Coach    Content Studio
        REQUIRED         OPTIONAL         OPTIONAL
             │              │               │
        conversations   diagnosis       ideas/briefs
        customer ops    experiments      ingest/generate
        social execute  Growth Plan      edit/QC/export
             │              │               │
             └──── typed/scoped contracts ──┘
                            │
                    Measure / Attribution
                            │
                    business outcomes
~~~

This is a **product-operating hypothesis**, not a final software topology and not final pricing/packaging.

## 17. Source register

Primary/standards/research sources consulted in this pass:

1. ISO/IEC/IEEE 15288:2023 — https://www.iso.org/standard/81702.html
2. ISO/IEC/IEEE 29148:2018 — https://www.iso.org/standard/72089.html and ISO OBP terminology page.
3. ISO/IEC/IEEE 42010:2022 — https://www.iso.org/standard/74393.html
4. ISO/IEC 25010:2023 — https://www.iso.org/standard/78176.html
5. ISO/IEC 26550:2015 — https://www.iso.org/standard/69529.html
6. SEBoK System Concept Definition — https://sebokwiki.org/wiki/System_Concept_Definition
7. SEBoK Business or Mission Analysis — https://sebokwiki.org/wiki/Business_or_Mission_Analysis
8. SEBoK Stakeholder Needs Definition — https://sebokwiki.org/wiki/Stakeholder_Needs_Definition
9. NASA Systems Engineering Handbook / ConOps appendix — https://www.nasa.gov/reference/system-engineering-handbook-appendix/
10. NASA Interface Management — https://www.nasa.gov/reference/6-3-interface-management/
11. OMG BACM 1.1 — https://www.omg.org/spec/BACM/1.1
12. OMG BPMN 2.0.2 — https://www.omg.org/spec/BPMN/
13. Bitner/Ostrom/Morgan Service Blueprinting — https://doi.org/10.2307/41166446
14. Cloudflare R2 multipart upload — https://developers.cloudflare.com/r2/objects/upload-objects/
15. Cloudflare R2 temporary credentials — https://developers.cloudflare.com/r2/api/s3/temporary-credentials/
16. Cloudflare R2 lifecycle — https://developers.cloudflare.com/r2/buckets/object-lifecycles/
17. AWS S3 multipart guidance — https://docs.aws.amazon.com/AmazonS3/latest/userguide/mpuoverview.html
18. tus resumable upload protocol — https://tus.io/protocols/resumable-upload
19. C2PA specifications — https://spec.c2pa.org/specifications/
20. Meta AI content labeling — https://about.fb.com/news/2024/02/labeling-ai-generated-images-on-facebook-instagram-and-threads/
21. Meta Muse for Small Business — https://about.fb.com/news/2026/09/introducing-muse-small-business/
22. Meta Business Agent — https://about.fb.com/news/2026/06/meta-business-agent/
23. Later current product/help — https://help.later.com/hc/en-us/articles/360043246993-Getting-Started-With-Later-Social
24. Buffer Create — https://buffer.com/create
25. Sprout Publishing / Asset / Approval — https://sproutsocial.com/features/social-media-publishing/

## 18. Research conclusion

The next correct task is **not** to wire Coach -> Content -> Admin into a mandatory chain.

The next correct task is to close the Product Operating Concept:

- define valid product configurations;
- define actors and operating modes;
- exhaustively map interfaces using an N² matrix;
- model key customer/service journeys including large media and no-media cases;
- define semantic contracts between independent capabilities;
- trace every still-open cell/scenario into the existing gap register.

Only then should Phase B pick tools/models/providers for the resulting real capabilities.

## 19. Vitreum discovery-method correction

This research exposed a product-specific omission: a broad architecture/completeness checklist alone does not guarantee that the business mission, independently useful product modules, valid product configurations, pairwise interfaces, customer-facing service dependencies and degraded operating modes have been made explicit before selecting technology.

For **Vitreum**, the remedy is incorporated in `VITREUM_ARCHITECTURE_DISCOVERY_METHOD.md`, Phase 0B: a Product Operating Concept / ConOps; required-versus-optional capability configurations; pairwise N² interface analysis (including explicit `NONE` relationships); service blueprints; and nominal/degraded/off-nominal operating scenarios. Open questions remain in `VITREUM_PRODUCT_GAP_REGISTER.md` and its current Shrimp discovery tasks.
