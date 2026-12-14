import { api } from "./client";
import type { components, paths } from "./generated/schema";
import { requireData } from "./requireData";

type CatalogQuery = NonNullable<paths["/api/admin/instagram/metrics/catalog"]["get"]["parameters"]["query"]>;
export type InstagramMetricArea = NonNullable<CatalogQuery["area"]>;
export type InstagramAccountMetricQuery = NonNullable<paths["/api/admin/instagram/metrics/account"]["get"]["parameters"]["query"]>;
export type InstagramInsightQuery = NonNullable<paths["/api/admin/instagram/metrics/insights"]["get"]["parameters"]["query"]>;
export type InstagramInboxMetricQuery = NonNullable<paths["/api/admin/instagram/metrics/inbox"]["get"]["parameters"]["query"]>;
export type InstagramPostMetricQuery = NonNullable<paths["/api/admin/instagram/metrics/posts"]["get"]["parameters"]["query"]>;
export type InstagramPostMetricRow = components["schemas"]["Vitreum.Admin.InstagramPostMetricRow"];
export type InstagramMetricCatalogEntry = components["schemas"]["Vitreum.Admin.InstagramMetricCatalogArea"];

export function getInstagramMetricCatalog(area: InstagramMetricArea) {
  return requireData(api.GET("/api/admin/instagram/metrics/catalog", { params: { query: { area } } }),
    "The Instagram metrics catalog could not be loaded.");
}

export function getInstagramAccountMetrics(query: InstagramAccountMetricQuery) {
  return requireData(api.GET("/api/admin/instagram/metrics/account", { params: { query } }),
    "Instagram account metrics could not be loaded.");
}

export function getInstagramInsights(query: InstagramInsightQuery) {
  return requireData(api.GET("/api/admin/instagram/metrics/insights", { params: { query } }),
    "Live Instagram insights could not be loaded.");
}

export function getInstagramInboxMetrics(query: InstagramInboxMetricQuery) {
  return requireData(api.GET("/api/admin/instagram/metrics/inbox", { params: { query } }),
    "Instagram inbox metrics could not be loaded.");
}

export function getInstagramPostMetrics(query: InstagramPostMetricQuery) {
  return requireData(api.GET("/api/admin/instagram/metrics/posts", { params: { query } }),
    "Instagram post metrics could not be loaded.");
}
