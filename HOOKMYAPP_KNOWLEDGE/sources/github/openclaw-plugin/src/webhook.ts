import { createHmac, timingSafeEqual } from "node:crypto";
import { PROBE_HEADER_VALUE } from "./constants.js";
import { phonesEqual } from "./targets.js";

/**
 * Verify X-HookMyApp-Signature-256 on the raw request bytes.
 * Constant-time compare; accepts optional "sha256=" prefix.
 * Missing header or missing secret => false (mandatory verification, D7).
 */
export function verifySignature(rawBody: Buffer, header: string | undefined, secret: string): boolean {
  if (!secret || !header) return false;
  const hex = header.startsWith("sha256=") ? header.slice("sha256=".length) : header;
  if (!/^[0-9a-f]{64}$/i.test(hex)) return false;
  const expected = createHmac("sha256", secret).update(rawBody).digest();
  const provided = Buffer.from(hex, "hex");
  if (provided.length !== expected.length) return false;
  return timingSafeEqual(provided, expected);
}

/**
 * D3 probe contract: unsigned backend probes carry X-HookMyApp-Probe: webhook-verification.
 * GET probe => echo VERIFY_TOKEN; empty POST probe => 200. Handled BEFORE HMAC, never dispatched.
 * A POST with a body is never a probe — it must pass HMAC like any delivery.
 */
export function isVerificationProbe(req: {
  method: string;
  probeHeader: string | undefined;
  bodyLength: number;
}): boolean {
  if (req.probeHeader?.toLowerCase() !== PROBE_HEADER_VALUE) return false;
  if (req.method === "GET") return true;
  return req.method === "POST" && req.bodyLength === 0;
}

export type MediaKind = "image" | "audio" | "video" | "document" | "sticker";
const MEDIA_KINDS: readonly MediaKind[] = ["image", "audio", "video", "document", "sticker"];

export interface InboundMediaRef {
  mediaId: string;
  kind: MediaKind;
  mimeType?: string;
  filename?: string;
  caption?: string;
}

export interface InboundEvent {
  wamid: string;
  from: string;
  phoneNumberId?: string;
  timestamp: number;
  text?: string;
  media?: InboundMediaRef;
  raw: unknown;
}

/**
 * Raw Meta WhatsApp Cloud envelope -> one InboundEvent per messages[] item,
 * iterating EVERY entry[].changes[].value. Skips statuses-only changes,
 * echoes from the business's own display number, and duplicate wamids.
 * Media items carry a media ID (never a URL) — resolution happens later.
 */
export function normalizeWebhookPayload(payload: unknown): InboundEvent[] {
  const events: InboundEvent[] = [];
  const seen = new Set<string>();
  const entries = (payload as { entry?: unknown[] } | null)?.entry;
  if (!Array.isArray(entries)) return events;

  for (const entry of entries) {
    const changes = (entry as { changes?: unknown[] } | null)?.changes;
    if (!Array.isArray(changes)) continue;
    for (const change of changes) {
      const value = (change as { value?: Record<string, unknown> } | null)?.value;
      const messages = value?.messages;
      if (!Array.isArray(messages)) continue; // statuses / other fields: skip
      const metadata = value?.metadata as { phone_number_id?: string; display_phone_number?: string } | undefined;

      for (const msg of messages as Array<Record<string, any>>) {
        if (typeof msg?.id !== "string" || typeof msg?.from !== "string") continue;
        if (seen.has(msg.id)) continue;
        if (metadata?.display_phone_number && phonesEqual(msg.from, metadata.display_phone_number)) continue; // echo
        seen.add(msg.id);

        const event: InboundEvent = {
          wamid: msg.id,
          from: msg.from,
          phoneNumberId: metadata?.phone_number_id,
          timestamp: Number(msg.timestamp ?? 0),
          raw: msg,
        };
        if (msg.type === "text") {
          event.text = typeof msg.text?.body === "string" ? msg.text.body : "";
        } else {
          const kind = MEDIA_KINDS.find((k) => k === msg.type);
          const mediaObj = kind ? msg[kind] : undefined;
          if (kind && typeof mediaObj?.id === "string") {
            event.media = {
              mediaId: mediaObj.id,
              kind,
              mimeType: mediaObj.mime_type,
              filename: mediaObj.filename,
              caption: mediaObj.caption,
            };
          }
        }
        events.push(event);
      }
    }
  }
  return events;
}
