import type { components } from "./generated/schema";

import { api } from "./client";
import { requireData } from "./requireData";

export type CustomerDashboard = components["schemas"]["Vitreum.Host.CustomerDashboardResponse"];
export type CustomerInstagramSnapshot = components["schemas"]["Vitreum.Social.CustomerInstagramDashboardSnapshot"];
export type CustomerInstagramMetric = components["schemas"]["Vitreum.Social.CustomerInstagramMetric"];
export type CustomerAdminSummary = components["schemas"]["Vitreum.Admin.CustomerAdminDashboardSummary"];
export type CustomerFollowUp = components["schemas"]["Vitreum.Admin.CustomerDashboardFollowUp"];
export type CustomerActivity = components["schemas"]["Vitreum.Admin.CustomerDashboardActivity"];
export type AiUsageTotals = components["schemas"]["Vitreum.AI.AiUsageTotals"];

export function getCustomerDashboard() {
  return requireData(
    api.GET("/api/dashboard"),
    "The server returned an empty dashboard response."
  );
}
