import { useMutation } from "@tanstack/react-query";
import { useState } from "react";

import { uploadMediaToSignedUrl } from "@/api/client";
import {
  checkInstagramMedia,
  completeInstagramMediaUpload,
  createInstagramMediaUpload,
  createInstagramMediaUploadLink,
  getInstagramMediaUploadLink,
  readInstagramMediaPreparation,
  startInstagramMediaPreparation,
  type InstagramMediaPreparationRequest,
  type InstagramPublishRequest
} from "@/api/instagramPublishing";
import { ActionButton } from "@/shared/ActionButton";

type Media = NonNullable<NonNullable<InstagramPublishRequest["post"]>["media"]>[number];

export function splitPublishingUrls(value: string) {
  return value.split(/\s+/).filter(Boolean);
}

export function readPublishingMedia(fields: FormData): Media[] {
  const defaultType = String(fields.get("contentType") ?? "image/jpeg");
  return splitPublishingUrls(String(fields.get("media") ?? "")).map((url, index) => {
    const read = (key: string) => String(fields.get(`media-${index}-${key}`) ?? "").trim();
    const preparedUrl = read("preparedUrl");
    const contentType = read("preparedContentType") || read("contentType") || defaultType;
    const details: NonNullable<Media["details"]> = {};
    for (const key of ["filename", "title", "altText", "thumbnail"] as const) {
      const value = read(key);
      if (value) details[key] = value;
    }
    for (const key of preparedUrl ? [] : ["size", "width", "height", "duration"] as const) {
      const value = read(key);
      if (value) details[key] = Number(value);
    }
    return { url: preparedUrl || url, contentType, ...(Object.keys(details).length ? { details } : {}) };
  });
}

