// Narrow presentation fixes against the published 0.1.28 files. Run only on a fresh install.
import { readFile, writeFile } from "node:fs/promises";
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

// rrweb keeps password masking for the lifetime of an input once it saw a
// password type. Follow the live source type so a site's own reveal control
// shows plaintext only while that input is actually text, and masks it again
// when the source switches back to password.
await patch("host/recorder.js", [
  [
    "        maskInputOptions: { password: true },\n        sampling: {",
    "        maskInputOptions: { password: true },\n        maskInputFn: (text, element) => element?.type === 'password' ? '*'.repeat(text.length) : text,\n        sampling: {",
  ],
  [
    "                    doc.addEventListener('load', loaded, true);\n                    return () => {",
    `                    doc.addEventListener('load', loaded, true);
                    const typeObserver = new MutationObserver((mutations) => {
                        for (const mutation of mutations) {
                            const element = mutation.target;
                            if (element?.nodeType !== 1 || element.localName !== 'input')
                                continue;
                            const previous = String(mutation.oldValue ?? '').toLowerCase();
                            const current = element.type;
                            if (previous === current || (previous !== 'password' && current !== 'password'))
                                continue;
                            const id = record.mirror.getId(element);
                            if (id <= 0)
                                continue;
                            emit({
                                type: EventType.IncrementalSnapshot,
                                timestamp: Date.now(),
                                data: {
                                    source: IncrementalSource.Input,
                                    id,
                                    text: current === 'password'
                                        ? '*'.repeat(element.value.length)
                                        : element.value,
                                    isChecked: element.checked,
                                },
                            });
                        }
                    });
                    typeObserver.observe(doc, {
                        subtree: true,
                        attributes: true,
                        attributeFilter: ['type'],
                        attributeOldValue: true,
                    });
                    return () => {
                        typeObserver.disconnect();`,
  ],
]);
await build({
  entryPoints: [join(upstream, "dist/host/recorder.js")],
  bundle: true,
  minify: true,
  platform: "browser",
  format: "iife",
  globalName: "FloeRecorder",
  outfile: join(upstream, "dist/assets/recorder.js"),
});

// Reusing the input proxy after a source type change must update the proxy's
// own type before the next focus sync; otherwise a revealed source field stays
// rendered as a password control over plaintext.
await patch("viewer/client.js", [
  [
    "    proxyFor(element) {\n        if (this.inputProxy?.node === element)\n            return this.inputProxy.control;\n        this.clearProxy();",
    `    proxyFor(element) {
        if (this.inputProxy?.node === element) {
            const control = this.inputProxy.control;
            if (control.tagName === 'INPUT' && control.type !== element.type)
                control.type = element.type;
            return control;
        }
        this.clearProxy();`,
  ],
]);
