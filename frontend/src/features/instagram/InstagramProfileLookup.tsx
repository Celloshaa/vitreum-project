import { useState } from "react";
import { useMutation } from "@tanstack/react-query";

import { lookupInstagramProfile } from "@/api/instagramProfiles";
import { ActionButton } from "@/shared/ActionButton";

function ExternalLink({ url, label }: { url?: string | null | undefined; label: string }) {
  if (!url || !/^https:\/\//i.test(url)) return null;
  return <a className="underline" href={url} target="_blank" rel="noreferrer">{label}</a>;
}

export function InstagramProfileLookup() {
  const [open, setOpen] = useState(false);
  return <details onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer">Look up an Instagram professional profile</summary>
    {open && <ProfileLookupForm />}
  </details>;
}

function ProfileLookupForm() {
  const [submitted, setSubmitted] = useState<string>();
  const [cursor, setCursor] = useState<string>();
  const lookup = useMutation({
    mutationFn: ({ username, page }: { username: string; page?: string }) => lookupInstagramProfile(username, page)
  });
  const profile = lookup.data?.profile;
  const next = lookup.data?.nextCursor;
  return <div className="space-y-2">
      <p>Find public Business and Creator accounts using an account connected through Facebook Login.</p>
      <form className="flex flex-wrap items-end gap-2" onSubmit={event => {
        event.preventDefault();
        const username = String(new FormData(event.currentTarget).get("username")).trim();
        setSubmitted(username);
        setCursor(undefined);
        lookup.mutate({ username });
      }}>
        <label>Instagram username<input name="username" className="ml-2 rounded border border-white/20 bg-transparent p-2"
          required maxLength={31} pattern="@?[A-Za-z0-9._]{1,30}" /></label>
        <ActionButton type="submit" quiet disabled={lookup.isPending}>Look up profile</ActionButton>
      </form>
      {lookup.isError && <p role="alert">{lookup.error.message}</p>}
      {profile && <>
        <h3 className="font-medium">{profile.name && `${profile.name} · `}@{profile.username}</h3>
        {profile.biography && <p>{profile.biography}</p>}
        <div className="flex flex-wrap gap-2">
          {profile.followersCount != null && <span>{profile.followersCount.toLocaleString()} followers</span>}
          {profile.followsCount != null && <span>{profile.followsCount.toLocaleString()} following</span>}
          {profile.mediaCount != null && <span>{profile.mediaCount.toLocaleString()} posts</span>}
          <ExternalLink url={profile.website} label="Profile website" />
          <ExternalLink url={profile.profilePictureUrl} label="Profile picture" />
        </div>
        <ul className="space-y-2">{lookup.data?.media?.map(media => <li key={media.id} className="space-y-1 rounded border border-white/15 p-2">
          <p>{media.caption || media.mediaProductType || media.mediaType || "Instagram post"}</p>
          {media.timestamp && <time dateTime={media.timestamp}>{new Date(media.timestamp).toLocaleString()}</time>}
          <div className="flex flex-wrap gap-2">
            {media.likeCount != null && <span>{media.likeCount.toLocaleString()} likes</span>}
            {media.commentsCount != null && <span>{media.commentsCount.toLocaleString()} comments</span>}
            {media.viewCount != null && <span>{media.viewCount.toLocaleString()} views</span>}
            <ExternalLink url={media.permalink} label="Open on Instagram" />
            <ExternalLink url={media.mediaUrl} label="Open media" />
            <ExternalLink url={media.thumbnailUrl} label="Open thumbnail" />
            {media.children?.map((slide, index) => <ExternalLink key={slide.id} url={slide.mediaUrl ?? slide.thumbnailUrl} label={`Open slide ${index + 1}`} />)}
          </div>
        </li>)}</ul>
        {submitted && next && <ActionButton type="button" quiet disabled={lookup.isPending} onClick={() => {
          setCursor(next);
          lookup.mutate({ username: submitted, page: next });
        }}>Older profile media</ActionButton>}
        {submitted && cursor && <ActionButton type="button" quiet disabled={lookup.isPending} onClick={() => {
          setCursor(undefined);
          lookup.mutate({ username: submitted });
        }}>Newest profile media</ActionButton>}
      </>}
  </div>;
}
