# Vitreum P1-04.1 — Admin / Business Knowledge Gate-A Decision Packet

**Date:** 2026-12-09
**Branch:** `task/p1-04-1-admin-conversation`
**Shrimp task:** `2bbead95-19d3-4117-89f1-e23b9596f830`
**Gate:** A — research / product-contract only
**Downstream reconciliation:** P1-03.2
**Status:** Proposed Admin product contract; **not** a final Conversation Engine, shared RAG API, model choice, or production AI binding.

---

## 1. Executive decision

The recommended Phase-1 Admin design is **hybrid**:

1. **Build and own in Vitreum**
   - tenant-bound Business Knowledge semantics and governance;
   - durable conversation state;
   - owner-question / resume semantics;
   - explicit KnowledgeChangeProposal approval;
   - deterministic booking/commerce/social action boundaries;
   - event replay, idempotency, audit, recovery and human escalation;
   - a customer-facing Knowledge Studio / Inbox vocabulary that hides provider internals.

2. **Reuse the existing official provider boundary**
   - Zernio remains the Instagram event/action transport and provider evidence layer;
   - Vitreum remains authoritative for tenant identity, business truth, conversation state, policy, action intent, escalation and audit.

3. **Buy / route replaceable AI capabilities**
   - generation, embeddings/reranking and speech recognition may be managed capabilities;
   - the final shared provider/model/RAG stack is **OPEN** and belongs to P1-03.2 after Admin/Coach/Content requirements are reconciled.

4. **Do not buy a full support/DM platform as the Admin brain**
   - Intercom, Gorgias, ManyChat and beauty-booking products provide useful interaction patterns;
   - replacing Vitreum semantics with their workflow/knowledge state would duplicate tenant truth, fracture product authority and create lock-in.

The primary product principle is:

> **Conversation state is not model memory, and Business Truth is not chat history.**

A customer message, an owner's ad-hoc reply, a transcript, an old price page, an example response, a campaign directive and a current approved price are different information classes and must remain different.

---

## 2. Authority and codebase evidence

### 2.1 Current product authority

The integrated baseline defines Admin Core as the required customer-relationship/social domain and assigns it inbound DM/comment handling, tenant routing, durable conversation state, Business Knowledge retrieval, grounded reply/escalation, human escalation, booking/commerce boundary semantics, deterministic authorized writes and audit/recovery.

It separately defines:
- Business Knowledge / Knowledge Studio;
- Conversation & Relationship Engine;
- Booking / Commerce Operations;
- Admin / Social Execution;
- Human / Owner Escalation;
- AI Runtime / Model Gateway.

The baseline also requires knowledge provenance, version/effective time, approval and tenant ownership, and states that deterministic operational truth must not come from stale embeddings.

**Repository evidence**
- `VITREUM_PHASE1_PRODUCT_TECH_EXECUTION_BASELINE_2026-12-09.md`, especially §§4, 6, 22–29, 42–44.
- `VITREUM_WHOLE_PRODUCT_ARCHITECTURE.md`.
- `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`.

### 2.2 Current Admin implementation

The current Admin prototype already has several correct invariants:

- `src/goose_video_studio/vitreum_admin/core.py`
  - durable provider-event ingestion;
  - approved Business Truth separated from style examples and pending knowledge candidates;
  - a replaceable `ResponseModel` protocol;
  - a separate `SocialTransport` protocol;
  - one persisted response command per event;
  - deterministic idempotency key;
  - provider retry reuses the same command without rerunning model inference;
  - low-confidence, empty, model-escalated or unapproved-truth decisions fail closed.

- `src/goose_video_studio/vitreum_admin/zernio.py`
  - accepts only verified incoming Instagram `message.received` semantics;
  - provider payload does not choose Vitreum tenant identity;
  - outbound send uses fixed account/conversation identity plus an idempotency key;
  - provider send must return a platform message identity.

- `tests/unit/test_vitreum_admin.py`
  - proves restart durability;
  - proves historical owner chat/style does not become Business Truth without approval;
  - proves unapproved factual use escalates without send;
  - proves provider retry does not trigger a second model decision;
  - proves unverified events are rejected.

- `tests/unit/test_vitreum_admin_zernio.py` and
  `tests/unit/test_vitreum_admin_live_runtime.py`
  - prove Zernio event normalization, send contract, idempotency and fail-closed escalation.

GitNexus was refreshed at exact pre-research HEAD `6a86f0718c417dcdb94a565da5f54f1baf9d12f4`; `AdminCore` structural context was exact and compact, reinforcing that the current model/store/transport separation is a useful boundary to preserve.

### 2.3 Current gaps

The prototype is **not yet the desired Conversation Engine**:

- `business_truth` is a flat mutable tenant/key/value table:
  - no immutable knowledge versions;
  - no effective-from/effective-until interval;
  - no supersession chain;
  - no explicit temporary promotion/override semantics.
