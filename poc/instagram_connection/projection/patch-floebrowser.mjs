// Narrow, version-pinned fixes against the published @floegence/floebrowser 0.1.28 files.
// Run only on a fresh install. Every patched source is verified fail-closed before editing.
import { readFile, writeFile } from "node:fs/promises";
import { createHash } from "node:crypto";
import { createRequire } from "node:module";
import { join, resolve } from "node:path";

const runtime = resolve(process.argv[2]);
const require = createRequire(join(runtime, "package.json"));
const { build } = require("esbuild");
const upstream = join(runtime, "node_modules/@floegence/floebrowser");
const manifest = JSON.parse(await readFile(join(upstream, "package.json"), "utf8"));
if (manifest.version !== "0.1.28")
  throw new Error("Review the FloeBrowser integration patches before changing its version");

const PRISTINE = {
  "host/recorder.js": {
    sha256: "fb165e03341fc2bda9762d2b59fc9dd186560fb15452a7f8d2045d7d2a26a2d0",
    lines: 484,
  },
  "host/playwright-source.js": {
    sha256: "9a2dbe5e40d95be3ea6631edf0e8472c4b592314f2e512d35c6d73e68b7b8245",
    lines: 315,
  },
  "host/cdp-source.js": {
    sha256: "a7288a0fde681a5d57a267f76747515a78b98a17136856273f5180baf2086324",
    lines: 691,
  },
  "host/engine.js": {
    sha256: "d40640cf51d10dbaf0b2182114fee4733336698e22aca73b7945e760c4451976",
    lines: 1742,
  },
  "viewer/input-geometry.js": {
    sha256: "f398c34c279714a71ca5515306bad1c33741807f0dd21adead65ba7ab49e3aae",
    lines: 190,
  },
  "viewer/replay.js": {
    sha256: "ef254b7354bfe1f57f4fd614b8cca1ad77e4eda92958f3fb1b73e33c58c9ba36",
    lines: 147,
  },
  "viewer/client.js": {
    sha256: "20bb53a51199e414b8b71e003f4b5e9e4a7f57d91b4a09fba8a3c4f47fc6f027",
    lines: 1746,
  },
};
// FloeBrowser 0.1.28 bundles @rrweb/replay 2.1.7 for the viewer's Replayer.
const PRISTINE_PACKAGES = {
  "@rrweb/replay/dist/replay.js": {
    path: join(runtime, "node_modules/@rrweb/replay/dist/replay.js"),
    sha256: "f8cdf98e8c5e4ef52c2f3b898af0645fb28b71e4fdc26859e5ae5486ad41c4c4",
    lines: 12887,
  },
};

