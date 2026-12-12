import { TARGET_PREFIXES } from "./constants.js";

const PREFIX_RE = new RegExp(
  `^(${TARGET_PREFIXES.map((p) => p.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")).join("|")})`,
  "i"
);

/** Canonical digits-only phone form. Returns null for non-phone input. */
export function normalizePhone(raw: string): string | null {
  if (typeof raw !== "string") return null;
  const stripped = raw.trim().replace(PREFIX_RE, "");
  const digits = stripped.replace(/[\s\-().]/g, "").replace(/^\+/, "");
  if (!/^\d{6,15}$/.test(digits)) return null;
  return digits;
}

export function phonesEqual(a: string, b: string): boolean {
  const na = normalizePhone(a);
  const nb = normalizePhone(b);
  return na !== null && na === nb;
}

export function isAllowedSender(sender: string, allowFrom: string[]): boolean {
  return allowFrom.some((entry) => phonesEqual(entry, sender));
}
