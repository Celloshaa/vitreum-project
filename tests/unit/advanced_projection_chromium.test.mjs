import assert from "node:assert/strict";
import { createServer } from "node:http";
import { createRequire } from "node:module";
import { resolve } from "node:path";
import { test } from "node:test";
import { ChromiumSurface } from "../../poc/instagram_connection/advanced_projection_surface.mjs";

const runtimeRequire = createRequire(resolve(process.env.VITREUM_TEST_PROJECTION_ROOT, "package.json"));
const { chromium } = runtimeRequire("playwright");

async function site(html) {
  const server = createServer((_, response) => {
    response.writeHead(200, { "Content-Type": "text/html" });
    response.end(html);
  });
  await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
  return { url: `http://127.0.0.1:${server.address().port}`, shutdown: () => server.close() };
}

test("Chromium renders its password eye and handles a cross-origin frame through the relayed surface", { timeout: 30000 }, async t => {
  const child = await site(`<!doctype html><meta name="viewport" content="width=device-width">
    <button id="inside" onclick="this.textContent='Activated'">Frame action</button>`);
  t.after(child.shutdown);
  const main = await site(`<!doctype html><meta name="viewport" content="width=device-width">
    <input id="password" type="password" aria-label="Password">
    <button id="eye" onclick="password.type=password.type==='password'?'text':'password'">Show</button>
    <div><iframe title="Embedded origin" src="${child.url}"></iframe></div>`);
  t.after(main.shutdown);
  const browser = await chromium.launch({ executablePath: process.env.VITREUM_TEST_CHROME, headless: true });
  t.after(() => browser.close());
  const page = await browser.newPage();
  await page.goto(main.url);
  const frames = [];
  let firstPaint;
  const painted = new Promise(resolve => { firstPaint = resolve; });
  const surface = new ChromiumSurface({
    readyState: 1,
    bufferedAmount: 0,
    send(message) {
      if (Buffer.isBuffer(message)) {
        frames.push(message);
        firstPaint();
      }
    },
    close(_, reason) { assert.fail(reason); },
  }, [page]);
  t.after(() => surface.close());
  surface.select();
  await surface.work;
  await painted;
  assert.equal(frames[0].subarray(4).readUInt16BE(0), 0xffd8);

  async function tap(locator) {
    const box = await locator.boundingBox();
    assert.ok(box);
    const position = { generation: surface.generation, kind: "pointer", touch: true, id: 1,
      x: box.x + box.width / 2, y: box.y + box.height / 2 };
    surface.receive({ ...position, phase: "down" });
    surface.receive({ ...position, phase: "up" });
    await surface.work;
  }

  const password = page.getByLabel("Password");
  await tap(password);
  surface.receive({ kind: "text", generation: surface.generation, text: "harmless fixture" });
  await surface.work;
  assert.equal(await password.inputValue(), "harmless fixture");
  assert.equal(await password.getAttribute("type"), "password");
  await tap(page.getByRole("button", { name: "Show" }));
  assert.equal(await password.getAttribute("type"), "text");
  await tap(page.getByRole("button", { name: "Show" }));
  assert.equal(await password.getAttribute("type"), "password");

  const frameButton = page.frameLocator('iframe[title="Embedded origin"]').locator("#inside");
  await tap(frameButton);
  assert.equal(await frameButton.textContent(), "Activated");
});
