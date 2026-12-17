import { Chip } from "@heroui/react";
import { SurfaceCard } from "@/shared/SurfaceCard";

import { AppError, getErrorMessage } from "@/api/errors";

import { useSystemStatus } from "./useSystemStatus";

export function SystemStatusCard() {
  const status = useSystemStatus();

  const chip = status.isPending ? (
    <Chip color="warning" variant="soft">Checking</Chip>
  ) : status.isError ? (
    <Chip color="danger" variant="soft">Unavailable</Chip>
  ) : (
    <Chip color="success" variant="soft">Ready</Chip>
  );

  let message = "Waiting for backend readiness.";
  if (status.isError) {
    const errorText = getErrorMessage(
      status.error,
      "The service status could not be loaded."
    );
    message =
      status.error instanceof AppError && status.error.traceId
        ? `${errorText} · Trace ${status.error.traceId}`
        : errorText;
  } else if (status.data?.status === "ready") {
    message = "Backend API is responding.";
  }

  return (
    <SurfaceCard className="w-full max-w-xl">
      <SurfaceCard.Header>
        <div className="flex w-full items-start justify-between gap-4">
          <div>
            <SurfaceCard.Title>Vitreum control plane</SurfaceCard.Title>
            <SurfaceCard.Description>
              Hosted verification and a lightweight production runtime.
            </SurfaceCard.Description>
          </div>
          {chip}
        </div>
      </SurfaceCard.Header>
      <SurfaceCard.Content>
        <p className={status.isError ? "text-sm text-danger" : "text-sm text-foreground/70"}>
          {message}
        </p>
      </SurfaceCard.Content>
    </SurfaceCard>
  );
}
