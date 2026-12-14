import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";

import { changeInstagramPost, instagramPublishingKey, readInstagramPostPoll, type InstagramPostAction } from "@/api/instagramPublishing";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramPostActions({ postId, status, fieldClass }: { postId: string; status: string; fieldClass: string }) {
  const client = useQueryClient();
  const poll = useMutation({ mutationFn: () => readInstagramPostPoll(postId) });
  const [submitted, setSubmitted] = useState<{ requestId: string; action: InstagramPostAction }>();
  const change = useMutation({
    mutationFn: ({ requestId, action }: NonNullable<typeof submitted>) => changeInstagramPost(postId, action, requestId),
    onSuccess: async (result) => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        setSubmitted(undefined);
        await client.invalidateQueries({ queryKey: instagramPublishingKey });
      }
    }
  });

  return <details>
    <summary className="cursor-pointer">Manage post</summary>
    <form className="space-y-2" onSubmit={event => {
      event.preventDefault();
      const action = Number(new FormData(event.currentTarget).get("postAction")) as InstagramPostAction;
      const choice = submitted?.action === action ? submitted : { action, requestId: crypto.randomUUID() };
      setSubmitted(choice);
      change.mutate(choice);
    }}>
      <label className="block">Post action <select name="postAction" defaultValue="" required className={fieldClass}>
        <option value="">Choose an action</option>
        {["failed", "partial"].includes(status) && <option value="0">Retry publishing to Instagram</option>}
        <option value="1">Hide permanently from publishing history</option>
        {status !== "published" && <option value="2">Delete from publishing and stop pending delivery</option>}
        {status === "published" && <>
          <option value="3">Enable comments on Instagram</option>
          <option value="4">Disable comments on Instagram</option>
        </>}
      </select></label>
      <p className="text-sm">Hiding keeps the post’s publishing schedule. Deleting here leaves any copy already published to Instagram in place.</p>
      <ActionButton type="submit" disabled={change.isPending}>Apply post action</ActionButton>
      {change.isError && <p role="alert">{change.error.message}</p>}
      {change.isSuccess && <p role="status">{["succeeded", "reconciled"].includes(change.data.state ?? "")
        ? "Post action accepted." : "Instagram has yet to confirm the action."}</p>}
    </form>
    {status === "published" && <div className="space-y-2">
      <ActionButton type="button" quiet disabled={poll.isPending} onClick={() => poll.mutate()}>Read caption poll</ActionButton>
      {poll.isError && <p role="alert">{poll.error.message}</p>}
      {poll.isSuccess && (!poll.data.poll ? <p role="status">Instagram returned no caption poll for this post.</p> :
        <div role="status">
          <p>Votes: {poll.data.poll.totalVotes}</p>
          {poll.data.poll.expiresAt && <p>Closes {new Date(poll.data.poll.expiresAt).toLocaleString()}</p>}
          <ul>{poll.data.poll.choices?.map(choice => <li key={choice.text}>{choice.text} {new Intl.NumberFormat(undefined,
            { style: "percent", maximumFractionDigits: 1 }).format(choice.voteShare ?? 0)}</li>)}</ul>
        </div>)}
    </div>}
  </details>;
}
