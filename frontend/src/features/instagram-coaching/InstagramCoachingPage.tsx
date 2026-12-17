import { Chip } from "@heroui/react";
import { useEffect, useRef } from "react";
import { useNavigate } from "react-router";

import { getErrorMessage } from "@/api/errors";
import {
  useDisconnectVitreumBrowser,
  useInstagramStatus,
  useSession,
  useStartVitreumBrowser,
  useStopVitreumBrowser,
  useVitreumBrowserStatus
} from "@/api/queries";
import { signedInInstagramGate } from "@/features/session/routeState";
import { readInstagramStatusState, readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import {
  selectCoachingActivationPending,
  selectCoachingBeginActivation,
  selectCoachingDismissSuccess,
  selectCoachingHandoffReady,
  selectCoachingMarkHandoffReady,
  selectCoachingSuccessDismissed,
  useAppStore
} from "@/shared/appStore";
import {
  FullPageLoading,
  LoadingScreen,
  LoadingStatus,
  TopProgressBar
} from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";

const viewerCloseDelayMs = 650;
const successAutoDismissMs = 3200;

function viewerMessage(state: string | null | undefined) {
  switch (state) {
    case "reauth_required":
      return "Continue in Instagram to finish turning on Instagram Coaching.";
    case "viewer_active":
      return "Finish signing in to Instagram. We’ll confirm the connected account automatically.";
    case "challenge_required":
      return "Instagram needs an extra verification step. Complete it in Instagram to continue.";
    case "authenticated":
      return "Instagram Coaching is on. You’re logged in to Instagram and don’t need to sign in again.";
    case "wrong_account":
      return "This isn’t the Instagram account connected to Vitreum. Sign in with the connected account to continue.";
    case "closed":
      return "The activation window is closed. You can continue again whenever you’re ready.";
    case "not_started":
    default:
      return "Turn on Instagram Coaching for your connected Instagram account. You’ll sign in on Instagram once to activate it.";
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

export default function InstagramCoachingPage() {
  const navigate = useNavigate();
  const session = useSession();
  const instagram = useInstagramStatus(Boolean(session.data?.authenticated));
  const sessionState = readSessionState(session);
  const connectionState = readInstagramStatusState(instagram);
  const officialReady = connectionState === "connected";
  const viewer = useVitreumBrowserStatus(Boolean(sessionState === "signed_in" && officialReady));
  const startViewer = useStartVitreumBrowser();
  const stopViewer = useStopVitreumBrowser();
  const disconnectViewer = useDisconnectVitreumBrowser();

  const activationPending = useAppStore(selectCoachingActivationPending);
  const handoffReady = useAppStore(selectCoachingHandoffReady);
  const successDismissed = useAppStore(selectCoachingSuccessDismissed);
  const beginActivationWorkflow = useAppStore(selectCoachingBeginActivation);
  const markHandoffReady = useAppStore(selectCoachingMarkHandoffReady);
  const dismissSuccess = useAppStore(selectCoachingDismissSuccess);

  const viewerActive = Boolean(viewer.data?.viewerActive);
  const projectionPath = viewer.data?.projectionPath ?? null;
  const state = viewer.data?.state;
  const chip = viewerChip(state);
  const isActive = state === "authenticated";
  const mutationError = startViewer.isError || stopViewer.isError || disconnectViewer.isError;
  const statusError =
    viewer.isError && !viewer.data
      ? getErrorMessage(
          viewer.error,
          "We couldn’t check Instagram Coaching right now. Please try again."
        )
      : null;
  const autoCloseRequested = useRef(false);
  const stopViewerRef = useRef(stopViewer.mutate);
  const closingViewer = state === "authenticated" && viewerActive && !stopViewer.isError;
  const finishingActivation =
    isActive && activationPending && !successDismissed && !stopViewer.isError && !handoffReady;
  const showSuccessHandoff =
    isActive && !viewerActive && activationPending && !successDismissed && handoffReady;
  const usernameLabel = instagram.data?.username
    ? `@${instagram.data.username}`
    : "your Instagram account";

  useEffect(() => {
    stopViewerRef.current = stopViewer.mutate;
  }, [stopViewer.mutate]);

  useEffect(() => {
    if (state !== "authenticated" || !viewerActive || stopViewer.isError) {
      autoCloseRequested.current = false;
      return;
    }
    if (autoCloseRequested.current) return;
    autoCloseRequested.current = true;
    const timer = window.setTimeout(() => stopViewerRef.current(), viewerCloseDelayMs);
    return () => window.clearTimeout(timer);
  }, [state, viewerActive, stopViewer.isError]);

  useEffect(() => {
    if (!isActive || !activationPending || successDismissed || viewerActive || handoffReady) return;
    const timer = window.setTimeout(() => markHandoffReady(), viewerCloseDelayMs);
    return () => window.clearTimeout(timer);
  }, [isActive, activationPending, successDismissed, viewerActive, handoffReady, markHandoffReady]);

  useEffect(() => {
    if (!showSuccessHandoff) return;
    const timer = window.setTimeout(() => dismissSuccess(), successAutoDismissMs);
    return () => window.clearTimeout(timer);
  }, [showSuccessHandoff, dismissSuccess]);

  useEffect(() => {
    if (!viewerActive || closingViewer) return;
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape" && !stopViewer.isPending) {
        stopViewerRef.current();
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [viewerActive, closingViewer, stopViewer.isPending]);

  const beginActivation = () => {
    disconnectViewer.reset();
    beginActivationWorkflow();
    autoCloseRequested.current = false;
    startViewer.mutate();
  };

  const gate = signedInInstagramGate(sessionState, connectionState);
  if (gate) return gate;

  if (viewer.isPending) {
    return <LoadingScreen message="Loading Instagram Coaching…" />;
  }

  if (disconnectViewer.isPending) {
    return (
      <ProductShell instagramConnected>
        <TopProgressBar
          className="fixed inset-x-0 top-0 z-50"
          label="Turning off Instagram Coaching"
        />
        <LoadingStatus
          description={`Turning off Instagram Coaching for ${usernameLabel}. Your Instagram account stays connected to Vitreum.`}
          showSpinner
          title="Signing you out of Instagram…"
        />
      </ProductShell>
    );
  }

  if (startViewer.isPending) {
    return (
      <FullPageLoading
        description="Opening Instagram for your login…"
        progressLabel="Preparing Vitreum Browser"
        title="Preparing Vitreum Browser…"
      />
    );
  }

  if (finishingActivation && !viewerActive) {
    return (
      <ProductShell instagramConnected>
        <TopProgressBar
          className="fixed inset-x-0 top-0 z-50"
          label="Finishing activation"
        />
        <LoadingStatus
          description="Closing the sign-in window and returning to Vitreum…"
          title="Finishing your Instagram login…"
        />
      </ProductShell>
    );
  }

  if (showSuccessHandoff) {
    return (
      <ProductShell instagramConnected>
        <div
          aria-live="polite"
          className="mx-auto flex min-h-[60vh] max-w-xl flex-col items-center justify-center px-6 text-center"
          role="status"
        >
          <div className="flex size-14 items-center justify-center rounded-full bg-success text-white" aria-hidden="true">
            <svg viewBox="0 0 20 20" className="size-7" fill="none" focusable="false">
              <path d="m4.5 10.5 3.25 3.25L15.5 6" stroke="currentColor" strokeWidth="2.25" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </div>
          <h1 className="mt-5 text-2xl font-semibold tracking-tight">Instagram Coaching is on</h1>
          <p className="mt-3 text-sm leading-6 text-foreground/65">
            {instagram.data?.username ? `@${instagram.data.username} is ready for Instagram Coaching.` : "Your Instagram account is ready for Instagram Coaching."}
          </p>
          <div className="vitreum-inset mt-6 rounded-2xl p-4 text-sm leading-6 text-foreground/70">
            You’re logged in to Instagram. You won’t need to log in again unless Instagram asks you to.
          </div>
        </div>
      </ProductShell>
    );
  }

  if (viewerActive) {
    return (
      <div className="fixed inset-0 z-50 overflow-hidden bg-white">
        {closingViewer ? (
          <TopProgressBar
            className="absolute inset-x-0 top-0 z-20"
            label="Finishing activation"
          />
        ) : null}
        {projectionPath ? (
          <iframe
            className={`vitreum-projection-frame block h-full w-full border-0 bg-white${closingViewer ? " is-closing" : ""}`}
            referrerPolicy="no-referrer"
            src={projectionPath}
            title="Instagram sign-in"
          />
        ) : (
          <div
            className="flex h-full items-center justify-center px-6 text-center text-sm leading-6 text-neutral-600"
            role="alert"
          >
            Instagram couldn’t open correctly. Press Esc to return and try again.
          </div>
        )}
        <div className="pointer-events-none absolute inset-x-0 bottom-3 z-10 flex justify-center px-4">
          <span className="select-none text-[11px] font-medium tracking-[0.08em] text-neutral-500/70">
            Secured by Vitreum
          </span>
        </div>
        {mutationError ? (
          <div className="absolute inset-x-4 bottom-10 z-20 mx-auto max-w-md rounded-2xl bg-danger px-4 py-2 text-center text-xs text-white shadow-lg">
            {getErrorMessage(
              stopViewer.error ?? startViewer.error,
              "We couldn’t finish your Instagram login. Please try again."
            )}
          </div>
        ) : null}
      </div>
    );
  }

  return (
    <ProductShell instagramConnected>
      <div className="mx-auto max-w-4xl space-y-6">
        <div>
          <p className="text-sm font-medium text-accent">Instagram Coaching</p>
          <h1 className="mt-2 text-3xl font-semibold tracking-tight">
            {isActive ? "Instagram Coaching is on" : "Activate Instagram Coaching"}
          </h1>
          <p className="mt-2 max-w-2xl text-sm leading-6 text-foreground/60">
            {isActive
              ? `Instagram Coaching is on for ${usernameLabel}. You’re logged in to Instagram and don’t need to sign in again.`
              : "Sign in on Instagram once to turn on Instagram Coaching for your connected account."}
          </p>
        </div>

        {disconnectViewer.isSuccess ? (
          <div className="vitreum-inset rounded-2xl p-4 text-sm leading-6 text-foreground/70" role="status">
            You’re signed out of Instagram on this device. Instagram Coaching is off, and your Instagram account stays connected to Vitreum.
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
              <Chip color={chip.color} variant="soft">{chip.label}</Chip>
            </div>
          </SurfaceCard.Header>
          <SurfaceCard.Content className="space-y-4">
            {statusError ? (
              <p className="text-sm text-danger" role="alert">{statusError}</p>
            ) : (
              <div className="vitreum-inset rounded-xl p-4 text-sm text-foreground/70">
                {viewerMessage(state)}
              </div>
            )}

            {mutationError ? (
              <p className="text-sm text-danger">
                {disconnectViewer.isError
                  ? getErrorMessage(
                      disconnectViewer.error,
                      "We couldn’t sign you out of Instagram. Please try again."
                    )
                  : getErrorMessage(
                      startViewer.error ?? stopViewer.error,
                      "We couldn’t finish the activation. Please try again."
                    )}
              </p>
            ) : null}

            <div className="flex flex-wrap gap-3">
              {!isActive ? (
                <ActionButton
                  disabled={startViewer.isPending || viewer.isPending || Boolean(statusError)}
                  onClick={beginActivation}
                >
                  {startViewer.isPending
                    ? "Opening Instagram…"
                    : state === "closed" || state === "wrong_account"
                      ? "Continue in Instagram"
                      : "Activate Instagram Coaching"}
                </ActionButton>
              ) : (
                <ActionButton
                  quiet
                  disabled={disconnectViewer.isPending}
                  onClick={() => disconnectViewer.mutate()}
                >
                  {disconnectViewer.isError ? "Try again" : "Turn off Instagram Coaching"}
                </ActionButton>
              )}
              <ActionButton quiet onClick={() => navigate("/dashboard")}>Instagram account</ActionButton>
            </div>

            {isActive ? (
              <p className="text-xs leading-5 text-foreground/55">
                Turning off Instagram Coaching signs you out of Instagram on this device. Your Instagram account stays connected to Vitreum.
              </p>
            ) : null}
          </SurfaceCard.Content>
        </SurfaceCard>
      </div>
    </ProductShell>
  );
}
