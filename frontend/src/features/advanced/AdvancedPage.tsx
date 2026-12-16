import { Chip } from "@heroui/react";
import { useEffect, useRef, useState } from "react";
import { Navigate, useNavigate } from "react-router";

import {
  useAdvancedViewerStatus,
  useInstagramStatus,
  useSession,
  useStartAdvancedViewer,
  useStopAdvancedViewer
} from "@/api/queries";
import { readInstagramStatusState, readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingScreen } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";

const activationHandoffKey = "vitreum:advanced:activation-pending";

function viewerMessage(state: string | null | undefined) {
  switch (state) {
    case "reauth_required":
      return "Continue in Instagram to finish activating Advanced Interaction.";
    case "viewer_active":
      return "Finish the Instagram sign-in. We’ll confirm the connected account automatically.";
    case "challenge_required":
      return "Instagram needs an extra verification step. Complete it in Instagram to continue.";
    case "authenticated":
      return "Advanced Interaction is active for this Instagram account.";
    case "wrong_account":
      return "This isn’t the Instagram account connected to Vitreum. Sign in with the connected account to continue.";
    case "runtime_busy":
      return "Advanced Interaction is already open in another session. Try again shortly.";
    case "closed":
      return "The activation window is closed. You can continue again whenever you’re ready.";
    case "not_started":
    default:
      return "Activate Advanced Interaction to unlock the additional interaction features for this connected account.";
  }
}

