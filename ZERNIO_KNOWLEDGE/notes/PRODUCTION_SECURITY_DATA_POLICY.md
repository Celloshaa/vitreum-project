# Vitreum + Zernio Production Security, Session, Abuse, Retention and Database Policy

Status: FINAL BASELINE, 2026-10-02.
Scope: productionization of the selected Zernio transport boundary.

This note closes the earlier "decide later" items. Product/legal requirements may intentionally revise them, but an implementation agent no longer needs to invent defaults.

## 1. Authentication assurance baseline

Current Vitreum username/password login is single-factor.

Treat it as an AAL1-like web authentication session. Do not describe it as AAL2.

Primary standard: NIST SP 800-63B-4.

Current NIST AAL1 requirement/recommendation:

- a definite overall reauthentication timeout must exist;
- overall timeout SHOULD be no more than 30 days;
- inactivity timeout MAY be used but is not required at AAL1.

### Production baseline

- ordinary customer overall reauthentication ceiling: **30 days** after authentication/reauthentication;
- no independent shorter inactivity timeout by default for ordinary AAL1 sessions;
- explicit logout revokes immediately;
- password/authenticator replacement revokes or rotates affected sessions;
- recovery/security-sensitive events can force reauthentication immediately;
- sensitive/privileged product actions may require step-up independent of the normal session ceiling.

If product later becomes AAL2, use the current AAL2 NIST policy at implementation time. Current SP 800-63B-4 recommends no more than 24 hours overall and 1 hour inactivity.

## 2. Session architecture

Use server-side sessions.

Browser cookie contains an opaque random session secret only.

Server stores:

- session row id;
- user id;
- one-way representation/hash of the usable session secret;
- authentication/reauthentication timestamps;
- last activity where needed;
- revocation timestamp/reason;
- risk/device metadata only when justified.

Cookie:

- Secure;
- HttpOnly;
- SameSite=Lax baseline;
- host-only unless cross-subdomain product architecture requires otherwise;
- Path=/;
- no provider account/token or user PII encoded in the token.

Use at least 128 bits of unpredictable session entropy consistent with OWASP guidance. Prefer framework/CSPRNG-generated opaque identifiers.

Rotate session identity:

- on login;
- on reauthentication;
- on privilege change;
- after recovery from fixation/suspicious-session conditions.

Never log the usable session token. Log only a safe one-way correlation value if session-level incident correlation is needed.

## 3. CSRF

For the first-party browser architecture:

- SameSite cookie is defense in depth;
- enforce exact allowed Origin for state-changing endpoints;
- reject cross-origin state mutation;
- if future architecture intentionally supports cross-origin state-changing requests, introduce a standard CSRF token design rather than weakening Origin checks.

Zernio webhooks are authenticated by HMAC over raw body, not browser CSRF.

## 4. Login abuse / credential stuffing

Standards:

- OWASP Authentication Cheat Sheet;
- OWASP Credential Stuffing Prevention;
- OWASP Session Management.

Required controls:

- generic login failure response;
- account/login-identifier-aware failure telemetry;
- IP/network reputation as a signal, not sole identity;
- bot/automation signals at the edge;
- progressive/adaptive friction;
- step-up/MFA or challenge for elevated risk when available;
- alerting for distributed stuffing/spraying patterns;
- forgotten-password/recovery must remain usable and must not be defeated by an attacker intentionally locking a victim out.

### No hard-coded product lockout magic number

OWASP discusses thresholds/windows/durations but explicitly warns that lockout can be weaponized for denial of service.

Therefore:

- do not compile a permanent "after N attempts, lock forever" policy into domain code;
- WAF/risk-engine thresholds are deployment security configuration;
- tune them from measured attack/false-positive telemetry;
- temporary/exponential friction is preferable to a remotely triggerable permanent account lock;
- expose metrics so thresholds can be changed without a code release.

This is not "no abuse limit"; it is an adaptive, standards-grounded control rather than an arbitrary product constant.

## 5. Password policy

- Argon2id through maintained library policy;
- only password verifier/hash persisted;
- rehash when library policy changes;
- password itself is not normalized or silently transformed;
- login identifier normalization is separate;
- dummy-hash path for missing usernames reduces simple timing leakage;
- password reset/recovery invalidates appropriate sessions.

Before public production, add the product's password-quality policy from current NIST/OWASP guidance rather than a provider-specific Instagram rule.

## 6. Future stronger authentication

Preferred:

- WebAuthn/passkeys or another phishing-resistant method.

Optional:

- Zernio Verify SMS/WhatsApp as recovery or secondary factor after its commercial rate is explicitly known/accepted.

A connected Instagram/WhatsApp channel is never itself the product recurring authenticator.

## 7. Production relational database

Target: PostgreSQL.

