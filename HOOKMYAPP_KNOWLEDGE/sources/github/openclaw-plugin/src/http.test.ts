import { createHmac } from "node:crypto";
import { Readable } from "node:stream";
import type { IncomingMessage } from "node:http";
import { describe, expect, it, vi } from "vitest";
import type { ResolvedAccount } from "./config.js";
import { accountIdForPath, handleWebhookRequest, readBodyCapped, registerWebhookRoute } from "./http.js";

function account(overrides: Partial<ResolvedAccount> = {}): ResolvedAccount {
  return {
    accountId: "default", enabled: true, configured: true,
    metaGraphApiUrl: "https://g.example", accessToken: "hmat_t", phoneNumberId: "111222333",
    webhookHmacSecret: "test-secret", verifyToken: "test-verify-token", channelId: "ch_1",
    allowFrom: ["*"], dmSecurity: "open", defaultTo: undefined,
    ...overrides,
  };
}

function payloadFor(messages: unknown[], phoneNumberId = "111222333") {
  return Buffer.from(JSON.stringify({
    entry: [{ changes: [{ field: "messages", value: { metadata: { phone_number_id: phoneNumberId, display_phone_number: "15550001111" }, messages } }] }],
  }));
}
const sign = (body: Buffer, secret = "test-secret") => `sha256=${createHmac("sha256", secret).update(body).digest("hex")}`;
const msg = (id: string) => ({ id, from: "14155552671", timestamp: "1", type: "text", text: { body: "hi" } });

function deps(accounts: Record<string, ResolvedAccount> = { default: account() }) {
  return {
    resolveAccountForPath: (id: string) => accounts[id] ?? null,
    admitEvent: vi.fn(async () => {}),
  };
}

describe("accountIdForPath", () => {
  it("maps base path to default, suffix to named account, junk to null", () => {
    expect(accountIdForPath("/hookmyapp/webhook")).toBe("default");
    expect(accountIdForPath("/hookmyapp/webhook/")).toBe("default");
    expect(accountIdForPath("/hookmyapp/webhook/work")).toBe("work");
    expect(accountIdForPath("/hookmyapp/webhook/a/b")).toBeNull();
    expect(accountIdForPath("/other")).toBeNull();
  });
});

