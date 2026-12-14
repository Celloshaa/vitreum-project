import { useState, type ReactNode } from "react";
import { Chip } from "@heroui/react";
import { Link, Navigate } from "react-router";

import type {
  AiUsageTotals,
  CustomerActivity,
  CustomerDashboard,
  CustomerFollowUp,
  CustomerInstagramMetric
} from "@/api/dashboard";
import { AppError } from "@/api/errors";
import {
  useCurrentUser,
  useCustomerDashboard,
  useDisconnectInstagram,
  usePrepareInstagramConnect,
  useSession
} from "@/api/queries";
import { InstagramAccountHealth } from "@/features/instagram/InstagramAccountHealth";
import { InstagramMetrics } from "@/features/instagram/InstagramMetrics";
import { InstagramStories } from "@/features/instagram/InstagramStories";
import { ActionButton } from "@/shared/ActionButton";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";
import { SummaryStat as Stat } from "@/shared/SummaryStat";

function connectionMessage(error: unknown) {
  if (error instanceof AppError && error.code === "social.provider_billing_required") {
    return "We can’t connect another Instagram account right now. Your account wasn’t changed. Please try again when account capacity is available.";
  }
  if (error instanceof AppError) {
    return "We couldn’t start the Instagram connection. Please try again.";
  }
  return error ? "We couldn’t update your Instagram connection. Please try again." : null;
}

function formatNumber(value: number | null | undefined) {
  return value == null ? "Unavailable" : new Intl.NumberFormat().format(value);
}

function formatDate(value: string | null | undefined, withTime = false) {
  if (!value) return "Unavailable";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "Unavailable";
  return new Intl.DateTimeFormat(undefined, withTime
    ? { dateStyle: "medium", timeStyle: "short" }
    : { dateStyle: "medium" }).format(date);
}

function metricLabel(kind: string | null | undefined) {
  switch (kind) {
    case "followers": return "Followers";
    case "posts": return "Posts";
    case "profile_views": return "Profile views";
    case "reach": return "Reach";
    default: return kind?.replaceAll("_", " ") ?? "Metric";
  }
}

function MetricTile({ metric }: { metric: CustomerInstagramMetric }) {
  return (
    <div className="vitreum-inset rounded-2xl p-4">
      <p className="text-xs font-medium uppercase tracking-[0.14em] text-foreground/50">{metricLabel(metric.kind)}</p>
      <p className="mt-2 text-2xl font-semibold tracking-tight">{formatNumber(metric.value)}</p>
      <div className="mt-1 flex flex-wrap gap-x-2 text-xs text-foreground/50">
        {metric.unit ? <span>{metric.unit}</span> : null}
        {metric.freshness ? <span>{metric.freshness}</span> : null}
      </div>
    </div>
  );
}

function SectionUnavailable({ children }: { children: ReactNode }) {
  return (
    <div className="vitreum-inset rounded-2xl px-4 py-5 text-sm leading-6 text-foreground/60" role="status">
      {children}
    </div>
  );
}

function DashboardSkeleton() {
  return (
    <div aria-label="Loading dashboard" className="space-y-6" role="status">
      <div className="space-y-3">
        <div className="h-3 w-24 animate-pulse rounded-full bg-white/10" />
        <div className="h-10 w-2/3 animate-pulse rounded-xl bg-white/10" />
        <div className="h-4 w-1/2 animate-pulse rounded-lg bg-white/[0.07]" />
      </div>
      <div className="grid gap-4 md:grid-cols-3">
        {[0, 1, 2].map((item) => <div className="vitreum-card h-36 animate-pulse rounded-2xl" key={item} />)}
      </div>
      <div className="vitreum-card h-72 animate-pulse rounded-2xl" />
    </div>
  );
}

