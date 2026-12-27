import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";

import {
  completeInstagramConnect,
  disconnectInstagram,
  getInstagramStatus,
  prepareInstagramConnect
} from "./instagram";
import { businessMemoryQueryKey } from "./businessMemory";
import { calendarQueryKey, getCalendarStatus, listCalendarEvents } from "./calendar";
import { handoffsQueryKey, listHandoffs } from "./handoffs";
import { instagramPublishingKey } from "./instagramPublishing";
import { getSession, logout, startSession } from "./session";
import { getVitreumBrowserStatus } from "./vitreumBrowser";

export const sessionQueryKey = ["identity", "session"] as const;
export const instagramStatusQueryKey = ["social", "instagram", "status"] as const;
export const vitreumBrowserStatusQueryKey = ["social", "vitreum-browser", "viewer", "status"] as const;
export const calendarEventsQueryKey = [...calendarQueryKey, "events"] as const;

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
      queryClient.removeQueries({ queryKey: calendarQueryKey });
      queryClient.removeQueries({ queryKey: handoffsQueryKey });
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
      queryClient.removeQueries({ queryKey: calendarQueryKey });
      queryClient.removeQueries({ queryKey: handoffsQueryKey });
    }
  });
}

export function useCalendarStatus(enabled = true) {
  return useQuery({
    queryKey: calendarQueryKey,
    queryFn: ({ signal }) => getCalendarStatus(signal),
    enabled,
    staleTime: 0
  });
}

export function useCalendarEvents(enabled = true) {
  return useQuery({
    queryKey: calendarEventsQueryKey,
    queryFn: ({ signal }) => listCalendarEvents({}, signal),
    enabled,
    staleTime: 0
  });
}

export function useHandoffs(enabled = true) {
  return useQuery({
    queryKey: handoffsQueryKey,
    queryFn: ({ signal }) => listHandoffs(signal),
    enabled,
    staleTime: 0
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

export function useVitreumBrowserStatus(enabled = true) {
  return useQuery({
    queryKey: vitreumBrowserStatusQueryKey,
    queryFn: getVitreumBrowserStatus,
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
      await queryClient.invalidateQueries({ queryKey: vitreumBrowserStatusQueryKey });
    }
  });
}

export function useDisconnectInstagram() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: disconnectInstagram,
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: instagramStatusQueryKey });
      await queryClient.invalidateQueries({ queryKey: vitreumBrowserStatusQueryKey });
    }
  });
}

