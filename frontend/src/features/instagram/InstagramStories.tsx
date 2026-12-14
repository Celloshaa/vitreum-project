import { useState } from "react";
import { useQuery } from "@tanstack/react-query";

import { getInstagramStories, type InstagramStoriesQuery } from "@/api/instagramStories";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramStories({ username }: { username: string | null | undefined }) {
  const [open, setOpen] = useState(false);
  return <details className="text-left" onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Instagram stories and live broadcasts</summary>
    {open && <StoryFeed username={username} />}
  </details>;
}

function StoryFeed({ username }: { username: string | null | undefined }) {
  const [selection, setSelection] = useState("active");
  const [query, setQuery] = useState<InstagramStoriesQuery>();
  const stories = useQuery({
    queryKey: ["admin", "instagram", "stories", username, query],
    queryFn: () => getInstagramStories(query ?? {}),
    enabled: Boolean(query)
  });
  return <div>
    <form className="space-y-2" onSubmit={event => {
      event.preventDefault();
      const limit = String(new FormData(event.currentTarget).get("retainedLimit") ?? "");
      const next: InstagramStoriesQuery = selection === "live" ? { feed: 1 } : {
        feed: 0, ...(selection === "retained" ? { includeExpired: true, ...(limit ? { retainedLimit: Number(limit) } : {}) } : {})
      };
      if (query && JSON.stringify(query) === JSON.stringify(next)) void stories.refetch();
      else setQuery(next);
    }}>
      <label className="block">Show <select className="rounded border bg-background px-2 py-1" value={selection}
        onChange={event => setSelection(event.target.value)}>
        <option value="active">Active stories</option>
        <option value="retained">Active and retained stories</option>
        <option value="live">Live broadcasts</option>
      </select></label>
      {selection === "retained" && <label className="block">Retained story limit
        <input className="rounded border bg-background px-2 py-1" name="retainedLimit" type="number" min={1} max={500}
          placeholder="100" />
      </label>}
      {selection === "live" && <p>Live broadcasts require an Instagram account connected through Facebook Login.</p>}
      <ActionButton type="submit" disabled={stories.isFetching}>Load Instagram media</ActionButton>
    </form>
    {stories.isFetching && <p role="status">Loading Instagram media…</p>}
    {stories.isError && <p role="alert">{stories.error.message}</p>}
    {stories.data?.length === 0 && <p>No Instagram media in this feed.</p>}
    {stories.data?.length ? <ul className="space-y-2">{stories.data.map(item => <li key={item.id}>
      <p>{item.username ? `@${item.username} · ` : ""}{item.mediaProductType ?? item.mediaType ?? "Instagram media"}
        {item.expired && " · Retained"}{item.timestamp && ` · ${item.timestamp}`}</p>
      {item.permalink && <a className="underline" href={item.permalink} target="_blank" rel="noreferrer">Open on Instagram</a>}
      {item.mediaUrl && <a className="ml-2 underline" href={item.mediaUrl} target="_blank" rel="noreferrer">View media</a>}
      {item.metrics?.length ? <dl>{item.metrics.map(metric => <div key={metric.name} className="flex gap-2">
        <dt>{metric.name}</dt><dd>{metric.value?.toLocaleString()}</dd>
      </div>)}</dl> : null}
    </li>)}</ul> : null}
  </div>;
}
