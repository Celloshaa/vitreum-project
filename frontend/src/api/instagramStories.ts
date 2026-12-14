import { api } from "./client";
import type { paths } from "./generated/schema";
import { requireData } from "./requireData";

export type InstagramStoriesQuery = NonNullable<paths["/api/admin/instagram/stories"]["get"]["parameters"]["query"]>;

export function getInstagramStories(query: InstagramStoriesQuery) {
  return requireData(api.GET("/api/admin/instagram/stories", { params: { query } }),
    "Instagram stories or broadcasts could not be loaded.");
}
