import { api } from "./client";
import { requireData } from "./requireData";

export function getInstagramAccountHealth() {
  return requireData(api.GET("/api/admin/instagram/account-health"), "Instagram account health could not be loaded.");
}

export function checkInstagramAccountHealth() {
  return requireData(api.POST("/api/admin/instagram/account-health/checks"), "The live Instagram account check could not be completed.");
}

export function getInstagramAccountCapabilities() {
  return requireData(api.GET("/api/admin/instagram/account-health/capabilities"), "Instagram account capabilities could not be loaded.");
}
