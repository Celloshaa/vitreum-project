import { render, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { describe, expect, it, vi } from "vitest";

import InstagramCallbackPage from "./InstagramCallbackPage";

const mutateAsync = vi.fn().mockResolvedValue({ state: "connected", username: "vitreum_test" });

vi.mock("@/api/queries", () => ({
  useSession: () => ({ isPending: false, data: { authenticated: true } }),
  useCompleteInstagramConnect: () => ({ mutateAsync, error: null })
}));

describe("InstagramCallbackPage", () => {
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
});
