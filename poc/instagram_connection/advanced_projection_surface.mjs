const maxViewport = 1600;
const maxPending = 64;

function boundedNumber(value, min, max) {
  if (typeof value !== "number" || !Number.isFinite(value)) throw new Error("invalid_input");
  return Math.min(max, Math.max(min, value));
}

// This projection reads Chromium's composed surface. The source continues to own
// frames, form values, scrolling, hit testing, and the website's event handlers.
export class ChromiumSurface {
  constructor(socket, pages) {
    this.socket = socket;
    this.pages = pages;
    this.size = { width: 390, height: 844 };
    this.generation = 0;
    this.focusRequest = 0;
    this.focusProbes = new WeakMap();
    this.pending = 0;
    this.work = Promise.resolve();
  }

  report(message) {
    if (this.socket.readyState === 1) this.socket.send(JSON.stringify(message));
  }

  schedule(action) {
    if (this.closed) return;
    if (this.pending >= maxPending) {
      this.socket.close(1008, "input_queue_full");
      return;
    }
    this.pending += 1;
    this.work = this.work.then(async () => {
      if (!this.closed) await action();
    }).catch(() => {
      if (!this.closed) this.socket.close(1011, "browser_unavailable");
    }).finally(() => { this.pending -= 1; });
  }

  select() {
    this.schedule(async () => {
      if (this.dialog) return;
      const page = this.pages.at(-1);
      if (!page || page.isClosed()) {
        this.socket.close(1000, "browser_closed");
        return;
      }
      if (this.activePage === page) return;
      await this.detach();
      this.activePage = page;
      this.cdp = await page.context().newCDPSession(page);
      await page.bringToFront();
      this.cdp.on("Page.javascriptDialogOpening", ({ type, message, defaultPrompt }) => {
        // Browser dialogs are separate from the page compositor. Keep the
        // source pending until the customer makes a browser-dialog decision.
        this.dialog = true;
        this.report({ kind: "dialog", type, message, defaultPrompt });
      });
      this.cdp.on("Page.javascriptDialogClosed", () => { this.dialog = false; });
      await this.cdp.send("Page.enable");
      await this.capture();
    });
  }

  async capture() {
    const cdp = this.cdp;
    if (this.onFrame) {
      cdp.off("Page.screencastFrame", this.onFrame);
      await cdp.send("Page.stopScreencast");
    }
    const { width, height } = this.size;
    const generation = ++this.generation;
    this.touch = null;
    await cdp.send("Emulation.setDeviceMetricsOverride", {
      width, height, screenWidth: width, screenHeight: height, deviceScaleFactor: 1, mobile: true,
    });
    await cdp.send("Emulation.setTouchEmulationEnabled", { enabled: true, maxTouchPoints: 5 });
    this.onFrame = ({ data, sessionId }) => {
      void cdp.send("Page.screencastFrameAck", { sessionId }).catch(() => {});
      if (this.closed || cdp !== this.cdp || generation !== this.generation ||
          this.socket.readyState !== 1 || this.socket.bufferedAmount > 512 * 1024) return;
      const header = Buffer.alloc(4);
      header.writeUInt32BE(generation);
      this.socket.send(Buffer.concat([header, Buffer.from(data, "base64")]));
    };
    cdp.on("Page.screencastFrame", this.onFrame);
    this.report({ kind: "surface", generation, width, height });
    await cdp.send("Page.startScreencast", { format: "jpeg", quality: 85, maxWidth: width, maxHeight: height });
  }

  async reportEditable() {
    if (this.dialog) return;
    const request = ++this.focusRequest;
    const generation = this.generation;
    const activePage = this.activePage;
    const probes = activePage.frames().map(frame => this.editableIn(frame).then(value => {
      if (!value) throw new Error("not_editable");
      return value;
    }));
    let timer;
    const timeout = new Promise(resolve => { timer = setTimeout(() => resolve(null), 300); });
    const inputMode = await Promise.race([Promise.any(probes).catch(() => null), timeout]);
    clearTimeout(timer);
    if (!this.closed && !this.dialog && request === this.focusRequest &&
        generation === this.generation && activePage === this.activePage) {
      this.report({ kind: "editable", generation, inputMode });
    }
  }

  editableIn(frame) {
    const pending = this.focusProbes.get(frame);
    if (pending) return pending;
    const probe = frame.evaluate(() => {
      if (!document.hasFocus()) return null;
      let element = document.activeElement;
      while (element?.shadowRoot?.activeElement) element = element.shadowRoot.activeElement;
      if (!element || element.readOnly || element.disabled) return null;
      if (element instanceof HTMLInputElement &&
          !["email", "number", "password", "search", "tel", "text", "url"].includes(element.type)) return null;
      if (!(element instanceof HTMLInputElement || element instanceof HTMLTextAreaElement || element.isContentEditable)) return null;
      return element.inputMode || (element.type === "email" ? "email" : element.type === "tel" ? "tel" : "text");
    }).catch(() => null).finally(() => this.focusProbes.delete(frame));
    this.focusProbes.set(frame, probe);
    return probe;
  }

