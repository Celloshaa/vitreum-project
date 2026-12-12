import { describe, expect, it, vi } from "vitest";
import { buildConfigPatch, buildDoctorReport, buildSetupPlan, parseEnvOutput, registerCli } from "./cli.js";
import { resolveAccount } from "./config.js";

// Fakes execFile so `runHookMyAppCli` (which shells out to the real `@gethookmyapp/cli`
// bin via execFile) never actually spawns a process in these unit tests. Args-aware
// (PR #1 review: a mock that always returns the dotenv shape means `channels list --json`
// always fails JSON.parse, so doctor's registered/not-registered resolution — the branch
// beyond the `catch`'s "unknown" fallback — was never exercised) — matches the existing
// `vi.mock("node:fs", ...)` pattern in ingress-store.test.ts.
vi.mock("node:child_process", () => ({
  execFile: (
    _file: string,
    args: string[],
    _opts: unknown,
    cb: (err: Error | null, result: { stdout: string; stderr: string }) => void,
  ) => {
    const isChannelsListJson = args.includes("list") && args.includes("--json");
    cb(null, {
      stdout: isChannelsListJson
        ? JSON.stringify([{ id: "ch_abc", webhookUrl: "https://host/hookmyapp/webhook" }])
        : [
            "META_GRAPH_API_URL=https://gateway.hookmyapp.com/graph",
            "WHATSAPP_ACCESS_TOKEN=hmat_secret_token",
            "WHATSAPP_PHONE_NUMBER_ID=111222333",
            "WEBHOOK_HMAC_SECRET=the-hmac-secret",
            "VERIFY_TOKEN=the-verify-token",
            "HOOKMYAPP_CHANNEL_ID=ch_abc",
          ].join("\n"),
      stderr: "",
    });
  },
}));

const ENV_TEXT = [
  "META_GRAPH_API_URL=https://gateway.hookmyapp.com/graph",
  "WHATSAPP_ACCESS_TOKEN=hmat_secret_token",
  "WHATSAPP_PHONE_NUMBER_ID=111222333",
  "WEBHOOK_HMAC_SECRET=the-hmac-secret",
  "VERIFY_TOKEN=the-verify-token",
  "HOOKMYAPP_CHANNEL_ID=ch_abc",
].join("\n");

describe("parseEnvOutput", () => {
  it("parses KEY=value lines, ignoring comments and blanks", () => {
    const env = parseEnvOutput(`# comment\n\n${ENV_TEXT}`);
    expect(env.WHATSAPP_ACCESS_TOKEN).toBe("hmat_secret_token");
    expect(Object.keys(env)).toHaveLength(6);
  });
});

describe("buildConfigPatch", () => {
  it("writes default-account values under channels.hookmyapp-whatsapp", () => {
    const patch = buildConfigPatch({ allowFrom: ["+14155552671"], dmSecurity: "allowlist" }, parseEnvOutput(ENV_TEXT));
    expect(patch.path).toEqual(["channels", "hookmyapp-whatsapp"]);
    expect(patch.value).toMatchObject({ accessToken: "hmat_secret_token", webhookHmacSecret: "the-hmac-secret", allowFrom: ["+14155552671"] });
  });
  it("writes named accounts under accounts.<id> (per-account env vars are NOT invented)", () => {
    const patch = buildConfigPatch({ account: "work" }, parseEnvOutput(ENV_TEXT));
    expect(patch.path).toEqual(["channels", "hookmyapp-whatsapp", "accounts", "work"]);
  });
  it("omits keys missing from a partial `channels env` output instead of setting them to undefined (PR #1 review)", () => {
    // A re-run against a partial dotenv (e.g. WEBHOOK_HMAC_SECRET not yet provisioned) must
    // NOT include `webhookHmacSecret: undefined` in the patch — applyConfigPatch spreads the
    // patch value last, so an undefined-valued key would silently wipe a previously-configured secret.
    const partialEnv = parseEnvOutput("META_GRAPH_API_URL=https://gateway.hookmyapp.com/graph\nWHATSAPP_ACCESS_TOKEN=hmat_secret_token");
    const patch = buildConfigPatch({}, partialEnv);
    expect(patch.value).toEqual({ enabled: true, metaGraphApiUrl: "https://gateway.hookmyapp.com/graph", accessToken: "hmat_secret_token" });
    expect("webhookHmacSecret" in patch.value).toBe(false);
    expect("verifyToken" in patch.value).toBe(false);
    expect("channelId" in patch.value).toBe(false);
  });
});

