# HookMyApp Capability Map

Status date: 2026-09-29
Runtime tested: `@gethookmyapp/cli` 0.14.27
Purpose: complete operational map for deciding whether HookMyApp can be the transport layer for the Instagram Admin / Trend Coach / Video Studio product.


## 2026-10-01 current-status note

Current live-test identity authority is `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`: only `vitreum_1` and `vitreum_2` are current for new tests; all older account aliases below are historical evidence only.

The capability proofs below remain useful, but some early pending/LIVE_GAP text is historical and was later superseded by successful tests. For any new product/integration decision, start with the independent review frame, then use this map as evidence:

- `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`
- `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md`
- `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`
- `HOOKMYAPP_KNOWLEDGE/indexes/BILLING_ACTION_INDEX.md`
- `HOOKMYAPP_KNOWLEDGE/notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md`

Important architecture correction since the original map:
- Vitreum end customers use the SaaS customer-workspace/onboarding model;
- do not use the own/team CLI connect flow as customer signup;
- do not use one shared customer workspace across Vitreum customers;
- current implementation pre-creates a customer workspace and creates a targeted onboarding link;
- final real fresh Allow acceptance of this exact rebuilt flow remains pending;
- the historical successful Admin capability tests are capability evidence, not proof of the latest signup orchestration.

## 2026-09-30 validation reconciliation

Current detailed evidence and remaining work live in:
- `HOOKMYAPP_VALIDATION_SUBPLAN.md`
- `HOOKMYAPP_PURCHASE_DECISION.md`

Do not repeat already-proven writes merely because an older section below says they are pending. Recovered live evidence now includes:

- two distinct enabled Instagram customer channels in two HookMyApp customer workspaces;
- independent profile/media/insight reads on both tenants;
- controlled inbound DM and comment deliveries with verified HookMyApp HMAC;
- outbound DM reply, public comment reply, private comment reply;
- hide + unhide moderation;
- fresh-thread mark-seen success;
- image, Reel, and Business-account Story publishing;
- Story/Reel/media/account insights;
- exact Action deltas for the representative operations;
- reconnect-in-place with zero Action cost;
- current A/B health connected + forwarding.

Open vendor/edge gaps are now limited mainly to:
- `sup_281` white-label/custom-domain/Scale-commercial answers;
- `sup_282` comment-delete `META_REJECTED`;
- `sup_283` explanation of one transient session disconnect;
- carousel only if V1 explicitly requires it;
- persistent production Vitreum endpoint/idempotency implementation after purchase decision.

Coach separation is explicit: HookMyApp supplies **customer own-account** profile/media/insights for personalization and posting outcomes. The disposable Scout account remains a separate private-API path for **public trend discovery** and is not one of the HookMyApp customer accounts.

## Evidence ladder

- `DOCUMENTED`: official HookMyApp site/README or official CLI description.
- `CLI_EXPOSED`: present in CLI 0.14.27 with executable command/options.
- `LIVE_PROVEN`: executed successfully against the connected real Instagram Professional channel in the customer workspace.
- `LIVE_GAP`: live execution failed or produced an unresolved product/runtime issue.
- `NOT_LIVE_TESTED`: exposed/documented but deliberately not mutated in the live account yet.

## Current live viability state

- SaaS customer workspace exists: `LIVE_PROVEN`.
- Customer-specific Instagram onboarding link exists: `LIVE_PROVEN`.
- Official Instagram OAuth/permission screen reached: `LIVE_PROVEN`.
- Permissions observed ON: profile/media, comments, messages, publishing, insights: `LIVE_PROVEN` at OAuth UI level.
- HookMyApp returned `Connected`: `LIVE_PROVEN`.
- Customer workspace contains exactly one enabled Instagram channel: `LIVE_PROVEN`.
- Account profile + publishing quota: `LIVE_PROVEN`.
- Own published media list: `LIVE_PROVEN` (5 items returned in the test page).
- DM thread listing: `LIVE_PROVEN` (one conversation present).
- Account insights: `LIVE_PROVEN`.
- Low-risk DM `mark seen`: `LIVE_GAP` — HookMyApp returned HTTP-style `500 SERVER_ERROR: An unknown error has occurred.`
- Second customer OAuth: `BROWSER_LIVE_PROVEN` — `account_2` completed official Instagram login/code verification, consent, and reached `Connected successfully`; CLI/API channel verification is still pending before upgrading this to full two-channel `LIVE_PROVEN`.
- Consent branding: `LIVE_PROVEN` — Instagram displayed provider/app identity `HookMyApp v4-IG`.
- Completion redirect customization: `DOCUMENTED + OPENAPI` — `successRedirectUrl` / `failureRedirectUrl` can return the browser to Vitreum instead of HookMyApp's generic completion page.
- Full white-label/custom-domain: `UNKNOWN` — no public onboarding API fields found for custom domain/logo/theme/app identity; support confirmation required.
- No outbound message was sent to an unknown participant merely to force a write test.

