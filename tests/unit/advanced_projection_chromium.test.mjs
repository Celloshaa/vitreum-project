import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { mkdtemp, readFile, rm } from "node:fs/promises";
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
  response.writeHead(200, { "Content-Type": "text/html" });
  response.end(`<!doctype html><meta name="viewport" content="width=device-width">${body}`);
}

test("FloeBrowser projects source-faithful DOM, cross-origin resources, touch, and password state", { timeout: 85000 }, async t => {
  await listen(t, (request, response) => {
    response.writeHead(request.headers.cookie === "fixture=authorized" ? 204 : 403).end();
  }, 5055);
  const embeddedPort = await listen(t, (request, response) => {
    if (request.url === "/frame-resource.svg") {
      response.writeHead(200, { "Content-Type": "image/svg+xml" });
      response.end('<svg xmlns="http://www.w3.org/2000/svg" width="8" height="8"><rect width="8" height="8" fill="green"/></svg>');
      return;
    }
    html(response, request.url === "/next"
      ? '<button id="next" onclick="this.textContent=\'Activated\'">Frame action</button>'
      : '<a id="frame-link" href="/next">Frame navigation</a><img id="frame-resource" alt="Frame resource" src="/frame-resource.svg">');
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
        <button id="site-back" onclick="history.back()">Return to start</button>
        <button id="state" aria-pressed="false" onclick="this.setAttribute('aria-pressed','true');this.textContent='Selection saved'">Save selection</button>
        <button id="modal-open" onclick="modal.showModal()">Open site modal</button>
        <button id="popup-open" onclick="window.open('/popup')">Open site popup</button>
        <dialog id="modal"><button onclick="modal.close()">Close site modal</button></dialog>
        <iframe title="Same origin" src="/embedded" style="display:block;border:0;height:50px"></iframe>
        <div id="nested" ontouchstart="this.dataset.nativeTouch='true'" style="height:140px;overflow-y:auto;border:1px solid">
          <div style="height:800px">Nested scrolling</div>
        </div><div style="height:1000px">Page scrolling</div>`);
      return;
    }
    html(response, `
    <title>Source website</title>
    <h1>Source website</h1>
    <input id="password" type="password" aria-label="Password" autocomplete="off">
    <button id="eye" onclick="password.type=password.type==='password'?'text':'password'; password.dispatchEvent(new Event('input',{bubbles:true}))">Eye</button>
    <button id="site-continue" onclick="history.forward()">Continue to next page</button>
    <a id="next-page" href="/next">Next page</a>
    <iframe title="Embedded origin" src="http://localhost:${embeddedPort}" style="display:block;border:0"></iframe>`);
  });

  const profile = await mkdtemp(join(tmpdir(), "vitreum-projection-chrome-"));
  const sourceProcess = spawn(executablePath, ["--headless", "--no-sandbox", "--disable-dev-shm-usage",
    `--user-data-dir=${profile}`, "--remote-debugging-port=0", "about:blank"],
    { stdio: ["ignore", "ignore", "pipe"] });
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
  let portFile;
  try {
    portFile = await eventually(() => readFile(join(profile, "DevToolsActivePort"), "utf8"),
      "Chromium did not publish its debugging port", 180);
  } catch (error) {
    t.diagnostic(`Fixture Chromium exit status: ${sourceProcess.exitCode}; stderr: ${chromeStderr}`);
    throw error;
  }
  const debuggingPort = Number(portFile.split("\n")[0]);
  console.info("Fixture Chromium published a debugging port");
  browser = await chromium.connectOverCDP(`http://127.0.0.1:${debuggingPort}`, { timeout: 10000 });
  const source = browser.contexts()[0].pages()[0];
  source.setDefaultTimeout(10000);
  await source.goto(`http://127.0.0.1:${sitePort}`);
  const sourceCdp = await source.context().newCDPSession(source);
  const { targetInfo } = await sourceCdp.send("Target.getTargetInfo");
  await sourceCdp.send("Emulation.setDeviceMetricsOverride", {
    width: 390, height: 844, screenWidth: 390, screenHeight: 844, deviceScaleFactor: 1, mobile: true,
  });
  await sourceCdp.send("Emulation.setTouchEmulationEnabled", { enabled: true, maxTouchPoints: 5 });
  let navigationType;
  await sourceCdp.send("Page.enable");
  sourceCdp.on("Page.frameNavigated", ({ frame, type }) => {
    if (!frame.parentId) navigationType = type;
  });

  const transient = createServer();
  transient.listen(0, "127.0.0.1");
  await once(transient, "listening");
  const port = transient.address().port;
  await new Promise(resolve => transient.close(resolve));
  const origin = `http://127.0.0.1:${port}`;
  relay = spawn(process.execPath, [join(runtime, "server.mjs")], {
    env: { ...process.env, VITREUM_PROJECTION_PORT: String(port), VITREUM_PUBLIC_ORIGIN: origin,
      VITREUM_PROJECTION_ASSET_ROOT: join(runtime, "assets"), VITREUM_BROWSER_BRIDGE_SECRET: bridgeSecret },
    stdio: ["ignore", "ignore", "inherit"],
  });
  await eventually(async () => (await fetch(`${origin}/health`)).ok, "DOM projection relay did not become healthy");
  const start = await fetch(`${origin}/internal/start`, { method: "POST",
    headers: { "X-Vitreum-Browser-Bridge-Secret": bridgeSecret },
    body: JSON.stringify({ debuggingPort, targetId: targetInfo.targetId }) });
  assert.equal(start.status, 200);
  console.info("DOM relay attached to the Vitreum-owned fixture target");
  const { projectionPath } = await start.json();
  assert.equal((await fetch(origin + projectionPath)).status, 403);

  viewerBrowser = await chromium.launch({ executablePath, timeout: 10000 });
  const context = await viewerBrowser.newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
  await context.addCookies([{ name: "fixture", value: "authorized", url: origin }]);
  context.setDefaultTimeout(10000);
  const viewer = await context.newPage();
  const probeValue = "fixture-only-password";
  const projectedResourceStatuses = [];
  let receivedDOM = false;
  const touchActions = [];
  const activeControllers = new Set();
  viewer.on("response", response => {
    if (response.url().includes(`${projectionPath}/resource/`)) projectedResourceStatuses.push(response.status());
  });
  viewer.on("websocket", socket => {
    socket.on("framesent", ({ payload }) => {
      if (typeof payload !== "string") return;
      const message = JSON.parse(payload);
      if (message.action?.kind === "pointer" && message.action.touch) {
        touchActions.push([message.action.phase, message.tab]);
      }
    });
    socket.on("framereceived", ({ payload }) => {
      if (typeof payload !== "string") return;
      receivedDOM ||= payload.includes("Source website");
      const message = JSON.parse(payload);
      if (message.type === "control") {
        if (message.active) activeControllers.add(message.target);
        else activeControllers.delete(message.target);
      }
    });
  });
  assert.equal((await viewer.goto(origin + projectionPath)).status(), 200);
  assert.equal(await viewer.locator("#browser-actions, #browser-tabs").count(), 0);
  assert.equal(await viewer.getByRole("button", { name: /^(Back|Forward|Refresh)$/ }).count(), 0);
  assert.equal(await viewer.locator("#projection canvas").count(), 0);
  const dom = viewer.frameLocator("#projection iframe").first();
  await dom.getByRole("heading", { name: "Source website" }).waitFor({ timeout: 12000 });
  assert.equal(receivedDOM, true);

  async function tap(locator) {
    const box = await eventually(() => locator.boundingBox({ timeout: 500 }),
      `Projected touch target did not settle: ${locator}`, 15);
    await Promise.race([
      viewer.touchscreen.tap(box.x + box.width / 2, box.y + box.height / 2),
      delay(5000, undefined, { ref: false }).then(() => assert.fail(`Viewer tap stalled: ${locator}`)),
    ]);
  }

  const frame = dom.frameLocator('iframe[title="Embedded origin"]');
  const link = frame.getByText("Frame navigation");
  await link.waitFor({ timeout: 12000 });
  const frameResource = frame.locator("#frame-resource");
  await frameResource.waitFor({ timeout: 12000 });
  await eventually(
    async () => await frameResource.evaluate(image => image.complete && image.naturalWidth === 8),
    "Initial cross-origin projection resource did not load",
  );
  assert.ok(projectedResourceStatuses.length > 0, "Projection did not request any source resources");
  assert.equal(
    projectedResourceStatuses.every(status => status === 200),
    true,
    `Projection resource requests were not all successful: ${projectedResourceStatuses.join(",")}`,
  );
  await tap(link);
  const frameAction = frame.locator("#next");
  await frameAction.waitFor({ timeout: 12000 });
  await tap(frameAction);
  await frame.getByText("Activated", { exact: true }).waitFor({ timeout: 8000 });
  assert.equal(await source.frameLocator('iframe[title="Embedded origin"]').locator("#next").textContent(), "Activated");

  const projectedPassword = dom.locator("#password");
  await tap(projectedPassword);
  await viewer.waitForFunction(() => document.activeElement?.type === "password", {}, { timeout: 8000 });
  await viewer.keyboard.type(probeValue);
  await source.waitForFunction(value => document.querySelector("#password").value === value, probeValue, { timeout: 8000 });
  await eventually(
    async () => (await projectedPassword.inputValue({ timeout: 1000 })) === probeValue,
    "Projected password value did not match the source",
    40,
  );
  assert.equal(await projectedPassword.getAttribute("type"), "password");
  await tap(dom.locator("#eye"));
  await source.waitForFunction(() => document.querySelector("#password").type === "text", {}, { timeout: 8000 });
  await dom.locator('#password[type="text"]').waitFor({ timeout: 8000 });
  assert.equal(await projectedPassword.inputValue(), probeValue);
  await tap(dom.locator("#eye"));
  await source.waitForFunction(() => document.querySelector("#password").type === "password", {}, { timeout: 8000 });
  await dom.locator('#password[type="password"]').waitFor({ timeout: 8000 });
  assert.equal(await projectedPassword.inputValue(), probeValue);

  await tap(dom.locator("#next-page"));
  await dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  // Read the source viewport directly from Chromium.
  async function readSource(expression) {
    const { result } = await sourceCdp.send("Runtime.evaluate", { expression, returnByValue: true });
    return result.value;
  }
  const sourceViewport = () => readSource(
    '({ width: innerWidth, height: innerHeight, screenWidth: screen.width, coarsePointer: matchMedia("(pointer: coarse)").matches })');

  const beforeResize = await Promise.race([
    sourceViewport(),
    delay(5000, undefined, { ref: false }).then(() => assert.fail("Chromium viewport probe stalled before viewer resize")),
  ]);
  assert.ok(beforeResize.height > 520);
  await viewer.setViewportSize({ width: 390, height: 520 });
  const mobileViewport = await Promise.race([
    eventually(async () => {
      const viewport = await sourceViewport();
      return viewport?.height < beforeResize.height ? viewport : undefined;
    }, "Source viewport did not resize with the viewer", 40),
    delay(7000, undefined, { ref: false }).then(() => assert.fail("Chromium viewport probe stalled during viewer resize")),
  ]);
  const { width, screenWidth, coarsePointer } = mobileViewport;
  assert.deepEqual({ width, screenWidth, coarsePointer }, { width: 390, screenWidth: 390, coarsePointer: true });
  t.diagnostic("Source followed the projected mobile viewport resize");

  await tap(dom.locator("#modal-open"));
  const modal = dom.locator("dialog[open]");
  await modal.waitFor({ timeout: 8000 });
  console.info("The live site modal opened");
  await tap(modal.getByRole("button", { name: "Close site modal" }));
  await modal.waitFor({ state: "hidden", timeout: 8000 });
  console.info("The live site modal closed");

  const sameOriginFrame = dom.frameLocator('iframe[title="Same origin"]');
  await tap(sameOriginFrame.locator("#embedded-text"));
  await viewer.waitForFunction(() => document.activeElement?.type === "text", {}, { timeout: 8000 });
  await viewer.keyboard.type("Same-origin input");
  await eventually(async () => (await source.frameLocator('iframe[title="Same origin"]')
    .locator("#embedded-text").inputValue({ timeout: 1000 })) === "Same-origin input", "Source frame did not receive normal text input");

  t.diagnostic("Live modal, viewport resize and same-origin input completed");

  // The caret is controlled through the projected input, using the source's native editing.
  await viewer.keyboard.press("Home");
  await viewer.keyboard.type("Edited: ");
  const editedText = "Edited: Same-origin input";
  const sourceInput = source.frameLocator('iframe[title="Same origin"]').locator("#embedded-text");
  await eventually(async () => (await sourceInput.inputValue({ timeout: 1000 })) === editedText,
    "Projected keyboard editing did not use the source caret");

  t.diagnostic("Source received caret-relative editing");
  const savedSelection = dom.getByRole("button", { name: "Selection saved", pressed: true });
  await tap(dom.locator("#state"));
  await savedSelection.waitFor({ timeout: 8000 });
  const requestsBeforeRefresh = nextPageRequests;
  activeControllers.clear();
  await viewer.reload({ waitUntil: "domcontentloaded" });
  t.diagnostic("Viewer document reloaded");
  await savedSelection.waitFor({ timeout: 8000 });
  assert.equal(nextPageRequests, requestsBeforeRefresh);
  assert.equal(await sourceInput.inputValue(), editedText);
  await eventually(async () => activeControllers.has(targetInfo.targetId),
    "Viewer refresh did not reacquire the original source controller");

  t.diagnostic("Viewer reconnected with source form and site DOM state intact");
  const [popup] = await Promise.all([
    source.waitForEvent("popup", { timeout: 8000 }),
    tap(dom.locator("#popup-open")),
  ]);
  await dom.getByRole("heading", { name: "Site popup" }).waitFor({ timeout: 8000 });
  t.diagnostic("Site popup was projected automatically");
  const popupCdp = await popup.context().newCDPSession(popup);
  const { targetInfo: popupTarget } = await popupCdp.send("Target.getTargetInfo");
  await popupCdp.detach();
  await eventually(async () => activeControllers.has(popupTarget.targetId),
    "Source popup did not acquire the live controller automatically");
  const close = dom.getByRole("button", { name: "Close from site" });
  await Promise.all([
    popup.waitForEvent("close", { timeout: 8000 }),
    tap(close),
  ]);
  await savedSelection.waitFor({ timeout: 8000 });
  await eventually(async () => activeControllers.has(targetInfo.targetId),
    "Closing the popup did not restore the original source controller");

  await viewer.setViewportSize({ width: 390, height: 600 });
  await eventually(async () => (await sourceViewport())?.height === 600,
    "The resumed source did not synchronize the current viewer viewport", 40);
  await tap(dom.locator("#site-back"));
  await dom.getByRole("heading", { name: "Source website" }).waitFor({ timeout: 8000 });
  assert.equal(new URL(source.url()).pathname, "/");
  t.diagnostic(`Source restored through site history (${navigationType ?? "unknown navigation type"})`);
  const continueButton = dom.locator("#site-continue");
  await continueButton.waitFor({ timeout: 8000 });
  await eventually(async () => activeControllers.has(targetInfo.targetId),
    "Original source controller did not resume after site history", 40);
  const continueBox = await continueButton.boundingBox({ timeout: 5000 });
  assert.ok(continueBox, "The restored document exposes a visible continue button");
  const continueTap = viewer.touchscreen.tap(
    continueBox.x + continueBox.width / 2, continueBox.y + continueBox.height / 2);
  const continueNavigation = dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  await Promise.race([
    Promise.all([continueTap, continueNavigation]),
    delay(10000, undefined, { ref: false }).then(() => assert.fail("Site forward tap or projection did not finish")),
  ]);
  assert.equal(new URL(source.url()).pathname, "/next");
  t.diagnostic("Source and projection completed site-driven forward navigation");

  const viewerCdp = await context.newCDPSession(viewer);
  async function swipe(locator) {
    const box = await locator.boundingBox();
    assert.ok(box);
    const x = box.x + box.width / 2;
    const y = Math.min(550, box.y + box.height - 16);
    assert.ok(y > box.y + 5, "Swipe starts within the visible target");
    assert.ok(y > 110, "Swipe has room to move within the viewport");
    await viewerCdp.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [{ x, y }] });
    for (let distance = 15; distance <= 105; distance += 15) {
      await viewerCdp.send("Input.dispatchTouchEvent", { type: "touchMove", touchPoints: [{ x, y: y - distance }] });
      await delay(16);
    }
    await viewerCdp.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
  }
  touchActions.length = 0;
  try {
    await swipe(dom.locator("#nested"));
    await eventually(async () => await readSource('document.querySelector("#nested").scrollTop') > 30,
      "Touch swipe did not scroll the source nested container", 40);
  } finally {
    const scroll = await readSource('({ page: scrollY, nested: document.querySelector("#nested").scrollTop, nativeTouch: document.querySelector("#nested").dataset.nativeTouch })');
    t.diagnostic(`Source scroll after swipe: ${JSON.stringify(scroll)}, pointer phases: ${touchActions
      .map(([phase, tab]) => `${phase}:${tab === targetInfo.targetId ? "source" : "other"}`).join(",")}`);
  }
  assert.equal(await readSource('document.querySelector("#nested").dataset.nativeTouch'), "true");
  await swipe(dom.getByText("Page scrolling", { exact: true }));
  await eventually(async () => await readSource("scrollY") > 30, "Touch swipe did not scroll the source document", 40);
  t.diagnostic("Source Chromium received native touch and scrolled both the nested container and the page");

});
