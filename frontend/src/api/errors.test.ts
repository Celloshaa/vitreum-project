import { describe, expect, it } from "vitest";

import { AppError, getErrorMessage, normalizeApiError } from "./errors";

describe("central API error catalog", () => {
  it("uses business-facing catalog copy across known codes", () => {
    expect(
      getErrorMessage(
        new AppError("social.provider_billing_required", "internal provider message", 403),
        "fallback"
      )
    ).toContain("can’t connect another Instagram account right now");

    expect(
      getErrorMessage(
        new AppError("social.vitreum_browser_unavailable", "raw bridge failure", 503),
        "fallback"
      )
    ).toBe("Vitreum Browser couldn’t start right now. Please try again in a moment.");
  });

  it("normalizes API envelopes through the same catalog", () => {
    const response = new Response(null, {
      status: 503,
      headers: { "x-correlation-id": "trace-1" }
    });
    const error = normalizeApiError(
      {
        error: {
          code: "social.vitreum_browser_unavailable",
          message: "raw bridge detail"
        }
      },
      response
    );

    expect(error.code).toBe("social.vitreum_browser_unavailable");
    expect(error.message).toBe("Vitreum Browser couldn’t start right now. Please try again in a moment.");
    expect(error.traceId).toBe("trace-1");
  });

  it("keeps a safe fallback for unknown failures", () => {
    expect(getErrorMessage(new Error("raw internal error"), "Please try again.")).toBe(
      "Please try again."
    );
  });
});
