# HookMyApp Billing / Action Index

Updated: 2026-10-01
Evidence classes used here: DOCUMENTED, LIVE_PROVEN, HISTORICAL_SUPPORT/SUPPORT_CONFIRMED, DERIVED, OPEN.

## 2026-10-01 interpretation / caution

This index is the billing evidence ledger, not a promise that every vendor value is permanent.

Use evidence classes:
- DOCUMENTED: current official billing/Agent Skill wording.
- LIVE_PROVEN: measured Action delta during controlled live Instagram tests.
- HISTORICAL_SUPPORT: older vendor support evidence.
- DERIVED: arithmetic calculated from plan price/action allowance, not a vendor per-action charge.
- OPEN: needs re-checking.

Important current interpretation:
- HookMyApp charges the organization, not each Vitreum user separately.
- The monthly/annual plan fee and Action pool are shared across customer workspaces.
- "Cost per Vitreum user" is therefore an internal allocation/COGS model.
- Exact auto-top-up unit size and price remain open, so marginal cost after included allowance cannot yet be stated precisely.
- Historical support reported a current 100 customer workspaces / organization ceiling. Revalidate before hardcoding scale architecture.

### Nominal full-utilization Action economics (DERIVED)

| Plan | Monthly fee | Actions | Monthly fee / included Action | Annual monthly-equivalent / included Action |
|---|---:|---:|---:|---:|
| Build | $1 | 200 | $0.005000 | about $0.004167 |
| Scale | $24 | 15,000 | $0.001600 | about $0.001333 |
| Business | $97 | 100,000 | $0.000970 | about $0.000808 |

These are capacity-allocation ratios only. HookMyApp does not invoice each successful action at these unit prices.

### Equal pooled capacity per active customer (DERIVED)

| Active customers | Scale base fee/customer | Scale Actions/customer | Business base fee/customer | Business Actions/customer |
|---:|---:|---:|---:|---:|
| 10 | $2.40 | 1,500 | $9.70 | 10,000 |
| 25 | $0.96 | 600 | $3.88 | 4,000 |
| 50 | $0.48 | 300 | $1.94 | 2,000 |
| 100 | $0.24 | 150 | $0.97 | 1,000 |

Do not convert this table into Vitreum feature limits. Real usage is pooled and normally uneven.

### Nominal usage-equivalent per customer (DERIVED)

| Avg billable Actions/customer/day | Monthly Actions | Scale equivalent | Business equivalent |
|---:|---:|---:|---:|
| 10 | 300 | $0.48 | $0.291 |
| 20 | 600 | $0.96 | $0.582 |
| 30 | 900 | $1.44 | $0.873 |
| 50 | 1,500 | $2.40 | $1.455 |
| 100 | 3,000 | $4.80 | $2.910 |

Again, these figures allocate pooled plan capacity. The actual vendor invoice remains the plan fee plus any top-up/upgrade/custom-plan charges.

### Internal COGS formulas

Simple equal allocation:
`base_cost_per_customer = HookMyApp_plan_invoice / active_customers`

Usage-weighted allocation:
`allocated_cost_i = HookMyApp_invoice * customer_actions_i / total_customer_actions`

Recommended prerequisite:
store actual per-user Action attribution first, then choose the commercial allocation/pricing method later.

### Plan-fit examples (DERIVED)

| Customers | Avg Actions/customer/month | Total Actions | Simple plan fit before headroom/top-up |
|---:|---:|---:|---|
| 10 | 300 | 3,000 | Scale |
| 10 | 1,500 | 15,000 | Scale exactly at included limit |
| 25 | 600 | 15,000 | Scale exactly at included limit |
| 50 | 300 | 15,000 | Scale exactly at included limit |
| 50 | 1,500 | 75,000 | Business |
| 100 | 300 | 30,000 | Business |
| 100 | 1,000 | 100,000 | Business exactly at included limit |
| 100 | 1,500 | 150,000 | exceeds included Business; top-up/custom/multi-org economics remain open |

## 2026-10-01 current top-up mechanics (production UI + live billing read)

Evidence class: `CODE_OBSERVED` + `LIVE_READ_ONLY` from the current production app frontend and the current organization's read-only `billing status` response. No purchase/change was performed.

