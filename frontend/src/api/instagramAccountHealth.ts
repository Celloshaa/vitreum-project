import { api } from "./client";
import { requireData } from "./requireData";

export function getInstagramAccountHealth() {
  return requireData(api.GET("/api/admin/instagram/account-health"), "Instagram account health could not be loaded.");
}

export function checkInstagramAccountHealth() {
  return requireData(api.POST("/api/admin/instagram/account-health/checks"), "The live Instagram account check could not be completed.");
}

export function getInstagramAccountCapabilities() {
  return requireData(api.GET("/api/admin/instagram/account-health/capabilities"), "Instagram account capabilities could not be loaded.");
}

export async function getInstagramEventDelivery() {
  const result = await api.GET("/api/admin/instagram/account-health/event-delivery");
  if (result.data) return result.data;
  if (result.response.status === 422) throw new Error("This subscription is unavailable for this account. Facebook Login uses the linked Facebook Page subscription.");
  throw new Error("Instagram event delivery status could not be loaded.");
}

export function repairInstagramEventDelivery(requestId: string) {
  return requireData(api.POST("/api/admin/instagram/account-health/event-delivery/repairs", { body: { requestId } }),
    "Instagram event delivery repair could not be confirmed.");
}

export function updateInstagramAccountSettings(requestId: string, displayName?: string, username?: string) {
  return requireData(api.PATCH("/api/admin/instagram/account-health/settings", {
    body: { requestId, displayName: displayName ?? null, username: username ?? null }
  }), "Instagram connection labels could not be updated.");
}

export function getInstagramAccountContact(userId: string, refresh = false) {
  return requireData(api.GET("/api/admin/instagram/account-health/contacts/{userId}", {
    params: { path: { userId }, query: { refresh } }
  }), "Instagram contact relationship could not be loaded.");
}

export function getInstagramConnection() {
  return requireData(api.GET("/api/admin/instagram/connections/current"), "Instagram connection details could not be loaded.");
}
export function listInstagramConnections(status: string, search: string, excludeHidden: boolean, includeOverLimit: boolean, cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/connections", { params: { query: {
    ...(status ? { status } : {}), ...(search ? { search } : {}), excludeHidden, includeOverLimit, ...(cursor ? { cursor } : {}), limit: 50
  } } }), "Instagram connections could not be loaded.");
}
export function listInstagramConnectionHealth(status: string, cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/connections/health", { params: { query: {
    ...(status ? { status } : {}), includeSummary: true, ...(cursor ? { cursor } : {}), limit: 50
  } } }), "Instagram connection health could not be loaded.");
}

export function listInstagramInvitations(cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/connections/invitations", { params: { query: { ...(cursor ? { cursor } : {}), limit: 50 } } }), "Connection invitations could not be loaded.");
}
export function getInstagramInvitation(invitationId: string) {
  return requireData(api.GET("/api/admin/instagram/connections/invitations/{invitationId}", { params: { path: { invitationId } } }), "Connection invitation could not be loaded.");
}
export function createInstagramInvitation(requestId: string, login: 0 | 1, expiresInDays: number, reconnect: boolean) {
  return requireData(api.POST("/api/admin/instagram/connections/invitations", { body: { requestId, login, expiresInDays, reconnect } }), "Connection invitation could not be created.");
}
export function revokeInstagramInvitation(invitationId: string, requestId: string) {
  return requireData(api.POST("/api/admin/instagram/connections/invitations/{invitationId}/revoke", { params: { path: { invitationId } }, body: { requestId } }), "Connection invitation could not be revoked.");
}
