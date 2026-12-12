# Vitreum GAP-009 — Autonomous One-Time Onboarding and Session-Custody Research

Date: 2026-11-26
Status: architecture research only; no customer deployment and no new Instagram login/action performed.

> **Current authority note — 2026-12-03:** This file remains architecture research/evidence. Its persistent-browser/profile concept remains relevant, but any pinned/per-customer route assumption and any particular customer login-presentation mechanism are research options, not current product decisions. Current authority uses Developer Browser as the co-located runtime behind Vitreum's generic browser boundary, one durable profile per customer, shared egress/IP initially, cross-host profile restore as a required unproven gate, and an intentionally undecided second-login presentation.

## 1. Product requirement

Vitreum's unsupported Community fallback is valuable only if it remains an automation product:

- the customer may perform a one-time activation/login/2FA step;
- after successful activation, routine FOLLOW / LIKE / COMMENT execution is server-side and autonomous;
- the customer does not keep a browser, PC, phone or companion agent online;
- the customer returns only when Instagram itself invalidates, challenges or explicitly requires reauthentication.

This is separate from normal Zernio OAuth. Existing Vitreum/Zernio evidence establishes that Zernio owns the official Meta/Instagram credential lifecycle and does not expose a reusable private/mobile session or raw Instagram credential to Vitreum. Therefore unsupported autonomous writes require a separate fallback authentication/session state.

## 2. Common security model for every fallback candidate

### 2.1 Account state is a credential

The durable fallback state — private-mobile settings/cookies, browser profile, or Android app/device data — is authentication-sensitive material even when no plaintext password is stored.

It must be treated as a credential:
- envelope-encrypted at rest with a managed KMS/secret-store key;
- tenant/account scoped;
- never placed in Git, docs, normal logs, analytics or model context;
- accessed only by the worker holding the per-account execution lease;
- versioned and bound to the expected Vitreum tenant, expected Instagram identity and network-route ID;
- deleted/revoked when Advanced Community Actions are disabled or the customer requests account deletion, to the extent the underlying session can be invalidated;
- never copied between customers.

Proxy credentials are stored separately as secret references, not embedded into the Instagram session/profile artifact.

NIST session guidance is useful as a general security principle: a session should allow continued authenticated use without repeatedly presenting the primary credential, and session monitoring may consider device/browser/network characteristics. It is not evidence that Instagram itself follows NIST session semantics.

References:
- https://pages.nist.gov/800-63-4/sp800-63b/session/
- https://pages.nist.gov/800-63-4/sp800-63b/

### 2.2 Bind network identity before bootstrap

RS3 found the best current network candidate to be one account-pinned dedicated static ISP/static-residential route.

For a fair and stable fallback bootstrap:
1. allocate the intended `network_route_id`;
2. validate the route non-destructively;
3. establish the fallback Instagram session on that route;
4. keep the same route for normal use and restart recovery;
5. never rotate the route in response to Instagram failure/challenge.

A deliberate route migration is an operator-controlled recovery event, not an automatic retry mechanism.

### 2.3 No retained password

Vitreum should not retain the Instagram password or OTP after successful bootstrap.

If a future reconnect is required:
- mark the fallback connection `reconnect_required` / `attention_required`;
- pause writes;
- ask the customer to perform the reconnect flow again;
- do not silently fresh-login from a stored password.

This minimizes long-lived credential custody and prevents login-loop behavior.

## 3. Candidate A — Private-mobile one-time bootstrap

Reference implementation family:
- https://github.com/subzeroid/instagrapi
- https://subzeroid.github.io/instagrapi/usage-guide/interactions.html
- https://subzeroid.github.io/instagrapi/usage-guide/configuration.html
- https://subzeroid.github.io/instagrapi/usage-guide/challenge_resolver.html

### 3.1 What the customer does once

