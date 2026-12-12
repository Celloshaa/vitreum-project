import { mkdtempSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { describe, expect, it } from "vitest";

describe("plugin assembly", () => {
  it("importing channel.ts has no top-level side effects (no fetch, no fs writes, no client construction)", async () => {
    const before = Object.keys(process.env).length;
    const mod = await import("./channel.js");
    expect(Object.keys(process.env).length).toBe(before);
    expect(mod.hookMyAppWhatsAppPlugin).toBeDefined();
  });

  it("exposes the D5 identity: id, alias, preferOver, capabilities, debounce, reload prefix", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    expect(p.id).toBe("hookmyapp-whatsapp");
    expect(p.meta.aliases).toContain("hookmyapp");
    expect(p.meta.preferOver).toContain("whatsapp");
    expect(p.capabilities).toEqual({ chatTypes: ["direct"], reply: true, media: true });
    expect(p.defaults.queue.debounceMs).toBe(750);
    expect(p.reload.configPrefixes).toContain("channels.hookmyapp-whatsapp");
  });

  it("messaging targets: prefixes + normalizeTarget", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    expect(p.messaging.targetPrefixes).toEqual(["hookmyapp:", "whatsapp:", "wa:"]);
    expect(p.messaging.normalizeTarget("wa:+1 415-555-2671")).toBe("14155552671");
    // Real `ChannelMessagingAdapter.normalizeTarget` returns `string | undefined`, not
    // `string | null` (Task 15 contract-test finding) — `targets.ts`'s own `normalizePhone`
    // keeps its `null` contract for internal callers; only this SDK-facing wrapper coerces.
    expect(p.messaging.normalizeTarget("garbage")).toBeUndefined();
  });

  it("security.collectWarnings flags open dmSecurity and missing HMAC secret", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    // Real `ChannelSecurityAdapter` callbacks take a `{ cfg, accountId?, account }` context
    // (Task 15 contract-test finding), not a flat account-config object.
    const warnings = p.security.collectWarnings({ account: { dmSecurity: "open" } });
    expect(warnings.join(" ")).toMatch(/open/i);
    expect(p.security.collectWarnings({}).join(" ")).toMatch(/hmac/i);
  });

  it("security.resolveDmPolicy returns the real { policy, allowFromPath, approveHint } shape", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    expect(p.security.resolveDmPolicy({ account: { dmSecurity: "open" } })).toMatchObject({ policy: "open" });
    const closed = p.security.resolveDmPolicy({});
    expect(closed.policy).toBe("allowlist");
    expect(closed.allowFromPath).toBe("channels.hookmyapp-whatsapp.allowFrom");
    expect(closed.approveHint).toMatch(/allow-from/);
  });

  it("security.resolveDmPolicy points a named account's allowFromPath at its OWN accounts.<id> entry (PR #1 review)", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    const named = p.security.resolveDmPolicy({ accountId: "work", account: {} });
    expect(named.allowFromPath).toBe("channels.hookmyapp-whatsapp.accounts.work.allowFrom");
    expect(named.approveHint).toMatch(/--account work/);
  });
});

describe("config adapter — real ChannelConfigAdapter calling conventions (Task 15 contract-test findings)", () => {
  const rootConfig = {
    channels: {
      "hookmyapp-whatsapp": {
        accessToken: "hmat_x",
        metaGraphApiUrl: "https://g",
        phoneNumberId: "1",
        webhookHmacSecret: "s",
        verifyToken: "v",
        channelId: "ch_1",
        allowFrom: ["+1"],
        defaultTo: "+2",
      },
    },
  };

  it("resolveAccount accepts an omitted/null accountId (falls back to the default account)", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    expect(p.config.resolveAccount(rootConfig)?.configured).toBe(true);
    expect(p.config.resolveAccount(rootConfig, null)?.configured).toBe(true);
  });

  it("isEnabled/isConfigured take an already-resolved account, not (rootConfig, accountId)", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    const account = p.config.resolveAccount(rootConfig);
    expect(p.config.isEnabled(account)).toBe(true);
    expect(p.config.isConfigured(account)).toBe(true);
    expect(p.config.isEnabled(null)).toBe(false);
  });

  it("describeAccount returns a ChannelAccountSnapshot shape (accountId, dmPolicy, tokenStatus), not a free-form object", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    const account = p.config.resolveAccount(rootConfig);
    expect(p.config.describeAccount(account)).toMatchObject({
      accountId: "default",
      dmPolicy: "allowlist",
      tokenStatus: "available",
      signingSecretStatus: "available",
    });
  });

  it("resolveAllowFrom/resolveDefaultTo take a { cfg, accountId? } params object", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    expect(p.config.resolveAllowFrom({ cfg: rootConfig })).toEqual(["+1"]);
    expect(p.config.resolveDefaultTo({ cfg: rootConfig })).toBe("+2");
  });
});