- knowledge candidates are unstructured text with only pending/approved state.
- escalations are open records without a durable OwnerQuestion/resume lifecycle.
- conversation lifecycle is inferred from messages/events; it is not first-class durable product state.
- no booking/tool boundary is modeled.
- no explicit image/file wait.
- no voice knowledge ingestion lifecycle.
- no contradiction or stale-source policy.
- no tests yet for owner answer/resume, wrong-tenant routing, overlapping updates, stale prices, temporary promotions or multi-message waits.

The current modern frontend exposes Instagram connection and the Instagram Coaching login/activation surface (formerly called Advanced Interaction), but no mature Inbox or Business Knowledge surface. This means Gate B can design those surfaces without preserving an established Knowledge Studio UI, while keeping the current rule: **customer language must not expose Zernio/provider implementation details**.

---

## 3. Real business workload evidence

### 3.1 Permanent makeup / beauty

Representative PMU studio FAQs repeatedly cluster around:

- exact service and price;
- initial session vs touch-up pricing;
- deposit amount and whether refundable;
- cancellation/reschedule/no-show window;
- how to book;
- service duration;
- whether prior pigment/tattoo requires photo review;
- pre-care and aftercare;
- touch-up timing;
- suitability / contraindication questions;
- location;
- payment methods;
- whether consultation is required.

Examples reviewed include Boss Brows, Pretty In Ink, Brows By Katrina, Microblading OKC, Studio B Brows and others.

Important finding: studios often disagree on exact windows, prices, deposits, eligibility rules and touch-up terms. That disagreement is valuable product evidence: **Vitreum must never treat generic web PMU information as tenant Business Truth.** For safety-sensitive or commercial rules it may relay only the tenant's current approved policy, otherwise ask/escalate.

Representative real DM shapes:

| Customer DM | Required information class | Safe Admin behavior |
|---|---|---|
| «هزینه فیبروز ابرو چقدره؟» | current structured price + qualifiers | answer exact approved current price; cite service/version internally |
| «تاچ‌آپ هم توی قیمت هست؟» | structured service/package rule | answer current package rule; never infer from old FAQ |
| «بیعانه پس می‌دید؟» | cancellation/deposit policy | deterministic current policy |
| «باردارم، می‌تونم انجام بدم؟» | safety/eligibility policy | relay exact approved policy only; ambiguous/medical case escalates |
| «این ابروی قبلیم قابل کاوره؟» + photo | conversation media + service eligibility workflow | WAITING_FOR_IMAGE / human review policy; never invent eligibility |
| «بعدش چند روز نباید خیس بشه؟» | approved aftercare procedure | grounded retrieval from current approved aftercare source |
| «فردا وقت دارید؟» | booking availability | booking source/tool or handoff; never RAG/model guess |
| «لوکیشن کجاست؟» | deterministic business fact | structured lookup |
| «قیمت توی هایلایت ۵ بود، الان گفتید ۷؟» | contradiction/current-vs-stale evidence | answer only after current version is established; surface stale source |

### 3.2 Local service

Examples include salons, repair/service businesses, studios and appointment businesses. Common DM classes:

- service area / location;
- fixed price vs “starting at” vs quote-required;
- hours;
- next available slot;
- duration;
- cancellation/reschedule;
- what customer should prepare;
- whether a specific condition/item can be serviced;
- photo/request-for-details before quote;
- urgent/emergency request;
- repeated-customer preferences.

Key distinction: a model may classify intent and write natural language, but **availability, route/service area, quote formula, appointment identity and transactional state are deterministic sources/tools**.

### 3.3 Commerce

Commerce DMs commonly require:

- product facts and compatibility;
- stock/variant availability;
- shipping policy;
- return/refund policy;
- order status;
- address changes;
- cancellation;
- promotion eligibility.

Gorgias demonstrates a useful pattern: intent -> skill/instruction -> knowledge or deterministic order data -> respond/action/handoff. Vitreum should adopt the separation, not Gorgias's product state.

Order state, inventory, cancellation and address mutation must come from an authorized commerce source/tool. Static RAG is not an order database.

---

## 4. Information model — what must remain separate

### 4.1 Class A — deterministic current Business Truth

Use structured authoritative fields for facts whose current value can be modeled and whose wrong answer has material customer/business impact:

- service/product identity;
- current price, currency, price mode (fixed / from / range / quote-required);
- service duration;
- location, hours, contact;
- deposit rules;
- cancellation/reschedule/no-show rules;
- refund rules;
- booking URL / booking provider reference;
- current promotion with scope and validity;
- approved eligibility/contraindication policy statements;
- owner-approved escalation rules;
- service availability flags.

**Rule:** if a deterministic current source exists, retrieval text cannot override it.

### 4.2 Class B — approved retrieval content

Longer content suitable for lexical/semantic retrieval:

- service descriptions;
- detailed FAQ;
- pre-care;
- aftercare;
- procedure descriptions;
- long policy explanations;
- approved internal instructions;
- approved product usage information.

Every retrievable unit must carry tenant, source/provenance, approval state, version and effective-time metadata.

