import { AppError } from "./errors";
import { api } from "./client";
import { requireData } from "./requireData";
import type { components } from "./generated/schema";

export const calendarQueryKey = ["calendar"] as const;

export type CalendarStatus = {
  state: string;
  calendarGranted: boolean;
  appCalendarId: string | null;
  recoveryAction: string;
  grantedScopes: string[];
};

export type CalendarEventDateTime = {
  date: string | null;
  dateTime: string | null;
  timeZone: string | null;
};

export type CalendarEventReminder = {
  method: string;
  minutes: number;
};

export type CalendarEventReminders = {
  useDefault: boolean | null;
  overrides: CalendarEventReminder[];
};

export type CalendarEvent = {
  eventId: string;
  calendarId: string | null;
  summary: string;
  description: string | null;
  start: CalendarEventDateTime;
  end: CalendarEventDateTime;
  reminders: CalendarEventReminders | null;
};

export type CalendarEventList = {
  calendarId: string;
  events: CalendarEvent[];
};

export type CalendarOperationResult = {
  outcome: string;
  category: string | null;
  recovery: string | null;
  operationId: string | null;
  eventId: string | null;
  event: CalendarEvent | null;
  resultReferences: string[];
  missingFields: string[];
};

export type CalendarBulkCancelItem = {
  eventId: string;
  outcome: string;
  category: string | null;
  operationId: string | null;
};

export type CalendarBulkCancelResult = {
  outcome: string;
  operationId: string | null;
  items: CalendarBulkCancelItem[];
  resultReferences: string[];
  missingFields: string[];
};

export type CreateCalendarEventInput = {
  commandId: string;
  summary: string;
  startDateTime: string;
  endDateTime: string;
  timeZone: string;
  note?: string;
  reminderMinutes?: number;
  clearReminders?: boolean;
};

export type RescheduleCalendarEventInput = {
  commandId: string;
  startDateTime: string;
  endDateTime: string;
  timeZone: string;
};

export type CancelBulkCalendarEventsInput = {
  commandId: string;
  eventIds?: string[];
  timeMin?: string;
  timeMax?: string;
  summaryContains?: string;
};

type StatusDto = components["schemas"]["Vitreum.Admin.CalendarStatusDto"];
type EventDto = components["schemas"]["Vitreum.Admin.CalendarEventDto"];
type EventDateTimeDto = components["schemas"]["Vitreum.Admin.CalendarEventDateTimeDto"];
type EventListDto = components["schemas"]["Vitreum.Admin.CalendarEventListDto"];
type OperationResultDto = components["schemas"]["Vitreum.Admin.CalendarOperationResultDto"];
type BulkCancelResultDto = components["schemas"]["Vitreum.Admin.CalendarBulkCancelResultDto"];

function invalidResponse(): never {
  throw new AppError(
    "api.invalid_response",
    "The server returned an incomplete Calendar response.",
    200
  );
}

function readStringArray(
  value: readonly (string | null | undefined)[] | null | undefined
): string[] {
  return (value ?? []).filter(
    (item): item is string => typeof item === "string" && item.length > 0
  );
}

function readStatus(value: StatusDto): CalendarStatus {
  const state = value.state;
  if (!state) invalidResponse();
  return {
    state,
    calendarGranted: value.calendarGranted === true,
    appCalendarId: value.appCalendarId ?? null,
    recoveryAction: value.recoveryAction ?? "none",
    grantedScopes: readStringArray(value.grantedScopes)
  };
}

function readEventDateTime(value: EventDateTimeDto | undefined): CalendarEventDateTime {
  if (!value) invalidResponse();
  return {
    date: value.date ?? null,
    dateTime: value.dateTime ?? null,
    timeZone: value.timeZone ?? null
  };
}

function readEvent(value: EventDto): CalendarEvent {
  const eventId = value.eventId;
  if (!eventId) invalidResponse();
  const reminders = value.reminders
    ? {
        useDefault: value.reminders.useDefault ?? null,
        overrides: (value.reminders.overrides ?? []).flatMap((item) =>
          item.method && typeof item.minutes === "number"
            ? [{ method: item.method, minutes: item.minutes }]
            : []
        )
      }
    : null;
  return {
    eventId,
    calendarId: value.calendarId ?? null,
    summary: value.summary ?? "",
    description: value.description ?? null,
    start: readEventDateTime(value.start),
    end: readEventDateTime(value.end),
    reminders
  };
}

function readEventList(value: EventListDto): CalendarEventList {
  const calendarId = value.calendarId;
  if (!calendarId || !Array.isArray(value.events)) invalidResponse();
  return {
    calendarId,
    events: value.events.map(readEvent)
  };
}

