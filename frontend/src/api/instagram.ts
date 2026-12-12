import { api } from "./client";
import { requireData } from "./requireData";

export function getInstagramStatus() {
  return requireData(
    api.GET("/api/social/instagram/status"),
    "The server returned an empty Instagram status."
  );
}

export function prepareInstagramConnect() {
  return requireData(
    api.POST("/api/social/instagram/connect"),
    "The server did not return an Instagram authorization URL."
  );
}

export function completeInstagramConnect(providerProfileId: string, providerAccountId: string) {
  return requireData(
    api.POST("/api/social/instagram/complete", {
      body: { providerProfileId, providerAccountId }
    }),
    "The server returned an empty Instagram connection result."
  );
}

export async function disconnectInstagram() {
  await api.POST("/api/social/instagram/disconnect");
}
