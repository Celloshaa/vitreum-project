import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type { CustomerDashboard } from "@/api/dashboard";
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
const metrics = vi.hoisted(() => ({
  catalog: vi.fn().mockResolvedValue([{ area: "accounts", metrics: [{ name: "likes", description: "Likes on posts", unit: "count" }] }]),
  account: vi.fn().mockResolvedValue({
    from: "2026-12-01", to: "2026-12-10", items: [{ date: "2026-12-01", values: [{ name: "likes", value: 9 }] }]
  }),
  insights: vi.fn().mockResolvedValue({
    items: [{ breakdown: "age", dimension: "25-34", values: [{ name: "followers", value: 10 }] }]
  })
}));
const stories = vi.hoisted(() => vi.fn().mockResolvedValue([
  { id: "retained-story", mediaType: "IMAGE", expired: true, metrics: [{ name: "views", value: 24 }] }
]));

vi.mock("@/api/instagramAccountHealth", () => ({
  getInstagramAccountHealth: health.stored,
  checkInstagramAccountHealth: health.live,
  getInstagramAccountCapabilities: health.capabilities
}));

vi.mock("@/api/instagramMetrics", () => ({
  getInstagramMetricCatalog: metrics.catalog,
  getInstagramAccountMetrics: metrics.account,
  getInstagramInsights: metrics.insights
}));
vi.mock("@/api/instagramStories", () => ({ getInstagramStories: stories }));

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

  it("requests bound Instagram account analytics with the selected date and grouping", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const analytics = screen.getByText("Instagram analytics").closest("details");
    if (!analytics) throw new Error("Missing Instagram analytics disclosure");
    analytics.open = true;
    fireEvent(analytics, new Event("toggle"));
    const choice = await screen.findByRole("option", { name: "likes" });
    if (!(choice instanceof HTMLOptionElement)) throw new Error("Missing metric option");
    choice.selected = true;
    fireEvent.change(screen.getByLabelText("From date"), { target: { value: "2026-12-01" } });
    fireEvent.change(screen.getByLabelText("Time period"), { target: { value: "1" } });
    fireEvent.change(screen.getByLabelText("Attribute interactions by"), { target: { value: "1" } });
    fireEvent.click(screen.getByRole("button", { name: "Load account metrics" }));
    expect(await screen.findByText("9")).toBeInTheDocument();
    expect(metrics.account).toHaveBeenLastCalledWith({ from: "2026-12-01", metrics: "likes", period: 1, group: 0, attribution: 1 });
  });

  it("loads retained Instagram stories with the requested limit and displays the last numeric metrics", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const feed = screen.getByText("Instagram stories and live broadcasts").closest("details");
    if (!feed) throw new Error("Missing Instagram stories disclosure");
    feed.open = true;
    fireEvent(feed, new Event("toggle"));
    fireEvent.change(screen.getByLabelText("Show"), { target: { value: "retained" } });
    fireEvent.change(screen.getByLabelText("Retained story limit"), { target: { value: "250" } });
    fireEvent.click(screen.getByRole("button", { name: "Load Instagram media" }));
    expect(await screen.findByText("24")).toBeInTheDocument();
    expect(stories).toHaveBeenLastCalledWith({ feed: 0, includeExpired: true, retainedLimit: 250 });
  });

  it("requests and shows live Instagram audience segments", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const analytics = screen.getByText("Instagram analytics").closest("details");
    if (!analytics) throw new Error("Missing Instagram analytics disclosure");
    analytics.open = true;
    fireEvent(analytics, new Event("toggle"));
    fireEvent.change(screen.getByLabelText("Metric area"), { target: { value: "2" } });
    fireEvent.change(screen.getByLabelText("Live insights breakdown"), { target: { value: "0" } });
    fireEvent.change(screen.getByLabelText("Audience segments"), { target: { value: "age,country" } });
    fireEvent.change(screen.getByLabelText("Demographic timeframe"), { target: { value: "0" } });
    fireEvent.click(screen.getByRole("button", { name: "Load live insights" }));
    expect(await screen.findByText("age · 25-34")).toBeInTheDocument();
    expect(metrics.insights).toHaveBeenLastCalledWith({ period: 0, group: 0, breakdown: "age,country", timeframe: 0 });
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