function attentionItems(data: CustomerDashboard, connected: boolean, needsReconnect: boolean) {
  const items: Array<{ title: string; detail: string }> = [];
  if (needsReconnect) {
    items.push({ title: "Reconnect Instagram", detail: "Your Instagram connection needs attention before account data can refresh." });
  } else if (!connected) {
    items.push({ title: "Connect Instagram", detail: "Connect the Instagram account you want Vitreum to work with." });
  }

  const admin = data.admin?.state === "available" ? data.admin.data : undefined;
  if ((admin?.dueFollowUpCount ?? 0) > 0) {
    items.push({
      title: `${formatNumber(admin?.dueFollowUpCount)} follow-up${admin?.dueFollowUpCount === 1 ? "" : "s"} due`,
      detail: "Review the next follow-ups below and keep customer conversations moving."
    });
  }
  if ((admin?.pendingAiConversationCount ?? 0) > 0) {
    items.push({
      title: `${formatNumber(admin?.pendingAiConversationCount)} conversation${admin?.pendingAiConversationCount === 1 ? "" : "s"} waiting on AI`,
      detail: "Vitreum is still processing AI work for these conversations."
    });
  }
  if ((data.aiUsage?.state === "available" ? data.aiUsage.user?.pendingReconciliationCount : 0) ?? 0) {
    const count = data.aiUsage?.user?.pendingReconciliationCount ?? 0;
    items.push({ title: `${formatNumber(count)} AI usage record${count === 1 ? "" : "s"} reconciling`, detail: "Usage evidence is still being finalized." });
  }
  return items;
}

function InstagramSection({
  data,
  connected,
  needsReconnect,
  errorMessage,
  preparePending,
  disconnectPending,
  onConnect,
  onDisconnect
}: {
  data: CustomerDashboard;
  connected: boolean;
  needsReconnect: boolean;
  errorMessage: string | null;
  preparePending: boolean;
  disconnectPending: boolean;
  onConnect: () => void;
  onDisconnect: () => void;
}) {
  const instagram = data.instagram;
  const partial = instagram?.state === "partial" || instagram?.state === "error";
  const metrics = instagram?.metrics;
  const content = instagram?.recentContent;

  return (
    <SurfaceCard>
      <SurfaceCard.Header className="items-start gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <div className="flex flex-wrap items-center gap-2">
            <SurfaceCard.Title>Instagram</SurfaceCard.Title>
            {connected ? <Chip color={partial ? "warning" : "success"} size="sm" variant="soft">{partial ? "Partially available" : "Connected"}</Chip>
              : needsReconnect ? <Chip color="warning" size="sm" variant="soft">Reconnect needed</Chip>
                : <Chip size="sm" variant="soft">Not connected</Chip>}
          </div>
          <SurfaceCard.Description className="mt-2">
            {connected && instagram?.username ? `@${instagram.username}` : needsReconnect ? "Reconnect to restore Instagram data." : "Connect Instagram to bring account health, metrics and recent content into Home."}
          </SurfaceCard.Description>
        </div>
        <div className="shrink-0">
          {connected ? (
            <ActionButton disabled={disconnectPending} onClick={onDisconnect} quiet>
              {disconnectPending ? "Disconnecting…" : "Disconnect account"}
            </ActionButton>
          ) : (
            <ActionButton disabled={preparePending} onClick={onConnect}>
              {preparePending ? "Opening Instagram…" : needsReconnect ? "Reconnect Instagram" : "Connect Instagram"}
            </ActionButton>
          )}
        </div>
      </SurfaceCard.Header>
      <SurfaceCard.Content className="space-y-6">
        {errorMessage ? <p className="rounded-xl border border-danger/25 bg-danger/10 px-4 py-3 text-sm text-danger" role="alert">{errorMessage}</p> : null}
        {partial ? <SectionUnavailable>Some Instagram information is temporarily unavailable. Available data below remains current; missing values are not shown as zero.</SectionUnavailable> : null}

        {connected ? (
          <>
            <section aria-labelledby="instagram-metrics-heading">
              <div className="mb-3 flex items-end justify-between gap-3">
                <div>
                  <h3 className="font-semibold" id="instagram-metrics-heading">Account metrics</h3>
                  <p className="mt-1 text-sm text-foreground/55">Only metrics supported by your connected account are shown.</p>
                </div>
              </div>
              {metrics == null ? (
                <SectionUnavailable>Instagram metrics are unavailable right now.</SectionUnavailable>
              ) : metrics.length === 0 ? (
                <SectionUnavailable>No supported Instagram metrics are available yet.</SectionUnavailable>
              ) : (
                <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  {metrics.map((metric, index) => <MetricTile key={`${metric.kind ?? "metric"}-${index}`} metric={metric} />)}
                </div>
              )}
            </section>

            <section aria-labelledby="recent-content-heading">
              <h3 className="font-semibold" id="recent-content-heading">Recent content</h3>
              {content == null ? (
                <div className="mt-3"><SectionUnavailable>Recent Instagram content is unavailable right now.</SectionUnavailable></div>
              ) : content.length === 0 ? (
                <p className="mt-3 text-sm text-foreground/55">No recent Instagram content to show yet.</p>
              ) : (
                <ul className="mt-3 divide-y divide-white/10 rounded-2xl border border-white/10">
                  {content.slice(0, 6).map((item, index) => (
                    <li className="flex flex-col gap-2 px-4 py-4 sm:flex-row sm:items-center sm:justify-between" key={item.id ?? index}>
                      <div className="min-w-0">
                        <p className="truncate text-sm font-medium">{item.text || "Instagram post"}</p>
                        <p className="mt-1 text-xs text-foreground/50">{item.status || "Status unavailable"}</p>
                      </div>
                      {item.url ? <a className="text-sm font-medium text-accent hover:underline" href={item.url} rel="noreferrer" target="_blank">View on Instagram</a> : null}
                    </li>
                  ))}
                </ul>
              )}
            </section>

            <section aria-labelledby="instagram-tools-heading" className="border-t border-white/10 pt-5">
              <h3 className="font-semibold" id="instagram-tools-heading">More Instagram tools</h3>
              <p className="mt-1 text-sm text-foreground/55">Open a tool only when you need a provider-backed check or deeper account detail.</p>
              <div className="mt-3 grid gap-3 rounded-2xl border border-white/10 p-4 text-sm">
                <InstagramAccountHealth username={instagram?.username} />
                <InstagramMetrics username={instagram?.username} />
                <InstagramStories username={instagram?.username} />
              </div>
            </section>

            <div className="flex flex-wrap gap-2 border-t border-white/10 pt-5">
              <Link className="rounded-xl border border-white/20 px-3 py-2 text-sm font-medium hover:bg-white/[0.06]" to="/instagram/posts">Publish</Link>
              <Link className="rounded-xl border border-white/20 px-3 py-2 text-sm font-medium hover:bg-white/[0.06]" to="/instagram/inbox">Inbox</Link>
              <Link className="rounded-xl border border-white/20 px-3 py-2 text-sm font-medium hover:bg-white/[0.06]" to="/advanced">Advanced Interaction</Link>
            </div>
          </>
        ) : null}
      </SurfaceCard.Content>
    </SurfaceCard>
  );
}

