# Vitreum Product Gap Register

> **Authority note (2026-12-04):** uncertainty/research register subordinate to `VITREUM_PROJECT_REFERENCE.md`. A GAP is not a product decision; OPEN questions remain open until explicitly resolved and reconciled into the Project Reference.


Status: ACTIVE DISCOVERY REGISTER
Date: 2026-10-02

This register captures unresolved product/architecture questions that must be deliberately closed before the full production implementation plan is frozen.

It is intentionally broader than the founder's explicit questions. New gaps should be appended as discovery reveals them.

## GAP-001 — Business Knowledge Representation and RAG

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
What exact knowledge representation/retrieval architecture gives professional tenant-specific responses at low cost?

Must evaluate structured facts/rules, unstructured docs/FAQ, hybrid lexical + vector retrieval, metadata/version filtering, reranking, tenant isolation, stale-data prevention, PostgreSQL + pgvector, dedicated vector DB only if justified, logical graph vs physical graph DB, and knowledge update/version/approval.

Acceptance:
A real multi-tenant Persian knowledge corpus demonstrates target answer quality, zero cross-tenant retrieval, current-price/rule correctness, acceptable latency and cost.

## GAP-002 — Multimodal Expert Knowledge

Type: EXPERIMENT
State: OPEN

Question:
How should business owners teach image-based expertise such as hair condition assessment?

Candidates: direct multimodal model with selected exemplars; multimodal embeddings + retrieval; structured labels + vision model; hybrid.

Acceptance:
Business-specific advice follows expert annotations and escalates uncertain cases instead of inventing confident answers.

## GAP-003 — Voice Knowledge Ingestion

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
How are owner voice notes transcribed, structured, reviewed and versioned?

Need Persian ASR quality, extraction schema, owner confirmation and provenance.

## GAP-004 — Conversation Engine

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
What durable state machine/workflow owns multi-turn DMs independent of any model?

Must handle waiting for image, booking negotiation, waiting for owner, model/provider failure, duplicate social events, resume, policy and audit.

## GAP-005 — Booking / Calendar Source of Truth

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
Vitreum-native booking, Google Calendar, Cal.com, another provider or hybrid?

Need availability, timezone, service duration, staff/resources, holds, confirmation, reschedule/cancel, conflict handling, sync, reminders, owner overrides.

AI can interpret time but cannot invent availability.

## GAP-006 — Owner / Human Escalation

Type: PRODUCT_DECISION
State: OPEN

Question:
Where and how does the expert receive questions AI cannot answer?

Candidates: Vitreum inbox, Telegram, WhatsApp, push/email, combination.

Need durable question state, response/resume and optional knowledge-update approval.

## GAP-007 — Coach Typed Growth Plan Contract

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
How does Coach output become a stable machine-readable Growth Plan with goals, tasks, timing, evidence, review and stop conditions?

Must align TREND_COACH_PLAN.md with Admin/Content/Measure execution.

## GAP-008 — Plan Compiler / Scheduler / Orchestrator

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
How are Growth Plans compiled into durable executable DAGs/tasks with dependencies, schedules, approvals and recovery?

Start from existing typed DAG/job patterns before external orchestration infrastructure.

## GAP-009 — Community / Outbound Growth Feasibility

Type: PLATFORM_FEASIBILITY
State: HIGH PRIORITY OPEN

Question:
Can Vitreum officially/safely discover relevant third-party pages and execute likes/comments/follows/interactions from customer-owned Instagram accounts?

Must research Zernio public capability, Meta official API capability, arbitrary third-party post actions, discovery/search constraints, platform policy, rate/anti-spam restrictions, browser/private API risk, account-ban risk, and human-in-loop alternatives.

Separate discovery, strategy/ranking, and customer-account execution.

Do not assume this capability exists.

## GAP-010 — Niche / Industry Modeling

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
How is each customer's field/niche represented so Coach/Scout can find relevant topics/pages?

