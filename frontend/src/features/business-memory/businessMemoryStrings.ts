import { AppError } from "@/api/errors";
import type { BusinessMemoryStyle } from "@/api/businessMemory";

export type BusinessMemoryLocale = "fa" | "en";

export type BusinessMemoryStrings = {
  panelLabel: string;
  tabs: { chat: string; memory: string };
  composerPlaceholder: string;
  attachImage: string;
  removeImage: string;
  send: string;
  stop: string;
  recordVoice: string;
  cancelRecording: string;
  stopRecording: string;
  transcribing: string;
  pendingReply: string;
  attachedImageAlt: string;
  emptyMemory: string;
  tryAgain: string;
  toneTitle: string;
  closeSheet: string;
  tones: Record<BusinessMemoryStyle, string>;
  errors: {
    generic: string;
    conflict: string;
    stopped: string;
    network: string;
    imageType: string;
    recordingUnavailable: string;
    transcriptionFailed: string;
    rateLimited: string;
    quotaExhausted: string;
    capabilityUnavailable: string;
    invalidModelResponse: string;
    embeddingFailed: string;
    invalidMedia: string;
    unsupportedMedia: string;
    invalidStyle: string;
    providerUnavailable: string;
  };
};

const fa: BusinessMemoryStrings = {
  panelLabel: "حافظه کسب‌وکار",
  tabs: { chat: "گفتگو", memory: "حافظه" },
  composerPlaceholder: "پیام به دستیار",
  attachImage: "پیوست تصویر",
  removeImage: "حذف تصویر",
  send: "ارسال",
  stop: "توقف",
  recordVoice: "ضبط صدا",
  cancelRecording: "لغو ضبط",
  stopRecording: "پایان ضبط",
  transcribing: "در حال تبدیل گفتار…",
  pendingReply: "دستیار در حال پاسخ است",
  attachedImageAlt: "تصویر پیوست‌شده",
  emptyMemory: "هنوز چیزی در حافظه ثبت نشده است.",
  tryAgain: "تلاش دوباره",
  toneTitle: "لحن دستیار",
  closeSheet: "بستن",
  tones: {
    match: "مثل خودم",
    formal: "رسمی",
    casual: "خودمانی",
    concise: "کوتاه و مستقیم"
  },
  errors: {
    generic: "درخواست انجام نشد. دوباره تلاش کنید.",
    conflict: "گفتگو تغییر کرده است. پیام‌های تازه را ببینید و دوباره بفرستید.",
    stopped: "ارسال متوقف شد. پیام شما آماده است دوباره فرستاده شود.",
    network: "ارتباط برقرار نشد. پیام شما آماده است دوباره فرستاده شود.",
    imageType: "فقط فایل تصویری می‌توانید پیوست کنید.",
    recordingUnavailable: "ضبط صدا در این مرورگر در دسترس نیست.",
    transcriptionFailed: "تبدیل گفتار انجام نشد. می‌توانید دوباره ضبط کنید یا متن را بنویسید.",
    rateLimited: "سرویس هوش مصنوعی الان شلوغ است. کمی بعد دوباره تلاش کنید.",
    quotaExhausted: "سقف سرویس هوش مصنوعی رسیده است. بعداً دوباره تلاش کنید.",
    capabilityUnavailable: "مدل هوش مصنوعی تعیین‌شده این درخواست را انجام نمی‌دهد.",
    invalidModelResponse: "پاسخ سرویس هوش مصنوعی قابل استفاده نبود. دوباره تلاش کنید.",
    embeddingFailed: "سرویس حافظه نتوانست این تغییر را آماده کند. دوباره تلاش کنید.",
    invalidMedia: "این فایل قابل استفاده نیست. تصویر یا صوت پشتیبانی‌شده انتخاب کنید.",
    unsupportedMedia: "این نوع فایل پشتیبانی نمی‌شود.",
    invalidStyle: "یکی از لحن‌های موجود را انتخاب کنید.",
    providerUnavailable: "سرویس هوش مصنوعی الان در دسترس نیست. دوباره تلاش کنید."
  }
};

