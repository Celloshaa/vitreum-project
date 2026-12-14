import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { CustomerDashboard } from "@/api/dashboard";
import { AppError } from "@/api/errors";

import DashboardPage from "./DashboardPage";

const hooks = {
  session: vi.fn(),
  currentUser: vi.fn(),
  dashboard: vi.fn(),
  prepare: vi.fn(),
  disconnect: vi.fn(),
  logout: vi.fn()
};

vi.mock("@/api/queries", () => ({
  useSession: () => hooks.session(),
  useCurrentUser: () => hooks.currentUser(),
  useCustomerDashboard: () => hooks.dashboard(),
  usePrepareInstagramConnect: () => hooks.prepare(),
  useDisconnectInstagram: () => hooks.disconnect(),
  useLogout: () => hooks.logout()
}));

function connectedDashboard(): CustomerDashboard {
  return {
    account: {
      userId: "11111111-1111-1111-1111-111111111111",
      tenantId: "22222222-2222-2222-2222-222222222222",
      displayName: "Avery",
      email: "avery@example.test",
      platformOwner: false
    },
    instagram: {
      state: "connected",
      connectionState: "connected",
      requiresReconnect: false,
      username: "vitreum_test",
      metrics: [
        { kind: "followers", value: 1240, unit: "people", freshness: "current" },
        { kind: "reach", value: 812, unit: "accounts", freshness: "7 days" }
      ],
      recentContent: [
        { id: "post-1", status: "published", text: "Launch update", url: "https://instagram.example/post-1" }
      ],
      errorCode: null
    },
    admin: {
      state: "available",
      data: {
        customerCount: 12,
        conversationCount: 18,
        aiOwnedConversationCount: 8,
        humanOwnedConversationCount: 10,
        pendingAiConversationCount: 2,
        pendingFollowUpCount: 3,
        dueFollowUpCount: 1,
        nextFollowUps: [
          {
            id: "33333333-3333-3333-3333-333333333333",
            customerId: "44444444-4444-4444-4444-444444444444",
            conversationId: null,
            dueAt: "2026-12-14T15:00:00Z",
            reason: "Check campaign response",
            overdue: true
          }
        ],
        recentActivity: [
          {
            kind: "message",
            customerId: "44444444-4444-4444-4444-444444444444",
            occurredAt: "2026-12-14T10:00:00Z",
            text: "Customer replied"
          }
        ]
      },
      errorCode: null
    },
    aiUsage: {
      state: "available",
      fromInclusive: "2026-11-14T00:00:00Z",
      toExclusive: "2026-12-14T00:00:00Z",
      user: {
        invocationCount: 16,
        providerInvocationCount: 10,
        vitreumCacheInvocationCount: 6,
        pendingReconciliationCount: 1,
        vstInputUnits: 800,
        vstOutputUnits: 400,
        vstTotalUnits: 1200,
        audioInputMilliseconds: 0,
        providerInputTokens: null,
        providerOutputTokens: null,
        providerTotalTokens: null,
        providerCachedInputTokens: null,
        cacheHitCount: 6,
        cacheMissCount: 10,
        providerCost: null
      },
      tenant: {
        invocationCount: 42,
        providerInvocationCount: 30,
        vitreumCacheInvocationCount: 12,
        pendingReconciliationCount: 0,
        vstInputUnits: 2100,
        vstOutputUnits: 900,
        vstTotalUnits: 3000,
        audioInputMilliseconds: 0,
        providerInputTokens: 1800,
        providerOutputTokens: 700,
        providerTotalTokens: 2500,
        providerCachedInputTokens: 200,
        cacheHitCount: 12,
        cacheMissCount: 30,
        providerCost: null
      },
      errorCode: null
    },
    generatedAt: "2026-12-14T12:00:00Z"
  };
}

function disconnectedDashboard(): CustomerDashboard {
  const data = connectedDashboard();
  data.instagram = {
    state: "disconnected",
    connectionState: "disconnected",
    requiresReconnect: false,
    username: null,
    metrics: null,
    recentContent: null,
    errorCode: null
  };
  return data;
}

function dashboardQuery(data = connectedDashboard()) {
  return {
    isPending: false,
    isFetching: false,
    data,
    error: null,
    refetch: vi.fn()
  };
}

function renderPage() {
  render(<MemoryRouter><DashboardPage /></MemoryRouter>);
}

