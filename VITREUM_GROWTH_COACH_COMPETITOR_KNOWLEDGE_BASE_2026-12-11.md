# Vitreum Growth Coach — Competitor Knowledge Base

Date: 2026-12-11
Scope: Growth Coach competitor intelligence
Status: standardized reference layer over R7B + R7C
Owner use: immediate comparison, product inspiration, architecture/product decisions

> This file is the **fast-reference layer**.
> The deeper narrative evidence remains in:
> - `VITREUM_GROWTH_COACH_HANDS_ON_COMPETITOR_MASTERY_2026-12-10.md`
> - `VITREUM_GROWTH_COACH_DEEP_COMPETITOR_MASTERY_REFRESH_2026-12-10.md`
>
> Product-specific drill-down lives under `competitors/growth-coach/`.

---

# 1. Why a separate knowledge-base layer exists

The prior research is intentionally deep. Deep research is valuable, but a long report is not the best operating format for repeated product decisions.

This knowledge base normalizes the evidence so the team can answer questions quickly:

- Which competitors support proactive insight delivery?
- Who can provide value before a social account is connected?
- Who uses relative outliers instead of raw views?
- Which products have explicit trend lifecycle states?
- Where does approval happen?
- Which products are dashboard-first vs decision-first?
- How does each product turn evidence into action?
- What is automatic?
- What is AI-generated?
- What remains deterministic?
- What is commercially proven?
- Which patterns should Vitreum borrow, adapt, avoid, or evaluate?
- How confident are we in every claim?

The goal is not feature collection.

The goal is **decision-ready competitor intelligence**.

---

# 2. Method and classification standard

This is not a formal certification framework. It combines accepted product-research and product-strategy practices into one consistent schema.

## 2.1 Product / market lens

Each competitor is described using:

- ICP / target segment;
- Jobs-to-be-Done;
- positioning;
- product category;
- business model;
- packaging unit;
- commercial maturity.

This makes products comparable even when their feature sets are very different.

## 2.2 User-experience lens

The UX review follows common human-centered product practice and ISO 9241-210-aligned concepts:

- user goal first;
- activation / time to value;
- information architecture;
- progressive disclosure;
- cognitive load;
- feedback and system status;
- error / irreversible-action prevention;
- evidence transparency;
- effectiveness;
- efficiency;
- learnability;
- trust.

The objective is not to issue a formal ISO usability score.

The objective is to record **reusable product patterns**.

## 2.3 Journey / flow lens

Every product dossier maps the main path as:

`Entry → Setup → Evidence/Input → Intelligence → Recommendation/Plan → Action/Handoff → Review/Learning`

If a product does not cover one of these stages, it is explicitly marked.

## 2.4 Capability lens

Capabilities use one shared taxonomy across every product.

Status vocabulary:

| Code | Meaning |
|---|---|
| **S** | Strong / first-class product capability |
| **P** | Partial, paid, limited, or secondary |
| **W** | Weak / not central |
| **NV** | NOT_VERIFIED |
| **NA** | Not applicable to this product category |

A capability status is not a quality score. It means how central and productized the capability appears to be.

## 2.5 Evidence lens

Every material claim should be traceable to an evidence class:

| Evidence | Meaning | Confidence use |
|---|---|---|
| **LIVE_APP** | Directly observed inside authenticated product | Highest for UX / visible behavior |
| **LIVE_AUTH** | Direct auth/signup boundary observed | High for activation/access claims only |
| **LIVE_PUBLIC** | Current public product page | High for visible positioning |
| **OFFICIAL_DOC** | Help center, API docs, pricing, releases, investor material | High for documented behavior |
| **INDEPENDENT_COMMUNITY** | User/community evidence | Qualitative counter-signal |
| **COMPANY_CLAIM** | Vendor scale/performance claim | Market signal, not independent proof |
| **TECH_SIGNAL** | Direct implementation/client signal | Feasibility clue only |
| **INFERENCE** | Synthesis from multiple observations | Must remain labeled |
| **NOT_VERIFIED** | Evidence not strong enough | Never silently filled |

## 2.6 Freshness lens

Competitor facts can change quickly.

Every dossier has:

- last checked date;
- price-freshness note;
- access level;
- unresolved unknowns.

Current benchmark date: **2026-12-10 / 2026-12-11**.

## 2.7 Vitreum decision lens

Every useful competitor pattern is classified as:

