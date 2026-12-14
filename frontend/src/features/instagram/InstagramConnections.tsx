import { InstagramInvitations } from "./InstagramInvitations";
import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { getInstagramConnection, listInstagramConnections, listInstagramConnectionHealth } from "@/api/instagramAccountHealth";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramConnections() {
  const [open, setOpen] = useState(false);
  const [status, setStatus] = useState("");
  const [search, setSearch] = useState("");
  const [excludeHidden, setExcludeHidden] = useState(false);
  const [includeOverLimit, setIncludeOverLimit] = useState(false);
  const [filter, setFilter] = useState({ status: "", search: "", excludeHidden: false, includeOverLimit: false, cursor: undefined as string | undefined });
  const [healthStatus, setHealthStatus] = useState("");
  const [healthCursor, setHealthCursor] = useState<string>();
  const detail = useQuery({ queryKey: ["admin", "instagram", "connection-details"], queryFn: getInstagramConnection, enabled: open });
  const accounts = useQuery({ queryKey: ["admin", "instagram", "connections", filter],
    queryFn: () => listInstagramConnections(filter.status, filter.search, filter.excludeHidden, filter.includeOverLimit, filter.cursor), enabled: open });
  const health = useQuery({ queryKey: ["admin", "instagram", "connection-health", healthStatus, healthCursor],
    queryFn: () => listInstagramConnectionHealth(healthStatus, healthCursor), enabled: open });
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Instagram connection details</summary>
    {open && <div className="space-y-3">
      <InstagramInvitations />
      {[detail, accounts, health].map((query, index) => query.isError ? <p role="alert" key={index}>{query.error.message}</p> : null)}
      {detail.isFetching && <p role="status">Loading connection details…</p>}
      {detail.data && <div>
        <p>@{detail.data.username} · {detail.data.status}{detail.data.needsReconnection && " · reconnect required"}</p>
        <p>Instagram ID {detail.data.platformUserId}</p>
        <p>Connection {detail.data.active ? "active" : "inactive"} · {detail.data.enabled ? "enabled" : "disabled"}</p>
        {detail.data.parkedAt && <p>Parked at {detail.data.parkedAt}</p>}
        {detail.data.tokenExpiresAt && <p>Access expires {detail.data.tokenExpiresAt}</p>}
        {detail.data.rateLimitedUntil && <p>Rate limited until {detail.data.rateLimitedUntil}</p>}
        {detail.data.followersCount != null && <p>{detail.data.followersCount} followers</p>}
        {detail.data.permissions?.length ? <p>Permissions {detail.data.permissions.join(", ")}</p> : null}
        {detail.data.inboundActivity?.lastMessageAt && <p>Last incoming message {detail.data.inboundActivity.lastMessageAt}</p>}
        {detail.data.inboundActivity?.lastCommentAt && <p>Last incoming comment {detail.data.inboundActivity.lastCommentAt}</p>}
      </div>}
      <form className="space-y-2" onSubmit={event => { event.preventDefault(); setFilter({ status, search, excludeHidden, includeOverLimit, cursor: undefined }); }}>
        <label className="block">Connection status<select value={status} onChange={event => setStatus(event.target.value)}>
          <option value="">All</option><option value="connected">Connected</option><option value="disconnected">Disconnected</option><option value="parked">Parked</option>
        </select></label>
        <label className="block">Find connection<input maxLength={100} value={search} onChange={event => setSearch(event.target.value)} /></label>
        <label className="block"><input type="checkbox" checked={excludeHidden} onChange={event => setExcludeHidden(event.target.checked)} /> Hide disabled connections</label>
        <label className="block"><input type="checkbox" checked={includeOverLimit} onChange={event => setIncludeOverLimit(event.target.checked)} /> Include connections over the plan limit</label>
        <ActionButton type="submit" quiet>Find connections</ActionButton>
      </form>
      <ul>{accounts.data?.items?.map(account => <li key={account.id}>@{account.username} · {account.status}{account.needsReconnection && " · reconnect required"}</li>)}</ul>
      {accounts.data?.hasMore && accounts.data.nextCursor && <ActionButton type="button" quiet onClick={() => setFilter({ ...filter, cursor: accounts.data?.nextCursor ?? undefined })}>Next connections</ActionButton>}
      <label className="block">Health status<select value={healthStatus} onChange={event => { setHealthStatus(event.target.value); setHealthCursor(undefined); }}>
        <option value="">All</option><option value="healthy">Healthy</option><option value="warning">Warning</option><option value="error">Error</option>
      </select></label>
      {health.data?.summary && <p>{health.data.summary.precision === "atLeast" ? "At least " : ""}{health.data.summary.total} connections · {health.data.summary.healthy} healthy · {health.data.summary.warning} warnings · {health.data.summary.error} errors</p>}
      <ul>{health.data?.items?.map(account => <li key={account.id}>@{account.username} · {account.status}{account.issues?.length ? ` · ${account.issues.join(", ")}` : ""}</li>)}</ul>
      {health.data?.hasMore && health.data.nextCursor && <ActionButton type="button" quiet onClick={() => setHealthCursor(health.data?.nextCursor ?? undefined)}>Next health results</ActionButton>}
    </div>}
  </details>;
}
