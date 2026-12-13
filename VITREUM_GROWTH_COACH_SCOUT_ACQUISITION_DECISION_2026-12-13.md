# Vitreum Growth Coach Scout Acquisition Decision — 2026-12-13

Status: **CURRENT proof/implementation decision for Growth Coach public Instagram acquisition**

## 1. Decision

For the current Growth Coach proof path, the primary Scout acquisition route is:

`Dedicated Vitreum Browser -> dedicated durable Scout profile -> session-scoped local Xray proxy -> owner's existing VLESS/WSS/TLS uplink -> real instagram.com`

The Scout uses the same **real Instagram web-session principle** as Advanced second-login: authenticate in the real site only when needed, preserve the same durable browser profile, and reuse the resulting browser-owned cookies/storage/session state.

This does **not** mean the Scout uses the Developer Browser.

- **Developer Browser** remains the Developer/model/operator browser. Its persistent Chrome profile and Chrome proxy policy are outside the customer/product browser boundary.
- **Dedicated Vitreum Browser** remains the product-owned Chromium runtime behind `RuntimeBackend`, with Vitreum-owned durable profiles and session-scoped route binding.
- **Xray** is only a local network adapter/egress route. It is not a browser, profile, customer identity, or session store.

Psiphon is excluded from this current Scout proof route. There is no automatic fallback mesh between Xray, Psiphon, Cloudflare Browser Run, instagrapi, or another browser.

## 2. Exact Xray use

The current Developer machine exposes the owner Xray route locally at:

- SOCKS5: `127.0.0.1:10808`
- HTTP: `127.0.0.1:10809`

For Vitreum, this route must be applied through the **Vitreum browser's own session-scoped `ProxyBinding` / route adapter**. Do not enable the Developer Browser's Chrome policy as a substitute for routing the Vitreum Browser.

The same Xray uplink may be used by Developer Browser and Vitreum Browser at different times, but the browsers remain separate processes/profiles. If both use it simultaneously they merely share public egress/IP reputation. During Instagram acceptance, avoid unnecessary simultaneous Developer Browser traffic through the same uplink when it would make route/account diagnostics ambiguous.

The route is sticky during authentication and a Scout session. Do not rotate or silently replace it on failures.

## 3. Why this replaces instagrapi as the primary Scout route

P0 live evidence showed the current private/mobile-API path is brittle:

- repository pin `instagrapi==3.0.14` failed before credential validation because the password-key endpoint contract had changed;
- a temporary newer client fixed that specific endpoint but fresh authentication still hit a current Instagram app/client compatibility error;
- unauthenticated legacy top-search also returned HTTP 404.

Current upstream instagrapi release history continues to contain frequent login, CAA, device-profile, transport and search compatibility changes. That makes it useful as an experimental/diagnostic library, but not a good primary Vitreum dependency for a long-lived Scout.

A real web browser still requires locator/playbook maintenance when Instagram changes its UI, but it avoids coupling the Scout to Instagram's reverse-engineered mobile/private protocol, app-profile version, CAA/password-encryption details and private endpoint churn.

Therefore:

- **Primary:** Dedicated Vitreum Browser read-only Scout playbook.
- **Not primary:** instagrapi/private API.
- instagrapi may remain a non-authoritative diagnostic or research tool; it is never a hidden runtime fallback.

External evidence checked:
- https://github.com/subzeroid/instagrapi/blob/master/CHANGELOG.md

## 4. Scout browser behavior

Scout is a **read-only acquisition playbook**, not the Advanced write actuator and not an AI browser agent.

Required behavior:

1. activate one dedicated Scout profile in the existing Vitreum runtime slot;
2. bind the approved Xray route only to that active Vitreum session;
3. verify actual browser egress before Instagram contact;
4. restore the durable Scout profile and existing login state;
5. if genuine re-authentication is required, use the same real-instagram.com second-login/recovery mechanism; never synthesize a login form;
6. verify the exact Scout account;
7. navigate deterministic read-only surfaces using Playwright/CDP against the existing browser target;
8. search explicit Persian/local-market terms and owner-approved seed profiles;
9. collect stable public identifiers, URLs, timestamps and observable content/profile facts;
10. deduplicate and persist provenance;
11. stop on login wall, challenge, restriction, unexpected account, route drift, UI ambiguity or missing provenance;
12. checkpoint the durable profile and release the one runtime slot.

No follow, like, comment, DM, profile mutation or other social write belongs to the Scout acquisition playbook.

## 5. Cost and resource decision

This is the most economical Phase-1 path because it reuses infrastructure Vitreum already needs for Advanced Community:

- one Dedicated Vitreum Browser runtime slot;
- durable encrypted profile substrate;
- existing CDP/Playwright control;
- existing Xray local route;
- existing session/route health checks.