function FollowUpList({ items }: { items: CustomerFollowUp[] | null | undefined }) {
  if (items == null) return <SectionUnavailable>Follow-up details are unavailable right now.</SectionUnavailable>;
  if (items.length === 0) return <p className="text-sm text-foreground/55">No upcoming follow-ups.</p>;
  return (
    <ul className="space-y-3">
      {items.slice(0, 5).map((item) => (
        <li className="vitreum-inset rounded-xl p-3" key={item.id}>
          <div className="flex items-center justify-between gap-3">
            <p className="text-sm font-medium">{item.reason || "Customer follow-up"}</p>
            {item.overdue ? <Chip color="warning" size="sm" variant="soft">Overdue</Chip> : null}
          </div>
          <p className="mt-1 text-xs text-foreground/50">Due {formatDate(item.dueAt, true)}</p>
        </li>
      ))}
    </ul>
  );
}

function ActivityList({ items }: { items: CustomerActivity[] | null | undefined }) {
  if (items == null) return <SectionUnavailable>Recent activity is unavailable right now.</SectionUnavailable>;
  if (items.length === 0) return <p className="text-sm text-foreground/55">No recent customer activity.</p>;
  return (
    <ul className="space-y-3">
      {items.slice(0, 5).map((item, index) => (
        <li className="border-l border-white/15 pl-3" key={`${item.customerId ?? "activity"}-${item.occurredAt ?? index}`}>
          <p className="text-sm font-medium">{item.text || item.kind || "Customer activity"}</p>
          <p className="mt-1 text-xs text-foreground/50">{item.kind ? `${item.kind} · ` : ""}{formatDate(item.occurredAt, true)}</p>
        </li>
      ))}
    </ul>
  );
}

