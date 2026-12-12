# Vitreum Growth Coach — R8 Community Intelligence Across Industries

Date: 2026-12-10
Branch: `task/p1-07-1-growth-coach`
Shrimp: `0477795f-1a3a-4bcd-b3fa-97d4d90ebd6d`
Status: **research / product semantics only — no live social actions, no final architecture freeze**

---

## 0. Owner decisions and parallel-work note

### Binding owner decision: one direct public-acquisition path

Phase-1 Coach public Instagram acquisition remains:

```text
one disposable general-purpose Scout
  -> instagrapi/private-mobile structured acquisition only
```

R8 does not add Browser, web-GraphQL, Virlo or another provider as a fallback.

### Parallel Zernio REST API v2 work

A separate branch/task is currently upgrading Vitreum's Zernio integration to the latest REST API v2.

R8 therefore deliberately stays **endpoint/schema-agnostic**.

Stable semantic assumption only:

- Zernio/official Instagram plane = connected customer's first-party account, publishing, inbox/comment and outcome data **where supported**;
- Vitreum = Business Truth, strategy, evidence interpretation, target/action selection and canonical learning;
- R8 does not freeze a legacy Zernio endpoint, field name or execution route;
- after the Zernio v2 branch is later integrated into `dev`, R10/final implementation work must re-read the accepted capability surface before freezing execution contracts.

This parallel work does not block R8 because R8 is about **what Community Intelligence should mean and produce**, not how a specific provider endpoint executes the action.

---

# PART I — COMMUNITY INTELLIGENCE DEFINITION

## 1. Working definition

Community Intelligence is the advanced-interaction side of Growth Coach.

It answers:

> Which accounts matter to this customer, why do they matter, is there a fresh reason to interact now, what interaction would create real relationship or business value, what evidence supports it, and what should we learn from the outcome?

It is **not**:

- an engagement quota bot;
- a follow/unfollow bot;
- a generic “engage 30 minutes per day” checklist;
- a follower-count maximizer;
- a mass-DM system;
- a list of random popular creators.

---

## 2. Desired daily product output

A customer should receive a **small, reasoned action list**, not an activity target.

Example shape:

```text
COMMUNITY TODAY

1. @local_account
   class: COMPLEMENTARY_BUSINESS
   why this target:
     - strong audience overlap
     - same city
     - not a direct competitor
     - active relevant post today
   why now:
     - fresh content about topic X
   proposed action:
     - contextual comment
   exact draft:
     - ...
   expected outcome:
     - relationship opening / profile discovery
   evidence:
     - public post
     - customer niche graph
     - prior outcome if any
   confidence:
     - HIGH
   review:
     - check reply/profile visit/follow/collab signal
   expiry:
     - while content remains fresh

2. @creator
   class: CREATOR
   ...
```

A valid daily output may also be:

`NO_ACTION`

when nothing is worth doing.

---

# PART II — EVIDENCE CLASSIFICATION

## 3. Evidence authority

R8 uses the existing Vitreum evidence taxonomy.

### `PLATFORM_CONTRACT`

Official Instagram/Meta capability or policy.

Use for:

- what the platform permits/exposes;
- hard constraints;
- official interaction surfaces.

### `PLATFORM_GUIDANCE`

Official Instagram/Meta creator/business guidance.

Use as:

- strong contextual prior;
- not causal proof.

### `BUSINESS_TRUTH`

Owner-approved facts about:

- offer;
- target audience;
- geography;
- language;
- positioning;
- constraints;
- exclusions;
- goals.

Hard customer context.

### `CUSTOMER_FIRST_PARTY`

Customer's own Instagram/Vitreum outcomes:

- comments;
- replies;
- DMs;
- mentions/tags;
- content performance;
- audience/follower activity;
- collaboration results;
- qualified inquiries;
- bookings/leads/orders where available.

Strong customer-specific evidence.

### `VERIFIED_PUBLIC_DATA`

Fresh public account/content facts collected by Scout.

### `OBSERVED_OUTCOME`

Result from a previous Vitreum plan/action.

### `CONTROLLED_EXPERIMENT`

Deliberate customer-specific test.

### `EMPIRICAL_EXTERNAL`

Credible multi-account research.

### `PRACTITIONER_CASE`

Agency/creator/operator case evidence.

### `COMMUNITY_EXPERIENCE`

Community/user experience.

### `HEURISTIC`

Plausible, unvalidated product rule.

### `ANECDOTE`

Seed hypothesis only.

---

## 4. Tactic disposition labels

Every Community tactic in R8 gets one of these semantic dispositions.

### `SUPPORTED`

Enough platform/practitioner/empirical evidence exists to make the tactic a normal candidate when context fits.

This still does **not** mean guaranteed causal lift.

### `USEFUL_HEURISTIC`

Plausible and professionally common, but insufficient evidence for a default causal claim.

May be proposed when target/opportunity quality is high.

### `EXPERIMENT`

Permissible but uncertain.

Requires:

- hypothesis;
- success metric;
- review point;
- stop condition.

### `WEAKLY_EVIDENCED`

Do not recommend by default.

May be retained only as a low-confidence idea.

### `STALE`

A historical growth-hack pattern whose original rationale is no longer credible enough for default use.

### `HARMFUL_OR_REJECTED`

Likely to create:

- spam;
- fake engagement;
- low-quality relationships;
- platform/policy risk;
- misleading measurement;
- user annoyance;
- poor brand fit.

Do not propose.

---

# PART III — CURRENT EXTERNAL EVIDENCE

## 5. Instagram/Meta: authentic engagement and personalized guidance

Current official Instagram Best Practices organizes creator guidance around:

- creation;
- engagement;
- reach;
- monetization;
- guidelines;

and includes personalized tips based on the account's own performance.

R8 inference:

> Community strategy should be customer-specific and outcome-driven, not imported from universal engagement rituals.

Source:

https://about.fb.com/news/2024/10/best-practices-education-hub-creators-instagram/

Evidence:

`PLATFORM_GUIDANCE`

---

## 6. Meta: fake engagement and inauthentic amplification

Meta has repeatedly enforced against services that artificially inflate:

- likes;
- followers;
- comments;
- views;

and against inauthentic distribution designed to make content appear more popular than it is.

R8 implication:

- engagement pods;
- fake likes;
- coordinated fake comments;
- mass activity intended to simulate popularity;

must not be product strategy.

Sources:

https://about.fb.com/news/2019/04/preventing-inauthentic-behavior-on-instagram/

https://about.fb.com/news/2020/10/taking-action-against-fake-engagement-and-ad-scams/

https://about.fb.com/news/2019/10/inauthentic-behavior-policy-update/

Evidence:

`PLATFORM_CONTRACT / PLATFORM_POLICY`

---

## 7. Comment replies: strongest current empirical Community signal found

Buffer's January 2026 analysis reports:

- more than 700,000 Instagram posts;
- nearly 68,000 accounts;
- fixed-effects account-relative comparison;
- posts where creators replied to comments had roughly 21% higher engagement relative to their own baseline;
- about 63% of profiles showed a positive effect.

Buffer explicitly states:

- correlation, not proven causation.

This is unusually strong evidence compared with most Community growth folklore.

Source:

https://buffer.com/resources/instagram-comments-engagement/

Evidence:

`EMPIRICAL_EXTERNAL`

R8 disposition:

**Replying to meaningful comments on the customer's own content = SUPPORTED.**

---

