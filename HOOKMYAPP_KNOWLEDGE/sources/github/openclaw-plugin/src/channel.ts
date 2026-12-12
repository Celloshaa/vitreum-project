import { CHANNEL_ID, DEFAULT_ACCOUNT_ID, TARGET_PREFIXES } from "./constants.js";
import {
  describeAccount,
  listAccountIds,
  resolveAccount,
  type ChannelConfig,
  type ResolvedAccount,
} from "./config.js";
import { createMessageAdapter } from "./outbound.js";
import { normalizePhone } from "./targets.js";

function channelConfigOf(rootConfig: unknown): ChannelConfig | undefined {
  return (rootConfig as { channels?: Record<string, ChannelConfig> } | undefined)?.channels?.[CHANNEL_ID];
}

function resolveFromRoot(rootConfig: unknown, accountId: string): ResolvedAccount | null {
  return resolveAccount(channelConfigOf(rootConfig), accountId, process.env);
}

/**
 * Real `ChannelConfigAdapter.resolveAccount` (verified against the pinned .d.ts) always
 * returns a `ResolvedAccount` — never null. Core only ever calls it with accountIds sourced
 * from `listAccountIds`, which by construction always resolve (the default id, or a key of
 * `cfg.accounts`) — see channel-account-context-C0wkyVUe.js's "strict" path, which calls
 * `resolveAccount` with no null-guard. `resolveFromRoot`/`config.ts`'s `resolveAccount` still
 * legitimately return `ResolvedAccount | null` for genuinely-unknown ids (http.ts's webhook
 * 404 routing, outbound.ts's `requireAccount`) — that null semantics stays as-is elsewhere.
 * This wrapper exists ONLY to satisfy the SDK adapter's non-null contract for a
 * theoretical bogus accountId not reachable via `listAccountIds`: degrade to a disabled,
 * unconfigured placeholder rather than violate the contract or throw into core.
 */
function resolveAccountOrEmpty(rootConfig: unknown, accountId: string): ResolvedAccount {
  return (
    resolveFromRoot(rootConfig, accountId) ?? {
      accountId,
      enabled: false,
      configured: false,
      metaGraphApiUrl: "",
      accessToken: "",
      phoneNumberId: "",
      webhookHmacSecret: "",
      verifyToken: "",
      channelId: "",
      allowFrom: [],
      dmSecurity: "allowlist",
    }
  );
}

/**
 * Shape matches the SDK's real `ChannelAccountSnapshot` field names exactly
 * (`dmPolicy`, `tokenStatus`, `signingSecretStatus`, ...) — verified against
 * `node_modules/openclaw/dist/types.core-*.d.ts`. Used by both `config.describeAccount`
 * and `status.buildAccountSnapshot`, which the real `ChannelConfigAdapter`/
 * `ChannelStatusAdapter` types require to return this exact structured shape
 * (a Step 15 contract-test finding: earlier code returned a free-form object with
 * unrelated field names like `channelId`/`allowFromCount`, which never matched
 * `ChannelAccountSnapshot` and would have been silently ignored by OpenClaw core).
 */
function toAccountSnapshot(account: ResolvedAccount | null, accountId: string) {
  if (!account) return { accountId, enabled: false, configured: false };
  return {
    accountId: account.accountId,
    enabled: account.enabled,
    configured: account.configured,
    dmPolicy: account.dmSecurity,
    allowFrom: account.allowFrom,
    tokenStatus: account.accessToken ? "available" : "missing",
    signingSecretStatus: account.webhookHmacSecret ? "available" : "missing",
  };
}

/** Minimal slice of the real `OpenClawPluginApi` the message adapter needs: config lookup only. */
interface LiveApi {
  config: unknown;
}

