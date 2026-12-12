# Vitreum Authentication Boundary Decision

Status: 2026-10-02. Authentication is deliberately separated from Instagram authorization.

## Boundary

- Vitreum login/authentication answers: "Who is this Vitreum user?"
- Zernio Instagram connect answers: "Which Instagram Professional account has this user authorized Vitreum to control?"

Do not use repeated Instagram OAuth as the normal Vitreum login/session mechanism. Instagram OAuth remains signup/account-link/reconnect authorization.

## Preferred future authentication order

1. WhatsApp OTP through Zernio Verify, if we decide the sender-number + Meta authentication-template cost/setup is acceptable.
2. Google Sign-In / OIDC as the simple federated fallback.
3. Conventional username/password only if neither external login path is selected for the release.

Passkeys are a later enhancement, not a release dependency.

## Zernio Verify facts

Official current contract:
- channels: sms, whatsapp
- destination: E.164 phone number
- code length: 4..8, default 6
- TTL: 1..15 minutes, default 10
- resend of the same active verification reuses the verification and sends a fresh code
- provider-enforced resend cooldown: 60 seconds with retryAfterSeconds
- 5th wrong attempt settles max_attempts_reached
- successful code is single-use and becomes approved
- verification.approved and verification.failed webhooks exist
- WhatsApp uses a Meta AUTHENTICATION template with copy-code button
- first use creates zernio_verify_code and may return template_pending until Meta approves it
- Zernio stores only the code hash
- production Verify requires usage-based billing
- WhatsApp requires a connected WhatsApp sender number and Meta bills authentication-template delivery directly to the WABA

These limits are provider contract and must not be replaced by tighter local limits.

## Release scope

Do not add authentication-provider implementation to the current Zernio transport acceptance work. Finish the Instagram provider decision first. The PoC session cookie remains test scaffolding only and must not be confused with final customer authentication.
