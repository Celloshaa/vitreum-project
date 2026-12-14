import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import {
  listInstagramMentions, readInstagramMentionSync, readLiveInstagramMention, replyToInstagramMention,
  syncInstagramMentions, type InstagramMentionReplyRequest
} from "@/api/instagramMentions";
import { ActionButton } from "@/shared/ActionButton";

type Props = { username: string | null | undefined; fieldClass: string };

export function InstagramMentions(props: Props) {
  const [open, setOpen] = useState(false);
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Instagram caption and comment mentions</summary>
    {open && <MentionFeed {...props} />}
  </details>;
}

function MentionFeed({ username, fieldClass }: Props) {
  const [cursor, setCursor] = useState<string>();
  const [oldestFirst, setOldestFirst] = useState(false);
  const [limit, setLimit] = useState(50);
  const [syncAttempt, setSyncAttempt] = useState<string>();
  const client = useQueryClient();
  const key = ["admin", "instagram", "mentions", username];
  const feed = useQuery({ queryKey: [...key, cursor, oldestFirst, limit], queryFn: () => listInstagramMentions(cursor, oldestFirst, limit) });
  const syncStatus = useMutation({
    mutationFn: (id: string) => readInstagramMentionSync(id),
    onSuccess: async result => {
      if (result.state === "succeeded") await client.invalidateQueries({ queryKey: key });
    }
  });
  const sync = useMutation({
    mutationFn: (requestId: string) => syncInstagramMentions(requestId),
    onSuccess: result => {
      if (result.resourceId) {
        setSyncAttempt(undefined);
        syncStatus.mutate(result.resourceId);
      }
    }
  });
  return <div className="space-y-2">
    <p>Mentions from the last seven days are available for Instagram accounts connected through Facebook Login.</p>
    <form className="flex flex-wrap items-end gap-2" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      setLimit(Number(fields.get("limit")));
      setOldestFirst(fields.get("order") === "oldest");
      setCursor(undefined);
    }}>
      <label>Mention order<select name="order" className={fieldClass}>
        <option value="recent">Newest first</option><option value="oldest">Oldest first</option>
      </select></label>
      <label>Mentions per page<input className={fieldClass} type="number" name="limit" min={1} max={100} defaultValue={50} required /></label>
      <ActionButton type="submit" quiet>Apply mention filters</ActionButton>
    </form>
    <ActionButton type="button" quiet disabled={sync.isPending || syncStatus.isPending ||
      syncStatus.data?.state === "queued" || syncStatus.data?.state === "running"} onClick={() => {
      const requestId = syncAttempt ?? crypto.randomUUID();
      setSyncAttempt(requestId);
      sync.mutate(requestId);
    }}>Sync mention text</ActionButton>
    {(sync.isError || syncStatus.isError) && <p role="alert">{(syncStatus.error ?? sync.error)?.message}</p>}
    {sync.isSuccess && !sync.data.resourceId && <p role="status">Instagram has yet to confirm the sync.</p>}
    {syncStatus.data && <p role="status">Mention sync {syncStatus.data.state}. {syncStatus.data.done} of {syncStatus.data.total} processed.
      {syncStatus.data.errorCodes?.length ? ` Issues ${syncStatus.data.errorCodes.join(", ")}` : ""}</p>}
    {sync.data?.resourceId && <ActionButton type="button" quiet disabled={syncStatus.isPending} onClick={() => {
      if (sync.data?.resourceId) syncStatus.mutate(sync.data.resourceId);
    }}>Refresh mention sync status</ActionButton>}
    {feed.isFetching && <p role="status">Loading Instagram mentions…</p>}
    {feed.isError && <p role="alert">{feed.error.message}</p>}
    {feed.data?.items?.length === 0 && <p>No mentions on this page.</p>}
    <ul className="space-y-2">{feed.data?.items?.map(item => <li key={item.id} className="rounded-xl border border-white/15 p-3">
      <p>{item.author && `@${item.author} · `}{item.type} {item.publishedAt}</p>
      <p>{item.contentNotRetained ? "Mention text is no longer retained." : item.content || "Mention text is unavailable."}</p>
      {item.permalink && /^https:\/\//i.test(item.permalink) &&
        <a href={item.permalink} className="underline" target="_blank" rel="noreferrer">Open mention on Instagram</a>}
      {!item.contentNotRetained && item.type === "caption" && item.mediaId && <LiveMention id={item.mediaId} kind="media" />}
      {!item.contentNotRetained && item.type === "comment" && item.commentId && <LiveMention id={item.commentId} kind="comment" />}
      {item.id && (item.type === "caption" || item.type === "comment") &&
        <MentionReply key={`${item.id}:${cursor}:${oldestFirst}:${limit}`} id={item.id} cursor={cursor}
          oldestFirst={oldestFirst} limit={limit} fieldClass={fieldClass} />}
    </li>)}</ul>
    {feed.data?.nextCursor && <ActionButton type="button" quiet
      onClick={() => setCursor(feed.data?.nextCursor ?? undefined)}>Next mentions</ActionButton>}
    {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First mentions page</ActionButton>}
  </div>;
}