## 8. Two-way community management

Later's 2026 Instagram community guidance emphasizes:

- responding to comments and DMs;
- interactive Stories;
- UGC;
- consistent community presence;
- measuring saves, shares, DMs and comment quality rather than follower count alone.

Source:

https://later.com/blog/instagram-community/

Evidence:

`PRACTITIONER_GUIDANCE`

---

## 9. Creator partnerships have official platform support

Instagram/Meta currently provides:

- Creator Marketplace;
- creator recommendations;
- creator/audience filters;
- partnership messages;
- project/campaign workflow;
- partnership ads;
- analytics around partnerships.

Meta's business guidance explicitly recommends:

- fit;
- collaboration rather than one-way control;
- clear briefs;
- creator freedom;
- contracts/disclosures where applicable.

Sources:

https://www.facebook.com/business/instagram/collaborate-with-creators

https://about.fb.com/news/2024/02/creator-marketplace-for-brands-and-creators-to-collaborate-on-instagram/

Evidence:

`PLATFORM_CONTRACT + PLATFORM_GUIDANCE`

R8 disposition:

**High-fit creator collaboration = SUPPORTED.**

---

## 10. Creator fit matters more than raw follower count

Current Sprout guidance recommends creator selection based on:

- audience fit;
- content style;
- brand alignment;

rather than follower count alone.

Current Later creator recruitment guidance recommends:

- focused shortlist;
- audience alignment;
- content quality;
- engagement;
- brand fit;
- prior campaign performance;
- brand safety.

Source:

https://sproutsocial.com/insights/instagram-marketing-strategy/

https://help-influence.later.com/en/articles/14816129

Evidence:

`PRACTITIONER_GUIDANCE`

R8 disposition:

**Creator/audience/brand fit = SUPPORTED selection logic.**

---

## 11. Focused shortlist beats broad outreach

Later's 2026 creator recruitment guidance explicitly recommends a smaller qualified shortlist before outreach.

R8 implication:

Do not output:

> Contact 100 creators today.

Prefer:

> Here are the 3–10 highest-fit creators/businesses with a concrete reason and clear offer.

Disposition:

**SUPPORTED workflow principle.**

---

## 12. Personalized creator outreach

A current Modash 2026 experiment reports:

- 964 creator outreaches;
- 170 personalized;
- 794 non-personalized;
- personalized acceptance ~21%;
- non-personalized acceptance ~5%;
- personalization was much slower.

This is vendor/operator evidence, not a universal controlled academic result.

Source:

https://newsletter.modash.io/p/personalized-influencer-outreach

Evidence:

`PRACTITIONER_CASE`

R8 implication:

- high-value/small-market creator outreach should be contextual;
- scale and personalization trade off;
- for Vitreum's <=5-customer local/service use case, precision is generally more valuable than mass volume.

Disposition:

**Contextual outreach = SUPPORTED/USEFUL depending action.**

---

## 13. Micro-creator/product-seeding evidence

Modash's 2026 case compilation reports examples where product seeding to highly relevant micro-creators generated:

- high participation;
- large volumes of creator content;
- lower acquisition costs in selected cases.

These are vendor/agency case studies, not universal guarantees.

Source:

https://www.modash.io/blog/micro-influencer-marketing

Evidence:

`PRACTITIONER_CASE`

R8 implication:

- small creators can be valuable when audience and product fit are strong;
- follower count alone is not the decision variable.

---

## 14. Collabstr marketplace evidence

Collabstr's 2026 report uses:

- 21,000+ collaborations;
- 200,000+ creators;

and reports strong small-budget creator activity, with beauty/fashion among large categories and many collaborations under $300.

Source:

https://collabstr.com/2026-influencer-marketing-report

Evidence:

`VENDOR_FIRST_PARTY_MARKETPLACE_DATA`

R8 implication:

Small creator collaborations are not exclusively enterprise tactics.

---

## 15. Local micro-influencers

Current Sprout small-business guidance explicitly recommends local micro-influencer collaborations for businesses that need city/region-specific reach.

Source:

https://sproutsocial.com/insights/social-media-marketing-ideas-for-small-businesses/

Evidence:

`PRACTITIONER_GUIDANCE`

R8 implication:

For local/service customers, geography can be a high-authority relevance dimension.

---

## 16. Complementary-business collaboration

Later's current community guidance recommends collaborating with:

- creators;
- complementary brands;

whose audiences overlap but who are not direct competitors.

Examples include:

- skincare + wellness;
- sustainable fashion + eco home.

Source:

https://later.com/blog/instagram-community/

Evidence:

`PRACTITIONER_GUIDANCE`

R8 disposition:

**Complementary-business target class = SUPPORTED as a relationship hypothesis.**

The exact business lift remains customer-specific.

---

## 17. DMs are valuable but recipients control access

Instagram supports:

- message requests;
- DM safety controls;
- spam filtering;
- user control over who can send requests.

Current platform behavior also limits unsolicited contact patterns in various contexts.

Meta explicitly emphasizes protection from spammy/low-quality DM requests.

Sources:

https://about.fb.com/news/2021/08/protecting-our-community-from-abuse-on-instagram/

https://about.fb.com/news/2024/06/protecting-athletes-and-fans-on-our-apps-during-major-sporting-events-this-summer/

https://about.fb.com/news/2021/12/metas-approach-to-safer-private-messaging/

Evidence:

`PLATFORM_CONTRACT / PLATFORM_SAFETY`

R8 implication:

- inbound/warm DMs are high-value relationship surfaces;
- cold unsolicited DM is not equivalent to an open inbox;
- bulk spam-style outreach is not a safe default Coach strategy.

---

## 18. Cold DM community evidence

Community/operator posts in 2026 report that:

- high-fit personalized Instagram outreach can receive replies;
- spray-and-pray templates degrade quality;
- creator/brand inboxes are increasingly crowded;
- brands report rejecting large volumes of templated AI pitches.

These are anecdotes/community evidence, not causal proof.

R8 interpretation:

> Cold DM can be a deliberate business-development experiment for high-fit targets, but not a default growth mechanic and never a mass-activity quota.

Evidence:

`COMMUNITY_EXPERIENCE`

---

## 19. Close Friends

Instagram currently supports multiple Close Friends-oriented sharing experiences, including:

- Close Friends sharing;
- location/privacy audience controls;
- newer private/social surfaces such as Instants.

Official evidence establishes the feature and private-audience role.

It does **not** establish:

> “adding followers to Close Friends increases growth.”

A 2025 community marketer post claims higher replies/conversions from mass Close Friends use, but that is:

- self-reported;
- tool-promotional;
- not independently verified.

Sources:

https://about.fb.com/news/2026/05/instants-share-in-the-moment/

Community anecdote:
Reddit MarketingGeek 2025 Close Friends growth thread.

R8 disposition:

**Close Friends as a relationship/VIP experiment = EXPERIMENT.**

**Bulk auto-add everyone as a universal growth hack = WEAKLY_EVIDENCED / REJECT AS DEFAULT.**

---

## 20. Broadcast Channels as a stronger official community primitive

Instagram Broadcast Channels currently support:

- direct creator-to-community communication;
- replies;
- prompts;
- polls;
- interaction insights;
- collaborator participation.

Meta reports very large aggregate message volume and positions channels as a way to deepen follower relationships.

Sources:

https://about.fb.com/news/2024/12/get-closer-to-your-community-with-replies-prompts-and-insights/

