import { describe, expect, it, vi } from "vitest";
import {
  buildChannelInboundEventContext,
  type AssembledInboundReply,
  type ChannelInboundEventRunnerParams,
} from "openclaw/plugin-sdk/channel-inbound";
import { resolveAgentRoute } from "openclaw/plugin-sdk/routing";
import type { ResolvedAccount } from "./config.js";
import {
  createDeliveryAdapter,
  dispatchInboundEvent,
  eventBodyText,
  preflightAdmission,
  preflightDecision,
  resolveMediaAttachment,
  type InboundDispatchApi,
} from "./inbound.js";
import type { InboundEvent } from "./webhook.js";

function account(overrides: Partial<ResolvedAccount> = {}): ResolvedAccount {
  return {
    accountId: "default", enabled: true, configured: true,
    metaGraphApiUrl: "https://g.example", accessToken: "t", phoneNumberId: "111",
    webhookHmacSecret: "s", verifyToken: "v", channelId: "ch_1",
    allowFrom: [], dmSecurity: "allowlist", defaultTo: undefined, ...overrides,
  };
}
const event = (overrides: Partial<InboundEvent> = {}): InboundEvent =>
  ({ wamid: "wamid.A", from: "14155552671", timestamp: 1, text: "hi", raw: {}, ...overrides });

describe("preflightDecision (allowlist admission, default-closed D7)", () => {
  it("empty allowlist under allowlist policy denies", () => {
    expect(preflightDecision(account(), event()).allow).toBe(false);
  });
  it("digits-only allowlist entry admits E.164 sender and vice versa", () => {
    expect(preflightDecision(account({ allowFrom: ["+14155552671"] }), event()).allow).toBe(true);
    expect(preflightDecision(account({ allowFrom: ["14155552671"] }), event({ from: "+14155552671" })).allow).toBe(true);
  });
  it("dmSecurity open admits anyone; '*' entry admits anyone", () => {
    expect(preflightDecision(account({ dmSecurity: "open" }), event()).allow).toBe(true);
    expect(preflightDecision(account({ allowFrom: ["*"] }), event()).allow).toBe(true);
  });
  it("non-listed sender is denied with a reason", () => {
    const d = preflightDecision(account({ allowFrom: ["15550001111"] }), event());
    expect(d).toMatchObject({ allow: false });
  });
});

describe("preflightAdmission (SDK ChannelTurnAdmission shape)", () => {
  it("allowed sender yields undefined (kernel defaults to dispatch)", () => {
    expect(preflightAdmission(account({ dmSecurity: "open" }), event())).toBeUndefined();
  });
  it("denied sender yields a drop admission with a reason and NO history recording", () => {
    expect(preflightAdmission(account(), event())).toMatchObject({
      kind: "drop",
      reason: expect.stringContaining("allowFrom"),
      recordHistory: false,
    });
  });
});

describe("resolveMediaAttachment", () => {
  const media = { mediaId: "m1", kind: "image" as const, mimeType: "image/jpeg" };
  it("resolves id -> signed url -> bytes", async () => {
    const client = {
      resolveMediaUrl: async () => "https://signed.example/x",
      downloadMedia: async () => ({ buffer: Buffer.from("bytes"), contentType: "image/jpeg" }),
    };
    const att = await resolveMediaAttachment(client, media);
    expect(att).toMatchObject({ contentType: "image/jpeg" });
  });
  it("returns null when resolution or download fails (text-only fallback)", async () => {
    expect(await resolveMediaAttachment({ resolveMediaUrl: async () => null, downloadMedia: async () => null }, media)).toBeNull();
    expect(await resolveMediaAttachment({ resolveMediaUrl: async () => "u", downloadMedia: async () => null }, media)).toBeNull();
  });
});

describe("eventBodyText", () => {
  it("text passes through; failed media becomes an annotated text-only message", () => {
    expect(eventBodyText(event(), null)).toBe("hi");
    const m = event({ text: undefined, media: { mediaId: "m1", kind: "audio" } });
    expect(eventBodyText(m, null)).toBe("[audio message — media unavailable]");
  });
  it("media caption is preserved when the attachment resolves", () => {
    const m = event({ text: undefined, media: { mediaId: "m1", kind: "image", caption: "look" } });
    expect(eventBodyText(m, { buffer: Buffer.alloc(1), contentType: "image/jpeg" })).toBe("look");
  });
});

