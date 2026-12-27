import { useState } from "react";
import { Link } from "react-router";
import { Chip } from "@heroui/react";
import { SurfaceCard } from "@/shared/SurfaceCard";

import { AppError, getErrorMessage } from "@/api/errors";
import {
  useDisconnectInstagram,
  useInstagramStatus,
  usePrepareInstagramConnect,
  useSession,
  useVitreumBrowserStatus
} from "@/api/queries";
import { signedInGate } from "@/features/session/routeState";
import { readInstagramStatusState, readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingIndicator, LoadingScreen } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { InstagramAccountHealth } from "@/features/instagram/InstagramAccountHealth";
import { InstagramMetrics } from "@/features/instagram/InstagramMetrics";
import { InstagramProfileLookup } from "@/features/instagram/InstagramProfileLookup";
import { InstagramStories } from "@/features/instagram/InstagramStories";

function connectionMessage(error: unknown) {
  if (!error) return null;
  return getErrorMessage(
    error,
    "We couldn’t update your Instagram connection. Please try again."
  );
}

function advancedActionLabel(advancedState: string | null | undefined) {
  switch (advancedState) {
    case "mismatch":
      return "Sign in with matching account";
    case "wrong_account":
      return "Sign in with the intended account";
    case "logged_out":
    case "expired":
      return "Sign in again";
    default:
      return "Open Advanced Coaching";
  }
}

