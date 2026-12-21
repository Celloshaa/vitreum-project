import { DOMBrowserView, webSocketConnection } from "@floegence/floebrowser/viewer";
import "@floegence/floebrowser/viewer.css";
import "./vitreum_browser_projection_viewer.css";

const root = document.querySelector<HTMLElement>("#projection");
if (!root) {
  throw new Error("projection mount is missing");
}
const mount: HTMLElement = root;

const basePath = window.location.pathname.replace(/\/$/, "");
const socketURL = new URL(`${basePath}/stream`, window.location.origin);
socketURL.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";

// FloeBrowser's projection carrier has no automatic reconnect or command replay.
// A bounded transport backoff creates a fresh view; page input is never replayed.
const reconnectDelaysMs = [250, 500, 1000, 2000];

type ViewerSignals = {
  targetId: string;
  projectionStatus: string;
  projectionFault: string;
  stateStatus: string;
  viewStatus: string;
  paintedTarget: string | null;
};

type ViewerPhase = { phase: "loading" | "ready" | "error"; reason?: string };

let generation = 0;
let view: DOMBrowserView | null = null;
let activeConnection: { send(message: unknown): void } | null = null;
let controlled = false;
let pageUnloading = false;
let reportedPhase = "";
let lastProbeKey = "";
let reconnectAttempt = 0;
let reconnectTimer: number | undefined;
let signals: ViewerSignals = emptySignals();

function emptySignals(): ViewerSignals {
  return {
    targetId: "",
    projectionStatus: "loading",
    projectionFault: "",
    stateStatus: "",
    viewStatus: "connecting",
    paintedTarget: null,
  };
}

// Readiness is derived only from native FloeBrowser signals for the pinned
// 0.1.28 runtime: selected target, projection/source status, presentation
// status, and the once-per-selected-view usable_paint trace.
function derivePhase(current: ViewerSignals): ViewerPhase {
  if (current.projectionFault) {
    return { phase: "error", reason: current.projectionFault };
  }
  if (current.stateStatus === "error") {
    return { phase: "error", reason: "source_error" };
  }
  if (current.stateStatus === "closed") {
    return { phase: "error", reason: "source_closed" };
  }
  if (
    current.targetId &&
    current.projectionStatus === "ready" &&
    current.stateStatus === "ready" &&
    current.viewStatus === "live" &&
    current.paintedTarget === current.targetId
  ) {
    return { phase: "ready" };
  }
  return { phase: "loading" };
}

function sendToParent(type: "loading" | "ready" | "error" | "probe" | "dismiss") {
  try {
    window.parent.postMessage({ source: "vitreum-projection", type }, window.location.origin);
  } catch {
    // The parent may already be gone during close.
  }
}

