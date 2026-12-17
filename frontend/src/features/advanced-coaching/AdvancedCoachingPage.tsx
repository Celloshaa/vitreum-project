import { Chip } from "@heroui/react";
import { useEffect, useRef, useState } from "react";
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
  LoadingIndicator,
  LoadingScreen,
  LoadingStatus,
  TopProgressBar
} from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";

const viewerCloseDelayMs = 650;
const successAutoDismissMs = 3200;
const projectionReadyTimeoutMs = 45000;
const projectionMessageSource = "vitreum-projection";

type ProjectionPhase = "loading" | "ready" | "error";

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
    case "closed":
      return "The activation window is closed. You can continue again whenever you’re ready.";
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

export default function AdvancedCoachingPage() {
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
          "We couldn’t check Advanced Coaching right now. Please try again."
        )
      : null;
  const autoCloseRequested = useRef(false);
  const stopViewerRef = useRef(stopViewer.mutate);
  const iframeRef = useRef<HTMLIFrameElement>(null);
  const [projectionStatus, setProjectionStatus] = useState<{
    path: string;
    phase: ProjectionPhase;
  }>({ path: "", phase: "loading" });
  const projectionPhase: ProjectionPhase =
    projectionPath && projectionStatus.path === projectionPath
      ? projectionStatus.phase
      : "loading";
  const closingViewer = state === "authenticated" && viewerActive && !stopViewer.isError;
  const viewerStopping = closingViewer || (viewerActive && stopViewer.isPending);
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
    if (!viewerActive || !projectionPath) return;
    const onMessage = (event: MessageEvent) => {
      if (event.origin !== window.location.origin) return;
      const sourceWindow = iframeRef.current?.contentWindow;
      if (!sourceWindow || event.source !== sourceWindow) return;
      const data = event.data as { source?: unknown; type?: unknown } | null;
      if (!data || data.source !== projectionMessageSource) return;
      if (data.type === "ready") {
        setProjectionStatus({ path: projectionPath, phase: "ready" });
      } else if (data.type === "error") {
        if (viewerStopping) return;
        setProjectionStatus({ path: projectionPath, phase: "error" });
      } else if (data.type === "loading") {
        setProjectionStatus(current =>
          current.path === projectionPath && current.phase === "ready"
            ? current
            : { path: projectionPath, phase: "loading" }
        );
      }
    };
    window.addEventListener("message", onMessage);
    return () => window.removeEventListener("message", onMessage);
  }, [viewerActive, projectionPath, viewerStopping]);

  useEffect(() => {
    if (!viewerActive || !projectionPath || projectionPhase !== "loading") return;
    const timer = window.setTimeout(() => {
      setProjectionStatus({ path: projectionPath, phase: "error" });
    }, projectionReadyTimeoutMs);
    return () => window.clearTimeout(timer);
  }, [viewerActive, projectionPath, projectionPhase]);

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
    let active = true;
    const attached = new Set<Window>();
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== "Escape" || stopViewer.isPending) return;
      event.preventDefault();
      event.stopPropagation();
      stopViewerRef.current();
    };
    // Keyboard focus moves into the same-origin projection documents, so attach
    // the Escape shortcut to every framed window as its native load event fires.
    function onFrameLoad() {
      attach(window);
      try {
        attach(iframeRef.current?.contentWindow ?? null);
      } catch {
        // The projection frame is replaced while the viewer opens or reloads.
      }
    }
    function attach(target: Window | null) {
      if (!active || !target || attached.has(target)) return;
      attached.add(target);
      target.addEventListener("keydown", onKeyDown, true);
      target.addEventListener("load", onFrameLoad, true);
      try {
        target.document.querySelectorAll("iframe").forEach(frame => {
          try {
            attach(frame.contentWindow);
          } catch {
            // A cross-origin frame cannot receive a parent Escape listener.
          }
        });
      } catch {
        // A frame without same-origin access is skipped until it can be read.
      }
    }
    onFrameLoad();
    return () => {
      active = false;
      attached.forEach(target => {
        try {
          target.removeEventListener("keydown", onKeyDown, true);
          target.removeEventListener("load", onFrameLoad, true);
        } catch {
          // The document may already have been discarded by navigation.
        }
      });
    };
  }, [viewerActive, closingViewer, stopViewer.isPending, projectionPath]);

  const beginActivation = () => {
    disconnectViewer.reset();
    beginActivationWorkflow();
    autoCloseRequested.current = false;
    startViewer.mutate();
  };

  const gate = signedInInstagramGate(sessionState, connectionState);
  if (gate) return gate;

  if (viewer.isPending) {
    return <LoadingScreen message="Loading…" />;
  }

  if (disconnectViewer.isPending) {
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

  if (startViewer.isPending) {
    return (
      <FullPageLoading
        progressLabel="Loading Instagram"
        title="Loading…"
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
          description="Returning to Advanced Coaching…"
          title="Finishing activation…"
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
          <h1 className="mt-5 text-2xl font-semibold tracking-tight">Advanced Coaching is on</h1>
          <p className="mt-3 text-sm leading-6 text-foreground/65">
            {instagram.data?.username ? `@${instagram.data.username} is ready for Advanced Coaching.` : "Your Instagram account is ready for Advanced Coaching."}
          </p>
          <div className="vitreum-inset mt-6 rounded-2xl p-4 text-sm leading-6 text-foreground/70">
            You’re logged in to Instagram. You won’t need to log in again unless Instagram asks you to.
          </div>
        </div>
      </ProductShell>
    );
  }

  if (viewerActive) {
    const showProjection = Boolean(projectionPath) && (projectionPhase !== "error" || viewerStopping);
    return (
      <div className="fixed inset-0 z-50 overflow-y-auto overflow-x-hidden bg-white">
        {closingViewer ? (
          <TopProgressBar
            className="fixed inset-x-0 top-0 z-30"
            label="Finishing activation"
          />
        ) : null}
        {showProjection ? (
          <iframe
            ref={iframeRef}
            className={`vitreum-projection-frame block h-dvh w-full shrink-0 border-0 bg-white${closingViewer ? " is-closing" : ""}`}
            referrerPolicy="no-referrer"
            src={projectionPath ?? ""}
            title="Instagram sign-in"
          />
        ) : (
          <div
            className="flex min-h-dvh w-full shrink-0 items-center justify-center px-6 text-center text-sm leading-6 text-neutral-600"
            role="alert"
          >
            Instagram couldn’t open correctly. Press Esc to return and try again.
          </div>
        )}
        {mutationError ? (
          <div className="mx-4 my-4 max-w-md rounded-2xl bg-danger px-4 py-2 text-center text-xs text-white shadow-lg sm:mx-auto">
            {getErrorMessage(
              stopViewer.error ?? startViewer.error,
              "We couldn’t finish activating Advanced Coaching. Please try again."
            )}
          </div>
        ) : null}
        <footer className="flex w-full shrink-0 justify-center bg-white px-4 py-3">
          <span className="select-none text-[11px] font-medium tracking-[0.08em] text-neutral-500/70">
            Secured by Vitreum
          </span>
        </footer>
        {projectionPath && projectionPhase === "loading" ? (
          <div
            aria-busy="true"
            aria-live="polite"
            className="fixed inset-0 z-20 flex items-center justify-center bg-white"
            role="status"
          >
            <LoadingIndicator message="Loading…" />
          </div>
        ) : null}
      </div>
    );
  }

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

        {disconnectViewer.isSuccess ? (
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
                  Activate Advanced Coaching
                </ActionButton>
              ) : (
                <ActionButton
                  quiet
                  disabled={disconnectViewer.isPending}
                  onClick={() => disconnectViewer.mutate()}
                >
                  {disconnectViewer.isError ? "Try again" : "Deactivate Advanced Coaching"}
                </ActionButton>
              )}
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
