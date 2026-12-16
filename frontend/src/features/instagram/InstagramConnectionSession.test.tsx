import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { InstagramConnectionSession } from "./InstagramConnectionSession";
import { getInstagramConnection, selectInstagramConnection, submitInstagramConnectionCode, bindInstagramConnection } from "@/api/instagram";

vi.mock("@/api/instagram", () => ({ getInstagramConnection: vi.fn(), selectInstagramConnection: vi.fn(), submitInstagramConnectionCode: vi.fn(), bindInstagramConnection: vi.fn() }));
const connection = { id: "conn-1", profileId: "profile-1", status: "awaiting_selection", accountIds: [],
  options: [{ id: "option-1", name: "Instagram", username: "vitreum_test" }], errorCode: "options_truncated" };

describe("InstagramConnectionSession", () => {
  beforeEach(() => vi.resetAllMocks());
  it("automatically binds a single connected account after provider option selection", async () => {
    vi.mocked(getInstagramConnection).mockResolvedValue(connection);
    vi.mocked(selectInstagramConnection).mockResolvedValue({ ...connection, status: "connected", accountIds: ["account-1"] });
    vi.mocked(bindInstagramConnection).mockResolvedValue({ state: "connected", username: "vitreum_test" });
    render(<MemoryRouter><InstagramConnectionSession connectionId="conn-1" code={null} state={null} /></MemoryRouter>);
    fireEvent.click(await screen.findByRole("button", { name: "vitreum_test" }));
    await waitFor(() => expect(selectInstagramConnection).toHaveBeenCalledWith("conn-1", ["option-1"]));
    await waitFor(() => expect(bindInstagramConnection).toHaveBeenCalledTimes(1));
    expect(bindInstagramConnection).toHaveBeenCalledWith("conn-1", "account-1");
    expect(document.body.textContent).not.toMatch(/Confirm the account|Connect account-1/);
  });
  it("automatically binds an already connected account without manual confirmation or raw IDs", async () => {
    vi.mocked(getInstagramConnection).mockResolvedValue({ ...connection, status: "connected", accountIds: ["account-1"], options: [] });
    vi.mocked(bindInstagramConnection).mockResolvedValue({ state: "connected", username: "vitreum_test" });
    render(<MemoryRouter><InstagramConnectionSession connectionId="conn-1" code={null} state={null} /></MemoryRouter>);
    await waitFor(() => expect(bindInstagramConnection).toHaveBeenCalledTimes(1));
    expect(bindInstagramConnection).toHaveBeenCalledWith("conn-1", "account-1");
    expect(document.body.textContent).not.toMatch(/account-1|Confirm the account|Connect account/);
  });
  it("exchanges intercepted code once and never renders code/state or raw provider errors", async () => {
    vi.mocked(submitInstagramConnectionCode).mockResolvedValue({ ...connection, status: "failed", errorMessage: "unsafe provider error" });
    render(<MemoryRouter><InstagramConnectionSession connectionId="conn-1" code="fixture-code" state="fixture-state" /></MemoryRouter>);
    await waitFor(() => expect(submitInstagramConnectionCode).toHaveBeenCalledWith("conn-1", "fixture-code", "fixture-state"));
    expect(getInstagramConnection).not.toHaveBeenCalled();
    expect(document.body.textContent).not.toMatch(/fixture-code|fixture-state|unsafe provider error/);
    expect(bindInstagramConnection).not.toHaveBeenCalled();
  });
  it("shows a clean retry message when automatic binding fails", async () => {
    vi.mocked(getInstagramConnection).mockResolvedValue({ ...connection, status: "connected", accountIds: ["account-1"], options: [] });
    vi.mocked(bindInstagramConnection).mockRejectedValue(new Error("raw provider failure"));
    render(<MemoryRouter><InstagramConnectionSession connectionId="conn-1" code={null} state={null} /></MemoryRouter>);
    expect(await screen.findByRole("alert")).toHaveTextContent("We couldn’t finish connecting Instagram. Please try again from your dashboard.");
    expect(document.body.textContent).not.toMatch(/raw provider failure|account-1/);
  });
});
