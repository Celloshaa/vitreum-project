# Mode A — Private Instagram Connection: Product Status and Capability Matrix

Status date: 2026-09-28
Scope: Mode A only (Instagram private/mobile API via instagrapi)
Repository: /root/goose-video-studio
PoC: poc/instagram_connection/

## 1. Executive status

Mode A has proven the core admin capabilities needed for a commercial Instagram-admin product:

- durable account connection with saved session reuse;
- passwordless restore after backend restart;
- split challenge / 2FA flow without restarting password login;
- post, Reel and Story publishing;
- media and Story likes;
- comments, threaded replies and comment likes;
- bidirectional Direct messages;
- Direct reactions;
- low-latency Direct ingestion through Instagram Realtime MQTT;
- account activity ingestion for comments, replies, likes and follow activity;
- durable deduplicated event outbox suitable for a future agent consumer;
- encryption at rest for reusable Instagram sessions and event payloads;
- explicit customer-facing states for Connected, Needs verification, Reconnect required, Temporarily paused and Disconnected.

Mode A is technically capable, but private Instagram API automation remains operationally fragile. The primary commercial risk is account trust/challenge behavior, not missing API primitives.

Current live status:
- account_2: saved session healthy and connected.
- account_1: saved session currently returns Instagram AccountSuspended/challenge_required and is intentionally paused. No fresh login or retry loop has been started.
- This is treated as a normal recoverable product state: Needs verification. The user should complete the checkpoint in the official Instagram app/web, after which the same saved session/device/network identity must be reused.

## 2. Proven capability matrix

Legend:
- PROVEN: exercised live against the two real test accounts and read back from Instagram.
- PROVEN/RECONCILED: event observed through the activity reconciliation source rather than a guaranteed push transport.
- PARTIAL: transport/API exists, but delivery semantics are not yet sufficiently proven for production.
- OPEN: not yet live-confirmed.

| Capability | Status | Evidence / production meaning |
|---|---|---|
| Saved private session | PROVEN | Both accounts have persisted sessions; session state survives backend restart. |
| Restore without password | PROVEN | Both accounts restored without password when Instagram trusted the saved session. |
| Session validation before reuse | PROVEN | account_info/private authenticated call is used; a stored cookie alone is not considered Connected. |
| Password login | PROVEN | Used only when no reusable session existed or Instagram invalidated it. |
| 2FA / code continuation | PROVEN | Password start and code submit are split; code submission does not restart login. |
| Manual Instagram checkpoint | PROVEN | Native/suspension checkpoint was completed in the official Instagram surface; same saved session became usable afterward. |
| Post publish | PROVEN | Fresh test Post published and read back. |
| Reel publish | PROVEN | Fresh test Reel published and read back. |
| Story publish | PROVEN | Fresh Story active/read back. |
| Media like | PROVEN | account_1 like observed on account_2 media. |
| Story like | PROVEN | Live capability evidence recorded. |
| Comment create | PROVEN | account_1 comment on account_2 media observed by account_2. |
| Comment reply | PROVEN | account_2 threaded reply observed by account_1. |
| Comment like | PROVEN | Live write and event evidence recorded. |
| DM send | PROVEN | account_1 -> account_2. |
| DM inbox/readback | PROVEN | account_2 observed inbound DM. |
| DM reply | PROVEN | account_2 -> account_1 reply observed by account_1. |
| Direct reaction | PROVEN | Direct reaction event separated from message/action-log noise. |
| Restart reliability | PROVEN | Backend restart -> both healthy sessions restored -> representative DM round trip succeeded. |
| Direct realtime ingestion | PROVEN | Instagram MQTT delivered a fresh DM to message/direct callbacks without inbox polling. |
| Comment received event | PROVEN/RECONCILED | Activity/news inbox normalized to comment.received and durable outbox. |
| Comment reply notification | PROVEN/RECONCILED | Observed and normalized. |
| Comment-like notification | PROVEN/RECONCILED | Observed and normalized. |
| Media-like notification | PROVEN/RECONCILED | Observed with low feed latency in live tests. |
| Story-like notification | PROVEN/RECONCILED | Live capability evidence recorded. |
| New follower activity | PROVEN/RECONCILED | Existing activity-feed evidence observed and mapping covered. |
| Unknown future notification | PROVEN | Unknown notif_name values are preserved as notification.received rather than dropped. |
| Mention notification | OPEN | Mapping exists; final live trigger was blocked because account_1 entered Needs verification before the test. |
| Tag notification | PARTIAL | Generic tag mapping exists; not separately live-confirmed. |
| FBNS device/push registration | PROVEN | Device auth and push registration succeeded and persisted. |
| FBNS delivery for all activity classes | PARTIAL | Registration works, but like/comment delivery was not consistently observed; must not be the sole source of truth. |
| Insights | PROVEN historically in this PoC | Account/media/Reel insight reads were previously exercised successfully. |

