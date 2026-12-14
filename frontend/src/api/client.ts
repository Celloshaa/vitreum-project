import createClient, { type Middleware } from "openapi-fetch";

import type { paths } from "./generated/schema";
import { normalizeApiError, normalizeNetworkError } from "./errors";

export const api = createClient<paths>({
  baseUrl: import.meta.env.VITE_API_BASE_URL ?? "/",
  credentials: "include"
});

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
