import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";

import { changeInstagramPostRecycling, instagramPublishingKey, type InstagramPostRecyclingRequest } from "@/api/instagramPublishing";
import { ActionButton } from "@/shared/ActionButton";

export function InstagramPostRecycling({ postId, fieldClass }: { postId: string; fieldClass: string }) {
  const client = useQueryClient();
  const [submitted, setSubmitted] = useState<{ intent: string; requestId: string }>();
  const change = useMutation({
    mutationFn: (request: InstagramPostRecyclingRequest) => changeInstagramPostRecycling(postId, request),
    onSuccess: async result => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        await client.invalidateQueries({ queryKey: instagramPublishingKey });
      }
    }
  });

  function submit(options: Omit<InstagramPostRecyclingRequest, "requestId">) {
    const intent = JSON.stringify(options);
    const requestId = submitted?.intent === intent ? submitted.requestId : crypto.randomUUID();
    setSubmitted({ intent, requestId });
    change.mutate({ requestId, ...options });
  }

  return <details>
    <summary className="cursor-pointer">Repost schedule</summary>
    <form className="space-y-2" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      const gap = fields.get("gap");
      const interval = fields.get("interval");
      const start = fields.get("start");
      const end = fields.get("end");
      const maximum = fields.get("maximum");
      const captions = String(fields.get("captions") ?? "").split("\n").map(line => line.trim()).filter(Boolean);
      const clearEndDate = fields.has("clearEndDate");
      const clearMaximumCopies = fields.has("clearMaximumCopies");
      submit({ settings: {
        enabled: true,
        ...(gap ? { gap: Number(gap) } : {}),
        ...(interval ? { interval: Number(interval) as 0 | 1 } : {}),
        ...(start ? { startDate: new Date(String(start)).toISOString() } : {}),
        ...(clearEndDate ? { clearEndDate: true } : end ? { endDate: new Date(String(end)).toISOString() } : {}),
        ...(clearMaximumCopies ? { clearMaximumCopies: true } : maximum ? { maximumCopies: Number(maximum) } : {}),
        ...(fields.has("clearCaptions") ? { captionVariations: [] } : captions.length ? { captionVariations: captions } : {})
      } });
    }}>
      <label className="block">Repeat every <input type="number" name="gap" min="1" max={Number.MAX_SAFE_INTEGER} className={fieldClass} /></label>
      <label className="block">Interval <select name="interval" className={fieldClass}>
        <option value="">Keep current interval</option><option value="0">Weeks</option><option value="1">Months</option>
      </select></label>
      <label className="block">Start after <input type="datetime-local" name="start" className={fieldClass} /></label>
      <label className="block">Stop at <input type="datetime-local" name="end" className={fieldClass} /></label>
      <label className="block"><input type="checkbox" name="clearEndDate" /> Clear end date</label>
      <label className="block">Maximum copies <input type="number" name="maximum" min="1" max={Number.MAX_SAFE_INTEGER} className={fieldClass} /></label>
      <label className="block"><input type="checkbox" name="clearMaximumCopies" /> Clear copy limit</label>
      <label className="block">Alternate captions (2–20, one per line) <textarea name="captions" rows={2} className={fieldClass} /></label>
      <label className="block"><input type="checkbox" name="clearCaptions" /> Clear alternate captions</label>
      <div className="flex flex-wrap gap-2">
        <ActionButton type="submit" disabled={change.isPending}>Save repost schedule</ActionButton>
        <ActionButton type="button" quiet disabled={change.isPending} onClick={() => submit({ stop: true })}>Stop reposting</ActionButton>
      </div>
      {change.isError && <p role="alert">{change.error.message}</p>}
      {change.isSuccess && <p role="status">{["succeeded", "reconciled"].includes(change.data.state ?? "")
        ? "Repost schedule updated." : "Instagram has yet to confirm the change."}</p>}
    </form>
  </details>;
}
