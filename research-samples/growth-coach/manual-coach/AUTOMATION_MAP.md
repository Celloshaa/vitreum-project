# Automation Map — Manual Coach Sample to Vitreum

Status: **REAL_WORLD_SAMPLE / NON_AUTHORITY**

This file classifies observed manual work. It does not claim that every listed action is already implemented or should be automated.

## Classification vocabulary

| Class | Meaning |
|---|---|
| **AUTOMATE_CANDIDATE** | Reasonable system-owned action if current platform/provider capability, policy and product scope support it |
| **RAW_ASSET_NEEDED** | Customer/business must provide factual real-world media or input first |
| **APPROVAL_NEEDED** | Human consent should gate an external, identity-sensitive or irreversible action |
| **PLATFORM_SENSITIVE** | Current platform/API/policy/rate-abuse constraints must be verified before automation |
| **OFF_PLATFORM** | Requires real-world human action |
| **EVIDENCE_NEEDED** | Tactic/threshold is not strong enough to become product policy without measured evidence |
| **NOT_COACH_OWNED** | Belongs to another Vitreum bounded context/execution capability |

## Manual instruction → operational owner

| Observed manual job | Candidate owner | Classification | Operational meaning |
|---|---|---|---|
| Choose daily Story objective/theme | Coach | **AUTOMATE_CANDIDATE** | Select from business objective, current evidence and active experiment |
| Build Story sequence | Coach + Content | **AUTOMATE_CANDIDATE** | Convert decision into an executable content sequence |
| Choose exact Story start time | Coach | **EVIDENCE_NEEDED** | Prefer first-party follower/performance evidence and controlled tests over copied fixed hours |
| Write Story/reel/post copy | Content | **AUTOMATE_CANDIDATE** | Generate from objective, brand truth, assets and approved claims |
| Select Poll / Question / slider / tap sticker | Coach + Content | **AUTOMATE_CANDIDATE** | Mechanism can be selected automatically if the execution surface supports it |
| Use a personal photo | Customer/assets → Content | **RAW_ASSET_NEEDED** | Ask only when existing approved asset inventory is insufficient |
| Use customer before/after | Customer/assets → Content | **RAW_ASSET_NEEDED + APPROVAL_NEEDED** | Requires factual source media, rights/consent and provenance |
| Record during-service footage | Customer/operator | **RAW_ASSET_NEEDED + OFF_PLATFORM** | Vitreum cannot fabricate factual real-world service footage |
| Edit raw clips / layouts | Content | **AUTOMATE_CANDIDATE** | System-owned transformation once inputs exist |
| Publish Story/post/reel | Execution layer | **AUTOMATE_CANDIDATE + APPROVAL_NEEDED** | External/public write should follow current authorization policy |
| Add location | Execution layer | **AUTOMATE_CANDIDATE** | Only when location truth and platform capability are known |
| Create DM keyword/number CTA | Coach + Content | **AUTOMATE_CANDIDATE** | Choose by objective and measure resulting intent/conversion |
| Ask user to send photo/reference for consultation | Coach + DM/execution | **AUTOMATE_CANDIDATE** | Build structured intake with privacy/consent controls |
| Reply to consultation/Message Requests | Interaction/DM layer | **NOT_COACH_OWNED + APPROVAL_NEEDED** | Policy-controlled customer communication; Coach may supply intent/context |
| Route booking/reservation | Booking/execution integration | **AUTOMATE_CANDIDATE** | Typed conversion handoff where an integration exists |
| React to follower Stories | Interaction layer | **PLATFORM_SENSITIVE + EVIDENCE_NEEDED** | Do not mass-automate merely because a human coach prescribes it |
| Like posts/comments in Home/Explore | Interaction layer | **PLATFORM_SENSITIVE + EVIDENCE_NEEDED** | Fixed quotas have no authority here |
| Comment on local/niche posts | Interaction layer | **PLATFORM_SENSITIVE + APPROVAL_NEEDED** | Relevance, brand safety and spam policy matter |
| Save posts to collections | Scout/evidence or interaction | **AUTOMATE_CANDIDATE** if supported | Prefer evidence capture/research value over activity-for-activity's-sake |
| Mark Interested / Not Interested | Account interaction layer | **PLATFORM_SENSITIVE + EVIDENCE_NEEDED** | Changes the personalized feed and is not neutral research |
| Follow targeted accounts | Interaction layer | **PLATFORM_SENSITIVE + EVIDENCE_NEEDED** | Not a default growth mechanism without evidence and policy clearance |
| Unfollow batches | Interaction layer | **PLATFORM_SENSITIVE + EVIDENCE_NEEDED** | Not a default product policy |
| Increase activity on publishing days | Coach | **EVIDENCE_NEEDED** | Treat as hypothesis, not fixed rule |
| Build local-professional target list | Scout/research | **AUTOMATE_CANDIDATE** | Discover/classify potential audience or partnership candidates |
| Find adjacent beauty partners | Scout/research | **AUTOMATE_CANDIDATE** | Candidate generation should be evidence/provenance aware |
| Draft personalized collaboration pitch | Coach + Content | **AUTOMATE_CANDIDATE** | Use actual partner/business context |
| Send collaboration outreach | External action/CRM-like handoff | **APPROVAL_NEEDED** | External outreach should be controlled and auditable |
| Coordinate joint Reel/content | Content + customer/partner | **RAW_ASSET_NEEDED + APPROVAL_NEEDED** | Requires coordination, rights and external party consent |
| Recommend username/name/bio/category change | Coach | **AUTOMATE_CANDIDATE** | Coach can detect/recommend based on conversion/profile evidence |
| Apply username/name/bio/category change | Admin/account operations | **NOT_COACH_OWNED + APPROVAL_NEEDED** | Identity/account mutation belongs outside Coach |
| Change profile photo | Customer/assets + Admin | **RAW_ASSET_NEEDED + APPROVAL_NEEDED** | Brand identity action |
| Create/update Highlights | Content/Admin/execution | **AUTOMATE_CANDIDATE + APPROVAL_NEEDED** | Depends on exact platform support |
| Observe competitor educational posts | Scout | **AUTOMATE_CANDIDATE** | Systematic research with provenance |
| Save trend examples | Scout/evidence store | **AUTOMATE_CANDIDATE** | Evidence substrate, not automatic imitation |
| Decide whether a trend fits the business | Coach | **AUTOMATE_CANDIDATE + EVIDENCE_NEEDED** | Applicability reasoning must use customer context |
| Build weekly content calendar | Coach + Content | **AUTOMATE_CANDIDATE** | Calendar is downstream and revisable when evidence changes |
| Selfie verification | Account owner | **OFF_PLATFORM + NOT_COACH_OWNED** | Must be performed by the real account owner |
| Enable 2FA / manage backup codes | Admin/security | **NOT_COACH_OWNED** | Security function, never Coach reasoning |
| Send customer a long daily checklist | None as default | **AVOID_AS_PRIMARY_PRODUCT** | Vitreum should execute supported work and surface only decisions, asset requests, approvals and exceptions |

## Responsibility transformation

The sample's operating model is:

`coach decides → coach writes instructions → customer sources assets → customer edits → customer posts → customer engages → customer follows up`

The Vitreum target is:

`automatic evidence → Coach decision → asset request only if necessary → Content/execution performs supported work → approval at required boundary → outcome capture → learning`

The important product transformation is therefore **transfer of operational burden**, not automation of every tactic.

## Automation gate

An observed manual action should become a Vitreum default only when all relevant gates pass:

1. **Product relevance** — the job contributes to the customer objective.
2. **Evidence** — stronger evidence supports the mechanism or it is explicitly an experiment.
3. **Provider capability** — current execution path supports it.
4. **Platform/policy safety** — automation does not rely on abusive or prohibited behavior.
5. **Authorization** — external action is permitted.
6. **Measurement** — outcome can be observed enough to learn.
7. **Bounded-context ownership** — Coach does not duplicate Admin, Content, DM or execution ownership.
