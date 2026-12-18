// Narrow presentation and touch fixes against the published 0.1.28 files. Run only on a fresh install.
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

// Size the source to the customer viewport before the first navigation while
// leaving Chromium on its native desktop identity and viewport path.
await patch("host/session.js", [
  [
    "new PlaywrightSourceBrowser();",
    "new PlaywrightSourceBrowser({ initialViewport: options?.initialViewport });",
  ],
]);
await patch("host/playwright-source.js", [
  [
    "            this.ownedSources.add(source);\n        }\n        catch (error) {",
    `            this.ownedSources.add(source);
            if (this.options.initialViewport)
                await source.setViewportSize(this.options.initialViewport, 1);
        }
        catch (error) {`,
  ],
]);

// Viewers on touch devices need a real touch gesture in the source. The
// upstream protocol only forwarded compatibility mouse events, which turn
// every tap into a click and cannot scroll the source natively. Chromium
// dispatches these gestures without enabling touch capability emulation.
await patch("shared/protocol.js", [
  [
    "kind: z.literal('pointer'),\n        phase:",
    "kind: z.literal('pointer'),\n        touch: z.literal(true).optional(),\n        phase:",
  ],
]);
// A recorder ViewportResize event can be delivered after a newer host viewport
// action already updated engine state (for example during rapid resizes). Treat
// the source page's current owned viewport as authoritative so a stale record
// cannot resize the replay iframe back to an old dimension.
await patch("host/engine.js", [
  [
    `        if (event.type === EventType.IncrementalSnapshot &&
            event.data.source === IncrementalSource.ViewportResize) {
            const { width, height } = event.data;
            if (this.metadata?.type === EventType.Meta)`,
    `        if (event.type === EventType.IncrementalSnapshot &&
            event.data.source === IncrementalSource.ViewportResize) {
            const { width, height } = event.data;
            const viewport = this.page.viewportSize();
            if (viewport && (viewport.width !== width || viewport.height !== height))
                return;
            if (this.metadata?.type === EventType.Meta)`,
  ],
  [
    "            const captured = action.kind === 'pointer' && action.point.space === 'viewport';",
    `            const touch = action.kind === 'pointer' && action.touch === true;
            const captured = action.kind === 'pointer' && action.point.space === 'viewport';
            if (touch && (action.button !== 'left' || (action.phase === 'down' ? this.heldButtons.size : !this.pointerOrigin?.touch)))
                throw new CommandError('target_changed');`,
  ],
  [
    "            const point = await this.resolvePoint(action.point, action.kind === 'wheel' ? action : undefined, captured);",
    "            const point = touch && action.phase === 'up' ? {} : await this.resolvePoint(action.point, action.kind === 'wheel' ? action : undefined, captured);",
  ],
  [
    "this.pointerOrigin = { node: action.point.node, epoch: command.epoch };",
    "this.pointerOrigin = { node: action.point.node, epoch: command.epoch, touch };",
  ],
  [
    "            await this.cdp.send('Input.dispatchMouseEvent', {\n                type: action.phase === 'down'",
    `            if (touch) {
                await this.cdp.send('Input.dispatchTouchEvent', {
                    type: action.phase === 'down' ? 'touchStart' : action.phase === 'up' ? 'touchEnd' : 'touchMove',
                    touchPoints: action.phase === 'up' ? [] : [point],
                    modifiers: action.modifiers,
                });
            }
            else await this.cdp.send('Input.dispatchMouseEvent', {
                type: action.phase === 'down'`,
  ],
  [
    `        if (this.heldButtons.size)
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
            });`,
    `        if (this.pointerOrigin?.touch) {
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
        }`,
  ],
]);

