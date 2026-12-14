import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramAutomationAction = NonNullable<components["schemas"]["Vitreum.Admin.InstagramAutomationActionRequest"]["action"]>;

export function listInstagramAutomations(cursor?: string, search?: string) {
  return requireData(api.GET("/api/admin/instagram/automations", {
    params: { query: { ...(cursor ? { cursor } : {}), ...(search ? { search } : {}) } }
  }), "The comment automations could not be loaded.");
}

export function readInstagramAutomation(automationId: string) {
  return requireData(api.GET("/api/admin/instagram/automations/{automationId}", {
    params: { path: { automationId } }
  }), "The comment automation could not be loaded.");
}

export function changeInstagramAutomation(automationId: string, action: InstagramAutomationAction, requestId: string) {
  return requireData(api.POST("/api/admin/instagram/automations/{automationId}/actions", {
    params: { path: { automationId } }, body: { action, requestId }
  }), "The comment automation change could not be confirmed.");
}
