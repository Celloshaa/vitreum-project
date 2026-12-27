import { Chip, Spinner } from "@heroui/react";
import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router";

import { AppError, getErrorMessage, messageForErrorCode } from "@/api/errors";
import { signedInGate } from "@/features/session/routeState";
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

function viewerChip(
  advancedState: string | null | undefined,
  active: boolean,
  viewerActive: boolean
) {
  if (active) {
    return { label: "On", color: "success" as const };
  }
  if (viewerActive) {
    return { label: "In progress", color: "warning" as const };
  }
  if (advancedState === "mismatch" || advancedState === "wrong_account") {
    return { label: "Needs attention", color: "danger" as const };
  }
  if (
    advancedState === "logged_out" ||
    advancedState === "expired" ||
    advancedState === "challenge" ||
    advancedState === "temporary_unknown"
  ) {
    return { label: "Needs attention", color: "warning" as const };
  }
  return { label: "Off", color: "default" as const };
}

function activationLabel(advancedState: string | null | undefined) {
  switch (advancedState) {
    case "mismatch":
      return "Sign in with matching account";
    case "wrong_account":
      return "Sign in with the intended account";
    case "logged_out":
    case "expired":
      return "Sign in again";
    default:
      return "Activate Advanced Coaching";
  }
}

function failureMessage(failure: AdvancedCoachingFailure) {
  if (failure.error instanceof AppError) {
    const catalog = messageForErrorCode(failure.error.code);
    if (catalog) return catalog;
  }
  if (failure.kind === "status") {
    return "We couldn’t check Advanced Coaching right now. Please try again.";
  }
  if (failure.kind === "start") {
    return "We couldn’t open Instagram right now. Please try again.";
  }
  return "We couldn’t finish closing Instagram right now. Please try again.";
}

export default function AdvancedCoachingPage() {
  const navigate = useNavigate();
  const {
    sessionState,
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
  const advancedState = viewerStatus?.advancedState;
  const isActive = Boolean(viewerStatus?.active) && !viewerActive;
  const chip = viewerChip(advancedState, isActive, viewerActive);
  const projectionPhase: ProjectionPhase =
    projectionPath && projectionStatus.path === projectionPath
      ? projectionStatus.phase
      : "loading";
  const closingViewer = Boolean(viewerStatus?.active) && viewerActive;
  const showPreview =
    (activationIntent || viewerActive || starting) &&
    !isActive &&
    failure?.kind !== "stop";
  const statusPending = viewerStatus === null && !failure;
  const showingLoading = !projectionPath || projectionPhase === "loading";
  const displayName = viewerStatus?.displayName;
  const usernameLabel = displayName ? `@${displayName}` : "your saved profile";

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

  const gate = signedInGate(sessionState);
  if (gate) return gate;

  if (disconnect.isPending) {
    return (
      <ProductShell>
        <TopProgressBar
          className="fixed inset-x-0 top-0 z-50"
          label="Deactivating Advanced Coaching"
        />
        <LoadingStatus
          description={`Turning off Advanced Coaching for ${usernameLabel}. Your saved Instagram session and connected account stay unchanged.`}
          showSpinner
          title="Deactivating Advanced Coaching…"
        />
      </ProductShell>
    );
  }

  if (showPreview) {
    const projectionReady = Boolean(projectionPath) && !showingLoading;
    const spinnerVisible = !failure && (!projectionReady || closingViewer);
    const iframeVisible = projectionReady && !closingViewer && !failure;
    return (
      <div className="fixed inset-0 z-50 overflow-hidden bg-white">
        {projectionPath ? (
          <iframe
            ref={iframeRef}
            aria-hidden={!iframeVisible}
            className={`vitreum-projection-frame block h-full w-full border-0 bg-white${iframeVisible ? "" : " invisible"}`}
            referrerPolicy="no-referrer"
            src={projectionPath}
            title="Instagram sign-in"
          />
        ) : null}
        {spinnerVisible ? (
          <div
            aria-busy="true"
            className="absolute inset-0 z-10 flex items-center justify-center bg-white"
          >
            <Spinner color="accent" size="lg" />
          </div>
        ) : null}
        {failure ? (
          <div
            className="absolute inset-0 z-20 flex flex-col items-center justify-center gap-4 bg-white px-6 text-center"
            role="alert"
          >
            <p className="max-w-sm text-sm leading-6 text-zinc-700">
              {failureMessage(failure)}
            </p>
            <div className="flex flex-wrap items-center justify-center gap-3">
              <ActionButton tone="light" onClick={retry}>Try again</ActionButton>
              <ActionButton tone="light" quiet onClick={() => navigate("/dashboard")}>
                Instagram account
              </ActionButton>
            </div>
          </div>
        ) : null}
      </div>
    );
  }

  const idlePending = statusPending || stopping;
  const disconnectError = disconnect.isError
    ? getErrorMessage(
        disconnect.error,
        "We couldn’t turn off Advanced Coaching. Please try again."
      )
    : null;

  return (
    <ProductShell>
      <div className="mx-auto max-w-4xl space-y-6">
        <div>
          <p className="text-sm font-medium text-accent">Advanced Coaching</p>
          <h1 className="mt-2 text-3xl font-semibold tracking-tight">
            {isActive
              ? "Advanced Coaching is on"
              : advancedState === "mismatch"
                ? "Connect the matching Instagram account"
                : "Activate Advanced Coaching"}
          </h1>
          <p className="mt-2 max-w-2xl text-sm leading-6 text-foreground/60">
            {isActive
              ? `Advanced Coaching is on for ${usernameLabel}. Its saved browser profile stays active independently of your connected Instagram account.`
              : "Advanced Coaching uses its own saved Instagram browser profile and does not require an active Instagram account connection."}
          </p>
        </div>

        {disconnect.isSuccess ? (
          <div className="vitreum-inset rounded-2xl p-4 text-sm leading-6 text-foreground/70" role="status">
            Advanced Coaching is off. Your saved Instagram session and connected Instagram account stay unchanged.
          </div>
        ) : null}

        <SurfaceCard>
          <SurfaceCard.Header>
            <div className="flex w-full items-start justify-between gap-4">
              <div>
                <SurfaceCard.Title>{isActive ? "Advanced Coaching is active" : "Advanced Coaching login"}</SurfaceCard.Title>
                <SurfaceCard.Description>
                  {isActive
                    ? "The saved browser profile is reused automatically, independently of your connected Instagram account."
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
                {viewerStatus?.message ??
                  (viewerActive
                    ? "Complete Instagram sign-in in the window below."
                    : "Activate Advanced Coaching to check or sign in to its saved browser profile.")}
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
                    {activationLabel(advancedState)}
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
                Deactivating Advanced Coaching turns it off for this browser profile. Your saved Instagram session and connected Instagram account stay unchanged.
              </p>
            ) : null}
          </SurfaceCard.Content>
        </SurfaceCard>
      </div>
    </ProductShell>
  );
}
