import { describe, expect, it } from "vitest";

import { AppError, getErrorMessage, normalizeApiError, providerFailureMessage } from "./errors";

describe("central API error catalog", () => {
  it("uses business-facing catalog copy across known codes", () => {
    expect(
      getErrorMessage(
        new AppError("social.provider_billing_required", "internal provider message", 403),
        "fallback"
      )
    ).toBe(providerFailureMessage);

    expect(
      getErrorMessage(
        new AppError("social.vitreum_browser_unavailable", "raw bridge failure", 503),
        "fallback"
      )
    ).toBe("Instagram couldn’t open right now. Please try again in a moment.");

    expect(
      getErrorMessage(
        new AppError("handoffs.unavailable", "Handoffs are unavailable.", 503),
        "fallback"
      )
    ).toBe("Handoffs are unavailable right now. Please try again.");

    expect(
      getErrorMessage(
        new AppError("handoffs.future_code", "raw internal detail", 500),
        "fallback"
      )
    ).toBe("We couldn’t complete that handoff request. Please try again.");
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
    expect(error.message).toBe("Instagram couldn’t open right now. Please try again in a moment.");
    expect(error.traceId).toBe("trace-1");
  });

  it("hides internal provider details while keeping actionable validation", () => {
    const response = new Response(null, { status: 429 });
    const error = normalizeApiError({ error: {
      code: "business.rate_limited", message: "private provider quota detail"
    } }, response);
    expect(error.code).toBe("business.rate_limited");
    expect(error.status).toBe(429);
    expect(error.message).toBe("فعلاً یک مشکلی داریم، لطفاً چند دقیقه بعد مجدداً تلاش کنید");
    expect(getErrorMessage(new AppError("business.invalid_media", "private", 415), "fallback"))
      .toContain("supported image or audio");
  });

  it("keeps a safe fallback for unknown failures", () => {
    expect(getErrorMessage(new Error("raw internal error"), "Please try again.")).toBe(
      "Please try again."
    );
  });
});
