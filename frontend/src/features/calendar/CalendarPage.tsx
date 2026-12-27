import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Chip } from "@heroui/react";
import { useRef, useState, type FormEvent } from "react";

import {
  calendarQueryKey,
  cancelCalendarEvent,
  createCalendarEvent,
  recoverCalendar,
  rescheduleCalendarEvent,
  updateCalendarEventNote,
  updateCalendarEventReminders,
  type CalendarEvent,
  type CalendarEventDateTime,
  type CalendarOperationResult,
  type CreateCalendarEventInput
} from "@/api/calendar";
import { getErrorMessage } from "@/api/errors";
import {
  calendarEventsQueryKey,
  useCalendarEvents,
  useCalendarStatus,
  useSession
} from "@/api/queries";
import { signedInGate } from "@/features/session/routeState";
import { readSessionState } from "@/features/session/sessionState";
import { ActionButton } from "@/shared/ActionButton";
import { LoadingIndicator, LoadingScreen } from "@/shared/LoadingState";
import { ProductShell } from "@/shared/ProductShell";
import { SurfaceCard } from "@/shared/SurfaceCard";
import { TextField } from "@/shared/TextField";

import {
  getCalendarStrings,
  readCalendarLocale,
  type CalendarStrings
} from "./calendarStrings";

type EventAction =
  | {
      kind: "reschedule";
      eventId: string;
      startDateTime: string;
      endDateTime: string;
      timeZone: string;
    }
  | { kind: "note"; eventId: string; note: string }
  | { kind: "reminders"; eventId: string; popupMinutes: number | null }
  | { kind: "cancel"; eventId: string };

function browserTimeZone() {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone ?? "";
  } catch {
    return "";
  }
}

function formatEventDateTime(locale: string, value: CalendarEventDateTime) {
  if (value.date) return value.date;
  if (!value.dateTime) return "";
  const instant = new Date(value.dateTime);
  if (Number.isNaN(instant.getTime())) return value.dateTime;
  try {
    return new Intl.DateTimeFormat(locale === "fa" ? "fa-IR" : "en-US", {
      dateStyle: "medium",
      timeStyle: "short",
      ...(value.timeZone ? { timeZone: value.timeZone } : {})
    }).format(instant);
  } catch {
    return value.dateTime;
  }
}

function reminderLabel(event: CalendarEvent, strings: CalendarStrings) {
  const reminders = event.reminders;
  if (!reminders) return strings.remindersDefault;
  if (reminders.overrides.length > 0) {
    return reminders.overrides
      .map((item) => strings.minutesBefore.replace("{minutes}", String(item.minutes)))
      .join("، ");
  }
  if (reminders.useDefault === true) return strings.remindersDefault;
  return strings.noReminders;
}

function outcomeText(result: CalendarOperationResult, strings: CalendarStrings) {
  if (result.outcome === "succeeded") return null;
  const known = strings.outcomes[result.outcome as keyof CalendarStrings["outcomes"]];
  const base = known ?? strings.outcomes.failed;
  if (result.missingFields.length === 0) return base;
  return `${base} ${strings.missingFields.replace("{fields}", result.missingFields.join(", "))}`;
}

function statusCopy(state: string, strings: CalendarStrings) {
  switch (state) {
    case "ready":
      return { title: strings.ready, help: strings.eventsHelp, color: "success" as const };
    case "setup_failed":
      return { title: strings.setupFailed, help: strings.setupHelp, color: "warning" as const };
    case "disconnected":
    case "needs_reconnect":
      return { title: strings.disconnected, help: strings.disconnectedHelp, color: "warning" as const };
    case "provisioning":
      return { title: strings.recovery, help: strings.provisioningHelp, color: "warning" as const };
    default:
      return { title: strings.recovery, help: strings.recoveryHelp, color: "danger" as const };
  }
}

