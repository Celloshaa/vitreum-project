import crypto from "node:crypto";
import http from "node:http";
import { URL } from "node:url";

import { BrowserSession, MediaSender, NativeMediaBridge, PlaywrightSourceBrowser, StandaloneSourceDirectory } from "@floegence/floebrowser";
import { MAX_COMMAND_BYTES } from "@floegence/floebrowser/protocol";
import { chromium } from "playwright";
import { WebSocket, WebSocketServer } from "ws";

const host = (process.env.VITREUM_PROJECTION_HOST ?? "127.0.0.1").trim();
const port = Number.parseInt(process.env.VITREUM_PROJECTION_PORT ?? "1812", 10);
const secret = (process.env.VITREUM_BROWSER_BRIDGE_SECRET ?? "").trim();
const assetRoot = (process.env.VITREUM_PROJECTION_ASSET_ROOT ?? "").trim();
const publicOrigin = (process.env.VITREUM_PUBLIC_ORIGIN ?? "https://vitreum-dev.7x0.ir").trim();
const authUrl = (
  process.env.VITREUM_PROJECTION_AUTH_URL ??
  "http://127.0.0.1:5055/api/social/vitreum-browser/viewer/projection-access"
).trim();
const authTimeoutMs = parsePositiveIntegerEnv("VITREUM_PROJECTION_AUTH_TIMEOUT_MS", 3000);
const authRevalidationMs = parsePositiveIntegerEnv("VITREUM_PROJECTION_AUTH_REVALIDATION_MS", 5000);
const heartbeatMs = parsePositiveIntegerEnv("VITREUM_PROJECTION_HEARTBEAT_MS", 30000);
const bridgeBaseUrl = (
  process.env.VITREUM_BROWSER_BRIDGE_BASE_URL ??
  "http://127.0.0.1:1811"
).trim();
const bridgeNotifyTimeoutMs = parsePositiveIntegerEnv(
  "VITREUM_PROJECTION_BRIDGE_NOTIFY_TIMEOUT_MS",
  2000,
);
const bridgeNotifyBackoffMs = parsePositiveIntegerEnv(
  "VITREUM_PROJECTION_BRIDGE_NOTIFY_BACKOFF_MS",
  100,
);
const bridgeNotifyMaxBackoffMs = parsePositiveIntegerEnv(
  "VITREUM_PROJECTION_BRIDGE_NOTIFY_MAX_BACKOFF_MS",
  2000,
);

function parsePositiveIntegerEnv(name, fallback) {
  const raw = (process.env[name] ?? String(fallback)).trim();
  if (!/^[1-9][0-9]*$/.test(raw)) {
    throw new Error(`${name} must be a positive integer`);
  }
  const value = Number(raw);
  if (!Number.isSafeInteger(value)) {
    throw new Error(`${name} must be a positive integer`);
  }
  return value;
}

const parsedAuthUrl = new URL(authUrl);
if (
  (parsedAuthUrl.protocol !== "http:" && parsedAuthUrl.protocol !== "https:") ||
  !["127.0.0.1", "::1", "localhost"].includes(parsedAuthUrl.hostname.replace(/^\[|\]$/g, "")) ||
  parsedAuthUrl.username ||
  parsedAuthUrl.password
) {
  throw new Error("VITREUM_PROJECTION_AUTH_URL must be a loopback HTTP(S) URL without credentials");
}

const parsedBridgeBaseUrl = new URL(bridgeBaseUrl);
if (
  (parsedBridgeBaseUrl.protocol !== "http:" && parsedBridgeBaseUrl.protocol !== "https:") ||
  !["127.0.0.1", "::1", "localhost"].includes(parsedBridgeBaseUrl.hostname.replace(/^\[|\]$/g, "")) ||
  parsedBridgeBaseUrl.username ||
  parsedBridgeBaseUrl.password
) {
  throw new Error("VITREUM_BROWSER_BRIDGE_BASE_URL must be a loopback HTTP(S) URL without credentials");
}

if (host !== "127.0.0.1" && host !== "::1" && host !== "localhost") {
  throw new Error("VITREUM_PROJECTION_HOST must be loopback");
}
if (!Number.isInteger(port) || port < 1 || port > 65535) {
  throw new Error("VITREUM_PROJECTION_PORT must be a valid TCP port");
}
if (!secret) {
  throw new Error("VITREUM_BROWSER_BRIDGE_SECRET is required");
}
if (!assetRoot) {
  throw new Error("VITREUM_PROJECTION_ASSET_ROOT is required");
}

const sessions = new Map();
const wss = new WebSocketServer({ noServer: true, maxPayload: MAX_COMMAND_BYTES });
const mediaWss = new WebSocketServer({ noServer: true, perMessageDeflate: false, maxPayload: 64 });
const viewerPhases = new Set(["loading", "ready", "error"]);
const lifecycleMessageTypes = new Set(["hello", "session_access", "tabs", "projection", "state", "control", "error"]);

function logEvent(event, fields = {}) {
  const record = { ts: new Date().toISOString(), event, ...fields };
  console.log(JSON.stringify(record));
}

function elapsedMs(startedAt) {
  return Date.now() - startedAt;
}

function safeCorrelationId(value) {
  const text = typeof value === "string" ? value.trim() : "";
  return /^[A-Za-z0-9_-]{1,64}$/.test(text) ? text : crypto.randomBytes(8).toString("hex");
}

function safeErrorReason(error) {
  const message = String(error?.message ?? "");
  if (/^[A-Za-z0-9_.-]{1,64}$/.test(message)) return message;
  return String(error?.name || "error");
}

function safeProtocolDetails(message, session) {
  const details = {};
  if (typeof message.status === "string") details.status = message.status;
  if (typeof message.active === "boolean") details.active = message.active;
  if (typeof message.mode === "string") details.mode = message.mode;
  if (message.state && typeof message.state === "object") {
    if (typeof message.state.status === "string") details.stateStatus = message.state.status;
    const activeTab = typeof message.state.active === "string"
      ? message.state.active
      : typeof message.state.id === "string"
        ? message.state.id
        : null;
    if (activeTab) details.tabMatchesTarget = activeTab === session.targetId;
  }
  if (message.type === "projection" && typeof message.target === "string") {
    details.targetMatchesSession = message.target === session.targetId;
  }
  return details;
}

