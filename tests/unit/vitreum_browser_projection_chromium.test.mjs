import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { mkdtemp, rm } from "node:fs/promises";
import { createServer } from "node:http";
import { createRequire } from "node:module";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";
import { test } from "node:test";

const runtime = resolve(process.env.VITREUM_TEST_PROJECTION_ROOT);
const { chromium } = createRequire(join(runtime, "package.json"))("playwright");
const executablePath = process.env.VITREUM_TEST_CHROME;
const bridgeSecret = "fixture-bridge-secret";

async function listen(t, handler, port = 0) {
  const server = createServer(handler);
  server.listen(port, "127.0.0.1");
  await once(server, "listening");
  t.after(() => {
    server.close();
    server.closeAllConnections();
  });
  return server.address().port;
}

async function freePort() {
  const transient = createServer();
  transient.listen(0, "127.0.0.1");
  await once(transient, "listening");
  const port = transient.address().port;
  await new Promise(resolve => transient.close(resolve));
  return port;
}

async function eventually(fn, label, attempts = 90) {
  for (let attempt = 0; attempt < attempts; attempt++) {
    const result = await fn().catch(() => undefined);
    if (result) return result;
    await delay(100);
  }
  throw new Error(label);
}

async function stopChild(child) {
  if (child.exitCode !== null || child.signalCode !== null) return;
  const exited = once(child, "exit");
  child.kill();
  const escalation = setTimeout(() => child.kill("SIGKILL"), 3000);
  escalation.unref();
  try {
    await exited;
  } finally {
    clearTimeout(escalation);
  }
}

function html(response, body) {
  response.writeHead(200, { "Content-Type": "text/html", "Cache-Control": "no-store" });
  response.end(`<!doctype html><meta name="viewport" content="width=device-width">${body}`);
}

