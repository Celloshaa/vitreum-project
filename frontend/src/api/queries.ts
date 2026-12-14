import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import {
  getAdvancedViewerStatus,
  startAdvancedViewer,
  stopAdvancedViewer
} from "./advanced";
import { getCurrentUser } from "./currentUser";
import { getCustomerDashboard } from "./dashboard";
import {
  completeInstagramConnect,
  disconnectInstagram,
  getInstagramStatus,
  prepareInstagramConnect
} from "./instagram";
import { instagramPublishingKey } from "./instagramPublishing";
import { ownerQueryRoot } from "./ownerQueries";
import { getSession, logout, startSession } from "./session";

export const sessionQueryKey = ["identity", "session"] as const;
export const currentUserQueryKey = ["identity", "current-user"] as const;
export const customerDashboardQueryKey = ["dashboard", "customer"] as const;
export const instagramStatusQueryKey = ["social", "instagram", "status"] as const;
export const advancedViewerStatusQueryKey = ["social", "advanced", "viewer", "status"] as const;

export function useSession() {
  return useQuery({
    queryKey: sessionQueryKey,
    queryFn: getSession,
    staleTime: 0
  });
}

export function useCurrentUser(enabled = true) {
  return useQuery({
    queryKey: currentUserQueryKey,
    queryFn: getCurrentUser,
    enabled,
    staleTime: 30_000
  });
}

export function useCustomerDashboard(enabled = true) {
  return useQuery({
    queryKey: customerDashboardQueryKey,
    queryFn: getCustomerDashboard,
    enabled,
    staleTime: 30_000
  });
}

export function useStartSession() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: startSession,
    onSuccess: async (session) => {
      queryClient.setQueryData(sessionQueryKey, session);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: currentUserQueryKey }),
        queryClient.invalidateQueries({ queryKey: customerDashboardQueryKey }),
        queryClient.invalidateQueries({ queryKey: instagramStatusQueryKey })
      ]);
    }
  });
}

export function useLogout() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: logout,
    onSuccess: () => {
      queryClient.setQueryData(sessionQueryKey, { authenticated: false });
      queryClient.removeQueries({ queryKey: currentUserQueryKey });
      queryClient.removeQueries({ queryKey: customerDashboardQueryKey });
      queryClient.removeQueries({ queryKey: instagramStatusQueryKey });
      queryClient.removeQueries({ queryKey: advancedViewerStatusQueryKey });
      queryClient.removeQueries({ queryKey: instagramPublishingKey });
      queryClient.removeQueries({ queryKey: ownerQueryRoot });
    }
  });
}

export function useInstagramStatus(enabled = true) {
  return useQuery({
    queryKey: instagramStatusQueryKey,
    queryFn: getInstagramStatus,
    enabled,
    staleTime: 0
  });
}

export function usePrepareInstagramConnect() {
  return useMutation({ mutationFn: prepareInstagramConnect });
}

export function useCompleteInstagramConnect() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ providerProfileId, providerAccountId }: {
      providerProfileId: string;
      providerAccountId: string;
    }) => completeInstagramConnect(providerProfileId, providerAccountId),
    onSuccess: async (status) => {
      queryClient.setQueryData(instagramStatusQueryKey, status);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: customerDashboardQueryKey }),
        queryClient.invalidateQueries({ queryKey: instagramStatusQueryKey }),
        queryClient.invalidateQueries({ queryKey: ownerQueryRoot })
      ]);
    }
  });
}

export function useDisconnectInstagram() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: disconnectInstagram,
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: customerDashboardQueryKey }),
        queryClient.invalidateQueries({ queryKey: instagramStatusQueryKey }),
        queryClient.invalidateQueries({ queryKey: ownerQueryRoot })
      ]);
    }
  });
}

export function useAdvancedViewerStatus(enabled = true) {
  return useQuery({
    queryKey: advancedViewerStatusQueryKey,
    queryFn: getAdvancedViewerStatus,
    enabled,
    staleTime: 0,
    refetchInterval: (query) => query.state.data?.viewerActive ? 400 : false
  });
}

export function useStartAdvancedViewer() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: startAdvancedViewer,
    onSuccess: (status) => {
      queryClient.setQueryData(advancedViewerStatusQueryKey, status);
    }
  });
}

export function useStopAdvancedViewer() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: stopAdvancedViewer,
    onSuccess: (status) => {
      queryClient.setQueryData(advancedViewerStatusQueryKey, status);
    },
    onSettled: async () => {
      await queryClient.invalidateQueries({ queryKey: advancedViewerStatusQueryKey });
    }
  });
}