| Decision | Meaning |
|---|---|
| **BORROW** | Mechanism can be adopted substantially as-is |
| **ADAPT** | Useful pattern, but must be changed for Vitreum's business-outcome loop |
| **AVOID** | Pattern conflicts with Coach product goals or creates unnecessary complexity |
| **OPEN_EVAL** | Potentially useful; evidence/feasibility must be tested before commitment |

---

# 3. Benchmark universe

| Product | Product class | Main target | Market maturity | Current access |
|---|---|---|---|---|
| **Virlo** | Public trend / content research agent | creators, marketers, teams | Emerging direct comparator | LIVE_APP |
| **vidIQ** | Creator growth intelligence + AI Coach | creators / channels | Established specialist | LIVE_APP |
| **Socialinsider** | Social analytics + proactive insights | teams / agencies / brands | Established specialist | OFFICIAL_DOC |
| **Sprout Social** | Enterprise social intelligence / operations | large brands / social teams | Public-company enterprise | LIVE_AUTH + OFFICIAL_DOC |
| **Hootsuite** | Enterprise social operating system + AI | brands / enterprises | Long-lived enterprise | LIVE_AUTH + OFFICIAL_DOC |
| **Buffer** | Simple social planning + insights | creators / SMB | Established SMB | LIVE_APP |
| **Metricool** | Analytics + planning + automation suite | creators / SMB / agencies | Established SMB/agency | LIVE_APP |
| **Later Social** | Planning + trends + creator/social intelligence | brands / creators / teams | Established mid-market | OFFICIAL_DOC |
| **Flick / Iris** | AI social-media manager | creators / SMB | Established specialist | LIVE_PUBLIC / OFFICIAL_DOC |
| **Predis.ai** | AI creation + competitor analysis + publishing | SMB / marketers | Adjacent | OFFICIAL_DOC |

---

# 4. Master capability / feature matrix

## 4.1 Intelligence and evidence

| Capability | Virlo | vidIQ | Socialinsider | Sprout | Hootsuite | Buffer | Metricool | Later | Flick/Iris | Predis |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Public niche / competitor discovery | S | S | S | S | S | W | S | S | S | S |
| First-party account analytics | P | S | S | S | S | S | S | S | S | S |
| Relative outlier / baseline logic | S | S | S | S | S | P | S | P | P | P |
| Trend discovery | S | S | P | S | S | W | P | S | S | P |
| Trend lifecycle / predictive state | P | P | P | P | P | W | W | S | P | W |
| Multimodal content understanding | S | S for Instagram | NV | NV | NV | NV | NV | P | P | P |
| Competitor tracking | S | S | S | S | S | W | S | S | P | S |
| Evidence threshold / significance gating | P | P | S | S | P | P | P | P | P | W |
| Source citations / provenance in AI | P | P | P | P | S | W | W | P | W | W |

## 4.2 Coach / recommendation capabilities

| Capability | Virlo | vidIQ | Socialinsider | Sprout | Hootsuite | Buffer | Metricool | Later | Flick/Iris | Predis |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| AI diagnosis | S | S | S | S | S | P | P | S | S | P |
| Proactive insight feed | P | P | S | S | P | P | W | P | P | W |
| Concrete next-action prescription | S | S | P | S | S | P | W | S | S | S |
| Persistent brand/business context | P | P | P | S | S | P | P | P | S | S |
| Business-specific trend adaptation | P | P | P | S | S | W | W | P | S | P |
| Conversation / follow-up | P | S | S | S | S | P | P | P | S | P |
| Experiment primitive | W | P | W | P | P | W | W | S | P | W |
| Explicit NO_ACTION / silence when weak | P | W | S | S | P | W | W | P | W | W |
| Closed learning from actual business outcome | W | W | W | P | P | W | P | P | W | W |

## 4.3 Planning, execution and control

| Capability | Virlo | vidIQ | Socialinsider | Sprout | Hootsuite | Buffer | Metricool | Later | Flick/Iris | Predis |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Content ideas / planning | S | S | P | S | S | S | S | S | S | S |
| Calendar | P | P | W | S | S | S | S | S | S | S |
| Content generation | P | S | W | S | S | S | P | S | S | S |
| Scheduling / publishing | W | P | W | S | S | S | S | S | S | S |
| Approval workflow | W | P | NA | S | S | P | S | S | S | S |
| Deterministic trigger/action automation | P | P | W | S | S | P | S | P | P | P |
| Team / governance controls | P | P | P | S | S | P | S | S | P | P |
| API / external workflow integration | S | P | P | S | S | P | S | P | P | P |

### Quick read