function sendJson(res, status, value) {
  const body = Buffer.from(JSON.stringify(value));
  res.writeHead(status, {
    "Content-Type": "application/json; charset=utf-8",
    "Content-Length": body.length,
    "Cache-Control": "no-store",
    "X-Content-Type-Options": "nosniff",
  });
  res.end(body);
}

function safeEqual(left, right) {
  const a = Buffer.from(left ?? "");
  const b = Buffer.from(right ?? "");
  return a.length === b.length && crypto.timingSafeEqual(a, b);
}

function internalAuthorized(req) {
  return safeEqual(req.headers["x-vitreum-browser-bridge-secret"], secret);
}

function safeProfileId(value) {
  const text = typeof value === "string" ? value.trim() : "";
  return /^[A-Za-z0-9._:-]{1,96}$/.test(text) ? text : null;
}

const launchModes = new Set(["mobile_second_login", "desktop"]);
const profileOrientationTypes = new Set([
  "portrait-primary",
  "portrait-secondary",
  "landscape-primary",
  "landscape-secondary",
]);
const profileArchitectures = new Set(["", "arm", "x86", "arm64", "x64"]);
const profileBitness = new Set(["", "32", "64"]);
const printableAscii = /^[\x20-\x7e]+$/;

function profileString(value, maxLength, allowEmpty = false) {
  if (typeof value !== "string" || value.length > maxLength) {
    throw new Error("device_profile_invalid");
  }
  if (!value && allowEmpty) return "";
  if (!value || !printableAscii.test(value)) {
    throw new Error("device_profile_invalid");
  }
  return value;
}

function profileSize(value) {
  if (
    !value ||
    typeof value !== "object" ||
    Array.isArray(value) ||
    Object.keys(value).some((key) => key !== "width" && key !== "height") ||
    !Number.isSafeInteger(value.width) ||
    !Number.isSafeInteger(value.height) ||
    value.width < 160 ||
    value.width > 4096 ||
    value.height < 160 ||
    value.height > 4096
  ) {
    throw new Error("device_profile_invalid");
  }
  return { width: value.width, height: value.height };
}

function profileBrandList(value) {
  if (!Array.isArray(value) || value.length === 0 || value.length > 16) {
    throw new Error("device_profile_invalid");
  }
  return value.map((entry) => {
    if (
      !entry ||
      typeof entry !== "object" ||
      Array.isArray(entry) ||
      Object.keys(entry).length !== 2 ||
      !Object.hasOwn(entry, "brand") ||
      !Object.hasOwn(entry, "version")
    ) {
      throw new Error("device_profile_invalid");
    }
    return {
      brand: profileString(entry.brand, 64),
      version: profileString(entry.version, 32),
    };
  });
}

function validateMobileDeviceProfile(value) {
  const requiredKeys = [
    "mode",
    "mobile",
    "viewport",
    "screen",
    "deviceScaleFactor",
    "screenOrientation",
    "touchPoints",
    "userAgent",
    "platform",
    "acceptLanguage",
    "userAgentMetadata",
  ];
  if (
    !value ||
    typeof value !== "object" ||
    Array.isArray(value) ||
    Object.keys(value).length !== requiredKeys.length ||
    requiredKeys.some((key) => !Object.hasOwn(value, key)) ||
    value.mode !== "mobile_second_login" ||
    value.mobile !== true
  ) {
    throw new Error("device_profile_invalid");
  }
  const viewport = profileSize(value.viewport);
  const screen = profileSize(value.screen);
  if (
    typeof value.deviceScaleFactor !== "number" ||
    !Number.isFinite(value.deviceScaleFactor) ||
    value.deviceScaleFactor < 0.5 ||
    value.deviceScaleFactor > 8
  ) {
    throw new Error("device_profile_invalid");
  }
  const orientation = value.screenOrientation;
  if (
    !orientation ||
    typeof orientation !== "object" ||
    Array.isArray(orientation) ||
    Object.keys(orientation).some((key) => key !== "type" && key !== "angle") ||
    !profileOrientationTypes.has(orientation.type) ||
    !Number.isSafeInteger(orientation.angle) ||
    orientation.angle < 0 ||
    orientation.angle > 360
  ) {
    throw new Error("device_profile_invalid");
  }
  if (
    !Number.isSafeInteger(value.touchPoints) ||
    value.touchPoints < 1 ||
    value.touchPoints > 10
  ) {
    throw new Error("device_profile_invalid");
  }
  const userAgent = profileString(value.userAgent, 512);
  if (!/Chrome\/[0-9.]+ Mobile Safari\//.test(userAgent)) {
    throw new Error("device_profile_invalid");
  }
  const platform = profileString(value.platform, 64);
  const acceptLanguage = profileString(value.acceptLanguage, 128);
  const metadata = value.userAgentMetadata;
  const metadataKeys = [
    "brands",
    "fullVersionList",
    "mobile",
    "platform",
    "platformVersion",
    "architecture",
    "bitness",
    "model",
    "wow64",
  ];
  if (
    !metadata ||
    typeof metadata !== "object" ||
    Array.isArray(metadata) ||
    Object.keys(metadata).length !== metadataKeys.length ||
    metadataKeys.some((key) => !Object.hasOwn(metadata, key)) ||
    metadata.mobile !== true ||
    metadata.platform !== "Android" ||
    metadata.wow64 !== false ||
    typeof metadata.platformVersion !== "string" ||
    !/^[0-9]{1,3}(\.[0-9]{1,3}){0,3}$/.test(metadata.platformVersion) ||
    !profileArchitectures.has(metadata.architecture) ||
    !profileBitness.has(metadata.bitness)
  ) {
    throw new Error("device_profile_invalid");
  }
  return {
    mode: "mobile_second_login",
    mobile: true,
    viewport,
    screen,
    deviceScaleFactor: value.deviceScaleFactor,
    screenOrientation: { type: orientation.type, angle: orientation.angle },
    touchPoints: value.touchPoints,
    userAgent,
    platform,
    acceptLanguage,
    userAgentMetadata: {
      brands: profileBrandList(metadata.brands),
      fullVersionList: profileBrandList(metadata.fullVersionList),
      mobile: true,
      platform: "Android",
      platformVersion: metadata.platformVersion,
      architecture: metadata.architecture,
      bitness: metadata.bitness,
      model: profileString(metadata.model, 64),
      wow64: false,
    },
  };
}

