import { useState, type FormEvent, type ReactNode } from "react";
import { Chip } from "@heroui/react";
import { Navigate } from "react-router";

import type { AiUsageTotals, OwnerAttentionItem } from "@/api/owner";
import {
  useOwnerAiUsage,
  useOwnerBrowserStatus,
  useOwnerCapabilityAudit,
  useOwnerCustomer360,
  useOwnerInstagramAccounts,
  useOwnerInstagramLiveStatus,
  useOwnerOperations,
  useOwnerOverview,
  useOwnerUsers
} from "@/api/ownerQueries";
import { useCurrentUser, useSession } from "@/api/queries";
import { ActionButton } from "@/shared/ActionButton";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";

type OwnerTab = "overview" | "users" | "instagram" | "ai" | "operations" | "audit";

const tabs: Array<{ id: OwnerTab; label: string }> = [
  { id: "overview", label: "Overview" },
  { id: "users", label: "Users" },
  { id: "instagram", label: "Instagram" },
  { id: "ai", label: "AI Usage" },
  { id: "operations", label: "Operations" },
  { id: "audit", label: "Audit" }
];

function number(value: number | null | undefined) {
  return value == null ? "Unavailable" : new Intl.NumberFormat().format(value);
}

function dateTime(value: string | null | undefined) {
  if (!value) return "Unavailable";
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime()) ? "Unavailable" : new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short"
  }).format(parsed);
}

function PanelMessage({ children }: { children: ReactNode }) {
  return <div className="vitreum-inset rounded-2xl px-4 py-5 text-sm leading-6 text-foreground/60" role="status">{children}</div>;
}

function Stat({ label, value, detail }: { label: string; value: ReactNode; detail?: ReactNode }) {
  return (
    <div className="min-w-0">
      <p className="text-xs font-medium uppercase tracking-[0.14em] text-foreground/45">{label}</p>
      <p className="mt-1 text-xl font-semibold tracking-tight">{value}</p>
      {detail ? <p className="mt-1 text-xs leading-5 text-foreground/50">{detail}</p> : null}
    </div>
  );
}

function QueryCard({ title, pending, error, children }: {
  title: string;
  pending: boolean;
  error: unknown;
  children: ReactNode;
}) {
  return (
    <SurfaceCard>
      <SurfaceCard.Header><SurfaceCard.Title>{title}</SurfaceCard.Title></SurfaceCard.Header>
      <SurfaceCard.Content>
        {pending ? <PanelMessage>Loading {title.toLowerCase()}…</PanelMessage>
          : error ? <PanelMessage>{title} is unavailable right now.</PanelMessage>
            : children}
      </SurfaceCard.Content>
    </SurfaceCard>
  );
}

function AttentionList({ items, onCustomer }: {
  items: OwnerAttentionItem[] | null | undefined;
  onCustomer?: (tenantId: string, customerId: string) => void;
}) {
  if (!items?.length) return <p className="text-sm text-foreground/55">No current attention items.</p>;
  return (
    <ul className="space-y-3">
      {items.slice(0, 12).map((item, index) => (
        <li className="vitreum-inset rounded-xl p-3" key={`${item.domain ?? "attention"}-${item.resourceId ?? index}`}>
          <div className="flex flex-wrap items-start justify-between gap-2">
            <div>
              <p className="text-sm font-medium">{item.domain || "Operations"} · {item.kind || item.state || "Attention"}</p>
              <p className="mt-1 text-xs text-foreground/50">
                {item.tenantId ? `Tenant ${item.tenantId}` : "Tenant unavailable"}
                {item.failureCode ? ` · ${item.failureCode}` : ""}
              </p>
            </div>
            {item.tenantId && item.customerId && onCustomer ? (
              <button className="rounded-lg border border-white/15 px-2.5 py-1.5 text-xs font-medium hover:bg-white/[0.06]" onClick={() => { if (item.tenantId && item.customerId) onCustomer(item.tenantId, item.customerId); }} type="button">
                Customer 360
              </button>
            ) : null}
          </div>
          <div className="mt-2 flex flex-wrap gap-x-4 gap-y-1 text-xs text-foreground/45">
            {item.occurredAt ? <span>{dateTime(item.occurredAt)}</span> : null}
            {item.nextActionAt ? <span>Next {dateTime(item.nextActionAt)}</span> : null}
            {item.attemptCount != null ? <span>{number(item.attemptCount)} attempts</span> : null}
          </div>
        </li>
      ))}
    </ul>
  );
}

