# Zernio Verify Pricing + Instagram Branding/BYO Closure

Status: VERIFY PRICING CONCLUSION REMAINS CURRENT; INSTAGRAM BRANDING/BYO SECTION IS HISTORICAL 2026-10-02 AND SUPERSEDED BY 2026-11-24 CURRENT PROVIDER EVIDENCE.
Purpose: preserve the October commercial/branding closure evidence while clearly separating later provider capability changes.

## 1. Zernio Verify price: definitive public-source disposition

### What the current contract proves

Current canonical OpenAPI for `POST /v1/verify/verifications` documents:

- managed OTP is usage-based;
- channel is `sms` or `whatsapp`;
- WhatsApp requires a connected WhatsApp sender;
- WhatsApp uses a Meta AUTHENTICATION template;
- every accepted initial delivery/resend increments `sendCount`;
- **each accepted delivery bills one Zernio verification fee**;
- SMS additionally uses the standard SMS message rate;
- WhatsApp Meta authentication-template delivery is billed by Meta to the WABA;
- a team without usage-based billing is rejected;
- the shared WhatsApp sandbox is a message-flow sandbox and is not documented as a free Verify sender.

### What public pricing does NOT publish

An exhaustive current scan of:

- `https://docs.zernio.com/pricing`;
- `https://zernio.com/pricing`;
- current `docs.zernio.com/verify/*` pages indexed/searchable publicly;
- current OpenAPI schemas/operations;
- current changelog;
- local complete docs snapshot;
- billing/usage API schema;

found no numeric Zernio **per-verification fee**.

The public pricing page publishes numeric rates for connected accounts, X pass-through, outbound messages, managed ads, phone numbers, calls and SMS. It does not list a numeric Verify rate.

### Billing API evidence

The authenticated read-only account billing API reports:

- usage billing system active;
- Verify as its own product family in the usage schema;
- current 12-month account usage has `verify = 0`;
- therefore there is no historical Verify line item from which an actual unit charge can be computed.

The billing engine can report Verify spend after usage, but no public rate-card endpoint for Verify was found.

### Final disposition

**The exact Zernio Verify unit fee is not publicly specified in the current official public contract.**

This is no longer an implementation ambiguity:

- do not guess a number;
- do not infer it from outbound-message or SMS rates;
- do not send a billable verification just to reverse-engineer price;
- production may enable Verify only after one of:
  1. Zernio publishes the numeric rate;
  2. Vitreum owner explicitly authorizes a small billed acceptance send and accepts that this observes a charge rather than proving a stable public rate;
  3. Vitreum obtains written commercial confirmation from Zernio.

Until then, username/password remains the provider-independent production baseline and Verify is an optional future authenticator/recovery adapter.

## 2. Instagram branding/BYO — current disposition as of 2026-11-24

The October 2 conclusion below is retained as historical evidence of the then-current default provider-managed path, but it is no longer the current capability ceiling.

Current official Zernio contract plus live read-only workspace verification now prove that Instagram is supported by Zernio's custom OAuth-app facility. The connect API accepts `oauthAppId`; the pinned Python SDK exposes OAuth-app create/list/get/update/test/delete operations; and Instagram's supported custom-app scope areas cover posting, analytics, comments and messaging. The current Vitreum Zernio workspace has zero custom OAuth apps registered.

Therefore the current production decision is:

1. **Selected:** provider-managed Zernio Meta app -> Zernio transport. This is the live-tested path that displayed `Social Media Connector` and keeps Meta developer-app approvals, token lifecycle and quotas on Zernio.
2. **Dormant future option only:** Vitreum-owned Meta Developer App registered in Zernio -> Zernio transport via `oauthAppId`. For arbitrary SaaS customers this requires the relevant Meta permissions/features at Advanced Access and therefore App Review/permission approval; this conflicts with the owner's current no-App-Review requirement.
3. **Not selected:** direct Meta transport, unless a future requirement explicitly justifies taking token/webhook/API-version operations away from Zernio.

