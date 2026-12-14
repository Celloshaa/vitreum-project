import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { readInstagramAutomationJob } from "@/api/instagramAutomations";

export function InstagramAutomationJobStatus({ jobId }: { jobId: string }) {
  const [open, setOpen] = useState(false);
  const job = useQuery({ queryKey: ["admin", "instagram", "automation-job", jobId],
    queryFn: () => readInstagramAutomationJob(jobId), enabled: open });
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary>Automation job status</summary>
    {job.isError && <p role="alert">{job.error.message}</p>}
    {job.data && <div><p>{job.data.kind} · {job.data.status} · {job.data.done}/{job.data.total}</p>
      {job.data.enrolled != null && <p>{job.data.enrolled} contacts enrolled.</p>}
      {job.data.rewind && <p>{job.data.rewind.commentsRead} comments read · {job.data.rewind.dmsQueued} messages queued
        {job.data.rewind.capped && " · provider cap reached"}{job.data.rewind.skipped && ` · ${job.data.rewind.skipped}`}</p>}
      <ul>{job.data.failures?.map((failure, index) => <li key={index}>{failure.index != null && `Contact index ${failure.index}: `}{failure.code} {failure.message}</li>)}</ul>
      <button type="button" disabled={job.isFetching} onClick={() => void job.refetch()}>Refresh job status</button>
    </div>}
  </details>;
}
