# Vitreum — Deep Research: Server-Side Private Instagram Execution + Zero-Extra-Cost Network Architecture

Date: 2026-11-20  
Status: Research in progress. This document is the living research artifact for the current turn.

## 1. Product model — binding

Vitreum is a fully server-side SaaS, conceptually closer to Manychat than to a customer-operated bot.

Normal customer experience:

```text
customer
  -> connects Instagram to Vitreum
  -> Vitreum operates through the selected official provider
  -> Vitreum itself handles only the officially missing Community actions through a narrowly isolated fallback
```

The customer must not need to:

- run a local proxy/agent;
- keep a PC online;
- expose their ISP connection;
- configure a router/VPN;
- provide a residential egress node.

Official-provider OAuth/session and fallback authentication are separate. If Vitreum executes unsupported Follow/Like/external Comment itself, it requires a second durable server-side authenticated Instagram session/profile.

## 2. Current hard constraints

- Official provider remains first route for every supported capability.
- LIKE / COMMENT / FOLLOW remain required Community actions.
- Fallback is used only when the official provider cannot execute the action.
- No purchased residential/static proxy/IP as the default architecture.
- No one-VPS-per-account topology.
- Reuse the existing VPS and Cloudflare/Xray/WARP resources where practical.
- Minimize account challenge/restriction risk.
- No stealth/fingerprint-randomization strategy as the primary safety mechanism.
- Stable session/profile + stable egress binding + low-density contextual actions + serialized writes + fail-closed behavior remain the safety baseline.
- No claim of zero account risk is valid for actions outside the official API.

## 3. Current evidence before the new deep search

### 3.1 Existing private-mobile evidence

Historical Vitreum Mode A / instagrapi evidence already proved on authorized QA identities:

- durable saved-session reuse;
- passwordless session restore when trusted;
- Post/Reel/Story publishing;
- Like;
- external Comment;
- comment Like;
- DM send/read/reply/reaction;
- realtime Direct MQTT;
- activity reconciliation;
- encrypted session/event data;
- challenge/reconnect state handling.

The historical weakness was account trust/challenge behavior, not missing action coverage.

### 3.2 Existing network evidence

`vpn-compat-zapret-lab` has a live-proven path:

```text
existing VPS
  -> native Xray MASQUE/H2
  -> Cloudflare WARP
  -> Internet
```

It proved WARP-on egress and destination-visible Cloudflare IP.

Important limitation:

- WARP is Cloudflare network identity;
- it is not residential ISP identity;
- default/shared WARP egress is not a dedicated per-account static IP.

### 3.3 Current fully server-side candidate set

Under the no-new-IP-cost constraint, current candidates are:

1. private-mobile + direct VPS egress;
2. private-mobile + VPS -> WARP;
3. persistent Chrome + direct VPS;
4. persistent Chrome + VPS -> WARP;
5. any stable already-owned server IPv6/source-address pool only if it is actually proven available.

Do not assume an IPv6 prefix exists merely because WARP returned IPv6.

## 4. Research question for this turn

Find whether the broader open-source ecosystem has already solved some or all of this operational problem more professionally, especially in:

- GitHub;
- Gitee;
- GitCode / GitLink / other Chinese code-hosting ecosystems where indexed;
- Chinese-language engineering blogs/docs that point to maintained repositories;
- Xray/sing-box/Cloudflare WARP tooling;
- multi-account Instagram private-client/session orchestration;
- stable per-account network/source binding without paid residential proxy pools;
- worker/fleet management around instagrapi or equivalent private-mobile clients;
- approaches using IPv6, WARP accounts, MASQUE, SOCKS/HTTP egress, policy routing, network namespaces, containers, or source-address pinning.

The search must distinguish:

- generic proxy tools from Instagram-account-risk solutions;
- scraping/public-data tools from authenticated write executors;
- one-off scripts from production/fleet architecture;
- maintained projects from stale/abandoned repositories;
- claims from actual implementation details;
- network isolation from residential reputation;
- operational continuity from anti-detection theater.

## 5. Target architecture shape under investigation

```text
Community Coach
  -> CommunityDirective
  -> official capability check
      -> supported: official provider
      -> missing:
           Risk Governor
           -> per-account fallback lease
           -> encrypted persistent Instagram session/profile
           -> stable account-bound egress policy
           -> private-mobile OR persistent Chrome executor
           -> one requested action
           -> readback
           -> audit/outcome
```

Research should identify reusable components for:

- per-account durable session/profile vaulting;
- per-account serialized execution;
- stable outbound source binding;
- egress health and identity-drift detection;
- challenge/restriction normalization;
- fail-closed recovery;
- multi-account scheduling without quota spam;
- observability without leaking credentials.

## 6. Specific hypotheses to test

### H1 — VPS direct may be safer than WARP for continuity

Reason: one stable VPS IP/ASN/geography may be more predictable than shared Cloudflare egress. This is not yet proven.

### H2 — WARP may still improve some reputation/path properties

Reason: Cloudflare network egress may avoid direct VPS IP reputation, but route/IP stability and Instagram risk need evidence. This is not yet proven.

### H3 — Existing free IPv6 space could provide per-account source separation

Only relevant if the current VPS/provider already allocates stable IPv6 space at no extra charge. Even then, datacenter ASN remains unchanged.

### H4 — mature open-source projects may already implement account -> stable proxy/source mapping and session persistence

This is the primary GitHub/Gitee research target.

### H5 — Chinese networking projects may have mature WARP/Xray/source-routing primitives that are reusable

This may solve the network orchestration layer without solving Instagram policy/account reputation by itself.

## 7. Acceptance criteria for the research

A project/pattern is relevant only if it contributes materially to at least one of:

1. authenticated Instagram Follow/Like/Comment execution;
2. persistent private-mobile/web session continuity;
3. per-account egress/source binding;
4. network identity health monitoring;
5. challenge/restriction handling;
6. multi-account worker isolation;
7. zero/near-zero incremental network cost using existing infrastructure.

For each credible candidate record:

- repository/project;
- host (GitHub/Gitee/etc.);
- maintenance activity;
- license;
- language/runtime;
- exact relevant capability;
- network model;
- session model;
- whether it uses paid proxies;
- whether it genuinely changes source isolation;
- known risk/disclaimers;
- relevance to Vitreum;
- recommendation: reuse / adapt / reference-only / reject.

## 8. Current blockers / unknowns

- No proven free per-account residential/static egress exists.
- Existing VPS free IPv6 capacity has not been established.
- Headless vs private-mobile account-risk superiority is unproven.
- Direct VPS vs WARP account-risk superiority is unproven.
- No unsupported automation path can be represented as zero-risk.

## 9. Research log

### 2026-11-20 — baseline freeze

This document was created before the requested broad internet/GitHub/Gitee research. Findings from the external search will be appended below and then promoted into the current handoff only when evidence supports them.

## 10. Deep-search coverage and evidence — 2026-11-20

The requested broad search covered:

- GitHub repositories and current project documentation;
- Gitee Chinese-language repositories and mirrors;
- GitCode-indexed Chinese engineering material where discoverable;
- Cloudflare current WARP / Cloudflare One documentation;
- Instagram-specific multi-account/session implementations;
- WARP multi-instance, MASQUE, SOCKS, Xray and enterprise egress-routing projects.

The search did **not** find a single mature open-source repository that safely solves the entire Vitreum problem end-to-end:

```text
Instagram private session
+ Follow/Like/Comment writes
+ multi-account fleet
+ stable free per-account egress
+ low challenge/restriction incidence
+ commercial SaaS operations
```

Instead, the strongest solution is compositional: use separate proven components for Instagram session execution, account/session leasing, and deterministic network egress.

## 11. Instagram/session-fleet projects

### 11.1 hpagni/instagram-automation-platform — architecture reference

Repository:
- https://github.com/hpagni/instagram-automation-platform

Relevant design:

- per-account isolated browser/session;
- per-account proxy binding;
- durable work queue;
- per-session mutex / serialization;
- worker resource backpressure;
- monitoring and worker-fleet management.

This is close to the professional fleet architecture Vitreum needs.

Limitation:

- Instagram-specific operational/private logic is intentionally not the reusable solution here;
- it still assumes an external proxy pool and does not solve zero-cost egress reputation.

Disposition: **REFERENCE / architecture pattern**, not a drop-in executor.

### 11.2 2358841593-cell/ins--collector-ultimate — strongest Chinese-language Instagram fleet reference

Repository:
- https://github.com/2358841593-cell/ins--collector-ultimate

Important current design documented in Chinese:

- production path is Playwright browser, not instagrapi;
- one independent persistent Chrome profile per Instagram account;
- sticky proxy session per account processing block;
- account/profile resource leases;
- health/cooldown state;
- serialized profile usage;
- typed error and proxy/network distinction;
- scheduler isolation;
- durable cooldown and account health concepts.