- **Best public research mechanism:** Virlo.
- **Best explicit Coach + research split:** vidIQ.
- **Best proactive insight-feed reference:** Socialinsider.
- **Best significance-gated automatic highlights:** Sprout.
- **Best shared enterprise intelligence layer:** Hootsuite.
- **Best simplicity reference:** Buffer.
- **Best deterministic operations / automation reference:** Metricool.
- **Best predictive trends + experiment workflow:** Later.
- **Best persistent brand-context manager:** Flick / Iris.
- **Best "analysis → generation → publish in one place" SMB alternative:** Predis.

---

# 5. Master user-journey / flow matrix

| Product | Entry / activation | First useful value | Evidence/input stage | Intelligence stage | Recommendation / plan | Action boundary | Review / learning |
|---|---|---|---|---|---|---|---|
| **Virlo** | One-sentence "what should the agent hunt for?" | public niche research before social connection | cross-platform public videos + creators | relative virality + data-intelligence tags + trends | report / trends / examples / prescriptions | exports / integrations; publishing not core | recurring refresh; business outcome loop weak |
| **vidIQ** | job-first Coach choices + optional channel connect | Coach + public Research available before connection | public research + optional channel data | outliers, rising keywords, Reel diagnosis | bottleneck → ideas / scheduled jobs / chat | optional creation / channel workflows | creator-performance learning, not business-outcome closed loop |
| **Socialinsider** | project/profile analytics setup | automatic Insights Hub | own + competitor profile data | evidence-gated meaningful changes | Opportunity / Risk / Top Performer / Milestone + AI follow-up | analytics/recommendation boundary | repeated project insights |
| **Sprout** | enterprise account + connected listening/social | automatic Topic Highlights | first-party + listening data | statistical anomaly vs baseline | up to 3 highlights + Trellis follow-up | governed enterprise action | feedback + ongoing social intelligence |
| **Hootsuite** | account / workspace / connected social | Social OS surfaces + Wisdom | content, inbox, listening, analytics | contextual AI + Lumen listening | cited answers / coordinated action | approvals / enterprise controls | broad social operating loop |
| **Buffer** | simple workspace; channels can be connected later | compact app structure, then Insights after first-party data | connected social performance | AI Takeaways | "Start with AI" / draft bridge | publishing with platform constraints | performance → new draft; limited explicit hypothesis memory |
| **Metricool** | role → team size → job → optional social connect | clear analytics/operations shell | connected account analytics + competitors | dashboards / reports / assistant | user interprets more than product decides | planner + Flows + approvals | analytics history; not decision-inbox-centric |
| **Later** | brand/social setup | Ideas / planning | first-party performance + listening + priors | timing, trend prediction, ideas | pillars → ideas → draft / trial | approval + publishing | Trial Reel / performance-driven iteration |
| **Flick / Iris** | business / brand context | strategy + calendar | Brand Hub + media + trends | brand-specific adaptation | strategy / monthly plan / post | approval required before posting | content strategy feedback; closed business loop weak |
| **Predis** | brand/business setup | immediate content creation | competitor data + brand assets | competitor analysis + generative AI | generated creative / timing | scheduling + approvals | performance loop not core differentiator |

---

# 6. UX / UI comparison matrix

Scale:
- **3** = strong reference for Vitreum
- **2** = useful pattern with adaptation
- **1** = weak reference
- **NV** = not verified enough

| UX dimension | Virlo | vidIQ | Socialinsider | Sprout | Hootsuite | Buffer | Metricool | Later | Flick/Iris | Predis |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Clear first job | 3 | 3 | 2 | 2 | 2 | 3 | 2 | 2 | 3 | 2 |
| Time to first value | 3 | 3 | 2 | 1 | 1 | 3 | 2 | 2 | 2 | 3 |
| Value before social OAuth | 3 | 3 | 1 | 1 | 1 | 1 | 1 | 2 | 2 | 2 |
| Progressive personalization | 2 | 3 | 2 | 2 | 2 | 2 | 2 | 2 | 3 | 2 |
| Decision-first front door | 2 | 3 | 3 | 3 | 2 | 2 | 1 | 2 | 2 | 2 |
| Low dashboard cognitive load | 3 | 2 | 3 | 2 | 1 | 3 | 1 | 2 | 2 | 2 |
| Evidence transparency | 3 | 3 | 3 | 3 | 3 | 2 | 2 | 2 | 2 | 1 |
| Clear approval / irreversible action boundary | 2 | 2 | NA | 3 | 3 | 2 | 3 | 3 | 3 | 3 |
| Conversation as follow-up, not sole UX | 2 | 3 | 3 | 3 | 3 | 2 | 1 | 2 | 2 | 1 |
| Empty / no-change state quality | 2 | 1 | 3 | 3 | 2 | 2 | 1 | 2 | 1 | 1 |

