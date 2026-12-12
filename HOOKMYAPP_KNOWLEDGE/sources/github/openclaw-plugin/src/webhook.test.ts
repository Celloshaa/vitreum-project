import { createHmac } from "node:crypto";
import { describe, expect, it } from "vitest";
import { isVerificationProbe, verifySignature, normalizeWebhookPayload } from "./webhook.js";

const SECRET = "test-secret";
const body = Buffer.from(JSON.stringify({ hello: "world" }));
const hex = createHmac("sha256", SECRET).update(body).digest("hex");

describe("verifySignature", () => {
  it("accepts a valid signature with sha256= prefix", () => {
    expect(verifySignature(body, `sha256=${hex}`, SECRET)).toBe(true);
  });
  it("accepts a valid bare-hex signature", () => {
    expect(verifySignature(body, hex, SECRET)).toBe(true);
  });
  it("rejects an invalid signature", () => {
    expect(verifySignature(body, `sha256=${"0".repeat(64)}`, SECRET)).toBe(false);
  });
  it("rejects a signature made with the wrong account's secret", () => {
    const wrong = createHmac("sha256", "other-account-secret").update(body).digest("hex");
    expect(verifySignature(body, `sha256=${wrong}`, SECRET)).toBe(false);
  });
  it("rejects missing header and missing secret (never fail-open)", () => {
    expect(verifySignature(body, undefined, SECRET)).toBe(false);
    expect(verifySignature(body, `sha256=${hex}`, "")).toBe(false);
  });
  it("rejects malformed hex without throwing", () => {
    expect(verifySignature(body, "sha256=zzzz", SECRET)).toBe(false);
  });
});

describe("isVerificationProbe", () => {
  it("recognizes the GET probe", () => {
    expect(isVerificationProbe({ method: "GET", probeHeader: "webhook-verification", bodyLength: 0 })).toBe(true);
  });
  it("recognizes the empty POST probe", () => {
    expect(isVerificationProbe({ method: "POST", probeHeader: "webhook-verification", bodyLength: 0 })).toBe(true);
  });
  it("a POST with a body is NOT a probe even with the header (must go through HMAC)", () => {
    expect(isVerificationProbe({ method: "POST", probeHeader: "webhook-verification", bodyLength: 42 })).toBe(false);
  });
  it("requests without the probe header are not probes", () => {
    expect(isVerificationProbe({ method: "GET", probeHeader: undefined, bodyLength: 0 })).toBe(false);
  });
});

function envelope(values: unknown[]) {
  return { object: "whatsapp_business_account", entry: values.map((value) => ({ id: "waba1", changes: [{ field: "messages", value }] })) };
}

describe("normalizeWebhookPayload", () => {
  const meta = { display_phone_number: "15550001111", phone_number_id: "111222333" };

  it("maps a text message to one event", () => {
    const events = normalizeWebhookPayload(envelope([{
      metadata: meta,
      messages: [{ id: "wamid.A", from: "14155552671", timestamp: "1752900000", type: "text", text: { body: "hi" } }],
    }]));
    expect(events).toHaveLength(1);
    expect(events[0]).toMatchObject({ wamid: "wamid.A", from: "14155552671", text: "hi", phoneNumberId: "111222333" });
  });

  it("a batched payload with two messages[] items produces two events (D8)", () => {
    const events = normalizeWebhookPayload(envelope([{
      metadata: meta,
      messages: [
        { id: "wamid.A", from: "14155552671", timestamp: "1", type: "text", text: { body: "one" } },
        { id: "wamid.B", from: "14155552671", timestamp: "2", type: "text", text: { body: "two" } },
      ],
    }]));
    expect(events.map((e) => e.wamid)).toEqual(["wamid.A", "wamid.B"]);
  });

  it("iterates ALL entries and changes", () => {
    const events = normalizeWebhookPayload(envelope([
      { metadata: meta, messages: [{ id: "wamid.A", from: "1", timestamp: "1", type: "text", text: { body: "a" } }] },
      { metadata: meta, messages: [{ id: "wamid.B", from: "2", timestamp: "2", type: "text", text: { body: "b" } }] },
    ]));
    expect(events).toHaveLength(2);
  });

  it("extracts the media id (NOT a url) from media messages", () => {
    const events = normalizeWebhookPayload(envelope([{
      metadata: meta,
      messages: [{ id: "wamid.M", from: "14155552671", timestamp: "3", type: "image", image: { id: "media-123", mime_type: "image/jpeg", caption: "look" } }],
    }]));
    expect(events[0].media).toEqual({ mediaId: "media-123", kind: "image", mimeType: "image/jpeg", filename: undefined, caption: "look" });
  });

  it("skips status-only changes and echo messages from the business number", () => {
    const events = normalizeWebhookPayload(envelope([
      { metadata: meta, statuses: [{ id: "wamid.S", status: "delivered" }] },
      { metadata: meta, messages: [{ id: "wamid.E", from: "15550001111", timestamp: "4", type: "text", text: { body: "echo" } }] },
    ]));
    expect(events).toHaveLength(0);
  });

  it("dedupes by wamid within one payload", () => {
    const events = normalizeWebhookPayload(envelope([
      { metadata: meta, messages: [{ id: "wamid.D", from: "1", timestamp: "5", type: "text", text: { body: "x" } }] },
      { metadata: meta, messages: [{ id: "wamid.D", from: "1", timestamp: "5", type: "text", text: { body: "x" } }] },
    ]));
    expect(events).toHaveLength(1);
  });

  it("tolerates garbage without throwing", () => {
    expect(normalizeWebhookPayload(null)).toEqual([]);
    expect(normalizeWebhookPayload({ entry: "nope" })).toEqual([]);
  });
});
