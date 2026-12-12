import { join } from "node:path";
import { defineChannelPluginEntry, type OpenClawConfig, type PluginRuntime } from "openclaw/plugin-sdk/channel-core";
import { CHANNEL_ID } from "./constants.js";
import { hookMyAppWhatsAppPlugin, setLiveApi } from "./channel.js";
import { registerWebhookRoute, type WebhookDeps } from "./http.js";
import { registerCli } from "./cli.js";
import { resolveAccount, type ChannelConfig } from "./config.js";
import { IngressStore, type QueueRecord } from "./ingress-store.js";
import type { InboundLogger } from "./inbound.js";

/**
 * Narrow slice of `OpenClawPluginApi` this plugin touches. Verified against
 * `node_modules/openclaw/dist/types-DaHgOqFX.d.ts` (Step 0) — deltas vs the brief:
 *  - No `api.paths.dataDir` (PINS.md): the real accessor is
 *    `api.runtime.state.resolveStateDir(env)`, joined with a plugin-owned subdir.
 *  - `api.config` is a plain `OpenClawConfig` property, not `{ get(): unknown }`.
 *  - There is no `api.registerChannelMessageAdapter`. Outbound wiring is the
 *    `ChannelPlugin.message` field (PINS.md: "Task 12's outbound wiring belongs
 *    on `message`, not `messaging`") — channel.ts owns that field and its own
 *    lazily-populated live-api cell; `registerFull` below just calls `setLiveApi(api)`.
 * `runtime.channel` uses the REAL `PluginRuntime["channel"]` type (Task 12.5) so
 * inbound.ts's `runtime.channel.inbound.run(...)` call typechecks against the
 * actual SDK turn contract instead of a hand-rolled shape.
 */
interface RuntimeApi {
  config: OpenClawConfig;
  logger: InboundLogger;
  runtime: {
    state: { resolveStateDir(env?: NodeJS.ProcessEnv): string };
    channel: PluginRuntime["channel"];
  };
  registerHttpRoute(opts: object): void;
}

function channelConfig(api: RuntimeApi): ChannelConfig | undefined {
  return (api.config as unknown as { channels?: Record<string, ChannelConfig> } | undefined)?.channels?.[CHANNEL_ID];
}

/**
 * Request-time account resolution + durable per-message admission (D5, P0):
 * plugin-owned JSONL store — admit() fsyncs before the route returns 200;
 * dispatch runs async afterwards, serialized per sender (conversation lane);
 * markProcessed only after agent dispatch; unprocessed records replay at startup.
 */
export function createRuntimeDeps(api: RuntimeApi): WebhookDeps & { replayPending(): Promise<void> } {
  const stateDir = api.runtime.state.resolveStateDir(process.env);
  const store = new IngressStore(join(stateDir, "plugins", CHANNEL_ID, "ingress.jsonl"));
  const lanes = new Map<string, Promise<void>>(); // per-sender ordering

  const dispatch = async (rec: QueueRecord): Promise<void> => {
    const { dispatchInboundEvent } = await import("./inbound.js"); // lazy: keeps entry import light
    const account = resolveAccount(channelConfig(api), rec.accountId, process.env);
    if (!account) {
      // Unknown/missing account (e.g. removed from config): do NOT markProcessed.
      // The record stays pending and becomes processable when the account returns.
      api.logger.warn(`[hookmyapp-whatsapp] queued event ${rec.wamid}: account "${rec.accountId}" not in config — leaving pending`);
      return;
    }
    if (!account.enabled) {
      // Disabled account: same "leave pending" policy as unknown — becomes processable when re-enabled.
      api.logger.warn(`[hookmyapp-whatsapp] queued event ${rec.wamid}: account "${rec.accountId}" is disabled — leaving pending`);
      return;
    }
    await dispatchInboundEvent(api, account, rec.payload, undefined, api.logger);
    store.markProcessed(rec.wamid); // mark-processed AFTER dispatch; a crash before this replays at startup
    // ponytail: a dispatch that THROWS stays unprocessed and replays every startup —
    // add a per-record attempt counter with a poison cap if a poison message ever shows up.
  };

  const enqueue = (rec: QueueRecord): void => {
    // A lane for a sender that's gone quiet must not linger forever (unbounded `lanes` growth
    // across many distinct senders — reported: PR #1 review): drop it once its tail settles,
    // guarded so a newer lane queued for the same sender in the meantime is never clobbered.
    const from = rec.payload.from;
    const tail = lanes.get(from) ?? Promise.resolve();
    const next = tail.then(() => dispatch(rec)).catch((err) => {
      // stays unprocessed; replays at startup — but a throwing dispatch must not vanish silently.
      api.logger.warn(`inbound dispatch failed for wamid=${rec.wamid}: ${String(err)} — record stays pending and will replay`);
    });
    lanes.set(from, next);
    void next.finally(() => {
      if (lanes.get(from) === next) lanes.delete(from);
    });
  };

  return {
    resolveAccountForPath: (accountId) => resolveAccount(channelConfig(api), accountId, process.env),
    admitEvent: async (account, event) => {
      const rec: QueueRecord = {
        wamid: event.wamid,
        accountId: account.accountId,
        receivedAt: new Date().toISOString(),
        payload: event,
      };
      if (!store.admit(rec)) return; // replay (forwarder/Meta retry): already durable, deduped
      enqueue(rec);                  // dispatch continues async — the 200 does not wait for the LLM turn
    },
    replayPending: async () => {
      for (const rec of store.unprocessed()) enqueue(rec);
    },
  };
}

// Explicit annotation avoids TS2742 ("inferred type cannot be named") on the
// declaration-emit build: `DefinedChannelPluginEntry` itself isn't part of the
// package's public subpath exports, so the return type must be referenced via
// `typeof defineChannelPluginEntry` rather than by importing the type directly.
const entry: ReturnType<typeof defineChannelPluginEntry> = defineChannelPluginEntry({
  id: CHANNEL_ID,
  name: "HookMyApp WhatsApp",
  description: "HookMyApp WhatsApp channel: HMAC-verified inbound, gateway outbound, local-first transport.",
  plugin: hookMyAppWhatsAppPlugin,
  registerCliMetadata(api) {
    registerCli(api);
  },
  registerFull(api) {
    // RuntimeApi is now a structural subset of the real OpenClawPluginApi (Task 12.5) —
    // this assignment is the compile-time proof; no `as unknown` escape hatch.
    const rt: RuntimeApi = api;
    setLiveApi(rt); // unlocks channel.ts's message-adapter resolver
    const deps = createRuntimeDeps(rt);
    registerWebhookRoute(rt, deps);
    void deps.replayPending(); // crash recovery: re-dispatch events admitted but not processed before the last shutdown
  },
});

export default entry;
