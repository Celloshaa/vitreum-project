---
name: hookmyapp-whatsapp-setup
description: Connect a HookMyApp WhatsApp channel to this OpenClaw instance — doctor, setup, transport, verify. Use when the user asks to set up WhatsApp via HookMyApp, connect a hookmyapp channel, or fix hookmyapp-whatsapp webhook/allowlist issues.
---

# HookMyApp WhatsApp setup

Agent-driven runbook. `hookmyapp login` is interactive and HUMAN-ONLY — if the CLI
is not authenticated, stop and ask the human to run it in their terminal.

## 1. Diagnose first

    openclaw hookmyapp-whatsapp doctor --json

Read `checks` + `nextSteps`. If everything is `ok`/`available` and webhookRegistration
is `ok`, setup is done — skip to step 4.

## 2. Prerequisites

- `npx -y @gethookmyapp/cli@0.14.1 --version` works (the plugin also bundles it).
- Human has run `hookmyapp login` and has at least one WhatsApp channel
  (`hookmyapp channels list`). If not: send them to https://docs.hookmyapp.com.

## 3. Setup

    openclaw hookmyapp-whatsapp setup --channel <ch_...> --write-config \
      --allow-from <their-whatsapp-number> --json

- Default-closed: ALWAYS pass `--allow-from` with the human's number. Only use
  `--dm-security open` if the human explicitly asks (dev only) — warn them.
- Multi-account: add `--account <id>`; its webhook path is `/hookmyapp/webhook/<id>`.

Then start the transport. **Default (no public URL needed — lead with this):**

    hookmyapp channels listen <ch_...> --port <openclaw-gateway-port> --path /hookmyapp/webhook

This provisions a Cloudflare Tunnel from HookMyApp's side and pipes webhooks to the
local gateway; signature headers pass through verbatim. Keep it running (24/7 supported).

**Alternative (server with public HTTPS):**

    openclaw hookmyapp-whatsapp setup --channel <ch_...> --write-config --webhook-url https://host/hookmyapp/webhook --register-webhook

## 4. Verify

1. `openclaw hookmyapp-whatsapp doctor` — all checks ok.
2. Human sends a WhatsApp message from an allowlisted number to the channel's number.
3. Confirm the agent turn ran and the reply arrived on the phone.
4. If nothing arrives: check the `channels listen` terminal for the delivery; 401 there
   means HMAC secret mismatch — re-run setup to re-pull env.

Never print token or secret VALUES — doctor/setup already report available/missing.
