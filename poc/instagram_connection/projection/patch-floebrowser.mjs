// Narrow embedding fixes against the published 0.1.28 files. Run only on a fresh install.
import { copyFile, readFile, writeFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { join, resolve } from "node:path";

const runtime = resolve(process.argv[2]);
const require = createRequire(join(runtime, "package.json"));
const { build } = require("esbuild");
const upstream = join(runtime, "node_modules/@floegence/floebrowser");
const manifest = JSON.parse(await readFile(join(upstream, "package.json"), "utf8"));
if (manifest.version !== "0.1.28") throw new Error("Review the FloeBrowser integration patches before changing its version");

async function patch(relativePath, replacements) {
  const path = join(upstream, "dist", relativePath);
  let content = await readFile(path, "utf8");
  for (const [before, after] of replacements) {
    if (content.split(before).length !== 2) throw new Error(`Unexpected FloeBrowser source in ${relativePath}: ${before}`);
    content = content.replace(before, () => after);
  }
  await writeFile(path, content);
}

// rrweb normally remembers password inputs at the type mutation. A source input
// event can precede that observer after an eye toggle. Keep rrweb's mask enabled
// and apply the same mask to those events before they leave each source document.
await patch("host/recorder.js", [
  ["    const prepareNode = (node, root = true) => {", `
    const passwordFields = new WeakSet();
    const isPassword = (element) => {
        if (element?.localName !== 'input') return false;
        if (element.type === 'password' || element.hasAttribute('data-rr-is-password') ||
            /(?:^|\\s)(?:current|new)-password(?:\\s|$)/i.test(element.autocomplete)) {
            passwordFields.add(element);
        }
        return passwordFields.has(element);
    };
    const mask = (text) => typeof text === 'string' ? '*'.repeat(text.length) : text;
    const prepareNode = (node, root = true) => {`],
  ["            if (element?.nodeType === 1) {\n                node.floeInteraction", `            if (element?.nodeType === 1) {
                if (isPassword(element) && Object.hasOwn(node.attributes, 'value')) {
                    node.attributes.value = mask(node.attributes.value);
                }
                node.floeInteraction`],
  ["    const prepare = (event) => {", `    const prepare = (event) => {
        if (event.type === EventType.IncrementalSnapshot && event.data.source === IncrementalSource.Input &&
            isPassword(record.mirror.getNode(event.data.id))) {
            event.data.text = mask(event.data.text);
        }`],
  ["                if (element?.nodeType === 1) {\n                    if (element.localName === 'canvas')", `                if (element?.nodeType === 1) {
                    if (isPassword(element) && Object.hasOwn(entry.attributes, 'value')) {
                        entry.attributes.value = mask(entry.attributes.value);
                    }
                    if (element.localName === 'canvas')`],
  ["    Object.defineProperty(target, key, {", `    window.addEventListener('pageshow', (event) => {
        if (event.persisted && recordedDocument) {
            record.takeFullSnapshot();
            emitFocus(document, true);
        }
    });
    Object.defineProperty(target, key, {`],
]);
await build({ entryPoints: [join(upstream, "dist/host/recorder.js")], bundle: true, minify: true,
  platform: "browser", format: "iife", globalName: "FloeRecorder", outfile: join(upstream, "dist/assets/recorder.js") });

// Chromium reports a cache restore as a committed frame without replaying DOMContentLoaded.
await patch("host/cdp-source.js", [
  ["const committed = ({ frame, }) => {", "const committed = ({ frame, type }) => {"],
  ["if (loadedIDs.has(targetLoader))\n                scheduleReady();",
    "if (type === 'BackForwardCacheRestore' || loadedIDs.has(targetLoader))\n                scheduleReady();"],
]);

// Keep the runtime's mobile viewport when the owner resizes the projected view.
await patch("host/session.js", [
  ["new PlaywrightSourceBrowser();", "new PlaywrightSourceBrowser({ mobileViewport: options?.mobileViewport });"],
]);
await patch("host/playwright-source.js", [
  ["                    await page.setViewportSize(size);", `                    if (this.options.mobileViewport) {
                        await root.send('Emulation.setDeviceMetricsOverride', {
                            ...size,
                            screenWidth: size.width,
                            screenHeight: size.height,
                            deviceScaleFactor,
                            mobile: true,
                        });
                        return;
                    }
                    await page.setViewportSize(size);`],
]);

// Upstream handles mobile taps through compatibility mouse events. Native touch
// pointer input preserves Chromium's own scrolling, hit targets and site events.
await patch("shared/protocol.js", [
  ["kind: z.literal('pointer'),\n        phase:", "kind: z.literal('pointer'),\n        touch: z.literal(true).optional(),\n        phase:"],
]);
await patch("host/engine.js", [
  ["            const captured = action.kind === 'pointer' && action.point.space === 'viewport';", `            const touch = action.kind === 'pointer' && action.touch === true;
            const captured = action.kind === 'pointer' && action.point.space === 'viewport';
            if (touch && (action.button !== 'left' || (action.phase === 'down' ? this.heldButtons.size : !this.pointerOrigin?.touch)))
                throw new CommandError('target_changed');`],
  ["            const point = await this.resolvePoint(action.point, action.kind === 'wheel' ? action : undefined, captured);",
    "            const point = touch && action.phase === 'up' ? {} : await this.resolvePoint(action.point, action.kind === 'wheel' ? action : undefined, captured);"],
  ["this.pointerOrigin = { node: action.point.node, epoch: command.epoch };",
    "this.pointerOrigin = { node: action.point.node, epoch: command.epoch, touch };"],
  ["            await this.cdp.send('Input.dispatchMouseEvent', {\n                type: action.phase === 'down'", `            if (touch) {
                await this.cdp.send('Input.dispatchTouchEvent', {
                    type: action.phase === 'down' ? 'touchStart' : action.phase === 'up' ? 'touchEnd' : 'touchMove',
                    touchPoints: action.phase === 'up' ? [] : [point],
                    modifiers: action.modifiers,
                });
            }
            else await this.cdp.send('Input.dispatchMouseEvent', {
                type: action.phase === 'down'`],
  [`        if (this.heldButtons.size)
            await release('Input.dispatchMouseEvent', {
                type: 'mouseMoved',
                x: -1,
                y: -1,
                button: 'none',
            });
        for (const button of this.heldButtons)
            await release('Input.dispatchMouseEvent', {
                type: 'mouseReleased',
                button: button,
                x: -1,
                y: -1,
            });`, `        if (this.pointerOrigin?.touch) {
            await release('Input.dispatchTouchEvent', { type: 'touchCancel', touchPoints: [] });
        }
        else {
            if (this.heldButtons.size)
                await release('Input.dispatchMouseEvent', {
                    type: 'mouseMoved',
                    x: -1,
                    y: -1,
                    button: 'none',
                });
            for (const button of this.heldButtons)
                await release('Input.dispatchMouseEvent', {
                    type: 'mouseReleased',
                    button: button,
                    x: -1,
                    y: -1,
                });
        }`],
]);

await copyFile(new URL("./touch-input.mjs", import.meta.url), join(upstream, "dist/viewer/touch-input.mjs"));
await copyFile(new URL("./password-shadow.mjs", import.meta.url), join(upstream, "dist/viewer/password-shadow.mjs"));
await patch("viewer/client.js", [
  ["export class DOMBrowserView {", `import { PasswordShadow } from './password-shadow.mjs';
import { bindTouchInput } from './touch-input.mjs';
export class DOMBrowserView {
    passwordShadow = new PasswordShadow();`],
  ["    bindInput() {", "    bindInput() {\n        bindTouchInput(this);"],
  ["            if (!drag?.active)\n                return;\n            const event = raw;",
    "            if (!drag?.active || drag.touchID !== undefined)\n                return;\n            const event = raw;"],
  ["            if (drag?.active) {\n                if (!event.buttons) {",
    "            if (drag?.active) {\n                if (drag.touchID !== undefined) return;\n                if (!event.buttons) {"],
  ["            if (focused.type === 'password')", "            if (focused.type === 'password' || this.passwordShadow.has(focused))"],
  ["        styleInputProxy(proxy, element, this.container);", `        if (proxy.tagName === 'INPUT' && proxy.type !== element.type) proxy.type = element.type;
        styleInputProxy(proxy, element, this.container);`],
  ["                const event = raw;", "                const event = raw;\n                this.passwordShadow.refresh();"],
  ["                this.controlled = message.active;", "                this.controlled = message.active;\n                if (!message.active) this.passwordShadow.clear();"],
  ["                this.trace('command_dispatch', id, undefined, identity);", `                this.trace('command_dispatch', id, undefined, identity);
                if (['navigate', 'back', 'forward', 'reload'].includes(action.kind)) this.passwordShadow.clear();
                const focus = this.sourceFocus;
                this.passwordShadow.input(focus && this.replayer?.getMirror().getNode(focus.node), focus, action);`],
  ["    disconnected(reason) {", "    disconnected(reason) {\n        this.passwordShadow.clear();"],
  ["    prepareFrame() {", "    prepareFrame() {\n        this.passwordShadow.clear();"],
]);
