import type { ResolvedAccount } from "./config.js";
import type { MediaKind } from "./webhook.js";

export interface SendOutcome {
  ok: boolean;
  messageId?: string;
  status?: number;
  retryable?: boolean;
  error?: string;
}

export function isRetryableStatus(status: number): boolean {
  return status === 408 || status === 429 || status >= 500;
}

export const MAX_MEDIA_BYTES = 16 * 1024 * 1024;
export const MEDIA_DOWNLOAD_TIMEOUT_MS = 30_000;
// Same bound applied to outbound Graph API calls (post/resolveMediaUrl): a hung Meta/HookMyApp
// response must not block the webhook reply path indefinitely (reported: PR #1 review).
export const OUTBOUND_REQUEST_TIMEOUT_MS = 30_000;

export class HookMyAppClient {
  constructor(
    private readonly baseUrl: string,
    private readonly accessToken: string,
    private readonly fetchImpl: typeof fetch = fetch,
  ) {}

  private headers(json: boolean): Record<string, string> {
    const h: Record<string, string> = { authorization: `Bearer ${this.accessToken}` };
    if (json) h["content-type"] = "application/json";
    return h;
  }

  async sendText(phoneNumberId: string, to: string, body: string): Promise<SendOutcome> {
    return this.post(`${this.baseUrl}/${phoneNumberId}/messages`, {
      messaging_product: "whatsapp",
      recipient_type: "individual",
      to,
      type: "text",
      text: { body },
    });
  }

  async sendMediaByUrl(
    phoneNumberId: string,
    to: string,
    link: string,
    kind: MediaKind,
    caption?: string,
  ): Promise<SendOutcome> {
    const media: Record<string, unknown> = { link };
    if (caption && (kind === "image" || kind === "video" || kind === "document")) media.caption = caption;
    return this.post(`${this.baseUrl}/${phoneNumberId}/messages`, {
      messaging_product: "whatsapp",
      recipient_type: "individual",
      to,
      type: kind,
      [kind]: media,
    });
  }

  /** WhatsApp webhooks carry a media ID, not a URL: resolve it to a signed, short-lived URL. */
  async resolveMediaUrl(mediaId: string): Promise<string | null> {
    try {
      const res = await this.fetchImpl(`${this.baseUrl}/${encodeURIComponent(mediaId)}`, {
        headers: this.headers(false),
        signal: AbortSignal.timeout(OUTBOUND_REQUEST_TIMEOUT_MS),
      });
      if (!res.ok) return null;
      const json = (await res.json().catch(() => null)) as { url?: string } | null;
      return json?.url ?? null;
    } catch {
      return null;
    }
  }

  /**
   * Download immediately — signed URLs are short-lived. Hardened:
   * - The signed URL is the SOLE credential: NO bearer token on this request
   *   (the bearer goes only on the {media_id} metadata GET above).
   * - redirect: "manual" — 3xx is a failure, never followed (no cross-origin hops).
   * - 30s timeout via AbortSignal.timeout.
   * - Content-Length pre-check, then streamed 16MB byte cap.
   */
  async downloadMedia(url: string): Promise<{ buffer: Buffer; contentType?: string } | null> {
    try {
      const res = await this.fetchImpl(url, {
        redirect: "manual",
        signal: AbortSignal.timeout(MEDIA_DOWNLOAD_TIMEOUT_MS),
      });
      if (!res.ok || !res.body) return null; // 3xx under redirect:"manual" is !ok => rejected
      const declared = Number(res.headers.get("content-length"));
      if (Number.isFinite(declared) && declared > MAX_MEDIA_BYTES) return null;
      const chunks: Buffer[] = [];
      let total = 0;
      for await (const chunk of res.body as unknown as AsyncIterable<Uint8Array>) {
        total += chunk.length;
        if (total > MAX_MEDIA_BYTES) return null; // breaking out of for-await cancels the stream
        chunks.push(Buffer.from(chunk));
      }
      return { buffer: Buffer.concat(chunks), contentType: res.headers.get("content-type") ?? undefined };
    } catch {
      return null;
    }
  }

  private async post(url: string, payload: unknown): Promise<SendOutcome> {
    let res: Response;
    try {
      res = await this.fetchImpl(url, {
        method: "POST",
        headers: this.headers(true),
        body: JSON.stringify(payload),
        signal: AbortSignal.timeout(OUTBOUND_REQUEST_TIMEOUT_MS),
      });
    } catch (err) {
      return { ok: false, retryable: true, error: String(err) };
    }
    if (!res.ok) {
      const text = await res.text().catch(() => "");
      return { ok: false, status: res.status, retryable: isRetryableStatus(res.status), error: text.slice(0, 500) };
    }
    const json = (await res.json().catch(() => null)) as { messages?: Array<{ id: string }> } | null;
    return { ok: true, status: res.status, messageId: json?.messages?.[0]?.id };
  }
}

/** Thin accessor — this module has no load-time side effects, so a self-import added nothing. */
export async function getClient(account: ResolvedAccount): Promise<HookMyAppClient> {
  return new HookMyAppClient(account.metaGraphApiUrl, account.accessToken);
}
