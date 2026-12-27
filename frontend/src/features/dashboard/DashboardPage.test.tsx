import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AppError } from "@/api/errors";

import DashboardPage from "./DashboardPage";

const accountInactiveMessage = "حساب متصل اینستاگرام غیرفعال شده است. برای مدیریت دایرکت و پیام‌ها دوباره وصل کنید.";
const advancedInactiveMessage = "Advanced غیرفعال است؛ برای استفاده دوباره آن را فعال کنید.";
const uncheckedMessage = "وضعیت حساب Advanced هنوز بررسی نشده است؛ لطفاً بررسی کنید یا وارد شوید.";

const health = vi.hoisted(() => ({
  stored: vi.fn().mockResolvedValue({ status: "healthy", canPost: true, analyticsSupported: true, canFetchAnalytics: true }),
  live: vi.fn().mockResolvedValue({
    status: "warning", needsReconnect: true, canPost: false, recommendations: ["Review Instagram account permissions."]
  }),
  capabilities: vi.fn().mockResolvedValue({
    usable: true, accountType: "business", publishing: { postTypes: ["reel", "story"], maxMedia: 10 },
    features: [{ name: "Comments", available: true, options: ["reply", "moderate"] }]
  }),
  delivery: vi.fn().mockResolvedValue({ appSubscribed: false, subscribedFields: [], missingFields: ["messages"] }),
  repair: vi.fn().mockResolvedValue({ state: "succeeded" })
}));
const metrics = vi.hoisted(() => ({
  catalog: vi.fn().mockResolvedValue([{ area: "accounts", metrics: [{ name: "likes", description: "Likes on posts", unit: "count" }] }]),
  account: vi.fn().mockResolvedValue({
    from: "2026-12-01", to: "2026-12-10", items: [{ date: "2026-12-01", values: [{ name: "likes", value: 9 }] }]
  }),
  insights: vi.fn().mockResolvedValue({
    items: [{ breakdown: "age", dimension: "25-34", values: [{ name: "followers", value: 10 }] }]
  }),
  inbox: vi.fn().mockResolvedValue({
    from: "2026-12-01", to: "2026-12-10", items: [{ date: "Total", source: "broadcast", values: [{ name: "sent", value: 18 }] }]
  }),
  posts: vi.fn().mockResolvedValue({
    from: "2026-12-01", to: "2026-12-10", items: [{ nativeId: "instagram-media-123", values: [{ name: "likes", value: 5 }] }]
  })
}));
const stories = vi.hoisted(() => vi.fn().mockResolvedValue([
  { id: "retained-story", mediaType: "IMAGE", expired: true, metrics: [{ name: "views", value: 24 }] }
]));
const lookupProfile = vi.hoisted(() => vi.fn().mockResolvedValue({
  profile: { username: "creator", name: "Creator", followersCount: 100 },
  media: [{ id: "media", caption: "Carousel preview" }], nextCursor: "older"
}));
const tracking = vi.hoisted(() => ({
  list: vi.fn().mockResolvedValue({ items: [] }),
  open: vi.fn().mockResolvedValue({ state: "succeeded", windowId: "window" }),
  get: vi.fn(),
  cancel: vi.fn()
}));

vi.mock("@/api/instagramAccountHealth", () => ({
  getInstagramConnection: vi.fn(),
  listInstagramConnections: vi.fn(),
  listInstagramConnectionHealth: vi.fn(),
  getInstagramAccountHealth: health.stored,
  checkInstagramAccountHealth: health.live,
  getInstagramAccountCapabilities: health.capabilities,
  getInstagramEventDelivery: health.delivery,
  repairInstagramEventDelivery: health.repair
}));

vi.mock("@/api/instagramMetrics", () => ({
  getInstagramMetricCatalog: metrics.catalog,
  getInstagramAccountMetrics: metrics.account,
  getInstagramInsights: metrics.insights,
  getInstagramInboxMetrics: metrics.inbox,
  getInstagramPostMetrics: metrics.posts
}));
vi.mock("@/api/instagramStories", () => ({ getInstagramStories: stories }));
vi.mock("@/api/instagramProfiles", () => ({ lookupInstagramProfile: lookupProfile }));
vi.mock("@/api/instagramTracking", () => ({
  listInstagramTracking: tracking.list, openInstagramTracking: tracking.open,
  getInstagramTracking: tracking.get, cancelInstagramTracking: tracking.cancel
}));

const hooks = {
  session: vi.fn(),
  instagram: vi.fn(),
  advanced: vi.fn(),
  prepare: vi.fn(),
  disconnect: vi.fn(),
  logout: vi.fn()
};

