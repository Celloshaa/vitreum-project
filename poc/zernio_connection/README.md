# Zernio Instagram Acceptance PoC

This is an isolated Vitreum-branded acceptance app for Zernio. It intentionally does not mount, import, edit or clean the HookMyApp routers/state.

## Runtime

Uses the repository's existing Instagram PoC Python environment for dependencies, but owns its own code and encrypted state.

### Current Linux runtime — 2026-11-29

The authoritative Vitreum working copy now runs on the Linux Developer Runner from `/var/lib/developer/repositories/vitreum`. The Windows Runner `arsham` is no longer required for the current Vitreum continuation. The public hostname remains `https://zernio.7x0.ir`, so existing Zernio account bindings, OAuth callback URLs and webhook URLs do not need to be reconnected solely because of the host migration.

The live runtime is owned by the independent, reboot-enabled system unit `vitreum-zernio.service`. It runs as user `developer`, serves TLS on `0.0.0.0:8787`, uses `ZERNIO_PUBLIC_BASE=https://zernio.7x0.ir`, and keeps webhook registration enabled. The TLS key/certificate are host runtime material under `/var/lib/developer/runtime/vitreum/tls/` and must never be committed.

Public routing no longer uses the Vitreum Cloudflare Tunnel, `dev_relay.py`, or Xray. `zernio.7x0.ir` is a proxied Cloudflare A record to the Linux public IP, with a hostname-scoped Origin Rule overriding the destination port to `8787`. Cloudflare remains the HTTPS edge/reverse proxy; it is **not** a Cloudflare Tunnel. The existing Developer ingress on ports 80/443 is separate and must never be edited, restarted, or reused for Vitreum.

Current acceptance state after cutover:

- `https://zernio.7x0.ir/` returns HTTP 200 through the Linux origin;
- the single canonical Zernio webhook at `/api/zernio/webhook` is active and provider-tested;
- `vitreum_1` and `vitreum_2` remain connected and healthy without reconnecting them;
- Developer's own ingress/services remained active throughout the cutover.

### Legacy Windows / Developer test startup — superseded 2026-11-29

For the current Runner `arsham`, first inspect existing Developer managed jobs. If the canonical origin/relay/cloudflared trio is already healthy, reuse it and do not start duplicates. If prior-Turn ownership blocks Browser/Shell work that must happen in the current Turn, stop only the isolated Zernio trio in reverse order (cloudflared -> relay -> origin) and restart it under the current Turn. Never touch the Developer primary tunnel or Xray to solve ownership. When startup is required, run the development stack as **three separate Developer managed jobs in this exact order**. Do not reconstruct commands from chat history.

1. **Origin** — run from repository root:

```powershell
cmd /c "set ZERNIO_PUBLIC_BASE=https://zernio.7x0.ir&& set ZERNIO_REGISTER_WEBHOOK=1&& set VITREUM_ADMIN_LIVE=1&& cd /d poc\zernio_connection&& ..\instagram_connection\.venv\Scripts\python.exe -m uvicorn app:app --host 127.0.0.1 --port 8787"
```

Verify `http://127.0.0.1:8787/` returns HTTP 200 before continuing.

2. **Relay** — run the tracked helper:

```powershell
poc\instagram_connection\.venv\Scripts\python.exe poc\zernio_connection\dev_relay.py
```

Require the exact readiness line `RELAY_READY 127.0.0.1:17844`.

3. **Project-local cloudflared**:

```powershell
& "poc\zernio_connection\.state\cloudflared-official.exe" tunnel --no-autoupdate --metrics 127.0.0.1:0 --edge 127.0.0.1:17844 --protocol http2 run --token-file "poc\zernio_connection\.state\cloudflared.token"
```

Require a registered tunnel connection and remote ingress `zernio.7x0.ir -> http://127.0.0.1:8787`, then verify `https://zernio.7x0.ir/` returns HTTP 200.

These are development jobs. Their job IDs are ephemeral and must never be copied into architecture or treated as stable configuration.

### Live Admin acceptance bridge

Set `VITREUM_ADMIN_LIVE=1` together with `ZERNIO_PUBLIC_BASE` and `ZERNIO_REGISTER_WEBHOOK=1` whenever the development runtime must exercise the verified Zernio `message.received` -> provider-neutral Admin Core bridge. Phase 1G acceptance is already complete; this switch remains the canonical way to exercise that live path in development.

