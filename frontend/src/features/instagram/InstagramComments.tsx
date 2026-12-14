import { useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  changeInstagramComment, listInstagramCommentedMedia, listInstagramComments,
  type InstagramCommentChange, type InstagramCommentFilters
} from "@/api/instagramComments";
import { ActionButton } from "@/shared/ActionButton";
import { InstagramMessageOptions, readMessageOptions } from "./InstagramMessageOptions";

type Choice = { action: NonNullable<InstagramCommentChange["action"]>; label: string; commentId?: string };
const commentKey = ["admin", "instagram", "comments"] as const;
const fieldClass = "w-full rounded-xl border border-white/20 bg-black/20 px-3 py-2 text-foreground";

function CommentThread({ postId }: { postId: string }) {
  const client = useQueryClient();
  const [parent, setParent] = useState<{ id: string; message?: string | null }>();
  const [cursor, setCursor] = useState<string>();
  const [choice, setChoice] = useState<Choice>();
  const [notice, setNotice] = useState<string>();
  const [intent, setIntent] = useState<{ value: string; requestId: string }>();
  const list = useQuery({
    queryKey: [...commentKey, "thread", postId, parent?.id, cursor],
    queryFn: () => listInstagramComments({ postId, ...(parent ? { parentCommentId: parent.id } : {}), ...(cursor ? { cursor } : {}) })
  });
  const change = useMutation({ mutationFn: (command: InstagramCommentChange) => changeInstagramComment(command) });

  function choose(action: Choice) {
    setChoice(action);
    setNotice(undefined);
    change.reset();
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!choice) return;
    const data = new FormData(event.currentTarget);
    const text = String(data.get("text") ?? "").trim();
    const interactive = choice.action === 2 ? readMessageOptions(data)?.interactive : undefined;
    const body = { action: choice.action, postId, ...(choice.commentId ? { commentId: choice.commentId } : {}),
      ...(text ? { text } : {}), ...(interactive ? { interactive } : {}) };
    const value = JSON.stringify(body);
    const requestId = intent?.value === value ? intent.requestId : crypto.randomUUID();
    setIntent({ value, requestId });
    const result = await change.mutateAsync({ ...body, requestId }).catch(() => undefined);
    if (result?.state === "succeeded" || result?.state === "reconciled") {
      setIntent(undefined);
      setChoice(undefined);
      setNotice("Instagram confirmed the comment action.");
      await client.invalidateQueries({ queryKey: commentKey });
    }
  }

  return <section className="space-y-3">
    <h3 className="font-medium">{parent ? "Comment replies" : "Post comments"}</h3>
    {parent ? <>
      <p>{parent.message}</p>
      <button type="button" className="underline" onClick={() => { setParent(undefined); setCursor(undefined); }}>Back to post comments</button>
    </> : <ActionButton type="button" quiet onClick={() => choose({ action: 0, label: "Post comment" })}>Write a comment</ActionButton>}
    {list.isPending && <p role="status">Loading comments…</p>}
    {list.isError && <p role="alert">{list.error.message}</p>}
    {list.data?.items?.length === 0 && <p>No comments on this page.</p>}
    <ul className="space-y-2">
      {list.data?.items?.map(row => {
        const id = row.id;
        if (!id) return null;
        const actions: Choice[] = [];
        if (row.canReply) actions.push({ action: 1, label: "Reply publicly", commentId: id },
          { action: 2, label: "Reply in a DM", commentId: id });
        if (row.canHide) actions.push({ action: row.hidden ? 4 : 3, label: row.hidden ? "Unhide comment" : "Hide comment", commentId: id });
        if (row.canDelete) actions.push({ action: 5, label: "Delete comment", commentId: id });
        if (row.canLike) actions.push({ action: row.liked ? 7 : 6, label: row.liked ? "Unlike comment" : "Like comment", commentId: id });
        return <li key={id} className="rounded-xl border border-white/15 p-3">
          <p className="text-sm text-foreground/65">{row.author || "Instagram account"}</p>
          <p className="whitespace-pre-wrap">{row.message}</p>
          <div className="flex flex-wrap gap-3">
            {!parent && (row.replyCount ?? 0) > 0 && <button type="button" className="underline"
              onClick={() => { setParent({ id, message: row.message ?? null }); setCursor(undefined); setChoice(undefined); }}>
              View replies
            </button>}
            {actions.map(action => <button key={action.action} type="button" className="underline" disabled={change.isPending}
              onClick={() => choose(action)}>{action.label}</button>)}
          </div>
        </li>;
      })}
    </ul>
    {list.data?.nextCursor && <ActionButton type="button" quiet onClick={() => setCursor(list.data?.nextCursor ?? undefined)}>Next comments</ActionButton>}
    {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First comments</ActionButton>}
    {choice && <form key={`${choice.action}:${choice.commentId ?? postId}`} className="space-y-2" onSubmit={(event) => void submit(event)}>
      {choice.action <= 2 && <label className="block"><span>{choice.label}</span>
        <textarea name="text" className={fieldClass} maxLength={2200} required rows={3} />
      </label>}
      {choice.action === 2 && <>
        <p>Instagram allows one private reply within seven days. Buttons may be refused for non-followers.</p>
        <InstagramMessageOptions privateReply />
      </>}
      {choice.action === 5 && <p>Permanently delete this comment on Instagram?</p>}
      <ActionButton type="submit" disabled={change.isPending}>
        {choice.action === 5 ? "Confirm deletion" : choice.action === 2 ? "Send private reply" : "Confirm comment action"}
      </ActionButton>
      <ActionButton type="button" quiet disabled={change.isPending} onClick={() => setChoice(undefined)}>Cancel</ActionButton>
      {change.isError && <p role="alert">{change.error.message}</p>}
      {change.isSuccess && <p role="status">The comment action is unconfirmed.</p>}
    </form>}
    {notice && <p role="status">{notice}</p>}
  </section>;
}

