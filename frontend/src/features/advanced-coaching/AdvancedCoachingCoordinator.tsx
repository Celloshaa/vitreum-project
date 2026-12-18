import { useQueryClient } from "@tanstack/react-query";
import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode
} from "react";

import {
  useInstagramStatus,
  useSession,
  vitreumBrowserStatusQueryKey
} from "@/api/queries";
import {
  disconnectVitreumBrowser,
  getVitreumBrowserStatus,
  startVitreumBrowser,
  stopVitreumBrowser
} from "@/api/vitreumBrowser";
import {
  readInstagramStatusState,
  readSessionState,
  type InstagramStatusState,
  type SessionState
} from "@/features/session/sessionState";

export type VitreumBrowserStatus = Awaited<ReturnType<typeof getVitreumBrowserStatus>>;

export type AdvancedCoachingFailure = {
  kind: "status" | "start" | "stop";
  error: unknown;
};

type DisconnectPhase =
  | { status: "idle" }
  | { status: "pending" }
  | { status: "success" }
  | { status: "error"; error: unknown };

export type AdvancedCoachingDisconnect = {
  isPending: boolean;
  isSuccess: boolean;
  isError: boolean;
  error: unknown;
  mutate: () => void;
  reset: () => void;
};

type AdvancedCoachingContextValue = {
  sessionState: SessionState;
  connectionState: InstagramStatusState;
  username: string | null;
  viewerStatus: VitreumBrowserStatus | null;
  activationIntent: boolean;
  starting: boolean;
  stopping: boolean;
  failure: AdvancedCoachingFailure | null;
  disconnect: AdvancedCoachingDisconnect;
  beginActivation: () => void;
  cancelActivation: () => void;
  retry: () => void;
  refreshAuthority: () => void;
  reportProjectionFailure: () => void;
};

const AdvancedCoachingContext = createContext<AdvancedCoachingContextValue | null>(null);
const projectionMessageSource = "vitreum-projection";

export function useAdvancedCoaching() {
  const value = useContext(AdvancedCoachingContext);
  if (!value) {
    throw new Error("AdvancedCoachingProvider is required");
  }
  return value;
}

export function isProjectionMessage(data: unknown): data is { type: string } {
  if (!data || typeof data !== "object") return false;
  const value = data as { source?: unknown; type?: unknown };
  return value.source === projectionMessageSource && typeof value.type === "string";
}

