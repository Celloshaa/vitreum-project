import { useState, type ReactNode } from "react";
import { Link, useNavigate } from "react-router";

import { useLogout } from "@/api/queries";

export function ProductShell({
  children,
  instagramConnected = false,
  platformOwner = false
}: {
  children: ReactNode;
  instagramConnected?: boolean;
  platformOwner?: boolean;
}) {
  const [open, setOpen] = useState(false);
  const logout = useLogout();
  const navigate = useNavigate();

  return (
    <div className="min-h-screen">
      <header className="relative z-50 border-b border-white/15 bg-black/30 backdrop-blur">
        <div className="mx-auto flex w-full max-w-6xl items-center justify-between px-4 py-4 sm:px-6">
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
              Home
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
                <Link
                  className="block rounded-xl px-3 py-3 text-sm font-medium hover:bg-white/[0.06]"
                  onClick={() => setOpen(false)}
                  to="/advanced"
                >
                  Advanced Interaction
                </Link>
              </>
            ) : null}
            {platformOwner ? (
              <Link
                className="block rounded-xl px-3 py-3 text-sm font-medium text-accent hover:bg-white/[0.06]"
                onClick={() => setOpen(false)}
                to="/owner"
              >
                Owner Console
              </Link>
            ) : null}
            <button
              className="block w-full rounded-xl px-3 py-3 text-left text-sm text-foreground/65 hover:bg-white/[0.06] hover:text-foreground"
              disabled={logout.isPending}
              onClick={() => {
                void logout.mutateAsync().then(() => navigate("/", { replace: true }));
              }}
              type="button"
            >
              {logout.isPending ? "Signing out…" : "Sign out"}
            </button>
          </nav>
        ) : null}
      </header>
      <main className="mx-auto w-full max-w-6xl px-4 py-8 sm:px-6 lg:py-12">{children}</main>
    </div>
  );
}