## Instagram surface

| Capability | CLI surface | Evidence | Notes |
|---|---|---|---|
| Connect via official Meta/Instagram OAuth | `channels connect instagram` / customer onboarding link | LIVE_PROVEN | No customer-owned Meta app required for our SaaS flow. |
| Customer-specific onboarding | `customers onboarding-links create --channel-type instagram --customer <ws>` | LIVE_PROVEN | Connected channel landed in the intended customer workspace. |
| Channel list/show/health | `channels list/show/health` | LIVE_PROVEN | Connected channel enabled; forwarding enabled. |
| Own profile | `instagram profile` | LIVE_PROVEN | Profile payload available. |
| Publishing quota | `instagram profile --quota` | LIVE_PROVEN | Returned alongside profile. |
| Own media list | `instagram media` | LIVE_PROVEN | Supports pagination, page size 1-100. |
| Tagged media | `instagram media --source tagged` | CLI_EXPOSED | HookMyApp explicitly states there is no mention-list endpoint; tagged media is the lookup path. |
| One media + carousel children | `instagram media --media <id>` | CLI_EXPOSED | Read one post in detail. |
| Account insights | `instagram insights` | LIVE_PROVEN | Default account metrics include reach/views/total_interactions/accounts_engaged. |
| Media insights | `instagram insights --media <id>` | CLI_EXPOSED | Separate media target. |
| DM thread list | `instagram threads` | LIVE_PROVEN | Pagination supported. |
| Read one DM thread | `instagram threads --thread <id>` | CLI_EXPOSED | Read history. |
| Participant public profile | `instagram threads --participant <igsid>` | CLI_EXPOSED | Requires IGSID. |
| Send DM | `instagram messages send` | CLI_EXPOSED / NOT_LIVE_TESTED | Recipient is IGSID from inbound interaction/webhook. `--body` passes a complete Meta recipient/message body verbatim. No cold DM by arbitrary username. |
| Mark DM seen | `instagram messages read` | LIVE_GAP | Correct non-self participant selected; live call returned generic 500. Needs focused repro/support before dependency. |
| List comments | `instagram comments list --media` | CLI_EXPOSED | Media id required. |
| Get comment + replies | `instagram comments get` | CLI_EXPOSED | Default fields: id,text,username,timestamp,replies{id,text,username}. |
| Public comment reply | `instagram comments reply` | CLI_EXPOSED | Mutation not live-tested yet. |
| Hide/unhide comment | `instagram comments hide [--unhide]` | CLI_EXPOSED | Mutation not live-tested yet. |
| Delete comment | `instagram comments delete` | CLI_EXPOSED | Irreversible; not live-tested. |
| Private reply to comment | `instagram comments private-reply` | CLI_EXPOSED | Sends DM in response to a comment; subject to Meta constraints. |
| Reply to @mention | `instagram mentions --media [--comment] --reply` | CLI_EXPOSED | HookMyApp explicitly says Instagram has no mention listing in this surface. |
| Publish image | `instagram publish --image` | CLI_EXPOSED | Public HTTPS JPEG. |
| Publish video/Reel | `instagram publish --video [--reel]` | CLI_EXPOSED | Video defaults to Reel unless `--story`. Supports cover/thumb offset/audio name. |
| Publish Story | `instagram publish --image/--video --story` | CLI_EXPOSED | CLI says Story is business-accounts only. |
| Carousel | `instagram publish --carousel` | CLI_EXPOSED | 2-10 public HTTPS items; video children use `video:` prefix. |
| Caption | `--caption` | CLI_EXPOSED | |
| Alt text | `--alt-text` | CLI_EXPOSED | Up to 1000 chars. |
| Location tag | `--location <page-id>` | CLI_EXPOSED | Facebook Page place id. |
| User tagging | repeatable `--tag username[:x,y]` | CLI_EXPOSED | Positioning for image tags; first carousel item behavior documented in CLI. |

### Instagram capabilities intentionally absent from the CLI surface

These should not be assumed to exist merely because they are useful to our product:

- No arbitrary cold DM by username; DM sending requires an IGSID derived from an allowed interaction/webhook context.
- No follow/unfollow actions.
- No like/unlike actions.
- No Explore/search/trend crawling surface.
- No general mention-list endpoint; tagged media is available, mention reply requires the media/comment id.
- No native Story sticker/link authoring surfaced by the CLI.

Public trend discovery therefore remains a separate concern from customer-account official transport.

## Webhooks and reliability

