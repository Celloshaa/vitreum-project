import { describe, expect, it, vi } from "vitest";
import { HookMyAppClient, isRetryableStatus } from "./hookmyapp-client.js";

const BASE = "https://gateway.hookmyapp.com/graph";

function mockFetch(responses: Array<{ status: number; json?: unknown; text?: string }>) {
  const calls: Array<{ url: string; init: RequestInit | undefined }> = [];
  const fn = vi.fn(async (url: string | URL | Request, init?: RequestInit) => {
    calls.push({ url: String(url), init });
    const r = responses.shift() ?? { status: 500, text: "exhausted" };
    return new Response(r.json !== undefined ? JSON.stringify(r.json) : r.text ?? "", { status: r.status });
  });
  return { fn: fn as unknown as typeof fetch, calls };
}

describe("sendText", () => {
  it("POSTs the Meta body shape to {base}/{phoneNumberId}/messages with the bearer token", async () => {
    const { fn, calls } = mockFetch([{ status: 200, json: { messages: [{ id: "wamid.OUT" }] } }]);
    const client = new HookMyAppClient(BASE, "hmat_tok", fn);
    const out = await client.sendText("111222333", "14155552671", "hello");
    expect(out).toMatchObject({ ok: true, messageId: "wamid.OUT" });
    expect(calls[0].url).toBe(`${BASE}/111222333/messages`);
    expect(calls[0].init?.method).toBe("POST");
    const headers = new Headers(calls[0].init!.headers);
    expect(headers.get("authorization")).toBe("Bearer hmat_tok");
    expect(headers.get("content-type")).toContain("application/json");
    expect(JSON.parse(String(calls[0].init!.body))).toEqual({
      messaging_product: "whatsapp",
      recipient_type: "individual",
      to: "14155552671",
      type: "text",
      text: { body: "hello" },
    });
  });

  it("classifies 5xx/429 as retryable and 4xx as not", async () => {
    const { fn } = mockFetch([{ status: 500, text: "boom" }]);
    const out = await new HookMyAppClient(BASE, "t", fn).sendText("1", "2", "x");
    expect(out).toMatchObject({ ok: false, retryable: true, status: 500 });
    const { fn: fn2 } = mockFetch([{ status: 400, text: "bad" }]);
    const out2 = await new HookMyAppClient(BASE, "t", fn2).sendText("1", "2", "x");
    expect(out2).toMatchObject({ ok: false, retryable: false, status: 400 });
  });

  it("classifies network errors as retryable without throwing", async () => {
    const fn = (async () => { throw new Error("ECONNREFUSED"); }) as unknown as typeof fetch;
    const out = await new HookMyAppClient(BASE, "t", fn).sendText("1", "2", "x");
    expect(out).toMatchObject({ ok: false, retryable: true });
  });
});

describe("media", () => {
  it("resolveMediaUrl GETs {base}/{media_id} and returns the signed url", async () => {
    const { fn, calls } = mockFetch([{ status: 200, json: { url: "https://signed.example/x" } }]);
    const url = await new HookMyAppClient(BASE, "hmat_tok", fn).resolveMediaUrl("media-123");
    expect(url).toBe("https://signed.example/x");
    expect(calls[0].url).toBe(`${BASE}/media-123`);
  });

  it("resolveMediaUrl returns null on failure (text-only fallback path)", async () => {
    const { fn } = mockFetch([{ status: 404, text: "nope" }]);
    expect(await new HookMyAppClient(BASE, "t", fn).resolveMediaUrl("media-123")).toBeNull();
  });

  it("downloadMedia returns bytes + content type WITHOUT the bearer token (signed URL is the sole credential)", async () => {
    let seenInit: RequestInit | undefined;
    const fn = (async (_u: unknown, init?: RequestInit) => {
      seenInit = init;
      return new Response(Buffer.from("img-bytes"), { status: 200, headers: { "content-type": "image/jpeg" } });
    }) as unknown as typeof fetch;
    const dl = await new HookMyAppClient(BASE, "hmat_tok", fn).downloadMedia("https://signed.example/x");
    expect(dl!.contentType).toBe("image/jpeg");
    expect(dl!.buffer.toString()).toBe("img-bytes");
    // JSON.stringify(Headers instance) serializes to "{}" regardless of contents — it would
    // silently pass even if the bearer leaked. Read the header through the Headers API instead.
    expect(new Headers(seenInit?.headers).get("authorization")).toBeNull();
    expect(seenInit?.redirect).toBe("manual"); // no redirect following
    expect(seenInit?.signal).toBeDefined();    // timeout enforced
  });

  it("downloadMedia rejects redirects (3xx is a failure, never followed)", async () => {
    const fn = (async () => new Response(null, { status: 302, headers: { location: "https://evil.example/" } })) as unknown as typeof fetch;
    expect(await new HookMyAppClient(BASE, "t", fn).downloadMedia("https://signed.example/x")).toBeNull();
  });

  it("downloadMedia rejects an oversized declared Content-Length", async () => {
    const fn = (async () => new Response("x", { status: 200, headers: { "content-length": String(17 * 1024 * 1024) } })) as unknown as typeof fetch;
    expect(await new HookMyAppClient(BASE, "t", fn).downloadMedia("https://signed.example/x")).toBeNull();
  });

  it("downloadMedia aborts mid-stream past the 16MB cap when no Content-Length is declared", async () => {
    // Pull-driven and effectively unbounded (1000 1MB chunks available): a fully-buffering
    // implementation would have to pull all of them before it could ever reject on size, so
    // this only passes if downloadMedia actually stops consuming once the running total crosses
    // the cap (a start()-enqueued fixed-size stream can't tell the two implementations apart —
    // reported: PR #1 review).
    let pulled = 0;
    const big = new ReadableStream<Uint8Array>({
      pull(controller) {
        pulled += 1;
        controller.enqueue(new Uint8Array(1024 * 1024));
      },
    });
    const fn = (async () => new Response(big, { status: 200 })) as unknown as typeof fetch;
    expect(await new HookMyAppClient(BASE, "t", fn).downloadMedia("https://signed.example/x")).toBeNull();
    expect(pulled).toBeLessThan(30); // nowhere near draining the effectively-unbounded source
  });
});

describe("isRetryableStatus", () => {
  it("408/429/5xx retryable; 400/401/403 not", () => {
    expect([408, 429, 500, 503].every(isRetryableStatus)).toBe(true);
    expect([400, 401, 403, 404].some(isRetryableStatus)).toBe(false);
  });
});
