import { render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";

import InstagramCallbackPage from "./InstagramCallbackPage";

const mutateAsync = vi.fn().mockResolvedValue({ state: "connected", username: "vitreum_test" });
const getInstagramConnection = vi.fn();
const session = vi.hoisted(() => ({
  value: { isPending: false, data: { authenticated: true } } as {
    isPending: boolean;
    data?: { authenticated?: boolean } | undefined;
  }
}));

vi.mock("@/api/queries", () => ({
  useSession: () => session.value,
  useCompleteInstagramConnect: () => ({ mutateAsync, error: null })
}));
vi.mock("@/api/instagram", () => ({
  getInstagramConnection: (...args: unknown[]) => getInstagramConnection(...args),
  selectInstagramConnection: vi.fn(),
  submitInstagramConnectionCode: vi.fn(),
  bindInstagramConnection: vi.fn()
}));

describe("InstagramCallbackPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    session.value = { isPending: false, data: { authenticated: true } };
    mutateAsync.mockResolvedValue({ state: "connected", username: "vitreum_test" });
  });
  it("shows a loading indicator and waits before completing while session is pending", async () => {
    session.value = { isPending: true, data: undefined };
    render(
      <MemoryRouter initialEntries={["/instagram/callback?profileId=profile-1&accountId=account-1"]}>
        <InstagramCallbackPage />
      </MemoryRouter>
    );

    expect(screen.getByRole("status")).toHaveTextContent("Loading Vitreum…");
    expect(mutateAsync).not.toHaveBeenCalled();
    expect(document.body.textContent).not.toContain("Connecting Instagram…");
  });
  it("forwards only provider profile/account identity for backend re-verification", async () => {
    render(
      <MemoryRouter initialEntries={["/instagram/callback?profileId=profile-1&accountId=account-1"]}>
        <InstagramCallbackPage />
      </MemoryRouter>
    );

    await waitFor(() => {
      expect(mutateAsync).toHaveBeenCalledWith({
        providerProfileId: "profile-1",
        providerAccountId: "account-1"
      });
    });
  });
  it("completes directly when provider identity and connectionId are both present", async () => {
    render(
      <MemoryRouter initialEntries={["/instagram/callback?connectionId=conn-1&profileId=profile-1&accountId=account-1"]}>
        <InstagramCallbackPage />
      </MemoryRouter>
    );

    await waitFor(() => {
      expect(mutateAsync).toHaveBeenCalledWith({
        providerProfileId: "profile-1",
        providerAccountId: "account-1"
      });
    });
    expect(getInstagramConnection).not.toHaveBeenCalled();
  });
  it("uses a minimal connecting state without verifying or confirmation wording", async () => {
    getInstagramConnection.mockReturnValue(new Promise(() => {}));
    render(
      <MemoryRouter initialEntries={["/instagram/callback?connectionId=conn-1"]}>
        <InstagramCallbackPage />
      </MemoryRouter>
    );

    await waitFor(() => expect(getInstagramConnection).toHaveBeenCalledWith("conn-1"));
    expect(document.body.textContent).toContain("Connecting Instagram…");
    expect(document.body.textContent).not.toMatch(/Verifying account|Confirm the account|We’re confirming/);
  });
});
