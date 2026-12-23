import { AppError } from "./errors";
import { api, apiUrl } from "./client";
import type { components, paths } from "./generated/schema";
import { requireData } from "./requireData";

export const businessMemoryStyles = ["match", "formal", "casual", "concise"] as const;
export type BusinessMemoryStyle = (typeof businessMemoryStyles)[number];
export const businessMemoryQueryKey = ["business-memory"] as const;

export type BusinessMemoryMedia = {
  mediaId: string;
  contentType: string;
};

export type BusinessMemoryTurn = {
  clientMessageId: string;
  sequence: number;
  createdAt: string;
  text: string | null;
  images: BusinessMemoryMedia[];
  reply: string | null;
  errorCode: string | null;
  memoryChanged: boolean;
};

export type BusinessMemoryConversation = {
  head: number;
  turns: BusinessMemoryTurn[];
};

export type BusinessMemoryMessageResult = {
  head: number;
  turn: BusinessMemoryTurn;
  memoryChanged: boolean;
};

export type BusinessMemoryItem = {
  id: string;
  text: string;
  updatedAt: string;
};

export type BusinessMemoryMessageInput = {
  clientMessageId: string;
  observedHead: number;
  text: string;
  images: File[];
};

type SendMessageBody =
  NonNullable<paths["/api/business-memory/conversation/messages"]["post"]["requestBody"]>["content"]["multipart/form-data"];
type TranscribeBody =
  NonNullable<paths["/api/business-memory/transcriptions"]["post"]["requestBody"]>["content"]["multipart/form-data"];

function invalidResponse(): never {
  throw new AppError(
    "api.invalid_response",
    "The server returned an incomplete Business Memory response.",
    200
  );
}

function readStyle(value: string | null | undefined): BusinessMemoryStyle {
  return businessMemoryStyles.includes(value as BusinessMemoryStyle)
    ? value as BusinessMemoryStyle
    : "match";
}

function readMedia(value: components["schemas"]["Vitreum.Admin.BusinessMemoryMediaDto"]): BusinessMemoryMedia {
  if (!value.mediaId) invalidResponse();
  return {
    mediaId: value.mediaId,
    contentType: value.contentType ?? "application/octet-stream"
  };
}

function readTurn(value: components["schemas"]["Vitreum.Admin.BusinessMemoryTurnDto"] | undefined): BusinessMemoryTurn {
  if (!value?.clientMessageId || typeof value.sequence !== "number" || !value.createdAt) invalidResponse();
  return {
    clientMessageId: value.clientMessageId,
    sequence: value.sequence,
    createdAt: value.createdAt,
    text: value.text ?? null,
    images: (value.images ?? []).map(readMedia),
    reply: value.reply ?? null,
    errorCode: value.errorCode ?? null,
    memoryChanged: value.memoryChanged === true
  };
}

export function getBusinessMemoryConversation(signal?: AbortSignal) {
  return requireData(
    api.GET("/api/business-memory/conversation", signal ? { signal } : {}),
    "The Business Memory conversation could not be loaded."
  ).then((conversation) => ({
    head: conversation.head ?? 0,
    turns: (conversation.turns ?? []).map(readTurn)
  }));
}

export async function sendBusinessMemoryMessage(
  input: BusinessMemoryMessageInput,
  signal?: AbortSignal
): Promise<BusinessMemoryMessageResult> {
  const form = new FormData();
  form.append("clientMessageId", input.clientMessageId);
  form.append("observedHead", String(input.observedHead));
  if (input.text.length > 0) form.append("text", input.text);
  for (const image of input.images) form.append("images", image, image.name);

  const response = await requireData(
    api.POST("/api/business-memory/conversation/messages", {
      body: form as unknown as SendMessageBody,
      ...(signal ? { signal } : {})
    }),
    "The Business Memory message did not return a result."
  );
  if (!response.turn) invalidResponse();
  return {
    head: response.head ?? 0,
    turn: readTurn(response.turn),
    memoryChanged: response.memoryChanged === true
  };
}

export async function transcribeBusinessMemoryAudio(
  audio: Blob,
  filename: string,
  signal?: AbortSignal
) {
  const form = new FormData();
  form.append("audio", audio, filename);
  const response = await requireData(
    api.POST("/api/business-memory/transcriptions", {
      body: form as unknown as TranscribeBody,
      ...(signal ? { signal } : {})
    }),
    "The voice recording did not return a transcript."
  );
  return response.text?.trim() ?? "";
}

export function getBusinessMemoryItems(signal?: AbortSignal) {
  return requireData(
    api.GET("/api/business-memory/items", signal ? { signal } : {}),
    "Business Memory could not be loaded."
  ).then((result): BusinessMemoryItem[] => (result.items ?? [])
    .filter((item): item is components["schemas"]["Vitreum.Admin.BusinessMemoryItemDto"] & {
      id: string;
      updatedAt: string;
    } => Boolean(item.id && item.updatedAt))
    .map((item) => ({
      id: item.id,
      text: item.text ?? "",
      updatedAt: item.updatedAt
    })));
}

export function getBusinessAssistantStyle(signal?: AbortSignal) {
  return requireData(
    api.GET("/api/business/assistant-style", signal ? { signal } : {}),
    "The assistant tone could not be loaded."
  ).then((result) => readStyle(result.style));
}

export function updateBusinessAssistantStyle(style: BusinessMemoryStyle) {
  return requireData(
    api.PATCH("/api/business/assistant-style", { body: { style } }),
    "The assistant tone could not be saved."
  ).then((result) => readStyle(result.style));
}

export function privateMediaContentUrl(mediaId: string) {
  return apiUrl(`/api/media/${encodeURIComponent(mediaId)}/content`);
}
