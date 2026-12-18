import crypto from "node:crypto";
import http from "node:http";
import { URL } from "node:url";

import { BrowserSession, MediaSender, NativeMediaBridge } from "@floegence/floebrowser";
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
const bridgeBaseUrl = (
  process.env.VITREUM_BROWSER_BRIDGE_BASE_URL ??
  "http://127.0.0.1:1811"
).trim();
const bridgeNotifyTimeoutMs = parsePositiveIntegerEnv(
  "VITREUM_PROJECTION_BRIDGE_NOTIFY_TIMEOUT_MS",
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

function notifyBridgeViewerState(session, connected) {
  if (!session.profileId) return;
  const target = new URL(
    `v1/browser/${encodeURIComponent(session.profileId)}/viewer-state`,
    `${parsedBridgeBaseUrl.href.replace(/\/$/, "")}/`,
  );
  session.bridgeNotification = session.bridgeNotification
    .then(async () => {
      const response = await fetch(target, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "X-Vitreum-Browser-Bridge-Secret": secret,
        },
        body: JSON.stringify({ connected }),
        redirect: "error",
        signal: AbortSignal.timeout(bridgeNotifyTimeoutMs),
      });
      await response.text().catch(() => {});
      if (!response.ok) {
        throw new Error(`bridge_notify_http_${response.status}`);
      }
      logEvent("projection.viewer.state_notified", {
        correlationId: session.correlationId,
        connected,
      });
    })
    .catch(error => {
      logEvent("projection.viewer.state_notify_failed", {
        correlationId: session.correlationId,
        connected,
        reason: safeErrorReason(error),
      });
    });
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

async function readJson(req, maxBytes = 4096) {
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

async function closeSession(session, reason = "stop") {
  if (!session || session.closing) return;
  session.closing = true;
  sessions.delete(session.token);
  const closingStartedAt = Date.now();
  logEvent("projection.session.closing", {
    correlationId: session.correlationId,
    reason,
    sinceSessionStartMs: elapsedMs(session.startedAt),
  });

  session.socket?.close(1000, "projection_closed");
  session.sender?.close();
  session.mediaSocket?.close(1000, "projection_closed");
  await session.projection.close().catch(() => {});
  await session.mediaBridge?.close().catch(() => {});
  // Closing this attached Playwright connection leaves the runtime-owned Chrome alive.
  await session.browser.close().catch(() => {});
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

async function startSession(debuggingPort, targetId, profileId, correlationId, viewportWidth, viewportHeight) {
  const startedAt = Date.now();
  let stage = "validate";
  let browser;
  let mediaBridge;
  logEvent("projection.session.start", {
    correlationId,
    viewportWidth,
    viewportHeight,
  });
  try {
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
    if (!Number.isInteger(viewportWidth) || viewportWidth < 1 || viewportWidth > 8192 ||
        !Number.isInteger(viewportHeight) || viewportHeight < 1 || viewportHeight > 8192) {
      throw new Error("viewport_invalid");
    }

    stage = "cdp_connect";
    const connectStartedAt = Date.now();
    browser = await chromium.connectOverCDP(`http://127.0.0.1:${debuggingPort}`);
    logEvent("projection.cdp.connected", { correlationId, durationMs: elapsedMs(connectStartedAt) });

    const token = crypto.randomBytes(32).toString("base64url");
    mediaBridge = new NativeMediaBridge();
    const session = {
      token,
      correlationId,
      startedAt,
      viewerConnectedAt: null,
      targetId,
      profileId: normalizedProfileId,
      projectionPath: `/vitreum-browser-projection/${token}`,
      browser,
      mediaBridge,
      closing: false,
      bridgeNotification: Promise.resolve(),
    };
    stage = "target_discovery";
    const targetStartedAt = Date.now();
    const page = await choosePage(browser, targetId);
    logEvent("projection.target.selected", { correlationId, durationMs: elapsedMs(targetStartedAt) });

    stage = "projection_attach";
    const attachStartedAt = Date.now();
    session.projection = await BrowserSession.attach(page, {
      initialViewport: { width: viewportWidth, height: viewportHeight },
      authorize: () => !session.closing && session.socket?.readyState === WebSocket.OPEN,
      mediaBridge: session.mediaBridge,
      onMediaFrame: (frame) => session.sender?.push(frame),
      onMediaRetired: (scope) => session.sender?.retire(scope.target, scope.view, scope.stream),
      resourceURL: (id, tab) => `${session.projectionPath}/resource/${encodeURIComponent(tab)}/${encodeURIComponent(id)}`,
    });
    logEvent("projection.session.attached", { correlationId, durationMs: elapsedMs(attachStartedAt) });
    sessions.set(token, session);
    logEvent("projection.session.ready", { correlationId, durationMs: elapsedMs(startedAt) });
    return session;
  } catch (error) {
    await mediaBridge?.close().catch(() => {});
    await browser?.close().catch(() => {});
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
        Number(body.width),
        Number(body.height)
      );
      sendJson(res, 200, { projectionPath: session.projectionPath });
    } catch {
      sendJson(res, 503, { code: "projection_unavailable" });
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
      ...(session.viewerConnectedAt ? { sinceViewerConnectedMs: Date.now() - session.viewerConnectedAt } : {}),
    });
    sendJson(res, 200, { recorded: true });
    return;
  }

  const prefix = `${session.projectionPath}/resource/`;
  if (req.method === "GET" && url.pathname.startsWith(prefix)) {
    const parts = url.pathname.slice(prefix.length).split("/");
    if (parts.length === 2) {
      const [tab, id] = parts.map(decodeURIComponent);
      const resource = session.controller
        ? await session.controller.readResource(tab, id)
        : session.socket?.readyState === WebSocket.OPEN
          ? await session.projection.readResource(tab, id)
          : undefined;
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
  if (mediaPath && (
    !session.mediaToken ||
    !safeEqual(url.searchParams.get("token") ?? "", session.mediaToken) ||
    !session.controller ||
    session.socket?.readyState !== WebSocket.OPEN ||
    session.mediaSocket
  )) {
    socket.destroy();
    return;
  }
  void authorizeViewer(req, session.projectionPath).then(allowed => {
    if (!allowed || session.closing || socket.destroyed) {
      socket.destroy();
      return;
    }
    if (mediaPath) {
      mediaWss.handleUpgrade(req, socket, head, (ws) => {
        mediaWss.emit("connection", ws, session);
      });
      return;
    }
    wss.handleUpgrade(req, socket, head, (ws) => {
      wss.emit("connection", ws, req, session);
    });
  }).catch(() => socket.destroy());
});

