import { DOMBrowserView, webSocketConnection } from "@floegence/floebrowser/viewer";
import "@floegence/floebrowser/viewer.css";
import "./advanced_projection_viewer.css";

const root = document.querySelector<HTMLElement>("#projection");
if (!root) {
  throw new Error("projection mount is missing");
}

const basePath = window.location.pathname.replace(/\/$/, "");
const socketURL = new URL(`${basePath}/socket`, window.location.origin);
socketURL.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";

const connection = webSocketConnection(socketURL.toString());
const view = new DOMBrowserView(root, connection);
view.setViewportMode("responsive");

window.addEventListener(
  "pagehide",
  () => {
    view.destroy();
  },
  { once: true },
);
