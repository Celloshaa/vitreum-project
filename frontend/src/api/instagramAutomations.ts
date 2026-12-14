import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramAutomationAction = NonNullable<components["schemas"]["Vitreum.Admin.InstagramAutomationActionRequest"]["action"]>;
export type InstagramAutomationRunStatus = components["schemas"]["Vitreum.Social.InstagramAutomationRunStatus"];
export type InstagramKeywordAutomationRequest = components["schemas"]["Vitreum.Admin.InstagramKeywordAutomationRequest"];

export function listInstagramAutomations(cursor?: string, search?: string) {
  return requireData(api.GET("/api/admin/instagram/automations", {
    params: { query: { ...(cursor ? { cursor } : {}), ...(search ? { search } : {}) } }
  }), "The comment automations could not be loaded.");
}

export function createInstagramKeywordAutomation(request: InstagramKeywordAutomationRequest) {
  return requireData(api.POST("/api/admin/instagram/automations", { body: request }),
    "The paused comment automation could not be created.");
}

export function readInstagramAutomation(automationId: string) {
  return requireData(api.GET("/api/admin/instagram/automations/{automationId}", {
    params: { path: { automationId } }
  }), "The comment automation could not be loaded.");
}

export function listInstagramAutomationRuns(automationId: string, cursor?: string, status?: InstagramAutomationRunStatus) {
  return requireData(api.GET("/api/admin/instagram/automations/{automationId}/runs", {
    params: { path: { automationId }, query: { ...(cursor ? { cursor } : {}), ...(status === undefined ? {} : { status }) } }
  }), "The comment automation runs could not be loaded.");
}

export function changeInstagramAutomation(automationId: string, action: InstagramAutomationAction, requestId: string, copyName?: string) {
  return requireData(api.POST("/api/admin/instagram/automations/{automationId}/actions", {
    params: { path: { automationId } }, body: { action, requestId, ...(copyName ? { copyName } : {}) }
  }), "The comment automation change could not be confirmed.");
}