function LiveMention({ id, kind }: { id: string; kind: "media" | "comment" }) {
  const live = useMutation({ mutationFn: () => readLiveInstagramMention(id, kind) });
  const mention = live.data;
  return <div className="space-y-1">
    <ActionButton type="button" quiet disabled={live.isPending} onClick={() => live.mutate()}>Read original mention</ActionButton>
    {live.isError && <p role="alert">{live.error.message}</p>}
    {mention && <div role="status">
      {mention.username && <p>@{mention.username}</p>}
      <p>{mention.text || "Instagram returned no mention text."}</p>
      {mention.timestamp && <time dateTime={mention.timestamp}>{new Date(mention.timestamp).toLocaleString()}</time>}
      <div className="flex flex-wrap gap-2">
        {mention.likeCount != null && <span>{mention.likeCount.toLocaleString()} likes</span>}
        {mention.commentsCount != null && <span>{mention.commentsCount.toLocaleString()} comments</span>}
        {mention.mediaUrl && /^https:\/\//i.test(mention.mediaUrl) &&
          <a href={mention.mediaUrl} className="underline" target="_blank" rel="noreferrer">View {mention.mediaType?.toLowerCase() || "media"}</a>}
      </div>
    </div>}
  </div>;
}

function MentionReply({ id, cursor, oldestFirst, limit, fieldClass }: {
  id: string; cursor: string | undefined; oldestFirst: boolean; limit: number; fieldClass: string
}) {
  const [text, setText] = useState("");
  const [attempt, setAttempt] = useState<{ text: string; requestId: string }>();
  const reply = useMutation({
    mutationFn: (request: InstagramMentionReplyRequest) => replyToInstagramMention(id, request),
    onSuccess: result => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        setAttempt(undefined);
        setText("");
      }
    }
  });
  return <form className="space-y-2" onSubmit={event => {
    event.preventDefault();
    const message = text.trim();
    if (!message) return;
    const requestId = attempt?.text === message ? attempt.requestId : crypto.randomUUID();
    setAttempt({ text: message, requestId });
    reply.mutate({ requestId, text: message, ...(cursor ? { cursor } : {}), oldestFirst, limit });
  }}>
    <label className="block">Reply to mention<textarea className={fieldClass} value={text} required maxLength={2200}
      onChange={event => setText(event.target.value)} /></label>
    <ActionButton type="submit" quiet disabled={reply.isPending || !text.trim()}>Send mention reply</ActionButton>
    {reply.isError && <p role="alert">{reply.error.message}</p>}
    {reply.isSuccess && <p role="status">{reply.data.state === "succeeded" || reply.data.state === "reconciled"
      ? "Reply sent." : "Instagram has yet to confirm the reply."}</p>}
  </form>;
}