vi.mock("@/api/queries", () => ({
  useSession: () => hooks.session(),
  useInstagramStatus: () => hooks.instagram(),
  useVitreumBrowserStatus: () => hooks.advanced(),
  usePrepareInstagramConnect: () => hooks.prepare(),
  useDisconnectInstagram: () => hooks.disconnect(),
  useLogout: () => hooks.logout()
}));

describe("DashboardPage", () => {
  afterEach(cleanup);

  beforeEach(() => {
    hooks.session.mockReturnValue({ isPending: false, data: { authenticated: true } });
    hooks.instagram.mockReturnValue({ isPending: false, data: { state: "connected", username: "vitreum_test" }, error: null });
    hooks.advanced.mockReturnValue({
      isPending: false,
      isError: false,
      data: {
        state: "not_started",
        viewerActive: false,
        profileStored: false,
        projectionPath: null,
        advancedState: "unchecked",
        message: uncheckedMessage,
        active: false,
        hasProfile: false,
        displayName: null
      },
      refetch: vi.fn()
    });
    hooks.prepare.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
    hooks.disconnect.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
    hooks.logout.mockReturnValue({ isPending: false, error: null, mutateAsync: vi.fn() });
  });

  it("waits for session and Instagram status before rendering dashboard actions", () => {
    hooks.session.mockReturnValue({ isPending: true, data: undefined });
    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getByRole("status")).toHaveTextContent("Loading Vitreum…");
    expect(screen.queryByRole("button", { name: "Connect Instagram" })).not.toBeInTheDocument();
    expect(screen.queryByText("Connect your Instagram account")).not.toBeInTheDocument();
    cleanup();

    hooks.session.mockReturnValue({ isPending: false, data: { authenticated: true } });
    hooks.instagram.mockReturnValue({ isPending: true, data: undefined, error: null });
    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getAllByRole("status").map((element) => element.textContent))
      .toContain("Loading your Instagram connection…");
    expect(screen.queryByRole("button", { name: "Connect Instagram" })).not.toBeInTheDocument();
  });

  it("shows a retryable status error instead of disconnected actions", () => {
    const refetch = vi.fn();
    hooks.instagram.mockReturnValue({
      isPending: false, data: undefined, isError: true, error: new AppError("social.instagram_status_failed", "failed", 503), refetch
    });
    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getByText("We couldn’t load your Instagram connection")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Connect Instagram" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(refetch).toHaveBeenCalledTimes(1);
  });

  it("shows the connected Instagram account and unlocks Advanced Coaching in the menu", () => {
    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getByText("Instagram is connected")).toBeInTheDocument();
    expect(screen.getByText("@vitreum_test")).toBeInTheDocument();
    expect(screen.queryByText(/Zernio|provider|durable browser|second login/i)).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Disconnect Instagram account" })).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.getByRole("link", { name: "Advanced Coaching" })).toBeInTheDocument();
  });

  it("keeps Advanced Coaching accessible when Instagram is disconnected", () => {
    hooks.instagram.mockReturnValue({
      isPending: false,
      data: { state: "disconnected", message: accountInactiveMessage },
      error: null
    });

    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getByText("Connect your Instagram account")).toBeInTheDocument();
    expect(screen.getByText(accountInactiveMessage)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Connect Instagram" })).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.getByRole("link", { name: "Advanced Coaching" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Instagram publishing" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Instagram inbox" })).not.toBeInTheDocument();
  });

  it("shows each inactive account row with its own message", () => {
    hooks.instagram.mockReturnValue({
      isPending: false,
      data: { state: "disconnected", message: accountInactiveMessage },
      error: null
    });
    hooks.advanced.mockReturnValue({
      isPending: false,
      isError: false,
      data: {
        state: "not_started",
        viewerActive: false,
        profileStored: true,
        projectionPath: null,
        advancedState: "inactive",
        message: advancedInactiveMessage,
        active: false,
        hasProfile: true,
        displayName: "vitreum_test"
      },
      refetch: vi.fn()
    });

    render(<MemoryRouter><DashboardPage /></MemoryRouter>);

    expect(screen.getByText(accountInactiveMessage)).toBeInTheDocument();
    expect(screen.getByText(advancedInactiveMessage)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Connect Instagram" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Open Advanced Coaching" })).toBeInTheDocument();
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

  it("checks event delivery and requires owner confirmation before repairing it", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const healthDetails = screen.getByText("Instagram account health").closest("details");
    if (!healthDetails) throw new Error("Missing account health disclosure");
    healthDetails.open = true;
    fireEvent(healthDetails, new Event("toggle"));
    fireEvent.click(await screen.findByText("Instagram event delivery"));
    expect(health.delivery).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Check event delivery" }));
    expect(await screen.findByText("Missing fields messages")).toBeInTheDocument();
    const repair = screen.getByRole("button", { name: "Repair event delivery" });
    expect(repair).toBeDisabled();
    fireEvent.click(screen.getByRole("checkbox", { name: /Delivery has stopped/ }));
    fireEvent.click(repair);
    expect(await screen.findByText("Instagram confirmed the repair request.")).toBeInTheDocument();
    expect(health.repair).toHaveBeenLastCalledWith(expect.any(String));
  });

  it("looks up a public professional profile and pages through its media", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const lookup = screen.getByText("Look up an Instagram professional profile").closest("details");
    if (!lookup) throw new Error("Missing professional profile lookup");
    lookup.open = true;
    fireEvent(lookup, new Event("toggle"));
    fireEvent.change(await screen.findByLabelText("Instagram username"), { target: { value: "@creator" } });
    fireEvent.click(screen.getByRole("button", { name: "Look up profile" }));
    expect(await screen.findByText("100 followers")).toBeInTheDocument();
    expect(screen.getByText("Carousel preview")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Older profile media" }));
    await screen.findByRole("button", { name: "Newest profile media" });
    expect(lookupProfile).toHaveBeenLastCalledWith("@creator", "older");
  });

  it("loads the Instagram tracking metric catalog through the customer analytics path", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const analytics = screen.getByText("Instagram analytics").closest("details");
    if (!analytics) throw new Error("Missing Instagram analytics disclosure");
    analytics.open = true;
    fireEvent(analytics, new Event("toggle"));
    fireEvent.change(await screen.findByLabelText("Metric area"), { target: { value: "4" } });
    await waitFor(() => expect(metrics.catalog).toHaveBeenLastCalledWith(4));
    expect(screen.getByRole("option", { name: "Tracking definitions" })).toBeInTheDocument();
  });

  it("opens post tracking for an Instagram link with the requested duration", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const analytics = screen.getByText("Instagram analytics").closest("details");
    if (!analytics) throw new Error("Missing Instagram analytics disclosure");
    analytics.open = true;
    fireEvent(analytics, new Event("toggle"));
    fireEvent.change(await screen.findByLabelText("Metric area"), { target: { value: "1" } });
    fireEvent.change(screen.getByLabelText("Post link"), { target: { value: "https://www.instagram.com/p/owned/" } });
    fireEvent.change(screen.getByLabelText("Tracking days"), { target: { value: "12" } });
    fireEvent.click(screen.getByRole("button", { name: "Start tracking" }));
    expect(await screen.findByText("Tracking window opened.")).toBeInTheDocument();
    expect(tracking.open).toHaveBeenLastCalledWith({
      url: "https://www.instagram.com/p/owned/", days: 12, requestId: expect.any(String)
    }, expect.anything());
  });

  it("shows post metrics filtered by publication tags and synced status", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const analytics = screen.getByText("Instagram analytics").closest("details");
    if (!analytics) throw new Error("Missing Instagram analytics disclosure");
    analytics.open = true;
    fireEvent(analytics, new Event("toggle"));
    fireEvent.change(await screen.findByLabelText("Metric area"), { target: { value: "1" } });
    fireEvent.change(screen.getByLabelText("Publication tags (comma-separated)"), { target: { value: "Winter launch" } });
    fireEvent.click(screen.getByLabelText("Synced posts only"));
    fireEvent.click(screen.getByRole("button", { name: "Load post metrics" }));
    expect(await screen.findByText("instagram-media-123")).toBeInTheDocument();
    expect(metrics.posts).toHaveBeenLastCalledWith({ tags: "Winter launch", syncedOnly: true });
  });

  it("shows inbox metrics for the selected message source and page size", async () => {
    render(<QueryClientProvider client={new QueryClient()}><MemoryRouter><DashboardPage /></MemoryRouter></QueryClientProvider>);
    const analytics = screen.getByText("Instagram analytics").closest("details");
    if (!analytics) throw new Error("Missing Instagram analytics disclosure");
    analytics.open = true;
    fireEvent(analytics, new Event("toggle"));
    fireEvent.change(await screen.findByLabelText("Metric area"), { target: { value: "3" } });
    fireEvent.change(screen.getByLabelText("Message source (optional)"), { target: { value: "broadcast" } });
    fireEvent.change(screen.getByLabelText("Page size (optional)"), { target: { value: "50" } });
    fireEvent.click(screen.getByRole("button", { name: "Load inbox metrics" }));
    expect(await screen.findByRole("cell", { name: "18" })).toBeInTheDocument();
    expect(metrics.inbox).toHaveBeenLastCalledWith({ source: "broadcast", period: 0, limit: 50 });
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