function UsageBlock({ title, totals }: { title: string; totals: AiUsageTotals | null | undefined }) {
  if (!totals) return <PanelMessage>{title} is unavailable.</PanelMessage>;
  return (
    <div className="vitreum-inset rounded-2xl p-4">
      <h3 className="font-semibold">{title}</h3>
      <div className="mt-4 grid grid-cols-2 gap-4 sm:grid-cols-3">
        <Stat label="Vitreum units (VST)" value={number(totals.vstTotalUnits)} detail="Internal Vitreum accounting units" />
        <Stat label="AI invocations" value={number(totals.invocationCount)} />
        <Stat label="Physical audio" value={number(totals.audioInputMilliseconds)} detail="Milliseconds" />
        <Stat label="Vitreum cache hits" value={number(totals.cacheHitCount)} detail="Application cache evidence" />
        <Stat label="Provider tokens" value={number(totals.providerTotalTokens)} detail="Provider-reported evidence" />
        <Stat label="Provider cached input" value={number(totals.providerCachedInputTokens)} detail="Provider-reported cache evidence" />
      </div>
      <div className="mt-4 border-t border-white/10 pt-3 text-xs leading-5 text-foreground/50">
        <span>Pending reconciliation: {number(totals.pendingReconciliationCount)}</span>
        <span className="mx-2">·</span>
        <span>Provider cost evidence: {totals.providerCost == null ? "Unavailable" : String(totals.providerCost)}</span>
      </div>
    </div>
  );
}

