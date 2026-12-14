import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramInboxSend = components["schemas"]["Vitreum.Admin.InstagramInboxSend"];
export type InstagramInboxConversationAction = components["schemas"]["Vitreum.Admin.InstagramInboxConversationAction"];
export type InstagramInboxThreadControlRequest = components["schemas"]["Vitreum.Admin.InstagramInboxThreadControlRequest"];
export type InstagramInboxReactionChange = components["schemas"]["Vitreum.Admin.InstagramInboxReactionChange"];
export type InstagramInboxSearch = components["schemas"]["Vitreum.Admin.InstagramInboxSearch"];

export function listInstagramInbox(
  cursor: string | undefined, unread: boolean, archived: boolean, tags: string, oldestFirst: boolean
) {
  return requireData(api.GET("/api/admin/instagram/inbox/conversations", {
    params: { query: { ...(cursor ? { cursor } : {}), unread, archived, ...(tags ? { tags } : {}), oldestFirst, includeTotal: true } }
  }), "The Instagram inbox could not be loaded.");
}

export function listInstagramMessages(conversationId: string, cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/inbox/conversations/{conversationId}/messages", {
    params: { path: { conversationId }, query: cursor ? { cursor } : {} }
  }), "Messages in this conversation could not be loaded.");
}

export function readInstagramInboxContact(conversationId: string, refresh = false) {
  return requireData(api.GET("/api/admin/instagram/inbox/conversations/{conversationId}/contact", {
    params: { path: { conversationId }, query: { refresh } }
  }), "The Instagram contact relationship could not be checked.");
}

export function readInstagramConversationDetails(conversationId: string) {
  return requireData(api.GET("/api/admin/instagram/inbox/conversations/{conversationId}", {
    params: { path: { conversationId } }
  }), "The Instagram conversation details could not be loaded.");
}

export function showInstagramTyping(conversationId: string, requestId: string) {
  return requireData(api.POST("/api/admin/instagram/inbox/conversations/{conversationId}/typing-indicators", {
    params: { path: { conversationId } }, body: { requestId }
  }), "The Instagram typing indicator could not be confirmed.");
}

export async function changeInstagramThreadControl(conversationId: string, body: InstagramInboxThreadControlRequest) {
  const result = await api.POST("/api/admin/instagram/inbox/conversations/{conversationId}/thread-control", {
    params: { path: { conversationId } }, body
  });
  if (result.data) return result.data;
  if (result.response.status === 422) throw new Error("This action requires an Instagram account connected through Facebook Login.");
  throw new Error("The Instagram conversation routing change could not be confirmed.");
}

export function searchInstagramInbox(body: InstagramInboxSearch) {
  return requireData(api.POST("/api/admin/instagram/inbox/search", { body }), "The Instagram inbox search could not be completed.");
}

export function sendInstagramMessage(conversationId: string, body: InstagramInboxSend) {
  return requireData(api.POST("/api/admin/instagram/inbox/conversations/{conversationId}/messages", {
    params: { path: { conversationId } }, body
  }), "Instagram has yet to confirm whether the message was sent.");
}

export function changeInstagramConversation(conversationId: string, action: InstagramInboxConversationAction, requestId: string) {
  return requireData(api.POST("/api/admin/instagram/inbox/conversations/{conversationId}/actions", {
    params: { path: { conversationId } }, body: { requestId, action }
  }), "The provider has yet to confirm the conversation change.");
}

export function reactToInstagramMessage(conversationId: string, body: InstagramInboxReactionChange) {
  return requireData(api.POST("/api/admin/instagram/inbox/conversations/{conversationId}/reactions", {
    params: { path: { conversationId } }, body
  }), "Instagram has yet to confirm the reaction.");
}

export function refreshInstagramAttachment(conversationId: string, messageId: string, index: number) {
  return requireData(api.GET("/api/admin/instagram/inbox/conversations/{conversationId}/attachment", {
    params: { path: { conversationId }, query: { messageId, index } }
  }), "This Instagram attachment could not be opened.");
}

export function removeInstagramInboxCopy(conversationId: string, requestId: string) {
  return requireData(api.POST("/api/admin/instagram/inbox/conversations/{conversationId}/remove-provider-copy", {
    params: { path: { conversationId } }, body: { requestId, confirmed: true }
  }), "The provider has yet to confirm whether the stored copy was removed.");
}