## 3. Event ingestion model for the future AI agent

The agent must not consume raw Instagram polling directly. Mode A now has a normalized event boundary.

### 3.1 Direct messages and Direct reactions

Primary source:
- Instagram Realtime MQTT.

Behavior:
1. keep one realtime connection per connected account;
2. subscribe to Direct sync;
3. receive MQTT message/reaction wake-up;
4. normalize into direct.received or direct.reaction;
5. deduplicate by stable provider identity;
6. write encrypted payload to the durable outbox;
7. future agent consumes the outbox and acknowledges the event.

MQTT is the proven low-latency path for Direct.

### 3.2 Comments, replies, likes, follows, mentions and tags

Canonical reconciliation source:
- authenticated news/inbox activity feed.

Why:
- the feed exposes concrete Instagram notification identities and payload metadata;
- activity event types can be normalized and deduplicated;
- unknown Instagram notification names are preserved instead of silently discarded.

Push optimization:
- FBNS may be used as a wake-up signal after delivery is proven per event class;
- FBNS must not be the only source of truth today.

Desired final pattern:
- push/realtime wake-up when available;
- canonical incremental reconciliation;
- durable deduplication;
- no full account scans.

### 3.3 Current normalized agent event types

- direct.received
- direct.reaction
- comment.received
- comment.replied
- comment.liked
- media.liked
- story.liked
- follower.new
- follow.requested
- mention.received
- tag.received
- follower.activity
- reaction.liked
- notification.received

notification.received is intentional forward compatibility for new Instagram notification names.

## 4. Product connection state machine

The UI must expose product concepts, not private-API internals.

### Disconnected

Customer action:
- Connect Instagram.

System:
- ask for Instagram username/password only for the connection attempt;
- password is never persisted.

### Connecting

System:
- establish or validate the mobile/private session;
- preserve the generated device identity;
- never start duplicate login attempts.

### Verification required

Customer sees:
- "Instagram needs you to confirm this sign-in in the official Instagram app or website."

System:
- pause automation for the account;
- preserve the pending/saved session and device identity;
- do not resend codes or restart password login automatically;
- after the customer confirms officially, validate the same saved session again.

The UI must never expose Bloks, challenge context, auth_platform, sessionid, cookies or private-API terminology.

### Connected

Customer sees:
- Connected + monitored;
- last health check;
- optional account profile summary;
- Disconnect action.

System:
- use saved encrypted session;
- run Direct realtime watcher;
- run activity reconciliation;
- no password is required during healthy restores.

### Temporarily paused

Triggered by:
- 429 / ClientThrottledError;
- PleaseWaitFewMinutes;
- FeedbackRequired/action restriction;
- similar anti-abuse signals.

System:
- stop the offending automation;
- do not immediately retry;
- preserve session/device/network identity;
- surface a non-alarming paused state to the customer.

### Reconnect required

Triggered only when Instagram has actually rejected the authenticated session with LoginRequired or equivalent session-invalid evidence.

System:
- customer may need password again;
- reuse the existing account device/network identity where possible;
- do not interpret every network error as session expiry.

### Disconnect

System must:
- stop watchers;
- delete reusable session;
- delete connection metadata as appropriate;
- delete event outbox/seen/cursors for the account;
- never leave a recoverable plaintext session behind.

## 5. Session and secret handling

Current PoC:
- session files migrated from plaintext JSON to encrypted .session.enc;
- event payloads in SQLite are encrypted at rest;
- state directory and files use restrictive permissions;
- password is not stored.

Production requirement:
- INSTAGRAM_SESSION_MASTER_KEY supplied by external secret management;
- IG_REQUIRE_EXTERNAL_SESSION_KEY=1;
- never ship the local PoC key beside the encrypted session;
- proxy credentials must not be persisted inside customer session/meta files;
- logs must never contain password, OTP, sessionid, cookies, authorization headers, Bloks contexts or proxy credentials.

## 6. Anti-suspension / anti-challenge production baseline

This section is based on current instagrapi project guidance, recent issues, and the live behavior of these test accounts.

