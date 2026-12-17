import { DOMBrowserView, webSocketConnection } from "@floegence/floebrowser/viewer";
import "@floegence/floebrowser/viewer.css";
import "./vitreum_browser_projection_viewer.css";

const root = document.querySelector<HTMLElement>("#projection");
if (!root) {
  throw new Error("projection mount is missing");
}

const basePath = window.location.pathname.replace(/\/$/, "");
const socketURL = new URL(`${basePath}/stream`, window.location.origin);
socketURL.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";

let stateStatus = "";
let viewStatus = "connecting";
let reportedPhase = "";
let readyReported = false;
let failureReported = false;

function sendToParent(type: "loading" | "ready" | "error") {
  try {
    window.parent.postMessage({ source: "vitreum-projection", type }, window.location.origin);
  } catch {
    // The parent may already be gone during close.
  }
}

function reportPhase(phase: "loading" | "ready" | "error", reason?: string) {
  if (phase === "error") {
    if (failureReported) return;
    failureReported = true;
    sendToParent("error");
  } else if (failureReported || phase === reportedPhase) {
    return;
  }
  if (phase === "ready" && !readyReported) {
    readyReported = true;
    sendToParent("ready");
  } else if (phase === "loading" && !readyReported) {
    sendToParent("loading");
  }
  reportedPhase = phase;
  const payload: { phase: string; reason?: string } = { phase };
  if (reason) payload.reason = reason;
  void fetch(`${basePath}/viewer-status`, {
    method: "POST",
    credentials: "same-origin",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload),
    keepalive: true,
  }).catch(() => {});
}

function presentedSurfaceIsReady(): boolean {
  const surface = root?.querySelector<HTMLElement>(".floe-projection");
  const pageError = root?.querySelector<HTMLElement>(".floe-page-error");
  return Boolean(
    surface &&
      !surface.inert &&
      surface.style.visibility !== "hidden" &&
      surface.style.opacity !== "0" &&
      surface.childElementCount > 0 &&
      pageError?.hidden !== false
  );
}

function reportReadyIfPresented() {
  if (
    stateStatus !== "ready" ||
    viewStatus !== "live" ||
    readyReported ||
    failureReported ||
    !presentedSurfaceIsReady()
  ) {
    return;
  }
  reportPhase("ready");
}

const connection = webSocketConnection(socketURL.toString());
const view = new DOMBrowserView(root, connection, {
  mediaAssets: {
    decoderURL: new URL("/vitreum-browser-projection/assets/media-worker.js", window.location.origin).toString(),
    audioWorkletURL: new URL("/vitreum-browser-projection/assets/audio-worklet.js", window.location.origin).toString(),
  },
  onState: state => {
    stateStatus = typeof state?.status === "string" ? state.status : "";
    if (stateStatus === "error") {
      reportPhase("error", "source_error");
    } else if (stateStatus === "closed") {
      reportPhase("error", "source_closed");
    } else {
      reportReadyIfPresented();
    }
  },
  onStatus: (status, reason) => {
    viewStatus = String(status);
    if (status === "live") {
      if (stateStatus === "error" || stateStatus === "closed") {
        reportPhase("error", stateStatus === "closed" ? "source_closed" : "source_error");
      } else {
        reportReadyIfPresented();
      }
    } else if (status === "disconnected") {
      reportPhase("error", typeof reason === "string" ? reason : "disconnected");
    } else if (status === "loading" || status === "unavailable") {
      reportPhase("error", String(status));
    } else {
      reportPhase("loading");
    }
  },
});
view.setViewportMode("responsive");
reportPhase("loading");

window.addEventListener(
  "pagehide",
  () => {
    view.destroy();
  },
  { once: true },
);
