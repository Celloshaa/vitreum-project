import { api } from "./client";
import { requireData } from "./requireData";

export function getAdvancedViewerStatus() {
  return requireData(
    api.GET("/api/social/advanced/viewer/status"),
    "The server returned an empty Advanced viewer status."
  );
}

export function startAdvancedViewer() {
  return requireData(
    api.POST("/api/social/advanced/viewer/start"),
    "The server returned an empty Advanced viewer start result."
  );
}

export function stopAdvancedViewer() {
  return requireData(
    api.POST("/api/social/advanced/viewer/stop"),
    "The server returned an empty Advanced viewer stop result."
  );
}

export function disconnectAdvancedViewer() {
  return requireData(
    api.POST("/api/social/advanced/viewer/disconnect"),
    "The server returned an empty Instagram Coaching disconnect result."
  );
}
