import {
  createMessageReceiptFromOutboundResults,
  defineChannelMessageAdapter,
  type ChannelMessageSendMediaContext,
  type ChannelMessageSendTextContext,
} from "openclaw/plugin-sdk/channel-outbound";
import { CHANNEL_ID, TEXT_CHUNK_LIMIT } from "./constants.js";
import type { ResolvedAccount } from "./config.js";
import { getClient, type HookMyAppClient, type SendOutcome } from "./hookmyapp-client.js";
import { normalizePhone } from "./targets.js";
import type { MediaKind } from "./webhook.js";

/** Split text at the WhatsApp 4096-char limit, preferring newline then space boundaries. */
export function chunkText(text: string, limit = TEXT_CHUNK_LIMIT): string[] {
  if (text.length <= limit) return [text];
  const chunks: string[] = [];
  let rest = text;
  while (rest.length > limit) {
    let cut = rest.lastIndexOf("\n", limit);
    if (cut < limit / 2) cut = rest.lastIndexOf(" ", limit);
    if (cut < limit / 2) cut = limit;
    chunks.push(rest.slice(0, cut));
    rest = rest.slice(cut).replace(/^[\s\n]+/, "");
  }
  if (rest) chunks.push(rest);
  return chunks;
}

export async function sendTextChunked(
  client: Pick<HookMyAppClient, "sendText">,
  account: ResolvedAccount,
  to: string,
  text: string,
): Promise<SendOutcome[]> {
  const results: SendOutcome[] = [];
  for (const chunk of chunkText(text)) {
    const outcome = await client.sendText(account.phoneNumberId, to, chunk);
    results.push(outcome);
    if (!outcome.ok) break; // don't spray remaining chunks after a failure
  }
  return results;
}

function requireAccount(resolve: (id: string) => ResolvedAccount | null, accountId: string): ResolvedAccount {
  const account = resolve(accountId);
  if (!account || !account.configured) {
    throw new Error(`hookmyapp-whatsapp account "${accountId}" is not configured (run: openclaw hookmyapp-whatsapp setup)`);
  }
  if (!account.enabled) {
    throw new Error(`hookmyapp-whatsapp account "${accountId}" is disabled`);
  }
  return account;
}

function requireTarget(raw: string): string {
  const to = normalizePhone(raw);
  if (!to) throw new Error(`invalid WhatsApp target: expected a phone number, got "${raw}"`);
  return to;
}

const MEDIA_EXT_KIND: Record<string, MediaKind> = {
  jpg: "image", jpeg: "image", png: "image", gif: "image",
  webp: "sticker", // ponytail: WhatsApp stickers are always webp, but not every webp is a sticker — no signal on ctx to disambiguate; upgrade if a real caller needs plain webp images.
  mp4: "video", mov: "video", webm: "video",
  mp3: "audio", ogg: "audio", oga: "audio", opus: "audio", aac: "audio", m4a: "audio",
};

/** Infer WhatsApp media kind from the URL extension (send ctx carries no explicit media type). */
export function inferMediaKind(mediaUrl: string, forceDocument?: boolean): MediaKind {
  if (forceDocument) return "document";
  const ext = mediaUrl.split(/[?#]/, 1)[0].split(".").pop()?.toLowerCase() ?? "";
  return MEDIA_EXT_KIND[ext] ?? "document"; // document fallback for unknown types (D5)
}

/**
 * Current-API message adapter (D5). Capabilities declared = capabilities delivered:
 * text + media only; no replyTo threading (WhatsApp reply-context not wired in v1).
 * Contract-tested by the SDK in Task 15.
 */
export function createMessageAdapter(resolve: (accountId: string) => ResolvedAccount | null) {
  return defineChannelMessageAdapter({
    id: CHANNEL_ID,
    durableFinal: { capabilities: { text: true, media: true, replyTo: false } },
    send: {
      text: async (ctx: ChannelMessageSendTextContext) => {
        const account = requireAccount(resolve, ctx.accountId ?? "");
        const client = await getClient(account);
        const to = requireTarget(ctx.to);
        const results = await sendTextChunked(client, account, to, ctx.text);
        const failed = results.find((r) => !r.ok);
        if (failed) throw new Error(`WhatsApp send failed (${failed.status ?? "network"}): ${failed.error ?? "unknown"}`);
        return {
          messageId: results[results.length - 1]?.messageId ?? "",
          receipt: createMessageReceiptFromOutboundResults({
            kind: "text",
            results: results.map((r) => ({ channel: CHANNEL_ID, messageId: r.messageId, conversationId: to })),
          }),
        };
      },
      media: async (ctx: ChannelMessageSendMediaContext) => {
        const account = requireAccount(resolve, ctx.accountId ?? "");
        const client = await getClient(account);
        const to = requireTarget(ctx.to);
        const kind = inferMediaKind(ctx.mediaUrl, ctx.forceDocument);
        const result = await client.sendMediaByUrl(account.phoneNumberId, to, ctx.mediaUrl, kind, ctx.text || undefined);
        if (!result.ok) throw new Error(`WhatsApp media send failed (${result.status ?? "network"}): ${result.error ?? "unknown"}`);
        return {
          messageId: result.messageId ?? "",
          receipt: createMessageReceiptFromOutboundResults({
            kind: "media",
            results: [{ channel: CHANNEL_ID, messageId: result.messageId, conversationId: to }],
          }),
        };
      },
    },
    // No `receive` override: this plugin's inbound flow is a separate webhook-driven
    // path (inbound.ts's dispatchInboundEvent -> runtime.channel.inbound.run), not this
    // message adapter's durable-receive facet. defineChannelMessageAdapter's own default
    // (manual/manual — see dist/channel-outbound-DkdAAOhG.js) applies unmodified.
    // The brief's "durable"/["durable"] value here does not typecheck: the real
    // ChannelMessageReceiveAckPolicy union is "after_receive_record" | "after_agent_dispatch"
    // | "after_durable_send" | "manual" (verified via node_modules/openclaw/dist/types-CDwyssK_.d.ts) —
    // a Step-0-class delta the brief/PINS.md did not flag, caught here by `npm run build`.
  });
}