## UX patterns worth preserving

1. **One user job before configuration** — Virlo, vidIQ.
2. **Decision/attention inbox instead of charts first** — Socialinsider, Sprout.
3. **Evidence is available but not the first cognitive burden**.
4. **Progressive personalization** — useful value before forcing full connection.
5. **Small daily attention budget** — Sprout's maximum-three-highlight approach.
6. **What happened → why → what next** — Socialinsider / Sprout / Buffer.
7. **Contextual action bridge** — Buffer "Start with AI", Hootsuite Lumen-in-workflow.
8. **Approval at irreversible public action** — Later, Flick, Sprout, Hootsuite, Metricool.
9. **Do not pretend all platforms behave the same** — Buffer.
10. **Persistent context beats repeated prompts** — Flick Brand Hub.

---

# 7. Automation / operating-model matrix

Automation maturity:
- **L0** raw analytics
- **L1** on-demand AI
- **L2** scheduled/event-driven intelligence
- **L3** automatic prescription/planning
- **L4** policy-controlled execution
- **L5** closed-loop outcome learning

| Product | Dominant level | Trigger / cadence | Candidate reduction | AI role | Approval boundary | Learning strength |
|---|---|---|---|---|---|---|
| **Virlo** | L2–L3 | one-time / smart / daily / weekly / monthly / cron | on-brief filtering + relative performance | semantic tags, reports, prescriptions | external execution not core | research refresh strong; business learning weak |
| **vidIQ** | L1–L3 | chat, daily ideas, scheduled jobs | outliers, rising topics, bottleneck diagnosis | diagnosis + idea generation | channel/creation dependent | creator/content performance |
| **Socialinsider** | L2–L3 | automatic project insight generation | enough-evidence gate | explains change + follow-up | no publishing ownership | repeated analytics learning |
| **Sprout** | L2–L4 | daily listening analysis / operational events | significance vs prior 7-day baseline | highlight narrative + Trellis | enterprise governance | ongoing social intelligence + feedback |
| **Hootsuite** | L1–L4 | user/context/monitoring driven | listening + social operating data | shared Wisdom intelligence | approvals / permissions | broad operating context |
| **Buffer** | L2–L4 | performance data / Takeaways / schedule | top posts + performance patterns | Takeaways + draft bridge | platform publishing controls | limited explicit hypothesis state |
| **Metricool** | L0 + L4 | reports, schedules, Flow triggers | analytics filters / explicit triggers | assistant secondary | deterministic status + permissions | analytics history |
| **Later** | L2–L4 | listening hourly / planning / experiment events | trend states + timing evidence | ideas + prediction + plan support | approvals | performance / Trial Reel iteration |
| **Flick/Iris** | L3–L4 | strategy/calendar/trend notifications | brand context + selected trend | planning + brand adaptation | approval before public post | strategy/content adaptation |
| **Predis** | L3–L4 | user generation / scheduled publishing | competitor analysis filters | generation-heavy | approval/scheduling | weak closed learning |

## Vitreum target

**L5 intelligence/learning with conservative L4 external action.**

Meaning:

- research automatic;
- first-party refresh automatic;
- candidate reduction automatic;
- trend/lifecycle state automatic;
- daily decision synthesis automatic;
- experiment review automatic;
- business-outcome memory automatic;
- public/irreversible action policy-controlled.

---

# 8. Evidence / data / AI matrix

