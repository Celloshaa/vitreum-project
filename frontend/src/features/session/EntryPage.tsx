import { Link, Navigate } from "react-router";

import { useSession } from "@/api/queries";
import { LoadingScreen } from "@/shared/LoadingState";
import { SurfaceCard } from "@/shared/SurfaceCard";

import { readSessionState } from "./sessionState";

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
  const sessionState = readSessionState(session);

  if (sessionState === "loading") {
    return <LoadingScreen />;
  }

  if (sessionState === "signed_in") {
    return <Navigate replace to="/dashboard" />;
  }

  const message = authMessage(session.error);

  return (
    <main className="mx-auto grid min-h-screen w-full max-w-6xl items-center gap-8 px-4 py-12 lg:grid-cols-[1.15fr_0.85fr] lg:px-8">
      <section className="max-w-2xl">
        <p className="text-sm font-semibold tracking-[0.18em] text-accent">VITREUM</p>
        <h1 className="mt-4 text-4xl font-semibold tracking-tight sm:text-5xl">
          A workspace for connected social and scheduling workflows.
        </h1>
        <p className="mt-5 max-w-xl text-base leading-7 text-foreground/75">
          Vitreum helps creators and teams manage connected social accounts, product workflows, and account activity from one workspace. Your Vitreum identity, tenant, permissions, and product state remain managed by Vitreum.
        </p>

        <div className="mt-7 space-y-4 text-sm leading-6 text-foreground/70">
          <p>
            <span className="font-medium text-foreground">Google Sign-In:</span>{" "}
            Google is used to authenticate your Vitreum identity. Normal sign-in requests only basic identity information and does not grant Calendar access.
          </p>
          <p>
            <span className="font-medium text-foreground">Google Calendar:</span>{" "}
            If a Calendar feature is enabled later, Vitreum will ask separately for permission to create and manage a secondary Google Calendar created specifically for Vitreum. It will not be bundled into normal sign-in.
          </p>
        </div>

        <nav aria-label="Legal" className="mt-8 flex flex-wrap gap-x-5 gap-y-2 text-sm">
          <Link className="text-accent hover:underline" to="/privacy">Privacy Policy</Link>
          <Link className="text-accent hover:underline" to="/terms">Terms of Service</Link>
        </nav>
      </section>

      <SurfaceCard className="w-full max-w-md justify-self-center lg:justify-self-end">
        <SurfaceCard.Header>
          <div>
            <SurfaceCard.Title className="text-2xl">Sign in to Vitreum</SurfaceCard.Title>
            <SurfaceCard.Description className="mt-2 max-w-sm">
              Continue with your Google account to access your Vitreum workspace.
            </SurfaceCard.Description>
          </div>
        </SurfaceCard.Header>
        <SurfaceCard.Content>
          <div className="space-y-4">
            {message ? <p className="text-sm text-danger" role="alert">{message}</p> : null}
            <a
              className="inline-flex min-h-10 w-full items-center justify-center gap-2.5 rounded-full border border-[#747775] bg-white px-3 text-[14px] font-medium leading-5 text-[#1f1f1f] transition hover:bg-[#f8fafd] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#1a73e8]/40"
              href="/api/auth/google/start"
              style={{ fontFamily: '"Google Sans", Roboto, Arial, sans-serif' }}
            >
              <svg
                aria-hidden="true"
                className="h-[18px] w-[18px] shrink-0"
                viewBox="0 0 24 24"
              >
                <path fill="#4285F4" d="M21.6 12.227c0-.638-.057-1.252-.164-1.841H12v3.481h5.404a4.62 4.62 0 0 1-2.005 3.027v2.26h3.251c1.903-1.752 3-4.335 3-7.427z" />
                <path fill="#34A853" d="M12 22c2.7 0 4.965-.896 6.62-2.426l-3.251-2.26c-.896.6-2.048.955-3.369.955-2.606 0-4.814-1.76-5.605-4.125H3.035v2.332A9.999 9.999 0 0 0 12 22z" />
                <path fill="#FBBC05" d="M6.395 14.144A6.01 6.01 0 0 1 6.082 12c0-.744.128-1.466.313-2.144V7.524H3.035A10 10 0 0 0 2 12c0 1.612.386 3.14 1.035 4.476l3.36-2.332z" />
                <path fill="#EA4335" d="M12 5.731c1.469 0 2.788.505 3.825 1.495l2.867-2.867C16.961 2.746 14.696 2 12 2a9.999 9.999 0 0 0-8.965 5.524l3.36 2.332C7.186 7.491 9.394 5.731 12 5.731z" />
              </svg>
              <span>Continue with Google</span>
            </a>
            <p className="text-xs leading-5 text-muted-foreground">
              Google verifies your sign-in. Your connected accounts and product resources remain managed by Vitreum.
            </p>
          </div>
        </SurfaceCard.Content>
      </SurfaceCard>
    </main>
  );
}