// ---------------------------------------------------------------------------
// Fake api built on the REAL SDK contract: `buildContext` and `resolveAgentRoute`
// are the actual SDK functions; `inbound.run` is a mini-kernel that mirrors
// runChannelTurn (node_modules/openclaw/dist/kernel-BMsNZe7F.js) but VALIDATES
// every required contract field — a wrong-shaped adapter fails these tests.
// ---------------------------------------------------------------------------

type RunParams = ChannelInboundEventRunnerParams<InboundEvent>;
type PreflightFacts = Parameters<RunParams["adapter"]["resolveTurn"]>[2];
type Admission = NonNullable<PreflightFacts["admission"]>;
type TurnResult = { admission: Admission; dispatched: boolean };

function violation(msg: string): never {
  throw new Error(`SDK contract violation: ${msg}`);
}

function fakeApi() {
  const recordInboundSession = vi.fn(async (_params: {
    storePath: string; sessionKey: string; ctx: unknown; onRecordError: (err: unknown) => void;
  }) => {});
  const saveMediaBuffer = vi.fn(async (buffer: Buffer, contentType?: string) =>
    ({ id: "med1", path: "/tmp/oc-media/med1.bin", size: buffer.length, contentType }));
  const captured: { resolved?: AssembledInboundReply } = {};

  const run = vi.fn(async (params: RunParams): Promise<TurnResult> => {
    if (typeof params.channel !== "string" || !params.channel) violation("channel must be a non-empty string");
    if (typeof params.adapter?.ingest !== "function") violation("adapter.ingest is required");
    if (typeof params.adapter?.resolveTurn !== "function") violation("adapter.resolveTurn is required");

    const input = await params.adapter.ingest(params.raw);
    if (input === null) return { admission: { kind: "drop", reason: "ingest-null" }, dispatched: false };
    if (typeof input.id !== "string" || !input.id) violation("NormalizedTurnInput.id must be a non-empty string");
    if (typeof input.rawText !== "string") violation("NormalizedTurnInput.rawText must be a string");

    const eventClass = params.adapter.classify
      ? await params.adapter.classify(input)
      : { kind: "message" as const, canStartAgentTurn: true };
    if (!["message", "command", "interaction", "reaction", "lifecycle", "unknown"].includes(eventClass.kind)) {
      violation(`ChannelEventClass.kind "${eventClass.kind}" not in domain`);
    }
    if (typeof eventClass.canStartAgentTurn !== "boolean") violation("ChannelEventClass.canStartAgentTurn must be boolean");
    if (!eventClass.canStartAgentTurn) return { admission: { kind: "handled", reason: `event:${eventClass.kind}` }, dispatched: false };

    const pf = await params.adapter.preflight?.(input, eventClass);
    const admission: Admission | undefined = pf && "kind" in pf ? pf : pf?.admission;
    if (admission && !["dispatch", "observeOnly", "handled", "drop"].includes(admission.kind)) {
      violation(`ChannelTurnAdmission.kind "${admission.kind}" not in domain`);
    }
    if (admission && (admission.kind === "drop" || admission.kind === "handled")) {
      if (typeof admission.reason !== "string" || !admission.reason) violation("drop/handled admission requires a reason");
      return { admission, dispatched: false };
    }

    const facts: PreflightFacts = pf && !("kind" in pf) ? pf : {};
    const resolved = await params.adapter.resolveTurn(input, eventClass, facts);
    for (const key of ["channel", "routeSessionKey", "storePath", "ctxPayload", "recordInboundSession"] as const) {
      if (resolved[key] == null) violation(`ChannelTurnResolved.${key} is required`);
    }
    if ("runDispatch" in resolved) violation("expected an AssembledChannelTurn (delivery path), got PreparedChannelTurn");
    if (typeof resolved.delivery?.deliver !== "function") violation("AssembledChannelTurn.delivery.deliver is required");
    if (typeof resolved.dispatchReplyWithBufferedBlockDispatcher !== "function") {
      violation("AssembledChannelTurn.dispatchReplyWithBufferedBlockDispatcher is required");
    }
    if (typeof resolved.agentId !== "string" || !resolved.agentId) violation("AssembledChannelTurn.agentId is required");
    if (resolved.cfg == null) violation("AssembledChannelTurn.cfg is required");

    // Mirror the real kernel's record step (runPreparedChannelTurnCoreInTrace).
    await resolved.recordInboundSession({
      storePath: resolved.storePath,
      sessionKey: (resolved.ctxPayload.SessionKey as string | undefined) ?? resolved.routeSessionKey,
      ctx: resolved.ctxPayload,
      onRecordError: () => {},
    });
    captured.resolved = resolved;
    return { admission: { kind: "dispatch" }, dispatched: true };
  });

  const channel = {
    inbound: { run, buildContext: buildChannelInboundEventContext },
    routing: { resolveAgentRoute },
    session: { resolveStorePath: vi.fn(() => "/tmp/oc-sessions/store.json"), recordInboundSession },
    reply: { dispatchReplyWithBufferedBlockDispatcher: vi.fn(async () => ({})) },
    media: { saveMediaBuffer },
  };
  const api = { config: {}, runtime: { channel } } as unknown as InboundDispatchApi;
  return { api, run, recordInboundSession, saveMediaBuffer, captured };
}

