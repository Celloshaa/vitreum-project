# Vitreum × HookMyApp Product-Integration Review

Status: evidence map for independent re-verification; not a final architecture decision
Updated: 2026-10-01
Scope: Instagram connection/OAuth, white-label limits, transport architecture, and HookMyApp coverage across Vitreum Admin, Coach, Content Studio, Publishing, and Measure.

## 0. Neutrality rule

This document does not declare the current implementation best, wrong, or final.
It records the current product definition, current code shape, evidence that supports or conflicts with it, alternatives that were discovered, and questions that a later reviewer must re-check.

The independent reviewer must not assume the current implementation should be preserved and must not assume it should be replaced.

## 1. Product model the integration must serve

Vitreum is a B2B SaaS for businesses, creators, stores, brands and teams that directly connect their own Instagram Professional account.

Customer-facing surfaces:
- Admin: inbox, DMs/comments, replies/moderation, rules/automations, human handoff/approval, contacts/history, operational actions.
- Coach: first-party performance + public trend intelligence + recommendations.
- Content Studio: create/edit Reel/post/carousel/caption/assets, variants and previews.
- Publishing: shared platform capability for final delivery.
- Measure: account performance plus Vitreum operation/automation attribution.
- Scout: internal public-trend discovery, separate from customer account transport.

HookMyApp is a provider/infrastructure candidate. It must not define the product domain. AI/model/provider choice is separate and replaceable.

## 2. Current implementation being reviewed

Current code: `poc/instagram_connection/vitreum_admin_router.py`.

Current sequence:
```text
Vitreum browser/session
 -> provisional Vitreum user
 -> create HookMyApp customer workspace
 -> create targeted Instagram onboarding link
 -> Vitreum launch endpoint
 -> current cosmetic relay calls /org/connect/<token>/start
 -> Instagram/Meta authorization
 -> HookMyApp callback/finalize
 -> Vitreum success/failure redirect
 -> separate signed connectedNotificationUrl event
 -> verify exact target workspace + returned channel
 -> bind Instagram identity + workspace + channel
 -> org-level inbound webhook for DMs/comments
```

### Public/supported part

Current evidence supports these primitives:
- SaaS customer workspaces and onboarding links;
- explicit customer creation;
- optional targeted `targetWorkspaceId`;
- `externalId`, `successRedirectUrl`, `failureRedirectUrl`, `connectedNotificationUrl`;
- HMAC-signed connection events;
- organization default message destination;
- per-channel/workspace identity.

Sources include the official Agent Skill customer reference, OpenAPI snapshot, llms-full snapshot, CLI source/tests, and earlier live tests.

### Non-public part in current code

Current code also calls `GET /org/connect/<token>/start` through `_cosmetic_onboarding_start_sync()` to skip the visible HookMyApp relay page.

The endpoint was discovered from HookMyApp's production frontend and was technically observed to work.

However, `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_281.md` says the endpoint is internal to HookMyApp's frontend and is not a supported customer-backend integration contract. The same evidence says the supported SaaS pattern is to open the onboarding URL supplied by HookMyApp.

Therefore the current code contains a real evidence conflict: a technically working branding shortcut versus a vendor-supported contract. This must be independently re-verified before calling the implementation optimal.

## 3. Connection/OAuth paths that should be compared independently

Do not preselect a winner.

### Path A — supplied SaaS onboarding URL

`Vitreum -> app.hookmyapp.com/connect/<token> -> Instagram/Meta -> HookMyApp finalize -> Vitreum redirects/event`

Evidence: official SaaS docs, Agent Skill, CLI customer onboarding, historical support.

Questions: exact current visible relay behavior, mobile/in-app-browser behavior, current supported customization.

### Path B — supplied SaaS onboarding plus current internal first-hop bypass

`Vitreum -> internal /org/connect/<token>/start -> Instagram/Meta -> HookMyApp finalize -> Vitreum`

Evidence: current code and technical observation.
Conflict: historical support classified the start endpoint as internal/unsupported.

Questions: whether status changed, whether a public equivalent now exists, and failure/migration risk if frontend behavior changes.

### Path C — untargeted onboarding with provider auto-created customer

Official docs state an onboarding link not pinned to a customer can create one when connection completes.

Historical Vitreum evidence includes one untargeted attempt ending in `service_error`; that single attempt does not prove the feature is generally invalid.

Questions: intended current production semantics, identity correlation, duplicate/race/cancel behavior, and cleanup.

### Path D — pre-created customer + targeted onboarding

