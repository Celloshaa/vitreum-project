import { Chip } from "@heroui/react";
import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router";

import { getErrorMessage } from "@/api/errors";
import { signedInInstagramGate } from "@/features/session/routeState";
import { ActionButton } from "@/shared/ActionButton";
import {
  LoadingIndicator,
  LoadingStatus,
  TopProgressBar
} from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";

import {
  isProjectionMessage,
  useAdvancedCoaching,
  type AdvancedCoachingFailure
} from "./AdvancedCoachingCoordinator";

type ProjectionPhase = "loading" | "ready";

function viewerMessage(state: string | null | undefined) {
  switch (state) {
    case "reauth_required":
      return "Continue in Instagram to finish activating Advanced Coaching.";
    case "viewer_active":
      return "Finish signing in to Instagram. We’ll confirm the connected account automatically.";
    case "challenge_required":
      return "Instagram needs an extra verification step. Complete it in Instagram to continue.";
    case "authenticated":
      return "Advanced Coaching is on. You’re logged in to Instagram and don’t need to sign in again.";
    case "wrong_account":
      return "This isn’t the Instagram account connected to Vitreum. Sign in with the connected account to continue.";
    case "not_started":
    default:
      return "Activate Advanced Coaching for your connected Instagram account. You’ll sign in on Instagram once to activate it.";
  }
}

function viewerChip(state: string | null | undefined) {
  if (state === "authenticated") {
    return { label: "On", color: "success" as const };
  }
  if (state === "wrong_account") {
    return { label: "Needs attention", color: "danger" as const };
  }
  if (state === "reauth_required" || state === "challenge_required" || state === "viewer_active") {
    return { label: "In progress", color: "warning" as const };
  }
  return { label: "Off", color: "default" as const };
}

function failureMessage(failure: AdvancedCoachingFailure) {
  if (failure.kind === "status") {
    return getErrorMessage(
      failure.error,
      "We couldn’t check Advanced Coaching right now. Please try again."
    );
  }
  if (failure.kind === "start") {
    return getErrorMessage(
      failure.error,
      "We couldn’t open Instagram right now. Please try again."
    );
  }
  return getErrorMessage(
    failure.error,
    "We couldn’t finish closing Instagram right now. Please try again."
  );
}

