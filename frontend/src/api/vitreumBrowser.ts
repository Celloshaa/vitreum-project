import { api } from "./client";
import { requireData } from "./requireData";

export function getVitreumBrowserStatus() {
  return requireData(
    api.GET("/api/social/vitreum-browser/viewer/status"),
    "Instagram status could not be loaded."
  );
}

const maxViewportDimension = 8192;

function currentViewport() {
  const width = Math.round(window.visualViewport?.width ?? window.innerWidth);
  const height = Math.round(window.visualViewport?.height ?? window.innerHeight);
  return {
    width: Math.min(maxViewportDimension, Math.max(1, width)),
    height: Math.min(maxViewportDimension, Math.max(1, height))
  };
}

export function startVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/start", {
      body: currentViewport()
    }),
    "Instagram sign-in could not be started."
  );
}

export function stopVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/stop"),
    "Instagram sign-in could not be closed."
  );
}

export function disconnectVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/disconnect"),
    "Advanced Coaching could not be deactivated."
  );
}

export type VitreumBrowserVisibility = "hidden" | "visible" | "closed";

const visibilityPath = "/api/social/vitreum-browser/viewer/visibility";

export function setVitreumBrowserVisibility(visibility: VitreumBrowserVisibility) {
  return requireData(
    api.POST(visibilityPath, {
      body: { visibility }
    }),
    "Instagram visibility state could not be updated."
  );
}

export function notifyVitreumBrowserVisibility(visibility: "hidden" | "closed") {
  const body = JSON.stringify({ visibility });
  try {
    if (typeof navigator !== "undefined" && typeof navigator.sendBeacon === "function") {
      if (navigator.sendBeacon(visibilityPath, new Blob([body], { type: "application/json" }))) {
        return;
      }
    }
  } catch {
    // Fall through to a keepalive request.
  }
  try {
    void fetch(visibilityPath, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body,
      keepalive: true
    }).catch(() => {});
  } catch {
    // The page is already closing.
  }
}
