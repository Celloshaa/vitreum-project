import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import AdvancedPage from "./AdvancedPage";

const mocks = vi.hoisted(() => ({
  viewer: {
    isPending: false,
    data: {
      state: "not_started",
      viewerActive: false,
      profileStored: false,
      projectionPath: null as string | null
    }
  },
  start: { mutate: vi.fn(), isPending: false, isError: false },
  stop: { mutate: vi.fn(), isPending: false, isError: false }
}));

vi.mock("@/api/queries", () => ({
  useSession: () => ({ isPending: false, data: { authenticated: true } }),
  useInstagramStatus: () => ({
    isPending: false,
    data: { state: "connected", username: "vitreum_test" }
  }),
  useAdvancedViewerStatus: () => mocks.viewer,
  useStartAdvancedViewer: () => mocks.start,
  useStopAdvancedViewer: () => mocks.stop,
  useLogout: () => ({ isPending: false, mutateAsync: vi.fn() })
}));

function renderPage() {
  render(<MemoryRouter><AdvancedPage /></MemoryRouter>);
}

describe("AdvancedPage", () => {
  afterEach(() => {
    cleanup();
    vi.useRealTimers();
  });

  beforeEach(() => {
    mocks.viewer.data = {
      state: "not_started",
      viewerActive: false,
      profileStored: false,
      projectionPath: null
    };
    mocks.start.isPending = false;
    mocks.start.isError = false;
    mocks.stop.isPending = false;
    mocks.stop.isError = false;
    window.sessionStorage.clear();
    vi.clearAllMocks();
  });

  it("offers Advanced Interaction activation without inventing a credential form", () => {
    renderPage();

    expect(screen.getByText("Ready")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Activate Advanced Interaction" })).toBeInTheDocument();
    expect(screen.getByText(/sign in on Instagram once/i)).toBeInTheDocument();
    expect(screen.queryByLabelText(/password|otp|challenge/i)).not.toBeInTheDocument();
  });

  it("shows a full-page preparing state with a top loading line while Vitreum Browser starts", () => {
    mocks.start.isPending = true;
    renderPage();

    expect(screen.getByRole("progressbar", { name: "Preparing Vitreum Browser" })).toBeInTheDocument();
    expect(screen.getByText("Preparing Vitreum Browser…")).toBeInTheDocument();
    expect(screen.getByText(/Starting the browser and opening Instagram/i)).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Activate Advanced Interaction" })).not.toBeInTheDocument();
  });

  it("records activation intent and starts the browser from the activation button", () => {
    renderPage();

    fireEvent.click(screen.getByRole("button", { name: "Activate Advanced Interaction" }));

    expect(window.sessionStorage.getItem("vitreum:advanced:activation-pending")).toBe("1");
    expect(mocks.start.mutate).toHaveBeenCalledTimes(1);
  });

  it("renders the short-lived real Instagram projection while reauthentication is required", () => {
    mocks.viewer.data = {
      state: "reauth_required",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/advanced-projection/test-lease"
    };

    renderPage();

    const frame = screen.getByTitle("Instagram sign-in") as HTMLIFrameElement;
    expect(frame).toBeInTheDocument();
    expect(frame.getAttribute("src")).toBe("/advanced-projection/test-lease");
    expect(screen.getByRole("button", { name: "Close" })).toBeInTheDocument();
    expect(screen.getByText("instagram.com")).toBeInTheDocument();
    expect(screen.queryByText(/does not save your Instagram password or verification codes/i)).not.toBeInTheDocument();
    expect(screen.queryByAltText("Interactive Instagram page")).not.toBeInTheDocument();
    expect(screen.queryByLabelText(/password|otp|challenge/i)).not.toBeInTheDocument();
  });

  it("keeps the embedded projection layout-fixed without resizing on visual viewport changes", () => {
    mocks.viewer.data = {
      state: "reauth_required",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/advanced-projection/test-lease"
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

  it("fails visibly instead of showing a blank viewer when the projection lease is missing", () => {
    mocks.viewer.data = {
      state: "viewer_active",
      viewerActive: true,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByText(/Instagram couldn’t open correctly/i)).toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Close" })).toBeInTheDocument();
  });

  it("shows Instagram verification as an explicit in-progress state without cloning the challenge", () => {
    mocks.viewer.data = {
      state: "challenge_required",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/advanced-projection/challenge-lease"
    };

    renderPage();

    expect(screen.queryByText(/Instagram needs verification/i)).not.toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).toHaveAttribute(
      "src",
      "/advanced-projection/challenge-lease"
    );
    expect(screen.queryByLabelText(/verification code|otp|challenge/i)).not.toBeInTheDocument();
  });

  it("closes the projection gently after authentication with a top loading line and one stop request", () => {
    vi.useFakeTimers();
    window.sessionStorage.setItem("vitreum:advanced:activation-pending", "1");
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/advanced-projection/home-lease"
    };

    renderPage();

    const frame = screen.getByTitle("Instagram sign-in");
    expect(frame.getAttribute("src")).toBe("/advanced-projection/home-lease");
    expect(screen.getByRole("progressbar", { name: "Finishing activation" })).toBeInTheDocument();
    expect(frame).toHaveClass("vitreum-projection-frame", "is-closing");
    expect(screen.getByText("Finishing activation…")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Closing…" })).toBeDisabled();
    expect(screen.queryByText("You’re all set — Advanced Interaction is active")).not.toBeInTheDocument();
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

  it("restores the projection and offers a retry when closing fails", () => {
    mocks.stop.isError = true;
    window.sessionStorage.setItem("vitreum:advanced:activation-pending", "1");
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: true,
      profileStored: true,
      projectionPath: "/advanced-projection/home-lease"
    };

    renderPage();

    expect(screen.queryByRole("progressbar", { name: "Finishing activation" })).not.toBeInTheDocument();
    expect(screen.getByTitle("Instagram sign-in")).not.toHaveClass("is-closing");
    expect(screen.getByText(/couldn’t continue the Instagram session/i)).toBeInTheDocument();
    const retry = screen.getByRole("button", { name: "Try again" });
    expect(retry).toBeEnabled();

    fireEvent.click(retry);
    expect(mocks.stop.mutate).toHaveBeenCalledTimes(1);
  });

  it("shows a top loading line after the browser closes, then hands off calmly to the Active page", () => {
    vi.useFakeTimers();
    window.sessionStorage.setItem("vitreum:advanced:activation-pending", "1");
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByRole("progressbar", { name: "Finishing activation" })).toBeInTheDocument();
    expect(screen.getByText("Finishing activation…")).toBeInTheDocument();
    expect(screen.getByText(/Closing the sign-in window/i)).toBeInTheDocument();
    expect(screen.queryByText("You’re all set — Advanced Interaction is active")).not.toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();

    act(() => {
      vi.advanceTimersByTime(650);
    });

    expect(screen.getByText("You’re all set — Advanced Interaction is active")).toBeInTheDocument();
    expect(screen.getByText(/@vitreum_test is connected and ready/i)).toBeInTheDocument();
    expect(screen.getByText(/sign-in is saved/i)).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Continue" }));

    expect(screen.getByText("Active")).toBeInTheDocument();
    expect(screen.getByText(/Advanced Interaction is already active for @vitreum_test/i)).toBeInTheDocument();
    expect(screen.getAllByText(/already connected/i).length).toBeGreaterThan(0);
    expect(screen.queryByText("You’re all set — Advanced Interaction is active")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Activate Advanced Interaction" })).not.toBeInTheDocument();
    expect(window.sessionStorage.getItem("vitreum:advanced:activation-pending")).toBeNull();
  });

  it("shows an already-connected state without starting a second sign-in", () => {
    mocks.viewer.data = {
      state: "authenticated",
      viewerActive: false,
      profileStored: true,
      projectionPath: null
    };

    renderPage();

    expect(screen.getByRole("heading", { name: "Already connected" })).toBeInTheDocument();
    expect(screen.getByText("Instagram already connected")).toBeInTheDocument();
    expect(screen.getByText(/You’re already connected/i)).toBeInTheDocument();
    expect(screen.getByText(/reused automatically/i)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Activate Advanced Interaction|Continue in Instagram/i })).not.toBeInTheDocument();
    expect(screen.queryByTitle("Instagram sign-in")).not.toBeInTheDocument();
    expect(screen.queryByRole("progressbar", { name: "Finishing activation" })).not.toBeInTheDocument();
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