function CalendarEventCard({
  event,
  locale,
  strings,
  busy,
  onAction
}: {
  event: CalendarEvent;
  locale: string;
  strings: CalendarStrings;
  busy: boolean;
  onAction: (action: EventAction, fingerprint: string) => void;
}) {
  const [start, setStart] = useState("");
  const [end, setEnd] = useState("");
  const [timeZone, setTimeZone] = useState(browserTimeZone());
  const [note, setNote] = useState(event.description ?? "");
  const [reminder, setReminder] = useState("");
  const [localError, setLocalError] = useState<string | null>(null);

  function submitReschedule(formEvent: FormEvent<HTMLFormElement>) {
    formEvent.preventDefault();
    onAction(
      {
        kind: "reschedule",
        eventId: event.eventId,
        startDateTime: start,
        endDateTime: end,
        timeZone: timeZone.trim()
      },
      JSON.stringify(["reschedule", event.eventId, start, end, timeZone.trim()])
    );
  }

  function submitReminder(formEvent: FormEvent<HTMLFormElement>) {
    formEvent.preventDefault();
    const trimmed = reminder.trim();
    const minutes = Number(trimmed);
    if (!trimmed || !Number.isInteger(minutes) || minutes < 0) {
      setLocalError(strings.invalidReminder);
      return;
    }
    setLocalError(null);
    onAction(
      { kind: "reminders", eventId: event.eventId, popupMinutes: minutes },
      JSON.stringify(["reminders", event.eventId, minutes])
    );
  }

  return (
    <article className="vitreum-inset rounded-2xl p-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <h3 className="text-base font-semibold">{event.summary}</h3>
          <p className="mt-1 text-sm text-foreground/70">
            {formatEventDateTime(locale, event.start)} — {formatEventDateTime(locale, event.end)}
          </p>
        </div>
      </div>
      {event.description ? (
        <p className="mt-3 text-sm leading-6 text-foreground/75">{event.description}</p>
      ) : null}
      <p className="mt-2 text-xs text-foreground/55">{reminderLabel(event, strings)}</p>
      <details className="mt-3">
        <summary className="cursor-pointer text-sm font-medium text-accent">{strings.manage}</summary>
        <div className="mt-4 space-y-5">
          {localError ? <p className="text-sm text-danger" role="alert">{localError}</p> : null}
          <form className="space-y-3" onSubmit={submitReschedule}>
            <p className="text-sm font-medium">{strings.rescheduleTitle}</p>
            <div className="grid gap-3 sm:grid-cols-2">
              <label className="block text-xs text-foreground/65">
                {strings.newStart}
                <TextField
                  className="mt-1 w-full"
                  disabled={busy}
                  onChange={(change) => setStart(change.target.value)}
                  required
                  type="datetime-local"
                  value={start}
                />
              </label>
              <label className="block text-xs text-foreground/65">
                {strings.newEnd}
                <TextField
                  className="mt-1 w-full"
                  disabled={busy}
                  onChange={(change) => setEnd(change.target.value)}
                  required
                  type="datetime-local"
                  value={end}
                />
              </label>
            </div>
            <label className="block text-xs text-foreground/65">
              {strings.timeZoneLabel}
              <TextField
                className="mt-1 w-full"
                disabled={busy}
                onChange={(change) => setTimeZone(change.target.value)}
                required
                value={timeZone}
              />
            </label>
            <ActionButton disabled={busy} type="submit">{strings.saveTimes}</ActionButton>
          </form>
          <div className="space-y-2">
            <label className="block text-xs text-foreground/65">
              {strings.noteUpdate}
              <textarea
                className="vitreum-field mt-1 w-full"
                disabled={busy}
                onChange={(change) => setNote(change.target.value)}
                rows={2}
                value={note}
              />
            </label>
            <ActionButton
              disabled={busy}
              onClick={() => onAction(
                { kind: "note", eventId: event.eventId, note },
                JSON.stringify(["note", event.eventId, note])
              )}
              quiet
            >
              {strings.updateNote}
            </ActionButton>
          </div>
          <form className="space-y-3" onSubmit={submitReminder}>
            <label className="block text-xs text-foreground/65">
              {strings.reminderUpdate}
              <TextField
                className="mt-1 w-full"
                disabled={busy}
                min={0}
                onChange={(change) => setReminder(change.target.value)}
                step={1}
                type="number"
                value={reminder}
              />
            </label>
            <div className="flex flex-wrap gap-2">
              <ActionButton disabled={busy} type="submit">{strings.setReminder}</ActionButton>
              <ActionButton
                disabled={busy}
                onClick={() => onAction(
                  { kind: "reminders", eventId: event.eventId, popupMinutes: null },
                  JSON.stringify(["reminders", event.eventId, null])
                )}
                quiet
              >
                {strings.clearReminders}
              </ActionButton>
            </div>
          </form>
          <ActionButton
            disabled={busy}
            onClick={() => onAction(
              { kind: "cancel", eventId: event.eventId },
              JSON.stringify(["cancel", event.eventId])
            )}
            quiet
          >
            {strings.cancelEvent}
          </ActionButton>
        </div>
      </details>
    </article>
  );
}

