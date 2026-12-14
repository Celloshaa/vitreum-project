import { useState } from "react";
import { useQuery } from "@tanstack/react-query";

import {
  getInstagramAccountMetrics, getInstagramMetricCatalog, type InstagramAccountMetricQuery, type InstagramMetricArea
} from "@/api/instagramMetrics";
import { ActionButton } from "@/shared/ActionButton";
import { InstagramInboxMetrics } from "./InstagramInboxMetrics";
import { InstagramInsights } from "./InstagramInsights";
import { InstagramPostMetrics } from "./InstagramPostMetrics";
import { InstagramTracking } from "./InstagramTracking";

const areas = ["Account", "Posts", "Live insights", "Inbox", "Tracking definitions"] as const;
const periods = ["Total", "Day", "Week", "Month"] as const;
const fieldClass = "block max-w-full rounded-lg border border-white/15 bg-background px-2 py-1 text-foreground";

export function InstagramMetrics({ username }: { username: string | null | undefined }) {
  const [open, setOpen] = useState(false);
  return <details className="text-left" onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Instagram analytics</summary>
    {open && <MetricReports username={username} />}
  </details>;
}

function MetricReports({ username }: { username: string | null | undefined }) {
  const [area, setArea] = useState<InstagramMetricArea>(0);
  const [accountQuery, setAccountQuery] = useState<InstagramAccountMetricQuery>();
  const catalog = useQuery({ queryKey: ["admin", "instagram", "metric-catalog", username, area],
    queryFn: () => getInstagramMetricCatalog(area) });
  const report = useQuery({
    queryKey: ["admin", "instagram", "account-metrics", username, accountQuery],
    queryFn: () => getInstagramAccountMetrics(accountQuery ?? {}),
    enabled: area === 0 && Boolean(accountQuery)
  });
  const definition = catalog.data?.[0];
  const columns = [...new Set(report.data?.items?.flatMap(row => row.values?.flatMap(metric => metric.name ? [metric.name] : []) ?? []) ?? [])];
  return <div className="space-y-3">
    <label>Metric area <select className={fieldClass} value={area}
      onChange={event => setArea(Number(event.target.value) as InstagramMetricArea)}>
      {areas.map((label, index) => <option key={label} value={index}>{label}</option>)}
    </select></label>
    {catalog.isFetching && <p role="status">Loading available metrics…</p>}
    {catalog.isError && <p role="alert">{catalog.error.message}</p>}
    {definition?.metrics?.length ? <details>
      <summary className="cursor-pointer">Metric definitions</summary>
      {definition.maximumDays != null && <p>Maximum window {definition.maximumDays} days</p>}
      <dl className="space-y-2">
        {definition.metrics.map(metric => <div key={metric.name}>
          <dt className="font-medium">{metric.name} {metric.unit && `(${metric.unit})`}</dt>
          <dd>{metric.description}</dd>
          {metric.freshness && <dd>{metric.freshness}</dd>}
        </div>)}
      </dl>
    </details> : null}
    {area === 2 && <InstagramInsights username={username} metrics={definition?.metrics ?? []} fieldClass={fieldClass} />}
    {area === 1 && <>
      <InstagramPostMetrics username={username} catalog={definition} fieldClass={fieldClass} />
      <InstagramTracking username={username} fieldClass={fieldClass} />
    </>}
    {area === 3 && <InstagramInboxMetrics username={username} catalog={definition} fieldClass={fieldClass} />}
    {area === 0 && <>
      <form className="grid gap-2 sm:grid-cols-2" onSubmit={event => {
        event.preventDefault();
        const values = new FormData(event.currentTarget);
        const from = String(values.get("from") ?? "");
        const to = String(values.get("to") ?? "");
        const metrics = values.getAll("metrics").join(",");
        setAccountQuery({
          ...(from ? { from } : {}), ...(to ? { to } : {}), ...(metrics ? { metrics } : {}),
          period: Number(values.get("period")) as NonNullable<InstagramAccountMetricQuery["period"]>,
          group: Number(values.get("group")) as NonNullable<InstagramAccountMetricQuery["group"]>,
          attribution: Number(values.get("attribution")) as NonNullable<InstagramAccountMetricQuery["attribution"]>
        });
      }}>
        <label>From date <input className={fieldClass} type="date" name="from" /></label>
        <label>To date <input className={fieldClass} type="date" name="to" /></label>
        <label>Metrics <select className={fieldClass} name="metrics" multiple>
          {definition?.metrics?.map(metric => metric.name && <option key={metric.name} value={metric.name}>{metric.name}</option>)}
        </select></label>
        <label>Time period <select className={fieldClass} name="period">
          {periods.map((label, index) => <option key={label} value={index}>{label}</option>)}
        </select></label>
        <label>Group by <select className={fieldClass} name="group">
          <option value="0">Account</option><option value="1">Platform</option><option value="2">Whole account</option>
        </select></label>
        <label>Attribute interactions by <select className={fieldClass} name="attribution">
          <option value="0">Post publication date</option><option value="1">Date received</option>
        </select></label>
        <ActionButton type="submit" disabled={report.isFetching}>Load account metrics</ActionButton>
      </form>
      {report.isFetching && <p role="status">Loading account metrics…</p>}
      {report.isError && <p role="alert">{report.error.message}</p>}
      {report.data && <>
        <p>Reporting period {report.data.from} to {report.data.to}</p>
        {report.data.stale && <p role="status">Metrics awaiting refresh{report.data.staleSince && ` since ${report.data.staleSince}`}</p>}
        {report.data.items?.length === 0 ? <p>No metrics for this period.</p> :
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead><tr><th scope="col">Date</th>{columns.map(column => <th scope="col" className="p-2" key={column}>{column}</th>)}</tr></thead>
              <tbody>{report.data.items?.map((row, index) => <tr key={index}>
                <th scope="row">{row.date}</th>
                {columns.map(column => <td className="p-2 tabular-nums" key={column}>
                  {row.values?.find(metric => metric.name === column)?.value?.toLocaleString() ?? "—"}
                </td>)}
              </tr>)}</tbody>
            </table>
          </div>}
        {report.data.nextCursor && <ActionButton type="button" quiet
          onClick={() => {
            const cursor = report.data?.nextCursor;
            if (cursor) setAccountQuery({ ...accountQuery, cursor });
          }}>Next account metrics</ActionButton>}
      </>}
    </>}
  </div>;
}
