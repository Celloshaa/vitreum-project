import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router";
import { getErrorMessage } from "@/api/errors";
import { bindInstagramConnection, getInstagramConnection, selectInstagramConnection, submitInstagramConnectionCode } from "@/api/instagram";
import type { components } from "@/api/generated/schema";
import { LoadingIndicator } from "@/shared/LoadingState";

type Connection = components["schemas"]["Vitreum.Social.InstagramConnectionSession"];

const connectionFailureMessage =
  "We couldn’t finish connecting Instagram. Please try again from your dashboard.";

export function InstagramConnectionSession({ connectionId, code, state }: { connectionId: string; code: string | null; state: string | null }) {
  const navigate = useNavigate();
  const started = useRef(false);
  const binding = useRef(false);
  const [connection, setConnection] = useState<Connection>();
  const [failure, setFailure] = useState<unknown>(null);
  const [busy, setBusy] = useState(true);

  useEffect(() => {
    if (started.current) return;
    started.current = true;
    const request = code && state ? submitInstagramConnectionCode(connectionId, code, state) : getInstagramConnection(connectionId);
    void request.then(setConnection).catch((error: unknown) => setFailure(error ?? true)).finally(() => setBusy(false));
  }, [code, connectionId, state]);

  useEffect(() => {
    if (binding.current || connection?.status !== "connected") return;
    const accountIds = connection.accountIds ?? [];
    if (accountIds.length !== 1) return;
    const accountId = accountIds[0];
    if (!accountId) return;
    binding.current = true;
    void bindInstagramConnection(connectionId, accountId)
      .then(() => navigate("/dashboard", { replace: true }))
      .catch((error: unknown) => setFailure(error ?? true));
  }, [connection, connectionId, navigate]);

  async function select(optionId: string) {
    setBusy(true); setFailure(null);
    try { setConnection(await selectInstagramConnection(connectionId, [optionId])); }
    catch (error) { setFailure(error ?? true); }
    finally { setBusy(false); }
  }
  const missingAccount = connection?.status === "connected" && (connection.accountIds?.length ?? 0) === 0;
  const failed = failure !== null;
  const autoBinding = connection?.status === "connected" && (connection.accountIds?.length ?? 0) === 1 && !failed;
  return <div className="space-y-3" aria-busy={busy || autoBinding}>
    {(failed || missingAccount) && <p role="alert">{getErrorMessage(failure, connectionFailureMessage)}</p>}
    {(busy || autoBinding) && <LoadingIndicator message="Connecting Instagram…" />}
    {connection?.status === "awaiting_selection" && <>
      <p>Choose the Instagram account to connect.</p>
      {connection.options?.map(option => <button key={option.id} type="button" disabled={busy || !option.id}
        onClick={() => { if (option.id) void select(option.id); }} className="block rounded-lg border px-4 py-2">
        {option.username ?? option.name}
      </button>)}
      {connection.errorCode === "options_truncated" && <p>Only the accounts returned by Instagram are available in this selection.</p>}
    </>}
    {connection && connection.status === "connected" && (connection.accountIds?.length ?? 0) > 1 &&
      <p>This connection returned more than one account. Please start the connection again from your dashboard.</p>}
    {connection && !["awaiting_selection", "connected"].includes(connection.status ?? "") &&
      <p>{connection.status === "awaiting_authorization" ? "Complete the Instagram authorization before continuing." : "This connection did not complete. Please start again from your dashboard."}</p>}
  </div>;
}
