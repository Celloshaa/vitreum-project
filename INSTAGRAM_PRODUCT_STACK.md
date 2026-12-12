> **FINAL PROVIDER DECISION (2026-10-02): Zernio is the selected production Instagram/social transport/control-plane for Vitreum.**
> Canonical authority: `ZERNIO_TECH_PRODUCT_BUSINESS_REPORT.md` and `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`.
> HookMyApp remains preserved historical comparison/evidence and is not an active provider candidate. Do not delete or rewrite its documentation.
> Everything below this notice is historical architecture/discovery material unless the current Zernio authorities explicitly adopt it.

> Current neutral integration review: `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`
> Independent verification handoff: `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md`

# Instagram Product Stack — Historical Architecture Candidate

Status: historical/current-input document; not the final product or integration authority  
Research snapshot: 2026-09-29 with later evidence through 2026-10-01  
Scope: Instagram connection boundary across Admin, Coach, Content Studio and Publishing.

This file preserves important reasoning and capability evidence, but older runtime/authority statements below are historical. Later tests created and exercised multiple customer channels and then QA state was cleaned. Do not use the old 'no customer/channel has been created yet' statement as current state.

Current product terminology also changed: Admin is a product capability and is not defined as 'AI Admin'. Model/AI/provider choice is separate from the HookMyApp transport decision.

Use `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md` to independently re-check whether HookMyApp, direct Meta, or another supported boundary best fits the final product. This file should not pre-decide that result.


## 2026-09-30 validation reconciliation

Current detailed evidence and remaining work live in:
- `HOOKMYAPP_VALIDATION_SUBPLAN.md`
- `HOOKMYAPP_PURCHASE_DECISION.md`

Do not repeat already-proven writes merely because an older section below says they are pending. Recovered live evidence now includes:

- two distinct enabled Instagram customer channels in two HookMyApp customer workspaces;
- independent profile/media/insight reads on both tenants;
- controlled inbound DM and comment deliveries with verified HookMyApp HMAC;
- outbound DM reply, public comment reply, private comment reply;
- hide + unhide moderation;
- fresh-thread mark-seen success;
- image, Reel, and Business-account Story publishing;
- Story/Reel/media/account insights;
- exact Action deltas for the representative operations;
- reconnect-in-place with zero Action cost;
- current A/B health connected + forwarding.

Open vendor/edge gaps are now limited mainly to:
- `sup_281` white-label/custom-domain/Scale-commercial answers;
- `sup_282` comment-delete `META_REJECTED`;
- `sup_283` explanation of one transient session disconnect;
- carousel only if V1 explicitly requires it;
- persistent production Vitreum endpoint/idempotency implementation after purchase decision.

Coach separation is explicit: HookMyApp supplies **customer own-account** profile/media/insights for personalization and posting outcomes. The disposable Scout account remains a separate private-API path for **public trend discovery** and is not one of the HookMyApp customer accounts.

## Current interpretation note

This section and the older Gate A-H material are preserved as historical reasoning. They are not execution authority for the new independent review.

For current product-fit/OAuth/white-label verification, use:
- `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`
- `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md`

Do not infer a preferred provider or connection path from this older plan.

## 1. Decision

Historical decision at the time of this snapshot (superseded by the final Zernio authority):

```
Customer Instagram Professional account
  -> HookMyApp SaaS Mode onboarding link
  -> Meta official Instagram OAuth flow
  -> HookMyApp customer workspace + Instagram channel
  -> signed webhook events to our VPS
  -> our tenant router / queue
  -> our Admin knowledge / decision layer
  -> our policy / approval logic
  -> HookMyApp API action
  -> Instagram
```

HookMyApp is transport/integration infrastructure only.

We do NOT need or want its AI for production decision-making. Knowledge, RAG, policy, agent behavior, routing and response generation remain ours.

Mode A / instagrapi is not the primary customer-account runtime because one test account entered selfie verification/suspension pressure. Its evidence remains useful as a capability reference and possible non-customer/scout tool.

The previous "customer owns a Meta Developer App" Mode B is not acceptable product UX and is no longer the active direction.

## 2. Why HookMyApp fits the Admin

HookMyApp documents a real SaaS multi-customer model:

- create a customer/workspace;
- create an Instagram onboarding link tied to that customer;
- customer opens it and proceeds through Meta's official connect flow;
- the Instagram channel appears under that customer;
- organization-level webhook routing can forward every new customer channel to one backend endpoint;
- each channel has a stable HookMyApp channel id and credential/token boundary.

