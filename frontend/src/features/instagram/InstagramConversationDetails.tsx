import { useState } from "react";
import { useMutation } from "@tanstack/react-query";

import {
  changeInstagramThreadControl, readInstagramConversationDetails,
  showInstagramTyping, type InstagramInboxThreadControlRequest
} from "@/api/instagramInbox";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramConversationDetails({ id, fieldClass }: { id: string; fieldClass: string }) {
  const [action, setAction] = useState<0 | 1 | 2 | 3>(0);
  const [controlAttempt, setControlAttempt] = useState<{ intent: string; requestId: string }>();
  const [typingAttempt, setTypingAttempt] = useState<string>();
  const details = useMutation({ mutationFn: () => readInstagramConversationDetails(id) });
  const typing = useMutation({ mutationFn: (requestId: string) => showInstagramTyping(id, requestId),
    onSuccess: result => { if (result.typingSent != null) setTypingAttempt(undefined); } });
  const control = useMutation({ mutationFn: (request: InstagramInboxThreadControlRequest) => changeInstagramThreadControl(id, request),
    onSuccess: result => { if (result.owner) setControlAttempt(undefined); } });

  return <details>
    <summary className="cursor-pointer">Instagram conversation details</summary>
    <div className="space-y-2 pt-2">
      <ActionButton type="button" quiet disabled={details.isPending} onClick={() => details.mutate()}>Read conversation details</ActionButton>
      {details.isError && <p role="alert">{details.error.message}</p>}
      {details.data && <div>
        <p>{details.data.accountUsername && `@${details.data.accountUsername} · `}{details.data.status}</p>
        {details.data.participants?.map(person => <p key={person.id ?? person.username ?? person.name}>{person.username ? `@${person.username}` : person.name}</p>)}
        {details.data.lastMessage && <p>{details.data.lastMessage}</p>}
        {details.data.referral && <div>
          <p>Referral {details.data.referral.headline || details.data.referral.kind} {details.data.referral.source} {details.data.referral.capturedAt}</p>
          {details.data.referral.sourceUrl?.startsWith("https://") &&
            <a className="underline" href={details.data.referral.sourceUrl} target="_blank" rel="noreferrer">Open referral source</a>}
        </div>}
      </div>}
      <ActionButton type="button" quiet disabled={typing.isPending} onClick={() => {
        const requestId = typingAttempt ?? crypto.randomUUID();
        setTypingAttempt(requestId);
        typing.mutate(requestId);
      }}>Send typing indicator</ActionButton>
      {typing.isError && <p role="alert">{typing.error.message}</p>}
      {typing.isSuccess && <p role="status">{typing.data.typingSent === true ? "Typing indicator sent." : typing.data.typingSent === false
        ? "Instagram did not send the typing indicator." : "Typing indicator is still unconfirmed."}</p>}
      <form className="space-y-2" onSubmit={event => {
        event.preventDefault();
        const fields = new FormData(event.currentTarget);
        const targetAppId = String(fields.get("targetAppId") ?? "").trim();
        const metadata = String(fields.get("metadata") ?? "").trim();
        const command = { action, ...(action === 2 ? { targetAppId } : {}), ...(metadata ? { metadata } : {}) };
        const intent = JSON.stringify(command);
        const requestId = controlAttempt?.intent === intent ? controlAttempt.requestId : crypto.randomUUID();
        setControlAttempt({ intent, requestId });
        control.mutate({ requestId, ...command });
      }}>
        <label className="block">Conversation routing<select className={fieldClass} value={action}
          onChange={event => setAction(Number(event.target.value) as typeof action)}>
          <option value="0">Release to default app</option><option value="1">Take control (Facebook Login)</option>
          <option value="2">Pass to another app</option><option value="3">Request control (Facebook Login)</option>
        </select></label>
        {action === 2 && <label className="block">Meta app ID<input name="targetAppId" className={fieldClass} inputMode="numeric"
          pattern="[0-9]+" maxLength={32} placeholder="1217981644879628" required /></label>}
        <label className="block">Routing note (optional)<textarea name="metadata" className={fieldClass} maxLength={2000} rows={2} /></label>
        <ActionButton type="submit" quiet disabled={control.isPending}>Update conversation routing</ActionButton>
        {control.isError && <p role="alert">{control.error.message}</p>}
        {control.isSuccess && <p role="status">{control.data.owner
          ? `Instagram reports the current owner as ${control.data.owner}${control.data.ownerAppId ? ` (${control.data.ownerAppId})` : ""}.`
          : "Conversation routing is still unconfirmed."}</p>}
      </form>
    </div>
  </details>;
}
