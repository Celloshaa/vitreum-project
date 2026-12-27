import { useState, type ReactNode } from "react";
import { Link, useNavigate } from "react-router";

import { useLogout } from "@/api/queries";

export function ProductShell({
  children,
  instagramConnected = false,
  onAssistantTone
}: {
  children: ReactNode;
  instagramConnected?: boolean;
  onAssistantTone?: () => void;
}) {
  const [open, setOpen] = useState(false);
  const logout = useLogout();
  const navigate = useNavigate();

  return (
    <div className="min-h-screen">
      <header className="relative z-50 border-b border-white/15 bg-black/30 backdrop-blur">
        <div className="mx-auto flex w-full max-w-3xl items-center justify-between px-4 py-4 sm:px-6">
          <Link className="text-sm font-semibold tracking-[0.18em] text-foreground" to="/dashboard">
            VITREUM
          </Link>
          <button
            aria-expanded={open}
            aria-label={open ? "Close menu" : "Open menu"}
            className="grid size-10 place-items-center rounded-xl border border-white/20 bg-white/[0.06] text-foreground transition hover:border-white/30 hover:bg-white/[0.10] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-accent/40"
            onClick={() => setOpen((value) => !value)}
            type="button"
          >
            <span aria-hidden="true" className="space-y-1.5">
              <span className="block h-0.5 w-5 rounded-full bg-current" />
              <span className="block h-0.5 w-5 rounded-full bg-current" />
              <span className="block h-0.5 w-5 rounded-full bg-current" />
            </span>
          </button>
        </div>
        {open ? (
          <nav
            aria-label="Account menu"
            className="absolute right-4 top-[4.5rem] z-50 w-64 rounded-2xl border border-white/20 bg-surface/98 p-2 shadow-2xl backdrop-blur sm:right-6"
          >
            <Link
              className="block rounded-xl px-3 py-3 text-sm font-medium hover:bg-white/[0.06]"
              onClick={() => setOpen(false)}
              to="/dashboard"
            >
              Instagram account
            </Link>
            <Link
              className="block rounded-xl px-3 py-3 text-sm font-medium hover:bg-white/[0.06]"
              onClick={() => setOpen(false)}
              to="/business-memory"
            >
              Business Memory
            </Link>
            <Link
              className="block rounded-xl px-3 py-3 text-sm font-medium hover:bg-white/[0.06]"
              onClick={() => setOpen(false)}
              to="/calendar"
            >
              Calendar
            </Link>
            <Link
              className="block rounded-xl px-3 py-3 text-sm font-medium hover:bg-white/[0.06]"
              onClick={() => setOpen(false)}
              to="/handoffs"
            >
              Handoffs
            </Link>
            <Link
              className="block rounded-xl px-3 py-3 text-sm font-medium hover:bg-white/[0.06]"
              onClick={() => setOpen(false)}
              to="/instagram-coaching"
            >
              Advanced Coaching
            </Link>
            {instagramConnected ? (
              <>
                <Link
                  className="block rounded-xl px-3 py-3 text-sm font-medium hover:bg-white/[0.06]"
                  onClick={() => setOpen(false)}
                  to="/instagram/posts"
                >
                  Instagram publishing
                </Link>
                <Link
                  className="block rounded-xl px-3 py-3 text-sm font-medium hover:bg-white/[0.06]"
                  onClick={() => setOpen(false)}
                  to="/instagram/inbox"
                >
                  Instagram inbox
                </Link>
              </>
            ) : null}
            {onAssistantTone ? (
              <button
                className="block w-full rounded-xl px-3 py-3 text-left text-sm font-medium text-foreground hover:bg-white/[0.06]"
                onClick={() => {
                  setOpen(false);
                  onAssistantTone();
                }}
                type="button"
              >
                Assistant tone
              </button>
            ) : null}
            <button
              className="block w-full rounded-xl px-3 py-3 text-left text-sm text-foreground/65 hover:bg-white/[0.06] hover:text-foreground"
              disabled={logout.isPending}
              onClick={() => {
                void logout.mutateAsync().then(() => navigate("/", { replace: true }));
              }}
              type="button"
            >
              {logout.isPending ? "Signing out…" : "Sign out of Vitreum"}
            </button>
          </nav>
        ) : null}
      </header>
      <main className="mx-auto w-full max-w-3xl px-4 py-8 sm:px-6 lg:py-12">{children}</main>
    </div>
  );
}
