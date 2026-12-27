import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AppError } from "@/api/errors";

import { AdvancedCoachingProvider } from "./AdvancedCoachingCoordinator";
import AdvancedCoachingPage from "./AdvancedCoachingPage";

const testProjectionPath = "/vitreum-browser-projection/test-lease";
const resumedProjectionPath = "/vitreum-browser-projection/resumed-lease";
const uncheckedMessage = "وضعیت حساب Advanced هنوز بررسی نشده است؛ لطفاً بررسی کنید یا وارد شوید.";
const inactiveMessage = "Advanced غیرفعال است؛ برای استفاده دوباره آن را فعال کنید.";
const mismatchMessage = "حساب Advanced با حساب متصل به Vitreum یکسان نیست. برای فعال شدن Advanced با همان حساب متصل وارد شوید، یا در بخش اتصال حساب، حساب فعلی را غیرفعال و همین حساب را وصل کنید.";

type BrowserStatus = {
  state: string;
  viewerActive: boolean;
  profileStored: boolean;
  projectionPath: string | null;
  advancedState: string;
  message: string | null;
  active: boolean;
  hasProfile: boolean;
  displayName: string | null;
};

function offStatus(state = "not_started"): BrowserStatus {
  return {
    state,
    viewerActive: false,
    profileStored: true,
    projectionPath: null,
    advancedState: "unchecked",
    message: uncheckedMessage,
    active: false,
    hasProfile: false,
    displayName: null
  };
}

function activeStatus(state = "reauth_required", projectionPath = testProjectionPath): BrowserStatus {
  return {
    state,
    viewerActive: true,
    profileStored: true,
    projectionPath,
    advancedState: "unchecked",
    message: uncheckedMessage,
    active: false,
    hasProfile: false,
    displayName: null
  };
}

function authenticatedIdle(): BrowserStatus {
  return {
    state: "authenticated",
    viewerActive: false,
    profileStored: true,
    projectionPath: null,
    advancedState: "active",
    message: null,
    active: true,
    hasProfile: true,
    displayName: "vitreum_test"
  };
}

function authenticatedClosing(): BrowserStatus {
  return {
    ...authenticatedIdle(),
    state: "authenticated",
    viewerActive: true,
    projectionPath: testProjectionPath
  };
}

