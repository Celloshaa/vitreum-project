import { useState } from "react";
import { useQuery } from "@tanstack/react-query";

import { listInstagramPublishedMedia } from "@/api/instagramPublishedMedia";
import { ActionButton } from "@/shared/ActionButton";

type Props = { username: string | null | undefined; fieldClass: string };

export function InstagramPublishedMedia(props: Props) {
  const [open, setOpen] = useState(false);
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Live Instagram posts and photo tags</summary>
    {open && <PublishedMedia {...props} />}
  </details>;
}

function PublishedMedia({ username, fieldClass }: Props) {
  const [type, setType] = useState<"posts" | "photo-tags">("posts");
  const [limit, setLimit] = useState(25);
  const [cursor, setCursor] = useState<string>();
  const posts = useQuery({ queryKey: ["admin", "instagram", "published-media", username, type, limit, cursor],
    queryFn: () => listInstagramPublishedMedia(type, limit, cursor) });
  return <div className="space-y-2">
    <label className="block">Instagram media feed<select className={fieldClass} value={type} onChange={event => {
      setType(event.target.value === "photo-tags" ? "photo-tags" : "posts");
      setLimit(25);
      setCursor(undefined);
    }}>
      <option value="posts">Recent posts on Instagram</option>
      <option value="photo-tags">Posts that photo-tag this account</option>
    </select></label>
    {type === "photo-tags" && <p>Photo tags require an Instagram account connected through Facebook Login.</p>}
    <form className="flex items-end gap-2" onSubmit={event => {
      event.preventDefault();
      const count = Number(new FormData(event.currentTarget).get("limit"));
      setLimit(count);
      setCursor(undefined);
      if (count === limit && !cursor) void posts.refetch();
    }}>
      <label className="block">Results per page<input key={type} className={fieldClass} type="number" name="limit" required
        min={1} max={type === "photo-tags" ? 50 : 100} defaultValue={limit} /></label>
      <ActionButton type="submit" quiet disabled={posts.isFetching}>Load posts</ActionButton>
    </form>
    {posts.isFetching && <p role="status">Loading Instagram media…</p>}
    {posts.isError && <p role="alert">{posts.error.message}</p>}
    {posts.data?.items?.length === 0 && <p>No posts on this page.</p>}
    <ul className="space-y-2">{posts.data?.items?.map(post => <li className="rounded-xl border border-white/15 p-3" key={post.id}>
      <p>{post.caption || post.mediaProductType || post.mediaType || "Instagram post"}</p>
      {post.username && <p>@{post.username}</p>}
      {post.publishedAt && <time dateTime={post.publishedAt}>{post.publishedAt}</time>}
      {post.id && <p>Instagram post ID {post.id}</p>}
      {post.likes != null && <span className="mr-2">{post.likes} likes</span>}
      {post.comments != null && <span className="mr-2">{post.comments} comments</span>}
      {post.shares != null && <span>{post.shares} shares</span>}
      {https(post.permalink) && <a className="block underline" href={post.permalink ?? ""} target="_blank" rel="noreferrer">Open on Instagram</a>}
      {https(post.mediaUrl ?? post.thumbnail) && <a className="block underline" href={post.mediaUrl ?? post.thumbnail ?? ""}
        target="_blank" rel="noreferrer">View media</a>}
    </li>)}</ul>
    {posts.data?.nextCursor && <ActionButton type="button" quiet
      onClick={() => setCursor(posts.data?.nextCursor ?? undefined)}>Next media page</ActionButton>}
    {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First media page</ActionButton>}
  </div>;
}

function https(value: string | null | undefined) {
  if (!value) return false;
  try {
    const url = new URL(value);
    return url.protocol === "https:" && !url.username && !url.password;
  } catch {
    return false;
  }
}
