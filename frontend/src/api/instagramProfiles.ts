import { api } from "./client";
import { requireData } from "./requireData";

export function lookupInstagramProfile(username: string, cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/profiles/lookup", {
    params: { query: { username, ...(cursor ? { cursor } : {}) } }
  }), "The Instagram professional profile could not be loaded.");
}