function inactiveProfileStatus(): BrowserStatus {
  return {
    ...authenticatedIdle(),
    advancedState: "inactive",
    message: inactiveMessage,
    active: false
  };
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
      | { state?: string; username?: string; message?: string | null }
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
  checkVitreumBrowserStatus: mocks.getStatus,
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

async function activateViewToProjection(state = "reauth_required", projectionPath = testProjectionPath) {
  const start = deferred<BrowserStatus>();
  mocks.start.mockReturnValueOnce(start.promise);
  const view = renderPage();
  fireEvent.click(await waitForActivate());
  await waitFor(() => {
    expect(mocks.start).toHaveBeenCalledTimes(1);
  });
  await act(async () => {
    start.resolve(activeStatus(state, projectionPath));
  });
  const frame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
  return { view, frame };
}

async function activateToProjection(state = "reauth_required", projectionPath = testProjectionPath) {
  return (await activateViewToProjection(state, projectionPath)).frame;
}

async function renderActiveProjection(state = "challenge_required") {
  const status = deferred<BrowserStatus>();
  mocks.getStatus.mockReset().mockReturnValueOnce(status.promise).mockResolvedValue(activeStatus(state));
  renderPage();
  await act(async () => {
    status.resolve(activeStatus(state));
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

  it("starts from Activate and shows the fullscreen loading preview without the product shell until ready", async () => {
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
    expect(screen.queryByText("VITREUM")).not.toBeInTheDocument();
    expect(screen.queryByRole("progressbar")).not.toBeInTheDocument();
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();
    expect(screen.getByLabelText("Loading").closest('[aria-busy="true"]')).not.toBeNull();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Activate Advanced Coaching" })).not.toBeInTheDocument();

    await act(async () => {
      pendingStart.resolve(activeStatus());
    });
    const frame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    expect(frame).toHaveAttribute("src", testProjectionPath);
    expect(frame).toHaveClass("vitreum-projection-frame", "h-full", "w-full", "border-0", "bg-white", "invisible");
    expect(screen.queryByText("VITREUM")).not.toBeInTheDocument();
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();
    const container = frame.parentElement as HTMLElement;
    expect(container).toHaveClass("fixed", "inset-0", "z-50", "overflow-hidden", "bg-white");

    sendProjectionMessage(frame, "ready");
    expect(screen.queryByRole("status", { name: "Loading" })).not.toBeInTheDocument();
    expect(frame).not.toHaveClass("invisible");
    expect(screen.queryByText("Secured by Vitreum")).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Activate Advanced Coaching" })).not.toBeInTheDocument();
  });

  it("accepts preview readiness only from the same-origin projection document", async () => {
    const frame = await activateToProjection();
    const loadingIndicator = () => screen.queryByRole("status", { name: "Loading" });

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
    const frame = await renderActiveProjection();
    expect(frame).toHaveAttribute("src", testProjectionPath);
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();
    expect(mocks.getStatus).toHaveBeenCalledTimes(1);
    expect(mocks.start).not.toHaveBeenCalled();
    expect(mocks.stop).not.toHaveBeenCalled();

    sendProjectionMessage(frame, "ready");
    expect(screen.queryByRole("status", { name: "Loading" })).not.toBeInTheDocument();
    expect(frame).not.toHaveClass("invisible");
    expect(screen.queryByRole("heading", { name: "Activate Advanced Coaching" })).not.toBeInTheDocument();
    expect(screen.queryByText("In progress")).not.toBeInTheDocument();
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
    const frame = await renderActiveProjection();
    await escapeToActivate(frame);
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(mocks.start).not.toHaveBeenCalled();
    expect(mocks.getStatus).toHaveBeenCalledTimes(1);
  });

  it("silently restarts inside the same visit after expiry without showing Off or a closed message", async () => {
    const restart = deferred<BrowserStatus>();
    const firstFrame = await activateToProjection();
    sendProjectionMessage(firstFrame, "ready");

    mocks.getStatus.mockResolvedValue(offStatus("closed"));
    mocks.start.mockReturnValueOnce(restart.promise);
    sendProjectionMessage(firstFrame, "probe");
    await waitFor(() => {
      expect(mocks.start).toHaveBeenCalledTimes(2);
    });
    expect(mocks.getStatus.mock.invocationCallOrder[2]).toBeLessThan(
      mocks.start.mock.invocationCallOrder[1] ?? Number.POSITIVE_INFINITY
    );
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByText("Off")).not.toBeInTheDocument();
    expect(screen.queryByText(/activation window is closed/i)).not.toBeInTheDocument();

    await act(async () => {
      restart.resolve(activeStatus("viewer_active", resumedProjectionPath));
    });
    const resumedFrame = (await screen.findByTitle("Instagram sign-in")) as HTMLIFrameElement;
    expect(resumedFrame).toHaveAttribute("src", resumedProjectionPath);
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();
    sendProjectionMessage(resumedFrame, "ready");
    expect(screen.queryByRole("status", { name: "Loading" })).not.toBeInTheDocument();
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
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();

    fireEvent.keyDown(window, { key: "Escape" });
    await act(async () => {});
    expect(mocks.stop).not.toHaveBeenCalled();
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();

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

  it("keeps the shared projection alive when the page unmounts", async () => {
    const { view, frame } = await activateViewToProjection();
    sendProjectionMessage(frame, "ready");
    const statusCalls = mocks.getStatus.mock.calls.length;

    view.unmount();
    await act(async () => {});

    expect(mocks.stop).not.toHaveBeenCalled();
    expect(mocks.start).toHaveBeenCalledTimes(1);
    expect(mocks.getStatus).toHaveBeenCalledTimes(statusCalls);
  });

  it("ignores Instagram connection changes and stops immediately on session loss", async () => {
    const { view, frame } = await activateViewToProjection();
    sendProjectionMessage(frame, "ready");
    mocks.instagram = {
      isPending: false,
      isError: false,
      data: { state: "disconnected", message: "حساب متصل اینستاگرام غیرفعال شده است. برای مدیریت دایرکت و پیام‌ها دوباره وصل کنید." }
    };
    view.rerender(<PageTree />);
    await act(async () => {});
    expect(mocks.stop).not.toHaveBeenCalled();
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);

    mocks.session = { isPending: false, data: { authenticated: false } };
    view.rerender(<PageTree />);
    await screen.findByText("Entry");
    expect(mocks.stop).toHaveBeenCalledTimes(1);
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
  });

  it("auto-closes after authentication and keeps the closing projection clean", async () => {
    const frame = await activateToProjection();
    sendProjectionMessage(frame, "ready");
    const stop = deferred<BrowserStatus>();
    mocks.stop.mockReset().mockReturnValueOnce(stop.promise);
    mocks.getStatus.mockResolvedValue(authenticatedClosing());

    sendProjectionMessage(frame, "probe");
    await waitFor(() => {
      expect(mocks.stop).toHaveBeenCalledTimes(1);
    });
    expect(await screen.findByRole("status", { name: "Loading" })).toBeInTheDocument();
    expect(frame).toHaveClass("vitreum-projection-frame", "invisible");
    expect(screen.queryByRole("progressbar")).not.toBeInTheDocument();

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
      state: "not_started",
      viewerActive: false,
      profileStored: true,
      projectionPath: null,
      advancedState: "mismatch",
      message: mismatchMessage,
      active: false,
      hasProfile: true,
      displayName: "browser_account"
    });
    renderPage();

    expect(await screen.findByText("Needs attention")).toBeInTheDocument();
    expect(screen.getByText(mismatchMessage)).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Sign in with matching account" })).toBeEnabled();
    expect(mocks.start).not.toHaveBeenCalled();
  });

  it("closes the embedded projection on Escape and viewer dismiss", async () => {
    const { view: firstView, frame: firstFrame } = await activateViewToProjection();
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
    expect(screen.queryByText("VITREUM")).not.toBeInTheDocument();
    expect(screen.queryByRole("status", { name: "Loading" })).not.toBeInTheDocument();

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
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(mocks.start).toHaveBeenCalledTimes(1);

    sendProjectionMessage(frame, "ready");
    expect(screen.queryByRole("status", { name: "Loading" })).not.toBeInTheDocument();
  });

  it("shows an inline retry inside the preview when status cannot confirm a projection error", async () => {
    const frame = await activateToProjection();
    sendProjectionMessage(frame, "ready");
    mocks.getStatus.mockRejectedValueOnce(new Error("backend unavailable"));

    sendProjectionMessage(frame, "error");
    const alert = await screen.findByRole("alert");
    expect(alert).toHaveTextContent("We couldn’t check Advanced Coaching right now. Please try again.");
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);
    expect(screen.queryByRole("status", { name: "Loading" })).not.toBeInTheDocument();

    mocks.getStatus.mockResolvedValueOnce(activeStatus("reauth_required"));
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await waitFor(() => {
      expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    });
    expect(screen.getByTitle("Instagram sign-in")).toBe(frame);
    expect(screen.getByRole("status", { name: "Loading" })).toBeInTheDocument();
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
    const frame = await renderActiveProjection("reauth_required");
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

  it("shows deactivation progress inside the product shell without claiming Instagram sign-out", async () => {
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
    expect(screen.getByRole("heading", { name: "Deactivating Advanced Coaching…" })).toBeInTheDocument();
    expect(screen.getByText(/Turning off Advanced Coaching for @vitreum_test/i)).toBeInTheDocument();

    await act(async () => {
      pendingDisconnect.resolve(inactiveProfileStatus());
    });
    expect(await screen.findByText(/Advanced Coaching is off/i)).toBeInTheDocument();
    expect(screen.getByText(inactiveMessage)).toBeInTheDocument();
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
    expect(await screen.findByText("We couldn’t turn off Advanced Coaching. Please try again.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    await waitFor(() => {
      expect(mocks.disconnect).toHaveBeenCalledTimes(2);
    });
    expect(await screen.findByText(/Advanced Coaching is off/i)).toBeInTheDocument();
  });
});