| Product | Public evidence | First-party truth | Relative baseline | Multimodal | Evidence gating | AI output | Provenance / traceability |
|---|---|---|---|---|---|---|---|
| **Virlo** | TikTok / YouTube / Instagram public short-form | P | creator-relative virality | Data Intelligence on selected videos | on-brief / adaptive refresh | trends, report, prescriptions | source items visible |
| **vidIQ** | public YouTube / Instagram research | channel/account data | explicit outlier multipliers / typical likes | Instagram Reel analysis | filters / diagnosis | Coach, bottleneck, ideas | evidence areas separate from chat |
| **Socialinsider** | competitor profiles | project profiles | period / competitor benchmarks | NV | insight only when enough evidence | insight + AI follow-up | card metrics/comparison |
| **Sprout** | listening/social | connected social / listening | previous 7-day baseline | NV | statistically significant anomaly | narrative + Trellis | drill-down to Topic/messages |
| **Hootsuite** | listening / monitored signals | social operating data | platform/listening context | NV | NV | Wisdom + Lumen | source citations documented |
| **Buffer** | weak public discovery | connected social metrics | performance pattern | NV | first-party-data dependent | Takeaways / Start with AI | underlying post metrics |
| **Metricool** | competitor / hashtag surfaces | strong connected analytics | analytics comparison | NV | deterministic analytics | assistant secondary | reports / source metrics |
| **Later** | social listening / trends | connected performance | account history + priors | P | Not Enough Data state | prediction / timing / ideas | trend/timing evidence |
| **Flick/Iris** | Viral Trends | Brand Hub + social context | P | media analysis P | NV | strategy / plan / brand adaptation | source trend + business context |
| **Predis** | competitor analysis | account / brand inputs | P | generation models | run/credit limits rather than evidence threshold | content generation | weaker evidence transparency |

## Vitreum evidence hierarchy reinforced by the market

1. business objective + constraints;
2. first-party business outcome;
3. first-party social/content performance;
4. controlled experiment result;
5. relevant public niche / competitor evidence;
6. creator/customer-relative baselines;
7. recurrent external pattern;
8. industry priors;
9. generic best practice.

A level-9 recommendation should never override contradictory level-1–4 truth.

---

# 9. Commercial / packaging matrix

> Prices are time-sensitive and reflect the 2026-12-10 research snapshot.

| Product | Approx current packaging | Primary pricing unit | AI / variable-cost model | Commercial implication |
|---|---|---|---|---|
| **Virlo** | Starter ~$49, Pro ~$199, Enterprise ~$499 | plan + research usage | research credits | variable public-research cost is explicit |
| **vidIQ** | Free; Boost ~$16.58 annual eq.; Max ~$39 annual eq. | account/channel plan | shared AI credits | low-friction funnel + visible AI allowance |
| **Socialinsider** | Adapt ~$99; Optimize ~$149; Predict ~$239 | profiles / seats / history | tiered advanced access | analytics intelligence monetized directly |
| **Sprout** | enterprise seat-based plans + Trellis Plus | seats / profiles / add-ons | Trellis credits | governance + intelligence justify high ARPU |
| **Hootsuite** | ~$69–$399/user/month annual eq. + enterprise | user / account limits | AI inside tiered OS | broad operating suite, not SMB simplicity |
| **Buffer** | free + low-cost paid, channel-based | channels | AI embedded into product | simplicity and price legibility are strategic |
| **Metricool** | Free; Starter ~$20; Advanced ~$53; Custom | brands / features / automation | Flows/add-ons | broad capability at accessible SMB price |
| **Later** | tiered by social sets/users/posts/analytics | social sets + users | AI credits / listening tiers | workflow + intelligence packaging |
| **Flick/Iris** | £14 / £30 / £68 | profiles / users / posts | AI features in plan | AI manager sold as operating convenience |
| **Predis** | promotional ~$19 / $40 / $212 | plan / usage | generation credits | generation volume and breadth drive upsell |

## Packaging principles for Vitreum

**BORROW**
- one shared AI allowance instead of multiple confusing currencies;
- meter genuinely variable-cost public research / deep media understanding;
- keep deterministic state/analytics cheap to use;
- package by customer-value units, not internal infrastructure.

**AVOID**
- per-action micro-metering that makes the user afraid to ask Coach;
- enterprise seat economics before Vitreum has enterprise governance value;
- exposing provider/model complexity as pricing complexity.

---

# 10. Operational feasibility / applicability matrix for Vitreum

Scales:

### Customer value
- 3 = directly core to Coach differentiation
- 2 = useful supporting capability
- 1 = adjacent
- 0 = not Coach responsibility

### Implementation complexity
- 1 = small / mostly deterministic
- 2 = moderate
- 3 = substantial
- 4 = large / cross-system

### Data dependency
- 1 = data already available / straightforward
- 2 = one external source or moderate history required
- 3 = multiple/expensive/restricted sources

### Action risk
- 1 = internal/read-only
- 2 = reversible/controlled
- 3 = external or irreversible