Documentation:
- https://docs.hookmyapp.com/saas-mode/overview
- https://docs.hookmyapp.com/saas-mode/onboarding-links
- https://docs.hookmyapp.com/instagram/connect

The pricing page currently states that every plan includes unlimited channels and the whole team.

Pricing snapshot:
- Build: 200 actions/month, $1/month
- Scale: 15,000 actions/month, $24/month
- Business: 100,000 actions/month, $97/month
- custom beyond that

Documentation:
- https://docs.hookmyapp.com/whatsapp/faq/pricing

The 15,000 action allowance should be treated as an organization-level monthly allowance across our channels unless the live billing test or HookMyApp support proves otherwise. The docs do not document a separate 15,000 actions per customer.

## 3. What an Action means for us

HookMyApp currently counts:
- sending messages;
- replying to comments;
- hiding/unhiding comments;
- publishing posts/reels/stories.

It currently does not count:
- inbound events/messages/comments;
- reading data;
- reading insights;
- deleting comments;
- failed sends;
- drafts/uploads before final publish.

Therefore our event ingestion is effectively unmetered by HookMyApp action count; responses and publishes consume quota.

For ten customers on Scale, equal usage would be about 1,500 outbound actions/customer/month, about 50/day/customer. Actual usage is pooled and can be uneven.

## 4. Admin capability matrix

### Proven by current HookMyApp documentation

Inbound/event layer:
- real-time Instagram DM webhooks;
- comment webhooks;
- message attachments;
- post shares;
- story mentions;
- story replies;
- message replies;
- reactions;
- seen events;
- postbacks/referrals;
- own-send echo events;
- HMAC-signed delivery;
- organization/channel webhook routing and additional event subscriptions.

DM operations:
- send/reply plain text;
- image/audio/video/file attachments;
- reaction;
- quick replies/cards;
- share own post;
- typing indicator;
- mark seen;
- conversation history;
- participant/profile lookup.

Important official-API limit:
- normal DM reply is allowed within 24 hours of the user's last message unless a Meta message tag applies.
- this is suitable for customer-support/Admin behavior, but it is not arbitrary cold-DM automation.

Comments:
- list comments and replies on our customer's media;
- public threaded reply;
- private reply to commenter;
- hide/unhide;
- delete;
- enable/disable comments on media;
- comment events arrive through webhooks.

Important limits:
- one private reply per comment;
- private reply generally within 7 days for post/reel comments;
- Meta quotas/policy still apply.

Mentions:
- receive mentions through comment events;
- read tagged media;
- reply publicly to caption/comment mentions.

Publishing:
- image feed post;
- Reel;
- Story;
- carousel;
- tags;
- collaborators;
- location;
- Reel cover/thumb offset;
- audio name;
- trial Reel support.

Publishing limitations:
- media must be available from a public HTTPS URL;
- Story video max 60 seconds in current docs;
- official publishing API does not provide Story stickers/links;
- no Meta publish-complete webhook: container processing must be polled until finished;
- Meta publishing quota applies.

Own-account data:
- list/read own media;
- profile read;
- engagement counts;
- account insights;
- media/Reel/Story insights;
- tags.

Sources:
- https://docs.hookmyapp.com/instagram/receive-webhooks
- https://docs.hookmyapp.com/instagram/inbox
- https://docs.hookmyapp.com/instagram/comments
- https://docs.hookmyapp.com/instagram/mentions
- https://docs.hookmyapp.com/instagram/publish-content
- https://docs.hookmyapp.com/instagram/your-content
- https://docs.hookmyapp.com/instagram/insights
- https://docs.hookmyapp.com/instagram/send-messages/text

### Not documented as supported / do not assume

Do not present these as product capabilities until separately proven:
- arbitrary cold outbound DM;
- follow/unfollow;
- like/unlike arbitrary posts;
- Story likes;
- like a comment;
- arbitrary top-level comments on any media;
- full native Instagram music/effects/sticker editor;
- editing the customer's Instagram profile;
- arbitrary Explore/feed/search crawling of public Instagram;
- full mobile-app equivalence.

For the intended V1 Admin, the critical requirement is event -> context -> reply/moderate/publish, not social-growth bot behavior. HookMyApp covers the critical path on paper.