Its legacy `AccountPool` used instagrapi concepts including:

- warm session;
- one-time cold login;
- persistent cooldown;
- request/account rotation;
- block/challenge handling.

The project explicitly says those legacy concepts are useful but the old implementation should not simply be re-enabled.

For Vitreum, the most reusable concepts are:

```text
AccountBinding
  -> persistent session/profile
  -> account lease
  -> egress lease
  -> health state
  -> cooldown
  -> typed failure
  -> no concurrent use of same identity
```

Important difference:

- this repository is primarily discovery/scraping rather than customer-owned Community writes;
- its sticky proxy design assumes a proxy supplier;
- its rotation policy is not suitable for Vitreum's long-lived identity continuity without modification.

Disposition: **HIGH-VALUE REFERENCE**, especially for Chinese ecosystem account/profile/lease design.

### 11.3 instagrapi — current private-mobile executor baseline

Repository:
- https://github.com/subzeroid/instagrapi

Current best-practice evidence remains aligned with Vitreum:

- persist session/device state;
- reuse trusted sessions rather than repeatedly password-login;
- stable proxy/IP per account whenever possible;
- avoid changing city/country/ASN during ordinary operation or recovery;
- normalize challenge / feedback / wait / login-required conditions;
- observe account, proxy and action-specific failures.

Recent transport improvements such as HTTP/2 do not remove Instagram account restrictions.

A useful bootstrap pattern also exists conceptually: a browser-authenticated session can be used to establish/recover a private-client session, but that must remain a controlled authenticated-session process, not a retry/rotation trick.

Disposition: **PRIMARY PRIVATE-MOBILE EXECUTOR CANDIDATE** because Vitreum already has historical live evidence.

### 11.4 molkex/instagram-private-api and newer private-mobile implementations

Repository:
- https://github.com/molkex/instagram-private-api

Current public surface includes Android/iOS-style private protocol support and required writes such as Follow/Unfollow, Like and Comment.

It is useful as a transport/protocol challenger but there is no evidence that it removes the underlying account-trust / IP / device / action-pattern risk.

Disposition: **SECONDARY CHALLENGER**, not selected by novelty alone.

## 12. WARP multi-instance / zero-extra-cost egress projects

### 12.1 Micolaabdi/multi-warp — strongest match to the remembered “professional” WARP pool pattern

Repository:
- https://github.com/Micolaabdi/multi-warp
- License: MIT.

Architecture:

```text
warp-n1 -> local SOCKS :40001 -> independent persisted WARP registration
warp-n2 -> local SOCKS :40002 -> independent persisted WARP registration
...
warp-nN -> local SOCKS :4000N -> independent persisted WARP registration
```

Each node has:

- its own WARP data volume / registration state;
- a separate localhost SOCKS port;
- health checking;
- observed exit-IP reporting;
- `warp=on` validation;
- exportable local proxy endpoints.

The project reports practical single-host scale of roughly 10–15 healthy exits; larger counts become increasingly unreliable and Cloudflare may reuse egress IPs.

Critical caveat:

> a separate WARP registration is **not** a guarantee of a unique or static public egress IP.

The project's default behavior includes recreating nodes to seek unique exits. **Vitreum must not adopt that behavior for an established Instagram account.**

For Vitreum the useful adaptation is:

```text
Instagram account A
  -> fixed local SOCKS :40001
  -> persistent WARP node 1

Instagram account B
  -> fixed local SOCKS :40002
  -> persistent WARP node 2
```

and then:

- never round-robin an account;
- never recreate a WARP identity merely to get a new IP while the Instagram session is healthy;
- if egress identity drifts, mark `NETWORK_IDENTITY_DRIFT` and stop/observe rather than silently switching;
- record the observed external IP/ASN/colo as health state.

Disposition: **HIGH-VALUE QUALIFICATION CANDIDATE** for zero-extra-cost account-bound WARP process isolation, but not a dedicated-IP guarantee and not residential.

This is one of the strongest matches found to the user's memory of a professional project using Cloudflare/WARP to create multiple server-side egresses.

### 12.2 cmj2002/warp-docker — underlying WARP container primitive

Repository:
- https://github.com/cmj2002/warp-docker

Capabilities:

- official Cloudflare WARP client inside Docker;
- persistent WARP client data volume;
- HTTP/SOCKS proxy mode through GOST;
- health checks;
- optional NAT gateway mode;
- current docs include MASQUE and Zero Trust paths.

This is the underlying container primitive used by multi-warp.

