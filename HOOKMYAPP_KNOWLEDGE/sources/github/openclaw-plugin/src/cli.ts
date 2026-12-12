import { execFile } from "node:child_process";
import { createRequire } from "node:module";
import { dirname, join } from "node:path";
import { promisify } from "node:util";
import { CHANNEL_ID, DEFAULT_ACCOUNT_ID, WEBHOOK_BASE_PATH } from "./constants.js";
import type { AccountConfig, ChannelConfig, ResolvedAccount } from "./config.js";

const execFileP = promisify(execFile);

export interface SetupFlags {
  channel?: string;
  webhookUrl?: string;
  account?: string;
  writeConfig?: boolean;
  registerWebhook?: boolean;
  allowFrom?: string[];
  dmSecurity?: "allowlist" | "open";
  defaultTo?: string;
  dryRun?: boolean;
  json?: boolean;
}

/** Parse `hookmyapp channels env <channel>` output (dotenv KEY=value lines). */
export function parseEnvOutput(text: string): Record<string, string> {
  const out: Record<string, string> = {};
  for (const line of text.split("\n")) {
    const m = /^([A-Z][A-Z0-9_]*)=(.*)$/.exec(line.trim());
    if (m) out[m[1]] = m[2];
  }
  return out;
}

export function buildConfigPatch(
  flags: SetupFlags,
  env: Record<string, string>,
): { path: string[]; value: AccountConfig } {
  // Only set keys actually present in `env` — `applyConfigPatch` spreads this object
  // last over the existing draft, so a key present-but-`undefined` here would silently
  // overwrite a previously-configured value (e.g. webhookHmacSecret) with `undefined`
  // on a re-run against a partial `channels env` output (reported: PR #1 review).
  const value: AccountConfig = { enabled: true };
  if (env.META_GRAPH_API_URL) value.metaGraphApiUrl = env.META_GRAPH_API_URL;
  if (env.WHATSAPP_ACCESS_TOKEN) value.accessToken = env.WHATSAPP_ACCESS_TOKEN; // sensitive: true in manifest uiHints — OpenClaw config IS the secret store (D3)
  if (env.WHATSAPP_PHONE_NUMBER_ID) value.phoneNumberId = env.WHATSAPP_PHONE_NUMBER_ID;
  if (env.WEBHOOK_HMAC_SECRET) value.webhookHmacSecret = env.WEBHOOK_HMAC_SECRET;
  if (env.VERIFY_TOKEN) value.verifyToken = env.VERIFY_TOKEN;
  if (env.HOOKMYAPP_CHANNEL_ID) value.channelId = env.HOOKMYAPP_CHANNEL_ID;
  if (flags.allowFrom?.length) value.allowFrom = flags.allowFrom;
  if (flags.dmSecurity) value.dmSecurity = flags.dmSecurity;
  if (flags.defaultTo) value.defaultTo = flags.defaultTo;
  const account = flags.account ?? DEFAULT_ACCOUNT_ID;
  return account === DEFAULT_ACCOUNT_ID
    ? { path: ["channels", CHANNEL_ID], value }
    : { path: ["channels", CHANNEL_ID, "accounts", account], value };
}

export interface SetupPlan {
  patch: { path: string[]; value: AccountConfig };
  transportCommand?: string;
  registerWebhookCommand?: string;
  summary: Record<string, string>;
  warnings: string[];
}