Candidate data: category, services/products, location, target audience, related topics, competitors, exclusions, brand safety, language.

Need flexible taxonomy, not one rigid ontology for every business.

## GAP-011 — Large Media Ingest

Type: ARCHITECTURE_DECISION
State: HIGH PRIORITY OPEN

Question:
How do customers provide very large high-quality source files at minimum cost and quality loss?

Compare resumable browser direct upload to object storage, local desktop/source gateway, hybrid, and customer-cloud import if useful.

Measure UX, transfer reliability, storage, egress, processing locality, privacy, resume/checksum, lifecycle deletion and cost/GB.

## GAP-012 — Asset Library / Media Metadata

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
How are uploaded/generated assets organized, deduplicated, searched, versioned, rights-tracked and reused across Content plans?

## GAP-013 — AI Runtime / Model Gateway

Type: ARCHITECTURE_DECISION
State: HIGH PRIORITY OPEN

Question:
What provider-neutral contract lets Vitreum choose the cheapest model satisfying each capability?

Need routing for text reasoning, tool calling, structured output, vision, embeddings, ASR, generation and video.

Avoid direct domain dependency on OpenRouter or any one provider.

## GAP-014 — Colab Feasibility

Type: RESEARCH + EXPERIMENT
State: HIGH PRIORITY OPEN

Question:
Which Vitreum workloads can safely/economically run on Colab or similar ephemeral free/cheap compute?

Must inspect current terms and measure session duration, idle termination, GPU availability, automation restrictions, reconnect/restart, persistence, inbound networking, cold start, commercial suitability, job recovery and daily capacity.

Likely candidates: Coach batch analysis, heavy content jobs.
Likely poor candidates: 24/7 DM, control state, booking, webhook ingress.

Do not decide until evidence + benchmark.

## GAP-015 — Live DM Model Selection

Type: EXPERIMENT
State: OPEN

Question:
What is the cheapest model/runtime meeting Persian conversation, grounding, tool-use and latency requirements?

Need Vitreum-specific eval corpus.

## GAP-016 — Coach Model Selection

Type: EXPERIMENT
State: OPEN

Question:
What model/runtime produces sufficiently strong strategy/planning using account/trend evidence at acceptable cost?

Batch latency can differ from Admin needs.

## GAP-017 — Content Generation Model Stack

Type: EXPERIMENT
State: OPEN

Question:
Which generation/vision/video/audio models and compute produce the target quality from PLAN.md / Video Studio at minimum cost?

Distinguish motion graphics, image generation, image-to-video, customer-footage editing, captions, voice, audio, rendering and QC.

## GAP-018 — AI Evaluation Platform

Type: ARCHITECTURE_DECISION
State: HIGH PRIORITY OPEN

Question:
How are prompt/model/retrieval/tool changes regression-tested?

Need datasets, expected behaviors, scores, traces and cost/latency tracking.

Eval categories include Persian quality, grounding, retrieval, booking, escalation, tool correctness, visual expertise, prompt injection/safety, Content/Coach quality.

## GAP-019 — Model/Provider Failure and Fallback

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
When a model/API fails, what retries/fallbacks are safe without duplicating external business actions?

Distinguish reasoning retries from tool/action idempotency.

## GAP-020 — AI Tool Policy / Authorization

Type: SECURITY_ARCHITECTURE
State: **PHASE-1 ARCHITECTURE CLOSED — TENANT APPROVAL DEFAULTS REMAIN CONFIGURABLE**

Phase-1 binding boundary:
- AI/model layers may interpret evidence, classify, rank, plan, draft language/content, and emit typed proposed directives;
- AI/model layers do **not** own authentication, provider/session credentials, tenant authorization, capability routing, idempotency, scheduling, cooldown/rate guards, retries/backoff, challenge/restriction handling, durable state transitions, or external action dispatch;
- every external write is executed by a deterministic application service/adapter from an authorized typed command;
- tool/action authorization is enforced independently of model text and model confidence;
- provider/session secrets are never exposed to the model.

