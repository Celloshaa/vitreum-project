import crypto from "node:crypto";
import http from "node:http";
import { URL } from "node:url";

import { BrowserProjection } from "@floegence/floebrowser";
import { chromium } from "playwright";
import { WebSocketServer, WebSocket } from "ws";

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
const wss = new WebSocketServer({ noServer: true, maxPayload: 128 * 1024 });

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
  const match = pathname.match(/^\/advanced-projection\/([A-Za-z0-9_-]{32,128})(?:\/|$)/);
  return match?.[1] ?? null;
}

function sessionForPath(pathname) {
  const token = tokenFromPath(pathname);
  return token ? sessions.get(token) ?? null : null;
}

async function authorizeViewer(req, path) {
  try {
    const response = await fetch("http://127.0.0.1:5055/api/social/advanced/viewer/projection-access", {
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
    Pragma: "no-cache",
    "Referrer-Policy": "no-referrer",
    "X-Content-Type-Options": "nosniff",
    "X-Frame-Options": "SAMEORIGIN",
    "Permissions-Policy": "camera=(), microphone=(), geolocation=(), payment=(), usb=()",
    "Content-Security-Policy": [
      "default-src 'none'",
      "script-src 'self'",
      "style-src 'self' 'unsafe-inline'",
      "img-src 'self' blob: data:",
      "font-src 'self' blob: data:",
      "media-src 'self' blob: data:",
      "connect-src 'self' wss:",
      "worker-src 'self' blob:",
      "frame-src 'self' blob: data:",
      "child-src 'self' blob: data:",
    ].join("; "),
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

  for (const client of session.clients) {
    try {
      client.socket.close(1000, "projection_closed");
    } catch {
      // Connection teardown is best effort; projection.close below owns source cleanup.
    }
    try {
      await client.controller.close();
    } catch {
      // The source runtime may already be stopping. Never retry input on teardown.
    }
  }
  session.clients.clear();

  try {
    await session.projection.close();
  } catch {
    // Source runtime shutdown can race projection cleanup; never close the host browser here.
  }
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
  if (sessions.size > 0) {
    throw new Error("projection_busy");
  }

  const browser = await chromium.connectOverCDP(`http://127.0.0.1:${debuggingPort}`);
  const page = await choosePage(browser, targetId);
  const token = crypto.randomBytes(32).toString("base64url");
  const projectionPath = `/advanced-projection/${token}`;
  let session;
  const projection = await BrowserProjection.attach(page, {
    authorize: () => session?.viewerAuthorized === true && !session.closing,
    resourceURL: (id) => `${projectionPath}/resource/${encodeURIComponent(id)}`,
  });

  session = {
    token,
    projectionPath,
    projection,
    browser,
    clients: new Set(),
    viewerAuthorized: false,
    closing: false,
  };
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
<link rel="stylesheet" href="/advanced-projection/assets/viewer.css">
</head>
<body>
<div id="projection" aria-label="Instagram"></div>
<script type="module" src="/advanced-projection/assets/viewer.js"></script>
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
    } catch (error) {
      const code = error instanceof Error ? error.message : "projection_unavailable";
      const status = code === "projection_busy" ? 409 : 503;
      sendJson(res, status, { code });
    }
    return;
  }

  if (url.pathname === "/internal/stop" && req.method === "POST") {
    if (!internalAuthorized(req)) {
      sendJson(res, 401, { code: "unauthorized" });
      return;
    }
    await closeAllSessions();
    sendJson(res, 200, { stopped: true });
    return;
  }

  if (url.pathname === "/advanced-projection/assets/viewer.js") {
    await serveAsset(res, "viewer.js", "text/javascript; charset=utf-8");
    return;
  }
  if (url.pathname === "/advanced-projection/assets/viewer.css") {
    await serveAsset(res, "viewer.css", "text/css; charset=utf-8");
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

  const resourcePrefix = `${session.projectionPath}/resource/`;
  if (url.pathname.startsWith(resourcePrefix) && req.method === "GET") {
    const resourceId = decodeURIComponent(url.pathname.slice(resourcePrefix.length));
    try {
      const resource = await session.projection.resources.read(resourceId);
      if (!resource) {
        sendJson(res, 404, { code: "resource_not_found" });
        return;
      }
      const body = Buffer.from(resource.body);
      res.writeHead(200, {
        ...publicHeaders(resource.type || "application/octet-stream"),
        "Content-Length": body.length,
      });
      res.end(body);
    } catch {
      sendJson(res, 404, { code: "resource_not_found" });
    }
    return;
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
  if (!session || session.closing || url.pathname !== `${session.projectionPath}/socket`) {
    socket.destroy();
    return;
  }
  const origin = String(req.headers.origin ?? "");
  if (origin !== publicOrigin) {
    socket.destroy();
    return;
  }
  wss.handleUpgrade(req, socket, head, (ws) => {
    wss.emit("connection", ws, req, session);
  });
});

wss.on("connection", async (socket, req, session) => {
  if (!session || session.closing) {
    socket.close(1008, "projection_unavailable");
    return;
  }
  if (!await authorizeViewer(req, session.projectionPath) || session.closing) {
    socket.close(1008, "unauthorized");
    return;
  }
  if (session.viewerAuthorized) {
    socket.close(1008, "viewer_in_use");
    return;
  }

  session.viewerAuthorized = true;
  let controller;
  try {
    controller = await session.projection.connect((message) => {
      if (socket.readyState === WebSocket.OPEN) {
        socket.send(JSON.stringify(message));
      }
    });
  } catch {
    session.viewerAuthorized = false;
    socket.close(1011, "projection_unavailable");
    return;
  }

  if (socket.readyState !== WebSocket.OPEN || session.closing) {
    session.viewerAuthorized = false;
    await controller.close().catch(() => {});
    return;
  }

  const client = { socket, controller };
  const revalidate = setInterval(async () => {
    if (!await authorizeViewer(req, session.projectionPath)) {
      session.viewerAuthorized = false;
      socket.close(1008, "unauthorized");
    }
  }, 5000);
  session.clients.add(client);

  socket.on("message", (data, isBinary) => {
    if (isBinary || session.closing) {
      socket.close(1003, "invalid_message");
      return;
    }
    try {
      const message = JSON.parse(data.toString("utf8"));
      void Promise.resolve(controller.receive(message)).catch(() => {
        socket.close(1011, "projection_error");
      });
    } catch {
      socket.close(1003, "invalid_message");
    }
  });

  socket.once("close", () => {
    clearInterval(revalidate);
    session.viewerAuthorized = false;
    session.clients.delete(client);
    void controller.close().catch(() => {});
  });
});

async function shutdown() {
  server.close();
  await closeAllSessions();
  process.exit(0);
}

process.once("SIGTERM", () => void shutdown());
process.once("SIGINT", () => void shutdown());

server.listen(port, host);
