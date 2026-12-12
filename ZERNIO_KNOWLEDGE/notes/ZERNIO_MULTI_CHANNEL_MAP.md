# Zernio Multi-Channel Capability and Authentication Suitability Map

Status: CURRENT, 2026-10-02. Sources: current official Zernio docs/OpenAPI/SDK snapshots.

## Executive result

Zernio is broader than an Instagram API. It is a multi-channel transport/control-plane covering social publishing, inbox/messaging, WhatsApp Business, SMS/MMS, voice/calling, iMessage, ads, commerce/blog integrations and verification.

Architecture rule: connected communication channels remain transport. Authentication is a separate Vitreum concern.

One exception worth using deliberately: Zernio Verify is a dedicated OTP service and currently supports SMS and WhatsApp delivery. That can be used as an optional Vitreum authenticator/recovery method because it is explicitly a verification product, not because a WhatsApp channel happens to be connected.

## 1. Current posting/channel platform inventory

Zernio's current platform overview lists 16 posting/connect platforms:

- X/Twitter — OAuth 2.0
- Instagram — OAuth 2.0 / Instagram Login
- Facebook — OAuth 2.0
- LinkedIn — OAuth 2.0
- TikTok — OAuth 2.0
- YouTube — OAuth 2.0
- Pinterest — OAuth 2.0
- Reddit — OAuth 2.0
- Bluesky — app password
- Threads — OAuth 2.0
- Google Business Profile — OAuth 2.0
- Telegram — bot token
- Snapchat — OAuth 2.0, closed beta
- WhatsApp — redirect/credentials
- Discord — OAuth 2.0 bot
- Slack — OAuth 2.0 bot

Additional integrations/resources include Shopify and WordPress blogging, ad accounts, phone numbers, SMS, voice, iMessage, calls, commerce and verification.

## 2. Inbox/messaging breadth

Current Zernio Inbox supports direct-message style operations across multiple channels including Instagram, Facebook, X, Bluesky, Reddit, Telegram, WhatsApp, SMS, iMessage, Slack and TikTok where upstream APIs permit them.

Comments/reviews are exposed through the same broader Inbox family for platforms that have them. Discord has outbound bot DM support but inbound replies are not part of the unified inbox.

This confirms the provider can later sit underneath a multi-channel Vitreum Admin without changing the Actor/ActionIntent architecture.

## 3. WhatsApp Business transport

### Connection

Official supported routes:
- Meta Embedded Signup through GET /v1/connect/whatsapp.
- system-user credentials where appropriate.
- one WhatsApp number per Zernio profile.
- callback returns profileId/accountId/username after successful connection.

Two modes:

#### Cloud API only
Use onboarding=api.

Benefits:
- Groups API available.
- WhatsApp Business Calling available when other Meta/account requirements are met.
- no phone QR coexistence step.

#### WhatsApp Business app coexistence
Default business_app mode can keep the number active in the WhatsApp Business app while adding Cloud API access.

Documented coexistence constraints:
- fixed 20 messages/second throughput;
- groups created in app are not exposed and Groups API is unavailable;
- API voice/video calling unavailable;
- disappearing/view-once/broadcast behavior is restricted;
- profile photo remains managed in app.

These are provider/Meta constraints, not limits Vitreum should copy into other channels.

### WhatsApp capabilities

Current official Zernio surface includes:
- text/media/document/audio/location/contact-card messages;
- templates;
- broadcasts;
- inbox and message delivery/read lifecycle;
- WhatsApp Flows (native forms, surveys, booking and SIGN_UP/SIGN_IN categories);
- groups in Cloud-API-only mode;
- Click-to-WhatsApp attribution;
- templates CRUD and Meta review state;
- business profile management;
- media download;
- number live status / quality / messaging tier;
- voice calling;
- forwarding to tel, SIP, or WebSocket destinations;
- call history and recordings where configured;
- webhook events for template/name/automatic events and account/number lifecycle.

### WhatsApp pricing/procurement

Connected WhatsApp number counts as one connected Zernio account.

