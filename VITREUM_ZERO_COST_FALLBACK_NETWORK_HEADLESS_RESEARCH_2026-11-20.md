# Vitreum — Zero-Extra-Cost Community Fallback Network and Headless Re-evaluation

Date: 2026-11-20  
Status: Research / architecture clarification. No Instagram login, private write, OAuth, proxy mutation, or production deployment was performed by this report.

## 1. Owner constraints

The fallback design must now treat the following as hard product constraints:

- Do not buy Instagram accounts.
- Do not buy dedicated/static residential IPs merely to operate the fallback.
- Do not deploy one VPS per customer/account.
- Reuse the owner's existing Cloudflare Free account and/or an already-paid existing VPS where practical.
- Minimize account restriction/challenge risk as the primary objective.
- Make fallback behavior as close as practical to stable, ordinary user behavior.
- Use the official selected provider (currently Zernio) for every capability it supports.
- Fallback exists only for officially missing Community writes, principally LIKE / COMMENT / FOLLOW and policy-scoped UNFOLLOW.
- Do not silently add a hidden browser/private path for actions already available officially.

This changes the Phase 1D economic assumption. The prior recommended dedicated static-residential pool is no longer acceptable as the default architecture because it creates a recurring cost the owner does not want.

## 2. First principle: network continuity matters more than proxy count

There is no evidence that buying many IPs by itself makes Instagram automation safe.

For account-risk minimization, the more defensible engineering objective is:

1. preserve one long-lived account session;
2. preserve one stable account-to-egress binding;
3. preserve consistent geography/timezone/device/browser state;
4. execute only evidence-backed, low-frequency, contextual actions;
5. fail closed instead of rotating identity or repeatedly logging in;
6. stop on restriction/challenge/session-risk signals.

A zero-cost architecture should therefore optimize **continuity**, not proxy quantity.

## 3. What the existing network repository already proves

Repository inspected:

`D:\Developer\Repositories\vpn-compat-zapret-lab`

Relevant authorities:

- `HANDOFF_WARP_MASQUE_CROSS_MACHINE_2026-11-20.md`
- `evidence/WARP_MASQUE_LIVE_ACCEPTANCE_2026-11-20.md`

The existing VPS already has a live-proven isolated path:

```text
Windows/V2App or another Xray client
  -> Cloudflare-proxied Xray ingress
  -> existing VPS
  -> native Xray MASQUE/H2 outbound
  -> Cloudflare WARP
  -> Internet
```

The recorded live acceptance proved:

- native Xray MASQUE WARP path;
- `warp=on`;
- US egress;
- Cloudflare colo `MCI`;
- destination-visible IPv4 changed to a Cloudflare address;
- the original VPS Xray service and Windows system proxy remained unchanged;
- the new path was isolated and can coexist with the existing service.

The same handoff explicitly records the critical limitation:

> WARP changes destination-visible egress to Cloudflare network identity. It does not make the connection a residential ISP connection.

Therefore this path is technically useful, but it is not equivalent to a purchased residential proxy.

## 4. Cloudflare findings

### 4.1 Ordinary Cloudflare Tunnel is not an Instagram egress solution

Cloudflare Tunnel is primarily an origin/off-ramp mechanism. `cloudflared` creates outbound connections from an origin into Cloudflare so clients can reach that origin without opening public inbound ports.

It is useful for:

- control-plane ingress;
- securely reaching a local egress agent;
- publishing a narrow internal service;
- avoiding inbound NAT/port-forwarding.

It does **not**, by itself, make arbitrary browser traffic to Instagram leave through a residential IP.

Reference:
- https://developers.cloudflare.com/tunnel/
- https://developers.cloudflare.com/cloudflare-one/networks/connectivity-options/

### 4.2 Free/default WARP egress is shared Cloudflare egress

Cloudflare documents that default Zero Trust egress uses a source-IP range shared across Zero Trust accounts and exits from a nearby Cloudflare data center.

Dedicated static egress IPs are an Enterprise add-on.

References:
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/dedicated-egress-ips/

Implication:

- the already-proven VPS -> WARP path costs no new IP money;
- it hides the VPS public egress behind Cloudflare;
- but it does not provide a dedicated residential identity;
- Cloudflare does not promise the default shared egress to remain one fixed IP for an account.

**Decision:** WARP is a useful connectivity/contingency route, but should not be assumed to be the safest primary Instagram identity route.

### 4.3 Cloudflare source-IP anchoring — technical reference, not normal product architecture

Cloudflare documents **egress through Cloudflare Tunnel / source IP anchoring**.

The concept is:

```text
worker/client
  -> Cloudflare
  -> cloudflared at an existing network
  -> public Internet
  -> destination sees that existing network's egress IP
```

This is useful when an organization already owns another egress network and wants Cloudflare to route traffic through it.

Reference:
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/egress-cloudflared/

For Vitreum's normal Manychat-like SaaS model, this does **not** solve the fallback problem because no customer-side egress agent/network is assumed to exist. It remains a networking reference only.

## 5. Zero-extra-cost egress candidates

### Candidate A — Customer/owner local egress agent — **excluded from the normal SaaS architecture**

The earlier version of this report treated a customer/home/office egress agent as the strongest zero-purchase network option. That was a product-model error.

Vitreum is intended to behave like a more capable Manychat-style SaaS:

```text
customer
  -> connects Instagram to Vitreum
  -> Vitreum/provider operate the account remotely
```

The normal product must **not** require:

- a customer PC to stay online;
- a customer-installed proxy/VPN/agent;
- customer router configuration;
- customer ISP egress to be part of Vitreum runtime correctness.

Cloudflare source-IP anchoring and Xray reverse routing remain valid networking techniques, but they only help if an external egress network already exists. They do not create a customer/residential identity from a central VPS.

Therefore this candidate is retained only as a technical reference, not as the Phase-1 product architecture.

### Candidate B — Existing VPS direct egress

Topology:

```text
fallback worker/browser on existing VPS
  -> existing VPS public IP
  -> Instagram
```

Advantages:

- zero incremental network cost;
- stable public IP if the VPS already has one;
- simplest runtime;
- no Cloudflare dependency in the actual Instagram data path.

Risks:

- datacenter ASN;
- many customer accounts would share one public IP;
- less similar to ordinary end-user Instagram access;
- a new account moved from residential/mobile access to the VPS can create a large identity/network transition.

**Decision:** viable as a controlled benchmark or for accounts whose long-lived session was intentionally established there, but not the preferred "most natural" route for a multi-customer product.

### Candidate C — Existing VPS -> Cloudflare WARP

Topology already live-proven in `vpn-compat-zapret-lab`.

Advantages:

- zero additional IP cost;
- hides direct VPS source IP;
- existing implementation evidence;
- easy to isolate as a separate Xray outbound.

Risks:

- shared Cloudflare egress;
- not residential;
- egress IP is not promised to be dedicated/static;
- route/geography can be affected by Cloudflare's nearest-datacenter behavior;
- multiple accounts can still correlate behind Cloudflare shared infrastructure.

**Decision:** keep as a network contingency and experiment candidate. Do not call it an anti-ban solution and do not make it the default account identity without live stability evidence.

### Candidate D — Per-account purchased residential/static proxy

Rejected by the owner as the default due recurring cost.

It remains a comparison reference only, not the selected architecture.

## 6. Re-evaluation of Headless Chrome

### 6.1 Why Phase 1D originally rejected it

The prior report rejected Headless/Playwright as the primary fallback because it introduced:

- browser CPU/RAM;
- DOM/selector maintenance;
- browser profile/cookie persistence;
- browser automation/fingerprint surface;
- navigation/retry/screenshot complexity;
- no required-action advantage over a working private-mobile session;
- managed-headless cost uncertainty.

Important correction:

**The original rejection was an architecture/operations judgment. It was not based on live evidence proving that Headless Chrome causes more Instagram bans than private-mobile.**

Therefore account-blocking was not a proven reason to reject it.

### 6.2 Modern Chrome changes one part of the old reasoning

