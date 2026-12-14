import { api } from "./client";
import type { components } from "./generated/schema";
import { requireData } from "./requireData";

type Schemas = components["schemas"];
export type InstagramQueueCreate = Schemas["Vitreum.Admin.InstagramPublishingQueueCreate"];
export type InstagramQueueUpdate = Schemas["Vitreum.Admin.InstagramPublishingQueueUpdate"];

export function listInstagramPublishingQueues(cursor?: string) {
  return requireData(api.GET("/api/admin/instagram/publishing-queues", { params: { query: cursor ? { cursor } : {} } }),
    "Publishing queues could not be loaded.");
}

export function readInstagramPublishingQueue(queueId: string) {
  return requireData(api.GET("/api/admin/instagram/publishing-queues/{queueId}", { params: { path: { queueId } } }),
    "The publishing queue could not be loaded.");
}

export function previewInstagramPublishingQueue(queueId: string, count: number) {
  return requireData(api.GET("/api/admin/instagram/publishing-queues/{queueId}/slots", { params: { path: { queueId }, query: { count } } }),
    "The publishing queue schedule could not be loaded.");
}

export function nextInstagramPublishingQueueSlot(queueId: string) {
  return requireData(api.GET("/api/admin/instagram/publishing-queues/{queueId}/slots/next", { params: { path: { queueId } } }),
    "The next free slot could not be loaded.");
}

export function createInstagramPublishingQueue(body: InstagramQueueCreate) {
  return requireData(api.POST("/api/admin/instagram/publishing-queues", { body }), "The publishing queue could not be created.");
}

export function updateInstagramPublishingQueue(queueId: string, body: InstagramQueueUpdate) {
  return requireData(api.PATCH("/api/admin/instagram/publishing-queues/{queueId}", { params: { path: { queueId } }, body }),
    "The publishing queue could not be updated.");
}

export function changeInstagramPublishingQueueSchedule(action: "remove" | "remove-all" | "reschedule", queueId: string, requestId: string) {
  const body = { requestId };
  const path = { queueId };
  switch (action) {
    case "remove-all":
      return requireData(api.POST("/api/admin/instagram/publishing-queues/removal", { body }), "The queues could not be removed.");
    case "remove":
      return requireData(api.POST("/api/admin/instagram/publishing-queues/{queueId}/removal", { params: { path }, body }),
        "The queue could not be removed.");
    case "reschedule":
      return requireData(api.POST("/api/admin/instagram/publishing-queues/{queueId}/reschedule", { params: { path }, body }),
        "The queued posts could not be rescheduled.");
  }
}

export function readInstagramPublishingQueueJob(jobId: string) {
  return requireData(api.GET("/api/admin/instagram/publishing-queues/jobs/{jobId}", { params: { path: { jobId } } }),
    "The publishing queue job could not be loaded.");
}
