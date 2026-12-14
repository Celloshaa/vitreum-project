import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import { InstagramAutomationRunInspector } from "./InstagramAutomationRunInspector";

const reads = vi.hoisted(() => ({
  run: vi.fn().mockResolvedValue({ kind: "workflow", status: "completed", stepsDone: 1,
    trace: [{ type: "node", status: "completed", note: "Delivery confirmed" }] }),
  events: vi.fn().mockResolvedValue([{ action: "node_executed", sourceHandle: "matched", durationMilliseconds: 12 }])
}));
vi.mock("@/api/instagramAutomations", () => ({
  readInstagramAutomationRun: reads.run, listInstagramAutomationRunEvents: reads.events
}));
afterEach(() => { cleanup(); vi.clearAllMocks(); });

it("loads the selected run and its workflow events only when opened", async () => {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={client}><InstagramAutomationRunInspector automationId="owned" runId="run-1" /></QueryClientProvider>);
  expect(reads.run).not.toHaveBeenCalled();
  const inspector = screen.getByText("Inspect run").closest("details");
  if (!inspector) throw new Error("Missing run inspector");
  inspector.open = true; fireEvent(inspector, new Event("toggle"));
  await screen.findByText("node completed Delivery confirmed");
  expect(reads.run).toHaveBeenCalledWith("owned", "run-1");
  expect(reads.events).not.toHaveBeenCalled();
  const history = screen.getByText("Workflow events").closest("details");
  if (!history) throw new Error("Missing event history");
  history.open = true; fireEvent(history, new Event("toggle"));
  await waitFor(() => expect(reads.events).toHaveBeenCalledWith("owned", "run-1"));
  await screen.findByText(/node_executed matched/);
});