/**
 * Set by index.ts's `registerFull` once real `api` is available; read lazily by the `message`
 * adapter below. Needed because `defineChannelPluginEntry` calls `api.registerChannel({ plugin })`
 * itself, BEFORE `registerFull` ever runs — and that call shallow-copies the plugin object
 * immediately (verified in the compiled SDK, `openclaw/dist/registry-*.js`
 * `normalizeRegisteredChannelPlugin`: `{ ...plugin, id, meta }`). The `message` field must
 * therefore be attached at literal-definition time (below, on `hookMyAppWhatsAppPlugin` itself)
 * with lazy api resolution inside its send methods — attaching it later, inside `registerFull`,
 * would attach it to a plugin object no one uses (the registry already holds its own copy).
 */
let liveApi: LiveApi | null = null;

/** Called by index.ts's `registerFull` once real `api` is available. */
export function setLiveApi(api: LiveApi): void {
  liveApi = api;
}

export const hookMyAppWhatsAppPlugin = {
  id: CHANNEL_ID,
  meta: {
    id: CHANNEL_ID,
    label: "HookMyApp WhatsApp",
    selectionLabel: "HookMyApp WhatsApp",
    aliases: ["hookmyapp"],
    docsPath: "https://docs.hookmyapp.com/whatsapp/openclaw",
    blurb: "WhatsApp via HookMyApp: HMAC-verified inbound webhooks, replies through the HookMyApp Meta Gateway, fully local with `hookmyapp channels listen`.",
    markdownCapable: false,
    preferOver: ["whatsapp"],
  },
  capabilities: { chatTypes: ["direct" as const], reply: true, media: true },
  message: createMessageAdapter((accountId) => (liveApi ? resolveFromRoot(liveApi.config, accountId) : null)),
  defaults: { queue: { debounceMs: 750 } },
  reload: { configPrefixes: [`channels.${CHANNEL_ID}`] },
  config: {
    listAccountIds: (rootConfig: unknown) => listAccountIds(channelConfigOf(rootConfig)),
    // Real `ChannelConfigAdapter.resolveAccount` signature takes an optional/nullable
    // accountId (verified against the pinned .d.ts, Task 15 contract-test finding) —
    // a required-string param would reject calls that omit it.
    resolveAccount: (rootConfig: unknown, accountId?: string | null) =>
      resolveAccountOrEmpty(rootConfig, accountId ?? DEFAULT_ACCOUNT_ID),
    inspectAccount: (rootConfig: unknown, accountId?: string | null) => {
      const a = resolveFromRoot(rootConfig, accountId ?? DEFAULT_ACCOUNT_ID);
      return a ? describeAccount(a) : `unknown account "${accountId ?? DEFAULT_ACCOUNT_ID}"`;
    },
    defaultAccountId: () => DEFAULT_ACCOUNT_ID,
    // isEnabled/isConfigured/describeAccount take an ALREADY-RESOLVED account as their
    // first argument (`(account, cfg) => ...`), not `(rootConfig, accountId)` — a Task 15
    // contract-test finding: the previous positional convention was inverted from what
    // OpenClaw core actually calls these with.
    isEnabled: (account: ResolvedAccount | null) => account?.enabled ?? false,
    isConfigured: (account: ResolvedAccount | null) => account?.configured ?? false,
    describeAccount: (account: ResolvedAccount | null) =>
      toAccountSnapshot(account, account?.accountId ?? DEFAULT_ACCOUNT_ID),
    resolveAllowFrom: (params: { cfg: unknown; accountId?: string | null }) =>
      resolveFromRoot(params.cfg, params.accountId ?? DEFAULT_ACCOUNT_ID)?.allowFrom,
    // Real per-account default-target hook (verified against the pinned .d.ts) — Task 15
    // contract-test finding: "no target given, use the configured default" belongs here,
    // not on `messaging.targetResolver` (a differently-shaped directory-resolution hook
    // this plugin doesn't need; removed below).
    resolveDefaultTo: (params: { cfg: unknown; accountId?: string | null }) =>
      resolveFromRoot(params.cfg, params.accountId ?? DEFAULT_ACCOUNT_ID)?.defaultTo,
  },
  security: {
    // ctx is `{ cfg, accountId?, account }` (verified against the pinned .d.ts) — a
    // Task 15 contract-test finding: this previously took a flat account-config object
    // directly instead of the real `{ account }`-wrapped context.
    resolveDmPolicy: (ctx: { accountId?: string | null; account?: { dmSecurity?: string } | null }) => {
      const isDefault = !ctx.accountId || ctx.accountId === DEFAULT_ACCOUNT_ID;
      // Named accounts store their allowlist under accounts.<id>.allowFrom (config.ts's
      // resolveAccount) — pointing this at the default-account path would let an approval
      // UI write the sender somewhere inbound preflight never reads (reported: PR #1 review).
      const allowFromPath = isDefault
        ? `channels.${CHANNEL_ID}.allowFrom`
        : `channels.${CHANNEL_ID}.accounts.${ctx.accountId}.allowFrom`;
      const accountFlag = isDefault ? "" : ` --account ${ctx.accountId}`;
      return {
        policy: ctx.account?.dmSecurity === "open" ? "open" : "allowlist", // default-closed (D7)
        allowFromPath,
        approveHint: `Add the sender's WhatsApp number to allowFrom: openclaw hookmyapp-whatsapp setup --allow-from <number>${accountFlag}`,
      };
    },
    collectWarnings: (ctx: { account?: { dmSecurity?: string; webhookHmacSecret?: string } | null }): string[] => {
      const warnings: string[] = [];
      if (ctx.account?.dmSecurity === "open") {
        warnings.push("dmSecurity is 'open': ANY WhatsApp sender can start agent turns. Use an allowFrom allowlist outside development.");
      }
      if (!ctx.account?.webhookHmacSecret && !process.env.WEBHOOK_HMAC_SECRET) {
        warnings.push("No webhook HMAC secret configured: ALL inbound deliveries will be rejected until one is set (verification is mandatory).");
      }
      return warnings;
    },
  },
  // No `setup` field: `ChannelSetupAdapter.applyAccountConfig` is a required member this
  // plugin doesn't implement — account setup is deliberately handled by the bundled CLI
  // command (Task 13's `openclaw hookmyapp-whatsapp setup`, documented in the skill and
  // README), not OpenClaw's generic setup-wizard adapter. A placeholder `{ instructions }`
  // object here (removed by Task 15) never matched the real type and was never read by
  // anything — dead weight, not a real integration point.
  status: {
    buildAccountSnapshot: (params: { account: ResolvedAccount | null; accountId?: string }) =>
      toAccountSnapshot(params.account, params.accountId ?? params.account?.accountId ?? DEFAULT_ACCOUNT_ID),
    // Real `ChannelStatusAdapter.buildCapabilitiesDiagnostics` returns
    // `Promise<ChannelCapabilitiesDiagnostics | undefined>` shaped as `{ lines?, details? }`,
    // not a flat capabilities-booleans object (Task 15 contract-test finding).
    buildCapabilitiesDiagnostics: async () => ({
      lines: [
        { text: "text: yes" },
        { text: "media: yes" },
        { text: "reply threading: no" },
        { text: "group chats: no" },
        { text: "audio transcription: no" }, // no transcription in v1 (documented); OpenClaw STT may consume fetched audio
      ],
      details: { text: true, media: true, replyThreading: false, groupChats: false, audioTranscription: false },
    }),
  },
  messaging: {
    targetPrefixes: [...TARGET_PREFIXES],
    normalizeTarget: (raw: string) => normalizePhone(raw) ?? undefined,
  },
  agentPrompt: {
    // Real field is `messageToolHints` (verified against the pinned .d.ts) — a Task 15
    // contract-test finding: the previous `hints` key doesn't exist on
    // `ChannelAgentPromptAdapter`, so OpenClaw core never read it; these hints were dead.
    messageToolHints: () => [
      "Messages are WhatsApp DMs relayed by HookMyApp; plain text only (no markdown rendering).",
      "Keep replies under 4096 characters where possible; longer replies are split into multiple messages.",
      "WhatsApp business-initiated messages outside the 24h customer-service window may be rejected by Meta.",
    ],
  },
};