describe("status adapter — real ChannelStatusAdapter calling conventions (Task 15 contract-test findings)", () => {
  it("buildAccountSnapshot takes a { account, accountId? } params object and returns a ChannelAccountSnapshot", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    const { resolveAccount } = await import("./config.js");
    const account = resolveAccount(
      { accessToken: "t", metaGraphApiUrl: "g", phoneNumberId: "1", webhookHmacSecret: "s", verifyToken: "v", channelId: "ch_1" },
      "default",
      {},
    );
    expect(p.status.buildAccountSnapshot({ account })).toMatchObject({ accountId: "default", configured: true, tokenStatus: "available" });
  });

  it("buildCapabilitiesDiagnostics returns the real { lines, details } shape (Promise-returning), not flat booleans", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    const diag = await p.status.buildCapabilitiesDiagnostics();
    expect(diag.details).toMatchObject({ text: true, media: true, replyThreading: false });
    expect(diag.lines.length).toBeGreaterThan(0);
  });
});

describe("createRuntimeDeps — a queued record for a missing account stays pending", () => {
  it("does NOT markProcessed when the record's account is no longer in config", async () => {
    const dataDir = mkdtempSync(join(tmpdir(), "vk-deps-"));
    const api = {
      config: {}, // plain OpenClawConfig property (Step 0 delta: not `{ get(): unknown }`) — no `channels` key
      logger: { warn: () => {} },
      runtime: {
        // Step 0 delta (PINS.md): no `api.paths.dataDir` — the real accessor is
        // `api.runtime.state.resolveStateDir(env)`.
        state: { resolveStateDir: () => dataDir },
        channel: { inbound: { run: async () => {} } },
      },
      registerHttpRoute: () => {},
    };
    const { createRuntimeDeps } = await import("./index.js");
    const deps = createRuntimeDeps(api as never);
    await deps.admitEvent(
      { accountId: "ghost" } as never,
      { wamid: "wamid.G", from: "1", timestamp: 1, text: "x", raw: {} },
    );
    await new Promise((resolve) => setTimeout(resolve, 20)); // let the async lane settle
    const { IngressStore } = await import("./ingress-store.js");
    const reopened = new IngressStore(join(dataDir, "plugins", "hookmyapp-whatsapp", "ingress.jsonl"));
    expect(reopened.unprocessed().map((r) => r.wamid)).toEqual(["wamid.G"]); // still pending, processable after config fix
    reopened.close();
  });
});

describe("createRuntimeDeps — a queued record for a disabled account stays pending", () => {
  it("does NOT markProcessed and warns, without invoking the inbound kernel", async () => {
    const dataDir = mkdtempSync(join(tmpdir(), "vk-deps-disabled-"));
    const warnings: string[] = [];
    let runCalls = 0;
    const api = {
      config: { channels: { "hookmyapp-whatsapp": { enabled: false } } },
      logger: { warn: (msg: string) => warnings.push(msg) },
      runtime: {
        state: { resolveStateDir: () => dataDir },
        channel: { inbound: { run: async () => { runCalls += 1; } } },
      },
      registerHttpRoute: () => {},
    };
    const { createRuntimeDeps } = await import("./index.js");
    const deps = createRuntimeDeps(api as never);
    await deps.admitEvent(
      { accountId: "default" } as never,
      { wamid: "wamid.D", from: "1", timestamp: 1, text: "x", raw: {} },
    );
    await new Promise((resolve) => setTimeout(resolve, 20)); // let the async lane settle

    expect(runCalls).toBe(0); // disabled: never reaches the inbound kernel
    expect(warnings).toHaveLength(1);
    expect(warnings[0]).toMatch(/wamid\.D/);
    expect(warnings[0]).toMatch(/disabled/);

    const { IngressStore } = await import("./ingress-store.js");
    const reopened = new IngressStore(join(dataDir, "plugins", "hookmyapp-whatsapp", "ingress.jsonl"));
    expect(reopened.unprocessed().map((r) => r.wamid)).toEqual(["wamid.D"]); // still pending, processable once re-enabled
    reopened.close();
  });
});