| Capability | Evidence | Details |
|---|---|---|
| Permanent webhook destination | CLI_EXPOSED | `channels webhook show/set/clear`. `set` accepts URL and optional verify token. |
| Signed payloads | DOCUMENTED + CLI_EXPOSED | HMAC secret available via `channels webhook hmac show`; delivered header is `X-HookMyApp-Signature-256`. |
| Meta verify handshake | DOCUMENTED | Verify token is distinct from HMAC secret. |
| Local real-channel tunnel | DOCUMENTED + CLI_EXPOSED | `channels listen`; per-channel Cloudflare Tunnel to localhost. |
| 24/7 local operation | DOCUMENTED | Official CLI README says real-channel tunnels can remain up indefinitely and 24/7 use is supported/expected. |
| Webhook delivery diagnostics | CLI_EXPOSED | `channels logs list/show` includes endpoint response/failure information. |
| Meta retry control | CLI_EXPOSED | `channels meta-retry on/off`; off means HookMyApp forwarder always ACKs Meta 200. |
| Forwarding enable/disable | LIVE_PROVEN/CLI_EXPOSED | Current channel forwarding is enabled. |
| Notifications | CLI_EXPOSED | Integration failures, disconnected channels, usage limits; ack is idempotent. |
| Support workflow | CLI_EXPOSED | Open/list/show/watch/reply support tickets directly from CLI. |

## Credentials and security surface

- Real Instagram channel env exposes these key names: `INSTAGRAM_GRAPH_API_URL`, `INSTAGRAM_ACCESS_TOKEN`, `INSTAGRAM_ACCOUNT_ID`, `HOOKMYAPP_CHANNEL_ID`, `VERIFY_TOKEN`, `WEBHOOK_HMAC_SECRET` (`DOCUMENTED`).
- `channels token` prints the channel send token; `--rotate` revokes the previous token immediately (`CLI_EXPOSED`).
- HookMyApp CLI stores its own organization credential in a local 0600 credential file (`DOCUMENTED`).
- HMAC and verify token are separate security controls (`DOCUMENTED`).
- CLI crash telemetry is ON by default; official README says command args, file contents, and env values are not sent, while stack/platform/version and signed-in user identity can be sent. It can be disabled via `hookmyapp config set telemetry off` (`DOCUMENTED/CLI_EXPOSED`).
- HookMyApp privacy policy states webhook delivery bodies/headers are visible for a limited window, bodies/headers are scrubbed after 7 days, rows + SHA-256 may remain up to 30 days; authorization headers/cookies are not logged. Do not put auth secrets in webhook URLs.

## SaaS / multi-tenant surface

- `customers new/create`: create customer workspaces.
- `customers use/current/list`: isolate/select a customer workspace.
- `customers onboarding-links create/list`: reusable customer-facing connection links; Instagram/WhatsApp/Facebook types.
- `--customer <ws_id>` targets an existing customer so the connected channel lands there.
- Every channel operation works after switching to the customer or by using global `--workspace <id/name/slug>`.
- `channels move` can move a channel between workspaces/customers in the same organization.
- Team workspaces separately support create/use/rename, member list/invite/remove/role, and invite cancellation.
- This is sufficient for our proposed `tenant -> HookMyApp customer workspace -> channel` routing model at the CLI/API surface.

## Billing

Live account state during this investigation:

- Business trial active.
- 100,000 action quota.
- No card required for the trial.
- Reads performed in the live test did not consume an action.

Official site current pricing surface (2026-09-29): Build `$1`, Scale `$24`, Business `$97`, Custom; every plan starts with a 7-day Business trial. Official site defines an action as an outbound audience-reaching operation such as message send, comment reply, or publish; receiving is free.

Important unresolved commercial question: confirm whether action quota is pooled exactly at organization level across all customer workspaces/channels under the plan before relying on a specific per-customer cost model.

## Other HookMyApp product surfaces

### WhatsApp

`CLI_EXPOSED`: messaging/send/read, WABA-scoped templates, media upload/fetch/download/delete, business profile read/update.

### Facebook Pages

`CLI_EXPOSED`: Messenger send/seen, threads, Page posts, publishing text/link/photo/video/reel, post deletion, comment read/moderation, Page/post insights, Page profile.

### Sandbox

`CLI_EXPOSED`: managed WhatsApp/Instagram sandbox sessions, env export, test send, logs, webhook destination, and local tunnel/listen. Useful for application development but not a substitute for our live-channel acceptance proof.

### Agent / MCP

`CLI_EXPOSED`: `hookmyapp agent setup` installs HookMyApp MCP + agent skills for supported coding agents; `hookmyapp mcp install` is the Claude-Code-specific route. This is an operational convenience, not required by our product runtime.

### Organization / alerts / support

- Organization company profile.
- Verified alert phone for breakage notifications.
- Built-in support tickets and replies from CLI.
- Integration notifications with explicit acknowledge lifecycle.

## Product interpretation

