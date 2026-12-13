# CODEX HANDOFF — CLOSE TWO CRITICAL VITREUM GAPS

Date: 2026-12-13
Repository: `vitreum`
Branch: `dev`

The owner authorizes Codex to work directly on `dev` for this mission.

This handoff has exactly two implementation scopes:

1. complete the inbound Zernio/Instagram event path into Admin beyond DM;
2. make Advanced Second Login in the Dedicated Vitreum Browser behave like a normal browser, including real challenge/reCAPTCHA interaction and durable session/profile continuity.

Do not expand this mission into unrelated product work.

## 1. Onboard before mutation

Follow the repository's current authority, especially:

- `VITREUM_PROJECT_REFERENCE.md` §23;
- `.developer/PROJECT_POLICY.md` and effective GitRules;
- `HANDOFF_CURRENT.md`;
- current Shrimp state;
- `docs/architecture/ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md` as the binding Task A event contract;
- relevant browser ADR/architecture;
- current source, tests, Git state, CI/deployment evidence.

Docs are not enough. Build the mental model from current source/tests/configuration before changing code.

### Shrimp

Use the canonical project Shrimp authority.

Create and own two dedicated execution tasks for these two scopes if exact current equivalents do not already exist. If equivalent tasks already exist, reuse/update them instead of duplicating them.

Keep the two tasks explicit through implementation, verification and completion. Do not create a separate private planner/task system.

## 2. Delivery discipline

Use the repository's efficient continuous-delivery policy.

During implementation:

- inspect and implement a coherent batch before broad verification;
- local work is source inspection/editing, Git operations and cheap sanitation such as `git diff --check`;
- executable verification belongs in hosted CI when the repository provides it;
- use only the smallest invalidated hosted gate when new evidence is actually needed;
- do not rerun already-green gates that the new diff did not invalidate;
- after a failure, fix the proven cause and rerun only the affected gate/downstream evidence;
- do not take full verification after every small edit.

For the final candidate:

1. freeze the exact `dev` SHA;
2. run one final full hosted Verify Vitreum;
3. build the canonical artifact once from that accepted SHA;
4. deploy that same artifact to Development;
5. run one live acceptance pass for the behaviors that CI cannot prove.

Do not rebuild or retest source on the target. Do not touch `main` or Production.

Preserve unrelated dirty/untracked work.

---

# TASK A — COMPLETE INBOUND INSTAGRAM EVENTS INTO ADMIN

## What is already implemented

Do not reimplement the Zernio REST client or outbound Instagram operations.

Current Social ingress already accepts Zernio event families including messages, reactions, referrals, comments, mentions, conversation events, account events, publishing lifecycle and analytics events.

The missing part is downstream event interpretation.

Current source shows:

`backend/src/Vitreum.Social/ZernioEventNormalizer.cs`

fully validates and marks actionable inbound only for `social.message.received`.

Current:

`backend/src/Vitreum.Admin/AdminSocialInboundConsumer.cs`

requires normalized `ConversationId` and `SenderId`; otherwise it returns without creating/updating the Admin customer/conversation path.

So the gap is not "missing Zernio endpoints".

The gap is:

> raw webhook event received and stored -> correct typed internal event -> correct Admin/customer/activity state

That translation is complete for DM, but not complete for the other supported Instagram interaction events.

## Required result

Keep one existing canonical path and evolve it in place:

`Zernio webhook -> durable event row -> ZernioEventNormalizer -> SocialEventV1 -> existing consumers/Admin`

`docs/architecture/ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md` is binding for Task A. Implement its `SocialEventV1` envelope, typed event-family details, forward-compatible provider extensions, routing/identity rules, central processing-error vocabulary and timestamp semantics. Do not invent a competing event schema.

Do not add a second webhook ingress, second Instagram client, second event store or parallel event pipeline.

Audit the currently supported Zernio event types and give each one an intentional normalized meaning.

At minimum, make the customer-interaction families that Zernio supports usable by Admin where provider data supports it:

- DM/message events;
- comment events;
- mention events;
- reaction events;
- referral events;
- relevant conversation/control events.

Do not force account, publishing or analytics lifecycle events into chat memory. Route them to their correct deterministic state/activity semantics.

### Provider contract and information preservation

