import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useReducer,
  type Dispatch,
  type ReactNode
} from "react";

import { useInstagramStatus, useSession } from "@/api/queries";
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

type CoordinatorGates = {
  sessionState: SessionState;
  connectionState: InstagramStatusState;
  username: string | null;
};

type CoordinatorState = {
  gates: CoordinatorGates;
  intent: boolean;
  intentUsername: string;
  status: VitreumBrowserStatus | null;
  failure: AdvancedCoachingFailure | null;
  starting: boolean;
  stopping: boolean;
  refreshing: boolean;
  refreshRequested: boolean;
  refreshLatch: boolean;
  stopRequested: boolean;
  disconnecting: boolean;
  disconnectRequested: boolean;
  disconnect: DisconnectPhase;
};

type CoordinatorAction =
  | { type: "GATES_CHANGED"; gates: CoordinatorGates }
  | { type: "BEGIN_ACTIVATION"; username: string | null }
  | { type: "CANCEL_ACTIVATION" }
  | { type: "RETRY" }
  | { type: "REFRESH_AUTHORITY" }
  | { type: "PROJECTION_FAILURE" }
  | { type: "REQUEST_DISCONNECT" }
  | { type: "DISCONNECT_RESET" }
  | { type: "REFRESH_STARTED" }
  | { type: "REFRESH_SUCCEEDED"; status: VitreumBrowserStatus }
  | { type: "REFRESH_FAILED"; latch: boolean; error: unknown }
  | { type: "START_STARTED" }
  | { type: "START_SUCCEEDED"; status: VitreumBrowserStatus }
  | { type: "START_FAILED"; error: unknown }
  | { type: "STOP_STARTED" }
  | { type: "STOP_SUCCEEDED"; status: VitreumBrowserStatus }
  | { type: "STOP_FAILED"; latchAllowed: boolean; error: unknown }
  | { type: "DISCONNECT_STARTED" }
  | { type: "DISCONNECT_SUCCEEDED"; status: VitreumBrowserStatus }
  | { type: "DISCONNECT_FAILED"; error: unknown };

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

function createInitialState(gates: CoordinatorGates): CoordinatorState {
  return {
    gates,
    intent: false,
    intentUsername: "",
    status: null,
    failure: null,
    starting: false,
    stopping: false,
    refreshing: false,
    refreshRequested: true,
    refreshLatch: true,
    stopRequested: false,
    disconnecting: false,
    disconnectRequested: false,
    disconnect: { status: "idle" }
  };
}

function definitiveIneligible(
  gates: CoordinatorGates,
  state: Pick<CoordinatorState, "intent" | "intentUsername">
) {
  if (gates.sessionState === "signed_out") return true;
  if (
    gates.sessionState === "signed_in" &&
    (gates.connectionState === "needs_reconnect" || gates.connectionState === "disconnected")
  ) {
    return true;
  }
  return Boolean(
    state.intent &&
      state.intentUsername &&
      gates.username &&
      state.intentUsername !== gates.username
  );
}

function clearIntent(state: CoordinatorState): CoordinatorState {
  if (!state.intent && !state.intentUsername) return state;
  return { ...state, intent: false, intentUsername: "" };
}

function applyStatus(state: CoordinatorState, status: VitreumBrowserStatus): CoordinatorState {
  let next: CoordinatorState = { ...state, status };
  if (status.state === "authenticated" || status.state === "wrong_account") {
    next = clearIntent(next);
  }
  if (definitiveIneligible(next.gates, next)) {
    next = {
      ...clearIntent(next),
      failure: null,
      stopRequested:
        next.stopRequested || Boolean(status.viewerActive || next.starting)
    };
  }
  return next;
}

