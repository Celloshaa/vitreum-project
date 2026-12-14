import { api } from "./client";
import type { components, paths } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramPublishRequest = components["schemas"]["Vitreum.Admin.InstagramPublishRequest"];
export type InstagramPostChanges = components["schemas"]["Vitreum.Social.InstagramPostChanges"];
export type InstagramMediaPreparationRequest = components["schemas"]["Vitreum.Admin.InstagramMediaPreparationRequest"];
export type InstagramReelSound = components["schemas"]["Vitreum.Admin.InstagramReelSound"];
export type InstagramMediaUploadLinkView = components["schemas"]["Vitreum.Admin.InstagramMediaUploadLinkView"];
export type InstagramMediaUploadRequest = components["schemas"]["Vitreum.Admin.InstagramMediaUploadRequest"];
export type InstagramMediaUploadTicket = components["schemas"]["Vitreum.Admin.InstagramMediaUploadTicket"];
export type InstagramMediaUploadResult = components["schemas"]["Vitreum.Admin.InstagramMediaUploadResult"];

export const instagramPublishingKey = ["admin", "instagram", "posts"] as const;

export type InstagramPostFilters = Omit<NonNullable<paths["/api/admin/instagram/posts"]["get"]["parameters"]["query"]>, "cursor" | "size">;

export function listInstagramPosts(cursor?: string, filters: InstagramPostFilters = {}) {
  return requireData(
    api.GET("/api/admin/instagram/posts", { params: { query: { ...filters, ...(cursor ? { cursor } : {}) } } }),
    "The server did not return Instagram posts."
  );
}

export async function readInstagramPostPoll(postId: string) {
  const result = await api.GET("/api/admin/instagram/posts/{postId}/poll", { params: { path: { postId } } });
  if (result.data) return result.data;
  if (result.response.status === 403) throw new Error("Caption polls require Instagram connected through Facebook Login.");
  if (result.response.status === 429) throw new Error("Instagram rate limited this request. Try again later.");
  throw new Error("Instagram did not return this post’s poll.");
}

export function publishInstagramPost(request: InstagramPublishRequest) {
  return requireData(
    api.POST("/api/admin/instagram/posts", { body: request }),
    "The server did not return a publishing receipt."
  );
}

export async function editInstagramPost(postId: string, requestId: string, changes: InstagramPostChanges) {
  const result = await api.PATCH("/api/admin/instagram/posts/{postId}", {
    params: { path: { postId } },
    body: { requestId, changes }
  });
  if (result.data) return result.data;
  if (result.response.status === 409) throw new Error("This post changed or can no longer be edited.");
  if (result.response.status === 400) throw new Error("Check the updated caption, scheduling and publishing labels.");
  throw new Error("Vitreum could not confirm the post edit.");
}

export function validateInstagramPost(post: NonNullable<InstagramPublishRequest["post"]>) {
  return requireData(api.POST("/api/admin/instagram/posts/validations", { body: post }),
    "Instagram could not validate this post.");
}

export function reviewInstagramPost(postId: string, requestId: string, approve: boolean, comment: string) {
  return requireData(api.POST("/api/admin/instagram/posts/{postId}/review", {
    params: { path: { postId } },
    body: { requestId, approve, ...(comment ? { comment } : {}) }
  }), "The Instagram post review could not be confirmed.");
}

export type InstagramPostRecyclingRequest = components["schemas"]["Vitreum.Admin.InstagramPostRecyclingRequest"];

export function changeInstagramPostRecycling(postId: string, request: InstagramPostRecyclingRequest) {
  return requireData(api.POST("/api/admin/instagram/posts/{postId}/recycling", {
    params: { path: { postId } },
    body: request
  }), "The Instagram repost schedule could not be confirmed.");
}

export type InstagramPostAction = NonNullable<components["schemas"]["Vitreum.Admin.InstagramPostActionRequest"]["action"]>;

export function changeInstagramPost(postId: string, action: InstagramPostAction, requestId: string) {
  return requireData(api.POST("/api/admin/instagram/posts/{postId}/actions", {
    params: { path: { postId } },
    body: { action, requestId }
  }), "The Instagram post action could not be confirmed.");
}

export function checkInstagramMedia(url: string) {
  return requireData(api.POST("/api/admin/instagram/posts/media/validate", {
    body: { url }
  }), "The media check could not be completed.");
}

export function startInstagramMediaPreparation(body: InstagramMediaPreparationRequest) {
  return requireData(api.POST("/api/admin/instagram/posts/media/preparations", { body }), "Instagram media preparation could not be started.");
}

export function readInstagramMediaPreparation(jobId: string) {
  return requireData(api.GET("/api/admin/instagram/posts/media/preparations/{jobId}", { params: { path: { jobId } } }),
    "The Instagram media preparation status could not be loaded.");
}

export function createInstagramMediaUpload(request: InstagramMediaUploadRequest) {
  return requireData(api.POST("/api/admin/instagram/posts/media/uploads", {
    body: request
  }), "The media upload could not be started.");
}

export function completeInstagramMediaUpload(uploadId: string, requestId: string) {
  return requireData(api.POST("/api/admin/instagram/posts/media/uploads/complete", {
    body: { requestId, uploadId }
  }), "The media upload could not be completed.");
}

export function createInstagramMediaUploadLink(requestId: string) {
  return requireData(api.POST("/api/admin/instagram/posts/media/upload-links", {
    body: { requestId }
  }), "The temporary media upload page could not be created.");
}

export function getInstagramMediaUploadLink(uploadLinkId: string) {
  return requireData(api.GET("/api/admin/instagram/posts/media/upload-links/{uploadLinkId}", {
    params: { path: { uploadLinkId } }
  }), "The temporary media upload page could not be refreshed.");
}

export function readDailyInstagramUsage(date: string) {
  return requireData(
    api.GET("/api/admin/instagram/posts/daily-usage", { params: { query: date ? { date } : {} } }),
    "The server did not return daily Instagram usage."
  );
}

export function readInstagramPublishingQuota() {
  return requireData(
    api.GET("/api/admin/instagram/posts/publishing-quota"),
    "The server did not return the Instagram publishing quota."
  );
}

export async function researchInstagramHashtag(hashtag: string, limit: number) {
  const result = await api.GET("/api/admin/instagram/posts/hashtag-research", { params: { query: { hashtag, limit } } });
  if (result.data) return result.data;
  if (result.response.status === 403) throw new Error("Hashtag research requires an eligible Instagram account connected through Facebook Login.");
  if (result.response.status === 429) throw new Error("The account’s hashtag search limit has been reached.");
  throw new Error("Instagram hashtag research is unavailable.");
}

export async function listInstagramReelSounds(kind: 0 | 1, search: string) {
  const result = await api.GET("/api/admin/instagram/posts/sounds", {
    params: { query: { kind, ...(search ? { search } : {}) } }
  });
  if (result.data) return result.data;
  throw reelSoundError(result.response.status);
}

export async function getInstagramReelSound(audioId: string) {
  const result = await api.GET("/api/admin/instagram/posts/sounds/{audioId}", { params: { path: { audioId } } });
  if (result.data) return result.data;
  throw reelSoundError(result.response.status);
}

function reelSoundError(status: number) {
  if (status === 403) return new Error("Reel sounds require an eligible Instagram account connected through Facebook Login.");
  if (status === 404) return new Error("This sound is no longer available for the connected account.");
  if (status === 429) return new Error("The audio catalog is rate limited. Try again later.");
  return new Error("The Instagram audio catalog is unavailable.");
}
