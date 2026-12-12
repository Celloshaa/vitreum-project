import { describe, expect, it } from "vitest";
import { describeAccount, listAccountIds, resolveAccount } from "./config.js";

const ENV = {
  META_GRAPH_API_URL: "https://gateway.hookmyapp.com/graph",
  WHATSAPP_ACCESS_TOKEN: "hmat_env_token",
  WHATSAPP_PHONE_NUMBER_ID: "111222333",
  WEBHOOK_HMAC_SECRET: "env-hmac-secret",
  VERIFY_TOKEN: "env-verify-token",
  HOOKMYAPP_CHANNEL_ID: "ch_env",
};

describe("resolveAccount", () => {
  it("default account falls back to channels env variable names verbatim (D3)", () => {
    const a = resolveAccount(undefined, "default", ENV)!;
    expect(a.accessToken).toBe("hmat_env_token");
    expect(a.webhookHmacSecret).toBe("env-hmac-secret");
    expect(a.verifyToken).toBe("env-verify-token");
    expect(a.configured).toBe(true);
  });

  it("config values win over env for the default account", () => {
    const a = resolveAccount({ accessToken: "hmat_cfg" }, "default", ENV)!;
    expect(a.accessToken).toBe("hmat_cfg");
  });

  it("named accounts NEVER read env fallbacks (default-account-only, D3)", () => {
    const a = resolveAccount({ accounts: { work: { accessToken: "hmat_work" } } }, "work", ENV)!;
    expect(a.accessToken).toBe("hmat_work");
    expect(a.webhookHmacSecret).toBe("");
    expect(a.configured).toBe(false);
  });

  it("unknown named account resolves to null", () => {
    expect(resolveAccount({}, "nope", ENV)).toBeNull();
  });

  it("dmSecurity defaults to allowlist (default-closed, D7)", () => {
    expect(resolveAccount(undefined, "default", ENV)!.dmSecurity).toBe("allowlist");
    expect(resolveAccount(undefined, "default", ENV)!.allowFrom).toEqual([]);
  });

  it("HOOKMYAPP_ALLOWED_USERS / HOOKMYAPP_ALLOW_ALL_USERS apply to default account only", () => {
    const a = resolveAccount(undefined, "default", { ...ENV, HOOKMYAPP_ALLOWED_USERS: "+9725454, 15550001" })!;
    expect(a.allowFrom).toEqual(["+9725454", "15550001"]);
    const open = resolveAccount(undefined, "default", { ...ENV, HOOKMYAPP_ALLOW_ALL_USERS: "true" })!;
    expect(open.dmSecurity).toBe("open");
    const named = resolveAccount({ accounts: { w: {} } }, "w", { ...ENV, HOOKMYAPP_ALLOW_ALL_USERS: "true" })!;
    expect(named.dmSecurity).toBe("allowlist");
  });

  it("trailing slash on the gateway URL is stripped", () => {
    const a = resolveAccount({ metaGraphApiUrl: "https://g.example/" }, "default", {})!;
    expect(a.metaGraphApiUrl).toBe("https://g.example");
  });
});

describe("listAccountIds / describeAccount", () => {
  it("lists default plus named accounts", () => {
    expect(listAccountIds({ accounts: { work: {}, home: {} } })).toEqual(["default", "work", "home"]);
  });
  it("describeAccount never leaks secret values", () => {
    const a = resolveAccount(undefined, "default", ENV)!;
    const desc = describeAccount(a);
    expect(desc).not.toContain("hmat_env_token");
    expect(desc).not.toContain("env-hmac-secret");
    expect(desc).toContain("111222333");
  });
});
