import { useMutation } from "@tanstack/react-query";

import { checkInstagramMedia, type InstagramPublishRequest } from "@/api/instagramPublishing";
import { ActionButton } from "@/shared/ActionButton";

type Media = NonNullable<NonNullable<InstagramPublishRequest["post"]>["media"]>[number];

export function splitPublishingUrls(value: string) {
  return value.split(/\s+/).filter(Boolean);
}

export function readPublishingMedia(fields: FormData): Media[] {
  const defaultType = String(fields.get("contentType") ?? "image/jpeg");
  return splitPublishingUrls(String(fields.get("media") ?? "")).map((url, index) => {
    const read = (key: string) => String(fields.get(`media-${index}-${key}`) ?? "").trim();
    const contentType = read("contentType") || defaultType;
    const details: NonNullable<Media["details"]> = {};
    for (const key of ["filename", "title", "altText", "thumbnail"] as const) {
      const value = read(key);
      if (value) details[key] = value;
    }
    for (const key of ["size", "width", "height", "duration"] as const) {
      const value = read(key);
      if (value) details[key] = Number(value);
    }
    return { url, contentType, ...(Object.keys(details).length ? { details } : {}) };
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

export function InstagramPublishMediaDetails({ urls, fieldClass }: { urls: string[]; fieldClass: string }) {
  return <details>
    <summary className="cursor-pointer">Individual media settings</summary>
    <div className="space-y-3">
      {urls.length === 0 && <p>Add media URLs to edit their settings.</p>}
      {urls.map((url, index) => <fieldset key={`${index}:${url}`} className="space-y-2 rounded-xl border border-white/15 p-3">
        <legend>Media item {index + 1}</legend>
        <CheckMedia url={url} index={index} />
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
