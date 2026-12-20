import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AppError } from "@/api/errors";

import { AdvancedCoachingProvider } from "./AdvancedCoachingCoordinator";
import AdvancedCoachingPage from "./AdvancedCoachingPage";

const testProjectionPath = "/vitreum-browser-projection/test-lease";
const resumedProjectionPath = "/vitreum-browser-projection/resumed-lease";

type BrowserStatus = {
  state: string;
  viewerActive: boolean;
  profileStored: boolean;
  projectionPath: string | null;
};

function offStatus(state = "not_started"): BrowserStatus {
  return { state, viewerActive: false, profileStored: true, projectionPath: null };
}

function activeStatus(state = "reauth_required", projectionPath = testProjectionPath): BrowserStatus {
  return { state, viewerActive: true, profileStored: true, projectionPath };
}

function authenticatedIdle(): BrowserStatus {
  return { state: "authenticated", viewerActive: false, profileStored: true, projectionPath: null };
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (error: unknown) => void;
  const promise = new Promise<T>((resolvePromise, rejectPromise) => {
    resolve = resolvePromise;
    reject = rejectPromise;
  });
  return { promise, resolve, reject };
}

const mocks = vi.hoisted(() => ({
  session: { isPending: false, data: { authenticated: true } as { authenticated?: boolean } },
  instagram: {
    isPending: false,
    isError: false,
    data: { state: "connected", username: "vitreum_test" } as
      | { state?: string; username?: string }
      | undefined
  },
  getStatus: vi.fn(),
  start: vi.fn(),
  stop: vi.fn(),
  disconnect: vi.fn(),
  logout: vi.fn()
}));

vi.mock("@/api/queries", () => ({
  sessionQueryKey: ["identity", "session"],
  instagramStatusQueryKey: ["social", "instagram", "status"],
  vitreumBrowserStatusQueryKey: ["social", "vitreum-browser", "viewer", "status"],
  useSession: () => mocks.session,
  useInstagramStatus: () => mocks.instagram,
  useLogout: () => ({ isPending: false, mutateAsync: mocks.logout })
}));

vi.mock("@/api/vitreumBrowser", () => ({
  getVitreumBrowserStatus: mocks.getStatus,
  startVitreumBrowser: mocks.start,
  stopVitreumBrowser: mocks.stop,
  disconnectVitreumBrowser: mocks.disconnect
}));

let activeQueryClient: QueryClient;

function PageTree() {
  return (
    <QueryClientProvider client={activeQueryClient}>
      <MemoryRouter initialEntries={["/instagram-coaching"]}>
        <AdvancedCoachingProvider>
          <Routes>
            <Route element={<AdvancedCoachingPage />} path="/instagram-coaching" />
            <Route element={<div>Dashboard</div>} path="/dashboard" />
            <Route element={<div>Entry</div>} path="/" />
          </Routes>
        </AdvancedCoachingProvider>
      </MemoryRouter>
    </QueryClientProvider>
  );
}

function renderPage() {
  activeQueryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } }
  });
  return render(<PageTree />);
}

function renderTwoPages() {
  activeQueryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } }
  });
  return render(
    <>
      <PageTree />
      <PageTree />
    </>
  );
}

async function waitForActivate() {
  return screen.findByRole("button", { name: "Activate Advanced Coaching" });
}