Community-specific boundary:
- LIKE and FOLLOW require no model at execution time. Coach/Community reasoning may select the target/action, then deterministic policy + actuator executes the exact operation;
- COMMENT may use AI for target/context interpretation and to draft the exact comment text, but posting is deterministic and the execution layer must not improvise or rewrite the approved text;
- if exact comment text is already owner/customer-approved, COMMENT execution requires no model;
- login/session/challenge/recovery decisions are deterministic state-machine operations, not agent/browser improvisation.

Approval mode remains tenant/product policy (auto-approved low-risk action, customer confirmation, owner approval, or prohibited), but enforcement is deterministic.

## GAP-021 — Prompt Injection / Untrusted Content

Type: SECURITY_ARCHITECTURE
State: OPEN

Question:
How do we prevent messages/files/webpages/retrieved content from overriding system/business policies or exfiltrating data?

Tool authorization must be independent of model text.

## GAP-022 — Tenant Isolation Across AI/Retrieval

Type: SECURITY_ARCHITECTURE
State: HIGH PRIORITY OPEN

Question:
How is tenant context enforced before retrieval/tool calls rather than only in prompts?

Must have adversarial cross-tenant tests.

## GAP-023 — Measurement / Attribution Model

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
How do plan/content/action/conversation/booking metrics connect so Coach can learn what worked?

Need stable identifiers/lineage across domains.

## GAP-024 — Internal Event Contract

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
What minimal provider-neutral event envelope/schema should product domains share?

CloudEvents-style metadata is a candidate; PostgreSQL outbox may be enough for V1.

Do not infer a need for Kafka.

## GAP-025 — Product-Wide Durable Work / Queue

Type: ARCHITECTURE_DECISION
State: OPEN

Question:
Which tasks need durable asynchronous execution beyond existing Video Studio job handling?

Examples: delayed publishing, media processing, owner waits, AI batch analysis, recovery and measurement collection.

## GAP-026 — Customer Knowledge Governance

Type: PRODUCT + SECURITY
State: OPEN

Question:
Who can add/edit/approve knowledge, how are conflicts resolved, and what history/audit is retained?

Distinguish raw source, extracted candidate, approved active rule/fact and superseded version.

## GAP-027 — Customer Data / Media Retention and Deletion

Type: PRODUCT + SECURITY
State: OPEN

Question:
What customer-configurable/default retention applies to media, conversations, knowledge and generated content?

Zernio raw-event retention does not answer whole-product retention.

## GAP-028 — Cost Model

Type: BUSINESS_ARCHITECTURE
State: HIGH PRIORITY OPEN

Need total cost model: cost/active customer/month, cost/1,000 DMs, cost/Coach cycle, cost/Reel, cost/GB, inference, embeddings, storage/egress, DB/backups, Zernio and GPU.

Architecture choices should fit an explicit cost envelope.

## GAP-029 — Product Packaging / Entitlements

Type: PRODUCT/BUSINESS
State: OPEN

Question:
Which capabilities/plans/usage are sold and how do entitlements govern expensive AI/content/community actions?

## GAP-030 — End-to-End Reliability SLOs

Type: PRODUCT + OPERATIONS
State: OPEN

Need business-facing expectations for DM response, booking, scheduled publishing, content generation, Coach analysis and owner escalation.

Infrastructure SLOs derive from these.

## GAP-031 — Legal / Platform / Content Rights

Type: BUSINESS + RISK
State: OPEN

Need review for uploaded-media rights, AI-generated-content rights, third-party research, automated social interactions, privacy/visual data, customer consent/terms.

## GAP-032 — Customer Onboarding / Readiness

Type: PRODUCT
State: OPEN

Question:
What minimum knowledge/configuration must exist before AI may respond autonomously?

Need readiness checklist/score.

## GAP-033 — Knowledge Confidence / Escalation

Type: PRODUCT + AI EVAL
State: OPEN

