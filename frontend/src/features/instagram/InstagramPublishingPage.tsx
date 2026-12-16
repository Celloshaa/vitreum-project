import { useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Navigate } from "react-router";

import {
  getInstagramReelSound,
  instagramPublishingKey,
  listInstagramPosts,
  type InstagramPostFilters,
  listInstagramReelSounds,
  publishInstagramPost,
  readDailyInstagramUsage,
  readInstagramPublishingQuota,
  researchInstagramHashtag,
  reviewInstagramPost,
  validateInstagramPost,
  type InstagramPublishRequest,
  type InstagramReelSound
} from "@/api/instagramPublishing";
import { useInstagramStatus, useSession } from "@/api/queries";
import { readInstagramStatusState, readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingScreen } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";
import { InstagramCollaborations } from "./InstagramCollaborations";
import { InstagramPostActions } from "./InstagramPostActions";
import { InstagramPostEditor, readPublicationLabels } from "./InstagramPostEditor";
import { InstagramPostRecycling } from "./InstagramPostRecycling";
import { InstagramPublishingQueuePicker } from "./InstagramPublishingQueuePicker";
import { InstagramPublishingQueueSettings } from "./InstagramPublishingQueueSettings";
import { InstagramCommentAutomations } from "./InstagramCommentAutomations";
import { InstagramExternalPosts } from "./InstagramExternalPosts";
import { InstagramPublishedMedia } from "./InstagramPublishedMedia";
import { InstagramComments } from "./InstagramComments";
import { InstagramPublishingTags, readPublishingTags } from "./InstagramPublishingTags";
import { InstagramDirectMediaUpload, InstagramMediaUploadLink, InstagramPublishMediaDetails, readPublishingMedia, splitPublishingUrls } from "./InstagramPublishingMedia";

const fieldClass = "w-full rounded-xl border border-white/20 bg-black/20 px-3 py-2 text-foreground";

function postKind(value: FormDataEntryValue | null) {
  switch (value) {
    case "carousel": return 1;
    case "story": return 2;
    case "reel": return 3;
    default: return 0;
  }
}

function instagramHandles(value: FormDataEntryValue | null) {
  return String(value ?? "").split(/[\s,]+/).filter(Boolean).map(handle => handle.replace(/^@/, ""));
}

function InstagramReelSounds({ onSelect }: { onSelect: (sound: InstagramReelSound) => void }) {
  const search = useMutation({ mutationFn: ({ kind, term }: { kind: 0 | 1; term: string }) =>
    listInstagramReelSounds(kind, term) });
  const details = useMutation({ mutationFn: getInstagramReelSound });
  const preview = details.data?.instagramPreviewUrl ?? details.data?.audioUrl;
  return (
    <details className="mb-4">
      <summary className="cursor-pointer">Instagram Reel audio catalog</summary>
      <form className="my-3 flex flex-wrap items-end gap-3" onSubmit={event => {
        event.preventDefault();
        const fields = new FormData(event.currentTarget);
        details.reset();
        search.mutate({ kind: fields.get("kind") === "original" ? 1 : 0, term: String(fields.get("sound")) });
      }}>
        <label><span>Audio type</span><select name="kind" className={fieldClass}>
          <option value="music">Music</option><option value="original">Original sounds</option>
        </select></label>
        <label><span>Search audio or leave blank for trending</span><input name="sound" maxLength={200} className={fieldClass} /></label>
        <ActionButton type="submit" disabled={search.isPending}>Find audio</ActionButton>
      </form>
      {(search.isError || details.isError) && <p role="alert">{(details.error ?? search.error)?.message}</p>}
      {search.data?.length === 0 && <p>No audio found.</p>}
      {search.data?.length ? <ul className="space-y-2">
        {search.data.map(sound => <li key={sound.audioId} className="flex flex-wrap items-center gap-3">
          <span>{sound.title || sound.audioId}{sound.artist ? ` · ${sound.artist}` : ""}</span>
          <button type="button" className="underline" disabled={!sound.audioId || details.isPending}
            onClick={() => sound.audioId && details.mutate(sound.audioId)}>Refresh details and preview</button>
          <button type="button" className="underline" disabled={!sound.audioId}
            onClick={() => onSelect(sound)}>Use for Reel</button>
        </li>)}
      </ul> : null}
      {details.data && <div className="my-3" aria-live="polite">
        <p>{details.data.title || details.data.audioId}
          {details.data.artist ? ` · ${details.data.artist}` : ""}
          {details.data.durationMilliseconds == null ? "" : ` · ${Math.round(details.data.durationMilliseconds / 1000)} seconds`}
        </p>
        {preview && /^https:\/\//i.test(preview) &&
          <a className="underline" href={preview} target="_blank" rel="noreferrer">Open audio preview</a>}
      </div>}
    </details>
  );
}

