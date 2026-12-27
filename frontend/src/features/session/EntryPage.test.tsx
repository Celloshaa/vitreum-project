import { cleanup, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import EntryPage from "./EntryPage";

const useSession = vi.fn();

vi.mock("@/api/queries", () => ({
  useSession: () => useSession()
}));

afterEach(() => {
  cleanup();
});

describe("EntryPage", () => {
  beforeEach(() => {
    useSession.mockReset();
    window.history.replaceState({}, "", "/");
  });

  it("shows a loading indicator before session state is known", () => {
    useSession.mockReturnValue({ isPending: true, data: undefined, error: null });

    render(<MemoryRouter><EntryPage /></MemoryRouter>);

    expect(screen.getByRole("status")).toHaveTextContent("Loading Vitreum…");
    expect(screen.queryByRole("link", { name: "Continue with Google" })).not.toBeInTheDocument();
    expect(screen.queryByText("Sign in to Vitreum")).not.toBeInTheDocument();
  });

  it("offers the real Google sign-in start route", () => {
    useSession.mockReturnValue({ isPending: false, data: { authenticated: false }, error: null });

    render(<MemoryRouter><EntryPage /></MemoryRouter>);

    const googleLink = screen.getByRole("link", { name: "Continue with Google" });
    expect(googleLink).toHaveAttribute("href", "/api/auth/google/start");
    expect(googleLink.querySelector('svg[aria-hidden="true"]')).not.toBeNull();
    expect(screen.getByRole("link", { name: "Privacy Policy" })).toHaveAttribute("href", "/privacy");
    expect(screen.getByRole("link", { name: "Terms of Service" })).toHaveAttribute("href", "/terms");
    expect(screen.getByText(/Normal sign-in also requests the limited calendar\.app\.created permission/)).toBeInTheDocument();
    expect(screen.getByText(/If you deny Calendar permission, you can still sign in to Vitreum/)).toBeInTheDocument();
    expect(screen.getByText(/does not access your primary or other calendars/)).toBeInTheDocument();
    expect(screen.queryByLabelText("Username")).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Password")).not.toBeInTheDocument();
  });

  it("shows a safe message when Google sign-in is canceled", () => {
    window.history.replaceState({}, "", "/?auth_error=google_denied");
    useSession.mockReturnValue({ isPending: false, data: { authenticated: false }, error: null });

    render(<MemoryRouter><EntryPage /></MemoryRouter>);

    expect(screen.getByRole("alert")).toHaveTextContent("Google sign-in was canceled.");
  });

  it("does not expose provider failure details", () => {
    window.history.replaceState({}, "", "/?auth_error=google_invalid_state");
    useSession.mockReturnValue({ isPending: false, data: { authenticated: false }, error: null });

    render(<MemoryRouter><EntryPage /></MemoryRouter>);

    expect(screen.getByRole("alert")).toHaveTextContent(
      "We couldn’t sign you in with Google. Please try again."
    );
  });
});
