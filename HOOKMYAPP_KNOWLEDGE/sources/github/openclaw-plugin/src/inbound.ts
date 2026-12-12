import type { OpenClawConfig, PluginRuntime } from "openclaw/plugin-sdk/channel-core";
import type {
  AssembledInboundReply,
  ChannelInboundEventRunnerParams,
  InboundMediaFacts,
} from "openclaw/plugin-sdk/channel-inbound";
import { CHANNEL_ID } from "./constants.js";
import type { ResolvedAccount } from "./config.js";
import { getClient, type HookMyAppClient } from "./hookmyapp-client.js";
import { sendTextChunked, inferMediaKind } from "./outbound.js";
import { isAllowedSender } from "./targets.js";
import type { InboundEvent, InboundMediaRef, MediaKind } from "./webhook.js";

/**
 * All adapter-hook shapes below are DERIVED from the pinned SDK's own runner type
 * (`ChannelInboundEventRunnerParams` = `RunChannelTurnParams`, declared in
 * node_modules/openclaw/dist/inbound-reply-dispatch-2XmwceUu.d.ts:30 and
 * types-DaHgOqFX.d.ts ~7549-7930) rather than hand-rolled, so a pinned-SDK bump
 * that changes the turn contract fails this file's build instead of a live gateway.
 */
type RunnerParams = ChannelInboundEventRunnerParams<InboundEvent>;
type TurnAdapter = RunnerParams["adapter"];
export type PreflightHookResult = Awaited<ReturnType<NonNullable<TurnAdapter["preflight"]>>>;
type DeliveryAdapter = AssembledInboundReply["delivery"];

/** The slice of `OpenClawPluginApi` inbound dispatch needs — real SDK types, no hand-rolled shapes. */
export type InboundDispatchApi = {
  config: OpenClawConfig;
  runtime: { channel: PluginRuntime["channel"] };
};

export type PreflightDecision = { allow: true } | { allow: false; reason: string };

/** Allowlist admission — default-closed (D7); digits-only <-> E.164 equivalence (Kapso bug fixed). */
export function preflightDecision(account: ResolvedAccount, event: InboundEvent): PreflightDecision {
  if (account.dmSecurity === "open" || account.allowFrom.includes("*")) return { allow: true };
  if (account.allowFrom.length === 0) {
    return { allow: false, reason: "allowFrom is empty and dmSecurity is allowlist (default-closed)" };
  }
  return isAllowedSender(event.from, account.allowFrom)
    ? { allow: true }
    : { allow: false, reason: `sender not in allowFrom` };
}

/**
 * Preflight hook result for the SDK kernel: allow => undefined (kernel defaults to
 * `{kind:"dispatch"}`); deny => a `drop` admission with `recordHistory:false` so the
 * denied sender leaves no conversation-history trace (`ChannelTurnAdmission`,
 * types-DaHgOqFX.d.ts:7549).
 */
export function preflightAdmission(account: ResolvedAccount, event: InboundEvent): PreflightHookResult {
  const decision = preflightDecision(account, event);
  if (decision.allow) return undefined;
  return { kind: "drop", reason: decision.reason, recordHistory: false };
}

export interface ResolvedAttachment {
  buffer: Buffer;
  contentType: string;
  filename?: string;
}

/** Minimal logger seam (PINS.md `PluginLogger`) — inbound is the only layer that logs media failures. */
export interface InboundLogger {
  warn: (message: string) => void;
}

const noopLogger: InboundLogger = { warn: () => {} };

/**
 * media id -> gateway GET -> signed short-lived URL -> immediate download. null on any failure.
 * Failures are logged here (D5) naming the media kind + media id + failed step — NEVER the
 * signed URL, which is a bearer-less but still short-lived credential. hookmyapp-client.ts stays
 * logger-free; its catch-return-null contract is unchanged, this is purely a call-site concern.
 */
export async function resolveMediaAttachment(
  client: Pick<HookMyAppClient, "resolveMediaUrl" | "downloadMedia">,
  media: InboundMediaRef,
  logger: InboundLogger = noopLogger,
): Promise<ResolvedAttachment | null> {
  const url = await client.resolveMediaUrl(media.mediaId);
  if (!url) {
    logger.warn(`media resolution failed: kind=${media.kind} mediaId=${media.mediaId} step=resolveMediaUrl`);
    return null;
  }
  const dl = await client.downloadMedia(url);
  if (!dl) {
    logger.warn(`media download failed: kind=${media.kind} mediaId=${media.mediaId} step=downloadMedia`);
    return null;
  }
  return {
    buffer: dl.buffer,
    contentType: dl.contentType ?? media.mimeType ?? "application/octet-stream",
    filename: media.filename,
  };
}

/** Body text for the agent turn. Failed media downloads degrade to annotated text-only (D5). */
export function eventBodyText(event: InboundEvent, attachment: ResolvedAttachment | null): string {
  if (event.text !== undefined) return event.text;
  if (event.media) {
    if (attachment) return event.media.caption ?? "";
    return `[${event.media.kind} message — media unavailable]`;
  }
  return "";
}

/** WhatsApp media kinds -> the SDK's `InboundMediaFacts["kind"]` domain (stickers are webp images). */
const FACTS_KIND: Record<MediaKind, NonNullable<InboundMediaFacts["kind"]>> = {
  image: "image",
  sticker: "image",
  video: "video",
  audio: "audio",
  document: "document",
};

type SendClient = Pick<HookMyAppClient, "sendText" | "sendMediaByUrl">;

/**
 * `ChannelEventDeliveryAdapter` for the assembled turn: the SDK's buffered block
 * dispatcher calls `deliver(payload)` with a `ReplyPayload` and we send through the
 * EXISTING outbound send path (sendTextChunked / sendMediaByUrl). Send failures throw —
 * the dispatcher routes them to `onError`, which logs via the threaded logger.
 */