function InstagramPublishingLimits() {
  const [open, setOpen] = useState(false);
  const [date, setDate] = useState("");
  const daily = useQuery({
    queryKey: [...instagramPublishingKey, "daily", date],
    queryFn: () => readDailyInstagramUsage(date),
    enabled: open
  });
  const quota = useQuery({
    queryKey: [...instagramPublishingKey, "quota"],
    queryFn: readInstagramPublishingQuota,
    enabled: open
  });

  return (
    <details className="rounded-xl border border-white/15 p-3" onToggle={event => setOpen(event.currentTarget.open)}>
      <summary className="cursor-pointer">Publishing limits</summary>
      {open ? (
        <div className="mt-3 space-y-3">
          <label className="block space-y-1">
            <span>Check a date (UTC)</span>
            <input className={fieldClass} type="date" value={date} onChange={event => setDate(event.currentTarget.value)} />
          </label>
          {daily.data ? (
            <p>{daily.data.remaining} of {daily.data.limit} posts remaining for {daily.data.date} (UTC).</p>
          ) : <p role="status">{daily.isError ? "Daily usage unavailable." : "Checking daily usage…"}</p>}
          {quota.data ? (
            <p>
              Instagram’s rolling window has {quota.data.used} of {quota.data.limit} posts used.
              {quota.data.windowSeconds != null ? ` Window length ${quota.data.windowSeconds / 3600} hours.` : ""}
              {quota.data.canPostMore === false ? " Instagram is currently at its limit." : ""}
            </p>
          ) : <p role="status">{quota.isError ? "Instagram quota unavailable." : "Checking Instagram quota…"}</p>}
        </div>
      ) : null}
    </details>
  );
}

function InstagramHashtagResearch() {
  const search = useMutation({ mutationFn: ({ term, limit }: { term: string; limit: number }) =>
    researchInstagramHashtag(term, limit) });
  return (
    <details>
      <summary className="cursor-pointer">Hashtag research</summary>
      <form className="my-3 flex flex-wrap items-end gap-3" onSubmit={event => {
        event.preventDefault();
        const fields = new FormData(event.currentTarget);
        search.mutate({ term: String(fields.get("hashtag")), limit: Number(fields.get("limit")) });
      }}>
        <label><span>Instagram hashtag</span><input className={fieldClass} name="hashtag" required maxLength={101} /></label>
        <label><span>Posts per group</span><input className={fieldClass} name="limit" type="number" min="1" max="50" defaultValue="24" required /></label>
        <ActionButton type="submit" disabled={search.isPending}>Search</ActionButton>
      </form>
      {search.isError ? <p role="alert">{search.error.message}</p> : null}
      {search.data ? (
        <div className="space-y-3" aria-live="polite">
          <p>#{search.data.name}{search.data.recentlySearchedCount == null ? "" :
            ` · ${search.data.recentlySearchedCount} of ${search.data.weeklySearchLimit} unique searches used in the rolling week`}</p>
          {([['Top posts', search.data.top], ['Recent posts (24 hours)', search.data.recent]] as const).map(([label, posts]) => (
            <section key={label}>
              <h3 className="font-medium">{label}</h3>
              {posts?.length ? <ul className="space-y-2">
                {posts.map(post => (
                  <li key={post.id} className="rounded-xl border border-white/15 p-3">
                    <p>{post.caption || post.mediaProductType || post.mediaType || "Instagram post"}</p>
                    <p className="text-sm text-foreground/65">
                      {post.likeCount == null ? "" : `${post.likeCount} likes `}
                      {post.commentsCount == null ? "" : `${post.commentsCount} comments`}
                    </p>
                    {post.permalink && /^https:\/\/(www\.)?instagram\.com\//i.test(post.permalink) ? (
                      <a className="underline" href={post.permalink} target="_blank" rel="noreferrer">View on Instagram</a>
                    ) : null}
                  </li>
                ))}
              </ul> : <p>No public posts returned.</p>}
            </section>
          ))}
        </div>
      ) : null}
    </details>
  );
}

