import { api } from "./client";
import { requireData } from "./requireData";

export function listCollaborationInvites(cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/collaborations/invites", {
    params: { query: cursor ? { cursor } : {} }
  }), "Collaboration invites could not be loaded.");
}

export function respondToCollaborationInvite(mediaId: string, requestId: string, accept: boolean) {
  return requireData(api.POST("/api/admin/instagram/collaborations/invites/{mediaId}/response", {
    params: { path: { mediaId } }, body: { requestId, accept }
  }), "The collaboration response could not be confirmed.");
}

export function listCollaborationPosts(cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/collaborations/posts", {
    params: { query: cursor ? { cursor } : {} }
  }), "Instagram posts could not be loaded.");
}

export function listPostCollaborators(mediaId: string) {
  return requireData(api.GET("/api/admin/instagram/collaborations/posts/{mediaId}/collaborators", {
    params: { path: { mediaId } }
  }), "The collaborators could not be loaded.");
}
