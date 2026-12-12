# E2E smoke: fresh install -> WhatsApp text -> agent reply

This is a manual runbook, not an automated test. Do NOT attempt a live run as
part of a normal coding/CI session — it requires a real HookMyApp workspace,
a real WhatsApp number, and human judgment ("did a reply actually arrive on
my phone"). Run it before publishing a release, or after a change that
touches `src/http.ts`, `src/webhook.ts`, `src/inbound.ts`, `src/outbound.ts`,
`src/cli.ts`, or `src/index.ts`.

Prereqs: a HookMyApp workspace with one WhatsApp channel (sandbox is fine),
`hookmyapp login` done, OpenClaw installed, your own WhatsApp number handy.

1. Build and install the packed tarball:
   ```bash
   npm pack
   openclaw plugins install npm-pack:./gethookmyapp-openclaw-0.1.0.tgz
   ```
2. Connect a channel and write config:
   ```bash
   openclaw hookmyapp-whatsapp setup --channel <ch_...> --write-config --allow-from <your-number>
   ```
3. In a second terminal, start the local transport:
   ```bash
   hookmyapp channels listen <ch_...> --port <gateway-port> --path /hookmyapp/webhook
   ```
4. Confirm health:
   ```bash
   openclaw hookmyapp-whatsapp doctor
   ```
   Every check should read `ok`/`available` (no `missing`).
5. Send "ping" from your WhatsApp to the channel's number.
6. **PASS** = an agent reply arrives on your phone within one turn.
7. Negative check — allowlist enforcement: from a NON-allowlisted number, send
   "ping" -> no reply (default-closed, per D7).
8. Negative check — HMAC enforcement: an unsigned request is rejected.
   ```bash
   curl -i -X POST http://localhost:<gateway-port>/hookmyapp/webhook \
     -d '{}' -H 'content-type: application/json'
   ```
   Expect `401`.

If any step fails, do not publish — see `docs/superpowers/specs` (in the
HookMyApp monorepo) for the original design decisions (D2 transport, D3 env
contract, D7 security) before changing behavior to make the smoke pass.

## Run log

Record each real run here: date, `openclaw --version`, channel id, pass/fail
per step, and a one-line note on anything unexpected.

| Date | OpenClaw version | Channel id | Result | Notes |
|------|------------------|------------|--------|-------|
| _(none yet — first real run pending)_ | | | | |
