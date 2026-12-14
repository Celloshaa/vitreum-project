import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import {
  getInstagramExternalSync, listInstagramExternalPosts, syncInstagramExternalPosts,
  type InstagramExternalPostRow, type InstagramExternalPostsSyncRequest
} from "@/api/instagramExternalPosts";
import { ActionButton } from "@/shared/ActionButton";

const externalPostsKey = ["admin", "instagram", "external-posts"] as const;

export function InstagramExternalPosts({ fieldClass }: { fieldClass: string }) {
  const [open, setOpen] = useState(false);
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Posts published outside Vitreum</summary>
    {open && <ExternalPosts fieldClass={fieldClass} />}
  </details>;
}

function ExternalPosts({ fieldClass }: { fieldClass: string }) {
  const [cursor, setCursor] = useState<string>();
  const posts = useQuery({ queryKey: [...externalPostsKey, cursor], queryFn: () => listInstagramExternalPosts(cursor) });
  return <div className="space-y-2">
    <ExternalPostsSync fieldClass={fieldClass} />
    {posts.isFetching && <p role="status">Loading Instagram posts…</p>}
    {posts.isError && <p role="alert">{posts.error.message}</p>}
    {posts.data?.total != null && <p>{posts.data.totalIsLowerBound ? "At least " : ""}{posts.data.total} posts</p>}
    {posts.data?.items?.length === 0 && <p>No posts on this page.</p>}
    <ul className="grid gap-2">
      {posts.data?.items?.map(post => <ExternalPost key={post.id} post={post} />)}
    </ul>
    {posts.data?.nextCursor && <ActionButton type="button" quiet
      onClick={() => setCursor(posts.data?.nextCursor ?? undefined)}>Next external posts</ActionButton>}
    {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First page of external posts</ActionButton>}
  </div>;
}

function ExternalPost({ post }: { post: InstagramExternalPostRow }) {
  const permalink = httpsLink(post.permalink);
  return <li className="space-y-1 rounded-xl border border-white/15 p-3">
    <p>{post.caption || (post.contentNotRetained ? "Caption no longer available" : post.mediaProductType || post.mediaType || "Instagram post")}</p>
    {post.publishedAt && <time dateTime={post.publishedAt}>{new Date(post.publishedAt).toLocaleString()}</time>}
    {post.aiGenerated && <p>AI-generated content</p>}
    {post.sharedToFeed && <p>Shared to feed</p>}
    {post.audioType && <p>Audio {post.audioType.replaceAll("_", " ")}</p>}
    {permalink && <a className="block underline" href={permalink} target="_blank" rel="noreferrer">Open post on Instagram</a>}
    {post.platformPostId && <p className="break-all text-sm">Instagram post ID {post.platformPostId}</p>}
    <ul className="flex flex-wrap gap-2">
      {post.media?.map((media, index) => {
        const url = httpsLink(media.url);
        const thumbnail = httpsLink(media.thumbnail ?? post.thumbnail ?? (media.type === "image" ? media.url : undefined));
        return <li key={index}>
          {thumbnail && <img className="h-20 w-20 rounded-lg object-cover" src={thumbnail} alt={media.altText ?? ""}
            loading="lazy" referrerPolicy="no-referrer" />}
          {url ? <a href={url} className="underline" target="_blank" rel="noreferrer">Open {media.type ?? "media"} {index + 1}</a>
            : <span>{media.unavailableReason ?? media.status ?? "Media unavailable"}</span>}
        </li>;
      })}
    </ul>
  </li>;
}

function ExternalPostsSync({ fieldClass }: { fieldClass: string }) {
  const client = useQueryClient();
  const [target, setTarget] = useState("recent");
  const [submitted, setSubmitted] = useState<{ intent: string; requestId: string }>();
  const [jobId, setJobId] = useState<string>();
  const start = useMutation({
    mutationFn: (body: InstagramExternalPostsSyncRequest) => syncInstagramExternalPosts(body),
    onSuccess: receipt => {
      if (receipt.state === "succeeded" && receipt.jobId) {
        setSubmitted(undefined);
        setJobId(receipt.jobId);
      }
    }
  });
  const status = useQuery({
    queryKey: ["admin", "instagram", "external-post-sync", jobId],
    queryFn: async () => {
      if (!jobId) throw new Error("Missing Instagram sync job.");
      const state = await getInstagramExternalSync(jobId);
      if (state.state === "succeeded") await client.invalidateQueries({ queryKey: externalPostsKey });
      return state;
    },
    enabled: Boolean(jobId)
  });
  const active = status.data?.state === "queued" || status.data?.state === "running";
  return <form className="grid gap-2" onSubmit={event => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const url = String(form.get("url") ?? "").trim();
    const postId = String(form.get("postId") ?? "").trim();
    const intent = JSON.stringify([url, postId]);
    const requestId = submitted?.intent === intent ? submitted.requestId : crypto.randomUUID();
    setSubmitted({ intent, requestId });
    start.mutate({ requestId, ...(url ? { url } : {}), ...(postId ? { postId } : {}) });
  }}>
    <label>Sync target <select className={fieldClass} value={target} onChange={event => setTarget(event.target.value)}>
      <option value="recent">Recent posts</option>
      <option value="link">One post by link</option>
      <option value="id">One post by ID</option>
    </select></label>
    {target === "link" && <label>Instagram post link <input className={fieldClass} name="url" required maxLength={4096} /></label>}
    {target === "id" && <label>Instagram post ID <input className={fieldClass} name="postId" required maxLength={128} /></label>}
    <ActionButton type="submit" disabled={start.isPending || active || (Boolean(jobId) && status.isFetching)}>
      {start.isPending ? "Starting sync…" : "Sync Instagram posts"}
    </ActionButton>
    {start.isError && <p role="alert">{start.error.message}</p>}
    {start.isSuccess && !start.data.jobId && <p role="status">Instagram has yet to confirm the sync.</p>}
    {status.isError && <p role="alert">{status.error.message}</p>}
    {status.data && <div role="status" className="space-y-1">
      <p>Instagram sync {status.data.state}{active && status.data.total ? ` · ${status.data.done ?? 0}/${status.data.total}` : ""}</p>
      {status.data.postsFound != null && <p>Posts found {status.data.postsFound}</p>}
      {status.data.postsSynced != null && <p>Posts synced {status.data.postsSynced}</p>}
      {status.data.found === false && <p>That post was not found on the connected account.</p>}
      {status.data.skipped && <p>Instagram skipped this sync.</p>}
      {status.data.errorCodes?.length ? <p>{status.data.errorCodes.join(", ")}</p> : null}
    </div>}
    {jobId && (active || status.isError) && <ActionButton quiet type="button" disabled={status.isFetching}
      onClick={() => void status.refetch()}>Check sync status</ActionButton>}
  </form>;
}

function httpsLink(value?: string | null) {
  if (!value) return undefined;
  try {
    const url = new URL(value);
    return url.protocol === "https:" && !url.username && !url.password ? url.href : undefined;
  } catch {
    return undefined;
  }
}