Question:
How does the system decide "I know enough" vs ask owner/customer?

Do not use raw LLM self-reported confidence as the only control.

## GAP-034 — Feedback and Learning Loop

Type: PRODUCT + AI
State: OPEN

Question:
How are owner/user corrections turned into eval cases and optionally approved knowledge improvements without silently self-training on mistakes?

## GAP-035 — Internationalization / Timezone / Locale

Type: PRODUCT ARCHITECTURE
State: OPEN

Need robust relative-date interpretation, business timezone, Persian calendar expectations if required, language/tone and future multilingual support.

## GAP-036 — Content Approval Policy

Type: PRODUCT
State: OPEN

Question:
Which Coach-generated content may auto-publish vs requires customer approval, configurable by tenant/content type?

## GAP-037 — Community Engagement Anti-Spam Strategy

Type: PRODUCT + PLATFORM RISK
State: OPEN

Even if execution is technically possible, define relevance/rate/quality controls and human approval to avoid spam and account risk.

## Discovery priority

### Foundation — must precede Tier 0 closure

- `FOUNDATION-GAP-001` — Instagram / Social Growth Effectiveness Model
- `FOUNDATION-GAP-002` — Whole-Product Operating Concept / Capability Composition

Tier 0 items may be researched in parallel where evidence is reusable, but they must not be declared architecture-closed when their definition depends on either foundational gap.

### Tier 0 — product spine

- GAP-001 Knowledge/RAG
- GAP-004 Conversation Engine
- GAP-005 Booking
- GAP-007 Coach plan contract
- GAP-008 Orchestration
- GAP-009 Community feasibility
- GAP-013 AI gateway
- GAP-018 Evaluation
- GAP-022 Tenant isolation
- GAP-023 Attribution
- GAP-028 Cost model

### Tier 1 — infrastructure/capability

- GAP-002 multimodal knowledge
- GAP-003 voice ingestion
- GAP-006 escalation
- GAP-011 media ingest
- GAP-014 Colab
- GAP-015/016/017 model stacks
- GAP-019 failure/fallback
- GAP-020 tool policy
- GAP-024/025 events/jobs
- GAP-026 knowledge governance

### Tier 2 — production/business hardening

- GAP-027 retention
- GAP-029 packaging
- GAP-030 SLO
- GAP-031 legal/platform
- GAP-032 onboarding readiness
- GAP-033 confidence
- GAP-034 learning loop
- GAP-035 i18n/timezone
- GAP-036 content approval
- GAP-037 anti-spam

A gap must not disappear without a closure record.

## Phase A update — 2026-10-05

Owner scale/cost decisions now constrain all open gaps:

- Phase 1 = 10 active customer businesses.
- Phase 2 = 50 active customer businesses.
- Prefer the lowest sustainable cost and use free capacity first only where provider terms, privacy, availability, recovery and quality fit the workload.
- Do not invent per-customer traffic to close `GAP-028`; measure it and keep the model parametric until pilot telemetry exists.

`GAP-028 Cost Model` remains **HIGH PRIORITY OPEN**, but its required model and units are now defined in `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md` §12.8. The next closure evidence is measured pilot usage plus current provider pricing, not an infrastructure guess.

`GAP-014 Colab Feasibility` is narrowed: free Colab is **not** a candidate for the always-on synchronous customer path because current official Colab policy does not guarantee resources and limits free managed runtime/session behavior. It remains a candidate for interruptible asynchronous batch, development and evaluation workloads where durable job state lives outside Colab and interruption is recoverable.

`GAP-013 AI Runtime / Model Gateway` must explicitly support provider/runtime substitution between production API inference and opportunistic batch compute. Current candidates include Workers AI, direct providers, paid OpenRouter or other APIs for synchronous use, and Colab/free developer capacity where the workload permits. No candidate is selected until Vitreum-specific evals prove Persian quality, grounding/tool behavior, latency, privacy fit and unit cost.


## FOUNDATION-GAP-001 — Instagram / Social Growth Effectiveness Model

