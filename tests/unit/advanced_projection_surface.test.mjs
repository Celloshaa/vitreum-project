import assert from "node:assert/strict";
import { EventEmitter } from "node:events";
import { test } from "node:test";
import { ChromiumSurface } from "../../poc/instagram_connection/advanced_projection_surface.mjs";

function createSource() {
  const commands = [];
  const cdp = new EventEmitter();
  cdp.send = async (method, params) => {
    commands.push([method, params]);
    if (method === "Page.getNavigationHistory") return {
      currentIndex: 1, entries: [{ id: 12 }, { id: 13 }, { id: 14 }],
    };
  };
  cdp.detach = async () => {};
  const source = {
    isClosed: () => false,
    bringToFront: async () => {},
    context: () => ({ newCDPSession: async () => cdp }),
    frames: () => [{ evaluate: async () => null }, { evaluate: async () => "text" }],
  };
  return { cdp, commands, source };
}

function createViewer(pages) {
  const messages = [];
  const socket = { readyState: 1, bufferedAmount: 0, send: message => messages.push(message) };
  socket.close = (_code, reason) => { throw new Error(reason); };
  return { surface: new ChromiumSurface(socket, pages), messages };
}

test("relays source pixels and native input on the current viewport generation", async () => {
  const { cdp, commands, source } = createSource();
  const { surface, messages } = createViewer([source]);
  surface.select();
  await surface.work;
  assert.deepEqual(JSON.parse(messages[0]), { kind: "surface", generation: 1, width: 390, height: 844 });
  const frame = Buffer.from([255, 216, 12, 255, 217]);
  cdp.emit("Page.screencastFrame", { data: frame.toString("base64"), sessionId: 7 });
  assert.equal(messages[1].readUInt32BE(), 1);
  assert.deepEqual(messages[1].subarray(4), frame);
  assert.deepEqual(commands.at(-1), ["Page.screencastFrameAck", { sessionId: 7 }]);
  const touch = { kind: "pointer", touch: true, id: 1, x: 80, y: 120, generation: 1 };
  surface.receive({ ...touch, phase: "down" });
  surface.receive({ ...touch, phase: "up" });
  surface.receive({ kind: "text", generation: 1, text: "sample only" });
  await surface.work;
  await new Promise(resolve => setImmediate(resolve));
  surface.receive({ kind: "resize", width: 390, height: 510 });
  surface.receive({ kind: "text", generation: 1, text: "stale" });
  await surface.work;
  assert.deepEqual(commands.filter(([method]) => method === "Input.dispatchTouchEvent"), [
    ["Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [{ x: 80, y: 120, id: 0 }], modifiers: 0 }],
    ["Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [], modifiers: 0 }],
  ]);
  assert.deepEqual(JSON.parse(messages[2]), { kind: "editable", generation: 1, inputMode: "text" });
  assert.deepEqual(commands.filter(([method]) => method === "Input.insertText"), [["Input.insertText", { text: "sample only" }]]);
  assert.deepEqual(JSON.parse(messages[3]), { kind: "surface", generation: 2, width: 390, height: 510 });
  await surface.close();
});

test("native input and navigation continue while a cross-origin focus probe is pending", async () => {
  const { commands, source } = createSource();
  let releaseProbe;
  source.frames = () => [{ evaluate: () => new Promise(resolve => { releaseProbe = resolve; }) }];
  const { surface } = createViewer([source]);
  surface.select();
  await surface.work;
  const tap = { kind: "pointer", touch: true, id: 1, x: 80, y: 120, generation: 1 };
  surface.receive({ ...tap, phase: "down" });
  surface.receive({ ...tap, phase: "up" });
  surface.receive({ kind: "wheel", generation: 1, x: 80, y: 120, deltaX: 0, deltaY: 40 });
  surface.receive({ kind: "navigate", generation: 1, action: "reload" });
  await surface.work;
  assert.equal(typeof releaseProbe, "function");
  assert.ok(commands.some(([method, parameters]) =>
    method === "Input.dispatchMouseEvent" && parameters.type === "mouseWheel"));
  assert.equal(commands.at(-1)[0], "Page.reload");
  releaseProbe(null);
  await surface.close();
});

test("moves the live surface to an owned popup and directs history to the displayed page", async () => {
  const start = createSource();
  const popup = createSource();
  const pages = [start.source];
  const { surface } = createViewer(pages);
  surface.select();
  await surface.work;
  pages.push(popup.source);
  surface.select();
  await surface.work;
  surface.receive({ kind: "navigate", action: "back", generation: 2 });
  surface.receive({ kind: "navigate", action: "reload", generation: 2 });
  await surface.work;
  assert.equal(start.commands.some(([method]) => method === "Page.navigateToHistoryEntry"), false);
  assert.deepEqual(popup.commands.at(-2), ["Page.navigateToHistoryEntry", { entryId: 12 }]);
  assert.equal(popup.commands.at(-1)[0], "Page.reload");
  pages.pop();
  surface.select();
  await surface.work;
  assert.equal(surface.activePage, start.source);
  await surface.close();
});
