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

test("FloeBrowser projects real DOM, binds input to the authorized Chromium target, and protects the password stream", { timeout: 85000 }, async t => {
  await listen(t, (request, response) => {
    response.writeHead(request.headers.cookie === "fixture=authorized" ? 204 : 403).end();
  }, 5055);
  const embeddedPort = await listen(t, (request, response) => html(response,
    request.url === "/next" ? '<button id="next" onclick="this.textContent=\'Activated\'">Frame action</button>' :
      '<a id="frame-link" href="/next">Frame navigation</a>'));
  const sitePort = await listen(t, (request, response) => html(response, request.url === "/next" ? "<h1>Next page</h1>" : `
    <h1>Source website</h1>
    <input id="password" type="password" aria-label="Password" autocomplete="off">
    <button id="eye" onclick="password.type=password.type==='password'?'text':'password'; password.dispatchEvent(new Event('input',{bubbles:true}))">Eye</button>
    <a id="next-page" href="/next">Next page</a>
    <iframe title="Embedded origin" src="http://localhost:${embeddedPort}" style="display:block;border:0"></iframe>`));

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
    await rm(profile, { recursive: true, force: true });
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
  const viewer = await context.newPage();
  const probeValue = "fixture-only-password";
  let leaked = false;
  let receivedDOM = false;
  let backCommand;
  let backReply;
  let sourceHasInputFocus = false;
  let typedActions = 0;
  viewer.on("websocket", socket => {
    socket.on("framesent", ({ payload }) => {
      if (typeof payload !== "string") return;
      const message = JSON.parse(payload);
      if (message.action?.kind === "back") backCommand = message.id;
      if (message.action?.kind === "text" || (message.action?.kind === "key" && message.action.phase === "down")) typedActions++;
    });
    socket.on("framereceived", ({ payload }) => {
      if (typeof payload !== "string") return;
      receivedDOM ||= payload.includes("Source website");
      leaked ||= payload.includes(probeValue);
      const message = JSON.parse(payload);
      if (message.type === "focus" && message.focus?.start !== null && message.focus?.start !== undefined) sourceHasInputFocus = true;
      if (message.type === "ack" && message.id === backCommand) backReply = message.ok ? "accepted" : message.code;
    });
  });
  assert.equal((await viewer.goto(origin + projectionPath)).status(), 200);
  const dom = viewer.frameLocator("#projection iframe").first();
  await dom.getByRole("heading", { name: "Source website" }).waitFor({ timeout: 12000 });
  assert.equal(receivedDOM, true);

  async function tap(locator) {
    const box = await locator.boundingBox();
    assert.ok(box);
    await viewer.touchscreen.tap(box.x + box.width / 2, box.y + box.height / 2);
  }

  const frame = dom.frameLocator('iframe[title="Embedded origin"]');
  const link = frame.getByText("Frame navigation");
  await link.waitFor({ timeout: 12000 });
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
  assert.equal(await projectedPassword.getAttribute("type"), "password");
  await tap(dom.locator("#eye"));
  await source.waitForFunction(() => document.querySelector("#password").type === "text", {}, { timeout: 8000 });
  await dom.locator('#password[type="text"]').waitFor({ timeout: 8000 });
  let revealError;
  try {
    await eventually(async () => (await projectedPassword.inputValue({ timeout: 1000 })) === probeValue,
      "Viewer-local typed value did not follow the source eye toggle", 40);
  } catch (error) {
    revealError = error;
    console.info(`Password focus received: ${sourceHasInputFocus}; typing actions: ${typedActions}; projected length after reveal: ${(await projectedPassword.inputValue({ timeout: 1000 })).length}`);
  }
  await tap(dom.locator("#eye"));
  await dom.locator('#password[type="password"]').waitFor({ timeout: 8000 });
  assert.notEqual(await projectedPassword.inputValue(), probeValue);
  console.info(`Source-to-viewer plaintext marker after eye toggle: ${leaked}`);
  assert.equal(leaked, false, "Password reveal introduced plaintext into the FloeBrowser source-to-viewer stream");

  await tap(dom.locator("#next-page"));
  await dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  await viewer.getByRole("button", { name: "Back", exact: true }).click();
  try {
    await source.waitForURL(url => url.pathname === "/", { timeout: 8000, waitUntil: "commit" });
    await dom.getByRole("heading", { name: "Source website" }).waitFor({ timeout: 8000 });
  } finally {
    t.diagnostic(`Back command sent: ${backCommand !== undefined}; reply: ${backReply ?? "none"}; source back at home: ${new URL(source.url()).pathname === "/"}; navigation type: ${navigationType ?? "none"}`);
  }
  await viewer.getByRole("button", { name: "Forward", exact: true }).click();
  await dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  assert.equal(new URL(source.url()).pathname, "/next");
  await Promise.all([
    source.waitForEvent("domcontentloaded", { timeout: 8000 }),
    viewer.getByRole("button", { name: "Refresh", exact: true }).click(),
  ]);
  await dom.getByRole("heading", { name: "Next page" }).waitFor({ timeout: 8000 });
  const beforeResize = await source.evaluate(() => window.innerHeight);
  await viewer.setViewportSize({ width: 390, height: 520 });
  await source.waitForFunction(previous => innerHeight < previous, beforeResize, { timeout: 8000 });
  const mobileViewport = await source.evaluate(() => ({
    width: innerWidth, screenWidth: screen.width, coarsePointer: matchMedia("(pointer: coarse)").matches,
  }));
  assert.deepEqual(mobileViewport, { width: 390, screenWidth: 390, coarsePointer: true });
  if (revealError) throw revealError;
});
