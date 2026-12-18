import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import AdvancedCoachingPage from "./AdvancedCoachingPage";

const testProjectionPath = "/vitreum-browser-projection/test-lease";

const mocks = vi.hoisted(() => ({
  viewer: {
    isPending: false,
    isError: false,
    error: null as unknown,
    refetch: vi.fn(),
    data: {
      state: "not_started",
      viewerActive: false,
      profileStored: false,
      projectionPath: null as string | null
    } as {
      state: string;
      viewerActive: boolean;
      profileStored: boolean;
      projectionPath: string | null;
    } | null
  },
  start: { mutate: vi.fn(), isPending: false, isError: false, error: null as unknown },
  stop: { mutate: vi.fn(), isPending: false, isError: false, error: null as unknown },
  disconnect: {
    mutate: vi.fn(),
    reset: vi.fn(),
    isPending: false,
    isError: false,
    isSuccess: false,
    error: null as unknown
  },
  visibility: {
    mutateAsync: vi.fn(),
    isPending: false,
    isError: false,
    error: null as unknown
  },
  notifyVisibility: vi.fn()
}));

vi.mock("@/api/queries", () => ({
  useSession: () => ({ isPending: false, data: { authenticated: true } }),
  useInstagramStatus: () => ({
    isPending: false,
    data: { state: "connected", username: "vitreum_test" }
  }),
  useVitreumBrowserStatus: () => mocks.viewer,
  useStartVitreumBrowser: () => mocks.start,
  useStopVitreumBrowser: () => mocks.stop,
  useDisconnectVitreumBrowser: () => mocks.disconnect,
  useSetVitreumBrowserVisibility: () => mocks.visibility,
  useLogout: () => ({ isPending: false, mutateAsync: vi.fn() })
}));

vi.mock("@/api/vitreumBrowser", () => ({
  notifyVitreumBrowserVisibility: mocks.notifyVisibility
}));

function renderPage() {
  render(<MemoryRouter><AdvancedCoachingPage /></MemoryRouter>);
}

function setViewerData(
  state: string,
  viewerActive: boolean,
  projectionPath: string | null,
  profileStored = true
) {
  mocks.viewer.data = { state, viewerActive, profileStored, projectionPath };
}

function setUpActiveProjection(state = "reauth_required") {
  setViewerData(state, true, testProjectionPath);
}