Required tables/entities:

- users;
- external_identities;
- authenticators;
- sessions;
- provider_profiles;
- provider_accounts;
- provider_connection_attempts;
- provider_webhook_events;
- provider_event_audit;
- security_events;
- durable outbox/jobs;
- normalized messages/comments/posts/publishing jobs/analytics read models as required by product features.

Required uniqueness/integrity:

- UNIQUE(platform, platform_user_id);
- UNIQUE(provider, provider_account_id);
- unique active product login identifier;
- FKs enforce tenant ownership;
- provider account/profile bindings may not cross users;
- event_id is the webhook dedupe primary key.

The full suggested schema is in `ZERNIO_PRODUCTION_IMPLEMENTATION_SPEC.md`.

## 8. Webhook transaction

Transaction boundary:

1. signature verification over raw body;
2. insert provider event id/raw encrypted envelope;
3. duplicate -> no re-projection;
4. resolve tenant when possible;
5. apply minimal deterministic lifecycle projection;
6. enqueue outbox work for expensive processing;
7. commit;
8. return 2xx promptly.

Never call AI or long-running workflows in the webhook request transaction.

## 9. Raw provider-event retention

Zernio currently documents unified activity logs retained for **90 days**.

Vitreum production baseline:

- retain encrypted raw webhook envelopes for **90 days**;
- after 90 days purge raw payload/body;
- retain minimal non-content event audit/dedupe metadata.

Why 90 days is not arbitrary:

- it aligns Vitreum's raw incident evidence window with the provider-side diagnostic evidence window;
- retaining raw private messages/comments longer solely for debugging has no demonstrated product purpose.

If legal/privacy requirements demand a shorter period, they take precedence.

## 10. Minimal event audit after raw purge

Retain at minimum:

- provider event id;
- event type;
- tenant/user reference;
- provider account/profile reference where useful;
- event/receive time;
- signature verification result;
- projection/routing result.

Do not retain message/comment body in this minimal audit row.

Keeping the event id preserves dedupe/replay protection after raw-body purge.

## 11. Canonical customer data retention

Do not conflate transport-event retention with product data retention.

Normalized messages/comments/content/analytics:

- are product/customer data;
- are retained only while required for the feature, active customer relationship and legal/product policy;
- are deleted/anonymized on account/workspace deletion according to Vitreum deletion policy;
- do not automatically disappear after 90 days merely because the raw webhook envelope does.

Legal hold and statutory requirements can override deletion where applicable.

## 12. Provider logs are not the product audit store

Zernio 90-day logs are useful for:

- request ID correlation;
- webhook attempts/redelivery;
- HTTP provider errors;
- incident reconstruction.

Vitreum must maintain its own minimized audit/security records and not depend on provider log retention for product correctness.

## 13. Rate/abuse controls vs provider rate limits

Do not mix:

- **auth abuse controls** — protect Vitreum login;
- **Zernio API limits** — protect provider capacity;
- **Meta platform policy/quotas** — upstream channel limits.

On Zernio 429:

- obey provider `Retry-After`;
- queue/defers product action;
- no spin/retry storm.

Tenant fairness should be enforced by fair queueing/resource scheduling, derived from current provider headers/workload rather than a permanently copied 60/600/1200 global constant.

## 14. Event-first plus reconciliation

Primary state change source: signed lifecycle events.

Secondary reconciliation is required because provider docs explicitly state Meta disconnect notifications are best-effort.

Use health:

- initial connection/admin hydration;
- explicit user "check/recover";
- after a provider auth/token error;
- incident/operator reconciliation;
- optional production background reconciliation if operational evidence requires it.

Do not use a periodic browser polling loop.

A background reconciliation job, if adopted, is a separate operational control and its cadence must be documented from measured need/provider economics.

## 15. Secret storage

Production secrets live in a managed secret/KMS facility:

- Zernio master API key;
- optional profile-scoped keys;
- webhook signing secret;
- DB credentials;
- session hashing/encryption secrets;
- external authenticator secrets.

No secret in git, browser, analytics event or customer-visible API response.

## 16. Backups and deletion

Database production readiness requires:

- encrypted backups;
- restore drill;
- defined RPO/RTO at the hosting/product layer;
- deletion propagation to backups according to platform/legal design;
- provider disconnection/resource cleanup on customer deletion;
- account deletion never relies only on deleting browser cookies.

RPO/RTO numeric objectives are product/SLA decisions and are intentionally not invented here.

## 17. Production readiness status

The architectural defaults in this note are final enough to implement.

Remaining numeric controls that depend on future product/SLA/risk posture (e.g. WAF challenge threshold, RPO/RTO, optional background health-reconciliation cadence) are operational configuration decisions with explicit owners and telemetry, not missing hidden defaults in application code.