export function createDeliveryAdapter(
  account: ResolvedAccount,
  to: string,
  client: SendClient,
  logger: InboundLogger,
): DeliveryAdapter {
  return {
    deliver: async (payload) => {
      const text = payload.text ?? "";
      const urls = payload.mediaUrls ?? (payload.mediaUrl ? [payload.mediaUrl] : []);
      const messageIds: string[] = [];
      // ponytail: text chunks first, then media without caption — always correct; captioned
      // single-media delivery is a UX upgrade if anyone asks.
      if (text) {
        const results = await sendTextChunked(client, account, to, text);
        const failed = results.find((r) => !r.ok);
        if (failed) throw new Error(`WhatsApp send failed (${failed.status ?? "network"}): ${failed.error ?? "unknown"}`);
        for (const r of results) if (r.messageId) messageIds.push(r.messageId);
      }
      for (const url of urls) {
        const result = await client.sendMediaByUrl(account.phoneNumberId, to, url, inferMediaKind(url));
        if (!result.ok) throw new Error(`WhatsApp media send failed (${result.status ?? "network"}): ${result.error ?? "unknown"}`);
        if (result.messageId) messageIds.push(result.messageId);
      }
      return { messageIds };
    },
    onError: (err, info) => logger.warn(`reply delivery failed (kind=${info.kind}): ${String(err)}`),
  };
}

/**
 * Full inbound dispatch through the REAL SDK turn kernel (`runtime.channel.inbound.run`).
 *
 * SECURITY ORDER (P1-7a): the kernel invokes `preflight` strictly BEFORE `resolveTurn`
 * (verified in node_modules/openclaw/dist/kernel-BMsNZe7F.js `runChannelTurn`), and media
 * resolution lives ONLY inside `resolveTurn` — a media id from a non-allowlisted sender
 * never triggers a gateway lookup or download, and the drop admission records no history.
 *
 * Identity: sender wa_id is the direct-chat peer (conversation + routing);
 * the stable wamid is the event/message id throughout.
 *
 * `client` is injectable for tests; production uses the lazy getClient.
 */
export async function dispatchInboundEvent(
  api: InboundDispatchApi,
  account: ResolvedAccount,
  event: InboundEvent,
  client?: Pick<HookMyAppClient, "resolveMediaUrl" | "downloadMedia" | "sendText" | "sendMediaByUrl">,
  logger: InboundLogger = noopLogger,
): Promise<void> {
  const channel = api.runtime.channel;
  const timestampMs = event.timestamp > 0 ? event.timestamp * 1000 : undefined; // WhatsApp sends epoch seconds
  await channel.inbound.run<InboundEvent>({
    channel: CHANNEL_ID,
    accountId: account.accountId,
    raw: event,
    adapter: {
      ingest: (raw) => ({
        id: raw.wamid,
        timestamp: timestampMs,
        rawText: raw.text ?? raw.media?.caption ?? "",
        raw,
      }),
      classify: () => ({ kind: "message", canStartAgentTurn: true }),
      preflight: () => preflightAdmission(account, event),
      resolveTurn: async () => {
        const c = client ?? (await getClient(account));

        // Media resolution — only reachable after preflight admitted the sender.
        let attachment: ResolvedAttachment | null = null;
        let media: InboundMediaFacts[] | undefined;
        if (event.media) {
          attachment = await resolveMediaAttachment(c, event.media, logger);
          if (attachment) {
            const saved = await channel.media.saveMediaBuffer(
              attachment.buffer,
              attachment.contentType,
              "inbound",
              undefined,
              attachment.filename,
            );
            media = [
              {
                path: saved.path,
                contentType: saved.contentType ?? attachment.contentType,
                kind: FACTS_KIND[event.media.kind],
                messageId: event.wamid,
              },
            ];
          }
        }

        const cfg = api.config;
        const route = channel.routing.resolveAgentRoute({
          cfg,
          channel: CHANNEL_ID,
          accountId: account.accountId,
          peer: { kind: "direct", id: event.from },
        });
        const storePath = channel.session.resolveStorePath(cfg.session?.store, { agentId: route.agentId });
        const body = eventBodyText(event, attachment);
        const ctxPayload = channel.inbound.buildContext({
          channel: CHANNEL_ID,
          accountId: route.accountId,
          messageId: event.wamid,
          timestamp: timestampMs,
          from: event.from,
          sender: { id: event.from },
          conversation: { kind: "direct", id: event.from },
          route: {
            agentId: route.agentId,
            accountId: route.accountId,
            routeSessionKey: route.sessionKey,
            mainSessionKey: route.mainSessionKey,
          },
          reply: { to: event.from },
          message: { rawBody: body, body },
          media,
        });

        // AssembledChannelTurn (types-DaHgOqFX.d.ts:7812): the kernel records the inbound
        // session and runs the buffered block dispatcher with our delivery adapter.
        return {
          cfg,
          channel: CHANNEL_ID,
          accountId: route.accountId,
          agentId: route.agentId,
          routeSessionKey: route.sessionKey,
          storePath,
          ctxPayload,
          recordInboundSession: channel.session.recordInboundSession,
          dispatchReplyWithBufferedBlockDispatcher: channel.reply.dispatchReplyWithBufferedBlockDispatcher,
          delivery: createDeliveryAdapter(account, event.from, c, logger),
          record: {
            onRecordError: (err) => logger.warn(`inbound session record failed for ${event.wamid}: ${String(err)}`),
          },
          messageId: event.wamid,
        };
      },
    },
  });
}