function AdminSection({ data }: { data: CustomerDashboard }) {
  if (data.admin?.state !== "available" || !data.admin.data) {
    return (
      <SurfaceCard>
        <SurfaceCard.Header><SurfaceCard.Title>Customers & follow-ups</SurfaceCard.Title></SurfaceCard.Header>
        <SurfaceCard.Content><SectionUnavailable>Customer activity is unavailable right now. No counts have been substituted.</SectionUnavailable></SurfaceCard.Content>
      </SurfaceCard>
    );
  }
  const admin = data.admin.data;
  return (
    <SurfaceCard>
      <SurfaceCard.Header>
        <div>
          <SurfaceCard.Title>Customers & follow-ups</SurfaceCard.Title>
          <SurfaceCard.Description className="mt-2">Current customer workload from Vitreum’s local conversation state.</SurfaceCard.Description>
        </div>
      </SurfaceCard.Header>
      <SurfaceCard.Content className="space-y-6">
        <div className="grid grid-cols-2 gap-4 sm:grid-cols-4">
          <Stat label="Customers" value={formatNumber(admin.customerCount)} />
          <Stat label="Conversations" value={formatNumber(admin.conversationCount)} />
          <Stat label="Follow-ups due" value={formatNumber(admin.dueFollowUpCount)} />
          <Stat label="AI pending" value={formatNumber(admin.pendingAiConversationCount)} />
        </div>
        <div className="grid gap-6 border-t border-white/10 pt-5 md:grid-cols-2">
          <section aria-labelledby="next-followups-heading">
            <h3 className="mb-3 font-semibold" id="next-followups-heading">Next follow-ups</h3>
            <FollowUpList items={admin.nextFollowUps} />
          </section>
          <section aria-labelledby="recent-activity-heading">
            <h3 className="mb-3 font-semibold" id="recent-activity-heading">Recent activity</h3>
            <ActivityList items={admin.recentActivity} />
          </section>
        </div>
      </SurfaceCard.Content>
    </SurfaceCard>
  );
}

function UsageStats({ title, totals }: { title: string; totals: AiUsageTotals | null | undefined }) {
  if (!totals) return <SectionUnavailable>{title} usage is unavailable.</SectionUnavailable>;
  const providerEvidence = totals.providerTotalTokens;
  return (
    <div className="vitreum-inset rounded-2xl p-4">
      <h3 className="font-semibold">{title}</h3>
      <div className="mt-4 grid grid-cols-2 gap-4">
        <Stat label="Vitreum units (VST)" value={formatNumber(totals.vstTotalUnits)} detail="Internal Vitreum accounting units" />
        <Stat label="AI calls" value={formatNumber(totals.invocationCount)} />
        <Stat label="Vitreum cache hits" value={formatNumber(totals.cacheHitCount)} />
        <Stat label="Reconciling" value={formatNumber(totals.pendingReconciliationCount)} />
      </div>
      <p className="mt-4 border-t border-white/10 pt-3 text-xs text-foreground/50">
        Provider-reported tokens: {providerEvidence == null ? "Unavailable" : formatNumber(providerEvidence)}
      </p>
    </div>
  );
}

function AiUsageSection({ data }: { data: CustomerDashboard }) {
  const usage = data.aiUsage;
  return (
    <SurfaceCard>
      <SurfaceCard.Header>
        <div>
          <SurfaceCard.Title>AI usage</SurfaceCard.Title>
          <SurfaceCard.Description className="mt-2">Vitreum usage for the last 30 days. VST is Vitreum’s internal unit, not a provider token count.</SurfaceCard.Description>
        </div>
      </SurfaceCard.Header>
      <SurfaceCard.Content>
        {usage?.state !== "available" ? (
          <SectionUnavailable>AI usage is unavailable right now. Missing provider evidence is not shown as zero.</SectionUnavailable>
        ) : (
          <div className="grid gap-4 lg:grid-cols-2">
            <UsageStats title="Your usage" totals={usage.user} />
            <UsageStats title="Workspace usage" totals={usage.tenant} />
          </div>
        )}
      </SurfaceCard.Content>
    </SurfaceCard>
  );
}