Using customer's own number:
- no extra Zernio phone-number rental;
- Zernio connected-account/outbound-message billing still applies;
- Meta bills template delivery/calling to customer's WABA.

Zernio-provisioned number:
- generally $3–$30/month depending country/type;
- US example currently $3/month;
- regulated countries can require one-time KYC and 1–3 business days;
- payment method required for purchase.

WhatsApp messaging:
- normal service-window messages have no Meta delivery fee, but count in Zernio outbound-message meter;
- templates outside applicable free/service cases are billed by Meta directly;
- first 10,000 Zernio outbound messages/team/month are currently free, then $0.0001 each.

WhatsApp calling:
- inbound Meta fee is currently none; carrier leg depends routing;
- outbound can have Zernio carrier leg plus Meta per-minute fee;
- country/account restrictions apply.

### Sandbox

Zernio offers a shared WhatsApp sandbox for testing replies/webhooks without buying a number/WABA. Current sandbox has explicit testing-only caps; those must not be confused with production WhatsApp limits.

## 4. Can WhatsApp handle Vitreum login?

Two different meanings must not be conflated.

### A. Use the customer's connected WhatsApp Business channel as product login

Recommendation: NO.

Why:
- the business channel is transport authorization, just like Instagram connection;
- disconnecting WhatsApp must not make the user unable to authenticate to Vitreum;
- channel ownership and user identity are not necessarily one-to-one;
- teams may control a WABA jointly;
- KYC/Meta/business state and channel outages would become product-auth dependencies;
- it violates the universal Provider Identity / Session Contract.

Therefore a connected WhatsApp Business account/number remains a Channel/ProviderConnection only.

### B. Send a one-time Vitreum login code over WhatsApp

Technically YES, using Zernio Verify as a separate authentication service.

Current OpenAPI for POST /v1/verify/verifications accepts:
- channel = sms or whatsapp;
- to = E.164 user phone number;
- from = our SMS-enabled or connected WhatsApp sender;
- code length 4–8;
- TTL range currently 1–15 minutes;
- correct check is single-use;
- fifth wrong attempt settles as max_attempts_reached;
- verification.approved / verification.failed webhooks exist.

For WhatsApp Verify specifically:
- Zernio sends a Meta AUTHENTICATION template with copy-code button;
- first use on a WABA creates zernio_verify_code and can return template_pending until Meta approves it;
- Meta controls the WhatsApp authentication-template text/display;
- each accepted send incurs a Zernio verification fee;
- Meta bills its authentication template rate to the WABA.

Current public pricing material states that each send bills a verification fee but the exact Zernio verification-fee amount is not clearly surfaced in the public pricing page snapshot. Treat price as OPEN before making OTP a default login path.

Security/product position:
- WhatsApp OTP is a legitimate independent authenticator if Vitreum intentionally binds a verified phone number to the user.
- It is not phishing-resistant like WebAuthn/passkeys.
- It adds per-login external availability and per-send cost.
- It is better positioned as an optional future login/recovery/step-up adapter, not the current PoC authenticator.
- Current PoC decision: standard Vitreum username/password after Instagram signup because no documented free/non-billable WhatsApp Verify acceptance path exists. Password auth is provider-independent and can later be replaced or supplemented without changing Instagram identity binding.

## 5. SMS Verify

The same Zernio Verify API supports SMS OTP.

SMS adds:
- standard SMS message/carrier cost in addition to verification fee;
- need for an SMS-enabled sender number;
- US production messaging can trigger 10DLC registration requirements depending use;
- SMS is susceptible to phone-number/SIM-related risks and is not phishing-resistant.

Useful as recovery/secondary method, not preferred over passkeys.

## 6. Other phone/messaging infrastructure

### SMS/MMS
Zernio can send SMS/MMS, schedule sends, read opt-outs and carrier/line-type data, manage sender IDs and US registrations. Replies participate in inbox/conversation behavior.

### Voice
Zernio exposes outbound/inbound call infrastructure, call history, recordings, transfers, browser softphone sessions and cost estimation.

