import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import OwnerPage from "./OwnerPage";

const hooks = vi.hoisted(() => ({
  session: vi.fn(),
  currentUser: vi.fn(),
  overview: vi.fn(),
  users: vi.fn(),
  instagramAccounts: vi.fn(),
  aiUsage: vi.fn(),
  operations: vi.fn(),
  audit: vi.fn(),
  liveInstagram: vi.fn(),
  browser: vi.fn(),
  customer360: vi.fn(),
  logout: vi.fn()
}));

const ready = (data?: unknown) => ({ isPending: false, isFetching: false, error: null, data });

vi.mock("@/api/queries", () => ({
  useSession: () => hooks.session(),
  useCurrentUser: () => hooks.currentUser(),
  useLogout: () => hooks.logout()
}));

vi.mock("@/api/ownerQueries", () => ({
  useOwnerOverview: (enabled: boolean) => hooks.overview(enabled),
  useOwnerUsers: (enabled: boolean) => hooks.users(enabled),
  useOwnerInstagramAccounts: (enabled: boolean) => hooks.instagramAccounts(enabled),
  useOwnerAiUsage: (enabled: boolean) => hooks.aiUsage(enabled),
  useOwnerOperations: (enabled: boolean) => hooks.operations(enabled),
  useOwnerCapabilityAudit: (enabled: boolean) => hooks.audit(enabled),
  useOwnerInstagramLiveStatus: (userId: string | null, enabled: boolean) => hooks.liveInstagram(userId, enabled),
  useOwnerBrowserStatus: (userId: string | null, enabled: boolean) => hooks.browser(userId, enabled),
  useOwnerCustomer360: (tenantId: string | null, customerId: string | null, enabled: boolean) => hooks.customer360(tenantId, customerId, enabled)
}));

function renderPage() {
  render(
    <MemoryRouter initialEntries={["/owner"]}>
      <Routes>
        <Route element={<OwnerPage />} path="/owner" />
        <Route element={<div>Customer dashboard</div>} path="/dashboard" />
        <Route element={<div>Signed out</div>} path="/" />
      </Routes>
    </MemoryRouter>
  );
}

function ownerOverview() {
  return {
    generatedAt: "2026-12-14T12:00:00Z",
    identity: { userCount: 8, tenantCount: 3, platformOwnerCount: 1 },
    admin: {
      tenantCount: 3,
      customerCount: 24,
      conversationCount: 31,
      pendingAiConversationCount: 2,
      processingAiConversationCount: 1,
      retryingAiConversationCount: 1,
      providerStandbyConversationCount: 0,
      pendingFollowUpCount: 4,
      dueFollowUpCount: 2
    },
    instagram: { accountCount: 3, connectedCount: 2, disconnectedCount: 1, accounts: [] },
    aiUsage30Days: {
      invocationCount: 40,
      providerInvocationCount: 30,
      vitreumCacheInvocationCount: 10,
      pendingReconciliationCount: 1,
      vstInputUnits: 2000,
      vstOutputUnits: 900,
      vstTotalUnits: 2900,
      audioInputMilliseconds: 1200,
      providerInputTokens: null,
      providerOutputTokens: null,
      providerTotalTokens: null,
      providerCachedInputTokens: null,
      cacheHitCount: 10,
      cacheMissCount: 30,
      providerCost: null
    },
    attention: [{ domain: "Admin", kind: "ai_retry", tenantId: "tenant-a", state: "retrying", attemptCount: 2 }]
  };
}