function resolveLaunchConfiguration(mode, deviceProfile) {
  if (typeof mode !== "string" || !launchModes.has(mode)) {
    throw new Error("mode_invalid");
  }
  if (mode === "desktop") {
    if (deviceProfile !== undefined && deviceProfile !== null) {
      throw new Error("device_profile_invalid");
    }
    return {
      mode,
      deviceProfile: {
        mobile: false,
        viewport: { width: 1280, height: 800 },
        screen: { width: 1280, height: 800 },
        deviceScaleFactor: 1,
        touchPoints: 0,
      },
    };
  }
  return { mode, deviceProfile: validateMobileDeviceProfile(deviceProfile) };
}

function activeViewerCount(session) {
  let count = 0;
  for (const viewer of session.viewers.values()) {
    if (!viewer.closed) count += 1;
  }
  return count;
}

function abortableDelay(ms, signal) {
  return new Promise((resolve) => {
    let timer;
    const finish = () => {
      clearTimeout(timer);
      signal.removeEventListener("abort", finish);
      resolve();
    };
    timer = setTimeout(finish, ms);
    signal.addEventListener("abort", finish, { once: true });
    if (signal.aborted) finish();
  });
}

async function sendBridgeViewerState(session, revision, viewerCount) {
  const target = new URL(
    `v1/browser/${encodeURIComponent(session.profileId)}/viewer-state`,
    `${parsedBridgeBaseUrl.href.replace(/\/$/, "")}/`,
  );
  const presence = session.presence;
  const signal = AbortSignal.any([
    presence.abort.signal,
    AbortSignal.timeout(bridgeNotifyTimeoutMs),
  ]);
  let response;
  try {
    response = await fetch(target, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "X-Vitreum-Browser-Bridge-Secret": secret,
      },
      body: JSON.stringify({
        viewerCount,
        revision,
        epoch: presence.epoch,
        projectionPath: session.projectionPath,
      }),
      redirect: "error",
      signal,
    });
  } catch (error) {
    if (presence.abort.signal.aborted) return { cancelled: true };
    throw error;
  }
  let payload = null;
  try {
    payload = await response.json();
  } catch {
    payload = null;
  }
  if (response.status === 409) {
    return {
      stale: true,
      reason: typeof payload?.detail?.code === "string" ? payload.detail.code : "conflict",
    };
  }
  if (!response.ok) {
    throw new Error(`bridge_notify_http_${response.status}`);
  }
  if (
    !payload ||
    payload.applied !== true ||
    payload.revision !== revision ||
    payload.epoch !== presence.epoch ||
    payload.viewerCount !== viewerCount
  ) {
    throw new Error("bridge_ack_invalid");
  }
  return {
    ok: true,
    active: payload.active !== false,
    timerActive: payload.timerActive === true,
  };
}

async function flushBridgeViewerState(session) {
  const presence = session.presence;
  while (
    !session.closing &&
    !presence.abort.signal.aborted &&
    presence.acknowledgedRevision < presence.revision
  ) {
    const revision = presence.revision;
    const viewerCount = presence.desiredCount;
    while (
      !session.closing &&
      !presence.abort.signal.aborted &&
      presence.revision === revision
    ) {
      try {
        const result = await sendBridgeViewerState(session, revision, viewerCount);
        if (result.cancelled) return;
        presence.retryAttempt = 0;
        presence.failed = false;
        if (result.stale) {
          logEvent("projection.viewer.state_rejected", {
            correlationId: session.correlationId,
            revision,
            viewerCount,
            reason: result.reason,
          });
          if (result.reason === "conflicting_viewer_state") {
            presence.acknowledgedRevision = Math.max(presence.acknowledgedRevision, revision);
            if (presence.revision <= revision) presence.revision = revision + 1;
            presence.desiredCount = activeViewerCount(session);
            break;
          }
          await closeSession(session, "viewer_state_rejected");
          return;
        }
        presence.acknowledgedRevision = Math.max(presence.acknowledgedRevision, revision);
        logEvent("projection.viewer.state_notified", {
          correlationId: session.correlationId,
          revision,
          viewerCount,
          active: result.active,
          timerActive: result.timerActive,
        });
        if (!result.active) {
          await closeSession(session, "bridge_inactive");
          return;
        }
        break;
      } catch (error) {
        if (session.closing || presence.abort.signal.aborted) return;
        if (presence.revision !== revision) break;
        const failedAttempt = presence.retryAttempt;
        presence.retryAttempt += 1;
        if (!presence.failed) {
          presence.failed = true;
          logEvent("projection.viewer.state_notify_failed", {
            correlationId: session.correlationId,
            revision,
            viewerCount,
            attempt: failedAttempt,
            reason: safeErrorReason(error),
          });
        }
        const delay = Math.min(
          bridgeNotifyMaxBackoffMs,
          bridgeNotifyBackoffMs * 2 ** Math.min(failedAttempt, 8),
        );
        await abortableDelay(delay, presence.abort.signal);
      }
    }
  }
}

function ensureBridgeViewerStateLoop(session) {
  const presence = session.presence;
  if (presence.loop || session.closing || presence.abort.signal.aborted) return;
  presence.loop = flushBridgeViewerState(session)
    .catch((error) => {
      logEvent("projection.viewer.state_sync_failed", {
        correlationId: session.correlationId,
        reason: safeErrorReason(error),
      });
    })
    .finally(() => {
      presence.loop = null;
      if (
        !session.closing &&
        !presence.abort.signal.aborted &&
        presence.acknowledgedRevision < presence.revision
      ) {
        ensureBridgeViewerStateLoop(session);
      }
    });
}

function updateBridgeViewerState(session) {
  if (!session.profileId || session.closing) return;
  const presence = session.presence;
  const desiredCount = activeViewerCount(session);
  if (
    presence.acknowledgedRevision === presence.revision &&
    !presence.failed &&
    !presence.loop &&
    presence.desiredCount === desiredCount
  ) {
    return;
  }
  presence.desiredCount = desiredCount;
  presence.revision += 1;
  presence.retryAttempt = 0;
  ensureBridgeViewerStateLoop(session);
}