Current standard action model observations:
- production Billing UI reads `topUpRateMicros` from the subscription and falls back to `1000` micros = `$0.001` per action;
- the current Business trial subscription also reports `topUpRateMicros: 1000`, confirming `$0.001/action` for that live standard subscription;
- the UI states each top-up must be at least about one third of the plan's monthly allowance;
- top-up amount is configured in whole dollars in the UI;
- top-up trigger choices are 50%, 60%, 70%, 75%, or 80% usage;
- the live subscription default corresponds to 75% usage reached (`thresholdPercent: 25` means about 25% quota left);
- maximum automatic top-ups per month is user-selectable from 2 through 10 in the current production UI;
- the UI supports a spend cap derived from top-up amount × maximum top-ups;
- remaining purchased top-up capacity is stored as a reserve balance and can outlive the immediate billing moment; the UI shows an `Oldest expires <date>` field when the server returns an expiry date;
- the exact reserve-expiration duration is not exposed in the inspected public copy and remains open;
- auto-upgrade moves to the next plan; at the top plan the UI falls back to automatic top-ups and offers Custom contact.

Derived Scale example under the current standard rate/one-third rule:
- Scale allowance: 15,000 actions;
- minimum top-up quantity implied by the current UI rule: about 5,000 actions;
- at `$0.001/action`, that is `$5` per minimum top-up;
- with current 2..10 max-top-up selector, a minimum-size auto-top-up configuration can cap automated extra spend at roughly `$10` to `$50` for that month;
- 20,000 total actions in a Scale month would therefore require roughly one 5,000-action / $5 top-up if the server returns the standard rate and minimum after purchase.

Derived Business example confirmed by the current live trial subscription:
- quota: 100,000;
- server minimum recharge quantity: 33,330 actions;
- current rate: `$0.001/action`;
- production UI rounds the editable dollar amount to whole dollars, so minimum displayed top-up is about `$34` / ~34,000 actions.

Important: these are current production mechanics, not a contractual price guarantee. The authoritative values for a paid organization are the subscription fields and Billing page at the time of purchase.

## 2026-10-01 affiliate / reseller interpretation

Public affiliate program evidence:
- affiliate signup is free and does not require being a HookMyApp customer;
- direct referrals earn 20% recurring commission on each legitimate referred customer's payments for the life of the subscription;
- the commission base includes subscription price, add-ons, metered usage/overages, and annual prepay, net of discounts and excluding tax/VAT;
- attribution window is 90 days;
- payout is monthly Net-30 with a $50 minimum;
- self-referrals and accounts controlled by the affiliate are prohibited;
- public terms mention `master affiliates` and a bounded recruitment override, but do not publish the override percentage/qualification mechanics.

Product interpretation:
- affiliate status is a referral/commission relationship, not a HookMyApp product plan;
- it does not reduce the price of the affiliate's own HookMyApp organization through self-referral;
- Vitreum customer workspaces inside one paid HookMyApp organization are not separate referred paying HookMyApp customers, so they do not themselves create affiliate commission;
- no public reseller/retail/white-label account tier was found in the current public site/docs scan;
- affiliate terms do not grant CNAME, branding, BYO Meta app, reseller rights, or white-label feature entitlements.

## Plans

| Plan | Monthly price | Annual price | Included Actions | Channels | Customer workspaces |
|---|---:|---:|---:|---|---|
| Trial | Free for 7 days | — | 100,000 during trial | Unlimited | subject to org customer cap |
| Build | $1 | $10/year | 200/month | Unlimited | subject to org customer cap |
| Scale | $24 | $240/year | 15,000/month | Unlimited | historical support reported 100 customers/org; revalidate |
| Business | $97 | $970/year | 100,000/month | Unlimited | historical support reported 100 customers/org; revalidate |
| Custom | vendor quote | vendor quote | custom | vendor-confirmed | discuss before >100 customers |

Sources:
- official billing reference;
- current public pricing;
- HookMyApp support ticket sup_281.

## Organization pooling

- One subscription covers the organization.
- Actions are pooled across all customer workspaces and channels.
- Workspace/channel usage is still visible for attribution.
- HookMyApp support confirmed channels are unlimited and customer workspaces are capped at 100 per organization today.

## What consumes an Action

| Operation | Vendor definition | Live delta | Current evidence |
|---|---:|---:|---|
| Connect / reconnect Instagram | free | 0 | LIVE_PROVEN |
| Receive DM | free | 0 | LIVE_PROVEN |
| Receive comment/event | free | 0 | LIVE_PROVEN |
| Profile/media/history reads | free | 0 | LIVE_PROVEN |
| Insights reads | free | 0 | LIVE_PROVEN |
| Successful outbound DM | 1 | +1 | LIVE_PROVEN |
| Public comment reply | 1 | +1 | LIVE_PROVEN |
| Private comment reply | 1 | +1 | LIVE_PROVEN |
| Hide comment | 1 | +1 | LIVE_PROVEN |
| Unhide comment | 1 | +1 | LIVE_PROVEN |
| Delete comment | free | successful delete confirmed; second duplicate delete rejected | LIVE_PROVEN + SUPPORT_CONFIRMED |
| Mark seen | free behavior observed | 0 | LIVE_PROVEN |
| Failed send/write | free | 0 where tested | LIVE_PROVEN |
| Image publish | 1 final publish | +1 | LIVE_PROVEN |
| Reel publish | 1 final publish | +1 in observed sequence | LIVE_PROVEN |
| Story publish | 1 final publish | +1 | LIVE_PROVEN |
| Carousel publish | 1 final publish | +1 | LIVE_PROVEN |
| Failed/ineligible publish | free | 0 where tested | LIVE_PROVEN |
| Upload/draft/container work before final publish | free | no extra Action observed/expected | DOCUMENTED + LIVE sequence evidence |

