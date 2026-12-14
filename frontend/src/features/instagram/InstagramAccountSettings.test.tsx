import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { InstagramAccountSettings } from "./InstagramAccountSettings";

const save = vi.hoisted(() => vi.fn());
const contact = vi.hoisted(() => vi.fn());
vi.mock("@/api/instagramAccountHealth", () => ({ updateInstagramAccountSettings: save, getInstagramAccountContact: contact }));
afterEach(() => { cleanup(); vi.resetAllMocks(); });
function show() {
  render(<QueryClientProvider client={new QueryClient({ defaultOptions: { mutations: { retry: false } } })}>
    <InstagramAccountSettings />
  </QueryClientProvider>);
}
it("saves connection labels and reuses the command identity after an uncertain result", async () => {
  save.mockRejectedValueOnce(new Error("Confirmation unavailable")).mockResolvedValue({ state: "succeeded" });
  show();
  expect(screen.getByText(/do not change your Instagram profile/)).toBeInTheDocument();
  fireEvent.change(screen.getByLabelText("Connection display name"), { target: { value: "Shop" } });
  fireEvent.click(screen.getByRole("button", { name: "Save connection labels" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("Confirmation unavailable");
  const id = save.mock.calls[0]?.[0];
  expect(id).toEqual(expect.any(String));
  fireEvent.click(screen.getByRole("button", { name: "Save connection labels" }));
  expect(await screen.findByText("Connection labels updated.")).toBeInTheDocument();
  expect(save).toHaveBeenLastCalledWith(id, "Shop", undefined);
});
it("preserves unknown consent for a comment author and explicitly refreshes the same contact", async () => {
  contact.mockResolvedValueOnce({ isFollower: null, unavailableReason: "consent_required" })
    .mockResolvedValueOnce({ username: "visitor", isFollower: false, isFollowedByAccount: true, followerCount: 0 });
  show();
  fireEvent.change(screen.getByLabelText("Instagram contact ID"), { target: { value: "1312733120229708" } });
  fireEvent.click(screen.getByRole("button", { name: "Check contact relationship" }));
  expect(await screen.findByText("Relationship unavailable · consent required")).toBeInTheDocument();
  expect(contact).toHaveBeenLastCalledWith("1312733120229708", false);
  fireEvent.click(screen.getByRole("button", { name: "Refresh contact relationship" }));
  await waitFor(() => expect(contact).toHaveBeenLastCalledWith("1312733120229708", true));
  expect(await screen.findByText("Does not follow your Instagram account")).toBeInTheDocument();
  expect(screen.getByText("0 followers")).toBeInTheDocument();
});