### iMessage
Current OpenAPI includes sender provisioning/ordering, audience/subscriptions, opt-in links, groups, sandbox contacts and inbox-related messaging. Pricing is materially different: current docs list a dedicated iMessage sender at $200/month plus connected-account billing, with provider-defined reach limits.

### Calls / branded calling
Unified call history and branded-calling identity/resources exist separately from WhatsApp calling.

These capabilities can support future Vitreum channels, but none should silently become product authentication.

## 7. Ads and commerce

OpenAPI contains substantial ads and commerce surfaces in addition to social transport. Current pricing treats connected ad accounts as connected accounts and meters active managed ads beyond the free allowance.

These are optional future product capabilities, not part of the Instagram Admin transport decision.

## 8. Event model for additional channels

The same event-first rule applies.

WhatsApp/current related examples include:
- account.connected / account.disconnected
- message lifecycle events
- whatsapp.template.status_updated
- whatsapp.template.category_updated
- whatsapp.account.name_status_updated
- whatsapp.automatic_event
- WhatsApp/phone-number KYC activation/action/suspension events
- call.received / call.ended / call.failed / call.permission_request
- verification.approved / verification.failed.

Vitreum should subscribe only when a corresponding product feature consumes the event. Never add polling merely because a new channel exists.

## 9. Important current documentation drift

An older prose section in the local full-doc snapshot describes managed Verify as SMS-only. The current OpenAPI operation for createVerification explicitly enumerates sms and whatsapp and documents the WhatsApp AUTHENTICATION-template behavior in detail.

For implementation, use the current canonical OpenAPI/SDK contract and verify live before shipping WhatsApp Verify. Record the docs inconsistency rather than silently choosing the older statement.

## 10. Authentication suitability table

| Zernio surface | Use as Vitreum login? | Position |
|---|---|---|
| Instagram connected account/token | Not as recurring login | First connection bootstraps signup; later it is transport. Instagram reauth may be recovery/reconnect. |
| WhatsApp Business connected channel | No | Transport/channel only. |
| Zernio Verify via WhatsApp OTP | Yes, optional | Independent phone authenticator/recovery; costs money and is weaker than passkey. |
| Zernio Verify via SMS OTP | Yes, optional | Independent phone authenticator/recovery; carrier/SMS cost and lower assurance than passkey. |
| Vitreum username/password (current PoC) | Yes | Temporary provider-independent recurring login; Argon2id hash, secure session cookie. Replace/supplement later without changing Instagram identity. |
| Zernio team SAML/OIDC SSO | No for Vitreum customers | This authenticates Zernio team users; it is not our end-user IdP. |

## 11. Product recommendation

For the current release:
- keep Zernio focused on Instagram transport;
- use standard Vitreum username/password for the current PoC after first Instagram signup;
- do not connect WhatsApp merely to solve login;
- if phone-based recovery/login is later desired, keep Zernio Verify WhatsApp/SMS as a separate authenticator adapter; first confirm exact verification pricing/live behavior and do not assume the shared sandbox makes Verify free;
- add WhatsApp Business later only when Vitreum intentionally offers WhatsApp Admin/Inbox/automation as a product channel.

## Official evidence

- Zernio Platforms overview: https://docs.zernio.com/platforms
- WhatsApp: https://docs.zernio.com/platforms/whatsapp
- WhatsApp connection: https://docs.zernio.com/platforms/whatsapp/connection
- WhatsApp pricing: https://docs.zernio.com/platforms/whatsapp/pricing
- WhatsApp calling: https://docs.zernio.com/platforms/whatsapp/calling
- WhatsApp Flows: https://docs.zernio.com/platforms/whatsapp/flows
- Webhooks: https://docs.zernio.com/webhooks
- Zernio Pricing: https://docs.zernio.com/pricing
- Current OpenAPI snapshot: ZERNIO_KNOWLEDGE/sources/openapi.yaml

## Result

Zernio can support a future multi-channel Vitreum, including substantial WhatsApp Business functionality. But channels remain transport. If Vitreum uses WhatsApp for login, the correct abstraction is Zernio Verify OTP as a separate authenticator—not the customer's connected WhatsApp Business channel.