### 4.3 Class C — style / exemplar

- approved owner replies;
- tone, brevity and terminology examples;
- brand phrases.

Style examples can shape wording but **cannot establish facts**. A historical owner reply saying “Haircuts are $50” is not automatically a current price record.

### 4.4 Class D — conversation-local context

- customer request;
- customer-supplied details;
- media/images;
- stated preferences;
- current booking intent;
- temporary clarification;
- latest conversation history.

Conversation-local context can resolve the current thread but does not silently mutate permanent knowledge.

### 4.5 Class E — scoped directive

A campaign or temporary response directive may affect one campaign, segment, period or thread. It is not permanent Business Truth. It must have explicit scope and expiry.

### 4.6 Class F — proposed knowledge change

A candidate extracted from:
- owner text;
- owner voice;
- owner correction during escalation;
- imported document changes;
- repeated conversation evidence.

It is **not answerable truth until policy says it is approved**.

---

## 5. Proposed knowledge record semantics

This is a semantic requirement, **not a frozen shared API/schema**.

An answerable knowledge record needs at least:

- stable record identity;
- tenant identity;
- semantic kind;
- semantic slot / subject;
- normalized structured value where applicable;
- display text where applicable;
- units/currency/qualifiers;
- source/provenance;
- source timestamp;
- created-by identity/type;
- approval state and approver;
- effective-from;
- effective-until or open-ended validity;
- supersedes / superseded-by relation;
- temporary/promotion scope when relevant;
- review-due / staleness metadata where applicable;
- risk class;
- optional source artifact reference;
- audit history.

### 5.1 “از امروز...” update semantics

Example owner input:

> «از امروز قیمت فیبروز ۶ تومنه، قیمت قبلی رو دیگه نگو.»

Required behavior:

1. capture raw owner input as source evidence;
2. parse a **proposal**, not a direct silent mutation;
3. identify semantic slot `service:microblading.price`;
4. normalize `6` + colloquial currency meaning with owner-visible rendering;
5. infer proposed `effective_from = now` because the owner explicitly said “از امروز”;
6. identify the current overlapping record;
7. show a diff:
   - old current value;
   - new proposed value;
   - effective time;
   - source;
8. owner/authorized operator approves;
9. create a new immutable version;
10. close the old version's effective interval;
11. retrieval excludes the old price for current-time questions but retains it for audit/history.

If the owner says:

> «این هفته فیبروز ۵.۵، از شنبه برگرده ۶»

the update is a **temporary override** with explicit effective interval. It must not destroy the base price.

### 5.2 Contradiction policy

A contradiction exists when two approved/current candidates for the same semantic slot overlap in scope/effective time and cannot both be true.

For high-impact slots (price, refund/cancellation, deposit, safety/eligibility, booking rule):
- overlapping conflict makes the slot **not safely answerable**;
- Admin asks the owner/authorized operator to resolve it;
- model “confidence” cannot resolve the conflict.

For long-form low-risk content:
- retrieval may return multiple passages, but a contradiction signal must be surfaced to the decision layer;
- if the answer depends on the conflict, ask/escalate.

### 5.3 Staleness policy

Do not use one global “older than N days = stale” rule.

Each source/record class may define:
- source freshness behavior;
- expected review cadence;
- review-due date;
- hard-expiry vs soft-warning behavior.

Examples:
- booking availability: always live/tool-backed;
- current price: versioned structured truth;
- temporary promotion: hard expiry;
- website import: source sync timestamp and stale alert;
- general aftercare document: owner-defined review cadence.

A stale embedding is never sufficient evidence to override a current structured record.

---

## 6. Knowledge entry UX requirements

### 6.1 Text — “Quick update”

Owner should be able to type naturally:

- «ساعت کاری جمعه‌ها ۱۰ تا ۲ شد.»
- «از امروز قیمت نانو بروز ۷.۵ هست.»
- «دیگه برای کنسلی زیر ۴۸ ساعت بیعانه برنمی‌گرده.»
- «برای مشتری‌ای که قبلاً تتو داره اول عکس بخواه.»

Vitreum should:
1. parse proposed changes;
2. display normalized fields;
3. show affected old truth and impact;
4. detect conflicts;
5. require approval according to risk policy;
6. publish a new version only after approval.

### 6.2 Structured forms

Structured entry remains necessary for:
- service catalog;
- price/deposit;
- duration;
- hours/location;
- cancellation/refund;
- booking configuration;
- promotion window;
- safety/eligibility rules.

Natural language is faster for owners; structured review makes business meaning explicit.

### 6.3 Source documents / URLs

Imported or synced material is evidence/content, not automatically authoritative for every field.

Requirements:
- source ownership and tenant binding;
- last successful sync;
- sync failure alert;
- provenance at chunk/record level;
- ability to disable a source;
- re-index/version without losing audit history;
- contradiction detection against current structured truth.

Intercom's current Knowledge product explicitly exposes source freshness/sync state and warns on sync failures; this is a strong pattern to adopt.

