import { api } from "./client";
import type { components, paths } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramCommentChange = components["schemas"]["Vitreum.Admin.InstagramCommentChange"];
export type InstagramCommentFilters = NonNullable<paths["/api/admin/instagram/comments/posts"]["get"]["parameters"]["query"]>;

export function listInstagramCommentedMedia(query: InstagramCommentFilters) {
  return requireData(api.GET("/api/admin/instagram/comments/posts", { params: { query } }),
    "Posts with Instagram comments could not be loaded.");
}

export function listInstagramComments(query: { postId: string; parentCommentId?: string; cursor?: string }) {
  return requireData(api.GET("/api/admin/instagram/comments/thread", { params: { query } }),
    "The Instagram comments could not be loaded.");
}

export function changeInstagramComment(body: InstagramCommentChange) {
  return requireData(api.POST("/api/admin/instagram/comments/actions", { body }),
    "Instagram has yet to confirm the comment action.");
}