export function AdvancedCoachingProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const session = useSession();
  const instagram = useInstagramStatus(Boolean(session.data?.authenticated));
  const sessionState = readSessionState(session);
  const connectionState = readInstagramStatusState(instagram);
  const username = instagram.data?.username ?? null;

  const gatesRef = useRef({ sessionState, connectionState, username });

  const providerAliveRef = useRef(true);
  const intentRef = useRef(false);
  const intentSnapshotRef = useRef("");
  const statusRef = useRef<VitreumBrowserStatus | null>(null);
  const failureRef = useRef<AdvancedCoachingFailure | null>(null);
  const startingRef = useRef(false);
  const mayBeActiveRef = useRef(false);
  const stopRequestedRef = useRef(false);
  const statusRefreshRequestedRef = useRef(false);
  const statusRefreshLatchRef = useRef(false);
  const disconnectRequestedRef = useRef(false);
  const disconnectStateRef = useRef<DisconnectPhase>({ status: "idle" });
  const reconcilingRef = useRef(false);
  const reconcileAgainRef = useRef(false);

  const [intent, setIntentState] = useState(false);
  const [status, setStatusState] = useState<VitreumBrowserStatus | null>(null);
  const [failure, setFailureState] = useState<AdvancedCoachingFailure | null>(null);
  const [starting, setStartingState] = useState(false);
  const [stopping, setStoppingState] = useState(false);
  const [disconnectState, setDisconnectState] = useState<DisconnectPhase>({ status: "idle" });

  useEffect(() => {
    gatesRef.current = { sessionState, connectionState, username };
  }, [sessionState, connectionState, username]);

  useEffect(() => {
    disconnectStateRef.current = disconnectState;
  }, [disconnectState]);

  const setIntent = useCallback((next: boolean) => {
    intentRef.current = next;
    if (providerAliveRef.current) setIntentState(next);
  }, []);

  const setFailure = useCallback((next: AdvancedCoachingFailure | null) => {
    failureRef.current = next;
    if (providerAliveRef.current) setFailureState(next);
  }, []);

  const applyStatus = useCallback(
    (next: VitreumBrowserStatus | null) => {
      statusRef.current = next;
      mayBeActiveRef.current = Boolean(next?.viewerActive);
      if (!providerAliveRef.current) return;
      setStatusState(next);
      if (next) {
        queryClient.setQueryData(vitreumBrowserStatusQueryKey, next);
      } else {
        queryClient.removeQueries({ queryKey: vitreumBrowserStatusQueryKey, exact: true });
      }
    },
    [queryClient]
  );

  const fetchStatus = useCallback(
    async (latchOnError: boolean) => {
      try {
        const next = await getVitreumBrowserStatus();
        if (!providerAliveRef.current) return { ok: false as const };
        applyStatus(next);
        return { ok: true as const, status: next };
      } catch (error) {
        if (!providerAliveRef.current) return { ok: false as const };
        if (latchOnError || !statusRef.current) {
          setFailure({ kind: "status", error });
        }
        return { ok: false as const };
      }
    },
    [applyStatus, setFailure]
  );

  const startCommand = useCallback(async () => {
    if (!providerAliveRef.current || startingRef.current) return;
    startingRef.current = true;
    setStartingState(true);
    mayBeActiveRef.current = true;
    try {
      const next = await startVitreumBrowser();
      if (!providerAliveRef.current) return;
      applyStatus(next);
      if (next.state === "authenticated" || next.state === "wrong_account") {
        reconcileAgainRef.current = true;
      } else if (!next.viewerActive && !stopRequestedRef.current) {
        setFailure({ kind: "start", error: undefined });
      }
      if (stopRequestedRef.current) reconcileAgainRef.current = true;
    } catch (error) {
      if (providerAliveRef.current) {
        if (stopRequestedRef.current) {
          reconcileAgainRef.current = true;
        } else {
          setFailure({ kind: "start", error });
        }
      }
    } finally {
      startingRef.current = false;
      if (providerAliveRef.current) {
        setStartingState(false);
        if (stopRequestedRef.current) reconcileAgainRef.current = true;
      }
    }
  }, [applyStatus, setFailure]);

  const stopCommand = useCallback(
    async (latchAllowed: boolean) => {
      if (!providerAliveRef.current) return;
      setStoppingState(true);
      try {
        const next = await stopVitreumBrowser();
        if (!providerAliveRef.current) return;
        stopRequestedRef.current = false;
        applyStatus(next);
      } catch (error) {
        if (providerAliveRef.current && latchAllowed) {
          setFailure({ kind: "stop", error });
        }
      } finally {
        if (providerAliveRef.current) setStoppingState(false);
      }
    },
    [applyStatus, setFailure]
  );

  const reconcileOnceRef = useRef<() => Promise<void>>(async () => {});

  const reconcileOnce = useCallback(async () => {
    if (!providerAliveRef.current) return;
    const gates = gatesRef.current;
    const { sessionState: currentSession, connectionState: currentConnection, username: currentUsername } =
      gates;

    const stopForInactiveGate = async () => {
      if (intentRef.current) setIntent(false);
      intentSnapshotRef.current = "";
      if (failureRef.current) setFailure(null);
      if (
        statusRef.current?.viewerActive ||
        mayBeActiveRef.current ||
        startingRef.current
      ) {
        stopRequestedRef.current = true;
      }
      if (stopRequestedRef.current && !startingRef.current) {
        await stopCommand(false);
      }
    };

    if (currentSession === "loading") return;

    const identityMismatch = Boolean(
      intentRef.current &&
        intentSnapshotRef.current &&
        currentUsername &&
        intentSnapshotRef.current !== currentUsername
    );
    const definitiveIneligible =
      currentSession === "signed_out" ||
      (currentSession === "signed_in" &&
        (currentConnection === "needs_reconnect" || currentConnection === "disconnected")) ||
      identityMismatch;

    if (definitiveIneligible) {
      await stopForInactiveGate();
      return;
    }

    if (
      currentSession !== "signed_in" ||
      currentConnection === "loading" ||
      currentConnection === "error"
    ) {
      return;
    }

    if (disconnectRequestedRef.current) {
      disconnectRequestedRef.current = false;
      if (providerAliveRef.current) setDisconnectState({ status: "pending" });
      try {
        const next = await disconnectVitreumBrowser();
        if (!providerAliveRef.current) return;
        applyStatus(next);
        setDisconnectState({ status: "success" });
      } catch (error) {
        if (providerAliveRef.current) {
          setDisconnectState({ status: "error", error });
        }
      }
      return;
    }

    if (failureRef.current) return;

    if (statusRefreshRequestedRef.current) {
      statusRefreshRequestedRef.current = false;
      const latch = statusRefreshLatchRef.current;
      statusRefreshLatchRef.current = false;
      const fetched = await fetchStatus(latch);
      if (!fetched.ok || !providerAliveRef.current) return;
    }

    if (failureRef.current || !providerAliveRef.current) return;

    if (stopRequestedRef.current) {
      if (startingRef.current) return;
      await stopCommand(true);
      return;
    }

    const current = statusRef.current;
    if (!current) return;

    if (current.state === "wrong_account") {
      if (intentRef.current) {
        setIntent(false);
        intentSnapshotRef.current = "";
      }
      if (current.viewerActive) await stopCommand(true);
      return;
    }

    if (current.state === "authenticated") {
      if (current.viewerActive) {
        await stopCommand(true);
        if (!failureRef.current && intentRef.current) {
          setIntent(false);
          intentSnapshotRef.current = "";
        }
      } else if (intentRef.current) {
        setIntent(false);
        intentSnapshotRef.current = "";
      }
      return;
    }

    if (intentRef.current) {
      if (!current.viewerActive) {
        await startCommand();
      }
      return;
    }
  }, [applyStatus, fetchStatus, setFailure, setIntent, startCommand, stopCommand]);

  useEffect(() => {
    reconcileOnceRef.current = reconcileOnce;
  }, [reconcileOnce]);

  const requestReconcile = useCallback(() => {
    reconcileAgainRef.current = true;
    if (reconcilingRef.current) return;
    reconcilingRef.current = true;
    void (async () => {
      try {
        while (reconcileAgainRef.current && providerAliveRef.current) {
          reconcileAgainRef.current = false;
          await reconcileOnceRef.current();
        }
      } finally {
        reconcilingRef.current = false;
      }
    })();
  }, []);

  const requestStatusRefresh = useCallback(
    (latchOnError: boolean) => {
      statusRefreshRequestedRef.current = true;
      if (latchOnError) statusRefreshLatchRef.current = true;
      requestReconcile();
    },
    [requestReconcile]
  );

  const beginActivation = useCallback(() => {
    if (!providerAliveRef.current) return;
    const gates = gatesRef.current;
    if (
      gates.sessionState !== "signed_in" ||
      gates.connectionState !== "connected"
    ) {
      return;
    }
    intentSnapshotRef.current = gates.username ?? "";
    setIntent(true);
    setFailure(null);
    stopRequestedRef.current = false;
    setDisconnectState({ status: "idle" });
    disconnectRequestedRef.current = false;
    statusRefreshRequestedRef.current = true;
    statusRefreshLatchRef.current = true;
    requestReconcile();
  }, [requestReconcile, setFailure, setIntent]);

  const cancelActivation = useCallback(() => {
    if (!providerAliveRef.current) return;
    setIntent(false);
    intentSnapshotRef.current = "";
    setFailure(null);
    if (
      mayBeActiveRef.current ||
      statusRef.current?.viewerActive ||
      startingRef.current
    ) {
      stopRequestedRef.current = true;
    }
    requestReconcile();
  }, [requestReconcile, setFailure, setIntent]);

  const retry = useCallback(() => {
    if (!providerAliveRef.current) return;
    setFailure(null);
    statusRefreshRequestedRef.current = true;
    statusRefreshLatchRef.current = true;
    requestReconcile();
  }, [requestReconcile, setFailure]);

  const refreshAuthority = useCallback(() => {
    requestStatusRefresh(false);
  }, [requestStatusRefresh]);

  const reportProjectionFailure = useCallback(() => {
    requestStatusRefresh(true);
  }, [requestStatusRefresh]);

  const disconnectMutate = useCallback(() => {
    if (!providerAliveRef.current) return;
    disconnectRequestedRef.current = true;
    setDisconnectState({ status: "pending" });
    requestReconcile();
  }, [requestReconcile]);

  const disconnectReset = useCallback(() => {
    if (disconnectStateRef.current.status !== "pending") {
      setDisconnectState({ status: "idle" });
    }
  }, []);

  useEffect(() => {
    providerAliveRef.current = true;
    statusRefreshRequestedRef.current = true;
    statusRefreshLatchRef.current = true;
    requestReconcile();
    return () => {
      providerAliveRef.current = false;
    };
  }, [requestReconcile]);

  useEffect(() => {
    requestReconcile();
  }, [sessionState, connectionState, username, requestReconcile]);

  const disconnect = useMemo<AdvancedCoachingDisconnect>(
    () => ({
      isPending: disconnectState.status === "pending",
      isSuccess: disconnectState.status === "success",
      isError: disconnectState.status === "error",
      error: disconnectState.status === "error" ? disconnectState.error : null,
      mutate: disconnectMutate,
      reset: disconnectReset
    }),
    [disconnectMutate, disconnectReset, disconnectState]
  );

  const value = useMemo<AdvancedCoachingContextValue>(
    () => ({
      sessionState,
      connectionState,
      username,
      viewerStatus: status,
      activationIntent: intent,
      starting,
      stopping,
      failure,
      disconnect,
      beginActivation,
      cancelActivation,
      retry,
      refreshAuthority,
      reportProjectionFailure
    }),
    [
      beginActivation,
      cancelActivation,
      connectionState,
      disconnect,
      failure,
      intent,
      refreshAuthority,
      reportProjectionFailure,
      retry,
      sessionState,
      starting,
      status,
      stopping,
      username
    ]
  );

  return (
    <AdvancedCoachingContext.Provider value={value}>
      {children}
    </AdvancedCoachingContext.Provider>
  );
}
