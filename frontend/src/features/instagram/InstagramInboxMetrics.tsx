import { useState } from "react";
import { useQuery } from "@tanstack/react-query";

import { getInstagramInboxMetrics, type InstagramInboxMetricQuery } from "@/api/instagramMetrics";
import { ActionButton } from "@/shared/ActionButton";

type Catalog = {
  metrics?: { name?: string | null }[] | null;
  groups?: { name?: string | null }[] | null;
  sorts?: string[] | null;
  includes?: { name?: string | null }[] | null;
};

export function InstagramInboxMetrics({ fieldClass, catalog, username }: {
  fieldClass: string; catalog: Catalog | undefined; username: string | null | undefined;
}) {
  const [submitted, setSubmitted] = useState<InstagramInboxMetricQuery>();
  const [cursor, setCursor] = useState<string>();
  const report = useQuery({
    queryKey: ["admin", "instagram", "inbox-metrics", username, submitted, cursor],
    queryFn: () => getInstagramInboxMetrics({ ...submitted, ...(cursor ? { cursor } : {}) }),
    enabled: Boolean(submitted)
  });
  const columns = [...new Set(report.data?.items?.flatMap(row => row.values?.flatMap(metric => metric.name ? [metric.name] : []) ?? []) ?? [])];

  return <section className="space-y-2" aria-label="Inbox analytics">
    <form className="grid gap-2 sm:grid-cols-2" onSubmit={event => {
      event.preventDefault();
      const form = new FormData(event.currentTarget);
      const filters: InstagramInboxMetricQuery = {};
      for (const field of ["from", "to", "conversationIds", "source", "sort"] as const) {
        const value = String(form.get(field) ?? "").trim();
        if (value) filters[field] = value;
      }
      for (const field of ["metrics", "groups", "includes"] as const) {
        const values = form.getAll(field);
        if (values.length) filters[field] = values.join(",");
      }
      const period = form.get("period");
      if (period === "0" || period === "1" || period === "2") filters.period = Number(period) as 0 | 1 | 2;
      const limit = form.get("limit");
      if (limit) filters.limit = Number(limit);
      setCursor(undefined);
      setSubmitted(filters);
    }}>
      <label>From<input type="date" name="from" className={fieldClass} /></label>
      <label>To<input type="date" name="to" className={fieldClass} /></label>
      <label>Conversation IDs (comma-separated)<input name="conversationIds" className={fieldClass} maxLength={6500} /></label>
      <label>Message source (optional)<input name="source" className={fieldClass} maxLength={40} placeholder="api or broadcast" /></label>
      <label>Metrics<select name="metrics" multiple className={fieldClass}>
        {catalog?.metrics?.map(({ name }) => name && <option key={name}>{name}</option>)}
      </select></label>
      <label>Group by (up to two)<select name="groups" multiple className={fieldClass}>
        {catalog?.groups?.map(({ name }) => name && <option key={name}>{name}</option>)}
      </select></label>
      <label>Period<select name="period" className={fieldClass}>
        <option value="0">Total</option><option value="1">Day</option><option value="2">Week</option>
      </select></label>
      <label>Sort<select name="sort" className={fieldClass}>
        <option value="">Default order</option>
        {catalog?.sorts?.map(sort => <option key={sort}>{sort}</option>)}
      </select></label>
      <label>Include<select name="includes" multiple className={fieldClass}>
        {catalog?.includes?.map(({ name }) => name && <option key={name}>{name}</option>)}
      </select></label>
      <label>Page size (optional)<input name="limit" type="number" min={1} max={1000} className={fieldClass} /></label>
      <ActionButton type="submit" disabled={report.isFetching}>Load inbox metrics</ActionButton>
    </form>
    {report.isError && <p role="alert">{report.error.message}</p>}
    {report.data && <>
      <p>{report.data.from} to {report.data.to}{report.data.stale && " · Provider data is stale"}</p>
      {report.data.total != null && <p>{report.data.totalIsCapped && "At least "}{report.data.total} conversations</p>}
      {report.data.items?.length ? <div className="overflow-x-auto">
        <table className="text-sm">
          <thead><tr><th scope="col">Period</th><th scope="col">Group</th>
            {columns.map(column => <th key={column} scope="col" className="p-2">{column}</th>)}</tr></thead>
          <tbody>{report.data.items.map((row, index) => <tr key={index}>
            <td>{row.date}</td>
            <td className="p-2">{[row.accountName ?? row.accountUsername, row.participantName ?? row.participantUsername ?? row.conversationId,
              row.source, row.dayOfWeek != null && row.hour != null && `Day ${row.dayOfWeek} at ${row.hour}:00 UTC`,
              row.responseTimeBucket].filter(Boolean).join(" · ") || "All"}</td>
            {columns.map(column => <td key={column} className="p-2 tabular-nums">{row.values?.find(metric => metric.name === column)?.value?.toLocaleString() ?? "—"}</td>)}
          </tr>)}</tbody>
        </table>
      </div> : <p>No inbox metrics for this range.</p>}
    </>}
    {report.data?.nextCursor && <ActionButton type="button" quiet onClick={() => setCursor(report.data?.nextCursor ?? undefined)}>Next inbox metrics</ActionButton>}
    {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First inbox metrics page</ActionButton>}
  </section>;
}
