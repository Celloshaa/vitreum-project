import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, expect, it, vi } from "vitest";
import InstagramInboxPage from "./InstagramInboxPage";

const send = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));
const remove = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));

vi.mock("@/api/queries", () => ({
  useSession: () => ({ isPending: false, data: { authenticated: true } }),
  useInstagramStatus: () => ({ isPending: false, data: { state: "connected" } }),
  useLogout: () => ({ isPending: false, mutateAsync: vi.fn() })
}));

vi.mock("@/api/instagramInbox", () => ({
  listInstagramInbox: vi.fn().mockResolvedValue({ items: [{ id: "thread", participantUsername: "visitor" }] }),
  listInstagramMessages: vi.fn().mockResolvedValue({ items: [{ id: "message", direction: "incoming", text: "Hello" }] }),
  sendInstagramMessage: send,
  removeInstagramInboxCopy: remove
}));

afterEach(cleanup);

it("sends a composed message and requires explicit confirmation before removing the provider copy", async () => {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter><InstagramInboxPage /></MemoryRouter>
    </QueryClientProvider>
  );
  fireEvent.click(await screen.findByRole("button", { name: "@visitor" }));
  expect(await screen.findByText("Hello")).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText("Message"), { target: { value: "Reply" } });
  fireEvent.click(screen.getByText("Interactive options"));
  fireEvent.change(screen.getByLabelText("Message format"), { target: { value: "quick" } });
  fireEvent.change(screen.getByLabelText("Quick reply text"), { target: { value: "More" } });
  fireEvent.change(screen.getByLabelText("Quick reply payload"), { target: { value: "more" } });
  fireEvent.click(screen.getByRole("button", { name: "Send message" }));
  expect(await screen.findByText("Message sent.")).toBeInTheDocument();
  expect(send).toHaveBeenCalledWith("thread", {
    text: "Reply", requestId: expect.any(String),
    options: { interactive: { quickReplies: [{ title: "More", payload: "more" }] } }
  });

  fireEvent.click(screen.getByText("Remove provider inbox copy"));
  fireEvent.click(screen.getByRole("button", { name: "Remove stored copy" }));
  expect(remove).not.toHaveBeenCalled();
  fireEvent.click(screen.getByRole("button", { name: "Confirm removal" }));
  expect(await screen.findByText("The stored inbox copy was removed.")).toBeInTheDocument();
  expect(remove).toHaveBeenCalledWith("thread", expect.any(String));
});
