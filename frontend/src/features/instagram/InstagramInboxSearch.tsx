import { useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { searchInstagramInbox, type InstagramInboxSearch as SearchRequest } from "@/api/instagramInbox";
import { ActionButton } from "@/shared/ActionButton";

const fieldClass = "w-full rounded-xl border border-white/20 bg-black/20 px-3 py-2 text-foreground";

export function InstagramInboxSearch({ onSelect }: { onSelect: (id: string, archived: boolean | undefined) => void }) {
  const [messageText, setMessageText] = useState(false);
  const [request, setRequest] = useState<SearchRequest>();
  const search = useMutation({ mutationFn: (body: SearchRequest) => searchInstagramInbox(body) });

  return <details>
    <summary className="cursor-pointer">Search Instagram inbox</summary>
    <form className="my-3 space-y-3" onSubmit={(event) => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      const query = String(fields.get("query") ?? "").trim();
      if (query.length < 2) return;
      const direction = fields.get("direction");
      const body = messageText ? {
        query, messageText, from: new Date(String(fields.get("from"))).toISOString(),
        to: new Date(String(fields.get("to"))).toISOString(),
        ...(direction === "incoming" ? { direction: 0 as const } : direction === "outgoing" ? { direction: 1 as const } : {})
      } : { query };
      setRequest(body);
      search.mutate(body);
    }}>
      <label className="block"><span>Search by</span><select className={fieldClass} value={messageText ? "message" : "participant"}
        onChange={(event) => { setMessageText(event.target.value === "message"); search.reset(); setRequest(undefined); }}>
        <option value="participant">Name or Instagram username</option><option value="message">Message text</option>
      </select></label>
      <label className="block"><span>Search terms</span><input name="query" className={fieldClass}
        minLength={2} maxLength={messageText ? 200 : 100} required /></label>
      {messageText && <div className="grid gap-3 sm:grid-cols-3">
        <label><span>From date</span><input name="from" type="date" className={fieldClass} required /></label>
        <label><span>Before date</span><input name="to" type="date" className={fieldClass} required /></label>
        <label><span>Direction</span><select name="direction" className={fieldClass}>
          <option value="">All messages</option><option value="incoming">Received</option><option value="outgoing">Sent</option>
        </select></label>
      </div>}
      <ActionButton type="submit" disabled={search.isPending}>Search</ActionButton>
    </form>
    {search.isError && <p role="alert">{search.error.message}</p>}
    {search.data?.contentNotRetained && <p>The provider does not retain message text for this account.</p>}
    {search.data?.items?.length === 0 && !search.data.contentNotRetained && <p>No matches on this page.</p>}
    <ul className="space-y-2">
      {search.data?.items?.map(hit => {
        const id = hit.conversationId;
        if (!id) return null;
        return <li key={hit.messageId ?? id} className="rounded-xl border border-white/15 p-3">
          <button type="button" className="underline" onClick={() => onSelect(id, hit.archived ?? undefined)}>
            {hit.username ? `@${hit.username}` : hit.displayName || "Open conversation"}
          </button>
          <p className="whitespace-pre-wrap">{hit.text}</p>
        </li>;
      })}
    </ul>
    {search.data?.nextCursor && request && <ActionButton type="button" quiet disabled={search.isPending}
      onClick={() => {
        const cursor = search.data?.nextCursor;
        if (cursor) search.mutate({ ...request, cursor });
      }}>Next search results</ActionButton>}
  </details>;
}