describe("DashboardPage", () => {
  afterEach(cleanup);

  beforeEach(() => {
    hooks.session.mockReset();
    hooks.currentUser.mockReset();
    hooks.dashboard.mockReset();
    hooks.prepare.mockReset();
    hooks.disconnect.mockReset();
    hooks.logout.mockReset();
    hooks.session.mockReturnValue({ isPending: false, data: { authenticated: true } });
    hooks.currentUser.mockReturnValue({ isPending: false, data: { authenticated: true, platformOwner: false } });
    hooks.dashboard.mockReturnValue(dashboardQuery());
    hooks.prepare.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
    hooks.disconnect.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
    hooks.logout.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
  });

  it("renders an accessible loading state while the customer dashboard is loading", () => {
    hooks.dashboard.mockReturnValue({ isPending: true, isFetching: true, data: undefined, error: null, refetch: vi.fn() });
    renderPage();
    expect(screen.getByRole("status", { name: "Loading dashboard" })).toBeInTheDocument();
  });

  it("shows connected account health, real business data and customer tools without owner navigation", () => {
    renderPage();

    expect(screen.getByRole("heading", { name: "Welcome back, Avery" })).toBeInTheDocument();
    expect(screen.getByText("@vitreum_test")).toBeInTheDocument();
    expect(screen.getByText("1,240")).toBeInTheDocument();
    expect(screen.getByText("Launch update")).toBeInTheDocument();
    expect(screen.getByText("Check campaign response")).toBeInTheDocument();
    expect(screen.getByText("Customer replied")).toBeInTheDocument();
    expect(screen.getByText("1,200")).toBeInTheDocument();
    expect(screen.getByText(/Provider-reported tokens: Unavailable/i)).toBeInTheDocument();
    expect(screen.getByText(/Provider-reported tokens: 2,500/i)).toBeInTheDocument();
    expect(screen.queryByText(/Zernio|durable browser|second login/i)).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.getByRole("link", { name: "Home" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Instagram publishing" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Instagram inbox" })).toBeInTheDocument();
    expect(screen.getAllByRole("link", { name: "Advanced Interaction" }).length).toBeGreaterThan(0);
    expect(screen.queryByRole("link", { name: /owner|admin/i })).not.toBeInTheDocument();
  });

  it("shows a disconnected setup state without fabricating Instagram metrics or customer-only tools", () => {
    const data = disconnectedDashboard();
    hooks.dashboard.mockReturnValue(dashboardQuery(data));
    renderPage();

    expect(screen.getByText("Not connected")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Connect Instagram" })).toBeInTheDocument();
    expect(screen.queryByText("Followers")).not.toBeInTheDocument();
    expect(screen.queryByText("1,240")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.queryByRole("link", { name: "Instagram publishing" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Instagram inbox" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Advanced Interaction" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /owner|admin/i })).not.toBeInTheDocument();
  });

  it("keeps partial Instagram data explicit instead of substituting unavailable values with zero", () => {
    const data = connectedDashboard();
    data.instagram = {
      state: "partial",
      connectionState: "connected",
      requiresReconnect: false,
      username: "vitreum_test",
      metrics: null,
      recentContent: null,
      errorCode: "social_partial"
    };
    hooks.dashboard.mockReturnValue(dashboardQuery(data));
    renderPage();

    expect(screen.getByText("Partially available")).toBeInTheDocument();
    expect(screen.getByText(/missing values are not shown as zero/i)).toBeInTheDocument();
    expect(screen.getByText("Instagram metrics are unavailable right now.")).toBeInTheDocument();
    expect(screen.getByText("Recent Instagram content is unavailable right now.")).toBeInTheDocument();
    expect(screen.queryByText("Followers")).not.toBeInTheDocument();
  });

  it("shows Admin and AI sections as unavailable without rendering fake counts", () => {
    const data = connectedDashboard();
    data.admin = { state: "error", errorCode: "admin_unavailable" };
    data.aiUsage = {
      state: "error",
      fromInclusive: "2026-11-14T00:00:00Z",
      toExclusive: "2026-12-14T00:00:00Z",
      errorCode: "ai_usage_unavailable"
    };
    hooks.dashboard.mockReturnValue(dashboardQuery(data));
    renderPage();

    expect(screen.getByText(/Customer activity is unavailable right now/i)).toBeInTheDocument();
    expect(screen.getByText(/AI usage is unavailable right now/i)).toBeInTheDocument();
    expect(screen.queryByText("Customers", { selector: "p" })).not.toBeInTheDocument();
    expect(screen.queryByText(/Provider-reported tokens: 0/i)).not.toBeInTheDocument();
  });

  it("offers reconnect when the Instagram binding needs attention", () => {
    const data = connectedDashboard();
    data.instagram = {
      state: "partial",
      connectionState: "needs_reconnect",
      requiresReconnect: true,
      username: "vitreum_test",
      metrics: null,
      recentContent: null,
      errorCode: "needs_reconnect"
    };
    hooks.dashboard.mockReturnValue(dashboardQuery(data));
    renderPage();

    expect(screen.getByText("Reconnect needed")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reconnect Instagram" })).toBeInTheDocument();
    expect(screen.getAllByText("Reconnect Instagram").length).toBeGreaterThan(0);
  });

  it("shows Owner Console navigation only for PlatformOwner", () => {
    hooks.currentUser.mockReturnValue({ isPending: false, data: { authenticated: true, platformOwner: true } });
    renderPage();
    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.getByRole("link", { name: "Owner Console" })).toBeInTheDocument();
  });

  it("turns provider capacity failures into a business-facing connection message", () => {
    const data = disconnectedDashboard();
    hooks.dashboard.mockReturnValue(dashboardQuery(data));
    hooks.prepare.mockReturnValue({
      isPending: false,
      error: new AppError("social.provider_billing_required", "internal provider message", 403),
      mutateAsync: vi.fn()
    });

    renderPage();
    expect(screen.getByRole("alert")).toHaveTextContent(/can’t connect another Instagram account right now/i);
    expect(screen.getByRole("alert")).not.toHaveTextContent(/provider|billing|Zernio/i);
  });
});