function tokenFromPath(pathname) {
  const match = pathname.match(/^\/vitreum-browser-projection\/([A-Za-z0-9_-]{32,128})(?:\/|$)/);
  return match?.[1] ?? null;
}

function sessionForPath(pathname) {
  const token = tokenFromPath(pathname);
  return token ? sessions.get(token) ?? null : null;
}

async function authorizeViewer(req, path) {
  try {
    const response = await fetch(authUrl, {
      headers: {
        Cookie: req.headers.cookie ?? "",
        "X-Vitreum-Projection-Path": path,
      },
      redirect: "error",
      signal: AbortSignal.timeout(authTimeoutMs),
    });
    return response.status === 204;
  } catch {
    return false;
  }
}

function publicHeaders(contentType) {
  return {
    "Content-Type": contentType,
    "Cache-Control": "no-store, private, max-age=0",
  };
}

async function readJson(req, maxBytes = 8192) {
  const chunks = [];
  let length = 0;
  for await (const chunk of req) {
    length += chunk.length;
    if (length > maxBytes) {
      throw new Error("request_too_large");
    }
    chunks.push(chunk);
  }
  return JSON.parse(Buffer.concat(chunks).toString("utf8") || "{}");
}

async function choosePage(browser, targetId) {
  const pages = browser.contexts().flatMap((context) => context.pages());
  for (const page of pages) {
    const probe = await page.context().newCDPSession(page);
    try {
      const result = await probe.send("Target.getTargetInfo");
      if (String(result?.targetInfo?.targetId ?? "") === targetId) {
        return page;
      }
    } finally {
      await probe.detach().catch(() => {});
    }
  }
  throw new Error("source_target_missing");
}

function viewerIsOpen(viewer) {
  return Boolean(viewer && !viewer.closed && viewer.socket.readyState === WebSocket.OPEN);
}

function viewerAuthorize(session, viewer) {
  return () =>
    !session.closing &&
    session.viewers.get(viewer.id) === viewer &&
    viewerIsOpen(viewer);
}

function enqueueControl(session, task) {
  session.controlChain = session.controlChain.then(async () => {
    try {
      await task();
    } catch (error) {
      logEvent("projection.viewer.control_failed", {
        correlationId: session.correlationId,
        reason: safeErrorReason(error),
      });
    }
  });
  return session.controlChain;
}

function viewerReadyForControl(session, viewer) {
  return (
    !session.closing &&
    viewerIsOpen(viewer) &&
    session.viewers.get(viewer.id) === viewer &&
    Boolean(viewer.connection)
  );
}

function selectHandoffViewer(session) {
  return [...session.viewers.values()]
    .reverse()
    .find(viewer => viewerReadyForControl(session, viewer));
}

async function releaseControllerInChain(session) {
  const controllerId = session.controllerViewerId;
  if (!controllerId) return;
  const controller = session.viewers.get(controllerId);
  session.controllerViewerId = undefined;
  if (!controller?.connection) return;
  const release = controller.connection.releaseControl().catch(() => {});
  controller.releaseControl = release;
  await release;
  if (controller.releaseControl === release) controller.releaseControl = undefined;
}

async function acquireControlInChain(session, viewer) {
  if (!viewerReadyForControl(session, viewer) || session.controllerViewerId === viewer.id) {
    return false;
  }
  if (session.controllerViewerId) await releaseControllerInChain(session);
  if (!viewerReadyForControl(session, viewer)) return false;
  let granted = false;
  try {
    granted = await viewer.connection.acquireControl(viewerAuthorize(session, viewer), () => true);
  } catch (error) {
    logEvent("projection.viewer.control_failed", {
      correlationId: session.correlationId,
      reason: safeErrorReason(error),
    });
    return false;
  }
  if (!granted) {
    logEvent("projection.viewer.control_unavailable", {
      correlationId: session.correlationId,
    });
    return false;
  }
  if (!viewerReadyForControl(session, viewer)) {
    await viewer.connection.releaseControl().catch(() => {});
    return false;
  }
  session.controllerViewerId = viewer.id;
  logEvent("projection.viewer.control_granted", {
    correlationId: session.correlationId,
  });
  return true;
}

function requestViewerControl(session, viewer) {
  viewer.controlRequested = false;
  return enqueueControl(session, async () => {
    if (session.closing || !viewerReadyForControl(session, viewer)) return;
    if (session.controllerViewerId === viewer.id) return;
    const granted = await acquireControlInChain(session, viewer);
    if (!granted && !session.controllerViewerId && !session.closing) {
      const next = selectHandoffViewer(session);
      if (next) await acquireControlInChain(session, next);
    }
  });
}

async function closeViewer(session, viewer, code = 1000, reason = "projection_closed") {
  if (!viewer || viewer.closingPromise) return viewer.closingPromise ?? Promise.resolve();
  viewer.closed = true;
  clearTimeout(viewer.revalidationTimer);
  viewer.revalidationTimer = undefined;
  viewer.pending.length = 0;
  const removed = session.viewers.get(viewer.id) === viewer;
  session.mediaTokens.delete(viewer.mediaToken);
  try {
    viewer.sender?.close();
  } catch {
    // The media sender may already be closed.
  }
  viewer.sender = undefined;
  const mediaSocket = viewer.mediaSocket;
  viewer.mediaSocket = undefined;
  if (mediaSocket && mediaSocket.readyState !== WebSocket.CLOSED) {
    mediaSocket.close(1000, "projection_closed");
  }
  if (viewer.socket.readyState === WebSocket.OPEN || viewer.socket.readyState === WebSocket.CONNECTING) {
    viewer.socket.close(code, reason);
  }
  const cleanup = enqueueControl(session, async () => {
    const wasController = session.controllerViewerId === viewer.id;
    if (wasController) session.controllerViewerId = undefined;
    const connection = viewer.connection ?? await viewer.opening?.catch(() => undefined);
    viewer.opening = undefined;
    viewer.connection = undefined;
    if (wasController && connection) {
      const release = connection.releaseControl().catch(() => {});
      viewer.releaseControl = release;
      await release;
    } else if (viewer.releaseControl) {
      await viewer.releaseControl;
    }
    viewer.releaseControl = undefined;
    await connection?.close().catch(() => {});
    session.viewers.delete(viewer.id);
    if (!session.closing) {
      if (removed) {
        logEvent("projection.viewer.closed", {
          correlationId: session.correlationId,
          code,
          viewerCount: activeViewerCount(session),
          sinceSessionStartMs: elapsedMs(session.startedAt),
        });
        updateBridgeViewerState(session);
      }
      if (wasController) {
        const next = selectHandoffViewer(session);
        if (next) await acquireControlInChain(session, next);
      }
    }
  });
  viewer.closingPromise = cleanup;
  await cleanup;
  return cleanup;
}

