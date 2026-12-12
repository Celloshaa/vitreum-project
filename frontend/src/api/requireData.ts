import { AppError } from "./errors";

export async function requireData<T>(
  request: Promise<{ data?: T; response: Response }>,
  message: string
): Promise<T> {
  const { data, response } = await request;
  if (!data) {
    throw new AppError(
      "api.empty_response",
      message,
      response.status,
      response.headers.get("x-correlation-id") ?? undefined
    );
  }
  return data;
}