HookMyApp can be treated as an official Meta transport/credential/onboarding layer. Our AI/RAG/policy/tenant router remains ours. The connected Instagram customer channel has already proven official OAuth, multi-tenant placement, profile/media/thread/insight reads, and channel health/forwarding. The remaining decision should be driven by the live gaps in `HOOKMYAPP_SURFACE_GAPS.md`, not by re-testing suspended accounts or rebuilding Meta OAuth ourselves.

### 2026-09-30 live acceptance update — two tenants + DM/comment inbound + DM write

New LIVE_PROVEN evidence:

- Customer A and Customer B each expose exactly one enabled Instagram `instagram_login` channel in separate HookMyApp customer workspaces.
- The two channels resolve to distinct Instagram profiles; profile/media/insights reads succeeded independently in both customer workspaces.
- Billing remained 2 Actions before/after the cross-tenant read sweep: profile/media/insights reads consumed 0 Actions.
- A real DM was sent from Customer B's Instagram UI to Customer A while `hookmyapp channels listen` forwarded Customer A webhooks to a controlled receiver.
- The receiver received the inbound POST and verified `X-HookMyApp-Signature-256` successfully against the channel HMAC secret.
- Billing remained 2 Actions after the inbound DM: receiving consumed 0 Actions.
- HookMyApp then exposed a fresh controlled DM conversation whose participant matched Customer B.
- Exactly one DM reply was sent through HookMyApp from Customer A to Customer B.
- Billing moved 2 -> 3: a successful outbound DM consumed exactly 1 Action.
- A controlled Instagram comment was then posted from Customer B on media opened from Customer A's own profile grid.
- The controlled receiver received another HMAC-verified webhook delivery.
- Billing remained 3 Actions after the inbound comment: receiving the comment consumed 0 Actions.

Pending immediately after this update:
- locate that fresh controlled comment through HookMyApp comments read surface;
- send exactly one public reply and measure Action delta;
- then private reply/moderation and publishing can be tested selectively, one representative write each.

## 2026-09-30 recovered live acceptance evidence

- Two distinct SaaS customer Instagram channels: `LIVE_PROVEN`.
- Cross-tenant profile/media/insight reads: `LIVE_PROVEN`, 0 Actions.
- Inbound DM webhook + HMAC verification: `LIVE_PROVEN`, 0 Actions.
- Inbound comment webhook + HMAC verification: `LIVE_PROVEN`, 0 Actions.
- Outbound DM reply: `LIVE_PROVEN`, +1 Action.
- Fresh-thread mark seen: `LIVE_PROVEN`, 0 Actions.
- Public comment reply: `LIVE_PROVEN`, +1 Action.
- Private comment reply: `LIVE_PROVEN`, +1 Action.
- Hide / unhide comment: `LIVE_PROVEN`, +1 Action each.
- Delete comment: `LIVE_GAP`; Meta rejected controlled attempt, 0 Actions; support `sup_282` open.
- Image publish: `LIVE_PROVEN`, +1 Action.
- Reel publish: `LIVE_PROVEN`; sequential meter consistent with +1 Action.
- Story publish on Business: `LIVE_PROVEN`, +1 Action; active Story verified through official gateway.
- Story publish on Creator: upstream Meta restriction, rejected with 0 Actions.
- Receiver restart + subsequent signed deliveries: `LIVE_PROVEN`.
- One transient Instagram channel-session expiry after OAuth: `LIVE_GAP`; reconnect restored channel, support `sup_283` open.
- Coach own-account metrics: broad account/media/Reel/Story performance metrics `DOCUMENTED`; no documented online-followers/hourly audience-activity metric found in full official corpus.
- Scale pricing/organization quota: `DOCUMENTED` — 15,000 Actions/month at $24 monthly, unlimited channels/team, organization-level allowance, pause at limit with top-up/upgrade options.

## Vendor Skill / surface extras

- Additional signed event subscriptions: `SKILL_CONFIRMED` — up to 25 per channel; main webhook remains untouched.
- Organization default destination + bulk apply: `SKILL_CONFIRMED` — useful for SaaS customer-channel provisioning.
- Instagram thread ice breakers / persistent menu: `SKILL_CONFIRMED` via MCP/raw gateway.
- DM reactions, multiple-image attachment, PDF/file, heart sticker, media share: `SKILL_CONFIRMED`; subject to Meta rollout/window rules.
- Comment enable/disable at media level: `SKILL_CONFIRMED` via raw gateway.
- Trial Reel + alt text/tags/location/thumb/audio metadata: `SKILL_CONFIRMED`.
- Channel token rotation / HMAC rotation / health / alerts / delivery logs: `CLI_EXPOSED + SKILL_CONFIRMED`.
- Full inventory: `HOOKMYAPP_DISCOVERY_AUDIT.md` (218 docs URLs, 49 OpenAPI operations, 113 CLI leaves, 50 Skill files).
