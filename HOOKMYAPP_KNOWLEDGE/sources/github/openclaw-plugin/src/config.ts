import { DEFAULT_ACCOUNT_ID } from "./constants.js";

export interface AccountConfig {
  name?: string;
  enabled?: boolean;
  metaGraphApiUrl?: string;
  accessToken?: string;
  phoneNumberId?: string;
  webhookHmacSecret?: string;
  verifyToken?: string;
  channelId?: string;
  allowFrom?: string[];
  dmSecurity?: "allowlist" | "open";
  defaultTo?: string;
}

export interface ChannelConfig extends AccountConfig {
  accounts?: Record<string, AccountConfig>;
}

export interface ResolvedAccount {
  accountId: string;
  enabled: boolean;
  configured: boolean;
  metaGraphApiUrl: string;
  accessToken: string;
  phoneNumberId: string;
  webhookHmacSecret: string;
  verifyToken: string;
  channelId: string;
  allowFrom: string[];
  dmSecurity: "allowlist" | "open";
  defaultTo?: string;
}

type Env = Record<string, string | undefined>;

export function listAccountIds(cfg: ChannelConfig | undefined): string[] {
  return [DEFAULT_ACCOUNT_ID, ...Object.keys(cfg?.accounts ?? {})];
}

export function resolveAccount(
  cfg: ChannelConfig | undefined,
  accountId: string,
  env: Env = {},
): ResolvedAccount | null {
  const isDefault = accountId === DEFAULT_ACCOUNT_ID;
  const source: AccountConfig | undefined = isDefault ? cfg : cfg?.accounts?.[accountId];
  if (!isDefault && !source) return null;

  // Env fallbacks populate the DEFAULT account only (OpenClaw convention, D3).
  const pick = (cfgVal: string | undefined, envName: string): string =>
    cfgVal || (isDefault ? env[envName] ?? "" : "");

  const envAllowFrom = (env.HOOKMYAPP_ALLOWED_USERS ?? "")
    .split(",")
    .map((s) => s.trim())
    .filter(Boolean);

  const dmSecurity: "allowlist" | "open" =
    source?.dmSecurity ??
    (isDefault && env.HOOKMYAPP_ALLOW_ALL_USERS === "true" ? "open" : "allowlist");

  const account: ResolvedAccount = {
    accountId,
    enabled: source?.enabled !== false,
    configured: false,
    metaGraphApiUrl: pick(source?.metaGraphApiUrl, "META_GRAPH_API_URL").replace(/\/+$/, ""),
    accessToken: pick(source?.accessToken, "WHATSAPP_ACCESS_TOKEN"),
    phoneNumberId: pick(source?.phoneNumberId, "WHATSAPP_PHONE_NUMBER_ID"),
    webhookHmacSecret: pick(source?.webhookHmacSecret, "WEBHOOK_HMAC_SECRET"),
    verifyToken: pick(source?.verifyToken, "VERIFY_TOKEN"),
    channelId: pick(source?.channelId, "HOOKMYAPP_CHANNEL_ID"),
    allowFrom: source?.allowFrom ?? (isDefault ? envAllowFrom : []),
    dmSecurity,
    defaultTo: source?.defaultTo ?? (isDefault ? env.HOOKMYAPP_DEFAULT_TO : undefined),
  };
  // All six env-sourced fields are documented as Required in README.md's "Environment
  // values" table — a config missing verifyToken/channelId must not read as `configured`
  // (webhook registration probes / doctor's channel lookup would silently fail instead).
  account.configured = Boolean(
    account.metaGraphApiUrl &&
      account.accessToken &&
      account.phoneNumberId &&
      account.webhookHmacSecret &&
      account.verifyToken &&
      account.channelId,
  );
  return account;
}

/** Human-readable summary. Secrets reported as available/missing only — never values. */
export function describeAccount(a: ResolvedAccount): string {
  const secret = (v: string) => (v ? "available" : "missing");
  return [
    `account=${a.accountId}`,
    `channel=${a.channelId || "(unset)"}`,
    `phoneNumberId=${a.phoneNumberId || "(unset)"}`,
    `gateway=${a.metaGraphApiUrl || "(unset)"}`,
    `accessToken=${secret(a.accessToken)}`,
    `webhookHmacSecret=${secret(a.webhookHmacSecret)}`,
    `verifyToken=${secret(a.verifyToken)}`,
    `dmSecurity=${a.dmSecurity}`,
    `allowFrom=${a.allowFrom.length} entr${a.allowFrom.length === 1 ? "y" : "ies"}`,
  ].join(" ");
}
