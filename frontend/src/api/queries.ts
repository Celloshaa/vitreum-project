import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import {
  disconnectVitreumBrowser,
  getVitreumBrowserStatus,
  setVitreumBrowserVisibility,
  startVitreumBrowser,
  stopVitreumBrowser
} from "./vitreumBrowser";
import {
  completeInstagramConnect,
  disconnectInstagram,
  getInstagramStatus,
  prepareInstagramConnect
} from "./instagram";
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

export function useVitreumBrowserStatus(enabled = true) {
  return useQuery({
    queryKey: vitreumBrowserStatusQueryKey,
    queryFn: getVitreumBrowserStatus,
    enabled,
    staleTime: 0
  });
}

export function useStartVitreumBrowser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: startVitreumBrowser,
    onSuccess: (status) => {
      queryClient.setQueryData(vitreumBrowserStatusQueryKey, status);
    }
  });
}

export function useStopVitreumBrowser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: stopVitreumBrowser,
    onSuccess: (status) => {
      queryClient.setQueryData(vitreumBrowserStatusQueryKey, status);
    },
    onSettled: async () => {
      await queryClient.invalidateQueries({ queryKey: vitreumBrowserStatusQueryKey });
    }
  });
}

export function useDisconnectVitreumBrowser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: disconnectVitreumBrowser,
    onSuccess: (status) => {
      queryClient.setQueryData(vitreumBrowserStatusQueryKey, status);
    },
    onSettled: async () => {
      await queryClient.invalidateQueries({ queryKey: vitreumBrowserStatusQueryKey });
    }
  });
}

export function useSetVitreumBrowserVisibility() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: setVitreumBrowserVisibility,
    onSuccess: (status) => {
      queryClient.setQueryData(vitreumBrowserStatusQueryKey, status);
    }
  });
}
