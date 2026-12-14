import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramExternalPostsSyncRequest = components["schemas"]["Vitreum.Admin.InstagramExternalPostsSyncRequest"];
export type InstagramExternalPostRow = components["schemas"]["Vitreum.Admin.InstagramExternalPostRow"];

export function listInstagramExternalPosts(cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/external-posts", {
    params: { query: { includeTotal: true, ...(cursor ? { cursor } : {}) } }
  }), "Posts published outside Vitreum could not be loaded.");
}

export function syncInstagramExternalPosts(body: InstagramExternalPostsSyncRequest) {
  return requireData(api.POST("/api/admin/instagram/external-posts/syncs", { body }), "The Instagram post sync could not be started.");
}

export function getInstagramExternalSync(jobId: string) {
  return requireData(api.GET("/api/admin/instagram/external-posts/syncs/{jobId}", {
    params: { path: { jobId } }
  }), "The Instagram post sync status could not be loaded.");
}
