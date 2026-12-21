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

test("FloeBrowser projects a fixed desktop DOM with native fit and keeps the source tab alive", { timeout: 190000 }, async t => {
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
    body: JSON.stringify({ debuggingPort, targetId: targetInfo.targetId, profileId }) });
  assert.equal(start.status, 200);
  console.info("DOM relay attached to the Vitreum-owned fixture target");
  const { projectionPath } = await start.json();
  assert.equal((await fetch(origin + projectionPath)).status, 403);

  const initialLayout = await eventually(async () => {
    const viewport = await sourceLayout();
    return viewport?.width === 1280 && viewport.height === 800 ? viewport : undefined;
  }, "Source viewport did not use the fixed desktop viewport before viewer connection", 60);
  assert.deepEqual({
    width: initialLayout.width, height: initialLayout.height,
    layoutWidth: initialLayout.layoutWidth, coarse: initialLayout.coarse,
    anyCoarse: initialLayout.anyCoarse, touchEvents: initialLayout.touchEvents,
    touchPoints: initialLayout.touchPoints, userAgent: initialLayout.userAgent,
    mobileHint: initialLayout.mobileHint,
  }, {
    width: 1280, height: 800, layoutWidth: 640, coarse: false,
    anyCoarse: false, touchEvents: false, touchPoints: 0,
    userAgent: nativeIdentity.userAgent, mobileHint: nativeIdentity.mobile,
  });

  viewerBrowser = await chromium.launch({ executablePath, timeout: 10000 });
  const context = await viewerBrowser.newContext({
    viewport: { width: 1280, height: 800 },
  });
  await context.addCookies([{ name: "fixture", value: "authorized", url: origin }]);
  context.setDefaultTimeout(10000);
  const installViewerProbe = () => {
    window.__vitreumProjectionMessages = [];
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
  const viewer = await context.newPage();
  await viewer.addInitScript(installViewerProbe);
  const probeValue = "fixture-only-password";
  let passwordPhase = "before";
  let plaintextBeforeReveal = false;
  let plaintextAfterReveal = false;
  let plaintextAfterHide = false;
  const resourceStatuses = [];
  const activeControllers = new Set();
  viewer.on("response", response => {
    if (response.url().includes(`${projectionPath}/resource/`)) resourceStatuses.push(response.status());
  });
  viewer.on("websocket", socket => {
    socket.on("framereceived", ({ payload }) => {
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

  const SOURCE_VIEWPORT = { width: 1280, height: 800 };
  const cdpSessions = new WeakMap();
  async function cdpForPage(page) {
    let session = cdpSessions.get(page);
    if (!session) {
      session = await page.context().newCDPSession(page);
      cdpSessions.set(page, session);
    }
    return session;
  }

  async function projectedPoint(page, locator, label = "projected target") {
    await locator.waitFor({ state: "visible", timeout: 8000 });
    const mapped = await locator.evaluate(element => {
      const rect = element.getBoundingClientRect();
      if (!rect.width || !rect.height) return undefined;
      // Convert through each same-origin frame boundary, including native fit's
      // CSS scale on the fixed source iframe.
      let x = rect.x + rect.width / 2;
      let y = rect.y + Math.min(rect.height / 2, 24);
      for (let win = element.ownerDocument.defaultView; win?.frameElement; win = win.frameElement.ownerDocument.defaultView) {
        const frame = win.frameElement;
        const bounds = frame.getBoundingClientRect();
        const scaleX = bounds.width / (frame.offsetWidth || 1);
        const scaleY = bounds.height / (frame.offsetHeight || 1);
        x = bounds.x + (frame.clientLeft + x) * scaleX;
        y = bounds.y + (frame.clientTop + y) * scaleY;
      }
      return { x, y, width: rect.width, height: rect.height };
    });
    assert.ok(mapped && mapped.width > 0 && mapped.height > 0, `${label} has no visible bounding box`);
    const viewport = page.viewportSize();
    assert.ok(viewport, `${label} requires a sized viewer viewport`);
    const point = { x: mapped.x, y: mapped.y };
    assert.ok(
      point.x >= 0 && point.x <= viewport.width && point.y >= 0 && point.y <= viewport.height,
      `${label} is outside the viewer viewport bounds: point=(${point.x}, ${point.y}) viewport=${viewport.width}x${viewport.height} box=${JSON.stringify(mapped)}`,
    );
    const hit = await page.evaluate(({ x, y }) => {
      const element = document.elementFromPoint(x, y);
      const activeFrame = document.querySelector(".floe-viewport .floe-projection:not([aria-hidden]) iframe");
      return Boolean(element?.closest?.(".floe-input-surface") || (activeFrame && element === activeFrame));
    }, point);
    assert.equal(hit, true, `${label} hit target is not the native projection input surface`);
    return point;
  }

  async function touchTapAt(page, point) {
    const session = await cdpForPage(page);
    await session.send("Input.dispatchTouchEvent", {
      type: "touchStart",
      touchPoints: [{ ...point, id: 1, radiusX: 1, radiusY: 1, force: 1 }],
    });
    await session.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
  }

  async function clickOn(page, locator, label = "projected target") {
    const point = await projectedPoint(page, locator, label);
    const coarse = await page.evaluate(() => matchMedia("(pointer: coarse)").matches);
    if (coarse) {
      await touchTapAt(page, point);
      return;
    }
    await page.mouse.click(point.x, point.y);
  }

  async function click(locator) {
    await clickOn(viewer, locator);
  }

  function expectedFitTransform(viewport) {
    const scale = Math.min(1, viewport.width / SOURCE_VIEWPORT.width, viewport.height / SOURCE_VIEWPORT.height);
    return {
      scale,
      left: Math.max(0, (viewport.width - SOURCE_VIEWPORT.width * scale) / 2),
      top: Math.max(0, (viewport.height - SOURCE_VIEWPORT.height * scale) / 2),
      width: SOURCE_VIEWPORT.width * scale,
      height: SOURCE_VIEWPORT.height * scale,
    };
  }

  async function waitForFitLayout(page = viewer, pageDom = dom) {
    await eventually(async () => {
      const source = await sourceLayout();
      const fixedLayout = source?.layoutWidth === undefined || source.layoutWidth === 640;
      return source?.width === SOURCE_VIEWPORT.width && source.height === SOURCE_VIEWPORT.height &&
        fixedLayout && source.narrow === false ? source : undefined;
    }, "Source viewport did not keep the fixed desktop layout", 60);
    return eventually(async () => {
      const viewport = page.viewportSize();
      const metrics = await page.evaluate(() => {
        const container = document.querySelector(".floe-viewport");
        const surface = container?.querySelector(".floe-projection:not([aria-hidden])");
        const iframe = surface?.querySelector("iframe");
        if (!container || !surface || !iframe) return undefined;
        const rect = surface.getBoundingClientRect();
        const containerRect = container.getBoundingClientRect();
        const outer = document.documentElement;
        return {
          viewportMode: container.dataset.viewportMode,
          containerWidth: container.clientWidth,
          containerHeight: container.clientHeight,
          containerLeft: containerRect.left,
          containerTop: containerRect.top,
          surfaceWidth: parseFloat(surface.style.width),
          surfaceHeight: parseFloat(surface.style.height),
          surfaceLeft: parseFloat(surface.style.left),
          surfaceTop: parseFloat(surface.style.top),
          rect: { x: rect.x, y: rect.y, width: rect.width, height: rect.height },
          iframeWidth: Number(iframe.getAttribute("width")),
          iframeHeight: Number(iframe.getAttribute("height")),
          outerScrollWidth: outer.scrollWidth,
          outerClientWidth: outer.clientWidth,
        };
      }).catch(() => undefined);
      if (!metrics) return undefined;
      const expected = expectedFitTransform(viewport);
      const close = (actual, wanted) => Math.abs(actual - wanted) <= 1;
      const replay = await pageDom.locator("html").evaluate(root => {
        const replayWindow = root.ownerDocument.defaultView;
        return {
          width: replayWindow?.innerWidth,
          height: replayWindow?.innerHeight,
          scrollWidth: root.scrollWidth,
          clientWidth: root.clientWidth,
        };
      }).catch(() => undefined);
      if (!replay) return undefined;
      const valid =
        metrics.viewportMode === "fit" &&
        metrics.containerWidth === viewport.width && metrics.containerHeight === viewport.height &&
        metrics.iframeWidth === SOURCE_VIEWPORT.width && metrics.iframeHeight === SOURCE_VIEWPORT.height &&
        metrics.surfaceWidth === SOURCE_VIEWPORT.width && metrics.surfaceHeight === SOURCE_VIEWPORT.height &&
        close(metrics.surfaceLeft, expected.left) && close(metrics.surfaceTop, expected.top) &&
        close(metrics.rect.x - metrics.containerLeft, expected.left) &&
        close(metrics.rect.y - metrics.containerTop, expected.top) &&
        close(metrics.rect.width, expected.width) && close(metrics.rect.height, expected.height) &&
        replay.width === SOURCE_VIEWPORT.width && replay.height === SOURCE_VIEWPORT.height &&
        replay.scrollWidth <= replay.clientWidth + 1 &&
        metrics.outerScrollWidth <= metrics.outerClientWidth + 1;
      return valid ? { ...metrics, expected, replay } : undefined;
    }, "Projection fit did not match the fixed desktop source inside the viewer container", 60);
  }

  async function activateSharedViewer(page, pageDom, ownsControl, label) {
    await page.bringToFront();
    // The native client intentionally ignores input until this viewer owns
    // control. Click inert page content to request the controller, then wait
    // for arbitration and native fit layout before projecting actions.
    await clickOn(page, pageDom.getByRole("heading", { name: "Next page" }), `${label} activation`);
    await eventually(ownsControl, `${label} did not hold the shared source controller after activation`);
    await waitForFitLayout(page, pageDom);
  }

  async function wheel(locator, deltaY) {
    const point = await projectedPoint(viewer, locator, "projected scroll target");
    await viewer.mouse.move(point.x, point.y);
    await viewer.mouse.wheel(0, deltaY);
  }

  const projectedScroll = (pageDom = dom) => pageDom.locator("#nested").evaluate(node => ({
    nested: node.scrollTop,
    page: window.scrollY,
  }));

  async function touchStartPoint(locator, page = viewer) {
    return projectedPoint(page, locator, "projected touch target");
  }

  async function swipeOn(page, locator, distance = 140) {
    const start = await touchStartPoint(locator, page);
    const session = await cdpForPage(page);
    await session.send("Input.dispatchTouchEvent", {
      type: "touchStart",
      touchPoints: [{ ...start, id: 1, radiusX: 1, radiusY: 1, force: 1 }],
    });
    const steps = 6;
    for (let step = 1; step <= steps; step++) {
      await session.send("Input.dispatchTouchEvent", {
        type: "touchMove",
        touchPoints: [{ x: start.x, y: start.y - (distance * step) / steps, id: 1, radiusX: 1, radiusY: 1, force: 1 }],
      });
    }
    await session.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
    return { start, end: { x: start.x, y: start.y - distance } };
  }

  const desktopLayout = await eventually(async () => {
    const viewport = await sourceLayout();
    return viewport?.width === SOURCE_VIEWPORT.width && viewport.height === SOURCE_VIEWPORT.height &&
      viewport.layoutWidth === 640 && !viewport.narrow ? viewport : undefined;
  }, "Source viewport did not keep the fixed desktop layout", 60);
  assert.deepEqual({
    width: desktopLayout.width, height: desktopLayout.height,
    layoutWidth: desktopLayout.layoutWidth, narrow: desktopLayout.narrow,
  }, { width: 1280, height: 800, layoutWidth: 640, narrow: false });
  assert.equal(desktopLayout.coarse, false, "Fixed desktop source must not enable touch pointer emulation");
  assert.equal(desktopLayout.anyCoarse, false, "Fixed desktop source must not advertise any coarse pointer");
  assert.equal(desktopLayout.touchEvents, false, "Fixed desktop source must not expose touch events capability");
  assert.equal(desktopLayout.touchPoints, 0, "Fixed desktop source must not advertise touch points");
  assert.equal(desktopLayout.userAgent, nativeIdentity.userAgent, "Fixed desktop source must preserve native desktop Chrome UA");
  assert.equal(desktopLayout.platform, nativeIdentity.platform, "Fixed desktop source must preserve native Chrome platform");
  assert.equal(desktopLayout.language, nativeIdentity.language, "Fixed desktop source must preserve native Chrome language");
  assert.equal(desktopLayout.mobileHint, nativeIdentity.mobile, "Fixed desktop source must preserve native UA-CH mobile hint");
  assert.equal(/Android|Mobile/i.test(desktopLayout.userAgent), false, "Fixed desktop source must not spoof a mobile or Android fingerprint");
  await waitForFitLayout();
  await viewer.setViewportSize({ width: 390, height: 844 });
  const mobileFit = await waitForFitLayout();
  assert.ok(Math.abs(mobileFit.rect.width - 390) <= 1, `Expected fitted width 390, saw ${mobileFit.rect.width}`);
  assert.ok(Math.abs(mobileFit.rect.height - 243.75) <= 1, `Expected fitted height 243.75, saw ${mobileFit.rect.height}`);
  assert.ok(Math.abs(mobileFit.rect.x - mobileFit.containerLeft) <= 1);
  assert.ok(Math.abs((mobileFit.rect.y - mobileFit.containerTop) - 300.125) <= 1);
  await viewer.setViewportSize({ width: 1280, height: 800 });
  const desktopFit = await waitForFitLayout();
  assert.ok(Math.abs(desktopFit.rect.width - 1280) <= 1);
  assert.ok(Math.abs(desktopFit.rect.height - 800) <= 1);
  assert.ok(Math.abs(desktopFit.rect.x - desktopFit.containerLeft) <= 1);
  assert.ok(Math.abs(desktopFit.rect.y - desktopFit.containerTop) <= 1);
  await viewer.setViewportSize({ width: 390, height: 600 });
  const mobileFitAgain = await waitForFitLayout();
  assert.ok(Math.abs(mobileFitAgain.rect.width - 390) <= 1);
  assert.ok(Math.abs(mobileFitAgain.rect.height - 243.75) <= 1);
  assert.ok(Math.abs((mobileFitAgain.rect.y - mobileFitAgain.containerTop) - 178.125) <= 1);
  await viewer.setViewportSize({ width: 1024, height: 768 });
  await viewer.setViewportSize({ width: 390, height: 600 });
  const rapidResizeFit = await waitForFitLayout();
  assert.ok(Math.abs(rapidResizeFit.rect.width - 390) <= 1);
  assert.ok(Math.abs(rapidResizeFit.rect.height - 243.75) <= 1);
  const fixedSourceAfterResize = await sourceLayout();
  assert.deepEqual({
    width: fixedSourceAfterResize.width, height: fixedSourceAfterResize.height,
    layoutWidth: fixedSourceAfterResize.layoutWidth, narrow: fixedSourceAfterResize.narrow,
  }, { width: 1280, height: 800, layoutWidth: 640, narrow: false });
  await viewer.setViewportSize({ width: 1280, height: 800 });
  await waitForFitLayout();
  t.diagnostic("Viewer fit scaled and centered the fixed desktop source without resizing or reflowing it");

  await click(dom.getByRole("heading", { name: "Source website" }));
  await eventually(async () => {
    const state = await viewer.evaluate(() => ({
      active: document.activeElement?.matches?.("textarea.floe-input-sink, .floe-input-proxy") ?? false,
      proxy: Boolean(document.querySelector(".floe-input-proxy")),
    }));
    return !state.active && !state.proxy ? true : undefined;
  }, "Clicking non-editable projected content engaged the input sink", 40);
  t.diagnostic("Clicking non-editable content kept the viewer input sink unfocused");

  const challengeImage = dom.locator("#challenge-image");
  await eventually(async () => {
    const state = await challengeImage.evaluate(image => ({ complete: image.complete, width: image.naturalWidth })).catch(() => undefined);
    return state?.complete && state.width === 24 ? state : undefined;
  }, "Cross-origin challenge image did not load through the projection resource route", 100);
  const challengeInput = dom.locator("#challenge-input");
  await click(challengeInput);
  await viewer.waitForFunction(() => document.activeElement?.type === "text", {}, { timeout: 8000 });
  await viewer.keyboard.type("fixture-answer");
  await click(dom.locator("#challenge-check"));
  await dom.getByText("Challenge accepted", { exact: true }).waitFor({ timeout: 8000 });
  assert.equal(await readSource('document.querySelector("#challenge-status").textContent'), "Challenge accepted");
  await eventually(async () => {
    const state = await viewer.evaluate(() => ({
      active: document.activeElement?.matches?.("textarea.floe-input-sink, .floe-input-proxy") ?? false,
      proxy: Boolean(document.querySelector(".floe-input-proxy")),
    }));
    return !state.active && !state.proxy ? true : undefined;
  }, "Clicking a non-editable check control left the input proxy engaged", 40);
  t.diagnostic("Interactive challenge-like content accepted projected input");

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
  await waitForFitLayout();
  t.diagnostic("Native fit projection followed the viewer viewport without horizontal overflow");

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
  await waitForFitLayout();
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
  await source.evaluate(() => window.scrollTo(0, 0));
  await eventually(async () => (await readSource("scrollY")) === 0 ? true : undefined,
    "Source page scroll position did not reset before the second viewer opened", 40);
  await eventually(async () => (await projectedScroll()).page === 0,
    "Projected page scroll position did not reset before the second viewer opened", 40);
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

  const mobileViewerContext = await viewerBrowser.newContext({
    viewport: { width: 390, height: 844 },
    isMobile: true,
    hasTouch: true,
  });
  await mobileViewerContext.addCookies([{ name: "fixture", value: "authorized", url: origin }]);
  mobileViewerContext.setDefaultTimeout(10000);
  const secondViewer = await mobileViewerContext.newPage();
  await secondViewer.addInitScript(installViewerProbe);
  const secondControllers = new Set();
  const swipeSent = [];
  const swipeAcks = [];
  const swipeOtherSent = [];
  const swipeIds = new Set();
  secondViewer.on("websocket", socket => {
    socket.on("framesent", ({ payload }) => {
      if (typeof payload !== "string") return;
      try {
        const message = JSON.parse(payload);
        if (message.type === "command" && message.action?.kind === "wheel") {
          swipeIds.add(message.id);
          swipeSent.push({ id: message.id, action: message.action });
        } else if (message.type === "command" && ["pointer", "text", "key", "release_input"].includes(message.action?.kind)) {
          swipeOtherSent.push({ id: message.id, kind: message.action.kind, phase: message.action.phase, button: message.action.button });
        }
      } catch { /* Ignore non-command frames. */ }
    });
    socket.on("framereceived", ({ payload }) => {
      if (typeof payload !== "string") return;
      let message;
      try { message = JSON.parse(payload); } catch { return; }
      if (message.type === "control") {
        if (message.active) secondControllers.add(message.target);
        else secondControllers.delete(message.target);
      } else if (message.type === "ack" && swipeIds.has(message.id)) {
        swipeAcks.push({ id: message.id, ok: message.ok, error: message.error });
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
  await activateSharedViewer(secondViewer, secondDom,
    async () => secondControllers.has(targetInfo.targetId) && !activeControllers.has(targetInfo.targetId),
    "Second tab");
  const secondMobileFit = await waitForFitLayout(secondViewer, secondDom);
  assert.ok(Math.abs(secondMobileFit.rect.width - 390) <= 1);
  assert.ok(Math.abs(secondMobileFit.rect.height - 243.75) <= 1);
  assert.ok(Math.abs((secondMobileFit.rect.y - secondMobileFit.containerTop) - 300.125) <= 1);
  await clickOn(secondViewer, secondDom.locator("#modal-open"), "second tab modal button");
  const secondModal = secondDom.locator("dialog[open]");
  await secondModal.waitFor({ timeout: 8000 });
  await clickOn(secondViewer, secondModal.getByRole("button", { name: "Close site modal" }),
    "second tab modal close button");
  await secondModal.waitFor({ state: "hidden", timeout: 8000 });
  t.diagnostic("Mobile coarse viewer tapped controls through the native replay iframe");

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
    const state = await projectedScroll(secondDom);
    return state.nested === 0 && state.page === 0 ? state : undefined;
  }, "Projected scroll positions did not reset before the touch gesture", 40);
  await source.evaluate(() => {
    window.__vitreumScrollEndCount = 0;
    window.addEventListener("scrollend", () => { window.__vitreumScrollEndCount += 1; }, true);
  });
  await secondDom.locator("html").evaluate(() => {
    const describe = node => {
      if (!node) return null;
      if (node.nodeType === 9) return "#document";
      if (node.nodeType !== 1) return node.nodeName;
      return `${node.tagName.toLowerCase()}${node.id ? "#" + node.id : ""}${node.className ? "." + String(node.className).replace(/\s+/g, ".") : ""}`;
    };
    const log = { events: [], scrolls: [], scrollends: [], frames: [] };
    window.__swipeLog = log;
    for (const type of ["pointerdown", "pointermove", "pointerup", "pointercancel", "touchstart", "touchmove", "touchend", "touchcancel"]) {
      document.addEventListener(type, event => {
        if (log.events.length < 60) log.events.push({
          type, pointerType: event.pointerType, primary: event.isPrimary,
          x: Math.round(event.clientX), y: Math.round(event.clientY),
          target: describe(event.target), touches: event.touches?.length,
          cancelable: event.cancelable, prevented: event.defaultPrevented,
        });
      }, { capture: true, passive: true });
    }
    document.addEventListener("scroll", event => {
      if (log.scrolls.length < 60) log.scrolls.push({
        target: describe(event.target),
        top: Math.round((event.target.scrollTop ?? window.scrollY) * 10) / 10,
        left: Math.round((event.target.scrollLeft ?? window.scrollX) * 10) / 10,
        pageTop: Math.round(window.scrollY * 10) / 10,
        nestedTop: document.querySelector("#nested")?.scrollTop,
      });
    }, { capture: true, passive: true });
    document.addEventListener("scrollend", event => {
      if (log.scrollends.length < 30) log.scrollends.push({ target: describe(event.target) });
    }, { capture: true, passive: true });
    const frame = window.frameElement;
    const frameRect = frame?.getBoundingClientRect();
    const nested = document.querySelector("#nested");
    const root = document.documentElement;
    const inner = nested?.firstElementChild;
    const styleSummary = node => node && {
      visibility: getComputedStyle(node).visibility,
      opacity: getComputedStyle(node).opacity,
      pointerEvents: getComputedStyle(node).pointerEvents,
      display: getComputedStyle(node).display,
      overflowY: getComputedStyle(node).overflowY,
      touchAction: getComputedStyle(node).touchAction,
    };
    const hitPoint = { x: window.innerWidth / 2, y: nested.getBoundingClientRect().y + 24 };
    const hitStack = points => points.slice(0, 12).map(node => ({
      node: describe(node),
      visibility: getComputedStyle(node).visibility,
      pointerEvents: getComputedStyle(node).pointerEvents,
    }));
    log.pre = {
      hitPoint,
      nestedRect: (() => {
        const rect = nested.getBoundingClientRect();
        return { x: rect.x, y: rect.y, width: rect.width, height: rect.height };
      })(),
      innerRect: (() => {
        const rect = inner.getBoundingClientRect();
        return { x: rect.x, y: rect.y, width: rect.width, height: rect.height };
      })(),
      elementFromPoint: describe(document.elementFromPoint(hitPoint.x, hitPoint.y)),
      elementsFromPoint: hitStack(document.elementsFromPoint(hitPoint.x, hitPoint.y)),
      styles: {
        html: styleSummary(root),
        body: styleSummary(document.body),
        nested: styleSummary(nested),
        inner: styleSummary(inner),
      },
      curtainStyles: [...document.querySelectorAll('style')]
        .filter(style => style.textContent.includes(':root'))
        .map(style => style.textContent.slice(0, 300)),
      scrollY: window.scrollY,
      nestedTop: nested.scrollTop,
    };
    log.frames.push({
      scrolling: frame?.getAttribute("scrolling"),
      framePointerEvents: frame?.style.pointerEvents,
      frameTouchAction: frame?.style.touchAction,
      frameRect: frameRect && { x: frameRect.x, y: frameRect.y, width: frameRect.width, height: frameRect.height },
      nested: nested && {
        top: nested.scrollTop, clientHeight: nested.clientHeight, scrollHeight: nested.scrollHeight,
        overflowY: getComputedStyle(nested).overflowY, touchAction: getComputedStyle(nested).touchAction,
      },
      root: {
        htmlOverflowX: getComputedStyle(root).overflowX, htmlOverflowY: getComputedStyle(root).overflowY,
        bodyOverflowX: getComputedStyle(document.body).overflowX, bodyOverflowY: getComputedStyle(document.body).overflowY,
        htmlTouchAction: getComputedStyle(root).touchAction, bodyTouchAction: getComputedStyle(document.body).touchAction,
        innerHeight: window.innerHeight, scrollHeight: root.scrollHeight,
      },
    });
  });
  let swipeStart;
  let preHost;
  try {
    const preStart = await touchStartPoint(secondDom.locator("#nested"), secondViewer);
    preHost = await secondViewer.evaluate(({ x, y }) => {
      const iframe = document.querySelector(".floe-viewport .floe-projection:not([aria-hidden]) iframe");
      if (!iframe)
        return { missing: true };
      const rect = iframe.getBoundingClientRect();
      const local = {
        x: (x - rect.left) * iframe.offsetWidth / rect.width,
        y: (y - rect.top) * iframe.offsetHeight / rect.height,
      };
      const doc = iframe.contentDocument;
      const nested = doc?.querySelector("#nested");
      const inner = nested?.firstElementChild;
      const describe = node => {
        if (!node) return null;
        return `${node.tagName?.toLowerCase() ?? node.nodeName}${node.id ? "#" + node.id : ""}`;
      };
      const summary = node => node && {
        visibility: getComputedStyle(node).visibility,
        opacity: getComputedStyle(node).opacity,
        pointerEvents: getComputedStyle(node).pointerEvents,
        overflowY: getComputedStyle(node).overflowY,
      };
      const nestedRect = nested?.getBoundingClientRect();
      const innerRect = inner?.getBoundingClientRect();
      return {
        frameRect: { x: rect.x, y: rect.y, width: rect.width, height: rect.height },
        offsetWidth: iframe.offsetWidth,
        offsetHeight: iframe.offsetHeight,
        local,
        nestedRect: nestedRect && { x: nestedRect.x, y: nestedRect.y, width: nestedRect.width, height: nestedRect.height },
        innerRect: innerRect && { x: innerRect.x, y: innerRect.y, width: innerRect.width, height: innerRect.height },
        elementFromPoint: describe(doc?.elementFromPoint(local.x, local.y)),
        elementsFromPoint: doc ? doc.elementsFromPoint(local.x, local.y).slice(0, 12).map(describe) : [],
        styles: {
          html: summary(doc?.documentElement),
          body: summary(doc?.body),
          nested: summary(nested),
          inner: summary(inner),
        },
        curtainStyles: doc ? [...doc.querySelectorAll("style")]
          .filter(style => style.textContent.includes(":root"))
          .map(style => style.textContent.slice(0, 300)) : [],
        scrollY: doc?.defaultView?.scrollY,
        nestedTop: nested?.scrollTop,
      };
    }, preStart);
    swipeStart = await swipeOn(secondViewer, secondDom.locator("#nested"));
    await eventually(async () => await readSource('document.querySelector("#nested").scrollTop') > 30,
      "Touch swipe did not scroll the source nested container", 60);
  } catch (error) {
    const replayLog = await secondDom.locator("html").evaluate(() => window.__swipeLog).catch(() => undefined);
    const projected = await projectedScroll(secondDom).catch(() => undefined);
    const sourceState = await readSource(
      '({ nested: document.querySelector("#nested")?.scrollTop, page: window.scrollY, scrollends: window.__vitreumScrollEndCount })').catch(() => undefined);
    const adapter = await secondViewer.evaluate(() => window.__vitreumTouchDebug).catch(() => undefined);
    console.error("SWIPE_DIAGNOSTIC", JSON.stringify({
      swipeStart, preHost, adapter, swipeSent, swipeAcks, swipeOtherSent, replayLog, projected, sourceState,
      relayTail: relayLogs.slice(-12),
    }));
    throw error;
  }
  await eventually(async () => (await projectedScroll(secondDom)).nested > 30,
    "Touch swipe did not scroll the projected nested container", 60);
  await eventually(async () => (await readSource("window.__vitreumScrollEndCount")) > 0,
    "Touch swipe did not finish native scrollend in the nested source container", 60);
  await source.evaluate(() => window.scrollTo(0, 0));
  await eventually(async () => (await readSource("scrollY")) === 0 ? true : undefined,
    "Source page scroll position did not reset before the page swipe", 40);
  await eventually(async () => (await projectedScroll(secondDom)).page === 0,
    "Projected page scroll position did not reset before the page swipe", 40);
  const scrollEndBeforePageSwipe = await readSource("window.__vitreumScrollEndCount");
  await swipeOn(secondViewer, secondDom.locator("#page-scroll-target"));
  await eventually(async () => await readSource("scrollY") > 30,
    "Touch swipe did not scroll the source document", 60);
  await eventually(async () => (await projectedScroll(secondDom)).page > 30,
    "Touch swipe did not scroll the projected document", 60);
  await eventually(async () =>
    (await readSource("window.__vitreumScrollEndCount")) > scrollEndBeforePageSwipe,
  "Touch swipe did not finish native scrollend on the source document", 60);
  t.diagnostic("Native touch swipes scrolled both the nested source container and the source page");
  await source.evaluate(() => window.scrollTo(0, 0));
  await eventually(async () => (await readSource("scrollY")) === 0 ? true : undefined,
    "Source page scroll position did not reset before the first viewer returned", 40);
  await eventually(async () => (await projectedScroll(secondDom)).page === 0,
    "Projected page scroll position did not reset before the first viewer returned", 40);
  const afterTouch = await sourceLayout();
  assert.equal(afterTouch.coarse, false);
  assert.equal(afterTouch.touchEvents, false);
  assert.equal(afterTouch.touchPoints, 0);
  assert.equal(afterTouch.userAgent, nativeIdentity.userAgent);

  await activateSharedViewer(viewer, dom,
    async () => activeControllers.has(targetInfo.targetId) && !secondControllers.has(targetInfo.targetId),
    "First tab");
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
    body: JSON.stringify({ debuggingPort, targetId: targetInfo.targetId, profileId }) });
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