It avoids adding a second paid browser provider or maintaining a private Instagram protocol implementation.

The tradeoff is **slot contention**: Scout reads and Advanced actions share one Phase-1 browser runtime slot and must be serialized. This is accepted for bounded proof/pilot acquisition. A second dedicated Scout browser slot is justified only if measured acquisition cadence/latency shows material contention.

## 6. Alternatives researched

### Cloudflare Browser Run — useful secondary tool, rejected as primary Instagram Scout

Cloudflare Browser Run supports Playwright, CDP and reusable sessions and is inexpensive for general browser workloads. However, Cloudflare's own docs state that Browser Run requests are always identifiable as bot traffic. Sessions are Cloudflare-hosted, use Cloudflare infrastructure/egress, close on inactivity unless kept active, and can also close during Browser Run rollouts.

That conflicts with the current Instagram Scout need for one ordinary durable profile plus the owner-controlled sticky Xray route. It remains useful for non-Instagram public web acquisition, screenshots, generic crawling, isolated QA, or hosted browser benchmarks.

External evidence:
- https://developers.cloudflare.com/browser-run/playwright/
- https://developers.cloudflare.com/browser-run/features/reuse-sessions/
- https://developers.cloudflare.com/browser-run/limits/
- https://developers.cloudflare.com/browser-run/pricing/

### Meta Instagram Platform — supplementary official reads only

Meta still documents Business Discovery and Hashtag Search under Instagram Platform rate limits. If Vitreum obtains the required app/account permissions, these should be evaluated as supplementary official evidence surfaces where they cover a needed fact. They do not replace broad public Scout discovery by assumption.

External evidence:
- https://developers.facebook.com/docs/graph-api/overview/rate-limiting/

### Meta Content Library API — excellent data, not a commercial Vitreum route

Meta Content Library can search public Instagram accounts/posts and near-real-time public content, but access is controlled for qualified academic/not-for-profit research institutions inside Meta's Secure Research Environment. It is therefore not the commercial product acquisition route for Vitreum.

External evidence:
- https://developers.facebook.com/documentation/meta-content-library/
- https://developers.facebook.com/documentation/meta-content-library/get-access

## 7. Workers AI decision

Cloudflare Workers AI is useful **after real evidence acquisition**, not for acquiring or authorizing evidence.

Allowed stand-in roles for current Growth Coach proof work:

- Persian/English semantic interpretation of already-acquired captions/transcripts/profile facts;
- typed relevance/community classification;
- pattern/mechanism extraction from real evidence;
- media/text summarization and structured feature extraction;
- customer-context adaptation after deterministic facts are established.

Workers AI must not:

- control Instagram login/browser navigation;
- decide whether a browser action is authorized;
- create source facts;
- make unavailable evidence appear available;
- independently promote sparse evidence into a trend;
- upgrade production proof because a model returned a plausible answer.

A live Workers AI smoke on 2026-12-13 proved both the value and the required guardrail:

- REST inference and JSON Schema structured output worked using the registered `cloudflare.owner` credential;
- one run correctly classified three historical real-public business records as community candidates rather than a trend;
- a stricter schema-valid run then incorrectly returned `TREND_PROVEN` from the same three static records despite no temporal/content recurrence evidence.

Therefore **deterministic evidence sufficiency owns the trend/no-trend gate**. AI may interpret evidence only after that gate. The model result is never itself evidence.

Receipt:
`fixtures/growth_coach/P1_WORKERS_AI_SEMANTIC_RECEIPT_2026-12-13.json`

Cloudflare references:
- https://developers.cloudflare.com/workers-ai/features/json-mode/
- https://developers.cloudflare.com/workers-ai/models/llama-3.3-70b-instruct-fp8-fast/
- https://developers.cloudflare.com/workers-ai/platform/pricing/

## 8. Acceptance status

This document selects the architecture; it does **not** claim the Scout is live-ready today.

Live acceptance remains gated by the existing Advanced browser work:

- P1-02.11 — real Instagram second-login/viewer acceptance;
- P1-02.13 — durable profile/cross-host restore acceptance;
- P1-02.14 — exact read-only Advanced account/session/route qualification.

Growth Coach P1-07.2-P1 may continue proving A01-A20 with already-real evidence and typed blockers, but any action requiring **current live Scout refresh** must remain blocked until the browser route is actually accepted.

## 9. Final routing rule

For current Growth Coach proof work:

`real source -> deterministic acquisition/provenance -> deterministic sufficiency gates -> optional semantic stand-in (Workers AI or assistant) -> typed Coach evidence/recommendation`

Never:

`AI guess -> source fact`

and never:

`private API failure -> silent browser/provider fallback`.
