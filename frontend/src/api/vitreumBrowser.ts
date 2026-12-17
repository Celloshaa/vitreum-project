import { api } from "./client";
import { requireData } from "./requireData";

export function getVitreumBrowserStatus() {
  return requireData(
    api.GET("/api/social/vitreum-browser/viewer/status"),
    "The server returned an empty Vitreum Browser status."
  );
}

export function startVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/start"),
    "The server returned an empty Vitreum Browser start result."
  );
}

export function stopVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/stop"),
    "The server returned an empty Vitreum Browser stop result."
  );
}

export function disconnectVitreumBrowser() {
  return requireData(
    api.POST("/api/social/vitreum-browser/viewer/disconnect"),
    "The server returned an empty Instagram Coaching disconnect result."
  );
}