```text
Customer enables Advanced Community Actions
  -> Vitreum allocates account network route
  -> secure one-time fallback connection form
  -> customer enters Instagram username/password
  -> if requested, customer enters Instagram 2FA/verification code
  -> fallback worker authenticates through the selected private-mobile client
  -> successful session/settings captured
  -> plaintext password/OTP discarded
  -> encrypted session/device state persisted
```

The one-time form must:
- disable request/body logging for credential fields;
- never send password/OTP to analytics, AI, error reporting or ordinary logs;
- use TLS and server-side CSRF/session protections;
- keep credential values only for the minimum lifetime of the bootstrap request/worker transaction.

### 3.2 What Vitreum stores

instagrapi explicitly supports `get_settings`, `dump_settings`, and `load_settings`; its settings include session/auth state, cookies, device settings, UUIDs, user agent, locale/timezone and related identity information. The project recommends login once and reuse saved settings rather than re-login on every run.

Persist:
```text
fallback_account_state
  tenant_id
  instagram_account_id / expected_username
  engine = instagrapi|aiograpi
  encrypted_session_settings
  device_profile_version
  network_route_id
  observed_egress_ip
  state_version
  created_at / last_validated_at
  status
```

Do not persist:
- plaintext password;
- OTP;
- arbitrary login screenshots;
- raw exception strings if they may contain secrets.

### 3.3 Routine autonomous action

```text
typed ActionIntent
  -> tenant/policy authorization
  -> acquire account execution lease
  -> load/decrypt saved session/device state
  -> attach pinned network route
  -> optional cheap non-write identity/session validation
  -> deterministic Follow/Like/Comment
  -> deterministic read-back
  -> persist refreshed encrypted session state
  -> audit result
  -> release lease
```

The worker can be completely absent while the account is idle.

### 3.4 Reconnect

Typed stop states such as LoginRequired, ChallengeRequired, FeedbackRequired, PleaseWaitFewMinutes, AccountSuspended or equivalent restriction conditions:
- pause writes;
- preserve forensic status without logging secrets;
- do not rotate network identity;
- do not automatically re-submit credentials;
- request customer reactivation only when a new login/verification step is genuinely required.

### 3.5 Tradeoff

Advantages:
- simplest server-side bootstrap and worker architecture;
- lightest state/runtime among the three candidates;
- direct library support for durable settings/session/device identity.

Cost/risk:
- Vitreum application explicitly receives the Instagram password/2FA value transiently during bootstrap;
- private/mobile protocol remains unofficial and therefore requires the strongest live safety qualification.

## 4. Candidate B — Persistent browser bootstrap

Primary browser reference:
- https://playwright.dev/docs/api/class-browsertype

### 4.1 What the customer does once

```text
Customer enables Advanced Community Actions
  -> Vitreum allocates pinned route
  -> create isolated server-side browser profile
  -> launch a temporary remote browser session on Vitreum infrastructure
  -> customer interacts with instagram.com directly in that session
  -> customer completes login / 2FA
  -> verify expected Instagram identity
  -> close interactive bootstrap channel
  -> encrypt/persist the browser profile
```

A practical remote-interaction transport could be browser streaming/remote desktop/WebRTC/noVNC-style infrastructure. The exact transport is an implementation decision and must be evaluated for security and cost.

### 4.2 Credential-custody truth

This model reduces application-level credential handling because Vitreum does not need to parse the password into a private API client.

However it would be false to claim that Vitreum never handles the credential:
- the browser runs on Vitreum-controlled infrastructure;
- keystrokes/input traverse the remote-input channel and exist transiently in browser/OS memory.

Therefore:
- no keylogging/recording;
- no session video capture during credential entry unless explicitly redacted and necessary;
- no browser devtools/network logging of credential submissions;
- remote-session transport must be authenticated, encrypted and short-lived.

### 4.3 What Vitreum stores

Playwright persistent context uses a user-data directory that retains cookies and local storage.