function renderAuthenticatedClosing() {
  setViewerData("authenticated", true, "/vitreum-browser-projection/home-lease");
  renderPage();
  return screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;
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

function setDocumentVisibility(value: DocumentVisibilityState) {
  Object.defineProperty(document, "visibilityState", {
    configurable: true,
    get: () => value
  });
}

async function expectRecoveryLoadingAfterProjectionError() {
  setUpActiveProjection();
  renderPage();
  const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;
  sendProjectionMessage(frame, "ready");
  expect(screen.queryByText("Loading…")).not.toBeInTheDocument();
  sendProjectionMessage(frame, "error");
  await waitFor(() => {
    expect(mocks.viewer.refetch).toHaveBeenCalledTimes(1);
  });
  expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
  expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  expect(screen.getByTitle("Instagram sign-in")).toBeInTheDocument();
}

const originalVisibilityState = Object.getOwnPropertyDescriptor(document, "visibilityState");

describe("AdvancedCoachingPage", () => {
  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.restoreAllMocks();
    if (originalVisibilityState) {
      Object.defineProperty(document, "visibilityState", originalVisibilityState);
    } else {
      Reflect.deleteProperty(document, "visibilityState");
    }
  });

  beforeEach(() => {
    setViewerData("not_started", false, null, false);
    mocks.viewer.isPending = false;
    mocks.viewer.isError = false;
    mocks.viewer.error = null;
    mocks.viewer.refetch.mockReset();
    mocks.viewer.refetch.mockImplementation(async () => ({ data: mocks.viewer.data }));
    mocks.start.isPending = false;
    mocks.start.isError = false;
    mocks.start.error = null;
    mocks.stop.isPending = false;
    mocks.stop.isError = false;
    mocks.stop.error = null;
    mocks.disconnect.isPending = false;
    mocks.disconnect.isError = false;
    mocks.disconnect.isSuccess = false;
    mocks.disconnect.error = null;
    mocks.visibility.mutateAsync.mockReset();
    mocks.visibility.mutateAsync.mockResolvedValue({
      state: "reauth_required",
      viewerActive: true,
      profileStored: true,
      projectionPath: testProjectionPath
    });
    mocks.notifyVisibility.mockReset();
    setDocumentVisibility("visible");
    vi.clearAllMocks();
  });

  it("offers Advanced Coaching activation without inventing a credential form", () => {
    renderPage();

    expect(screen.getByText("Off")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Activate Advanced Coaching" })).toBeInTheDocument();
    expect(screen.getAllByText(/sign in on Instagram once/i).length).toBeGreaterThan(0);
    expect(screen.queryByLabelText(/password|otp|challenge/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/advanced interaction/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/instagram coaching/i)).not.toBeInTheDocument();
  });

  it("shows only a generic loading state while Instagram starts", () => {
    mocks.start.isPending = true;
    renderPage();

    expect(screen.getByRole("progressbar", { name: "Loading Instagram" })).toBeInTheDocument();
    expect(screen.getByText("Loading…")).toBeInTheDocument();
    expect(screen.queryByText(/preparing|vitreum browser|launch|opening instagram/i)).not.toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Activate Advanced Coaching" })).not.toBeInTheDocument();
  });

  it("resets the disconnect state and starts the browser from the activation action", () => {
    renderPage();

    fireEvent.click(screen.getByRole("button", { name: "Activate Advanced Coaching" }));

    expect(mocks.disconnect.reset).toHaveBeenCalledTimes(1);
    expect(mocks.start.mutate).toHaveBeenCalledTimes(1);
  });

  it("covers the projection with one generic loading indicator until the viewer reports native readiness", () => {
    setUpActiveProjection();

    renderPage();

    const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;
    expect(frame.getAttribute("src")).toBe(testProjectionPath);
    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
    expect(screen.queryByText(/preparing|vitreum browser|launch|opening instagram/i)).not.toBeInTheDocument();
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();
    expect(screen.queryByText("instagram.com")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /close|closing|try again/i })).not.toBeInTheDocument();
    expect(screen.queryByText(/session/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/does not save your Instagram password or verification codes/i)).not.toBeInTheDocument();
    expect(screen.queryByAltText("Interactive Instagram page")).not.toBeInTheDocument();
    expect(screen.queryByLabelText(/password|otp|challenge/i)).not.toBeInTheDocument();

    sendProjectionMessage(frame, "ready");

    expect(screen.queryByText("Loading…")).not.toBeInTheDocument();
    expect(screen.queryByText(/preparing|vitreum browser|launch/i)).not.toBeInTheDocument();
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();
  });

  it("keeps the projection loading without an invented readiness deadline", () => {
    vi.useFakeTimers();
    setUpActiveProjection();
    renderPage();

    act(() => {
      vi.advanceTimersByTime(120000);
    });

    expect(screen.getByText("Loading…")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).toBeInTheDocument();
  });

  it("accepts readiness only from the same-origin projection document", () => {
    setUpActiveProjection();

    renderPage();
    const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;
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

  it("keeps the full-height projected page clean with the Vitreum footer appended after it", () => {
    setUpActiveProjection();

    renderPage();
    const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;
    sendProjectionMessage(frame, "ready");

    const container = frame.closest(".fixed") as HTMLElement;
    expect(container).toHaveClass("fixed", "inset-0", "overflow-y-auto", "overflow-x-hidden", "bg-white");
    expect(container).not.toHaveClass("overflow-hidden");
    expect(frame).toHaveClass("h-dvh", "w-full", "shrink-0", "border-0");
    const footer = screen.getByText("Secured by Vitreum").closest("footer") as HTMLElement;
    expect(footer).toHaveClass("w-full", "shrink-0", "bg-white");
    expect(footer.className).not.toMatch(/\babsolute\b|\bfixed\b/);
    expect(container.firstElementChild).toBe(frame);
    expect(frame.compareDocumentPosition(footer) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("recovers a transient viewer failure with loading instead of a dead-end error", async () => {
    await expectRecoveryLoadingAfterProjectionError();
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();

    fireEvent.keyDown(window, { key: "Escape" });
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
  });

  it("suppresses a viewer disconnect when backend status reports completed activation", async () => {
    setUpActiveProjection();
    mocks.viewer.refetch.mockResolvedValue({
      data: { state: "authenticated", viewerActive: false, profileStored: true, projectionPath: null }
    });
    renderPage();
    const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;

    sendProjectionMessage(frame, "error");

    await waitFor(() => {
      expect(mocks.viewer.refetch).toHaveBeenCalledTimes(1);
    });
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).toBeInTheDocument();
  });

  it("keeps loading for recovery even when the authoritative status check fails", async () => {
    mocks.viewer.refetch.mockRejectedValue(new Error("unavailable"));
    await expectRecoveryLoadingAfterProjectionError();
  });

  it("notifies hidden visibility while active and restores the same live projection when visible", async () => {
    setUpActiveProjection("challenge_required");
    renderPage();

    setDocumentVisibility("hidden");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await waitFor(() => {
      expect(mocks.visibility.mutateAsync).toHaveBeenCalledWith("hidden");
    });
    expect(mocks.viewer.refetch).not.toHaveBeenCalled();

    setDocumentVisibility("visible");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await waitFor(() => {
      expect(mocks.visibility.mutateAsync).toHaveBeenCalledWith("visible");
    });
    expect(mocks.visibility.mutateAsync.mock.calls.map((call: unknown[]) => call[0])).toEqual([
      "hidden",
      "visible"
    ]);
    expect(mocks.start.mutate).not.toHaveBeenCalled();
    expect(screen.getByTitle("Instagram sign-in")).toHaveAttribute("src", testProjectionPath);
  });

  it("orders a quick visible return after the pending hidden notification", async () => {
    setUpActiveProjection("challenge_required");
    const calls: string[] = [];
    let resolveHidden: ((value: unknown) => void) | undefined;
    mocks.visibility.mutateAsync.mockImplementation((value: string) => {
      calls.push(value);
      if (value === "hidden") {
        return new Promise((resolve) => {
          resolveHidden = resolve;
        });
      }
      return Promise.resolve({
        state: "challenge_required",
        viewerActive: true,
        profileStored: true,
        projectionPath: testProjectionPath
      });
    });
    renderPage();

    setDocumentVisibility("hidden");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    setDocumentVisibility("visible");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });

    await waitFor(() => {
      expect(calls).toEqual(["hidden"]);
    });
    await act(async () => {
      resolveHidden?.({
        state: "challenge_required",
        viewerActive: true,
        profileStored: true,
        projectionPath: testProjectionPath
      });
    });
    await waitFor(() => {
      expect(calls).toEqual(["hidden", "visible"]);
    });
    expect(mocks.start.mutate).not.toHaveBeenCalled();
  });

  it("does not launch another browser when returning after the hidden hold stopped the viewer", async () => {
    setUpActiveProjection("reauth_required");
    mocks.visibility.mutateAsync.mockResolvedValue({
      state: "closed",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    });
    renderPage();

    setDocumentVisibility("hidden");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    setDocumentVisibility("visible");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });

    await waitFor(() => {
      expect(mocks.visibility.mutateAsync).toHaveBeenCalledWith("visible");
    });
    expect(mocks.start.mutate).not.toHaveBeenCalled();
  });

  it("keeps the live projection mounted while returning to the tab without a restoring overlay", async () => {
    setUpActiveProjection("challenge_required");
    let resolveVisible: ((value: unknown) => void) | undefined;
    mocks.visibility.mutateAsync.mockImplementation((value: string) => {
      if (value === "hidden") {
        return Promise.resolve({
          state: "challenge_required",
          viewerActive: true,
          profileStored: true,
          projectionPath: testProjectionPath
        });
      }
      return new Promise((resolve) => {
        resolveVisible = resolve;
      });
    });
    renderPage();

    setDocumentVisibility("hidden");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    setDocumentVisibility("visible");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });

    await waitFor(() => {
      expect(mocks.visibility.mutateAsync).toHaveBeenCalledWith("visible");
    });
    expect(screen.getByTitle("Instagram sign-in")).toHaveAttribute("src", testProjectionPath);
    expect(screen.queryByRole("progressbar", { name: "Loading Instagram" })).not.toBeInTheDocument();

    await act(async () => {
      resolveVisible?.({
        state: "challenge_required",
        viewerActive: true,
        profileStored: true,
        projectionPath: testProjectionPath
      });
    });
    expect(screen.getByTitle("Instagram sign-in")).toHaveAttribute("src", testProjectionPath);
  });

  it("does not track browser visibility or page leave while no browser is active", () => {
    renderPage();

    setDocumentVisibility("hidden");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    setDocumentVisibility("visible");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
      window.dispatchEvent(new Event("pagehide"));
    });

    expect(mocks.notifyVisibility).not.toHaveBeenCalled();
    expect(mocks.visibility.mutateAsync).not.toHaveBeenCalled();
    expect(mocks.start.mutate).not.toHaveBeenCalled();
  });

  it("notifies closed when the page is left while a projection is active", () => {
    setUpActiveProjection("challenge_required");
    renderPage();

    act(() => {
      window.dispatchEvent(new Event("pagehide"));
    });

    expect(mocks.notifyVisibility).toHaveBeenCalledWith("closed");
  });

  it("notifies closed when the page is left while the browser is still starting", () => {
    mocks.start.isPending = true;
    renderPage();

    act(() => {
      window.dispatchEvent(new Event("pagehide"));
    });

    expect(mocks.notifyVisibility).toHaveBeenCalledWith("closed");
  });

  it("keeps activation available after a transient status check error", () => {
    mocks.viewer.data = null;
    mocks.viewer.isError = true;
    mocks.viewer.error = new Error("status unavailable");
    renderPage();

    expect(screen.getByRole("alert")).toHaveTextContent("We couldn’t check Advanced Coaching right now");
    const activate = screen.getByRole("button", { name: "Activate Advanced Coaching" });
    expect(activate).toBeEnabled();
    fireEvent.click(activate);
    expect(mocks.start.mutate).toHaveBeenCalledTimes(1);
  });

  it("keeps the closing projection visible when teardown reports a disconnect", () => {
    const frame = renderAuthenticatedClosing();
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
    sendProjectionMessage(frame, "ready");
    sendProjectionMessage(frame, "error");

    expect(screen.getByTitle("Instagram sign-in")).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.getByRole("progressbar", { name: "Finishing activation" })).toBeInTheDocument();
  });

  it("keeps the embedded projection layout-fixed without resizing on visual viewport changes", () => {
    setUpActiveProjection();
    const visualViewport = { addEventListener: vi.fn(), removeEventListener: vi.fn() };
    const original = Object.getOwnPropertyDescriptor(window, "visualViewport");
    Object.defineProperty(window, "visualViewport", { configurable: true, value: visualViewport });
    try {
      renderPage();

      const frame = screen.getByTitle("Instagram sign-in");
      const container = frame.closest(".fixed");
      expect(container).toHaveClass("fixed", "inset-0");
      expect(container).not.toHaveClass("h-dvh");
      expect((container as HTMLElement).style.height).toBe("");
      expect(visualViewport.addEventListener).not.toHaveBeenCalled();
    } finally {
      if (original) Object.defineProperty(window, "visualViewport", original);
      else Reflect.deleteProperty(window, "visualViewport");
    }
  });

  it("returns from the projection with Escape without showing a close button", () => {
    setUpActiveProjection();

    renderPage();

    fireEvent.keyDown(window, { key: "Escape" });
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("button", { name: /close/i })).not.toBeInTheDocument();
  });

  it("returns from the projection when the native viewer shortcut reports dismiss", () => {
    setUpActiveProjection();
    renderPage();
    const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;

    sendProjectionMessage(frame, "dismiss");

    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
  });

  it("refreshes authoritative status only from native viewer probes", () => {
    setUpActiveProjection();
    renderPage();
    const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;

    sendProjectionMessage(frame, "probe");

    expect(mocks.viewer.refetch).toHaveBeenCalledTimes(1);
  });

  it("keeps a loading state instead of a dead-end error when the projection path is missing", () => {
    setViewerData("viewer_active", true, null);

    renderPage();

    expect(screen.getByText("Loading…").closest('[aria-busy="true"]')).not.toBeNull();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(screen.queryByText(/Press Esc to return/i)).not.toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /close/i })).not.toBeInTheDocument();
  });

  it("shows Instagram verification as an explicit in-progress state without cloning the challenge", () => {
    setUpActiveProjection("challenge_required");

    renderPage();

    expect(screen.getByTitle("Instagram sign-in")).toHaveAttribute(
      "src",
      testProjectionPath
    );
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();
    expect(screen.queryByLabelText(/verification code|otp|challenge/i)).not.toBeInTheDocument();
  });

  it("closes the projection immediately after authentication with a top loading line and one stop request", () => {
    renderAuthenticatedClosing();

    expect(screen.getByTitle("Instagram sign-in")).toHaveAttribute("src", "/vitreum-browser-projection/home-lease");
    expect(screen.getByRole("progressbar", { name: "Finishing activation" })).toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).toHaveClass("vitreum-projection-frame", "is-closing");
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();
    expect(screen.queryByText("Advanced Coaching is on")).not.toBeInTheDocument();
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
  });

  it("offers a quiet retry from the keyboard when closing fails", () => {
    mocks.stop.isError = true;
    setViewerData("authenticated", true, "/vitreum-browser-projection/home-lease");

    renderPage();

    expect(mocks.stop.mutate).not.toHaveBeenCalled();
    expect(screen.queryByRole("progressbar", { name: "Finishing activation" })).not.toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).not.toHaveClass("is-closing");
    expect(screen.getByText(/couldn’t finish activating Advanced Coaching/i)).toBeInTheDocument();

    fireEvent.keyDown(window, { key: "Escape" });
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
  });

  it("returns to the active page immediately when backend reports the browser closed", () => {
    setViewerData("authenticated", false, null);

    renderPage();

    expect(screen.queryByRole("progressbar", { name: "Finishing activation" })).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Advanced Coaching is on" })).toBeInTheDocument();
    expect(screen.getByText(/Advanced Coaching is on for @vitreum_test\. You’re logged in to Instagram and don’t need to sign in again\./i)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Deactivate Advanced Coaching" })).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByText(/session/i)).not.toBeInTheDocument();
  });

  it("shows the connected state without starting a second sign-in", () => {
    setViewerData("authenticated", false, null);

    renderPage();

    expect(screen.getByRole("heading", { name: "Advanced Coaching is on" })).toBeInTheDocument();
    expect(screen.getByText("Instagram login is active")).toBeInTheDocument();
    expect(screen.getAllByText(/You’re logged in to Instagram/i).length).toBeGreaterThan(0);
    expect(screen.getByText(/login is reused automatically/i)).toBeInTheDocument();
    expect(screen.getByText(/separate from your connected Instagram account/i)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Deactivate Advanced Coaching" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^(Activate Advanced Coaching|Continue in Instagram)/i })).not.toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
  });

  it("shows a real signing-out process while deactivating Advanced Coaching", () => {
    mocks.disconnect.isPending = true;
    setViewerData("authenticated", false, null);

    renderPage();

    expect(screen.getByRole("progressbar", { name: "Deactivating Advanced Coaching" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Signing you out of Instagram…" })).toBeInTheDocument();
    expect(screen.getByText(/Deactivating Advanced Coaching for @vitreum_test/i)).toBeInTheDocument();
    expect(screen.getByText(/Your Instagram account stays connected to Vitreum/i)).toBeInTheDocument();
  });

  it("starts sign-out from the connected state without deleting the account connection", () => {
    setViewerData("authenticated", false, null);

    renderPage();

    fireEvent.click(screen.getByRole("button", { name: "Deactivate Advanced Coaching" }));

    expect(mocks.disconnect.mutate).toHaveBeenCalledTimes(1);
    expect(screen.getByText(/Deactivating Advanced Coaching signs you out of Instagram on this device/i)).toBeInTheDocument();
  });

  it("shows a clear retry state when sign-out fails", () => {
    mocks.disconnect.isError = true;
    setViewerData("authenticated", false, null);

    renderPage();

    expect(screen.getByText("We couldn’t sign you out of Instagram. Please try again.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(mocks.disconnect.mutate).toHaveBeenCalledTimes(1);
  });

  it("confirms sign-out and returns to the inactive activation page", () => {
    mocks.disconnect.isSuccess = true;
    setViewerData("not_started", false, null);

    renderPage();

    expect(screen.getByText("You’re signed out of Instagram on this device. Advanced Coaching is off, and your Instagram account stays connected to Vitreum.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Activate Advanced Coaching" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Deactivate Advanced Coaching" })).not.toBeInTheDocument();
  });

  it("shows fail-closed state for the wrong Instagram account", () => {
    setViewerData("wrong_account", false, null);

    renderPage();

    expect(screen.getByText("Needs attention")).toBeInTheDocument();
    expect(screen.getByText(/isn’t the Instagram account connected to Vitreum/i)).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
  });
});
