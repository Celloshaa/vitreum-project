import { cleanup, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { afterEach, describe, expect, it } from "vitest";

import LegalPage from "./LegalPage";

afterEach(() => {
  cleanup();
});

describe("LegalPage", () => {
  it("publishes the Google data disclosures on the privacy route", () => {
    render(
      <MemoryRouter initialEntries={["/privacy"]}>
        <LegalPage />
      </MemoryRouter>
    );

    expect(screen.getByRole("heading", { name: "Privacy Policy" })).toBeInTheDocument();
    expect(screen.getByText(/stable Google account identifier/)).toBeInTheDocument();
    expect(screen.getByText(/same sign-in flow also requests the limited calendar\.app\.created permission/)).toBeInTheDocument();
    expect(screen.getByText(/does not access your primary calendar or unrelated Google Calendars/)).toBeInTheDocument();
    expect(screen.getByText(/Google Calendar uses only the limited calendar\.app\.created permission requested during normal Google Sign-In/)).toBeInTheDocument();
    expect(screen.getByText(/Google API Services User Data Policy/)).toBeInTheDocument();
    expect(screen.queryByText(/does not currently request Calendar permission during normal sign-in/)).not.toBeInTheDocument();
  });

  it("publishes terms on the terms route", () => {
    render(
      <MemoryRouter initialEntries={["/terms"]}>
        <LegalPage />
      </MemoryRouter>
    );

    expect(screen.getByRole("heading", { name: "Terms of Service" })).toBeInTheDocument();
    expect(screen.getByText(/Third-party services/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Privacy Policy" })).toHaveAttribute("href", "/privacy");
  });
});