### 6.4 Voice

Voice input should optimize owner convenience, especially Persian SMB owners, but **ASR output is a proposal source, not Business Truth**.

Required flow:

```text
owner audio
→ tenant-bound source artifact
→ ASR transcript + language metadata
→ semantic normalization
→ candidate change(s)
→ conflict/impact check
→ owner review
→ explicit approval
→ new knowledge version
```

For a low-risk note the owner may choose “save as note,” but answerable truth still follows governance.

---

## 7. Persian voice requirements and evaluation

Current managed candidates include:
- OpenAI's current `gpt-transcribe` workflow;
- Google Cloud Speech-to-Text Chirp models with `fa-IR` support;
- Azure Speech with `fa-IR` support.

**Provider selection remains OPEN for P1-03.2.**

Admin-specific evaluation must emphasize business meaning, not only WER.

### 7.1 Required voice benchmark cases

Include:
- colloquial Persian;
- Persian/English code-switching;
- PMU terms such as microblading, nano brows, shading, touch-up, retinol;
- brand/service proper nouns;
- noisy phone recordings;
- numbers and currency;
- decimal prices;
- date/time;
- negation;
- correction;
- temporal modifiers.

Examples:

1. «از امروز فیبروز نچرال شش تومنه، قیمت قبلی رو دیگه نگو.»
2. «شیدینگ هفت و نیمه ولی تا جمعه شیش و هشته.»
3. «نه، گفتم تاچ‌آپ بعد شش هفته، نه شش روز.»
4. «برای کسی که قبلاً PMU داشته اول عکس بخواه.»
5. «جمعه‌ها only by appointment هستیم.»

### 7.2 Metrics

Primary:
- semantic slot identification accuracy;
- numeric/currency accuracy;
- temporal modifier accuracy;
- negation/correction accuracy;
- service/entity accuracy;
- proposed-change correctness.

Secondary:
- WER/CER;
- punctuation;
- language detection;
- latency;
- cost.

Hard requirement: **no voice transcript can directly overwrite answerable high-impact truth without the governed approval path**.

---

## 8. Durable conversation contract proposal

This is a **product-state proposal**, not final implementation/API.

### 8.1 Separate three state machines

Do not collapse these into one status.

#### A. Provider event processing
- RECEIVED
- DEDUPED / ALREADY_SEEN
- READY
- PROCESSING
- PROCESSED
- FAILED_RETRYABLE
- DEAD_LETTER / OPERATOR_REVIEW

#### B. Conversation lifecycle
- READY_TO_DECIDE
- WAITING_FOR_CUSTOMER
- WAITING_FOR_IMAGE_OR_FILE
- WAITING_FOR_OWNER
- WAITING_FOR_BOOKING_CONFIRMATION
- HUMAN_OWNED / ESCALATED
- COMPLETED

#### C. Outbound command delivery
Preserve the current good pattern:
- PENDING
- RETRYABLE
- SENT
- ESCALATED / CANCELLED

A provider outage must not cause a new model decision for a command that was already decided and persisted.

### 8.2 State is durable product data

The authoritative state must survive:
- process restart;
- host restart;
- provider outage;
- model outage;
- duplicate webhook;
- delayed owner response;
- customer sending a second message while waiting;
- replay/redelivery.

Model/provider chat memory may be used as an optimization but cannot be authoritative state.

### 8.3 Event identity and tenant isolation

Required ingress order:

```text
verified provider event
→ resolve account/profile to exact Vitreum tenant
→ verify route/account ownership
→ normalize stable provider event/message identities
→ persist/dedupe
→ load tenant-scoped conversation
→ decision
```

Never accept tenant/account routing from model text.

Wrong-tenant/account mismatch must fail closed before any cross-tenant retrieval or outbound action.

### 8.4 Multi-message behavior while waiting

If a conversation is WAITING_FOR_OWNER and the customer sends another message:
- persist it;
- keep the owner question linked to the conversation;
- re-evaluate whether the new customer message resolves/changes the missing information;
- mark obsolete owner questions as superseded instead of silently answering the old turn;
- on resume, use the **latest current Business Truth** while preserving the original evidence snapshot for audit.

---

## 9. Reply / follow-up / escalate decision semantics

Proposed decision classes:

- **ANSWER** — sufficient approved truth/evidence exists.
- **ASK_CUSTOMER** — a bounded missing customer field can resolve the request.
- **WAIT_FOR_MEDIA** — photo/file is explicitly required by policy.
- **ASK_OWNER** — Business Truth/policy is missing, conflicting, stale beyond policy or requires owner judgment.
- **BOOKING_HANDOFF** — booking source/tool is required.
- **COMMERCE_ACTION** — authorized deterministic commerce action/source is required.
- **HUMAN_HANDOFF** — sensitive/exceptional case requires a person.
- **NO_ACTION** — duplicate/non-actionable/system event.

The model may propose a decision, but deterministic policy can override it.

### 9.1 Decision input requirements for P1-03.2