| Pattern | Proven by | Value | Complexity | Data dependency | Risk | Decision |
|---|---|---:|---:|---:|---:|---|
| One-sentence business/research intent | Virlo | 3 | 1 | 1 | 1 | **BORROW** |
| Background recurring public evidence refresh | Virlo | 3 | 2 | 2 | 1 | **BORROW** |
| Adaptive/smart refresh instead of blind full runs | Virlo | 3 | 2 | 2 | 1 | **ADAPT** |
| Creator-relative outliers | Virlo, vidIQ | 3 | 2 | 2 | 1 | **BORROW** |
| Dedicated evidence/research area separate from Coach chat | vidIQ | 2 | 2 | 1 | 1 | **ADAPT** — evidence expandable, not primary surface |
| Proactive insight / attention inbox | Socialinsider, Sprout | 3 | 2 | 1–2 | 1 | **BORROW** |
| Evidence threshold before creating an insight | Socialinsider, Sprout | 3 | 2 | 1 | 1 | **BORROW** |
| Maximum small daily insight count | Sprout | 3 | 1 | 1 | 1 | **BORROW** |
| Conversation attached to an existing evidence card | Socialinsider, Sprout | 3 | 2 | 1 | 1 | **BORROW** |
| Shared AI layer across product contexts | Hootsuite | 2 | 2 | 1 | 1 | **ADAPT** via central AI authority |
| Source citations in AI answers | Hootsuite | 3 | 2 | 1 | 1 | **BORROW** |
| Compact primary navigation | Buffer | 2 | 1 | 1 | 1 | **BORROW** |
| Insight → prefilled creation/action bridge | Buffer | 3 | 2 | 1 | 1–2 | **ADAPT** to typed Content handoff |
| Explicit platform capability differences | Buffer | 3 | 1 | 1 | 1 | **BORROW** |
| Role / job-aware onboarding | Metricool | 2 | 1 | 1 | 1 | **ADAPT** — keep shorter |
| Deterministic trigger/action workflow state | Metricool | 2 | 2 | 1 | 2–3 | **BORROW** outside Coach execution core |
| First-party timing before broad priors | Later | 2 | 2 | 2 | 1 | **BORROW** |
| Trend lifecycle / Not Enough Data state | Later | 3 | 2 | 2 | 1 | **BORROW** |
| Trial / bounded experiment primitive | Later | 3 | 2 | 1–2 | 2 | **BORROW** |
| Persistent Brand Hub / business truth | Flick | 3 | 2 | 1 | 1 | **BORROW** concept, shared canonical context |
| Trend → business-specific adaptation | Flick | 3 | 2 | 2 | 1 | **BORROW** |
| Approval before public posting | Flick, Later, Sprout, Hootsuite | 3 | 1–2 | 1 | 3 | **BORROW** |
| Full monthly AI calendar as primary strategy | Flick | 1 | 2 | 1 | 2 | **AVOID** as authority |
| Broad dashboard suite inside Coach | Metricool | 0 | 4 | 2 | 1 | **AVOID** |
| Generic AI content factory | Predis | 1 | 2 | 1 | 2 | **AVOID** as Coach identity |
| Full social inbox / customer-care suite | Sprout/Hootsuite | 0 | 4 | 3 | 3 | **AVOID** in Coach |
| Closed business-outcome learning | market gap | 3 | 3 | 2–3 | 1 | **BUILD / CORE DIFFERENTIATOR** |

---

# 11. Product-front-door classification

| Product | Default mental model | User's first question |
|---|---|---|
| Virlo | research agent | "What should my agent hunt for?" |
| vidIQ | growth Coach + research | "Where should we start?" |
| Socialinsider | proactive analytics intelligence | "What changed?" |
| Sprout | governed enterprise social intelligence | "What meaningful signal needs attention?" |
| Hootsuite | social operating system + AI | "What can I know/do across social?" |
| Buffer | simple social workflow | "Create / publish / understand performance" |
| Metricool | analytics + operations suite | "What happened in my accounts?" |
| Later | planning + social intelligence | "What should we plan/test and when?" |
| Flick / Iris | AI social manager | "Build my strategy/calendar/posts" |
| Predis | AI content production suite | "Create and schedule content" |

## Vitreum desired mental model

**"What is worth doing now for this business, why, and how will we know if it worked?"**

Not:

- "browse dashboards";
- "ask AI anything";
- "generate content";
- "find trends".

---

# 12. Screenshot evidence index

All screenshots below were captured in the R7D Developer Browser session on 2026-12-11 after privacy review.