Type: PRODUCT + DOMAIN + EVIDENCE
State: **FOUNDATIONAL / HIGH PRIORITY OPEN**

Question:
What interventions should Vitreum recommend or execute to improve each customer's actual business outcomes through Instagram/social channels, and which apparent growth tactics are platform guidance, empirical evidence, customer-specific evidence, testable heuristics or unsupported folklore?

Why this is foundational:
The existing Coach, Content, Community, Conversation and Measure architecture can be internally correct while optimizing the wrong activities. Follower count, posting cadence, comments and Story interactions are not the product objective by themselves.

Required closure evidence:

1. outcome hierarchy from business result -> conversion -> relationship -> qualified audience -> content/distribution -> activity;
2. segment/context map (e.g. local services vs ecommerce vs creator/professional services);
3. current official Instagram/Meta platform guidance/policy evidence;
4. credible empirical synthesis for content, engagement, influencer/collaboration and measurement where available;
5. explicit rejection/uncertainty for unsupported numeric rituals and spam-like growth tactics;
6. representative Vitreum eval/experiment set;
7. baseline strategy library expressed as hypotheses, not universal rules;
8. customer-specific measurement/learning loop tied to downstream business outcomes.

Owner-provided coach schedules are `ANECDOTE` only and may seed hypotheses. They must not be treated as ground truth.

This gap precedes further closure of GAP-007 Coach Plan Contract, GAP-009 Community Feasibility, GAP-018 Evaluation and GAP-023 Attribution because those capabilities need to know what “effective growth” means.


## FOUNDATION-GAP-002 — Whole-Product Operating Concept / Capability Composition

Type: PRODUCT + SYSTEMS + SERVICE DESIGN
State: **FOUNDATIONAL / HIGH PRIORITY OPEN**

Question:
What exact product is Vitreum operationally: which customer-facing capabilities are required/optional, which configurations and operating modes are valid, what information/authority crosses each capability boundary, and what happens in normal, disabled, degraded, manual/external and failure scenarios?

Why this is foundational:
A list of bounded contexts can be internally coherent while still omitting valid product configurations, user/service dependencies and off-nominal cases. Product completeness must not depend on the founder remembering every possible relationship or missing-input scenario.

Current owner decision:

- Admin is required in the current Vitreum product concept.
- Coach is not necessarily active for every customer.
- Content is not necessarily active for every customer.
- No mandatory Coach -> Content -> Admin linear chain may be assumed without evidence.

Required closure evidence:

1. mission/measures-of-effectiveness and actor/external-system map;
2. customer-facing capability/module map distinct from bounded contexts;
3. required/optional variability and supported configuration matrix;
4. active/disabled/paused/degraded/manual-external operating modes;
5. N²-style material interface matrix with explicit `NONE` cells;
6. information-authority map: business facts vs strategy/experiment vs scoped directives vs conversation state vs assets vs outcome truth vs authorization;
7. key service blueprints;
8. nominal/off-nominal scenario catalogue;
9. content source + deliverable model including no-source and CaptureBrief cases;
10. large-media acquisition/lifecycle/revocation concept;
11. approval/authorization map;
12. business-outcome truth contract;
13. export/retention/recovery/exit concepts;
14. every unresolved scenario/interface traced into existing or new GAPs.

Recognized analysis basis:
ISO/IEC/IEEE 15288 concept definition, ISO/IEC/IEEE 29148 ConOps/stakeholder needs, ISO/IEC 26550 variability, OMG BACM capability/process/product distinctions, NASA N² interface analysis, Service Blueprinting and nominal/off-nominal operational scenarios. These are lenses, not new planning authorities or runtimes.

Detailed research dossier: `VITREUM_WHOLE_PRODUCT_OPERATING_CONCEPT_RESEARCH.md`.

This gap must be closed before Phase A is declared frozen.

## Phase 1D update — limited fallback research — 2026-11-20

### GAP-009 — Community / Outbound Growth Feasibility

