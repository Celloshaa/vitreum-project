import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import { getInstagramExternalSync } from "@/api/instagramExternalPosts";
import {
  cancelInstagramTracking, getInstagramTracking, listInstagramTracking, openInstagramTracking,
  type InstagramTrackingRequest, type InstagramTrackingStatus, type InstagramTrackingWindow
} from "@/api/instagramTracking";
import { ActionButton } from "@/shared/ActionButton";

const trackingKey = ["admin", "instagram", "tracking"] as const;

export function InstagramTracking({ fieldClass, username }: { fieldClass: string; username: string | null | undefined }) {
  const [status, setStatus] = useState<InstagramTrackingStatus>();
  const [cursor, setCursor] = useState<string>();
  const list = useQuery({ queryKey: [...trackingKey, username, status, cursor], queryFn: () => listInstagramTracking(status, cursor) });
  return <section className="space-y-2" aria-label="Post tracking">
    <PostTrackingForm fieldClass={fieldClass} />
    <label>Tracking status<select className={fieldClass} onChange={event => {
      setCursor(undefined);
      setStatus(event.target.value === "" ? undefined : Number(event.target.value) as InstagramTrackingStatus);
    }}>
      <option value="">All statuses</option>
      <option value="0">Open</option><option value="1">Completing</option><option value="2">Completed</option><option value="3">Cancelled</option>
    </select></label>
    {list.isFetching && <p role="status">Loading tracking windows…</p>}
    {list.isError && <p role="alert">{list.error.message}</p>}
    {list.data?.items?.length === 0 && <p>No tracking windows on this page.</p>}
    <ul className="space-y-2">{list.data?.items?.map(window => window.id && <TrackingWindow key={window.id} windowId={window.id} summary={window} />)}</ul>
    {list.data?.nextCursor && <ActionButton type="button" quiet onClick={() => setCursor(list.data?.nextCursor ?? undefined)}>Next tracking windows</ActionButton>}
    {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First tracking page</ActionButton>}
  </section>;
}

function PostTrackingForm({ fieldClass }: { fieldClass: string }) {
  const [target, setTarget] = useState("link");
  const [submitted, setSubmitted] = useState<{ intent: string; request: InstagramTrackingRequest }>();
  const client = useQueryClient();
  const sync = useMutation({ mutationFn: getInstagramExternalSync });
  const start = useMutation({
    mutationFn: openInstagramTracking,
    onSuccess: async receipt => {
      if (receipt.importJobId) sync.mutate(receipt.importJobId);
      if (receipt.windowId) {
        setSubmitted(undefined);
        await client.invalidateQueries({ queryKey: trackingKey });
      }
    }
  });
  const importJobId = start.data?.importJobId;
  const canRetry = Boolean(importJobId && sync.data?.state === "succeeded" && sync.data.found);
  return <form className="space-y-2" onSubmit={event => {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const value = String(data.get("target")).trim();
    const requestedBy = String(data.get("requestedBy")).trim();
    const request = { ...(target === "link" ? { url: value } : { postId: value, nativeId: target === "native" }),
      days: Number(data.get("days")), ...(requestedBy ? { requestedBy } : {}) };
    const intent = JSON.stringify(request);
    sync.reset();
    const requestId = submitted?.intent === intent && !canRetry ? submitted.request.requestId : crypto.randomUUID();
    const attempt = { ...request, requestId };
    setSubmitted({ intent, request: attempt });
    start.mutate(attempt);
  }}>
    <label>Track a post by<select className={fieldClass} value={target} onChange={event => setTarget(event.target.value)}>
      <option value="link">Instagram post link</option><option value="native">Instagram post ID</option>
      <option value="stored">Stored external post ID</option>
    </select></label>
    <label>{target === "link" ? "Post link" : "Post ID"}<input name="target" className={fieldClass} required maxLength={target === "link" ? 4096 : 256} /></label>
    <label>Tracking days<input className={fieldClass} type="number" min={1} max={90} defaultValue={30} name="days" required /></label>
    <label>Requested by (optional)<input className={fieldClass} name="requestedBy" maxLength={100} /></label>
    <ActionButton type="submit" disabled={start.isPending || sync.isPending}>{canRetry ? "Track imported post" : "Start tracking"}</ActionButton>
    {start.data?.windowId && <p role="status">Tracking window opened.</p>}
    {importJobId && <>
      <p role="status">{canRetry ? "Post imported. Start tracking to open the window." :
        sync.data?.found === false ? "Instagram did not find that post on the connected account." : `Post import ${sync.data?.state ?? "pending"}.`}</p>
      {!canRetry && <ActionButton type="button" quiet disabled={sync.isPending} onClick={() => sync.mutate(importJobId)}>Check post import</ActionButton>}
    </>}
    {(start.isError || sync.isError) && <p role="alert">{(sync.error ?? start.error)?.message}</p>}
  </form>;
}

function TrackingWindow({ windowId, summary }: { windowId: string; summary: InstagramTrackingWindow }) {
  const [cancelId, setCancelId] = useState<string>();
  const client = useQueryClient();
  const details = useMutation({ mutationFn: () => getInstagramTracking(windowId) });
  const cancel = useMutation({
    mutationFn: (id: string) => cancelInstagramTracking(windowId, id),
    onSuccess: async (receipt) => {
      if (receipt.state === "succeeded") {
        details.mutate();
        await client.invalidateQueries({ queryKey: trackingKey });
      }
    }
  });
  const window = details.data ?? summary;
  return <li className="space-y-1 rounded border border-white/15 p-2">
    <p>Post {window.platformPostId ?? window.postId} · {window.status}</p>
    <p>Tracking {window.startsAt} to {window.endsAt}</p>
    {window.requestedBy && <p>Requested by {window.requestedBy}</p>}
    {window.finalReadAt && <p>Final metrics read {window.finalReadAt} {window.completionReason}</p>}
    <ul className="flex flex-wrap gap-2">{window.metrics?.map(metric => <li key={metric.name}>{metric.name} {metric.value?.toLocaleString() ?? "—"}</li>)}</ul>
    <ActionButton type="button" quiet disabled={details.isPending} onClick={() => details.mutate()}>Refresh tracking details</ActionButton>
    {window.status === "open" && <ActionButton type="button" quiet disabled={cancel.isPending} onClick={() => {
      const requestId = cancelId ?? crypto.randomUUID();
      setCancelId(requestId);
      cancel.mutate(requestId);
    }}>Cancel tracking</ActionButton>}
    {(details.isError || cancel.isError) && <p role="alert">{(cancel.error ?? details.error)?.message}</p>}
  </li>;
}
