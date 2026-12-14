import { Chip } from "@heroui/react";
import { useEffect, useRef } from "react";
import { Navigate, useNavigate, useSearchParams } from "react-router";
import { SurfaceCard } from "@/shared/SurfaceCard";

import { InstagramConnectionSession } from "./InstagramConnectionSession";

import { AppError } from "@/api/errors";
import { useCompleteInstagramConnect, useSession } from "@/api/queries";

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
  const callback = useRef(new URLSearchParams(params));
  const connectionId = firstPresent(callback.current, ["connectionId"]);
  const code = firstPresent(callback.current, ["code"]);
  const state = firstPresent(callback.current, ["state"]);
  useEffect(() => {
    window.history.replaceState(window.history.state, "", window.location.pathname);
  }, []);

  const providerProfileId = firstPresent(params, ["providerProfileId", "profileId"]);
  const providerAccountId = firstPresent(params, ["providerAccountId", "accountId"]);
  const providerError = firstPresent(params, ["error", "error_description"]);

  useEffect(() => {
    if (
      started.current ||
      !session.data?.authenticated ||
      connectionId ||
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
  }, [complete, connectionId, navigate, providerAccountId, providerError, providerProfileId, session.data?.authenticated]);

  if (!session.isPending && !session.data?.authenticated) {
    return <Navigate replace to="/" />;
  }

  const invalid = !connectionId && !providerError && (!providerProfileId || !providerAccountId);
  const error = complete.error;
  const message = providerError
    ? "Instagram did not complete the connection. Please try again."
    : invalid
      ? "We couldn’t confirm the Instagram connection. Please start the connection again."
      : error instanceof AppError || error
        ? "We couldn’t confirm the Instagram connection. Please try again."
        : null;

  return (
    <main className="grid min-h-screen place-items-center px-4 py-12">
      <SurfaceCard className="w-full max-w-lg">
        <SurfaceCard.Header>
          <div className="space-y-3">
            {message ? (
              <Chip color="danger" variant="soft">Connection not completed</Chip>
            ) : (
              <Chip color="warning" variant="soft">Verifying account</Chip>
            )}
            <SurfaceCard.Title>Instagram connection</SurfaceCard.Title>
            <SurfaceCard.Description>
              We’re confirming your Instagram account and finishing the connection.
            </SurfaceCard.Description>
          </div>
        </SurfaceCard.Header>
        <SurfaceCard.Content>
          {connectionId && !message && session.data?.authenticated ? (
            <InstagramConnectionSession connectionId={connectionId} code={code} state={state} />
          ) : message ? (
            <p className="text-sm text-danger" role="alert">{message}</p>
          ) : (
            <p className="text-sm text-foreground/65">Checking the connected account…</p>
          )}
        </SurfaceCard.Content>
      </SurfaceCard>
    </main>
  );
}