State: **PARTIALLY CLOSED — EXECUTION ROUTE SELECTED, LIVE FALLBACK QUALIFICATION PENDING**

Current disposition:
- Zernio is frozen as the official social transport provider.
- Official gaps remain for Instagram Follow/Unfollow and arbitrary external top-level Comment; Instagram Like/comment-like is not treated as generally available because the current Zernio surface is limited release.
- For only those missing Community writes, the selected research candidate is the maintained `instagrapi/aiograpi` private-mobile family behind a narrow `NarrowFallbackAdapter`.
- The existing hardened Mode A `instagrapi` implementation is the Phase 1E live-test starting point because it already has Vitreum live evidence for saved-session reuse, Like, Comment and comment-like.
- Current `aiograpi` is the production-runtime challenger after parity because it is actively maintained and async.
- Headless/Playwright is rejected as the primary fallback due to higher browser/fingerprint/DOM/operations burden with no required-action advantage while private-mobile remains functional.
- Hosted public-data APIs such as HikerAPI are discovery/read candidates, not customer-identity write executors.
- New private-mobile products such as molkex/instagram-private-api and igpapi remain watch-list alternatives because current Vitreum live proof, public commercial terms and supplier maturity are weaker.
- A `NO_FALLBACK` outcome remains mandatory if live testing shows unacceptable account restriction/challenge/recovery risk.

Required next evidence:
- Phase 1E live Follow/Unfollow proof on authorized QA accounts;
- current session/device/network stability;
- read-back and rollback;
- challenge/restriction incidence;
- recovery behavior without repeated login;
- only then decide whether fallback is commercially acceptable.

Owner update on 2026-11-20:
- `vitreum_1` has been restored by the owner and can return to the QA candidate pool.
- This is not yet a fresh private-session health proof; Phase 1E must validate the saved session non-destructively before any write.

### GAP-028 — Cost Model

State: **FALLBACK INCREMENTAL COST ENVELOPE CLOSED FOR 50/100; WHOLE-PRODUCT COST REMAINS OPEN**

Current fallback planning envelope, assuming every customer account requires the fallback:
- dedicated stable ISP/static-residential proxy per account;
- Decodo current dedicated static-residential reference: 50 IPs = $135/mo; 100 IPs = $260/mo;
- Hetzner CX23 + Primary IPv4 reference worker = $7.09/mo;
- one worker is only a floor; two workers are an availability envelope, not a throughput claim.

Incremental narrow-fallback envelope:
- 50 accounts: **$142.09–$149.18/month**;
- 100 accounts: **$267.09–$274.18/month**.

One-VPS-per-account reference:
- 50 accounts: **$354.50/month**;
- 100 accounts: **$709.00/month**;
- rejected as default because it is costlier and still carries datacenter-ASN reputation risk.

Managed headless reference including the same dedicated proxy pool:
- 50 accounts: **$160–$485/month**, depending on measured browser concurrency tier;
- 100 accounts: **$285–$610/month**;
- not selected because browser concurrency has not been measured and headless carries higher maintenance/fingerprint risk.

Do not infer action quotas or worker capacity from these costs. Phase 1E must measure actual load/restriction behavior before production sizing.

### GAP-037 — Community Engagement Anti-Spam Strategy

State: **OPEN — SAFETY BASELINE NARROWED**

Binding baseline from fallback research:
- no fixed follow/like/comment quotas from folklore;
- serialize fallback writes per account;
- preserve saved session/device/network identity;
- treat 429, PleaseWaitFewMinutes, FeedbackRequired and ChallengeRequired as stop/pause signals, not retry prompts;
- no repeated fresh login loops;
- no automatic proxy rotation during challenges;
- disable an action/account cohort if measured restriction risk is unacceptable;
- optimize for business-relevant outcomes, not raw action volume.

Detailed authority:
- `VITREUM_PHASE1D_FALLBACK_RESEARCH_2026-11-20.md`.