export function buildSetupPlan(flags: SetupFlags, env: Record<string, string>, gatewayPort: number): SetupPlan {
  const patch = buildConfigPatch(flags, env);
  const warnings: string[] = [];
  if (flags.dmSecurity === "open") warnings.push("dmSecurity=open admits every sender — development only.");
  if (!flags.allowFrom?.length && flags.dmSecurity !== "open") {
    warnings.push("No --allow-from given: allowlist is empty (default-closed) — the agent will answer nobody until you add senders.");
  }
  const plan: SetupPlan = {
    patch,
    summary: {
      channel: flags.channel ?? "(unset)",
      account: flags.account ?? DEFAULT_ACCOUNT_ID,
      accessToken: env.WHATSAPP_ACCESS_TOKEN ? "available" : "missing",
      webhookHmacSecret: env.WEBHOOK_HMAC_SECRET ? "available" : "missing",
      verifyToken: env.VERIFY_TOKEN ? "available" : "missing",
      phoneNumberId: env.WHATSAPP_PHONE_NUMBER_ID ?? "(unset)",
    },
    warnings,
  };
  if (flags.webhookUrl && flags.registerWebhook) {
    plan.registerWebhookCommand = `hookmyapp channels webhook set ${flags.channel} --url ${flags.webhookUrl}`;
  } else {
    if (flags.registerWebhook && !flags.webhookUrl) {
      warnings.push("--register-webhook requires --webhook-url — ignoring, falling back to local transport.");
    }
    // Default transport (D2): CLI-provisioned Cloudflare Tunnel to the OpenClaw gateway port.
    // Route suffix = account id (http.ts's accountIdForPath): the default account is the bare
    // base path, any named account needs /<account-id> or its deliveries 404.
    plan.transportCommand = `hookmyapp channels listen ${flags.channel} --port ${gatewayPort} --path ${webhookPathFor(flags.account)}`;
  }
  return plan;
}

/** Bare base path for the default account; suffixed with /<account-id> for any named account. */
function webhookPathFor(accountId: string | undefined): string {
  const isDefault = !accountId || accountId === DEFAULT_ACCOUNT_ID;
  return isDefault ? WEBHOOK_BASE_PATH : `${WEBHOOK_BASE_PATH}/${accountId}`;
}

export interface DoctorCheck { name: string; status: "ok" | "available" | "missing" | "unknown"; detail?: string }
export interface DoctorReport { checks: DoctorCheck[]; nextSteps: string[] }

export function buildDoctorReport(account: ResolvedAccount | null, webhookStatus: string): DoctorReport {
  const checks: DoctorCheck[] = [];
  const nextSteps: string[] = [];
  const secret = (name: string, present: boolean, fix: string): void => {
    checks.push({ name, status: present ? "available" : "missing" });
    if (!present) nextSteps.push(fix);
  };
  if (!account) {
    return {
      checks: [{ name: "config", status: "missing" }],
      nextSteps: ["Run: openclaw hookmyapp-whatsapp setup --channel <ch_...> --write-config"],
    };
  }
  checks.push({ name: "config", status: account.configured ? "ok" : "missing", detail: `account=${account.accountId}` });
  secret("accessToken", Boolean(account.accessToken), "Pull credentials: hookmyapp channels env <channel> --write .env (or setup --write-config)");
  secret("webhookHmacSecret", Boolean(account.webhookHmacSecret), "Missing HMAC secret: all deliveries will be rejected. Re-run setup.");
  secret("verifyToken", Boolean(account.verifyToken), "Missing Verify Token: webhook registration probes will fail. Re-run setup.");
  checks.push({ name: "webhookRegistration", status: webhookStatus === "registered" ? "ok" : "unknown", detail: webhookStatus });
  if (webhookStatus !== "registered") {
    nextSteps.push(`Local transport: hookmyapp channels listen ${account.channelId || "<channel>"} --port <gateway-port> --path ${webhookPathFor(account.accountId)}`);
    nextSteps.push("Public URL instead: hookmyapp channels webhook set <channel> --url https://host/hookmyapp/webhook");
  }
  if (!account.configured) nextSteps.push("Run: openclaw hookmyapp-whatsapp setup --channel <ch_...> --write-config");
  return { checks, nextSteps };
}

/** Resolve the bundled @gethookmyapp/cli bin. Lazy — only called inside command runs, never at import. */
export function hookmyappBinPath(): string {
  const require = createRequire(import.meta.url);
  const pkgPath = require.resolve("@gethookmyapp/cli/package.json");
  const pkg = require(pkgPath) as { bin: string | Record<string, string> };
  const rel = typeof pkg.bin === "string" ? pkg.bin : pkg.bin.hookmyapp;
  return join(dirname(pkgPath), rel);
}

