import type { ReactNode } from "react";
import { Navigate } from "react-router";

import { LoadingScreen } from "@/shared/LoadingState";

import type { InstagramStatusState, SessionState } from "./sessionState";

export function signedInGate(session: SessionState): ReactNode | null {
  if (session === "loading") return <LoadingScreen />;
  if (session === "signed_out") return <Navigate replace to="/" />;
  return null;
}

export function signedInInstagramGate(
  session: SessionState,
  connection: InstagramStatusState
): ReactNode | null {
  const sessionGate = signedInGate(session);
  if (sessionGate) return sessionGate;
  if (connection === "loading") {
    return <LoadingScreen message="Loading your Instagram connection…" />;
  }
  if (connection !== "connected") return <Navigate replace to="/dashboard" />;
  return null;
}
