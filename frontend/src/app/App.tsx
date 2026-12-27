import { lazy, Suspense } from "react";
import { BrowserRouter, Navigate, Route, Routes } from "react-router";

import { AdvancedCoachingProvider } from "@/features/advanced-coaching/AdvancedCoachingCoordinator";
import { LoadingScreen } from "@/shared/LoadingState";

const EntryPage = lazy(() => import("@/features/session/EntryPage"));
const DashboardPage = lazy(() => import("@/features/dashboard/DashboardPage"));
const InstagramCallbackPage = lazy(() => import("@/features/instagram/InstagramCallbackPage"));
const InstagramPublishingPage = lazy(() => import("@/features/instagram/InstagramPublishingPage"));
const InstagramInboxPage = lazy(() => import("@/features/instagram/InstagramInboxPage"));
const AdvancedCoachingPage = lazy(() => import("@/features/advanced-coaching/AdvancedCoachingPage"));
const BusinessMemoryPage = lazy(() => import("@/features/business-memory/BusinessMemoryPage"));
const CalendarPage = lazy(() => import("@/features/calendar/CalendarPage"));
const HandoffsPage = lazy(() => import("@/features/handoffs/HandoffsPage"));
const LegalPage = lazy(() => import("@/features/legal/LegalPage"));

function RouteFallback() {
  return <LoadingScreen />;
}

export function App() {
  return (
    <BrowserRouter>
      <AdvancedCoachingProvider>
        <Suspense fallback={<RouteFallback />}>
          <Routes>
            <Route element={<EntryPage />} path="/" />
            <Route element={<DashboardPage />} path="/dashboard" />
            <Route element={<InstagramCallbackPage />} path="/instagram/callback" />
            <Route element={<InstagramPublishingPage />} path="/instagram/posts" />
            <Route element={<InstagramInboxPage />} path="/instagram/inbox" />
            <Route element={<AdvancedCoachingPage />} path="/instagram-coaching" />
            <Route element={<BusinessMemoryPage />} path="/business-memory" />
            <Route element={<HandoffsPage />} path="/handoffs" />
            <Route element={<CalendarPage />} path="/calendar" />
            <Route element={<LegalPage />} path="/privacy" />
            <Route element={<LegalPage />} path="/terms" />
            <Route element={<Navigate replace to="/" />} path="*" />
          </Routes>
        </Suspense>
      </AdvancedCoachingProvider>
    </BrowserRouter>
  );
}
