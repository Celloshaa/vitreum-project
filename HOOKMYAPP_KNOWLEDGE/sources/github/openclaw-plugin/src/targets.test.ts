import { describe, expect, it } from "vitest";
import { isAllowedSender, normalizePhone, phonesEqual } from "./targets.js";

describe("normalizePhone", () => {
  it("strips + and separators to digits-only", () => {
    expect(normalizePhone("+1 415-555-2671")).toBe("14155552671");
  });
  it("strips target prefixes (hookmyapp:, whatsapp:, wa:)", () => {
    expect(normalizePhone("hookmyapp:+14155552671")).toBe("14155552671");
    expect(normalizePhone("wa:14155552671")).toBe("14155552671");
  });
  it("rejects non-phone input", () => {
    expect(normalizePhone("not-a-phone")).toBeNull();
    expect(normalizePhone("123")).toBeNull(); // too short
    expect(normalizePhone("")).toBeNull();
  });
  it("fails closed on non-string input (null)", () => {
    expect(normalizePhone(null as unknown as string)).toBeNull();
  });
  it("fails closed on non-string input (undefined)", () => {
    expect(normalizePhone(undefined as unknown as string)).toBeNull();
  });
});

describe("phonesEqual — digits-only vs E.164 equivalence (Kapso bug, fixed day one)", () => {
  it("treats digits-only and E.164 forms as equal", () => {
    expect(phonesEqual("14155552671", "+14155552671")).toBe(true);
    expect(phonesEqual("+972 54 543 4384", "14155552671")).toBe(true);
  });
  it("different numbers are not equal", () => {
    expect(phonesEqual("14155552671", "972545434385")).toBe(false);
  });
});

describe("isAllowedSender", () => {
  it("matches across formats", () => {
    expect(isAllowedSender("14155552671", ["+14155552671"])).toBe(true);
  });
  it("empty allowlist admits nobody", () => {
    expect(isAllowedSender("14155552671", [])).toBe(false);
  });
  it("fails closed on non-string sender", () => {
    expect(isAllowedSender(null as unknown as string, ["+15551234567"])).toBe(
      false
    );
  });
});
