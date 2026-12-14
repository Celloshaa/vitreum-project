import { useState } from "react";
import { useQuery } from "@tanstack/react-query";

import { getInstagramInsights, type InstagramInsightQuery } from "@/api/instagramMetrics";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramInsights({ username, metrics, fieldClass }: {
  username: string | null | undefined; metrics: readonly { name?: string | null }[]; fieldClass: string
}) {
  const [scope, setScope] = useState("account");
  const [group, setGroup] = useState("");
  const [query, setQuery] = useState<InstagramInsightQuery>();
  const report = useQuery({ queryKey: ["admin", "instagram", "live-insights", username, query],
    queryFn: () => getInstagramInsights(query ?? {}), enabled: Boolean(query) });
  const grouped = scope === "account" && group !== "";
  const labels = ["Audience demographics", "Followers online by hour", "Content type", "Follower status", "Profile contact button"];
  return <div className="space-y-2">
    <form className="grid gap-2 sm:grid-cols-2" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      const from = String(fields.get("from") ?? "");
      const to = String(fields.get("to") ?? "");
      const platformPostId = String(fields.get("platformPostId") ?? "").trim();
      const breakdown = String(fields.get("breakdown") ?? "").trim();
      const names = fields.getAll("metrics").join(",");
      const period = fields.get("period") === "1" ? 1 : 0;
      const timeframe = fields.get("timeframe");
      setQuery({
        ...(from ? { from } : {}), ...(to ? { to } : {}), ...(names ? { metrics: names } : {}),
        ...(grouped && group === "1" ? {} : { period }),
        ...(platformPostId ? { platformPostId } : {}),
        ...(grouped ? { group: Number(group) as NonNullable<InstagramInsightQuery["group"]> } : {}),
        ...(breakdown ? { breakdown } : {}),
        ...(timeframe === "0" || timeframe === "1" ? { timeframe: timeframe === "0" ? 0 : 1 } : {})
      });
    }}>
      <label>Report for <select className={fieldClass} value={scope} onChange={event => setScope(event.target.value)}>
        <option value="account">Instagram account</option><option value="post">Instagram post or Story</option>
      </select></label>
      {scope === "post" && <label>Instagram media ID<input className={fieldClass} required name="platformPostId" maxLength={200} /></label>}
      {scope === "account" && <label>Live insights breakdown<select className={fieldClass} value={group}
        onChange={event => setGroup(event.target.value)}>
        <option value="">None</option>
        {labels.map((label, index) => <option value={index} key={label}>{label}</option>)}
      </select></label>}
      <label>From date <input className={fieldClass} type="date" name="from" /></label>
      <label>To date <input className={fieldClass} type="date" name="to" /></label>
      {(!grouped || group === "0") && <label>Time period <select className={fieldClass} name="period">
        <option value="0">Total</option><option value="1">Day</option>
      </select></label>}
      {grouped && group === "0" && <>
        <label>Audience segments<input className={fieldClass} name="breakdown" placeholder="age,city,country,gender" maxLength={256} /></label>
        <label>Demographic timeframe<select className={fieldClass} name="timeframe">
          <option value="">Provider default</option><option value="0">This week</option><option value="1">This month</option>
        </select></label>
      </>}
      <label>Insight metrics<select className={fieldClass} name="metrics" multiple>
        {metrics.map(metric => metric.name && <option key={metric.name} value={metric.name}>{metric.name}</option>)}
      </select></label>
      <ActionButton type="submit" disabled={report.isFetching}>Load live insights</ActionButton>
    </form>
    {report.isFetching && <p role="status">Loading Instagram insights…</p>}
    {report.isError && <p role="alert">{report.error.message}</p>}
    {report.data && <>
      {report.data.from && <p>Reporting period {report.data.from} to {report.data.to}</p>}
      {report.data.dataDelay && <p>Data delay {report.data.dataDelay}</p>}
      {report.data.cached && <p>Cached platform results</p>}
      {report.data.stale && <p>Results awaiting refresh{report.data.staleSince && ` since ${report.data.staleSince}`}</p>}
      {report.data.provisionalSince && <p>Provisional results since {report.data.provisionalSince}</p>}
      {report.data.unavailable?.map(item => <p key={item.metric}>{item.metric} unavailable ({item.reason})</p>)}
      {report.data.items?.length === 0 && <p>No insights for this request.</p>}
      <ul className="space-y-2">{report.data.items?.map((row, index) => <li key={index}>
        <p>{[row.date, row.breakdown, row.dimension].filter(Boolean).join(" · ") || "Total"}</p>
        <dl>{row.values?.map(item => <div className="flex gap-2" key={item.name}>
          <dt>{item.name}</dt>
          <dd>{item.value?.toLocaleString() ?? "—"} {report.data?.units?.find(unit => unit.metric === item.name)?.unit}</dd>
        </div>)}</dl>
      </li>)}</ul>
    </>}
  </div>;
}