| Product | Screen | File | Evidence class | What it proves | Vitreum use |
|---|---|---|---|---|---|
| Virlo | Content Research Agent onboarding | `competitors/growth-coach/screenshots/virlo-onboarding-content-research-agent.png` | LIVE_APP | one-job setup; cross-platform automatic researcher; relative virality; recurring research | hide research infrastructure behind natural-language intent |
| vidIQ | AI Coach entry | `competitors/growth-coach/screenshots/vidiq-ai-coach-job-first-entry.png` | LIVE_APP | job-first actions; optional channel connection; conversational input | job-shaped entry + progressive personalization |
| vidIQ | Research / Explore | `competitors/growth-coach/screenshots/vidiq-research-outliers-rising-keywords.png` | LIVE_APP | rising keywords; outlier multipliers; breakout channels; evidence tabs | separate evidence substrate from Coach conversation |
| Metricool | Analytics empty state | `competitors/growth-coach/screenshots/metricool-analytics-first-empty-state.png` | LIVE_APP | analytics-first product framing; connect-network boundary; broad network navigation | useful analytics benchmark; dashboard-first anti-model for Coach |
| Buffer | Insights empty state | `competitors/growth-coach/screenshots/buffer-insights-first-party-empty-state.png` | LIVE_APP | compact Insights surface; Summary / Top Posts / Metrics; first-party connection requirement | simple IA and focused intelligence surface |

No auth/OAuth screenshot containing personal identity or account identifiers is stored.

---

# 13. Decision register — Borrow / Adapt / Avoid / Open Eval

## 13.1 BORROW

| Pattern | Competitor evidence | Why |
|---|---|---|
| Natural-language one-job setup | Virlo | reduces configuration burden |
| Relative performance vs comparator | Virlo, vidIQ | prevents large-account bias |
| Automatic insight delivery | Socialinsider, Sprout | user should not run analysis manually |
| Evidence threshold / suppress noise | Socialinsider, Sprout | prevents insight fatigue |
| Small daily attention budget | Sprout | forces prioritization |
| What + why + evidence + follow-up | Socialinsider, Sprout | high information density with low cognitive load |
| Persistent business truth | Flick | repeated prompts should not recreate context |
| Brand-specific trend adaptation | Flick | mechanism should be adapted, not copied |
| First-party evidence before generic priors | Later | personalization authority |
| Experiment primitive | Later | uncertainty should create learning |
| Approval at irreversible boundary | Later, Flick, Sprout, Hootsuite | automation without unsafe autonomy |
| Platform-specific honesty | Buffer | avoids false capability parity |
| Source traceability | Hootsuite | recommendation trust |

## 13.2 ADAPT

| Pattern | Competitor | Required Vitreum adaptation |
|---|---|---|
| Research dashboard | vidIQ | keep evidence expandable/secondary; decision inbox is primary |
| Smart refresh | Virlo | optimize by evidence novelty and business relevance, not only new-content count |
| Insights feed | Socialinsider | cards must end in a concrete business-specific decision/experiment |
| Enterprise AI layer | Hootsuite | keep one central AI authority without enterprise-suite breadth |
| Takeaway → AI draft | Buffer | convert to typed Content handoff, not Coach-owned generation |
| Role-aware onboarding | Metricool | use business/goal/locale/constraints, keep shorter |
| Calendar planning | Flick/Later | plan remains revisable when new evidence arrives |

## 13.3 AVOID

| Pattern | Why |
|---|---|
| Dashboard-first Coach | data discovery is not the user's core job |
| Generic chat-first wrapper | user should not have to invent the useful question |
| Static monthly calendar as strategy authority | becomes stale as evidence changes |
| Viral-copy recommendation | adapts surface wording instead of mechanism |
| One specialist AI service per feature | infrastructure sprawl without product value |
| User-configured Scout cadence/thresholds | exposes implementation complexity |
| Autonomous public writes from Coach | risk crosses an irreversible boundary |
| Full enterprise inbox / social-care suite in Coach | wrong bounded context |
| AI generation volume as primary value | commoditized and weakly connected to business outcomes |
| Surprise credit burn for routine Coach use | suppresses product engagement |

## 13.4 OPEN_EVAL

- exact daily decision count;
- exact trend lifecycle thresholds;
- exact significance thresholds;
- exact outlier comparator formula by platform;
- exact smart-refresh economics;
- exact first-party-history minimums;
- exact multimodal provider/model;
- exact recommendation expiry;
- exact experiment-review thresholds;
- exact packaging / shared AI allowance.

---

# 14. Competitor-by-competitor "best inspiration" index