function reportPhase(phase: "loading" | "ready" | "error", reason?: string) {
  if (reportedPhase === phase) return;
  reportedPhase = phase;
  sendToParent(phase);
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

function syncPhase(gen: number) {
  if (gen !== generation) return;
  const next = derivePhase(signals);
  if (next.phase === "ready") {
    reconnectAttempt = 0;
  }
  reportPhase(next.phase, next.reason);
}

function probeSource(state: { url?: unknown; title?: unknown; status?: unknown; loading?: unknown } | null | undefined) {
  const key = [state?.url, state?.title, state?.status, state?.loading]
    .map(value => (typeof value === "string" || typeof value === "boolean" ? String(value) : ""))
    .join("|");
  if (!key || key === lastProbeKey) return;
  lastProbeKey = key;
  sendToParent("probe");
}

function requestControl(): boolean {
  if (controlled) return true;
  if (!activeConnection || pageUnloading) return false;
  try {
    activeConnection.send({ type: "vitreum_control_request" });
    return true;
  } catch {
    // The connection is closing; a fresh mount requests control again.
    return false;
  }
}

function clearReconnectTimer() {
  if (reconnectTimer !== undefined) {
    window.clearTimeout(reconnectTimer);
    reconnectTimer = undefined;
  }
}

function scheduleReconnect(gen: number) {
  if (gen !== generation || pageUnloading || reconnectTimer !== undefined) return;
  const delay = reconnectDelaysMs[Math.min(reconnectAttempt, reconnectDelaysMs.length - 1)];
  reconnectAttempt += 1;
  reconnectTimer = window.setTimeout(() => {
    reconnectTimer = undefined;
    if (gen !== generation || pageUnloading) return;
    mountView();
  }, delay);
}

function disposeView() {
  generation += 1;
  clearReconnectTimer();
  const previous = view;
  view = null;
  activeConnection = null;
  controlled = false;
  lastProbeKey = "";
  signals = emptySignals();
  if (previous) {
    try {
      previous.destroy();
    } catch {
      // The previous view is already gone.
    }
  }
}

function mountView() {
  disposeView();
  const gen = generation;
  reportedPhase = "";
  reportPhase("loading");

  const connection = webSocketConnection(socketURL.toString());
  activeConnection = connection as unknown as { send(message: unknown): void };
  const nextView = new DOMBrowserView(mount, connection, {
    mediaAssets: {
      decoderURL: new URL("/vitreum-browser-projection/assets/media-worker.js", window.location.origin).toString(),
      audioWorkletURL: new URL("/vitreum-browser-projection/assets/audio-worklet.js", window.location.origin).toString(),
    },
    // Native preparation hook: request the single controller as explicit mount
    // intent and wait for the native control notification before exposing input.
    onPrepareView: (_target: string, abortSignal: AbortSignal) => {
      if (gen !== generation || abortSignal.aborted || pageUnloading) {
        return Promise.resolve(false);
      }
      return Promise.resolve(requestControl());
    },
    onProjection: (target: string, status: string) => {
      if (gen !== generation) return;
      if (target && target !== signals.targetId) {
        signals.targetId = target;
        signals.paintedTarget = null;
        signals.projectionStatus = "loading";
      }
      signals.projectionStatus = status;
      if (status === "unavailable" || status === "unsupported" || status === "empty") {
        signals.projectionFault = status;
        scheduleReconnect(gen);
      } else if (status === "ready") {
        signals.projectionFault = "";
      }
      syncPhase(gen);
    },
    onControl: (active: boolean) => {
      if (gen !== generation) return;
      controlled = active;
    },
    onTrace: (event: { target?: string; stage?: string }) => {
      if (gen !== generation) return;
      if (event.target && event.target !== signals.targetId) {
        signals.targetId = event.target;
        signals.paintedTarget = null;
        signals.projectionStatus = "loading";
      }
      if (event.stage === "usable_paint") {
        signals.paintedTarget = event.target || signals.targetId;
      }
      syncPhase(gen);
    },
    onState: (state: { status?: unknown } | null | undefined) => {
      if (gen !== generation) return;
      signals.stateStatus = typeof state?.status === "string" ? state.status : "";
      if (signals.stateStatus === "ready") probeSource(state);
      if (signals.stateStatus === "error" || signals.stateStatus === "closed") {
        sendToParent("probe");
        scheduleReconnect(gen);
      }
      syncPhase(gen);
    },
    onStatus: (status: string) => {
      if (gen !== generation) return;
      signals.viewStatus = String(status);
      if (status === "disconnected") {
        sendToParent("probe");
        scheduleReconnect(gen);
      }
      syncPhase(gen);
    },
  });
  view = nextView;
  // The source keeps its fixed desktop viewport. Native fit scales and
  // letterboxes the projection for every viewer without resizing the source.
  nextView.setViewportMode("fit");
}

window.addEventListener("focus", () => requestControl());
window.addEventListener("pointerdown", () => requestControl(), true);
window.addEventListener("vitreum-control-intent", () => requestControl());
window.addEventListener("keydown", () => requestControl(), true);
window.addEventListener("keydown", (event: KeyboardEvent) => {
  if (event.key !== "Escape" || event.defaultPrevented) return;
  event.preventDefault();
  event.stopPropagation();
  sendToParent("dismiss");
}, true);

window.addEventListener("pageshow", () => {
  pageUnloading = false;
  if (!view) mountView();
});
window.addEventListener("pagehide", () => {
  pageUnloading = true;
  disposeView();
});

mountView();
