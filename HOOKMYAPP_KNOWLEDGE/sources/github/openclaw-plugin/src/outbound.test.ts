import { afterEach, describe, expect, it, vi } from "vitest";
import type { ResolvedAccount } from "./config.js";
import { chunkText, createMessageAdapter, sendTextChunked } from "./outbound.js";

describe("chunkText (4096-char WhatsApp limit)", () => {
  it("short text is one chunk", () => {
    expect(chunkText("hello")).toEqual(["hello"]);
  });
  it("splits over-limit text into <=4096-char chunks preserving all content", () => {
    const text = "word ".repeat(2000).trim(); // ~10k chars
    const chunks = chunkText(text);
    expect(chunks.length).toBeGreaterThan(1);
    expect(chunks.every((c) => c.length <= 4096)).toBe(true);
    expect(chunks.join(" ").replace(/\s+/g, " ")).toBe(text.replace(/\s+/g, " "));
  });
  it("prefers newline then space boundaries", () => {
    const text = `${"a".repeat(4000)}\n${"b".repeat(200)}`;
    const chunks = chunkText(text);
    expect(chunks[0]).toBe("a".repeat(4000));
    expect(chunks[1]).toBe("b".repeat(200));
  });
  it("hard-splits a single 5000-char token", () => {
    const chunks = chunkText("x".repeat(5000));
    expect(chunks.map((c) => c.length)).toEqual([4096, 904]);
  });
});

describe("sendTextChunked", () => {
  const account = { phoneNumberId: "111222333" } as ResolvedAccount;
  it("sends chunks in order and stops on first failure", async () => {
    const sendText = vi.fn()
      .mockResolvedValueOnce({ ok: true, messageId: "wamid.1" })
      .mockResolvedValueOnce({ ok: false, retryable: true, error: "boom" });
    const results = await sendTextChunked({ sendText } as never, account, "14155552671", `${"a".repeat(4096)}${"b".repeat(10)}`);
    expect(sendText).toHaveBeenCalledTimes(2);
    expect(sendText.mock.calls[0][1]).toBe("14155552671");
    expect(results).toHaveLength(2);
    expect(results[1].ok).toBe(false);
  });
});

function account(overrides: Partial<ResolvedAccount> = {}): ResolvedAccount {
  return {
    accountId: "default", enabled: true, configured: true,
    metaGraphApiUrl: "https://gateway.hookmyapp.com/graph", accessToken: "hmat_tok", phoneNumberId: "111222333",
    webhookHmacSecret: "s", verifyToken: "v", channelId: "ch_1",
    allowFrom: [], dmSecurity: "allowlist", defaultTo: undefined, ...overrides,
  };
}

/** Stubs the global fetch so send.text/send.media exercise the REAL HookMyAppClient (Task 7's sendMediaByUrl gap). */
function mockFetch(responses: Array<{ status: number; json?: unknown; text?: string }>) {
  const calls: Array<{ url: string; body: Record<string, unknown> | undefined }> = [];
  const fn = vi.fn(async (url: string | URL | Request, init?: RequestInit) => {
    calls.push({ url: String(url), body: init?.body ? JSON.parse(String(init.body)) : undefined });
    const r = responses.shift() ?? { status: 500, text: "exhausted" };
    return new Response(r.json !== undefined ? JSON.stringify(r.json) : r.text ?? "", { status: r.status });
  });
  vi.stubGlobal("fetch", fn);
  return calls;
}

afterEach(() => vi.unstubAllGlobals());