  receive(message) {
    if (!message || typeof message !== "object") return;
    if (message.kind === "dialog") {
      if (!this.closed && this.dialog && this.cdp) {
        const promptText = typeof message.text === "string" && message.text.length <= 2048 ? message.text : undefined;
        void this.cdp.send("Page.handleJavaScriptDialog", { accept: message.accept === true, promptText })
          .then(() => this.select()).catch(() => this.socket.close(1011, "browser_unavailable"));
      }
      return;
    }
    this.schedule(async () => {
      const cdp = this.cdp;
      if (!cdp || this.dialog) return;
      if (message.kind === "resize") {
        const width = Math.round(boundedNumber(message.width, 120, maxViewport));
        const height = Math.round(boundedNumber(message.height, 120, maxViewport));
        if (width !== this.size.width || height !== this.size.height) {
          this.size = { width, height };
          if (this.touch !== null) await cdp.send("Input.dispatchTouchEvent", { type: "touchCancel", touchPoints: [] });
          await this.capture();
        }
        return;
      }
      if (message.generation !== this.generation) return;
      const modifiers = Number.isInteger(message.modifiers) ? message.modifiers & 15 : 0;
      if (message.kind === "pointer") {
        if (message.phase === "down") ++this.focusRequest;
        const x = boundedNumber(message.x, 0, this.size.width - 1);
        const y = boundedNumber(message.y, 0, this.size.height - 1);
        const phase = message.phase;
        if (message.touch === true) {
          const type = { down: "touchStart", move: "touchMove", up: "touchEnd", cancel: "touchCancel" }[phase];
          if (!type || !Number.isInteger(message.id)) return;
          if (phase === "down" && this.touch === null) this.touch = message.id;
          if (this.touch !== message.id) return;
          const ending = phase === "up" || phase === "cancel";
          if (ending) this.touch = null;
          await cdp.send("Input.dispatchTouchEvent", { type, touchPoints: ending ? [] : [{ x, y, id: 0 }], modifiers });
        } else {
          const type = { down: "mousePressed", move: "mouseMoved", up: "mouseReleased", cancel: "mouseReleased" }[phase];
          if (!type) return;
          const button = ["left", "middle", "right"][message.button] ?? "none";
          await cdp.send("Input.dispatchMouseEvent", {
            type, x, y, modifiers, button, buttons: (Number(message.buttons) || 0) & 31,
            clickCount: Number.isInteger(message.clickCount) ? Math.min(3, message.clickCount) : 1,
          });
        }
        if (phase === "up") void this.reportEditable();
      } else if (message.kind === "wheel") {
        await cdp.send("Input.dispatchMouseEvent", {
          type: "mouseWheel", modifiers,
          x: boundedNumber(message.x, 0, this.size.width - 1), y: boundedNumber(message.y, 0, this.size.height - 1),
          deltaX: boundedNumber(message.deltaX, -3000, 3000), deltaY: boundedNumber(message.deltaY, -3000, 3000),
        });
      } else if (message.kind === "text" && typeof message.text === "string" && message.text.length <= 8192) {
        await cdp.send("Input.insertText", { text: message.text });
      } else if (message.kind === "key" && typeof message.key === "string" && message.key.length <= 64 &&
                 typeof message.code === "string" && message.code.length <= 64 && ["down", "up"].includes(message.phase)) {
        const text = typeof message.text === "string" && message.text.length <= 8 ? message.text : "";
        const type = message.phase === "up" ? "keyUp" : text ? "keyDown" : "rawKeyDown";
        await cdp.send("Input.dispatchKeyEvent", {
          type, key: message.key, code: message.code, modifiers, autoRepeat: message.repeat === true,
          windowsVirtualKeyCode: (Number(message.keyCode) || 0) & 255,
          ...(type === "keyDown" ? { text } : {}),
        });
        if (type === "keyUp" && message.key === "Tab") void this.reportEditable();
      } else if (message.kind === "navigate") {
        ++this.focusRequest;
        if (message.action === "reload") {
          await cdp.send("Page.reload");
        } else if (message.action === "back" || message.action === "forward") {
          const { currentIndex, entries } = await cdp.send("Page.getNavigationHistory");
          const entry = entries[currentIndex + (message.action === "back" ? -1 : 1)];
          if (entry) await cdp.send("Page.navigateToHistoryEntry", { entryId: entry.id });
        }
      }
    });
  }

  async detach() {
    if (!this.cdp) return;
    const cdp = this.cdp;
    this.cdp = undefined;
    if (this.onFrame) {
      cdp.off("Page.screencastFrame", this.onFrame);
      this.onFrame = undefined;
    }
    if (this.touch !== null) await cdp.send("Input.dispatchTouchEvent", { type: "touchCancel", touchPoints: [] }).catch(() => {});
    this.touch = null;
    await cdp.send("Page.stopScreencast").catch(() => {});
    await cdp.detach().catch(() => {});
  }

  async close() {
    this.closed = true;
    await this.work;
    await this.detach();
  }
}
