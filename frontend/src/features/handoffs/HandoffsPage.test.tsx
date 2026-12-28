import { cleanup, fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { HandoffItem, HandoffReplyResult } from "@/api/handoffs";
import { AppError } from "@/api/errors";
import { renderRoute } from "@/test/renderRoute";

import HandoffsPage from "./HandoffsPage";

const api = vi.hoisted(() => ({
  handoffsQueryKey: ["handoffs"] as const,
  listHandoffs: vi.fn(),
  replyHandoff: vi.fn(),
  resumeHandoff: vi.fn()
}));

const queries = vi.hoisted(() => ({
  useSession: vi.fn(),
  useHandoffs: vi.fn(),
  useLogout: vi.fn()
}));

const languageDescriptor = Object.getOwnPropertyDescriptor(navigator, "language");

vi.mock("@/api/handoffs", () => api);
vi.mock("@/api/queries", () => queries);

const sampleItem: HandoffItem = {
  conversationId: "conversation-1",
  platform: "instagram",
  interactionType: "dm",
  contactId: "customer-handoff",
  reason: "The contact asked for an unconfirmed color formula.",
  handedOffAt: "2026-12-27T10:00:00Z",
  latestCustomerMessage: "ترکیب رنگ ۹.۱۲ چیه؟"
};

function handoffsQuery(
  data: HandoffItem[] | undefined = [sampleItem],
  overrides: Record<string, unknown> = {}
) {
  return {
    isPending: false,
    isFetching: false,
    isError: false,
    error: null,
    data,
    refetch: vi.fn(),
    ...overrides
  };
}

function renderPage() {
  return renderRoute(<HandoffsPage />, "/handoffs");
}

afterEach(() => {
  cleanup();
  if (languageDescriptor) Object.defineProperty(navigator, "language", languageDescriptor);
  else Reflect.deleteProperty(navigator, "language");
});

describe("HandoffsPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    queries.useSession.mockReturnValue({ isPending: false, data: { authenticated: true } });
    queries.useHandoffs.mockReturnValue(handoffsQuery());
    queries.useLogout.mockReturnValue({ isPending: false, mutateAsync: vi.fn(async () => undefined) });
    api.replyHandoff.mockResolvedValue({
      commandIdentity: "admin.human.reply:conversation-1:request-1",
      state: "confirmed",
      providerResourceId: "provider-1",
      conversationRevision: 2,
      sent: true
    } satisfies HandoffReplyResult);
    api.resumeHandoff.mockResolvedValue("ai");
  });

  it("shows loading and retryable list failures", () => {
    queries.useHandoffs.mockReturnValue(handoffsQuery(undefined, { isPending: true }));
    renderPage();
    expect(screen.getByRole("status")).toHaveTextContent("Loading handoffs…");
    cleanup();

    const refetch = vi.fn();
    queries.useHandoffs.mockReturnValue(handoffsQuery(undefined, {
      isError: true,
      error: new AppError("handoffs.unavailable", "Handoffs are unavailable.", 503),
      refetch
    }));
    renderPage();
    expect(screen.getByRole("alert")).toHaveTextContent("We couldn’t load handoffs.");
    expect(screen.queryByText("Handoffs are unavailable.")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(refetch).toHaveBeenCalledTimes(1);
  });

  it("shows the contact, reason, latest message, and empty state", () => {
    renderPage();
    expect(screen.getByText("customer-handoff")).toBeInTheDocument();
    expect(screen.getByText("The contact asked for an unconfirmed color formula.")).toBeInTheDocument();
    expect(screen.getByText("ترکیب رنگ ۹.۱۲ چیه؟")).toBeInTheDocument();
    expect(screen.getByText("Instagram DM")).toBeInTheDocument();
    cleanup();

    queries.useHandoffs.mockReturnValue(handoffsQuery([]));
    renderPage();
    expect(screen.getByText("There are no open handoffs right now.")).toBeInTheDocument();
  });

  it("reuses the request id when retrying a failed direct reply", async () => {
    api.replyHandoff
      .mockRejectedValueOnce(new AppError("handoffs.unavailable", "retry", 409))
      .mockResolvedValueOnce({
        commandIdentity: "admin.human.reply:conversation-1:request-1",
        state: "confirmed",
        providerResourceId: "provider-1",
        conversationRevision: 2,
        sent: true
      } satisfies HandoffReplyResult);
    renderPage();
    const textarea = screen.getByRole("textbox", { name: "Reply directly" });
    fireEvent.change(textarea, { target: { value: "سلام، خودم پیگیری می‌کنم." } });
    fireEvent.click(screen.getByRole("button", { name: "Send reply" }));
    await waitFor(() => expect(api.replyHandoff).toHaveBeenCalledTimes(1));
    const first = api.replyHandoff.mock.calls[0]?.[0] as {
      conversationId: string;
      requestId: string;
      text: string;
    };
    expect(first).toEqual(expect.objectContaining({
      conversationId: "conversation-1",
      text: "سلام، خودم پیگیری می‌کنم."
    }));
    await screen.findByRole("alert");
    expect(screen.getByRole("alert")).toHaveTextContent("Handoffs are unavailable right now. Please try again.");
    expect(screen.queryByText("retry")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Send reply" }));
    await waitFor(() => expect(api.replyHandoff).toHaveBeenCalledTimes(2));
    const second = api.replyHandoff.mock.calls[1]?.[0] as { requestId: string };
    expect(second.requestId).toBe(first.requestId);
    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("Your reply was sent to the contact."));
  });

  it("resumes the assistant for the selected conversation", async () => {
    renderPage();
    fireEvent.click(screen.getByRole("button", { name: "Resume assistant" }));
    await waitFor(() => expect(api.resumeHandoff).toHaveBeenCalledWith("conversation-1"));
    expect(await screen.findByRole("status")).toHaveTextContent("The assistant will handle this conversation again.");
  });

  it("uses the English LTR UI when the browser language is Persian", () => {
    Object.defineProperty(navigator, "language", { configurable: true, value: "fa-IR" });
    renderPage();
    expect(screen.getByRole("heading", { name: "Handoffs" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Handoffs" }).closest('[dir="ltr"]')).not.toBeNull();
    expect(screen.getByRole("button", { name: "Resume assistant" })).toBeInTheDocument();
  });
});
