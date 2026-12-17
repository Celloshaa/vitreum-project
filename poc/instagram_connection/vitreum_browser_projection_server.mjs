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
    const response = await fetch("http://127.0.0.1:5055/api/social/vitreum-browser/viewer/projection-access", {
      headers: {
        Cookie: req.headers.cookie ?? "",
        "X-Vitreum-Projection-Path": path,
      },
      redirect: "error",
      signal: AbortSignal.timeout(3000),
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

async function closeSession(session) {
  if (!session || session.closing) return;
  session.closing = true;
  sessions.delete(session.token);

  session.socket?.close(1000, "projection_closed");
  session.sender?.close();
  session.mediaSocket?.close(1000, "projection_closed");
  await session.projection.close().catch(() => {});
  await session.mediaBridge?.close().catch(() => {});
  // Closing this attached Playwright connection leaves the runtime-owned Chrome alive.
  await session.browser.close().catch(() => {});
}

async function closeAllSessions() {
  await Promise.all([...sessions.values()].map((session) => closeSession(session)));
}

async function startSession(debuggingPort, targetId) {
  if (!Number.isInteger(debuggingPort) || debuggingPort < 1 || debuggingPort > 65535) {
    throw new Error("debugging_port_invalid");
  }
  if (typeof targetId !== "string" || targetId.length < 1 || targetId.length > 128) {
    throw new Error("target_id_invalid");
  }

  const browser = await chromium.connectOverCDP(`http://127.0.0.1:${debuggingPort}`);
  const token = crypto.randomBytes(32).toString("base64url");
  const session = {
    token,
    projectionPath: `/vitreum-browser-projection/${token}`,
    browser,
    mediaBridge: new NativeMediaBridge(),
    closing: false,
  };
  try {
    const page = await choosePage(browser, targetId);
    session.projection = await BrowserSession.attach(page, {
      mobileViewport: true,
      authorize: () => !session.closing && session.socket?.readyState === WebSocket.OPEN,
      mediaBridge: session.mediaBridge,
      onMediaFrame: (frame) => session.sender?.push(frame),
      onMediaRetired: (scope) => session.sender?.retire(scope.target, scope.view, scope.stream),
      resourceURL: (id, tab) => `${session.projectionPath}/resource/${encodeURIComponent(tab)}/${encodeURIComponent(id)}`,
    });
  } catch (error) {
    await session.mediaBridge?.close().catch(() => {});
    await browser.close().catch(() => {});
    throw error;
  }
  sessions.set(token, session);
  return session;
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
      const session = await startSession(Number(body.debuggingPort), String(body.targetId ?? ""));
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
      if (session) await closeSession(session);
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
    socket.close(1008, "media_unavailable");
    return;
  }
  session.mediaSocket = socket;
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
  });
});

wss.on("connection", async (socket, req, session) => {
  if (session.closing || session.socket) {
    socket.close(1008, "viewer_in_use");
    return;
  }
  session.socket = socket;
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

  const revalidate = setInterval(async () => {
    if (!await authorizeViewer(req, session.projectionPath)) {
      socket.close(1008, "unauthorized");
    }
  }, 5000);
  socket.once("close", async () => {
    clearInterval(revalidate);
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
  });

  try {
    opening = session.projection.connect(message => {
      if (socket.readyState !== WebSocket.OPEN) return;
      if (socket.bufferedAmount > 16 * 1024 * 1024) socket.close(1013, "viewer_too_slow");
      else socket.send(JSON.stringify(message));
    }, { media: false, audio: false, restoreClosedTabs: false });

    connection = await opening;
    if (session.closing || socket.readyState !== WebSocket.OPEN) return;
    session.controller = connection;
    socket.send(JSON.stringify({ type: "carrier", mediaToken, uploadToken }));
    for (const message of pending.splice(0)) {
      void connection.receive(message).catch(() => socket.close(1011, "projection_error"));
    }
  } catch {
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
