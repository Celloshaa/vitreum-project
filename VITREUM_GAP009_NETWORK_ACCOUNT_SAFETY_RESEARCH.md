# Vitreum GAP-009 — Network / IP / Session Identity / Account-Safety Research

Date: 2026-11-26
Status: research evidence for GAP-009 only; no claim that any network topology prevents Instagram restrictions.

**2026-11-29 live evidence authority:** `VITREUM_GAP009_BROWSER_NETWORK_ACCEPTANCE_INCIDENT_2026-11-29.md` records the real Developer Browser `1x1` / Instagram `wd=168x1` defect, the `vitreum_1` HTTP 429 `feedback_required` incident, exact direct/WARP/Psiphon measurements, and the Mysterium feasibility/reliability qualification. Use that dated dossier for current measured runtime evidence; this document remains the architecture/network-policy research authority.

## 1. Question

For a self-hosted fallback serving roughly 10 customer Instagram accounts, can Vitreum share compute while preserving a stable, account-scoped network identity at low cost?

The evidence supports separating:
- shared compute/workers;
- durable account session/device state;
- durable account network route.

The network route is part of the account's execution state and must not be casually rotated.

## 2. Cloudflare WARP: what it actually provides

Official sources:
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/dedicated-egress-ips/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/egress-cloudflared/
- https://developers.cloudflare.com/cloudflare-one/networks/connectivity-options/

Current 2026-11-29 re-check also used Cloudflare's WARP FAQ/modes documentation and its mirrored `cloudflare/cloudflare-docs` GitHub source. Those sources explicitly state that WARP replaces the original source address with a **Cloudflare IP**, routes tunneled traffic through Cloudflare's global network, is not designed to provide anonymity, and is not intended to let a client pretend to originate from another country.
### Finding

Default Cloudflare Zero Trust/WARP egress is NOT a dedicated per-account Internet identity.

Cloudflare documents that default WARP/Zero Trust egress uses Cloudflare source addresses/ranges and normally exits from Cloudflare infrastructure. Therefore WARP may hide the VPS's literal origin IP, but it does **not** transform a datacenter server into a residential/consumer ISP network identity.

Cloudflare dedicated egress IPs are static/exclusive, but they are an add-on to Zero Trust Enterprise plans and are either Cloudflare-provided addresses or BYOIP. They solve stability/allowlisting, not residential-ISP classification.

Cloudflare source-IP anchoring can route traffic through a Cloudflare Tunnel to an external endpoint/network whose egress IP we already control. That can preserve the external endpoint's real public egress IP, including an ISP/office/home connection if such an endpoint legitimately exists; Cloudflare is only the transport/control layer and does not synthesize that network identity.

### Disposition

WARP alone: REJECT as the account-identity or "residentialization" answer.
WARP + external anchored egress: technically usable as a routing/control layer when Vitreum already owns/controls the actual egress endpoint, but the public network identity comes from that endpoint/ISP, not Cloudflare.
Do not define the Browser qualification target as "make Instagram unable to tell this is a server" or as bypassing anti-abuse detection. The measurable target is a legitimate, stable, coherent profile + network identity with minimal unexpected changes, hard-stop behavior on challenge/restriction, and no proxy/network rotation as a reaction to account signals.
This supersedes any prior informal assumption that ordinary WARP itself gives each customer a suitable stable Instagram IP or makes VPS traffic look like ordinary residential access.

## 3. Comparable-product evidence: Unipile

Primary public docs:
- https://developer.unipile.com/docs/connect-accounts
- https://developer.unipile.com/v2.0/docs/proxies
- https://developer.unipile.com/v2.0/docs/manage-provider-accounts
- https://developer.unipile.com/v2.0/reference/getaccount

Unipile is relevant as a public comparable multi-account SaaS, not as a provider Vitreum intends to buy.

### Documented pattern

Unipile states that some providers monitor IP reuse and that too many accounts originating from the same server IP can trigger security measures. Its connection documentation says it assigns account proxies for sensitive providers; Instagram is explicitly in the protected-provider list.

The public proxy documentation exposes:
- account-level automatic proxy protection for Instagram;
- custom proxy per account;
- preferred/configured proxy country;
- current proxy country;
- option to disable country fallback;
- service-interruption behavior when the configured country has no available proxy rather than silently switching countries;
- proxy-related error state/webhook.

An earlier/current connection-method page explicitly describes these as fixed proxies assigned to accounts. The newer v2 docs describe account-scoped automatic proxies that may be replaced when unavailable, with country controls.

### Important limitation

Unipile's public marketing page also makes stronger claims such as invisibility/undetectability. Those are vendor marketing claims and are NOT accepted here as proof. The useful evidence is the documented operational architecture: account-scoped proxying, location affinity, custom-proxy support and explicit proxy-failure state.

