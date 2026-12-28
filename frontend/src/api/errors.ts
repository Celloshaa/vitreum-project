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

const errorMessages: Readonly<Record<string, string>> = {
  "identity.invalid_credentials": "The email or password you entered is incorrect.",
  "identity.credentials_required": "Enter your email and password to continue.",
  "identity.user_not_found": "We couldn’t find an account with those details. Please try again.",
  "identity.username_taken": "That username is already in use. Please choose another.",
  "identity.external_identity_required": "Continue with Google to sign in to this account.",
  "identity.google_not_configured": "Google sign-in is not available right now. Please try again later.",
  "identity.google_exchange_failed": "We couldn’t sign you in with Google. Please try again.",
  "identity.google_invalid_token": "We couldn’t sign you in with Google. Please try again.",
  "identity.google_invalid_nonce": "We couldn’t sign you in with Google. Please try again.",

  "business.invalid_media": "That file could not be used. Please choose a supported image or audio file.",
  "business.unsupported_media": "That file format isn’t supported here.",
  "business.validation_error": "Check the message and try again.",
  "business.conversation_conflict": "The conversation changed before this message was saved. Review the latest messages and send again.",
  "business.configuration_missing": "Assistant configuration is incomplete. Please contact the operator.",
  "personalization.configuration_missing": "Assistant settings are not configured yet.",
  "personalization.invalid_tone": "Choose one of the available tones.",
  "personalization.invalid_channel": "That assistant channel is not available.",
  "personalization.invalid_capability": "That assistant capability is not recognized.",
  "personalization.capability_not_allowed": "That capability is not available for this channel.",
  "personalization.node_not_editable": "That assistant instruction cannot be changed.",
  "business.rate_limited": "The AI service is busy right now. Please try again shortly.",
  "business.quota_exhausted": "The AI service limit has been reached. Please try again later.",
  "business.capability_unavailable": "The configured AI model cannot complete this request.",
  "business.invalid_model_response": "The AI service returned an unusable response. Please try again.",
  "business.input_capacity": "This request is too large to process. Split or shorten it and try again.",
  "business.output_incomplete": "The AI service returned an incomplete response. Please try again.",
  "business.embedding_failed": "The knowledge service could not prepare this change. Please try again.",
  "business.transcription_failed": "Voice transcription failed. Your recording is still available to retry or enter as text.",
  "business.provider_unavailable": "The AI service is unavailable right now. Please try again.",

  "calendar.invalid_calendar_id": "Enter a valid app-created calendar ID.",
  "calendar.invalid_input": "Enter the missing calendar details and try again.",
  "calendar.reconnect_required": "Reconnect your Google account to use Calendar.",
  "calendar.recover_calendar_id": "Check the app-created calendar in Google Calendar, then recover its calendar ID.",
  "calendar.setup_required": "Enable the Vitreum calendar and its notifications in Google Calendar.",
  "calendar.conflict": "The calendar event changed in Google Calendar. Review it before trying again.",
  "calendar.unconfirmed": "The calendar action could not be confirmed. Review Google Calendar before retrying.",
  "calendar.owner_follow_up": "The business owner needs to review this calendar request.",
  "calendar.provider_unavailable": "Calendar is unavailable right now. Please try again later.",

  "handoffs.invalid_input": "Enter a reply and try again.",
  "handoffs.not_found": "We couldn’t find that handoff. Refresh and try again.",
  "handoffs.not_open": "This handoff is no longer open.",
  "handoffs.unavailable": "Handoffs are unavailable right now. Please try again.",

  "social.connection_account_invalid": "That Instagram account isn’t available for connection. Please try again from your dashboard.",
  "social.connect_attempt_missing": "Your Instagram connection expired. Please start connecting again from your dashboard.",
  "social.account_mismatch": "That Instagram account doesn’t match this connection. Please try again from your dashboard.",
  "social.callback_invalid": "We couldn’t complete the Instagram connection. Please start again from your dashboard.",
  "social.account_not_found": "We couldn’t find that Instagram account. Please try again from your dashboard.",
  "social.account_unhealthy": "This Instagram account needs attention before it can be used. Please try again from your dashboard.",
  "social.account_already_bound": "This Instagram account is already connected to another Vitreum account. Disconnect it there first or choose a different account.",
  "social.recovery_invalid": "We couldn’t recover this Instagram connection. Please start again from your dashboard.",
  "social.provider_billing_required": "You can’t connect another Instagram account right now. Your account wasn’t changed. Please try again when account capacity is available.",
  "social.provider_rate_limited": "Instagram is receiving too many requests right now. Please wait a moment and try again.",
  "social.provider_not_configured": "Instagram connection isn’t available right now. Please try again later.",
  "social.instagram_connection_required": "Connect your Instagram account before continuing.",
  "social.command_intent_conflict": "This request conflicts with an earlier action. Refresh and try again.",
  "social.reconciliation_unproven": "We couldn’t confirm the earlier Instagram action. Please check the account before trying again.",
  "social.reconciliation_unsupported": "This Instagram action can’t be retried automatically. Please check the account and try again.",
  "social.instagram_post_metric_scope_mismatch": "Instagram needs additional permissions to load these metrics.",
  "social.instagram_relationship_participant_unavailable": "This Instagram conversation participant isn’t available right now.",
  "social.instagram_mention_sync_not_found": "The Instagram mentions sync wasn’t found. Please refresh and try again.",
  "social.instagram_media_upload_not_found": "The Instagram media upload wasn’t found. Please start the upload again.",
  "social.instagram_queue_job_not_found": "The Instagram queue job wasn’t found. Please refresh and try again.",
  "social.authorization_url_missing": "Instagram authorization could not be started. Please try again.",

  "social.vitreum_browser_unavailable": "Instagram couldn’t open right now. Please try again in a moment."
};