### 6.1 Stable identity is more important than random fingerprint changes

Treat these as one immutable account connection profile:

- Instagram saved session;
- Android device settings;
- UUID/device identifiers;
- app-version/Bloks profile;
- locale/country/timezone;
- proxy/egress identity.

Do not regenerate these at each worker restart.

The earlier PoC used load_settings(..., override_app_version=True) during ordinary restore. That behavior was removed. App-profile migration must only occur when an actual library/profile migration requires it.

### 6.2 Stable per-account egress

Recommended commercial baseline:
- one clean, sticky egress identity per account whenever practical;
- retain the same country/city/ASN/carrier class for that account;
- do not rotate proxy identity between ordinary requests;
- never rotate identity in the middle of login, challenge or password recovery.

A "residential" label alone is not sufficient. Community reports show dedicated residential proxies can still be rejected. Reputation, consistency and account history matter more than the marketing category.

Avoid:
- free proxies;
- heavily shared pools;
- aggressive country/city rotation;
- placing many unrelated customer accounts behind one noisy datacenter IP.

### 6.3 Geography and device settings must be coherent

Current PoC risk previously observed:
- network egress was a German Hetzner datacenter address;
- saved clients advertised US / en_US / GMT-4 / Pixel 8 Pro.

This kind of mismatch is not proven to be the sole cause of a challenge, but it is exactly the kind of inconsistent account/network identity the project documentation warns about.

Production:
- choose the account's stable network identity first;
- set locale/country/timezone coherently;
- then freeze the profile for that account.

### 6.4 Reuse sessions; avoid fresh logins

Production rule:
1. load saved encrypted settings;
2. make a lightweight authenticated validation call;
3. if valid, reuse the session;
4. only LoginRequired/session-invalid evidence permits a credential login;
5. challenge/rate-limit/network errors must not be converted into a fresh login.

Repeated password logins are specifically identified by the project as suspicious behavior.

### 6.5 Challenge handling

For native /auth_platform/ / Bloks redirect / unsupported checkpoints:
- stop automation;
- ask the customer to verify in the official Instagram app/web;
- preserve the same device/session/proxy;
- revalidate after completion.

Do not attempt to "beat" the checkpoint by rotating IP/device or repeatedly resending verification.

### 6.6 Rate limits and action blocks

Distinguish:
- transport timeout: retryable with ordinary connection logic;
- 429: stop burst/reduce request rate;
- PleaseWaitFewMinutes: pause account activity;
- FeedbackRequired: stop the offending action type;
- ChallengeRequired: customer verification path;
- LoginRequired: reconnect path.

Do not use one generic retry loop.

### 6.7 Event-first ingestion; no periodic activity polling

The capability-test 10-second polling loop has been removed from the runtime.

Current runtime policy:
- Direct messages and Direct reactions arrive through Instagram Realtime MQTT.
- FBNS push is connected per account and wakes one canonical activity reconciliation for non-Direct notifications.
- The activity/news inbox is read only after an FBNS push or the one-time startup catch-up; it is the canonical deduplicated source for comment/reply/like/follow-style notifications.
- Direct MQTT and FBNS remain separate transports; the runtime does not add a timer-driven Instagram polling loop.
- periodic_activity_polling=false is written into worker status.
- all normalized events are written to the durable encrypted outbox before a future agent consumes them.

This is deliberately event-first rather than HTTP polling. Reconciliation exists to canonicalize private push payloads and recover anything delivered while a transport was reconnecting; it is not the primary event detector.

Realtime/FBNS are private experimental transports and Instagram may change payloads. The design therefore keeps the event wake-up transport separate from the canonical event record.

### 6.8 Per-account egress architecture and future cheap-VPS option

Current constraint:
- only one application VPS and one public egress IP are available today;
- Cloudflare Tunnel remains useful for ingress/public access but does not give each Instagram account a separate ordinary Internet egress identity;
- both current account profiles are pinned to the same current direct egress, but each account has its own encrypted immutable device/network profile.

Current best-possible topology:

```
customer account
  -> encrypted saved session
  -> pinned device/UUID/locale/timezone profile
  -> pinned current VPS egress
  -> Instagram
```

The runtime verifies the pinned egress before Instagram I/O. If the public IP, proxy route or pinned client identity changes unexpectedly, the account is stopped as connection_profile_drift rather than silently continuing.

Future preferred topology when inexpensive egress nodes are available:

```
main application VPS
  -> account-specific proxy binding
  -> cheap egress VPS A -> Instagram account A
  -> cheap egress VPS B -> Instagram account B
  -> cheap egress VPS C -> Instagram account C
```

Recommended implementation:
- each cheap VPS exposes one authenticated HTTP CONNECT or SOCKS5/SOCKS5h proxy reachable only from the main application host or over a private WireGuard link;
- the main application sets INSTAGRAM_PROXY_<ACCOUNT_KEY> for that account only;
- instagrapi HTTP requests, Realtime MQTT and FBNS all honor the same client proxy setting;
- SOCKS5h is preferable when remote DNS resolution through the egress node is desired;
- the per-account profile pins the complete proxy route and observed public egress IP;
- if the proxy environment disappears or its egress changes, the account must fail closed rather than fall back to the main VPS IP.

Network migration must be explicit:
1. pause the account and stop its watchers;
2. provision the new egress VPS/proxy;
3. verify the new egress externally;
4. set the account-specific proxy binding;
5. explicitly rebind only the network portion of the account profile;
6. preserve the exact device/session identity;
7. reconnect with the same saved session;
8. if Instagram asks for verification because the network changed, complete it in the official app/web and continue with the same new egress.

The code now exposes an operator-only explicit network rebind path in AccountProfileStore/rebind_account_network; route changes are never adopted automatically.

Assessment of one-cheap-VPS-per-account:
- strongest IP-level isolation available without residential/mobile proxy infrastructure;
- predictable sticky IP and simple failure domain;
- still a datacenter ASN, so it reduces cross-account coupling but does not provide residential/ISP reputation;
- cost and operations scale linearly with account count;
- viable for high-value or higher-risk accounts;
- for a large fleet, static ISP/residential proxy allocation may be operationally simpler than one VM per account if reliable providers are available.

Intermediate compromise:
- one egress VPS per small customer/account group is cheaper, but accounts behind the same egress remain coupled by IP reputation;
- multiple Linux network namespaces on the same VPS do not meaningfully isolate Instagram risk unless they exit through different upstream public IPs;
- multiple private interfaces or Cloudflare ingress tunnels alone do not create distinct Instagram egress identities.

## 7. Current environment findings

Good:
- current instagrapi runtime includes CAA/current login handling;
- sessions are encrypted;
- event payloads are encrypted;
- Direct MQTT works;
- event store deduplicates and persists events;
- disconnect cleanup is covered by tests;
- account-level health states exist.

Not production target:
- both current accounts still share the same VPS/datacenter public egress, although each account now has a separate encrypted pinned connection profile;
- local PoC encryption key is stored on the same host;
- FBNS general activity delivery is connected and used as a wake-up transport, but every event class is not independently proven;
- mention/tag live delivery is not fully proven;
- one test account is currently in Instagram Needs verification;
- future stronger isolation should use a stable per-account proxy/egress node where economically justified.

## 8. Tests currently passing

test_event_pipeline.py:
- activity notification mapping keeps unknown event types;
- Direct messages and Direct reactions remain distinct;
- duplicate/action-log noise is filtered;
- event payloads are encrypted;
- account disconnect removes event/seen/cursor state.

Python compile checks for:
- app.py
- auth_engine.py
- event_source.py
- event_store.py
- event_worker.py
- secure_state.py
- session_store.py

Live evidence is additionally stored under .state/mode_a_capability_evidence.json.

## 9. Remaining Mode A gates

Capability gates:
1. complete one live mention notification test after account_1's official verification;
2. optionally prove a separate tag notification if tag-specific behavior matters to the agent;
3. live-prove whether current Realtime MQTT comment subscriptions can deliver comment/comment-reply wake-ups reliably;
4. treat FBNS as optional until repeated live delivery is demonstrated.

Production-hardening gates:
1. keep the current per-account pinned identity profiles and add distinct per-account egress when additional proxies/VPS nodes become available;
2. for new/migrated accounts, align country/locale/timezone with the chosen stable egress before freezing the profile;
3. replace local PoC encryption key with external secret management;
4. keep the event-first MQTT + FBNS architecture; do not reintroduce periodic high-frequency activity polling;
5. add operational metrics by account/proxy/action: challenge, 429, PleaseWaitFewMinutes, FeedbackRequired, reconnects, push/MQTT health, event latency and egress drift;
6. run a multi-day soak test with no fresh logins and verify sessions and event transports survive worker/backend restarts.

## 10. Commercial conclusion

Mode A is functionally capable of powering the intended Instagram Admin / AI-agent workflow.

