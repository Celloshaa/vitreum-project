import { api } from "./client";
import { requireData } from "./requireData";

export function getVitreumBrowserStatus() {
  return requireData(
    api.GET("/api/social/vitreum-browser/viewer/status"),
    "Instagram status could not be loaded."
  );
}

export function startVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/start"),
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