This is the supported portion of the current Vitreum design.

Questions: whether pre-creation is necessary, optional, or simply one valid pattern; abandoned-workspace cleanup; workspace-count economics.

### Path E — own/team channels connect / instagram oauth start

HookMyApp exposes this for own/team channels. The Agent Skill historically distinguishes it from SaaS end-customer onboarding.

Question: verify the current distinction and whether a new SaaS-compatible OAuth-start/SDK/embedded flow exists.

### Path F — Vitreum-owned Meta app / direct Meta integration

This is a separate architecture, not a known HookMyApp white-label feature.

Questions:
- current Meta Instagram Login/API requirements;
- app review, permissions, business verification and webhook/token lifecycle;
- whether HookMyApp can still provide any transport while Vitreum owns the Meta app;
- whether using a Vitreum app bypasses most of HookMyApp's value;
- operational/compliance cost versus HookMyApp SaaS onboarding.

Important distinction: 'HookMyApp SaaS Mode did not offer BYO app in the investigated evidence' is not the same claim as 'a Vitreum-owned Meta integration is impossible'.

## 4. White-label evidence map

| Layer | Current evidence | Evidence class | Re-check |
|---|---|---|---|
| Vitreum UI before connect | Vitreum-controlled | CODE_OBSERVED | normal UX review |
| Initial onboarding URL | `app.hookmyapp.com/connect/<token>` | DOCUMENTED | yes |
| Custom CNAME/domain | historical support says unavailable | HISTORICAL_SUPPORT | yes |
| Custom logo/name/colors | historical support says unavailable | HISTORICAL_SUPPORT | yes |
| Meta/Instagram consent app identity | historical live UI showed HookMyApp identity | LIVE_PROVEN + HISTORICAL_SUPPORT | yes |
| BYO/dedicated Vitreum Meta app in HMA SaaS Mode | historical support says unavailable | HISTORICAL_SUPPORT | yes |
| Vitreum success/failure UI | redirects are supported | OPENAPI/DOCUMENTED | yes |
| Signed server completion | supported | DOCUMENTED/LIVE/QA | yes |
| Internal first-hop bypass | current code; technically worked | CODE_OBSERVED/NON_PUBLIC | explicitly yes |
| Full provider invisibility through a supported HMA path | not established; historical support says no | HISTORICAL_SUPPORT | yes |

Current OpenAPI/onboarding snapshots expose redirects/correlation/destination fields but no branding/logo/theme/custom-domain/BYO-app field.

That absence is evidence about the inspected interface, not proof that a new commercial/dashboard feature can never exist.

## 5. Criteria for judging connection quality

Compare every candidate using the same criteria:
- vendor support status;
- public/stable contract;
- customer-visible hops;
- third-party branding;
- Meta consent identity;
- account/workspace ownership determinism;
- tenant isolation;
- retry/cancel/race semantics;
- server-side completion truth;
- reconnect;
- abandoned-signup cleanup;
- secret handling;
- webhook setup/inheritance;
- observability/request IDs;
- browser/mobile/in-app-browser compatibility;
- dependency on internal endpoints;
- operational burden;
- vendor lock-in;
- Meta compliance/review burden;
- migration cost;
- customer support burden.

Fewer visible hops and stronger vendor support are separate criteria; neither should silently override the other.

## 6. HookMyApp coverage across final Vitreum

Legend: Transport covered = provider primitive appears available. Partial = useful provider input/output but not the product capability. Outside HookMyApp = Vitreum/another subsystem owns it.

### 6.1 Admin

| Capability | HookMyApp role | Boundary |
|---|---|---|
| Connect customer Instagram | Transport covered | SaaS onboarding |
| Health/reconnect | Transport covered | channel health/lifecycle |
| Receive DMs | Transport covered | webhook |
| Receive comments/mentions/story interactions | Transport covered | webhook surfaces |
| Read conversations/history | Transport covered | inbox/thread APIs |
| Send/reply DM | Transport covered | Meta eligibility/windows apply |
| Public/private comment reply | Transport covered | provider/Meta primitives |
| Hide/unhide/delete comment | Transport covered | moderation primitive |
| Seen/reactions/attachments where supported | Transport covered | provider/Meta primitive |
| Participant lookup | Partial | data primitive, not product CRM |
| Inbox UI | Outside HookMyApp | Vitreum |
| Contacts/CRM model | Partial/outside | Vitreum model needed |
| Trigger/rule builder | Outside HookMyApp | Vitreum |
| Automation state machine | Outside HookMyApp | Vitreum |
| Business knowledge/RAG/graph | Outside HookMyApp | provider-neutral intelligence |
| Response generation | Outside HookMyApp | provider-neutral intelligence |
| Approval/human handoff | Outside HookMyApp | Vitreum |
| Owner escalation | Outside HookMyApp | Vitreum/integration |
| Product audit/dedupe/idempotency | Outside/partial | Vitreum semantics |
| Product notifications | Partial | provider health signals exist; Vitreum owns UX |

