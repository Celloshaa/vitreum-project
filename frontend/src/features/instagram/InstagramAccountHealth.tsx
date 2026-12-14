import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";

import {
  checkInstagramAccountHealth, getInstagramAccountCapabilities, getInstagramAccountHealth,
  getInstagramEventDelivery, repairInstagramEventDelivery
} from "@/api/instagramAccountHealth";
import { InstagramConnections } from "./InstagramConnections";
import { InstagramAccountSettings } from "./InstagramAccountSettings";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramAccountHealth({ username }: { username: string | null | undefined }) {
  const [open, setOpen] = useState(false);
  return <details className="text-left" onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Instagram account health</summary>
    {open && <><AccountHealthDetails username={username} /><InstagramAccountSettings /><InstagramConnections /></>}
  </details>;
}

function AccountHealthDetails({ username }: { username: string | null | undefined }) {
  const stored = useQuery({ queryKey: ["admin", "instagram", "account-health", username], queryFn: getInstagramAccountHealth });
  const live = useMutation({ mutationFn: () => checkInstagramAccountHealth() });
  const health = live.data ?? stored.data;
  return <div className="mt-2 space-y-3">
    {stored.isPending && !health && <p role="status">Loading account health…</p>}
    {stored.isError && !health && <p role="alert">{stored.error.message}</p>}
    {health && <>
      <p className="font-medium">{live.data ? "Live Instagram check" : "Last recorded account health"}</p>
      <ul className="space-y-1">
        <li>Connection {health.needsReconnect ? "needs attention" : health.status}</li>
        <li>Instagram access {health.tokenValid ? "valid" : "invalid"}{health.tokenExpiresAt &&
          <> until <time dateTime={health.tokenExpiresAt}>{new Date(health.tokenExpiresAt).toLocaleString()}</time></>}</li>
        <li>Publishing {health.publishingBlocked || !health.canPost ? "unavailable" : "available"}</li>
        {health.publishingBlocked && health.publishingRestriction && <li>{health.publishingRestriction.replaceAll("_", " ")}</li>}
        <li>Analytics {health.analyticsSupported && health.canFetchAnalytics ? "available" : "unavailable"}</li>
        {health.messagingRestricted && <li>Messaging restricted{health.messagingPausedUntil &&
          <> until <time dateTime={health.messagingPausedUntil}>{new Date(health.messagingPausedUntil).toLocaleString()}</time></>}</li>}
        {health.lastAnalyticsSyncAt && <li>Last analytics sync <time dateTime={health.lastAnalyticsSyncAt}>
          {new Date(health.lastAnalyticsSyncAt).toLocaleString()}</time></li>}
      </ul>
      {health.issues?.length ? <ul className="list-disc pl-5">
        {health.issues.map((issue, index) => <li key={index}>{issue}</li>)}
      </ul> : null}
      {health.missingPermissions?.length ? <p>Missing permissions {health.missingPermissions.join(", ")}</p> : null}
      {health.permissions?.length ? <details>
        <summary className="cursor-pointer">Instagram permissions</summary>
        <ul className="list-disc pl-5">
          {health.permissions.map((permission, index) => <li key={index}>
            {permission.scope} {permission.granted ? "granted" : permission.required ? "required" : "unavailable"}
          </li>)}
        </ul>
      </details> : null}
      {health.recommendations?.length ? <ul className="list-disc pl-5">
        {health.recommendations.map((recommendation, index) => <li key={index}>{recommendation}</li>)}
      </ul> : null}
    </>}
    <ActionButton type="button" quiet disabled={live.isPending} onClick={() => live.mutate()}>
      {live.isPending ? "Checking Instagram…" : "Check account now"}
    </ActionButton>
    {live.isError && <p role="alert">{live.error.message}</p>}
    <AccountCapabilities username={username} />
    <EventDelivery />
  </div>;
}

