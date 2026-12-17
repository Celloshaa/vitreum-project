import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { getErrorMessage } from "@/api/errors";
import { createInstagramInvitation, getInstagramInvitation, listInstagramInvitations, revokeInstagramInvitation } from "@/api/instagramAccountHealth";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramInvitations() {
  const client = useQueryClient();
  const [open, setOpen] = useState(false);
  const [cursor, setCursor] = useState<string>();
  const [selected, setSelected] = useState<string>();
  const [login, setLogin] = useState<0 | 1>(0);
  const [days, setDays] = useState(7);
  const [reconnect, setReconnect] = useState(false);
  const list = useQuery({ queryKey: ["admin", "instagram", "invitations", cursor], queryFn: () => listInstagramInvitations(cursor), enabled: open });
  const detail = useQuery({ queryKey: ["admin", "instagram", "invitation", selected], queryFn: () => getInstagramInvitation(selected ?? ""), enabled: open && !!selected });
  const refresh = () => client.invalidateQueries({ queryKey: ["admin", "instagram"] });
  const create = useMutation({ mutationFn: () => createInstagramInvitation(crypto.randomUUID(), login, days, reconnect),
    onSuccess: async receipt => { if (receipt.id) setSelected(receipt.id); await refresh(); } });
  const revoke = useMutation({ mutationFn: (id: string) => revokeInstagramInvitation(id, crypto.randomUUID()), onSuccess: refresh });
  const busy = create.isPending || revoke.isPending;
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Official connection invitations</summary>
    {open && <div className="space-y-2">
      <p>Single-use official connection links. Share only with the intended account owner. These do not activate Instagram Coaching.</p>
      <form onSubmit={event => { event.preventDefault(); create.mutate(); }}>
        <label>Invitation login <select value={login} onChange={event => setLogin(event.target.value === "1" ? 1 : 0)}>
          <option value="0">Instagram</option><option value="1">Facebook (linked Page required)</option>
        </select></label>
        <label>Invitation expiry days <input type="number" min="1" max="30" required value={days} onChange={event => setDays(event.target.valueAsNumber)} /></label>
        <label><input type="checkbox" checked={reconnect} onChange={event => setReconnect(event.target.checked)} />Reconnect the current account</label>
        <ActionButton type="submit" disabled={busy}>Create connection invitation</ActionButton>
      </form>
      {[list.error, detail.error, create.error, revoke.error].map((error, index) => error && <p role="alert" key={index}>{getErrorMessage(error, "We couldn’t update connection invitations. Please try again.")}</p>)}
      {list.data?.items?.map(invite => <div key={invite.id}>
        <span>{invite.status} · expires {invite.expiresAt}</span>
        {invite.id && <ActionButton onClick={() => setSelected(invite.id ?? undefined)}>View invitation {invite.id}</ActionButton>}
        {invite.id && invite.status === "pending" && <ActionButton disabled={busy} onClick={() => { if (invite.id) revoke.mutate(invite.id); }}>Revoke invitation {invite.id}</ActionButton>}
      </div>)}
      {list.data?.hasMore && list.data.nextCursor && <ActionButton onClick={() => setCursor(list.data?.nextCursor ?? undefined)}>Next invitations</ActionButton>}
      {cursor && <ActionButton onClick={() => setCursor(undefined)}>First invitations</ActionButton>}
      {detail.data && <div>
        <p>Invitation {detail.data.id}: {detail.data.status} · {detail.data.loginMethod} · expires {detail.data.expiresAt}</p>
        {detail.data.usedAt && <p>Used at {detail.data.usedAt} · account {detail.data.accountId}</p>}
        {detail.data.status === "pending" && detail.data.inviteUrl && <a href={detail.data.inviteUrl} target="_blank" rel="noreferrer noopener" referrerPolicy="no-referrer">Open official connection invitation</a>}
      </div>}
    </div>}
  </details>;
}