| Product | Best pattern to inspect when designing Vitreum |
|---|---|
| **Virlo** | automatic research setup, smart refresh, public evidence, relative virality |
| **vidIQ** | job-first Coach UX, evidence/Coach separation, relative outliers |
| **Socialinsider** | proactive attention feed, what/why cards |
| **Sprout** | anomaly gating, capped highlights, evidence drill-down, feedback |
| **Hootsuite** | one AI intelligence layer, citations, intelligence in workflow |
| **Buffer** | simplicity, compact IA, insight-to-action bridge |
| **Metricool** | deterministic automation, permissions, broad first-party analytics |
| **Later** | first-party timing hierarchy, trend lifecycle, Trial Reels |
| **Flick / Iris** | persistent Brand Hub, strategy state, brand-specific trend adaptation |
| **Predis** | understand the SMB "one tool does everything" alternative; do not copy its identity |

---

# 15. Dossier index

Each dossier follows the same fixed schema.

1. Product card
2. ICP / JTBD / positioning
3. Access & evidence confidence
4. Activation / first-value path
5. Canonical user flow
6. UI / screen inventory
7. Capability inventory
8. Automation / operating model
9. Evidence / data / AI model
10. Action / approval / execution boundary
11. Integrations
12. Commercial model
13. Strengths
14. Weaknesses / risks
15. Vitreum relevance
16. Borrow / Adapt / Avoid / Open Eval
17. Unknowns
18. Sources

Files:

- `competitors/growth-coach/virlo.md`
- `competitors/growth-coach/vidiq.md`
- `competitors/growth-coach/socialinsider.md`
- `competitors/growth-coach/sprout-social.md`
- `competitors/growth-coach/hootsuite.md`
- `competitors/growth-coach/buffer.md`
- `competitors/growth-coach/metricool.md`
- `competitors/growth-coach/later.md`
- `competitors/growth-coach/flick-iris.md`
- `competitors/growth-coach/predis-ai.md`

---

# 16. How to use this knowledge base in product work

## Question: "Who already does this feature?"

Start with **Section 4 — Master capability matrix**.

Then open the relevant dossier and inspect:

- Capability inventory
- How it works
- Evidence type
- Limitation

## Question: "How should the flow work?"

Start with **Section 5 — User-journey matrix**.

Then inspect:

- Canonical user flow
- UI / screen inventory
- Screenshot evidence where available

## Question: "Should we build this?"

Start with **Section 10 — Operational feasibility** and **Section 13 — Decision register**.

Do not infer "competitor has feature → Vitreum must have feature."

## Question: "What is actually automatic?"

Use **Section 7 — Automation / operating model**, then the product dossier.

## Question: "What evidence supports the recommendation?"

Use **Section 8 — Evidence / data / AI**.

## Question: "What should the UI look like?"

Use:

- Section 6 — UX / UI matrix
- screenshot index
- product dossier screen inventory

## Question: "How do competitors make money?"

Use **Section 9 — Commercial / packaging matrix**.

## Question: "What is still unknown?"

Open the product dossier's **Unknowns** section.

Never treat an empty field as evidence.

---

# 17. Knowledge-base maintenance rules

1. **Do not overwrite historical research.**
   R7B/R7C remain time-stamped source artifacts.

2. **Update the normalized dossier when evidence changes.**
   Add the new checked date and evidence source.

3. **Price claims require a date.**
   Pricing is especially volatile.

4. **LIVE_APP beats marketing copy for visible product behavior.**

5. **Official docs beat inference for documented mechanics.**

6. **Community evidence is a counter-signal, not ground truth.**

7. **Do not collapse feature presence and product quality.**
   A feature can exist but be poorly surfaced or weakly integrated.

8. **Do not collapse automation and autonomy.**
   Background intelligence can be automatic while irreversible action remains approval-controlled.

9. **Do not use competitor breadth as a roadmap.**
   Every competitor feature must pass Vitreum relevance and feasibility.

10. **Keep NOT_VERIFIED explicit.**
    Unknown is better than invented completeness.

---

# 18. Current strategic conclusion

The normalized comparison makes one point clearer than the narrative reports alone:

The market already has strong solutions for most individual slices:

- public trend discovery;
- creator diagnosis;
- automatic insight feeds;
- anomaly detection;
- AI social agents;
- planning;
- generation;
- publishing;
- governance;
- analytics;
- listening.

Vitreum's opportunity is not feature accumulation.

The defensible product loop remains:

`business objective → automatic relevant evidence → meaningful-change detection → business-specific action/experiment → controlled execution handoff → first-party/business outcome → persisted learning → revised next decision`

That is the standard against which future Coach samples should be evaluated.