export default function AdvancedCoachingPage() {
  const navigate = useNavigate();
  const {
    sessionState,
    connectionState,
    username,
    viewerStatus,
    activationIntent,
    starting,
    stopping,
    failure,
    disconnect,
    beginActivation,
    cancelActivation,
    retry,
    refreshAuthority,
    reportProjectionFailure
  } = useAdvancedCoaching();

  const iframeRef = useRef<HTMLIFrameElement>(null);
  const [projectionStatus, setProjectionStatus] = useState<{
    path: string;
    phase: ProjectionPhase;
  }>({ path: "", phase: "loading" });

  const viewerActive = Boolean(viewerStatus?.viewerActive);
  const projectionPath = viewerActive ? viewerStatus?.projectionPath ?? null : null;
  const state = viewerStatus?.state;
  const chip = viewerChip(state);
  const isActive = state === "authenticated" && !viewerActive;
  const projectionPhase: ProjectionPhase =
    projectionPath && projectionStatus.path === projectionPath
      ? projectionStatus.phase
      : "loading";
  const closingViewer = state === "authenticated" && viewerActive;
  const showPreview =
    (activationIntent || viewerActive || starting) &&
    !isActive &&
    failure?.kind !== "stop";
  const statusPending = viewerStatus === null && !failure;
  const showingLoading = !projectionPath || projectionPhase === "loading";
  const usernameLabel = username ? `@${username}` : "your Instagram account";

  useEffect(() => {
    if (!projectionPath) return;

    const onMessage = (event: MessageEvent) => {
      if (event.origin !== window.location.origin) return;
      const sourceWindow = iframeRef.current?.contentWindow;
      if (!sourceWindow || event.source !== sourceWindow) return;
      if (!isProjectionMessage(event.data)) return;

      if (event.data.type === "ready") {
        setProjectionStatus({ path: projectionPath, phase: "ready" });
      } else if (event.data.type === "loading") {
        setProjectionStatus({ path: projectionPath, phase: "loading" });
      } else if (event.data.type === "error") {
        if (closingViewer || stopping) return;
        setProjectionStatus({ path: projectionPath, phase: "loading" });
        reportProjectionFailure();
      } else if (event.data.type === "probe") {
        refreshAuthority();
      } else if (event.data.type === "dismiss" && !closingViewer && !stopping) {
        cancelActivation();
      }
    };

    window.addEventListener("message", onMessage);
    return () => {
      window.removeEventListener("message", onMessage);
    };
  }, [projectionPath, closingViewer, stopping, reportProjectionFailure, refreshAuthority, cancelActivation]);

  useEffect(() => {
    if (!showPreview || stopping || (closingViewer && !failure)) return;
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== "Escape" || event.defaultPrevented) return;
      event.preventDefault();
      event.stopPropagation();
      cancelActivation();
    };
    window.addEventListener("keydown", onKeyDown, true);
    return () => {
      window.removeEventListener("keydown", onKeyDown, true);
    };
  }, [showPreview, closingViewer, stopping, failure, cancelActivation]);

  const gate = signedInInstagramGate(sessionState, connectionState);
  if (gate) return gate;

  if (disconnect.isPending) {
    return (
      <ProductShell instagramConnected>
        <TopProgressBar
          className="fixed inset-x-0 top-0 z-50"
          label="Deactivating Advanced Coaching"
        />
        <LoadingStatus
          description={`Deactivating Advanced Coaching for ${usernameLabel}. Your Instagram account stays connected to Vitreum.`}
          showSpinner
          title="Signing you out of Instagram…"
        />
      </ProductShell>
    );
  }

  if (showPreview) {
    const loadingVisible = showingLoading && !closingViewer && !failure;
    return (
      <ProductShell instagramConnected>
        <div className="mx-auto max-w-4xl space-y-6">
          <div>
            <p className="text-sm font-medium text-accent">Advanced Coaching</p>
            <h1 className="mt-2 text-3xl font-semibold tracking-tight">
              Activate Advanced Coaching
            </h1>
            <p className="mt-2 max-w-2xl text-sm leading-6 text-foreground/60">
              Sign in on Instagram once to activate Advanced Coaching for your connected account.
            </p>
          </div>

          <SurfaceCard>
            <SurfaceCard.Header>
              <div className="flex w-full items-start justify-between gap-4">
                <div>
                  <SurfaceCard.Title>Instagram login</SurfaceCard.Title>
                  <SurfaceCard.Description>
                    Vitreum does not save your Instagram password or verification codes.
                  </SurfaceCard.Description>
                </div>
                <Chip color="warning" variant="soft">In progress</Chip>
              </div>
            </SurfaceCard.Header>
            <SurfaceCard.Content className="space-y-4">
              <div className="relative h-[min(76dvh,760px)] min-h-[360px] w-full max-w-full overflow-hidden rounded-xl border border-white/10 bg-white">
                {closingViewer ? (
                  <TopProgressBar
                    className="absolute inset-x-0 top-0 z-30"
                    label="Finishing activation"
                  />
                ) : loadingVisible ? (
                  <TopProgressBar
                    className="absolute inset-x-0 top-0 z-30"
                    label="Loading Instagram"
                  />
                ) : null}
                {projectionPath ? (
                  <iframe
                    ref={iframeRef}
                    className={`vitreum-projection-frame block h-full w-full max-w-full border-0 bg-white${closingViewer ? " is-closing" : ""}`}
                    referrerPolicy="no-referrer"
                    src={projectionPath}
                    title="Instagram sign-in"
                  />
                ) : null}
                {loadingVisible ? (
                  <div
                    aria-busy="true"
                    aria-live="polite"
                    className="absolute inset-0 z-20 flex items-center justify-center bg-white"
                    role="status"
                  >
                    <LoadingIndicator message="Loading…" />
                  </div>
                ) : null}
                {failure ? (
                  <div
                    className="absolute inset-0 z-40 flex flex-col items-center justify-center gap-4 bg-white px-6 text-center"
                    role="alert"
                  >
                    <p className="max-w-sm text-sm leading-6 text-foreground/75">
                      {failureMessage(failure)}
                    </p>
                    <div className="flex flex-wrap items-center justify-center gap-3">
                      <ActionButton onClick={retry}>Try again</ActionButton>
                      <ActionButton quiet onClick={() => navigate("/dashboard")}>
                        Instagram account
                      </ActionButton>
                    </div>
                  </div>
                ) : null}
              </div>
              <footer className="flex w-full shrink-0 justify-center px-4 py-1">
                <span className="select-none text-[11px] font-medium tracking-[0.08em] text-neutral-500/70">
                  Secured by Vitreum
                </span>
              </footer>
            </SurfaceCard.Content>
          </SurfaceCard>
        </div>
      </ProductShell>
    );
  }

  const idlePending = statusPending || stopping;
  const disconnectError = disconnect.isError
    ? getErrorMessage(
        disconnect.error,
        "We couldn’t sign you out of Instagram. Please try again."
      )
    : null;

  return (
    <ProductShell instagramConnected>
      <div className="mx-auto max-w-4xl space-y-6">
        <div>
          <p className="text-sm font-medium text-accent">Advanced Coaching</p>
          <h1 className="mt-2 text-3xl font-semibold tracking-tight">
            {isActive ? "Advanced Coaching is on" : "Activate Advanced Coaching"}
          </h1>
          <p className="mt-2 max-w-2xl text-sm leading-6 text-foreground/60">
            {isActive
              ? `Advanced Coaching is on for ${usernameLabel}. You’re logged in to Instagram and don’t need to sign in again.`
              : "Sign in on Instagram once to activate Advanced Coaching for your connected account."}
          </p>
        </div>

        {disconnect.isSuccess ? (
          <div className="vitreum-inset rounded-2xl p-4 text-sm leading-6 text-foreground/70" role="status">
            You’re signed out of Instagram on this device. Advanced Coaching is off, and your Instagram account stays connected to Vitreum.
          </div>
        ) : null}

        <SurfaceCard>
          <SurfaceCard.Header>
            <div className="flex w-full items-start justify-between gap-4">
              <div>
                <SurfaceCard.Title>{isActive ? "Instagram login is active" : "Instagram login"}</SurfaceCard.Title>
                <SurfaceCard.Description>
                  {isActive
                    ? "Your Instagram login is reused automatically when you sign in, separate from your connected Instagram account."
                    : "Vitreum does not save your Instagram password or verification codes."}
                </SurfaceCard.Description>
              </div>
              {viewerStatus ? (
                <Chip color={chip.color} variant="soft">{chip.label}</Chip>
              ) : null}
            </div>
          </SurfaceCard.Header>
          <SurfaceCard.Content className="space-y-4">
            {failure ? (
              <div className="vitreum-inset space-y-3 rounded-xl p-4">
                <p className="text-sm text-danger" role="alert">{failureMessage(failure)}</p>
                <ActionButton onClick={retry}>Try again</ActionButton>
              </div>
            ) : idlePending ? (
              <div className="vitreum-inset flex justify-center rounded-xl p-6">
                <LoadingIndicator message="Loading…" />
              </div>
            ) : (
              <div className="vitreum-inset rounded-xl p-4 text-sm text-foreground/70">
                {viewerMessage(state)}
              </div>
            )}

            {disconnectError ? (
              <p className="text-sm text-danger" role="alert">{disconnectError}</p>
            ) : null}

            <div className="flex flex-wrap gap-3">
              {!failure && !idlePending ? (
                !isActive ? (
                  <ActionButton
                    disabled={starting || stopping || disconnect.isPending}
                    onClick={beginActivation}
                  >
                    Activate Advanced Coaching
                  </ActionButton>
                ) : (
                  <ActionButton
                    quiet
                    disabled={disconnect.isPending}
                    onClick={() => disconnect.mutate()}
                  >
                    {disconnect.isError ? "Try again" : "Deactivate Advanced Coaching"}
                  </ActionButton>
                )
              ) : null}
              <ActionButton quiet onClick={() => navigate("/dashboard")}>Instagram account</ActionButton>
            </div>

            {isActive ? (
              <p className="text-xs leading-5 text-foreground/55">
                Deactivating Advanced Coaching signs you out of Instagram on this device. Your Instagram account stays connected to Vitreum.
              </p>
            ) : null}
          </SurfaceCard.Content>
        </SurfaceCard>
      </div>
    </ProductShell>
  );
}