export default function DashboardPage() {
  const session = useSession();
  const instagram = useInstagramStatus(Boolean(session.data?.authenticated));
  const advanced = useVitreumBrowserStatus(Boolean(session.data?.authenticated));
  const prepare = usePrepareInstagramConnect();
  const disconnect = useDisconnectInstagram();
  const [localError, setLocalError] = useState<unknown>(null);
  const sessionState = readSessionState(session);
  const instagramState = readInstagramStatusState(instagram);

  const gate = signedInGate(sessionState);
  if (gate) return gate;

  const connected = instagramState === "connected";
  const needsReconnect = instagramState === "needs_reconnect";
  const instagramLoading = instagramState === "loading";
  const instagramError = instagramState === "error";
  const errorMessage = connectionMessage(localError ?? prepare.error ?? disconnect.error);

  async function startInstagramConnect() {
    setLocalError(null);
    try {
      const result = await prepare.mutateAsync();
      if (!result.authorizationUrl) {
        throw new AppError(
          "social.authorization_url_missing",
          "Instagram authorization could not be started.",
          0
        );
      }
      window.location.assign(result.authorizationUrl);
    } catch (error) {
      setLocalError(error);
    }
  }

  async function handleDisconnect() {
    setLocalError(null);
    try {
      await disconnect.mutateAsync();
    } catch {
      // The mutation error is surfaced below through connectionMessage.
    }
  }

  const advancedState = advanced.data?.advancedState;
  const advancedActive = Boolean(advanced.data?.active);
  const advancedDisplayName = advanced.data?.displayName;
  const advancedMessage = advanced.data?.message;
  const advancedLoading = advanced.isPending && !advanced.data;
  const advancedError = advanced.isError && !advanced.data;

  return (
    <ProductShell instagramConnected={connected}>
      <div className="mx-auto max-w-xl space-y-6">
        <SurfaceCard>
          <SurfaceCard.Header>
            <div className="w-full space-y-4 text-center">
              <div className="flex justify-center">
                {instagramLoading ? (
                  <Chip variant="soft">Loading</Chip>
                ) : instagramError ? (
                  <Chip color="danger" variant="soft">Unavailable</Chip>
                ) : connected ? (
                  <Chip color="success" variant="soft">Connected</Chip>
                ) : needsReconnect ? (
                  <Chip color="warning" variant="soft">Reconnect needed</Chip>
                ) : (
                  <Chip variant="soft">Get started</Chip>
                )}
              </div>
              <div>
                <SurfaceCard.Title className="text-2xl">
                  {instagramLoading
                    ? "Loading your Instagram connection…"
                    : instagramError
                      ? "We couldn’t load your Instagram connection"
                      : connected
                        ? "Instagram is connected"
                        : needsReconnect
                          ? "Reconnect your Instagram account"
                          : "Connect your Instagram account"}
                </SurfaceCard.Title>
                <SurfaceCard.Description className="mx-auto mt-2 max-w-md leading-6">
                  {instagramLoading
                    ? "Checking your connected Instagram account."
                    : instagramError
                      ? "Check your connection and try again."
                      : connected
                        ? "Your Instagram account is ready to use with Vitreum."
                        : needsReconnect
                          ? "Reconnect the same Instagram account before using publishing and inbox again."
                          : "Connect the Instagram account you want to use with Vitreum. You’ll review and approve access on Instagram."}
                </SurfaceCard.Description>
              </div>
            </div>
          </SurfaceCard.Header>
          <SurfaceCard.Content className="space-y-6 text-center">
            {instagramLoading ? (
              <div className="vitreum-inset flex justify-center rounded-xl p-6" role="status">
                <LoadingIndicator message="Loading your Instagram connection…" />
              </div>
            ) : instagramError ? (
              <ActionButton onClick={() => void instagram.refetch()}>Try again</ActionButton>
            ) : (
              <>
                {!connected && instagram.data?.message ? (
                  <p className="vitreum-inset rounded-2xl p-4 text-sm leading-6 text-foreground/70" role="status">
                    {instagram.data.message}
                  </p>
                ) : null}

                {connected && instagram.data?.username ? (
                  <div className="vitreum-inset rounded-2xl p-4">
                    <p className="text-sm text-foreground/60">Connected account</p>
                    <p className="mt-1 text-lg font-semibold">@{instagram.data.username}</p>
                  </div>
                ) : null}

                {connected && <InstagramAccountHealth key={instagram.data?.username} username={instagram.data?.username} />}
                {connected && <InstagramMetrics key={`metrics-${instagram.data?.username ?? ""}`} username={instagram.data?.username} />}
                {connected && <InstagramStories key={`stories-${instagram.data?.username ?? ""}`} username={instagram.data?.username} />}
                {connected && <InstagramProfileLookup key={`lookup-${instagram.data?.username ?? ""}`} />}

                {errorMessage ? <p className="text-sm text-danger" role="alert">{errorMessage}</p> : null}

                <div className="flex flex-col justify-center gap-3 sm:flex-row">
                  {connected ? (
                    <ActionButton
                      quiet
                      disabled={disconnect.isPending}
                      onClick={() => void handleDisconnect()}
                    >
                      {disconnect.isPending ? "Disconnecting…" : "Disconnect Instagram account"}
                    </ActionButton>
                  ) : (
                    <ActionButton disabled={prepare.isPending} onClick={() => void startInstagramConnect()}>
                      {prepare.isPending
                        ? "Opening Instagram…"
                        : needsReconnect
                          ? "Reconnect Instagram"
                          : "Connect Instagram"}
                    </ActionButton>
                  )}
                </div>
              </>
            )}
          </SurfaceCard.Content>
        </SurfaceCard>

        <SurfaceCard>
          <SurfaceCard.Header>
            <div className="w-full space-y-4 text-center">
              <div className="flex justify-center">
                {advancedLoading ? (
                  <Chip variant="soft">Loading</Chip>
                ) : advancedError ? (
                  <Chip color="danger" variant="soft">Unavailable</Chip>
                ) : advancedActive ? (
                  <Chip color="success" variant="soft">On</Chip>
                ) : advancedState === "mismatch" || advancedState === "wrong_account" ? (
                  <Chip color="danger" variant="soft">Needs attention</Chip>
                ) : advancedState === "logged_out" ||
                  advancedState === "expired" ||
                  advancedState === "challenge" ||
                  advancedState === "temporary_unknown" ||
                  advancedState === "unchecked" ? (
                  <Chip color="warning" variant="soft">Needs attention</Chip>
                ) : (
                  <Chip variant="soft">Off</Chip>
                )}
              </div>
              <div>
                <SurfaceCard.Title className="text-2xl">
                  {advancedLoading
                    ? "Loading Advanced Coaching…"
                    : advancedError
                      ? "We couldn’t load Advanced Coaching"
                      : advancedActive
                        ? "Advanced Coaching is on"
                        : advancedState === "mismatch"
                          ? "Connect the matching Instagram account"
                          : "Advanced Coaching"}
                </SurfaceCard.Title>
                <SurfaceCard.Description className="mx-auto mt-2 max-w-md leading-6">
                  {advancedLoading
                    ? "Checking the saved Advanced Coaching profile."
                    : advancedError
                      ? "Check your connection and try again."
                      : advancedActive
                        ? `Advanced Coaching is active${advancedDisplayName ? ` for @${advancedDisplayName}` : ""}, independently of your Instagram account connection.`
                        : "Advanced Coaching keeps its own saved browser profile and works independently of your Instagram account connection."}
                </SurfaceCard.Description>
              </div>
            </div>
          </SurfaceCard.Header>
          <SurfaceCard.Content className="space-y-5 text-center">
            {advancedLoading ? (
              <div className="vitreum-inset flex justify-center rounded-xl p-6" role="status">
                <LoadingIndicator message="Loading Advanced Coaching…" />
              </div>
            ) : advancedError ? (
              <ActionButton onClick={() => void advanced.refetch()}>Try again</ActionButton>
            ) : (
              <>
                {advancedDisplayName ? (
                  <div className="vitreum-inset rounded-2xl p-4">
                    <p className="text-sm text-foreground/60">Saved Advanced profile</p>
                    <p className="mt-1 text-lg font-semibold">@{advancedDisplayName}</p>
                  </div>
                ) : null}
                {advancedMessage ? (
                  <p className="vitreum-inset rounded-2xl p-4 text-sm leading-6 text-foreground/70" role="status">
                    {advancedMessage}
                  </p>
                ) : advancedActive ? (
                  <p className="text-sm leading-6 text-foreground/65">
                    Your saved Instagram session is retained until you explicitly deactivate Advanced Coaching.
                  </p>
                ) : null}
                <Link
                  className="inline-flex rounded-xl border border-white/20 bg-white/[0.06] px-4 py-2.5 text-sm font-medium text-foreground transition hover:border-white/30 hover:bg-white/[0.10] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-accent/40"
                  to="/instagram-coaching"
                >
                  {advancedActionLabel(advancedState)}
                </Link>
              </>
            )}
          </SurfaceCard.Content>
        </SurfaceCard>
      </div>
    </ProductShell>
  );
}
