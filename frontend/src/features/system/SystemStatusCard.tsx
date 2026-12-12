import { Chip, Card } from "@heroui/react";

import { AppError } from "@/api/errors";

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
    if (status.error instanceof AppError) {
      message = status.error.traceId
        ? `${status.error.message} · Trace ${status.error.traceId}`
        : status.error.message;
    } else {
      message = "The service status could not be loaded.";
    }
  } else if (status.data?.status === "ready") {
    message = "Backend API is responding.";
  }

  return (
    <Card className="w-full max-w-xl">
      <Card.Header>
        <div className="flex w-full items-start justify-between gap-4">
          <div>
            <Card.Title>Vitreum control plane</Card.Title>
            <Card.Description>
              Hosted verification and a lightweight production runtime.
            </Card.Description>
          </div>
          {chip}
        </div>
      </Card.Header>
      <Card.Content>
        <p className={status.isError ? "text-sm text-danger" : "text-sm text-foreground/70"}>
          {message}
        </p>
      </Card.Content>
    </Card>
  );
}
