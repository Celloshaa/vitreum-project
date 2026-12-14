import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";

import { changeInstagramPublishingQueueSchedule, readInstagramPublishingQueueJob } from "@/api/instagramPublishingQueues";
import { ActionButton } from "@/shared/ActionButton";
import { publishingQueueKey } from "./InstagramPublishingQueuePicker";

type Action = Parameters<typeof changeInstagramPublishingQueueSchedule>[0];
const labels = {
  "remove": "Remove selected queue",
  "remove-all": "Remove all queues",
  "reschedule": "Reschedule queued posts"
};
const descriptions = {
  "remove": "The queue will be removed. Its posts will keep their scheduled times.",
  "remove-all": "All publishing queues for this profile will be removed. Their posts will keep their scheduled times.",
  "reschedule": "Posts in the selected queue will move to its current schedule."
};

export function InstagramPublishingQueueActions({ username, queueId, hasQueues, onRemoval }: {
  username: string | null | undefined; queueId: string; hasQueues: boolean; onRemoval: () => void
}) {
  const [pending, setPending] = useState<{ action: Action; queueId: string }>();
  const [attempt, setAttempt] = useState<{ action: Action; queueId: string; requestId: string }>();
  const client = useQueryClient();
  const job = useMutation({
    mutationFn: (jobId: string) => readInstagramPublishingQueueJob(jobId),
    onSuccess: async report => {
      if (report.status !== "queued" && report.status !== "running") {
        await client.invalidateQueries({ queryKey: publishingQueueKey(username) });
        if (report.queuesDeleted && report.operation !== "reschedule") onRemoval();
      }
    }
  });
  const change = useMutation({
    mutationFn: (command: NonNullable<typeof attempt>) =>
      changeInstagramPublishingQueueSchedule(command.action, command.queueId, command.requestId),
    onSuccess: result => {
      if (result.jobId) job.mutate(result.jobId);
    }
  });
  const confirm = pending?.queueId === queueId ? pending : undefined;
  const actions: Action[] = [...(queueId ? ["reschedule", "remove"] as const : []), ...(hasQueues ? ["remove-all"] as const : [])];
  return <div className="space-y-2">
    <div className="flex flex-wrap gap-2">
      {actions.map(action => <ActionButton type="button" quiet key={action} disabled={change.isPending || job.isPending}
        onClick={() => setPending({ action, queueId })}>{labels[action]}</ActionButton>)}
    </div>
    {confirm && <div>
      <p>{descriptions[confirm.action]}</p>
      <ActionButton type="button" disabled={change.isPending} onClick={() => {
        const command = attempt?.action === confirm.action && attempt.queueId === confirm.queueId && !change.data?.jobId
          ? attempt : { ...confirm, requestId: crypto.randomUUID() };
        setAttempt(command);
        setPending(undefined);
        job.reset();
        change.mutate(command);
      }}>Confirm</ActionButton>
      <ActionButton type="button" quiet onClick={() => setPending(undefined)}>Cancel</ActionButton>
    </div>}
    {(change.isError || job.isError) && <p role="alert">{(job.error ?? change.error)?.message}</p>}
    {change.isSuccess && !change.data.jobId && <p role="status">Instagram has yet to confirm the queue change.</p>}
    {job.data && <div role="status">
      <p>Queue job {job.data.status}. {job.data.done} of {job.data.total} processed.</p>
      {job.data.queuesDeleted != null && <p>Queues removed {job.data.queuesDeleted}</p>}
      {job.data.postsUnqueued != null && <p>Posts retaining their times {job.data.postsUnqueued}</p>}
      {job.data.postsRescheduled != null && <p>Posts rescheduled {job.data.postsRescheduled}</p>}
      {job.data.skippedDailyLimit != null && <p>Posts held by a daily limit {job.data.skippedDailyLimit}</p>}
      {job.data.errorCodes?.length ? <p>Issues {job.data.errorCodes.join(", ")}</p> : null}
    </div>}
    {change.data?.jobId && <ActionButton type="button" quiet disabled={job.isPending} onClick={() => {
      if (change.data?.jobId) job.mutate(change.data.jobId);
    }}>Refresh queue job</ActionButton>}
  </div>;
}
