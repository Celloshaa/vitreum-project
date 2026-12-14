import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";

import { editInstagramPost, instagramPublishingKey, type InstagramPostChanges } from "@/api/instagramPublishing";
import { ActionButton } from "@/shared/ActionButton";

const labelFields = [
  { field: "tags", title: "Publication tags" },
  { field: "hashtags", title: "Hashtag labels" },
  { field: "mentions", title: "Mention labels" }
] as const;

export function readPublicationLabels(value: FormDataEntryValue | null) {
  return String(value ?? "").split(",").map(label => label.trim()).filter(Boolean);
}

export function InstagramPostEditor({ postId, caption, fieldClass }: { postId: string; caption: string; fieldClass: string }) {
  const [delivery, setDelivery] = useState("keep");
  const [attempt, setAttempt] = useState<{ intent: string; requestId: string }>();
  const [feedback, setFeedback] = useState<string>();
  const client = useQueryClient();
  const edit = useMutation({
    mutationFn: ({ requestId, changes }: { requestId: string; changes: InstagramPostChanges }) => editInstagramPost(postId, requestId, changes),
    onSuccess: async result => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        await client.invalidateQueries({ queryKey: instagramPublishingKey });
      }
    }
  });
  return <details>
    <summary className="cursor-pointer">Edit unpublished post</summary>
    <form className="space-y-2" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      const text = String(fields.get("editCaption") ?? "");
      const title = String(fields.get("editTitle") ?? "").trim();
      const timeZone = String(fields.get("editTimeZone") ?? "").trim();
      const changes: InstagramPostChanges = {};
      if (fields.has("replaceCaption")) changes.text = text;
      if (title || fields.has("clearTitle")) changes.title = fields.has("clearTitle") ? "" : title;
      if (timeZone) changes.timeZone = timeZone;
      for (const { field } of labelFields) {
        const values = readPublicationLabels(fields.get(field));
        if (fields.has(`clear-${field}`)) changes[field] = [];
        else if (values.length) changes[field] = values;
      }
      if (delivery === "draft") changes.isDraft = true;
      if (delivery === "now") changes.publishNow = true;
      if (delivery === "schedule") {
        changes.scheduledFor = new Date(String(fields.get("newSchedule"))).toISOString();
      }
      if (!Object.keys(changes).length) {
        setFeedback("Choose a change to save.");
        return;
      }
      const intent = JSON.stringify(changes);
      const requestId = attempt?.intent === intent ? attempt.requestId : crypto.randomUUID();
      setAttempt({ intent, requestId });
      setFeedback(undefined);
      edit.mutate({ requestId, changes });
    }}>
      <label className="block"><input type="checkbox" name="replaceCaption" /> Replace caption</label>
      <label className="block">Edited caption<textarea name="editCaption" defaultValue={caption} maxLength={2200} className={fieldClass} /></label>
      <label className="block">New publishing title<input name="editTitle" maxLength={2200} className={fieldClass} /></label>
      <label className="block"><input type="checkbox" name="clearTitle" /> Clear publishing title</label>
      <label className="block">Delivery<select className={fieldClass} value={delivery} onChange={event => setDelivery(event.target.value)}>
        <option value="keep">Leave delivery unchanged</option><option value="draft">Return to draft</option>
        <option value="schedule">Set a new publishing time</option><option value="now">Publish now</option>
      </select></label>
      {delivery === "schedule" && <label className="block">New scheduled time (device time zone)
        <input type="datetime-local" name="newSchedule" className={fieldClass} required />
      </label>}
      <label className="block">Stored publishing time zone (optional)<input name="editTimeZone" maxLength={128}
        placeholder="America/New_York" className={fieldClass} /></label>
      {labelFields.map(({ field, title }) => <fieldset key={field}>
        <label className="block">{title} (comma-separated)<input name={field} className={fieldClass} /></label>
        <label className="block"><input type="checkbox" name={`clear-${field}`} /> Clear {title.toLowerCase()}</label>
      </fieldset>)}
      <ActionButton type="submit" disabled={edit.isPending}>{delivery === "now" ? "Save and publish now" : "Save post edits"}</ActionButton>
      {(feedback || edit.isError) && <p role="alert">{feedback ?? edit.error?.message}</p>}
      {edit.isSuccess && !feedback && <p role="status">{["succeeded", "reconciled"].includes(edit.data.state ?? "")
        ? "Post edits saved." : "The publishing service has yet to confirm these edits."}</p>}
    </form>
  </details>;
}