function InstagramPostReview({ postId }: { postId: string }) {
  const client = useQueryClient();
  const [submitted, setSubmitted] = useState<{ requestId: string; approve: boolean; comment: string }>();
  const review = useMutation({
    mutationFn: ({ requestId, approve, comment }: NonNullable<typeof submitted>) =>
      reviewInstagramPost(postId, requestId, approve, comment),
    onSuccess: async (result) => {
      if (result.state === "succeeded" || result.state === "reconciled") {
        await client.invalidateQueries({ queryKey: instagramPublishingKey });
      }
    }
  });
  return <details>
    <summary className="cursor-pointer">Review scheduled post</summary>
    <form className="space-y-2" onSubmit={event => {
      event.preventDefault();
      const fields = new FormData(event.currentTarget);
      const approve = fields.get("decision") === "approve";
      const comment = String(fields.get("comment") ?? "").trim();
      const choice = submitted?.approve === approve && submitted.comment === comment
        ? submitted : { requestId: crypto.randomUUID(), approve, comment };
      setSubmitted(choice);
      review.mutate(choice);
    }}>
      <label className="block"><span>Decision</span><select name="decision" className={fieldClass} required defaultValue="">
        <option value="">Choose a decision</option>
        <option value="approve">Approve publishing</option>
        <option value="reject">Return to draft</option>
      </select></label>
      <label className="block"><span>Review comment</span><textarea name="comment" maxLength={2000} className={fieldClass} rows={2} /></label>
      <ActionButton type="submit" disabled={review.isPending}>Submit review decision</ActionButton>
      {review.isError && <p role="alert">{review.error.message}</p>}
      {review.isSuccess && <p role="status">{["succeeded", "reconciled"].includes(review.data.state ?? "")
        ? "Review submitted." : "Instagram has yet to confirm the review."}</p>}
    </form>
  </details>;
}