async function disposeProjectionResources(resources) {
  const target = resources?.cleanup ?? resources;
  if (!target || target.resourcesDisposed) return;
  target.resourcesDisposed = true;
  await Promise.resolve().then(() => target.projection?.close?.()).catch(() => {});
  await Promise.resolve().then(() => target.directory?.dispose?.()).catch(() => {});
  await Promise.resolve().then(() => target.owner?.dispose?.()).catch(() => {});
  await Promise.resolve().then(() => target.mediaBridge?.close?.()).catch(() => {});
  // Closing this attached Playwright connection leaves the runtime-owned Chrome alive.
  await Promise.resolve().then(() => target.browser?.close?.()).catch(() => {});
}

async function closeSession(session, reason = "stop") {
  if (!session || session.closing) return;
  session.closing = true;
  session.presence.abort.abort();
  sessions.delete(session.token);
  const closingStartedAt = Date.now();
  logEvent("projection.session.closing", {
    correlationId: session.correlationId,
    reason,
    sinceSessionStartMs: elapsedMs(session.startedAt),
  });

  const viewers = [...session.viewers.values()];
  await Promise.all(viewers.map(viewer => closeViewer(session, viewer, 1000, "projection_closed")));
  session.mediaTokens.clear();
  await disposeProjectionResources(session);
  logEvent("projection.session.closed", {
    correlationId: session.correlationId,
    reason,
    durationMs: elapsedMs(closingStartedAt),
    totalDurationMs: elapsedMs(session.startedAt),
  });
}

async function closeAllSessions() {
  await Promise.all([...sessions.values()].map((session) => closeSession(session, "shutdown")));
}

const projectionNavigationUrl = "https://www.instagram.com/accounts/login/";
const projectionNavigationTimeoutMs = 20000;

async function navigateProjectionSource(session, targetUrl) {
  const source = session.source;
  if (!source || typeof source.navigate !== "function") {
    throw new Error("source_unavailable");
  }
  const deadline = Date.now() + projectionNavigationTimeoutMs;
  let loaded = false;
  let resolveLoad;
  const loadPromise = new Promise((resolve) => {
    resolveLoad = resolve;
  });
  const onLoad = () => {
    loaded = true;
    resolveLoad();
  };
  source.on("load", onLoad);
  try {
    await source.navigate(targetUrl);
    if (!loaded) {
      const remaining = deadline - Date.now();
      if (remaining <= 0) throw new Error("source_load_timeout");
      let timer;
      try {
        await Promise.race([
          loadPromise,
          new Promise((_, reject) => {
            timer = setTimeout(() => reject(new Error("source_load_timeout")), remaining);
          }),
        ]);
      } finally {
        clearTimeout(timer);
      }
    }
  } finally {
    source.off("load", onLoad);
  }
}

async function startSession(debuggingPort, targetId, profileId, correlationId, mode, deviceProfile) {
  const startedAt = Date.now();
  let stage = "validate";
  const cleanup = {
    browser: undefined,
    mediaBridge: undefined,
    projection: undefined,
    directory: undefined,
    owner: undefined,
  };
  logEvent("projection.session.start", { correlationId });
  try {
    const launch = resolveLaunchConfiguration(mode, deviceProfile);
    if (!Number.isInteger(debuggingPort) || debuggingPort < 1 || debuggingPort > 65535) {
      throw new Error("debugging_port_invalid");
    }
    if (typeof targetId !== "string" || targetId.length < 1 || targetId.length > 128) {
      throw new Error("target_id_invalid");
    }
    const normalizedProfileId = safeProfileId(profileId);
    if (!normalizedProfileId) {
      throw new Error("profile_id_invalid");
    }

    stage = "cdp_connect";
    const connectStartedAt = Date.now();
    const browser = await chromium.connectOverCDP(`http://127.0.0.1:${debuggingPort}`);
    cleanup.browser = browser;
    logEvent("projection.cdp.connected", { correlationId, durationMs: elapsedMs(connectStartedAt) });

    const token = crypto.randomBytes(32).toString("base64url");
    const mediaBridge = new NativeMediaBridge();
    cleanup.mediaBridge = mediaBridge;
    const session = {
      token,
      correlationId,
      startedAt,
      firstViewerConnectedAt: null,
      targetId,
      profileId: normalizedProfileId,
      launchMode: launch.mode,
      projectionPath: `/vitreum-browser-projection/${token}`,
      browser,
      source: undefined,
      mediaBridge,
      cleanup,
      closing: false,
      viewers: new Map(),
      mediaTokens: new Map(),
      controllerViewerId: undefined,
      controlChain: Promise.resolve(),
      presence: {
        epoch: crypto.randomBytes(16).toString("hex"),
        revision: 0,
        acknowledgedRevision: 0,
        desiredCount: 0,
        retryAttempt: 0,
        failed: false,
        loop: null,
        abort: new AbortController(),
      },
    };
    stage = "target_discovery";
    const targetStartedAt = Date.now();
    const page = await choosePage(browser, targetId);
    logEvent("projection.target.selected", { correlationId, durationMs: elapsedMs(targetStartedAt) });

    stage = "projection_attach";
    const attachStartedAt = Date.now();
    const owner = new PlaywrightSourceBrowser({ deviceProfile: launch.deviceProfile });
    cleanup.owner = owner;
    session.owner = owner;
    const source = await owner.adopt(page);
    session.source = source;
    const directory = new StandaloneSourceDirectory(source);
    cleanup.directory = directory;
    session.directory = directory;
    const projection = await BrowserSession.open(directory, {
      authorize: () => !session.closing,
      mediaBridge: session.mediaBridge,
      resourceURL: (id, tab) => `${session.projectionPath}/resource/${encodeURIComponent(tab)}/${encodeURIComponent(id)}`,
    });
    cleanup.projection = projection;
    session.projection = projection;
    logEvent("projection.session.attached", { correlationId, durationMs: elapsedMs(attachStartedAt) });
    sessions.set(token, session);
    logEvent("projection.session.ready", { correlationId, durationMs: elapsedMs(startedAt) });
    return session;
  } catch (error) {
    await disposeProjectionResources(cleanup);
    logEvent("projection.session.failed", {
      correlationId,
      stage,
      reason: safeErrorReason(error),
      durationMs: elapsedMs(startedAt),
    });
    throw error;
  }
}

