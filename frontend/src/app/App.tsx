import { lazy, Suspense } from "react";
import { BrowserRouter, Navigate, Route, Routes } from "react-router";

const EntryPage = lazy(() => import("@/features/session/EntryPage"));
const DashboardPage = lazy(() => import("@/features/dashboard/DashboardPage"));
const InstagramCallbackPage = lazy(() => import("@/features/instagram/InstagramCallbackPage"));
const InstagramPublishingPage = lazy(() => import("@/features/instagram/InstagramPublishingPage"));
const InstagramInboxPage = lazy(() => import("@/features/instagram/InstagramInboxPage"));
const AdvancedPage = lazy(() => import("@/features/advanced/AdvancedPage"));
const OwnerPage = lazy(() => import("@/features/owner/OwnerPage"));
const LegalPage = lazy(() => import("@/features/legal/LegalPage"));

function RouteFallback() {
  return (
    <main className="grid min-h-screen place-items-center p-6 text-sm text-foreground/60">
      Loading Vitreum…
    </main>
  );
}

export function App() {
  return (
    <BrowserRouter>
      <Suspense fallback={<RouteFallback />}>
        <Routes>
          <Route element={<EntryPage />} path="/" />
          <Route element={<DashboardPage />} path="/dashboard" />
          <Route element={<InstagramCallbackPage />} path="/instagram/callback" />
          <Route element={<InstagramPublishingPage />} path="/instagram/posts" />
          <Route element={<InstagramInboxPage />} path="/instagram/inbox" />
          <Route element={<AdvancedPage />} path="/advanced" />
          <Route element={<OwnerPage />} path="/owner" />
          <Route element={<LegalPage />} path="/privacy" />
          <Route element={<LegalPage />} path="/terms" />
          <Route element={<Navigate replace to="/" />} path="*" />
        </Routes>
      </Suspense>
    </BrowserRouter>
  );
}
