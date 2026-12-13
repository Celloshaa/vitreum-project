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
]);
await build({ entryPoints: [join(upstream, "dist/host/recorder.js")], bundle: true, minify: true,
  platform: "browser", format: "iife", globalName: "FloeRecorder", outfile: join(upstream, "dist/assets/recorder.js") });

await copyFile(new URL("./password-shadow.mjs", import.meta.url), join(upstream, "dist/viewer/password-shadow.mjs"));
await patch("viewer/client.js", [
  ["export class DOMBrowserView {", `import { PasswordShadow } from './password-shadow.mjs';
export class DOMBrowserView {
    passwordShadow = new PasswordShadow();`],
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
