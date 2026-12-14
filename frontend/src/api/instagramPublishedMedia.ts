import { api } from "./client";
import { requireData } from "./requireData";

export function listInstagramPublishedMedia(type: "posts" | "photo-tags", limit: number, cursor?: string) {
  const params = { query: { limit, ...(cursor ? { cursor } : {}) } };
  return type === "photo-tags"
    ? requireData(api.GET("/api/admin/instagram/published-media/photo-tags", { params }), "Instagram photo tags could not be loaded.")
    : requireData(api.GET("/api/admin/instagram/published-media/posts", { params }), "Live Instagram posts could not be loaded.");
}
