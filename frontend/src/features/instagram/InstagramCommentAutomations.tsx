import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { changeInstagramAutomation, listInstagramAutomations, readInstagramAutomation, type InstagramAutomationAction } from "@/api/instagramAutomations";
import { ActionButton } from "@/shared/ActionButton";

const queryKey = ["admin", "instagram", "comment-automations"] as const;

export function InstagramCommentAutomations({ fieldClass }: { fieldClass: string }) {
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState<string>();
  const [cursor, setCursor] = useState<string>();
  const [selected, setSelected] = useState<string>();
  const list = useQuery({
    queryKey: [...queryKey, cursor, search],
    queryFn: () => listInstagramAutomations(cursor, search),
    enabled: open
  });
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Comment automations</summary>
    <div className="space-y-2">
      <form className="flex flex-wrap items-end gap-2" onSubmit={event => {
        event.preventDefault();
        const value = String(new FormData(event.currentTarget).get("search") ?? "").trim();
        if (value.length === 1) return;
        setSearch(value || undefined);
        setCursor(undefined);
        setSelected(undefined);
      }}>
        <label>Automation name <input name="search" minLength={2} maxLength={100} className={fieldClass} /></label>
        <ActionButton type="submit" quiet>Search automations</ActionButton>
      </form>
      {list.isFetching && <p role="status">Loading comment automations…</p>}
      {list.isError && <p role="alert">{list.error.message}</p>}
      {list.data?.items?.length === 0 && <p>No comment automations on this page.</p>}
      <ul className="space-y-2">
        {list.data?.items?.map(item => item.id && <li key={item.id}>
          <button type="button" className="underline" aria-pressed={selected === item.id}
            onClick={() => setSelected(item.id ?? undefined)}>{item.name}</button> <span>{item.status}</span>
        </li>)}
      </ul>
      {list.data?.nextCursor && <ActionButton type="button" quiet
        onClick={() => setCursor(list.data?.nextCursor ?? undefined)}>Next automations</ActionButton>}
      {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First page</ActionButton>}
      {selected && <AutomationDetails key={selected} id={selected} fieldClass={fieldClass} onDelete={() => setSelected(undefined)} />}
    </div>
  </details>;
}

function AutomationDetails({ id, fieldClass, onDelete }: { id: string; fieldClass: string; onDelete: () => void }) {
  const client = useQueryClient();
  const [submitted, setSubmitted] = useState<{ action: InstagramAutomationAction; requestId: string }>();
  const detail = useQuery({ queryKey: [...queryKey, "detail", id], queryFn: () => readInstagramAutomation(id) });
  const change = useMutation({
    mutationFn: ({ action, requestId }: NonNullable<typeof submitted>) => changeInstagramAutomation(id, action, requestId),
    onSuccess: async (result, request) => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        setSubmitted(undefined);
        if (request.action === 2) onDelete();
        await client.invalidateQueries({ queryKey });
      }
    }
  });
  if (detail.isPending) return <p role="status">Loading automation…</p>;
  if (detail.isError) return <p role="alert">{detail.error.message}</p>;
  return <section className="space-y-2 rounded-xl border border-white/15 p-3" aria-label="Automation details">
    <h3 className="font-medium">{detail.data.name}</h3>
    {detail.data.unmatchedComments != null && <p>{detail.data.unmatchedComments} comments did not match a keyword.</p>}
    <ul className="space-y-1">
      {detail.data.recentMisses?.map((row, index) => <li key={index}>{row.author && <strong>{row.author} </strong>}{row.text}</li>)}
    </ul>
    <form className="space-y-2" onSubmit={event => {
      event.preventDefault();
      const value = new FormData(event.currentTarget).get("action");
      if (value !== "0" && value !== "1" && value !== "2") return;
      const action = Number(value) as InstagramAutomationAction;
      const request = submitted?.action === action ? submitted : { action, requestId: crypto.randomUUID() };
      setSubmitted(request);
      change.mutate(request);
    }}>
      <label>Automation action <select name="action" required defaultValue="" className={fieldClass}>
        <option value="">Choose an action</option>
        {detail.data.status === "active" ? <option value="1">Pause automation</option> : <option value="0">Activate for new comments</option>}
        <option value="2">Permanently delete automation</option>
      </select></label>
      <ActionButton type="submit" disabled={change.isPending}>Apply automation action</ActionButton>
      {change.isError && <p role="alert">{change.error.message}</p>}
      {change.isSuccess && <p role="status">{["succeeded", "reconciled"].includes(change.data.state ?? "")
        ? "Automation updated." : "The provider has yet to confirm the change."}</p>}
    </form>
  </section>;
}