https://about.fb.com/news/2023/02/instagram-broadcast-channels-creators-deepen-connections-with-followers/

R8 interpretation:

Broadcast Channels are a stronger platform-supported “community deepening” primitive than treating Close Friends as a growth hack.

However:

- not every business/customer will have or need a channel;
- R8 does not add a new execution requirement;
- it is an adjacent future Community action type.

---

# PART IV — TARGET DISCOVERY

## 21. Community target classes

Community Intelligence needs a broad business graph, not a competitor list.

### `DIRECT_PEER`

Same/adjacent offer and customer.

Use for:

- market awareness;
- contextual relationship when appropriate;
- not automatically an outreach target.

### `COMPLEMENTARY_BUSINESS`

Different offer, overlapping audience.

Examples:

- salon + nail artist;
- salon + bridal makeup;
- restaurant + local event venue;
- gym + healthy café;
- wedding photographer + florist;
- SaaS + implementation consultant.

Often high relationship value.

### `LOCAL_HUB`

Accounts that aggregate or organize a local audience.

Examples:

- city guide;
- local media;
- event organizer;
- neighborhood page;
- chamber/community account.

### `CREATOR`

Individual or media creator with relevant audience/content.

### `EXPERT_AUTHORITY`

Industry expert/professional whose relationship can create credibility or knowledge exchange.

### `PARTNER_SUPPLIER`

Supplier, service partner or ecosystem business.

### `CUSTOMER_COMMUNITY`

Public account/community already associated with the customer audience.

### `EXISTING_CUSTOMER_OR_ADVOCATE`

First-party known relationship.

### `PROSPECT_OR_LEAD`

Only when Business Truth and product policy permit prospect-level Community Intelligence.

### `IRRELEVANT`

No meaningful fit.

### `RISKY`

Brand-safety/policy/identity issue.

---

## 22. Discovery sources under the owner single-path decision

### Customer first-party seeds

From Zernio/official/Vitreum where supported:

- existing commenters;
- DM participants;
- mentions/tags;
- prior collaborators;
- known customers/advocates;
- prior successful interactions.

### Public discovery

From the selected Scout/instagrapi path:

- account search;
- related/suggested profiles;
- creator recent media;
- hashtag/location pivots;
- comments/public interaction context;
- audio/content relationships where relevant.

### Business Truth

Owner/customer seeds:

- known local businesses;
- creators;
- suppliers;
- associations;
- communities.

R8 does not add a second discovery transport.

---

# PART V — TARGET DECISION MODEL

## 23. Stage 1: hard eligibility

Reject before ranking when:

- excluded by customer;
- irrelevant;
- risky;
- identity too ambiguous;
- evidence too stale;
- duplicate/pending action;
- target is saturated;
- no contextual reason exists;
- interaction would be generic spam;
- activity is intended only to manipulate engagement/follow-back;
- customer capacity/policy forbids the action;
- regulated/sensitive context makes the action inappropriate.

This remains deterministic product policy.

---

## 24. Stage 2: durable target relevance

Question:

> Is this account worth maintaining as part of this customer's relationship graph even if there is no reason to act today?

Inputs:

- business/audience overlap;
- geography;
- language;
- relationship class;
- topic/service fit;
- expertise/credibility;
- creator-content fit;
- audience authenticity/quality;
- prior interactions;
- prior outcomes;
- brand safety;
- customer preference.

Provisional grades:

- `T3_STRONG`
- `T2_RELEVANT`
- `T1_WEAK`
- `T0_REJECT`

Follower count is metadata, not the grade.

---

## 25. Stage 3: fresh opportunity

Question:

> Is there a specific reason to act now?

Inputs:

- relevant fresh post/Reel/Story/event;
- current request/question/comment;
- mention/tag;
- collaboration opportunity;
- local event/timing;
- new product/service launch;
- recent customer interaction;
- target relationship state;
- prior recent actions;
- saturation;
- expected relationship/business value;
- evidence confidence.

Provisional grades:

- `O3_HIGH_VALUE_NOW`
- `O2_WORTHWHILE`
- `O1_OBSERVE`
- `O0_NO_ACTION`

A T3 target can be O0 today.

---

## 26. Stage 4: proposed action

Only after target + opportunity pass.

The action must be chosen because it is the best expression of the opportunity, not because a quota requires activity.

---

# PART VI — TACTIC-BY-TACTIC INTERPRETATION

## 27. Reply to comments on customer's own content

### Disposition

**SUPPORTED**

### Why

- first-party relationship signal;
- direct service/community value;
- strong 2026 account-relative empirical correlation;
- customer can learn recurring questions/objections;
- comment can become a content input.

### Good use

- answer a real question;
- acknowledge useful contribution;
- continue a conversation;
- clarify service/product;
- surface objection or topic for future content.

### Bad use

- auto-replying generic emoji text to everything;
- turning every reply into a sales pitch.

### Measurement

- reply continuation;
- thread depth;
- qualified DM;
- profile/action;
- later repeat engagement;
- conversion if attributable.

---

## 28. Comment on another account's content

### Disposition

**USEFUL_HEURISTIC**

### Evidence status

Professionally common, but R8 did not find strong causal evidence that external comments systematically increase follower/reach outcomes.

### Require contextual value

At least one:

- specific observation;
- expert addition;
- genuine relevant question;
- useful resource/context;
- meaningful acknowledgement;
- relationship continuation.

### Hard negative

- “Amazing 🔥”
- “Nice post”
- copy/paste templates;
- comments whose only objective is visibility;
- repeated comment patterns across many accounts.

### Measurement

- reply;
- profile visit;
- follow;
- DM;
- later relationship;
- collaboration;
- qualified lead.

Comment count itself is not success.

---

## 29. Like target content

### Disposition

**USEFUL_HEURISTIC / LIGHTWEIGHT RELATIONSHIP SIGNAL**

### Meaning

A like is cheap and low-friction.

It can communicate:

> I saw this and it is genuinely relevant.

### Do not claim

- a like causes target followers to discover the customer;
- X likes/day increases reach;
- liking competitor-follower content is a reliable growth engine.

### Good use

- maintain a real relationship;
- acknowledge partner/creator/customer content;
- low-effort touch before/after a more meaningful interaction.

### Bad use

- mass liking;
- random competitor-follower likes;
- auto-like after follow as default;
- activity quota filler.

---

## 30. Follow target account

### Disposition

**SUPPORTED AS RELATIONSHIP/MONITORING ACTION; REJECT AS FOLLOW-BACK HACK**

### Test

Would we still want to follow this account if it never follows the customer back?

If no:

do not follow for growth.

### Good reasons

- monitor high-value creator;
- maintain partner relationship;
- customer/community relationship;
- local/complementary ecosystem;
- expert/authority;
- strategic peer.

### Bad reasons

- “they may follow back”;
- “we need 50 follows today”;
- “their followers look like our ICP” without a durable relationship reason.

---

## 31. Unfollow

### Disposition

**HIGIENE ONLY; STALE/HARMFUL AS GROWTH TACTIC**

### Valid reasons

- identity mismatch;
- account became irrelevant;
- brand-safety issue;
- relationship no longer relevant;
- explicit owner preference;
- account is inactive and customer wants graph hygiene.

### Invalid reason

- target did not follow back;
- free up quota for another follow wave.

### R8 conclusion

Follow/unfollow churn is not Community Intelligence.

---

## 32. Follow/unfollow growth strategy