## 5. Customer onboarding and branding

Expected journey:

```
Our UI: Connect Instagram
  -> HookMyApp onboarding link
  -> Meta official Instagram authorization
  -> successRedirectUrl back to our product
  -> Connected
```

The onboarding-link API supports:
- customer-targeted links;
- open links that create a customer on connect;
- successRedirectUrl;
- failureRedirectUrl;
- connectedNotificationUrl.

Live branding evidence now established:
- customer onboarding starts from a HookMyApp-hosted onboarding URL and hands off to official Instagram OAuth;
- with an already logged-in Instagram session, credentials are not collected by HookMyApp;
- Instagram consent displayed provider/app identity `HookMyApp v4-IG`;
- the consent screen exposed profile/media, comments, messages, publishing and insights permissions;
- without `successRedirectUrl`, successful completion showed HookMyApp's generic `Connected successfully` page;
- official docs/OpenAPI prove that `successRedirectUrl` and `failureRedirectUrl` can replace that generic completion page with a return to Vitreum;
- current public onboarding schema exposes no custom-domain/logo/theme/white-label field.

Therefore Vitreum can own the launch, loading, success, failure and reconnect UX around a popup/redirect flow, but full white-labeling is not yet proven because `app.hookmyapp.com` and the Meta-visible `HookMyApp v4-IG` identity may remain. Exact maximum customization is a P0 vendor-support question in `HOOKMYAPP_PURCHASE_DECISION_PLAN.md`.

## 6. Security / account-risk position

For customer accounts this is structurally safer than Mode A because:
- customer uses Instagram OAuth rather than giving us Instagram password;
- the transport is through the documented Meta/Instagram API surface;
- we do not emulate a mobile device;
- we do not generate private-API device fingerprints;
- we do not maintain Instagram private session cookies on our VPS;
- we do not need per-customer Android/browser runtimes;
- we do not need repeated login or challenge handling.

This does not make Meta restrictions impossible. Policy/rate limits still exist, but the specific private-client/session/device-drift risks observed in Mode A are removed from our architecture.

HookMyApp's own service availability and platform dependency become operational risks. Their public Terms do not promise uninterrupted uptime, so our product must queue/retry safe operations and expose connector health instead of pretending the dependency cannot fail.

## 7. Final separation: Admin vs Coach vs Video Studio

### Admin AI — customer account

Use HookMyApp.

Responsibilities:
- receive DM/comment/mention events;
- fetch conversation history/profile where available;
- retrieve tenant knowledge;
- generate reply with our model/RAG;
- enforce product policy/approval;
- send DM/comment reply/private reply;
- moderate comments;
- optionally publish/schedule content;
- store audit trail.

No private API for customer Admin accounts in the primary architecture.

### Trend Coach — public trend discovery

Do NOT use the customer's account for crawling.

Continue to use a dedicated secondary Scout account per monitored language through pinned instagrapi/private API for:
- Explore/Reels discovery;
- search when needed;
- public creator/media metrics needed by the viral-outlier method;
- download/evidence acquisition.

The Scout account is expendable/risk-tolerant by design. If Instagram challenges or suspends it, customer accounts are unaffected.

Reason HookMyApp cannot replace this role:
- its documented official Instagram surface is own-account messaging, own media, comments, mentions, publishing and insights;
- it does not document arbitrary Explore/search crawling needed by Trend Coach.

### Trend Coach — customer personalization / own-account analytics

Prefer HookMyApp for the customer's own-account evidence:
- account insights;
- media/Reel/Story insights;
- follower/account counters;
- own published media;
- publish-result tracking where needed.

This removes the customer's own account from the Coach private-API path.

MABWiser remains the posting-time decision layer over own-account evidence.

### Video Studio — publish boundary

Content generation/editing stack remains unchanged.

When the product publishes to a customer's Instagram account, prefer HookMyApp as the official publishing transport:
- image;
- Reel;
- Story;
- carousel.

Do not route customer publishing through the Scout account or customer private API.

## 8. Resulting product stack

