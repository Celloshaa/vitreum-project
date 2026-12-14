import type { components } from "./generated/schema";

import { api } from "./client";
import { requireData } from "./requireData";

export type OwnerOverview = components["schemas"]["Vitreum.Host.PlatformOwnerOverviewResponse"];
export type OwnerOperations = components["schemas"]["Vitreum.Host.PlatformOwnerOperationsResponse"];
export type OwnerAttentionItem = components["schemas"]["Vitreum.Host.PlatformOwnerAttentionItem"];
export type OwnerUser = components["schemas"]["Vitreum.Identity.PlatformOwnerUserSummary"];
export type OwnerCapabilityAuditRow = components["schemas"]["Vitreum.Identity.PlatformOwnerCapabilityAuditRow"];
export type OwnerCustomer360 = components["schemas"]["Vitreum.Admin.PlatformOwnerCustomer360"];
export type OwnerInstagramOverview = components["schemas"]["Vitreum.Social.PlatformOwnerInstagramOverview"];
export type OwnerInstagramLiveStatus = components["schemas"]["Vitreum.Social.PlatformOwnerInstagramLiveStatus"];
export type OwnerBrowserStatus = components["schemas"]["Vitreum.Social.PlatformOwnerBrowserStatus"];
export type OwnerAiUsageSnapshot = components["schemas"]["Vitreum.AI.PlatformOwnerAiUsageSnapshot"];
export type AiUsageTotals = components["schemas"]["Vitreum.AI.AiUsageTotals"];
export type AiUsageDimension = components["schemas"]["Vitreum.AI.AiUsageDimension"];
export type AiUsageAttentionRow = components["schemas"]["Vitreum.AI.AiUsageAttentionRow"];

export function getOwnerOverview() {
  return requireData(api.GET("/api/owner/dashboard/overview"), "The server returned an empty owner overview.");
}

export function getOwnerUsers(limit = 100) {
  return requireData(
    api.GET("/api/owner/dashboard/users", { params: { query: { limit } } }),
    "The server returned an empty owner user list."
  );
}

export function getOwnerCustomer360(tenantId: string, customerId: string) {
  return requireData(
    api.GET("/api/owner/dashboard/customers/{tenantId}/{customerId}", {
      params: { path: { tenantId, customerId } }
    }),
    "The server returned an empty customer 360 response."
  );
}

export function getOwnerInstagramAccounts(limit = 100) {
  return requireData(
    api.GET("/api/owner/dashboard/instagram/accounts", { params: { query: { limit } } }),
    "The server returned an empty Instagram account overview."
  );
}

export function getOwnerInstagramLiveStatus(userId: string) {
  return requireData(
    api.GET("/api/owner/dashboard/users/{userId}/instagram", { params: { path: { userId } } }),
    "The server returned an empty Instagram live status."
  );
}

export function getOwnerBrowserStatus(userId: string) {
  return requireData(
    api.GET("/api/owner/dashboard/users/{userId}/browser", { params: { path: { userId } } }),
    "The server returned an empty Browser status."
  );
}

export function getOwnerAiUsage(limit = 100) {
  return requireData(
    api.GET("/api/owner/dashboard/ai-usage", { params: { query: { limit } } }),
    "The server returned an empty AI usage response."
  );
}

export function getOwnerOperations(limit = 100) {
  return requireData(
    api.GET("/api/owner/dashboard/operations", { params: { query: { limit } } }),
    "The server returned an empty operations response."
  );
}

export function getOwnerCapabilityAudit(limit = 100) {
  return requireData(
    api.GET("/api/owner/dashboard/audit/capabilities", { params: { query: { limit } } }),
    "The server returned an empty capability audit response."
  );
}
