# Socialinsider — Growth Coach Competitor Dossier

Last checked: 2026-12-11
Product class: social analytics / benchmarking / proactive insights
Primary evidence: OFFICIAL_DOC + prior product research
Research depth: high documentation, no current interior LIVE_APP
Vitreum relevance: very high

## 1. Product card

| Field | Normalized value |
|---|---|
| Primary ICP | social teams, agencies, brands |
| Core JTBD | detect meaningful performance changes across own and competitor profiles |
| Positioning | analytics/benchmarking moving toward proactive insight delivery |
| Product center | profile data → evidence-gated insight cards → AI follow-up |
| Automation maturity | L2–L3 |
| Commercial model | subscription by profiles/seats/history/advanced access |
| Current access | OFFICIAL_DOC |

## 2. ICP / JTBD / positioning

**JTBD:** “Tell me what materially changed and why, without making me search every dashboard.”

For Vitreum, Socialinsider is primarily a reference for the **attention-feed / decision-inbox UX**.

## 3. Access & evidence confidence

| Area | Evidence | Confidence |
|---|---|---|
| Insights Hub behavior | OFFICIAL_DOC | High |
| Insight types / card anatomy | OFFICIAL_DOC | High |
| Evidence gating | OFFICIAL_DOC / release notes | High |
| Competitor context | OFFICIAL_DOC | High |
| Pricing | OFFICIAL_DOC | High, time-sensitive |
| Interior usability details | NOT_VERIFIED | Unknown |

## 4. Activation / first-value path

1. Project/profile data is configured.
2. Socialinsider collects account and competitor evidence.
3. Insights Hub creates meaningful insights automatically.
4. User opens a timeline grouped by recency.
5. Card explains what happened, why and supporting metrics.
6. User can continue into contextual AI.

## 5. Canonical user flow

`Own + competitor data → evidence sufficiency check → meaningful change → Opportunity/Risk/Top Performer/Milestone card → contextual AI follow-up`

Missing from Vitreum target:
`→ explicit experiment/action → business outcome → persisted learning`

## 6. UI / screen inventory

Documented Insights Hub:
- timeline grouped by Today / This week / Earlier;
- Opportunity;
- Risk;
- Top Performer;
- Milestone;
- visual + what happened + why + metrics/comparison;
- “Ask Socialinsider AI”.

Persisted screenshot: **NOT_AVAILABLE** in R7D because authenticated interior access was not safely available.

## 7. Capability inventory

| Capability | Status | Note |
|---|---|---|
| First-party analytics | S | core |
| Competitor benchmarking | S | core |
| Proactive insight feed | S | automatic |
| Evidence thresholding | S | insight published only with enough evidence |
| AI follow-up | S | context attached to insight |
| Public niche discovery | P | competitor/profile oriented |
| Concrete execution | W | analytics/recommendation boundary |
| Closed business-outcome learning | W | not demonstrated |

## 8. Automation / operating model

**Dominant:** L2–L3.

The user does not need to run a separate analysis each time. Insights appear as data accumulates.

Important mechanism:
**automatic does not mean produce an insight for every fluctuation.**

## 9. Evidence / data / AI model

Inputs:
- own profile metrics;
- competitor profile metrics;
- comparison periods / benchmarks.

Control:
- sufficient-evidence gate.

AI:
- contextual explanation and follow-up.

Trust pattern:
**what happened + why + evidence**, then conversation.

## 10. Action / approval / execution boundary

Socialinsider is not primarily a publisher.

Action is analytical/recommendation-oriented.

For Vitreum this is useful because it demonstrates that a high-value Coach surface can stop before owning execution.

## 11. Integrations

Exact current integration catalog: **NOT_VERIFIED** in R7D.

Core external dependency is supported social profile/project data.

## 12. Commercial model

Research snapshot:
- Adapt ~$99/month or ~$82 annual-equivalent;
- Optimize ~$149 / ~$124 annual-equivalent;
- Predict ~$239 / ~$199 annual-equivalent;
- Enterprise custom.

Packaging: profiles, seats, history depth, advanced capability.

## 13. Strengths

- proactive attention feed;
- low cognitive load;
- strong insight taxonomy;
- evidence gating;
- own + competitor context;
- context-aware AI handoff.

## 14. Weaknesses / risks

- still analytics-centered;
- recommendation loop does not clearly close on business outcomes;
- interior interaction quality was not directly tested in R7D.

## 15. Vitreum relevance

Primary reference for:
- daily Coach feed;
- meaningful-change cards;
- evidence collapsed behind simple explanation;
- AI as follow-up rather than required first action.

## 16. Borrow / Adapt / Avoid / Open Eval

### BORROW
- automatic insight timeline;
- evidence sufficiency;
- what/why/evidence card;
- contextual AI follow-up.

### ADAPT
- every Vitreum card should end in an explicit decision, experiment or NO_ACTION.

### AVOID
- stopping at analytics explanation.

### OPEN_EVAL
- exact card taxonomy;
- exact evidence threshold;
- ideal feed grouping/cadence.

## 17. Unknowns

- exact current interior screen hierarchy;
- alert/notification tuning;
- precise AI memory model;
- business-outcome integrations.

## 18. Sources

- `VITREUM_GROWTH_COACH_DEEP_COMPETITOR_MASTERY_REFRESH_2026-12-10.md`
- https://howto.socialinsider.io/en/articles/17742476-insights-hub-the-complete-guide
- https://howto.socialinsider.io/en/articles/18299204-october-2026
- https://www.socialinsider.io/pricing
