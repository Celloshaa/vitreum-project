import { Chip } from "@heroui/react";
import { useEffect, useRef, useState } from "react";
import { useNavigate } from "react-router";

import {
  useAdvancedViewerStatus,
  useDisconnectAdvancedViewer,
  useInstagramStatus,
  useSession,
  useStartAdvancedViewer,
  useStopAdvancedViewer
} from "@/api/queries";
import { signedInInstagramGate } from "@/features/session/routeState";
import { readInstagramStatusState, readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingScreen } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";

const activationHandoffKey = "vitreum:advanced:activation-pending";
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
      return "Instagram Coaching is on for this Instagram account. You don’t need to sign in again.";
    case "wrong_account":
      return "This isn’t the Instagram account connected to Vitreum. Sign in with the connected account to continue.";
    case "closed":
      return "The activation window is closed. You can continue again whenever you’re ready.";
    case "not_started":
    default:
      return "Turn on Instagram Coaching to enable the additional interaction features for this connected account.";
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

export default function AdvancedPage() {
  const navigate = useNavigate();
  const session = useSession();
  const instagram = useInstagramStatus(Boolean(session.data?.authenticated));
  const sessionState = readSessionState(session);
  const connectionState = readInstagramStatusState(instagram);
  const officialReady = connectionState === "connected";
  const viewer = useAdvancedViewerStatus(Boolean(sessionState === "signed_in" && officialReady));
  const startViewer = useStartAdvancedViewer();
  const stopViewer = useStopAdvancedViewer();
  const disconnectViewer = useDisconnectAdvancedViewer();

  const viewerActive = Boolean(viewer.data?.viewerActive);
  const projectionPath = viewer.data?.projectionPath ?? null;
  const state = viewer.data?.state;
  const chip = viewerChip(state);
  const isActive = state === "authenticated";
  const mutationError = startViewer.isError || stopViewer.isError || disconnectViewer.isError;
  const [successDismissed, setSuccessDismissed] = useState(false);
  const [handoffReady, setHandoffReady] = useState(false);
  const autoCloseRequested = useRef(false);
  const stopViewerRef = useRef(stopViewer.mutate);
  const activationPending =
    typeof window !== "undefined" &&
    window.sessionStorage.getItem(activationHandoffKey) === "1";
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
    const timer = window.setTimeout(() => setHandoffReady(true), viewerCloseDelayMs);
    return () => window.clearTimeout(timer);
  }, [isActive, activationPending, successDismissed, viewerActive, handoffReady]);

  useEffect(() => {
    if (!showSuccessHandoff) return;
    const timer = window.setTimeout(() => {
      window.sessionStorage.removeItem(activationHandoffKey);
      setHandoffReady(false);
      setSuccessDismissed(true);
    }, successAutoDismissMs);
    return () => window.clearTimeout(timer);
  }, [showSuccessHandoff]);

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
    window.sessionStorage.setItem(activationHandoffKey, "1");
    autoCloseRequested.current = false;
    setHandoffReady(false);
    setSuccessDismissed(false);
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
        <div
          aria-label="Turning off Instagram Coaching"
          className="vitreum-progress-track fixed inset-x-0 top-0 z-50"
          role="progressbar"
        >
          <div className="vitreum-progress-bar" />
        </div>
        <div
          aria-live="polite"
          className="mx-auto flex min-h-[60vh] max-w-xl flex-col items-center justify-center px-6 text-center"
          role="status"
        >
          <div className="size-12 animate-spin rounded-full border-2 border-accent/25 border-t-accent" aria-hidden="true" />
          <h1 className="mt-5 text-2xl font-semibold tracking-tight">Signing you out of Instagram…</h1>
          <p className="mt-3 text-sm leading-6 text-foreground/60">
            Turning off Instagram Coaching for {usernameLabel}. Your Instagram account stays connected to Vitreum.
          </p>
        </div>
      </ProductShell>
    );
  }

  if (startViewer.isPending) {
    return (
      <div className="fixed inset-0 z-50 bg-background">
        <div aria-label="Preparing Vitreum Browser" className="vitreum-progress-track" role="progressbar">
          <div className="vitreum-progress-bar" />
        </div>
        <div
          aria-live="polite"
          className="flex h-full flex-col items-center justify-center gap-2 px-6 text-center"
          role="status"
        >
          <p className="text-sm font-medium text-foreground/80">Preparing Vitreum Browser…</p>
          <p className="text-sm leading-6 text-foreground/55">Opening Instagram for your login…</p>
        </div>
      </div>
    );
  }

  if (finishingActivation && !viewerActive) {
    return (
      <ProductShell instagramConnected>
        <div
          aria-label="Finishing activation"
          className="vitreum-progress-track fixed inset-x-0 top-0 z-50"
          role="progressbar"
        >
          <div className="vitreum-progress-bar" />
        </div>
        <div
          aria-live="polite"
          className="mx-auto flex min-h-[60vh] max-w-xl flex-col items-center justify-center px-6 text-center"
          role="status"
        >
          <h1 className="text-2xl font-semibold tracking-tight">Finishing your Instagram login…</h1>
          <p className="mt-3 text-sm leading-6 text-foreground/60">
            Closing the sign-in window and returning to Vitreum…
          </p>
        </div>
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
          <div
            aria-label="Finishing activation"
            className="vitreum-progress-track absolute inset-x-0 top-0 z-20"
            role="progressbar"
          >
            <div className="vitreum-progress-bar" />
          </div>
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
            We couldn’t finish your Instagram login. Please try again.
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
            You’re signed out of Instagram. Instagram Coaching is off.
          </div>
        ) : null}

        <SurfaceCard>
          <SurfaceCard.Header>
            <div className="flex w-full items-start justify-between gap-4">
              <div>
                <SurfaceCard.Title>{isActive ? "Instagram connected" : "Instagram login"}</SurfaceCard.Title>
                <SurfaceCard.Description>
                  {isActive
                    ? "Your Instagram login is reused automatically, just like your connected account."
                    : "Vitreum does not save your Instagram password or verification codes."}
                </SurfaceCard.Description>
              </div>
              <Chip color={chip.color} variant="soft">{chip.label}</Chip>
            </div>
          </SurfaceCard.Header>
          <SurfaceCard.Content className="space-y-4">
            <div className="vitreum-inset rounded-xl p-4 text-sm text-foreground/70">
              {viewerMessage(state)}
            </div>

            {mutationError ? (
              <p className="text-sm text-danger">
                {disconnectViewer.isError
                  ? "We couldn’t sign you out of Instagram. Please try again."
                  : "We couldn’t finish the activation. Please try again."}
              </p>
            ) : null}

            <div className="flex flex-wrap gap-3">
              {!isActive ? (
                <ActionButton
                  disabled={startViewer.isPending || viewer.isPending}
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