export function InstagramComments() {
  const [filters, setFilters] = useState<InstagramCommentFilters>();
  const [postId, setPostId] = useState<string>();
  const posts = useQuery({
    queryKey: [...commentKey, "posts", filters],
    queryFn: () => listInstagramCommentedMedia(filters ?? {}),
    enabled: filters !== undefined
  });

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const fields = new FormData(event.currentTarget);
    const minimum = String(fields.get("minimumComments") ?? "");
    const since = String(fields.get("since") ?? "");
    const sort = Number(fields.get("sort"));
    setPostId(undefined);
    setFilters({
      ...(minimum ? { minimumComments: Number(minimum) } : {}),
      ...(since ? { since: new Date(since).toISOString() } : {}),
      sort: sort === 1 || sort === 2 || sort === 3 ? sort : 0
    });
  }

  return <details>
    <summary className="cursor-pointer">Instagram comments</summary>
    <form className="my-3 flex flex-wrap items-end gap-3" onSubmit={search}>
      <label><span>Minimum comments</span><input name="minimumComments" type="number" min="0" defaultValue="1" className={fieldClass} /></label>
      <label><span>Posted since</span><input name="since" type="date" className={fieldClass} /></label>
      <label><span>Post order</span><select name="sort" className={fieldClass}>
        <option value="0">Newest</option><option value="1">Oldest</option>
        <option value="2">Most comments</option><option value="3">Fewest comments</option>
      </select></label>
      <ActionButton type="submit" disabled={posts.isFetching}>Find posts with comments</ActionButton>
    </form>
    {posts.isError && <p role="alert">{posts.error.message}</p>}
    {posts.data?.items?.length === 0 && <p>No posts on this page.</p>}
    <ul className="space-y-2">
      {posts.data?.items?.map(post => post.id && <li key={post.id}>
        <button className="underline" type="button" onClick={() => setPostId(post.id ?? undefined)}>
          {post.caption || "Instagram post"} ({post.commentCount ?? 0})
        </button>
      </li>)}
    </ul>
    {posts.data?.nextCursor && <ActionButton type="button" quiet onClick={() => {
      const cursor = posts.data?.nextCursor;
      if (cursor) setFilters({ ...filters, cursor });
    }}>Next posts with comments</ActionButton>}
    <form className="flex flex-wrap items-end gap-3" onSubmit={(event) => {
      event.preventDefault();
      const id = String(new FormData(event.currentTarget).get("postId") ?? "").trim();
      if (id) setPostId(id);
    }}>
      <label><span>Instagram media ID</span><input name="postId" className={fieldClass} pattern="[0-9]+" maxLength={256} required /></label>
      <ActionButton type="submit" quiet>Open post by media ID</ActionButton>
    </form>
    {postId && <CommentThread key={postId} postId={postId} />}
  </details>;
}
