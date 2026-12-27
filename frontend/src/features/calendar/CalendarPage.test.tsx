import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import type {
  CalendarEvent,
  CalendarOperationResult,
  CalendarStatus
} from "@/api/calendar";
import { AppError } from "@/api/errors";
import { renderRoute } from "@/test/renderRoute";

import CalendarPage from "./CalendarPage";

const api = vi.hoisted(() => ({
  calendarQueryKey: ["calendar"] as const,
  recoverCalendar: vi.fn(),
  createCalendarEvent: vi.fn(),
  rescheduleCalendarEvent: vi.fn(),
  updateCalendarEventNote: vi.fn(),
  updateCalendarEventReminders: vi.fn(),
  cancelCalendarEvent: vi.fn()
}));

const queries = vi.hoisted(() => ({
  calendarEventsQueryKey: ["calendar", "events"] as const,
  useSession: vi.fn(),
  useCalendarStatus: vi.fn(),
  useCalendarEvents: vi.fn(),
  useLogout: vi.fn()
}));

vi.mock("@/api/calendar", () => api);
vi.mock("@/api/queries", () => queries);

const readyStatus: CalendarStatus = {
  state: "ready",
  calendarGranted: true,
  appCalendarId: "calendar-1",
  recoveryAction: "none",
  grantedScopes: ["https://www.googleapis.com/auth/calendar.app.created"]
};

const languageDescriptor = Object.getOwnPropertyDescriptor(navigator, "language");

const sampleEvent: CalendarEvent = {
  eventId: "event-1",
  calendarId: "calendar-1",
  summary: "Owner review",
  description: "Initial note",
  start: { date: null, dateTime: "2026-12-28T10:00:00Z", timeZone: "UTC" },
  end: { date: null, dateTime: "2026-12-28T11:00:00Z", timeZone: "UTC" },
  reminders: { useDefault: true, overrides: [] }
};

function operationResult(event: CalendarEvent | null = null): CalendarOperationResult {
  return {
    outcome: "succeeded",
    category: null,
    recovery: null,
    operationId: "9b0b0d18-4f58-4873-a5f1-10e911de32c0",
    eventId: event?.eventId ?? null,
    event,
    resultReferences: [],
    missingFields: []
  };
}

function statusQuery(
  data: CalendarStatus | undefined = readyStatus,
  overrides: Record<string, unknown> = {}
) {
  return {
    isPending: false,
    isFetching: false,
    isError: false,
    error: null,
    data,
    refetch: vi.fn(),
    ...overrides
  };
}

function eventsQuery(data: { calendarId: string; events: CalendarEvent[] } | undefined) {
  return {
    isPending: false,
    isFetching: false,
    isError: false,
    error: null,
    data,
    refetch: vi.fn()
  };
}

function renderPage() {
  return renderRoute(<CalendarPage />, "/calendar");
}

function formFor(buttonName: string): HTMLFormElement {
  const form = screen.getByRole("button", { name: buttonName }).closest("form");
  if (!(form instanceof HTMLFormElement)) throw new Error(`Missing form for ${buttonName}`);
  return form;
}

async function waitEnabled(buttonName: string) {
  await waitFor(() => expect(screen.getByRole("button", { name: buttonName })).toBeEnabled());
}

afterEach(() => {
  cleanup();
  if (languageDescriptor) Object.defineProperty(navigator, "language", languageDescriptor);
  else Reflect.deleteProperty(navigator, "language");
});

