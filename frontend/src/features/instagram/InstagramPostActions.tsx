import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";

import { changeInstagramPost, instagramPublishingKey, type InstagramPostAction } from "@/api/instagramPublishing";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramPostActions({ postId, status, fieldClass }: { postId: string; status: string; fieldClass: string }) {
  const client = useQueryClient();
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
  </details>;
}
