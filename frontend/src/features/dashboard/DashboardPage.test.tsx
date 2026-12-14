import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AppError } from "@/api/errors";

import DashboardPage from "./DashboardPage";

const health = vi.hoisted(() => ({
  stored: vi.fn().mockResolvedValue({ status: "healthy", canPost: true, analyticsSupported: true, canFetchAnalytics: true }),
  live: vi.fn().mockResolvedValue({
    status: "warning", needsReconnect: true, canPost: false, recommendations: ["Review Instagram account permissions."]
  }),
  capabilities: vi.fn().mockResolvedValue({
    usable: true, accountType: "business", publishing: { postTypes: ["reel", "story"], maxMedia: 10 },
    features: [{ name: "Comments", available: true, options: ["reply", "moderate"] }]
  })
}));

vi.mock("@/api/instagramAccountHealth", () => ({
  getInstagramAccountHealth: health.stored,
  checkInstagramAccountHealth: health.live,
  getInstagramAccountCapabilities: health.capabilities
}));

const hooks = {
  session: vi.fn(),
  instagram: vi.fn(),
  prepare: vi.fn(),
  disconnect: vi.fn(),
  logout: vi.fn()
};

vi.mock("@/api/queries", () => ({
  useSession: () => hooks.session(),
  useInstagramStatus: () => hooks.instagram(),
  usePrepareInstagramConnect: () => hooks.prepare(),
  useDisconnectInstagram: () => hooks.disconnect(),
  useLogout: () => hooks.logout()
}));

describe("DashboardPage", () => {
  afterEach(cleanup);

  beforeEach(() => {
    hooks.session.mockReturnValue({ isPending: false, data: { authenticated: true } });
    hooks.instagram.mockReturnValue({ isPending: false, data: { state: "connected", username: "vitreum_test" }, error: null });
    hooks.prepare.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
    hooks.disconnect.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
    hooks.logout.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
  });

  it("shows the connected Instagram account and unlocks Advanced Interaction in the menu", () => {
    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getByText("Instagram is connected")).toBeInTheDocument();
    expect(screen.getByText("@vitreum_test")).toBeInTheDocument();
    expect(screen.queryByText(/Zernio|provider|durable browser|second login/i)).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Disconnect account" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.getByRole("link", { name: "Advanced Interaction" })).toBeInTheDocument();
  });

  it("keeps Advanced Interaction hidden until Instagram is connected", () => {
    hooks.instagram.mockReturnValue({ isPending: false, data: { state: "disconnected" }, error: null });

    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getByText("Connect your Instagram account")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Connect Instagram" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.queryByRole("link", { name: "Advanced Interaction" })).not.toBeInTheDocument();
  });

  it("shows stored account health and probes Instagram only when requested", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const details = screen.getByText("Instagram account health").closest("details");
    if (!details) throw new Error("Missing account health disclosure");
    details.open = true;
    fireEvent(details, new Event("toggle"));
    expect(await screen.findByText("Last recorded account health")).toBeInTheDocument();
    expect(health.live).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Check account now" }));
    expect(await screen.findByText("Review Instagram account permissions.")).toBeInTheDocument();
    expect(screen.getByText("Publishing unavailable")).toBeInTheDocument();
    expect(health.live).toHaveBeenCalledTimes(1);
    const capabilities = screen.getByText("Instagram account capabilities").closest("details");
    if (!capabilities) throw new Error("Missing account capabilities disclosure");
    capabilities.open = true;
    fireEvent(capabilities, new Event("toggle"));
    expect(await screen.findByText("Post types reel, story")).toBeInTheDocument();
    expect(screen.getByText("reply, moderate")).toBeInTheDocument();
  });

  it("turns provider capacity failures into a business-facing connection message", () => {
    hooks.instagram.mockReturnValue({ isPending: false, data: { state: "disconnected" }, error: null });
    hooks.prepare.mockReturnValue({
      isPending: false,
      error: new AppError("social.provider_billing_required", "internal provider message", 403),
      mutateAsync: vi.fn()
    });

    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getByRole("alert")).toHaveTextContent(/can’t connect another Instagram account right now/i);
    expect(screen.queryByText(/provider|billing|Zernio/i)).not.toBeInTheDocument();
  });
});