Chrome's current Headless implementation is not the old separate browser implementation. Chrome documents that modern Headless uses the same Chrome browser implementation as headful Chrome.

References:
- https://developer.chrome.com/docs/automation-and-testing/headless/
- https://developer.chrome.com/blog/tools-from-chrome-for-frictionless-testing

Playwright can also:

- run branded stable Google Chrome;
- use modern headless mode rather than the old headless shell;
- use a persistent user-data directory so cookies/local storage/session state survive restarts.

References:
- https://playwright.dev/docs/browsers
- https://playwright.dev/docs/api/class-browsertype

This weakens the old "headless is a different browser runtime" concern.

### 6.3 What Headless does NOT solve

A browser being real Chrome does not make unauthorized automation officially permitted.

Meta/Instagram policy evidence still distinguishes genuine platform use from unauthorized automation and fake/repetitive engagement. Instagram's Community Guidelines require genuine interactions and prohibit artificial engagement/repetitive spam behavior.

References:
- Instagram Community Guidelines, current public PDF indexed by Meta/Instagram;
- Meta enforcement history: https://about.fb.com/news/2020/06/automation-software-lawsuits/

Therefore:

- Headless is not a policy loophole;
- private-mobile is not a policy loophole;
- neither path can guarantee zero account restriction.

### 6.4 Why Headless is now worth reopening for Vitreum

The product boundary is much narrower than a general Instagram bot:

- official provider handles normal Admin, inbox, publishing, analytics and supported actions;
- fallback is only for missing Community actions;
- actions are opportunity-driven, not quota-driven;
- no mass follow/unfollow farming;
- no generic comment templates;
- no high-frequency polling is required.

That means the browser can be:

```text
off
  -> launch on demand
  -> load one persistent account profile
  -> verify route/profile health
  -> execute one approved missing action
  -> read back state
  -> persist result
  -> close
```

No permanent browser per account is required.

This materially reduces the resource objection.

## 7. Proposed browser architecture

### Per-account persistent profile

Each fallback-enabled account gets:

- one encrypted browser profile/state identity;
- one account-to-egress-route binding;
- one known locale/timezone/geography configuration matching the legitimate operating context;
- one connection-health state;
- one action queue serialized per account.

Do not:

- create a fresh incognito context for every action;
- repeatedly log in with password;
- rotate egress routes to recover from errors;
- spoof random device/browser fingerprints;
- silently copy one account profile into another;
- use "stealth" plugins as an assumed safety mechanism.

The objective is continuity, not fingerprint trickery.

### Browser runtime

For a PoC/qualification:

- modern Chrome Headless or branded stable Chrome via Playwright;
- persistent context/user-data directory;
- one browser process only while an action is active;
- one active action per account;
- explicit UI state/readback;
- durable action idempotency;
- fail closed on uncertain result.

A headful virtual-display mode may be retained only as a diagnostic comparator. The product should not depend on a GUI being visible.

## 8. "Natural behavior" must be defined at the product level

Natural behavior is not random sleeps or fake mouse movement.

For Vitreum it should mean:

1. **Real opportunity** — act only because current content/account context justifies it.
2. **Contextual comment** — specific and non-repetitive.
3. **Relationship-value Follow** — no follow-back farming.
4. **Low action density** — no quota filling.
5. **Stable session** — no repeated login/logout.
6. **Stable network** — no arbitrary IP/geography rotation.
7. **Serialized actions** — no simultaneous burst from one account.
8. **Normal inactive periods** — an account can do nothing for long periods.
9. **No retry storm** — ambiguous/blocked result becomes STOP/OBSERVE.
10. **Official provider first** — fallback never duplicates actions that Zernio can do safely/officially.

This is safer and more product-correct than trying to imitate human cursor noise.

## 9. Account-risk governor

The fallback executor must be subordinate to a deterministic risk state machine.

Suggested states:

```text
HEALTHY
CAUTION
COOLDOWN
SESSION_INVALID
ACTION_RESTRICTED
CHALLENGE_REQUIRED
RECOVERY_REQUIRED
QUARANTINED
FALLBACK_DISABLED
```

Immediate stop signals include:

- Instagram checkpoint/challenge;
- "try again later"/action restriction;
- session invalidation;
- unexpected login requirement;
- unexpected egress/geography change;
- ambiguous mutation result that cannot be read back;
- repeated DOM mismatch indicating the workflow has changed;
- account-level warning/restriction.

No automatic route change or fresh login is allowed in response to these signals.

## 10. Revised fallback comparison

| Candidate | Incremental IP cost | Network naturalness | Session continuity | Maintenance | Key risk |
|---|---:|---|---|---|---|
| Customer/local ISP egress agent + browser | $0 network spend | High network naturalness | High if pinned | Medium | **Excluded from normal SaaS architecture** |
| Existing VPS direct + browser | $0 incremental | Low/medium | High if pinned | Low/medium | datacenter ASN + shared customer egress |
| Existing VPS -> WARP + browser | $0 incremental | Low/medium | Network identity not guaranteed static | Medium | shared Cloudflare egress / route drift |
| Private mobile on existing VPS | $0 incremental | Low/medium network; mobile protocol | High if session pinned | Medium | private protocol + datacenter/shared egress |
| Purchased static residential | recurring cost | High network fit | High | Medium | owner rejects recurring IP cost |

No row is currently qualified as "ban-safe".

## 11. Revised Headless decision

**Old decision:** reject Headless as primary fallback.

**New decision after owner constraints and current browser/network evidence:**

> Reopen modern persistent Chrome Headless as a first-class Phase-1 fallback challenger for only the officially missing Community writes.

Reason:

- browser cost can be near zero on the existing worker/VPS;
- only a few actions are needed;
- browser can run on demand;
- modern Headless is real Chrome, not the old alternate implementation;
- persistent profiles solve the "fresh browser each action" problem;
- network egress can be independently controlled;
- previous rejection did not prove a higher ban rate.

However, **do not yet select Headless as safer than private-mobile**. That requires controlled live evidence.

## 12. Recommended zero-extra-cost architecture to qualify first

### Preferred production-shaped candidate

```text
customer connects Instagram
  -> Zernio official connection
  -> Vitreum Admin / Coach

For a Community action:
CommunityDirective
  -> official-route check
      -> if supported: Zernio
      -> if officially missing:
           Risk Governor
           -> server-side fallback session/profile
           -> one stable central egress binding
                -> existing VPS direct (baseline candidate)
                -> existing VPS -> WARP (contingency challenger)
                -> proven existing server IPv6/IP allocation only if actually available
           -> persistent Chrome OR private-mobile connector
           -> one LIKE / COMMENT / FOLLOW
           -> readback
           -> durable audit/outcome
```

The customer-side network is not part of runtime correctness. If unsupported actions are enabled, Vitreum needs a second server-side authenticated Instagram session/profile in addition to the official-provider OAuth connection. Bootstrap may require a one-time customer login/2FA step inside a secure Vitreum-hosted connection flow, after which the password should not be retained and the durable session/profile is encrypted and reused.

### Critical invariant

Once an account is bound to a route, **do not automatically switch it between residential/local, VPS and WARP**.

If its route is unavailable:

```text
queue / OBSERVE / NO_ACTION
```

is safer than identity drift.

## 13. Qualification plan — prerequisite first

### Gate A — network characterization without touching Instagram

For each zero-cost candidate route:

- record public IPv4/IPv6;
- ASN/provider class;
- geolocation;
- stability across repeated checks and reconnects;
- whether the same route survives worker/VPS restart;
- DNS path;
- latency/error behavior.

No Instagram login is needed for this gate.

### Gate B — persistent browser profile

On one explicitly authorized QA account:

- establish or reuse one browser profile;
- bind it to exactly one selected network route;
- verify cookies/local state survive browser restart;
- verify no fresh login is required;
- do not change route during the test.

### Gate C — one minimal missing action

Only after A/B pass:

- execute one product-justified missing action;
- read back actual state;
- persist result;
- stop immediately on any account-risk signal.

Do not test multiple route changes on the same account merely to compare networks; route switching itself contaminates the safety experiment.