Disposition: **REUSABLE PRIMITIVE / inspect exact license before shipping dependency**. Prefer pinning/building our own image rather than blindly trusting latest mutable images.

### 12.3 akumaginkou/warp-masque — MASQUE pool

Repository:
- https://github.com/akumaginkou/warp-masque
- License: MIT.

Capabilities:

- WARP over MASQUE/HTTP3;
- HTTP/2 fallback;
- persistent WARP account config;
- SOCKS5/HTTP proxy;
- TUN mode;
- multiple independent WARP accounts;
- per-worker local proxy ports;
- HAProxy health/metrics.

Its default pool behavior is:

- round-robin per new connection;
- automatic failover;
- optional timed identity rotation.

Those defaults are **wrong for Vitreum account continuity**. A browser or private-client session could traverse different WARP workers over different connections, which is precisely what we want to avoid.

The reusable pattern is a single fixed worker or explicitly addressed worker port per account, not the pooled HAProxy listener.

Also, the project explicitly states:

- egress IP is not WARP account identity;
- multiple WARP accounts can surface from the same Cloudflare egress IP.

Disposition: **REFERENCE / MASQUE challenger**. Because `vpn-compat-zapret-lab` already live-proved native Xray MASQUE/H2 -> WARP, adopting another MASQUE stack is unnecessary unless it materially improves per-account process isolation/observability.

### 12.4 Chinese WARP / Xray ecosystem

Relevant projects/sources found include:

- Gitee `fjqingyou/warp.sh`;
- `fscarmen/warp-sh`;
- `yonggekkk/warp-yg`;
- `yonggekkk/argosbx`;
- `juerson/cfwarp-converter`;
- `callacat/warp-go`;
- Gitee mirrors/scripts around WireProxy / wgcf / WARP SOCKS.

These provide useful primitives:

- WARP official-client proxy mode;
- WireGuard/WARP IPv4/IPv6 routing;
- selective fwmark/interface routing;
- Xray/sing-box WARP outbound generation;
- MASQUE/WireGuard configuration conversion;
- multiple WARP configuration support.

However, much of this ecosystem is optimized for:

- bypass/circumvention;
- unlocking services;
- changing WARP IP;
- geo routing;
- personal VPS networking.

The "change/refresh IP" functionality is **not** suitable as an Instagram safety strategy.

Disposition: **NETWORK PRIMITIVES ONLY**, not account-risk solutions.

## 13. Chinese enterprise egress gateway finding — ByteDance G3 / VEY

### 13.1 ByteDance G3

Gitee:
- https://gitee.com/ByteDance/g3
GitHub:
- https://github.com/bytedance/g3

G3 has unusually relevant production proxy primitives:

- fixed outbound source-IP binding (`DirectFixed.bind_ip`);
- dynamic source binding (`DirectFloat`);
- proxy chaining;
- HTTP/SOCKS5 ingress;
- per-user policy and rate limiting;
- logging/monitoring by egress and user;
- dynamic next-hop proxy selection;
- next-hop address derived from authenticated username parameters;
- dynamic proxy publication.

G3 is now maintenance-oriented; its creator directs new development toward VEY.

### 13.2 VEY — active successor

Repository:
- https://github.com/VEY-OSS/vey
- License: Apache-2.0.

VEY is the active successor/fork by the G3 creator and provides a production-oriented general proxy layer:

- HTTP/SOCKS forward proxy;
- proxy chaining;
- multiple egress-route selection methods;
- fixed and dynamic source-IP binding;
- per-user ACL/rate-limit/policy;
- detailed egress/user metrics;
- graceful reload and operational tooling.

This can solve an important Vitreum problem cleanly:

```text
instagrapi / browser worker
  -> one stable local VEY endpoint / authenticated account identity
  -> VEY policy maps account to one fixed egress target:
       - DIRECT_VPS
       - WARP_NODE_01 SOCKS
       - WARP_NODE_02 SOCKS
       - proven bound server source IP
  -> Internet
```

The executor no longer owns ad-hoc proxy selection. The egress gateway becomes the single policy/observability layer.

For Vitreum, failover/load-balancing features must be constrained:

- no transparent egress switch for an Instagram account;
- egress unavailability => fail closed / cooldown;
- a route change requires explicit health/risk transition, not ordinary retry.

Disposition: **STRONG REUSE CANDIDATE for egress policy gateway** if its operational overhead is justified. It does not create good IPs; it creates deterministic mapping and observability over the egresses we actually have.

