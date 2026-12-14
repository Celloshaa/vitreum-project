import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramTrackingRequest = components["schemas"]["Vitreum.Admin.InstagramTrackingRequest"];
export type InstagramTrackingWindow = components["schemas"]["Vitreum.Admin.InstagramTrackingWindow"];
export type InstagramTrackingStatus = components["schemas"]["Vitreum.Social.InstagramPostWindowStatus"];

export function listInstagramTracking(status?: InstagramTrackingStatus, cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/tracking", {
    params: { query: { ...(status == null ? {} : { status }), ...(cursor ? { cursor } : {}) } }
  }), "Instagram tracking windows could not be loaded.");
}

export function getInstagramTracking(windowId: string) {
  return requireData(api.GET("/api/admin/instagram/tracking/{windowId}", { params: { path: { windowId } } }),
    "This Instagram tracking window could not be loaded.");
}

export function openInstagramTracking(body: InstagramTrackingRequest) {
  return requireData(api.POST("/api/admin/instagram/tracking", { body }), "Instagram could not track this post.");
}

export function cancelInstagramTracking(windowId: string, requestId: string) {
  return requireData(api.POST("/api/admin/instagram/tracking/{windowId}/cancellation", {
    params: { path: { windowId } }, body: { requestId }
  }), "Instagram could not confirm the tracking cancellation.");
}
