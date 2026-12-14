import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";

import { createInstagramPublishingQueue, updateInstagramPublishingQueue } from "@/api/instagramPublishingQueues";
import { ActionButton } from "@/shared/ActionButton";
import { publishingQueueKey, usePublishingQueues } from "./InstagramPublishingQueuePicker";
import { InstagramPublishingQueueActions } from "./InstagramPublishingQueueActions";

type Props = { username: string | null | undefined; fieldClass: string };
const days = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

export function InstagramPublishingQueueSettings(props: Props) {
  const [open, setOpen] = useState(false);
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Manage publishing queues</summary>
    {open && <QueueSettings {...props} />}
  </details>;
}

function QueueSettings({ username, fieldClass }: Props) {
  const [selected, setSelected] = useState("");
  const [feedback, setFeedback] = useState("");
  const [attempt, setAttempt] = useState<{ intent: string; requestId: string }>();
  const queues = usePublishingQueues(username);
  const client = useQueryClient();
  const items = queues.data?.pages.flatMap(page => page.items ?? []) ?? [];
  const current = items.find(queue => queue.id === selected);
  const save = useMutation({
    mutationFn: ({ requestId, queueId, name, description, timeZone, active, slots, makeDefault }: {
      requestId: string; queueId: string; name: string; description: string; timeZone: string;
      active: boolean; slots: { day: 0 | 1 | 2 | 3 | 4 | 5 | 6; time: string }[]; makeDefault: boolean
    }) => queueId
      ? updateInstagramPublishingQueue(queueId, {
        requestId, changes: { name, timeZone, active, slots, ...(description ? { description } : { clearDescription: true }), makeDefault }
      })
      : createInstagramPublishingQueue({
        requestId, settings: { name, timeZone, active, slots, ...(description ? { description } : {}) }
      }),
    onSuccess: async result => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        setFeedback("Publishing queue saved.");
        await client.invalidateQueries({ queryKey: publishingQueueKey(username) });
      } else {
        setFeedback("The queue change is still unconfirmed.");
      }
    }
  });
  return <div className="space-y-2">
    <label className="block">Queue to manage<select className={fieldClass} value={selected} onChange={event => {
      setSelected(event.target.value);
      setFeedback("");
      save.reset();
    }}>
      <option value="">New queue</option>
      {items.map(queue => queue.id && <option key={queue.id} value={queue.id}>{queue.name}</option>)}
    </select></label>
    {queues.isError && <p role="alert">{queues.error.message}</p>}
    {queues.hasNextPage && <ActionButton type="button" quiet disabled={queues.isFetchingNextPage}
      onClick={() => { void queues.fetchNextPage(); }}>Load more queues</ActionButton>}
    <form key={selected} className="space-y-2" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      const lines = String(fields.get("slots") ?? "").trim().split(/\r?\n/);
      const slots = lines.map(line => {
        const [weekday, time, ...extra] = line.trim().split(/\s+/);
        const day = days.findIndex(label => label.toLowerCase() === weekday?.toLowerCase());
        if (day < 0 || !time || !/^([01]\d|2[0-3]):[0-5]\d$/.test(time) || extra.length) return null;
        return { day: day as 0 | 1 | 2 | 3 | 4 | 5 | 6, time: `${time}:00` };
      });
      if (slots.some(slot => slot === null)) {
        setFeedback("Enter one weekday and 24-hour time per line, such as Monday 14:30.");
        return;
      }
      const input = {
        queueId: selected, name: String(fields.get("name") ?? "").trim(), timeZone: String(fields.get("timeZone") ?? "").trim(),
        description: String(fields.get("description") ?? "").trim(), active: fields.has("active"), makeDefault: fields.has("makeDefault"),
        slots: slots.filter(slot => slot !== null)
      };
      const intent = JSON.stringify(input);
      const requestId = attempt?.intent === intent ? attempt.requestId : crypto.randomUUID();
      setAttempt({ intent, requestId });
      setFeedback("");
      save.mutate({ ...input, requestId });
    }}>
      <label className="block">Queue name<input name="name" className={fieldClass} required maxLength={100}
        defaultValue={current?.name ?? ""} /></label>
      <label className="block">Queue description<input name="description" className={fieldClass} maxLength={500}
        defaultValue={current?.description ?? ""} /></label>
      <label className="block">Time zone<input name="timeZone" className={fieldClass} required maxLength={128}
        defaultValue={current?.timeZone ?? "UTC"} placeholder="America/New_York" /></label>
      <label className="block">Weekly slots, one per line<textarea name="slots" className={fieldClass} required
        defaultValue={(current?.slots ?? []).map(slot => `${days[slot.dayOfWeek ?? -1]} ${slot.time}`).join("\n")}
        placeholder="Monday 14:30" /></label>
      <label className="block"><input name="active" type="checkbox" defaultChecked={current?.active ?? true} /> Active queue</label>
      {current && !current.isDefault && <label className="block"><input name="makeDefault" type="checkbox" /> Make default</label>}
      <ActionButton type="submit" disabled={save.isPending}>{selected ? "Save queue changes" : "Create queue"}</ActionButton>
    </form>
    {feedback && <p role="status">{feedback}</p>}
    {save.isError && <p role="alert">{save.error.message}</p>}
    <InstagramPublishingQueueActions username={username} queueId={selected} hasQueues={items.length > 0}
      onRemoval={() => setSelected("")} />
  </div>;
}
