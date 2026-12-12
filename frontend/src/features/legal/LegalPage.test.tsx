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
    expect(screen.getByText(/does not currently request Calendar permission during normal sign-in/)).toBeInTheDocument();
    expect(screen.getByText(/calendar\.app\.created permission/)).toBeInTheDocument();
    expect(screen.getByText(/Google API Services User Data Policy/)).toBeInTheDocument();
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