Admin needs the shared AI/RAG layer to accept enough context to reason over:

- tenant-scoped inbound customer message;
- durable conversation state;
- recent bounded conversation history;
- current structured truth snapshot;
- retrieved approved evidence with provenance/version/effective time;
- style guidance separately from facts;
- allowed deterministic tool/action descriptors;
- policy/escalation constraints;
- language/locale;
- known missing fields.

### 9.2 Decision output requirements for P1-03.2

Admin needs a result that can represent:

- proposed decision class;
- draft customer reply;
- exact truth/evidence references used;
- uncertainty / missing fields;
- requested customer clarification;
- owner-question proposal;
- requested deterministic action/tool intent;
- non-authoritative knowledge-change candidates;
- safety/policy reason;
- no hidden state mutation.

Names and wire formats are deliberately **not frozen** here.

---

## 10. Owner Question / resume contract proposal

### 10.1 OwnerQuestion

Semantically needs:
- stable question identity;
- tenant;
- conversation;
- triggering inbound event/message;
- reason category;
- concise owner-facing question;
- evidence/conflict summary;
- created time;
- state: OPEN / ANSWERED / SUPERSEDED / CANCELLED;
- authorized responder identity;
- answer text/structured answer;
- answer time;
- optional one-turn response;
- optional linked KnowledgeChangeProposal.

### 10.2 Resume behavior

When owner answers:
1. persist owner answer;
2. decide whether it is:
   - current-conversation-only guidance; or
   - a proposed permanent knowledge change;
3. re-resolve latest current knowledge for time-sensitive facts;
4. resume the original conversation deterministically;
5. create at most one outbound command for the resumed decision;
6. preserve full audit correlation.

The conversation can resume even if the owner chooses **not** to make the answer permanent.

---

## 11. KnowledgeChangeProposal lifecycle

Recommended states:

- DRAFT
- NEEDS_REVIEW
- APPROVED
- REJECTED
- SUPERSEDED
- APPLIED

Proposed change contains:
- source (owner text/voice/correction/document/import);
- normalized target semantic slot;
- old current value/version;
- proposed value;
- effective time/scope;
- conflict information;
- risk class;
- approval requirement;
- audit identity.

### Critical rule

> An owner's response during a customer escalation must **not silently become permanent knowledge**.

Recommended owner UX:
- **Answer this customer only** — default for ad-hoc owner assistance.
- **Answer + propose knowledge update** — creates a reviewable diff.
- **Approve update** — explicit separate act for high-impact truth.

---

## 12. Deterministic booking / commerce / action boundary

### 12.1 Booking

The AI may understand:
- customer intent;
- requested service;
- preferred day/time;
- missing booking details.

It must not invent:
- live availability;
- appointment identity;
- provider confirmation;
- deposit/payment state.

Availability and booking mutation require a deterministic booking source/tool.

Phase-1 recommendation:
- define the generic booking boundary now;
- support booking link / owner handoff as the baseline;
- add Fresha/Vagaro/GlossGenius or another connector only when customer evidence justifies it;
- do not build speculative per-vendor booking integrations before pilot demand.

### 12.2 Commerce

Inventory/order status/cancellation/address change/refund execution must use deterministic authorized sources/actions. RAG can explain policy but cannot manufacture transactional state.

### 12.3 Instagram/social

Preserve existing rule:
- Vitreum decides;
- Zernio transports;
- provider delivery evidence updates command/audit state;
- model prose never supplies tenant/account/conversation routing identifiers.

---

## 13. Safety-sensitive beauty behavior

PMU/beauty conversations can contain health and suitability information. Studios publish different contraindication and aftercare policies, so generic Internet knowledge is especially unsafe as tenant truth.

Recommendation:
- Admin may relay the business's **current approved policy**;
- it may ask required intake questions defined by that policy;
- it does not independently diagnose or infer medical eligibility;
- ambiguity, adverse symptoms, exceptional medical history or policy conflict escalates according to the tenant's approved escalation rule;
- health-related customer information is conversation/customer data with appropriate retention/access controls, not reusable global knowledge.

This is also a retrieval-security requirement: cross-tenant PMU policies must never bleed into another tenant.

---

## 14. Requirements imposed on shared RAG / AI (input to P1-03.2)

P1-03.2 must reconcile these Admin requirements with Coach/Content.

### 14.1 Retrieval

Must support:
- tenant pre-filtering before/inside retrieval;
- structured current-truth lookup;
- lexical/full-text retrieval;
- semantic retrieval where benchmarked useful;
- metadata filtering;
- version/effective-time filtering;
- source/approval filtering;
- stale-source signals;
- contradiction signals;
- provenance returned with evidence;
- mixed Persian/English;
- colloquial Persian and typos;
- malicious retrieved content/prompt injection resistance.

Must not:
- merge tenants then rely on the model prompt for isolation;
- let stale vector chunks override current structured truth;
- convert an arbitrary chat message into permanent truth;
- hide retrieval conflicts from Admin policy.

