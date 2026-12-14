import { useQuery } from "@tanstack/react-query";

import {
  getOwnerAiUsage,
  getOwnerBrowserStatus,
  getOwnerCapabilityAudit,
  getOwnerCustomer360,
  getOwnerInstagramAccounts,
  getOwnerInstagramLiveStatus,
  getOwnerOperations,
  getOwnerOverview,
  getOwnerUsers
} from "./owner";

export const ownerQueryRoot = ["owner"] as const;

export function useOwnerOverview(enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "overview"],
    queryFn: getOwnerOverview,
    enabled,
    staleTime: 30_000
  });
}

export function useOwnerUsers(enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "users"],
    queryFn: () => getOwnerUsers(),
    enabled,
    staleTime: 30_000
  });
}

export function useOwnerInstagramAccounts(enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "instagram", "accounts"],
    queryFn: () => getOwnerInstagramAccounts(),
    enabled,
    staleTime: 30_000
  });
}

export function useOwnerAiUsage(enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "ai-usage"],
    queryFn: () => getOwnerAiUsage(),
    enabled,
    staleTime: 30_000
  });
}

export function useOwnerOperations(enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "operations"],
    queryFn: () => getOwnerOperations(),
    enabled,
    staleTime: 15_000
  });
}

export function useOwnerCapabilityAudit(enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "audit", "capabilities"],
    queryFn: () => getOwnerCapabilityAudit(),
    enabled,
    staleTime: 30_000
  });
}

export function useOwnerCustomer360(tenantId: string | null, customerId: string | null, enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "customer", tenantId, customerId],
    queryFn: () => getOwnerCustomer360(tenantId!, customerId!),
    enabled: enabled && Boolean(tenantId && customerId),
    staleTime: 15_000
  });
}

export function useOwnerInstagramLiveStatus(userId: string | null, enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "instagram", "live", userId],
    queryFn: () => getOwnerInstagramLiveStatus(userId!),
    enabled: enabled && Boolean(userId),
    staleTime: 0
  });
}

export function useOwnerBrowserStatus(userId: string | null, enabled = true) {
  return useQuery({
    queryKey: [...ownerQueryRoot, "browser", userId],
    queryFn: () => getOwnerBrowserStatus(userId!),
    enabled: enabled && Boolean(userId),
    staleTime: 0
  });
}