The webhook path remains deliberately short: HMAC verification -> encrypted/deduped raw provider event -> strict Zernio contract normalization -> durable Admin Core ingest -> HTTP acknowledgement. Reply inference and provider send run in a separate background worker; model/send work is never performed inside the webhook request.

The acceptance worker persists provider-neutral Admin state under gitignored `.state/admin.sqlite3` and reuses `SQLiteAdminStore`, `AdminCore`, `verified_dm_from_zernio` and `ZernioSocialTransport` from the product code.

### Canonical Instagram QA accounts — updated 2026-11-29

The Phase-1 acceptance environment has three owner-authorized Instagram QA identities. These are durable test fixtures, not customer accounts. Only the first two are currently connected through Zernio. Do not substitute another live identity without explicit owner authorization.

| Instagram | Vitreum user ID | Zernio account ID | Zernio profile ID | Current state |
| --- | --- | --- | --- | --- |
| `vitreum_1` | `9uZTVwk--1jqEsAKDo06lcyQ5hkuM4z5` | `6b08092728d5b94a3849dfcd` | `6b0807f04078086c28d4f746` | active, healthy, official Zernio OAuth accepted; use for current Community Browser continuity QA |
| `vitreum_2` | `0_N0Dg6nJQGAiQTgJm0o07NIbs3epz5LgOjpzE34TtM` | `6abf775472cbf9f08e1b4be3` | `6abf76460f33cb0ff785db84` | active, healthy, official Zernio connection |
| `vitreum_customer` | not yet bound | not connected | not connected | owner-authorized third QA identity reserved for later Browser/Android QA |

For the two Zernio-connected profiles, `externalId` equals the stable Vitreum user ID. `vitreum_2` was migrated on 2026-11-26 from its older null `externalId` to the canonical mapping. The connected accounts must remain isolated: never reconnect, revoke, move, delete or overwrite one account while testing the other.

Zernio currently blocks connecting a third account with the message `Add a payment method to connect more than 2 accounts.` Do not add a payment method or incur provider spend solely to connect `vitreum_customer`; keep it separate until a future explicitly authorized test. Its password, OTPs, cookies and other credentials must never be stored in this repository.

Historical notes that retired or suspended `vitreum_1` are superseded by the 2026-11-26 live acceptance: the owner completed WhatsApp 2FA and Instagram consent successfully, and the resulting Zernio account is active/healthy. Do not store passwords, OTPs, Instagram browser cookies, Zernio tokens or other secrets in this repository.

For the current Phase 1G live fixture, prefer `vitreum_2` as the Admin-Core receiver because its synthetic Business Truth/response-model fixture is already seeded; use `vitreum_1` as the controlled sender when a genuine inbound DM stimulus is required. This role assignment is a test convenience, not a permanent product rule.

`QASafeResponseModel` in `admin_runtime.py` is **development/acceptance scaffolding only**. It is not the production AI Runtime/model gateway and does not select a production model provider. It can reply only by returning an exact explicitly approved Business Truth value for one unambiguous matched key; missing/ambiguous knowledge fails closed to an Admin escalation with no outbound send.

Any acceptance Business Truth seeded into `.state/admin.sqlite3` must be explicitly marked test-only unless it is independently owner-approved product truth. Historical conversation/style evidence must never be silently promoted to Business Truth.

## Instagram connect identity, branding and custom OAuth app

The customer-facing first-run action is **Connect Instagram**. First verified Instagram authorization creates/binds the Vitreum product identity; returning Vitreum login remains separate and never silently reconnects/disconnects the provider.

Current connect hardening:

- Zernio Profile `externalId` is synchronized to the stable Vitreum user ID before canonical provider binding is finalized;
- known reconnects send the expected Instagram `platformUserId` and username plus the canonical `reconnectAccountId`;
- explicit Connect/Reconnect uses `forceReauth=true` so an already logged-in wrong Instagram account is not silently reused;
- server-side account/Profile/health verification remains mandatory after OAuth.

Selected production runtime settings:

```text
# Deliberately unset in production while avoiding Meta App Review:
# ZERNIO_OAUTH_APP_ID=

ZERNIO_CONNECT_WELCOME=0|1
ZERNIO_CONNECT_BRAND_NAME=Vitreum
ZERNIO_CONNECT_LOGO_URL=https://...
ZERNIO_CONNECT_LANGUAGE=en
```

