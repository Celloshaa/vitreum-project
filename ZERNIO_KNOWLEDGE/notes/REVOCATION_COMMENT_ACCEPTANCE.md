# Zernio Fresh Comment + Token Revocation Acceptance

Status: LIVE_PROVEN, 2026-10-02.

## 1. Fresh comment.received

Goal: prove the current final acceptance webhook receives a brand-new Instagram comment event, rather than relying on contract-only evidence or a historical webhook.

### Action

Using the authenticated QA Instagram identity `vitreum_2`, a new comment was posted on a `vitreum_1` feed post:

`Zernio fresh comment webhook acceptance 2026-10-02 C1`

### Event evidence

The current signed Zernio webhook persisted:

- event: `comment.received`
- event id: `bd7cc957-39bd-41b5-8c4d-22205043f34e`
- target Zernio account: `6abebce9337485519874835a` (`vitreum_1`)
- resource/comment id: `18005013828005239`
- routed: `1`
- received at: `2026-10-02T09:57:41.392182+00:00`
- decrypted event text matched the exact fresh QA comment.

Therefore the live chain is proven:

`Instagram comment -> Zernio -> signed webhook -> durable event DB -> account-one tenant routing`.

After evidence was captured, the QA comment was deleted through the official Zernio comment API. The event evidence remains in the acceptance event store.

## 2. Forced Meta token revocation

Goal: distinguish a real upstream token invalidation from Vitreum/Zernio's normal intentional Disconnect operation.

### Baseline

Before revocation, `vitreum_2` Zernio account:

- account id: `6abf775472cbf9f08e1b4be3`
- profile id: `6abf76460f33cb0ff785db84`
- health: `healthy`
- token valid: true.

### Revocation method

In Instagram's own:

`Settings -> Apps and websites -> Active`

the active **Social Media Connector** authorization was removed for `vitreum_2`.

No Zernio `DELETE account` was used for this revocation action.

### Immediate provider observation

One explicit Zernio account-health read immediately reported:

- `status = error`
- `tokenStatus.valid = false`
- issue: `Access token was invalidated by Meta`
- recommendation: reconnect the Instagram account.

The all-accounts health endpoint reported:

- `error = 1`
- `needsReconnect = 1`
- issue included `Access token was invalidated by Meta. Reconnect the account.`

This is direct live proof of upstream revocation detection.

### Webhook nuance discovered

At the immediate observation point no new `account.disconnected` webhook had arrived solely from the Instagram app removal.

This is consistent with current Zernio documentation: Meta disconnect notifications are best-effort and absence of an `account.disconnected` event must not be interpreted as proof that a channel remains alive. Account health is the documented reconciliation path for missed notification state.

This closes a key production ambiguity:

- signed lifecycle events are primary;
- health/reconciliation is required as a secondary truth check for missed upstream revocation notifications;
- periodic browser status polling is still not needed.

### List/status inconsistency observed

Immediately after revocation:

- health endpoint correctly reported token invalid / needs reconnect;
- account list filtering by disconnected did not yet return the account.

Therefore production recovery must use the dedicated health contract for token validity and must not treat a general list filter as a real-time health oracle.

## 3. Reconnect/free-tier billing edge

A reconnect request with the correct existing `reconnectAccountId` was attempted through the official SDK.

The provider returned:

- HTTP 402
- `PAYMENT_REQUIRED`
- message: add a payment method to connect more than 2 accounts.

SDK inspection confirmed the Vitreum adapter passed `reconnectAccountId` correctly.

This QA team intentionally has no approved spend/card action in scope, so no payment method was added.

Current connect docs define `free_tier_exceeded` as a billing gate when a connect would exceed the free connected-account allowance with no card. The exact reason this token-recovery request reached that gate while the revoked account still existed is a provider billing/control-plane edge, not a Vitreum adapter bug.

Production consequence:

- production Zernio should have its intended payment method/billing setup before onboarding paid-scale customers;
- handle 402 `PAYMENT_REQUIRED` as a typed provisioning/reconnect-blocked state;
- never work around a billing gate by silently creating provider accounts.

## 4. Safe QA recovery

To avoid adding a card merely for QA:

1. the revoked provider account was intentionally deleted from Zernio;
2. signed `account.disconnected` event `634defe9-2965-4620-9fc2-b697c57db59d` was received and routed;
3. the same `vitreum_2` Instagram identity was authorized again on the same Zernio Profile;
4. Zernio restored **the same account id** `6abf775472cbf9f08e1b4be3`;
5. signed `account.connected` event `5a664cf1-b346-48e6-b599-6c501a64d0ba` arrived;
6. because the disconnect had removed the local account routing entry and the reconnect callback intentionally used a harmless holding page, the early connected event initially had `routed=0`;
7. the canonical existing account/user mapping was rebound and the persisted event was late-bound to `routed=1`;
8. local `vitreum_2` projected back to `connected=true`.

This re-proves the event-before-binding recovery design under a forced token incident.

## 5. Final health

After recovery:

- `vitreum_1`: health `healthy`, token valid;
- `vitreum_2`: health `healthy`, token valid;
- `vitreum_2` retained the same Profile, same Zernio account id and same Instagram `platformUserId`.

No QA account was left in a broken state.

## 6. Production rule

Provider lifecycle truth hierarchy:

1. signed provider lifecycle event when delivered;
2. dedicated account health for initial hydration, explicit user recovery, suspicious provider failures, and reconciliation;
3. provider webhook logs/redelivery for incident repair;
4. never assume event absence means health;
5. never run a browser/UI polling loop to discover state.

If production adopts a scheduled health reconciliation as recommended in Zernio's multi-tenant guide, implement it as an explicit background reconciliation control whose cadence is derived from operational requirements/provider economics, not as an arbitrary UI timer.
