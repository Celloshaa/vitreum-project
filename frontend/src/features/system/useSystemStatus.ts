import { useQuery } from "@tanstack/react-query";

import { api } from "@/api/client";
import { requireData } from "@/api/requireData";

function loadSystemStatus() {
  return requireData(
    api.GET("/api/system/status"),
    "The server returned an empty response."
  );
}

export function useSystemStatus() {
  return useQuery({
    queryKey: ["system", "status"],
    queryFn: loadSystemStatus
  });
}