describe("buildSetupPlan", () => {
  it("default transport is channels listen against the gateway port", () => {
    const plan = buildSetupPlan({ channel: "ch_abc" }, parseEnvOutput(ENV_TEXT), 18789);
    expect(plan.transportCommand).toBe("hookmyapp channels listen ch_abc --port 18789 --path /hookmyapp/webhook");
    expect(plan.registerWebhookCommand).toBeUndefined();
  });
  it("named account's transport path is suffixed with /<account-id>", () => {
    const plan = buildSetupPlan({ channel: "ch_abc", account: "work" }, parseEnvOutput(ENV_TEXT), 18789);
    expect(plan.transportCommand).toBe("hookmyapp channels listen ch_abc --port 18789 --path /hookmyapp/webhook/work");
  });
  it("default account's transport path is the bare base path (no suffix)", () => {
    const plan = buildSetupPlan({ channel: "ch_abc", account: "default" }, parseEnvOutput(ENV_TEXT), 18789);
    expect(plan.transportCommand).toBe("hookmyapp channels listen ch_abc --port 18789 --path /hookmyapp/webhook");
  });
  it("--webhook-url + --register-webhook switches to channels webhook set", () => {
    const plan = buildSetupPlan({ channel: "ch_abc", webhookUrl: "https://host/hookmyapp/webhook", registerWebhook: true }, parseEnvOutput(ENV_TEXT), 18789);
    expect(plan.registerWebhookCommand).toBe("hookmyapp channels webhook set ch_abc --url https://host/hookmyapp/webhook");
  });
  it("--register-webhook without --webhook-url warns and falls back to local transport instead of silently ignoring the flag (PR #1 review)", () => {
    const plan = buildSetupPlan({ channel: "ch_abc", registerWebhook: true }, parseEnvOutput(ENV_TEXT), 18789);
    expect(plan.registerWebhookCommand).toBeUndefined();
    expect(plan.transportCommand).toBe("hookmyapp channels listen ch_abc --port 18789 --path /hookmyapp/webhook");
    expect(plan.warnings.some((w) => w.includes("--register-webhook requires --webhook-url"))).toBe(true);
  });
  it("plan output NEVER contains secret values", () => {
    const plan = buildSetupPlan({ channel: "ch_abc", json: true }, parseEnvOutput(ENV_TEXT), 18789);
    const rendered = JSON.stringify(plan.summary);
    expect(rendered).not.toContain("hmat_secret_token");
    expect(rendered).not.toContain("the-hmac-secret");
    expect(rendered).toContain("available");
  });
});

describe("buildDoctorReport", () => {
  it("reports secrets as available/missing and emits nextSteps", () => {
    const account = resolveAccount(undefined, "default", { WHATSAPP_PHONE_NUMBER_ID: "111" });
    const report = buildDoctorReport(account, "unknown");
    const rendered = JSON.stringify(report);
    expect(report.checks.find((c) => c.name === "accessToken")!.status).toBe("missing");
    expect(report.nextSteps.length).toBeGreaterThan(0);
    expect(rendered).not.toMatch(/hmat_/);
  });
  it("configured account with registered webhook has ok checks", () => {
    const account = resolveAccount(undefined, "default", {
      META_GRAPH_API_URL: "https://g", WHATSAPP_ACCESS_TOKEN: "hmat_x", WHATSAPP_PHONE_NUMBER_ID: "111",
      WEBHOOK_HMAC_SECRET: "s", VERIFY_TOKEN: "v", HOOKMYAPP_CHANNEL_ID: "ch_1",
    });
    const report = buildDoctorReport(account, "registered");
    expect(report.checks.every((c) => c.status === "ok" || c.status === "available")).toBe(true);
  });
  it("named account's local-transport next-step is suffixed with /<account-id>", () => {
    const account = resolveAccount({ accounts: { work: { channelId: "ch_1" } } }, "work", {});
    const report = buildDoctorReport(account, "not-registered");
    expect(report.nextSteps.some((s) => s.includes("--path /hookmyapp/webhook/work"))).toBe(true);
  });
  it("default account's local-transport next-step uses the bare base path", () => {
    const account = resolveAccount(undefined, "default", { HOOKMYAPP_CHANNEL_ID: "ch_1" });
    const report = buildDoctorReport(account, "not-registered");
    expect(report.nextSteps.some((s) => s.includes("--path /hookmyapp/webhook") && !s.includes("/hookmyapp/webhook/"))).toBe(true);
  });
});

/**
 * Carried review debt (Task 13 review): lightweight tests that hit the setup/doctor
 * `.action()` callbacks directly through a fake `program`/`api` object, duck-typed to
 * match `CliCommand`/`ConfigMutateApi` in cli.ts (commander's real `Command` only
 * arrives transitively via the `openclaw` peer dep — see cli.ts's own comment on
 * `CliCommand`). `node:child_process` is mocked above so `runHookMyAppCli` never
 * actually shells out.
 */