mediaWss.on("connection", (socket, session) => {
  if (session.closing || session.mediaSocket || !session.controller) {
    logEvent("projection.media.rejected", {
      correlationId: session.correlationId,
      reason: "unavailable",
    });
    socket.close(1008, "media_unavailable");
    return;
  }
  session.mediaSocket = socket;
  logEvent("projection.media.connected", {
    correlationId: session.correlationId,
    sinceSessionStartMs: elapsedMs(session.startedAt),
  });
  session.sender = new MediaSender((chunk) => new Promise((resolve, reject) => {
    if (socket.readyState !== WebSocket.OPEN) {
      reject(new Error("media_disconnected"));
      return;
    }
    socket.send(chunk, (error) => (error ? reject(error) : resolve()));
  }), (scope) => session.projection?.requestMediaKeyframe(scope));
  void session.controller.setMedia(true).catch(() => {});
  socket.on("message", (data, isBinary) => {
    const bytes = Buffer.isBuffer(data)
      ? data
      : Array.isArray(data)
        ? Buffer.concat(data)
        : Buffer.from(data);
    if (!isBinary || bytes.length !== 8 || !session.sender?.acknowledge(Number(bytes.readBigUInt64BE()))) {
      socket.close(1008, "invalid_media_credit");
    }
  });
  socket.on("error", () => socket.close());
  socket.once("close", () => {
    session.sender?.close();
    session.sender = undefined;
    if (session.mediaSocket === socket) session.mediaSocket = undefined;
    void session.controller?.setMedia(false).catch(() => {});
    logEvent("projection.media.closed", { correlationId: session.correlationId });
  });
});

