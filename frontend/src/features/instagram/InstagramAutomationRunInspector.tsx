import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { readInstagramAutomationRun, listInstagramAutomationRunEvents } from "@/api/instagramAutomations";

export function InstagramAutomationRunInspector({ automationId, runId }: { automationId: string; runId: string }) {
  const [open, setOpen] = useState(false);
  const [eventsOpen, setEventsOpen] = useState(false);
  const run = useQuery({
    queryKey: ["admin", "instagram", "automation-run", automationId, runId],
    queryFn: () => readInstagramAutomationRun(automationId, runId), enabled: open
  });
  const events = useQuery({
    queryKey: ["admin", "instagram", "automation-run-events", automationId, runId],
    queryFn: () => listInstagramAutomationRunEvents(automationId, runId),
    enabled: open && eventsOpen && run.data?.kind === "workflow"
  });
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Inspect run</summary>
    {run.isError && <p role="alert">{run.error.message}</p>}
    {run.isFetching && <p role="status">Loading run…</p>}
    {run.data && <div>
      <p>{run.data.kind} · {run.data.status} · {run.data.stepsDone} steps</p>
      {run.data.error && <p>{run.data.error}</p>}
      {run.data.exitReason && <p>{run.data.exitReason}</p>}
      <ol>{run.data.trace?.map((step, index) => <li key={index}>
        {step.type} {step.status} {step.note} {step.at}
      </li>)}</ol>
      {run.data.kind === "workflow" && <details onToggle={event => setEventsOpen(event.currentTarget.open)}>
        <summary className="cursor-pointer">Workflow events</summary>
        <p>Provider event history is retained for 90 days.</p>
        {events.isError && <p role="alert">{events.error.message}</p>}
        <ol>{events.data?.map((step, index) => <li key={index}>
          {step.action} {step.status} {step.sourceHandle} {step.at}
          {step.durationMilliseconds != null && ` · ${step.durationMilliseconds} ms`}
          {step.error}
        </li>)}</ol>
      </details>}
    </div>}
  </details>;
}