function CheckMedia({ url, index }: { url: string; index: number }) {
  const check = useMutation({ mutationFn: () => checkInstagramMedia(url) });
  const result = check.data;
  const error = result?.errorCode === "unreachable" ? "The media URL could not be reached."
    : result?.errorCode === "address_not_allowed" ? "Use a public media URL."
    : "The file could not be validated as supported media.";
  return <div className="space-y-1">
    <ActionButton type="button" quiet disabled={check.isPending || !/^https?:\/\//i.test(url)} onClick={() => check.mutate()}>Check media item {index + 1}</ActionButton>
    {check.isError && <p role="alert">{check.error.message}</p>}
    {result && <p role="status">{result.valid
      ? [result.format, result.contentType,
        result.size != null ? `${result.size.toLocaleString()} bytes` : undefined,
        result.width != null && result.height != null ? `${result.width} × ${result.height}` : undefined,
        result.inspection === "decoded" ? "Decoded" : "Header inspected",
        result.withinInstagramLimit === false ? "Exceeds Instagram size limit" : undefined
      ].filter(Boolean).join(" · ")
      : error}</p>}
  </div>;
}

const directMediaUploadTypes = [
  "image/jpeg", "image/jpg", "image/png", "image/webp", "image/gif",
  "video/mp4", "video/mpeg", "video/quicktime", "video/avi", "video/x-msvideo", "video/webm", "video/x-m4v",
  "application/pdf", "audio/mpeg", "audio/mp4", "audio/aac", "audio/ogg", "audio/wav", "audio/webm",
  "audio/x-m4a", "application/x-subrip", "text/vtt"
] as const;
const directMediaUploadTypeSet = new Set<string>(directMediaUploadTypes);
const directMediaUploadMaxBytes = 5368709120;

export function InstagramDirectMediaUpload({ onFiles }: { onFiles: (urls: string[]) => void }) {
  const [file, setFile] = useState<File>();
  const upload = useMutation({
    mutationFn: async () => {
      if (!file) throw new Error("Choose a file to upload.");
      const contentType = file.type.trim().toLowerCase();
      if (!directMediaUploadTypeSet.has(contentType)) throw new Error("This file type is not supported.");
      if (file.size > directMediaUploadMaxBytes) throw new Error("The file is larger than the 5 GB upload limit.");

      const ticket = await createInstagramMediaUpload({
        requestId: crypto.randomUUID(),
        filename: file.name,
        contentType,
        size: file.size
      });
      if (!ticket.id || !ticket.uploadUrl) throw new Error("The media upload ticket was incomplete.");
      await uploadMediaToSignedUrl(ticket.uploadUrl, file, contentType);
      const completed = await completeInstagramMediaUpload(ticket.id, crypto.randomUUID());
      if (!completed.url) throw new Error("The completed media upload did not return a public URL.");
      return completed.url;
    },
    onSuccess: url => onFiles([url])
  });

  return <div className="space-y-2 rounded-xl border border-white/15 p-3">
    <div>
      <p className="font-medium">Upload a file directly</p>
      <p className="text-sm opacity-80">The file is sent directly to the temporary provider upload URL, then added to this post.</p>
    </div>
    <input
      aria-label="Media file to upload"
      type="file"
      accept={directMediaUploadTypes.join(",")}
      disabled={upload.isPending}
      onChange={event => setFile(event.currentTarget.files?.[0])}
    />
    <ActionButton type="button" quiet disabled={!file || upload.isPending} onClick={() => upload.mutate()}>
      Upload selected file
    </ActionButton>
    {upload.isError && <p role="alert">{upload.error.message}</p>}
    {upload.isSuccess && <p role="status">Upload complete.</p>}
  </div>;
}

export function InstagramMediaUploadLink({ onFiles }: { onFiles: (urls: string[]) => void }) {
  const create = useMutation({ mutationFn: () => createInstagramMediaUploadLink(crypto.randomUUID()) });
  const link = create.data;
  const refresh = useMutation({
    mutationFn: () => getInstagramMediaUploadLink(link?.id ?? ""),
    onSuccess: result => {
      const urls = (result.files ?? []).map(file => file.url).filter((url): url is string => Boolean(url));
      if (urls.length) onFiles(urls);
    }
  });
  const current = refresh.data ?? link;
  return <div className="space-y-2 rounded-xl border border-white/15 p-3">
    <div>
      <p className="font-medium">Upload from this device</p>
      <p className="text-sm opacity-80">Create a temporary upload page, add files there, then bring the completed files back into this post.</p>
    </div>
    {!link ? (
      <ActionButton type="button" quiet disabled={create.isPending} onClick={() => create.mutate()}>
        Create temporary upload page
      </ActionButton>
    ) : (
      <div className="flex flex-wrap items-center gap-2">
        {link.uploadUrl && <a href={link.uploadUrl} target="_blank" rel="noopener noreferrer" className="underline">Open temporary upload page</a>}
        <ActionButton type="button" quiet disabled={refresh.isPending || !link.id} onClick={() => refresh.mutate()}>
          Use uploaded files
        </ActionButton>
      </div>
    )}
    {create.isError && <p role="alert">{create.error.message}</p>}
    {refresh.isError && <p role="alert">{refresh.error.message}</p>}
    {current && <p role="status">Upload page status: {current.status ?? "pending"}{(current.files?.length ?? 0) > 0 ? " - " + current.files?.length + " file(s) ready" : ""}</p>}
  </div>;
}

function PrepareMedia({ url, index, kind }: { url: string; index: number; kind: NonNullable<InstagramMediaPreparationRequest["kind"]> }) {
  const [requestId, setRequestId] = useState<string>();
  const [applied, setApplied] = useState(false);
  const status = useMutation({ mutationFn: (id: string) => readInstagramMediaPreparation(id) });
  const start = useMutation({
    mutationFn: (id: string) => startInstagramMediaPreparation({ requestId: id, url, kind }),
    onSuccess: receipt => {
      if (receipt.jobId) status.mutate(receipt.jobId);
    }
  });
  const jobId = start.data?.jobId;
  const output = status.data;
  const readyUrl = output?.status === "succeeded" && output.changed ? output.url : undefined;
  return <div className="space-y-1">
    {!jobId && <ActionButton type="button" quiet disabled={start.isPending || !/^https:\/\//i.test(url)} onClick={() => {
      const id = requestId ?? crypto.randomUUID();
      setRequestId(id);
      start.mutate(id);
    }}>Prepare media item {index + 1} for Instagram</ActionButton>}
    {jobId && (!output || output.status === "queued" || output.status === "running") &&
      <ActionButton type="button" quiet disabled={status.isPending} onClick={() => status.mutate(jobId)}>Check preparation status</ActionButton>}
    {(start.isError || status.isError) && <p role="alert">{(status.error ?? start.error)?.message}</p>}
    {start.isSuccess && !jobId && <p role="status">Instagram has yet to confirm the preparation request.</p>}
    {output && <div role="status">
      {output.status === "queued" || output.status === "running" ? <p>Preparation {output.status}. {output.done} of {output.total} processed.</p> : null}
      {output.status === "failed" && <p>Preparation failed{output.errorCodes?.length ? ` (${output.errorCodes.join(", ")})` : ""}.</p>}
      {output.status === "succeeded" && <p>{output.changed ? "Prepared file ready." : "The original file already meets Instagram’s requirements."}</p>}
      {output.originalSize != null && output.outputSize != null && <p>{output.originalSize.toLocaleString()} → {output.outputSize.toLocaleString()} bytes</p>}
    </div>}
    {readyUrl && <label className="block"><input type="checkbox" checked={applied}
      onChange={event => setApplied(event.target.checked)} /> Use prepared file for media item {index + 1}</label>}
    {applied && readyUrl && <>
      <input type="hidden" name={`media-${index}-preparedUrl`} value={readyUrl} />
      {output?.mediaType === "image" && <input type="hidden" name={`media-${index}-preparedContentType`} value="image/jpeg" />}
      {output?.mediaType === "video" && <p>Set the prepared video’s format in the media settings below.</p>}
    </>}
  </div>;
}