### Disposition

**STALE / REJECT AS DEFAULT**

### Evidence

Current 2026 community discussion repeatedly describes it as:

- old growth-hacking behavior;
- low-quality;
- annoying;
- weak for durable audience value.

Some anecdotes still report follow-backs from niche-targeted follows.

That means:

- the mechanism may still sometimes cause follow-back;
- it does **not** become a high-quality product strategy.

### Product rule

Keep the useful part:

- niche/account segmentation.

Discard:

- follow-back farming;
- automated churn;
- numeric follow quotas.

---

## 33. Direct Message — inbound

### Disposition

**SUPPORTED**

Inbound DM is a strong relationship/business signal.

Use cases:

- question;
- consultation;
- service inquiry;
- support;
- partnership;
- referral;
- Story reply;
- existing conversation.

### Coach role

- prioritize;
- interpret intent;
- recommend response;
- draft response when appropriate;
- connect outcome to customer strategy.

Execution remains outside R8.

---

## 34. Direct Message — warm outbound

Examples:

- recent commenter;
- existing collaborator;
- prior customer/advocate;
- creator who expressed interest;
- business with current mutual context;
- account where public interaction established context.

### Disposition

**SUPPORTED / USEFUL depending context**

Message should include:

- why reaching out;
- why this target;
- relevant context;
- clear value or reason;
- low-friction next step.

---

## 35. Direct Message — cold high-fit outreach

Examples:

- creator partnership;
- local business collaboration;
- B2B ecosystem partner;
- product-seeding candidate.

### Disposition

**CONTROLLED EXPERIMENT / USEFUL HEURISTIC**

Not a universal organic-growth tactic.

### Conditions

- high target relevance;
- explicit business purpose;
- clear value exchange;
- short message;
- genuine personalization;
- no deceptive familiarity;
- no mass repeated template behavior.

### Measurement

- accepted request;
- reply;
- qualified conversation;
- collaboration;
- lead;
- negative response;
- block/report signal.

### Stop

If target class shows poor response/negative outcomes, reduce or stop.

---

## 36. Bulk cold DMs

### Disposition

**REJECT AS DEFAULT / HARMFUL-RISKY**

Reasons:

- spam perception;
- request-folder/recipient controls;
- platform filtering;
- brand damage;
- weak targeting;
- misleading activity metrics;
- customer-account risk.

Community anecdotes of successful high-volume outbound do not override platform/brand-quality constraints.

R8 does not build a mass-DM growth program.

---

## 37. Comment-to-DM / user-initiated automation

When a user:

- comments a keyword;
- replies to Story;
- sends a DM;
- otherwise initiates a permitted interaction;

a deterministic response flow can be a useful customer-experience mechanism where official capability allows it.

### Disposition

**SUPPORTED PRODUCT MECHANIC**

But:

- eligibility;
- message content;
- Business Truth;
- policy;
- follow-up logic;

remain Vitreum-owned.

This is distinct from cold unsolicited DM.

---

## 38. Creator collaboration

### Disposition

**SUPPORTED**

Selection dimensions:

- audience overlap;
- geography;
- language;
- content fit;
- brand fit;
- credibility;
- engagement quality;
- customer goals;
- prior campaign evidence;
- relationship state;
- cost/value exchange.

Follower count is secondary context.

### Possible collaboration forms

- co-created Reel;
- Collab post;
- Story;
- Live;
- product/service experience;
- UGC;
- giveaway with meaningful participation;
- expert interview;
- educational content;
- partnership ad if campaign/paid context requires it.

---

## 39. Local micro-creator collaboration

### Disposition

**SUPPORTED FOR LOCAL BUSINESSES WHEN FIT IS HIGH**

High-value dimensions:

- real local audience;
- city/region relevance;
- content quality;
- service/category fit;
- prior local brand work;
- trust/credibility;
- realistic deliverable;
- customer capacity.

Do not use follower count as the primary filter.

---

## 40. Complementary local business collaboration

### Disposition

**SUPPORTED AS RELATIONSHIP STRATEGY / CUSTOMER-SPECIFIC EXPERIMENT**

Examples:

- hair salon + makeup artist;
- nail artist + bridal shop;
- café + local bakery/event page;
- gym + healthy food business;
- photographer + florist;
- dentist + wedding/event ecosystem only when appropriate;
- B2B software + consultant/integrator.

Possible actions:

- contextual comment;
- relationship follow;
- DM with clear mutual value;
- co-created content;
- referral;
- local event;
- giveaway/campaign where appropriate.

Measure business/relationship outcomes, not just impressions.

---

## 41. Direct competitor interaction

### Disposition

**USEFUL HEURISTIC / CONTEXT-DEPENDENT**

Direct peer does not automatically mean “engage.”

Possible reasons:

- professional ecosystem;
- mutual learning;
- event;
- non-overlapping geography;
- collaboration/industry association.

Possible reasons not to:

- brand positioning;
- customer preference;
- competitive sensitivity.

Do not systematically comment/follow competitors just because they are competitors.

---

## 42. Story reply

### Disposition

**SUPPORTED WHEN GENUINELY CONTEXTUAL**

Story replies naturally produce conversational context.

Good:

- answer a question;
- react to relevant event;
- continue relationship;
- respond to a partner/creator/customer Story.

Bad:

- template replies to large lists;
- fake intimacy;
- hidden sales pitch.

---

## 43. Mentions and tags

### Disposition

**SUPPORTED HIGH-VALUE FIRST-PARTY SEED**

When another account mentions/tags the customer:

- relationship already exists;
- there is fresh context;
- follow-up/reply/repost may be high-value.

Use as:

- Community opportunity;
- UGC signal;
- collaboration signal;
- advocate/customer signal.

---

## 44. UGC response / reshare

### Disposition

**SUPPORTED WHEN PERMISSION/RIGHTS ARE SATISFIED**

Use cases:

- customer advocate;
- creator;
- product/service result;
- testimonial.

Community value:

- relationship acknowledgement;
- social proof;
- content supply.

Do not assume repost rights merely because content is public.

---

## 45. Send/share customer's own post to people

Historical coaching often uses mechanical rules such as:

> Send the post to 10 people.

### Disposition

**STALE/WEAK AS A FIXED RULE**

Current ranking discussions indicate sends/shares are meaningful signals.

That does **not** mean the customer should manufacture sends by pushing their own post to a quota of people.

Good:

- naturally share a relevant post to a person who has a clear reason to care;
- send follow-up content inside an existing conversation.

Bad:

- random send-to-10;
- coordination intended to manipulate ranking.

---

## 46. Ask people to share/send

### Disposition

**USEFUL HEURISTIC WHEN THE CONTENT/CTA MAKES SENSE**

Good CTA:

- “send this to someone choosing between X/Y”;
- “share with a teammate who handles X”;

when the content genuinely helps the recipient.

Bad:

- engagement bait disconnected from content.

R8 does not freeze CTA formulas; R9 handles content prescription.

---

## 47. Close Friends

### Disposition

**EXPERIMENT**

Potential use:

- VIP/customer group;
- warm prospects who opted into a close relationship;
- behind-the-scenes;
- limited offer;
- community feedback;
- high-affinity content.

Do not:

- auto-add all followers as a universal tactic;
- claim green-ring distribution is a guaranteed growth hack;
- treat list size as success.

Measure:

- Story views;
- replies;
- qualified conversations;
- conversions;
- opt-out/negative signals.

