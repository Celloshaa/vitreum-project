const canvas = document.querySelector<HTMLCanvasElement>("#projection canvas");
const keyboard = document.querySelector<HTMLTextAreaElement>("#keyboard");
const context = canvas?.getContext("2d", { alpha: false });
if (!canvas || !context || !keyboard) throw new Error("browser viewer unavailable");

const base = window.location.pathname.replace(/\/$/, "");
const url = new URL(`${base}/socket`, window.location.origin);
url.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";
const socket = new WebSocket(url);
socket.binaryType = "arraybuffer";
let generation = 0;
let painted = 0;
let nextFrame: ArrayBuffer | undefined;
let decoding = false;
let composing = false;
let editable = false;
let resizeFrame = 0;

function send(message: Record<string, unknown>) {
  if (socket.readyState === WebSocket.OPEN) socket.send(JSON.stringify(message));
}

function resize() {
  cancelAnimationFrame(resizeFrame);
  resizeFrame = requestAnimationFrame(() => {
    const area = canvas!.getBoundingClientRect();
    if (area.width > 0 && area.height > 0) {
      send({ kind: "resize", width: Math.round(area.width), height: Math.round(area.height) });
    }
  });
}

async function displayFrames() {
  if (decoding) return;
  decoding = true;
  try {
    while (nextFrame) {
      const frame = nextFrame;
      nextFrame = undefined;
      const id = new DataView(frame).getUint32(0);
      if (id !== generation) continue;
      const bitmap = await createImageBitmap(new Blob([frame.slice(4)], { type: "image/jpeg" }));
      try {
        if (id === generation) {
          context!.drawImage(bitmap, 0, 0, canvas!.width, canvas!.height);
          painted = id;
        }
      } finally {
        bitmap.close();
      }
    }
  } finally {
    decoding = false;
  }
}

socket.addEventListener("open", resize);
socket.addEventListener("message", (event: MessageEvent<string | ArrayBuffer>) => {
  if (typeof event.data !== "string") {
    if (event.data.byteLength <= 4) return;
    nextFrame = event.data;
    void displayFrames().catch(() => socket.close(1011, "frame_unavailable"));
    return;
  }
  const message = JSON.parse(event.data);
  if (message.kind === "surface") {
    generation = message.generation;
    canvas.width = message.width;
    canvas.height = message.height;
  } else if (message.kind === "editable" && message.generation === generation) {
    editable = typeof message.inputMode === "string";
    if (editable) {
      keyboard.inputMode = message.inputMode;
      keyboard.focus({ preventScroll: true });
    } else if (document.activeElement === keyboard) {
      canvas.focus({ preventScroll: true });
    }
  } else if (message.kind === "dialog") {
    const text = String(message.message ?? "");
    if (message.type === "prompt") {
      const answer = window.prompt(text, String(message.defaultPrompt ?? ""));
      send({ kind: "dialog", accept: answer !== null, text: answer });
    } else if (message.type === "alert") {
      window.alert(text);
      send({ kind: "dialog", accept: true });
    } else {
      send({ kind: "dialog", accept: window.confirm(text) });
    }
  }
});

new ResizeObserver(resize).observe(canvas);
window.addEventListener("pagehide", () => socket.close(1000, "viewer_closed"), { once: true });

function modifiers(event: MouseEvent | KeyboardEvent) {
  return Number(event.altKey) | (Number(event.ctrlKey) << 1) |
    (Number(event.metaKey) << 2) | (Number(event.shiftKey) << 3);
}

function position(event: MouseEvent) {
  const bounds = canvas!.getBoundingClientRect();
  return {
    x: (event.clientX - bounds.left) * canvas!.width / bounds.width,
    y: (event.clientY - bounds.top) * canvas!.height / bounds.height,
  };
}

let lastMove: PointerEvent | undefined;
let moveFrame = 0;
function pointer(event: PointerEvent, phase: string) {
  if (painted !== generation || painted === 0) return;
  send({ kind: "pointer", phase, generation, ...position(event), touch: event.pointerType === "touch",
    id: event.pointerId, button: event.button, buttons: event.buttons, clickCount: event.detail, modifiers: modifiers(event) });
}
function flushMove() {
  if (!lastMove) return;
  cancelAnimationFrame(moveFrame);
  const event = lastMove;
  lastMove = undefined;
  pointer(event, "move");
}
canvas.addEventListener("pointermove", event => {
  if (!lastMove) moveFrame = requestAnimationFrame(flushMove);
  lastMove = event;
});
canvas.addEventListener("pointerdown", event => {
  event.preventDefault();
  if (editable && event.pointerType === "touch") keyboard.focus({ preventScroll: true });
  else canvas.focus({ preventScroll: true });
  canvas.setPointerCapture(event.pointerId);
  flushMove();
  pointer(event, "down");
});
for (const [type, phase] of [["pointerup", "up"], ["pointercancel", "cancel"]] as const) {
  canvas.addEventListener(type, event => {
    flushMove();
    pointer(event, phase);
  });
}
canvas.addEventListener("contextmenu", event => event.preventDefault());
canvas.addEventListener("wheel", event => {
  event.preventDefault();
  if (painted !== generation || painted === 0) return;
  const scale = event.deltaMode === WheelEvent.DOM_DELTA_LINE ? 16 :
    event.deltaMode === WheelEvent.DOM_DELTA_PAGE ? canvas.height : 1;
  send({ kind: "wheel", generation, ...position(event), deltaX: event.deltaX * scale,
    deltaY: event.deltaY * scale, modifiers: modifiers(event) });
}, { passive: false });

function enterText(text: string | null) {
  if (text) send({ kind: "text", generation, text });
}

for (const [type, phase] of [["keydown", "down"], ["keyup", "up"]] as const) {
  for (const element of [canvas, keyboard]) {
    element.addEventListener(type, event => {
      if (event.isComposing || event.key === "Process") return;
      const command = event.altKey || event.ctrlKey || event.metaKey;
      const printable = event.key.length === 1 && !command;
      const nativeInput = element === keyboard && printable;
      const localPaste = element === keyboard && (event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "v";
      if (!nativeInput && !localPaste) event.preventDefault();
      if (localPaste) return;
      send({ kind: "key", phase, generation, key: event.key, code: event.code, keyCode: event.keyCode,
        modifiers: modifiers(event), repeat: event.repeat,
        text: printable && !nativeInput && phase === "down" ? event.key : undefined });
    });
  }
}
keyboard.addEventListener("compositionstart", () => { composing = true; });
keyboard.addEventListener("compositionend", event => {
  composing = false;
  keyboard.value = "";
  enterText(event.data);
});
keyboard.addEventListener("beforeinput", event => {
  const input = event as InputEvent;
  if (composing || input.isComposing || input.inputType === "insertFromComposition") return;
  event.preventDefault();
  if (input.inputType.startsWith("insert") && input.inputType !== "insertFromPaste") enterText(input.data);
});
keyboard.addEventListener("input", () => { if (!composing) keyboard.value = ""; });
keyboard.addEventListener("paste", event => {
  event.preventDefault();
  enterText(event.clipboardData?.getData("text/plain") ?? null);
});

for (const button of document.querySelectorAll<HTMLButtonElement>("#browser-actions button")) {
  button.addEventListener("click", () => send({ kind: "navigate", generation, action: button.dataset.action }));
}

export {};
