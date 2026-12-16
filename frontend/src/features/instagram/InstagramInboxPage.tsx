import { useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Navigate } from "react-router";
import {
  changeInstagramConversation, listInstagramInbox, listInstagramMessages, readInstagramInboxContact, removeInstagramInboxCopy,
  sendInstagramMessage, type InstagramInboxConversationAction, type InstagramInboxSend
} from "@/api/instagramInbox";
import { useInstagramStatus, useSession } from "@/api/queries";
import { readInstagramStatusState, readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingScreen } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { InstagramConversationDetails } from "./InstagramConversationDetails";
import { InstagramMentions } from "./InstagramMentions";
import { SurfaceCard } from "@/shared/SurfaceCard";
import { InstagramMessageOptions, readMessageOptions } from "./InstagramMessageOptions";
import { InstagramAttachment, InstagramMessageReaction } from "./InstagramMessageControls";
import { InstagramMessagingSettingsPanel } from "./InstagramMessagingSettings";
import { InstagramInboxSearch } from "./InstagramInboxSearch";

const inboxKey = ["admin", "instagram", "inbox"] as const;
const fieldClass = "w-full rounded-xl border border-white/20 bg-black/20 px-3 py-2 text-foreground";
const isConfirmed = (state?: string | null) => state === "succeeded" || state === "reconciled";

