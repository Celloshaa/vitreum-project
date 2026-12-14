import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import {
  changeInstagramAutomation, createInstagramKeywordAutomation, listInstagramAutomationRuns, listInstagramAutomations,
  readInstagramAutomation, type InstagramAutomationKind, type InstagramAutomationAction, type InstagramAutomationRunStatus, type InstagramKeywordAutomationRequest
} from "@/api/instagramAutomations";
import { InstagramAutomationRunInspector } from "./InstagramAutomationRunInspector";
import { ActionButton } from "@/shared/ActionButton";

const queryKey = ["admin", "instagram", "comment-automations"] as const;

interface PublishedPost {
  id?: string | null;
  status?: string | null;
  text?: string | null;
}

export function InstagramCommentAutomations({ fieldClass, posts }: { fieldClass: string; posts: readonly PublishedPost[] }) {
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState<string>();
  const [cursor, setCursor] = useState<string>();
  const [kind, setKind] = useState<InstagramAutomationKind>(0);
  const [selected, setSelected] = useState<string>();
  const list = useQuery({
    queryKey: [...queryKey, cursor, search, kind],
    queryFn: () => listInstagramAutomations(cursor, search, kind),
    enabled: open
  });
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Comment automations</summary>
    <div className="space-y-2">
      <CreateKeywordAutomation fieldClass={fieldClass} posts={posts} />
      <label>Automation kind <select className={fieldClass} value={kind} onChange={event => {
        setKind(Number(event.target.value) as InstagramAutomationKind); setCursor(undefined); setSelected(undefined);
      }}>{["Comment", "Event", "Scheduled", "Sequence", "Workflow"].map((label, value) =>
        <option key={label} value={value}>{label}</option>)}</select></label>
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

function CreateKeywordAutomation({ fieldClass, posts }: { fieldClass: string; posts: readonly PublishedPost[] }) {
  const client = useQueryClient();
  const [submitted, setSubmitted] = useState<{ intent: string; requestId: string }>();
  const create = useMutation({
    mutationFn: (request: InstagramKeywordAutomationRequest) => createInstagramKeywordAutomation(request),
    onSuccess: async (result) => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        setSubmitted(undefined);
        await client.invalidateQueries({ queryKey });
      }
    }
  });
  const published = posts.filter(post => post.id && post.status === "published");
  return <details>
    <summary className="cursor-pointer">Create keyword automation</summary>
    {published.length === 0 ? <p>Choose a page with published Instagram posts to create an automation.</p> :
      <form className="grid gap-2" onSubmit={event => {
        event.preventDefault();
        const values = new FormData(event.currentTarget);
        const name = String(values.get("name") ?? "").trim();
        const postId = String(values.get("postId") ?? "");
        const directMessage = String(values.get("directMessage") ?? "").trim();
        const keywords = String(values.get("keywords") ?? "").split(",").map(word => word.trim()).filter(Boolean);
        if (!name || !postId || !directMessage || keywords.length < 1 || keywords.length > 25 ||
          keywords.some(word => word.length > 100)) return;
        const definition = { name, postId, directMessage, keywords } satisfies Omit<InstagramKeywordAutomationRequest, "requestId">;
        const intent = JSON.stringify(definition);
        const requestId = submitted?.intent === intent ? submitted.requestId : crypto.randomUUID();
        setSubmitted({ intent, requestId });
        create.mutate({ ...definition, requestId });
      }}>
        <label>Published Instagram post <select className={fieldClass} name="postId" required defaultValue="">
          <option value="">Choose a post</option>
          {published.map(post => <option key={post.id} value={post.id ?? ""}>{post.text || post.id}</option>)}
        </select></label>
        <label>New automation name <input className={fieldClass} name="name" required maxLength={200} /></label>
        <label>Keywords, separated by commas <input className={fieldClass} name="keywords" required maxLength={2524} /></label>
        <label>Private reply message <textarea className={fieldClass} name="directMessage" required maxLength={1000} /></label>
        <ActionButton type="submit" disabled={create.isPending}>Create paused automation</ActionButton>
        {create.isError && <p role="alert">{create.error.message}</p>}
        {create.isSuccess && <p role="status">{["succeeded", "reconciled"].includes(create.data.state ?? "")
          ? "Paused automation created." : "The provider has yet to confirm creation."}</p>}
      </form>}
  </details>;
}