wss.on("connection", async (socket, req, session) => {
  if (session.closing || session.socket) {
    logEvent("projection.viewer.rejected", {
      correlationId: session.correlationId,
      reason: "viewer_in_use",
    });
    socket.close(1008, "viewer_in_use");
    return;
  }
  const socketOpenedAt = Date.now();
  session.socket = socket;
  logEvent("projection.viewer.socket_open", {
    correlationId: session.correlationId,
    sinceSessionStartMs: elapsedMs(session.startedAt),
  });
  const mediaToken = crypto.randomBytes(32).toString("base64url");
  const uploadToken = crypto.randomBytes(32).toString("base64url");
  session.mediaToken = mediaToken;
  session.uploadToken = uploadToken;
  let connection;
  let opening;
  const pending = [];
  socket.on("message", (data, isBinary) => {
    if (isBinary || session.closing || pending.length >= 16) {
      socket.close(1003, "invalid_message");
      return;
    }
    try {
      const message = JSON.parse(data.toString("utf8"));
      if (connection) void connection.receive(message).catch(() => socket.close(1011, "projection_error"));
      else pending.push(message);
    } catch {
      socket.close(1003, "invalid_message");
    }
  });

  let revalidationTimer;
  let viewerClosed = false;
  const scheduleRevalidation = () => {
    if (viewerClosed || socket.readyState !== WebSocket.OPEN) return;
    revalidationTimer = setTimeout(async () => {
      if (viewerClosed || socket.readyState !== WebSocket.OPEN) return;
      const allowed = await authorizeViewer(req, session.projectionPath);
      if (viewerClosed || socket.readyState !== WebSocket.OPEN) return;
      if (!allowed) {
        logEvent("projection.viewer.rejected", {
          correlationId: session.correlationId,
          reason: "unauthorized",
        });
        socket.close(1008, "unauthorized");
        return;
      }
      scheduleRevalidation();
    }, authRevalidationMs);
  };
  scheduleRevalidation();
  socket.once("close", async code => {
    viewerClosed = true;
    clearTimeout(revalidationTimer);
    pending.length = 0;
    session.controller = undefined;
    session.sender?.close();
    session.sender = undefined;
    session.mediaSocket?.close(1000, "projection_closed");
    session.mediaSocket = undefined;
    session.mediaToken = undefined;
    session.uploadToken = undefined;
    const granted = await opening?.catch(() => undefined);
    await granted?.close().catch(() => {});
    session.socket = undefined;
    logEvent("projection.viewer.closed", {
      correlationId: session.correlationId,
      code,
      sinceSessionStartMs: elapsedMs(session.startedAt),
    });
    if (!session.closing && session.viewerConnectedAt !== null) {
      notifyBridgeViewerState(session, false);
    }
  });

  try {
    opening = session.projection.connect(message => {
      if (message && lifecycleMessageTypes.has(message.type)) {
        logEvent("projection.message.outbound", {
          correlationId: session.correlationId,
          type: message.type,
          ...safeProtocolDetails(message, session),
        });
      }
      if (socket.readyState !== WebSocket.OPEN) return;
      if (socket.bufferedAmount > 16 * 1024 * 1024) {
        logEvent("projection.viewer.rejected", {
          correlationId: session.correlationId,
          reason: "viewer_too_slow",
        });
        socket.close(1013, "viewer_too_slow");
      } else {
        socket.send(JSON.stringify(message));
      }
    }, { media: false, audio: false, restoreClosedTabs: false });

    connection = await opening;
    if (session.closing || socket.readyState !== WebSocket.OPEN) return;
    session.controller = connection;
    session.viewerConnectedAt = Date.now();
    logEvent("projection.viewer.connected", {
      correlationId: session.correlationId,
      durationMs: elapsedMs(socketOpenedAt),
      sinceSessionStartMs: elapsedMs(session.startedAt),
    });
    notifyBridgeViewerState(session, true);
    socket.send(JSON.stringify({ type: "carrier", mediaToken, uploadToken }));
    logEvent("projection.message.outbound", {
      correlationId: session.correlationId,
      type: "carrier",
    });
    for (const message of pending.splice(0)) {
      void connection.receive(message).catch(() => socket.close(1011, "projection_error"));
    }
  } catch {
    logEvent("projection.viewer.failed", {
      correlationId: session.correlationId,
      reason: "connect_failed",
      durationMs: elapsedMs(socketOpenedAt),
    });
    socket.close(1011, "projection_unavailable");
  }
});

async function shutdown() {
  server.close();
  await closeAllSessions();
  process.exit(0);
}

process.once("SIGTERM", () => void shutdown());
process.once("SIGINT", () => void shutdown());

server.listen(port, host);
logEvent("projection.listening", { host, port });
