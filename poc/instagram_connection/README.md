# Instagram Connection PoC

Mode A uses Instagram's private/mobile surface through instagrapi. State under `.state/` is local PoC/runtime state and must not be committed.

## Mode A runtime architecture

Connection:
- one encrypted saved Instagram session per account;
- one encrypted immutable account profile per account;
- profile pins device settings, UUIDs, locale/timezone, proxy route and observed egress IP;
- password is never persisted;
- unexpected device/proxy/egress drift fails closed before Instagram I/O.

Events:
- Direct messages and Direct reactions: Instagram Realtime MQTT;
- account notifications: FBNS/realtime are event wake-up transports;
- Activity/news inbox: canonical reconciliation after an event/reconnect/startup catch-up;
- periodic high-frequency activity polling: disabled;
- future AI agent consumes the durable encrypted deduplicated event outbox.

Worker status should report:

```json
{
  "event_mode": "event_first",
  "periodic_activity_polling": false
}
```

## Per-account runtime configuration

Account key is the 20-character SHA-256-derived connection id already used by the PoC.

Optional account-specific network/identity seed variables:

```
INSTAGRAM_PROXY_<ACCOUNT_KEY>=socks5h://...
INSTAGRAM_LOCALE_<ACCOUNT_KEY>=en_US
INSTAGRAM_COUNTRY_<ACCOUNT_KEY>=US
INSTAGRAM_TIMEZONE_<ACCOUNT_KEY>=America/Chicago
INSTAGRAM_TIMEZONE_OFFSET_<ACCOUNT_KEY>=-18000
```

There is intentionally no shared/default proxy fallback. A proxy is only used when it is explicitly bound to that account with `INSTAGRAM_PROXY_<ACCOUNT_KEY>`.

Once a profile exists, its client identity is authoritative. Environment identity knobs are seed values for a brand-new profile and must not silently mutate an existing account.

## Current one-VPS topology

Today the available topology is:

```
main VPS
  -> account_1 pinned profile -> shared direct public egress
  -> account_2 pinned profile -> shared direct public egress
```

This is the best available topology with one public egress. The account profiles prevent accidental IP/device drift but cannot create distinct public source IPs from one upstream address.

Cloudflare Tunnel is used for ingress/public reachability. It does not by itself create a separate ordinary Internet egress identity for each Instagram account.

## Future per-account egress VPS

Supported target topology:

```
main application VPS
  -> account A proxy binding -> egress VPS A -> Instagram
  -> account B proxy binding -> egress VPS B -> Instagram
  -> account C proxy binding -> egress VPS C -> Instagram
```

Recommended egress node:
- small inexpensive VPS;
- authenticated HTTP CONNECT or SOCKS5/SOCKS5h proxy;
- ideally reachable only over WireGuard/private networking or firewall allowlisted to the main application host;
- stable public IP;
- no rotation during ordinary operation, login or challenge recovery.

instagrapi's HTTP calls and its Realtime MQTT/FBNS socket transports honor the same client proxy setting, so one account proxy binding can cover the whole Instagram connection.

### Explicit migration rule

Never auto-adopt a new proxy/IP.

To migrate an existing account:
1. pause the account and stop its watchers;
2. provision and test the new egress;
3. set `INSTAGRAM_PROXY_<ACCOUNT_KEY>`;
4. explicitly rebind only the network portion of the account profile;
5. keep the exact saved device/session identity;
6. reconnect;
7. if Instagram requests verification, complete it on the official Instagram surface and continue with the same new egress.

`AccountProfileStore.rebind_network()` / `rebind_account_network()` exist for this operator-only migration path.

## Account safety states

- `connected`: session validated and transports may run.
- `attention_required`: Instagram requires official verification; stop automation.
- `reconnect_required`: authenticated session is actually invalid.
- `temporarily_limited`: 429 / PleaseWaitFewMinutes / FeedbackRequired; stop affected automation.
- `degraded`: connection profile/network identity drift or other safety failure.
- `disconnected`: local session/profile/outbox state removed.

Do not convert challenge/rate-limit/network errors into repeated fresh logins.

## Authoritative Mode A status

See:

`MODE_A_PRODUCT_STATUS.md`