function AutomationDetails({ id, fieldClass, onDelete }: { id: string; fieldClass: string; onDelete: () => void }) {
  const client = useQueryClient();
  const [selectedAction, setSelectedAction] = useState("");
  const [submitted, setSubmitted] = useState<{ action: InstagramAutomationAction; requestId: string; copyName: string | undefined }>();
  const detail = useQuery({ queryKey: [...queryKey, "detail", id], queryFn: () => readInstagramAutomation(id) });
  const change = useMutation({
    mutationFn: ({ action, requestId, copyName }: NonNullable<typeof submitted>) => changeInstagramAutomation(id, action, requestId, copyName),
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
      const fields = new FormData(event.currentTarget);
      const value = fields.get("action");
      if (value !== "0" && value !== "1" && value !== "2" && value !== "3") return;
      const action = Number(value) as InstagramAutomationAction;
      const copyName = action === 3 ? String(fields.get("copyName") ?? "").trim() || undefined : undefined;
      const request = submitted?.action === action && submitted.copyName === copyName
        ? submitted : { action, copyName, requestId: crypto.randomUUID() };
      setSubmitted(request);
      change.mutate(request);
    }}>
      <label>Automation action <select name="action" required value={selectedAction}
        onChange={event => setSelectedAction(event.target.value)} className={fieldClass}>
        <option value="">Choose an action</option>
        {detail.data.status === "active" ? <option value="1">Pause automation</option> : <option value="0">Activate for new comments</option>}
        <option value="2">Permanently delete automation</option>
        <option value="3">Duplicate as a paused automation</option>
      </select></label>
      {selectedAction === "3" && <label>Copy name <input name="copyName" maxLength={200} className={fieldClass} /></label>}
      <ActionButton type="submit" disabled={change.isPending}>Apply automation action</ActionButton>
      {change.isError && <p role="alert">{change.error.message}</p>}
      {change.isSuccess && <p role="status">{["succeeded", "reconciled"].includes(change.data.state ?? "")
        ? change.variables?.action === 3 ? "Paused copy created." : "Automation updated."
        : "The provider has yet to confirm the change."}</p>}
    </form>
    <AutomationRuns id={id} fieldClass={fieldClass} />
  </section>;
}

const runStatuses = ["Live", "Paused", "Completed", "Exited", "Failed"] as const;

function AutomationRuns({ id, fieldClass }: { id: string; fieldClass: string }) {
  const [open, setOpen] = useState(false);
  const [cursor, setCursor] = useState<string>();
  const [status, setStatus] = useState<InstagramAutomationRunStatus>();
  const [filters, setFilters] = useState<{ since?: string; checks?: boolean }>();
  const runs = useQuery({
    queryKey: [...queryKey, "runs", id, cursor, status, filters],
    queryFn: () => filters ? listInstagramAutomationRuns(id, cursor, status, filters) : listInstagramAutomationRuns(id, cursor, status),
    enabled: open
  });
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Automation run history</summary>
    <label>Run status <select className={fieldClass} value={status ?? ""} onChange={event => {
      setCursor(undefined);
      setStatus(event.target.value === "" ? undefined : Number(event.target.value) as InstagramAutomationRunStatus);
    }}>
      <option value="">All runs</option>
      {runStatuses.map((label, value) => <option key={label} value={value}>{label}</option>)}
    </select></label>
    <form onSubmit={event => {
      event.preventDefault();
      const form = new FormData(event.currentTarget);
      const since = String(form.get("since") ?? "");
      setCursor(undefined);
      setFilters({ ...(since ? { since: new Date(since).toISOString() } : {}), checks: form.has("checks") });
    }}>
      <label>Runs since <input type="datetime-local" name="since" className={fieldClass} /></label>
      <label><input type="checkbox" name="checks" /> Include no-op checks</label>
      <ActionButton type="submit" quiet>Apply run filters</ActionButton>
    </form>
    {runs.isFetching && <p role="status">Loading runs…</p>}
    {runs.isError && <p role="alert">{runs.error.message}</p>}
    {runs.data?.items?.length === 0 && <p>No automation runs on this page.</p>}
    <ul className="space-y-2">
      {runs.data?.items?.map(run => <li key={run.id}>
        {run.commenter && <strong>{run.commenter} </strong>}
        {run.status}{run.outcome && ` · ${run.outcome}`}{run.exitReason && ` · ${run.exitReason}`}
        {run.id && <InstagramAutomationRunInspector automationId={id} runId={run.id} />}
        {run.startedAt && <><span> · </span><time dateTime={run.startedAt}>{new Date(run.startedAt).toLocaleString()}</time></>}
      </li>)}
    </ul>
    {runs.data?.nextCursor && <ActionButton type="button" quiet
      onClick={() => setCursor(runs.data?.nextCursor ?? undefined)}>Next runs</ActionButton>}
    {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First page of runs</ActionButton>}
  </details>;
}
