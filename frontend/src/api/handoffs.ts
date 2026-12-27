import { AppError } from "./errors";
import { api } from "./client";
import { requireData } from "./requireData";
import type { components } from "./generated/schema";

export const handoffsQueryKey = ["handoffs"] as const;

export type HandoffItem = {
  conversationId: string;
  platform: string;
  interactionType: string;
  contactId: string;
  reason: string;
  handedOffAt: string;
  latestCustomerMessage: string | null;
};

export type HandoffReplyInput = {
  conversationId: string;
  requestId: string;
  text: string;
};

export type HandoffReplyResult = {
  commandIdentity: string;
  state: string;
  providerResourceId: string | null;
  conversationRevision: number;
  sent: boolean;
};

type ListDto = components["schemas"]["Vitreum.Admin.HandoffListDto"];
type ItemDto = components["schemas"]["Vitreum.Admin.HandoffItemDto"];
type ReplyDto = components["schemas"]["Vitreum.Admin.HandoffReplyDto"];
type ResumeDto = components["schemas"]["Vitreum.Admin.HandoffResumeDto"];

function invalidResponse(): never {
  throw new AppError(
    "api.invalid_response",
    "The server returned an incomplete handoff response.",
    200
  );
}

function readItem(value: ItemDto): HandoffItem {
  if (
    !value.conversationId ||
    !value.platform ||
    !value.interactionType ||
    !value.contactId ||
    !value.reason ||
    !value.handedOffAt
  ) {
    invalidResponse();
  }
  return {
    conversationId: value.conversationId,
    platform: value.platform,
    interactionType: value.interactionType,
    contactId: value.contactId,
    reason: value.reason,
    handedOffAt: value.handedOffAt,
    latestCustomerMessage: value.latestCustomerMessage ?? null
  };
}

function readReply(value: ReplyDto): HandoffReplyResult {
  if (
    !value.commandIdentity ||
    !value.state ||
    typeof value.sent !== "boolean" ||
    typeof value.conversationRevision !== "number"
  ) {
    invalidResponse();
  }
  return {
    commandIdentity: value.commandIdentity,
    state: value.state,
    providerResourceId: value.providerResourceId ?? null,
    conversationRevision: value.conversationRevision,
    sent: value.sent
  };
}

export function listHandoffs(signal?: AbortSignal) {
  return requireData(
    api.GET("/api/handoffs", signal ? { signal } : {}),
    "The handoff list could not be loaded."
  ).then((result: ListDto) => (result.items ?? []).map(readItem));
}

export function replyHandoff(input: HandoffReplyInput) {
  return requireData(
    api.POST("/api/handoffs/{conversationId}/messages", {
      params: { path: { conversationId: input.conversationId } },
      body: {
        requestId: input.requestId,
        text: input.text
      }
    }),
    "The handoff reply did not return a result."
  ).then(readReply);
}

export function resumeHandoff(conversationId: string) {
  return requireData(
    api.POST("/api/handoffs/{conversationId}/resume", {
      params: { path: { conversationId } }
    }),
    "The conversation could not be returned to the assistant."
  ).then((result: ResumeDto) => {
    if (!result.automationMode) invalidResponse();
    return result.automationMode;
  });
}