Do not guess JSON fields. Use current authoritative Zernio docs/contracts plus the existing generated provider model conventions.

Every documented supported-event field must have exactly one disposition defined by ADR-0002: common canonical field, typed event-family detail, durable replacement for an ephemeral transport value, or provider extension. No documented field may be silently dropped.

Do not keep a permanent full raw payload beside the same canonical semantics. The exact ingress JSON is transient durable evidence while pending/failed; after successful canonicalization, keep the canonical fields/details, unknown-only provider extensions and payload hash, then clear the duplicate ingress body. Failed/unrecognized events retain the ingress body for repair/reprocessing.

### Event-driven invariant, including the internal queue

Instagram/Zernio interaction discovery remains event/webhook driven. Never poll Zernio or Instagram periodically to discover DMs, comments, mentions or other interactions.

Also remove the current fixed two-second internal database dequeue polling as part of Task A; this is not a third product task.

Use the ADR-0002 PostgreSQL design:

- PostgreSQL remains the durable queue/source of truth;
- a transactionally committed `LISTEN/NOTIFY` wake hint signals new work;
- after LISTEN startup or reconnect, perform a recovery drain of pending/due rows;
- continue claiming rows with `FOR UPDATE SKIP LOCKED`;
- for future `NextAttemptAt`, wait on either a notification or one one-shot deadline to the earliest retry, never a fixed polling interval;
- drain all due work after each wake;
- do not introduce Redis, RabbitMQ, Kafka or another queue authority.

Event-triggered enrichment/reconciliation and startup/reconnect recovery reads are allowed; they are not provider polling.

### Acceptance

Prove focused cases for distinct behavior, not redundant permutations:

- DM remains correct;
- comment received maps to the correct tenant/account/actor/resource and reaches the intended Admin relationship/activity path;
- mention received does the same;
- reaction/referral are handled according to their real provider contract;
- lifecycle events that should not invoke AI remain deterministic;
- every documented mapped provider field has exactly one ADR-0002 disposition; no documented field is silently dropped;
- an injected/fixture unknown provider field survives path-preserving in provider extensions;
- after successful canonicalization the duplicate full ingress body is cleared while canonical fields/details, unknown extensions and payload hash remain;
- failed/unrecognized canonicalization retains the exact ingress body plus central error stage/code for repair/reprocessing;
- retries/replays do not duplicate customer/conversation/activity state;
- the same provider event id with a different payload hash is surfaced as a conflicting duplicate;
- malformed required payload fails clearly;
- tenant/account mismatch fails closed;
- a committed event wakes the PostgreSQL listener and is processed without waiting for a fixed polling interval;
- a notification missed while the worker is offline is recovered by the startup/reconnect drain;
- concurrent workers do not double-process a row because the database claim remains authoritative;
- a future `NextAttemptAt` wakes through the one-shot deadline without periodic database polling.

Do not declare Instagram inbound complete while supported interaction events are still only raw events that Admin cannot understand or while the fixed two-second dequeue polling loop remains active.

---

# TASK B — MAKE ADVANCED SECOND LOGIN A NORMAL BROWSER EXPERIENCE

## Product requirement

The projected browser seen by the user must behave as naturally as the real website in a normal browser.

The source Vitreum-owned Chrome page is the authority.

Vitreum must not change Instagram/Meta page behavior merely to make projection easier.

The user should not need to understand that the page is being projected.

Inside the projected page there should be no Vitreum-specific cursor, duplicated site control, artificial input semantics, full-page status cover or other presentation layer that changes how the original website behaves.

Normal browser/page behavior must work:

- tap/click/pointer;
- focus/blur;
- text input and mobile IME;
- Backspace/Delete/Enter/paste;
- page and nested scrolling;
- same-origin and cross-origin iframes;
- modal/popup behavior used by the site;
- password eye reveal/hide;
- navigation and refresh;
- mobile viewport/keyboard resize;
- browser back/forward semantics as required by the product surface;
- naturally occurring Meta/Google challenge/reCAPTCHA.

No CAPTCHA automation, bypass or solving. The human owner solves the original challenge manually.

## Real incident to reproduce

On Android, the owner reached a Meta/Google reCAPTCHA screen inside Advanced Second Login and became effectively stuck.

