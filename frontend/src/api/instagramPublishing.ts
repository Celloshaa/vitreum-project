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