Persist:
- encrypted isolated browser user-data directory/profile;
- profile/runtime version metadata;
- expected Instagram identity;
- pinned network-route ID;
- last validation time/status.

No plaintext password/OTP is retained.

### 4.4 Routine autonomous action

```text
ActionIntent
  -> account lease
  -> attach route
  -> decrypt/mount profile
  -> launch modern Chrome persistent context
  -> verify logged-in expected account
  -> deterministic UI action + read-back
  -> close browser
  -> encrypt/store updated profile
  -> audit
```

The customer browser/device is not involved.

### 4.5 Reconnect

If Instagram redirects to login/challenge:
- stop writes;
- keep the current profile for diagnostics/reconnect;
- open a new authenticated remote bootstrap session for that customer;
- customer completes only the required Instagram reauthentication;
- revalidate expected identity;
- persist the updated profile.

### 4.6 Tradeoff

Advantages:
- does not require Vitreum business logic to collect/store an Instagram password field after bootstrap;
- uses real instagram.com session/profile state;
- profile can remain dormant on disk while Chrome is off.

Costs:
- remote interactive bootstrap infrastructure;
- browser profile is a large sensitive credential artifact;
- Instagram Web DOM maintenance;
- account-safety advantage over private-mobile is unproven.

## 5. Candidate C — Official Instagram Android-app bootstrap

Primary state reference:
- https://developer.android.com/studio/run/emulator-snapshots
- https://developer.android.com/studio/run/managing-avds
- https://appium.io/docs/en/latest/ecosystem/drivers/

### 5.1 What the customer does once

```text
Customer enables Advanced Community Actions
  -> Vitreum allocates pinned route
  -> create isolated Android account state (AVD or qualified Android container)
  -> launch official Instagram app
  -> present authenticated remote display/input session to customer
  -> customer enters Instagram login / 2FA in the official app
  -> verify expected Instagram identity
  -> close interactive bootstrap
  -> persist/encrypt Android app/device state
```

### 5.2 Credential-custody truth

As with Browser, Vitreum need not parse or persist a password field, but credentials still transit the remote-input/Android runtime and exist transiently in controlled infrastructure.

No recording/keylogging or credential-bearing screenshots/logs should be retained.

### 5.3 What Vitreum stores

Depending on hosting model:
- standard emulator: isolated AVD/data/snapshot state containing the logged-in Instagram app session;
- redroid/other qualified container: isolated persistent `/data`/overlay state;
- device/runtime version metadata;
- expected Instagram identity;
- pinned network-route ID;
- last validation/status.

This state is authentication-sensitive and encrypted at rest.

### 5.4 Routine autonomous action

```text
ActionIntent
  -> account lease
  -> attach route
  -> load isolated Android state
  -> launch official Instagram app
  -> verify expected logged-in account
  -> Appium/UiAutomator2 deterministic action
  -> read-back
  -> persist state
  -> stop Android slot
  -> audit
```

No customer device remains online.

### 5.5 Reconnect

On app login/challenge/checkpoint:
- stop automated writes;
- preserve the isolated state;
- create a temporary authenticated remote interaction session;
- customer completes the required official-app flow;
- validate identity and persist updated state.

### 5.6 Tradeoff

Advantages:
- customer enters credentials into the official Instagram app UI;
- Vitreum does not need to implement a password-based private client login call;
- closest to an ordinary official-app login interaction among the server-side options.

Costs:
- most infrastructure/runtime layers;
- remote Android streaming/control is additional infrastructure;
- state artifact is heavier;
- no evidence yet that an emulated/containerized official app has lower restriction risk than Browser/private-mobile.

## 6. Tenant isolation and execution authorization

For all three models, the following is binding:

```text
Vitreum tenant/user
  -> canonical connected social-account mapping
  -> fallback account record
  -> expected Instagram identity
  -> encrypted state reference
  -> network_route_id
  -> execution lease
```

The browser/client must never supply an arbitrary fallback account ID as authorization.

