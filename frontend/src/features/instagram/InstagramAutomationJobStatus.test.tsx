import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { InstagramAutomationJobStatus } from "./InstagramAutomationJobStatus";
const read = vi.hoisted(() => vi.fn().mockResolvedValue({ kind: "sequence_enrollment", status: "succeeded", done: 2, total: 2,
  enrolled: 1, failures: [{ index: 1, code: "unsubscribed" }] }));
vi.mock("@/api/instagramAutomations", () => ({ readInstagramAutomationJob: read }));
afterEach(() => { cleanup(); vi.clearAllMocks(); });
it("loads only the requested job and shows per-contact enrollment failures", async () => {
  render(<QueryClientProvider client={new QueryClient()}><InstagramAutomationJobStatus jobId="owned-job" /></QueryClientProvider>);
  expect(read).not.toHaveBeenCalled();
  const disclosure = screen.getByText("Automation job status").closest("details");
  if (!disclosure) throw new Error("Missing job disclosure");
  disclosure.open = true; fireEvent(disclosure, new Event("toggle"));
  await screen.findByText("1 contacts enrolled.");
  expect(read).toHaveBeenCalledWith("owned-job");
  expect(screen.getByText("Contact index 1: unsubscribed")).toBeInTheDocument();
});
