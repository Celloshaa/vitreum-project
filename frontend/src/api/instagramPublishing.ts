import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramPublishRequest = components["schemas"]["Vitreum.Admin.InstagramPublishRequest"];

export const instagramPublishingKey = ["admin", "instagram", "posts"] as const;

export function listInstagramPosts(cursor?: string) {
  return requireData(
    api.GET("/api/admin/instagram/posts", { params: { query: cursor === undefined ? {} : { cursor } } }),
    "The server did not return Instagram posts."
  );
}

export function publishInstagramPost(request: InstagramPublishRequest) {
  return requireData(
    api.POST("/api/admin/instagram/posts", { body: request }),
    "The server did not return a publishing receipt."
  );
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
