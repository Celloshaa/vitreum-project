using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Vitreum.Admin;

public sealed partial class CalendarService
{
    private static readonly Regex DateTimeOffsetSuffix =
        new(@"(?:[zZ]|[+-]\d{2}:?\d{2})$", RegexOptions.Compiled);

    public async Task<CalendarEventListDto> ListEventsAsync(
        CalendarActor actor,
        string? timeMin,
        string? timeMax,
        CancellationToken cancellationToken = default)
    {
        var open = await OpenCalendarAsync(actor, cancellationToken);
        if (open.Failure is not null)
        {
            throw new CalendarAccessException(
                open.Failure.Outcome,
                open.Failure.Recovery ?? CalendarRecoveryActions.Retry);
        }

        if (open.Actor is not { IsOwner: true })
        {
            throw new CalendarAccessException(
                CalendarOutcomes.AwaitingAuthorization,
                CalendarRecoveryActions.OwnerFollowUp);
        }

        try
        {
            var events = await google.ListEventsAsync(
                open.Access!.AccessToken!,
                open.Access.CalendarId!,
                NormalizeOptionalText(timeMin),
                NormalizeOptionalText(timeMax),
                maxResults: null,
                cancellationToken);
            return new CalendarEventListDto(
                open.Access.CalendarId!,
                events.Select(item => MapEvent(item, open.Access.CalendarId!)).ToArray());
        }
        catch (CalendarHttpException exception)
        {
            LogCalendarFailure(logger, actor.TenantId, ClassifyProviderFailure(exception), null);
            throw new CalendarAccessException(
                exception.IsAuthorization ? CalendarOutcomes.AwaitingAuthorization : CalendarOutcomes.Failed,
                exception.IsAuthorization
                    ? CalendarRecoveryActions.ReconnectGoogle
                    : exception.IsRateLimited || exception.IsTransient
                        ? CalendarRecoveryActions.Retry
                        : CalendarRecoveryActions.Retry);
        }
    }

    public async Task<CalendarOperationResultDto> GetEventAsync(
        CalendarActor actor,
        string? eventId,
        CancellationToken cancellationToken = default)
    {
        var normalizedEventId = NormalizeOptionalText(eventId);
        if (normalizedEventId is null)
        {
            return AwaitingInput("event");
        }

        var open = await OpenCalendarAsync(actor, cancellationToken);
        if (open.Failure is not null)
        {
            return open.Failure;
        }

        if (!await IsExternalEventAuthorizedAsync(open.Actor!, normalizedEventId, cancellationToken))
        {
            return OperationFailure(
                CalendarOutcomes.AwaitingAuthorization,
                "unauthorized",
                CalendarRecoveryActions.OwnerFollowUp);
        }

        var read = await ReadEventAsync(open.Access!, normalizedEventId, cancellationToken);
        if (read.Failure is not null)
        {
            return read.Failure;
        }

        if (read.Event is null)
        {
            return AwaitingInput("event");
        }

        return new CalendarOperationResultDto(
            CalendarOutcomes.Succeeded,
            null,
            null,
            null,
            normalizedEventId,
            MapEvent(read.Event, open.Access!.CalendarId!),
            []);
    }

