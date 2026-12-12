import { api } from "./client";
import { AppError } from "./errors";

async function requireSessionData(
  request: Promise<{ data?: { authenticated?: boolean }; response: Response }>
) {
  const { data, response } = await request;
  if (!data) {
    throw new AppError(
      "api.empty_response",
      "The server returned an empty session response.",
      response.status,
      response.headers.get("x-correlation-id") ?? undefined
    );
  }
  return data;
}

export function getSession() {
  return requireSessionData(api.GET("/api/auth/session"));
}

export type LoginCredentials = {
  username: string;
  password: string;
};

export function startSession(credentials: LoginCredentials) {
  return requireSessionData(
    api.POST("/api/auth/session", {
      body: credentials
    })
  );
}

export async function logout() {
  await api.POST("/api/auth/logout");
}
