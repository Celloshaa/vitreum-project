import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import {
  completeInstagramConnect,
  disconnectInstagram,
  getInstagramStatus,
  prepareInstagramConnect
} from "./instagram";
import { businessMemoryQueryKey } from "./businessMemory";
import { instagramPublishingKey } from "./instagramPublishing";
import { getSession, logout, startSession } from "./session";

export const sessionQueryKey = ["identity", "session"] as const;
export const instagramStatusQueryKey = ["social", "instagram", "status"] as const;
export const vitreumBrowserStatusQueryKey = ["social", "vitreum-browser", "viewer", "status"] as const;

export function useSession() {
  return useQuery({
    queryKey: sessionQueryKey,
    queryFn: getSession,
    staleTime: 0
  });
}

export function useStartSession() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: startSession,
    onSuccess: async (session) => {
      queryClient.removeQueries({ queryKey: businessMemoryQueryKey });
      queryClient.setQueryData(sessionQueryKey, session);
      await queryClient.invalidateQueries({ queryKey: instagramStatusQueryKey });
    }
  });
}

export function useLogout() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: logout,
    onSuccess: () => {
      queryClient.setQueryData(sessionQueryKey, { authenticated: false });
      queryClient.removeQueries({ queryKey: instagramStatusQueryKey });
      queryClient.removeQueries({ queryKey: vitreumBrowserStatusQueryKey });
      queryClient.removeQueries({ queryKey: instagramPublishingKey });
      queryClient.removeQueries({ queryKey: businessMemoryQueryKey });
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
      await queryClient.invalidateQueries({ queryKey: instagramStatusQueryKey });
    }
  });
}

export function useDisconnectInstagram() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: disconnectInstagram,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: instagramStatusQueryKey });
    }
  });
}

