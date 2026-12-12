import { DOMBrowserView } from "@floegence/floebrowser/viewer";
import type { ProjectionConnection } from "@floegence/floebrowser/protocol";
import "@floegence/floebrowser/viewer.css";
import "./advanced_projection_viewer.css";

type MessageListener = (message: unknown) => unknown;
type DisconnectListener = (reason?: unknown) => unknown;

class SocketProjectionConnection {
  private readonly socket: WebSocket;
  private readonly messageListeners = new Set<MessageListener>();
  private readonly disconnectListeners = new Set<DisconnectListener>();
  private readonly pending: string[] = [];
  private disconnected = false;

  constructor(url: string) {
    this.socket = new WebSocket(url);
    this.socket.addEventListener("open", () => {
      while (this.pending.length > 0 && this.socket.readyState === WebSocket.OPEN) {
        this.socket.send(this.pending.shift()!);
      }
    });
    this.socket.addEventListener("message", (event) => {
      if (typeof event.data !== "string") return;
      let message: unknown;
      try {
        message = JSON.parse(event.data);
      } catch {
        this.disconnect("invalid_message");
        return;
      }
      for (const listener of this.messageListeners) {
        void Promise.resolve(listener(message)).catch(() => this.disconnect("viewer_error"));
      }
    });
    this.socket.addEventListener("close", (event) => {
      this.disconnect(event.reason || "disconnected");
    });
    this.socket.addEventListener("error", () => {
      this.disconnect("transport_error");
    });
  }

  send(message: unknown) {
    const encoded = JSON.stringify(message);
    if (this.socket.readyState === WebSocket.OPEN) {
      this.socket.send(encoded);
      return;
    }
    if (this.socket.readyState === WebSocket.CONNECTING) {
      this.pending.push(encoded);
      return;
    }
    throw new Error("projection transport is closed");
  }

  subscribe(listener: MessageListener) {
    this.messageListeners.add(listener);
    return () => this.messageListeners.delete(listener);
  }

  subscribeMedia(_listener: MessageListener) {
    return () => {};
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
    this.disconnect("viewer_closed");
  }

  private disconnect(reason: unknown) {
    if (this.disconnected) return;
    this.disconnected = true;
    this.pending.length = 0;
    for (const listener of this.disconnectListeners) {
      void Promise.resolve(listener(reason));
    }
  }
}

const root = document.querySelector<HTMLElement>("#projection");
const status = document.querySelector<HTMLElement>("#projection-status");
if (!root || !status) {
  throw new Error("projection mount is missing");
}

const basePath = window.location.pathname.replace(/\/$/, "");
const socketURL = new URL(`${basePath}/socket`, window.location.origin);
socketURL.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";

const connection = new SocketProjectionConnection(socketURL.toString()) as unknown as ProjectionConnection;
const view = new DOMBrowserView(root, connection, {
  onStatus: (value) => {
    const name = typeof value === "string" ? value : "live";
    document.body.dataset.projectionStatus = name;
    if (name === "live" || name === "refreshing") {
      status.hidden = true;
    }
  },
  onNotice: () => {
    status.textContent = "Instagram is updating…";
    status.hidden = false;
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
