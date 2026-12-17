import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useAppStore } from "@/shared/appStore";

import InstagramCoachingPage from "./InstagramCoachingPage";

const workflowStorageKey = "vitreum:instagram-coaching:workflow";

const mocks = vi.hoisted(() => ({
  viewer: {
    isPending: false,
    isError: false,
    error: null as unknown,
    data: {
      state: "not_started",
      viewerActive: false,
      profileStored: false,
      projectionPath: null as string | null
    }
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
  }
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
  useLogout: () => ({ isPending: false, mutateAsync: vi.fn() })
}));

function renderPage() {
  render(<MemoryRouter><InstagramCoachingPage /></MemoryRouter>);
}

describe("InstagramCoachingPage", () => {
  afterEach(() => {
    cleanup();
    vi.useRealTimers();
  });

  beforeEach(() => {
    useAppStore.getState().coaching.resetWorkflow();
    mocks.viewer.data = {
      state: "not_started",
      viewerActive: false,
      profileStored: false,
      projectionPath: null
    };
    mocks.viewer.isError = false;
    mocks.viewer.error = null;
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
    vi.clearAllMocks();
  });

  it("offers Instagram Coaching activation without inventing a credential form", () => {
    renderPage();

    expect(screen.getByText("Off")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Activate Instagram Coaching" })).toBeInTheDocument();
    expect(screen.getAllByText(/sign in on Instagram once/i).length).toBeGreaterThan(0);
    expect(screen.queryByLabelText(/password|otp|challenge/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/advanced interaction/i)).not.toBeInTheDocument();
  });

  it("shows a full-page preparing state with a top loading line while Vitreum Browser starts", () => {
    mocks.start.isPending = true;
    renderPage();

    expect(screen.getByRole("progressbar", { name: "Preparing Vitreum Browser" })).toBeInTheDocument();
    expect(screen.getByText("Preparing Vitreum Browser…")).toBeInTheDocument();
    expect(screen.getByText(/Opening Instagram for your login/i)).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Activate Instagram Coaching" })).not.toBeInTheDocument();
  });

  it("records activation intent in the shared store and starts the browser", () => {
    renderPage();

    fireEvent.click(screen.getByRole("button", { name: "Activate Instagram Coaching" }));

    expect(useAppStore.getState().coaching.activationPending).toBe(true);
    expect(JSON.parse(window.sessionStorage.getItem(workflowStorageKey) ?? "{}")).toEqual({
      activationPending: true
    });
    expect(mocks.start.mutate).toHaveBeenCalledTimes(1);
  });

  it("renders the Instagram projection without toolbar chrome or session wording", () => {
    mocks.viewer.data = {
      state: "reauth_required",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/vitreum-browser-projection/test-lease"
    };

    renderPage();

    const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;
    expect(frame).toBeInTheDocument();
    expect(frame.getAttribute("src")).toBe("/vitreum-browser-projection/test-lease");
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();
    expect(screen.queryByText("instagram.com")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /close|closing|try again/i })).not.toBeInTheDocument();
    expect(screen.queryByText(/session/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/does not save your Instagram password or verification codes/i)).not.toBeInTheDocument();
    expect(screen.queryByAltText("Interactive Instagram page")).not.toBeInTheDocument();
    expect(screen.queryByLabelText(/password|otp|challenge/i)).not.toBeInTheDocument();
  });

  it("keeps the embedded projection layout-fixed without resizing on visual viewport changes", () => {
    mocks.viewer.data = {
      state: "reauth_required",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/vitreum-browser-projection/test-lease"
    };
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
    mocks.viewer.data = {
      state: "reauth_required",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/vitreum-browser-projection/test-lease"
    };

    renderPage();

    fireEvent.keyDown(window, { key: "Escape" });
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("button", { name: /close/i })).not.toBeInTheDocument();
  });

  it("fails visibly instead of showing a blank viewer when the projection lease is missing", () => {
    mocks.viewer.data = {
      state: "viewer_active",
      viewerActive: true,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByText(/Instagram couldn’t open correctly/i)).toBeInTheDocument();
    expect(screen.getByText(/Press Esc to return/i)).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /close/i })).not.toBeInTheDocument();
  });

  it("shows Instagram verification as an explicit in-progress state without cloning the challenge", () => {
    mocks.viewer.data = {
      state: "challenge_required",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/vitreum-browser-projection/challenge-lease"
    };

    renderPage();

    expect(screen.getByTitle("Instagram sign-in")).toHaveAttribute(
      "src",
      "/vitreum-browser-projection/challenge-lease"
    );
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();
    expect(screen.queryByLabelText(/verification code|otp|challenge/i)).not.toBeInTheDocument();
  });

  it("closes the projection gently after authentication with a top loading line and one stop request", () => {
    vi.useFakeTimers();
    useAppStore.getState().coaching.beginActivation();
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/vitreum-browser-projection/home-lease"
    };

    renderPage();

    const frame = screen.getByTitle("Instagram sign-in");
    expect(frame.getAttribute("src")).toBe("/vitreum-browser-projection/home-lease");
    expect(screen.getByRole("progressbar", { name: "Finishing activation" })).toBeInTheDocument();
    expect(frame).toHaveClass("vitreum-projection-frame", "is-closing");
    expect(screen.getByText("Secured by Vitreum")).toBeInTheDocument();
    expect(screen.queryByText("Instagram Coaching is on")).not.toBeInTheDocument();
    expect(mocks.stop.mutate).not.toHaveBeenCalled();

    act(() => {
      vi.advanceTimersByTime(650);
    });
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);

    act(() => {
      vi.advanceTimersByTime(2000);
    });
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
  });

  it("offers a quiet retry from the keyboard when closing fails", () => {
    mocks.stop.isError = true;
    useAppStore.getState().coaching.beginActivation();
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/vitreum-browser-projection/home-lease"
    };

    renderPage();

    expect(screen.queryByRole("progressbar", { name: "Finishing activation" })).not.toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).not.toHaveClass("is-closing");
    expect(screen.getByText(/couldn’t finish your Instagram login/i)).toBeInTheDocument();

    fireEvent.keyDown(window, { key: "Escape" });
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
  });

  it("shows a gentle Vitreum transition after the browser closes, then returns to the active page automatically", () => {
    vi.useFakeTimers();
    useAppStore.getState().coaching.beginActivation();
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByRole("progressbar", { name: "Finishing activation" })).toBeInTheDocument();
    expect(screen.getByText("Finishing your Instagram login…")).toBeInTheDocument();
    expect(screen.getByText(/Closing the sign-in window and returning to Vitreum/i)).toBeInTheDocument();
    expect(screen.queryByText("Instagram Coaching is on")).not.toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();

    act(() => {
      vi.advanceTimersByTime(650);
    });

    expect(screen.getByRole("heading", { name: "Instagram Coaching is on" })).toBeInTheDocument();
    expect(screen.getByText(/@vitreum_test is ready for Instagram Coaching/i)).toBeInTheDocument();
    expect(screen.getByText(/You’re logged in to Instagram/i)).toBeInTheDocument();
    expect(screen.queryByText(/session/i)).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Continue" })).not.toBeInTheDocument();

    act(() => {
      vi.advanceTimersByTime(3200);
    });

    expect(screen.getByText("On")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Instagram Coaching is on" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Turn off Instagram Coaching" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Activate Instagram Coaching" })).not.toBeInTheDocument();
    expect(useAppStore.getState().coaching.activationPending).toBe(false);
    expect(window.sessionStorage.getItem(workflowStorageKey)).toBeNull();
  });

  it("shows the connected state without starting a second sign-in", () => {
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByRole("heading", { name: "Instagram Coaching is on" })).toBeInTheDocument();
    expect(screen.getByText("Instagram login is active")).toBeInTheDocument();
    expect(screen.getAllByText(/You’re logged in to Instagram/i).length).toBeGreaterThan(0);
    expect(screen.getByText(/login is reused automatically/i)).toBeInTheDocument();
    expect(screen.getByText(/separate from your connected Instagram account/i)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Turn off Instagram Coaching" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Activate Instagram Coaching|Continue in Instagram/i })).not.toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("progressbar", { name: "Finishing activation" })).not.toBeInTheDocument();
    expect(screen.queryByText(/session/i)).not.toBeInTheDocument();
  });

  it("shows a real signing-out process while turning off Instagram Coaching", () => {
    mocks.disconnect.isPending = true;
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByRole("progressbar", { name: "Turning off Instagram Coaching" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Signing you out of Instagram…" })).toBeInTheDocument();
    expect(screen.getByText(/Your Instagram account stays connected to Vitreum/i)).toBeInTheDocument();
  });

  it("starts sign-out from the connected state without deleting the account connection", () => {
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    fireEvent.click(screen.getByRole("button", { name: "Turn off Instagram Coaching" }));

    expect(mocks.disconnect.mutate).toHaveBeenCalledTimes(1);
    expect(screen.getByText(/signs you out of Instagram on this device/i)).toBeInTheDocument();
  });

  it("shows a clear retry state when sign-out fails", () => {
    mocks.disconnect.isError = true;
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByText("We couldn’t sign you out of Instagram. Please try again.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(mocks.disconnect.mutate).toHaveBeenCalledTimes(1);
  });

  it("confirms sign-out and returns to the inactive activation page", () => {
    mocks.disconnect.isSuccess = true;
    mocks.viewer.data = {
      state: "not_started",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByText("You’re signed out of Instagram on this device. Instagram Coaching is off, and your Instagram account stays connected to Vitreum.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Activate Instagram Coaching" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Turn off Instagram Coaching" })).not.toBeInTheDocument();
  });

  it("shows fail-closed state for the wrong Instagram account", () => {
    mocks.viewer.data = {
      state: "wrong_account",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByText("Needs attention")).toBeInTheDocument();
    expect(screen.getByText(/isn’t the Instagram account connected to Vitreum/i)).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
  });
});
