import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { InstagramComments } from "./InstagramComments";

const change = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));

vi.mock("@/api/instagramComments", () => ({
  listInstagramCommentedMedia: vi.fn().mockResolvedValue({ items: [{ id: "post", caption: "New Reel", commentCount: 1 }] }),
  listInstagramComments: vi.fn().mockResolvedValue({ items: [
    { id: "account:post:comment", author: "visitor", message: "Can I learn more?", canReply: true }
  ] }),
  changeInstagramComment: change
}));

afterEach(cleanup);

it("sends an interactive private reply on the selected Instagram comment", async () => {
  render(<QueryClientProvider client={new QueryClient()}><InstagramComments /></QueryClientProvider>);
  fireEvent.click(screen.getByText("Instagram comments"));
  fireEvent.click(screen.getByRole("button", { name: "Find posts with comments" }));
  fireEvent.click(await screen.findByRole("button", { name: "New Reel (1)" }));
  fireEvent.click(await screen.findByRole("button", { name: "Reply in a DM" }));
  fireEvent.change(screen.getByLabelText("Reply in a DM"), { target: { value: "Here is more information." } });
  fireEvent.click(screen.getByText("Interactive options"));
  fireEvent.change(screen.getByLabelText("Message format"), { target: { value: "quick" } });
  fireEvent.change(screen.getByLabelText("Quick reply text"), { target: { value: "Details" } });
  fireEvent.change(screen.getByLabelText("Quick reply payload"), { target: { value: "details" } });
  fireEvent.click(screen.getByRole("button", { name: "Send private reply" }));
  expect(await screen.findByText("Instagram confirmed the comment action.")).toBeInTheDocument();
  expect(change).toHaveBeenCalledWith({
    action: 2, requestId: expect.any(String), postId: "post", commentId: "account:post:comment",
    text: "Here is more information.", interactive: { quickReplies: [{ title: "Details", payload: "details" }] }
  });
});