    public async Task<CalendarOperationResultDto> CreateEventAsync(
        CalendarActor actor,
        CreateCalendarEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var missingFields = new List<string>();
        var summary = NormalizeOptionalText(request.Summary);
        if (summary is null)
        {
            missingFields.Add("title");
        }

        if (request.ClearReminders == true &&
            request.ReminderMinutes is not null ||
            request.ReminderMinutes is < 0)
        {
            return OperationFailure(CalendarOutcomes.Failed, "invalid_input", CalendarRecoveryActions.Retry);
        }

        var timingValid = TryNormalizeTiming(
            request.StartDateTime,
            request.StartDate,
            request.EndDateTime,
            request.EndDate,
            request.DurationMinutes,
            request.TimeZone,
            out var start,
            out var end,
            out var timingMissing);
        if (!timingValid)
        {
            missingFields.AddRange(timingMissing);
        }

        if (missingFields.Count > 0 || start is null || end is null || summary is null)
        {
            return AwaitingInput(missingFields.Distinct(StringComparer.Ordinal).ToArray());
        }

        var open = await OpenCalendarAsync(actor, cancellationToken);
        if (open.Failure is not null)
        {
            return open.Failure;
        }

        var resolved = open.Actor!;
        var access = open.Access!;
        var reminderSpecified = request.ClearReminders == true || request.ReminderMinutes is not null;
        var command = new CalendarCreateEventCommand(
            access.CalendarId!,
            summary,
            NormalizeOptionalText(request.Note),
            start,
            end,
            reminderSpecified,
            request.ClearReminders == true,
            request.ReminderMinutes);
        var commandJson = JsonSerializer.Serialize(command, CalendarJson.Options);
        var existing = await FindActorOperationAsync(resolved, cancellationToken);
        if (existing is not null)
        {
            return await ResumeCreateAsync(resolved, access, existing, command, commandJson, cancellationToken);
        }

        var operationId = resolved.CommandId ?? Guid.NewGuid();
        var eventId = operationId.ToString("N");
        var reserved = await ReserveActorOperationAsync(
            resolved,
            CalendarOperationKinds.CreateEvent,
            commandJson,
            access.CalendarId!,
            eventId,
            expectedETag: null,
            parentOperationId: null,
            operation => JsonEquals(operation.AuthorizedCommand, commandJson),
            cancellationToken);
        if (reserved.IntentConflict)
        {
            return ConflictResult(reserved.Operation!, CalendarRecoveryActions.Retry);
        }

        if (!reserved.Inserted)
        {
            return await ResumeCreateAsync(resolved, access, reserved.Operation!, command, commandJson, cancellationToken);
        }

        return await ExecuteCreateAttemptAsync(
            resolved,
            access,
            reserved.Operation!,
            command,
            eventId,
            reconcileFirst: false,
            cancellationToken);
    }

    private async Task<CalendarOperationResultDto> ResumeCreateAsync(
        ResolvedCalendarActor actor,
        CalendarAccess access,
        CalendarOperation existing,
        CalendarCreateEventCommand command,
        string commandJson,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(existing.Kind, CalendarOperationKinds.CreateEvent, StringComparison.Ordinal) ||
            !JsonEquals(existing.AuthorizedCommand, commandJson))
        {
            return ConflictResult(existing, CalendarRecoveryActions.Retry);
        }