const okClient = (overrides: Partial<Record<string, unknown>> = {}) => ({
  resolveMediaUrl: vi.fn(async () => "https://signed.example/x"),
  downloadMedia: vi.fn(async () => ({ buffer: Buffer.from("b"), contentType: "image/jpeg" })),
  sendText: vi.fn(async () => ({ ok: true, messageId: "wamid.out" })),
  sendMediaByUrl: vi.fn(async () => ({ ok: true, messageId: "wamid.media" })),
  ...overrides,
});

const allowedAccount = account({ allowFrom: ["14155552671"] });

describe("dispatchInboundEvent — real SDK turn contract", () => {
  it("allowed text message resolves an AssembledChannelTurn with wa_id peer identity and stable wamid id", async () => {
    const { api, captured, recordInboundSession } = fakeApi();
    await dispatchInboundEvent(api, allowedAccount, event(), okClient() as never);
    const turn = captured.resolved!;
    expect(turn.channel).toBe("hookmyapp-whatsapp");
    expect(turn.messageId).toBe("wamid.A");
    expect(turn.routeSessionKey).toBe(turn.ctxPayload.SessionKey);
    expect(turn.ctxPayload).toMatchObject({ From: "14155552671", Body: "hi", ChatType: "direct", MessageSid: "wamid.A" });
    expect(recordInboundSession).toHaveBeenCalledWith(expect.objectContaining({ storePath: "/tmp/oc-sessions/store.json" }));
  });

  it("threads the runtime's recordInboundSession and buffered dispatcher into the turn", async () => {
    const { api, captured } = fakeApi();
    await dispatchInboundEvent(api, allowedAccount, event(), okClient() as never);
    const turn = captured.resolved!;
    expect(turn.recordInboundSession).toBe(api.runtime.channel.session.recordInboundSession);
    expect(turn.dispatchReplyWithBufferedBlockDispatcher).toBe(api.runtime.channel.reply.dispatchReplyWithBufferedBlockDispatcher);
  });

  it("denied sender ends the turn as a drop admission — no session record, no dispatch", async () => {
    const { api, run, recordInboundSession, captured } = fakeApi();
    await dispatchInboundEvent(api, account(), event(), okClient() as never); // allowFrom: [] => denied
    const result = (await run.mock.results[0].value) as TurnResult;
    expect(result).toMatchObject({ admission: { kind: "drop" }, dispatched: false });
    expect(recordInboundSession).not.toHaveBeenCalled();
    expect(captured.resolved).toBeUndefined();
  });

  it("errors from the turn surface to the caller (lane catch in index.ts logs them)", async () => {
    const { api } = fakeApi();
    const client = okClient({ downloadMedia: vi.fn(async () => { throw new Error("gateway 500"); }) });
    const mediaEvent = event({ text: undefined, media: { mediaId: "m1", kind: "image" as const } });
    await expect(dispatchInboundEvent(api, allowedAccount, mediaEvent, client as never)).rejects.toThrow("gateway 500");
  });
});

describe("dispatchInboundEvent — allowlist BEFORE media (P1-7a)", () => {
  const mediaEvent = event({ text: undefined, media: { mediaId: "m1", kind: "image" as const } });

  it("NEVER resolves or downloads media for a non-allowlisted sender", async () => {
    const { api } = fakeApi();
    const client = okClient();
    await dispatchInboundEvent(api, account(), mediaEvent, client as never); // allowFrom: [] => denied
    expect(client.resolveMediaUrl).not.toHaveBeenCalled();
    expect(client.downloadMedia).not.toHaveBeenCalled();
  });

  it("resolves media for an allowlisted sender and projects it into the turn context", async () => {
    const { api, captured, saveMediaBuffer } = fakeApi();
    const client = okClient();
    await dispatchInboundEvent(api, allowedAccount, mediaEvent, client as never);
    expect(client.resolveMediaUrl).toHaveBeenCalledWith("m1");
    expect(saveMediaBuffer).toHaveBeenCalledTimes(1);
    expect(captured.resolved!.ctxPayload.MediaPaths).toEqual(["/tmp/oc-media/med1.bin"]);
  });
});