async function serveAsset(res, fileName, contentType) {
  const fs = await import("node:fs/promises");
  try {
    const body = await fs.readFile(`${assetRoot}/${fileName}`);
    res.writeHead(200, { ...publicHeaders(contentType), "Content-Length": body.length });
    res.end(body);
  } catch {
    sendJson(res, 404, { code: "asset_not_found" });
  }
}

function serveViewerDocument(res) {
  const body = Buffer.from(`<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover">
<title>Instagram</title>
<link rel="stylesheet" href="/vitreum-browser-projection/assets/viewer.css">
</head>
<body>
<main id="projection" aria-label="Instagram"></main>
<script type="module" src="/vitreum-browser-projection/assets/viewer.js"></script>
</body>
</html>`);
  res.writeHead(200, { ...publicHeaders("text/html; charset=utf-8"), "Content-Length": body.length });
  res.end(body);
}

async function requestHandler(req, res) {
  const url = new URL(req.url ?? "/", `http://${req.headers.host ?? "localhost"}`);

  if (url.pathname === "/health") {
    sendJson(res, 200, { ready: true });
    return;
  }

  if (url.pathname === "/internal/start" && req.method === "POST") {
    if (!internalAuthorized(req)) {
      sendJson(res, 401, { code: "unauthorized" });
      return;
    }
    try {
      const body = await readJson(req);
      const session = await startSession(
        Number(body.debuggingPort),
        String(body.targetId ?? ""),
        body.profileId,
        safeCorrelationId(body.correlationId),
        body.mode,
        body.deviceProfile
      );
      sendJson(res, 200, { projectionPath: session.projectionPath });
    } catch {
      sendJson(res, 503, { code: "projection_unavailable" });
    }
    return;
  }

  if (url.pathname === "/internal/navigate" && req.method === "POST") {
    if (!internalAuthorized(req)) {
      sendJson(res, 401, { code: "unauthorized" });
      return;
    }
    let body = {};
    try {
      body = await readJson(req);
    } catch {
      sendJson(res, 400, { code: "invalid_request" });
      return;
    }
    const projectionPath = typeof body.projectionPath === "string" ? body.projectionPath : "";
    const targetUrl = typeof body.url === "string" ? body.url : "";
    const token = tokenFromPath(projectionPath);
    const session = token ? sessions.get(token) : null;
    if (!session || session.closing || targetUrl !== projectionNavigationUrl) {
      sendJson(res, 409, { code: "navigation_rejected" });
      return;
    }
    const startedAt = Date.now();
    try {
      await navigateProjectionSource(session, targetUrl);
      logEvent("projection.navigation.completed", {
        correlationId: session.correlationId,
        destination: "instagram_login",
        durationMs: Date.now() - startedAt,
      });
      sendJson(res, 200, { navigated: true });
    } catch (error) {
      logEvent("projection.navigation.failed", {
        correlationId: session.correlationId,
        reason: safeErrorReason(error),
        durationMs: Date.now() - startedAt,
      });
      sendJson(res, 503, { code: "navigation_failed" });
    }
    return;
  }

  if (url.pathname === "/internal/stop" && req.method === "POST") {
    if (!internalAuthorized(req)) {
      sendJson(res, 401, { code: "unauthorized" });
      return;
    }
    let body = {};
    try {
      body = await readJson(req);
    } catch {
      body = {};
    }
    const projectionPath = typeof body.projectionPath === "string" ? body.projectionPath : "";
    if (projectionPath) {
      const token = tokenFromPath(projectionPath);
      const session = token ? sessions.get(token) : null;
      if (session) await closeSession(session, "stop");
      sendJson(res, 200, { stopped: Boolean(session) });
      return;
    }
    await closeAllSessions();
    sendJson(res, 200, { stopped: true });
    return;
  }

  if (url.pathname === "/vitreum-browser-projection/assets/viewer.js") {
    await serveAsset(res, "viewer.js", "text/javascript; charset=utf-8");
    return;
  }
  if (url.pathname === "/vitreum-browser-projection/assets/viewer.css") {
    await serveAsset(res, "viewer.css", "text/css; charset=utf-8");
    return;
  }
  if (url.pathname === "/vitreum-browser-projection/assets/media-worker.js") {
    await serveAsset(res, "media-worker.js", "text/javascript; charset=utf-8");
    return;
  }
  if (url.pathname === "/vitreum-browser-projection/assets/audio-worklet.js") {
    await serveAsset(res, "audio-worklet.js", "text/javascript; charset=utf-8");
    return;
  }

  const session = sessionForPath(url.pathname);
  if (!session || session.closing) {
    sendJson(res, 404, { code: "projection_not_found" });
    return;
  }

  if (!await authorizeViewer(req, url.pathname)) {
    sendJson(res, 403, { code: "unauthorized" });
    return;
  }
  if (url.pathname === session.projectionPath || url.pathname === `${session.projectionPath}/`) {
    serveViewerDocument(res);
    return;
  }

  if (url.pathname === `${session.projectionPath}/viewer-status` && req.method === "POST") {
    let body = {};
    try {
      body = await readJson(req, 1024);
    } catch {
      sendJson(res, 400, { code: "invalid_request" });
      return;
    }
    const phase = typeof body.phase === "string" && viewerPhases.has(body.phase) ? body.phase : "";
    if (!phase) {
      sendJson(res, 400, { code: "invalid_phase" });
      return;
    }
    const reason = typeof body.reason === "string" && /^[a-z0-9_-]{1,32}$/.test(body.reason)
      ? body.reason
      : undefined;
    const event = phase === "ready"
      ? "projection.viewer.ready"
      : phase === "error"
        ? "projection.viewer.failed"
        : "projection.viewer.loading";
    logEvent(event, {
      correlationId: session.correlationId,
      ...(reason ? { reason } : {}),
      sinceSessionStartMs: elapsedMs(session.startedAt),
      ...(session.firstViewerConnectedAt !== null
        ? { sinceViewerConnectedMs: Date.now() - session.firstViewerConnectedAt }
        : {}),
    });
    sendJson(res, 200, { recorded: true });
    return;
  }

  const prefix = `${session.projectionPath}/resource/`;
  if (req.method === "GET" && url.pathname.startsWith(prefix)) {
    const parts = url.pathname.slice(prefix.length).split("/");
    if (parts.length === 2) {
      const [tab, id] = parts.map(decodeURIComponent);
      let resource;
      for (const viewer of session.viewers.values()) {
        if (!viewerIsOpen(viewer) || !viewer.connection) continue;
        resource = await viewer.connection.readResource(tab, id);
        if (resource) break;
      }
      if (resource && !session.closing) {
        res.writeHead(200, {
          ...publicHeaders(resource.type),
          "Content-Length": resource.body.length,
        });
        res.end(resource.body);
        return;
      }
    }
  }

  sendJson(res, 404, { code: "not_found" });
}

