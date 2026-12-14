import { DOMBrowserView } from "@floegence/floebrowser/viewer";
import type { ClientMessage, DisconnectReason, ProjectionConnection, ServerMessage, TabState } from "@floegence/floebrowser/protocol";
import "@floegence/floebrowser/viewer.css";
import "./advanced_projection_viewer.css";

type MessageListener = (message: ServerMessage) => void | Promise<void>;
type DisconnectListener = (reason?: DisconnectReason) => void;

class SocketProjectionConnection implements ProjectionConnection {
  private readonly socket: WebSocket;
  private readonly messageListeners = new Set<MessageListener>();
  private readonly disconnectListeners = new Set<DisconnectListener>();
  private readonly pending: string[] = [];
  private disconnected = false;

  constructor(url: string) {
    this.socket = new WebSocket(url, "vitreum-floebrowser-0.1.28");
    this.socket.addEventListener("open", () => {
      while (this.pending.length > 0 && this.socket.readyState === WebSocket.OPEN) {
        this.socket.send(this.pending.shift()!);
      }
    });
    this.socket.addEventListener("message", (event) => {
      if (typeof event.data !== "string") return;
      let message: ServerMessage;
      try {
        message = JSON.parse(event.data);
      } catch {
        this.close();
        return;
      }
      for (const listener of this.messageListeners) {
        void Promise.resolve(listener(message)).catch(() => this.close());
      }
    });
    this.socket.addEventListener("close", () => {
      this.disconnect();
    });
    this.socket.addEventListener("error", () => {
      this.close();
    });
  }

  send(message: ClientMessage) {
    const encoded = JSON.stringify(message);
    if (this.socket.readyState === WebSocket.OPEN) {
      this.socket.send(encoded);
      return;
    }
    if (this.socket.readyState === WebSocket.CONNECTING && this.pending.length < 16) {
      this.pending.push(encoded);
      return;
    }
    throw new Error("projection transport is closed");
  }

  subscribe(listener: MessageListener) {
    this.messageListeners.add(listener);
    return () => this.messageListeners.delete(listener);
  }

  onDisconnect(listener: DisconnectListener) {
    this.disconnectListeners.add(listener);
    return () => this.disconnectListeners.delete(listener);
  }

  close() {
    this.pending.length = 0;
    if (this.socket.readyState === WebSocket.OPEN || this.socket.readyState === WebSocket.CONNECTING) {
      this.socket.close(1000, "viewer_closed");
    }
    this.disconnect();
  }

  private disconnect() {
    if (this.disconnected) return;
    this.disconnected = true;
    this.pending.length = 0;
    for (const listener of this.disconnectListeners) {
      listener();
    }
  }
}

const root = document.querySelector<HTMLElement>("#projection");
if (!root) {
  throw new Error("projection mount is missing");
}

const basePath = window.location.pathname.replace(/\/$/, "");
const socketURL = new URL(`${basePath}/socket`, window.location.origin);
socketURL.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";

const connection = new SocketProjectionConnection(socketURL.toString());
const tabs = document.querySelector<HTMLElement>("#browser-tabs");
const view = new DOMBrowserView(root, connection, { onTabs: renderTabs });

view.setViewportMode("responsive");

function renderTabs(state: TabState) {
  if (!tabs) return;
  tabs.hidden = state.tabs.length < 2;
  const activeElement = document.activeElement;
  const focusedTab = activeElement instanceof HTMLButtonElement && tabs.contains(activeElement)
    ? activeElement.dataset.tab : undefined;
  const buttons = state.tabs.map((tab) => {
    const button = document.createElement("button");
    button.type = "button";
    button.dataset.tab = tab.id;
    button.textContent = tab.title || "New tab";
    button.setAttribute("aria-pressed", String(tab.id === state.active));
    button.addEventListener("click", () => { void view.dispatch({ kind: "tab_select", tab: tab.id }); });
    return button;
  });
  tabs.replaceChildren(...buttons);
  if (!tabs.hidden && focusedTab) buttons.find(button => button.dataset.tab === focusedTab)?.focus();
}

for (const kind of ["back", "forward", "reload"] as const) {
  document.querySelector(`[data-action="${kind}"]`)?.addEventListener("click", () => {
    void view.dispatch({ kind });
  });
}

window.addEventListener(
  "pagehide",
  () => {
    view.destroy();
  },
  { once: true },
);