Working interpretation to verify: HookMyApp fills much of the Instagram connection/transport/control plane for Admin, but not the Admin product's knowledge, decision, workflow, CRM, UI, human-operation or automation layers.

### 6.2 Coach

| Capability | HookMyApp role | Boundary |
|---|---|---|
| Customer profile/own media | Transport covered | first-party reads |
| Account insights | Transport covered | documented metrics |
| Media/Reel/Story insights | Transport covered/metric-dependent | exact fields need re-check |
| Publishing result readback | Partial | join/attribution is Vitreum |
| Automation outcome measurement | Partial | IG-side evidence only |
| Publish timing inputs | Partial | exact required metrics need checking |
| Public trend discovery | Outside HookMyApp | Scout |
| Competitor/Explore crawling | Outside HookMyApp | not documented HMA surface |
| Trend lifecycle inference | Outside HookMyApp | Coach logic |
| Recommendations | Outside HookMyApp | Coach intelligence |
| Customer business context | Outside HookMyApp | Vitreum knowledge |

Working interpretation to verify: HookMyApp supplies first-party customer evidence for Coach, not public-market intelligence or recommendation logic.

### 6.3 Content Studio / Publishing

| Capability | HookMyApp role | Boundary |
|---|---|---|
| Read customer's own media | Transport covered | own-media API |
| Publish image/post | Transport covered | final publish |
| Publish Reel/video | Transport covered | final publish |
| Publish Story | Transport covered where eligible | Meta/account restriction |
| Publish carousel | Transport covered | final publish |
| Tags/location/collaborator/metadata | Partial/transport | exact fields need current check |
| Publish processing/container polling | Transport/partial | provider/Meta mechanics |
| Create assets | Outside HookMyApp | Studio |
| Video/image editing | Outside HookMyApp | Studio |
| Caption/script/variant generation | Outside HookMyApp | Studio/intelligence |
| Preview/versioning/approval | Outside HookMyApp | Vitreum |
| Asset storage/hosting | Outside HookMyApp | Vitreum/storage |
| Native music/effects/stickers parity | not established | API/provider limitation |
| Content calendar/scheduling logic | Outside HookMyApp | Vitreum |

Working interpretation to verify: HookMyApp fills the final Instagram publishing adapter and own-account readback, not content creation/editing.

### 6.4 Shared Measure / lifecycle

| Capability | HookMyApp role |
|---|---|
| Stable workspace/channel identifiers | provider control-plane primitive |
| Signed inbound delivery | provider transport primitive |
| Signed connect completion | provider connection primitive |
| Provider request IDs/logs | operational evidence |
| Action usage | provider COGS signal |
| Product analytics/cohort/attribution | Vitreum |
| Customer billing/entitlements | Vitreum |
| Cross-feature event model | Vitreum |
| Admin -> Coach -> Studio feedback loop | Vitreum orchestration |

## 7. Current hypothesis about the puzzle boundary

Current evidence suggests HookMyApp is a candidate shared Instagram edge/transport layer rather than the Admin, Coach or Studio themselves.

```text
Vitreum domain/product
  Admin workflows / knowledge / decisions
  Coach analysis / recommendations
  Studio creation / editing / planning
  identity / billing / audit / orchestration
           |
      provider adapter boundary
           |
HookMyApp candidate layer
  connection / channel / webhook / inbox primitives
  comments / messages / insights / publish
           |
Meta / Instagram
```

The independent reviewer should verify whether this is the cleanest boundary or whether capabilities are duplicated, missing, unnecessarily provider-coupled, or better owned elsewhere.

## 8. Documentation inconsistencies found

### 8.1 Current code vs support evidence

`poc/instagram_connection/vitreum_admin_router.py` currently uses the internal first-hop relay.

`HOOKMYAPP_KNOWLEDGE/evidence/support_sup_281.md` says the endpoint is internal/unsupported and the supplied onboarding URL is the supported production pattern.

The implementation-description document now records this as an evidence conflict instead of treating it as a settled production standard. The conflict remains open for independent re-verification.

### 8.2 Old product stack authority wording

