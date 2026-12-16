import { useState } from "react";
import { Chip } from "@heroui/react";
import { SurfaceCard } from "@/shared/SurfaceCard";

import { AppError } from "@/api/errors";
import {
  useDisconnectInstagram,
  useInstagramStatus,
  usePrepareInstagramConnect,
  useSession
} from "@/api/queries";
import { signedInGate } from "@/features/session/routeState";
import { readInstagramStatusState, readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingScreen } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { InstagramAccountHealth } from "@/features/instagram/InstagramAccountHealth";
import { InstagramMetrics } from "@/features/instagram/InstagramMetrics";
import { InstagramProfileLookup } from "@/features/instagram/InstagramProfileLookup";
import { InstagramStories } from "@/features/instagram/InstagramStories";

function connectionMessage(error: unknown) {
  if (error instanceof AppError && error.code === "social.provider_billing_required") {
    return "We can’t connect another Instagram account right now. Your account wasn’t changed. Please try again when account capacity is available.";
  }

  if (error instanceof AppError) {
    return "We couldn’t start the Instagram connection. Please try again.";
  }

  return error ? "We couldn’t update your Instagram connection. Please try again." : null;
}

export default function DashboardPage() {
  const session = useSession();
  const instagram = useInstagramStatus(Boolean(session.data?.authenticated));
  const prepare = usePrepareInstagramConnect();
  const disconnect = useDisconnectInstagram();
  const [localError, setLocalError] = useState<unknown>(null);
  const sessionState = readSessionState(session);
  const instagramState = readInstagramStatusState(instagram);

  const gate = signedInGate(sessionState);
  if (gate) return gate;

  if (instagramState === "loading") {
    return <LoadingScreen message="Loading your Instagram connection…" />;
  }

  if (instagramState === "error") {
    return (
      <ProductShell instagramConnected={false}>
        <div className="mx-auto max-w-xl">
          <SurfaceCard>
            <SurfaceCard.Header>
              <div className="space-y-3 text-center">
                <SurfaceCard.Title className="text-2xl">
                  We couldn’t load your Instagram connection
                </SurfaceCard.Title>
                <SurfaceCard.Description className="mx-auto mt-2 max-w-md leading-6">
                  Check your connection and try again.
                </SurfaceCard.Description>
              </div>
            </SurfaceCard.Header>
            <SurfaceCard.Content className="text-center">
              <ActionButton onClick={() => void instagram.refetch()}>Try again</ActionButton>
            </SurfaceCard.Content>
          </SurfaceCard>
        </div>
      </ProductShell>
    );
  }

  const connected = instagramState === "connected";
  const needsReconnect = instagramState === "needs_reconnect";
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

  return (
    <ProductShell instagramConnected={connected}>
      <div className="mx-auto max-w-xl">
        <SurfaceCard>
          <SurfaceCard.Header>
            <div className="w-full space-y-4 text-center">
              <div className="flex justify-center">
                {connected ? (
                  <Chip color="success" variant="soft">Connected</Chip>
                ) : needsReconnect ? (
                  <Chip color="warning" variant="soft">Reconnect needed</Chip>
                ) : (
                  <Chip variant="soft">Get started</Chip>
                )}
              </div>
              <div>
                <SurfaceCard.Title className="text-2xl">
                  {connected
                    ? "Instagram is connected"
                    : needsReconnect
                      ? "Reconnect your Instagram account"
                      : "Connect your Instagram account"}
                </SurfaceCard.Title>
                <SurfaceCard.Description className="mx-auto mt-2 max-w-md leading-6">
                  {connected
                    ? "Your Instagram account is ready to use with Vitreum."
                    : "Connect the Instagram account you want to use with Vitreum. You’ll review and approve access on Instagram."}
                </SurfaceCard.Description>
              </div>
            </div>
          </SurfaceCard.Header>
          <SurfaceCard.Content className="space-y-6 text-center">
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

            {connected ? (
              <p className="text-sm leading-6 text-foreground/65">
                Open the menu when you’re ready to activate Advanced Interaction for this account.
              </p>
            ) : null}

            {errorMessage ? <p className="text-sm text-danger" role="alert">{errorMessage}</p> : null}

            <div className="flex flex-col justify-center gap-3 sm:flex-row">
              {connected ? (
                <ActionButton
                  quiet
                  disabled={disconnect.isPending}
                  onClick={() => void handleDisconnect()}
                >
                  {disconnect.isPending ? "Disconnecting…" : "Disconnect account"}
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
          </SurfaceCard.Content>
        </SurfaceCard>
      </div>
    </ProductShell>
  );
}