// Reusing the input proxy after a source type change must update the proxy's
// own type before the next focus sync; otherwise a revealed source field stays
// rendered as a password control over plaintext. Touch pointers use FloeBrowser's
// existing DOM hit-testing and drag queue, and only editable targets engage the
// hidden input sink so tapping a page or CAPTCHA tile never opens a keyboard.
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
  [
    "    bindInput() {",
    `    editableControl(target) {
        if (!target || typeof target.closest !== 'function')
            return false;
        let control = target.closest('select, input, textarea, [contenteditable], [data-floebrowser-editable]');
        if (!control) {
            const label = target.closest('label');
            control = label?.control ?? null;
        }
        if (!control)
            return false;
        if (control.tagName === 'SELECT')
            return true;
        if (control.tagName === 'TEXTAREA')
            return !control.disabled && !control.readOnly;
        if (control.tagName === 'INPUT') {
            if (control.disabled || control.readOnly)
                return false;
            return /^(text|search|url|tel|email|password|number)$/.test(control.type);
        }
        const editable = control.getAttribute('contenteditable') ?? control.getAttribute('data-floebrowser-editable');
        return editable !== 'false';
    }
    bindTouchInput() {
        const action = (phase, point) => ({
            kind: 'pointer',
            touch: true,
            phase,
            point,
            button: 'left',
            buttons: phase === 'up' ? 0 : 1,
            modifiers: 0,
            clicks: 1,
        });
        this.listen(this.inputSurface, 'pointerdown', (event) => {
            if (event.pointerType !== 'touch' || !event.isPrimary || !this.controlled || !this.ready)
                return;
            const hit = this.hit(event);
            if (!hit)
                return;
            const select = hit.target.closest('select');
            if (select) {
                const proxy = this.proxyFor(select);
                event.preventDefault();
                this.inputEngaged = true;
                this.sourceFocus = undefined;
                if (event.target !== proxy) {
                    proxy.focus({ preventScroll: true });
                    if (typeof proxy.showPicker === 'function')
                        proxy.showPicker();
                }
                return;
            }
            const point = this.point(hit);
            if (!point)
                return;
            event.preventDefault();
            this.inputSurface.setPointerCapture(event.pointerId);
            this.media.interact(event);
            this.heldInput = true;
            this.sourceFocus = undefined;
            this.clearProxy();
            this.inputEngaged = this.editableControl(hit.target);
            if (this.inputEngaged)
                this.sink.focus({ preventScroll: true });
            else
                this.sink.blur();
            const drag = { target: hit.target, node: point.node, touchID: event.pointerId, active: true, inFlight: 0 };
            this.drag = drag;
            void this.sendDragAction(action('down', point), drag);
        });
        this.listen(this.inputSurface, 'pointermove', (event) => {
            const drag = this.drag;
            if (drag?.touchID !== event.pointerId || !drag.active)
                return;
            const point = this.dragPoint(event, drag);
            if (!point)
                return;
            drag.queued = action('move', point);
            if (!drag.inFlight)
                this.flushDragMove();
        });
        this.listen(this.inputSurface, 'pointerup', (event) => {
            const drag = this.drag;
            if (drag?.touchID !== event.pointerId || !drag.active)
                return;
            event.preventDefault();
            this.flushDragMove();
            drag.active = false;
            void this.sendDragAction(action('up', { node: drag.node, space: 'viewport', x: 0, y: 0 }), drag).then(() => {
                if (this.drag === drag)
                    this.drag = undefined;
            });
        });
        this.listen(this.inputSurface, 'pointercancel', (event) => {
            if (this.drag?.touchID !== event.pointerId)
                return;
            this.cancelInput();
        });
    }
    bindInput() {`,
  ],
  [
    "    bindInput() {\n        for (const target of [this.inputSurface, this.sink]) {",
    "    bindInput() {\n        this.bindTouchInput();\n        for (const target of [this.inputSurface, this.sink]) {",
  ],
  [
    "        this.listen(this.inputSurface, 'mousedown', (raw) => {\n            this.media.interact(raw);\n            const event = raw;",
    `        this.listen(this.inputSurface, 'mousedown', (raw) => {
            this.media.interact(raw);
            const event = raw;
            if (this.drag?.touchID !== undefined || event.sourceCapabilities?.firesTouchEvents) {
                event.preventDefault();
                return;
            }`,
  ],
  [
    "            this.sourceFocus = undefined;\n            this.clearProxy();\n            this.sink.focus({ preventScroll: true });\n            this.heldInput = true;",
    `            this.inputEngaged = this.editableControl(hit.target);
            this.sourceFocus = undefined;
            this.clearProxy();
            if (this.inputEngaged)
                this.sink.focus({ preventScroll: true });
            else
                this.sink.blur();
            this.heldInput = true;`,
  ],
  [
    "            if (!drag?.active)\n                return;\n            const event = raw;",
    "            if (!drag?.active || drag.touchID !== undefined || raw.sourceCapabilities?.firesTouchEvents)\n                return;\n            const event = raw;",
  ],
  [
    "            const drag = this.drag;\n            if (drag?.active) {\n                if (!event.buttons) {",
    `            const drag = this.drag;
            if (event.sourceCapabilities?.firesTouchEvents)
                return;
            if (drag?.active) {
                if (drag.touchID !== undefined)
                    return;
                if (!event.buttons) {`,
  ],
  [
    "                this.controlled = message.active;\n                if (!message.active) {",
    `                this.controlled = message.active;
                // The source viewport belongs to the active controller. Invalidate
                // the last requested viewport across handoffs so a returning
                // controller resizes the source instead of skipping its size.
                this.requestedViewport = '';
                if (!message.active) {`,
  ],
  [
    "        if (!this.inputEngaged ||\n            this.composing ||\n            !this.sourceFocus ||\n            !this.replayer ||\n            !this.ready)\n            return;",
    `        if (this.composing ||
            !this.sourceFocus ||
            !this.replayer ||
            !this.ready)
            return;`,
  ],
  [
    "        if (!element?.isConnected) {\n            this.clearProxy();\n            this.sink.focus({ preventScroll: true });\n            return;\n        }",
    `        if (!element?.isConnected) {
            this.inputEngaged = false;
            this.clearProxy();
            this.sink.blur();
            return;
        }`,
  ],
  [
    "        const proxy = this.proxyFor(element);\n        if (!proxy) {\n            this.sink.focus({ preventScroll: true });\n            return;\n        }",
    `        if (!this.editableControl(element)) {
            this.inputEngaged = false;
            this.clearProxy();
            this.sink.blur();
            return;
        }
        this.inputEngaged = true;
        const proxy = this.proxyFor(element);
        if (!proxy) {
            if (!(element.isContentEditable || element.hasAttribute('data-floebrowser-editable'))) {
                this.inputEngaged = false;
                this.sink.blur();
                return;
            }
            this.sink.focus({ preventScroll: true });
            return;
        }`,
  ],
]);