function InstagramConversation({ id, archived, onClose }: {
  id: string;
  archived: boolean | undefined;
  onClose: (message: string) => void;
}) {
  const client = useQueryClient();
  const [cursor, setCursor] = useState<string>();
  const [removal, setRemoval] = useState<string>();
  const [intent, setIntent] = useState<{ fingerprint: string; requestId: string }>();
  const contact = useMutation({ mutationFn: (refresh: boolean) => readInstagramInboxContact(id, refresh) });
  const [composerVersion, setComposerVersion] = useState(0);
  const [composeError, setComposeError] = useState<string>();
  const [changeIntent, setChangeIntent] = useState<{ action: InstagramInboxConversationAction; requestId: string }>();
  const messages = useQuery({
    queryKey: [...inboxKey, "messages", id, cursor],
    queryFn: () => listInstagramMessages(id, cursor)
  });
  const send = useMutation({
    mutationFn: (body: InstagramInboxSend) => sendInstagramMessage(id, body)
  });
  const remove = useMutation({
    mutationFn: (requestId: string) => removeInstagramInboxCopy(id, requestId),
    onSuccess: async (result) => {
      if (isConfirmed(result.state)) {
        onClose("The stored inbox copy was removed.");
        await client.invalidateQueries({ queryKey: inboxKey });
      }
    }
  });
  const change = useMutation({
    mutationFn: ({ action, requestId }: NonNullable<typeof changeIntent>) =>
      changeInstagramConversation(id, action, requestId),
    onSuccess: async (result, { action }) => {
      if (!isConfirmed(result.state)) return;
      setChangeIntent(undefined);
      if (action !== 0) onClose(action === 1 ? "Conversation archived." : "Conversation reopened.");
      await client.invalidateQueries({ queryKey: inboxKey });
    }
  });
  const nextCursor = messages.data?.nextCursor;

  function applyConversationAction(action: InstagramInboxConversationAction) {
    const request = changeIntent?.action === action ? changeIntent : { action, requestId: crypto.randomUUID() };
    setChangeIntent(request);
    change.mutate(request);
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const text = String(data.get("text") ?? "").trim();
    const attachmentUrl = String(data.get("attachmentUrl") ?? "").trim();
    const options = readMessageOptions(data);
    setComposeError(undefined);
    if (!text && !attachmentUrl && !options?.cards?.length) {
      setComposeError("Enter a message, attach media, or add a carousel card.");
      return;
    }
    if (options?.interactive?.buttons?.length && (!text || text.length > 640)) {
      setComposeError("Action buttons require a message of up to 640 characters.");
      return;
    }
    if (options?.attachmentName && !attachmentUrl) {
      setComposeError("Enter a media URL to send a named attachment.");
      return;
    }
    const body = { text, ...(options ? { options } : {}),
      ...(attachmentUrl ? { attachmentUrl, attachmentType: String(data.get("attachmentType")) } : {}) };
    const fingerprint = JSON.stringify(body);
    const requestId = intent?.fingerprint === fingerprint ? intent.requestId : crypto.randomUUID();
    setIntent({ fingerprint, requestId });
    const result = await send.mutateAsync({ ...body, requestId }).catch(() => undefined);
    if (isConfirmed(result?.state)) {
      setComposerVersion((version) => version + 1);
      setIntent(undefined);
      setCursor(undefined);
      await client.invalidateQueries({ queryKey: inboxKey });
    }
  }

  return <SurfaceCard>
    <SurfaceCard.Header><SurfaceCard.Title>Messages</SurfaceCard.Title></SurfaceCard.Header>
    <SurfaceCard.Content className="space-y-4">
      <InstagramConversationDetails id={id} fieldClass={fieldClass} />
      <div>
        <ActionButton type="button" quiet disabled={contact.isPending} onClick={() => contact.mutate(Boolean(contact.data))}>
          {contact.isSuccess ? "Refresh Instagram contact relationship" : "Check Instagram contact relationship"}
        </ActionButton>
        {contact.isError && <p role="alert">{contact.error.message}</p>}
        {contact.data && <div role="status">
          {(contact.data.username || contact.data.name) && <p>{contact.data.username ? `@${contact.data.username}` : contact.data.name}
            {contact.data.isVerified && " · Verified"}</p>}
          {contact.data.isFollower != null && <p>{contact.data.isFollower ? "Follows your Instagram account" : "Does not follow your Instagram account"}</p>}
          {contact.data.isFollowedByAccount != null && <p>{contact.data.isFollowedByAccount ? "You follow this contact" : "You do not follow this contact"}</p>}
          {contact.data.followerCount != null && <p>{contact.data.followerCount.toLocaleString()} followers</p>}
          {contact.data.unavailableReason && <p>Relationship unavailable ({contact.data.unavailableReason.replaceAll("_", " ")})</p>}
        </div>}
      </div>
      <div className="flex flex-wrap gap-2">
        <ActionButton type="button" quiet disabled={change.isPending} onClick={() => applyConversationAction(0)}>Mark as read</ActionButton>
        {archived !== true && <ActionButton type="button" quiet disabled={change.isPending}
          onClick={() => applyConversationAction(1)}>Archive conversation</ActionButton>}
        {archived !== false && <ActionButton type="button" quiet disabled={change.isPending}
          onClick={() => applyConversationAction(2)}>Reopen conversation</ActionButton>}
      </div>
      {change.isError && <p role="alert">{change.error.message}</p>}
      {change.isSuccess && <p role="status">{isConfirmed(change.data.state)
        ? "Conversation marked as read." : "Conversation change is unconfirmed."}</p>}
      {messages.isPending && <p role="status">Loading messages…</p>}
      {messages.isError && <p role="alert">{messages.error.message}</p>}
      {messages.data?.items?.length === 0 && <p>No messages in this conversation.</p>}
      <ul className="space-y-3">
        {messages.data?.items?.map(message => <li key={message.id} className="rounded-xl border border-white/15 p-3">
          <p className="text-sm text-foreground/65">{message.direction === "outgoing" ? "Sent" : "Received"} · {message.timestamp}</p>
          <p className="whitespace-pre-wrap">{message.deleted ? "Message deleted." :
            message.contentNotRetained ? "Message content is unavailable." : message.text}</p>
          {message.attachments?.map((attachment, index) => {
            const label = attachment.name || attachment.type || "Attachment";
            return message.id
              ? <InstagramAttachment key={index} conversationId={id} messageId={message.id} index={index} label={label} />
              : <p key={index}>{label}</p>;
          })}
          {message.id && !message.deleted && <InstagramMessageReaction conversationId={id} messageId={message.id} />}
        </li>)}
      </ul>
      {nextCursor && <ActionButton type="button" quiet onClick={() => setCursor(nextCursor)}>Earlier messages</ActionButton>}
      {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>Latest messages</ActionButton>}
      <form key={composerVersion} className="space-y-2" onSubmit={(event) => void submit(event)}>
        <label className="block"><span>Message</span><textarea name="text" rows={3} maxLength={1000} className={fieldClass} /></label>
        <details>
          <summary className="cursor-pointer">Attach media</summary>
          <label className="block"><span>Media URL</span><input name="attachmentUrl" type="url" pattern="https://.*" className={fieldClass} /></label>
          <label className="block"><span>Attachment name</span><input name="attachmentName" className={fieldClass} /></label>
          <label className="block"><span>Media type</span><select name="attachmentType" className={fieldClass}>
            <option value="image">Image</option><option value="video">Video</option><option value="audio">Audio</option>
            <option value="file">PDF file</option>
          </select></label>
        </details>
        <InstagramMessageOptions />
        <ActionButton type="submit" disabled={send.isPending || !!removal}>Send message</ActionButton>
        {composeError && <p role="alert">{composeError}</p>}
        {send.isError && <p role="alert">{send.error.message}</p>}
        {send.isSuccess && <p role="status">{isConfirmed(send.data.state) ? "Message sent." : "Message delivery is unconfirmed."}</p>}
      </form>
      <details>
        <summary className="cursor-pointer">Remove provider inbox copy</summary>
        <p>This permanently removes the copy and its messages from the provider inbox. The conversation remains on Instagram and later syncs may import it again.</p>
        {removal ? <>
          <ActionButton type="button" disabled={remove.isPending} onClick={() => remove.mutate(removal)}>Confirm removal</ActionButton>
          <ActionButton type="button" quiet disabled={remove.isPending} onClick={() => setRemoval(undefined)}>Cancel</ActionButton>
        </> : <ActionButton type="button" quiet disabled={send.isPending}
          onClick={() => setRemoval(crypto.randomUUID())}>Remove stored copy</ActionButton>}
        {remove.isError && <p role="alert">{remove.error.message}</p>}
        {remove.isSuccess && !isConfirmed(remove.data.state) && <p role="status">Removal is unconfirmed.</p>}
      </details>
    </SurfaceCard.Content>
  </SurfaceCard>;
}

