import { useQuery } from "@tanstack/react-query";

import { api } from "@/api/client";
import { AppError } from "@/api/errors";

async function loadSystemStatus() {
  const { data, response } = await api.GET("/api/system/status");

  if (!data) {
    throw new AppError(
      "api.empty_response",
      "The server returned an empty response.",
      response.status,
      response.headers.get("x-correlation-id") ?? undefined
    );
  }

  return data;
}

export function useSystemStatus() {
  return useQuery({
    queryKey: ["system", "status"],
    queryFn: loadSystemStatus
  });
}