const server = http.createServer((req, res) => {
  void requestHandler(req, res).catch(() => {
    if (!res.headersSent) sendJson(res, 500, { code: "projection_unavailable" });
    else res.destroy();
  });
});

server.on("upgrade", (req, socket, head) => {
  const url = new URL(req.url ?? "/", `http://${req.headers.host ?? "localhost"}`);
  const session = sessionForPath(url.pathname);
  if (!session || session.closing) {
    socket.destroy();
    return;
  }
  const controlPath = url.pathname === `${session.projectionPath}/stream` ||
    url.pathname === `${session.projectionPath}/socket`;
  const mediaPath = url.pathname === `${session.projectionPath}/media`;
  if (!controlPath && !mediaPath) {
    socket.destroy();
    return;
  }
  const origin = String(req.headers.origin ?? "");
  if (origin !== publicOrigin) {
    socket.destroy();
    return;
  }
  let mediaViewer;
  if (mediaPath) {
    const token = url.searchParams.get("token") ?? "";
    mediaViewer = session.mediaTokens.get(token);
    if (
      !mediaViewer ||
      !viewerIsOpen(mediaViewer) ||
      !mediaViewer.connection ||
      mediaViewer.mediaSocket ||
      mediaViewer.closed
    ) {
      socket.destroy();
      return;
    }
  }
  void authorizeViewer(req, session.projectionPath).then(allowed => {
    if (!allowed || session.closing || socket.destroyed) {
      socket.destroy();
      return;
    }
    if (mediaPath) {
      if (
        !mediaViewer ||
        !viewerIsOpen(mediaViewer) ||
        session.mediaTokens.get(mediaViewer.mediaToken) !== mediaViewer ||
        !mediaViewer.connection ||
        mediaViewer.mediaSocket
      ) {
        socket.destroy();
        return;
      }
      mediaWss.handleUpgrade(req, socket, head, (ws) => {
        mediaWss.emit("connection", ws, session, mediaViewer);
      });
      return;
    }
    wss.handleUpgrade(req, socket, head, (ws) => {
      wss.emit("connection", ws, req, session);
    });
  }).catch(() => socket.destroy());
});

function trackSocketLiveness(socket) {
  socket.isAlive = true;
  socket.on("pong", () => {
    socket.isAlive = true;
  });
}

const heartbeatTimer = setInterval(() => {
  for (const socket of [...wss.clients, ...mediaWss.clients]) {
    if (socket.isAlive === false) {
      socket.terminate();
      continue;
    }
    socket.isAlive = false;
    try {
      socket.ping();
    } catch {
      socket.terminate();
    }
  }
}, heartbeatMs);
heartbeatTimer.unref?.();

mediaWss.on("connection", (socket, session, viewer) => {
  if (
    session.closing ||
    !viewerIsOpen(viewer) ||
    session.mediaTokens.get(viewer.mediaToken) !== viewer ||
    !viewer.connection ||
    viewer.mediaSocket
  ) {
    logEvent("projection.media.rejected", {
      correlationId: session.correlationId,
      reason: "unavailable",
    });
    socket.close(1008, "media_unavailable");
    return;
  }
  trackSocketLiveness(socket);
  viewer.mediaSocket = socket;
  logEvent("projection.media.connected", {
    correlationId: session.correlationId,
    viewerCount: activeViewerCount(session),
    sinceSessionStartMs: elapsedMs(session.startedAt),
  });
  viewer.sender = new MediaSender((chunk) => new Promise((resolve, reject) => {
    if (socket.readyState !== WebSocket.OPEN) {
      reject(new Error("media_disconnected"));
      return;
    }
    socket.send(chunk, (error) => (error ? reject(error) : resolve()));
  }), (scope) => session.projection?.requestMediaKeyframe(scope));
  void viewer.connection.setMedia(true).catch(() => {});
  socket.on("message", (data, isBinary) => {
    const bytes = Buffer.isBuffer(data)
      ? data
      : Array.isArray(data)
        ? Buffer.concat(data)
        : Buffer.from(data);
    if (!isBinary || bytes.length !== 8 || !viewer.sender?.acknowledge(Number(bytes.readBigUInt64BE()))) {
      socket.close(1008, "invalid_media_credit");
    }
  });
  socket.on("error", () => socket.close());
  socket.once("close", () => {
    viewer.sender?.close();
    viewer.sender = undefined;
    if (viewer.mediaSocket === socket) viewer.mediaSocket = undefined;
    if (!viewer.closed) {
      void viewer.connection?.setMedia(false).catch(() => {});
    }
    logEvent("projection.media.closed", {
      correlationId: session.correlationId,
      viewerCount: activeViewerCount(session),
    });
  });
});