const authQueryMessages: Readonly<Record<string, string>> = {
  google_not_configured: "Google sign-in is not available yet.",
  google_denied: "Google sign-in was canceled."
};

export function messageForErrorCode(code: string): string | undefined {
  const known = errorMessages[code];
  if (known) return known;
  if (code.startsWith("social.instagram_") && code.endsWith("_unconfirmed")) {
    return "Instagram didn’t confirm this action. Please refresh and check the result before trying again.";
  }
  if (code.startsWith("social.vitreum_browser_")) {
    return "Instagram sign-in couldn’t complete that action. Please try again.";
  }
  if (code.startsWith("social.")) {
    return "We couldn’t complete that Instagram action. Please try again.";
  }
  if (code.startsWith("identity.")) {
    return "We couldn’t complete your sign-in. Please try again.";
  }
  if (code.startsWith("business.")) {
    return "The assistant could not complete that request. Please try again.";
  }
  if (code.startsWith("calendar.")) {
    return "Calendar could not complete that request. Please try again.";
  }
  if (code.startsWith("handoffs.")) {
    return "We couldn’t complete that handoff request. Please try again.";
  }
  return undefined;
}

export function getErrorMessage(error: unknown, fallback: string): string {
  if (!(error instanceof AppError)) return fallback;
  const catalogMessage = messageForErrorCode(error.code);
  if (catalogMessage) return catalogMessage;
  const message = error.message.trim();
  return message || fallback;
}

export function googleAuthErrorMessage(
  code: string | null,
  sessionError: unknown
): string | null {
  if (code) {
    return authQueryMessages[code] ?? "We couldn’t sign you in with Google. Please try again.";
  }
  if (sessionError) {
    return getErrorMessage(sessionError, "We couldn’t check your login. Please try again.");
  }
  return null;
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
  const message =
    messageForErrorCode(code) ??
    readText(envelope?.error?.message) ??
    "The request could not be completed.";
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