## 14. Cloudflare official facts that constrain the design

Current Cloudflare documentation establishes:

1. WARP supports application-level local SOCKS/HTTP proxy mode.
2. Modern WARP traffic uses MASQUE.
3. WARP is not an anonymity service and is not intended to make a client appear to be in a different country.
4. Default Cloudflare/Zero Trust egress uses shared Cloudflare source space; dedicated egress IPs are a paid/Enterprise feature.
5. WARP registrations have persistent identity/configuration concepts, but a registration identity is not a promise of a dedicated public IP.

Therefore:

```text
multiple WARP identities != multiple guaranteed static public IPs
```

and:

```text
WARP != residential proxy
```

This is the central limit of the zero-extra-cost strategy.

Cloudflare terms also prohibit attempts to exceed/circumvent service limitations. Community projects such as multi-warp explicitly state that Cloudflare WARP Terms apply. A multi-registration server fleet should therefore be treated as a **legal/product-support prerequisite requiring explicit terms review**, not as an assumed supported commercial pattern.

## 15. Gitee / Chinese-repository conclusion

The Gitee/GitCode search did **not** reveal a clearly superior ready-made Instagram private-write SaaS stack.

The useful Chinese ecosystem findings separate into two classes:

### Instagram/account orchestration

The strongest current Chinese-language example found is `ins--collector-ultimate` on GitHub, with detailed account/profile/lease/sticky-proxy health design.

### Network/egress engineering

The strongest reusable engineering is in:

- ByteDance G3 on Gitee/GitHub;
- its active successor VEY;
- WARP/Xray/sing-box scripts and proxy-mode tooling.

Thus the Chinese ecosystem contributes more to **egress routing and account-resource orchestration** than to a finished commercial Instagram Follow/Like/Comment executor.

Old Gitee instagrapi mirrors are not meaningful alternatives to current upstream instagrapi.

## 16. Most promising composite architecture found

The strongest self-hosted architecture to **qualify**, not yet deploy, is:

```text
Community Coach
  -> CommunityDirective
  -> OfficialRouteResolver
       -> Zernio when supported
       -> PRIVATE_LIMITED_FALLBACK when missing
            |
            v
      FallbackAccountBinding
        - encrypted private-mobile session
        - pinned device/profile
        - risk state
        - egress_binding_id
            |
            v
      per-account serialized worker
            |
            v
      instagrapi first
      (persistent Chrome as challenger)
            |
            v
      deterministic egress gateway
      (simple internal mapping first; VEY if needed)
            |
            +--> DIRECT_VPS control route
            |
            +--> WARP_NODE_01 SOCKS
            +--> WARP_NODE_02 SOCKS
            +--> ...
            |
            v
      Instagram
```

### Account-to-WARP binding rule

If multi-WARP is tested:

```text
account_id -> one WARP node / local SOCKS port
```

must be durable.

It must **not** be:

```text
account_id -> round robin pool
```

or:

```text
on error -> next WARP IP
```

### Health state required

Persist at least:

- WARP registration/node id;
- local SOCKS endpoint;
- observed external IPv4/IPv6;
- ASN/provider;
- Cloudflare colo if available;
- last network-health check;
- last Instagram validation;
- last successful write;
- last challenge/restriction;
- identity-drift flag;
- cooldown/quarantine state.

If observed egress changes unexpectedly:

```text
NETWORK_IDENTITY_DRIFT
  -> stop unsupported writes
  -> re-evaluate session/account health
  -> do not auto-rotate
```

## 17. What should NOT be copied from the found projects

Do not copy these patterns into Vitreum:

- per-request proxy rotation;
- round-robin WARP pool for one Instagram account;
- timed WARP identity rotation;
- automatic WARP node recreation just to get a unique IP after the account has been bound;
- automatic failover to another exit during challenge/restriction;
- browser fingerprint randomization/stealth as the safety foundation;
- bulk account quotas designed to maximize actions;
- proxy-pool assumptions that hide shared Cloudflare egress behind a "unique account" label.

These are useful for scraping/unlocking workloads but conflict with long-lived authenticated account continuity.

## 18. Revised hypotheses after deep search

### H1 — instagrapi + fixed WARP node is technically plausible

**Supported as a qualification hypothesis.**

The components exist:

- instagrapi supports an account proxy;
- WARP can expose local SOCKS;
- multi-warp can create independent persistent WARP registrations and ports;
- account/session binding can persist the selected local port.

But public egress stability/uniqueness is not guaranteed.