function coordinatorReducer(state: CoordinatorState, action: CoordinatorAction): CoordinatorState {
  switch (action.type) {
    case "GATES_CHANGED": {
      const { gates } = action;
      if (
        gates.sessionState === state.gates.sessionState &&
        gates.connectionState === state.gates.connectionState &&
        gates.username === state.gates.username
      ) {
        return state;
      }
      let next: CoordinatorState = { ...state, gates };
      if (definitiveIneligible(gates, next)) {
        next = {
          ...clearIntent(next),
          failure: null,
          stopRequested:
            next.stopRequested || Boolean(next.status?.viewerActive || next.starting)
        };
      }
      return next;
    }
    case "BEGIN_ACTIVATION":
      return {
        ...state,
        intent: true,
        intentUsername: action.username ?? "",
        failure: null,
        stopRequested: false,
        disconnect: { status: "idle" },
        disconnectRequested: false,
        refreshRequested: true,
        refreshLatch: true
      };
    case "CANCEL_ACTIVATION":
      return {
        ...state,
        intent: false,
        intentUsername: "",
        failure: null,
        stopRequested:
          state.stopRequested || Boolean(state.status?.viewerActive || state.starting)
      };
    case "RETRY":
      return {
        ...state,
        failure: null,
        refreshRequested: true,
        refreshLatch: true
      };
    case "REFRESH_AUTHORITY":
      return { ...state, refreshRequested: true };
    case "PROJECTION_FAILURE":
      return { ...state, refreshRequested: true, refreshLatch: true };
    case "REQUEST_DISCONNECT":
      return {
        ...state,
        disconnectRequested: true,
        disconnect: { status: "pending" }
      };
    case "DISCONNECT_RESET":
      return state.disconnect.status === "pending"
        ? state
        : { ...state, disconnect: { status: "idle" } };
    case "REFRESH_STARTED":
      return {
        ...state,
        refreshing: true,
        refreshRequested: false,
        refreshLatch: false
      };
    case "REFRESH_SUCCEEDED":
      return applyStatus({ ...state, refreshing: false }, action.status);
    case "REFRESH_FAILED":
      if (!action.latch && state.status) {
        return { ...state, refreshing: false };
      }
      return {
        ...state,
        refreshing: false,
        failure: { kind: "status", error: action.error }
      };
    case "START_STARTED":
      return { ...state, starting: true };
    case "START_SUCCEEDED": {
      const next = applyStatus({ ...state, starting: false }, action.status);
      if (
        action.status.state === "authenticated" ||
        action.status.state === "wrong_account" ||
        action.status.viewerActive ||
        next.stopRequested
      ) {
        return next;
      }
      return { ...next, failure: { kind: "start", error: undefined } };
    }
    case "START_FAILED":
      if (state.stopRequested) return { ...state, starting: false };
      return {
        ...state,
        starting: false,
        failure: { kind: "start", error: action.error }
      };
    case "STOP_STARTED":
      return { ...state, stopping: true };
    case "STOP_SUCCEEDED":
      return applyStatus(
        { ...state, stopping: false, stopRequested: false },
        action.status
      );
    case "STOP_FAILED":
      if (!action.latchAllowed) {
        return { ...state, stopping: false, stopRequested: false };
      }
      return {
        ...state,
        stopping: false,
        failure: { kind: "stop", error: action.error }
      };
    case "DISCONNECT_STARTED":
      return { ...state, disconnecting: true, disconnectRequested: false };
    case "DISCONNECT_SUCCEEDED":
      return applyStatus(
        {
          ...state,
          disconnecting: false,
          disconnectRequested: false,
          disconnect: { status: "success" }
        },
        action.status
      );
    case "DISCONNECT_FAILED":
      return {
        ...state,
        disconnecting: false,
        disconnect: { status: "error", error: action.error }
      };
  }
}