The production connection uses Zernio's provider-managed Meta/Instagram OAuth app so Zernio owns developer-app approvals, token lifecycle and quota operations. Keep `ZERNIO_OAUTH_APP_ID` unset. Historical live acceptance showed `Social Media Connector` on Meta's consent surface; that provider identity is accepted.

Zernio-hosted welcome/selection/closing screens can still be branded with the Vitreum name/logo and, when configured, a custom connect domain. These provider white-label controls do not require a Vitreum Meta app. The adapter retains `ZERNIO_OAUTH_APP_ID` only as dormant future capability if the owner later explicitly accepts Meta App Review/Advanced Access for exact Vitreum identity on Meta consent.

## Provider Control Center

`provider_catalog.py` is the typed capability inventory. `operator_ui.py` renders the owner/operator Provider Control Center from that catalog.

The operator view is intentionally **not mounted by the public FastAPI app** yet. Owner RBAC, step-up authentication and destructive-action approval must exist before global provider controls are routable. Direct Zernio CLI is break-glass/trusted-operator tooling; the normal owner experience should be typed Vitreum UI/API actions with tenant context and audit, not a browser shell.

## Linux public ingress — current

`https://zernio.7x0.ir` is the current Linux acceptance origin. It no longer depends on a Cloudflare Tunnel, `dev_relay.py`, or Xray. Cloudflare proxies the hostname to the Linux public IP and a hostname-scoped Origin Rule sends only `zernio.7x0.ir` traffic to the dedicated TLS listener on port `8787`.

The zone remains in Strict SSL mode. Vitreum uses a dedicated Cloudflare Origin CA certificate stored only under `/var/lib/developer/runtime/vitreum/tls/`; certificate private material must never enter Git. Do not weaken the zone-wide SSL mode because Developer shares the same zone.

`ZERNIO_REGISTER_WEBHOOK=1` is enabled in the independent `vitreum-zernio.service`. The single canonical signed webhook remains `https://zernio.7x0.ir/api/zernio/webhook`; after the Linux cutover it was updated in place, activated, and provider-tested successfully. Do not create a duplicate webhook when recovering the service.

Developer owns its own direct HTTPS ingress on ports 80/443 through `developer-ingress.service`. Vitreum must not edit, restart, reuse, or bind those ports. Its independent port `8787`, Cloudflare hostname rule, TLS material, and system unit are deliberately separate so Vitreum failures cannot reconfigure Developer.

### Legacy Windows ingress — historical only

The former `arsham` acceptance path used local origin -> `dev_relay.py` -> Xray-assisted project-local cloudflared -> named Tunnel. That path is superseded and must not be reconstructed during normal Linux continuation. Keep the historical commands above only for provenance while the repository is later aligned and cleaned.

If rollback to the old route is ever explicitly required, first use the stored migration evidence to restore the exact former `zernio.7x0.ir` Tunnel CNAME and remove/disable the Linux hostname Origin Rule. Never modify Developer's own ingress or remote-access configuration as part of a Vitreum rollback.

## Security

API key, tenant mappings and webhook secret are encrypted under `.state/`; no credential belongs in source, logs, Markdown or chat.

Cloudflare account/API credentials used by this PoC are shared infrastructure. This workflow must never reduce scopes, revoke, rotate, replace, or otherwise diminish those credentials because other applications may depend on them. No Cloudflare permission change is required for the current development tunnel. Secret values must never be written to source or documentation.

## Provider contract

Only documented Zernio SDK/API operations are used. The current adapter directly consumes the Instagram-focused subset needed for Vitreum:

- Profiles and stable `externalId` tenant mapping;
- Accounts / Health / Disconnect / reconnect;
- Connect / Instagram, identity guards, optional custom `oauthAppId`, welcome/handoff options;
- Inbox messages, read/reaction/thread-control primitives;
- comments/publishing/analytics reads used by the acceptance surface;
- signed Webhooks and provider delivery evidence;
- OAuth-app discovery for owner/operator qualification.

The broader provider/CLI surface is tracked in `provider_catalog.py` and `ZERNIO_PROVIDER_CAPABILITY_OPERATING_MODEL_2026-11-24.md`; it is not automatically a Phase-1 product dependency.

The customer-facing connect flow redirects from Vitreum to the documented `authUrl` Zernio returns. No internal/provider-frontend bypass is used.