### H2 — multiple WARP registrations may reduce simple single-IP concentration

**Plausible but not guaranteed.**

multi-warp reports multiple observed exits in practice, but also documents overlapping Cloudflare egress and diminishing reliability at larger node counts.

This is not equivalent to one dedicated IP/account.

### H3 — WARP is not automatically safer than direct VPS

**Still open and must be measured.**

Direct VPS has:

- one stable IP;
- one stable ASN/geography;
- simple continuity.

WARP has:

- shared Cloudflare ASN/egress;
- potentially different observed exits;
- an extra transport/identity layer.

The correct Phase 1E comparison must include direct VPS as control.

### H4 — VEY/G3-style deterministic egress mapping is more important than a proxy pool

**Supported.**

The product needs a durable mapping and fail-closed state machine more than it needs route variety.

A simple internal implementation may be enough for Phase 1. VEY becomes attractive if we need mature per-user routing, chaining, metrics and multiple source-IP/outbound types.

### H5 — the user's remembered repository may be a multi-WARP/farm project

**Plausible, not proven.**

`Micolaabdi/multi-warp`, `warp-masque`, and the Chinese WARP/Xray ecosystem closely match the description of a professional repository using Cloudflare/WARP to create multiple local egress proxies without buying residential IPs.

No evidence allows identifying the exact repository the user remembers.

## 19. Phase-1 qualification recommendation after research

Do **not** deploy a 50/100-account WARP pool yet.

Perform the smallest high-information experiment:

### Gate 0 — Cloudflare/product-terms review

Before treating multi-WARP registrations as a commercial production primitive, verify the applicable Cloudflare terms and supported-use boundary. Do not interpret technical ability to register multiple WARP clients as commercial-product authorization.

### Gate 1 — no-Instagram network experiment

On the existing VPS:

- preserve existing direct path;
- preserve existing proven Xray MASQUE/WARP path;
- create a small isolated multi-WARP test, e.g. 2–3 persistent nodes;
- no rotation;
- no uniqueness-recreate loop after initial setup;
- bind localhost only;
- record each node's observed external IP/IPv6/ASN/colo over time;
- restart containers/VPS and verify whether the same persisted registration returns to the same or different public egress.

This directly measures whether WARP identity persistence produces useful egress continuity for our environment.

### Gate 2 — egress binding layer

Implement/qualify:

```text
account_binding -> DIRECT_VPS or WARP_NODE_N
```

with fail-closed behavior.

A minimal internal router is preferable initially. Evaluate VEY only if multiple outbound classes/metrics/policy justify the dependency.

### Gate 3 — private session bootstrap

For one authorized QA account only:

- recover or create the durable fallback session via secure hosted login/2FA;
- encrypt reusable session/profile;
- never store plaintext password after bootstrap;
- bind session/device to exactly one qualified egress;
- restart worker and validate session reuse before any write.

### Gate 4 — minimal action proof

Execute exactly one still-required official-gap action and read it back.

Stop immediately on:

- challenge;
- feedback/action restriction;
- login requirement;
- network identity drift;
- ambiguous mutation state.

### Gate 5 — observation

Measure session longevity, egress drift and challenge incidence before adding another account.

## 20. Current research decision

Deep search changes the implementation direction, but does **not** prove a ban-safe solution.

### Promote for controlled qualification

1. **instagrapi / existing hardened private-mobile Mode A** as the first executor.
2. **Direct VPS** as control egress.
3. **Small persistent multi-WARP node set** as a zero-extra-cost egress challenger.
4. **Durable account -> fixed egress binding**, never round-robin.
5. **VEY-style egress policy architecture** as the mature reference; adopt VEY only if the simpler internal binding layer becomes insufficient.
6. **Persistent Chrome** remains the executor challenger after the private-mobile baseline.

### Reject as default behavior

- WARP round-robin;
- timed WARP rotation;
- automatic unique-IP recreation;
- automatic network failover;
- unbounded multi-account WARP scaling;
- treating Cloudflare egress as residential/static.

### Remaining hard truth

The research found a credible zero-extra-cost way to create **multiple isolated WARP client identities and local SOCKS egress paths**, but it did **not** find a free mechanism that guarantees one stable, unique, residential public IP per Instagram account.

The value of the multi-WARP approach is therefore:

- process/registration isolation;
- possible distribution across Cloudflare exits;
- independent health state;
- zero incremental proxy purchase;

not:

- guaranteed dedicated IP;
- residential reputation;
- zero ban risk.

