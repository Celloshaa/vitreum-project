import { useState } from "react";
import { useMutation } from "@tanstack/react-query";

import { getInstagramAccountContact, updateInstagramAccountSettings } from "@/api/instagramAccountHealth";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramAccountSettings() {
  const [displayName, setDisplayName] = useState("");
  const [username, setUsername] = useState("");
  const [userId, setUserId] = useState("");
  const [lookupId, setLookupId] = useState<string>();
  const [attempt, setAttempt] = useState<{ key: string; id: string }>();
  const save = useMutation({ mutationFn: () => {
    const key = JSON.stringify([displayName, username]);
    const id = attempt?.key === key ? attempt.id : crypto.randomUUID();
    setAttempt({ key, id });
    return updateInstagramAccountSettings(id, displayName.trim() || undefined, username.trim() || undefined);
  }, onSuccess: result => { if (result.state === "succeeded") setAttempt(undefined); } });
  const contact = useMutation({ mutationFn: ({ id, refresh }: { id: string; refresh: boolean }) => getInstagramAccountContact(id, refresh) });
  const result = contact.data;
  return <div className="mt-3 space-y-3">
    <form className="space-y-2" onSubmit={event => { event.preventDefault(); save.mutate(); }}>
      <h3>Connection labels</h3>
      <p>These labels override the connected account record. They do not change your Instagram profile.</p>
      <label className="block">Connection display name<input className="block w-full" value={displayName} maxLength={255}
        onChange={event => { setDisplayName(event.target.value); save.reset(); }} /></label>
      <label className="block">Connection username label<input className="block w-full" value={username} maxLength={255}
        onChange={event => { setUsername(event.target.value); save.reset(); }} /></label>
      <ActionButton type="submit" disabled={save.isPending || (!displayName.trim() && !username.trim())}>Save connection labels</ActionButton>
      {save.isError && <p role="alert">{save.error.message}</p>}
      {save.data && <p role="status">{save.data.state === "succeeded" ? "Connection labels updated." : "The update is not yet confirmed."}</p>}
    </form>
    <form className="space-y-2" onSubmit={event => {
      event.preventDefault(); setLookupId(userId); contact.mutate({ id: userId, refresh: false });
    }}>
      <h3>Instagram contact relationship</h3>
      <p>Use the Instagram-scoped author ID from a message or comment. Instagram may require the person to message you first.</p>
      <label className="block">Instagram contact ID<input className="block w-full" inputMode="numeric" pattern="[0-9]{1,30}"
        maxLength={30} required value={userId} onChange={event => { setUserId(event.target.value); contact.reset(); setLookupId(undefined); }} /></label>
      <ActionButton type="submit" disabled={contact.isPending || !/^[0-9]{1,30}$/.test(userId)}>Check contact relationship</ActionButton>
      {lookupId && result && <ActionButton type="button" disabled={contact.isPending}
        onClick={() => contact.mutate({ id: lookupId, refresh: true })}>Refresh contact relationship</ActionButton>}
      {contact.isError && <p role="alert">{contact.error.message}</p>}
      {result && <div role="status">
        <p>{result.username && `@${result.username} · `}{result.name}</p>
        <p>{result.isFollower === true ? "Follows your Instagram account" : result.isFollower === false ? "Does not follow your Instagram account"
          : `Relationship unavailable${result.unavailableReason ? ` · ${result.unavailableReason.replaceAll("_", " ")}` : ""}`}</p>
        {result.isFollowedByAccount != null && <p>{result.isFollowedByAccount ? "Your account follows this contact" : "Your account does not follow this contact"}</p>}
        {result.followerCount != null && <p>{result.followerCount} followers</p>}
        {result.isVerified != null && <p>{result.isVerified ? "Verified account" : "Account is not verified"}</p>}
      </div>}
    </form>
  </div>;
}