export default function OwnerPage() {
  const session = useSession();
  const currentUser = useCurrentUser(Boolean(session.data?.authenticated));
  const owner = currentUser.data?.platformOwner === true;
  const ownerEnabled = session.data?.authenticated === true && owner;
  const [tab, setTab] = useState<OwnerTab>("overview");
  const [selectedUserId, setSelectedUserId] = useState<string | null>(null);
  const [customerTarget, setCustomerTarget] = useState<{ tenantId: string; customerId: string } | null>(null);
  const [tenantInput, setTenantInput] = useState("");
  const [customerInput, setCustomerInput] = useState("");

  const overview = useOwnerOverview(ownerEnabled);
  const users = useOwnerUsers(ownerEnabled && tab === "users");
  const instagramAccounts = useOwnerInstagramAccounts(ownerEnabled && tab === "instagram");
  const aiUsage = useOwnerAiUsage(ownerEnabled && tab === "ai");
  const operations = useOwnerOperations(ownerEnabled && tab === "operations");
  const audit = useOwnerCapabilityAudit(ownerEnabled && tab === "audit");
  const liveInstagram = useOwnerInstagramLiveStatus(selectedUserId, ownerEnabled && tab === "users");
  const browser = useOwnerBrowserStatus(selectedUserId, ownerEnabled && tab === "users");
  const customer360 = useOwnerCustomer360(customerTarget?.tenantId ?? null, customerTarget?.customerId ?? null, ownerEnabled && tab === "operations");

  if (!session.isPending && !session.data?.authenticated) return <Navigate replace to="/" />;
  if (session.data?.authenticated && !currentUser.isPending && !owner) return <Navigate replace to="/dashboard" />;

  if (session.isPending || currentUser.isPending) {
    return <ProductShell><PanelMessage>Checking owner access…</PanelMessage></ProductShell>;
  }

  if (currentUser.error || !owner) {
    return <ProductShell><PanelMessage>Owner access could not be verified.</PanelMessage></ProductShell>;
  }

  function openCustomer(tenantId: string, customerId: string) {
    setCustomerTarget({ tenantId, customerId });
    setTenantInput(tenantId);
    setCustomerInput(customerId);
  }

  function submitCustomer(event: FormEvent) {
    event.preventDefault();
    const tenantId = tenantInput.trim();
    const customerId = customerInput.trim();
    if (tenantId && customerId) setCustomerTarget({ tenantId, customerId });
  }

  return (
    <ProductShell platformOwner>
      <div className="space-y-6 lg:space-y-8">
        <header className="flex flex-col gap-4 md:flex-row md:items-end md:justify-between">
          <div>
            <p className="text-sm font-medium text-accent">Platform Owner</p>
            <h1 className="mt-2 text-3xl font-semibold tracking-tight sm:text-4xl">Owner Console</h1>
            <p className="mt-2 max-w-3xl text-sm leading-6 text-foreground/60">Cross-tenant operational reads from Vitreum’s existing authorities. Live provider and Browser status run only for a selected user.</p>
          </div>
          <div className="text-xs leading-5 text-foreground/45 md:text-right">
            <p>{currentUser.data?.email || currentUser.data?.displayName || "Platform owner"}</p>
            <p>Stable user {currentUser.data?.userId || "Unavailable"}</p>
          </div>
        </header>

        <nav aria-label="Owner Console sections" className="flex gap-2 overflow-x-auto pb-1">
          {tabs.map((item) => (
            <button
              aria-current={tab === item.id ? "page" : undefined}
              className={`shrink-0 rounded-xl border px-3 py-2 text-sm font-medium transition ${tab === item.id ? "border-accent/50 bg-accent/10 text-accent" : "border-white/15 text-foreground/65 hover:bg-white/[0.06] hover:text-foreground"}`}
              key={item.id}
              onClick={() => setTab(item.id)}
              type="button"
            >
              {item.label}
            </button>
          ))}
        </nav>

        {tab === "overview" ? (
          <QueryCard error={overview.error} pending={overview.isPending} title="Platform overview">
            {overview.data ? (
              <div className="space-y-6">
                <div className="grid grid-cols-2 gap-4 md:grid-cols-4 xl:grid-cols-6">
                  <Stat label="Users" value={number(overview.data.identity?.userCount)} />
                  <Stat label="Tenants" value={number(overview.data.identity?.tenantCount)} />
                  <Stat label="Owners" value={number(overview.data.identity?.platformOwnerCount)} />
                  <Stat label="Customers" value={number(overview.data.admin?.customerCount)} />
                  <Stat label="Conversations" value={number(overview.data.admin?.conversationCount)} />
                  <Stat label="Instagram connected" value={number(overview.data.instagram?.connectedCount)} />
                </div>
                <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-4">
                  <Stat label="AI pending" value={number(overview.data.admin?.pendingAiConversationCount)} />
                  <Stat label="AI retrying" value={number(overview.data.admin?.retryingAiConversationCount)} />
                  <Stat label="Follow-ups due" value={number(overview.data.admin?.dueFollowUpCount)} />
                  <Stat label="AI VST · 30d" value={number(overview.data.aiUsage30Days?.vstTotalUnits)} detail="Vitreum internal units" />
                </div>
                <section className="border-t border-white/10 pt-5" aria-labelledby="owner-attention-heading">
                  <h2 className="mb-3 font-semibold" id="owner-attention-heading">Attention</h2>
                  <AttentionList items={overview.data.attention} />
                </section>
              </div>
            ) : null}
          </QueryCard>
        ) : null}

        {tab === "users" ? (
          <div className="grid gap-6 xl:grid-cols-[1.1fr_0.9fr]">
            <QueryCard error={users.error} pending={users.isPending} title="Users">
              {users.data?.length ? (
                <ul className="divide-y divide-white/10">
                  {users.data.map((user) => (
                    <li className="flex flex-col gap-3 py-3 sm:flex-row sm:items-center sm:justify-between" key={user.userId}>
                      <div className="min-w-0">
                        <p className="truncate text-sm font-medium">{user.displayName || user.username || user.email || user.userId}</p>
                        <p className="mt-1 truncate text-xs text-foreground/50">{user.tenantId} · {user.email || "Email unavailable"}</p>
                      </div>
                      <div className="flex items-center gap-2">
                        {user.platformOwner ? <Chip color="success" size="sm" variant="soft">Owner</Chip> : null}
                        {user.userId ? <button className="rounded-lg border border-white/15 px-2.5 py-1.5 text-xs font-medium hover:bg-white/[0.06]" onClick={() => { if (user.userId) setSelectedUserId(user.userId); }} type="button">Live status</button> : null}
                      </div>
                    </li>
                  ))}
                </ul>
              ) : <PanelMessage>No users returned by the owner read model.</PanelMessage>}
            </QueryCard>

            <SurfaceCard>
              <SurfaceCard.Header><SurfaceCard.Title>Selected user status</SurfaceCard.Title></SurfaceCard.Header>
              <SurfaceCard.Content className="space-y-4">
                {!selectedUserId ? <PanelMessage>Select one user to run bounded live Instagram and Browser status reads.</PanelMessage> : (
                  <>
                    <div className="vitreum-inset rounded-xl p-3 text-xs text-foreground/55">User {selectedUserId}</div>
                    <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-1">
                      <div className="vitreum-inset rounded-xl p-4">
                        <p className="text-xs font-medium uppercase tracking-[0.14em] text-foreground/45">Instagram live</p>
                        <p className="mt-2 font-semibold">{liveInstagram.isPending ? "Loading…" : liveInstagram.error ? "Unavailable" : liveInstagram.data?.state || "Unavailable"}</p>
                        <p className="mt-1 text-xs text-foreground/50">{liveInstagram.data?.username ? `@${liveInstagram.data.username}` : liveInstagram.data?.errorCode || "No username evidence"}</p>
                      </div>
                      <div className="vitreum-inset rounded-xl p-4">
                        <p className="text-xs font-medium uppercase tracking-[0.14em] text-foreground/45">Advanced Browser</p>
                        <p className="mt-2 font-semibold">{browser.isPending ? "Loading…" : browser.error ? "Unavailable" : browser.data?.state || "Unavailable"}</p>
                        <p className="mt-1 text-xs text-foreground/50">Viewer {browser.data?.viewerActive == null ? "unavailable" : browser.data.viewerActive ? "active" : "inactive"} · Profile {browser.data?.profileStored == null ? "unavailable" : browser.data.profileStored ? "stored" : "not stored"}</p>
                      </div>
                    </div>
                  </>
                )}
              </SurfaceCard.Content>
            </SurfaceCard>
          </div>
        ) : null}

        {tab === "instagram" ? (
          <QueryCard error={instagramAccounts.error} pending={instagramAccounts.isPending} title="Instagram account health">
            {instagramAccounts.data ? (
              <div className="space-y-5">
                <div className="grid grid-cols-3 gap-4">
                  <Stat label="Accounts" value={number(instagramAccounts.data.accountCount)} />
                  <Stat label="Connected" value={number(instagramAccounts.data.connectedCount)} />
                  <Stat label="Disconnected" value={number(instagramAccounts.data.disconnectedCount)} />
                </div>
                {instagramAccounts.data.accounts?.length ? (
                  <ul className="divide-y divide-white/10 rounded-2xl border border-white/10">
                    {instagramAccounts.data.accounts.map((account, index) => (
                      <li className="flex items-center justify-between gap-3 px-4 py-3" key={`${account.tenantId}-${account.platformUserId ?? index}`}>
                        <div className="min-w-0"><p className="truncate text-sm font-medium">Tenant {account.tenantId}</p><p className="truncate text-xs text-foreground/50">Platform user {account.platformUserId || "Unavailable"}</p></div>
                        <Chip color={account.connected ? "success" : "warning"} size="sm" variant="soft">{account.connected ? "Connected" : "Disconnected"}</Chip>
                      </li>
                    ))}
                  </ul>
                ) : <PanelMessage>No Instagram account bindings returned.</PanelMessage>}
              </div>
            ) : null}
          </QueryCard>
        ) : null}

        {tab === "ai" ? (
          <QueryCard error={aiUsage.error} pending={aiUsage.isPending} title="AI usage">
            {aiUsage.data ? (
              <div className="space-y-6">
                <UsageBlock title="Platform totals" totals={aiUsage.data.totals} />
                <section aria-labelledby="ai-dimensions-heading">
                  <h2 className="mb-3 font-semibold" id="ai-dimensions-heading">Usage dimensions</h2>
                  {aiUsage.data.dimensions?.length ? (
                    <div className="grid gap-3 lg:grid-cols-2">
                      {aiUsage.data.dimensions.slice(0, 12).map((dimension, index) => (
                        <div className="vitreum-inset rounded-xl p-4" key={`${dimension.tenantId}-${dimension.flow ?? index}-${dimension.logicalModel ?? "model"}`}>
                          <p className="text-sm font-medium">{dimension.flow || "Flow unavailable"} · {dimension.logicalModel || "Model unavailable"}</p>
                          <p className="mt-1 text-xs text-foreground/50">Tenant {dimension.tenantId} · {dimension.actorKind || "actor unavailable"} · {dimension.modality || "modality unavailable"}</p>
                          <p className="mt-3 text-sm">VST {number(dimension.totals?.vstTotalUnits)} · Provider tokens {number(dimension.totals?.providerTotalTokens)} · Vitreum cache hits {number(dimension.totals?.cacheHitCount)}</p>
                        </div>
                      ))}
                    </div>
                  ) : <PanelMessage>No AI usage dimensions returned.</PanelMessage>}
                </section>
                <section aria-labelledby="ai-reconciliation-heading">
                  <h2 className="mb-3 font-semibold" id="ai-reconciliation-heading">Failures & reconciliation</h2>
                  {aiUsage.data.attention?.length ? (
                    <ul className="space-y-3">
                      {aiUsage.data.attention.slice(0, 10).map((row) => (
                        <li className="vitreum-inset rounded-xl p-3" key={row.invocationId}>
                          <p className="text-sm font-medium">{row.status || "Attention"} · {row.flow || "Flow unavailable"}</p>
                          <p className="mt-1 text-xs text-foreground/50">{row.failureCode || "No failure code"} · {row.provider || "Provider unavailable"} · {row.correlationId || "No correlation ID"}</p>
                        </li>
                      ))}
                    </ul>
                  ) : <p className="text-sm text-foreground/55">No AI failure or reconciliation rows.</p>}
                </section>
              </div>
            ) : null}
          </QueryCard>
        ) : null}

        {tab === "operations" ? (
          <div className="space-y-6">
            <QueryCard error={operations.error} pending={operations.isPending} title="Operations attention">
              <AttentionList items={operations.data?.attention} onCustomer={openCustomer} />
            </QueryCard>
            <SurfaceCard>
              <SurfaceCard.Header>
                <div><SurfaceCard.Title>Customer 360</SurfaceCard.Title><SurfaceCard.Description className="mt-2">Open a bounded customer read from an attention item, or enter the authoritative tenant and customer IDs.</SurfaceCard.Description></div>
              </SurfaceCard.Header>
              <SurfaceCard.Content className="space-y-5">
                <form className="grid gap-3 sm:grid-cols-[1fr_1fr_auto]" onSubmit={submitCustomer}>
                  <label className="text-xs text-foreground/55">Tenant ID<input className="mt-1 w-full rounded-xl border border-white/15 bg-black/20 px-3 py-2 text-sm text-foreground" onChange={(event) => setTenantInput(event.target.value)} value={tenantInput} /></label>
                  <label className="text-xs text-foreground/55">Customer ID<input className="mt-1 w-full rounded-xl border border-white/15 bg-black/20 px-3 py-2 text-sm text-foreground" onChange={(event) => setCustomerInput(event.target.value)} value={customerInput} /></label>
                  <div className="self-end"><ActionButton type="submit">Open customer</ActionButton></div>
                </form>
                {!customerTarget ? <PanelMessage>No customer selected.</PanelMessage>
                  : customer360.isPending ? <PanelMessage>Loading Customer 360…</PanelMessage>
                    : customer360.error ? <PanelMessage>Customer 360 is unavailable for this target.</PanelMessage>
                      : customer360.data?.customer ? (
                        <div className="space-y-5">
                          <div className="vitreum-inset rounded-2xl p-4">
                            <p className="font-semibold">{customer360.data.customer.displayName || customer360.data.customer.username || customer360.data.customer.customerId || "Customer"}</p>
                            <p className="mt-1 text-xs text-foreground/50">{customer360.data.customer.lifecycleState || "Lifecycle unavailable"} · Last interaction {dateTime(customer360.data.customer.lastInteractionAt)}</p>
                          </div>
                          <div className="grid gap-5 lg:grid-cols-2">
                            <section><h3 className="mb-3 font-semibold">Recent messages</h3>{customer360.data.recentMessages?.length ? <ul className="space-y-2">{customer360.data.recentMessages.slice(0, 8).map((message) => <li className="vitreum-inset rounded-xl p-3" key={message.messageId}><p className="text-sm">{message.text || "Message text unavailable"}</p><p className="mt-1 text-xs text-foreground/45">{message.direction || "direction unavailable"} · {dateTime(message.occurredAt)} · {message.commandIdentity || message.providerEventId || message.providerMessageId || "No correlation evidence"}</p></li>)}</ul> : <PanelMessage>No recent messages.</PanelMessage>}</section>
                            <section><h3 className="mb-3 font-semibold">Follow-ups & relationship</h3><div className="space-y-2">{customer360.data.followUps?.slice(0, 5).map((followUp) => <div className="vitreum-inset rounded-xl p-3" key={followUp.followUpId}><p className="text-sm font-medium">{followUp.reason || "Follow-up"}</p><p className="mt-1 text-xs text-foreground/45">{followUp.status || "status unavailable"} · {dateTime(followUp.dueAt)}</p></div>)}{customer360.data.activeRelationshipFacts?.slice(0, 5).map((fact) => <div className="vitreum-inset rounded-xl p-3" key={`${fact.factKey}-${fact.version}`}><p className="text-sm font-medium">{fact.factKey}</p><p className="mt-1 text-xs text-foreground/45">{fact.factValue} · confidence {fact.confidence == null ? "unavailable" : fact.confidence}</p></div>)}</div></section>
                          </div>
                        </div>
                      ) : null}
              </SurfaceCard.Content>
            </SurfaceCard>
          </div>
        ) : null}

        {tab === "audit" ? (
          <QueryCard error={audit.error} pending={audit.isPending} title="Capability audit">
            {audit.data?.length ? (
              <ul className="divide-y divide-white/10">
                {audit.data.map((row) => (
                  <li className="grid gap-2 py-3 text-sm md:grid-cols-[1fr_1fr_1fr_auto]" key={row.auditId}>
                    <span className="truncate">{row.capability}</span>
                    <span className="truncate text-foreground/60">{row.action} · {row.source}</span>
                    <span className="truncate text-foreground/50">User {row.userId}</span>
                    <span className="text-xs text-foreground/45">{dateTime(row.occurredAt)}</span>
                  </li>
                ))}
              </ul>
            ) : <PanelMessage>No capability audit rows returned.</PanelMessage>}
          </QueryCard>
        ) : null}
      </div>
    </ProductShell>
  );
}