const en: BusinessMemoryStrings = {
  panelLabel: "Business Memory",
  tabs: { chat: "Chat", memory: "Memory" },
  composerPlaceholder: "Message the assistant",
  attachImage: "Attach image",
  removeImage: "Remove image",
  send: "Send",
  stop: "Stop",
  recordVoice: "Record voice",
  cancelRecording: "Cancel recording",
  stopRecording: "Finish recording",
  transcribing: "Transcribing…",
  pendingReply: "The assistant is replying",
  attachedImageAlt: "Attached image",
  emptyMemory: "No business memory has been saved yet.",
  tryAgain: "Try again",
  toneTitle: "Assistant tone",
  closeSheet: "Close",
  tones: {
    match: "Like me",
    formal: "Formal",
    casual: "Casual",
    concise: "Short and direct"
  },
  errors: {
    generic: "The request could not be completed. Please try again.",
    conflict: "The conversation changed. Review the latest messages and send again.",
    stopped: "Sending was stopped. Your message is ready to send again.",
    network: "The server could not be reached. Your message is ready to send again.",
    imageType: "Only image files can be attached.",
    recordingUnavailable: "Voice recording is not available in this browser.",
    transcriptionFailed: "Voice transcription failed. Record again or enter text instead.",
    rateLimited: "The AI service is busy right now. Please try again shortly.",
    quotaExhausted: "The AI service limit has been reached. Please try again later.",
    capabilityUnavailable: "The configured AI model cannot complete this request.",
    invalidModelResponse: "The AI service returned an unusable response. Please try again.",
    embeddingFailed: "The knowledge service could not prepare this change. Please try again.",
    invalidMedia: "That file could not be used. Choose a supported image or audio file.",
    unsupportedMedia: "That file format is not supported here.",
    invalidStyle: "Choose one of the available assistant tones.",
    providerUnavailable: "The AI service is unavailable right now. Please try again."
  }
};

export function readBusinessMemoryLocale(): BusinessMemoryLocale {
  const language = typeof navigator !== "undefined"
    ? navigator.language
    : typeof document !== "undefined"
      ? document.documentElement.lang
      : "en";
  return language.toLowerCase().startsWith("fa") ? "fa" : "en";
}

export function getBusinessMemoryStrings(locale: BusinessMemoryLocale) {
  return locale === "fa" ? fa : en;
}

export function storedTurnErrorText(code: string | null, strings: BusinessMemoryStrings) {
  if (!code) return null;
  switch (code) {
    case "business.rate_limited": return strings.errors.rateLimited;
    case "business.quota_exhausted": return strings.errors.quotaExhausted;
    case "business.capability_unavailable": return strings.errors.capabilityUnavailable;
    case "business.invalid_model_response": return strings.errors.invalidModelResponse;
    case "business.embedding_failed": return strings.errors.embeddingFailed;
    case "business.transcription_failed": return strings.errors.transcriptionFailed;
    default: return strings.errors.providerUnavailable;
  }
}

export function requestErrorText(cause: unknown, strings: BusinessMemoryStrings) {
  if (!(cause instanceof AppError)) return strings.errors.generic;
  switch (cause.code) {
    case "business.conversation_conflict": return strings.errors.conflict;
    case "business.invalid_media": return strings.errors.invalidMedia;
    case "business.unsupported_media": return strings.errors.unsupportedMedia;
    case "business.invalid_style": return strings.errors.invalidStyle;
    case "business.rate_limited": return strings.errors.rateLimited;
    case "business.quota_exhausted": return strings.errors.quotaExhausted;
    case "business.capability_unavailable": return strings.errors.capabilityUnavailable;
    case "business.invalid_model_response": return strings.errors.invalidModelResponse;
    case "business.embedding_failed": return strings.errors.embeddingFailed;
    case "business.transcription_failed": return strings.errors.transcriptionFailed;
    case "business.provider_unavailable": return strings.errors.providerUnavailable;
    case "network.request_aborted": return strings.errors.stopped;
    case "network.unreachable": return strings.errors.network;
    default: return strings.errors.generic;
  }
}