Before every write:
1. authenticate Vitreum command/worker context;
2. resolve tenant-owned connected account server-side;
3. require enabled Advanced Community Actions;
4. require state = healthy;
5. acquire single-account execution lease;
6. load only that account's state and route;
7. verify expected actor identity when needed;
8. execute + read back;
9. store result and refreshed state.

Cross-tenant negative tests are mandatory before production.

## 7. Product lifecycle

### Enable Advanced Community Actions
- explain that these specific actions use a non-official fallback and carry residual platform/restriction risk;
- obtain explicit customer consent;
- perform one-time bootstrap;
- mark capability available only after identity/session validation.

### Normal Vitreum logout
- revokes Vitreum product session only;
- does not destroy the customer's social-provider connection or fallback session.

### Disable Advanced Community Actions
- stop scheduling fallback actions;
- invalidate/delete stored fallback state where technically possible;
- release its proxy/network-route secret assignment after a safe retention/revocation procedure;
- keep official Zernio connection unaffected.

### Instagram/Zernio disconnect
Official-provider disconnect and fallback disconnect are separate credentials. Product UX must make the distinction explicit and avoid leaving an unexpected autonomous fallback active if the customer intended to disconnect Instagram entirely.

Recommended product rule: a customer-level "Disconnect Instagram from Vitreum" disables both official Zernio binding and fallback Advanced Community Actions; low-level operator recovery may handle each credential separately.

### Delete workspace/account
- revoke product sessions;
- disable queued actions;
- destroy fallback encryption-key/state references and provider bindings according to product deletion policy;
- retain only minimal legally/security-required audit facts.

## 8. Reauthentication is not a normal recurring workflow

The expected UX target is:
```text
one-time activation
  -> autonomous operation
  -> no routine customer interaction
```

Reauthentication is exceptional:
- Instagram invalidates the session;
- challenge/checkpoint/2FA is required;
- customer changes password/security state;
- account identity no longer validates.

Vitreum must not manufacture periodic re-login requirements solely for implementation convenience.

## 9. Comparative onboarding matrix

| Dimension | Private-mobile | Persistent Browser | Official Android app |
| --- | --- | --- | --- |
| Customer routine presence | None | None | None |
| One-time customer interaction | Vitreum secure form + 2FA | remote instagram.com | remote official Instagram app |
| App explicitly receives password value | Yes, transiently | No business-logic parse; runtime still sees input | No business-logic parse; runtime still sees input |
| Password retained | No | No | No |
| Durable auth artifact | settings/cookies/device IDs | browser profile | app/device/AVD data |
| Worker complexity | Lowest | Medium | Highest |
| Remote interactive bootstrap infra | Simple web form | Required | Required |
| Account-safety advantage proven | No | No | No |
| Restart without customer | Supported by persisted settings if still valid | Supported by profile if still valid | Supported by app/device state if still valid |
| Reconnect when IG requires login | Customer one-time form | customer remote browser | customer remote Android |

## 10. RS5 conclusion

All three architectures can satisfy the core product UX: one-time customer activation followed by server-side autonomous routine execution.

The meaningful distinction is credential custody and operational burden:

1. **Private-mobile** is the simplest and cheapest bootstrap/worker shape but transiently gives the Vitreum application the Instagram password/2FA and uses an unofficial protocol.
2. **Persistent Browser** avoids an application-level password/login API and preserves a real browser profile, but requires a secure remote interactive login surface and DOM automation.
3. **Official Android app** gives the customer the official Instagram login UI and persists app/device state, but has the heaviest runtime/bootstrap infrastructure and no proven restriction-risk advantage yet.

Therefore no onboarding candidate should win solely on "we never store the password." None should store the password; Browser/Android still process credential input transiently on Vitreum-controlled infrastructure.

The production choice must be made after controlled QA compares actual session persistence, restriction/challenge behavior, resource cost and recovery burden.
