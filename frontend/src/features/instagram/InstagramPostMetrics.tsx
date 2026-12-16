import { useState } from "react";
import { useQuery } from "@tanstack/react-query";

import {
  getInstagramPostMetrics,
  type InstagramMetricCatalogEntry, type InstagramPostMetricQuery, type InstagramPostMetricRow
} from "@/api/instagramMetrics";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramPostMetrics({ fieldClass, catalog, username }: {
  fieldClass: string; catalog: InstagramMetricCatalogEntry | undefined; username: string | null | undefined;
}) {
  const [scope, setScope] = useState("account");
  const [query, setQuery] = useState<InstagramPostMetricQuery>();
  const report = useQuery({ queryKey: ["admin", "instagram", "post-metrics", username, query],
    queryFn: () => getInstagramPostMetrics(query ?? {}), enabled: Boolean(query) });
  const account = scope === "account";
  const changes = scope === "changes";
  return <section className="space-y-2" aria-label="Post metrics">
    <form className="grid gap-2 sm:grid-cols-2" onSubmit={event => {
      event.preventDefault();
      const form = new FormData(event.currentTarget);
      const filters: InstagramPostMetricQuery = {};
      if (changes) filters.changedSince = "now";
      if (scope === "stored") filters.postId = String(form.get("postIds")).trim();
      if (scope === "native") filters.platformPostId = String(form.get("postIds")).trim();
      for (const field of ["from", "to", "tags", "sort"] as const) {
        const value = String(form.get(field) ?? "").trim();
        if (value) filters[field] = value;
      }
      for (const field of ["metrics", "includes"] as const) {
        const values = form.getAll(field);
        if (values.length) filters[field] = values.join(",");
      }
      const group = form.get("group");
      if (group === "0" || group === "1" || group === "2" || group === "3")
        filters.group = Number(group) as NonNullable<InstagramPostMetricQuery["group"]>;
      const origin = form.get("origin");
      if (origin === "1" || origin === "2") filters.origin = origin === "1" ? 1 : 2;
      if (form.get("period") === "1") filters.period = 1;
      if (form.has("syncedOnly")) filters.syncedOnly = true;
      setQuery(filters);
    }}>
      <label>Post metrics for<select name="scope" value={scope} className={fieldClass} onChange={event => setScope(event.target.value)}>
        <option value="account">Posts for the connected account</option>
        <option value="stored">Stored post IDs</option><option value="native">Instagram media IDs</option>
        <option value="changes">Recent analytics changes</option>
      </select></label>
      {!account && !changes && <label>Post IDs (comma-separated)<input required name="postIds" maxLength={20100} className={fieldClass} /></label>}
      {!changes && <>
        <label>From<input type="date" name="from" className={fieldClass} /></label>
        <label>To<input type="date" name="to" className={fieldClass} /></label>
      </>}
      {!changes && <label>Group post metrics<select name="group" className={fieldClass}>
        <option value="">Individual publications</option><option value="0">Post</option>
        {account && <><option value="1">Publishing hour</option><option value="2">Post age</option><option value="3">Post format</option></>}
      </select></label>}
      {account && <>
        <label>Origin<select name="origin" className={fieldClass}>
          <option value="0">All posts</option><option value="1">Published through Vitreum</option><option value="2">Published outside Vitreum</option>
        </select></label>
        <label>Publication tags (comma-separated)<input name="tags" maxLength={4020} className={fieldClass} /></label>
        <label>Post sort<select name="sort" className={fieldClass}><option value="">Newest first</option>
          {catalog?.sorts?.map(sort => <option key={sort}>{sort}</option>)}
        </select></label>
        <label><input name="syncedOnly" type="checkbox" /> Synced posts only</label>
      </>}
      {!changes && !account && <label>Post period<select name="period" className={fieldClass}>
        <option value="0">Total</option><option value="1">By day for one post</option>
      </select></label>}
      <label>Post metrics<select name="metrics" multiple className={fieldClass}>
        {catalog?.metrics?.map(({ name }) => name && <option key={name}>{name}</option>)}
      </select></label>
      {!changes && <label>Include in post report<select name="includes" multiple className={fieldClass}>
        {catalog?.includes?.filter(({ name }) => account ? name !== "samples" : name !== "total")
          .map(({ name }) => name && <option key={name}>{name}</option>)}
      </select></label>}
      <ActionButton type="submit" disabled={report.isFetching}>{changes ? "Start reading changes" : "Load post metrics"}</ActionButton>
    </form>
    {report.isError && <p role="alert">{report.error.message}</p>}
    {report.data && <>
      {report.data.from && report.data.to && <p>{report.data.from} to {report.data.to}{report.data.stale && " · Provider data is stale"}</p>}
      {report.data.refreshRequested && <p role="status">Instagram analytics refresh requested.</p>}
      {report.data.total != null && <p>{report.data.total} posts</p>}
      {report.data.missingIds?.length ? <p>Unavailable posts {report.data.missingIds.join(", ")}</p> : null}
      {report.data.items?.length ? <ul className="space-y-2">{report.data.items.map((row, index) =>
        <PostMetricResult key={index} row={row} />)}</ul> : <p>{report.data.changeCursor ? "No newer analytics changes." : "No post metrics for this range."}</p>}
    </>}
    {report.data?.nextCursor && <ActionButton type="button" quiet onClick={() => {
      if (report.data?.nextCursor) setQuery({ ...query, cursor: report.data.nextCursor });
    }}>Next post metrics</ActionButton>}
    {query?.cursor && <ActionButton type="button" quiet onClick={() => {
      const { cursor, ...filters } = query;
      if (cursor) setQuery(filters);
    }}>First post metrics page</ActionButton>}
    {report.data?.changeCursor && <ActionButton type="button" quiet disabled={report.isFetching} onClick={() => {
      if (report.data?.changeCursor) {
        if (report.data.changeCursor === query?.changedSince) void report.refetch();
        else setQuery({ ...query, changedSince: report.data.changeCursor });
      }
    }}>{report.data.hasMoreChanges ? "Next analytics changes" : "Check for newer analytics changes"}</ActionButton>}
  </section>;
}

