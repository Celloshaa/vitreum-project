import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramMessagingSettings = components["schemas"]["Vitreum.Admin.InstagramMessagingSettings"];
export type InstagramMessagingSettingsChange = components["schemas"]["Vitreum.Admin.InstagramMessagingSettingsChange"];

export function readInstagramMessagingSettings() {
  return requireData(api.GET("/api/admin/instagram/messaging-profile"), "Instagram messaging settings could not be loaded.");
}

export function changeInstagramMessagingSettings(body: InstagramMessagingSettingsChange) {
  return requireData(api.PATCH("/api/admin/instagram/messaging-profile", { body }), "Instagram has yet to confirm the settings change.");
}
