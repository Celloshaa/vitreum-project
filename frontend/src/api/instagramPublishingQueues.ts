import { api } from "./client";
import { requireData } from "./requireData";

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
