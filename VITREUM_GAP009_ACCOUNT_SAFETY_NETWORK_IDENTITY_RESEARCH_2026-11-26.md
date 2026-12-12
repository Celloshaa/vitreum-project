# Vitreum GAP-009 — Account Safety, Network Identity, IP Management Research

Date: 2026-11-26
Status: Research decision record. **Do not execute from this document without a new owner instruction.**

## Executive conclusion

No unofficial Instagram actuator can be guaranteed challenge-free, restriction-free, or ban-proof.

The engineering objective is narrower:

> minimize avoidable device/session/network churn, preserve per-account identity continuity, execute only low-volume owner-authorized commands, detect restriction signals early, and fail closed rather than bypassing controls.

## Network identity finding: ordinary WARP is not per-account identity

Cloudflare documents default Cloudflare One/WARP egress as shared source IP space across Zero Trust accounts.

Therefore:

- ordinary WARP is not a unique stable account IP;
- it should not be treated as the network identity of an Instagram account;
- dedicated egress is a separate enterprise capability;
- source-IP anchoring can route traffic through an external egress, but that external egress remains the actual account identity source.

References:

- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/
- https://developers.cloudflare.com/cloudflare-one/traffic-controls/egress-policies/egress-cloudflared/

## Initial QA network hypothesis

For each fallback-enabled QA account, bind:

```text
Account identity
 + persistent Android/browser/mobile state
 + stable route ID
 + expected egress IP / ASN / country
```

Initial route candidate:

> one stable dedicated static ISP/SOCKS5 route per account.

Properties:

- no routine IP rotation;
- same account returns through the same intended route after stop/start;
- country/region remains consistent;
- route health is testable without Instagram;
- route failure pauses account work;
- no silent direct fallback;
- no silent WARP/shared-egress fallback;
- no automatic country switch;
- route migration is explicit and audited.

This is a QA hypothesis, not proof that static ISP egress prevents Instagram enforcement.

## Public cost references to recheck before any purchase

Decodo has publicly listed dedicated static ISP packages with per-IP monthly pricing and HTTP(S)/SOCKS5 support.

References:

- https://decodo.com/proxies/isp-proxies/pricing
- https://decodo.com/decodo-quick-start-guide/isp-proxies

IPRoyal also documents ISP proxies as per-IP/static for the plan duration with HTTP/HTTPS and SOCKS5 support.

References:

- https://help.iproyal.com/en/articles/7955587-how-to-use-isp-proxies
- https://help.iproyal.com/en/articles/7222111-what-is-the-difference-between-isp-and-residential-proxies

No proxy purchase is authorized by this document.

## Network enforcement candidates

### redroid built-in proxy/network controls

Useful for basic per-instance static proxy configuration, but insufficient by itself as proof against leakage.

Reference:
https://github.com/remote-android/redroid-doc

### tun2proxy

TUN -> SOCKS/HTTP building block for forcing traffic through a selected upstream route.

Reference:
https://github.com/tun2proxy/tun2proxy

### Android VpnService / ProxyDroid pattern

Possible Android-local enforcement model, though host/network-namespace enforcement may be easier to verify independently.

Reference:
https://github.com/madeye/proxydroid

### Xenoid

High-value reference because its public design uses persistent redroid instances and fail-closed proxy/quarantine behavior.

Reference:
https://github.com/Umiade/xenoid

### Per-account network namespace + tun2socks sidecar

The `android-cloud-phones` project is a useful design reference:

```text
account-net  -> tun2socks sidecar / network namespace
account      -> Android runtime joins that namespace
```

Important invariants to reproduce independently:

- proxy route established before Android task;
- no direct egress on proxy failure;
- distinct per-account route identity;
- persistent Android data;
- watchdog/health visibility.

Reference:
https://github.com/Yklein888/android-cloud-phones

## Generic proxy-pool managers: useful telemetry, unsafe default behavior

Representative projects reviewed:

- Harbor / proxy-manager-lite:
  https://github.com/maikama8/proxy-manager-lite
- EasyProxies:
  https://github.com/lieyanc/EasyProxies
- proxyhive:
  https://github.com/divinedev111/proxyhive

Useful concepts:

- route connectivity checks;
- latency/health telemetry;
- geographic metadata;
- dashboards;
- stable route IDs;
- backoff.

Wrong default for account identity:

```text
proxy failed
  -> automatically pick another proxy
  -> continue Instagram action
```

Vitreum rule:

```text
route failed
  -> NETWORK_UNHEALTHY / QUARANTINED
  -> no Instagram action
  -> operator-controlled recovery
```

## Gitee ecosystem findings

Gitee results confirm established Chinese patterns around Android group-control, ADB/RPA, VpnService and tun2socks, but none reviewed in this pass displaced the stronger active candidates above.

Examples:

- https://gitee.com/lqinggang/psiphon-tunnel-core/blob/v0.0.6-alpha/AndroidApp/README.md
- https://gitee.com/ErBaiWangShiang/redsocks/blob/master/README.md
- https://gitee.com/shenxueyuan/projects
- https://gitee.com/xiao-azhang/projects

Treat these as ecosystem evidence/design references, not preferred production dependencies.

## Account-safety state machine

Challenge/restriction handling should be a state transition, not a bypass workflow:

```text
HEALTHY
  |
  v
warning / login-required / checkpoint / action restriction /
unexpected identity / ambiguous mutation / route mismatch
  |
  v
PAUSED / QUARANTINED
  |
  v
operator or customer recovery when appropriate
  |
  v
validation
  |
  v
HEALTHY
```

Forbidden recovery behaviors:

- repeated login loops;
- automatic proxy rotation after an Instagram restriction;
- automatic country changes;
- direct-route fallback;
- model-generated workaround;
- repeated write attempts after ambiguous result.

## Safety qualification must be longitudinal

A one-off successful Follow/Like/Comment proves only functional correctness.

Longitudinal qualification must observe:

- session aging;
- repeated stop/start;
- runtime/app updates;
- stable route continuity;
- low-volume normal action batches;
- natural warnings/restrictions/challenges;
- recovery burden;
- whether customer reauthentication becomes routine.

Do not intentionally provoke a security challenge.

## Binding distinction

**Identity isolation per account does not imply dedicated always-on compute per account.**

The desired model to validate remains:

```text
many persistent account identities/states
             |
             v
       shared scheduler
             |
      1-2 active runtime slots
```

Network identity remains account-bound even when compute slots are shared.