class FakeCliCommand {
  children = new Map<string, FakeCliCommand>();
  actionFn?: (opts: Record<string, unknown>) => void | Promise<void>;
  command(nameAndArgs: string): FakeCliCommand {
    const name = nameAndArgs.split(" ")[0];
    const child = new FakeCliCommand();
    this.children.set(name, child);
    return child;
  }
  description(): this { return this; }
  requiredOption(): this { return this; }
  option(): this { return this; }
  action(fn: (opts: Record<string, unknown>) => void | Promise<void>): this {
    this.actionFn = fn;
    return this;
  }
}

function makeFakeConfigMutateApi() {
  const mutateCalls: Array<Record<string, unknown>> = [];
  let registrar: ((ctx: { program: FakeCliCommand; config: unknown }) => void | Promise<void>) | undefined;
  return {
    api: {
      registerCli(fn: typeof registrar) {
        registrar = fn;
      },
      runtime: {
        config: {
          async mutateConfigFile(params: { mutate: (draft: Record<string, unknown>) => void }) {
            const draft: Record<string, unknown> = {};
            params.mutate(draft);
            mutateCalls.push(draft);
            return draft;
          },
        },
      },
    },
    mutateCalls,
    getRegistrar: () => registrar!,
  };
}

async function wireFakeCli(config: unknown = { gateway: { port: 18789 } }) {
  const { api, mutateCalls, getRegistrar } = makeFakeConfigMutateApi();
  registerCli(api as never);
  const program = new FakeCliCommand();
  await getRegistrar()({ program, config });
  const root = program.children.get("hookmyapp-whatsapp")!;
  return { setup: root.children.get("setup")!, doctor: root.children.get("doctor")!, mutateCalls };
}

describe("registerCli — commander wiring (carried review debt, Task 13)", () => {
  it("setup happy path applies config via the api mutate call", async () => {
    const { setup, mutateCalls } = await wireFakeCli();
    await setup.actionFn!({ channel: "ch_abc", writeConfig: true, allowFrom: ["+14155552671"], dmSecurity: "allowlist" });
    expect(mutateCalls).toHaveLength(1);
    const channels = mutateCalls[0].channels as Record<string, { accessToken?: string }>;
    expect(channels["hookmyapp-whatsapp"]).toMatchObject({ enabled: true, accessToken: "hmat_secret_token" });
  });

  it("--dry-run does NOT apply config", async () => {
    const { setup, mutateCalls } = await wireFakeCli();
    await setup.actionFn!({ channel: "ch_abc", writeConfig: true, dryRun: true });
    expect(mutateCalls).toHaveLength(0);
  });

  it("doctor --json prints the { checks, nextSteps } report shape", async () => {
    const { doctor } = await wireFakeCli();
    const logs: unknown[] = [];
    const spy = vi.spyOn(console, "log").mockImplementation((msg) => { logs.push(msg); });
    await doctor.actionFn!({ json: true });
    spy.mockRestore();
    const report = JSON.parse(logs[0] as string);
    expect(Array.isArray(report.checks)).toBe(true);
    expect(Array.isArray(report.nextSteps)).toBe(true);
    expect(report.checks.some((c: { name: string }) => c.name === "accessToken")).toBe(true);
  });

  it("doctor resolves webhookRegistration via the args-aware `channels list --json` mock (JSON.parse success path, PR #1 review)", async () => {
    // Config-supplied channelId matches the mocked `channels list --json` entry's id
    // ("ch_abc") — exercises the "registered" resolution, not the try/catch's
    // "unknown (hookmyapp CLI unavailable...)" fallback the old dotenv-shaped mock always hit.
    const { doctor } = await wireFakeCli({
      gateway: { port: 18789 },
      channels: { "hookmyapp-whatsapp": { channelId: "ch_abc" } },
    });
    const logs: unknown[] = [];
    const spy = vi.spyOn(console, "log").mockImplementation((msg) => { logs.push(msg); });
    await doctor.actionFn!({ json: true });
    spy.mockRestore();
    const report = JSON.parse(logs[0] as string);
    const webhookCheck = report.checks.find((c: { name: string }) => c.name === "webhookRegistration");
    expect(webhookCheck.detail).toBe("registered");
    expect(webhookCheck.status).toBe("ok");
  });

  it("doctor --account routes diagnostics to the named account, not the default (PR #1 review)", async () => {
    const { doctor } = await wireFakeCli({
      gateway: { port: 18789 },
      channels: { "hookmyapp-whatsapp": { accounts: { work: { channelId: "ch_work" } } } },
    });
    const logs: unknown[] = [];
    const spy = vi.spyOn(console, "log").mockImplementation((msg) => { logs.push(msg); });
    await doctor.actionFn!({ json: true, account: "work" });
    spy.mockRestore();
    const report = JSON.parse(logs[0] as string);
    expect(report.checks.find((c: { name: string }) => c.name === "config").detail).toBe("account=work");
  });
});
