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
        <div id="wide-panel" style="min-width:560px;border:1px solid">Desktop-width login content</div>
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
  const bridgePort = await listen(t, async (request, response) => {
    const chunks = [];
    for await (const chunk of request) chunks.push(chunk);
    const body = JSON.parse(Buffer.concat(chunks).toString("utf8") || "{}");
    viewerStates.push({
      method: request.method,
      url: request.url,
      secret: request.headers["x-vitreum-browser-bridge-secret"],
      body,
    });
    response.writeHead(200, { "Content-Type": "application/json" });
    response.end(JSON.stringify({ ok: true }));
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
    window.__vitreumReadySnapshots = [];
    window.__vitreumWindowEvents = [];
    const eventSummary = event => ({
      name: event.type,
      at: Date.now(),
      visibility: document.visibilityState,
      target: `${event.target?.tagName ?? ""}#${event.target?.id ?? ""}.${String(event.target?.className ?? "")}`,
      x: event.clientX,
      y: event.clientY,
      prevented: event.defaultPrevented,
    });
    for (const name of ["focus", "blur", "pointerdown", "keydown", "pageshow"]) {
      window.addEventListener(name, event => window.__vitreumWindowEvents.push(eventSummary(event)), true);
    }
    window.addEventListener("mousedown", event => {
      queueMicrotask(() => window.__vitreumWindowEvents.push(eventSummary(event)));
    });
    document.addEventListener("visibilitychange", () => window.__vitreumWindowEvents.push(eventSummary({
      type: `visibility:${document.visibilityState}`,
    })));
    window.addEventListener("message", event => {
      if (event.data?.source === "vitreum-projection") {
        window.__vitreumProjectionMessages.push({ type: event.data.type, origin: event.origin });
        if (event.data.type === "ready") {
          const frame = document.querySelector("#projection iframe");
          const rect = frame?.getBoundingClientRect();
          window.__vitreumReadySnapshots.push({
            hasSourceHeading: Boolean(frame?.contentDocument?.body?.innerText.includes("Source website")),
            framePainted: Boolean(rect && rect.width > 0 && rect.height > 0),
            hiddenSurface: Boolean(document.querySelector(".floe-projection[aria-hidden]")),
          });
        }
      }
    });
  };
  const viewer = await context.newPage();
  await viewer.addInitScript(installViewerProbe);
  const viewerCdp = await context.newCDPSession(viewer);
  const probeValue = "fixture-only-password";
  let passwordPhase = "before";
  let plaintextBeforeReveal = false;
  let plaintextAfterReveal = false;
  let plaintextAfterHide = false;
  let receivedDOM = false;
  const resourceStatuses = [];
  const activeControllers = new Set();
  const viewerActions = [];
  const viewerAcks = [];
  const viewerControlRequests = [];
  const viewerControlLog = [];
  const viewerSnapshots = [];
  viewer.on("response", response => {
    if (response.url().includes(`${projectionPath}/resource/`)) resourceStatuses.push(response.status());
  });
  viewer.on("websocket", socket => {
    socket.on("framesent", ({ payload }) => {
      if (typeof payload !== "string") return;
      const message = JSON.parse(payload);
      if (message.type === "vitreum_control_request") {
        viewerControlRequests.push(Date.now());
        if (viewerControlRequests.length > 12) viewerControlRequests.shift();
      }
      if (message.type === "command") {
        viewerActions.push({
          id: message.id,
          kind: message.action?.kind,
          phase: message.action?.phase,
          tab: message.tab,
          epoch: message.epoch,
          point: message.action?.point,
        });
        if (viewerActions.length > 12) viewerActions.shift();
      }
    });
    socket.on("framereceived", ({ payload }) => {
      if (typeof payload !== "string") return;
      receivedDOM ||= payload.includes("Source website");
      if (payload.includes(probeValue)) {
        if (passwordPhase === "reveal") plaintextAfterReveal = true;
        else if (passwordPhase === "hidden") plaintextAfterHide = true;
        else plaintextBeforeReveal = true;
      }
      const message = JSON.parse(payload);
      if (message.type === "snapshot") {
        viewerSnapshots.push(Date.now());
        if (viewerSnapshots.length > 12) viewerSnapshots.shift();
      }
      if (message.type === "ack") {
        viewerAcks.push(message);
        if (viewerAcks.length > 12) viewerAcks.shift();
      }
      if (message.type === "control") {
        viewerControlLog.push({ active: message.active, at: Date.now() });
        if (viewerControlLog.length > 12) viewerControlLog.shift();
        if (message.active) activeControllers.add(message.target);
        else activeControllers.delete(message.target);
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
  assert.equal(receivedDOM, true);
  const readyMessage = await eventually(async () => {
    const messages = await viewer.evaluate(() => window.__vitreumProjectionMessages ?? []);
    return messages.find(message => message.type === "ready");
  }, "Projection viewer did not report readiness after presenting the source page");
  assert.deepEqual(readyMessage, { type: "ready", origin });
  const readySnapshots = await viewer.evaluate(() => window.__vitreumReadySnapshots);
  assert.equal(readySnapshots.length > 0, true);
  assert.deepEqual(readySnapshots[0], {
    hasSourceHeading: true,
    framePainted: true,
    hiddenSurface: false,
  });

  async function stableBoundingBox(page, locator, label) {
    return eventually(async () => {
      const first = await locator.boundingBox({ timeout: 500 });
      if (!first) return undefined;
      await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
      const second = await locator.boundingBox({ timeout: 500 });
      if (!second) return undefined;
      const stable = Math.abs(second.x - first.x) < 0.5 && Math.abs(second.y - first.y) < 0.5 &&
        Math.abs(second.width - first.width) < 0.5 && Math.abs(second.height - first.height) < 0.5;
      return stable ? second : undefined;
    }, label, 30);
  }

  async function clickOn(page, locator) {
    const box = await stableBoundingBox(page, locator, `Projected target did not settle: ${locator}`);
    await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
  }

  async function click(locator) {
    await clickOn(viewer, locator);
  }

  async function waitForFittedLayout() {
    const layout = await eventually(async () => {
      const viewport = await sourceLayout();
      return viewport?.width > 390 ? viewport : undefined;
    }, "Wide desktop content did not expand the fitted source viewport", 60);
    assert.ok(layout.height > 600, "Fitted viewport height must scale with the expanded width");
    await eventually(async () => {
      const replay = await dom.locator("html").evaluate(root => ({
        scrollWidth: root.scrollWidth,
        clientWidth: root.clientWidth,
      }));
      const outer = await viewer.evaluate(() => ({
        scrollWidth: document.documentElement.scrollWidth,
        clientWidth: document.documentElement.clientWidth,
      }));
      return replay.scrollWidth <= replay.clientWidth + 1 && outer.scrollWidth <= outer.clientWidth + 1;
    }, "Fitted projection still overflowed horizontally", 60);
  }

  async function wheel(locator, deltaY) {
    const box = await stableBoundingBox(viewer, locator, `Projected scroll target did not settle: ${locator}`);
    await viewer.mouse.move(box.x + box.width / 2, box.y + Math.min(24, box.height / 2));
    await viewer.mouse.wheel(0, deltaY);
  }

  async function touchStartPoint(locator) {
    const box = await stableBoundingBox(viewer, locator, `Projected touch target did not settle: ${locator}`);
    return { x: box.x + box.width / 2, y: box.y + Math.min(24, box.height / 2) };
  }

  async function tap(locator) {
    const point = await touchStartPoint(locator);
    await viewerCdp.send("Input.dispatchTouchEvent", {
      type: "touchStart",
      touchPoints: [{ ...point, id: 1, radiusX: 1, radiusY: 1, force: 1 }],
    });
    await delay(40);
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
      await delay(16);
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
  await eventually(async () => {
    const viewport = await sourceLayout();
    return viewport?.height === 600 ? viewport : undefined;
  }, "Source viewport height did not follow the viewer", 40);
  t.diagnostic("Source layout switched between narrow and desktop-width viewers through native desktop viewport sizing");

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
  const canvasBox = await eventually(() => projectedCanvas.boundingBox({ timeout: 500 }),
    "Projected Canvas did not settle", 30);
  await viewer.mouse.click(canvasBox.x + canvasBox.width / 2, canvasBox.y + canvasBox.height / 2);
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
  await delay(250);
  assert.equal(plaintextAfterHide, false, "Re-masked password leaked plaintext after the source hid it");
  t.diagnostic("Native password masking and source-visible reveal followed the source document");

  await click(dom.locator("#next-page"));
  await dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  await waitForFittedLayout();
  t.diagnostic("Wide projected content refit the source viewport and removed horizontal scrolling");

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
  await waitForFittedLayout();
  t.diagnostic("Viewer reconnect retained source DOM, form state and controller");

  const [popup] = await Promise.all([
    source.waitForEvent("popup", { timeout: 8000 }),
    click(dom.locator("#popup-open")),
  ]);
  await dom.getByRole("heading", { name: "Site popup" }).waitFor({ timeout: 8000 });
  const popupCdp = await popup.context().newCDPSession(popup);
  const { targetInfo: popupTarget } = await popupCdp.send("Target.getTargetInfo");
  await popupCdp.detach();
  await eventually(async () => activeControllers.has(popupTarget.targetId),
    "Source popup did not acquire the live controller automatically", 40);
  const closePopup = dom.getByRole("button", { name: "Close from site" });
  await Promise.all([
    popup.waitForEvent("close", { timeout: 8000 }),
    click(closePopup),
  ]);
  await savedSelection.waitFor({ timeout: 8000 });
  await eventually(async () => activeControllers.has(targetInfo.targetId),
    "Closing the popup did not restore the original source controller", 40);
  t.diagnostic("Source popup was projected, controlled, closed and returned to the original tab");
  await delay(750);

  await click(dom.locator("#site-back"));
  await eventually(async () => new URL(source.url()).pathname === "/",
    `Site-driven root navigation did not reach source (url=${source.url()})`, 40);
  await dom.getByRole("heading", { name: "Source website" }).waitFor({ timeout: 8000 });
  assert.equal(new URL(source.url()).pathname, "/");
  t.diagnostic("Source and projection completed site-driven navigation to the source root");
  await eventually(async () => activeControllers.has(targetInfo.targetId),
    "Original source controller did not resume after site-driven navigation", 40);
  await click(dom.locator("#site-continue"));
  await dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  assert.equal(new URL(source.url()).pathname, "/next");
  t.diagnostic("Source and projection completed site-driven navigation back to the next page");
  await click(dom.locator("#state"));
  await savedSelection.waitFor({ timeout: 8000 });

  await wheel(dom.locator("#nested"), 220);
  await eventually(async () => await readSource('document.querySelector("#nested").scrollTop') > 30,
    "Wheel did not scroll the source nested container", 40);
  await wheel(dom.locator("#page-scroll-target"), 220);
  await eventually(async () => await readSource("scrollY") > 30,
    "Wheel did not scroll the source document", 40);
  t.diagnostic("Native wheel input scrolled both the nested source container and the source page");
  await source.evaluate(() => {
    document.querySelector("#nested").scrollTop = 0;
    window.scrollTo(0, 0);
  });
  await delay(150);
  await swipe(dom.locator("#nested"));
  await eventually(async () => await readSource('document.querySelector("#nested").scrollTop') > 30,
    "Touch swipe did not scroll the source nested container", 60);
  await source.evaluate(() => window.scrollTo(0, 0));
  await delay(150);
  await swipe(dom.locator("#page-scroll-target"));
  await eventually(async () => await readSource("scrollY") > 30,
    "Touch swipe did not scroll the source document", 60);
  t.diagnostic("Native touch swipes scrolled both the nested source container and the source page");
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
    async () => viewerStates.length >= 1 && latestViewerCount() === 1 &&
      viewerStates[0].body.viewerCount === 1,
    "Projection relay did not notify the bridge about the initial viewer count",
  );
  assert.equal(viewerStates.filter(entry => entry.body.viewerCount === 1).length >= 1, true);
  assert.equal(viewerStates.every(entry => Number.isInteger(entry.body.viewerCount) &&
    entry.body.viewerCount >= 0 && !("connected" in entry.body)), true);

  const secondViewer = await context.newPage();
  await secondViewer.addInitScript(installViewerProbe);
  const secondControllers = new Set();
  const secondAcks = [];
  const secondActions = [];
  const secondControlRequests = [];
  const secondControlLog = [];
  const secondSnapshots = [];
  secondViewer.on("websocket", socket => {
    socket.on("framesent", ({ payload }) => {
      if (typeof payload !== "string") return;
      const message = JSON.parse(payload);
      if (message.type === "vitreum_control_request") {
        secondControlRequests.push(Date.now());
        if (secondControlRequests.length > 12) secondControlRequests.shift();
      }
      if (message.type === "command") {
        secondActions.push({
          id: message.id,
          kind: message.action?.kind,
          phase: message.action?.phase,
          tab: message.tab,
          epoch: message.epoch,
          point: message.action?.point,
        });
        if (secondActions.length > 12) secondActions.shift();
      }
    });
    socket.on("framereceived", ({ payload }) => {
      if (typeof payload !== "string") return;
      const message = JSON.parse(payload);
      if (message.type === "snapshot") {
        secondSnapshots.push(Date.now());
        if (secondSnapshots.length > 12) secondSnapshots.shift();
      }
      if (message.type === "ack") {
        secondAcks.push(message);
        if (secondAcks.length > 8) secondAcks.shift();
      }
      if (message.type === "control") {
        secondControlLog.push({ active: message.active, at: Date.now() });
        if (secondControlLog.length > 12) secondControlLog.shift();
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
  await eventually(async () => {
    const messages = await secondViewer.evaluate(() => window.__vitreumProjectionMessages ?? []);
    return messages.some(message => message.type === "ready");
  }, "Second tab projection viewer did not report readiness after taking control");
  await secondViewer.bringToFront();
  await clickOn(secondViewer, secondDom.locator("#modal-open"));
  const secondModal = secondDom.locator("dialog[open]");
  try {
    await secondModal.waitFor({ timeout: 8000 });
  } catch {
    const sourceState = await readSource(
      '({ path: location.pathname, modalOpen: document.querySelector("#modal")?.open, active: document.activeElement?.id })');
    const secondViewerState = await secondViewer.evaluate(() => ({
      frames: [...document.querySelectorAll("#projection iframe")].map(frame => {
        const rect = frame.getBoundingClientRect();
        return {
          x: rect.x,
          y: rect.y,
          width: rect.width,
          height: rect.height,
          visibility: getComputedStyle(frame).visibility,
        };
      }),
      surfaces: [...document.querySelectorAll(".floe-projection")].map(surface => ({
        hidden: surface.getAttribute("aria-hidden"),
        width: surface.style.width,
        height: surface.style.height,
        transform: surface.style.transform,
      })),
      messages: window.__vitreumProjectionMessages,
    }));
    const dialogs = await secondDom.locator("dialog").count().catch(() => -1);
    const firstWindowEvents = await viewer.evaluate(() => window.__vitreumWindowEvents);
    const secondWindowEvents = await secondViewer.evaluate(() => window.__vitreumWindowEvents);
    throw new Error(`Second tab modal did not open: ${JSON.stringify({
      sourceState,
      secondViewerState,
      dialogs,
      secondActions,
      secondAcks,
      activeControllers: [...activeControllers],
      secondControllers: [...secondControllers],
      firstWindowEvents,
      secondWindowEvents,
      viewerControlRequests,
      secondControlRequests,
      viewerControlLog,
      secondControlLog,
      viewerSnapshots,
      secondSnapshots,
    })}`);
  }
  await clickOn(secondViewer, secondModal.getByRole("button", { name: "Close site modal" }));
  await secondModal.waitFor({ state: "hidden", timeout: 8000 });

  await viewer.bringToFront();
  await eventually(
    async () => activeControllers.has(targetInfo.targetId) && !secondControllers.has(targetInfo.targetId),
    "First tab did not regain the shared source controller when focused",
  );
  await click(dom.locator("#modal-open"));
  try {
    await modal.waitFor({ timeout: 8000 });
  } catch {
    const sourceState = await readSource(
      '({ path: location.pathname, modalOpen: document.querySelector("#modal")?.open, active: document.activeElement?.id })');
    const viewerState = await viewer.evaluate(() => ({
      frames: [...document.querySelectorAll("#projection iframe")].map(frame => {
        const rect = frame.getBoundingClientRect();
        return {
          x: rect.x,
          y: rect.y,
          width: rect.width,
          height: rect.height,
          visibility: getComputedStyle(frame).visibility,
        };
      }),
      surfaces: [...document.querySelectorAll(".floe-projection")].map(surface => ({
        hidden: surface.getAttribute("aria-hidden"),
        width: surface.style.width,
        height: surface.style.height,
        transform: surface.style.transform,
      })),
    }));
    const dialogs = await dom.locator("dialog").count().catch(() => -1);
    throw new Error(`First tab modal did not open: ${JSON.stringify({
      sourceState,
      viewerState,
      dialogs,
      viewerActions,
      viewerAcks,
      secondAcks,
      activeControllers: [...activeControllers],
      secondControllers: [...secondControllers],
    })}`);
  }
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
  await delay(250);
  assert.equal(viewerStates.length, statesBeforeStop);
  const restart = await fetch(`${origin}/internal/start`, { method: "POST",
    headers: { "X-Vitreum-Browser-Bridge-Secret": bridgeSecret },
    body: JSON.stringify({ debuggingPort, targetId: targetInfo.targetId, profileId, width: 390, height: 844 }) });
  assert.equal(restart.status, 200);
  const restarted = await restart.json();
  const resumedViewer = await context.newPage();
  await resumedViewer.goto(origin + restarted.projectionPath);
  const resumedDom = resumedViewer.frameLocator("#projection iframe").first();
  await resumedDom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 12000 });
  await eventually(
    async () => latestViewerCount() === 1,
    "Projection relay did not notify the bridge about the reconnected native viewer",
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
  await delay(250);
  assert.equal(viewerStates.length, statesBeforeScopedStop);
  t.diagnostic("Viewer count notifications, shared multi-tab projection, controller handoff and relay stop preserved the live source tab and DOM state across reprojection");
});