## Phase 1F / GAP-009 current update — revised 2026-11-30

### GAP-009 — Community / Outbound Growth Feasibility

State: **OPEN — TEST SCAFFOLD IMPLEMENTED; SELF-HOSTED BROWSER + STATIC ISP LIVE QUALIFICATION PENDING**

Phase 1F did **not** close the final Coach or Community contract. The current implementation supplies research/evaluation scaffolding only. Final Coach behavior, output structure, directive schema, action vocabulary, ranking, timing, scheduling, learning and execution policy remain open.

The current test scaffold exercises provisional concepts including:
- a `NicheProfile` research input;
- a persistent Community Index hypothesis;
- multi-source public discovery;
- deterministic safety/eligibility gates;
- separate target-relevance and opportunity grades;
- a provisional action vocabulary and `CommunityDirective` test object;
- fail-closed execution-route states;
- cooldown/saturation/timing experiments without a universal quota;
- downstream outcome-oriented evaluation fixtures.

These are test instruments, not finalized product contracts. `VITREUM_PHASE1F_COMMUNITY_COACH_SPEC_2026-11-20.md` is explicitly marked non-final.

Current execution position after the 2026-12-01 consolidation:
- **Browser control:** Vitreum owns a generic Chrome controller in `src/goose_video_studio/vitreum_browser/`; it manages stable profile directories, one active runtime slot, and Chrome-native proxy bind/clear through an injectable runtime backend.
- **Current test runtime:** a normal persistent Chrome used only as the development/test reference runtime.
- **Current qualified route:** `owner_vless_test_route_1`; observed exit `104.28.219.196`, United States / Missouri, Cloudflare AS13335; browser-local routing, profile continuity and fail-closed behavior passed.
- **Immediate account step:** recreate the same route, require the same exit IP, activate `vitreum_1`, and perform one read-only account-health/restriction check with no Instagram writes.
- **Android:** deferred historical fallback only; it does not gate the current path.
- Do not restart managed-browser/provider matrices. Those reports remain historical evidence only.

Network/account-state conclusion:
- customer identity is represented by a durable Chrome profile plus an explicit route binding;
- the control layer is independent of provider/runtime host and does not implement provider credentials or Instagram logic;
- one runtime slot can serialize multiple durable profiles; production may later use more than one slot without changing the controller contract;
- no silent route migration, IP substitution, country fallback or proxy rotation is allowed for an account step;
- short QA proves functional architecture only, not long-term account safety.

Current qualification path:
1. generic Chrome controller implementation and focused tests;
2. current test-route receipt is already PASS;
3. next chat recreates `owner_vless_test_route_1` and verifies exit `104.28.219.196`;
4. use `vitreum_1` only for one login/read-only account-health check;
5. hard-stop on any challenge/restriction/recovery/wrong-account/wrong-route signal and stop for owner review;
6. later production route procurement and multi-customer runtime packaging remain separate work;
7. Community Coach remains a test simulation, not final product behavior.

Current authority:
- `HANDOFF_CURRENT.md` — single continuation authority;
- `VITREUM_BROWSER_CONTROL_ARCHITECTURE_2026-12-01.md` — generic Chrome control contract;
- `VITREUM_WP1_ROUTE_QUALIFICATION_RUNBOOK_2026-11-30.md` — current route receipt and pre-account gate;
- `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md` — current QA identities and `vitreum_1` allocation;
- `VITREUM_PROXY_PROVIDER_ACCOUNT_STATE_2026-11-30.md` — provider pricing/entitlement reference;
- `VITREUM_PHASE1F_COMMUNITY_COACH_SPEC_2026-11-20.md` — non-final Coach/Community test scaffold.

Earlier Android-vs-Browser, managed-browser, private-mobile and provider-matrix documents remain historical research only.

