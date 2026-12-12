export class AppError extends Error {
  readonly code: string;
  readonly status: number;
  readonly traceId?: string;

  constructor(code: string, message: string, status: number, traceId?: string) {
    super(message);
    this.name = "AppError";
    this.code = code;
    this.status = status;
    if (traceId !== undefined) {
      this.traceId = traceId;
    }
  }
}

type ErrorEnvelope = {
  error?: {
    code?: unknown;
    message?: unknown;
  };
};

function readText(value: unknown): string | undefined {
  return typeof value === "string" && value.trim() ? value : undefined;
}

export function normalizeApiError(error: unknown, response: Response): AppError {
  const envelope = typeof error === "object" && error !== null ? (error as ErrorEnvelope) : undefined;
  const code = readText(envelope?.error?.code) ?? "api.request_failed";
  const message = readText(envelope?.error?.message) ?? "The request could not be completed.";
  const traceId = response.headers.get("x-correlation-id") ?? undefined;

  return new AppError(code, message, response.status, traceId);
}

export function normalizeNetworkError(error: unknown): AppError {
  const aborted = error instanceof DOMException && error.name === "AbortError";

  return new AppError(
    aborted ? "network.request_aborted" : "network.unreachable",
    aborted ? "The request was cancelled." : "The server could not be reached.",
    0
  );
}