### Architecture lesson for Vitreum

A credible comparable product uses shared server infrastructure while separating sensitive provider accounts at the network-route layer. This supports testing the same structural pattern for Vitreum:

```text
shared worker pool
  -> account execution lease
  -> account A saved session/device state
  -> account A pinned proxy/egress
  -> Instagram

same worker later
  -> account B saved session/device state
  -> account B pinned proxy/egress
  -> Instagram
```

It does not support sharing one mutable network identity across all accounts.

## 4. Network candidates

### A. Direct production-server datacenter IP

Cost: effectively included in the VPS/server cost.

Identity properties:
- stable if the VPS public IP is stable;
- all fallback accounts share the same source IP;
- datacenter ASN/geography is tied to the server rather than each customer.

Evidence/uncertainty:
- Unipile explicitly identifies many sensitive accounts sharing a server IP as a reason for account-scoped proxying.
- No Meta primary source reviewed here quantifies a safe number of Instagram accounts per datacenter IP.

Disposition: do not select as the default 10-account topology without controlled QA. It is cheapest but fails the strongest account-isolation objective.

### B. Default Cloudflare WARP egress

Cost: Cloudflare currently publishes a Zero Trust Free plan at $0 for teams under 50 users and a pay-as-you-go plan at $7/user/month; this does not change the identity finding because default egress remains shared. Dedicated egress is an Enterprise add-on with custom pricing.

Identity properties:
- official Cloudflare docs say default source IP ranges are shared across Zero Trust accounts;
- exits through Cloudflare infrastructure;
- not a dedicated per-account static address.

Disposition: reject as primary account identity.

### C. Cloudflare dedicated egress IP

Identity properties:
- static and exclusive to the Cloudflare account;
- tied to Cloudflare data-center locations.

Commercial constraint:
- Zero Trust Enterprise add-on;
- minimum two dedicated egress IPs provisioned;
- public self-service per-IP price was not found in the official docs.

Disposition: no current cost/identity advantage for a 10-customer fallback compared with direct dedicated ISP/static-residential proxies.

### D. Dedicated static ISP / static-residential proxy per account

This is the strongest current cost/safety candidate for controlled qualification.

Current public pricing examples:
- Decodo dedicated ISP/static residential: 10 IPs at $29/month ($2.90/IP), excluding VAT.
  https://decodo.com/proxies/isp-proxies/pricing
- IPRoyal static residential/ISP: 30-day pricing advertised from $2.70/IP; exact location/order terms vary.
  https://iproyal.com/static-residential-proxies/
- Webshare dedicated static residential: observed public package 20 dedicated IPs at $42/month ($2.10/IP).
  https://www.webshare.io/
- Oxylabs ISP: current public page advertises ISP pricing from about $1.50/IP but plan/minimum terms vary by tier.
  https://oxylabs.io/products/isp-proxies

Identity properties:
- a dedicated static ISP address can remain attached to one account for the subscription period;
- provider docs expose HTTP(S)/SOCKS5 support and location selection to varying degrees;
- dedicated products avoid intentionally sharing that exact proxy IP with another customer of the proxy vendor.

Cost envelope for 10 customers:
- a directly purchasable 10-IP dedicated ISP plan is currently about $29/month from Decodo;
- alternatives may have higher minimum bundles (for example 20 IPs/$42 on the observed Webshare dedicated static-residential offer);
- this keeps the network-isolation cost separate from compute and does not require one VPS/VM per account.

Important uncertainty:
- Static ISP/residential classification is not proof of Instagram account safety.
- No reviewed Meta source guarantees that a dedicated ISP proxy avoids challenges or restrictions.
- Vendor claims such as "no bans" are marketing and are not accepted as evidence.

Disposition: PRIMARY NETWORK CANDIDATE for private-mobile/browser/Android fallback QA because it combines per-account persistence, account separation and a low fixed monthly cost.

### E. Shared/static ISP or shared static-residential pool

Examples:
- Webshare static residential public plan starts at 20 IPs / $6 monthly but the cheapest class can be shared.
- Oxylabs' current ISP page describes sharing with up to a small number of users on some tiers.

Cost: very low.

Risk/uncertainty:
- Vitreum cannot control what unrelated users do from the same proxy IP.
- It weakens the account-isolation property we are specifically trying to establish.

Disposition: not the first safety baseline. Could be a later cost challenger after dedicated routing is qualified.

### F. Rotating residential with sticky sessions

Examples:
- Decodo residential PAYG around $4/GB; subscription examples start around $11.25 for 3 GB.
- Oxylabs residential current public pricing starts around $6/GB on the smallest credit tier.
- Providers document sticky sessions, but the IP is not equivalent to a dedicated month-long account identity.

