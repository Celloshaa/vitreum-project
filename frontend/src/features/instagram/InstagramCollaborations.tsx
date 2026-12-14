import { useState } from "react";
import { useMutation } from "@tanstack/react-query";
import {
  listCollaborationInvites, listCollaborationPosts, listPostCollaborators, respondToCollaborationInvite
} from "@/api/instagramCollaborations";
import { ActionButton } from "@/shared/ActionButton";

type Decision = { mediaId: string; accept: boolean; requestId: string };

export function InstagramCollaborations() {
  const [decision, setDecision] = useState<Decision>();
  const [confirmed, setConfirmed] = useState<string>();
  const invites = useMutation({ mutationFn: (cursor?: string) => listCollaborationInvites(cursor) });
  const posts = useMutation({ mutationFn: (cursor?: string) => listCollaborationPosts(cursor) });
  const collaborators = useMutation({ mutationFn: listPostCollaborators });
  const response = useMutation({
    mutationFn: (choice: Decision) => respondToCollaborationInvite(choice.mediaId, choice.requestId, choice.accept),
    onSuccess: (result, choice) => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        setConfirmed(choice.accept ? "Invitation accepted." : "Invitation declined.");
        setDecision(undefined);
        invites.mutate(undefined);
      }
    }
  });
  const nextInviteCursor = invites.data?.nextCursor;
  const nextPostCursor = posts.data?.nextCursor;

  function choose(mediaId: string, accept: boolean) {
    setConfirmed(undefined);
    response.reset();
    setDecision(previous => previous?.mediaId === mediaId && previous.accept === accept
      ? previous
      : { mediaId, accept, requestId: crypto.randomUUID() });
  }

  return <details>
    <summary className="cursor-pointer">Instagram collaborations</summary>
    <div className="mt-3 space-y-3">
      <h3 className="font-medium">Pending invitations</h3>
      <ActionButton type="button" quiet disabled={invites.isPending} onClick={() => invites.mutate(undefined)}>Load invites</ActionButton>
      {invites.isError && <p role="alert">{invites.error.message}</p>}
      {invites.data?.items?.length === 0 && <p>No pending invitations.</p>}
      <ul className="space-y-2">
        {invites.data?.items?.map(invite => {
          const mediaId = invite.mediaId;
          if (!mediaId) return null;
          return <li key={mediaId} className="rounded-xl border border-white/15 p-3">
            <p>{invite.ownerUsername ? `@${invite.ownerUsername}` : "Instagram creator"}</p>
            {invite.caption && <p>{invite.caption}</p>}
            {invite.mediaUrl && /^https:\/\//i.test(invite.mediaUrl) &&
              <a className="underline" href={invite.mediaUrl} target="_blank" rel="noreferrer">View invited media</a>}
            <div className="flex flex-wrap gap-2">
              <ActionButton type="button" quiet disabled={response.isPending} onClick={() => choose(mediaId, true)}>Accept invitation</ActionButton>
              <ActionButton type="button" quiet disabled={response.isPending} onClick={() => choose(mediaId, false)}>Decline invitation</ActionButton>
            </div>
            {decision?.mediaId === mediaId && <div className="mt-2">
              <p>{decision.accept ? "Accept this invitation and show the post on your Instagram profile?" : "Decline this invitation?"}</p>
              <ActionButton type="button" disabled={response.isPending} onClick={() => response.mutate(decision)}>Confirm decision</ActionButton>
              <ActionButton type="button" quiet disabled={response.isPending} onClick={() => setDecision(undefined)}>Cancel</ActionButton>
            </div>}
          </li>;
        })}
      </ul>
      {response.isError && <p role="alert">{response.error.message}</p>}
      {response.isSuccess && decision && <p role="status">Instagram has yet to confirm the decision.</p>}
      {confirmed && <p role="status">{confirmed}</p>}
      {nextInviteCursor && <ActionButton type="button" quiet disabled={invites.isPending}
        onClick={() => invites.mutate(nextInviteCursor)}>Next invitations</ActionButton>}
      <h3 className="font-medium">Collaborators on your posts</h3>
      <ActionButton type="button" quiet disabled={posts.isPending} onClick={() => posts.mutate(undefined)}>Load Instagram posts</ActionButton>
      {posts.isError && <p role="alert">{posts.error.message}</p>}
      {posts.data?.items?.length === 0 && <p>No posts found.</p>}
      <ul className="space-y-2">
        {posts.data?.items?.map(post => {
          const id = post.id;
          if (!id) return null;
          return <li key={id} className="rounded-xl border border-white/15 p-3">
            <p>{post.caption || post.mediaType || "Instagram post"}</p>
            <p className="text-sm text-foreground/65">{post.createdTime}</p>
            <button type="button" className="underline" disabled={collaborators.isPending}
              onClick={() => collaborators.mutate(id)}>View collaborators</button>
            {collaborators.variables === id && collaborators.isError && <p role="alert">{collaborators.error.message}</p>}
            {collaborators.variables === id && collaborators.data && (collaborators.data.length ? <ul>
              {collaborators.data.map(person => <li key={person.id}>
                {person.username ? `@${person.username}` : person.id}{person.inviteStatus ? ` · ${person.inviteStatus}` : ""}
              </li>)}
            </ul> : <p>No collaborators listed.</p>)}
          </li>;
        })}
      </ul>
      {nextPostCursor && <ActionButton type="button" quiet disabled={posts.isPending}
        onClick={() => posts.mutate(nextPostCursor)}>Next Instagram posts</ActionButton>}
    </div>
  </details>;
}