Its main weakness is not feature coverage. The weakness is that it depends on Instagram's unofficial private/mobile surface, so account trust and anti-abuse behavior are an operational responsibility of our product.

The defensible commercial implementation is therefore:
- stable one-account identity;
- encrypted durable session reuse;
- minimal logins;
- event-driven Direct;
- conservative activity reconciliation;
- explicit challenge/reconnect states;
- no blind retries;
- strong observability;
- customer-assisted official verification when Instagram asks for it.

This makes Mode A usable as a real product path while honestly treating private-API fragility as a managed operational risk rather than pretending it does not exist.

## 11. Research sources reviewed

Primary project documentation:
- https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/best-practices.md
- https://subzeroid.github.io/instagrapi/latest/usage-guide/best-practices/
- https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/interactions.md
- https://github.com/subzeroid/instagrapi/blob/master/docs/usage-guide/login-migration.md
- https://github.com/subzeroid/instagrapi/blob/master/instagrapi/mixins/challenge.py
- https://github.com/subzeroid/instagrapi

Relevant current/recent project issues and community evidence:
- https://github.com/subzeroid/instagrapi/issues/2751 — saved-session validation gap and fix
- https://github.com/subzeroid/instagrapi/issues/2773 — app/profile migration and current CAA login
- https://github.com/subzeroid/instagrapi/issues/1698 — IP/network rejection handling
- https://github.com/subzeroid/instagrapi/issues/2001 — dedicated residential proxy is not a universal fix
- https://github.com/subzeroid/instagrapi/issues/1744 — repeated unrecognized-device alerts
- https://github.com/subzeroid/instagrapi/issues/2337 — server vs trusted-client behavior can differ even with similar egress
- https://github.com/subzeroid/instagrapi/issues/2230 — rationale for realtime MQTT vs polling
- https://github.com/subzeroid/instagrapi/issues/2423 — rate-limit/anti-abuse handling guidance
- https://subzeroid.github.io/instagrapi/latest/usage-guide/realtime/ — current Realtime MQTT and FBNS transport/event documentation
- https://developers.cloudflare.com/tunnel/ — Cloudflare Tunnel ingress/origin connectivity model
- https://developers.cloudflare.com/cloudflare-one/traffic-policies/egress-policies/egress-cloudflared/ — Cloudflare egress/source-IP anchoring model and why ordinary Tunnel ingress is not per-account Instagram egress

## 12. Latest hardened runtime proof — 2026-09-28

The current Mode A runtime is now configured as the safest practical implementation available with the present infrastructure:

- periodic activity polling is disabled (`periodic_activity_polling=false`);
- Direct MQTT is connected for healthy accounts;
- FBNS push is connected for healthy accounts;
- non-Direct Realtime/FBNS events wake a single canonical activity reconciliation;
- without an event, `activity_reconciled_at` remains unchanged, proving that the worker is not periodically reading the Activity inbox;
- Direct FBNS pushes do not trigger redundant Activity reconciliation because Direct MQTT is the canonical Direct path;
- FBNS reconnect uses the library's normal subscribe/register path so the connection cannot appear healthy while silently unsubscribed;
- each account has its own encrypted version-2 connection profile containing its pinned client identity and a pinned network-route/egress identity;
- the first connection-attempt identity is reused on subsequent attempts, so failed/challenged authentication does not generate a fresh device fingerprint;
- unexpected device, proxy-route or public-egress drift fails closed before Instagram HTTP I/O and puts the account into `connection_profile_drift` rather than silently moving the session;
- disconnect deletes session, event state and the connection profile;
- the account-management API exposes only safe booleans/status (`pinned`, `device_pinned`, `egress_pinned`, `network_mode`) and never returns raw proxy, IP or fingerprint material.

Current live state after restart:
- account_2: Connected; Direct MQTT connected; FBNS connected; pinned profile healthy.
- account_1: Needs verification; pinned profile preserved; watchers intentionally not started until official Instagram verification is completed.
- local and public health endpoints return HTTP 200.
- six focused unit tests pass, including event normalization/encryption/deduplication and device/egress/proxy-route pinning.

Residual infrastructure limitation:
- both accounts currently share the one physical public egress available on the VPS. This cannot be turned into two genuinely independent public network identities without an additional egress/proxy resource. The runtime now prevents that shared egress from drifting silently and is already ready for explicit `INSTAGRAM_PROXY_<ACCOUNT_KEY>` bindings when such resources become available.