async function activateToProjection(state = "reauth_required", projectionPath = testProjectionPath) {
  const start = deferred<BrowserStatus>();
  mocks.start.mockReturnValueOnce(start.promise);
  renderPage();
  fireEvent.click(await waitForActivate());
  await waitFor(() => {
    expect(mocks.start).toHaveBeenCalledTimes(1);
  });
  await act(async () => {
    start.resolve(activeStatus(state, projectionPath));
  });
  return (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
}

function sendProjectionMessage(
  frame: HTMLIFrameElement,
  type: string,
  options: { origin?: string; source?: Window | null; sourceTag?: string } = {}
) {
  act(() => {
    window.dispatchEvent(
      new MessageEvent("message", {
        data: { source: options.sourceTag ?? "vitreum-projection", type },
        origin: options.origin ?? window.location.origin,
        source: "source" in options ? options.source ?? null : frame.contentWindow
      })
    );
  });
}

async function escapeToActivate(frame: HTMLIFrameElement) {
  sendProjectionMessage(frame, "ready");
  fireEvent.keyDown(window, { key: "Escape" });
  await waitFor(() => {
    expect(mocks.stop).toHaveBeenCalledTimes(1);
  });
  await waitForActivate();
}

describe("AdvancedCoachingPage", () => {
  beforeEach(() => {
    mocks.session = { isPending: false, data: { authenticated: true } };
    mocks.instagram = {
      isPending: false,
      isError: false,
      data: { state: "connected", username: "vitreum_test" }
    };
    mocks.getStatus.mockReset().mockResolvedValue(offStatus());
    mocks.start.mockReset().mockResolvedValue(activeStatus());
    mocks.stop.mockReset().mockResolvedValue(offStatus());
    mocks.disconnect.mockReset().mockResolvedValue(offStatus());
    mocks.logout.mockReset().mockResolvedValue(undefined);
  });

  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
  });

  it("stays off until Activate and does not monitor an idle browser", async () => {
    renderPage();
    await waitForActivate();

    expect(mocks.getStatus).toHaveBeenCalledTimes(1);
    expect(mocks.start).not.toHaveBeenCalled();
    expect(screen.getByText("Off")).toBeInTheDocument();

    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
      window.dispatchEvent(new Event("pagehide"));
      window.dispatchEvent(new Event("pageshow"));
    });
    await act(async () => {});

    expect(mocks.getStatus).toHaveBeenCalledTimes(1);
    expect(mocks.stop).not.toHaveBeenCalled();
    expect(mocks.start).not.toHaveBeenCalled();
  });

  it("starts from Activate, keeps the shell mounted, and loads inside the embedded preview until ready", async () => {
    const pendingStart = deferred<BrowserStatus>();
    mocks.start.mockReset().mockReturnValueOnce(pendingStart.promise);
    renderPage();
    const activateButton = await waitForActivate();
    expect(mocks.getStatus).toHaveBeenCalledTimes(1);

    fireEvent.click(activateButton);
    await waitFor(() => {
      expect(mocks.start).toHaveBeenCalledTimes(1);
    });
    expect(mocks.getStatus).toHaveBeenCalledTimes(2);
    expect(mocks.getStatus.mock.invocationCallOrder[1]).toBeLessThan(
      mocks.start.mock.invocationCallOrder[0] ?? Number.POSITIVE_INFINITY
    );
    expect(screen.getByText("VITREUM")).toBeInTheDocument();
    expect(screen.getByRole("progressbar", { name: "Loading Instagram" })).toBeInTheDocument();
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Activate Advanced Coaching" })).not.toBeInTheDocument();

    await act(async () => {
      pendingStart.resolve(activeStatus());
    });
    const frame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    expect(frame).toHaveAttribute("src", testProjectionPath);
    expect(frame).toHaveClass("h-full", "w-full", "border-0");
    expect(screen.getByText("VITREUM")).toBeInTheDocument();
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
    const container = frame.parentElement as HTMLElement;
    expect(container).toHaveClass("relative", "w-full", "max-w-full", "overflow-hidden");
    expect(container).not.toHaveClass("fixed");

    sendProjectionMessage(frame, "ready");
    expect(screen.queryByText("Loading…")).not.toBeInTheDocument();
    expect(screen.queryByRole("progressbar", { name: "Loading Instagram" })).not.toBeInTheDocument();
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Activate Advanced Coaching" })).toBeInTheDocument();
  });

  it("accepts preview readiness only from the same-origin projection document", async () => {
    const frame = await activateToProjection();
    const loadingIndicator = () => screen.queryByText("Loading…");

    expect(loadingIndicator()).toBeInTheDocument();
    sendProjectionMessage(frame, "ready", { origin: "https://untrusted.example" });
    expect(loadingIndicator()).toBeInTheDocument();
    sendProjectionMessage(frame, "ready", { source: null });
    expect(loadingIndicator()).toBeInTheDocument();
    sendProjectionMessage(frame, "ready", { sourceTag: "other-app" });
    expect(loadingIndicator()).toBeInTheDocument();

    sendProjectionMessage(frame, "ready");
    expect(loadingIndicator()).not.toBeInTheDocument();
    sendProjectionMessage(frame, "loading");
    expect(loadingIndicator()).toBeInTheDocument();
  });

  it("attaches to an active projection without stopping or relaunching it", async () => {
    const status = deferred<BrowserStatus>();
    mocks.getStatus.mockReset().mockReturnValueOnce(status.promise).mockResolvedValue(offStatus());
    renderPage();
    await act(async () => {
      status.resolve(activeStatus("challenge_required"));
    });

    const frame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    expect(frame).toHaveAttribute("src", testProjectionPath);
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
    expect(mocks.getStatus).toHaveBeenCalledTimes(1);
    expect(mocks.start).not.toHaveBeenCalled();
    expect(mocks.stop).not.toHaveBeenCalled();

    sendProjectionMessage(frame, "ready");
    expect(screen.queryByText("Loading…")).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Activate Advanced Coaching" })).toBeInTheDocument();
    expect(screen.getByText("In progress")).toBeInTheDocument();
  });

  it("attaches several open pages to one active projection without stopping each other", async () => {
    mocks.getStatus.mockReset().mockResolvedValue(activeStatus("reauth_required"));
    renderTwoPages();

    await waitFor(() => {
      expect(screen.getAllByTitle("Instagram sign-in")).toHaveLength(2);
    });
    for (const frame of screen.getAllByTitle("Instagram sign-in")) {
      expect(frame).toHaveAttribute("src", testProjectionPath);
    }
    expect(mocks.getStatus).toHaveBeenCalledTimes(2);
    expect(mocks.start).not.toHaveBeenCalled();
    expect(mocks.stop).not.toHaveBeenCalled();
  });

  it("cancels a shared active projection explicitly from a fresh visit", async () => {
    const status = deferred<BrowserStatus>();
    mocks.getStatus.mockReset().mockReturnValueOnce(status.promise).mockResolvedValue(offStatus());
    renderPage();
    await act(async () => {
      status.resolve(activeStatus("challenge_required"));
    });
    const frame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    await escapeToActivate(frame);
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(mocks.start).not.toHaveBeenCalled();
    expect(mocks.getStatus).toHaveBeenCalledTimes(1);
  });

  it("silently restarts inside the same visit after expiry without showing Off or a closed message", async () => {
    const firstStart = deferred<BrowserStatus>();
    const restart = deferred<BrowserStatus>();
    mocks.start
      .mockReset()
      .mockReturnValueOnce(firstStart.promise)
      .mockReturnValueOnce(restart.promise);
    renderPage();
    fireEvent.click(await waitForActivate());
    await waitFor(() => {
      expect(mocks.start).toHaveBeenCalledTimes(1);
    });
    await act(async () => {
      firstStart.resolve(activeStatus("reauth_required", testProjectionPath));
    });
    const firstFrame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    sendProjectionMessage(firstFrame, "ready");

    mocks.getStatus.mockResolvedValue(offStatus("closed"));
    sendProjectionMessage(firstFrame, "probe");
    await waitFor(() => {
      expect(mocks.start).toHaveBeenCalledTimes(2);
    });
    expect(mocks.getStatus.mock.invocationCallOrder[2]).toBeLessThan(
      mocks.start.mock.invocationCallOrder[1] ?? Number.POSITIVE_INFINITY
    );
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByText("Off")).not.toBeInTheDocument();
    expect(screen.queryByText(/activation window is closed/i)).not.toBeInTheDocument();

    await act(async () => {
      restart.resolve(activeStatus("viewer_active", resumedProjectionPath));
    });
    const resumedFrame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    expect(resumedFrame).toHaveAttribute("src", resumedProjectionPath);
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
    sendProjectionMessage(resumedFrame, "ready");
    expect(screen.queryByText("Loading…")).not.toBeInTheDocument();
  });

  it("does not notify or stop when the page is hidden, restored, or restored from cache", async () => {
    const frame = await activateToProjection();
    sendProjectionMessage(frame, "ready");
    const statusCalls = mocks.getStatus.mock.calls.length;

    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
      window.dispatchEvent(new Event("pagehide"));
    });
    await act(async () => {});
    expect(mocks.stop).not.toHaveBeenCalled();
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);
    expect(mocks.getStatus).toHaveBeenCalledTimes(statusCalls);

    act(() => {
      window.dispatchEvent(new Event("pageshow"));
      window.dispatchEvent(new Event("pageshow"));
    });
    await act(async () => {});
    expect(mocks.stop).not.toHaveBeenCalled();
    expect(mocks.start).toHaveBeenCalledTimes(1);
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);
    expect(mocks.getStatus).toHaveBeenCalledTimes(statusCalls);
  });

  it("cancels a pending start, waits for it, then closes it without leaving a browser behind", async () => {
    const pendingStart = deferred<BrowserStatus>();
    mocks.start.mockReset().mockReturnValueOnce(pendingStart.promise);
    mocks.stop.mockReset().mockResolvedValueOnce(offStatus());
    renderPage();
    fireEvent.click(await waitForActivate());
    await waitFor(() => {
      expect(mocks.start).toHaveBeenCalledTimes(1);
    });
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();

    fireEvent.keyDown(window, { key: "Escape" });
    await act(async () => {});
    expect(mocks.stop).not.toHaveBeenCalled();
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();

    await act(async () => {
      pendingStart.resolve(activeStatus());
    });
    await waitFor(() => {
      expect(mocks.stop).toHaveBeenCalledTimes(1);
    });
    await waitForActivate();
    expect(mocks.start).toHaveBeenCalledTimes(1);
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("keeps the shared projection alive when the route unmounts", async () => {
    const frame = await activateToProjection();
    sendProjectionMessage(frame, "ready");
    const statusCalls = mocks.getStatus.mock.calls.length;

    fireEvent.click(screen.getByRole("link", { name: "VITREUM" }));
    await screen.findByText("Dashboard");
    await act(async () => {});

    expect(mocks.stop).not.toHaveBeenCalled();
    expect(mocks.start).toHaveBeenCalledTimes(1);
    expect(mocks.getStatus).toHaveBeenCalledTimes(statusCalls);
  });

  it("stops immediately on identity change and session loss", async () => {
    const start = deferred<BrowserStatus>();
    mocks.start.mockReturnValueOnce(start.promise);
    const view = renderPage();
    fireEvent.click(await waitForActivate());
    await waitFor(() => {
      expect(mocks.start).toHaveBeenCalledTimes(1);
    });
    await act(async () => {
      start.resolve(activeStatus());
    });
    const frame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    sendProjectionMessage(frame, "ready");
    mocks.instagram = {
      isPending: false,
      isError: false,
      data: { state: "connected", username: "other_account" }
    };
    view.rerender(<PageTree />);
    await waitFor(() => {
      expect(mocks.stop).toHaveBeenCalledTimes(1);
    });
    await waitForActivate();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();

    mocks.instagram = {
      isPending: false,
      isError: false,
      data: { state: "connected", username: "vitreum_test" }
    };
    view.rerender(<PageTree />);
    fireEvent.click(await waitForActivate());
    await screen.findByTitle("Instagram sign-in");
    mocks.session = { isPending: false, data: { authenticated: false } };
    view.rerender(<PageTree />);
    await screen.findByText("Entry");
    expect(mocks.stop.mock.calls.length).toBeGreaterThanOrEqual(2);
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
  });

  it("auto-closes after authentication and keeps the closing projection clean", async () => {
    const frame = await activateToProjection();
    sendProjectionMessage(frame, "ready");
    const stop = deferred<BrowserStatus>();
    mocks.stop.mockReset().mockReturnValueOnce(stop.promise);
    mocks.getStatus.mockResolvedValue(activeStatus("authenticated", testProjectionPath));

    sendProjectionMessage(frame, "probe");
    await waitFor(() => {
      expect(mocks.stop).toHaveBeenCalledTimes(1);
    });
    expect(await screen.findByRole("progressbar", { name: "Finishing activation" })).toBeInTheDocument();
    expect(frame).toHaveClass("vitreum-projection-frame", "is-closing");

    sendProjectionMessage(frame, "error");
    await act(async () => {});
    expect(mocks.stop).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).toBeInTheDocument();

    await act(async () => {
      stop.resolve(authenticatedIdle());
    });
    const heading = await screen.findByRole("heading", { name: "Advanced Coaching is on" });
    expect(heading).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Deactivate Advanced Coaching" })).toBeInTheDocument();
  });

  it("shows the wrong-account state without exposing a projection", async () => {
    mocks.getStatus.mockResolvedValue({
      state: "wrong_account",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    });
    renderPage();

    expect(await screen.findByText("Needs attention")).toBeInTheDocument();
    expect(screen.getByText(/isn’t the Instagram account connected to Vitreum/i)).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Activate Advanced Coaching" })).toBeEnabled();
    expect(mocks.start).not.toHaveBeenCalled();
  });

  it("closes the embedded projection on Escape and viewer dismiss", async () => {
    const start = deferred<BrowserStatus>();
    mocks.start.mockReturnValueOnce(start.promise);
    const firstView = renderPage();
    fireEvent.click(await waitForActivate());
    await waitFor(() => {
      expect(mocks.start).toHaveBeenCalledTimes(1);
    });
    await act(async () => {
      start.resolve(activeStatus());
    });
    const firstFrame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    await escapeToActivate(firstFrame);
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    firstView.unmount();

    mocks.start.mockClear();
    mocks.stop.mockClear();
    const second = await activateToProjection();
    sendProjectionMessage(second, "dismiss");
    await waitFor(() => {
      expect(mocks.stop).toHaveBeenCalledTimes(1);
    });
    await waitForActivate();
  });

  it("latches a start failure with a generic inline retry and no auto-loop", async () => {
    mocks.start
      .mockReset()
      .mockRejectedValueOnce(new AppError("social.vitreum_browser_unavailable", "unavailable", 503))
      .mockResolvedValueOnce(activeStatus());
    renderPage();
    fireEvent.click(await waitForActivate());

    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent("Instagram couldn’t open right now. Please try again in a moment.");
    await act(async () => {});
    await act(async () => {});
    expect(mocks.start).toHaveBeenCalledTimes(1);
    expect(screen.getByText("VITREUM")).toBeInTheDocument();
    expect(screen.queryByText("Loading…")).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await waitFor(() => {
      expect(mocks.start).toHaveBeenCalledTimes(2);
    });
    const frame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    expect(frame).toHaveAttribute("src", testProjectionPath);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("shows a minimal retry when the initial status check fails", async () => {
    mocks.getStatus
      .mockReset()
      .mockRejectedValueOnce(new Error("status unavailable"))
      .mockResolvedValueOnce(offStatus());
    renderPage();

    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent("We couldn’t check Advanced Coaching right now. Please try again.");
    expect(screen.queryByRole("button", { name: "Activate Advanced Coaching" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await waitForActivate();
    expect(mocks.getStatus).toHaveBeenCalledTimes(2);
    expect(mocks.start).not.toHaveBeenCalled();
  });

  it("latches a stop failure and retries through authoritative status", async () => {
    await activateToProjection();
    mocks.stop
      .mockReset()
      .mockRejectedValueOnce(new AppError("social.vitreum_browser_unavailable", "unavailable", 503))
      .mockResolvedValueOnce(offStatus());
    fireEvent.keyDown(window, { key: "Escape" });

    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent("Instagram couldn’t open right now. Please try again in a moment.");
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    mocks.getStatus.mockResolvedValue(activeStatus("reauth_required"));
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await waitFor(() => {
      expect(mocks.stop).toHaveBeenCalledTimes(2);
    });
    await waitForActivate();
    expect(mocks.getStatus).toHaveBeenCalledTimes(3);
  });

  it("recovers a transient projection failure with loading while keeping the same iframe", async () => {
    const frame = await activateToProjection();
    sendProjectionMessage(frame, "ready");
    mocks.getStatus.mockResolvedValue(activeStatus("reauth_required"));

    sendProjectionMessage(frame, "error");
    await waitFor(() => {
      expect(mocks.getStatus).toHaveBeenCalledTimes(3);
    });
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(mocks.start).toHaveBeenCalledTimes(1);

    sendProjectionMessage(frame, "ready");
    expect(screen.queryByText("Loading…")).not.toBeInTheDocument();
  });

  it("shows an inline retry inside the preview when status cannot confirm a projection error", async () => {
    const frame = await activateToProjection();
    sendProjectionMessage(frame, "ready");
    mocks.getStatus.mockRejectedValueOnce(new Error("backend unavailable"));

    sendProjectionMessage(frame, "error");
    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent("We couldn’t check Advanced Coaching right now. Please try again.");
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);
    expect(screen.queryByText("Loading…")).not.toBeInTheDocument();

    mocks.getStatus.mockResolvedValueOnce(activeStatus("reauth_required"));
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await waitFor(() => {
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    });
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
  });

  it("returns to On when a probe confirms completed authentication", async () => {
    const frame = await activateToProjection();
    sendProjectionMessage(frame, "ready");
    mocks.getStatus.mockResolvedValue(authenticatedIdle());

    sendProjectionMessage(frame, "probe");
    expect(await screen.findByRole("heading", { name: "Advanced Coaching is on" })).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(mocks.start).toHaveBeenCalledTimes(1);
    expect(mocks.stop).not.toHaveBeenCalled();
  });

  it("keeps an active shared projection on a fresh visit without launching or stopping anything", async () => {
    const status = deferred<BrowserStatus>();
    mocks.getStatus
      .mockReset()
      .mockReturnValueOnce(status.promise)
      .mockResolvedValue(activeStatus("reauth_required"));
    renderPage();
    await act(async () => {
      status.resolve(activeStatus("reauth_required"));
    });

    const frame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    sendProjectionMessage(frame, "ready");

    expect(mocks.start).not.toHaveBeenCalled();
    expect(mocks.stop).not.toHaveBeenCalled();
    expect(screen.queryByText("Off")).not.toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);
  });

  it("shows the authenticated idle state without starting or stopping anything", async () => {
    mocks.getStatus.mockResolvedValue(authenticatedIdle());
    renderPage();

    expect(await screen.findByRole("heading", { name: "Advanced Coaching is on" })).toBeInTheDocument();
    expect(screen.getByText(/Advanced Coaching is on for @vitreum_test/i)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Deactivate Advanced Coaching" })).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(mocks.start).not.toHaveBeenCalled();
    expect(mocks.stop).not.toHaveBeenCalled();
  });

  it("shows deactivation progress inside the product shell and confirms sign-out", async () => {
    mocks.getStatus.mockResolvedValue(authenticatedIdle());
    const pendingDisconnect = deferred<BrowserStatus>();
    mocks.disconnect.mockReset().mockReturnValueOnce(pendingDisconnect.promise);
    renderPage();
    await screen.findByRole("heading", { name: "Advanced Coaching is on" });

    fireEvent.click(screen.getByRole("button", { name: "Deactivate Advanced Coaching" }));
    await waitFor(() => {
      expect(mocks.disconnect).toHaveBeenCalledTimes(1);
    });
    expect(screen.getByText("VITREUM")).toBeInTheDocument();
    expect(screen.getByRole("progressbar", { name: "Deactivating Advanced Coaching" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Signing you out of Instagram…" })).toBeInTheDocument();
    expect(screen.getByText(/Deactivating Advanced Coaching for @vitreum_test/i)).toBeInTheDocument();

    await act(async () => {
      pendingDisconnect.resolve(offStatus());
    });
    expect(await screen.findByText(/You’re signed out of Instagram on this device/i)).toBeInTheDocument();
    await waitForActivate();
    expect(screen.queryByRole("button", { name: "Deactivate Advanced Coaching" })).not.toBeInTheDocument();
  });

  it("shows a retryable disconnect failure without clearing the connection", async () => {
    mocks.getStatus.mockResolvedValue(authenticatedIdle());
    mocks.disconnect
      .mockReset()
      .mockRejectedValueOnce(new Error("unavailable"))
      .mockResolvedValueOnce(offStatus());
    renderPage();
    await screen.findByRole("heading", { name: "Advanced Coaching is on" });

    fireEvent.click(screen.getByRole("button", { name: "Deactivate Advanced Coaching" }));
    expect(await screen.findByText("We couldn’t sign you out of Instagram. Please try again.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await waitFor(() => {
      expect(mocks.disconnect).toHaveBeenCalledTimes(2);
    });
    expect(await screen.findByText(/You’re signed out of Instagram on this device/i)).toBeInTheDocument();
  });
});
