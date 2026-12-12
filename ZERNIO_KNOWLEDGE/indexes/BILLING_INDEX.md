# Zernio Billing Index

Source authority: current official docs snapshot, 2026-10-01.

## Connected accounts

Graduated pricing:
- accounts 1–2: free via a $12 monthly connected-account credit; no card required;
- units 1–10 gross: $6/account-month;
- units 11–100: $3/account-month;
- units 101+: $1/account-month;
- self-service beyond 2,000 under current public terms.

The calculation is account-days / 30, then the graduated ladder, then the $12 monthly credit. Profiles do not count.

Examples:
- 2 full-month accounts: $0 connected-account charge.
- 10 full-month accounts: $48 net after the $12 credit.
- 20 full-month accounts: $78 net.

## Instagram-relevant usage meters

- Publishing: no per-post Zernio charge on current self-service pricing; platform/velocity limits still apply.
- Outbound messages: first 10,000/month free, then $0.0001/message. X DMs and SMS use their own billing rules.
- Managed ads: first 500 active ads free, then $0.01/active ad/month.
- Normal Instagram reads, analytics and inbox access are included in the connected-account model.

## Payment method

- Third connected social account without a payment method is blocked with HTTP 402 / `PAYMENT_REQUIRED`, reason `free_tier_exceeded`.
- Billing is self-service.
- Current docs describe card entry and Apple Pay / Google Pay / Link where available.
- Billing address is used for invoices; VAT/tax ID is optional.
- Adding a card itself does not create an immediate usage charge.
- Metronome produces invoices over Stripe.
- First accrued-usage charge threshold starts at $10 for fraud protection and grows for established customers.

## KYC / company status

No Instagram-specific KYC, business-verification, sales approval or legal-entity requirement was found for normal Zernio self-service use. KYC sections in the docs apply to regulated phone-number products, not the Instagram connection tested here.