describe("handleWebhookRequest", () => {
  it("GET probe echoes the account's VERIFY_TOKEN with 200, before any HMAC", async () => {
    const d = deps();
    const res = await handleWebhookRequest(
      { method: "GET", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-probe": "webhook-verification" }, rawBody: Buffer.alloc(0) }, d);
    expect(res).toEqual({ status: 200, body: "test-verify-token" });
    expect(d.admitEvent).not.toHaveBeenCalled();
  });

  it("empty POST probe returns 200 and never dispatches", async () => {
    const d = deps();
    const res = await handleWebhookRequest(
      { method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-probe": "webhook-verification" }, rawBody: Buffer.alloc(0) }, d);
    expect(res.status).toBe(200);
    expect(d.admitEvent).not.toHaveBeenCalled();
  });

  it("probes on a named-account route use THAT account's verify token", async () => {
    const d = deps({ default: account(), work: account({ accountId: "work", verifyToken: "work-token" }) });
    const res = await handleWebhookRequest(
      { method: "GET", path: "/hookmyapp/webhook/work", headers: { "x-hookmyapp-probe": "webhook-verification" }, rawBody: Buffer.alloc(0) }, d);
    expect(res.body).toBe("work-token");
  });

  it("unknown path suffix -> 404", async () => {
    const res = await handleWebhookRequest(
      { method: "POST", path: "/hookmyapp/webhook/nope", headers: {}, rawBody: payloadFor([msg("wamid.A")]) }, deps());
    expect(res.status).toBe(404);
  });

  it("disabled account -> 404, same response as an unknown account (don't leak existence)", async () => {
    const d = deps({ default: account({ enabled: false }) });
    const res = await handleWebhookRequest(
      { method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-signature-256": sign(payloadFor([msg("wamid.A")])) }, rawBody: payloadFor([msg("wamid.A")]) }, d);
    expect(res).toEqual({ status: 404, body: "unknown webhook path" });
    expect(d.admitEvent).not.toHaveBeenCalled();
  });

  it("disabled account -> 404 even on the GET verify probe (before any HMAC)", async () => {
    const d = deps({ default: account({ enabled: false }) });
    const res = await handleWebhookRequest(
      { method: "GET", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-probe": "webhook-verification" }, rawBody: Buffer.alloc(0) }, d);
    expect(res.status).toBe(404);
  });

  it("non-POST without probe header -> 405", async () => {
    const res = await handleWebhookRequest({ method: "GET", path: "/hookmyapp/webhook", headers: {}, rawBody: Buffer.alloc(0) }, deps());
    expect(res.status).toBe(405);
  });

  it("oversize body -> 413", async () => {
    const res = await handleWebhookRequest(
      { method: "POST", path: "/hookmyapp/webhook", headers: {}, rawBody: Buffer.alloc(2 * 1024 * 1024 + 1) }, deps());
    expect(res.status).toBe(413);
  });

  it("bad/missing signature -> 401; missing secret -> 401 (never fail-open)", async () => {
    const body = payloadFor([msg("wamid.A")]);
    const bad = await handleWebhookRequest({ method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-signature-256": sign(body, "wrong") }, rawBody: body }, deps());
    expect(bad.status).toBe(401);
    const noSecret = deps({ default: account({ webhookHmacSecret: "" }) });
    const res = await handleWebhookRequest({ method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-signature-256": sign(body) }, rawBody: body }, noSecret);
    expect(res.status).toBe(401);
  });

  it("verifies against the ROUTE-selected account's secret only (no try-all-secrets)", async () => {
    const body = payloadFor([msg("wamid.A")]);
    const d = deps({ default: account(), work: account({ accountId: "work", webhookHmacSecret: "work-secret" }) });
    // signed with default's secret but delivered to /work -> reject
    const res = await handleWebhookRequest({ method: "POST", path: "/hookmyapp/webhook/work", headers: { "x-hookmyapp-signature-256": sign(body, "test-secret") }, rawBody: body }, d);
    expect(res.status).toBe(401);
  });

  it("signed garbage JSON -> 400", async () => {
    const body = Buffer.from("{nope");
    const res = await handleWebhookRequest({ method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-signature-256": sign(body) }, rawBody: body }, deps());
    expect(res.status).toBe(400);
  });

  it("admits EVERY message durably before returning 200", async () => {
    const body = payloadFor([msg("wamid.A"), msg("wamid.B")]);
    const d = deps();
    const res = await handleWebhookRequest({ method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-signature-256": sign(body) }, rawBody: body }, d);
    expect(res.status).toBe(200);
    expect(d.admitEvent).toHaveBeenCalledTimes(2);
  });

  it("admission failure -> 500 (forwarder retries; dedupe absorbs replays)", async () => {
    const body = payloadFor([msg("wamid.A")]);
    const d = { ...deps(), admitEvent: vi.fn(async () => { throw new Error("disk full"); }) };
    const res = await handleWebhookRequest({ method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-signature-256": sign(body) }, rawBody: body }, d);
    expect(res.status).toBe(500);
  });

  it("drops events whose phone_number_id mismatches the account (post-HMAC cross-check)", async () => {
    const body = payloadFor([msg("wamid.A")], "999999999");
    const d = deps();
    const res = await handleWebhookRequest({ method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-signature-256": sign(body) }, rawBody: body }, d);
    expect(res.status).toBe(200);
    expect(d.admitEvent).not.toHaveBeenCalled();
  });

  it("WABA-level events with no phone_number_id and no messages still get 200 on the account route", async () => {
    const body = Buffer.from(JSON.stringify({ entry: [{ changes: [{ field: "account_update", value: { event: "VERIFIED" } }] }] }));
    const res = await handleWebhookRequest({ method: "POST", path: "/hookmyapp/webhook", headers: { "x-hookmyapp-signature-256": sign(body) }, rawBody: body }, deps());
    expect(res.status).toBe(200);
  });
});

describe("readBodyCapped (streaming 2MB cap, P1-2)", () => {
  const asReq = (stream: Readable, headers: Record<string, string> = {}): IncomingMessage =>
    Object.assign(stream, { headers }) as unknown as IncomingMessage;

  it("reads a small body fully", async () => {
    const result = await readBodyCapped(asReq(Readable.from([Buffer.from("hello")])), 1024);
    expect(result).toEqual({ ok: true, body: Buffer.from("hello") });
  });

  it("rejects immediately on an oversize Content-Length header WITHOUT reading the stream", async () => {
    const stream = Readable.from([Buffer.from("x")]);
    const read = vi.spyOn(stream, "read");
    const result = await readBodyCapped(asReq(stream, { "content-length": String(3 * 1024 * 1024) }), 2 * 1024 * 1024);
    expect(result).toEqual({ ok: false });
    expect(read).not.toHaveBeenCalled();
  });

  it("past the cap it stops retaining but DRAINS to stream end — so the caller can deliver a real 413", async () => {
    function* chunks() {
      for (let i = 0; i < 30; i++) yield Buffer.alloc(100 * 1024); // 3MB total, no Content-Length
    }
    const stream = Readable.from(chunks());
    const result = await readBodyCapped(asReq(stream), 2 * 1024 * 1024);
    expect(result).toEqual({ ok: false });
    expect(stream.readableEnded).toBe(true); // drained gracefully, NOT destroyed mid-stream
  });

  it("oversize POST gets a real 413 RESPONSE through the route handler, not a killed connection", async () => {
    const stream = Readable.from([Buffer.alloc(1024)]);
    Object.assign(stream, { headers: { "content-length": String(3 * 1024 * 1024) }, method: "POST", url: "/hookmyapp/webhook" });
    const res = { statusCode: 0, body: "", end(b?: string) { this.body = b ?? ""; } };
    let handler!: (req: unknown, res: unknown) => Promise<boolean>;
    registerWebhookRoute({ registerHttpRoute: (opts) => { handler = (opts as { handler: typeof handler }).handler; } }, deps());
    const handled = await handler(stream, res);
    expect(handled).toBe(true);
    expect(res.statusCode).toBe(413); // the client RECEIVES the 413
  });
});
