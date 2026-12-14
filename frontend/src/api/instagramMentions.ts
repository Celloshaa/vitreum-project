import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramMentionReplyRequest = components["schemas"]["Vitreum.Admin.InstagramMentionReplyRequest"];

export function listInstagramMentions(cursor: string | undefined, oldestFirst: boolean, limit: number) {
  return requireData(api.GET("/api/admin/instagram/mentions", { params: { query: { oldestFirst, limit, ...(cursor ? { cursor } : {}) } } }),
    "Instagram mentions could not be loaded.");
}

export function replyToInstagramMention(mentionId: string, body: InstagramMentionReplyRequest) {
  return requireData(api.POST("/api/admin/instagram/mentions/{mentionId}/replies", { params: { path: { mentionId } }, body }),
    "The Instagram mention reply could not be sent.");
}

export function syncInstagramMentions(requestId: string) {
  return requireData(api.POST("/api/admin/instagram/mentions/syncs", { body: { requestId } }),
    "The Instagram mention sync could not be started.");
}

export function readInstagramMentionSync(jobId: string) {
  return requireData(api.GET("/api/admin/instagram/mentions/syncs/{jobId}", { params: { path: { jobId } } }),
    "The Instagram mention sync status could not be loaded.");
}