describe("dispatchInboundEvent — media failures are logged (D5)", () => {
  const mediaEvent = event({ text: undefined, media: { mediaId: "m1", kind: "image" as const } });
  const signedUrl = "https://signed.example/super-secret-token";

  it("resolveMediaUrl -> null logs kind+id+step and still dispatches text-only", async () => {
    const { api, captured } = fakeApi();
    const client = okClient({ resolveMediaUrl: vi.fn(async () => null) });
    const logger = { warn: vi.fn() };
    await dispatchInboundEvent(api, allowedAccount, mediaEvent, client as never, logger);
    expect(logger.warn).toHaveBeenCalledTimes(1);
    expect(logger.warn.mock.calls[0][0]).toMatch(/kind=image.*m1.*step=resolveMediaUrl/);
    expect(client.downloadMedia).not.toHaveBeenCalled();
    expect(captured.resolved!.ctxPayload.Body).toBe("[image message — media unavailable]");
    expect(captured.resolved!.ctxPayload.MediaPaths).toBeUndefined();
  });

  it("downloadMedia -> null logs kind+id+step and still dispatches text-only", async () => {
    const { api, captured } = fakeApi();
    const client = okClient({ resolveMediaUrl: vi.fn(async () => signedUrl), downloadMedia: vi.fn(async () => null) });
    const logger = { warn: vi.fn() };
    await dispatchInboundEvent(api, allowedAccount, mediaEvent, client as never, logger);
    expect(logger.warn.mock.calls[0][0]).toMatch(/kind=image.*m1.*step=downloadMedia/);
    expect(captured.resolved).toBeDefined();
  });

  it("happy path never warns", async () => {
    const { api } = fakeApi();
    const logger = { warn: vi.fn() };
    await dispatchInboundEvent(api, allowedAccount, mediaEvent, okClient() as never, logger);
    expect(logger.warn).not.toHaveBeenCalled();
  });

  it("NEVER logs the signed URL — it is a credential", async () => {
    const { api } = fakeApi();
    const client = okClient({ resolveMediaUrl: vi.fn(async () => signedUrl), downloadMedia: vi.fn(async () => null) });
    const logger = { warn: vi.fn() };
    await dispatchInboundEvent(api, allowedAccount, mediaEvent, client as never, logger);
    for (const call of logger.warn.mock.calls) {
      expect(call.join(" ")).not.toContain(signedUrl);
    }
  });
});

describe("createDeliveryAdapter (ChannelEventDeliveryAdapter over existing send path)", () => {
  const to = "14155552671";
  const info = { kind: "final" as const };

  it("delivers text through sendText and returns the receipt messageIds", async () => {
    const client = okClient();
    const adapter = createDeliveryAdapter(allowedAccount, to, client as never, { warn: vi.fn() });
    const result = await adapter.deliver({ text: "pong" }, info);
    expect(client.sendText).toHaveBeenCalledWith("111", to, "pong");
    expect(result).toEqual({ messageIds: ["wamid.out"] });
  });

  it("delivers media urls through sendMediaByUrl with the inferred WhatsApp kind", async () => {
    const client = okClient();
    const adapter = createDeliveryAdapter(allowedAccount, to, client as never, { warn: vi.fn() });
    await adapter.deliver({ mediaUrls: ["https://cdn.example/pic.jpg"] }, info);
    expect(client.sendMediaByUrl).toHaveBeenCalledWith("111", to, "https://cdn.example/pic.jpg", "image");
  });

  it("throws on send failure and onError logs through the threaded logger", async () => {
    const client = okClient({ sendText: vi.fn(async () => ({ ok: false, status: 500, error: "boom" })) });
    const logger = { warn: vi.fn() };
    const adapter = createDeliveryAdapter(allowedAccount, to, client as never, logger);
    await expect(adapter.deliver({ text: "pong" }, info)).rejects.toThrow("WhatsApp send failed");
    adapter.onError!(new Error("boom"), { kind: "final" });
    expect(logger.warn.mock.calls[0][0]).toContain("kind=final");
  });
});