describe("OwnerPage", () => {
  afterEach(cleanup);

  beforeEach(() => {
    Object.values(hooks).forEach((hook) => hook.mockReset());
    hooks.session.mockReturnValue({ isPending: false, data: { authenticated: true } });
    hooks.currentUser.mockReturnValue({ isPending: false, error: null, data: { authenticated: true, userId: "owner-1", email: "owner@example.test", platformOwner: true } });
    hooks.logout.mockReturnValue({ isPending: false, mutateAsync: vi.fn() });
    hooks.overview.mockImplementation((enabled: boolean) => enabled ? ready(ownerOverview()) : ready());
    hooks.users.mockImplementation((enabled: boolean) => enabled ? ready([{ userId: "user-2", tenantId: "tenant-b", displayName: "Jordan", email: "jordan@example.test", emailVerified: true, platformOwner: false }]) : ready());
    hooks.instagramAccounts.mockImplementation((enabled: boolean) => enabled ? ready({ accountCount: 2, connectedCount: 1, disconnectedCount: 1, accounts: [{ tenantId: "tenant-b", connected: true, platformUserId: "ig-2" }] }) : ready());
    hooks.aiUsage.mockImplementation((enabled: boolean) => enabled ? ready({
      fromInclusive: "2026-11-14T00:00:00Z",
      toExclusive: "2026-12-14T00:00:00Z",
      totals: {
        invocationCount: 12, providerInvocationCount: 8, vitreumCacheInvocationCount: 4, pendingReconciliationCount: 1,
        vstInputUnits: 700, vstOutputUnits: 300, vstTotalUnits: 1000, audioInputMilliseconds: 2400,
        providerInputTokens: null, providerOutputTokens: null, providerTotalTokens: null, providerCachedInputTokens: 150,
        cacheHitCount: 4, cacheMissCount: 8, providerCost: null
      },
      dimensions: [{ tenantId: "tenant-b", actorKind: "User", flow: "admin.reply", logicalModel: "balanced", modality: "Chat", totals: { vstTotalUnits: 600, providerTotalTokens: null, cacheHitCount: 3 } }],
      attention: [{ invocationId: "inv-1", tenantId: "tenant-b", actorKind: "User", flow: "admin.reply", modality: "Chat", status: "PendingReconciliation", correlationId: "corr-1", failureCode: "provider_usage_pending" }]
    }) : ready());
    hooks.operations.mockImplementation((enabled: boolean) => enabled ? ready({ generatedAt: "2026-12-14T12:00:00Z", attention: [{ domain: "Admin", kind: "followup_due", tenantId: "tenant-b", customerId: "customer-9", state: "due" }] }) : ready());
    hooks.audit.mockImplementation((enabled: boolean) => enabled ? ready([{ auditId: "audit-1", userId: "owner-1", capability: "PlatformOwner", action: "grant", source: "bootstrap", occurredAt: "2026-12-14T10:00:00Z" }]) : ready());
    hooks.liveInstagram.mockImplementation((userId: string | null, enabled: boolean) => enabled && userId ? ready({ userId, tenantId: "tenant-b", state: "connected", username: "jordan_ig" }) : ready());
    hooks.browser.mockImplementation((userId: string | null, enabled: boolean) => enabled && userId ? ready({ userId, tenantId: "tenant-b", state: "ready", viewerActive: true, profileStored: true, projectionPath: "/advanced-projection/user-2" }) : ready());
    hooks.customer360.mockImplementation((tenantId: string | null, customerId: string | null, enabled: boolean) => enabled && tenantId && customerId ? ready({
      customer: { customerId, tenantId, displayName: "Customer Nine", lifecycleState: "active", lastInteractionAt: "2026-12-14T09:00:00Z" },
      conversations: [],
      followUps: [{ followUpId: "follow-1", dueAt: "2026-12-14T15:00:00Z", reason: "Reply to customer", status: "pending" }],
      recentMessages: [{ messageId: "msg-1", conversationId: "conv-1", direction: "inbound", text: "Need help", occurredAt: "2026-12-14T08:00:00Z", commandIdentity: "cmd-1" }],
      recentSocialActivity: [],
      activeRelationshipFacts: [{ factKey: "preference", factValue: "email", confidence: 0.9, version: 1, effectiveAt: "2026-12-14T07:00:00Z" }]
    }) : ready());
  });

  it("redirects ordinary users before enabling owner control-plane reads", () => {
    hooks.currentUser.mockReturnValue({ isPending: false, error: null, data: { authenticated: true, platformOwner: false } });
    renderPage();

    expect(screen.getByText("Customer dashboard")).toBeInTheDocument();
    expect(hooks.overview).toHaveBeenCalledWith(false);
    expect(hooks.users).toHaveBeenCalledWith(false);
    expect(hooks.liveInstagram).toHaveBeenCalledWith(null, false);
    expect(hooks.browser).toHaveBeenCalledWith(null, false);
    expect(screen.queryByText("Owner Console")).not.toBeInTheDocument();
  });

  it("shows a real owner overview and owner-only navigation", () => {
    renderPage();

    expect(screen.getByRole("heading", { name: "Owner Console" })).toBeInTheDocument();
    expect(screen.getByText("24")).toBeInTheDocument();
    expect(screen.getByText("2,900")).toBeInTheDocument();
    expect(screen.getByText(/ai_retry/i)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));
    expect(screen.getByRole("link", { name: "Owner Console" })).toBeInTheDocument();
    expect(screen.queryByText(/Scout/i)).not.toBeInTheDocument();
  });

  it("runs live Instagram and Browser reads only after selecting one user", () => {
    renderPage();
    expect(hooks.liveInstagram).toHaveBeenLastCalledWith(null, false);
    expect(hooks.browser).toHaveBeenLastCalledWith(null, false);

    fireEvent.click(screen.getByRole("button", { name: "Users" }));
    expect(screen.getByText("Jordan")).toBeInTheDocument();
    expect(hooks.liveInstagram).toHaveBeenLastCalledWith(null, true);
    expect(hooks.browser).toHaveBeenLastCalledWith(null, true);

    fireEvent.click(screen.getByRole("button", { name: "Live status" }));
    expect(hooks.liveInstagram).toHaveBeenLastCalledWith("user-2", true);
    expect(hooks.browser).toHaveBeenLastCalledWith("user-2", true);
    expect(screen.getByText("@jordan_ig")).toBeInTheDocument();
    expect(screen.getByText("ready")).toBeInTheDocument();
  });

  it("labels VST, physical usage, provider evidence and reconciliation without fabricating cost", () => {
    renderPage();
    fireEvent.click(screen.getByRole("button", { name: "AI Usage" }));

    expect(screen.getByText("Vitreum units (VST)")).toBeInTheDocument();
    expect(screen.getByText("Physical audio")).toBeInTheDocument();
    expect(screen.getByText("Provider tokens")).toBeInTheDocument();
    expect(screen.getByText("Provider cached input")).toBeInTheDocument();
    expect(screen.getByText("Vitreum cache hits")).toBeInTheDocument();
    expect(screen.getByText(/Provider cost evidence: Unavailable/i)).toBeInTheDocument();
    expect(screen.getByText(/provider_usage_pending/i)).toBeInTheDocument();
    expect(screen.queryByText(/\$0(?:\.00)?/)).not.toBeInTheDocument();
  });

  it("opens bounded Customer360 from real operations attention", () => {
    renderPage();
    fireEvent.click(screen.getByRole("button", { name: "Operations" }));
    fireEvent.click(screen.getByRole("button", { name: "Customer 360" }));

    expect(hooks.customer360).toHaveBeenLastCalledWith("tenant-b", "customer-9", true);
    expect(screen.getByText("Customer Nine")).toBeInTheDocument();
    expect(screen.getByText("Need help")).toBeInTheDocument();
    expect(screen.getByText("Reply to customer")).toBeInTheDocument();
    expect(screen.getByText("preference")).toBeInTheDocument();
  });

  it("shows persisted capability audit evidence", () => {
    renderPage();
    fireEvent.click(screen.getByRole("button", { name: "Audit" }));

    expect(screen.getByText("PlatformOwner")).toBeInTheDocument();
    expect(screen.getByText(/grant · bootstrap/i)).toBeInTheDocument();
  });
});
