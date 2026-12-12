# Zernio Instagram Connect / Branding Evidence

Status: HISTORICAL LIVE EVIDENCE through 2026-10-02; BYO/custom-app conclusion superseded by the 2026-11-24 current provider contract.

## LIVE_PROVEN browser sequence

1. Vitreum tester initiated Instagram connection from Zernio.
2. Browser navigated directly to an Instagram-owned URL.
3. Instagram Login requested:
   - `instagram_business_basic`
   - `instagram_business_content_publish`
   - `instagram_business_manage_insights`
   - `instagram_business_manage_comments`
   - `instagram_business_manage_messages`
4. After login/2FA, the Instagram consent dialog displayed the app identity **Social Media Connector**.
5. Consent returned through Zernio's registered OAuth callback and then completed successfully.
6. Server-side Zernio account and health reads confirmed the exact connection.
7. Official API disconnect and subsequent reconnect succeeded; reconnect preserved the Zernio account id.

## White-label interpretation

### What is hidden successfully
- No Zernio-branded onboarding page is required for default Instagram Login.
- The public connect API returns a direct Instagram authorization URL.
- Vitreum can own the pre-connect UI and the final `redirect_url` UI.
- No unsupported/internal Zernio route is needed.

### What is not white-labeled
- Meta/Instagram consent does not display Vitreum. It displays **Social Media Connector**.
- Zernio's own callback domain is the registered OAuth callback behind the Meta app, even when the user-facing start and final destination are Vitreum.

Therefore the current classification is **high external white-label, not Vitreum-owned Meta identity**.

## Production rule

Use only the documented `GET /v1/connect/instagram` contract and the returned `authUrl`. Do not reproduce HookMyApp's unsupported internal first-hop workaround pattern.

## 2026-10-02 Meta app ownership proof

Instagram's own `Settings -> Apps and websites` on `vitreum_2` listed the active authorization as **Social Media Connector**, with the app Privacy Policy pointing to Zernio. This independently confirms that the Meta authorization belongs to Zernio's app, not a Vitreum-owned Meta app.

## BYO/custom Instagram Meta app search

### 2026-11-24 supersession

The October search result above was correct for the public contract available at that time, but it is no longer the current provider capability.

Current official Zernio contract plus a live read-only `GET /v1/connect/oauth-apps` against the Vitreum workspace now prove:

- Instagram is an allowed custom-OAuth-app platform;
- the supported Instagram scope areas include posting, analytics, comments and messaging;
- `GET /v1/connect/{platform}` accepts `oauthAppId`;
- the pinned Zernio Python SDK exposes create/list/get/update/test/delete OAuth-app operations;
- the current Vitreum Zernio workspace has zero custom OAuth apps registered.

Therefore Zernio technically permits a Vitreum-owned Meta Developer App without replacing Zernio transport, but Vitreum does **not** select that mode while avoiding Meta App Review is an owner requirement. For arbitrary SaaS customers, the needed Meta permissions/features require Advanced Access approval; app-role-only no-review usage is not a production onboarding model.

The selected provider-managed path remains the production path. The October live observation remains authoritative for its visible Meta identity: **Social Media Connector**. That identity is explicitly acceptable. Vitreum can still own the UI before/after OAuth and use Zernio's documented branded welcome/selection/closing surfaces and optional custom connect domain without creating a Meta app. `headless=true` still concerns selection UX and must not be confused with OAuth-app ownership.

Canonical current design: `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`.

Canonical closure: `VERIFY_PRICING_AND_BRANDING_CLOSURE.md`.