export default function InstagramInboxPage() {
  const session = useSession();
  const status = useInstagramStatus(Boolean(session.data?.authenticated));
  const sessionState = readSessionState(session);
  const connectionState = readInstagramStatusState(status);
  const [cursor, setCursor] = useState<string>();
  const [unread, setUnread] = useState(false);
  const [archived, setArchived] = useState(false);
  const [tags, setTags] = useState("");
  const [oldestFirst, setOldestFirst] = useState(false);
  const [selected, setSelected] = useState<string>();
  const [selectedArchived, setSelectedArchived] = useState<boolean>();
  const [notice, setNotice] = useState<string>();
  const connected = sessionState === "signed_in" && connectionState === "connected";
  const inbox = useQuery({
    queryKey: [...inboxKey, "threads", cursor, unread, archived, tags, oldestFirst],
    queryFn: () => listInstagramInbox(cursor, unread, archived, tags, oldestFirst),
    enabled: connected
  });
  const nextCursor = inbox.data?.nextCursor;

  if (sessionState === "loading") {
    return <LoadingScreen />;
  }

  if (sessionState === "signed_out") {
    return <Navigate to="/" replace />;
  }

  if (connectionState === "loading") {
    return <LoadingScreen message="Loading your Instagram connection…" />;
  }

  if (connectionState !== "connected") {
    return <Navigate to="/dashboard" replace />;
  }

  return <ProductShell instagramConnected={connected}>
    <h1 className="mb-4 text-3xl font-semibold">Instagram inbox</h1>
    {connected && <div className="mb-4"><InstagramMessagingSettingsPanel /></div>}
    {connected && <div className="mb-4"><InstagramMentions username={status.data?.username} fieldClass={fieldClass} /></div>}
    {connected ? <div className="grid gap-4 md:grid-cols-2">
      <SurfaceCard>
        <SurfaceCard.Header><SurfaceCard.Title>Conversations</SurfaceCard.Title></SurfaceCard.Header>
        <SurfaceCard.Content className="space-y-4">
          <InstagramInboxSearch onSelect={(id, isArchived) => {
            setSelected(id); setSelectedArchived(isArchived); setNotice(undefined);
          }} />
          <div className="flex flex-wrap gap-3">
            <label><input type="checkbox" checked={unread} onChange={(event) => {
              setUnread(event.target.checked); setCursor(undefined); setSelected(undefined);
            }} /> Unread only</label>
            <label><input type="checkbox" checked={archived} onChange={(event) => {
              setArchived(event.target.checked); setCursor(undefined); setSelected(undefined);
            }} /> Archived</label>
          </div>
          <form className="flex flex-wrap items-end gap-3" onSubmit={event => {
            event.preventDefault();
            const filter = new FormData(event.currentTarget).get("tags");
            setTags(String(filter ?? "").trim());
            setCursor(undefined);
            setSelected(undefined);
          }}>
            <label className="block">Contact tags (comma-separated)
              <input name="tags" type="text" maxLength={2048} className={fieldClass} />
            </label>
            <ActionButton type="submit" quiet>Filter conversations</ActionButton>
          </form>
          <label><input type="checkbox" checked={oldestFirst} onChange={event => {
            setOldestFirst(event.target.checked); setCursor(undefined); setSelected(undefined);
          }} /> Oldest message first</label>
          {inbox.data?.total && <p>{inbox.data.total.atLeast ? "At least " : ""}{inbox.data.total.count} conversations</p>}
          {inbox.isPending && <p role="status">Loading conversations…</p>}
          {inbox.isError && <p role="alert">{inbox.error.message}</p>}
          {inbox.data?.items?.length === 0 && <p>No conversations in this view.</p>}
          {notice && <p role="status">{notice}</p>}
          <ul className="space-y-2">
            {inbox.data?.items?.map((thread, index) => {
              const label = thread.participantUsername ? `@${thread.participantUsername}` : thread.participantName || "Instagram conversation";
              return <li key={thread.id ?? index} className="rounded-xl border border-white/15 p-3">
                {thread.id ? <button className="text-left font-medium underline" type="button" aria-pressed={selected === thread.id}
                  onClick={() => { setSelected(thread.id ?? undefined); setSelectedArchived(archived); setNotice(undefined); }}>{label}</button>
                  : <p>{label}</p>}
                {!!thread.unreadCount && <p className="text-sm">{thread.unreadCount} unread</p>}
                <p className="text-sm text-foreground/65">{thread.contentNotRetained ? "Message content is unavailable." : thread.lastMessage}</p>
              </li>;
            })}
          </ul>
          {nextCursor && <ActionButton type="button" quiet onClick={() => setCursor(nextCursor)}>Next conversations</ActionButton>}
          {cursor && <ActionButton type="button" quiet onClick={() => setCursor(undefined)}>First page</ActionButton>}
        </SurfaceCard.Content>
      </SurfaceCard>
      {selected && <InstagramConversation key={selected} id={selected} archived={selectedArchived}
        onClose={(message) => { setSelected(undefined); setNotice(message); }} />}
    </div> : <p role="status">Checking your Instagram account…</p>}
  </ProductShell>;
}
