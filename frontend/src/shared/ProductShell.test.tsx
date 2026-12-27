import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ProductShell } from "./ProductShell";

const mocks = vi.hoisted(() => ({
  logout: vi.fn(async () => undefined)
}));

vi.mock("@/api/queries", () => ({
  useLogout: () => ({ isPending: false, mutateAsync: mocks.logout })
}));

afterEach(() => {
  cleanup();
});

describe("ProductShell", () => {
  beforeEach(() => {
    mocks.logout.mockClear();
  });

  it("keeps Calendar in the shared menu and signs out to the entry route", async () => {
    render(
      <MemoryRouter initialEntries={["/business-memory"]}>
        <Routes>
          <Route element={<ProductShell><p>Workspace</p></ProductShell>} path="/business-memory" />
          <Route element={<p>Entry</p>} path="/" />
        </Routes>
      </MemoryRouter>
    );

    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.getByRole("link", { name: "Calendar" })).toHaveAttribute("href", "/calendar");
    expect(screen.getByRole("link", { name: "Handoffs" })).toHaveAttribute("href", "/handoffs");

    fireEvent.click(screen.getByRole("button", { name: "Sign out of Vitreum" }));
    await waitFor(() => {
      expect(screen.getByText("Entry")).toBeInTheDocument();
    });
    expect(mocks.logout).toHaveBeenCalledTimes(1);
  });
});