export function InstagramPublishMediaDetails({ urls, fieldClass, kind }: {
  urls: string[]; fieldClass: string; kind: NonNullable<InstagramMediaPreparationRequest["kind"]>
}) {
  return <details>
    <summary className="cursor-pointer">Individual media settings</summary>
    <div className="space-y-3">
      {urls.length === 0 && <p>Add media URLs to edit their settings.</p>}
      {urls.map((url, index) => <fieldset key={`${index}:${url}`} className="space-y-2 rounded-xl border border-white/15 p-3">
        <legend>Media item {index + 1}</legend>
        <CheckMedia url={url} index={index} />
        <PrepareMedia key={kind} url={url} index={index} kind={kind} />
        <label className="block"><span>Format for item {index + 1}</span><select name={`media-${index}-contentType`} className={fieldClass}>
          <option value="">Use the post’s default format</option>
          <option value="image/jpeg">JPEG</option><option value="image/png">PNG</option>
          <option value="video/mp4">MP4</option><option value="video/quicktime">MOV</option>
        </select></label>
        <label className="block"><span>Alt text for item {index + 1}</span><textarea name={`media-${index}-altText`} className={fieldClass} rows={2} /></label>
        <div className="grid gap-2 sm:grid-cols-2">
          <label><span>Media title</span><input name={`media-${index}-title`} className={fieldClass} /></label>
          <label><span>File name</span><input name={`media-${index}-filename`} className={fieldClass} /></label>
          <label><span>File size in bytes</span><input name={`media-${index}-size`} className={fieldClass} type="number" min="1" step="1" /></label>
          <label><span>Video duration in seconds</span><input name={`media-${index}-duration`} className={fieldClass} type="number" min="0" step="any" /></label>
          <label><span>Width in pixels</span><input name={`media-${index}-width`} className={fieldClass} type="number" min="1" step="1" /></label>
          <label><span>Height in pixels</span><input name={`media-${index}-height`} className={fieldClass} type="number" min="1" step="1" /></label>
        </div>
        <label className="block"><span>Public HTTPS thumbnail URL</span>
          <input name={`media-${index}-thumbnail`} className={fieldClass} type="url" pattern="https://.*" />
        </label>
      </fieldset>)}
    </div>
  </details>;
}
