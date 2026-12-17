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
let lastProbeKey = "";

function sendToParent(type: "loading" | "ready" | "error" | "probe" | "dismiss") {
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
  } else if (phase === "ready") {
    if (failureReported || readyReported) return;
    readyReported = true;
    sendToParent("ready");
  } else {
    if (failureReported || readyReported || reportedPhase === "loading") return;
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

function reportReadyIfPresented() {
  if (
    stateStatus !== "ready" ||
    viewStatus !== "live" ||
    readyReported ||
    failureReported
  ) {
    return;
  }
  reportPhase("ready");
}

function probeSource(state: { url?: unknown; title?: unknown; status?: unknown; loading?: unknown }) {
  const key = [state.url, state.title, state.status, state.loading]
    .map(value => (typeof value === "string" || typeof value === "boolean" ? String(value) : ""))
    .join("|");
  if (!key || key === lastProbeKey) return;
  lastProbeKey = key;
  sendToParent("probe");
}

const connection = webSocketConnection(socketURL.toString());
const view = new DOMBrowserView(root, connection, {
  mediaAssets: {
    decoderURL: new URL("/vitreum-browser-projection/assets/media-worker.js", window.location.origin).toString(),
    audioWorkletURL: new URL("/vitreum-browser-projection/assets/audio-worklet.js", window.location.origin).toString(),
  },
  onShortcut: (event, phase) => {
    if (event.key !== "Escape" || phase !== "down") return false;
    sendToParent("dismiss");
    return true;
  },
  onProjection: (_target, status) => {
    if (status === "unavailable" || status === "unsupported" || status === "empty") {
      reportPhase("error", status);
    }
  },
  onState: state => {
    stateStatus = typeof state?.status === "string" ? state.status : "";
    if (stateStatus === "error") {
      reportPhase("error", "source_error");
    } else if (stateStatus === "closed") {
      reportPhase("error", "source_closed");
    } else {
      reportReadyIfPresented();
      if (stateStatus === "ready") probeSource(state);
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
    } else {
      reportPhase("loading");
    }
  },
});
view.setViewportMode("responsive");
reportPhase("loading");

window.addEventListener("keydown", event => {
  if (event.key !== "Escape" || event.defaultPrevented) return;
  event.preventDefault();
  sendToParent("dismiss");
});

window.addEventListener(
  "pagehide",
  () => {
    view.destroy();
  },
  { once: true },
);
