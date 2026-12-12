# Vitreum test proxy-route bundle

This directory contains the repository-tracked **encrypted proxy-route bundle** used by the Instagram QA runtime.

Canonical bundle:

`poc/instagram_connection/test_credentials/instagram_test_accounts.enc`

Despite the legacy filename, this file is now **route-only**. Its JSON payload contains only the `proxy_routes` map. It must not contain `vitreum_1`, `vitreum_2`, `vitreum_customer`, usernames, or account passwords.

Current route id: `flame_trial_premium`.

The Fernet key remains outside Git in the Developer credential store under stable identity `instagram.test_bundle_key`.

QA Instagram username/password authority is separate and lives only in the three Developer credential records documented in `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`:

- `instagram.vitreum_1`
- `instagram.vitreum_2`
- `instagram.vitreum_customer`

Do not recreate a second account credential store here or elsewhere. Route material and account login material have separate owners and separate sources of truth.