async function patch(relativePath, replacements) {
  const vendored = PRISTINE_PACKAGES[relativePath];
  const expected = vendored ?? PRISTINE[relativePath];
  if (!expected)
    throw new Error(`Unlisted FloeBrowser patch target: ${relativePath}`);
  const path = vendored?.path ?? join(upstream, "dist", relativePath);
  const original = await readFile(path, "utf8");
  const digest = createHash("sha256").update(original).digest("hex");
  const lineCount = original.split("\n").length - 1;
  if (digest !== expected.sha256 || lineCount !== expected.lines)
    throw new Error(`Pristine FloeBrowser 0.1.28 mismatch in ${relativePath}: ${digest} (${lineCount} lines)`);
  let content = original;
  for (const [before, after, options] of replacements) {
    const occurrences = content.split(before).length - 1;
    if (options?.all ? occurrences < 1 : occurrences !== 1)
      throw new Error(`Unexpected FloeBrowser source in ${relativePath}: ${before.slice(0, 120)}`);
    content = options?.all
      ? content.split(before).join(after)
      : content.replace(before, () => after);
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

// The viewer-only scroll/touch adapter is non-native behavior because upstream
// 0.1.28 has no local optimistic scrolling or native coarse-pointer touch path.
// It stays isolated in replay.js (remote scroll guard hook) and client.js.
await patch("viewer/replay.js", [
  [
    "export const liveScroll = {",
    "export const localScrollGuards = new WeakMap();\nexport const liveScroll = {",
  ],
  [
    `        const target = node.nodeType === 9 ? node.defaultView : node;
        // Source CSS can request smooth scrolling too. These are already-observed
        // positions, so even that animation must only run at the source.
        target?.scrollTo({ left: x, top: y, behavior: 'instant' });`,
    `        const target = node.nodeType === 9 ? node.defaultView : node;
        const guard = localScrollGuards.get(replayer);
        const position = guard?.prepareRemoteScroll
            ? guard.prepareRemoteScroll(target, x, y)
            : { x, y };
        if (!position)
            return;
        // Source CSS can request smooth scrolling too. These are already-observed
        // positions, so even that animation must only run at the source.
        target?.scrollTo({ left: position.x, top: position.y, behavior: 'instant' });`,
  ],
]);

const scrollTouchAdapter = `    editableControl(target) {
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
    isCoarsePointer() {
        return typeof window !== 'undefined' && typeof window.matchMedia === 'function' &&
            window.matchMedia('(pointer: coarse)').matches;
    }
    canonicalScrollTarget(node) {
        if (!node)
            return { key: undefined, doc: undefined, element: undefined, root: false };
        const doc = node.nodeType === 9
            ? node
            : node.document ?? node.ownerDocument;
        if (!doc)
            return { key: undefined, doc: undefined, element: undefined, root: false };
        if (node === doc || node === doc.defaultView || node === doc.documentElement || node === doc.scrollingElement)
            return { key: doc, doc, element: doc.scrollingElement || doc.documentElement, root: true };
        return { key: node, doc, element: node, root: false };
    }
    isRootScrollNode(node) {
        return this.canonicalScrollTarget(node).root;
    }
    readScrollPosition(entry) {
        if (!entry?.element)
            return { x: 0, y: 0 };
        return { x: entry.element.scrollLeft ?? 0, y: entry.element.scrollTop ?? 0 };
    }
    applyScrollPosition(entry, x, y) {
        if (!entry?.element)
            return;
        if (entry.root) {
            const win = entry.doc?.defaultView;
            if (win && typeof win.scrollTo === 'function')
                win.scrollTo({ left: 0, top: y, behavior: 'instant' });
            else
                entry.element.scrollTo({ left: 0, top: y, behavior: 'instant' });
            return;
        }
        entry.element.scrollTo({ left: x, top: y, behavior: 'instant' });
    }
    createScrollGuard() {
        const view = this;
        const states = new Map();
        const getState = (entry) => {
            let state = states.get(entry.key);
            if (!state) {
                state = {
                    entry,
                    touchActive: false,
                    wheelPending: false,
                    directTouch: false,
                    remoteApplied: null,
                    remoteDeferred: null,
                    localApplied: null,
                    touchLast: null,
                    touchOrigin: null,
                };
                states.set(entry.key, state);
            }
            return state;
        };
        const stateForNode = (node) => {
            const entry = view.canonicalScrollTarget(node);
            return entry.key ? getState(entry) : undefined;
        };
        const settle = (state) => {
            if (!state || state.touchActive || state.wheelPending || state.directTouch)
                return;
            const deferred = state.remoteDeferred;
            state.remoteDeferred = null;
            if (!deferred)
                return;
            const current = view.readScrollPosition(state.entry);
            const targetX = state.entry.root ? 0 : deferred.x;
            if (Math.abs(current.x - targetX) <= 1 && Math.abs(current.y - deferred.y) <= 1)
                return;
            state.remoteApplied = { x: targetX, y: deferred.y };
            view.applyScrollPosition(state.entry, targetX, deferred.y);
        };
        return {
            reset() {
                states.clear();
                view.touchGesture = undefined;
                view.fineTouchGesture = undefined;
                view.pendingPan = undefined;
                view.lastTouchHit = undefined;
            },
            stateForNode,
            settleNode(node) {
                const state = stateForNode(node);
                if (state)
                    settle(state);
            },
            markWheelPending(node) {
                const state = stateForNode(node);
                if (state)
                    state.wheelPending = true;
                return state;
            },
            prepareRemoteScroll(target, x, y) {
                const entry = view.canonicalScrollTarget(target);
                if (!entry.key)
                    return { x, y };
                const state = getState(entry);
                const position = { x: entry.root ? 0 : x, y };
                const held = view.touchGesture && view.touchGesture.baseline?.has(entry.key);
                if (state.touchActive || state.wheelPending || state.directTouch || held) {
                    state.remoteDeferred = position;
                    return null;
                }
                state.remoteDeferred = null;
                state.remoteApplied = position;
                return position;
            },
            settleWheels() {
                for (const state of states.values()) {
                    if (!state.wheelPending)
                        continue;
                    state.wheelPending = false;
                    settle(state);
                }
            },
            applyLocalScroll(node, dx, dy) {
                const state = stateForNode(node);
                if (!state)
                    return;
                const entry = state.entry;
                const el = entry.element;
                if (!el)
                    return;
                const current = view.readScrollPosition(entry);
                const horizontal = entry.root ? 0 : dx;
                const maxTop = Math.max(0, el.scrollHeight - el.clientHeight);
                const maxLeft = Math.max(0, el.scrollWidth - el.clientWidth);
                const nextTop = Math.max(0, Math.min(maxTop, current.y + dy));
                const nextLeft = entry.root ? 0 : Math.max(0, Math.min(maxLeft, current.x + horizontal));
                state.localApplied = { x: nextLeft, y: nextTop };
                view.applyScrollPosition(entry, nextLeft, nextTop);
            },
            releaseTouchGesture(gesture, directStates) {
                if (directStates) {
                    for (const state of directStates) {
                        state.directTouch = false;
                        settle(state);
                    }
                }
                if (!gesture?.baseline)
                    return;
                for (const key of gesture.baseline.keys()) {
                    const state = states.get(key);
                    if (state)
                        settle(state);
                }
            },
        };
    }
    bindScrollAdapter() {
        this.listen(this.inputSurface, 'pointerdown', (event) => this.handleFineTouchDown(event), { passive: false });
        this.listen(this.inputSurface, 'pointermove', (event) => this.handleFineTouchMove(event), { passive: false });
        this.listen(this.inputSurface, 'pointerup', (event) => this.handleFineTouchUp(event), { passive: false });
        this.listen(this.inputSurface, 'pointercancel', (event) => this.handleFineTouchCancel(event), { passive: false });
    }
    resetReplayTouchBindings(doc) {
        if (!doc)
            return;
        const binding = this.touchDocuments.get(doc);
        if (binding) {
            this.touchDocuments.delete(doc);
            binding.disconnect();
            for (const [type, listener, options] of binding.listeners)
                doc.removeEventListener(type, listener, options);
        }
        for (const frame of doc.querySelectorAll('iframe,frame')) {
            try {
                this.resetReplayTouchBindings(frame.contentDocument);
            }
            catch {
                /* Cross-origin frames are not part of the controllable projection document. */
            }
        }
    }
    rebindReplayAttachDocuments(adds) {
        if (!Array.isArray(adds))
            return;
        for (const addition of adds) {
            const frame = this.replayer?.getMirror().getNode(addition?.parentId);
            if (!frame || !['IFRAME', 'FRAME'].includes(frame.nodeName))
                continue;
            try {
                this.bindReplayTouchDocument(frame.contentDocument, true);
            }
            catch {
                /* Cross-origin frames are not part of the controllable projection document. */
            }
        }
    }
    bindReplayTouchDocument(doc, force = false) {
        if (!doc)
            return;
        const previous = this.touchDocuments.get(doc);
        if (previous && !force)
            return;
        if (previous) {
            this.touchDocuments.delete(doc);
            previous.disconnect();
            for (const [type, listener, options] of previous.listeners)
                doc.removeEventListener(type, listener, options);
        }
        const listeners = [
            ['click', (event) => {
                event.preventDefault();
                event.stopImmediatePropagation();
            }, { capture: true, passive: false }],
            ['pointerdown', (event) => this.handleReplayTouchDown(event), { capture: true, passive: true }],
            ['pointerup', (event) => this.handleReplayTouchUp(event), { capture: true, passive: true }],
            ['pointercancel', (event) => this.handleReplayTouchCancel(event), { capture: true, passive: true }],
            ['focusin', (event) => this.handleReplayFocusIn(event), { capture: true }],
            ['scroll', (event) => this.handleReplayScroll(event), { capture: true, passive: true }],
            ['scrollend', (event) => this.handleReplayScrollEnd(event), { capture: true, passive: true }],
        ];
        for (const [type, listener, options] of listeners)
            doc.addEventListener(type, listener, options);
        let observer;
        const binding = {
            listeners,
            disconnect() {
                observer?.disconnect();
            },
        };
        this.touchDocuments.set(doc, binding);
        let initial = force;
        const bindFrames = () => {
            const forceChildren = initial;
            initial = false;
            for (const frame of doc.querySelectorAll('iframe,frame')) {
                try {
                    this.bindReplayTouchDocument(frame.contentDocument, forceChildren);
                }
                catch {
                    /* Cross-origin frames are not part of the controllable projection document. */
                }
                if (!this.touchFrames.has(frame)) {
                    this.touchFrames.add(frame);
                    frame.addEventListener('load', () => {
                        try {
                            this.bindReplayTouchDocument(frame.contentDocument, true);
                        }
                        catch {
                            /* Cross-origin frames are not part of the controllable projection document. */
                        }
                    });
                }
            }
        };
        bindFrames();
        const root = doc.documentElement;
        if (root && typeof MutationObserver === 'function') {
            observer = new MutationObserver(bindFrames);
            observer.observe(root, { childList: true, subtree: true });
        }
    }
    replayPointerHostPoint(event) {
        if (!this.replayer?.iframe)
            return undefined;
        let x = event.clientX;
        let y = event.clientY;
        let doc = event.target?.ownerDocument ?? event.view?.document;
        if (!doc)
            return undefined;
        while (doc) {
            const win = doc.defaultView;
            const frame = win?.frameElement;
            if (!frame)
                break;
            const rect = frame.getBoundingClientRect();
            const width = frame.offsetWidth || 1;
            const height = frame.offsetHeight || 1;
            x = rect.left + (frame.clientLeft + x) * rect.width / width;
            y = rect.top + (frame.clientTop + y) * rect.height / height;
            if (frame === this.replayer.iframe)
                return { x, y };
            doc = frame.ownerDocument;
        }
        return { x, y };
    }
    hitFromReplayEvent(event) {
        if (!this.replayer || !this.ready)
            return undefined;
        const host = this.replayPointerHostPoint(event);
        return host ? replayHit(this.replayer.iframe, host.x, host.y) : undefined;
    }
    captureScrollBaseline(target) {
        const baseline = new Map();
        const add = (node) => {
            const entry = this.canonicalScrollTarget(node);
            if (entry.key && !baseline.has(entry.key))
                baseline.set(entry.key, this.readScrollPosition(entry));
        };
        let current = target;
        let doc = target?.ownerDocument;
        while (current && doc) {
            add(doc);
            for (let el = current; el && el !== doc.documentElement; el = el.parentElement ?? el.getRootNode().host ?? null) {
                const style = doc.defaultView?.getComputedStyle?.(el);
                if (!style)
                    continue;
                if (/^(auto|scroll|overlay)$/.test(style.overflowY) || /^(auto|scroll|overlay)$/.test(style.overflowX))
                    add(el);
            }
            const frame = doc.defaultView?.frameElement;
            if (!frame || frame === this.replayer?.iframe)
                break;
            current = frame;
            doc = frame.ownerDocument;
        }
        return baseline;
    }
    beginTouchGesture(event, hit) {
        this.pendingPan = undefined;
        const gesture = {
            pointerId: event.pointerId,
            hit,
            baseline: this.captureScrollBaseline(hit.target),
            cancelled: false,
            scrolling: false,
            directStates: new Set(),
        };
        this.touchGesture = gesture;
        this.lastTouchHit = hit;
        return gesture;
    }
    finishTouchGesture(gesture) {
        if (this.touchGesture === gesture)
            this.touchGesture = undefined;
        this.scrollGuard.releaseTouchGesture(gesture, gesture.directStates);
    }
    queueReplayWheel(mapped, dx, dy, modifierMask, directState) {
        if (!this.controlled || !this.connected || !this.ready || !mapped?.node || !this.replayer)
            return false;
        const node = this.replayer.getMirror().getId(mapped.node);
        if (node < 1)
            return false;
        const root = this.isRootScrollNode(mapped.node);
        const wheelDx = root ? 0 : Math.max(-4000, Math.min(4000, dx));
        const wheelDy = Math.max(-4000, Math.min(4000, dy));
        if (wheelDx === 0 && wheelDy === 0)
            return false;
        const state = this.scrollGuard.markWheelPending(mapped.node);
        if (directState && state)
            state.directTouch = true;
        this.queueWheel({
            kind: 'wheel',
            point: { space: 'viewport', node, x: mapped.x, y: mapped.y },
            dx: wheelDx,
            dy: wheelDy,
            modifiers: modifierMask,
        });
        return true;
    }
    focusTouchTarget(hit) {
        this.sourceFocus = undefined;
        this.clearProxy();
        this.inputEngaged = this.editableControl(hit.target);
        if (this.inputEngaged)
            this.sink.focus({ preventScroll: true });
        else
            this.sink.blur();
    }
    touchTap(hit) {
        if (!hit || !this.controlled || !this.ready)
            return;
        const select = hit.target.closest?.('select');
        if (select) {
            const proxy = this.proxyFor(select);
            this.inputEngaged = true;
            this.sourceFocus = undefined;
            proxy.focus({ preventScroll: true });
            if (typeof proxy.showPicker === 'function')
                proxy.showPicker();
            return;
        }
        const point = this.point(hit);
        if (!point)
            return;
        this.focusTouchTarget(hit);
        const base = {
            kind: 'pointer',
            point,
            button: 'left',
            clicks: 1,
        };
        void this.dispatch({ ...base, phase: 'down', buttons: 1, modifiers: 0 });
        void this.dispatch({ ...base, phase: 'up', buttons: 0, modifiers: 0 });
    }
    handleReplayTouchDown(raw) {
        if (raw.pointerType !== 'touch' || !raw.isPrimary)
            return;
        if (!this.controlled) {
            this.container.dispatchEvent(new Event('vitreum-control-intent', { bubbles: true }));
            return;
        }
        if (!this.ready)
            return;
        const hit = this.hitFromReplayEvent(raw);
        if (!hit)
            return;
        this.beginTouchGesture(raw, hit);
    }
    handleReplayTouchUp(raw) {
        const gesture = this.touchGesture;
        if (!gesture || gesture.pointerId !== raw.pointerId || raw.pointerType !== 'touch')
            return;
        this.touchGesture = undefined;
        if (gesture.cancelled || gesture.scrolling) {
            this.finishTouchGesture(gesture);
            return;
        }
        const hit = this.hitFromReplayEvent(raw) ?? gesture.hit;
        this.finishTouchGesture(gesture);
        this.touchTap(hit);
    }
    handleReplayTouchCancel(raw) {
        const gesture = this.touchGesture;
        if (!gesture || gesture.pointerId !== raw.pointerId)
            return;
        gesture.cancelled = true;
        this.touchGesture = undefined;
        this.pendingPan = gesture;
    }
    handleReplayFocusIn(raw) {
        const target = raw.target;
        if (!target || target.nodeType !== 1)
            return;
        if (this.editableControl(target)) {
            if (typeof target.blur === 'function')
                target.blur();
            this.inputEngaged = true;
            this.sourceFocus = undefined;
            this.clearProxy();
            this.sink.focus({ preventScroll: true });
            return;
        }
        if (typeof target.blur === 'function')
            target.blur();
        this.inputEngaged = false;
        this.clearProxy();
        this.sink.blur();
    }
    handleReplayScroll(raw) {
        const target = raw.target;
        const entry = this.canonicalScrollTarget(target);
        if (!entry.key)
            return;
        const state = this.scrollGuard.stateForNode(target);
        if (!state)
            return;
        const pos = this.readScrollPosition(entry);
        const gesture = this.touchGesture;
        const pending = this.pendingPan;
        if (entry.root && (pos.x !== 0 || entry.element.scrollLeft !== 0)) {
            entry.element.scrollLeft = 0;
            pos.x = 0;
        }
        if (state.remoteApplied) {
            if (Math.abs(pos.x - state.remoteApplied.x) <= 1 && Math.abs(pos.y - state.remoteApplied.y) <= 1) {
                state.remoteApplied = null;
                return;
            }
            state.remoteApplied = null;
        }
        if (state.directTouch) {
            if (state.localApplied &&
                Math.abs(pos.x - state.localApplied.x) <= 1 &&
                Math.abs(pos.y - state.localApplied.y) <= 1)
                state.localApplied = null;
            return;
        }
        if (state.localApplied) {
            if (Math.abs(pos.x - state.localApplied.x) <= 1 && Math.abs(pos.y - state.localApplied.y) <= 1)
                state.localApplied = null;
            else
                state.localApplied = null;
        }
        const baselineGesture = gesture && gesture.baseline.has(entry.key)
            ? gesture
            : pending && pending.baseline.has(entry.key)
                ? pending
                : undefined;
        if (!state.touchActive) {
            if (!baselineGesture?.hit)
                return;
            state.touchActive = true;
            if (this.touchGesture === baselineGesture)
                baselineGesture.scrolling = true;
            if (this.pendingPan === baselineGesture)
                this.pendingPan = undefined;
            const base = baselineGesture.baseline.get(entry.key);
            state.touchLast = base ? { x: base.x, y: base.y } : { x: pos.x, y: pos.y };
            state.touchOrigin = baselineGesture.hit;
            this.lastTouchHit = baselineGesture.hit;
        }
        else if (gesture && gesture.baseline.has(entry.key)) {
            gesture.scrolling = true;
        }
        const last = state.touchLast;
        if (!last) {
            state.touchLast = { x: pos.x, y: pos.y };
            return;
        }
        let dx = pos.x - last.x;
        const dy = pos.y - last.y;
        state.touchLast = { x: pos.x, y: pos.y };
        if (entry.root)
            dx = 0;
        if (dx === 0 && dy === 0)
            return;
        const origin = state.touchOrigin ?? this.lastTouchHit;
        if (!origin)
            return;
        const mapped = mapWheelPoint(origin.target, {
            unsupported: UNSUPPORTED_REPLAY_SELECTOR,
            space: 'client',
            x: origin.x,
            y: origin.y,
            dx,
            dy,
        });
        if (!mapped?.node)
            return;
        this.queueReplayWheel(mapped, dx, dy, 0);
    }
    handleReplayScrollEnd(raw) {
        const entry = this.canonicalScrollTarget(raw.target);
        if (!entry.key)
            return;
        const state = this.scrollGuard.stateForNode(raw.target);
        if (!state)
            return;
        if (state.touchActive) {
            state.touchActive = false;
            state.touchLast = null;
            state.touchOrigin = null;
        }
        // A touch pan whose pointer was cancelled before its first scroll event
        // waits in pendingPan for that event. Scrollend from a different scroller,
        // including the tail of an earlier inertial pan, must not discard it.
        if (this.pendingPan?.baseline.has(entry.key))
            this.pendingPan = undefined;
        this.scrollGuard.settleNode(raw.target);
    }
    replayScale() {
        const iframe = this.replayer?.iframe;
        if (!iframe)
            return 1;
        const rect = iframe.getBoundingClientRect();
        const width = iframe.offsetWidth || 0;
        return width && rect.width ? rect.width / width : 1;
    }
    handleFineTouchDown(raw) {
        if (raw.pointerType !== 'touch' || !raw.isPrimary || this.isCoarsePointer())
            return;
        if (!this.controlled || !this.ready)
            return;
        const hit = this.hit(raw);
        if (!hit)
            return;
        raw.preventDefault();
        this.fineTouchGesture = this.beginTouchGesture(raw, hit);
        this.fineTouchGesture.pointerX = raw.clientX;
        this.fineTouchGesture.pointerY = raw.clientY;
    }
    handleFineTouchMove(raw) {
        const gesture = this.fineTouchGesture;
        if (!gesture || raw.pointerId !== gesture.pointerId || raw.pointerType !== 'touch')
            return;
        if (!this.controlled || !this.ready) {
            raw.preventDefault();
            return;
        }
        raw.preventDefault();
        const scale = this.replayScale() || 1;
        const dxScreen = raw.clientX - gesture.pointerX;
        const dyScreen = raw.clientY - gesture.pointerY;
        gesture.pointerX = raw.clientX;
        gesture.pointerY = raw.clientY;
        const dx = -dxScreen / scale;
        const dy = -dyScreen / scale;
        if (dx === 0 && dy === 0)
            return;
        const origin = gesture.hit;
        const mapped = mapWheelPoint(origin.target, {
            unsupported: UNSUPPORTED_REPLAY_SELECTOR,
            space: 'client',
            x: origin.x,
            y: origin.y,
            dx,
            dy,
        });
        if (!mapped?.node)
            return;
        const root = this.isRootScrollNode(mapped.node);
        const wheelDx = root ? 0 : Math.max(-4000, Math.min(4000, dx));
        const wheelDy = Math.max(-4000, Math.min(4000, dy));
        if (wheelDx === 0 && wheelDy === 0)
            return;
        const state = this.scrollGuard.stateForNode(mapped.node);
        if (!state)
            return;
        state.directTouch = true;
        gesture.directStates.add(state);
        state.localApplied = null;
        this.scrollGuard.applyLocalScroll(mapped.node, wheelDx, wheelDy);
        if (this.queueReplayWheel(mapped, wheelDx, wheelDy, 0, true))
            gesture.scrolling = true;
    }
    handleFineTouchUp(raw) {
        const gesture = this.fineTouchGesture;
        if (!gesture || raw.pointerId !== gesture.pointerId || raw.pointerType !== 'touch')
            return;
        this.fineTouchGesture = undefined;
        raw.preventDefault();
        const hit = this.hit(raw) ?? gesture.hit;
        this.finishTouchGesture(gesture);
        if (!gesture.cancelled && !gesture.scrolling && hit)
            this.touchTap(hit);
    }
    handleFineTouchCancel(raw) {
        const gesture = this.fineTouchGesture;
        if (!gesture || raw.pointerId !== gesture.pointerId)
            return;
        this.fineTouchGesture = undefined;
        gesture.cancelled = true;
        this.finishTouchGesture(gesture);
    }
    bindInput() {`;

await patch("viewer/client.js", [
  [
    `    point(hit) {
        const node = this.replayer.getMirror().getId(hit.target);
        const rect = hit.target.getBoundingClientRect();
        if (node < 1 || !rect.width || !rect.height)
            return;
        return {
            node,
            x: Math.max(0, Math.min(1, (hit.x - rect.left) / rect.width)),
            y: Math.max(0, Math.min(1, (hit.y - rect.top) / rect.height)),
        };
    }`,
    `    point(hit) {
        const target = hit.target;
        const node = this.replayer.getMirror().getId(target);
        const doc = target?.ownerDocument;
        const win = doc?.defaultView;
        const rootTarget = target === doc || target === doc?.documentElement ||
            target === doc?.body || target === doc?.scrollingElement;
        const rect = rootTarget && win
            ? { left: 0, top: 0, width: win.innerWidth, height: win.innerHeight }
            : target.getBoundingClientRect();
        if (node < 1 || !rect.width || !rect.height)
            return;
        return {
            node,
            x: Math.max(0, Math.min(1, (hit.x - rect.left) / rect.width)),
            y: Math.max(0, Math.min(1, (hit.y - rect.top) / rect.height)),
        };
    }`,
  ],
  [
    "import { liveEvents, liveFrameDocuments, liveScroll, liveSelection, svgStyles, mathElements, } from './replay.js';",
    "import { liveEvents, liveFrameDocuments, liveScroll, liveSelection, svgStyles, mathElements, localScrollGuards, } from './replay.js';",
  ],
  [
    "    queuedWheel;\n    wheelsInFlight = 0;",
    `    queuedWheels = [];
    wheelsInFlight = 0;
    scrollGuard;
    touchDocuments;
    touchFrames;
    touchGesture;
    fineTouchGesture;
    pendingPan;
    lastTouchHit;`,
  ],
  [
    "        this.bindInput();",
    `        this.touchDocuments = new WeakMap();
        this.touchFrames = new WeakSet();
        this.scrollGuard = this.createScrollGuard();
        this.bindInput();`,
  ],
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
    "                this.controlled = message.active;\n                if (!message.active) {",
    `                this.controlled = message.active;
                this.scrollGuard?.reset();
                if (!message.active) {`,
  ],
  [
    `                    'a,button,select,input[type=checkbox],input[type=radio]{cursor:pointer}',
                ],
            });
            this.replayer.on(ReplayerEvents.FullsnapshotRebuilded, () => {
                presentation.start();
            });`,
    `                    'a,button,select,input[type=checkbox],input[type=radio]{cursor:pointer}',
                    'html,body{overflow-x:clip!important;overscroll-behavior-x:none!important;touch-action:pan-y!important}',
                ],
            });
            localScrollGuards.set(this.replayer, this.scrollGuard);
            this.replayer.on(ReplayerEvents.FullsnapshotRebuilded, () => {
                presentation.start();
                const doc = this.replayer?.iframe?.contentDocument;
                this.resetReplayTouchBindings(doc);
                this.bindReplayTouchDocument(doc);
            });`,
  ],
  [
    `                if (event.type === EventType.FullSnapshot ||
                    (event.type === EventType.IncrementalSnapshot &&
                        event.data.source === IncrementalSource.Mutation)) {
                    this.applyFocus();
                }
                else if (event.type === EventType.IncrementalSnapshot &&`,
    `                if (event.type === EventType.FullSnapshot ||
                    (event.type === EventType.IncrementalSnapshot &&
                        event.data.source === IncrementalSource.Mutation)) {
                    this.applyFocus();
                    if (event.type === EventType.IncrementalSnapshot && event.data.isAttachIframe)
                        this.rebindReplayAttachDocuments(event.data.adds);
                }
                else if (event.type === EventType.IncrementalSnapshot &&`,
  ],
  [
    `    installInput() {
        this.replayer.enableInteract();
        this.replayer.iframe.setAttribute('scrolling', 'no');
        this.replayer.iframe.setAttribute('tabindex', '-1');
        // WebKit suppresses listeners even when installed by the host into an inert
        // document. All engines use this trusted surface; the iframe stays scriptless.
        this.replayer.iframe.style.pointerEvents = 'none';
    }`,
    `    installInput() {
        this.replayer.enableInteract();
        this.replayer.iframe.setAttribute('scrolling', 'no');
        this.replayer.iframe.setAttribute('tabindex', '-1');
        this.replayer.iframe.style.pointerEvents = 'none';
        this.scrollGuard?.reset();
        this.bindReplayTouchDocument(this.replayer.iframe.contentDocument);
        if (this.isCoarsePointer()) {
            this.replayer.iframe.setAttribute('scrolling', 'yes');
            this.replayer.iframe.style.pointerEvents = 'auto';
            this.replayer.iframe.style.touchAction = 'pan-y';
            this.inputSurface.style.pointerEvents = 'none';
        }
        else {
            this.replayer.iframe.style.touchAction = '';
            this.inputSurface.style.pointerEvents = '';
        }
    }`,
  ],
  [
    "    bindInput() {",
    scrollTouchAdapter,
  ],
  [
    "    bindInput() {\n        for (const target of [this.inputSurface, this.sink]) {",
    "    bindInput() {\n        this.bindScrollAdapter();\n        for (const target of [this.inputSurface, this.sink]) {",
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
    "    queueWheel(action) {\n        if (!this.controlled || !this.connected || !this.ready)\n            return;\n        this.flushDragMove();\n        const prior = this.queuedWheel;\n        if (prior &&\n            prior.point.node === action.point.node &&\n            prior.point.x === action.point.x &&\n            prior.point.y === action.point.y &&\n            prior.modifiers === action.modifiers &&\n            Math.sign(prior.dx) === Math.sign(action.dx) &&\n            Math.sign(prior.dy) === Math.sign(action.dy) &&\n            Math.abs(prior.dx + action.dx) <= 4000 &&\n            Math.abs(prior.dy + action.dy) <= 4000) {\n            prior.dx += action.dx;\n            prior.dy += action.dy;\n        }\n        else {\n            this.flushWheel();\n            this.queuedWheel = action;\n        }\n        if (!this.wheelsInFlight)\n            this.flushWheel();\n    }\n    flushWheel() {\n        const action = this.queuedWheel;\n        if (!action)\n            return;\n        this.queuedWheel = undefined;\n        const epoch = this.epoch;\n        const tab = this.tab;\n        this.wheelsInFlight++;\n        void this.sendAction(action).then((ok) => {\n            this.wheelsInFlight--;\n            // Merge only unsent input. An uncertain/rejected gesture is never retried.\n            if (!ok && epoch === this.epoch && tab === this.tab)\n                this.queuedWheel = undefined;\n            if (!this.wheelsInFlight)\n                this.flushWheel();\n        });\n    }",
    `    queueWheel(action) {
        if (!this.controlled || !this.connected || !this.ready)
            return;
        this.flushDragMove();
        const queued = this.queuedWheels;
        const prior = queued[queued.length - 1];
        if (prior &&
            prior.point.node === action.point.node &&
            prior.point.x === action.point.x &&
            prior.point.y === action.point.y &&
            prior.modifiers === action.modifiers &&
            Math.sign(prior.dx) === Math.sign(action.dx) &&
            Math.sign(prior.dy) === Math.sign(action.dy) &&
            Math.abs(prior.dx + action.dx) <= 4000 &&
            Math.abs(prior.dy + action.dy) <= 4000) {
            prior.dx += action.dx;
            prior.dy += action.dy;
        }
        else {
            queued.push(action);
        }
        if (!this.wheelsInFlight)
            this.flushWheel();
    }
    flushWheel() {
        if (this.wheelsInFlight)
            return;
        const action = this.queuedWheels.shift();
        if (!action) {
            this.scrollGuard?.settleWheels();
            return;
        }
        const epoch = this.epoch;
        const tab = this.tab;
        this.wheelsInFlight++;
        void this.sendAction(action).then((ok) => {
            this.wheelsInFlight--;
            // Merge only unsent input. An uncertain/rejected gesture is never retried.
            if (!ok && epoch === this.epoch && tab === this.tab)
                this.queuedWheels.length = 0;
            if (!this.wheelsInFlight)
                this.flushWheel();
        });
    }`,
  ],
  [
    `            const node = this.replayer.getMirror().getId(mapped.node);
            if (node < 1)
                return;
            const unit = event.deltaMode === 1
                ? 16
                : event.deltaMode === 2
                    ? this.viewport.height
                    : 1;
            this.queueWheel({
                kind: 'wheel',
                point: { space: 'viewport', node, x: mapped.x, y: mapped.y },
                dx: Math.max(-4000, Math.min(4000, event.deltaX * unit)),
                dy: Math.max(-4000, Math.min(4000, event.deltaY * unit)),
                modifiers: modifiers(event),
            });`,
    `            const node = this.replayer.getMirror().getId(mapped.node);
            if (node < 1)
                return;
            const unit = event.deltaMode === 1
                ? 16
                : event.deltaMode === 2
                    ? this.viewport.height
                    : 1;
            let dx = Math.max(-4000, Math.min(4000, event.deltaX * unit));
            const dy = Math.max(-4000, Math.min(4000, event.deltaY * unit));
            if (this.isRootScrollNode(mapped.node))
                dx = 0;
            this.scrollGuard.applyLocalScroll(mapped.node, dx, dy);
            this.queueReplayWheel(mapped, dx, dy, modifiers(event));`,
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
  [
    "    prepareFrame() {\n        const replayer = this.replayer, resources = this.resources;",
    `    prepareFrame() {
        if (this.replayer)
            localScrollGuards.delete(this.replayer);
        this.scrollGuard?.reset();
        const replayer = this.replayer, resources = this.resources;`,
  ],
  [
    "    clearFrame() {\n        this.resources?.dispose();",
    `    clearFrame() {
        if (this.replayer)
            localScrollGuards.delete(this.replayer);
        this.scrollGuard?.reset();
        this.resources?.dispose();`,
  ],
  // Preserve strict at-most-one-in-flight wheel sync and clear queued motion on every
  // lifecycle reset.
  ["this.queuedWheel = undefined;", "this.scrollGuard?.reset(); this.queuedWheels.length = 0;", { all: true }],
]);

// rrweb 2.1.7's live dialog emulation closes a replay <dialog> by removing its
// attributes without running the dialog's native close steps. A dialog opened
// by showModal() therefore stays in the top layer and leaves the replay
// document inert after the source closes it, breaking hit testing and native
// touch-scroll targeting. Invoke native close() while the open attribute is
// still present so modality, focus, and hit testing follow standard Chromium.
await patch("@rrweb/replay/dist/replay.js", [
  [
    `function removeDialogFromTopLevel(node2, attributeMutation) {
  if (node2.nodeName !== "DIALOG" || node2 instanceof BaseRRNode) return;
  const dialog = node2;
  if (!dialog.isConnected) {
    console.warn("dialog is not attached to the dom", dialog);
    return;
  }
  if (attributeMutation.attributes.open === null) {
    dialog.removeAttribute("open");
    dialog.removeAttribute("rr_open_mode");
  }
}`,
    `function removeDialogFromTopLevel(node2, attributeMutation) {
  if (node2.nodeName !== "DIALOG" || node2 instanceof BaseRRNode) return;
  const dialog = node2;
  if (!dialog.isConnected) {
    console.warn("dialog is not attached to the dom", dialog);
    return;
  }
  if (attributeMutation.attributes.open === null) {
    if (dialog.open && typeof dialog.close === "function") dialog.close();
    dialog.removeAttribute("open");
    dialog.removeAttribute("rr_open_mode");
  }
}`,
  ],
  [
    `          if (value === null) {
            target.removeAttribute(attributeName);
            if (attributeName === "open")
              removeDialogFromTopLevel(target, mutation);
          } else if (typeof value === "string") {`,
    `          if (value === null) {
            if (attributeName === "open")
              removeDialogFromTopLevel(target, mutation);
            target.removeAttribute(attributeName);
          } else if (typeof value === "string") {`,
  ],
]);

// Transient device emulation belongs to the source adapter and is applied once,
// last, through the existing CDP owner before the projection is navigated.
await patch("host/playwright-source.js", [
  [
    `            source = await CDPSourcePage.attach({
                id: id ?? target.targetInfo.targetId,
                transport: root,
                downloads: true,
                viewport: page.viewportSize() ?? undefined,
                setViewport: async (size, deviceScaleFactor) => {
                    if (this.options.windowViewport) {`,
    `            source = await CDPSourcePage.attach({
                id: id ?? target.targetInfo.targetId,
                transport: root,
                downloads: true,
                deviceProfile: this.options.deviceProfile,
                viewport: this.options.deviceProfile?.viewport ?? page.viewportSize() ?? undefined,
                mobile: this.options.deviceProfile?.mobile === true,
                setViewport: async (size, deviceScaleFactor) => {
                    if (this.options.deviceProfile)
                        return;
                    if (this.options.windowViewport) {`,
  ],
]);

await patch("host/cdp-source.js", [
  [
    `        this.size = options.viewport ?? null;
    }`,
    `        this.size = options.viewport ?? null;
        this.deviceProfile = options.deviceProfile ?? null;
        this.mobile = options.deviceProfile?.mobile === true;
        this.deviceProfileApplied = false;
    }`,
  ],
  [
    `        listen('Page.frameNavigated', ({ frame }) => navigate(frame));`,
    `        listen('Page.frameNavigated', ({ frame }) => {
            navigate(frame);
            if (transport === this.transport && frame.id === this.mainID)
                void this.restoreDeviceProfilePlatform().catch(() => { });
        });
        listen('Page.frameStartedLoading', ({ frameId }) => {
            if (transport === this.transport && frameId === this.mainID)
                void this.restoreDeviceProfilePlatform().catch(() => { });
        });`,
  ],
  [
    `            await page.addSession(options.transport, options.contexts);
            page.stopTitle = await observeSourceTitle(options.transport, (title) => {
                page.documentTitle = title;
                page.emit('titlechanged', title);
            });`,
    `            await page.addSession(options.transport, options.contexts);
            page.stopTitle = await observeSourceTitle(options.transport, (title) => {
                page.documentTitle = title;
                page.emit('titlechanged', title);
            });
            await page.applyDeviceProfile();`,
  ],
  [
    `    async setViewportSize(size, deviceScaleFactor = 1) {
        if (this.options.setViewport)
            await this.options.setViewport(size, deviceScaleFactor);
        else
            await this.transport.send('Emulation.setDeviceMetricsOverride', {
                ...size,
                deviceScaleFactor,
                mobile: false,
            });
        this.size = { ...size };
    }`,
    `    async applyDeviceProfile(profile = this.deviceProfile) {
        if (!profile)
            return;
        const orientationType = {
            'portrait-primary': 'portraitPrimary',
            'portrait-secondary': 'portraitSecondary',
            'landscape-primary': 'landscapePrimary',
            'landscape-secondary': 'landscapeSecondary',
        }[profile.screenOrientation?.type] ?? 'portraitPrimary';
        if (profile.mobile) {
            await this.transport.send('Emulation.setUserAgentOverride', {
                userAgent: profile.userAgent,
                acceptLanguage: profile.acceptLanguage,
                platform: profile.platform,
                userAgentMetadata: profile.userAgentMetadata,
            });
            await this.transport.send('Emulation.setDeviceMetricsOverride', {
                width: profile.viewport.width,
                height: profile.viewport.height,
                deviceScaleFactor: profile.deviceScaleFactor,
                mobile: true,
                screenWidth: profile.screen.width,
                screenHeight: profile.screen.height,
                screenOrientation: {
                    type: orientationType,
                    angle: profile.screenOrientation?.angle ?? 0,
                },
            });
            await this.transport.send('Emulation.setTouchEmulationEnabled', {
                enabled: true,
                maxTouchPoints: profile.touchPoints,
            });
            this.deviceProfileApplied = true;
        }
        else {
            await this.transport.send('Emulation.setDeviceMetricsOverride', {
                width: profile.viewport.width,
                height: profile.viewport.height,
                deviceScaleFactor: profile.deviceScaleFactor,
                mobile: false,
            });
            await this.transport.send('Emulation.setTouchEmulationEnabled', { enabled: false });
        }
        this.size = { ...profile.viewport };
    }
    // Chromium 158 can drop the emulated navigator.platform on a new main-frame document
    // navigation; reaffirm the same fixed in-memory profile without changing identity.
    async restoreDeviceProfilePlatform() {
        const profile = this.deviceProfile;
        if (!this.deviceProfileApplied || !profile?.mobile || this.closed || this.disposed)
            return;
        await this.transport.send('Emulation.setUserAgentOverride', {
            userAgent: profile.userAgent,
            acceptLanguage: profile.acceptLanguage,
            platform: profile.platform,
            userAgentMetadata: profile.userAgentMetadata,
        });
    }
    async setViewportSize(size, deviceScaleFactor = 1) {
        if (this.deviceProfile)
            return;
        if (this.options.setViewport)
            await this.options.setViewport(size, deviceScaleFactor);
        else
            await this.transport.send('Emulation.setDeviceMetricsOverride', {
                ...size,
                deviceScaleFactor,
                mobile: false,
            });
        this.size = { ...size };
    }`,
  ],
]);

await patch("host/engine.js", [
  [
    `    heldButtons = new Set();
    pointerOrigin;`,
    `    heldButtons = new Set();
    heldTouch = false;
    pointerOrigin;`,
  ],
  [
    `            this.heldKeys.clear();
            this.heldButtons.clear();
            this.pointerOrigin = undefined;
            this.updateState({ status: 'loading' });`,
    `            this.heldKeys.clear();
            this.heldButtons.clear();
            this.heldTouch = false;
            this.pointerOrigin = undefined;
            this.updateState({ status: 'loading' });`,
  ],
  [
    `        if (action.kind === 'viewport' || action.kind === 'zoom') {
            const display = action.kind === 'viewport'`,
    `        if (action.kind === 'viewport' || action.kind === 'zoom') {
            if (this.page.deviceProfile) {
                this.displayViewport = action.kind === 'viewport'
                    ? { width: action.width, height: action.height }
                    : this.displayViewport;
                return;
            }
            const display = action.kind === 'viewport'`,
  ],
  [
    `            await this.cdp.send('Input.dispatchMouseEvent', {
                type: action.phase === 'down'
                    ? 'mousePressed'
                    : action.phase === 'up'
                        ? 'mouseReleased'
                        : 'mouseMoved',
                ...point,
                button: action.phase === 'move' && !action.buttons ? 'none' : action.button,
                buttons: action.buttons,
                clickCount: action.clicks,
                modifiers: action.modifiers,
            });`,
    `            if (this.page.mobile && action.button === 'left') {
                if (action.phase === 'down' || action.phase === 'move' || action.phase === 'up') {
                    const type = action.phase === 'down'
                        ? (this.heldTouch ? 'touchMove' : 'touchStart')
                        : action.phase === 'up'
                            ? 'touchEnd'
                            : (this.heldTouch ? 'touchMove' : 'touchStart');
                    if (type !== 'touchStart' && type !== 'touchEnd' && !this.heldTouch)
                        return;
                    await this.cdp.send('Input.dispatchTouchEvent', {
                        type,
                        touchPoints: type === 'touchEnd'
                            ? []
                            : [{
                                x: point.x,
                                y: point.y,
                                id: 1,
                                radiusX: 1,
                                radiusY: 1,
                                force: action.phase === 'up' ? 0 : 1,
                            }],
                        modifiers: action.modifiers,
                    });
                    if (action.phase === 'down')
                        this.heldTouch = true;
                    else if (action.phase === 'up')
                        this.heldTouch = false;
                }
            }
            else {
                await this.cdp.send('Input.dispatchMouseEvent', {
                    type: action.phase === 'down'
                        ? 'mousePressed'
                        : action.phase === 'up'
                            ? 'mouseReleased'
                            : 'mouseMoved',
                    ...point,
                    button: action.phase === 'move' && !action.buttons ? 'none' : action.button,
                    buttons: action.buttons,
                    clickCount: action.clicks,
                    modifiers: action.modifiers,
                });
            }`,
  ],
  [
    `                : await element.evaluate((node, { point, unsupported, captured }) => {
                    if (!node.isConnected || node.closest(unsupported))
                        return;
                    const rect = node.getBoundingClientRect();
                    const win = node.ownerDocument.defaultView;
                    if (!rect.width || !rect.height)
                        return;`,
    `                : await element.evaluate((node, { point, unsupported, captured }) => {
                    if (!node.isConnected || node.closest(unsupported))
                        return;
                    const win = node.ownerDocument.defaultView;
                    const doc = node.ownerDocument;
                    const rootTarget = node === doc || node === doc.documentElement ||
                        node === doc.body || node === doc.scrollingElement;
                    const rect = rootTarget && win
                        ? { x: 0, y: 0, width: win.innerWidth, height: win.innerHeight }
                        : node.getBoundingClientRect();
                    if (!rect.width || !rect.height)
                        return;`,
  ],
  [
    `        if (this.heldButtons.size)
            await release('Input.dispatchMouseEvent', {
                type: 'mouseMoved',
                x: -1,
                y: -1,
                button: 'none',
            });`,
    `        if (this.heldTouch) {
            this.heldTouch = false;
            await release('Input.dispatchTouchEvent', { type: 'touchCancel', touchPoints: [] });
        }
        if (this.heldButtons.size)
            await release('Input.dispatchMouseEvent', {
                type: 'mouseMoved',
                x: -1,
                y: -1,
                button: 'none',
            });`,
  ],
  [
    `        this.heldKeys.clear();
        this.heldButtons.clear();
        this.pointerOrigin = undefined;`,
    `        this.heldKeys.clear();
        this.heldButtons.clear();
        this.heldTouch = false;
        this.pointerOrigin = undefined;`,
  ],
]);

await patch("viewer/input-geometry.js", [
  [
    `function framePoint(frame, clientX, clientY) {
    const rect = frame.getBoundingClientRect();
    if (!rect.width || !rect.height || !frame.contentDocument)
        return;
    const x = ((clientX - rect.left) * frame.offsetWidth) / rect.width - frame.clientLeft;
    const y = ((clientY - rect.top) * frame.offsetHeight) / rect.height - frame.clientTop;
    if (x < 0 || y < 0 || x >= frame.clientWidth || y >= frame.clientHeight)
        return;
    return { x, y };
}`,
    `function framePoint(frame, clientX, clientY) {
    const rect = frame.getBoundingClientRect();
    const doc = frame.contentDocument;
    if (!rect.width || !rect.height || !doc || !frame.offsetWidth || !frame.offsetHeight)
        return;
    const x = ((clientX - rect.left) * frame.offsetWidth) / rect.width - frame.clientLeft;
    const y = ((clientY - rect.top) * frame.offsetHeight) / rect.height - frame.clientTop;
    const win = doc.defaultView;
    const width = Math.max(frame.clientWidth, win?.innerWidth ?? 0, doc.documentElement?.clientWidth ?? 0);
    const height = Math.max(frame.clientHeight, win?.innerHeight ?? 0, doc.documentElement?.clientHeight ?? 0);
    if (x < 0 || y < 0 || x >= width || y >= height)
        return;
    return { x, y };
}`,
  ],
  [
    `    if (!target)
        return;
    if (target.matches('iframe,frame')) {
        const child = replayHit(target, x, y);
        if (child)
            return child;
    }`,
    `    const nestedFrameAt = (root) => {
        for (const frame of root.querySelectorAll('iframe,frame')) {
            const rect = frame.getBoundingClientRect();
            if (!rect.width || !rect.height || x < rect.left || y < rect.top ||
                x >= rect.right || y >= rect.bottom)
                continue;
            const child = replayHit(frame, x, y);
            if (child)
                return child;
        }
        return undefined;
    };
    if (!target)
        return nestedFrameAt(doc);
    if (target.matches('iframe,frame')) {
        const child = replayHit(target, x, y);
        if (child)
            return child;
    }
    if (target === doc.documentElement || target === doc.body || target === doc.scrollingElement) {
        const child = nestedFrameAt(doc);
        if (child)
            return child;
    }`,
  ],
]);