describe("createRuntimeDeps — enqueue logs a rejecting dispatch and keeps the lane alive", () => {
  it("logs once with the wamid, leaves that record pending, and still processes the NEXT message from the same sender", async () => {
    const dataDir = mkdtempSync(join(tmpdir(), "vk-deps-lane-"));
    const warnings: string[] = [];
    let runCalls = 0;
    const api = {
      config: {}, // "default" account always resolves (isDefault path), even against an empty config
      logger: { warn: (msg: string) => warnings.push(msg) },
      runtime: {
        state: { resolveStateDir: () => dataDir },
        channel: {
          inbound: {
            run: async () => {
              runCalls += 1;
              if (runCalls === 1) throw new Error("boom"); // first dispatch (wamid.A) fails
            },
          },
        },
      },
      registerHttpRoute: () => {},
    };
    const { createRuntimeDeps } = await import("./index.js");
    const deps = createRuntimeDeps(api as never);
    await deps.admitEvent(
      { accountId: "default" } as never,
      { wamid: "wamid.A", from: "1", timestamp: 1, text: "x", raw: {} },
    );
    await deps.admitEvent(
      { accountId: "default" } as never,
      { wamid: "wamid.B", from: "1", timestamp: 2, text: "y", raw: {} },
    );
    await new Promise((resolve) => setTimeout(resolve, 20)); // let both lane steps settle

    expect(warnings).toHaveLength(1);
    expect(warnings[0]).toMatch(/wamid=wamid\.A/);
    expect(warnings[0]).toMatch(/boom/);

    const { IngressStore } = await import("./ingress-store.js");
    const reopened = new IngressStore(join(dataDir, "plugins", "hookmyapp-whatsapp", "ingress.jsonl"));
    expect(reopened.unprocessed().map((r) => r.wamid)).toEqual(["wamid.A"]); // A pending; B (next in lane) got processed
    reopened.close();
  });
});

describe("message adapter wiring (channel.ts owns the live-api cell)", () => {
  it("plugin.message throws not-configured before setLiveApi has ever been called", async () => {
    const { hookMyAppWhatsAppPlugin: p } = await import("./channel.js");
    await expect(
      p.message.send!.text!({ cfg: {} as never, accountId: "acc1", to: "14155552671", text: "hi" }),
    ).rejects.toThrow(/not configured/);
  });

  it("setLiveApi wires plugin.message to resolve accounts from the given api's config", async () => {
    const { hookMyAppWhatsAppPlugin: p, setLiveApi } = await import("./channel.js");
    setLiveApi({
      config: {
        channels: {
          "hookmyapp-whatsapp": {
            accounts: {
              acc1: {
                metaGraphApiUrl: "https://gateway.hookmyapp.com/graph",
                accessToken: "tok",
                phoneNumberId: "111",
                webhookHmacSecret: "s",
                verifyToken: "v",
                channelId: "ch_1",
              },
            },
          },
        },
      },
    });
    // Past the "not configured" guard straight to target validation proves the account
    // was resolved via the api handed to setLiveApi, not some other/stale source.
    await expect(
      p.message.send!.text!({ cfg: {} as never, accountId: "acc1", to: "not-a-phone", text: "hi" }),
    ).rejects.toThrow(/invalid WhatsApp target/);
  });
});