`INSTAGRAM_PRODUCT_STACK.md` contains older authority wording and historical states that later tests/cleanup superseded.

### 8.3 Admin == AI wording

Older `COMMERCIAL_AI_PRODUCT_BRAINSTORM_HANDOFF_FA.md` language treats Admin AI as the product definition. Current product model treats Admin as a product capability; model/AI is an implementation choice.

### 8.4 Trend Coach provider-specific AI wording

`TREND_COACH_PLAN.md` contains older fixed model/provider assumptions. They are not part of the HookMyApp boundary.

### 8.5 Scope of 'white-label impossible'

Evidence supports the narrower historical claim that the investigated HookMyApp SaaS Mode did not expose custom domain/branding/BYO Meta app and support confirmed that at the time.

It does not prove that HookMyApp can never add such a feature, that direct Meta with a Vitreum-owned app is impossible, or that the current internal-endpoint workaround is production-safe.

## 9. Independent verification questions

### Connection
1. What are all currently supported HMA SaaS end-customer Instagram connection paths?
2. Is pre-created customer + targeted onboarding necessary, optional, or just one pattern?
3. Is untargeted auto-create currently intended/reliable for SaaS production?
4. Is there a new public OAuth-start, SDK, embedded, popup or direct-link mechanism?
5. Is org-default webhook inheritance still intended?
6. Is connectedNotificationUrl still the strongest server-side completion signal?
7. Does current Vitreum retry/cancel/race state match current provider semantics?

### White-label
8. Is custom domain/CNAME now available?
9. Are logo/name/colors customizable?
10. Is BYO/dedicated Meta app available in SaaS Mode?
11. Is provider domain hideable through a supported mechanism?
12. What branding remains visible on Meta/Instagram consent?
13. Is `/org/connect/:token/start` still internal/unsupported?
14. If Vitreum app identity is required, what direct-Meta architecture is needed and what HMA functionality could remain?

### Admin
15. Which ManyChat-like transport primitives are complete?
16. Which required events/actions are missing or Meta-limited?
17. Does HMA now expose higher-level automation/rules/contact abstractions worth using?
18. What should remain Vitreum-owned to keep provider concepts out of product domain?

### Coach
19. Which exact first-party metrics are available now?
20. Which metrics are absent or media/account-type dependent?
21. Can publish IDs/outcomes be reliably joined to Coach recommendations?
22. Where is Scout still required?

### Content Studio
23. Which publish types/metadata are fully supported now?
24. Which native Instagram creative features cannot be reproduced through API publishing?
25. What processing/polling/retry semantics are required?
26. Which storage/scheduling/creation responsibilities remain Vitreum-owned?

### Architecture
27. Does HMA create duplicated state Vitreum should not mirror?
28. Are provider-specific concepts leaking above the adapter boundary?
29. Which provider identifiers must persist and which should remain adapter-internal?
30. What migration boundary would allow replacing HMA without rewriting Admin/Coach/Studio domain logic?

## 10. Evidence sources

Local official snapshots:
- `HOOKMYAPP_KNOWLEDGE/sources/llms-full.txt`
- `HOOKMYAPP_KNOWLEDGE/sources/openapi.yaml`
- `HOOKMYAPP_KNOWLEDGE/sources/github/agent-skills/`
- `HOOKMYAPP_KNOWLEDGE/sources/github/cli/`
- `HOOKMYAPP_KNOWLEDGE/indexes/**`

Historical/live evidence:
- `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_281.md`
- `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_282.md`
- `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_283.md`
- `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`

Current implementation:
- `poc/instagram_connection/vitreum_admin_router.py`
- `poc/instagram_connection/hookmyapp_router.py`

Product docs to reconcile:
- `INSTAGRAM_PRODUCT_STACK.md`
- `TREND_COACH_PLAN.md`
- `COMMERCIAL_AI_PRODUCT_BRAINSTORM_HANDOFF_FA.md`
- Video/Studio implementation and repository docs
- `HOOKMYAPP_CAPABILITY_MAP.md`

External sources to re-check current state:
- HookMyApp public site/pricing;
- current HookMyApp docs/OpenAPI/MCP/CLI/dashboard;
- current Meta Instagram API/Login documentation.

## 11. Evidence discipline

The later review should separate:
- current documented fact;
- live observation;
- historical support statement;
- code behavior;
- inference;
- unresolved question.

Do not use 'best', 'optimal', 'impossible', 'fully white-label', 'fully supported' or 'complete' without an explicit criterion and evidence.