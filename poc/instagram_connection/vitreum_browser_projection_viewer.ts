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

// Matches the host engine's native viewport bound.
const maxViewportDimension = 8192;
// Bounded transport reconnect backoff while the Vitreum tab is visible.
const reconnectDelaysMs = [250, 500, 1000, 2000];

let generation = 0;
let view: DOMBrowserView | null = null;
let activeConnection: { send(message: unknown): void } | null = null;
let lastControlRequestAt = 0;
let stateStatus = "";
let viewStatus = "connecting";
let controlled = false;
let requestedControlForMount = false;
let usablePainted = false;
let fitSettled = false;
let reportedPhase = "";
let lastProbeKey = "";
let hidden = document.visibilityState === "hidden";
let pageUnloading = false;
let reconnectAttempt = 0;
let reconnectTimer: number | undefined;
let sourceViewport: { width: number; height: number } | null = null;
let fitScheduled = false;
let fitRunning = false;
let fitAgain = false;
let fitNeedsReset = true;
let lastObservedUrl = "";
let lastContainerWidth = 0;
let lastContainerHeight = 0;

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

function reportReadyIfPresented() {
  if (
    stateStatus !== "ready" ||
    viewStatus !== "live" ||
    !usablePainted ||
    !fitSettled
  ) {
    return;
  }
  reconnectAttempt = 0;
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

function updateSourceViewport(state: { width?: unknown; height?: unknown }) {
  const width = typeof state.width === "number" ? state.width : 0;
  const height = typeof state.height === "number" ? state.height : 0;
  if (width > 0 && height > 0) {
    sourceViewport = { width, height };
  }
}

function requestControl() {
  if (!activeConnection || controlled || hidden || pageUnloading) return;
  const now = Date.now();
  if (now - lastControlRequestAt < 250) return;
  lastControlRequestAt = now;
  try {
    activeConnection.send({ type: "vitreum_control_request" });
  } catch {
    // The connection is closing; the next mount requests control again.
  }
}

function clearReconnectTimer() {
  if (reconnectTimer !== undefined) {
    window.clearTimeout(reconnectTimer);
    reconnectTimer = undefined;
  }
}

function scheduleReconnect() {
  if (hidden || pageUnloading || reconnectTimer !== undefined) return;
  const delay = reconnectDelaysMs[Math.min(reconnectAttempt, reconnectDelaysMs.length - 1)];
  reconnectAttempt += 1;
  reconnectTimer = window.setTimeout(() => {
    reconnectTimer = undefined;
    if (hidden || pageUnloading) return;
    mountView();
  }, delay);
}

function nextFrames(count = 2): Promise<void> {
  return new Promise(resolve => {
    let remaining = count;
    const step = () => {
      remaining -= 1;
      if (remaining <= 0) resolve();
      else requestAnimationFrame(step);
    };
    requestAnimationFrame(step);
  });
}

function isCurrent(gen: number) {
  return gen === generation && view !== null && !pageUnloading;
}

function horizontallyClipped(el: Element, win: Window, doc: Document) {
  let parent = el.parentElement;
  while (parent && parent !== doc.body && parent !== doc.documentElement) {
    const style = win.getComputedStyle(parent);
    if (
      style.overflowX === "hidden" ||
      style.overflowX === "clip" ||
      style.overflowX === "auto" ||
      style.overflowX === "scroll"
    ) {
      return true;
    }
    parent = parent.parentElement;
  }
  return false;
}

function measureReplayOverflow() {
  const surface =
    mount.querySelector(".floe-projection:not([aria-hidden])") ??
    mount.querySelector(".floe-projection");
  const frame = surface?.querySelector("iframe");
  const doc = frame?.contentDocument;
  const win = frame?.contentWindow;
  if (!doc?.documentElement || !win) return null;

  const rootEl = doc.documentElement;
  const clientWidth = rootEl.clientWidth;
  const innerWidth = win.innerWidth || clientWidth;
  if (clientWidth < 1) return null;

  let min = 0;
  let max = clientWidth;
  const elements = doc.body?.querySelectorAll("*") ?? [];
  for (const el of elements) {
    const tag = el.tagName;
    if (tag === "SCRIPT" || tag === "STYLE" || tag === "LINK" || tag === "META") continue;
    let style: CSSStyleDeclaration;
    try {
      style = win.getComputedStyle(el);
    } catch {
      continue;
    }
    if (style.display === "none" || style.visibility === "hidden") continue;
    const rect = el.getBoundingClientRect();
    if (rect.width < 1 || rect.height < 1 || rect.right <= 0) continue;
    if (rect.left >= 0 && rect.right <= clientWidth) continue;
    if (horizontallyClipped(el, win, doc)) continue;
    if (rect.left < min) min = rect.left;
    if (rect.right > max) max = rect.right;
  }

  const scrollWidth = rootEl.scrollWidth;
  if (scrollWidth > max) max = scrollWidth;
  const hasOverflow = max > clientWidth + 0.5 || min < -0.5 || scrollWidth > clientWidth + 0.5;
  return {
    hasOverflow,
    contentWidth: Math.ceil(max - min),
    scrollbar: Math.max(0, innerWidth - clientWidth),
  };
}

function scheduleFit(reset: boolean) {
  if (!view) return;
  if (reset) fitNeedsReset = true;
  if (fitScheduled) return;
  fitScheduled = true;
  requestAnimationFrame(() => {
    fitScheduled = false;
    void runFit();
  });
}

async function applyViewport(
  currentView: DOMBrowserView,
  gen: number,
  width: number,
  height: number,
) {
  if (!isCurrent(gen) || !controlled) return false;
  const accepted = await currentView.dispatch({
    kind: "viewport",
    width: Math.min(maxViewportDimension, Math.max(1, Math.round(width))),
    height: Math.min(maxViewportDimension, Math.max(1, Math.round(height))),
  });
  return accepted && isCurrent(gen);
}

async function runFit() {
  if (fitRunning) {
    fitAgain = true;
    return;
  }
  const gen = generation;
  const currentView = view;
  if (!currentView || !controlled || hidden || pageUnloading || !isCurrent(gen)) return;

  fitRunning = true;
  try {
    do {
      fitAgain = false;
      const baseWidth = Math.min(
        maxViewportDimension,
        Math.max(1, Math.round(mount.clientWidth)),
      );
      const baseHeight = Math.min(
        maxViewportDimension,
        Math.max(1, Math.round(mount.clientHeight)),
      );
      const reset = fitNeedsReset || sourceViewport === null;
      fitNeedsReset = false;

      let targetWidth = sourceViewport?.width ?? baseWidth;
      let targetHeight = sourceViewport?.height ?? baseHeight;
      if (reset) {
        targetWidth = baseWidth;
        targetHeight = baseHeight;
        if (!(await applyViewport(currentView, gen, targetWidth, targetHeight))) return;
        sourceViewport = { width: targetWidth, height: targetHeight };
        await nextFrames(2);
        if (!isCurrent(gen)) return;
      } else {
        targetWidth = Math.max(baseWidth, targetWidth);
        const proportionalHeight = Math.min(
          maxViewportDimension,
          Math.max(baseHeight, Math.ceil((baseHeight * targetWidth) / baseWidth)),
        );
        if (
          targetHeight !== proportionalHeight ||
          sourceViewport?.height !== proportionalHeight
        ) {
          targetHeight = proportionalHeight;
          if (!(await applyViewport(currentView, gen, targetWidth, targetHeight))) return;
          sourceViewport = { width: targetWidth, height: targetHeight };
          await nextFrames(2);
          if (!isCurrent(gen)) return;
        } else {
          targetHeight = proportionalHeight;
        }
      }

      for (let attempt = 0; attempt < 4; attempt += 1) {
        const overflow = measureReplayOverflow();
        if (!overflow || !overflow.hasOverflow) break;
        const neededWidth = Math.min(
          maxViewportDimension,
          Math.max(baseWidth, Math.ceil(overflow.contentWidth + overflow.scrollbar)),
        );
        if (neededWidth <= targetWidth) break;
        const neededHeight = Math.min(
          maxViewportDimension,
          Math.max(baseHeight, Math.ceil((baseHeight * neededWidth) / baseWidth)),
        );
        if (!(await applyViewport(currentView, gen, neededWidth, neededHeight))) return;
        targetWidth = neededWidth;
        targetHeight = neededHeight;
        sourceViewport = { width: targetWidth, height: targetHeight };
        await nextFrames(2);
        if (!isCurrent(gen)) return;
      }
    } while (fitAgain && isCurrent(gen));

    if (isCurrent(gen)) {
      fitSettled = true;
      reportReadyIfPresented();
    }
  } finally {
    fitRunning = false;
    if (fitAgain && isCurrent(gen)) scheduleFit(false);
  }
}

function disposeView() {
  generation += 1;
  clearReconnectTimer();
  const previous = view;
  view = null;
  activeConnection = null;
  lastControlRequestAt = 0;
  controlled = false;
  usablePainted = false;
  fitSettled = false;
  sourceViewport = null;
  fitNeedsReset = true;
  fitScheduled = false;
  fitAgain = false;
  lastObservedUrl = "";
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
  stateStatus = "";
  viewStatus = "connecting";
  requestedControlForMount = false;
  lastProbeKey = "";
  reportPhase("loading");

  const connection = webSocketConnection(socketURL.toString());
  activeConnection = connection as unknown as { send(message: unknown): void };
  const nextView = new DOMBrowserView(mount, connection, {
    mediaAssets: {
      decoderURL: new URL("/vitreum-browser-projection/assets/media-worker.js", window.location.origin).toString(),
      audioWorkletURL: new URL("/vitreum-browser-projection/assets/audio-worklet.js", window.location.origin).toString(),
    },
    onShortcut: (event, phase) => {
      if (gen !== generation || event.key !== "Escape" || phase !== "down") return false;
      sendToParent("dismiss");
      return true;
    },
    onProjection: (_target, status) => {
      if (gen !== generation) return;
      if (status === "unavailable" || status === "unsupported" || status === "empty") {
        reportPhase("error", status);
        scheduleReconnect();
      }
    },
    onControl: (active) => {
      if (gen !== generation) return;
      controlled = active;
      if (active) {
        requestedControlForMount = true;
        if (!fitSettled || fitNeedsReset) scheduleFit(fitNeedsReset);
      }
    },
    onTrace: (event) => {
      if (gen !== generation) return;
      if (event.stage === "usable_paint") {
        usablePainted = true;
        scheduleFit(false);
        reportReadyIfPresented();
      }
    },
    onState: (state) => {
      if (gen !== generation) return;
      stateStatus = typeof state?.status === "string" ? state.status : "";
      const url = typeof state?.url === "string" ? state.url : "";
      const navigated = Boolean(url) && url !== lastObservedUrl;
      if (navigated) {
        lastObservedUrl = url;
        fitNeedsReset = true;
      }
      updateSourceViewport(state);
      if (stateStatus === "error") {
        usablePainted = false;
        fitSettled = false;
        reportPhase("error", "source_error");
        scheduleReconnect();
      } else if (stateStatus === "closed") {
        usablePainted = false;
        fitSettled = false;
        reportPhase("error", "source_closed");
        if (!hidden) sendToParent("probe");
        scheduleReconnect();
      } else {
        if (stateStatus === "ready" && navigated && viewStatus === "live") {
          scheduleFit(true);
        }
        reportReadyIfPresented();
        if (stateStatus === "ready") probeSource(state);
      }
    },
    onStatus: (status: string) => {
      if (gen !== generation) return;
      viewStatus = String(status);
      if (status === "live") {
        if (!controlled && !hidden && !requestedControlForMount) {
          requestedControlForMount = true;
          requestControl();
        }
        if (stateStatus === "error" || stateStatus === "closed") {
          reportPhase("error", stateStatus === "closed" ? "source_closed" : "source_error");
          scheduleReconnect();
        } else if (!fitSettled || fitNeedsReset) {
          scheduleFit(fitNeedsReset);
        } else {
          reportReadyIfPresented();
        }
      } else if (status === "disconnected") {
        usablePainted = false;
        reportPhase("loading");
        if (!hidden) sendToParent("probe");
        scheduleReconnect();
      } else if (reportedPhase !== "ready") {
        usablePainted = false;
        reportPhase("loading");
      }
    },
  });
  view = nextView;
  nextView.setViewportMode("fit");
  scheduleFit(true);
}

window.addEventListener("focus", () => requestControl());
window.addEventListener("pointerdown", () => requestControl(), true);
window.addEventListener("keydown", () => requestControl(), true);
window.addEventListener("keydown", event => {
  if (event.key !== "Escape" || event.defaultPrevented) return;
  event.preventDefault();
  sendToParent("dismiss");
});

const resizeObserver = new ResizeObserver(() => {
  const width = Math.round(mount.clientWidth);
  const height = Math.round(mount.clientHeight);
  const widthChanged = width !== lastContainerWidth;
  if (!widthChanged && height === lastContainerHeight) return;
  lastContainerWidth = width;
  lastContainerHeight = height;
  scheduleFit(widthChanged);
});
resizeObserver.observe(mount);

document.addEventListener("visibilitychange", () => {
  if (document.visibilityState === "hidden") {
    hidden = true;
    clearReconnectTimer();
    return;
  }
  hidden = false;
  reconnectAttempt = 0;
  sendToParent("probe");
  if (pageUnloading) return;
  if (!view || viewStatus === "disconnected" || viewStatus === "connecting") {
    mountView();
  } else {
    requestControl();
    scheduleFit(fitNeedsReset);
  }
});

window.addEventListener("pageshow", () => {
  pageUnloading = false;
  hidden = document.visibilityState === "hidden";
  if (hidden) return;
  reconnectAttempt = 0;
  if (!view) mountView();
  else scheduleFit(fitNeedsReset);
});

window.addEventListener("pagehide", () => {
  pageUnloading = true;
  disposeView();
});

mountView();
