import { Chip } from "@heroui/react";
import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router";

import { getErrorMessage } from "@/api/errors";
import {
  useDisconnectVitreumBrowser,
  useInstagramStatus,
  useSession,
  useSetVitreumBrowserVisibility,
  useStartVitreumBrowser,
  useStopVitreumBrowser,
  useVitreumBrowserStatus
} from "@/api/queries";
import { notifyVitreumBrowserVisibility } from "@/api/vitreumBrowser";
import { signedInInstagramGate } from "@/features/session/routeState";
import { readInstagramStatusState, readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import {
  FullPageLoading,
  LoadingIndicator,
  LoadingScreen,
  LoadingStatus,
  TopProgressBar
} from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";

const projectionMessageSource = "vitreum-projection";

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
  const visibility = useSetVitreumBrowserVisibility();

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
  const browserLifecycleActive = viewerActive || startViewer.isPending;
  const autoCloseRequested = useRef(false);
  const errorCheckPath = useRef("");
  const stopViewerRef = useRef(stopViewer.mutate);
  const refetchViewerRef = useRef(viewer.refetch);
  const visibilityRef = useRef(visibility.mutateAsync);
  const visibilityQueueRef = useRef<Promise<unknown>>(Promise.resolve());
  const viewerActiveRef = useRef(viewerActive);
  const lifecycleActiveRef = useRef(browserLifecycleActive);
  const resumeHiddenRef = useRef<() => void>(() => {});
  const hiddenNotifyRef = useRef<() => void>(() => {});
  const hiddenWhileActiveRef = useRef(false);
  const leftPageRef = useRef(false);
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
  const usernameLabel = instagram.data?.username
    ? `@${instagram.data.username}`
    : "your Instagram account";

  useEffect(() => {
    stopViewerRef.current = stopViewer.mutate;
    refetchViewerRef.current = viewer.refetch;
    visibilityRef.current = visibility.mutateAsync;
    viewerActiveRef.current = viewerActive;
    lifecycleActiveRef.current = browserLifecycleActive;
  }, [
    stopViewer.mutate,
    viewer.refetch,
    visibility.mutateAsync,
    viewerActive,
    browserLifecycleActive
  ]);

  useEffect(() => {
    if (!viewerActive) {
      hiddenWhileActiveRef.current = false;
      return;
    }
    if (document.visibilityState !== "hidden" || hiddenWhileActiveRef.current) {
      return;
    }
    hiddenNotifyRef.current();
  }, [viewerActive]);

  useEffect(() => {
    if (!browserLifecycleActive) return;

    let disposed = false;
    let resuming = false;

    const queueVisibility = (value: "hidden" | "visible") => {
      const next = visibilityQueueRef.current
        .catch(() => undefined)
        .then(() => visibilityRef.current(value));
      visibilityQueueRef.current = next.catch(() => undefined);
      return next;
    };

    const notifyHidden = () => {
      if (!viewerActiveRef.current || hiddenWhileActiveRef.current) return;
      hiddenWhileActiveRef.current = true;
      void queueVisibility("hidden").catch(() => {});
    };

    hiddenNotifyRef.current = notifyHidden;

    const resumeHiddenProjection = async () => {
      if (
        disposed ||
        resuming ||
        document.visibilityState !== "visible" ||
        !hiddenWhileActiveRef.current
      ) {
        return;
      }
      resuming = true;
      try {
        await queueVisibility("visible");
        if (!disposed) hiddenWhileActiveRef.current = false;
      } catch {
        // Keep the hidden state so a later visible/online/probe event retries.
      } finally {
        resuming = false;
      }
    };

    resumeHiddenRef.current = () => {
      void resumeHiddenProjection();
    };

    const onVisibilityChange = () => {
      if (document.visibilityState === "hidden") {
        notifyHidden();
        return;
      }
      void resumeHiddenProjection();
    };

    const onPageHide = () => {
      if (!lifecycleActiveRef.current) return;
      leftPageRef.current = true;
      hiddenWhileActiveRef.current = false;
      notifyVitreumBrowserVisibility("closed");
    };

    const onPageShow = () => {
      if (!leftPageRef.current) {
        if (document.visibilityState === "visible") void resumeHiddenProjection();
        return;
      }
      leftPageRef.current = false;
      void refetchViewerRef.current().catch(() => {});
    };

    const onOnline = () => {
      void resumeHiddenProjection();
    };

    document.addEventListener("visibilitychange", onVisibilityChange);
    window.addEventListener("pagehide", onPageHide);
    window.addEventListener("pageshow", onPageShow);
    window.addEventListener("online", onOnline);
    if (viewerActiveRef.current && document.visibilityState === "hidden") {
      notifyHidden();
    }

    return () => {
      disposed = true;
      resumeHiddenRef.current = () => {};
      hiddenNotifyRef.current = () => {};
      document.removeEventListener("visibilitychange", onVisibilityChange);
      window.removeEventListener("pagehide", onPageHide);
      window.removeEventListener("pageshow", onPageShow);
      window.removeEventListener("online", onOnline);
    };
  }, [browserLifecycleActive]);

  useEffect(() => {
    if (!viewerActive || !projectionPath) return;

    const confirmProjectionFailure = async () => {
      if (errorCheckPath.current === projectionPath) return;
      errorCheckPath.current = projectionPath;
      setProjectionStatus({ path: projectionPath, phase: "loading" });
      try {
        await refetchViewerRef.current();
      } catch {
        // Keep the loading screen; the viewer reconnects automatically.
      } finally {
        if (errorCheckPath.current === projectionPath) {
          errorCheckPath.current = "";
        }
      }
    };

    const checkProjectionState = () => {
      void refetchViewerRef.current().catch(() => {});
    };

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
        void confirmProjectionFailure();
      } else if (data.type === "loading") {
        setProjectionStatus({ path: projectionPath, phase: "loading" });
      } else if (data.type === "probe") {
        checkProjectionState();
        if (document.visibilityState === "visible") resumeHiddenRef.current();
      } else if (data.type === "dismiss" && !stopViewer.isPending) {
        stopViewerRef.current();
      }
    };
    window.addEventListener("message", onMessage);
    return () => {
      window.removeEventListener("message", onMessage);
    };
  }, [viewerActive, projectionPath, viewerStopping, stopViewer.isPending]);

  useEffect(() => {
    if (state !== "authenticated" || !viewerActive || stopViewer.isError) {
      autoCloseRequested.current = false;
      return;
    }
    if (autoCloseRequested.current) return;
    autoCloseRequested.current = true;
    stopViewerRef.current();
  }, [state, viewerActive, stopViewer.isError]);

  useEffect(() => {
    if (!viewerActive || closingViewer) return;
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== "Escape" || stopViewer.isPending) return;
      event.preventDefault();
      event.stopPropagation();
      stopViewerRef.current();
    };
    window.addEventListener("keydown", onKeyDown, true);
    return () => window.removeEventListener("keydown", onKeyDown, true);
  }, [viewerActive, closingViewer, stopViewer.isPending]);

  const beginActivation = () => {
    disconnectViewer.reset();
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

  if (viewerActive) {
    return (
      <div className="fixed inset-0 z-50 overflow-y-auto overflow-x-hidden bg-white">
        {closingViewer ? (
          <TopProgressBar
            className="fixed inset-x-0 top-0 z-30"
            label="Finishing activation"
          />
        ) : null}
        {projectionPath ? (
          <iframe
            ref={iframeRef}
            className={`vitreum-projection-frame block h-dvh w-full shrink-0 border-0 bg-white${closingViewer ? " is-closing" : ""}`}
            referrerPolicy="no-referrer"
            src={projectionPath}
            title="Instagram sign-in"
          />
        ) : null}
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
        {!projectionPath || projectionPhase === "loading" ? (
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
                  disabled={startViewer.isPending || viewer.isPending}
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