export async function runHookMyAppCli(args: string[]): Promise<string> {
  const { stdout } = await execFileP(process.execPath, [hookmyappBinPath(), ...args], {
    env: process.env,
    maxBuffer: 4 * 1024 * 1024,
  });
  return stdout;
}

/**
 * Minimal duck-typed slice of `commander`'s `Command`, matching what
 * `OpenClawPluginCliContext.program` actually is (verified in
 * `node_modules/openclaw/dist/types-DaHgOqFX.d.ts`: `program: Command` from
 * the `commander` package — NOT a `{ registerCli(spec: object) }` descriptor
 * schema as the brief assumed; see PINS.md gap noted in Task 13's report).
 * Duck-typed here (rather than `import type { Command } from "commander"`)
 * because `commander` isn't a direct dependency of this package — it only
 * arrives transitively via the `openclaw` peer dependency.
 */
interface CliCommand {
  command(nameAndArgs: string): CliCommand;
  description(text: string): CliCommand;
  requiredOption(flags: string, description?: string): CliCommand;
  option(flags: string, description?: string): CliCommand;
  action(fn: (opts: Record<string, unknown>) => void | Promise<void>): CliCommand;
}

interface CliRegistrarCtx {
  program: CliCommand;
  config: unknown;
}

interface ConfigMutateApi {
  registerCli(registrar: (ctx: CliRegistrarCtx) => void | Promise<void>, opts?: { commands?: string[] }): void;
  runtime: {
    config: {
      mutateConfigFile(params: {
        afterWrite: { mode: "auto" } | { mode: "restart" | "none"; reason: string };
        mutate: (draft: Record<string, unknown>) => void;
      }): Promise<unknown>;
    };
  };
}

/** Merge `patch.value` into the config tree at `patch.path`, preserving sibling keys (e.g. a peer `accounts` map). */
function applyConfigPatch(draft: Record<string, unknown>, patch: { path: string[]; value: AccountConfig }): void {
  let node = draft;
  for (const key of patch.path.slice(0, -1)) {
    node = (node[key] ??= {}) as Record<string, unknown>;
  }
  const lastKey = patch.path[patch.path.length - 1];
  node[lastKey] = { ...(node[lastKey] as object | undefined), ...patch.value };
}

function printSetupResult(plan: SetupPlan, flags: SetupFlags): void {
  if (flags.json) {
    console.log(JSON.stringify({
      summary: plan.summary,
      transportCommand: plan.transportCommand,
      registeredWebhook: Boolean(plan.registerWebhookCommand && !flags.dryRun),
      warnings: plan.warnings,
      dryRun: Boolean(flags.dryRun),
    }, null, 2));
    return;
  }
  for (const [k, v] of Object.entries(plan.summary)) console.log(`${k}: ${v}`);
  if (plan.transportCommand) console.log(`\nStart the local transport:\n  ${plan.transportCommand}`);
  if (plan.registerWebhookCommand && !flags.dryRun) console.log(`\nRegistered webhook: ${flags.webhookUrl}`);
  for (const w of plan.warnings) console.log(`WARNING: ${w}`);
}

function printDoctorReport(report: DoctorReport, json: boolean): void {
  if (json) {
    console.log(JSON.stringify(report, null, 2));
    return;
  }
  for (const c of report.checks) console.log(`${c.status.padEnd(9)} ${c.name}${c.detail ? ` (${c.detail})` : ""}`);
  if (report.nextSteps.length) console.log(`\nNext steps:\n${report.nextSteps.map((s) => `  - ${s}`).join("\n")}`);
}