function PostMetricResult({ row }: { row: InstagramPostMetricRow }) {
  return <li className="space-y-1 rounded border border-white/15 p-2">
    <p>{row.content?.caption || row.group || row.nativeId || row.externalId || row.id || "Post"}
      {row.period && ` · ${row.period}`}{row.deleted && " · Removed"}</p>
    {row.permalink?.startsWith("https://") && <a className="underline" href={row.permalink} target="_blank" rel="noreferrer">Open post on Instagram</a>}
    {row.status && <p>{row.status}{row.statusReason && ` · ${row.statusReason}`}</p>}
    {row.postCount != null && <p>{row.postCount} publications</p>}
    <ul className="flex flex-wrap gap-2">{row.values?.map(metric => <li key={metric.name}>
      {metric.name} {metric.value?.toLocaleString() ?? "—"}</li>)}</ul>
    {row.content?.contentNotRetained && <p>Post content is no longer available.</p>}
    {row.content?.media?.length ? <ul>
      {row.content.media.map((media, index) => <li key={index}>{media.url?.startsWith("https://") ?
        <a className="underline" href={media.url} target="_blank" rel="noreferrer">{media.altText || `Open ${media.type ?? "media"} ${index + 1}`}</a> :
        media.unavailableReason ?? media.availability ?? "Media unavailable"}</li>)}
    </ul> : null}
    {row.authenticity && <details>
      <summary>Authenticity score {row.authenticity.score}</summary>
      <p>Confidence {row.authenticity.confidence} · {row.authenticity.sampleCount} samples · {row.authenticity.computedAt}</p>
      <ul>{row.authenticity.signals?.map(signal => <li key={signal.code}>{signal.code} {signal.weight}</li>)}</ul>
    </details>}
    {row.samples?.length ? <details>
      <summary>Analytics snapshots</summary>
      <ul>{row.samples.map(sample => <li key={sample.syncedAt}>{sample.syncedAt} · {sample.views ?? "—"} views · {sample.likes ?? "—"} likes
        {" · "}{sample.comments ?? "—"} comments · {sample.shares ?? "—"} shares · {sample.saves ?? "—"} saves
        {" · "}{sample.watchSeconds ?? "—"} seconds watched · {sample.completionRate ?? "—"} completion rate</li>)}</ul>
    </details> : null}
  </li>;
}