function viewerChip(state: string | null | undefined) {
  if (state === "authenticated") {
    return { label: "Active", color: "success" as const };
  }
  if (state === "wrong_account") {
    return { label: "Needs attention", color: "danger" as const };
  }
  if (state === "runtime_busy") {
    return { label: "Try again shortly", color: "warning" as const };
  }
  if (state === "reauth_required" || state === "challenge_required" || state === "viewer_active") {
    return { label: "In progress", color: "warning" as const };
  }
  return { label: "Ready", color: "default" as const };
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

  const viewerActive = Boolean(viewer.data?.viewerActive);
  const viewerContainer = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const viewport = window.visualViewport;
    const container = viewerContainer.current;
    if (!viewerActive || !viewport || !container) return;
    const resize = () => { container.style.height = `${Math.round(viewport.height)}px`; };
    resize();
    viewport.addEventListener("resize", resize);
    return () => {
      viewport.removeEventListener("resize", resize);
      container.style.removeProperty("height");
    };
  }, [viewerActive]);
  const projectionPath = viewer.data?.projectionPath ?? null;
  const state = viewer.data?.state;
  const chip = viewerChip(state);
  const isActive = state === "authenticated";
  const mutationError = startViewer.isError || stopViewer.isError;
  const [successDismissed, setSuccessDismissed] = useState(false);
  const activationPending =
    typeof window !== "undefined" &&
    window.sessionStorage.getItem(activationHandoffKey) === "1";
  const showSuccessHandoff = isActive && !viewerActive && activationPending && !successDismissed;

  const beginActivation = () => {
    window.sessionStorage.setItem(activationHandoffKey, "1");
    setSuccessDismissed(false);
    startViewer.mutate();
  };

  const continueAfterSuccess = () => {
    window.sessionStorage.removeItem(activationHandoffKey);
    setSuccessDismissed(true);
  };

  if (sessionState === "loading") {
    return <LoadingScreen />;
  }

  if (sessionState === "signed_out") {
    return <Navigate replace to="/" />;
  }

  if (connectionState === "loading") {
    return <LoadingScreen message="Loading your Instagram connection…" />;
  }

  if (!officialReady) {
    return <Navigate replace to="/dashboard" />;
  }

  if (viewer.isPending) {
    return <LoadingScreen message="Loading Advanced Interaction…" />;
  }

  if (showSuccessHandoff) {
    return (
      <div className="fixed inset-x-0 top-0 z-50 flex h-dvh flex-col bg-black text-white">
        <div className="flex min-h-12 shrink-0 items-center border-b border-white/10 bg-black/95 px-4 py-2.5">
          <div className="min-w-0">
            <p className="truncate text-sm font-semibold">Advanced Interaction</p>
            <p className="truncate text-[11px] text-white/55">Instagram connected</p>
          </div>
        </div>
        <div className="flex min-h-0 flex-1 items-center justify-center bg-background px-6 py-10 text-foreground">
          <div className="w-full max-w-sm text-center" role="status" aria-live="polite">
            <div className="mx-auto flex size-14 items-center justify-center rounded-full bg-success text-white" aria-hidden="true">
              <svg viewBox="0 0 20 20" className="size-7" fill="none" focusable="false">
                <path d="m4.5 10.5 3.25 3.25L15.5 6" stroke="currentColor" strokeWidth="2.25" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
            </div>
            <h1 className="mt-5 text-2xl font-semibold tracking-tight">Advanced Interaction is ready</h1>
            <p className="mt-3 text-sm leading-6 text-foreground/65">
              {instagram.data?.username ? `@${instagram.data.username} is connected for Advanced Interaction.` : "Your Instagram account is connected for Advanced Interaction."}
            </p>
            <div className="vitreum-inset mt-6 rounded-2xl p-4 text-left text-sm leading-6 text-foreground/70">
              Your Instagram sign-in is saved. You won’t need to sign in again unless Instagram asks you to.
            </div>
            <div className="mt-6 [&>button]:w-full">
              <ActionButton onClick={continueAfterSuccess}>Continue</ActionButton>
            </div>
          </div>
        </div>
      </div>
    );
  }

  if (viewerActive) {
    return (
      <div ref={viewerContainer} className="fixed inset-x-0 top-0 z-50 flex h-dvh flex-col bg-black text-white">
        <div className="flex min-h-12 shrink-0 items-center justify-between border-b border-white/10 bg-black/95 px-4 py-2.5">
          <div className="min-w-0">
            <p className="truncate text-sm font-semibold">Instagram</p>
            <p className="truncate text-[11px] text-white/55">
              {state === "authenticated"
                ? `${instagram.data?.username ? `@${instagram.data.username}` : "Account"} connected · session saved`
                : "instagram.com"}
            </p>
          </div>
          <button
            className="rounded-full border border-white/15 px-3 py-1.5 text-xs font-medium text-white/85 active:bg-white/10"
            disabled={stopViewer.isPending}
            onClick={() => stopViewer.mutate()}
            type="button"
          >
            {stopViewer.isPending ? "Closing…" : "Close"}
          </button>
        </div>

        <div className="relative min-h-0 flex-1 overflow-hidden bg-white">
          {projectionPath ? (
            <iframe
              className="block h-full w-full border-0 bg-white"
              referrerPolicy="no-referrer"
              src={projectionPath}
              title="Instagram sign-in"
            />
          ) : (
            <div className="flex h-full items-center justify-center px-6 text-center text-sm leading-6 text-neutral-600">
              Instagram couldn’t open correctly. Close this window and try again.
            </div>
          )}
        </div>

        {mutationError ? (
          <div className="shrink-0 bg-danger px-4 py-2 text-center text-xs text-white">
            We couldn’t continue the Instagram session. Try again.
          </div>
        ) : null}
      </div>
    );
  }

  return (
    <ProductShell instagramConnected>
      <div className="mx-auto max-w-4xl space-y-6">
        <div>
          <p className="text-sm font-medium text-accent">Advanced Interaction</p>
          <h1 className="mt-2 text-3xl font-semibold tracking-tight">
            {isActive ? "Advanced Interaction" : "Activate Advanced Interaction"}
          </h1>
          <p className="mt-2 max-w-2xl text-sm leading-6 text-foreground/60">
            {isActive
              ? "Your Instagram account is ready for Advanced Interaction."
              : "Sign in on Instagram once to activate the additional interaction features for your connected account."}
          </p>
        </div>

        <SurfaceCard>
          <SurfaceCard.Header>
            <div className="flex w-full items-start justify-between gap-4">
              <div>
                <SurfaceCard.Title>{isActive ? "Instagram access" : "Instagram activation"}</SurfaceCard.Title>
                <SurfaceCard.Description>
                  {isActive
                    ? "Your account stays ready for future Advanced Interaction use."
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
              <p className="text-sm text-danger">We couldn’t continue the activation. Please try again.</p>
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
                      : "Activate Advanced Interaction"}
                </ActionButton>
              ) : null}
              <ActionButton quiet onClick={() => navigate("/dashboard")}>Instagram account</ActionButton>
            </div>
          </SurfaceCard.Content>
        </SurfaceCard>
      </div>
    </ProductShell>
  );
}