        var eventId = existing.EventId ?? existing.Id.ToString("N");
        switch (existing.State)
        {
            case CalendarOperationStates.Succeeded:
            {
                var read = await ReadEventAsync(access, eventId, cancellationToken);
                var mapped = read.Event is null ? null : MapEvent(read.Event, access.CalendarId!);
                return SucceededResult(existing, eventId, mapped);
            }
            case CalendarOperationStates.Conflict:
                return ConflictResult(existing, CalendarRecoveryActions.Retry);
            default:
                return await ExecuteCreateAttemptAsync(
                    actor,
                    access,
                    existing,
                    command,
                    eventId,
                    reconcileFirst: true,
                    cancellationToken);
        }
    }

    private async Task<CalendarOperationResultDto> ExecuteCreateAttemptAsync(
        ResolvedCalendarActor actor,
        CalendarAccess access,
        CalendarOperation operation,
        CalendarCreateEventCommand command,
        string eventId,
        bool reconcileFirst,
        CancellationToken cancellationToken)
    {
        if (reconcileFirst)
        {
            var read = await ReadEventAsync(access, eventId, cancellationToken);
            if (read.Failure is not null)
            {
                if (read.Failure.Outcome == CalendarOutcomes.Ambiguous)
                {
                    await SetOperationStateAsync(
                        actor.TenantId,
                        operation.Id,
                        CalendarOperationStates.Ambiguous,
                        cancellationToken);
                }

                return WithOperation(read.Failure, operation.Id, eventId);
            }

            if (read.Event is not null)
            {
                if (EventMatchesCreate(read.Event, command))
                {
                    await SetOperationStateAsync(
                        actor.TenantId,
                        operation.Id,
                        CalendarOperationStates.Succeeded,
                        cancellationToken);
                    return SucceededResult(
                        operation,
                        eventId,
                        MapEvent(read.Event, access.CalendarId!),
                        access.SetupFailed);
                }

                await SetOperationStateAsync(
                    actor.TenantId,
                    operation.Id,
                    CalendarOperationStates.Conflict,
                    cancellationToken);
                return ConflictResult(operation, CalendarRecoveryActions.Retry);
            }
        }

        try
        {
            var appended = await google.InsertEventAsync(
                access.AccessToken!,
                access.CalendarId!,
                BuildCreateBody(eventId, command),
                cancellationToken);
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return SucceededResult(
                operation,
                eventId,
                MapEvent(appended, access.CalendarId!),
                access.SetupFailed);
        }
        catch (CalendarHttpException exception)
        {
            return await HandleCreateProviderFailureAsync(
                actor,
                access,
                operation,
                command,
                eventId,
                exception,
                allowReconcile: true,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCalendarFailure(
                logger,
                actor.TenantId,
                exception is HttpRequestException ? "provider_failure" : "internal",
                null);
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Ambiguous,
                cancellationToken);
            return await ReconcileCreateAfterUnknownAsync(
                actor,
                access,
                operation,
                command,
                eventId,
                cancellationToken);
        }
    }

    private async Task<CalendarOperationResultDto> HandleCreateProviderFailureAsync(
        ResolvedCalendarActor actor,
        CalendarAccess access,
        CalendarOperation operation,
        CalendarCreateEventCommand command,
        string eventId,
        CalendarHttpException exception,
        bool allowReconcile,
        CancellationToken cancellationToken)
    {
        LogCalendarFailure(logger, actor.TenantId, ClassifyProviderFailure(exception), null);
        if (exception.StatusCode == 409)
        {
            var read = await ReadEventAsync(access, eventId, cancellationToken);
            if (read.Failure is not null)
            {
                await SetOperationStateAsync(
                    actor.TenantId,
                    operation.Id,
                    CalendarOperationStates.Ambiguous,
                    cancellationToken);
                return WithOperation(
                    readerFailure(read.Failure, CalendarOutcomes.Ambiguous),
                    operation.Id,
                    eventId);
            }

            if (read.Event is not null && EventMatchesCreate(read.Event, command))
            {
                await SetOperationStateAsync(
                    actor.TenantId,
                    operation.Id,
                    CalendarOperationStates.Succeeded,
                    cancellationToken);
                return SucceededResult(
                    operation,
                    eventId,
                    MapEvent(read.Event, access.CalendarId!),
                    access.SetupFailed);
            }

            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Conflict,
                cancellationToken);
            return ConflictResult(operation, CalendarRecoveryActions.Retry);
        }

        if (exception.IsAuthorization)
        {
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Failed,
                cancellationToken);
            return OperationFailure(
                CalendarOutcomes.AwaitingAuthorization,
                "unauthorized",
                CalendarRecoveryActions.ReconnectGoogle,
                operation.Id,
                eventId);
        }

        if (exception.IsNotAvailable)
        {
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Failed,
                cancellationToken);
            return OperationFailure(
                CalendarOutcomes.AwaitingAuthorization,
                "unauthorized",
                CalendarRecoveryActions.RecoverCalendarId,
                operation.Id,
                eventId);
        }

        if (exception.StatusCode == 400)
        {
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Failed,
                cancellationToken);
            return OperationFailure(
                CalendarOutcomes.Failed,
                "invalid_input",
                CalendarRecoveryActions.Retry,
                operation.Id,
                eventId);
        }

        if (exception.IsRateLimited)
        {
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Failed,
                cancellationToken);
            return OperationFailure(
                CalendarOutcomes.Failed,
                "rate_limited",
                CalendarRecoveryActions.Retry,
                operation.Id,
                eventId);
        }

        if (exception.IsTransient || exception.StatusCode == 408)
        {
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Ambiguous,
                cancellationToken);
            return allowReconcile
                ? await ReconcileCreateAfterUnknownAsync(
                    actor,
                    access,
                    operation,
                    command,
                    eventId,
                    cancellationToken)
                : OperationFailure(
                    CalendarOutcomes.Ambiguous,
                    "provider_failure",
                    CalendarRecoveryActions.Retry,
                    operation.Id,
                    eventId);
        }

        await SetOperationStateAsync(
            actor.TenantId,
            operation.Id,
            CalendarOperationStates.Failed,
            cancellationToken);
        return OperationFailure(
            CalendarOutcomes.Failed,
            "provider_failure",
            CalendarRecoveryActions.Retry,
            operation.Id,
            eventId);
    }

    private async Task<CalendarOperationResultDto> ReconcileCreateAfterUnknownAsync(
        ResolvedCalendarActor actor,
        CalendarAccess access,
        CalendarOperation operation,
        CalendarCreateEventCommand command,
        string eventId,
        CancellationToken cancellationToken)
    {
        var read = await ReadEventAsync(access, eventId, cancellationToken);
        if (read.Failure is not null)
        {
            return WithOperation(
                readerFailure(read.Failure, CalendarOutcomes.Ambiguous),
                operation.Id,
                eventId);
        }

        if (read.Event is not null)
        {
            if (EventMatchesCreate(read.Event, command))
            {
                await SetOperationStateAsync(
                    actor.TenantId,
                    operation.Id,
                    CalendarOperationStates.Succeeded,
                    cancellationToken);
                return SucceededResult(
                    operation,
                    eventId,
                    MapEvent(read.Event, access.CalendarId!),
                    access.SetupFailed);
            }

            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Conflict,
                cancellationToken);
            return ConflictResult(operation, CalendarRecoveryActions.Retry);
        }

        try
        {
            var appended = await google.InsertEventAsync(
                access.AccessToken!,
                access.CalendarId!,
                BuildCreateBody(eventId, command),
                cancellationToken);
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return SucceededResult(
                operation,
                eventId,
                MapEvent(appended, access.CalendarId!),
                access.SetupFailed);
        }
        catch (CalendarHttpException exception)
        {
            return await HandleCreateProviderFailureAsync(
                actor,
                access,
                operation,
                command,
                eventId,
                exception,
                allowReconcile: false,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCalendarFailure(
                logger,
                actor.TenantId,
                exception is HttpRequestException ? "provider_failure" : "internal",
                null);
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Ambiguous,
                cancellationToken);
            return OperationFailure(
                CalendarOutcomes.Ambiguous,
                "provider_failure",
                CalendarRecoveryActions.Retry,
                operation.Id,
                eventId);
        }
    }

    private async Task<(ResolvedCalendarActor? Actor, CalendarAccess? Access, CalendarOperationResultDto? Failure)>
        OpenCalendarAsync(CalendarActor request, CancellationToken cancellationToken)
    {
        try
        {
            var actor = await ResolveActorAsync(request, cancellationToken);
            var access = await EnsureCalendarAccessAsync(actor, cancellationToken);
            if (!access.Usable)
            {
                return (
                    actor,
                    access,
                    access.Failure ?? OperationFailure(
                        CalendarOutcomes.Failed,
                        "provider_failure",
                        CalendarRecoveryActions.Retry));
            }

            return (actor, access, null);
        }
        catch (CalendarScopeException)
        {
            return (
                null,
                null,
                OperationFailure(
                    CalendarOutcomes.AwaitingAuthorization,
                    "unauthorized",
                    CalendarRecoveryActions.OwnerFollowUp));
        }
    }

    private sealed record EventRead(GoogleCalendarEvent? Event, CalendarOperationResultDto? Failure);

    private async Task<EventRead> ReadEventAsync(
        CalendarAccess access,
        string eventId,
        CancellationToken cancellationToken)
    {
        try
        {
            var found = await google.GetEventAsync(
                access.AccessToken!,
                access.CalendarId!,
                eventId,
                cancellationToken);
            return new EventRead(found, null);
        }
        catch (CalendarHttpException exception) when (exception.IsAuthorization)
        {
            LogCalendarFailure(logger, Guid.Empty, "unauthorized", null);
            return new EventRead(null, AuthorizationRequired());
        }
        catch (CalendarHttpException exception) when (exception.IsRateLimited)
        {
            return new EventRead(
                null,
                OperationFailure(CalendarOutcomes.Failed, "rate_limited", CalendarRecoveryActions.Retry));
        }
        catch (CalendarHttpException exception) when (exception.IsTransient || exception.StatusCode == 408)
        {
            return new EventRead(
                null,
                OperationFailure(CalendarOutcomes.Ambiguous, "provider_failure", CalendarRecoveryActions.Retry));
        }
        catch (CalendarHttpException)
        {
            return new EventRead(
                null,
                OperationFailure(CalendarOutcomes.Failed, "provider_failure", CalendarRecoveryActions.Retry));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new EventRead(
                null,
                OperationFailure(CalendarOutcomes.Ambiguous, "provider_failure", CalendarRecoveryActions.Retry));
        }
    }

    private async Task<CalendarOperation?> FindActorOperationAsync(
        ResolvedCalendarActor actor,
        CancellationToken cancellationToken) =>
        await ReadAsync(actor.TenantId, async (db, token) =>
        {
            if (actor.SourceTurnId is Guid turnId && actor.StepIndex is int stepIndex)
            {
                return await db.CalendarOperations.AsNoTracking().SingleOrDefaultAsync(
                    item =>
                        item.TenantId == actor.TenantId &&
                        item.OwnerUserId == actor.OwnerUserId &&
                        item.SourceTurnId == turnId &&
                        item.StepIndex == stepIndex,
                    token);
            }

            if (actor.CommandId is Guid commandId)
            {
                return await db.CalendarOperations.AsNoTracking().SingleOrDefaultAsync(
                    item =>
                        item.TenantId == actor.TenantId &&
                        item.OwnerUserId == actor.OwnerUserId &&
                        item.Id == commandId,
                    token);
            }

            return null;
        }, cancellationToken);

    private async Task<(CalendarOperation? Operation, bool Inserted, bool IntentConflict)>
        ReserveActorOperationAsync(
            ResolvedCalendarActor actor,
            string kind,
            string authorizedCommand,
            string calendarId,
            string? eventId,
            string? expectedETag,
            Guid? parentOperationId,
            Func<CalendarOperation, bool> intentMatches,
            CancellationToken cancellationToken) =>
        await WriteAsync(actor.TenantId, async (db, token) =>
        {
            var id = actor.CommandId ?? Guid.NewGuid();
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "VitreumCalendarOperations"
                    ("Id","TenantId","OwnerUserId","SourceTurnId","StepIndex","Kind","AuthorizedCommand","CalendarId","EventId","ExpectedETag","State","ParentOperationId","OriginConversationId","OriginMessageId")
                VALUES
                    ({id},{actor.TenantId},{actor.OwnerUserId},{actor.SourceTurnId},{actor.StepIndex},{kind},CAST({authorizedCommand} AS jsonb),{calendarId},{eventId},{expectedETag},'pending',{parentOperationId},{actor.ConversationId},{actor.MessageId})
                ON CONFLICT DO NOTHING
                """, token);
            CalendarOperation? operation;
            if (actor.SourceTurnId is Guid turnId && actor.StepIndex is int stepIndex)
            {
                operation = await db.CalendarOperations.SingleOrDefaultAsync(
                    item =>
                        item.TenantId == actor.TenantId &&
                        item.OwnerUserId == actor.OwnerUserId &&
                        item.SourceTurnId == turnId &&
                        item.StepIndex == stepIndex,
                    token);
            }
            else
            {
                operation = await db.CalendarOperations.SingleOrDefaultAsync(
                    item =>
                        item.TenantId == actor.TenantId &&
                        item.OwnerUserId == actor.OwnerUserId &&
                        item.Id == id,
                    token);
            }

            if (operation is null)
            {
                throw new InvalidOperationException("Calendar operation was not persisted.");
            }

            if (inserted > 0)
            {
                return (operation, true, false);
            }

            var matches = string.Equals(operation.Kind, kind, StringComparison.Ordinal) &&
                          intentMatches(operation);
            return ((CalendarOperation?)operation, false, !matches);
        }, cancellationToken);

    private static CalendarOperationResultDto SucceededResult(
        CalendarOperation operation,
        string? eventId,
        CalendarEventDto? calendarEvent,
        bool setupFailed = false) =>
        new(
            CalendarOutcomes.Succeeded,
            null,
            setupFailed ? CalendarRecoveryActions.EnableCalendarNotifications : null,
            operation.Id,
            eventId ?? operation.EventId,
            calendarEvent,
            [$"calendar:operation:{operation.Id:D}"]);

    private static CalendarOperationResultDto ConflictResult(
        CalendarOperation operation,
        string recovery) =>
        new(
            CalendarOutcomes.Conflict,
            "conflict",
            recovery,
            operation.Id,
            operation.EventId,
            null,
            [$"calendar:operation:{operation.Id:D}"]);

    private static CalendarOperationResultDto AwaitingInput(params string[] missingFields) =>
        new(
            CalendarOutcomes.AwaitingInput,
            null,
            null,
            null,
            null,
            null,
            [],
            missingFields);

    private static CalendarOperationResultDto WithOperation(
        CalendarOperationResultDto result,
        Guid operationId,
        string? eventId) =>
        result with
        {
            OperationId = operationId,
            EventId = eventId ?? result.EventId,
            ResultReferences = [$"calendar:operation:{operationId:D}"]
        };

    private static CalendarOperationResultDto readerFailure(
        CalendarOperationResultDto failure,
        string ambiguousOutcome) =>
        failure.Outcome == CalendarOutcomes.Ambiguous
            ? failure with { Outcome = ambiguousOutcome }
            : failure;

    private static bool TryNormalizeTiming(
        string? startDateTime,
        string? startDate,
        string? endDateTime,
        string? endDate,
        int? durationMinutes,
        string? timeZone,
        out CalendarEventDateTimeDto? start,
        out CalendarEventDateTimeDto? end,
        out List<string> missingFields)
    {
        start = null;
        end = null;
        missingFields = [];
        var normalizedTimeZone = NormalizeOptionalText(timeZone);
        if (normalizedTimeZone is not null && !IsValidTimeZone(normalizedTimeZone))
        {
            missingFields.Add("timeZone");
            return false;
        }

        var hasStartDate = !string.IsNullOrWhiteSpace(startDate);
        var hasStartDateTime = !string.IsNullOrWhiteSpace(startDateTime);
        if (hasStartDate && !hasStartDateTime)
        {
            DateOnly parsedStart = default;
            DateOnly parsedEnd = default;
            if (!DateOnly.TryParseExact(
                    startDate!.Trim(),
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out parsedStart))
            {
                missingFields.Add("start");
            }

            if (string.IsNullOrWhiteSpace(endDate))
            {
                missingFields.Add("end");
            }
            else if (!DateOnly.TryParseExact(
                         endDate.Trim(),
                         "yyyy-MM-dd",
                         CultureInfo.InvariantCulture,
                         DateTimeStyles.None,
                         out parsedEnd))
            {
                missingFields.Add("end");
            }
            else if (!missingFields.Contains("start") && parsedEnd <= parsedStart)
            {
                missingFields.Add("end");
            }

            if (missingFields.Count > 0)
            {
                return false;
            }

            start = new CalendarEventDateTimeDto(parsedStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), null, normalizedTimeZone);
            end = new CalendarEventDateTimeDto(parsedEnd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), null, normalizedTimeZone);
            return true;
        }

        if (!hasStartDateTime)
        {
            missingFields.Add("start");
            if (string.IsNullOrWhiteSpace(endDateTime) && durationMinutes is null && !hasStartDate)
            {
                missingFields.Add("end");
            }

            return false;
        }

        if (!TryParseEventDateTime(startDateTime!, normalizedTimeZone, out var startValue))
        {
            missingFields.Add(DateTimeOffsetSuffix.IsMatch(startDateTime!.Trim()) ? "start" : "timeZone");
            return false;
        }

        var startInstant = DateTimeOffset.Parse(
            startValue.DateTime!,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);
        CalendarEventDateTimeDto endValue;
        if (!string.IsNullOrWhiteSpace(endDateTime))
        {
            if (!TryParseEventDateTime(endDateTime, normalizedTimeZone, out endValue))
            {
                missingFields.Add(DateTimeOffsetSuffix.IsMatch(endDateTime.Trim()) ? "end" : "timeZone");
                return false;
            }

            var endInstant = DateTimeOffset.Parse(
                endValue.DateTime!,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind);
            if (endInstant <= startInstant)
            {
                missingFields.Add("end");
                return false;
            }
        }
        else if (durationMinutes is int minutes)
        {
            if (minutes <= 0)
            {
                missingFields.Add("end");
                return false;
            }

            endValue = new CalendarEventDateTimeDto(
                null,
                startInstant.AddMinutes(minutes).ToString("O", CultureInfo.InvariantCulture),
                startValue.TimeZone ?? normalizedTimeZone);
        }
        else
        {
            missingFields.Add("end");
            return false;
        }

        start = startValue;
        end = endValue;
        return true;
    }

    private static bool TryParseEventDateTime(
        string value,
        string? defaultTimeZone,
        out CalendarEventDateTimeDto result)
    {
        var trimmed = value.Trim();
        if (DateTimeOffsetSuffix.IsMatch(trimmed) &&
            DateTimeOffset.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var instant))
        {
            result = new CalendarEventDateTimeDto(
                null,
                instant.ToString("O", CultureInfo.InvariantCulture),
                defaultTimeZone);
            return true;
        }

        if (string.IsNullOrWhiteSpace(defaultTimeZone) ||
            !DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local) ||
            !TryFindTimeZone(defaultTimeZone, out var zone))
        {
            result = new CalendarEventDateTimeDto(null, null, null);
            return false;
        }

        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        var offset = zone.GetUtcOffset(unspecified);
        var withOffset = new DateTimeOffset(unspecified, offset);
        result = new CalendarEventDateTimeDto(
            null,
            withOffset.ToString("O", CultureInfo.InvariantCulture),
            defaultTimeZone);
        return true;
    }

    private static bool IsValidTimeZone(string timeZone) =>
        TryFindTimeZone(timeZone, out _);

    private static bool TryFindTimeZone(string timeZone, out TimeZoneInfo zone)
    {
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            zone = TimeZoneInfo.Utc;
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            zone = TimeZoneInfo.Utc;
            return false;
        }
    }

    private static JsonObject BuildCreateBody(string eventId, CalendarCreateEventCommand command)
    {
        var body = new JsonObject
        {
            ["id"] = eventId,
            ["summary"] = command.Summary,
            ["start"] = BuildEventDateTimeNode(command.Start),
            ["end"] = BuildEventDateTimeNode(command.End)
        };
        if (!string.IsNullOrWhiteSpace(command.Description))
        {
            body["description"] = command.Description;
        }

        if (command.ReminderSpecified)
        {
            body["reminders"] = BuildRemindersNode(command.ClearReminders, command.PopupMinutes);
        }

        return body;
    }

    private static JsonObject BuildEventDateTimeNode(CalendarEventDateTimeDto value)
    {
        var node = new JsonObject();
        if (!string.IsNullOrWhiteSpace(value.Date))
        {
            node["date"] = value.Date;
        }
        else
        {
            node["dateTime"] = value.DateTime;
        }

        if (!string.IsNullOrWhiteSpace(value.TimeZone))
        {
            node["timeZone"] = value.TimeZone;
        }

        return node;
    }

    private static JsonObject BuildRemindersNode(bool clear, int? popupMinutes)
    {
        var overrides = new JsonArray();
        if (!clear && popupMinutes is int minutes)
        {
            overrides.Add(new JsonObject
            {
                ["method"] = "popup",
                ["minutes"] = minutes
            });
        }

        return new JsonObject
        {
            ["useDefault"] = false,
            ["overrides"] = overrides
        };
    }

    private static CalendarEventDto MapEvent(GoogleCalendarEvent item, string calendarId) =>
        new(
            item.Id,
            calendarId,
            item.Summary ?? string.Empty,
            item.Description,
            new CalendarEventDateTimeDto(item.Start?.Date, item.Start?.DateTime, item.Start?.TimeZone),
            new CalendarEventDateTimeDto(item.End?.Date, item.End?.DateTime, item.End?.TimeZone),
            item.Reminders is null
                ? null
                : new CalendarEventRemindersDto(
                    item.Reminders.UseDefault,
                    item.Reminders.Overrides
                        .Select(reminder => new CalendarEventReminderDto(reminder.Method, reminder.Minutes))
                        .ToArray()));

    private static bool EventMatchesCreate(GoogleCalendarEvent live, CalendarCreateEventCommand command)
    {
        if (!string.Equals(live.Summary ?? string.Empty, command.Summary, StringComparison.Ordinal))
        {
            return false;
        }

        if (!string.Equals(
                NormalizeOptionalText(live.Description),
                NormalizeOptionalText(command.Description),
                StringComparison.Ordinal))
        {
            return false;
        }

        if (!DateTimeMatches(live.Start, command.Start) || !DateTimeMatches(live.End, command.End))
        {
            return false;
        }

        if (!command.ReminderSpecified)
        {
            return true;
        }

        if (live.Reminders is not { UseDefault: false })
        {
            return false;
        }

        if (command.ClearReminders)
        {
            return live.Reminders.Overrides.Count == 0;
        }

        return live.Reminders.Overrides.Any(
            reminder => reminder.Method == "popup" && reminder.Minutes == command.PopupMinutes);
    }

    private static bool DateTimeMatches(GoogleEventDateTime? live, CalendarEventDateTimeDto expected)
    {
        if (!string.IsNullOrWhiteSpace(expected.Date))
        {
            return string.Equals(live?.Date, expected.Date, StringComparison.Ordinal);
        }

        if (string.IsNullOrWhiteSpace(live?.DateTime) || string.IsNullOrWhiteSpace(expected.DateTime))
        {
            return false;
        }

        return DateTimeOffset.TryParse(
                   live.DateTime,
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.RoundtripKind,
                   out var liveInstant) &&
               DateTimeOffset.TryParse(
                   expected.DateTime,
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.RoundtripKind,
                   out var expectedInstant) &&
               liveInstant.UtcDateTime == expectedInstant.UtcDateTime;
    }

    private static bool JsonEquals(string? left, string? right)
    {
        if (left is null || right is null)
        {
            return string.Equals(left, right, StringComparison.Ordinal);
        }

        try
        {
            return JsonNode.DeepEquals(JsonNode.Parse(left), JsonNode.Parse(right));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? NormalizeOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