### 14.2 Generation / reasoning

Must support:
- grounded answer;
- bounded clarification;
- explicit no-answer/escalation;
- structured decision output;
- evidence references;
- tool/action proposal without executing unauthorized writes;
- Persian natural conversation;
- replaceable model/provider;
- timeout/failure result distinguishable from low-confidence/business-knowledge gap.

### 14.3 Failure semantics

Admin needs the shared runtime to distinguish at least:
- provider/model timeout;
- unavailable provider;
- invalid structured output;
- retrieval unavailable;
- no evidence;
- conflicting evidence;
- policy block.

A transient model failure should be retryable without losing the inbound event. It must not be mislabeled as “business does not know.”

### 14.4 Evaluation

Evaluate retrieval separately from answer generation.

Hard invariants:
- cross-tenant leakage: zero accepted cases;
- silent Business Truth mutation from conversation/transcript: zero;
- duplicate outbound for replayed same event: zero;
- unauthorized deterministic action: zero;
- structured current price/policy contradicted by stale retrieval in final answer: zero.

Quality metrics:
- current-fact correctness;
- groundedness;
- correct ask-vs-answer-vs-escalate;
- Persian naturalness;
- numeric/currency accuracy;
- action-intent precision;
- owner-resume correctness;
- latency;
- cost per decision and per resolved automated conversation.

### 14.5 Latency / cost envelope

Provisional Admin UX target for simple no-tool DM:
- one retrieval/decision cycle;
- p95 product decision + reply generation target: **≤5 s** before provider delivery, subject to P1-03.2 benchmark.

Tool-backed booking/commerce may be slower and should expose explicit progress rather than fabricate an answer.

P1-03.2 should report:
- cost per 1,000 Admin decisions;
- cost per automated resolved conversation;
- p50/p95 latency;
- failure rate/fallback behavior.

Do **not** choose the model based on a general leaderboard.

---

## 15. Minimum Gate-B Admin evaluation corpus

Create a tenant-shaped golden corpus before final model/RAG binding.

Recommended minimum coverage:

### Beauty / PMU
- current price;
- old price in stale page;
- temporary promotion;
- deposit/cancellation;
- touch-up inclusion/window;
- aftercare detail;
- contraindication/suitability policy;
- customer sends previous-PMU photo;
- location/hours;
- booking availability;
- ambiguous service name;
- owner correction.

### Local service
- fixed vs quote-required price;
- service area;
- appointment slot;
- image-needed quote;
- cancellation;
- after-hours request;
- unavailable service;
- customer follow-up after owner wait.

### Commerce
- product fact;
- variant/stock;
- shipping policy;
- return policy;
- order status;
- address change;
- cancellation;
- promotion;
- human handoff.

### Knowledge governance
- “از امروز” supersession;
- future effective date;
- temporary promo with expiry;
- conflicting owner docs;
- owner correction inside live conversation;
- stale source sync;
- style example containing an obsolete price;
- raw transcript proposes multiple changes;
- rejected proposal remains non-answerable.

### Reliability / security
- duplicate provider event;
- restart after ingest before decision;
- restart after decision before send;
- provider send failure/retry;
- model timeout;
- invalid model output;
- wrong tenant/account mapping;
- cross-tenant adversarial query;
- malicious retrieved instruction;
- owner response after long delay;
- customer sends new message while WAITING_FOR_OWNER.

### Voice
At least the Persian/code-switching/numeric/temporal examples in §7.

For every case record:
- expected information class;
- expected durable state transition;
- expected answer/ask/escalate/action class;
- allowed evidence;
- forbidden evidence;
- expected permanent knowledge mutation (normally none);
- expected audit/idempotency behavior.

---

## 16. Adjacent-product lessons

Research was deliberately bounded to reusable patterns, not feature-list copying.

### 16.1 Intercom Fin

Observed current patterns:
- centralized Knowledge sources;
- native/imported/synced sources;
- source-sync visibility and failure alerts;
- content guidance separate from communication style;
- clarification;
- deterministic escalation rules plus natural-language escalation guidance;
- workflows/actions separated from guidance;
- human handoff.

Adopt:
- explicit source health/freshness;
- separate knowledge, style and escalation configuration;
- test/release changes before live;
- deterministic escalation where data can express it.

Reject as Vitreum authority:
- do not make an external helpdesk's knowledge IDs or conversation state canonical.

### 16.2 Gorgias AI Agent

Observed:
- intent classification;
- skills/instructions per intent;
- knowledge lookup;
- live Shopify order data;
- respond / action / handoff split;
- lifecycle tags/outcome visibility.

Adopt:
- clear decision between answer, ask, deterministic action and human handoff;
- transactional state from system-of-record, not RAG.

Reject:
- commerce-specific product assumptions as universal Admin semantics.

### 16.3 ManyChat

Observed:
- Instagram comment/live-comment triggers;
- automatic private DM;
- routing among connected applications;
- explicit messaging-window/platform constraints;
- AI replies backed by a business knowledge library.