Disposition: useful for data collection, not the preferred baseline for a logged-in Instagram account. Rotation is contrary to the desired stable-route principle; even sticky sessions can expire/change.

### G. Mobile proxies

Current pricing examples:
- Decodo rotating mobile: about $4/GB PAYG; small monthly bundle around $7.50 for 2 GB; sticky sessions are available but still pool-based.
  https://decodo.com/proxies/mobile
- IPRoyal dedicated mobile: current public 30-day offer starts around $130/month for one dedicated mobile proxy.
  https://iproyal.com/pricing/mobile-proxies/

10-customer cost implication:
- rotating mobile can be bandwidth-cheap but does not provide a permanently dedicated account IP;
- ten dedicated mobile proxies at the observed starting rate would be roughly $1,300/month before compute, which is disproportionate to the Phase-1 10-customer target unless live QA proves a necessary safety advantage.

Disposition: rotating mobile is a later challenger; dedicated mobile is not a default Phase-1 topology due fixed cost.

### H. Customer-origin egress

Identity property:
- traffic could originate from the customer's own network/device.

Product constraint:
- routine autonomous execution would then require an always-available customer-side gateway/device or a separately deployed connector.
- This violates the current product requirement that the customer not keep a browser/device online for routine actions.

Disposition: reject as primary production topology for GAP-009.

## 5. Account route lifecycle

The most defensible architecture to QA is account-pinned, not action-rotated:

```text
account_id
  -> encrypted Instagram session/device profile
  -> network_route_id
       -> proxy host/port/credential reference
       -> expected country/region
       -> observed egress IP
       -> route health
  -> execution lease
```

Rules proposed for QA:
1. Assign the account's intended route before its fallback session bootstrap where practical.
2. Reuse that route across normal actions and worker/server restarts.
3. Do not rotate IP because an Instagram action failed.
4. If the route fails, stop/pause the account rather than silently switch country/geography.
5. A deliberate route migration is an operator-controlled recovery event, separately audited and followed by non-write session validation before writes.
6. Any Instagram challenge/checkpoint/login-required/restriction signal hard-stops writes independent of proxy health.

Basis:
- Unipile documents strict country/no-fallback proxy behavior and proxy-specific service interruption.
- instagrapi maintainers recommend stable session/device/network identity and avoiding repeated login/IP churn.
- These are comparable-product and library-maintainer operational signals, not a Meta guarantee.

## 6. Geography and ASN

Strong evidence supports being deliberate about country/location, but the research does NOT establish a universal Instagram rule requiring the same ASN, ISP, city or carrier forever.

Practical QA hypothesis:
- choose a dedicated static route in a customer-appropriate country/region;
- keep its IP and ASN stable for that account where the product permits;
- avoid silent cross-country failover;
- measure actual challenge/restriction/session behavior.

Do not market or document this as an Instagram-required rule until Meta publishes such a requirement or controlled evidence establishes a relevant correlation.

## 7. Cost model for ~10 accounts

Network-only monthly examples, excluding the shared Vitreum server:

| Topology | Approx current public cost | Account-separated persistent IP? | Phase-1 disposition |
| --- | ---: | --- | --- |
| Direct VPS IP | $0 incremental | No; shared by all accounts | QA challenger only |
| Default WARP | low/plan-dependent | No | Reject as identity solution |
| CF dedicated egress | Enterprise add-on; public self-service price unavailable | Static to CF account, not naturally one/customer | Reject for current cost target |
| Dedicated ISP, 10 IP example | ~$29/mo | Yes | Primary candidate |
| Dedicated static residential, 20-IP minimum example | ~$42/mo | Yes | Primary/alternative candidate |
| Shared static ISP | ~$6–$30 depending bundle/provider | Not exclusive | Later cost challenger |
| Rotating residential | ~$4/GB PAYG example | No; sticky only | Not baseline |
| Rotating mobile | ~$4/GB PAYG example | No; sticky only | Later challenger |
| Dedicated mobile | ~$130/account/month starting example | Yes for subscription | Too expensive by default |

Prices are point-in-time public offers and must be rechecked before purchase.

## 8. RS3 conclusion

The current evidence does NOT justify WARP as the solution.

The architecture worth carrying into QA is:

```text
one modest shared Vitreum server
+ pooled/on-demand fallback workers
+ encrypted per-account session/device state
+ one account-pinned dedicated static ISP/static-residential route per customer
+ strict no-country-fallback / hard-stop semantics
```

Expected network cost for ten dedicated static ISP identities is currently in the low tens of USD per month from public self-service offers, not ten separate servers.

This is a research shortlist, not a safety guarantee. The next phases must compare private-mobile, persistent browser and official Android execution while holding the per-account route strategy constant wherever possible so that network changes do not confound actuator safety measurements.
