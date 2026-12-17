import { api } from "./client";
import { requireData } from "./requireData";

export function getSession() {
  return requireData(
    api.GET("/api/auth/session"),
    "The server returned an empty login response."
  );
}

export type LoginCredentials = {
  username: string;
  password: string;
};

export function startSession(credentials: LoginCredentials) {
  return requireData(
    api.POST("/api/auth/session", {
      body: credentials
    }),
    "The server returned an empty login response."
  );
}

export async function logout() {
  await api.POST("/api/auth/logout");
}