function EventDelivery() {
  const [confirm, setConfirm] = useState(false);
  const [requestId, setRequestId] = useState<string>();
  const check = useMutation({ mutationFn: () => getInstagramEventDelivery() });
  const repair = useMutation({
    mutationFn: (id: string) => repairInstagramEventDelivery(id),
    onSuccess: receipt => {
      if (receipt.state === "succeeded") check.mutate();
    }
  });
  const subscription = check.data;
  return <details>
    <summary className="cursor-pointer">Instagram event delivery</summary>
    <div className="space-y-2">
      <ActionButton type="button" quiet disabled={check.isPending || repair.isPending} onClick={() => check.mutate()}>
        Check event delivery
      </ActionButton>
      {check.isError && <p role="alert">{check.error.message}</p>}
      {subscription && <>
        <p>Meta subscription {subscription.appSubscribed ? "active" : "missing"}</p>
        {subscription.subscribedFields?.length ? <p>Subscribed fields {subscription.subscribedFields.join(", ")}</p> : null}
        {subscription.missingFields?.length ? <p>Missing fields {subscription.missingFields.join(", ")}</p> : null}
        <label className="block">
          <input type="checkbox" checked={confirm} onChange={event => setConfirm(event.target.checked)} />
          {" "}Delivery has stopped. Recreating the subscription can briefly interrupt incoming events.
        </label>
        <ActionButton type="button" quiet disabled={!confirm || repair.isPending || check.isPending || repair.isSuccess} onClick={() => {
          const id = requestId ?? crypto.randomUUID();
          setRequestId(id);
          repair.mutate(id);
        }}>Repair event delivery</ActionButton>
      </>}
      {repair.isError && <p role="alert">{repair.error.message}</p>}
      {repair.isSuccess && <p role="status">{repair.data.state === "succeeded"
        ? "Instagram confirmed the repair request." : "Instagram has yet to confirm the repair. Check the subscription before taking further action."}</p>}
    </div>
  </details>;
}

function AccountCapabilities({ username }: { username: string | null | undefined }) {
  const [open, setOpen] = useState(false);
  const capabilities = useQuery({ queryKey: ["admin", "instagram", "account-capabilities", username],
    queryFn: getInstagramAccountCapabilities, enabled: open });
  const account = capabilities.data;
  const publishing = account?.publishing;
  const limits = [
    ["Caption length", publishing?.maxTextLength],
    ["Caption bytes", publishing?.maxTextBytes],
    ["Media items per post", publishing?.maxMedia],
    ["Media items per post with video", publishing?.maxMediaWithVideo],
    ["First comment length", publishing?.maxFirstCommentLength],
    ["Poll options", publishing?.maxPollOptions],
    ["Poll option length", publishing?.maxPollOptionLength],
    ["Daily scheduled posts", publishing?.dailyScheduleLimit],
    ["Scheduling grace period (seconds)", publishing?.schedulingExpirySeconds]
  ] as const;
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Instagram account capabilities</summary>
    {capabilities.isFetching && <p role="status">Loading account capabilities…</p>}
    {capabilities.isError && <p role="alert">{capabilities.error.message}</p>}
    {account && <div className="space-y-2">
      {account.accountType && <p>Account type {account.accountType.replaceAll("_", " ")}</p>}
      {!account.usable && <p>Account unavailable{account.unusableReason && ` · ${account.unusableReason.replaceAll("_", " ")}`}</p>}
      {publishing?.postTypes?.length ? <p>Post types {publishing.postTypes.join(", ")}</p> : null}
      {publishing?.textCounting && <p>Caption counting {publishing.textCounting.replaceAll("_", " ")}</p>}
      <dl className="grid gap-1">
        {limits.flatMap(([label, amount]) => amount == null ? [] : [<div key={label} className="flex justify-between gap-2">
          <dt>{label}</dt><dd>{amount}</dd>
        </div>])}
      </dl>
      <ul className="space-y-1">
        {account.features?.map((feature, index) => <li key={index}>
          <strong>{feature.name}</strong> {feature.available ? "available" : "unavailable"}
          {!feature.available && feature.unavailableReason && ` · ${feature.unavailableReason.replaceAll("_", " ")}`}
          {feature.options?.length ? <span className="block text-sm opacity-80">{feature.options.join(", ")}</span> : null}
        </li>)}
      </ul>
      {account.missing?.length ? <ul>
        {account.missing.map((item, index) => <li key={index}>
          {item.capability} {item.reason?.replaceAll("_", " ")}
          {item.scopes?.length ? <span className="block text-sm opacity-80">{item.scopes.join(", ")}</span> : null}
        </li>)}
      </ul> : null}
    </div>}
  </details>;
}
