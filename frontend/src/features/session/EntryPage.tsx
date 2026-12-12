import { Navigate } from "react-router";

import { useSession } from "@/api/queries";
import { SurfaceCard } from "@/shared/SurfaceCard";

function authMessage(sessionError: unknown) {
  const code = new URLSearchParams(window.location.search).get("auth_error");

  if (code === "google_not_configured") {
    return "Google sign-in is not available yet.";
  }

  if (code === "google_denied") {
    return "Google sign-in was canceled.";
  }

  if (code) {
    return "We couldn’t sign you in with Google. Please try again.";
  }

  if (sessionError) {
    return "We couldn’t check your session. Please try again.";
  }

  return null;
}

export default function EntryPage() {
  const session = useSession();

  if (session.data?.authenticated) {
    return <Navigate replace to="/dashboard" />;
  }

  const message = authMessage(session.error);

  return (
    <main className="grid min-h-screen place-items-center px-4 py-12">
      <SurfaceCard className="w-full max-w-md">
        <SurfaceCard.Header>
          <div>
            <p className="text-sm font-semibold tracking-[0.18em] text-accent">VITREUM</p>
            <SurfaceCard.Title className="mt-4 text-2xl">Sign in to Vitreum</SurfaceCard.Title>
            <SurfaceCard.Description className="mt-2 max-w-sm">
              Continue with your Google account. Vitreum keeps your workspace, permissions, and connected accounts with your Vitreum identity.
            </SurfaceCard.Description>
          </div>
        </SurfaceCard.Header>
        <SurfaceCard.Content>
          <div className="space-y-4">
            {message ? <p className="text-sm text-danger" role="alert">{message}</p> : null}
            <a
              className="inline-flex w-full items-center justify-center rounded-xl border border-white/20 bg-white px-4 py-2.5 text-sm font-medium text-black transition hover:bg-white/90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-accent/40"
              href="/api/auth/google/start"
            >
              Continue with Google
            </a>
            <p className="text-xs leading-5 text-muted-foreground">
              Google verifies your sign-in. Your Vitreum account, tenant, session, and connected Instagram resources remain managed by Vitreum.
            </p>
          </div>
        </SurfaceCard.Content>
      </SurfaceCard>
    </main>
  );
}