test("pristine FloeBrowser projects responsive DOM, native interaction, and keeps the source tab alive", { timeout: 190000 }, async t => {
  await listen(t, (request, response) => {
    response.writeHead(request.headers.cookie === "fixture=authorized" ? 204 : 403).end();
  }, 5055);
  const embeddedPort = await listen(t, (request, response) => {
    if (request.url === "/frame-resource.svg") {
      response.writeHead(200, { "Content-Type": "image/svg+xml", "Cache-Control": "no-store" });
      response.end('<svg xmlns="http://www.w3.org/2000/svg" width="8" height="8"><rect width="8" height="8" fill="#0666cc"/></svg>');
      return;
    }
    if (request.url === "/challenge-image.svg") {
      response.writeHead(200, { "Content-Type": "image/svg+xml", "Cache-Control": "no-store" });
      response.end('<svg xmlns="http://www.w3.org/2000/svg" width="24" height="24"><rect width="24" height="24" fill="#cc6600"/></svg>');
      return;
    }
    html(response,
      request.url === "/next" ? '<button id="next" onclick="this.textContent=\'Activated\'">Frame action</button>' :
        '<img id="frame-resource" src="/frame-resource.svg" width="8" height="8"><a id="frame-link" href="/next">Frame navigation</a>');
  });
  let nextPageRequests = 0;
  const sitePort = await listen(t, (request, response) => {
    if (request.url === "/embedded") {
      html(response, '<label>Embedded text <input id="embedded-text"></label>');
      return;
    }
    if (request.url === "/popup") {
      html(response, '<title>Site popup</title><h1>Site popup</h1><button onclick="window.close()">Close from site</button>');
      return;
    }
    if (request.url === "/next") {
      nextPageRequests++;
      html(response, `<title>Site controls</title><h1>Next page</h1>
        <a id="site-back" href="/">Return to start</a>
        <button id="state" aria-pressed="false" onclick="this.setAttribute('aria-pressed','true');this.textContent='Selection saved'">Save selection</button>
        <button id="modal-open" onclick="modal.showModal()">Open site modal</button>
        <button id="popup-open" onclick="window.open('/popup')">Open site popup</button>
        <dialog id="modal"><button onclick="modal.close()">Close site modal</button></dialog>
        <iframe title="Same origin" src="/embedded" style="display:block;border:0;height:50px"></iframe>
        <div id="nested" style="height:140px;overflow-y:auto;border:1px solid">
          <div style="height:800px">Nested scrolling</div>
        </div>
        <div id="responsive-panel" style="width:100%;max-width:100%;border:1px solid;box-sizing:border-box">Responsive login content</div>
        <div id="page-scroll-target" style="height:60px;border:1px solid">Page scrolling target</div>
        <div style="height:1000px">Page scrolling tail</div>`);
      return;
    }
    html(response, `
    <title>Source website</title>
    <style>
      #layout { height: 24px; background: #eef; }
      @media (max-width: 600px) { #layout { width: 180px; } }
      @media (min-width: 601px) { #layout { width: 640px; } }
    </style>
    <h1>Source website</h1>
    <div id="layout"></div>
    <div id="selectable">Selectable projected text</div>
    <input id="password" type="password" aria-label="Password" autocomplete="off">
    <button id="eye" onmousedown="event.preventDefault()" onclick="password.type = password.type === 'password' ? 'text' : 'password'">Eye</button>
    <button id="site-continue" onclick="location.href='/next'">Continue to next page</button>
    <a id="next-page" href="/next">Next page</a>
    <div id="challenge-widget">
      <img id="challenge-image" src="http://localhost:${embeddedPort}/challenge-image.svg" width="24" height="24" alt="Challenge">
      <label>Challenge answer <input id="challenge-input" autocomplete="off"></label>
      <button id="challenge-check" onclick="document.getElementById('challenge-status').textContent = document.getElementById('challenge-input').value === 'fixture-answer' ? 'Challenge accepted' : 'Challenge rejected'">Verify</button>
      <output id="challenge-status">Challenge pending</output>
    </div>
    <canvas id="challenge-canvas" width="120" height="48" style="display:block;width:120px;height:48px" aria-label="Challenge picture"></canvas>
    <iframe title="Embedded origin" src="http://localhost:${embeddedPort}" style="display:block;border:0;height:120px"></iframe>
    <script>
      const challengeCanvas = document.querySelector("#challenge-canvas");
      const challengeContext = challengeCanvas.getContext("2d");
      const paintChallenge = (background) => {
        challengeContext.fillStyle = background;
        challengeContext.fillRect(0, 0, challengeCanvas.width, challengeCanvas.height);
        challengeContext.fillStyle = "#ffffff";
        challengeContext.fillRect(10, 10, 100, 28);
      };
      paintChallenge("#b02020");
      challengeCanvas.addEventListener("click", () => {
        window.challengeCanvasClicks = (window.challengeCanvasClicks || 0) + 1;
        paintChallenge("#208020");
      });
    </script>`);
  });

  const profile = await mkdtemp(join(tmpdir(), "vitreum-projection-chrome-"));
  const debuggingPort = await freePort();
  const sourceProcess = spawn(executablePath, [
    "--ozone-platform=headless",
    "--ozone-override-screen-size=1440,900",
    "--window-size=1365,855",
    "--window-position=0,0",
    "--disable-dev-shm-usage",
    `--user-data-dir=${profile}`,
    "--remote-debugging-port=" + debuggingPort,
    "--no-first-run",
    "--no-default-browser-check",
    "about:blank",
  ], { stdio: ["ignore", "ignore", "pipe"] });
  let chromeStderr = "";
  let browser;
  let relay;
  let viewerBrowser;
  sourceProcess.stderr.on("data", chunk => { chromeStderr = (chromeStderr + chunk).slice(-2000); });
  t.after(async () => {
    await viewerBrowser?.close();
    if (relay) await stopChild(relay);
    await browser?.close();
    await stopChild(sourceProcess);
    await rm(profile, { recursive: true, force: true, maxRetries: 5 });
  });
  try {
    await eventually(async () =>
      (await fetch(`http://127.0.0.1:${debuggingPort}/json/version`)).ok,
    "Chromium did not start its loopback debugging listener", 180);
  } catch (error) {
    t.diagnostic(`Fixture Chromium exit status: ${sourceProcess.exitCode}; stderr: ${chromeStderr}`);
    throw error;
  }
  console.info("Fixture Chromium launched with native Ozone headless mode");
  browser = await chromium.connectOverCDP(`http://127.0.0.1:${debuggingPort}`, { timeout: 10000 });
  const source = browser.contexts()[0].pages()[0];
  source.setDefaultTimeout(10000);
  await source.goto(`http://127.0.0.1:${sitePort}`);
  const nativeIdentity = await source.evaluate(() => ({
    userAgent: navigator.userAgent,
    platform: navigator.platform,
    language: navigator.language,
    mobile: navigator.userAgentData?.mobile ?? null,
  }));
  const sourceCdp = await source.context().newCDPSession(source);
  const readSource = async expression => {
    const { result } = await sourceCdp.send("Runtime.evaluate", { expression, returnByValue: true });
    return result.value;
  };
  const sourceLayout = () => readSource(
    '({ width: innerWidth, height: innerHeight, clientWidth: document.documentElement.clientWidth, layoutWidth: document.querySelector("#layout")?.offsetWidth, narrow: matchMedia("(max-width: 600px)").matches, coarse: matchMedia("(pointer: coarse)").matches, anyCoarse: matchMedia("(any-pointer: coarse)").matches, touchEvents: "ontouchstart" in window, touchPoints: navigator.maxTouchPoints, userAgent: navigator.userAgent, platform: navigator.platform, language: navigator.language, mobileHint: navigator.userAgentData?.mobile ?? null })');
  const { targetInfo } = await sourceCdp.send("Target.getTargetInfo");
  const port = await freePort();
  const origin = `http://127.0.0.1:${port}`;
  const profileId = "tenant-projection-test";
  const viewerStates = [];
  let viewerStateFailuresRemaining = 1;
  const bridgePort = await listen(t, async (request, response) => {
    const chunks = [];
    for await (const chunk of request) chunks.push(chunk);
    const body = JSON.parse(Buffer.concat(chunks).toString("utf8") || "{}");
    const entry = {
      method: request.method,
      url: request.url,
      secret: request.headers["x-vitreum-browser-bridge-secret"],
      body,
      status: 0,
    };
    viewerStates.push(entry);
    if (viewerStateFailuresRemaining > 0) {
      viewerStateFailuresRemaining -= 1;
      entry.status = 503;
      response.writeHead(503, { "Content-Type": "application/json" });
      response.end(JSON.stringify({ detail: { code: "fixture_unavailable" } }));
      return;
    }
    entry.status = 200;
    response.writeHead(200, { "Content-Type": "application/json" });
    response.end(JSON.stringify({
      applied: true,
      active: true,
      viewerCount: body.viewerCount,
      timerActive: body.viewerCount === 0,
      revision: body.revision,
      epoch: body.epoch,
    }));
  });
  const bridgeBaseUrl = `http://127.0.0.1:${bridgePort}`;
  const relayLogs = [];
  relay = spawn(process.execPath, [join(runtime, "server.mjs")], {
    env: { ...process.env, VITREUM_PROJECTION_PORT: String(port), VITREUM_PUBLIC_ORIGIN: origin,
      VITREUM_PROJECTION_ASSET_ROOT: join(runtime, "assets"), VITREUM_BROWSER_BRIDGE_SECRET: bridgeSecret,
      VITREUM_BROWSER_BRIDGE_BASE_URL: bridgeBaseUrl, VITREUM_PROJECTION_HEARTBEAT_MS: "1000" },
    stdio: ["ignore", "pipe", "inherit"],
  });
  relay.stdout.on("data", chunk => {
    relayLogs.push(...String(chunk).split("\n").filter(Boolean));
    if (relayLogs.length > 160) relayLogs.splice(0, relayLogs.length - 160);
  });
  await eventually(async () => (await fetch(`${origin}/health`)).ok, "DOM projection relay did not become healthy");
  const start = await fetch(`${origin}/internal/start`, { method: "POST",
    headers: { "X-Vitreum-Browser-Bridge-Secret": bridgeSecret },
    body: JSON.stringify({ debuggingPort, targetId: targetInfo.targetId, profileId, width: 1000, height: 700 }) });
  assert.equal(start.status, 200);
  console.info("DOM relay attached to the Vitreum-owned fixture target");
  const { projectionPath } = await start.json();
  assert.equal((await fetch(origin + projectionPath)).status, 403);

  const initialLayout = await eventually(async () => {
    const viewport = await sourceLayout();
    return viewport?.width === 1000 && viewport.height === 700 ? viewport : undefined;
  }, "Source viewport did not use the activation viewport before viewer connection", 60);
  assert.deepEqual({
    width: initialLayout.width, height: initialLayout.height,
    layoutWidth: initialLayout.layoutWidth, coarse: initialLayout.coarse,
    anyCoarse: initialLayout.anyCoarse, touchEvents: initialLayout.touchEvents,
    touchPoints: initialLayout.touchPoints, userAgent: initialLayout.userAgent,
    mobileHint: initialLayout.mobileHint,
  }, {
    width: 1000, height: 700, layoutWidth: 640, coarse: false,
    anyCoarse: false, touchEvents: false, touchPoints: 0,
    userAgent: nativeIdentity.userAgent, mobileHint: nativeIdentity.mobile,
  });

  viewerBrowser = await chromium.launch({ executablePath, timeout: 10000 });
  const context = await viewerBrowser.newContext({
    viewport: { width: 390, height: 844 },
    isMobile: true,
    hasTouch: true,
  });
  await context.addCookies([{ name: "fixture", value: "authorized", url: origin }]);
  context.setDefaultTimeout(10000);
  const installViewerProbe = () => {
    window.__vitreumProjectionMessages = [];
    window.__vitreumProjectionWindowEvents = [];
    const recordWindowEvent = event => {
      window.__vitreumProjectionWindowEvents.push({
        at: Date.now(),
        type: event.type,
        target: event.target?.tagName ? `${event.target.tagName}${event.target.id ? `#${event.target.id}` : ""}` : "window",
        active: document.activeElement?.tagName ? `${document.activeElement.tagName}${document.activeElement.id ? `#${document.activeElement.id}` : ""}` : null,
        visibility: document.visibilityState,
      });
      if (window.__vitreumProjectionWindowEvents.length > 80) window.__vitreumProjectionWindowEvents.shift();
    };
    for (const type of ["focus", "blur", "pointerdown", "mousedown", "keydown", "pageshow", "pagehide", "visibilitychange"]) {
      window.addEventListener(type, recordWindowEvent, true);
    }
    window.addEventListener("message", event => {
      if (
        event.origin === window.location.origin &&
        event.data?.source === "vitreum-projection" &&
        typeof event.data.type === "string"
      ) {
        window.__vitreumProjectionMessages.push(event.data.type);
      }
    });
  };
  const summarizeWire = (direction, payload) => {
    if (typeof payload !== "string") return { at: Date.now(), direction, length: payload?.length ?? 0, type: typeof payload };
    const entry = { at: Date.now(), direction, length: payload.length };
    const typeMatch = payload.match(/"type":"([a-z_]+)"/);
    if (typeMatch) entry.type = typeMatch[1];
    if (payload.length <= 4096) {
      try {
        const message = JSON.parse(payload);
        for (const key of ["type", "id", "phase", "kind", "active", "code", "status", "epoch"]) {
          if (message[key] !== undefined) entry[key] = typeof message[key] === "string" ? message[key].slice(0, 80) : message[key];
        }
        if (typeof message.ok === "boolean") entry.ok = message.ok;
        if (message.action && typeof message.action === "object") {
          entry.actionKind = message.action.kind;
          if (message.action.width !== undefined) entry.actionWidth = message.action.width;
          if (message.action.height !== undefined) entry.actionHeight = message.action.height;
        }
        if (message.state && typeof message.state === "object") {
          entry.stateStatus = message.state.status;
          entry.stateViewport = message.state.viewport ? [message.state.viewport.width, message.state.viewport.height] : null;
        }
      } catch {
        entry.parse = "failed";
      }
    }
    return entry;
  };
  const pushWire = (wire, entry) => {
    wire.push(entry);
    if (wire.length > 160) wire.splice(0, wire.length - 160);
  };
  const viewer = await context.newPage();
  await viewer.addInitScript(installViewerProbe);
  const viewerCdp = await context.newCDPSession(viewer);
  const probeValue = "fixture-only-password";
  let passwordPhase = "before";
  let plaintextBeforeReveal = false;
  let plaintextAfterReveal = false;
  let plaintextAfterHide = false;
  const resourceStatuses = [];
  const activeControllers = new Set();
  const viewerWire = [];
  viewer.on("response", response => {
    if (response.url().includes(`${projectionPath}/resource/`)) resourceStatuses.push(response.status());
  });
  viewer.on("websocket", socket => {
    socket.on("framesent", ({ payload }) => pushWire(viewerWire, summarizeWire("sent", payload)));
    socket.on("framereceived", ({ payload }) => {
      pushWire(viewerWire, summarizeWire("received", payload));
      if (typeof payload !== "string") return;
      if (payload.includes(probeValue)) {
        if (passwordPhase === "reveal") plaintextAfterReveal = true;
        else if (passwordPhase === "hidden") plaintextAfterHide = true;
        else plaintextBeforeReveal = true;
      }
      if (payload.includes('"type":"control"')) {
        const message = JSON.parse(payload);
        if (message.type === "control") {
          if (message.active) activeControllers.add(message.target);
          else activeControllers.delete(message.target);
        }
      }
    });
  });
  const viewerNavigation = await viewer.goto(origin + projectionPath);
  assert.equal(viewerNavigation.status(), 200);
  const viewerHeaders = await viewerNavigation.allHeaders();
  assert.equal(viewerHeaders["content-security-policy"], undefined);
  assert.equal(viewerHeaders["x-frame-options"], undefined);
  assert.equal(await viewer.locator("#browser-actions, #browser-tabs").count(), 0);
  assert.equal(await viewer.getByRole("button", { name: /^(Back|Forward|Refresh)$/ }).count(), 0);
  assert.equal(await viewer.locator("#projection canvas").count(), 0);
  const dom = viewer.frameLocator("#projection iframe").first();
  await dom.getByRole("heading", { name: "Source website" }).waitFor({ timeout: 12000 });
  const readinessTypes = new Set(["loading", "ready", "error"]);
  const projectionMessages = page => page.evaluate(() => window.__vitreumProjectionMessages ?? []);
  const projectionMessageCount = async page => (await projectionMessages(page)).length;
  async function projectionReadySince(page, startIndex, label) {
    return eventually(async () => {
      const messages = (await projectionMessages(page))
        .slice(startIndex)
        .filter(type => readinessTypes.has(type));
      return messages.includes("loading") && messages.at(-1) === "ready" ? messages : undefined;
    }, label, 80);
  }
  const readyMessages = await projectionReadySince(viewer, 0,
    "Projection viewer did not report readiness after presenting the source page");
  assert.equal(readyMessages[0], "loading");
  assert.equal(readyMessages.at(-1), "ready");

  async function projectedPoint(page, locator, label = "projected target") {
    await locator.waitFor({ state: "visible", timeout: 8000 });
    const box = await locator.boundingBox();
    assert.ok(box && box.width > 0 && box.height > 0, `${label} has no visible bounding box`);
    const viewport = page.viewportSize();
    assert.ok(viewport, `${label} requires a sized viewer viewport`);
    const point = {
      x: box.x + box.width / 2,
      y: box.y + Math.min(box.height / 2, 24),
    };
    assert.ok(
      point.x >= 0 && point.x <= viewport.width && point.y >= 0 && point.y <= viewport.height,
      `${label} is outside the viewer viewport bounds: point=(${point.x}, ${point.y}) viewport=${viewport.width}x${viewport.height} box=${JSON.stringify(box)}`,
    );
    const hit = await page.evaluate(({ x, y }) => {
      const element = document.elementFromPoint(x, y);
      return Boolean(element?.closest?.(".floe-input-surface"));
    }, point);
    assert.equal(hit, true, `${label} hit target is not the native projection input surface`);
    return point;
  }

  async function clickOn(page, locator, label = "projected target") {
    const point = await projectedPoint(page, locator, label);
    await page.mouse.click(point.x, point.y);
  }

  async function click(locator) {
    await clickOn(viewer, locator);
  }

  async function waitForResponsiveLayout() {
    await eventually(async () => {
      const viewport = await sourceLayout();
      const size = viewer.viewportSize();
      return viewport?.width === size.width && viewport.height === size.height ? viewport : undefined;
    }, "Source viewport did not follow native responsive sizing", 60);
    await eventually(async () => {
      const size = viewer.viewportSize();
      const replay = await dom.locator("html").evaluate(root => {
        const replayWindow = root.ownerDocument.defaultView;
        return {
          width: replayWindow?.innerWidth,
          height: replayWindow?.innerHeight,
          scrollWidth: root.scrollWidth,
          clientWidth: root.clientWidth,
        };
      });
      const outer = await viewer.evaluate(() => ({
        scrollWidth: document.documentElement.scrollWidth,
        clientWidth: document.documentElement.clientWidth,
      }));
      return replay.width === size.width && replay.height === size.height &&
        replay.scrollWidth <= replay.clientWidth + 1 &&
        outer.scrollWidth <= outer.clientWidth + 1;
    }, "Native responsive projection did not settle to the viewer viewport", 60);
  }

  async function wheel(locator, deltaY) {
    const point = await projectedPoint(viewer, locator, "projected scroll target");
    await viewer.mouse.move(point.x, point.y);
    await viewer.mouse.wheel(0, deltaY);
  }

  const projectedScroll = () => dom.locator("#nested").evaluate(node => ({
    nested: node.scrollTop,
    page: window.scrollY,
  }));

  async function touchStartPoint(locator) {
    return projectedPoint(viewer, locator, "projected touch target");
  }

  async function tap(locator) {
    const point = await touchStartPoint(locator);
    await viewerCdp.send("Input.dispatchTouchEvent", {
      type: "touchStart",
      touchPoints: [{ ...point, id: 1, radiusX: 1, radiusY: 1, force: 1 }],
    });
    await viewerCdp.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
  }

  async function swipe(locator, distance = 140) {
    const start = await touchStartPoint(locator);
    await viewerCdp.send("Input.dispatchTouchEvent", {
      type: "touchStart",
      touchPoints: [{ ...start, id: 1, radiusX: 1, radiusY: 1, force: 1 }],
    });
    const steps = 6;
    for (let step = 1; step <= steps; step++) {
      await viewerCdp.send("Input.dispatchTouchEvent", {
        type: "touchMove",
        touchPoints: [{ x: start.x, y: start.y - (distance * step) / steps, id: 1, radiusX: 1, radiusY: 1, force: 1 }],
      });
    }
    await viewerCdp.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
  }

  // The viewer's dimensions drive the source viewport through FloeBrowser's native responsive mode.
  const mobileLayout = await eventually(async () => {
    const viewport = await sourceLayout();
    return viewport?.width === 390 && viewport.layoutWidth === 180 ? viewport : undefined;
  }, "Source viewport did not follow the narrow viewer", 60);
  assert.deepEqual({ width: mobileLayout.width, height: mobileLayout.height, layoutWidth: mobileLayout.layoutWidth, narrow: mobileLayout.narrow },
    { width: 390, height: 844, layoutWidth: 180, narrow: true });
  assert.equal(mobileLayout.coarse, false, "Narrow source viewport must not enable touch pointer emulation");
  assert.equal(mobileLayout.anyCoarse, false, "Narrow source viewport must not advertise any coarse pointer");
  assert.equal(mobileLayout.touchEvents, false, "Narrow source viewport must not expose touch events capability");
  assert.equal(mobileLayout.touchPoints, 0, "Narrow source viewport must not advertise touch points");
  assert.equal(mobileLayout.userAgent, nativeIdentity.userAgent, "Narrow projection must preserve native desktop Chrome UA");
  assert.equal(mobileLayout.platform, nativeIdentity.platform, "Narrow projection must preserve native Chrome platform");
  assert.equal(mobileLayout.language, nativeIdentity.language, "Narrow projection must preserve native Chrome language");
  assert.equal(mobileLayout.mobileHint, nativeIdentity.mobile, "Narrow projection must preserve native UA-CH mobile hint");
  assert.equal(/Android|Mobile/i.test(mobileLayout.userAgent), false, "Narrow projection must not spoof a mobile or Android fingerprint");
  await viewer.setViewportSize({ width: 1280, height: 800 });
  const desktopLayout = await eventually(async () => {
    const viewport = await sourceLayout();
    return viewport?.width === 1280 && viewport.layoutWidth === 640 ? viewport : undefined;
  }, "Source viewport did not follow the desktop-width viewer", 60);
  assert.deepEqual({ width: desktopLayout.width, layoutWidth: desktopLayout.layoutWidth, narrow: desktopLayout.narrow },
    { width: 1280, layoutWidth: 640, narrow: false });
  await viewer.setViewportSize({ width: 390, height: 600 });
  const narrowLayoutAgain = await eventually(async () => {
    const viewport = await sourceLayout();
    return viewport?.width === 390 && viewport.height === 600 &&
      viewport.layoutWidth === 180 && viewport.narrow ? viewport : undefined;
  }, "Source viewport did not return to the narrow viewer", 60);
  assert.deepEqual({
    width: narrowLayoutAgain.width, height: narrowLayoutAgain.height,
    layoutWidth: narrowLayoutAgain.layoutWidth, narrow: narrowLayoutAgain.narrow,
  }, { width: 390, height: 600, layoutWidth: 180, narrow: true });
  await viewer.setViewportSize({ width: 1024, height: 768 });
  await viewer.setViewportSize({ width: 390, height: 600 });
  const rapidResizeLayout = await eventually(async () => {
    const viewport = await sourceLayout();
    return viewport?.width === 390 && viewport.height === 600 &&
      viewport.layoutWidth === 180 && viewport.narrow ? viewport : undefined;
  }, "Source viewport did not settle after rapid viewer resizing", 60);
  assert.deepEqual({
    width: rapidResizeLayout.width, height: rapidResizeLayout.height,
    layoutWidth: rapidResizeLayout.layoutWidth, narrow: rapidResizeLayout.narrow,
  }, { width: 390, height: 600, layoutWidth: 180, narrow: true });
  await waitForResponsiveLayout();
  t.diagnostic("Source layout switched between narrow and desktop-width viewers and settled after rapid resizing");

  await tap(dom.getByRole("heading", { name: "Source website" }));
  await eventually(async () => {
    const state = await viewer.evaluate(() => ({
      active: document.activeElement?.matches?.("textarea.floe-input-sink, .floe-input-proxy") ?? false,
      proxy: Boolean(document.querySelector(".floe-input-proxy")),
    }));
    return !state.active && !state.proxy ? true : undefined;
  }, "Tapping non-editable projected content engaged the input sink", 40);
  t.diagnostic("Touch tap on non-editable content kept the viewer input sink unfocused");

  const challengeImage = dom.locator("#challenge-image");
  await eventually(async () => {
    const state = await challengeImage.evaluate(image => ({ complete: image.complete, width: image.naturalWidth })).catch(() => undefined);
    return state?.complete && state.width === 24 ? state : undefined;
  }, "Cross-origin challenge image did not load through the projection resource route", 100);
  const challengeInput = dom.locator("#challenge-input");
  await tap(challengeInput);
  await viewer.waitForFunction(() => document.activeElement?.type === "text", {}, { timeout: 8000 });
  await viewer.keyboard.type("fixture-answer");
  await tap(dom.locator("#challenge-check"));
  await dom.getByText("Challenge accepted", { exact: true }).waitFor({ timeout: 8000 });
  assert.equal(await readSource('document.querySelector("#challenge-status").textContent'), "Challenge accepted");
  await eventually(async () => {
    const state = await viewer.evaluate(() => ({
      active: document.activeElement?.matches?.("textarea.floe-input-sink, .floe-input-proxy") ?? false,
      proxy: Boolean(document.querySelector(".floe-input-proxy")),
    }));
    return !state.active && !state.proxy ? true : undefined;
  }, "Tapping a non-editable check control left the input proxy engaged", 40);
  t.diagnostic("Interactive challenge-like content accepted projected touch input");

  await readSource(`(() => {
    const canvas = document.querySelector("#challenge-canvas");
    const context = canvas.getContext("2d");
    context.fillStyle = "#b02020";
    context.fillRect(0, 0, canvas.width, canvas.height);
    context.fillStyle = "#ffffff";
    context.fillRect(10, 10, 100, 28);
    return true;
  })()`);
  const projectedCanvas = dom.locator("img[data-floebrowser-canvas]");
  await projectedCanvas.waitFor({ timeout: 12000 });
  const firstCanvasSource = await eventually(async () => {
    const state = await projectedCanvas.evaluate(image => ({ src: image.src, width: image.naturalWidth })).catch(() => undefined);
    return state?.src.startsWith("blob:") && state.width > 0 ? state.src : undefined;
  }, "Native Canvas media frame did not reach the projection", 100);
  await clickOn(viewer, projectedCanvas, "projected canvas");
  await eventually(async () => (await readSource("window.challengeCanvasClicks")) === 1,
    "Projected Canvas click did not reach the source canvas", 60);
  await eventually(async () => {
    const pixels = await readSource('Array.from(document.querySelector("#challenge-canvas").getContext("2d").getImageData(2, 2, 1, 1).data)');
    return pixels && pixels[1] > pixels[0] ? pixels : undefined;
  }, "Source Canvas did not repaint after the projected click", 60);
  await eventually(async () => {
    const source = await projectedCanvas.evaluate(image => image.src).catch(() => "");
    return source.startsWith("blob:") && source !== firstCanvasSource ? source : undefined;
  }, "Updated Canvas media frame did not reach the projection", 80);
  t.diagnostic("Native Canvas media carrier projected frames and forwarded projected clicks");

  const frame = dom.frameLocator('iframe[title="Embedded origin"]');
  const frameResource = frame.locator("#frame-resource");
  await eventually(async () => {
    const state = await frameResource.evaluate(image => ({ complete: image.complete, width: image.naturalWidth })).catch(() => undefined);
    return state?.complete && state.width === 8 ? state : undefined;
  }, "Cross-origin embedded image did not load through the projection resource route", 100);
  const link = frame.getByText("Frame navigation");
  await link.waitFor({ timeout: 12000 });
  await click(link);
  const frameAction = frame.locator("#next");
  await frameAction.waitFor({ timeout: 12000 });
  await click(frameAction);
  await frame.getByText("Activated", { exact: true }).waitFor({ timeout: 8000 });
  assert.equal(await source.frameLocator('iframe[title="Embedded origin"]').locator("#next").textContent(), "Activated");

  const projectedPassword = dom.locator("#password");
  await click(projectedPassword);
  await viewer.waitForFunction(() => document.activeElement?.type === "password", {}, { timeout: 8000 });
  await viewer.keyboard.type(probeValue);
  await source.waitForFunction(value => document.querySelector("#password").value === value, probeValue, { timeout: 8000 });
  assert.equal(await projectedPassword.getAttribute("type"), "password");
  await eventually(async () => {
    const value = await projectedPassword.inputValue({ timeout: 1000 });
    return value.length === probeValue.length && /^\*+$/.test(value) ? value : undefined;
  }, "Projected password did not stay fully masked while hidden", 40);
  assert.equal(plaintextBeforeReveal, false, "Native password masking leaked typed plaintext before reveal");
  passwordPhase = "reveal";
  await click(dom.locator("#eye"));
  await source.waitForFunction(() => document.querySelector("#password").type === "text", {}, { timeout: 8000 });
  await dom.locator('#password[type="text"]').waitFor({ timeout: 8000 });
  await eventually(async () => (await projectedPassword.inputValue({ timeout: 1000 })) === probeValue,
    "Projected password did not follow the source's visible reveal", 40);
  await viewer.waitForFunction(() => document.activeElement?.type === "text", {}, { timeout: 8000 });
  assert.equal(plaintextAfterReveal, true, "Source-visible revealed password was not projected faithfully");
  const extendedValue = `${probeValue}+`;
  await viewer.keyboard.type("+");
  await source.waitForFunction(value => document.querySelector("#password").value === value, extendedValue, { timeout: 8000 });
  await eventually(async () => (await projectedPassword.inputValue({ timeout: 1000 })) === extendedValue,
    "Projected revealed password did not accept editing", 40);
  assert.equal(await viewer.evaluate(() => document.activeElement?.type), "text");
  passwordPhase = "hidden";
  await click(dom.locator("#eye"));
  await dom.locator('#password[type="password"]').waitFor({ timeout: 8000 });
  await viewer.waitForFunction(() => document.activeElement?.type === "password", {}, { timeout: 8000 });
  await eventually(async () => {
    const value = await projectedPassword.inputValue({ timeout: 1000 });
    return value.length === extendedValue.length && /^\*+$/.test(value) ? value : undefined;
  }, "Projected password did not follow the source's re-mask", 40);
  await readSource(`(() => {
    const marker = document.createElement("div");
    marker.id = "remask-projection-marker";
    marker.textContent = "Remask propagated";
    document.body.append(marker);
    return true;
  })()`);
  await dom.locator("#remask-projection-marker").waitFor({ timeout: 8000 });
  assert.equal(plaintextAfterHide, false, "Re-masked password leaked plaintext after the source hid it");
  t.diagnostic("Native password masking and source-visible reveal followed the source document");

  const nextPageMark = await projectionMessageCount(viewer);
  await click(dom.locator("#next-page"));
  await dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  await projectionReadySince(viewer, nextPageMark,
    "Projection viewer did not report readiness after the source navigated to the next page");
  await waitForResponsiveLayout();
  t.diagnostic("Native responsive projection followed the viewer viewport without horizontal overflow");

  await click(dom.locator("#modal-open"));
  const modal = dom.locator("dialog[open]");
  await modal.waitFor({ timeout: 8000 });
  await click(modal.getByRole("button", { name: "Close site modal" }));
  await modal.waitFor({ state: "hidden", timeout: 8000 });
  t.diagnostic("The live site modal opened and closed");

  const sameOriginFrame = dom.frameLocator('iframe[title="Same origin"]');
  await click(sameOriginFrame.locator("#embedded-text"));
  await viewer.waitForFunction(() => document.activeElement?.type === "text", {}, { timeout: 8000 });
  await viewer.keyboard.type("Same-origin input");
  const sourceInput = source.frameLocator('iframe[title="Same origin"]').locator("#embedded-text");
  await eventually(async () => (await sourceInput.inputValue({ timeout: 1000 })) === "Same-origin input",
    "Source frame did not receive normal text input", 40);

  await viewer.keyboard.press("Home");
  await viewer.keyboard.type("Edited: ");
  const editedText = "Edited: Same-origin input";
  await eventually(async () => (await sourceInput.inputValue({ timeout: 1000 })) === editedText,
    "Projected keyboard editing did not use the source caret", 40);
  t.diagnostic("Live modal and same-origin caret editing completed");

  const savedSelection = dom.getByRole("button", { name: "Selection saved", pressed: true });
  await click(dom.locator("#state"));
  await savedSelection.waitFor({ timeout: 8000 });
  const requestsBeforeRefresh = nextPageRequests;
  activeControllers.clear();
  await viewer.reload({ waitUntil: "domcontentloaded" });
  await savedSelection.waitFor({ timeout: 8000 });
  assert.equal(nextPageRequests, requestsBeforeRefresh);
  assert.equal(await sourceInput.inputValue(), editedText);
  await eventually(async () => activeControllers.has(targetInfo.targetId),
    "Viewer refresh did not reacquire the original source controller");
  await projectionReadySince(viewer, 0,
    "Projection viewer did not report readiness after its refresh");
  await waitForResponsiveLayout();
  t.diagnostic("Viewer reconnect retained source DOM, form state and controller");

  const popupOpenMark = await projectionMessageCount(viewer);
  const [popup] = await Promise.all([
    source.waitForEvent("popup", { timeout: 8000 }),
    click(dom.locator("#popup-open")),
  ]);
  await dom.getByRole("heading", { name: "Site popup" }).waitFor({ timeout: 8000 });
  await projectionReadySince(viewer, popupOpenMark,
    "Projection viewer did not report readiness after switching to the site popup");
  const popupCdp = await popup.context().newCDPSession(popup);
  const { targetInfo: popupTarget } = await popupCdp.send("Target.getTargetInfo");
  await popupCdp.detach();
  await eventually(async () => activeControllers.has(popupTarget.targetId),
    "Source popup did not acquire the live controller automatically", 40);
  const closePopup = dom.getByRole("button", { name: "Close from site" });
  const popupCloseMark = await projectionMessageCount(viewer);
  await Promise.all([
    popup.waitForEvent("close", { timeout: 8000 }),
    click(closePopup),
  ]);
  await savedSelection.waitFor({ timeout: 8000 });
  await eventually(async () => activeControllers.has(targetInfo.targetId),
    "Closing the popup did not restore the original source controller", 40);
  await projectionReadySince(viewer, popupCloseMark,
    "Projection viewer did not report readiness after returning from the site popup");
  t.diagnostic("Source popup was projected, controlled, closed and returned to the original tab");

  const rootNavigationMark = await projectionMessageCount(viewer);
  await click(dom.locator("#site-back"));
  await eventually(async () => new URL(source.url()).pathname === "/",
    `Site-driven root navigation did not reach source (url=${source.url()})`, 40);
  await dom.getByRole("heading", { name: "Source website" }).waitFor({ timeout: 8000 });
  assert.equal(new URL(source.url()).pathname, "/");
  await projectionReadySince(viewer, rootNavigationMark,
    "Projection viewer did not report readiness after site-driven root navigation");
  t.diagnostic("Source and projection completed site-driven navigation to the source root");
  await eventually(async () => activeControllers.has(targetInfo.targetId),
    "Original source controller did not resume after site-driven navigation", 40);
  const continueNavigationMark = await projectionMessageCount(viewer);
  await click(dom.locator("#site-continue"));
  await dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  assert.equal(new URL(source.url()).pathname, "/next");
  await projectionReadySince(viewer, continueNavigationMark,
    "Projection viewer did not report readiness after site-driven next navigation");
  t.diagnostic("Source and projection completed site-driven navigation back to the next page");
  await click(dom.locator("#state"));
  await savedSelection.waitFor({ timeout: 8000 });

  await wheel(dom.locator("#nested"), 220);
  await eventually(async () => await readSource('document.querySelector("#nested").scrollTop') > 30,
    "Wheel did not scroll the source nested container", 40);
  await eventually(async () => (await projectedScroll()).nested > 30,
    "Wheel did not scroll the projected nested container", 40);
  await wheel(dom.locator("#page-scroll-target"), 220);
  await eventually(async () => await readSource("scrollY") > 30,
    "Wheel did not scroll the source document", 40);
  await eventually(async () => (await projectedScroll()).page > 30,
    "Wheel did not scroll the projected document", 40);
  t.diagnostic("Native wheel input scrolled both the nested source container and the source page");
  await source.evaluate(() => {
    document.querySelector("#nested").scrollTop = 0;
    window.scrollTo(0, 0);
  });
  await eventually(async () => {
    const state = await readSource(
      '({ nested: document.querySelector("#nested").scrollTop, page: window.scrollY })');
    return state.nested === 0 && state.page === 0 ? true : undefined;
  }, "Source scroll positions did not reset before the touch gesture", 40);
  await eventually(async () => {
    const state = await projectedScroll();
    return state.nested === 0 && state.page === 0 ? state : undefined;
  }, "Projected scroll positions did not reset before the touch gesture", 40);
  await source.evaluate(() => {
    window.__vitreumScrollEndCount = 0;
    window.addEventListener("scrollend", () => { window.__vitreumScrollEndCount += 1; }, true);
  });
  await swipe(dom.locator("#nested"));
  await eventually(async () => await readSource('document.querySelector("#nested").scrollTop') > 30,
    "Touch swipe did not scroll the source nested container", 60);
  await eventually(async () => (await projectedScroll()).nested > 30,
    "Touch swipe did not scroll the projected nested container", 60);
  await eventually(async () => (await readSource("window.__vitreumScrollEndCount")) > 0,
    "Touch swipe did not finish native scrollend in the nested source container", 60);
  await source.evaluate(() => window.scrollTo(0, 0));
  await eventually(async () => (await readSource("scrollY")) === 0 ? true : undefined,
    "Source page scroll position did not reset before the page swipe", 40);
  await eventually(async () => (await projectedScroll()).page === 0,
    "Projected page scroll position did not reset before the page swipe", 40);
  const scrollEndBeforePageSwipe = await readSource("window.__vitreumScrollEndCount");
  await swipe(dom.locator("#page-scroll-target"));
  await eventually(async () => await readSource("scrollY") > 30,
    "Touch swipe did not scroll the source document", 60);
  await eventually(async () => (await projectedScroll()).page > 30,
    "Touch swipe did not scroll the projected document", 60);
  await eventually(async () =>
    (await readSource("window.__vitreumScrollEndCount")) > scrollEndBeforePageSwipe,
  "Touch swipe did not finish native scrollend on the source document", 60);
  t.diagnostic("Native touch swipes scrolled both the nested source container and the source page");
  await source.evaluate(() => window.scrollTo(0, 0));
  await eventually(async () => (await readSource("scrollY")) === 0 ? true : undefined,
    "Source page scroll position did not reset before the additional viewer connected", 40);
  await eventually(async () => (await projectedScroll()).page === 0,
    "Projected page scroll position did not reset before the additional viewer connected", 40);
  const afterTouch = await sourceLayout();
  assert.equal(afterTouch.coarse, false);
  assert.equal(afterTouch.touchEvents, false);
  assert.equal(afterTouch.touchPoints, 0);
  assert.equal(afterTouch.userAgent, nativeIdentity.userAgent);
  assert.ok(resourceStatuses.length >= 2, `Expected projected resource requests, saw ${resourceStatuses.length}`);
  assert.deepEqual([...new Set(resourceStatuses)], [200]);

  const beforeDisconnect = await readSource(
    '({ path: location.pathname, pressed: document.querySelector("#state")?.getAttribute("aria-pressed"), nested: document.querySelector("#nested")?.scrollTop })');
  assert.equal(beforeDisconnect.path, "/next");
  assert.equal(beforeDisconnect.pressed, "true");
  const expectedViewerStateUrl = `/v1/browser/${profileId}/viewer-state`;
  const latestViewerCount = () => viewerStates.at(-1)?.body?.viewerCount;
  await eventually(
    async () => viewerStates.length >= 2 && latestViewerCount() === 1 &&
      viewerStates[0].status === 503 && viewerStates[1].status === 200 &&
      viewerStates[0].body.revision === viewerStates[1].body.revision &&
      viewerStates[0].body.viewerCount === 1,
    "Projection relay did not acknowledge the initial viewer count after retrying",
  );
  const sessionEpoch = viewerStates[0].body.epoch;
  assert.equal(viewerStates.every(entry => Number.isInteger(entry.body.viewerCount) &&
    entry.body.viewerCount >= 0 && Number.isInteger(entry.body.revision) &&
    entry.body.revision >= 1 && entry.body.epoch === sessionEpoch &&
    entry.body.projectionPath === projectionPath && !("connected" in entry.body)), true);
  assert.equal(viewerStates.slice(1).every(entry => entry.status === 200), true);
  assert.equal(viewerStates.every((entry, index) =>
    index === 0 || entry.body.revision >= viewerStates[index - 1].body.revision), true);

  const secondViewer = await context.newPage();
  await secondViewer.addInitScript(installViewerProbe);
  const secondControllers = new Set();
  const secondWire = [];
  const secondPageErrors = [];
  secondViewer.on("pageerror", error => {
    secondPageErrors.push(String(error?.message ?? error).slice(0, 200));
    if (secondPageErrors.length > 10) secondPageErrors.shift();
  });
  secondViewer.on("console", message => {
    if (message.type() !== "error") return;
    secondPageErrors.push(message.text().slice(0, 200));
    if (secondPageErrors.length > 10) secondPageErrors.shift();
  });
  secondViewer.on("websocket", socket => {
    socket.on("framesent", ({ payload }) => pushWire(secondWire, summarizeWire("sent", payload)));
    socket.on("framereceived", ({ payload }) => {
      pushWire(secondWire, summarizeWire("received", payload));
      if (typeof payload !== "string" || !payload.includes('"type":"control"')) return;
      const message = JSON.parse(payload);
      if (message.type === "control") {
        if (message.active) secondControllers.add(message.target);
        else secondControllers.delete(message.target);
      }
    });
  });
  await secondViewer.goto(origin + projectionPath);
  const secondDom = secondViewer.frameLocator("#projection iframe").first();
  await secondDom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 12000 });
  await eventually(
    async () => latestViewerCount() === 2,
    "Projection relay did not count both native viewers on one projection",
  );
  await eventually(
    async () => secondControllers.has(targetInfo.targetId) && !activeControllers.has(targetInfo.targetId),
    "Second tab did not receive the shared source controller without errors",
  );
  await projectionReadySince(secondViewer, 0,
    "Second tab projection viewer did not report readiness after taking control");
  let secondClickPoint;
  const secondModal = secondDom.locator("dialog[open]");
  try {
    await secondViewer.bringToFront();
    secondClickPoint = await projectedPoint(secondViewer, secondDom.locator("#modal-open"), "second tab modal button");
    await secondViewer.mouse.click(secondClickPoint.x, secondClickPoint.y);
    await secondModal.waitFor({ timeout: 8000 });
    await clickOn(secondViewer, secondModal.getByRole("button", { name: "Close site modal" }),
      "second tab modal close button");
    await secondModal.waitFor({ state: "hidden", timeout: 8000 });
  } catch (error) {
    const safe = async fn => {
      try { return await fn(); } catch (failure) { return { captureError: String(failure?.message ?? failure).slice(0, 200) }; }
    };
    const diagnostics = await safe(async () => ({
      clickPoint: secondClickPoint ?? null,
      activeControllers: [...activeControllers],
      secondControllers: [...secondControllers],
      viewerMessages: await projectionMessages(viewer),
      secondViewerMessages: await projectionMessages(secondViewer),
      viewerWindowEvents: await viewer.evaluate(() => window.__vitreumProjectionWindowEvents ?? []),
      secondViewerWindowEvents: await secondViewer.evaluate(() => window.__vitreumProjectionWindowEvents ?? []),
      viewerWire,
      secondWire,
      source: await safe(() => readSource(
        '({ path: location.pathname, width: innerWidth, height: innerHeight, dialogs: Array.from(document.querySelectorAll("dialog")).map(node => ({ open: node.open, modal: node.matches(":modal") })), active: { tag: document.activeElement?.tagName, id: document.activeElement?.id } })')),
      outer: await safe(() => secondViewer.evaluate(point => {
        const projection = document.querySelector("#projection");
        const iframe = projection?.querySelector("iframe");
        const surface = projection?.querySelector(".floe-input-surface");
        const viewport = document.querySelector(".floe-viewport");
        const rect = element => element ? { x: element.getBoundingClientRect().x, y: element.getBoundingClientRect().y, width: element.getBoundingClientRect().width, height: element.getBoundingClientRect().height } : null;
        const hit = point ? document.elementFromPoint(point.x, point.y) : null;
        return {
          size: [innerWidth, innerHeight], scroll: [document.documentElement.scrollWidth, document.documentElement.clientWidth],
          projection: rect(projection), iframe: rect(iframe), iframeCount: projection?.querySelectorAll("iframe").length ?? 0,
          iframeStyle: iframe ? { visibility: getComputedStyle(iframe).visibility, opacity: getComputedStyle(iframe).opacity, pointerEvents: getComputedStyle(iframe).pointerEvents } : null,
          surface: rect(surface), surfaceStyle: surface ? { pointerEvents: getComputedStyle(surface).pointerEvents, visibility: getComputedStyle(surface).visibility, opacity: getComputedStyle(surface).opacity } : null,
          viewportMode: viewport?.dataset?.viewportMode ?? null,
          active: { tag: document.activeElement?.tagName, class: document.activeElement?.className },
          hitAtClick: hit ? { tag: hit.tagName, class: hit.className } : null,
        };
      }, secondClickPoint ?? null)),
      replay: await safe(() => secondDom.locator("html").evaluate(root => {
        const replayWindow = root.ownerDocument.defaultView;
        const dialog = root.querySelector("dialog");
        const button = root.querySelector("#modal-open");
        const rect = node => node ? { x: node.getBoundingClientRect().x, y: node.getBoundingClientRect().y, width: node.getBoundingClientRect().width, height: node.getBoundingClientRect().height } : null;
        return {
          size: [replayWindow?.innerWidth, replayWindow?.innerHeight], scroll: [root.scrollWidth, root.clientWidth],
          button: rect(button), dialog: dialog ? { open: dialog.open, modal: dialog.matches(":modal"), rect: rect(dialog) } : null,
          dialogCount: root.querySelectorAll("dialog[open]").length,
          active: { tag: root.ownerDocument.activeElement?.tagName, id: root.ownerDocument.activeElement?.id },
          visibility: root.ownerDocument.visibilityState,
        };
      })),
      pageErrors: secondPageErrors,
      viewerStates: viewerStates.slice(-6).map(entry => ({ status: entry.status, viewerCount: entry.body?.viewerCount, revision: entry.body?.revision })),
      relayLogs: relayLogs.slice(-80),
    }));
    throw new Error(`${error.message}\nsecond tab diagnostics: ${JSON.stringify(diagnostics)}`);
  }

  await viewer.bringToFront();
  await click(dom.getByRole("heading", { name: "Next page" }));
  await eventually(
    async () => activeControllers.has(targetInfo.targetId) && !secondControllers.has(targetInfo.targetId),
    "First tab did not regain the shared source controller when activated",
  );
  await click(dom.locator("#modal-open"));
  await modal.waitFor({ timeout: 8000 });
  await click(modal.getByRole("button", { name: "Close site modal" }));
  await modal.waitFor({ state: "hidden", timeout: 8000 });
  t.diagnostic("Two tabs observed one source projection and hand off the native input controller");

  await viewer.close();
  assert.equal(source.isClosed(), false);
  assert.equal(await readSource("location.pathname"), "/next");
  await eventually(
    async () => latestViewerCount() === 1,
    "Projection relay did not keep the viewer count at one after closing the first tab",
  );
  await secondViewer.close();
  await eventually(
    async () => latestViewerCount() === 0,
    "Projection relay did not notify the bridge when the last native viewer disconnected",
  );
  assert.equal(source.isClosed(), false);
  const statesBeforeStop = viewerStates.length;
  const stop = await fetch(`${origin}/internal/stop`, { method: "POST",
    headers: { "X-Vitreum-Browser-Bridge-Secret": bridgeSecret } });
  assert.equal(stop.status, 200);
  assert.equal(source.isClosed(), false);
  assert.equal(await readSource("location.pathname"), "/next");
  assert.equal(viewerStates.length, statesBeforeStop);
  const restart = await fetch(`${origin}/internal/start`, { method: "POST",
    headers: { "X-Vitreum-Browser-Bridge-Secret": bridgeSecret },
    body: JSON.stringify({ debuggingPort, targetId: targetInfo.targetId, profileId, width: 390, height: 844 }) });
  assert.equal(restart.status, 200);
  const restarted = await restart.json();
  const resumedViewer = await context.newPage();
  await resumedViewer.addInitScript(installViewerProbe);
  await resumedViewer.goto(origin + restarted.projectionPath);
  const resumedDom = resumedViewer.frameLocator("#projection iframe").first();
  await resumedDom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 12000 });
  await projectionReadySince(resumedViewer, 0,
    "Resumed projection viewer did not report readiness after reprojection");
  await eventually(
    async () => latestViewerCount() === 1 && viewerStates.at(-1).body.revision === 1 &&
      viewerStates.at(-1).body.epoch !== sessionEpoch &&
      viewerStates.at(-1).body.projectionPath === restarted.projectionPath,
    "Projection relay did not notify the bridge about the reconnected native viewer with a fresh session epoch",
  );
  assert.equal(await readSource("location.pathname"), "/next");
  assert.equal(await readSource('document.querySelector("#state").getAttribute("aria-pressed")'), "true");
  assert.equal(await readSource('document.querySelector("#nested").scrollTop') > 30, true);
  assert.deepEqual(viewerStates.map(entry => ({
    method: entry.method, url: entry.url, secret: entry.secret,
  })), Array.from({ length: viewerStates.length }, () => ({
    method: "POST", url: expectedViewerStateUrl, secret: bridgeSecret,
  })));
  const statesBeforeScopedStop = viewerStates.length;
  const unknownStop = await fetch(`${origin}/internal/stop`, { method: "POST",
    headers: { "X-Vitreum-Browser-Bridge-Secret": bridgeSecret },
    body: JSON.stringify({ projectionPath: `${restarted.projectionPath}-missing` }) });
  assert.equal(unknownStop.status, 200);
  assert.equal((await unknownStop.json()).stopped, false);
  assert.equal(source.isClosed(), false);
  assert.equal(await readSource("location.pathname"), "/next");
  const scopedStop = await fetch(`${origin}/internal/stop`, { method: "POST",
    headers: { "X-Vitreum-Browser-Bridge-Secret": bridgeSecret },
    body: JSON.stringify({ projectionPath: restarted.projectionPath }) });
  assert.equal(scopedStop.status, 200);
  assert.equal((await scopedStop.json()).stopped, true);
  assert.equal(source.isClosed(), false);
  assert.equal(await readSource("location.pathname"), "/next");
  assert.equal(viewerStates.length, statesBeforeScopedStop);
  t.diagnostic("Viewer count notifications, shared multi-tab projection, controller handoff and relay stop preserved the live source tab and DOM state across reprojection");
});