export default function CalendarPage() {
  const session = useSession();
  const sessionState = readSessionState(session);
  const locale = readCalendarLocale();
  const strings = getCalendarStrings(locale);
  const signedIn = sessionState === "signed_in";
  const status = useCalendarStatus(signedIn);
  const eventsAllowed = status.data?.state === "ready" || status.data?.state === "setup_failed";
  const events = useCalendarEvents(signedIn && eventsAllowed);
  const queryClient = useQueryClient();
  const [localError, setLocalError] = useState<unknown>(null);
  const [operationMessage, setOperationMessage] = useState<string | null>(null);
  const [recoverId, setRecoverId] = useState("");
  const [title, setTitle] = useState("");
  const [start, setStart] = useState("");
  const [end, setEnd] = useState("");
  const [timeZone, setTimeZone] = useState(browserTimeZone());
  const [note, setNote] = useState("");
  const [reminder, setReminder] = useState("");
  const [clearReminders, setClearReminders] = useState(false);
  const commandAttempts = useRef(new Map<string, { fingerprint: string; id: string }>());
  const createAttempt = useRef<{ fingerprint: string; id: string } | null>(null);
  const [createFormError, setCreateFormError] = useState<string | null>(null);

  const recover = useMutation({
    mutationFn: recoverCalendar,
    onSuccess: (nextStatus) => {
      setLocalError(null);
      setOperationMessage(null);
      queryClient.setQueryData(calendarQueryKey, nextStatus);
      void queryClient.invalidateQueries({ queryKey: calendarEventsQueryKey });
    },
    onError: (error) => setLocalError(error)
  });

  const create = useMutation({
    mutationFn: createCalendarEvent,
    onSuccess: (result) => {
      setLocalError(null);
      if (result.outcome === "succeeded") {
        createAttempt.current = null;
        setCreateFormError(null);
        setTitle("");
        setStart("");
        setEnd("");
        setNote("");
        setReminder("");
        setClearReminders(false);
        setOperationMessage(strings.actionSucceeded);
        void queryClient.invalidateQueries({ queryKey: calendarEventsQueryKey });
        return;
      }
      if (result.outcome === "conflict") createAttempt.current = null;
      setOperationMessage(outcomeText(result, strings));
    },
    onError: (error) => setLocalError(error)
  });

  const eventCommand = useMutation({
    mutationFn: async ({
      action,
      commandId
    }: {
      action: EventAction;
      commandId: string;
    }) => {
      switch (action.kind) {
        case "reschedule":
          return rescheduleCalendarEvent(action.eventId, {
            commandId,
            startDateTime: action.startDateTime,
            endDateTime: action.endDateTime,
            timeZone: action.timeZone
          });
        case "note":
          return updateCalendarEventNote(action.eventId, commandId, action.note);
        case "reminders":
          return updateCalendarEventReminders(action.eventId, commandId, action.popupMinutes);
        case "cancel":
          return cancelCalendarEvent(action.eventId, commandId);
      }
    },
    onSuccess: (result, variables) => {
      setLocalError(null);
      const key = `${variables.action.kind}:${variables.action.eventId}`;
      if (result.outcome === "succeeded") {
        commandAttempts.current.delete(key);
        setOperationMessage(strings.actionSucceeded);
        void queryClient.invalidateQueries({ queryKey: calendarEventsQueryKey });
        return;
      }
      if (result.outcome === "conflict") commandAttempts.current.delete(key);
      setOperationMessage(outcomeText(result, strings));
    },
    onError: (error) => setLocalError(error)
  });

  const gate = signedInGate(sessionState);
  if (gate) return gate;
  if (sessionState === "loading") return <LoadingScreen />;

  function submitRecover(formEvent: FormEvent<HTMLFormElement>) {
    formEvent.preventDefault();
    const calendarId = recoverId.trim();
    if (!calendarId) return;
    recover.mutate(calendarId);
  }

  function submitCreate(formEvent: FormEvent<HTMLFormElement>) {
    formEvent.preventDefault();
    const trimmedReminder = reminder.trim();
    const reminderMinutes = trimmedReminder ? Number(trimmedReminder) : undefined;
    if (trimmedReminder && (!Number.isInteger(reminderMinutes) || (reminderMinutes ?? -1) < 0)) {
      setCreateFormError(strings.invalidReminder);
      setOperationMessage(strings.invalidReminder);
      return;
    }
    setCreateFormError(null);
    const fingerprint = JSON.stringify([
      title,
      start,
      end,
      timeZone.trim(),
      note,
      reminderMinutes ?? null,
      clearReminders
    ]);
    const commandId = createAttempt.current?.fingerprint === fingerprint
      ? createAttempt.current.id
      : crypto.randomUUID();
    createAttempt.current = { fingerprint, id: commandId };
    const input: CreateCalendarEventInput = {
      commandId,
      summary: title,
      startDateTime: start,
      endDateTime: end,
      timeZone: timeZone.trim(),
      ...(note !== "" ? { note } : {}),
      ...(reminderMinutes !== undefined ? { reminderMinutes } : {}),
      ...(clearReminders ? { clearReminders: true } : {})
    };
    create.mutate(input);
  }

  function runEventAction(action: EventAction, fingerprint: string) {
    const key = `${action.kind}:${action.eventId}`;
    const previous = commandAttempts.current.get(key);
    const commandId = previous?.fingerprint === fingerprint
      ? previous.id
      : crypto.randomUUID();
    commandAttempts.current.set(key, { fingerprint, id: commandId });
    eventCommand.mutate({ action, commandId });
  }

  const statusData = status.data;
  const appCalendarId = statusData?.appCalendarId ?? null;
  const copy = statusData ? statusCopy(statusData.state, strings) : null;
  const actionBusy = create.isPending || eventCommand.isPending || recover.isPending;
  const displayedError = localError ?? status.error ?? events.error;

  return (
    <ProductShell>
      <div className="mx-auto max-w-2xl space-y-6" dir={locale === "fa" ? "rtl" : "ltr"}>
        <header className="flex items-center justify-between gap-4">
          <div>
            <p className="text-sm font-semibold tracking-[0.18em] text-accent">VITREUM</p>
            <h1 className="mt-2 text-3xl font-semibold tracking-tight">{strings.title}</h1>
          </div>
          <ActionButton
            disabled={status.isFetching}
            onClick={() => void status.refetch()}
            quiet
          >
            {strings.refresh}
          </ActionButton>
        </header>

        {displayedError ? (
          <p className="text-sm text-danger" role="alert">
            {getErrorMessage(
              displayedError,
              displayedError === status.error ? strings.statusError : strings.genericError
            )}
          </p>
        ) : null}
        {operationMessage ? (
          <p className="vitreum-inset rounded-2xl p-4 text-sm leading-6" role="status">
            {operationMessage}
          </p>
        ) : null}

        {status.isPending ? (
          <div className="vitreum-inset flex justify-center rounded-2xl p-8" role="status">
            <LoadingIndicator message={strings.loading} />
          </div>
        ) : status.isError ? (
          <SurfaceCard>
            <SurfaceCard.Content className="space-y-4 text-center">
              <p className="text-sm text-foreground/70">{strings.statusError}</p>
              <ActionButton onClick={() => void status.refetch()}>{strings.retry}</ActionButton>
            </SurfaceCard.Content>
          </SurfaceCard>
        ) : statusData && copy ? (
          <SurfaceCard>
            <SurfaceCard.Header>
              <div className="w-full space-y-3 text-center">
                <div className="flex justify-center">
                  <Chip color={copy.color} variant="soft">{copy.title}</Chip>
                </div>
                <SurfaceCard.Title className="text-2xl">{copy.title}</SurfaceCard.Title>
                <SurfaceCard.Description className="mx-auto mt-2 max-w-lg leading-6">
                  {copy.help}
                </SurfaceCard.Description>
              </div>
            </SurfaceCard.Header>
            <SurfaceCard.Content className="space-y-4">
              {statusData.appCalendarId ? (
                <div className="vitreum-inset rounded-2xl p-4">
                  <p className="text-sm text-foreground/60">{strings.calendarId}</p>
                  <p className="mt-1 break-all text-sm font-medium">{statusData.appCalendarId}</p>
                </div>
              ) : null}

              {statusData.recoveryAction === "reconnect_google" ? (
                <a
                  className="inline-flex rounded-xl border border-white/20 bg-white px-4 py-2.5 text-sm font-medium text-black transition hover:bg-white/90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-accent/40"
                  href="/api/auth/google/start"
                >
                  {strings.reconnect}
                </a>
              ) : null}

              {statusData.recoveryAction === "enable_calendar_notifications" &&
                appCalendarId ? (
                  <ActionButton
                    disabled={recover.isPending}
                    onClick={() => recover.mutate(appCalendarId)}
                  >
                    {recover.isPending ? strings.loading : strings.retrySetup}
                  </ActionButton>
                ) : null}

              {statusData.recoveryAction === "retry" ? (
                <ActionButton
                  disabled={status.isFetching}
                  onClick={() => void status.refetch()}
                >
                  {strings.retry}
                </ActionButton>
              ) : null}

              {(statusData.recoveryAction === "recover_calendar_id" ||
                (statusData.recoveryAction === "enable_calendar_notifications" &&
                  !statusData.appCalendarId)) ? (
                <form className="space-y-3" onSubmit={submitRecover}>
                  <label className="block text-sm">
                    {strings.recoverLabel}
                    <TextField
                      className="mt-1 w-full"
                      disabled={recover.isPending}
                      onChange={(change) => setRecoverId(change.target.value)}
                      required
                      value={recoverId}
                    />
                  </label>
                  {statusData.state === "provisioning" ? (
                    <ActionButton
                      disabled={status.isFetching}
                      onClick={() => void status.refetch()}
                      quiet
                    >
                      {strings.retrySetup}
                    </ActionButton>
                  ) : null}
                  <ActionButton
                    disabled={recover.isPending || !recoverId.trim()}
                    type="submit"
                  >
                    {recover.isPending ? strings.loading : strings.recoverSubmit}
                  </ActionButton>
                </form>
              ) : null}
            </SurfaceCard.Content>
          </SurfaceCard>
        ) : null}

        {eventsAllowed ? (
          <>
            <SurfaceCard>
              <SurfaceCard.Header>
                <div className="space-y-2">
                  <SurfaceCard.Title className="text-xl">{strings.eventsTitle}</SurfaceCard.Title>
                  <SurfaceCard.Description className="leading-6">
                    {strings.eventsHelp}
                  </SurfaceCard.Description>
                </div>
              </SurfaceCard.Header>
              <SurfaceCard.Content className="space-y-3">
                {events.isPending ? (
                  <div className="flex justify-center py-4" role="status">
                    <LoadingIndicator message={strings.eventsLoading} />
                  </div>
                ) : events.isError ? (
                  <div className="space-y-3 text-center">
                    <p className="text-sm text-danger" role="alert">{strings.eventLoadError}</p>
                    <ActionButton onClick={() => void events.refetch()}>{strings.retry}</ActionButton>
                  </div>
                ) : (events.data?.events.length ?? 0) === 0 ? (
                  <p className="text-sm text-foreground/65">{strings.noEvents}</p>
                ) : (
                  events.data?.events.map((event) => (
                    <CalendarEventCard
                      busy={actionBusy}
                      event={event}
                      key={event.eventId}
                      locale={locale}
                      onAction={runEventAction}
                      strings={strings}
                    />
                  ))
                )}
              </SurfaceCard.Content>
            </SurfaceCard>

            <SurfaceCard>
              <SurfaceCard.Header>
                <SurfaceCard.Title className="text-xl">{strings.createTitle}</SurfaceCard.Title>
              </SurfaceCard.Header>
              <SurfaceCard.Content>
                <form className="space-y-4" onSubmit={submitCreate}>
                  <label className="block text-sm">
                    {strings.titleLabel}
                    <TextField
                      className="mt-1 w-full"
                      disabled={actionBusy}
                      onChange={(change) => setTitle(change.target.value)}
                      required
                      value={title}
                    />
                  </label>
                  <div className="grid gap-4 sm:grid-cols-2">
                    <label className="block text-sm">
                      {strings.startLabel}
                      <TextField
                        className="mt-1 w-full"
                        disabled={actionBusy}
                        onChange={(change) => setStart(change.target.value)}
                        required
                        type="datetime-local"
                        value={start}
                      />
                    </label>
                    <label className="block text-sm">
                      {strings.endLabel}
                      <TextField
                        className="mt-1 w-full"
                        disabled={actionBusy}
                        onChange={(change) => setEnd(change.target.value)}
                        required
                        type="datetime-local"
                        value={end}
                      />
                    </label>
                  </div>
                  <label className="block text-sm">
                    {strings.timeZoneLabel}
                    <TextField
                      className="mt-1 w-full"
                      disabled={actionBusy}
                      onChange={(change) => setTimeZone(change.target.value)}
                      required
                      value={timeZone}
                    />
                  </label>
                  <label className="block text-sm">
                    {strings.noteLabel}
                    <textarea
                      className="vitreum-field mt-1 w-full"
                      disabled={actionBusy}
                      onChange={(change) => setNote(change.target.value)}
                      rows={2}
                      value={note}
                    />
                  </label>
                  <label className="block text-sm">
                    {strings.reminderLabel}
                    <TextField
                      className="mt-1 w-full"
                      disabled={actionBusy || clearReminders}
                      min={0}
                      onChange={(change) => setReminder(change.target.value)}
                      step={1}
                      type="number"
                      value={reminder}
                    />
                  </label>
                  <label className="flex items-center gap-2 text-sm">
                    <input
                      checked={clearReminders}
                      disabled={actionBusy}
                      onChange={(change) => {
                        setClearReminders(change.target.checked);
                        if (change.target.checked) setReminder("");
                      }}
                      type="checkbox"
                    />
                    {strings.clearRemindersLabel}
                  </label>
                  {createFormError ? (
                    <p className="text-sm text-danger" role="alert">{createFormError}</p>
                  ) : null}
                  <ActionButton disabled={actionBusy} type="submit">
                    {create.isPending ? strings.creating : strings.createSubmit}
                  </ActionButton>
                </form>
              </SurfaceCard.Content>
            </SurfaceCard>
          </>
        ) : null}
      </div>
    </ProductShell>
  );
}
