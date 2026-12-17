import { DOMBrowserView, webSocketConnection } from "@floegence/floebrowser/viewer";
import "@floegence/floebrowser/viewer.css";
import "./vitreum_browser_projection_viewer.css";

const root = document.querySelector<HTMLElement>("#projection");
if (!root) {
  throw new Error("projection mount is missing");
}

const basePath = window.location.pathname.replace(/\/$/, "");
const socketURL = new URL(`${basePath}/stream`, window.location.origin);
socketURL.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";

const connection = webSocketConnection(socketURL.toString());
const view = new DOMBrowserView(root, connection, {
  mediaAssets: {
    decoderURL: new URL("/vitreum-browser-projection/assets/media-worker.js", window.location.origin).toString(),
    audioWorkletURL: new URL("/vitreum-browser-projection/assets/audio-worklet.js", window.location.origin).toString(),
  },
});
view.setViewportMode("responsive");

window.addEventListener(
  "pagehide",
  () => {
    view.destroy();
  },
  { once: true },
);
