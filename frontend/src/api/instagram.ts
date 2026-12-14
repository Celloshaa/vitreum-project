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

export function prepareInstagramConnectWithOptions(body: import("./generated/schema").components["schemas"]["Vitreum.Social.InstagramConnectionOptions"]) {
  return requireData(api.POST("/api/social/instagram/connect/options", { body }), "The server did not return a connection.");
}

export function getInstagramConnection(connectionId: string) {
  return requireData(api.GET("/api/social/instagram/connections/{connectionId}", {
    params: { path: { connectionId } }
  }), "The server did not return the connection status.");
}

export function selectInstagramConnection(connectionId: string, optionIds: string[]) {
  return requireData(api.POST("/api/social/instagram/connections/{connectionId}/selection", {
    params: { path: { connectionId } }, body: { optionIds }
  }), "The server did not return the account selection result.");
}

export function submitInstagramConnectionCode(connectionId: string, code: string, state: string) {
  return requireData(api.POST("/api/social/instagram/connections/{connectionId}/code", {
    params: { path: { connectionId } }, body: { code, state }
  }), "The server did not return the authorization result.");
}

export function bindInstagramConnection(connectionId: string, accountId: string) {
  return requireData(api.POST("/api/social/instagram/connections/{connectionId}/bind", {
    params: { path: { connectionId } }, body: { accountId }
  }), "The server did not confirm the connected account.");
}
