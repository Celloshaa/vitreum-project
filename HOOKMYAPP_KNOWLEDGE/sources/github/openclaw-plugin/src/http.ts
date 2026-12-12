import type { IncomingMessage, ServerResponse } from "node:http";
import {
  DEFAULT_ACCOUNT_ID,
  MAX_BODY_BYTES,
  PROBE_HEADER,
  SIGNATURE_HEADER,
  WEBHOOK_BASE_PATH,
} from "./constants.js";
import type { ResolvedAccount } from "./config.js";
import {
  isVerificationProbe,
  normalizeWebhookPayload,
  verifySignature,
  type InboundEvent,
} from "./webhook.js";

export interface WebhookDeps {
  /** Request-time resolution against then-current config (D5) — no route re-registration on account changes. */
  resolveAccountForPath(accountId: string): ResolvedAccount | null;
  /** Durable admission (plugin-owned JSONL store, Task 11). Must resolve only once the event is durably appended + fsynced. */
  admitEvent(account: ResolvedAccount, event: InboundEvent): Promise<void>;
}

/** "" -> default account; "/<id>" -> that account; anything else -> null (404). */
export function accountIdForPath(path: string): string | null {
  const p = path.replace(/\/+$/, "") || path;
  const normalized = p === "" ? "/" : p;
  if (!normalized.startsWith(WEBHOOK_BASE_PATH)) return null;
  const rest = normalized.slice(WEBHOOK_BASE_PATH.length);
  if (rest === "") return DEFAULT_ACCOUNT_ID;
  const m = /^\/([A-Za-z0-9_-]+)$/.exec(rest);
  return m ? m[1] : null;
}

export async function handleWebhookRequest(
  req: { method: string; path: string; headers: Record<string, string | undefined>; rawBody: Buffer },
  deps: WebhookDeps,
): Promise<{ status: number; body: string }> {
  const accountId = accountIdForPath(req.path);
  const account = accountId ? deps.resolveAccountForPath(accountId) : null;
  // Disabled reads as unknown (same 404) — don't leak that the account exists.
  if (!account || !account.enabled) return { status: 404, body: "unknown webhook path" };

  // D3 probe contract: BEFORE HMAC, never dispatched.
  if (isVerificationProbe({ method: req.method, probeHeader: req.headers[PROBE_HEADER], bodyLength: req.rawBody.length })) {
    return req.method === "GET"
      ? { status: 200, body: account.verifyToken }
      : { status: 200, body: "" };
  }

  if (req.method !== "POST") return { status: 405, body: "method not allowed" };
  if (req.rawBody.length > MAX_BODY_BYTES) return { status: 413, body: "payload too large" };

  // Account-scoped HMAC: the route picked exactly one account; verify against ITS secret only.
  // Missing secret => reject (mandatory verification, D7 — never fail-open, no disable switch).
  if (!verifySignature(req.rawBody, req.headers[SIGNATURE_HEADER], account.webhookHmacSecret)) {
    return { status: 401, body: "invalid signature" };
  }

  let payload: unknown;
  try {
    payload = JSON.parse(req.rawBody.toString("utf8"));
  } catch {
    return { status: 400, body: "invalid JSON" };
  }

  const events = normalizeWebhookPayload(payload);
  // Post-HMAC cross-check: drop events for a different phone_number_id (defense in depth).
  const accepted = events.filter(
    (e) => !e.phoneNumberId || !account.phoneNumberId || e.phoneNumberId === account.phoneNumberId,
  );

  // Per-message durable admission BEFORE the 200 (D5). A failure returns 500 so the
  // forwarder retries the whole envelope; wamid dedupe absorbs already-admitted siblings.
  try {
    for (const event of accepted) await deps.admitEvent(account, event);
  } catch {
    return { status: 500, body: "event admission failed" };
  }
  return { status: 200, body: JSON.stringify({ received: accepted.length }) };
}

/**
 * Enforce the 2MB cap WHILE streaming (P1-2): reject on the Content-Length header
 * before reading anything (early 413); past the cap mid-stream, stop RETAINING
 * chunks but keep DRAINING until the request ends, then return { ok: false } so
 * the caller can write a real 413 on an intact socket. Never req.destroy() —
 * killing the socket means the sender sees a connection error, not the 413.
 */
export async function readBodyCapped(
  req: IncomingMessage,
  maxBytes: number,
): Promise<{ ok: true; body: Buffer } | { ok: false }> {
  const declared = Number(req.headers["content-length"]);
  if (Number.isFinite(declared) && declared > maxBytes) return { ok: false };
  const chunks: Buffer[] = [];
  let total = 0;
  let overCap = false;
  for await (const chunk of req) {
    if (overCap) continue; // draining consumer: discard, retain nothing
    const buf = Buffer.isBuffer(chunk) ? chunk : Buffer.from(chunk);
    total += buf.length;
    if (total > maxBytes) {
      overCap = true;
      chunks.length = 0; // release retained memory; keep draining to stream end
    } else {
      chunks.push(buf);
    }
  }
  return overCap ? { ok: false } : { ok: true, body: Buffer.concat(chunks) };
}

function headerValue(h: string | string[] | undefined): string | undefined {
  return Array.isArray(h) ? h[0] : h;
}

/**
 * SDK wiring: ONE prefix route at the base path; account resolved per request.
 * Handler shape (verified in Step 0 against PINS.md): Node (req, res), return type
 * is `Promise<boolean | void> | boolean | void` per the pinned .d.ts — we always
 * resolve `true` (handled), which is assignable to that wider type.
 */
export function registerWebhookRoute(
  api: { registerHttpRoute(opts: {
    path: string; auth: string; match: string; replaceExisting: boolean;
    handler: (req: IncomingMessage, res: ServerResponse) => Promise<boolean | void> | boolean | void;
  }): void },
  deps: WebhookDeps,
): void {
  api.registerHttpRoute({
    path: WEBHOOK_BASE_PATH,
    auth: "plugin",
    match: "prefix",
    replaceExisting: true,
    handler: async (req: IncomingMessage, res: ServerResponse): Promise<boolean> => {
      const read = await readBodyCapped(req, MAX_BODY_BYTES);
      if (!read.ok) {
        res.statusCode = 413;
        res.end("payload too large");
        return true;
      }
      const result = await handleWebhookRequest(
        {
          method: req.method ?? "GET",
          path: new URL(req.url ?? "/", "http://localhost").pathname,
          headers: {
            [SIGNATURE_HEADER]: headerValue(req.headers[SIGNATURE_HEADER]),
            [PROBE_HEADER]: headerValue(req.headers[PROBE_HEADER]),
          },
          rawBody: read.body,
        },
        deps,
      );
      res.statusCode = result.status;
      res.end(result.body);
      return true;
    },
  });
}