/** Note: `hookmyapp login` remains human-only (interactive) — setup assumes an authenticated CLI and doctor degrades to `unknown` when it isn't. */
export function registerCli(api: ConfigMutateApi): void {
  api.registerCli(({ program, config }) => {
    const gatewayPort = (config as { gateway?: { port?: number } } | undefined)?.gateway?.port ?? 18789;
    const root = program.command(CHANNEL_ID).description("HookMyApp WhatsApp channel: setup and diagnostics");

    root
      .command("setup")
      .description("Connect a HookMyApp channel: pull env, write config, print the transport one-liner")
      .requiredOption("--channel <id>", "HookMyApp channel id (ch_...)")
      .option("--webhook-url <url>", "Public URL to register with HookMyApp instead of the local transport")
      .option("--account <id>", `OpenClaw account id (default: "${DEFAULT_ACCOUNT_ID}")`)
      .option("--write-config", "Persist the resolved values into openclaw config")
      .option("--register-webhook", "Register --webhook-url with HookMyApp (requires --webhook-url)")
      .option("--allow-from <numbers...>", "E.164 sender(s) allowed to DM (repeatable)")
      .option("--dm-security <mode>", "allowlist|open")
      .option("--default-to <target>", "Default outbound target")
      .option("--dry-run", "Print the plan only — no config write, no HookMyApp calls")
      .option("--json", "Machine-readable output")
      .action(async (opts) => {
        const flags: SetupFlags = {
          channel: opts.channel as string,
          webhookUrl: opts.webhookUrl as string | undefined,
          account: opts.account as string | undefined,
          writeConfig: Boolean(opts.writeConfig),
          registerWebhook: Boolean(opts.registerWebhook),
          allowFrom: opts.allowFrom as string[] | undefined,
          dmSecurity: opts.dmSecurity as SetupFlags["dmSecurity"],
          defaultTo: opts.defaultTo as string | undefined,
          dryRun: Boolean(opts.dryRun),
          json: Boolean(opts.json),
        };
        const env = parseEnvOutput(await runHookMyAppCli(["channels", "env", flags.channel!]));
        const plan = buildSetupPlan(flags, env, gatewayPort);
        if (!flags.dryRun && flags.writeConfig) {
          await api.runtime.config.mutateConfigFile({
            afterWrite: { mode: "auto" }, // reload.configPrefixes covers channels.hookmyapp-whatsapp (channel.ts) — hot-reloads, no restart needed
            mutate: (draft) => applyConfigPatch(draft, plan.patch),
          });
        }
        if (!flags.dryRun && plan.registerWebhookCommand) {
          await runHookMyAppCli(["channels", "webhook", "set", flags.channel!, "--url", flags.webhookUrl!]);
        }
        printSetupResult(plan, flags);
      });

    root
      .command("doctor")
      .description("Config/secret/webhook/tunnel status + next steps")
      .option("--account <id>", `OpenClaw account id (default: "${DEFAULT_ACCOUNT_ID}")`)
      .option("--json", "Machine-readable output")
      .action(async (opts) => {
        const { resolveAccount } = await import("./config.js");
        const channelCfg = (config as { channels?: Record<string, ChannelConfig> } | undefined)?.channels?.[CHANNEL_ID];
        const account = resolveAccount(channelCfg, (opts.account as string | undefined) ?? DEFAULT_ACCOUNT_ID, process.env);
        let webhookStatus = "unknown";
        try {
          const out = await runHookMyAppCli(["channels", "list", "--json"]);
          // `channels list --json` emits `id` (NOT `publicId`) — known CLI trap.
          const channels = JSON.parse(out) as Array<{ id?: string; webhookUrl?: string }>;
          const mine = channels.find((c) => c.id === account?.channelId);
          webhookStatus = mine?.webhookUrl ? "registered" : "not-registered";
        } catch {
          webhookStatus = "unknown (hookmyapp CLI unavailable or not logged in)";
        }
        const report = buildDoctorReport(account, webhookStatus);
        printDoctorReport(report, Boolean(opts.json));
      });
  }, { commands: [CHANNEL_ID] });
}