The Vitreum adapter may retain `ZERNIO_OAUTH_APP_ID` as future capability, but production keeps it unset. The current zero custom-app count is intentional, not an activation gap.

Canonical current authority: `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`.

## 3. Historical 2026-10-02 Instagram white-label closure

### LIVE evidence

The production-candidate Instagram flow visibly showed:

- Vitreum before the connect;
- Instagram-owned OAuth/consent UI;
- Meta application identity **Social Media Connector**;
- Privacy Policy link to Zernio;
- Zernio-owned registered callback;
- Vitreum after completion.

Instagram's own **Settings -> Apps and websites** for `vitreum_2` also listed:

- application: `Social Media Connector`;
- authorization date;
- Privacy Policy: Zernio.

This proves the visible identity is not merely a transient consent label: Meta considers the authorization to belong to Zernio's app.

### OpenAPI capability scan

The complete current `GET /v1/connect/{platform}` contract contains no Instagram parameter for:

- custom `clientId`;
- custom `clientSecret`;
- custom Meta `appId` / `appSecret`;
- BYO Meta developer app;
- imported Instagram OAuth token;
- customer-owned Instagram callback credentials.

`headless=true` moves provider **selection UI** into the customer app for platforms/flows that require a selection step. It does not change the OAuth app identity.

`brandName`, `primaryColor` and `language` are explicitly documented as **WhatsApp hosted signup only**. The same text says that page is co-branded and the Zernio logo remains. They are not Instagram branding controls.

### Final Zernio classification

For Instagram, current Zernio provides:

**high external white-label / headless product UX, but not Vitreum-owned Meta app identity.**

The customer does not need to see a Zernio onboarding product page, but Meta shows `Social Media Connector`, not `Vitreum`.

## 3. If the Meta consent screen must say "Vitreum"

There is no current public Zernio BYO/custom-Instagram-app contract to satisfy that requirement.

Two legitimate paths would remain:

### Path A - direct Meta / Vitreum-owned app

Vitreum creates and owns its Meta developer application and implements the Instagram API with Instagram Login directly.

Meta's current Instagram Login surface uses permissions including:

- `instagram_business_basic`;
- `instagram_business_content_publish`;
- `instagram_business_manage_comments`;
- `instagram_business_manage_messages`;
- insights permission where required by the feature.

A direct path moves these responsibilities from Zernio to Vitreum:

- Meta app ownership/configuration;
- app review / access-level requirements for third-party customers;
- business verification/compliance when Meta requires it;
- redirect URI/state security;
- access-token exchange/storage/refresh/revocation;
- Instagram webhook subscription and signature/verification behavior;
- permission/scopes migrations;
- Meta API version upgrades;
- platform incident/debugging responsibility;
- customer reconnect/token-health logic.

This is technically feasible, but it intentionally gives up a large part of the operational value for which Zernio was selected.

### Path B - future/unpublished Zernio commercial capability

If Zernio later documents or contractually offers BYO Meta credentials/dedicated Meta app support, re-evaluate that exact contract.

Do not assume an enterprise plan provides it merely because enterprise pricing exists.

## 4. Can direct Meta auth feed tokens back into Zernio today?

No documented public contract was found to import a Vitreum-issued Instagram OAuth token into a Zernio social account.

Therefore the current public architectures are separate:

- **Zernio-managed Meta app -> Zernio transport**; or
- **Vitreum-owned Meta app -> direct Meta transport owned by Vitreum**.

Do not design a hybrid token-import path unless Zernio documents one.

## 5. Product decision

Current requirement does **not** require the Meta consent screen itself to display Vitreum.

Therefore keep the selected Zernio path. It preserves Vitreum branding everywhere under our control while avoiding the Meta app-review/token/webhook operations burden.

If exact consent-screen branding becomes a hard commercial requirement later, treat it as a requirement change with an explicit cost/operations tradeoff, not as a bug in the current integration.