describe("createMessageAdapter", () => {
  const resolve = (id: string) => (id === "default" ? account() : null);
  const baseCtx = { cfg: {} as never, accountId: "default" };

  describe("send.text", () => {
    it("sends the chunked text body and returns a text-kind receipt", async () => {
      const calls = mockFetch([{ status: 200, json: { messages: [{ id: "wamid.1" }] } }]);
      const adapter = createMessageAdapter(resolve);
      const result = await adapter.send!.text!({ ...baseCtx, to: "14155552671", text: "hi" });
      expect(calls[0].body).toMatchObject({ type: "text", to: "14155552671", text: { body: "hi" } });
      expect(result.messageId).toBe("wamid.1");
      expect(result.receipt.parts[0]).toMatchObject({ kind: "text", platformMessageId: "wamid.1" });
    });

    it("throws for an unconfigured/unknown account", async () => {
      const adapter = createMessageAdapter(() => null);
      await expect(
        adapter.send!.text!({ ...baseCtx, accountId: "missing", to: "14155552671", text: "hi" }),
      ).rejects.toThrow(/not configured/);
    });

    it("throws for a disabled account", async () => {
      const adapter = createMessageAdapter((id) => (id === "default" ? account({ enabled: false }) : null));
      await expect(
        adapter.send!.text!({ ...baseCtx, to: "14155552671", text: "hi" }),
      ).rejects.toThrow(/disabled/);
    });

    it("throws for an invalid target", async () => {
      const adapter = createMessageAdapter(resolve);
      await expect(
        adapter.send!.text!({ ...baseCtx, to: "not-a-phone", text: "hi" }),
      ).rejects.toThrow(/invalid WhatsApp target/);
    });

    it("propagates a send failure as a thrown error", async () => {
      mockFetch([{ status: 500, text: "boom" }]);
      const adapter = createMessageAdapter(resolve);
      await expect(
        adapter.send!.text!({ ...baseCtx, to: "14155552671", text: "hi" }),
      ).rejects.toThrow(/WhatsApp send failed/);
    });
  });

  describe("send.media — body shape per kind, caption suppression for audio/sticker", () => {
    const cases = [
      { url: "https://cdn.example/pic.jpg", kind: "image", captionKept: true },
      { url: "https://cdn.example/clip.mp4", kind: "video", captionKept: true },
      { url: "https://cdn.example/file.pdf", kind: "document", captionKept: true },
      { url: "https://cdn.example/voice.mp3", kind: "audio", captionKept: false },
      { url: "https://cdn.example/sticker.webp", kind: "sticker", captionKept: false },
    ] as const;

    for (const { url, kind, captionKept } of cases) {
      it(`${kind}: body has type/${kind} with link, caption ${captionKept ? "kept" : "suppressed"}`, async () => {
        const calls = mockFetch([{ status: 200, json: { messages: [{ id: "wamid.media" }] } }]);
        const adapter = createMessageAdapter(resolve);
        const result = await adapter.send!.media!({
          ...baseCtx, to: "14155552671", text: "look at this", mediaUrl: url,
        });
        expect(calls[0].body).toMatchObject({ type: kind, [kind]: { link: url } });
        const mediaBody = calls[0].body![kind] as { caption?: string };
        expect(mediaBody.caption).toBe(captionKept ? "look at this" : undefined);
        expect(result.messageId).toBe("wamid.media");
        expect(result.receipt.parts[0]).toMatchObject({ kind: "media", platformMessageId: "wamid.media" });
      });
    }

    it("forceDocument overrides extension-based kind inference", async () => {
      const calls = mockFetch([{ status: 200, json: { messages: [{ id: "wamid.doc" }] } }]);
      const adapter = createMessageAdapter(resolve);
      await adapter.send!.media!({
        ...baseCtx, to: "14155552671", text: "", mediaUrl: "https://cdn.example/pic.jpg", forceDocument: true,
      });
      expect(calls[0].body).toMatchObject({ type: "document" });
    });

    it("throws for an unconfigured account", async () => {
      const adapter = createMessageAdapter(() => null);
      await expect(
        adapter.send!.media!({ ...baseCtx, accountId: "missing", to: "14155552671", text: "", mediaUrl: "https://cdn.example/pic.jpg" }),
      ).rejects.toThrow(/not configured/);
    });
  });
});
