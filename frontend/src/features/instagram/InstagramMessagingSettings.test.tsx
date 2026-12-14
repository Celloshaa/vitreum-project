import { fireEvent, render, screen } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { expect, it, vi } from "vitest";
import { InstagramMessagingSettingsPanel } from "./InstagramMessagingSettings";

const change = vi.hoisted(() => vi.fn().mockResolvedValue({ state: "succeeded" }));
vi.mock("@/api/instagramMessagingProfile", () => ({
  readInstagramMessagingSettings: vi.fn().mockResolvedValue({ menu: [], iceBreakers: [] }),
  changeInstagramMessagingSettings: change
}));

it("updates conversation starters without changing the persistent menu", async () => {
  render(<QueryClientProvider client={new QueryClient()}><InstagramMessagingSettingsPanel /></QueryClientProvider>);
  fireEvent.click(screen.getByText("Instagram messaging settings"));
  fireEvent.click(screen.getByRole("button", { name: "Load messaging settings" }));
  fireEvent.click(await screen.findByRole("button", { name: "Add a conversation starter" }));
  fireEvent.change(screen.getByLabelText("Question"), { target: { value: "When are you open?" } });
  fireEvent.change(screen.getByLabelText("Response payload"), { target: { value: "hours" } });
  fireEvent.click(screen.getByRole("button", { name: "Save conversation starters" }));
  expect(await screen.findByText("Instagram messaging settings saved.")).toBeInTheDocument();
  expect(change).toHaveBeenCalledWith({
    requestId: expect.any(String), iceBreakers: [{ question: "When are you open?", payload: "hours" }]
  });
});