## Quota exhaustion and overflow

SUPPORT_CONFIRMED from sup_281:

- Default at quota: hard stop with `CHANNEL_USAGE_LIMIT_EXCEEDED`. Locally captured official guidance disagrees on whether the HTTP status is 403 or 429; branch on the machine code rather than assuming one status.
- Auto top-up can automatically buy extra Actions with a monthly spend cap.
- Auto-upgrade can move to the next plan.
- A card on file is required for either automation.
- Extra Actions are available through auto top-up without changing plan.
- There is no one-off manual overage purchase.
- Upgrade applies immediately and is prorated.
- Downgrade applies at the end of the billing period.

Still unknown from the latest support reply:
- exact top-up unit size and unit price;
- any minimum/maximum top-up increments beyond dashboard-exposed fields.

## Rate limits

SUPPORT_CONFIRMED from sup_281:

- 600 requests/minute per connection.
- Rate limits are per channel / per Instagram account rather than pooled across customers.
- Support cited relevant Meta-side examples:
  - 50 publishes per 24 hours;
  - 750 private comment replies per hour;
  - 2 conversation-API requests per second.

Treat Meta limits as platform rules that may vary by endpoint/account and re-check before hard-coding them into product limits.

## Per-customer cost attribution

HookMyApp bills at organization level, so Vitreum should keep its own tenant ledger.

Recommended accounting unit:

```text
tenant_id
workspace_id
channel_id
operation_type
provider_request_id
billable_action_delta
timestamp
result
```

For a customer in a month:

```text
customer_actions =
    successful outbound messages
  + successful public/private comment replies
  + successful hide/unhide operations
  + successful final publishes
  + any other vendor-confirmed billable audience-reaching mutations
```

Do not count inbound events, reads, insights, connection/reconnection, failed sends or delete as Actions unless future evidence changes.

## Scale economics examples

For 10 customers on Scale:

- 15,000 pooled Actions/month.
- Equal average = 1,500 Actions/customer/month.
- Equal 30-day average = about 50 Actions/day/customer, but this leaves no headroom.

Safer scenario table:

| Avg billable Actions/customer/day | 10 customers/month | Approx Scale utilization |
|---:|---:|---:|
| 10 | 3,000 | 20% |
| 20 | 6,000 | 40% |
| 30 | 9,000 | 60% |
| 40 | 12,000 | 80% |
| 50 | 15,000 | 100% |
| 100 | 30,000 | 200% |

Publishing is additive. Example: 30 publishes/customer/month adds 300 Actions across 10 customers.

Pricing to Vitreum customers should therefore not assume an equal share of the pooled plan. Meter actual tenant Actions, forecast heavy-tail usage, and add a commercial buffer.


## Optimization closeout plan

For the final decision, extend this index from a billing table into an endpoint-level usage ledger. For every Admin/Coach/Studio HookMyApp operation record:

`product capability -> official endpoint/surface -> provider call sequence -> Action delta -> failure delta -> rate-limit semantics -> preferred Vitreum runtime path`.

Rules:
- event-driven inbound delivery instead of polling where HookMyApp already delivers the event;
- use free profile/media/history/insight reads whenever product state requires them; do not suppress useful reads merely to reduce traffic;
- avoid duplicate successful mutations through idempotency/deduplication because each real repeated audience-reaching mutation can be another Action;
- publishing preparation/container/upload steps may be used as required; billing is attached to the successful final publish according to current evidence;
- do not retry permanent Meta rejections; retry transient errors only according to provider semantics;
- treat connect/reconnect/control-plane operations as free unless newer evidence changes the rule;
- never turn provider plan allowance into a Vitreum product ceiling. Provider usage informs plan selection and customer pricing, not feature truncation.

Decision-critical remaining commercial unknown: exact Scale auto-top-up unit/price. Resolve from dashboard/public documentation/current product surfaces before final economics if top-up is a candidate cheaper than plan upgrade; do not contact vendor support.

- Channel disconnect: official CLI control-plane operation (`POST /meta/channels/{id}/disconnect`); current public OpenAPI omits the route. Treat as control-plane/non-audience mutation for architecture. Billing delta remains to be captured from the user's first controlled disconnect during the final Action-ledger phase rather than assumed from CLI semantics.
