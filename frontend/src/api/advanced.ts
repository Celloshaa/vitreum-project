import type { components } from "./generated/schema";

import { api } from "./client";
import { requireData } from "./requireData";

export type AdvancedViewerInput =
  components["schemas"]["Vitreum.Social.AdvancedViewerInput"];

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

export function sendAdvancedViewerInput(input: AdvancedViewerInput) {
  return requireData(
    api.POST("/api/social/advanced/viewer/input", { body: input }),
    "The server returned an empty Advanced viewer input result."
  );
}

export function advancedViewerStreamUrl() {
  return "/api/social/advanced/viewer/stream";
}
