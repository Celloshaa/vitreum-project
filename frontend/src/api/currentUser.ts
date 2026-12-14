import type { components } from "./generated/schema";

import { api } from "./client";
import { requireData } from "./requireData";

export type CurrentUser = components["schemas"]["Vitreum.Identity.VitreumCurrentUser"];

export function getCurrentUser() {
  return requireData(api.GET("/api/me"), "The server returned an empty current-user response.");
}
