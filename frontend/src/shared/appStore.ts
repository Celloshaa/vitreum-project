import { create } from "zustand";

const coachingWorkflowStorageKey = "vitreum:instagram-coaching:workflow";

type CoachingWorkflow = {
  activationPending: boolean;
  handoffReady: boolean;
  successDismissed: boolean;
  beginActivation: () => void;
  markHandoffReady: () => void;
  dismissSuccess: () => void;
  resetWorkflow: () => void;
};

type AppStore = {
  coaching: CoachingWorkflow;
};

function readActivationPending(): boolean {
  if (typeof window === "undefined") return false;
  try {
    const raw = window.sessionStorage.getItem(coachingWorkflowStorageKey);
    if (!raw) return false;
    const parsed: unknown = JSON.parse(raw);
    return (
      typeof parsed === "object" &&
      parsed !== null &&
      (parsed as { activationPending?: unknown }).activationPending === true
    );
  } catch {
    return false;
  }
}

function persistActivationPending(active: boolean): void {
  if (typeof window === "undefined") return;
  try {
    if (active) {
      window.sessionStorage.setItem(
        coachingWorkflowStorageKey,
        JSON.stringify({ activationPending: true })
      );
    } else {
      window.sessionStorage.removeItem(coachingWorkflowStorageKey);
    }
  } catch {
    // Session storage can be unavailable in restricted browser contexts.
  }
}

export const useAppStore = create<AppStore>()((set) => ({
  coaching: {
    activationPending: readActivationPending(),
    handoffReady: false,
    successDismissed: false,
    beginActivation: () => {
      persistActivationPending(true);
      set((state) => ({
        coaching: {
          ...state.coaching,
          activationPending: true,
          handoffReady: false,
          successDismissed: false
        }
      }));
    },
    markHandoffReady: () => {
      set((state) => ({
        coaching: { ...state.coaching, handoffReady: true }
      }));
    },
    dismissSuccess: () => {
      persistActivationPending(false);
      set((state) => ({
        coaching: {
          ...state.coaching,
          activationPending: false,
          handoffReady: false,
          successDismissed: true
        }
      }));
    },
    resetWorkflow: () => {
      persistActivationPending(false);
      set((state) => ({
        coaching: {
          ...state.coaching,
          activationPending: false,
          handoffReady: false,
          successDismissed: false
        }
      }));
    }
  }
}));

export const selectCoachingActivationPending = (state: AppStore) =>
  state.coaching.activationPending;
export const selectCoachingHandoffReady = (state: AppStore) =>
  state.coaching.handoffReady;
export const selectCoachingSuccessDismissed = (state: AppStore) =>
  state.coaching.successDismissed;
export const selectCoachingBeginActivation = (state: AppStore) =>
  state.coaching.beginActivation;
export const selectCoachingMarkHandoffReady = (state: AppStore) =>
  state.coaching.markHandoffReady;
export const selectCoachingDismissSuccess = (state: AppStore) =>
  state.coaching.dismissSuccess;
export const selectCoachingResetWorkflow = (state: AppStore) =>
  state.coaching.resetWorkflow;