---

## 48. Broadcast Channel

### Disposition

**SUPPORTED PLATFORM PRIMITIVE / FUTURE COMMUNITY OPTION**

Potential use:

- recurring high-intent audience communication;
- prompts;
- polls;
- feedback;
- behind-the-scenes;
- creator/community collaboration.

Not required for Phase-1 Advanced actions unless separately selected.

---

## 49. Story polls/questions/stickers

### Disposition

**SUPPORTED AS FIRST-PARTY COMMUNITY LEARNING**

Value:

- direct audience preference;
- question discovery;
- content research;
- relationship signal.

The “poll” itself is not growth.

The useful output is:

- what audience said;
- which segment responded;
- what content/action should change.

---

## 50. Giveaways

### Disposition

**EXPERIMENT / CONTEXT-DEPENDENT**

2026 practitioner guidance increasingly warns against low-intent:

> like + follow + tag 3 friends

because participants may churn after incentive.

Prefer:

- meaningful UGC;
- genuine answer;
- aligned partner collaboration;
- audience-relevant prize.

Measure:

- qualified participation;
- retained audience;
- UGC;
- leads/sales if relevant.

---

## 51. Engagement pods / comment-for-comment groups

### Disposition

**HARMFUL_OR_REJECTED**

Reasons:

- inauthentic amplification;
- poor audience quality;
- misleading metrics;
- Meta enforcement direction against fake engagement;
- weak business outcome.

Do not recommend.

---

## 52. Buying followers/likes/comments

### Disposition

**HARMFUL_OR_REJECTED**

Directly conflicts with platform integrity direction.

Never part of Coach.

---

# PART VII — OWNER'S REAL COACHING SAMPLE

## 53. Why the sample matters

The owner's real coaching sample reportedly worked in practice.

R8 treats it as:

`PRACTITIONER_CASE / OWNER-OBSERVED_OUTCOME`

where actual outcomes are known,

not as universal platform causality.

Useful parts should be preserved and generalized.

---

## 54. Detailed daily interaction plan

### Preserve

The core value is that the plan answers:

- who;
- why;
- what;
- when;
- what outcome to watch.

That is exactly the product gap found in R7.

### Reject

A daily list should not exist merely to satisfy action count.

Quality threshold first.

---

## 55. Technique 1500

### What R8 retains

The important concept is **segmentation**:

- define pools/classes of potentially valuable accounts;
- prioritize by audience/business/geo/relationship relevance;
- work through them systematically;
- track outcomes by source/segment.

This is a strong operating idea.

### What R8 does not retain as truth

The literal number `1500`, fixed segment sizes or fixed daily quotas are not evidence-backed universal laws.

### Generalized form

```text
target universe
  -> relationship class
  -> relevance gate
  -> opportunity signal
  -> action hypothesis
  -> outcome by segment
  -> keep / reduce / stop that segment
```

This is much stronger than:

`collect 1500 people -> follow/message X per day`

---

## 56. Follow/unfollow component

If the historical sample included follow/unfollow:

- retain high-fit account discovery;
- retain selective strategic follows;
- remove follow-back farming;
- remove automatic unfollow of non-followers.

Disposition:

`STALE` as growth hack.

---

## 57. Specialized comments

This is one of the strongest transferable elements.

Keep:

- comments that demonstrate real niche context;
- expert/useful contribution;
- local relevance;
- relationship-building intent.

Do not turn it into:

- same sentence with variables;
- generic compliments;
- daily quota.

Disposition:

`USEFUL_HEURISTIC` for external targets.

---

## 58. Local collaboration and micro-creators

Strongly preserve.

R7/R8 evidence supports:

- local micro-creator discovery;
- complementary brand collaboration;
- creator fit;
- focused shortlist;
- clear brief/value exchange;
- performance measurement.

Disposition:

`SUPPORTED`

---

## 59. Mechanical "send to 10"

Do not preserve as a rule.

Preserve the underlying idea only when:

- the recipient genuinely benefits;
- there is an existing/warm context;
- the send is a natural conversation action.

Disposition:

fixed number = `STALE/WEAK`

contextual relevant share = `USEFUL_HEURISTIC`

---

## 60. Explore "Interested / Not Interested" on Scout

This is not a customer growth action.

It can be used internally to train/shape the **Scout's personalized recommendation feed** toward the research lane.

Use:

- research-sensor tuning.

Do not claim:

- it changes customer account distribution;
- it proves a trend;
- it is a Community action for the customer.

Disposition:

`INTERNAL_RESEARCH_CONTROL`

---

# PART VIII — DOMAIN-NEUTRAL COMMUNITY WORKFLOW

## 61. Step 1 — define business relationship graph

Inputs:

- Business Truth;
- offers;
- customer segments;
- geography;
- language;
- positioning;
- constraints;
- existing relationships;
- owner seeds.

Produce relationship classes.

---

## 62. Step 2 — ingest first-party seeds

From Zernio/official/Vitreum where supported:

- commenters;
- DMs;
- mentions/tags;
- prior collaborators;
- prior conversation history;
- customer outcomes.

These are high-authority seeds.

Do not hard-code v1/v2 endpoint shape in Coach semantics.

---

## 63. Step 3 — expand public candidates with Scout

Single owner-selected acquisition method:

`instagrapi Scout`

Use:

- account search;
- related/suggested;
- hashtags;
- locations;
- creator/media;
- public comments/context.

Normalize candidate identity and evidence.

---

## 64. Step 4 — classify relationship

Assign:

- DIRECT_PEER;
- COMPLEMENTARY_BUSINESS;
- LOCAL_HUB;
- CREATOR;
- EXPERT_AUTHORITY;
- PARTNER_SUPPLIER;
- CUSTOMER_COMMUNITY;
- EXISTING_CUSTOMER_OR_ADVOCATE;
- PROSPECT_OR_LEAD where allowed;
- IRRELEVANT;
- RISKY.

---

## 65. Step 5 — hard eligibility

Fail closed on:

- exclusion;
- risk;
- stale identity;
- no contextual opportunity;
- duplicate;
- saturation;
- policy/brand-safety issue.

---

## 66. Step 6 — durable relevance

Compute/estimate target grade independent of today's content.

---

## 67. Step 7 — detect fresh opportunity

Observe:

- fresh target content;
- recent customer interaction;
- local event;
- mention/tag;
- question;
- collaboration signal;
- relevant launch;
- content-topic overlap.

---

## 68. Step 8 — choose best proposed action

Potential semantic actions:

- `RESPOND_COMMENT`
- `RESPOND_DM`
- `RESPOND_STORY`
- `ACKNOWLEDGE_MENTION`
- `LIKE_TARGET_CONTENT`
- `COMMENT_TARGET_CONTENT`
- `FOLLOW_TARGET`
- `UNFOLLOW_HYGIENE`
- `WARM_DM`
- `COLLABORATION_OUTREACH`
- `CREATOR_OUTREACH`
- `LOCAL_PARTNER_OUTREACH`
- `UGC_PERMISSION_REQUEST`
- `CLOSE_FRIENDS_EXPERIMENT`
- `BROADCAST_PROMPT` future/optional
- `OBSERVE`
- `NO_ACTION`

Final action taxonomy remains R10/cross-domain contract input.

---

## 69. Step 9 — draft contextual content only when needed

For:

- COMMENT;
- DM;
- outreach;
- reply;

the central AI Runtime may produce a draft.

Inputs:

- target;
- source content;
- relationship context;
- tone;
- objective;
- customer brand/style;
- forbidden claims;
- evidence.

AI output is a proposal.

No execution credential/tool access.

---

## 70. Step 10 — attach measurement

Every proposed interaction needs:

- expected outcome class;
- observable success signal;
- review window;
- stop condition;
- attribution confidence.

No action without learning value unless it is ordinary customer-service response.

---

## 71. Step 11 — owner/product authorization

R8 stops before live action.

Future product execution boundary:

```text
Community Intelligence proposal
  -> policy / authorization
  -> authorized deterministic command
  -> execution plane
```

R8 does not decide the final automation mode.

---

## 72. Step 12 — outcome learning

Measure:

- reply;
- profile action;
- follow from relevant target;
- DM;
- qualified conversation;
- lead;
- collaboration;
- booking/order;
- negative signal;
- no response.

Update:

- target relationship;
- source segment;
- tactic performance;
- timing hypothesis;
- action saturation.

---

# PART IX — PROPOSED R8 OUTPUT SEMANTICS

## 73. CommunityOpportunity proposal

Research shape only.

```text
CommunityOpportunityProposal
  opportunity_id
  customer_id
  target_ref
  target_class
  target_relevance_grade
  opportunity_grade

  why_target
  why_now

  evidence_refs[]
  evidence_strength
  evidence_freshness

  relationship_state
  prior_interaction_summary
  prior_outcome_summary

  proposed_action
  action_disposition
  exact_draft?

  expected_outcome
  success_signals[]
  review_condition
  stop_conditions[]
  expires_at?

  customer_effort
  confidence

  authorization_state = PROPOSED_ONLY
```

---

## 74. Relationship state

Suggested semantic states:

- `DISCOVERED`
- `RELEVANT`
- `OBSERVED`
- `ENGAGED_LIGHT`
- `CONVERSATION_OPEN`
- `WARM_RELATIONSHIP`
- `COLLAB_PROPOSED`
- `COLLAB_ACTIVE`
- `CUSTOMER_OR_ADVOCATE`
- `DORMANT`
- `DO_NOT_CONTACT`

Do not infer strong relationship merely from a follow.

---

## 75. Saturation state

Examples:

- `CLEAR`
- `RECENT_LIGHT_TOUCH`
- `RECENT_COMMENT`
- `RECENT_DM`
- `WAITING_REPLY`
- `OVERCONTACT_RISK`
- `NEGATIVE_SIGNAL`

This is more meaningful than a universal 24-hour/7-day rule.

---

# PART X — OUTCOME HIERARCHY

## 76. Optimize downstream business/relationship value

Recommended hierarchy:

```text
booking / order / revenue
  > qualified lead
  > meaningful conversation
  > collaboration / durable relationship
  > useful profile/contact action
  > qualified reach/engagement
  > raw like/comment/follow count
```

The exact hierarchy may vary by customer objective.

---

## 77. Action count is diagnostic only

Examples:

- 20 comments;
- 40 likes;
- 15 follows;

do not constitute success.

A smaller number of meaningful interactions can be better.

---

# PART XI — TIMING AND COOLDOWN

## 78. No universal engagement timing

Do not claim:

- comment within exactly 5 minutes;
- follow exactly 20 people at 9pm;
- DM exactly 2 hours after a like.

Timing depends on:

- opportunity freshness;
- customer capacity;
- target context;
- relationship state;
- prior outcomes;
- saturation;
- business urgency.

---

## 79. Fresh content matters, but numeric windows are hypotheses

A new post can create an opportunity because:

- context is current;
- conversation is active.

But R8 does not freeze:

`within N minutes = better`

without customer-specific evidence.

---

## 80. Cooldown is relationship-aware

Do not use one global cooldown.

Inputs:

- prior action type;
- target response;
- existing conversation;
- negative/no-response;
- content freshness;
- relationship strength;
- customer capacity.

---

# PART XII — CROSS-INDUSTRY APPLICATION

## 81. Beauty / PMU / salon

Candidate classes:

- local makeup artists;
- nail artists;
- hair stylists;
- bridal studios;
- photographers;
- local fashion creators;
- beauty micro-creators;
- suppliers/educators;
- local lifestyle pages.

High-value actions:

- contextual comment on transformation/process;
- creator/local collaboration;
- customer UGC acknowledgement;
- warm DM after public context;
- consultation conversation response;
- Close Friends experiment for VIP clients if customer fit exists.

Avoid:

- random beauty accounts purely by follower count;
- follow/unfollow;
- generic “beautiful work” quotas.

---

## 82. Restaurant / café

Targets:

- local food creators;
- neighborhood pages;
- venues;
- tourism/event pages;
- complementary food businesses;
- local communities.

Actions:

- contextual local interaction;
- event/cross-promotion;
- creator visit collaboration;
- UGC acknowledgement;
- comment/DM around real local context.

Outcome:

- reservation;
- foot traffic proxy;
- profile/location action;
- UGC;
- local relationship.

---

## 83. Fitness

Targets:

- trainers;
- gyms;
- physio/wellness partners where appropriate;
- fitness creators;
- sports communities;
- healthy food partners.

Actions:

- educational/expert comments;
- collaboration;
- myth/problem content partnership;
- warm outreach.

Sensitive-health inference must be avoided.

---

## 84. Healthcare / dental

Targets:

- local complementary professionals;
- local community;
- trusted education creators;
- existing customer/community interactions.

Constraints:

- privacy;
- sensitive health data;
- professional claims;
- brand safety.

Avoid:

- inferring medical need from public behavior;
- unsolicited health-condition DM;
- exploitative targeting.

Community Intelligence should be more conservative.

---

## 85. Finance

Targets:

- relevant educators;
- business communities;
- founders;
- professional partners;
- events.

Constraints:

- financial claims;
- compliance;
- sensitive financial inferences.

Prefer:

- educational relationship;
- professional collaboration;
- contextual public discussion.

Avoid:

- personalized financial solicitation inferred from vulnerability.

---

## 86. B2B SaaS / professional services

Targets:

- experts;
- prospective partners;
- integrators;
- consultants;
- customers/advocates;
- industry event accounts;
- niche creators.

High-value actions:

- expert contextual comment;
- warm DM after public interaction;
- creator/expert collaboration;
- partner outreach;
- customer advocacy.

Outcome:

- qualified conversation;
- intro;
- demo/lead;
- partnership.

---

## 87. E-commerce

Targets:

- micro-creators;
- existing advocates;
- complementary brands;
- UGC creators;
- niche communities.

Actions:

- product seeding;
- creator partnership;
- UGC permission;
- collab content;
- repeat high-performing creator relationship.

Outcome:

- content asset;
- qualified traffic;
- sales;
- CAC improvement where measurable.

---

## 88. Franchise / multi-location

Targets:

- local creators;
- local businesses;
- city pages;
- community events;
- regional customers.

Need:

- central brand rules;
- local relevance;
- per-location relationship state.

Avoid:

- same generic comment/outreach across every location.

---

# PART XIII — TECHNIQUE CLASSIFICATION MATRIX

## 89. Summary matrix

