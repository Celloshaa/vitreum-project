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
  it("selects only a provider option then separately confirms the account binding", async () => {
    vi.mocked(getInstagramConnection).mockResolvedValue(connection);
    vi.mocked(selectInstagramConnection).mockResolvedValue({ ...connection, status: "connected", accountIds: ["account-1"] });
    vi.mocked(bindInstagramConnection).mockResolvedValue({ state: "connected" });
    render(<MemoryRouter><InstagramConnectionSession connectionId="conn-1" code={null} state={null} /></MemoryRouter>);
    fireEvent.click(await screen.findByRole("button", { name: "vitreum_test" }));
    await waitFor(() => expect(selectInstagramConnection).toHaveBeenCalledWith("conn-1", ["option-1"]));
    expect(bindInstagramConnection).not.toHaveBeenCalled();
    fireEvent.click(await screen.findByRole("button", { name: "Connect account-1" }));
    await waitFor(() => expect(bindInstagramConnection).toHaveBeenCalledWith("conn-1", "account-1"));
  });
  it("exchanges intercepted code once and never renders code/state or raw provider errors", async () => {
    vi.mocked(submitInstagramConnectionCode).mockResolvedValue({ ...connection, status: "failed", errorMessage: "unsafe provider error" });
    render(<MemoryRouter><InstagramConnectionSession connectionId="conn-1" code="fixture-code" state="fixture-state" /></MemoryRouter>);
    await waitFor(() => expect(submitInstagramConnectionCode).toHaveBeenCalledWith("conn-1", "fixture-code", "fixture-state"));
    expect(getInstagramConnection).not.toHaveBeenCalled();
    expect(document.body.textContent).not.toMatch(/fixture-code|fixture-state|unsafe provider error/);
    expect(bindInstagramConnection).not.toHaveBeenCalled();
  });
});