describe("CalendarPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    queries.useSession.mockReturnValue({ isPending: false, data: { authenticated: true } });
    queries.useCalendarStatus.mockReturnValue(statusQuery());
    queries.useCalendarEvents.mockReturnValue(eventsQuery({ calendarId: "calendar-1", events: [sampleEvent] }));
    queries.useLogout.mockReturnValue({ isPending: false, mutateAsync: vi.fn(async () => undefined) });
    api.recoverCalendar.mockImplementation(async (calendarId: string) => ({
      ...readyStatus,
      appCalendarId: calendarId
    }));
    api.createCalendarEvent.mockResolvedValue(operationResult());
    api.rescheduleCalendarEvent.mockResolvedValue(operationResult(sampleEvent));
    api.updateCalendarEventNote.mockResolvedValue(operationResult(sampleEvent));
    api.updateCalendarEventReminders.mockResolvedValue(operationResult(sampleEvent));
    api.cancelCalendarEvent.mockResolvedValue(operationResult(null));
  });

  it("shows loading and retryable status failures", () => {
    queries.useCalendarStatus.mockReturnValue(statusQuery(undefined, { isPending: true }));
    renderPage();
    expect(screen.getByRole("status")).toHaveTextContent("Loading your Calendar…");
    cleanup();

    const refetch = vi.fn();
    queries.useCalendarStatus.mockReturnValue(statusQuery(undefined, {
      isError: true,
      error: new AppError("calendar.provider_unavailable", "Calendar is unavailable right now.", 503),
      refetch
    }));
    renderPage();
    expect(screen.getByText("We couldn’t load your Calendar.")).toBeInTheDocument();
    expect(screen.getByText("Calendar is unavailable right now. Please try again later.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(refetch).toHaveBeenCalledTimes(1);
  });

  it("uses ordinary Google reconnect and recovers the exact calendar id", async () => {
    queries.useCalendarStatus.mockReturnValue(statusQuery({
      ...readyStatus,
      state: "disconnected",
      calendarGranted: false,
      appCalendarId: null,
      recoveryAction: "reconnect_google"
    }));
    renderPage();
    expect(screen.getByRole("link", { name: "Reconnect with Google" }))
      .toHaveAttribute("href", "/api/auth/google/start");
    cleanup();

    queries.useCalendarStatus.mockReturnValue(statusQuery({
      ...readyStatus,
      state: "ambiguous",
      appCalendarId: null,
      recoveryAction: "recover_calendar_id"
    }));
    renderPage();
    fireEvent.change(screen.getByLabelText("Google Calendar ID"), { target: { value: "  cal-exact  " } });
    fireEvent.click(screen.getByRole("button", { name: "Recover calendar" }));
    await waitFor(() => expect(api.recoverCalendar).toHaveBeenCalledWith("cal-exact"));
  });

  it("reads live events and sends create, reschedule, note, reminder and cancel commands", async () => {
    renderPage();

    expect(screen.getByText("Owner review")).toBeInTheDocument();
    expect(screen.getByText("Google Calendar default")).toBeInTheDocument();

    const createForm = formFor("Create event");
    fireEvent.change(within(createForm).getByLabelText("Title"), { target: { value: "Follow up" } });
    fireEvent.change(within(createForm).getByLabelText("Start"), { target: { value: "2026-12-29T09:30" } });
    fireEvent.change(within(createForm).getByLabelText("End"), { target: { value: "2026-12-29T10:00" } });
    fireEvent.change(within(createForm).getByLabelText("Time zone"), { target: { value: "Europe/Paris" } });
    fireEvent.change(within(createForm).getByLabelText("Note"), { target: { value: "Bring the draft" } });
    fireEvent.change(within(createForm).getByLabelText(/Reminder minutes before start/), { target: { value: "20" } });
    fireEvent.submit(createForm);

    await waitFor(() => expect(api.createCalendarEvent).toHaveBeenCalledWith({
      commandId: expect.any(String),
      summary: "Follow up",
      startDateTime: "2026-12-29T09:30",
      endDateTime: "2026-12-29T10:00",
      timeZone: "Europe/Paris",
      note: "Bring the draft",
      reminderMinutes: 20
    }));

    const manageDetails = screen.getByText("Manage event").closest("details");
    if (!manageDetails) throw new Error("Missing event management disclosure");
    manageDetails.open = true;
    await waitEnabled("Save new time");
    const rescheduleForm = formFor("Save new time");
    fireEvent.change(within(rescheduleForm).getByLabelText("New start"), { target: { value: "2026-12-30T10:00" } });
    fireEvent.change(within(rescheduleForm).getByLabelText("New end"), { target: { value: "2026-12-30T11:00" } });
    fireEvent.change(within(rescheduleForm).getByLabelText("Time zone"), { target: { value: "Europe/Paris" } });
    fireEvent.submit(rescheduleForm);

    await waitFor(() => expect(api.rescheduleCalendarEvent).toHaveBeenCalledWith("event-1", {
      commandId: expect.any(String),
      startDateTime: "2026-12-30T10:00",
      endDateTime: "2026-12-30T11:00",
      timeZone: "Europe/Paris"
    }));

    await waitEnabled("Save note");
    fireEvent.change(screen.getByLabelText("Update note"), { target: { value: "Updated note" } });
    fireEvent.click(screen.getByRole("button", { name: "Save note" }));
    await waitFor(() => expect(api.updateCalendarEventNote)
      .toHaveBeenCalledWith("event-1", expect.any(String), "Updated note"));

    await waitEnabled("Set reminder");
    fireEvent.change(screen.getByLabelText("Event reminder"), { target: { value: "15" } });
    fireEvent.click(screen.getByRole("button", { name: "Set reminder" }));
    await waitFor(() => expect(api.updateCalendarEventReminders)
      .toHaveBeenCalledWith("event-1", expect.any(String), 15));

    await waitEnabled("Cancel event");
    fireEvent.click(screen.getByRole("button", { name: "Cancel event" }));
    await waitFor(() => expect(api.cancelCalendarEvent)
      .toHaveBeenCalledWith("event-1", expect.any(String)));
  });

  it("shows an inline reminder validation error without creating an event", async () => {
    renderPage();
    const createForm = formFor("Create event");
    fireEvent.change(within(createForm).getByLabelText(/Reminder minutes before start/), {
      target: { value: "1.5" }
    });
    fireEvent.submit(createForm);

    expect(await screen.findByRole("alert"))
      .toHaveTextContent("Enter a whole number of minutes or leave the reminder blank.");
    expect(api.createCalendarEvent).not.toHaveBeenCalled();
  });

  it("uses the English LTR UI when the browser language is Persian", () => {
    Object.defineProperty(navigator, "language", { configurable: true, value: "fa-IR" });
    renderPage();
    expect(screen.getByRole("heading", { name: "Calendar" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Calendar" }).closest('[dir="ltr"]')).not.toBeNull();
    expect(screen.getByText("Live events")).toBeInTheDocument();
  });
});
