export type SessionState = "loading" | "signed_out" | "signed_in";

export function readSessionState(session: {
  isPending?: boolean;
  data?: { authenticated?: boolean } | null;
}): SessionState {
  if (session.isPending) return "loading";
  return session.data?.authenticated === true ? "signed_in" : "signed_out";
}

export type InstagramStatusState =
  | "loading"
  | "error"
  | "connected"
  | "needs_reconnect"
  | "disconnected";

export function readInstagramStatusState(status: {
  isPending?: boolean;
  isError?: boolean;
  data?: { state?: string } | null;
}): InstagramStatusState {
  if (status.data?.state === "connected") return "connected";
  if (status.data?.state === "needs_reconnect") return "needs_reconnect";
  if (status.isPending) return "loading";
  if (status.isError) return "error";
  return "disconnected";
}