The projected experience did not behave like a normal browser: the owner could not naturally progress/navigate through the challenge flow.

Also, Instagram's password eye toggle did not produce normal website behavior: the viewer continued to show bullets even when the real field should be revealed.

Treat these as real live acceptance blockers.

## Current source findings to validate/fix

### FloeBrowser password patch

`poc/instagram_connection/projection/patch_floebrowser.mjs`

currently patches FloeBrowser from:

`maskInputOptions: { password: true }`

to:

`maskInputOptions: { password: false }`

Do not keep a host-side plaintext projection patch merely to emulate the eye button.

The final behavior must be both source-faithful and secret-safe.

Passwords, OTPs, recovery codes and challenge answers must never be persisted or logged by Vitreum.

### Projection presentation

`advanced_projection_viewer.ts` uses FloeBrowser `DOMBrowserView`.

It also has a Vitreum projection-status layer; CSS can cover the projected page while status is shown.

Review all Vitreum-added viewer behavior and remove anything that unnecessarily changes or obscures the source page.

The target is not a Vitreum reimplementation of Instagram UI. It is the original browser experience faithfully presented and controlled.

### Projection authorization

`advanced_projection_server.mjs` currently attaches FloeBrowser with:

`authorize: () => true`

A random path token alone is not sufficient product authorization.

Bind the viewer lease to the authenticated Vitreum tenant/user/profile/session, allow only the authorized viewer, expire/revoke it correctly, and protect HTTP/WebSocket/resource access without exposing credentials.

### FloeBrowser is not sacred

First determine whether the observed reCAPTCHA/password/navigation failures are:

- Vitreum adapter/configuration bugs;
- a pinned FloeBrowser issue that can be fixed cleanly;
- an inherent limitation of semantic DOM projection for this kind of cross-origin browser flow.

If FloeBrowser can provide truly normal source behavior without unsafe patches, keep it.

If it cannot, do not keep stacking compatibility hacks.

Replace only the presentation/projection layer with one canonical source-faithful interactive transport while preserving the existing:

- Dedicated Vitreum Browser;
- same Chrome target;
- same profile;
- same network route;
- same browser/session ownership.

Do not keep two presentation implementations as runtime fallback paths.

If the accepted projection architecture changes materially, update the governing ADR explicitly.

## Durable session/profile requirement

Do not rewrite the existing browser/profile subsystem from scratch.

Reuse and harden the existing `PortableProfileStore`, controller/runtime/session model.

Current known issues include:

- controlled `stop()` checkpoints the profile;
- unexpected browser death in `ChromeController._reap()` currently just drops active state;
- local live profile and local encrypted artifact can share one machine/disk failure domain;
- local key mode can place the key beside the artifact.

Required end state:

- successful authentication is not considered durable until a consistent encrypted checkpoint is committed;
- artifact storage survives loss/replacement of the active server/disk;
- encryption key authority is independent of artifact storage;
- last-known-good/version/integrity are preserved;
- wrong tenant/profile/key/corrupt artifact fails closed;
- Customer and internal Scout profiles remain separate;
- one profile cannot be writable in two active runtimes;
- restore onto a clean compatible target/path is proven without password re-entry;
- exact Instagram identity is verified after restore.

Do not perform social writes for this browser acceptance.

## Browser live acceptance

Unit tests alone are insufficient.

After hosted verification/build/deploy, prove the deployed Development experience on real mobile behavior.

Use the normal product route and the real Dedicated Vitreum Browser.

A naturally occurring challenge may be completed manually by the owner; do not artificially provoke one.

Do not mark the browser task complete until the projected login/challenge experience is behaviorally equivalent to a normal browser for the required flow and the authenticated profile survives the required restart/clean-target restore evidence.

---

# FINAL REPORT

For each Shrimp task report:

- root cause;
- files changed;
- architecture decision;
- tests/evidence actually run;
- hosted CI run IDs;
- exact final SHA;
- canonical artifact ID/digest;
- Development deployment evidence;
- live acceptance evidence;
- remaining risk/blocker, if any.

For Task A explicitly state which Zernio inbound event families are now normalized and where they land.

For Task B explicitly state whether FloeBrowser remained or was replaced, why, and what proves normal-browser behavior.

Do not report a finding as solved without evidence.
