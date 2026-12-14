import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramAutomationAction = NonNullable<components["schemas"]["Vitreum.Admin.InstagramAutomationActionRequest"]["action"]>;
export type InstagramAutomationActionOptions = Pick<components["schemas"]["Vitreum.Admin.InstagramAutomationActionRequest"], "rewind" | "conversationId" | "contactId" | "text" | "contactIds" | "channelIds">;
export type InstagramAutomationKind = components["schemas"]["Vitreum.Social.InstagramAutomationKind"];
export type InstagramAutomationRunStatus = components["schemas"]["Vitreum.Social.InstagramAutomationRunStatus"];
export type InstagramKeywordAutomationRequest = components["schemas"]["Vitreum.Admin.InstagramKeywordAutomationRequest"];

export function listInstagramAutomations(cursor?: string, search?: string, kind?: InstagramAutomationKind) {
  return requireData(api.GET("/api/admin/instagram/automations", {
    params: { query: { ...(cursor ? { cursor } : {}), ...(search ? { search } : {}), ...(kind === undefined ? {} : { kind }) } }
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

export function listInstagramAutomationRuns(automationId: string, cursor?: string, status?: InstagramAutomationRunStatus, filters?: { since?: string; checks?: boolean }) {
  return requireData(api.GET("/api/admin/instagram/automations/{automationId}/runs", {
    params: { path: { automationId }, query: { ...(cursor ? { cursor } : {}), ...(status === undefined ? {} : { status }), ...filters } }
  }), "The comment automation runs could not be loaded.");
}

export function changeInstagramAutomation(automationId: string, action: InstagramAutomationAction, requestId: string, copyName?: string, options?: InstagramAutomationActionOptions) {
  return requireData(api.POST("/api/admin/instagram/automations/{automationId}/actions", {
    params: { path: { automationId } }, body: { action, requestId, ...(copyName ? { copyName } : {}), ...options }
  }), "The comment automation change could not be confirmed.");
}

export function readInstagramAutomationRun(automationId: string, runId: string) {
  return requireData(api.GET("/api/admin/instagram/automations/{automationId}/runs/{runId}", {
    params: { path: { automationId, runId } }
  }), "The automation run could not be loaded.");
}

export function listInstagramAutomationRunEvents(automationId: string, runId: string, limit = 500) {
  return requireData(api.GET("/api/admin/instagram/automations/{automationId}/runs/{runId}/events", {
    params: { path: { automationId, runId }, query: { limit } }
  }), "The workflow events could not be loaded.");
}

export function readInstagramAutomationJob(jobId: string) {
  return requireData(api.GET("/api/admin/instagram/automations/jobs/{jobId}", {
    params: { path: { jobId } }
  }), "The automation job could not be loaded.");
}