Infrastructure/cost constraint:
- target remains approximately 10 active customer businesses;
- prefer one modest general-purpose server plus pooled/on-demand workers; no GPU;
- queued/serialized stateful actions are acceptable;
- do not require one permanent VM/browser/emulator/worker per customer by default;
- no exact production VPS size/price is frozen until Gate 0 and live active-resource measurements are available.

Still empirical/pilot dependent:
- causal business lift;
- learned ranking weights;
- production numeric quality thresholds;
- exact customer-specific cooldowns;
- action-rate safety ceilings;
- customer-specific timing.

### FOUNDATION-GAP-001 — Instagram / Social Growth Effectiveness Model

State: **OPEN — CURRENT TEST BASELINE ONLY; FINAL COACH EFFECTIVENESS MODEL NOT CLOSED**

Phase 1F currently provides research hypotheses and test fixtures such as:
- an evidence taxonomy separating platform/provider contract, platform guidance, Business Truth, first-party evidence, verified public data, outcomes, experiments, external research, heuristics and anecdotes;
- a working business-outcome priority that values downstream business results over raw activity counts;
- rejection of fixed engagement rituals/follow-back farming as a default test assumption;
- representative cross-segment ranking fixtures;
- customer-specific outcome learning as a hypothesis rather than a universal social-growth formula.

None of that freezes final Coach behavior, output schema, action mix, ranking, timing, scheduling or causal model. External research is contextual evidence, not universal causal truth; final product behavior must be discovered through product design and customer/pilot evidence.

### GAP-037 — Community Engagement Anti-Spam / Safety Strategy

State: **OPEN — SAFETY PRINCIPLES RETAINED; FINAL COMMUNITY BEHAVIOR AND GUARDRAILS NOT CLOSED**

Current test/safety principles:
- safety, exclusion, brand and route gates precede any experimental action selection;
- no action should be emitted merely to satisfy a quota;
- current comment tests require contextual value;
- current Follow tests require a durable relationship rationale;
- Unfollow is not treated as follow-back farming;
- restriction/challenge signals stop/pause testing;
- any numeric ceiling/range is a temporary test guardrail, never a finalized growth target.

Detailed test/research references:
- `VITREUM_PHASE1F_COMMUNITY_COACH_SPEC_2026-11-20.md`;
- `VITREUM_COMMUNITY_RANKING_EVAL_V1.json`.



## Whole-product gap expansions — 2026-10-05

Do not duplicate the following concerns; expand their existing GAP closure criteria:

- **GAP-007 / GAP-008 / GAP-020** — strategy-to-operation must define typed/scoped/versioned/approved Coach directives, action authorization and manual/external work items; Coach must not silently mutate Admin prompts or permanent business knowledge.
- **GAP-011 / GAP-012** — media/content intake must cover direct resumable upload, optional cloud import, existing local source-gateway pattern, hybrid ingestion, no-media mode, CaptureBrief, asset lifecycle, original/proxy/project/final identities and revocation/deletion.
- **GAP-023** — attribution must accept actual business outcomes beyond platform analytics (booking, qualified lead, sale/revenue, repeat/website/manual outcome) without requiring every external connector in V1.
- **GAP-029** — packaging/entitlements must model valid product configurations and required/optional capabilities, not only pricing labels.
- **GAP-031** — legal/platform/content rights must include asset ownership/license, likeness/consent, music/partner rights, generated/edited provenance, AI disclosure and revocation propagation.
- **GAP-032** — onboarding/readiness must include how customers provide business context, outcome definitions, media/assets and optional external-system connections; no giant-upload assumption may be hidden.
- **GAP-036** — content approval must distinguish brief approval, generated/edit approval, publish approval and any sensitive likeness/AI-media approval.

### Foundational ordering correction

Before Tier 0 is closed, resolve in order:

1. `FOUNDATION-GAP-001` — what effective business/social growth means and what interventions are evidence-worthy;
2. `FOUNDATION-GAP-002` — what whole product operates around those outcomes, in which configurations/modes, with which explicit interfaces;
3. then close the dependent Tier-0 capability/architecture gaps using the resulting operating concept.