export default function InstagramPublishingPage() {
  const session = useSession();
  const status = useInstagramStatus(Boolean(session.data?.authenticated));
  const sessionState = readSessionState(session);
  const connectionState = readInstagramStatusState(status);
  const connected = connectionState === "connected";
  const [kind, setKind] = useState("feed");
  const [mode, setMode] = useState("draft");
  const [reelSound, setReelSound] = useState<InstagramReelSound>();
  const [composerVersion, setComposerVersion] = useState(0);
  const [mediaText, setMediaText] = useState("");
  const [cursor, setCursor] = useState<string>();
  const [postFilters, setPostFilters] = useState<InstagramPostFilters>({});
  const [filterError, setFilterError] = useState<string>();
  const [feedback, setFeedback] = useState<string>();
  const [attempt, setAttempt] = useState<{ intent: string; requestId: string }>();
  const client = useQueryClient();
  const posts = useQuery({
    queryKey: [...instagramPublishingKey, postFilters, cursor],
    queryFn: () => listInstagramPosts(cursor, postFilters),
    enabled: connected
  });
  const nextCursor = posts.data?.nextCursor;
  const publish = useMutation({ mutationFn: publishInstagramPost });
  const validation = useMutation({ mutationFn: validateInstagramPost });

  function filterPosts(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const fields = new FormData(event.currentTarget);
    const statusValue = String(fields.get("status"));
    const fromDate = String(fields.get("from"));
    const toDate = String(fields.get("to"));
    const from = fromDate ? `${fromDate}T00:00:00Z` : undefined;
    const to = toDate ? `${toDate}T23:59:59.999Z` : undefined;
    if (from && to && Date.parse(from) > Date.parse(to)) {
      setFilterError("Choose an end date on or after the start date.");
      return;
    }
    if (statusValue && (!from || !to || Date.parse(to) - Date.parse(from) > 31 * 86400000)) {
      setFilterError("Choose a date range of up to 31 days to filter by status.");
      return;
    }
    setFilterError(undefined);
    setCursor(undefined);
    setPostFilters({ ...(from ? { from } : {}), ...(to ? { to } : {}), oldestFirst: fields.get("order") === "oldest",
      ...(statusValue ? { status: Number(statusValue) as NonNullable<InstagramPostFilters["status"]> } : {}) });
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const fields = new FormData(form);
    const caption = String(fields.get("text") ?? "");
    const title = String(fields.get("title") ?? "").trim();
    const timeZone = String(fields.get("timeZone") ?? "").trim();
    const publicationTags = readPublicationLabels(fields.get("publicationTags"));
    const publicationHashtags = readPublicationLabels(fields.get("publicationHashtags"));
    const publicationMentions = readPublicationLabels(fields.get("publicationMentions"));
    const pollChoices = fields.getAll("captionPollChoice").map(value => String(value).trim()).filter(Boolean);
    if (pollChoices.length && (pollChoices.length < 2 || !caption.trim())) {
      setFeedback("Add a caption and at least two choices for a caption poll.");
      return;
    }
    const firstComment = String(fields.get("firstComment") ?? "").trim();
    const coverImageUrl = String(fields.get("coverImageUrl") ?? "").trim();
    const coverFrame = String(fields.get("coverFrameMilliseconds") ?? "");
    const audioName = String(fields.get("audioName") ?? "").trim();
    const collaborators = instagramHandles(fields.get("collaborators"));
    const sponsors = instagramHandles(fields.get("brandedContentSponsors"));
    const locationId = String(fields.get("locationId") ?? "").trim();
    const trial = fields.get("trialGraduation");
    const media = readPublishingMedia(fields);
    const schedule = String(fields.get("scheduledFor") ?? "");
    const queueId = String(fields.get("publishingQueueId") ?? "");
    const scheduled = mode === "schedule" || mode === "review";
    if (scheduled && !schedule) {
      setFeedback("Choose when the post should publish.");
      return;
    }
    if (collaborators.length > 3 || sponsors.length > 2 ||
      [...collaborators, ...sponsors].some(handle => !/^(?:[a-z0-9._]{1,30})$/i.test(handle))) {
      setFeedback("Enter up to three valid collaborator usernames and two valid sponsor usernames or IDs.");
      return;
    }
    const tags = readPublishingTags(fields);
    const invalidSlide = [...(tags.userTags ?? []), ...(tags.productTags ?? [])].some(tag => (tag.mediaIndex ?? 0) >= media.length);
    const invisibleUserTag = tags.userTags?.some(tag => {
      const item = media[tag.mediaIndex ?? 0];
      const image = item?.contentType?.startsWith("image/");
      const requiresPosition = kind === "story" ? item != null && !image : image;
      return requiresPosition && (tag.x == null || tag.y == null);
    });
    if (invalidSlide || invisibleUserTag) {
      setFeedback("Choose an existing media slide for every tag and enter both positions for people tagged in photos or video Stories.");
      return;
    }
    const options: NonNullable<NonNullable<InstagramPublishRequest["post"]>["options"]> = {
      ...(title ? { title } : {}),
      ...(timeZone ? { timeZone } : {}),
      ...(publicationTags.length ? { tags: publicationTags } : {}),
      ...(publicationHashtags.length ? { hashtags: publicationHashtags } : {}),
      ...(publicationMentions.length ? { mentions: publicationMentions } : {}),
      ...(mode === "draft" ? { isDraft: true } : {}),
      ...(mode === "review" ? { requiresApproval: true } : {}),
      ...(mode === "queue" ? { usePublishingQueue: true, ...(queueId ? { publishingQueueId: queueId } : {}) } : {}),
      ...(firstComment ? { firstComment } : {}),
      ...(collaborators.length ? { collaborators } : {}),
      ...(sponsors.length ? { brandedContentSponsors: sponsors } : {}),
      ...(fields.has("isPaidPartnership") || sponsors.length ? { isPaidPartnership: true } : {}),
      ...(coverImageUrl ? { coverImageUrl } : {}),
      ...(!coverImageUrl && coverFrame ? { coverFrameMilliseconds: Number(coverFrame) } : {}),
      ...(audioName ? { audioName } : {}),
      ...tags,
      ...(locationId ? { locationId } : {}),
      ...(pollChoices.length ? { poll: { options: pollChoices, extendedDuration: fields.has("captionPollExtended") } } : {}),
      ...(trial === "manual" ? { trialGraduation: 0 } : {}),
      ...(trial === "performance" ? { trialGraduation: 1 } : {}),
      ...(fields.has("disableComments") ? { commentsEnabled: false } : {}),
      ...(fields.has("reelsOnly") ? { shareReelToFeed: false } : {}),
      ...(fields.has("muteAudio") ? { muteAudio: true } : {}),
      ...(kind === "reel" && reelSound?.audioId ? { catalogAudio: {
        audioId: reelSound.audioId,
        audioVolume: Number(fields.get("audioVolume")),
        videoVolume: Number(fields.get("videoVolume"))
      } } : {}),
      ...(fields.has("isAiGenerated") ? { isAiGenerated: true } : {})
    };
    const post: NonNullable<InstagramPublishRequest["post"]> = {
      text: caption,
      kind: postKind(kind),
      media,
      ...(scheduled ? { scheduledFor: new Date(schedule).toISOString() } : {}),
      ...(Object.keys(options).length ? { options } : {})
    };
    const submitter = (event.nativeEvent as SubmitEvent).submitter;
    if (submitter?.getAttribute("value") === "validate") {
      setFeedback(undefined);
      validation.mutate(post);
      return;
    }
    validation.reset();
    const intent = JSON.stringify(post);
    const requestId = attempt?.intent === intent ? attempt.requestId : crypto.randomUUID();
    setAttempt({ intent, requestId });
    setFeedback(undefined);
    try {
      const result = await publish.mutateAsync({ requestId, post });
      if (result.state === "succeeded" || result.state === "reconciled") {
        setFeedback(mode === "draft" ? "Draft saved." : mode === "review" ? "Post submitted for review." : "Publishing request received.");
        form.reset();
        setKind("feed");
        setMode("draft");
        setReelSound(undefined);
        setComposerVersion(version => version + 1);
        setMediaText("");
        setAttempt(undefined);
        setCursor(undefined);
        await client.invalidateQueries({ queryKey: instagramPublishingKey });
      } else {
        setFeedback("The publishing outcome is still unconfirmed. Check your posts before submitting again.");
      }
    } catch {
      setFeedback("Vitreum couldn’t confirm the request. Check your posts before submitting again.");
    }
  }

  if (sessionState === "loading") {
    return <LoadingScreen />;
  }

  if (sessionState === "signed_out") {
    return <Navigate to="/" replace />;
  }

  if (connectionState === "loading") {
    return <LoadingScreen message="Loading your Instagram connection…" />;
  }

  if (connectionState !== "connected") {
    return <Navigate to="/dashboard" replace />;
  }

  return (
    <ProductShell instagramConnected={connected}>
      {connected ? (
        <div className="space-y-5">
          <SurfaceCard>
            <SurfaceCard.Header>
              <SurfaceCard.Title>Publish to Instagram</SurfaceCard.Title>
            </SurfaceCard.Header>
            <SurfaceCard.Content>
              {kind === "reel" ? <InstagramReelSounds onSelect={setReelSound} /> : null}
              <form key={composerVersion} className="space-y-4" onSubmit={(event) => void submit(event)}>
                <label className="block space-y-1">
                  <span>Caption</span>
                  <textarea className={fieldClass} maxLength={2200} name="text" rows={3} />
                </label>
                <div className="grid gap-3 sm:grid-cols-2">
                  <label className="space-y-1">
                    <span>Post type</span>
                    <select className={fieldClass} name="kind" value={kind} onChange={event => setKind(event.target.value)}>
                      <option value="feed">Feed post</option>
                      <option value="carousel">Carousel</option>
                      <option value="story">Story</option>
                      <option value="reel">Reel</option>
                    </select>
                  </label>
                  <label className="space-y-1">
                    <span>Media format</span>
                    <select className={fieldClass} name="contentType">
                      <option value="image/jpeg">JPEG</option>
                      <option value="image/png">PNG</option>
                      <option value="video/mp4">MP4</option>
                      <option value="video/quicktime">MOV</option>
                    </select>
                  </label>
                </div>
                <label className="block space-y-1">
                  <span>Public HTTPS media URLs, one per line</span>
                  <textarea className={fieldClass} name="media" value={mediaText} onChange={(event) => setMediaText(event.target.value)} required rows={2} />
                </label>
                <InstagramDirectMediaUpload onFiles={(urls) => setMediaText(current =>
                  Array.from(new Set([...splitPublishingUrls(current), ...urls])).join("\n"))} />
                <InstagramMediaUploadLink onFiles={(urls) => setMediaText(current =>
                  Array.from(new Set([...splitPublishingUrls(current), ...urls])).join("\n"))} />
                <InstagramPublishMediaDetails urls={splitPublishingUrls(mediaText)} fieldClass={fieldClass} kind={postKind(kind)} />
                <details>
                  <summary className="cursor-pointer">Instagram post options</summary>
                  <div className="mt-3 space-y-3">
                    <label className="block">Publishing title<input name="title" className={fieldClass} maxLength={2200} /></label>
                    <label className="block">Stored publishing time zone (optional)<input name="timeZone" className={fieldClass}
                      placeholder="America/New_York" maxLength={128} /></label>
                    <label className="block">Publication tags (comma-separated)<input name="publicationTags" className={fieldClass} /></label>
                    <label className="block">Hashtag labels (comma-separated)<input name="publicationHashtags" className={fieldClass} /></label>
                    <label className="block">Mention labels (comma-separated)<input name="publicationMentions" className={fieldClass} /></label>
                    <label className="flex items-center gap-2">
                      <input name="isAiGenerated" type="checkbox" /> Label AI-generated media
                    </label>
                    {kind !== "story" ? (
                      <>
                        <label className="flex items-center gap-2">
                          <input name="disableComments" type="checkbox" /> Request comments off after publishing
                        </label>
                        <label className="block space-y-1">
                          <span>Location (Facebook Page ID)</span>
                          <input className={fieldClass} inputMode="numeric" name="locationId" pattern="[0-9]+" />
                        </label>
                        <label className="block space-y-1">
                          <span>First comment</span>
                          <textarea className={fieldClass} name="firstComment" rows={2} maxLength={2200} />
                        </label>
                        <fieldset className="space-y-2">
                          <legend>Caption poll</legend>
                          <p className="text-sm">Requires Facebook Login. The caption is the question. Add two to four choices up to 25 characters each.</p>
                          {[1, 2, 3, 4].map(number => <label className="block" key={number}>Poll choice {number}
                            <input className={fieldClass} name="captionPollChoice" />
                          </label>)}
                          <label className="flex items-center gap-2">
                            <input name="captionPollExtended" type="checkbox" /> Keep the poll open longer
                          </label>
                        </fieldset>
                        <label className="block space-y-1">
                          <span>Collaborator usernames (up to three)</span>
                          <input className={fieldClass} name="collaborators" maxLength={100} placeholder="@creator1, @creator2" />
                        </label>
                        <label className="flex items-center gap-2">
                          <input name="isPaidPartnership" type="checkbox" /> Label as a paid partnership (Facebook Login)
                        </label>
                        <label className="block space-y-1">
                          <span>Sponsor usernames or professional account IDs (up to two)</span>
                          <input className={fieldClass} name="brandedContentSponsors" maxLength={67} />
                        </label>
                      </>
                    ) : null}
                    {kind !== "feed" ? (
                      <label className="flex items-center gap-2">
                        <input name="muteAudio" type="checkbox" /> Remove audio from video
                      </label>
                    ) : null}
                    {kind === "reel" ? (
                      <>
                        {reelSound && <div className="space-y-2">
                          <p>Reel audio: {reelSound.title || reelSound.audioId} <button type="button" className="underline"
                            onClick={() => setReelSound(undefined)}>Remove</button></p>
                          <label><span>Catalog track volume</span><input className={fieldClass} name="audioVolume"
                            type="number" defaultValue="100" min="0" max="100" required /></label>
                          <label><span>Original video volume</span><input className={fieldClass} name="videoVolume"
                            type="number" defaultValue="100" min="0" max="100" required /></label>
                        </div>}
                        <label className="flex items-center gap-2">
                          <input name="reelsOnly" type="checkbox" /> Show only in the Reels tab
                        </label>
                        <label className="block space-y-1">
                          <span>Reel cover image (public HTTPS JPEG or PNG URL)</span>
                          <input className={fieldClass} name="coverImageUrl" pattern="https://.*" type="url" />
                        </label>
                        <label className="block space-y-1">
                          <span>Cover frame in milliseconds (when no image is provided)</span>
                          <input className={fieldClass} name="coverFrameMilliseconds" type="number" min="0" step="1" />
                        </label>
                        <label className="block space-y-1">
                          <span>Original Reel audio name</span>
                          <input className={fieldClass} name="audioName" />
                        </label>
                        <label className="block space-y-1">
                          <span>Trial Reel</span>
                          <select className={fieldClass} name="trialGraduation">
                            <option value="">Regular Reel</option>
                            <option value="manual">Share with followers manually in Instagram</option>
                            <option value="performance">Share with followers if the trial performs well</option>
                          </select>
                        </label>
                      </>
                    ) : null}
                  </div>
                </details>
                <InstagramPublishingTags carousel={kind === "carousel"} fieldClass={fieldClass} />
                <div className="grid gap-3 sm:grid-cols-2">
                  <label className="space-y-1">
                    <span>When to publish</span>
                    <select className={fieldClass} name="mode" value={mode} onChange={event => setMode(event.target.value)}>
                      <option value="draft">Save draft</option>
                      <option value="now">Publish now</option>
                      <option value="schedule">Schedule</option>
                      <option value="review">Schedule after approval</option>
                      <option value="queue">Use a publishing queue</option>
                    </select>
                  </label>
                  <label className="space-y-1">
                    <span>Scheduled time</span>
                    <input className={fieldClass} type="datetime-local" name="scheduledFor" disabled={mode === "queue"} />
                  </label>
                </div>
                {mode === "queue" && <InstagramPublishingQueuePicker username={status.data?.username} fieldClass={fieldClass} />}
                <ActionButton type="submit" disabled={publish.isPending || validation.isPending}>
                  {publish.isPending ? "Submitting…" : "Submit post"}
                </ActionButton>
                <ActionButton type="submit" value="validate" quiet disabled={publish.isPending || validation.isPending}>
                  {validation.isPending ? "Validating…" : "Validate post"}
                </ActionButton>
                {feedback ? <p role="status">{feedback}</p> : null}
                {validation.isError && <p role="alert">{validation.error.message}</p>}
                {validation.data && <div role="status">
                  <p>{validation.data.valid ? "Instagram found no validation errors." : "Instagram found validation errors."}</p>
                  {validation.data.characters != null && validation.data.characterLimit != null &&
                    <p>Caption length {validation.data.characters} of {validation.data.characterLimit}</p>}
                  {validation.data.issues?.length ? <ul>
                    {validation.data.issues.map((issue, index) => <li key={index}>{issue.severity} {issue.message}</li>)}
                  </ul> : null}
                </div>}
              </form>
              <div className="mt-4"><InstagramPublishingLimits /></div>
              <div className="mt-4"><InstagramPublishingQueueSettings username={status.data?.username} fieldClass={fieldClass} /></div>
              <div className="mt-4"><InstagramHashtagResearch /></div>
              <div className="mt-4"><InstagramPublishedMedia username={status.data?.username} fieldClass={fieldClass} /></div>
              <div className="mt-4"><InstagramCollaborations /></div>
              <div className="mt-4"><InstagramComments /></div>
              <div className="mt-4"><InstagramCommentAutomations fieldClass={fieldClass} posts={posts.data?.items ?? []} /></div>
              <div className="mt-4"><InstagramExternalPosts fieldClass={fieldClass} /></div>
            </SurfaceCard.Content>
          </SurfaceCard>
          <SurfaceCard>
            <SurfaceCard.Header>
              <SurfaceCard.Title>Instagram posts</SurfaceCard.Title>
            </SurfaceCard.Header>
            <SurfaceCard.Content className="space-y-4">
              <form className="flex flex-wrap items-end gap-3" onSubmit={filterPosts}>
                <label>Status<select className={fieldClass} name="status">
                  <option value="">All statuses</option>
                  <option value="0">Draft</option><option value="1">Pending approval</option>
                  <option value="2">Scheduled</option><option value="3">Publishing</option>
                  <option value="4">Published</option><option value="5">Partial</option>
                  <option value="6">Failed</option><option value="7">Cancelled</option>
                </select></label>
                <label>From (UTC)<input className={fieldClass} name="from" type="date" /></label>
                <label>Through (UTC)<input className={fieldClass} name="to" type="date" /></label>
                <label>Scheduled order<select className={fieldClass} name="order">
                  <option value="newest">Latest first</option><option value="oldest">Earliest first</option>
                </select></label>
                <ActionButton type="submit" quiet>Filter posts</ActionButton>
              </form>
              {filterError && <p role="alert">{filterError}</p>}
              {posts.isPending ? <p role="status">Loading posts…</p> : null}
              {posts.isError ? <p role="alert">Posts could not be loaded.</p> : null}
              {posts.data?.items?.length === 0 ? <p>No posts on this page.</p> : null}
              <ul className="space-y-2">
                {posts.data?.items?.map(post => (
                  <li className="rounded-xl border border-white/15 p-3" key={post.id}>
                    <p>{post.text || "Media post"}</p>
                    <p className="text-sm text-foreground/65">{post.status}</p>
                    {post.id && post.status && <InstagramPostActions postId={post.id} status={post.status} fieldClass={fieldClass} />}
                    {post.id && ["draft", "scheduled", "failed", "partial", "cancelled"].includes(post.status ?? "") &&
                      <InstagramPostEditor postId={post.id} caption={post.text ?? ""} fieldClass={fieldClass} />}
                    {post.id && post.status === "pending_approval" && <InstagramPostReview postId={post.id} />}
                    {post.id && ["published", "draft", "scheduled", "failed", "partial", "cancelled"].includes(post.status ?? "") &&
                      <InstagramPostRecycling postId={post.id} fieldClass={fieldClass} />}
                  </li>
                ))}
              </ul>
              <div className="flex flex-wrap gap-2">
                {cursor ? <ActionButton quiet onClick={() => setCursor(undefined)}>First page</ActionButton> : null}
                {nextCursor ? (
                  <ActionButton quiet onClick={() => setCursor(nextCursor)}>Next page</ActionButton>
                ) : null}
              </div>
            </SurfaceCard.Content>
          </SurfaceCard>
        </div>
      ) : <p role="status">Checking your Instagram account…</p>}
    </ProductShell>
  );
}