export default function DashboardPage() {
  const session = useSession();
  const currentUser = useCurrentUser(Boolean(session.data?.authenticated));
  const dashboard = useCustomerDashboard(Boolean(session.data?.authenticated));
  const prepare = usePrepareInstagramConnect();
  const disconnect = useDisconnectInstagram();
  const [localError, setLocalError] = useState<unknown>(null);

  if (!session.isPending && !session.data?.authenticated) return <Navigate replace to="/" />;

  const data = dashboard.data;
  const instagram = data?.instagram;
  const connected = instagram?.connectionState === "connected" || instagram?.state === "connected" || (instagram?.state === "partial" && instagram?.connectionState === "connected");
  const needsReconnect = Boolean(instagram?.requiresReconnect || instagram?.connectionState === "needs_reconnect" || instagram?.state === "needs_reconnect");
  const errorMessage = connectionMessage(localError ?? prepare.error ?? disconnect.error);
  const platformOwner = currentUser.data?.platformOwner === true;

  async function startInstagramConnect() {
    setLocalError(null);
    try {
      const result = await prepare.mutateAsync();
      if (!result.authorizationUrl) throw new AppError("social.authorization_url_missing", "Instagram authorization could not be started.", 0);
      window.location.assign(result.authorizationUrl);
    } catch (error) {
      setLocalError(error);
    }
  }

  if ((session.isPending || dashboard.isPending) && !data) {
    return <ProductShell platformOwner={platformOwner}><DashboardSkeleton /></ProductShell>;
  }

  if (dashboard.error && !data) {
    return (
      <ProductShell platformOwner={platformOwner}>
        <div className="mx-auto max-w-2xl">
          <SurfaceCard>
            <SurfaceCard.Header>
              <SurfaceCard.Title>We couldn’t load Home</SurfaceCard.Title>
              <SurfaceCard.Description className="mt-2">Your account is still signed in. Try loading the dashboard again.</SurfaceCard.Description>
            </SurfaceCard.Header>
            <SurfaceCard.Content>
              <ActionButton disabled={dashboard.isFetching} onClick={() => void dashboard.refetch()}>{dashboard.isFetching ? "Loading…" : "Try again"}</ActionButton>
            </SurfaceCard.Content>
          </SurfaceCard>
        </div>
      </ProductShell>
    );
  }

  if (!data) return null;
  const attention = attentionItems(data, connected, needsReconnect);
  const displayName = data.account?.displayName?.trim();

  return (
    <ProductShell instagramConnected={connected} platformOwner={platformOwner}>
      <div className="space-y-6 lg:space-y-8">
        <header className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
          <div>
            <p className="text-sm font-medium text-accent">Home</p>
            <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">{displayName ? `Welcome back, ${displayName}` : "Your Vitreum workspace"}</h1>
            <p className="mt-2 max-w-2xl text-sm leading-6 text-foreground/60">Instagram health, customer follow-ups and AI usage in one place.</p>
          </div>
          <div className="text-left text-xs leading-5 text-foreground/45 sm:text-right">
            {data.account?.email ? <p>{data.account.email}</p> : null}
            <p>Updated {formatDate(data.generatedAt, true)}</p>
          </div>
        </header>

        <section aria-labelledby="attention-heading">
          <div className="mb-3 flex items-center justify-between gap-3">
            <h2 className="text-lg font-semibold" id="attention-heading">Needs your attention</h2>
            {attention.length === 0 ? <Chip color="success" size="sm" variant="soft">All clear</Chip> : <Chip color="warning" size="sm" variant="soft">{attention.length} item{attention.length === 1 ? "" : "s"}</Chip>}
          </div>
          {attention.length === 0 ? (
            <div className="vitreum-inset rounded-2xl px-4 py-5 text-sm text-foreground/65">You’re caught up. No reconnects, overdue follow-ups or usage reconciliation need your attention.</div>
          ) : (
            <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
              {attention.slice(0, 6).map((item) => (
                <div className="vitreum-inset rounded-2xl p-4" key={`${item.title}-${item.detail}`}>
                  <p className="font-medium">{item.title}</p>
                  <p className="mt-2 text-sm leading-6 text-foreground/55">{item.detail}</p>
                </div>
              ))}
            </div>
          )}
        </section>

        <InstagramSection
          connected={connected}
          data={data}
          disconnectPending={disconnect.isPending}
          errorMessage={errorMessage}
          needsReconnect={needsReconnect}
          onConnect={() => void startInstagramConnect()}
          onDisconnect={() => void disconnect.mutateAsync()}
          preparePending={prepare.isPending}
        />

        <div className="grid gap-6 xl:grid-cols-[1.1fr_0.9fr]">
          <AdminSection data={data} />
          <AiUsageSection data={data} />
        </div>
      </div>
    </ProductShell>
  );
}
