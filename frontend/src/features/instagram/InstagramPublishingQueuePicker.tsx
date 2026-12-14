import { useState } from "react";
import { useInfiniteQuery, useMutation, useQuery } from "@tanstack/react-query";

import {
  listInstagramPublishingQueues, nextInstagramPublishingQueueSlot, previewInstagramPublishingQueue, readInstagramPublishingQueue
} from "@/api/instagramPublishingQueues";
import { ActionButton } from "@/shared/ActionButton";

const weekdays = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

export const publishingQueueKey = (username: string | null | undefined) => ["admin", "instagram", "publishing-queues", username];

export function usePublishingQueues(username: string | null | undefined) {
  return useInfiniteQuery({
    queryKey: publishingQueueKey(username),
    queryFn: ({ pageParam }) => listInstagramPublishingQueues(pageParam ?? undefined),
    initialPageParam: null as string | null,
    getNextPageParam: page => page.nextCursor ?? undefined
  });
}

export function InstagramPublishingQueuePicker({ username, fieldClass }: { username: string | null | undefined; fieldClass: string }) {
  const [queueId, setQueueId] = useState("");
  const [count, setCount] = useState(20);
  const key = publishingQueueKey(username);
  const queues = usePublishingQueues(username);
  const options = queues.data?.pages.flatMap(page => page.items ?? []).filter(queue => queue.active && queue.id) ?? [];
  const queue = useQuery({ queryKey: [...key, queueId], queryFn: () => readInstagramPublishingQueue(queueId), enabled: Boolean(queueId) });
  const preview = useMutation({ mutationFn: (next: boolean) => next
    ? nextInstagramPublishingQueueSlot(queueId)
    : previewInstagramPublishingQueue(queueId, count) });
  return <div className="space-y-2">
    <label className="block space-y-1">Publishing queue<select name="publishingQueueId" className={fieldClass} value={queueId}
      onChange={event => {
        setQueueId(event.target.value);
        preview.reset();
      }}>
      <option value="">Default queue</option>
      {options.map(item => <option value={item.id ?? ""} key={item.id}>{item.name}</option>)}
    </select></label>
    {queues.isError && <p role="alert">{queues.error.message}</p>}
    {queues.hasNextPage && <ActionButton type="button" quiet disabled={queues.isFetchingNextPage}
      onClick={() => { void queues.fetchNextPage(); }}>Load more queues</ActionButton>}
    {queue.isError && <p role="alert">{queue.error.message}</p>}
    {queue.data && <div>
      {queue.data.description && <p>{queue.data.description}</p>}
      <p>{queue.data.timeZone}</p>
      <ul>{queue.data.slots?.map(slot => <li key={`${slot.dayOfWeek}-${slot.time}`}>
        {weekdays[slot.dayOfWeek ?? -1]} {slot.time}
      </li>)}</ul>
      <div className="flex flex-wrap items-end gap-2">
        <label>Slots to preview<input className={fieldClass} type="number" min={1} max={100} value={count}
          onChange={event => setCount(event.target.valueAsNumber)} /></label>
        <ActionButton type="button" quiet disabled={preview.isPending || !Number.isInteger(count) || count < 1 || count > 100}
          onClick={() => preview.mutate(false)}>Preview upcoming slots</ActionButton>
        <ActionButton type="button" quiet disabled={preview.isPending}
          onClick={() => preview.mutate(true)}>Show next free slot</ActionButton>
      </div>
      {preview.isError && <p role="alert">{preview.error.message}</p>}
      {preview.data && <ul>{preview.data.times?.map(time => <li key={time}>{new Date(time).toLocaleString(undefined,
        { timeZoneName: "short" })}</li>)}</ul>}
    </div>}
  </div>;
}
