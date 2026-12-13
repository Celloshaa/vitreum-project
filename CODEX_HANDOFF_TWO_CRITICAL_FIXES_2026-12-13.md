# CODEX HANDOFF — CLOSE TWO CRITICAL VITREUM GAPS

Date: 2026-12-13
Repository: `vitreum`
Branch: `dev`

The owner authorizes Codex to work directly on `dev` for this mission.

This handoff has exactly two implementation scopes:

1. complete the inbound Zernio/Instagram event path into Admin beyond DM;
2. make Advanced Second Login in the Dedicated Vitreum Browser behave like a normal browser, including real challenge/reCAPTCHA interaction and durable session/profile continuity.

Do not expand this mission into unrelated product work.

## Architecture freeze for this mission

Task A architecture is already decided by `ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md`. Codex is expected to implement and verify it, not redesign it.

Do not add an abstraction, package, queue, broker, fallback parser, generic metadata store, compatibility layer, or parallel path unless direct source/provider evidence proves the frozen design cannot satisfy a required invariant. If such contradictory evidence appears, stop that part of implementation, record the evidence, and update the governing ADR explicitly before proceeding.

When a custom path is superseded by the accepted framework-native path, remove the superseded production path in the same coherent batch. Do not leave old and new implementations active together.

For Task B, the product contract is frozen: the projected Dedicated Vitreum Browser must behave like the original website in a normal browser. FloeBrowser is only an implementation detail. Keep it only if it satisfies that contract without behavioral hacks; otherwise replace the projection layer with one canonical source-faithful implementation while preserving the same Vitreum-owned Chrome/profile/session/network authority.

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

Keep one canonical path and evolve the current implementation in place:

`Zernio webhook -> SocialIngressReceipt -> strict provider DTO -> typed canonical Social ETO -> ABP event bus -> domain handler`

`docs/architecture/ADR-0002-CANONICAL-SOCIAL-EVENT-INGESTION.md` revision 2 is binding for Task A.

Do not invent a competing event schema, consumer framework, queue store, generic metadata bag, fallback parser, or second event pipeline.

### Non-negotiable implementation consequences

- Replace the current message-shaped normalizer with strict event-family webhook DTOs.
- Use `System.Text.Json` strict unmapped-member rejection for the webhook path. An unknown property is `provider_schema_drift`; it is not copied into canonical storage.
- Do not add `ProviderExtensionsJson`, `UnknownFields`, `DetailsJson` or any raw/generic JSON field to canonical Social contracts.
- Keep raw provider JSON only inside the Social ingress receipt while pending/failed/schema-drift; clear it after successful processing.
- Treat every known provider DTO field explicitly as Canonical, TransportOnly, or Drop(reason). No speculative "store for future use" fields.
- Create one runtime `ZernioWebhookContractRegistry` (or equivalent) as the only supported-event/mapping authority used by ingress, canonicalization and tests.
- Canonical events are typed .NET ETOs. They must not expose raw JSON, `JsonElement`, `object`, arbitrary dictionaries or extension bags.
- Replace the custom `ISocialInboundConsumer` fan-out with ABP Event Bus handlers for Social -> Admin/module dispatch.
- Keep event handlers local-state only. They may persist/schedule later work, but must not call Zernio, AI providers or other long-running external services inside the ingestion transaction.
- Reuse ABP correlation/error/audit/unit-of-work infrastructure and the existing OpenTelemetry path. Do not create a Social-specific tracing/error framework.
- Keep PostgreSQL as the single durable receipt/retry authority.
- Remove the fixed two-second dequeue loop using the existing PostgreSQL/Npgsql stack: LISTEN/NOTIFY wake hint, startup/reconnect recovery drain, `FOR UPDATE SKIP LOCKED` claims, and a one-shot deadline for the earliest future retry.
- Do not move this queue to ABP Background Jobs; the default ABP job worker itself polls and would duplicate the durable queue/retry authority.
- Do not introduce Redis, RabbitMQ, Kafka, Hangfire, Quartz or another queue/broker for this task.
- Instagram/Zernio interaction discovery remains webhook/event-driven. Never poll the provider periodically to discover DMs, comments, mentions or other interactions.

### Event semantics

At minimum, implement the supported Instagram interaction families according to the real provider contract:

- messages/DMs;
- comments;
- mentions;
- reactions;
- referrals;
- relevant conversation/control events.

Account, publishing and analytics lifecycle events must also receive intentional typed handling, but they must not be forced into customer chat memory.

The stable Vitreum account identity is the existing account binding. Zernio account/profile identifiers remain provider routing/provenance, not a replacement business identity.

### Focused acceptance

Prove distinct properties, not redundant permutations:

- DM remains correct;
- comment and mention events map to the correct tenant/account/actor/resource and reach the intended Admin relationship/activity state;
- reaction/referral semantics match the provider and are not converted into synthetic DMs;
- lifecycle events remain deterministic and do not invoke AI merely because they arrived through the webhook;
- an unknown JSON property fails strict deserialization as schema drift and emits no canonical event;
- every strict provider DTO property has an explicit Canonical/TransportOnly/Drop(reason) policy;
- every supported provider event exists exactly once in the runtime registry;
- no production consumer outside the Social provider boundary reads raw ingress JSON;
- canonical ETOs contain no generic/raw JSON or arbitrary metadata bags;
- successful processing clears the raw body; failed/schema-drift processing keeps repair evidence under the existing owner-approved retention behavior;
- duplicate delivery is idempotent; same event id with a different payload hash is visible as an integrity conflict;
- tenant/account ambiguity fails closed;
- Admin consumes typed ABP ETOs, not provider JSON;
- correlation remains traceable through the existing ABP/OpenTelemetry path;
- a committed receipt wakes processing without a fixed polling interval;
- a missed notification during downtime is recovered by startup/reconnect drain;
- concurrent workers cannot double-claim work;
- retry deadlines wake without periodic database polling.

Do not declare Task A complete while supported interaction events are still only raw provider rows, while canonical contracts contain an escape-hatch JSON bag, while the custom Social consumer framework remains active, or while fixed-interval dequeue polling remains active.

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