wss.on("connection", async (socket, req, session) => {
  if (session.closing) {
    socket.close(1008, "projection_closed");
    return;
  }
  trackSocketLiveness(socket);
  const socketOpenedAt = Date.now();
  const viewer = {
    id: crypto.randomBytes(8).toString("hex"),
    socket,
    mediaToken: crypto.randomBytes(32).toString("base64url"),
    uploadToken: crypto.randomBytes(32).toString("base64url"),
    opening: undefined,
    connection: undefined,
    mediaSocket: undefined,
    sender: undefined,
    pending: [],
    closed: false,
    releaseControl: undefined,
    revalidationTimer: undefined,
  };
  session.viewers.set(viewer.id, viewer);
  session.mediaTokens.set(viewer.mediaToken, viewer);
  if (session.firstViewerConnectedAt === null) session.firstViewerConnectedAt = socketOpenedAt;
  logEvent("projection.viewer.socket_open", {
    correlationId: session.correlationId,
    viewerCount: activeViewerCount(session),
    sinceSessionStartMs: elapsedMs(session.startedAt),
  });
  updateBridgeViewerState(session);

  socket.on("message", (data, isBinary) => {
    if (isBinary || session.closing || viewer.closed) {
      closeViewer(session, viewer, 1003, "invalid_message");
      return;
    }
    let message;
    try {
      message = JSON.parse(data.toString("utf8"));
    } catch {
      closeViewer(session, viewer, 1003, "invalid_message");
      return;
    }
    if (message && typeof message === "object" && !Array.isArray(message) &&
        message.type === "vitreum_control_request") {
      if (Object.keys(message).length !== 1) {
        closeViewer(session, viewer, 1003, "invalid_message");
        return;
      }
      viewer.controlRequested = true;
      if (viewer.connection) void requestViewerControl(session, viewer);
      return;
    }
    if (!viewer.connection) {
      if (viewer.pending.length >= 16) {
        closeViewer(session, viewer, 1003, "invalid_message");
        return;
      }
      viewer.pending.push(message);
      return;
    }
    void viewer.connection.receive(message).catch(() => {
      if (!viewer.closed) closeViewer(session, viewer, 1011, "projection_error");
    });
  });

  socket.on("error", () => {
    if (!viewer.closed) closeViewer(session, viewer, 1011, "viewer_error");
  });
  socket.once("close", code => {
    void closeViewer(session, viewer, code, "viewer_closed");
  });

  const scheduleRevalidation = () => {
    if (viewer.closed || socket.readyState !== WebSocket.OPEN) return;
    viewer.revalidationTimer = setTimeout(async () => {
      if (viewer.closed || socket.readyState !== WebSocket.OPEN) return;
      const allowed = await authorizeViewer(req, session.projectionPath);
      if (viewer.closed || socket.readyState !== WebSocket.OPEN) return;
      if (!allowed) {
        logEvent("projection.viewer.rejected", {
          correlationId: session.correlationId,
          reason: "unauthorized",
        });
        void closeViewer(session, viewer, 1008, "unauthorized");
        return;
      }
      scheduleRevalidation();
    }, authRevalidationMs);
  };
  scheduleRevalidation();

  const sendToViewer = (message) => {
    if (!viewerIsOpen(viewer)) return;
    if (message && lifecycleMessageTypes.has(message.type)) {
      logEvent("projection.message.outbound", {
        correlationId: session.correlationId,
        type: message.type,
        ...safeProtocolDetails(message, session),
      });
    }
    if (socket.bufferedAmount > 16 * 1024 * 1024) {
      logEvent("projection.viewer.rejected", {
        correlationId: session.correlationId,
        reason: "viewer_too_slow",
      });
      void closeViewer(session, viewer, 1013, "viewer_too_slow");
      return;
    }
    socket.send(JSON.stringify(message));
  };

  try {
    const opening = session.projection.observe(sendToViewer, {
      media: false,
      audio: false,
      restoreClosedTabs: false,
      onMediaFrame: (frame) => viewer.sender?.push(frame),
      onMediaRetired: (scope) => viewer.sender?.retire(scope.target, scope.view, scope.stream),
    });
    viewer.opening = opening;
    const connection = await opening;
    viewer.opening = undefined;
    if (viewer.closed) {
      await connection.close().catch(() => {});
      return;
    }
    if (session.closing || socket.readyState !== WebSocket.OPEN) {
      await closeViewer(session, viewer, 1000, "projection_closed");
      return;
    }
    viewer.connection = connection;
    connection.setDirectoryAuthority(viewerAuthorize(session, viewer));
    logEvent("projection.viewer.connected", {
      correlationId: session.correlationId,
      viewerCount: activeViewerCount(session),
      durationMs: elapsedMs(socketOpenedAt),
      sinceSessionStartMs: elapsedMs(session.startedAt),
    });
    socket.send(JSON.stringify({
      type: "carrier",
      mediaToken: viewer.mediaToken,
      uploadToken: viewer.uploadToken,
    }));
    logEvent("projection.message.outbound", {
      correlationId: session.correlationId,
      type: "carrier",
    });
    for (const message of viewer.pending.splice(0)) {
      void connection.receive(message).catch(() => {
        if (!viewer.closed) closeViewer(session, viewer, 1011, "projection_error");
      });
    }
    if (viewer.controlRequested || !session.controllerViewerId) {
      void requestViewerControl(session, viewer);
    }
  } catch {
    if (!viewer.closed) {
      logEvent("projection.viewer.failed", {
        correlationId: session.correlationId,
        reason: "connect_failed",
        durationMs: elapsedMs(socketOpenedAt),
      });
      await closeViewer(session, viewer, 1011, "projection_unavailable");
    }
  }
});

async function shutdown() {
  clearInterval(heartbeatTimer);
  server.close();
  await closeAllSessions();
  process.exit(0);
}

process.once("SIGTERM", () => void shutdown());
process.once("SIGINT", () => void shutdown());

server.listen(port, host);
logEvent("projection.listening", { host, port });