| Tactic | R8 disposition | Default product behavior |
|---|---|---|
| Reply to own comments | SUPPORTED | prioritize meaningful unanswered comments |
| Reply to inbound DMs | SUPPORTED | prioritize by intent/relationship |
| Story reply in real context | SUPPORTED | candidate action |
| Mention/tag acknowledgement | SUPPORTED | high-value fresh opportunity |
| External contextual comment | USEFUL_HEURISTIC | propose only with specific value |
| Like relevant target content | USEFUL_HEURISTIC | lightweight signal, never quota |
| Strategic follow | SUPPORTED for relationship/monitoring | only if valuable without follow-back |
| Follow/unfollow churn | STALE / REJECT | never default |
| Unfollow for graph hygiene | SUPPORTED narrow use | only explicit reason |
| Warm contextual DM | SUPPORTED/USEFUL | high-fit target |
| Cold high-fit outreach | EXPERIMENT | small shortlist, clear value |
| Bulk cold DM | REJECT DEFAULT | no mass growth workflow |
| Creator collaboration | SUPPORTED | fit + clear value + measurement |
| Local micro-creator collab | SUPPORTED | geography/audience/fit |
| Complementary business collab | SUPPORTED/EXPERIMENT | high audience overlap |
| Close Friends VIP use | EXPERIMENT | warm/high-affinity audience |
| Auto-add all to Close Friends | WEAK / REJECT DEFAULT | no |
| Broadcast channel prompts | SUPPORTED PLATFORM PRIMITIVE | optional future community action |
| Story poll/question | SUPPORTED learning tactic | use as first-party insight |
| UGC acknowledgement/permission | SUPPORTED | relationship/content workflow |
| Mechanical “send to 10” | STALE/WEAK | no fixed quota |
| Natural relevant share | USEFUL_HEURISTIC | only contextual |
| Giveaway | EXPERIMENT | aligned, meaningful participation |
| Engagement pod | HARMFUL/REJECT | never |
| Buy followers/likes | HARMFUL/REJECT | never |
| Technique-1500 segmentation | SUPPORTED OPERATING IDEA | keep segmentation/outcome logic |
| Technique-1500 fixed number/quota | HEURISTIC/REJECT AS TRUTH | do not freeze |

---

# PART XIV — DAILY COMMUNITY PLAN

## 90. Daily output budget is quality-based, not count-based

Coach may produce:

- 0 actions;
- 2 actions;
- 7 actions;

depending on actual opportunity.

Never pad to a quota.

---

## 91. Suggested daily prioritization

1. customer-service/inbound high-intent conversations;
2. mentions/tags and warm relationship opportunities;
3. high-value fresh collaboration/local/creator opportunities;
4. high-value external contextual comments;
5. lightweight relationship maintenance;
6. observe/no action.

---

## 92. Example — local service

```text
Objective:
qualified consultations

Opportunity 1
target:
local bridal makeup artist

class:
COMPLEMENTARY_BUSINESS

target relevance:
T3

why:
same city
high audience overlap
non-competing
active current bridal content

fresh opportunity:
recent Reel on bridal preparation

proposed action:
COMMENT_TARGET_CONTENT

draft:
specific expert observation about timing hair/PMU prep around bridal makeup

expected outcome:
relationship opening

success:
reply or DM
later collaboration discussion

review:
48–72h / next relevant signal

confidence:
HIGH

evidence:
Business Truth + public Reel + local graph
```

---

## 93. Example — B2B

```text
Objective:
partner conversations

target:
implementation consultant

class:
PARTNER_SUPPLIER

why:
serves same ICP
non-competing
recently discussing integration problem matching customer offer

action:
WARM_DM

message:
short context + specific observation + concrete mutual-value idea

success:
qualified reply / call / referral

stop:
no reply after policy-defined follow-up; do not spam
```

---

# PART XV — LEARNING LOOP

## 94. What to store after each proposed/executed action

When execution eventually exists:

- proposal ID;
- target;
- relationship class;
- opportunity type;
- evidence refs;
- action;
- draft/version;
- authorization state;
- execution time;
- result;
- response;
- downstream outcome;
- attribution confidence.

---

## 95. Learn by segment, not just globally

Examples:

- local creators;
- complementary businesses;
- direct peers;
- existing advocates;
- expert authorities.

Question:

> Which target classes produce meaningful outcomes for this customer?

This preserves the useful core of Technique 1500.

---

## 96. Learn by action

Compare:

- comment;
- DM;
- collaboration;
- lightweight follow;
- Story reply.

Do not assume one action is universally superior.

---

## 97. Learn by relationship stage

An action that works on:

- existing advocate;

may be inappropriate for:

- newly discovered cold target.

---

# PART XVI — AI ROLE

## 98. AI may

- classify target;
- synthesize evidence;
- estimate target relevance;
- estimate opportunity value;
- explain rationale;
- select a proposed action;
- draft comment/DM;
- identify uncertainty;
- suggest measurement.

---

## 99. AI may not

- authorize external writes;
- hold customer execution credentials;
- bypass cooldown/policy;
- fabricate a relationship;
- infer unsupported sensitive traits;
- execute mass outreach;
- choose activity merely to fill quota.

---

## 100. Exact draft generation

For comments/DM:

`COMMENT_DRAFT / MESSAGE_DRAFT`

through central AI Runtime.

Inputs:

- exact source context;
- target relationship;
- customer objective;
- style;
- constraints;
- allowed claims.

Output:

- draft;
- rationale;
- uncertainty;
- evidence references.

The deterministic execution layer sends exactly the authorized content; it does not improvise.

---

# PART XVII — EXECUTION BOUNDARY

## 101. R8 does not perform live actions

Task authority explicitly says:

> no live actions.

R8 defines:

- semantic target;
- opportunity;
- proposed action;
- draft;
- measurement.

---

## 102. Future live automation is a separate product concern

Conceptual boundary:

```text
Community Intelligence
  -> Proposed action
  -> policy/authorization
  -> deterministic executor
  -> Instagram
  -> outcome event
  -> Measure / Coach learning
```

The exact automation mode remains for later cross-domain/final work.

Possible product modes may eventually include:

- recommendation-only;
- owner-approve-each;
- owner-approved action classes;
- bounded automation.

R8 does **not** choose among them.

---

## 103. Zernio v2 impact later

After the separate Zernio REST v2 work reaches `dev`, later implementation/R10 must map:

- which proposed actions have official execution routes;
- which first-party outcome/events are available;
- which analytics can be measured directly;
- rate limits/capability constraints.

R8 intentionally does not freeze these details now.

---

# PART XVIII — QUALITY AND SAFETY

## 104. No sensitive targeting inference

Community Intelligence must not infer or exploit sensitive traits from public behavior.

Examples:

- health diagnosis;
- financial hardship;
- religion;
- sexual orientation;
- political belief.

Target relevance must be based on legitimate business/community context.

---

## 105. Brand safety

Reject:

- risky/off-brand accounts;
- deceptive identities;
- hostile/abusive contexts;
- obvious fake engagement networks.

---

## 106. Do not optimize for platform gaming

Do not build recommendations whose primary purpose is:

- simulate popularity;
- manipulate metrics;
- trigger follow-backs;
- coordinate fake engagement.

---

# PART XIX — R8 ANSWERS TO MAJOR TACTICS

## 107. Target-account discovery

**Yes, core Community Intelligence responsibility.**

Use:

- first-party relationship seeds;
- owner seeds;
- public Scout discovery;
- graph expansion;
- relationship classification.

---

## 108. Relationship building

**Yes, core responsibility.**

Model:

- durable target relevance;
- relationship state;
- fresh opportunity;
- action;
- outcome.

---

## 109. Comments