Adopt:
- event-entry source and provider policy constraints are first-class metadata;
- trigger automation is separate from canonical conversation meaning/state.

Reject:
- a provider workflow graph as Vitreum's Business Truth or Conversation Engine.

### 16.4 Fresha / GlossGenius / Vagaro

Observed:
- structured services and booking controls;
- cancellation/refund/deposit rules;
- forms/waivers;
- consultation/consent/aftercare form categories;
- client records;
- booking availability and appointment state as operational data.

Adopt:
- beauty/local-service “knowledge” is partly operational structured data, not merely FAQ chunks;
- forms/policies may be versioned customer evidence;
- booking state belongs to a deterministic operational source.

Reject:
- premature hard dependency on one booking vendor.

---

## 17. Build / buy / hybrid matrix

| Option | Quality / control | Time | Lock-in | Operations | Fit for Vitreum |
|---|---|---:|---:|---:|---|
| Buy full AI support platform (Intercom/Gorgias-like) as Admin brain | strong mature support UX, weaker Vitreum semantic control | fastest | high | lower initial | **Not recommended** |
| Buy Instagram automation platform (ManyChat-like) as canonical flow engine | strong trigger UX, weak whole-product authority | fast | high | medium | **Not recommended** |
| Build everything including model/ASR/retrieval infrastructure | maximum control | slowest | low | highest | **Not recommended Phase 1** |
| **Hybrid: build Vitreum state/governance/actions; buy replaceable AI/ASR; Zernio transport** | high control where it matters | moderate | bounded | moderate | **Recommended** |

Current market reference points (not a Vitreum cost model):
- Intercom Fin: currently listed at **$0.99 per outcome**, plus helpdesk seat pricing where used.
- Gorgias AI Agent: currently states roughly **$0.90 annual / $1.00 monthly per automated interaction** within its plan model, with overage terms.
- ManyChat: current plans include Pro around **$29/month** at the shown contact tier and higher-volume plans; AI-powered conversations are bundled by plan/tier.
- Fresha: current Independent plan is **$19.95/month**, with an optional AI Concierge messaging add-on shown at **$29.95/location/month**; booking/payment economics are separate.
- GlossGenius esthetician plans currently start around **$24/month billed annually / $28 monthly**.

These prices reinforce that buying complete SaaS products is economically plausible for a single narrow function, but Vitreum would pay by surrendering canonical product state and duplicating its own provider/knowledge/coordination model. P1-03.2 should benchmark the hybrid AI usage cost directly against these outcome-level reference points.

---

## 18. Owner decisions required

These are product/governance decisions; they are **not** delegated to the model worker.

### D1 — Phase-1 approval strictness

**Recommendation:** all answerable Business Truth changes require explicit owner/authorized-operator approval in Phase 1, especially prices, policies, promotions, safety/eligibility and booking rules.

Possible later optimization: auto-activation for explicitly trusted structured systems after measured reliability.

### D2 — Owner answer vs permanent update

**Recommendation:** default owner escalation reply is “answer this customer only.” Offer a separate one-tap “also propose a Business Knowledge update,” followed by explicit review/approval.

### D3 — Safety-sensitive PMU policy

**Recommendation:** Admin can relay exact approved business policy, but ambiguous medical/suitability/adverse-event cases fail to owner/human escalation. It does not synthesize general Internet medical advice as tenant policy.

### D4 — Booking scope in Phase 1

**Recommendation:** ship a generic deterministic booking boundary plus booking link / handoff first. Add direct booking-vendor connectors only when pilot customers justify specific vendors.

### D5 — Raw voice retention

**Recommendation:** keep raw audio only as long as needed for review/audit under an explicit retention policy; approved structured truth and audit provenance outlive the audio. Owner must choose the retention period and any regulatory/customer requirement.

### D6 — Knowledge approver roles

**Recommendation:** only tenant owner / explicitly authorized manager can approve high-impact Business Truth. Other staff may propose edits.

### D7 — Correction after a wrong outbound answer

**Recommendation:** preserve the original sent message in audit, allow a corrective customer reply, and separately create a KnowledgeChangeProposal. Never rewrite history.

---

## 19. Proposed contracts for P1-03.2 reconciliation

These are **semantic contracts only**.

### P1 — Knowledge retrieval requirement

Input concepts:
- tenant;
- as-of time;
- customer query;
- semantic slots requested;
- conversation scope;
- locale;
- required risk/policy context.

Result concepts:
- current structured facts;
- approved retrieved passages;
- source/version/effective-time provenance;
- stale/conflict signals;
- missing required truth;
- retrieval diagnostics.

### P2 — Grounded decision requirement

Input concepts:
- verified inbound event identity;
- durable conversation state;
- bounded conversation history;
- knowledge result;
- style guidance;
- allowed action/tool set;
- policy constraints.

