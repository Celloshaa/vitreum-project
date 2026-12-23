import createClient, { type Middleware } from "openapi-fetch";

import type { paths } from "./generated/schema";
import { normalizeApiError, normalizeNetworkError } from "./errors";

const apiBaseUrl = import.meta.env.VITE_API_BASE_URL ?? "/";

export const api = createClient<paths>({
  baseUrl: apiBaseUrl,
  credentials: "include"
});

export function apiUrl(path: string) {
  const base = apiBaseUrl.endsWith("/") ? apiBaseUrl : `${apiBaseUrl}/`;
  return `${base}${path.replace(/^\//, "")}`;
}

const errorMiddleware: Middleware = {
  async onResponse({ response }) {
    if (response.ok) {
      return undefined;
    }

    let body: unknown;
    const contentType = response.headers.get("content-type") ?? "";

    if (contentType.includes("json")) {
      try {
        body = await response.clone().json();
      } catch {
        body = undefined;
      }
    }

    throw normalizeApiError(body, response);
  },
  onError({ error }) {
    return normalizeNetworkError(error);
  }
};

api.use(errorMiddleware);

export function postApiKeepalive(path: string, body: unknown) {
  const payload = JSON.stringify(body);
  if (typeof navigator !== "undefined" && typeof navigator.sendBeacon === "function") {
    try {
      if (navigator.sendBeacon(path, new Blob([payload], { type: "application/json" }))) {
        return;
      }
    } catch {
      // Fall through to a keepalive request.
    }
  }
  try {
    void fetch(path, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      body: payload,
      keepalive: true
    }).catch(() => {});
  } catch {
    // The page is already closing.
  }
}

export async function uploadMediaToSignedUrl(url: string, file: File, contentType: string) {
  const destination = new URL(url);
  if (destination.protocol !== "https:" || destination.username || destination.password) {
    throw new Error("The media upload URL is invalid.");
  }
  const response = await fetch(url, {
    method: "PUT",
    headers: { "Content-Type": contentType },
    body: file,
    credentials: "omit",
    redirect: "error",
    referrerPolicy: "no-referrer"
  });
  if (!response.ok) throw new Error("The file upload failed.");
}