### Gate D — observation window

Measure:

- challenge/restriction incidence;
- session invalidation;
- re-login incidence;
- action blocking;
- route/IP drift;
- DOM breakage;
- recovery/manual intervention.

Do not infer safety from one successful click.

## 14. What remains unknown

The following are intentionally unresolved:

1. Whether modern persistent Chrome has lower, equal or higher account-risk than the current private-mobile Mode A path for Vitreum's very low-volume writes.
2. Whether one existing VPS public IP is acceptable for more than a very small account cohort.
3. Whether the existing VPS already has usable free IPv6/address space that can be pinned per account; this is not currently proven and would improve isolation only, not residential/ASN identity.
4. Whether WARP's shared egress remains sufficiently stable for a long-lived Instagram session and whether it is better or worse than direct VPS egress for this workload.
5. Exact secure bootstrap UX for the second fallback session/profile: one-time hosted login/2FA, session encryption, reconnect, revocation and deletion.
6. Exact safe action ceilings — Meta does not publish a universal "safe number" and Vitreum should not invent one.

## 15. Fundamental conclusions

1. **Vitreum is a fully server-side SaaS.** The customer connects Instagram; no customer PC/agent/ISP is required for normal operation.
2. **Do not buy IPs by default.** The owner explicitly rejects that recurring cost.
3. **Cloudflare/Xray do not create residential identity.** They can only route through egress that actually exists.
4. **The existing VPS -> Xray -> WARP route is real and proven, but WARP is shared Cloudflare egress, not residential/static per-account identity.**
5. **With no purchased proxies and no customer-side agent, the honest zero-extra-cost baseline is stable central server egress.** Direct VPS is the simplest baseline; WARP is a separate challenger/contingency, not silent failover.
6. **Per-account IPv6/source-IP separation is worth qualifying only if the existing VPS already provides stable free address space.** It would reduce simple IP sharing but would not change the datacenter ASN.
7. **Official-provider OAuth and unsupported-action fallback authentication are separate.** Vitreum needs a second durable server-side session/profile if it will execute Follow/Like/external Comment itself.
8. **The previous Headless rejection was not based on proven ban evidence.** Modern persistent Chrome deserves controlled requalification because the fallback surface is only a few actions.
9. **Do not use stealth/fingerprint randomization as the safety strategy.** Stability, continuity, low-density contextual actions, serialized writes and fail-closed handling are the safety strategy.
10. **Do not silently fail over an account between egress identities.**
11. **No private/browser approach can promise zero restriction risk.** Zero-risk means using only official APIs or not automating the unsupported action; automatic unsupported actions necessarily carry residual measured risk.

## 16. Internal evidence referenced

- `HANDOFF_CURRENT.md`
- `VITREUM_PHASE1D_FALLBACK_RESEARCH_2026-11-20.md`
- `VITREUM_PHASE1E_FALLBACK_LIVE_QUALIFICATION_2026-11-20.md`
- `VITREUM_PHASE1F_COMMUNITY_COACH_SPEC_2026-11-20.md`
- `D:\Developer\Repositories\vpn-compat-zapret-lab\HANDOFF_WARP_MASQUE_CROSS_MACHINE_2026-11-20.md`
- `D:\Developer\Repositories\vpn-compat-zapret-lab\evidence\WARP_MASQUE_LIVE_ACCEPTANCE_2026-11-20.md`

## 17. External primary references

Cloudflare:
- https://developers.cloudflare.com/tunnel/
- https://developers.cloudflare.com/cloudflare-one/networks/connectivity-options/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/dedicated-egress-ips/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/egress-cloudflared/

Chrome / Playwright:
- https://developer.chrome.com/docs/automation-and-testing/headless/
- https://playwright.dev/docs/browsers
- https://playwright.dev/docs/api/class-browsertype

Xray:
- https://xtls.github.io/en/config/routing.html
- https://xtls.github.io/en/config/reverse.html
- https://xtls.github.io/en/config/outbounds/masque.html

Meta / Instagram policy context:
- https://about.fb.com/news/2020/06/automation-software-lawsuits/