Two different jobs:

- own-comment replies = **SUPPORTED**;
- external contextual comments = **USEFUL_HEURISTIC**.

Generic comment quota = rejected.

---

## 110. Likes

**Lightweight relationship signal only.**

No growth claim.

---

## 111. Follows

**Valid only for durable relationship/monitoring value.**

Not follow-back farming.

---

## 112. Unfollows

**Hygiene only.**

Not growth churn.

---

## 113. DMs

- inbound = supported;
- warm/contextual = supported/useful;
- high-fit cold collaboration = experiment;
- mass unsolicited = reject default.

---

## 114. Collaborations

**Strongly supported.**

Creators and complementary businesses are first-class target classes.

---

## 115. Close Friends

**Experiment.**

Platform-valid, growth claim weak.

---

## 116. Local/complementary businesses

**First-class Community target class.**

Especially valuable for local/service customers.

---

## 117. Creators

**First-class target class.**

Rank by fit/quality/geo/relationship potential, not followers alone.

---

## 118. Technique 1500

**Keep segmentation and systematic source/outcome tracking.**

Do not keep literal fixed counts as universal product truth.

---

# PART XX — HANDOFF TO R9

## 119. Community signal can become content evidence

Community Intelligence feeds R9.

Examples:

- repeated customer questions -> content topic;
- objections in comments -> myth-busting Reel;
- creator/community language -> hook vocabulary;
- local event conversations -> timely content;
- collaboration opportunity -> co-created content;
- Story poll results -> content experiment.

---

## 120. Content performance can create Community opportunities

R9 feeds R8.

Examples:

- Reel attracts a relevant creator -> warm opportunity;
- post gets high-quality comment -> relationship target;
- content is repeatedly shared by local accounts -> collaboration candidate.

The two capabilities are separate product jobs but form a learning loop.

---

# PART XXI — SOURCE REGISTER

## 121. Meta / Instagram

Instagram Best Practices:

https://about.fb.com/news/2024/10/best-practices-education-hub-creators-instagram/

Creator collaboration / Creator Marketplace:

https://www.facebook.com/business/instagram/collaborate-with-creators

https://about.fb.com/news/2024/02/creator-marketplace-for-brands-and-creators-to-collaborate-on-instagram/

Creator Marketing Hub 2026:

https://www.facebook.com/business/news/iab-global-creator-week-making-it-easier-for-businesses-to-partner-with-creators

Inauthentic/fake engagement:

https://about.fb.com/news/2019/04/preventing-inauthentic-behavior-on-instagram/

https://about.fb.com/news/2020/10/taking-action-against-fake-engagement-and-ad-scams/

https://about.fb.com/news/2019/10/inauthentic-behavior-policy-update/

DM safety and request controls:

https://about.fb.com/news/2021/08/protecting-our-community-from-abuse-on-instagram/

https://about.fb.com/news/2024/06/protecting-athletes-and-fans-on-our-apps-during-major-sporting-events-this-summer/

https://about.fb.com/news/2021/12/metas-approach-to-safer-private-messaging/

Close Friends / Instants:

https://about.fb.com/news/2026/05/instants-share-in-the-moment/

Broadcast Channels:

https://about.fb.com/news/2024/12/get-closer-to-your-community-with-replies-prompts-and-insights/

https://about.fb.com/news/2023/02/instagram-broadcast-channels-creators-deepen-connections-with-followers/

---

## 122. Empirical / practitioner

Buffer Instagram comment reply analysis:

https://buffer.com/resources/instagram-comments-engagement/

Buffer State of Social Media Engagement 2026:

https://buffer.com/resources/state-of-social-media-engagement-2026/

Later Instagram community guide:

https://later.com/blog/instagram-community/

Later creator recruitment/outreach:

https://help-influence.later.com/en/articles/14816129

Sprout Instagram engagement:

https://sproutsocial.com/insights/instagram-engagement-rate/

Sprout Instagram strategy:

https://sproutsocial.com/insights/instagram-marketing-strategy/

Sprout small-business local creator guidance:

https://sproutsocial.com/insights/social-media-marketing-ideas-for-small-businesses/

Modash personalized outreach experiment:

https://newsletter.modash.io/p/personalized-influencer-outreach

Modash micro-influencer examples:

https://www.modash.io/blog/micro-influencer-marketing

Collabstr 2026 report:

https://collabstr.com/2026-influencer-marketing-report

---

## 123. Community evidence

Community discussions reviewed include current 2025–2026 Reddit threads on:

- follow/unfollow;
- manual/niche-targeted follows;
- creator outreach;
- Instagram DM outbound;
- collaboration outreach;
- brand-side UGC pitch overload;
- Close Friends growth claims.

Treatment:

- no community post is causal proof;
- repeated negative/positive patterns are used as market signal;
- disclosed tool builders/vendors are treated as interested sources;
- platform and customer evidence have higher authority.

---

## 124. Repository evidence

- `VITREUM_GROWTH_COACH_GATE_A_RESEARCH_2026-12-09.md`
- `VITREUM_GROWTH_COACH_SELF_MANAGED_SCOUT_RESEARCH_2026-12-09.md`
- `VITREUM_GROWTH_COACH_PROVIDER_INDEPENDENCE_RESEARCH_2026-12-09.md`
- `VITREUM_GROWTH_COACH_COMPETITOR_PRODUCT_STUDY_2026-12-09.md`
- `VITREUM_PHASE1F_COMMUNITY_COACH_SPEC_2026-11-20.md`
- `VITREUM_COMMUNITY_RANKING_EVAL_V1.json`
- `src/goose_video_studio/vitreum_community/*`

---

# PART XXII — FINAL R8 PRODUCT SEMANTICS

## 125. Community Intelligence is not an interaction bot

It is a decision system:

```text
who matters
  -> why
  -> why now
  -> what action is appropriate
  -> what exact context/draft
  -> what outcome should happen
  -> what we learned
```

---

## 126. Strong default tactics

When evidence/context fits:

- meaningful reply to own comments;
- inbound DM response;
- mention/tag acknowledgement;
- warm contextual relationship action;
- creator collaboration;
- local micro-creator collaboration;
- complementary-business collaboration;
- UGC relationship handling;
- strategic follow for durable relationship.

---

## 127. Conditional tactics

Use as heuristic/experiment:

- external comments;
- likes;
- cold high-fit DM;
- Close Friends;
- giveaways;
- direct-peer interaction.

---

## 128. Rejected default tactics

- follow/unfollow farming;
- mass follows;
- mass likes;
- engagement pods;
- fake engagement;
- bulk unsolicited DM;
- generic comment spam;
- fixed send-to-N rules;
- fixed daily interaction quotas.

---

## 129. Daily plan quality rule

If the only available actions are low-value quota filler:

`NO_ACTION`

is the correct Coach output.

---

## 130. Final one-sentence conclusion

> **Community Intelligence باید از «امروز چند تا لایک/فالو/کامنت بزنیم؟» عبور کند و تبدیل شود به «امروز کدام رابطه واقعاً ارزش اقدام دارد، چرا همین الان، بهترین اقدام چیست، از چه evidenceای آمده و از نتیجه چه یاد می‌گیریم؟»؛ Technique 1500 را به‌عنوان منطق segmentation نگه می‌داریم، نه به‌عنوان quota، و تعامل‌های اسپمی/فالوآنفالو/DM انبوه را از product truth حذف می‌کنیم.**