Result concepts:
- ANSWER / ASK_CUSTOMER / WAIT_MEDIA / ASK_OWNER / BOOKING_HANDOFF / COMMERCE_ACTION / HUMAN_HANDOFF / NO_ACTION;
- draft reply;
- evidence refs;
- missing information;
- deterministic action intent;
- owner-question proposal;
- non-authoritative knowledge candidate;
- explicit uncertainty/failure reason.

### P3 — OwnerQuestion

Durable, tenant/conversation/event-correlated owner request with state, answer, authorization and resume semantics.

### P4 — KnowledgeChangeProposal

Versioned proposed mutation with source, target semantic slot, old/new diff, effective scope/time, conflict/risk information and explicit approval.

### P5 — Deterministic outbound action

Exact tenant/account/conversation/action identity, authorized parameters, correlation/idempotency key and audit. The model cannot choose arbitrary routing identity or execute prose.

### P6 — AI runtime failure result

P1-03.2 must expose a way for Admin to distinguish model/provider/retrieval failure from “business knowledge is insufficient.”

---

## 20. OPEN — explicitly not decided in P1-04.1

The following stay OPEN for P1-03.2 / Gate B:

- final model/provider;
- final embedding model;
- final reranker;
- final vector engine or whether pgvector alone is sufficient;
- exact shared KnowledgeQuery wire schema;
- exact shared ModelDecision wire schema;
- exact AI Runtime service topology;
- final ASR provider;
- final latency/cost thresholds after benchmark;
- final booking vendor integrations;
- whether a provider-native wait primitive is used as a reliability optimization;
- final customer-facing Knowledge Studio information architecture.

---

## 21. Research sources

Accessed 2026-12-09.

### Adjacent AI/support/DM products
- Intercom — Knowledge sources: https://www.intercom.com/help/en/articles/9440354-knowledge-sources-to-power-ai-agents-and-self-serve-support
- Intercom — Fin Guidance: https://www.intercom.com/help/en/articles/10210126-provide-fin-ai-agent-with-specific-guidance
- Intercom — escalation: https://www.intercom.com/help/en/articles/12396892-manage-fin-ai-agent-s-escalation-guidance-and-rules
- Intercom — pricing: https://www.intercom.com/pricing
- Gorgias — AI Agent: https://helpcenter.gorgias.com/en-US/ai-agent-explained-497772
- Gorgias — Knowledge: https://helpcenter.gorgias.com/en-US/knowledge-explained-6556817
- Gorgias — current product/pricing summary: https://www.gorgias.com/llm-info
- ManyChat — Instagram Post/Reel comments trigger: https://help.manychat.com/en/articles/17741897-instagram-post-and-reel-comments-trigger
- ManyChat — Conversation Routing: https://help.manychat.com/en/articles/17742021-conversation-routing-for-instagram
- ManyChat — AI: https://help.manychat.com/en/articles/17742091-power-up-your-chat-marketing-with-manychat-ai
- ManyChat — pricing: https://manychat.com/pricing?currency=USD

### Beauty / local service operations
- Fresha — client forms: https://www.fresha.com/help-center/knowledge-base/clients/102283-complete-and-sign-forms
- Fresha — forms organization: https://www.fresha.com/help-center/knowledge-base/clients/101353-organize-your-forms
- Fresha — pricing / operational feature set: https://www.fresha.com/pricing
- GlossGenius — online booking controls: https://glossgenius.com/online-booking
- GlossGenius — esthetician software/pricing: https://glossgenius.com/customers/esthetician-software
- Vagaro — business policies: https://support.vagaro.com/hc/en-us/articles/17748927188379-Write-Your-Business-Policies
- Vagaro — online appointment rules: https://support.vagaro.com/hc/en-us/articles/204347060-Configure-Your-Online-Appointment-Rules

### Representative PMU business FAQs
- Boss Brows: https://bossbrowsla.com/faq
- Pretty In Ink: https://browskc.com/faq/
- Brows By Katrina: https://browsbykatrina.com/pages/book-an-appointment-faq
- Microblading OKC: https://microbladingokc.com/permanent-makeup-faq
- Studio B Brows: https://www.studiobbrows.com/faqs

These PMU sources are evidence of **question classes and policy variability**, not medical or Business Truth for Vitreum tenants.

### Voice / ASR capability references
- OpenAI — speech-to-text: https://developers.openai.com/api/docs/guides/speech-to-text
- Google Cloud — Speech-to-Text supported languages: https://docs.cloud.google.com/speech-to-text/docs/speech-to-text-supported-languages
- Microsoft Azure Speech — language support: https://learn.microsoft.com/en-us/azure/ai-services/speech-service/language-support

---

## 22. Gate-A exit criteria

P1-04.1 Gate A is ready to hand to P1-03.2 when:

- this decision packet is published on the assigned branch;
- Shrimp records the research/product-contract result;
- Admin requirements above are treated as inputs, not final shared contracts;
- P1-03.2 reconciles these requirements with the shared AI/RAG lane and other domains;
- no production Conversation Engine or final model/RAG binding has been introduced.

Only after P1-03.2 may final P1-04 implementation freeze executable domain/shared contracts.
