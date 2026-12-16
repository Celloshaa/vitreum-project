import { useEffect, useRef, useState } from "react";
import { Navigate, useNavigate, useSearchParams } from "react-router";
import { SurfaceCard } from "@/shared/SurfaceCard";

import { InstagramConnectionSession } from "./InstagramConnectionSession";

import { AppError } from "@/api/errors";
import { useCompleteInstagramConnect, useSession } from "@/api/queries";
import { readSessionState } from "@/features/session/sessionState";
import { LoadingScreen } from "@/shared/LoadingState";

function firstPresent(params: URLSearchParams, names: string[]) {
  for (const name of names) {
    const value = params.get(name)?.trim();
    if (value) return value;
  }
  return null;
}

export default function InstagramCallbackPage() {
  const session = useSession();
  const complete = useCompleteInstagramConnect();
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const started = useRef(false);

  // Capture callback state only in this component, then remove it from viewer history.
  const [callback] = useState(() => new URLSearchParams(params));
  const connectionId = firstPresent(callback, ["connectionId"]);
  const code = firstPresent(callback, ["code"]);
  const state = firstPresent(callback, ["state"]);
  useEffect(() => {
    window.history.replaceState(window.history.state, "", window.location.pathname);
  }, []);

  const providerProfileId = firstPresent(callback, ["providerProfileId", "profileId"]);
  const providerAccountId = firstPresent(callback, ["providerAccountId", "accountId"]);
  const providerError = firstPresent(callback, ["error", "error_description"]);

  useEffect(() => {
    if (
      started.current ||
      !session.data?.authenticated ||
      providerError ||
      !providerProfileId ||
      !providerAccountId
    ) {
      return;
    }

    started.current = true;
    void complete
      .mutateAsync({ providerProfileId, providerAccountId })
      .then(() => navigate("/dashboard", { replace: true }));
  }, [complete, navigate, providerAccountId, providerError, providerProfileId, session.data?.authenticated]);

  const sessionState = readSessionState(session);
  if (sessionState === "loading") {
    return <LoadingScreen />;
  }
  if (sessionState === "signed_out") {
    return <Navigate replace to="/" />;
  }

  if (!connectionId && !providerError && !providerProfileId && !providerAccountId) {
    return <Navigate replace to="/dashboard" />;
  }

  const invalid = !connectionId && !providerError && (!providerProfileId || !providerAccountId);
  const error = complete.error;
  const message = providerError
    ? "Instagram did not finish the connection. Please try again from your dashboard."
    : invalid
      ? "We couldn’t finish the Instagram connection. Please try again from your dashboard."
      : error instanceof AppError || error
        ? "We couldn’t finish the Instagram connection. Please try again from your dashboard."
        : null;

  if (message) {
    return (
      <main className="grid min-h-screen place-items-center px-4 py-12">
        <SurfaceCard className="w-full max-w-lg">
          <SurfaceCard.Header>
            <div className="space-y-3">
              <SurfaceCard.Title>Instagram wasn’t connected</SurfaceCard.Title>
              <SurfaceCard.Description>{message}</SurfaceCard.Description>
            </div>
          </SurfaceCard.Header>
        </SurfaceCard>
      </main>
    );
  }

  const directComplete = !providerError && Boolean(providerProfileId && providerAccountId);
  if (connectionId && !directComplete) {
    return (
      <main className="grid min-h-screen place-items-center px-4 py-12">
        <InstagramConnectionSession connectionId={connectionId} code={code} state={state} />
      </main>
    );
  }

  return (
    <main className="grid min-h-screen place-items-center px-4 py-12">
      <p role="status" className="text-sm text-foreground/65">Connecting Instagram…</p>
    </main>
  );
}