async function runNextStep(
  state: CoordinatorState,
  dispatch: Dispatch<CoordinatorAction>
) {
  if (state.starting || state.stopping || state.refreshing || state.disconnecting) {
    return;
  }
  const { gates } = state;
  if (gates.sessionState === "loading") return;

  const stop = async (latchAllowed: boolean) => {
    dispatch({ type: "STOP_STARTED" });
    try {
      const next = await stopVitreumBrowser();
      dispatch({ type: "STOP_SUCCEEDED", status: next });
    } catch (error) {
      dispatch({ type: "STOP_FAILED", latchAllowed, error });
    }
  };

  if (definitiveIneligible(gates, state)) {
    if (state.stopRequested) await stop(false);
    return;
  }
  if (gates.sessionState !== "signed_in" || gates.connectionState !== "connected") {
    return;
  }

  if (state.disconnectRequested) {
    dispatch({ type: "DISCONNECT_STARTED" });
    try {
      const next = await disconnectVitreumBrowser();
      dispatch({ type: "DISCONNECT_SUCCEEDED", status: next });
    } catch (error) {
      dispatch({ type: "DISCONNECT_FAILED", error });
    }
    return;
  }

  if (state.failure) return;

  if (state.refreshRequested) {
    const latch = state.refreshLatch;
    dispatch({ type: "REFRESH_STARTED" });
    try {
      const next = await getVitreumBrowserStatus();
      dispatch({ type: "REFRESH_SUCCEEDED", status: next });
    } catch (error) {
      dispatch({ type: "REFRESH_FAILED", latch, error });
    }
    return;
  }

  if (state.stopRequested) {
    await stop(true);
    return;
  }

  const current = state.status;
  if (!current) return;

  if (current.state === "wrong_account") {
    if (current.viewerActive) await stop(true);
    return;
  }
  if (current.state === "authenticated") {
    if (current.viewerActive) await stop(true);
    return;
  }

  if (state.intent && !current.viewerActive) {
    dispatch({ type: "START_STARTED" });
    try {
      const next = await startVitreumBrowser();
      dispatch({ type: "START_SUCCEEDED", status: next });
    } catch (error) {
      dispatch({ type: "START_FAILED", error });
    }
  }
}

function syncGates(dispatch: Dispatch<CoordinatorAction>, gates: CoordinatorGates) {
  dispatch({ type: "GATES_CHANGED", gates });
}

export function AdvancedCoachingProvider({ children }: { children: ReactNode }) {
  const session = useSession();
  const instagram = useInstagramStatus(Boolean(session.data?.authenticated));
  const sessionState = readSessionState(session);
  const connectionState = readInstagramStatusState(instagram);
  const username = instagram.data?.username ?? null;

  const [state, dispatch] = useReducer(
    coordinatorReducer,
    { sessionState, connectionState, username },
    createInitialState
  );

  useEffect(() => {
    syncGates(dispatch, { sessionState, connectionState, username });
  }, [sessionState, connectionState, username, dispatch]);

  useEffect(() => {
    void runNextStep(state, dispatch);
  }, [state, dispatch]);

  const beginActivation = useCallback(() => {
    if (sessionState !== "signed_in" || connectionState !== "connected") return;
    dispatch({ type: "BEGIN_ACTIVATION", username });
  }, [sessionState, connectionState, username]);

  const cancelActivation = useCallback(() => {
    dispatch({ type: "CANCEL_ACTIVATION" });
  }, []);

  const retry = useCallback(() => {
    dispatch({ type: "RETRY" });
  }, []);

  const refreshAuthority = useCallback(() => {
    dispatch({ type: "REFRESH_AUTHORITY" });
  }, []);

  const reportProjectionFailure = useCallback(() => {
    dispatch({ type: "PROJECTION_FAILURE" });
  }, []);

  const disconnectMutate = useCallback(() => {
    dispatch({ type: "REQUEST_DISCONNECT" });
  }, []);

  const disconnectReset = useCallback(() => {
    dispatch({ type: "DISCONNECT_RESET" });
  }, []);

  const disconnect = useMemo<AdvancedCoachingDisconnect>(() => {
    const phase = state.disconnect;
    return {
      isPending: phase.status === "pending",
      isSuccess: phase.status === "success",
      isError: phase.status === "error",
      error: phase.status === "error" ? phase.error : null,
      mutate: disconnectMutate,
      reset: disconnectReset
    };
  }, [disconnectMutate, disconnectReset, state.disconnect]);

  const value = useMemo<AdvancedCoachingContextValue>(
    () => ({
      sessionState,
      connectionState,
      username,
      viewerStatus: state.status,
      activationIntent: state.intent,
      starting: state.starting,
      stopping: state.stopping,
      failure: state.failure,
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
      refreshAuthority,
      reportProjectionFailure,
      retry,
      sessionState,
      state.failure,
      state.intent,
      state.starting,
      state.status,
      state.stopping,
      username
    ]
  );

  return (
    <AdvancedCoachingContext.Provider value={value}>
      {children}
    </AdvancedCoachingContext.Provider>
  );
}