function readOperationResult(value: OperationResultDto): CalendarOperationResult {
  const outcome = value.outcome;
  if (!outcome) invalidResponse();
  return {
    outcome,
    category: value.category ?? null,
    recovery: value.recovery ?? null,
    operationId: value.operationId ?? null,
    eventId: value.eventId ?? null,
    event: value.event ? readEvent(value.event) : null,
    resultReferences: readStringArray(value.resultReferences),
    missingFields: readStringArray(value.missingFields)
  };
}

function readBulkResult(value: BulkCancelResultDto): CalendarBulkCancelResult {
  const outcome = value.outcome;
  if (!outcome) invalidResponse();
  return {
    outcome,
    operationId: value.operationId ?? null,
    items: (value.items ?? []).flatMap((item) =>
      item.eventId && item.outcome
        ? [{
            eventId: item.eventId,
            outcome: item.outcome,
            category: item.category ?? null,
            operationId: item.operationId ?? null
          }]
        : []
    ),
    resultReferences: readStringArray(value.resultReferences),
    missingFields: readStringArray(value.missingFields)
  };
}

export function getCalendarStatus(signal?: AbortSignal) {
  return requireData(
    api.GET("/api/calendar/status", signal ? { signal } : {}),
    "Calendar status could not be loaded."
  ).then(readStatus);
}

export function recoverCalendar(calendarId: string) {
  return requireData(
    api.POST("/api/calendar/recover", { body: { calendarId } }),
    "Calendar could not be recovered."
  ).then(readStatus);
}

export function listCalendarEvents(
  input: { timeMin?: string; timeMax?: string } = {},
  signal?: AbortSignal
) {
  const query = {
    ...(input.timeMin ? { timeMin: input.timeMin } : {}),
    ...(input.timeMax ? { timeMax: input.timeMax } : {})
  };
  return requireData(
    api.GET("/api/calendar/events", {
      params: { query },
      ...(signal ? { signal } : {})
    }),
    "Calendar events could not be loaded."
  ).then(readEventList);
}

export function createCalendarEvent(input: CreateCalendarEventInput) {
  const body = {
    commandId: input.commandId,
    summary: input.summary,
    startDateTime: input.startDateTime,
    endDateTime: input.endDateTime,
    timeZone: input.timeZone,
    ...(input.note !== undefined ? { note: input.note } : {}),
    ...(input.reminderMinutes !== undefined ? { reminderMinutes: input.reminderMinutes } : {}),
    ...(input.clearReminders !== undefined ? { clearReminders: input.clearReminders } : {})
  };
  return requireData(
    api.POST("/api/calendar/events", { body }),
    "The calendar event did not return a result."
  ).then(readOperationResult);
}

export function getCalendarEvent(eventId: string, signal?: AbortSignal) {
  return requireData(
    api.GET("/api/calendar/events/{eventId}", {
      params: { path: { eventId } },
      ...(signal ? { signal } : {})
    }),
    "The calendar event could not be loaded."
  ).then(readOperationResult);
}

export function rescheduleCalendarEvent(
  eventId: string,
  input: RescheduleCalendarEventInput
) {
  return requireData(
    api.POST("/api/calendar/events/{eventId}/reschedule", {
      params: { path: { eventId } },
      body: {
        commandId: input.commandId,
        startDateTime: input.startDateTime,
        endDateTime: input.endDateTime,
        timeZone: input.timeZone
      }
    }),
    "The calendar event could not be rescheduled."
  ).then(readOperationResult);
}

export function updateCalendarEventNote(
  eventId: string,
  commandId: string,
  note: string | null
) {
  return requireData(
    api.POST("/api/calendar/events/{eventId}/note", {
      params: { path: { eventId } },
      body: { commandId, note }
    }),
    "The calendar note could not be updated."
  ).then(readOperationResult);
}

export function updateCalendarEventReminders(
  eventId: string,
  commandId: string,
  popupMinutes: number | null
) {
  return requireData(
    api.POST("/api/calendar/events/{eventId}/reminders", {
      params: { path: { eventId } },
      body: { commandId, popupMinutes }
    }),
    "The calendar reminder could not be updated."
  ).then(readOperationResult);
}

export function cancelCalendarEvent(eventId: string, commandId: string) {
  return requireData(
    api.POST("/api/calendar/events/{eventId}/cancel", {
      params: { path: { eventId } },
      body: { commandId }
    }),
    "The calendar event could not be cancelled."
  ).then(readOperationResult);
}

export function cancelBulkCalendarEvents(input: CancelBulkCalendarEventsInput) {
  const body = {
    commandId: input.commandId,
    ...(input.eventIds !== undefined ? { eventIds: input.eventIds } : {}),
    ...(input.timeMin !== undefined ? { timeMin: input.timeMin } : {}),
    ...(input.timeMax !== undefined ? { timeMax: input.timeMax } : {}),
    ...(input.summaryContains !== undefined ? { summaryContains: input.summaryContains } : {})
  };
  return requireData(
    api.POST("/api/calendar/events/cancel-bulk", { body }),
    "The matching calendar events did not return a result."
  ).then(readBulkResult);
}
