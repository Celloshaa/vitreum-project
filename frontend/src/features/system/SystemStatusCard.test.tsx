import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { SystemStatusCard } from "./SystemStatusCard";

const useSystemStatus = vi.fn();

vi.mock("./useSystemStatus", () => ({
  useSystemStatus: () => useSystemStatus()
}));

describe("SystemStatusCard", () => {
  beforeEach(() => {
    useSystemStatus.mockReset();
  });

  it("shows backend readiness", () => {
    useSystemStatus.mockReturnValue({
      isPending: false,
      isError: false,
      data: { status: "ready" }
    });

    render(<SystemStatusCard />);

    expect(screen.getByText("Ready")).toBeInTheDocument();
    expect(screen.getByText("Backend API is responding.")).toBeInTheDocument();
  });
});
