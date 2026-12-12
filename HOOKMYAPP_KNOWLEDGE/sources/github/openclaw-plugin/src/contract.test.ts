import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import type { ChannelPlugin } from "openclaw/plugin-sdk/channel-core";
import type { ChannelMessageAdapterShape } from "openclaw/plugin-sdk/channel-outbound";
import { CHANNEL_ID } from "./constants.js";
import { resolveAccount, type ResolvedAccount } from "./config.js";
import { hookMyAppWhatsAppPlugin } from "./channel.js";

/**
 * Task 15 / carried review debt (2): the pinned release (PINS.md, "contract-test
 * runner" section) exports NO public contract-test runner —
 * `openclaw/plugin-sdk/channel-contract-testing` and `channel-test-helpers` are not
 * in the package's `exports` map for openclaw@2026.7.1-2. Per spec decision (a),
 * this file is our own contract-shaped substitute, hand-written against the real
 * pinned type declarations instead of an SDK-provided runner.
 *
 * The line below is the compile-time half of the contract: assigning the plugin
 * object to the real imported `ChannelPlugin` type. It is enforced by
 * `tsconfig.contract.json` (wired into `npm run build` — see package.json), NOT by
 * vitest (vitest/esbuild strips types without checking them, so a type-only
 * assertion inside a `*.test.ts` file is otherwise never actually checked).
 */
const _typeCheck: ChannelPlugin<ResolvedAccount> = hookMyAppWhatsAppPlugin;
void _typeCheck;

const __dirname = dirname(fileURLToPath(import.meta.url));
const manifest = JSON.parse(
  readFileSync(join(__dirname, "..", "openclaw.plugin.json"), "utf8"),
) as { id: string; channels: string[]; channelEnvVars: string[] };

describe("SDK channel contract (hand-written substitute — no runner exported by this pin)", () => {
  it("plugin object structurally satisfies ChannelPlugin (see compile-time _typeCheck above)", () => {
    expect(hookMyAppWhatsAppPlugin.id).toBe(CHANNEL_ID);
  });

  it("message adapter declares only what it implements: text+media true, replyTo false, no payload/poll", () => {
    const durable = hookMyAppWhatsAppPlugin.message.durableFinal as
      | { capabilities: { text: boolean; media: boolean; replyTo: boolean } }
      | undefined;
    expect(durable?.capabilities).toEqual({ text: true, media: true, replyTo: false });
    const send = hookMyAppWhatsAppPlugin.message.send as ChannelMessageAdapterShape["send"];
    expect(typeof send?.text).toBe("function");
    expect(typeof send?.media).toBe("function");
    expect(send?.payload).toBeUndefined();
    expect(send?.poll).toBeUndefined();
  });

  it("chat-turn capabilities.reply (can reply to a turn) is distinct from message replyTo (WhatsApp reply-context threading)", () => {
    // Two different concepts share the word "reply" — assert both explicitly so they can't
    // silently drift into looking like the same flag (cf. this repo's Verify-Token/HMAC discipline).
    expect(hookMyAppWhatsAppPlugin.capabilities.reply).toBe(true);
    const durable = hookMyAppWhatsAppPlugin.message.durableFinal as { capabilities: { replyTo: boolean } } | undefined;
    expect(durable?.capabilities.replyTo).toBe(false);
  });

  it("manifest channelEnvVars align exactly with config.ts's env fallback names", () => {
    const account = resolveAccount(undefined, "default", {
      META_GRAPH_API_URL: "g",
      WHATSAPP_ACCESS_TOKEN: "t",
      WHATSAPP_PHONE_NUMBER_ID: "p",
      WEBHOOK_HMAC_SECRET: "h",
      VERIFY_TOKEN: "v",
      HOOKMYAPP_CHANNEL_ID: "c",
    });
    expect(account).toMatchObject({
      metaGraphApiUrl: "g",
      accessToken: "t",
      phoneNumberId: "p",
      webhookHmacSecret: "h",
      verifyToken: "v",
      channelId: "c",
    });
    expect([...manifest.channelEnvVars].sort()).toEqual(
      [
        "META_GRAPH_API_URL",
        "WHATSAPP_ACCESS_TOKEN",
        "WHATSAPP_PHONE_NUMBER_ID",
        "WEBHOOK_HMAC_SECRET",
        "VERIFY_TOKEN",
        "HOOKMYAPP_CHANNEL_ID",
      ].sort(),
    );
  });

  it("openclaw.plugin.json parses and its channel id matches constants.CHANNEL_ID", () => {
    expect(manifest.id).toBe(CHANNEL_ID);
    expect(manifest.channels).toEqual([CHANNEL_ID]);
  });
});