```
Customer account (safe path)
  Instagram OAuth
      |
      v
  HookMyApp SaaS channel
      |
      +--> signed inbound events ----------+
      |                                    |
      +--> own-account data/insights       v
      |                              Tenant Event Queue
      +--> publish/send/moderate            |
                                           v
                                   Admin AI / RAG / Policy
                                           |
                                           +--> HookMyApp action

Trend discovery (separate risk domain)
  Dedicated Scout account per language
      |
      v
  pinned instagrapi read-only acquisition
      |
      v
  viral-outlier method -> evidence -> Qwen batch
      |
      v
  TrendRadar lifecycle
      |
      +--> Video Studio planning
      +--> Coach recommendation

Customer performance personalization
  HookMyApp own-account insights
      |
      v
  MABWiser + Coach logic
```

## 9. HookMyApp live acceptance test — next execution

Do not purchase first. Use the documented 7-day Business trial (100,000 actions, no card) to prove the integration.

### Gate A — organization and SaaS tenancy
1. Create/log in to one HookMyApp organization.
2. Create Customer A and Customer B.
3. Create customer-targeted Instagram onboarding links.
4. Confirm both Instagram channels can coexist under separate customer workspaces.
5. Confirm one organization webhook can identify and route both tenants correctly.

### Gate B — onboarding UX/branding
1. Open onboarding as a customer, not as operator/admin.
2. Record every screen/action required.
3. Record whether HookMyApp branding is visible before Meta.
4. Record exactly which provider/app name and logo Meta/Instagram displays.
5. Verify successRedirectUrl returns to our product.
6. Target: no Meta Developer registration, no Facebook Page setup, no app id/secret handling by the customer.

### Gate C — inbound Admin
Use one connected business account as target and the second account as an external actor where practical.

Prove:
- DM webhook arrives;
- comment webhook arrives;
- story reply/mention if practical;
- event signature verification;
- tenant/channel identity is unambiguous;
- immediate 2xx acknowledgment and async processing.

### Gate D — outbound Admin
Prove:
- DM reply;
- public comment reply;
- private comment reply;
- hide/unhide/delete comment;
- reaction/read/typing where useful.

Do not run unnecessary write bursts. One representative proof per capability is enough.

### Gate E — publishing
Prove once:
- image post;
- Reel;
- Story;
- carousel only if needed for product V1.

Confirm exact action-meter increments.

### Gate F — data
Prove:
- conversation history;
- sender profile after DM consent;
- own media;
- account insights;
- media/Reel insights.

### Gate G — billing semantics
Observe the HookMyApp dashboard counter around each operation and record:
- inbound event -> expected 0;
- read/history/insight -> expected 0;
- one DM send -> expected +1;
- one public comment reply -> expected +1;
- one publish -> expected +1;
- hide/unhide behavior;
- pooling across Customer A/B.

This settles the only pricing ambiguity relevant to our ten-customer model.

### Gate H — restart/reliability
Restart our backend, not the Instagram connection.

Confirm:
- HookMyApp channel remains connected;
- webhook delivery resumes;
- no Instagram password/login/session restoration is needed on our side.

## 10. Purchase decision

Buy Scale only after Gates A-H pass for the critical Admin path.

Scale is economically viable for the initial ten-customer target if real outbound volume fits within 15,000 actions/month. Inbound traffic and reads are not the limiting factor.

Business should be an upgrade driven by measured action volume, not purchased preemptively.

## 11. Current unknowns to resolve in live test/support

1. Exact customer-facing branding during HookMyApp onboarding and Meta consent.
2. Whether white-label/custom branding exists outside public docs.
3. Confirm billing/action pool is organization-wide across SaaS customer workspaces.
4. Confirm current production webhook reliability for two simultaneous Instagram customer channels.
5. Confirm reconnect UX if customer revokes Meta permission.
6. Confirm any HookMyApp-specific SaaS/customer limit not documented by "unlimited channels".
7. Confirm whether support can provide SLA/uptime commitments beyond public Terms for a future paid production deployment.

## 12. Alternatives retained only as fallback/reference

- Mode A / instagrapi customer sessions: historical capability/risk evidence only at this point. Do not preserve it by default; if HookMyApp passes, customer Mode A can be dropped entirely. Reconsider only if a concrete critical capability remains unmet and the user explicitly accepts the tradeoff.
- Customer-owned Meta Developer App: rejected for customer UX.
- Persistent Instagram Web/browser automation: research option only if a concrete critical capability remains unmet after HookMyApp acceptance.
- Android/container/device automation: not part of the initial product stack.
- Ayrshare: mature official-style aggregator but economically much more expensive for our current scale.
- Unipile: useful product but reverse-engineered Instagram integration does not remove the trust class we are trying to avoid.
