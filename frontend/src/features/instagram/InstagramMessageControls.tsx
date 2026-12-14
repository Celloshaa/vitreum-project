import { useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { reactToInstagramMessage, refreshInstagramAttachment, type InstagramInboxReactionChange } from "@/api/instagramInbox";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramAttachment({ conversationId, messageId, index, label }: {
  conversationId: string;
  messageId: string;
  index: number;
  label: string;
}) {
  const media = useMutation({ mutationFn: () => refreshInstagramAttachment(conversationId, messageId, index) });
  const url = media.data?.url;
  return <div>
    <button className="underline" type="button" disabled={media.isPending} onClick={() => media.mutate()}>Load {label}</button>
    {url && /^https:\/\//i.test(url) && <a className="ml-3 underline" href={url} target="_blank" rel="noreferrer">Open {label}</a>}
    {media.isError && <p role="alert">{media.error.message}</p>}
  </div>;
}

export function InstagramMessageReaction({ conversationId, messageId }: { conversationId: string; messageId: string }) {
  const [emoji, setEmoji] = useState("");
  const [intent, setIntent] = useState<InstagramInboxReactionChange>();
  const reaction = useMutation({
    mutationFn: (command: InstagramInboxReactionChange) => reactToInstagramMessage(conversationId, command),
    onSuccess: (result) => {
      if (result.state === "succeeded" || result.state === "reconciled") setIntent(undefined);
    }
  });

  function apply(remove: boolean) {
    const value = remove ? undefined : emoji.trim();
    if (!remove && !value) return;
    const command = intent?.remove === remove && intent.emoji === value ? intent :
      { requestId: crypto.randomUUID(), messageId, remove, ...(value ? { emoji: value } : {}) };
    setIntent(command);
    reaction.mutate(command);
  }

  return <details>
    <summary className="cursor-pointer">Message reactions</summary>
    <form className="flex flex-wrap items-end gap-2" onSubmit={(event) => { event.preventDefault(); apply(false); }}>
      <label className="block"><span>Emoji</span>
        <input className="ml-2 w-24 rounded-xl border border-white/20 bg-black/20 px-3 py-2"
          value={emoji} onChange={(event) => setEmoji(event.target.value)} maxLength={64} required />
      </label>
      <ActionButton type="submit" quiet disabled={reaction.isPending}>Add reaction</ActionButton>
      <ActionButton type="button" quiet disabled={reaction.isPending} onClick={() => apply(true)}>Remove my reaction</ActionButton>
    </form>
    {reaction.isError && <p role="alert">{reaction.error.message}</p>}
    {reaction.isSuccess && <p role="status">{["succeeded", "reconciled"].includes(reaction.data.state ?? "")
      ? "Reaction updated." : "Reaction update is unconfirmed."}</p>}
  </details>;
}
