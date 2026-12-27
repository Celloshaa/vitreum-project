using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;

namespace Vitreum.Admin;

public sealed partial class CalendarService
{
    private static readonly string[] ReadOnlyEventFields =
    [
        "etag",
        "id",
        "status",
        "kind",
        "htmlLink",
        "created",
        "updated",
        "creator",
        "organizer",
        "iCalUID",
        "sequence",
        "hangoutLink",
        "originalStartTime",
        "recurringEventId"
    ];

    public async Task<CalendarOperationResultDto> RescheduleEventAsync(
        CalendarActor actor,
        string? eventId,
        RescheduleCalendarEventRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEventId = NormalizeOptionalText(eventId);
        var missing = new List<string>();
        if (normalizedEventId is null)
        {
            missing.Add("event");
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
            missing.AddRange(timingMissing);
        }

        if (missing.Count > 0 || normalizedEventId is null || start is null || end is null)
        {
            return AwaitingInput(missing.Distinct(StringComparer.Ordinal).ToArray());
        }

        var open = await OpenEventOperationAsync(actor, normalizedEventId, cancellationToken);
        if (open.Failure is not null)
        {
            return open.Failure;
        }

        var resolved = open.Actor!;
        var access = open.Access!;
        var requested = new CalendarRescheduleEventCommand(
            access.CalendarId!,
            normalizedEventId,
            string.Empty,
            start,
            end);
        bool IntentMatches(CalendarOperation operation)
        {
            var stored = Deserialize<CalendarRescheduleEventCommand>(operation.AuthorizedCommand);
            return stored is not null &&
                   string.Equals(stored.CalendarId, requested.CalendarId, StringComparison.Ordinal) &&
                   string.Equals(stored.EventId, requested.EventId, StringComparison.Ordinal) &&
                   stored.Start == requested.Start &&
                   stored.End == requested.End;
        }

        var transform = new CalendarUpdateTransform(
            CalendarOperationKinds.RescheduleEvent,
            live => DateTimeMatches(live.Start, start) && DateTimeMatches(live.End, end),
            body =>
            {
                body["start"] = BuildEventDateTimeNode(start);
                body["end"] = BuildEventDateTimeNode(end);
            });
        var existing = await FindActorOperationAsync(resolved, cancellationToken);
        return await ResumeOrExecuteUpdateAsync(
            resolved,
            access,
            existing,
            normalizedEventId,
            IntentMatches,
            etag => JsonSerializer.Serialize(requested with { ExpectedETag = etag }, CalendarJson.Options),
            transform,
            cancellationToken);
    }

    public async Task<CalendarOperationResultDto> UpdateEventNoteAsync(
        CalendarActor actor,
        string? eventId,
        UpdateCalendarEventNoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEventId = NormalizeOptionalText(eventId);
        if (normalizedEventId is null)
        {
            return AwaitingInput("event");
        }

        var open = await OpenEventOperationAsync(actor, normalizedEventId, cancellationToken);
        if (open.Failure is not null)
        {
            return open.Failure;
        }

        var resolved = open.Actor!;
        var access = open.Access!;
        var description = NormalizeOptionalText(request.Note);
        var requested = new CalendarUpdateNoteCommand(
            access.CalendarId!,
            normalizedEventId,
            string.Empty,
            description);
        bool IntentMatches(CalendarOperation operation)
        {
            var stored = Deserialize<CalendarUpdateNoteCommand>(operation.AuthorizedCommand);
            return stored is not null &&
                   string.Equals(stored.CalendarId, requested.CalendarId, StringComparison.Ordinal) &&
                   string.Equals(stored.EventId, requested.EventId, StringComparison.Ordinal) &&
                   string.Equals(stored.Description, requested.Description, StringComparison.Ordinal);
        }

        var transform = new CalendarUpdateTransform(
            CalendarOperationKinds.UpdateEventNote,
            live => string.Equals(
                NormalizeOptionalText(live.Description),
                description,
                StringComparison.Ordinal),
            body =>
            {
                if (description is null)
                {
                    body.Remove("description");
                }
                else
                {
                    body["description"] = description;
                }
            });
        var existing = await FindActorOperationAsync(resolved, cancellationToken);
        return await ResumeOrExecuteUpdateAsync(
            resolved,
            access,
            existing,
            normalizedEventId,
            IntentMatches,
            etag => JsonSerializer.Serialize(requested with { ExpectedETag = etag }, CalendarJson.Options),
            transform,
            cancellationToken);
    }

    public Task<CalendarOperationResultDto> UpdateEventRemindersAsync(
        CalendarActor actor,
        string? eventId,
        UpdateCalendarEventRemindersRequest request,
        CancellationToken cancellationToken = default) =>
        ExecuteReminderUpdateAsync(
            actor,
            eventId,
            request.CommandId,
            request.PopupMinutes is null,
            request.PopupMinutes,
            cancellationToken);

    public Task<CalendarOperationResultDto> ClearEventRemindersAsync(
        CalendarActor actor,
        string? eventId,
        Guid? commandId,
        CancellationToken cancellationToken = default) =>
        ExecuteReminderUpdateAsync(actor, eventId, commandId, clear: true, popupMinutes: null, cancellationToken);

    private async Task<CalendarOperationResultDto> ExecuteReminderUpdateAsync(
        CalendarActor actor,
        string? eventId,
        Guid? commandId,
        bool clear,
        int? popupMinutes,
        CancellationToken cancellationToken)
    {
        var normalizedEventId = NormalizeOptionalText(eventId);
        if (normalizedEventId is null)
        {
            return AwaitingInput("event");
        }

        if (!clear && (popupMinutes is null || popupMinutes < 0))
        {
            return OperationFailure(CalendarOutcomes.Failed, "invalid_input", CalendarRecoveryActions.Retry);
        }

        var open = await OpenEventOperationAsync(
            actor with { CommandId = commandId ?? actor.CommandId },
            normalizedEventId,
            cancellationToken);
        if (open.Failure is not null)
        {
            return open.Failure;
        }

        var resolved = open.Actor!;
        var access = open.Access!;
        var requested = new CalendarUpdateRemindersCommand(
            access.CalendarId!,
            normalizedEventId,
            string.Empty,
            clear,
            clear ? null : popupMinutes);
        bool IntentMatches(CalendarOperation operation)
        {
            var stored = Deserialize<CalendarUpdateRemindersCommand>(operation.AuthorizedCommand);
            return stored is not null &&
                   string.Equals(stored.CalendarId, requested.CalendarId, StringComparison.Ordinal) &&
                   string.Equals(stored.EventId, requested.EventId, StringComparison.Ordinal) &&
                   stored.Clear == requested.Clear &&
                   stored.PopupMinutes == requested.PopupMinutes;
        }

        var kind = clear
            ? CalendarOperationKinds.ClearEventReminders
            : CalendarOperationKinds.UpdateEventReminders;
        var transform = new CalendarUpdateTransform(
            kind,
            live => RemindersMatch(live.Reminders, clear, popupMinutes),
            body => body["reminders"] = BuildRemindersNode(clear, popupMinutes));
        var existing = await FindActorOperationAsync(resolved, cancellationToken);
        return await ResumeOrExecuteUpdateAsync(
            resolved,
            access,
            existing,
            normalizedEventId,
            IntentMatches,
            etag => JsonSerializer.Serialize(requested with { ExpectedETag = etag }, CalendarJson.Options),
            transform,
            cancellationToken);
    }

    public async Task<CalendarOperationResultDto> CancelEventAsync(
        CalendarActor actor,
        string? eventId,
        Guid? commandId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedEventId = NormalizeOptionalText(eventId);
        if (normalizedEventId is null)
        {
            return AwaitingInput("event");
        }

        var open = await OpenEventOperationAsync(
            actor with { CommandId = commandId ?? actor.CommandId },
            normalizedEventId,
            cancellationToken);
        if (open.Failure is not null)
        {
            return open.Failure;
        }

        var resolved = open.Actor!;
        var access = open.Access!;
        var existing = await FindActorOperationAsync(resolved, cancellationToken);
        if (existing is not null)
        {
            var stored = Deserialize<CalendarCancelEventCommand>(existing.AuthorizedCommand);
            var matches = string.Equals(existing.Kind, CalendarOperationKinds.CancelEvent, StringComparison.Ordinal) &&
                          stored is not null &&
                          string.Equals(stored.CalendarId, access.CalendarId, StringComparison.Ordinal) &&
                          string.Equals(stored.EventId, normalizedEventId, StringComparison.Ordinal);
            return matches
                ? await ReconcileCancelExistingAsync(resolved.TenantId, access, existing, cancellationToken)
                : ConflictResult(existing, CalendarRecoveryActions.Retry);
        }

        var read = await ReadEventAsync(access, normalizedEventId, cancellationToken);
        if (read.Failure is not null)
        {
            return read.Failure;
        }

        if (read.Event is null)
        {
            return await ReserveResolvedCancelAsync(
                resolved,
                access,
                normalizedEventId,
                expectedETag: string.Empty,
                calendarId: access.CalendarId!,
                cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(read.Event.ETag))
        {
            return OperationFailure(CalendarOutcomes.Failed, "provider_failure", CalendarRecoveryActions.Retry);
        }

        var command = new CalendarCancelEventCommand(
            access.CalendarId!,
            normalizedEventId,
            read.Event.ETag);
        var commandJson = JsonSerializer.Serialize(command, CalendarJson.Options);
        bool IntentMatches(CalendarOperation operation)
        {
            var stored = Deserialize<CalendarCancelEventCommand>(operation.AuthorizedCommand);
            return stored is not null &&
                   string.Equals(stored.CalendarId, command.CalendarId, StringComparison.Ordinal) &&
                   string.Equals(stored.EventId, command.EventId, StringComparison.Ordinal);
        }

        var reserved = await ReserveActorOperationAsync(
            resolved,
            CalendarOperationKinds.CancelEvent,
            commandJson,
            access.CalendarId!,
            normalizedEventId,
            read.Event.ETag,
            parentOperationId: null,
            IntentMatches,
            cancellationToken);
        if (reserved.IntentConflict)
        {
            return ConflictResult(reserved.Operation!, CalendarRecoveryActions.Retry);
        }

        if (!reserved.Inserted)
        {
            return await ReconcileCancelExistingAsync(
                resolved.TenantId,
                access,
                reserved.Operation!,
                cancellationToken);
        }

        return await ExecuteFrozenCancelAsync(
            resolved.TenantId,
            access,
            reserved.Operation!.Id,
            normalizedEventId,
            read.Event.ETag,
            allowReconcile: true,
            cancellationToken);
    }

    public async Task<CalendarBulkCancelResultDto> CancelBulkAsync(
        CalendarActor actor,
        CancelBulkCalendarEventsRequest request,
        CancellationToken cancellationToken = default)
    {
        var open = await OpenCalendarAsync(actor with { CommandId = request.CommandId ?? actor.CommandId }, cancellationToken);
        if (open.Failure is not null)
        {
            return new CalendarBulkCancelResultDto(
                open.Failure.Outcome,
                open.Failure.OperationId,
                [],
                open.Failure.ResultReferences,
                open.Failure.MissingFields);
        }

        var resolved = open.Actor!;
        var access = open.Access!;
        if (!resolved.IsOwner)
        {
            return new CalendarBulkCancelResultDto(
                CalendarOutcomes.AwaitingAuthorization,
                null,
                [],
                [],
                ["owner_follow_up"]);
        }

        var explicitIds = request.EventIds?
            .Select(NormalizeOptionalText)
            .Where(id => id is not null)
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToArray() ?? [];
        var timeMin = NormalizeOptionalText(request.TimeMin);
        var timeMax = NormalizeOptionalText(request.TimeMax);
        var summaryContains = NormalizeOptionalText(request.SummaryContains);
        if (explicitIds.Length == 0 && timeMin is null && timeMax is null && summaryContains is null)
        {
            return new CalendarBulkCancelResultDto(
                CalendarOutcomes.AwaitingInput,
                null,
                [],
                [],
                ["eventIds"]);
        }

        var existing = await FindActorOperationAsync(resolved, cancellationToken);
        if (existing is not null)
        {
            var stored = Deserialize<CalendarBulkCancelCommand>(existing.AuthorizedCommand);
            var matches = string.Equals(existing.Kind, CalendarOperationKinds.CancelBulk, StringComparison.Ordinal) &&
                          stored is not null &&
                          BulkIntentMatches(stored, access.CalendarId!, explicitIds, timeMin, timeMax, summaryContains);
            return matches
                ? await ReplayBulkAsync(resolved, access, existing, cancellationToken)
                : new CalendarBulkCancelResultDto(
                    CalendarOutcomes.Conflict,
                    existing.Id,
                    [],
                    [$"calendar:operation:{existing.Id:D}"]);
        }

        var selected = new List<BulkSelection>();
        if (explicitIds.Length > 0)
        {
            foreach (var eventId in explicitIds)
            {
                var read = await ReadEventAsync(access, eventId, cancellationToken);
                if (read.Failure is not null)
                {
                    return new CalendarBulkCancelResultDto(
                        read.Failure.Outcome,
                        null,
                        [],
                        read.Failure.ResultReferences);
                }

                selected.Add(new BulkSelection(eventId, read.Event?.ETag, read.Event is null));
            }
        }
        else
        {
            IReadOnlyList<GoogleCalendarEvent> listed;
            try
            {
                listed = await google.ListEventsAsync(
                    access.AccessToken!,
                    access.CalendarId!,
                    timeMin,
                    timeMax,
                    maxResults: null,
                    cancellationToken);
            }
            catch (CalendarHttpException exception)
            {
                LogCalendarFailure(logger, resolved.TenantId, ClassifyProviderFailure(exception), null);
                return new CalendarBulkCancelResultDto(
                    exception.IsAuthorization
                        ? CalendarOutcomes.AwaitingAuthorization
                        : CalendarOutcomes.Failed,
                    null,
                    [],
                    []);
            }

            foreach (var item in listed)
            {
                if (summaryContains is not null &&
                    (item.Summary is null ||
                     !item.Summary.Contains(summaryContains, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(item.ETag))
                {
                    continue;
                }

                selected.Add(new BulkSelection(item.Id, item.ETag, false));
            }
        }

        var command = new CalendarBulkCancelCommand(
            access.CalendarId!,
            selected.Select(item => item.EventId).ToArray(),
            timeMin,
            timeMax,
            summaryContains);
        var commandJson = JsonSerializer.Serialize(command, CalendarJson.Options);
        bool IntentMatches(CalendarOperation operation) => JsonEquals(operation.AuthorizedCommand, commandJson);

        var parentId = resolved.CommandId ?? Guid.NewGuid();
        var reserved = await ReserveBulkOperationsAsync(
            resolved,
            parentId,
            commandJson,
            access.CalendarId!,
            selected,
            IntentMatches,
            cancellationToken);
        if (reserved.IntentConflict)
        {
            return new CalendarBulkCancelResultDto(
                CalendarOutcomes.Conflict,
                reserved.Parent.Id,
                [],
                [$"calendar:operation:{reserved.Parent.Id:D}"]);
        }

        if (!reserved.Inserted)
        {
            return await ReplayBulkAsync(resolved, access, reserved.Parent, cancellationToken);
        }

        if (selected.Count == 0)
        {
            await SetOperationStateAsync(
                resolved.TenantId,
                reserved.Parent.Id,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return new CalendarBulkCancelResultDto(
                CalendarOutcomes.NoOp,
                reserved.Parent.Id,
                [],
                [$"calendar:operation:{reserved.Parent.Id:D}"]);
        }

        var children = await ReadChildrenAsync(resolved.TenantId, reserved.Parent.Id, cancellationToken);
        var items = new List<CalendarBulkCancelItemDto>();
        foreach (var child in children)
        {
            var result = await ResumeChildCancelAsync(resolved.TenantId, access, child, cancellationToken);
            items.Add(new CalendarBulkCancelItemDto(
                child.EventId ?? string.Empty,
                result.Outcome,
                result.Category,
                child.Id));
        }

        return await CompleteBulkAsync(resolved.TenantId, reserved.Parent, items, cancellationToken);
    }

    private sealed record CalendarUpdateTransform(
        string Kind,
        Func<GoogleCalendarEvent, bool> MatchesLive,
        Action<JsonObject> ApplyToBody);

    private sealed record BulkSelection(string EventId, string? ETag, bool Absent);

    private sealed record BulkReservation(
        CalendarOperation Parent,
        bool Inserted,
        bool IntentConflict);

    private async Task<(ResolvedCalendarActor? Actor, CalendarAccess? Access, CalendarOperationResultDto? Failure)>
        OpenEventOperationAsync(
            CalendarActor request,
            string normalizedEventId,
            CancellationToken cancellationToken)
    {
        var open = await OpenCalendarAsync(request, cancellationToken);
        if (open.Failure is not null)
        {
            return open;
        }

        if (!await IsExternalEventAuthorizedAsync(open.Actor!, normalizedEventId, cancellationToken))
        {
            return (
                open.Actor,
                open.Access,
                OperationFailure(
                    CalendarOutcomes.AwaitingAuthorization,
                    "unauthorized",
                    CalendarRecoveryActions.OwnerFollowUp));
        }

        return open;
    }

    private async Task<CalendarOperationResultDto> ResumeOrExecuteUpdateAsync(
        ResolvedCalendarActor actor,
        CalendarAccess access,
        CalendarOperation? existing,
        string eventId,
        Func<CalendarOperation, bool> intentMatches,
        Func<string, string> buildCommandJson,
        CalendarUpdateTransform transform,
        CancellationToken cancellationToken)
    {
        if (existing is not null)
        {
            if (!string.Equals(existing.Kind, transform.Kind, StringComparison.Ordinal) ||
                !intentMatches(existing))
            {
                return ConflictResult(existing, CalendarRecoveryActions.Retry);
            }

            if (string.Equals(existing.State, CalendarOperationStates.Succeeded, StringComparison.Ordinal))
            {
                var live = await ReadEventAsync(access, eventId, cancellationToken);
                return SucceededResult(
                    existing,
                    eventId,
                    live.Event is null ? null : MapEvent(live.Event, access.CalendarId!));
            }

            if (string.Equals(existing.State, CalendarOperationStates.Conflict, StringComparison.Ordinal))
            {
                return ConflictResult(existing, CalendarRecoveryActions.Retry);
            }

            return await ReconcileUpdateExistingAsync(actor, access, existing, eventId, transform, cancellationToken);
        }

        var read = await ReadEventAsync(access, eventId, cancellationToken);
        if (read.Failure is not null)
        {
            return read.Failure;
        }

        if (read.Event is null)
        {
            return AwaitingInput("event");
        }

        if (string.IsNullOrWhiteSpace(read.Event.ETag))
        {
            return OperationFailure(CalendarOutcomes.Failed, "provider_failure", CalendarRecoveryActions.Retry);
        }

        var commandJson = buildCommandJson(read.Event.ETag);
        var reserved = await ReserveActorOperationAsync(
            actor,
            transform.Kind,
            commandJson,
            access.CalendarId!,
            eventId,
            read.Event.ETag,
            parentOperationId: null,
            operation => intentMatches(operation),
            cancellationToken);
        if (reserved.IntentConflict)
        {
            return ConflictResult(reserved.Operation!, CalendarRecoveryActions.Retry);
        }

        if (!reserved.Inserted)
        {
            return await ResumeOrExecuteUpdateAsync(
                actor,
                access,
                reserved.Operation!,
                eventId,
                intentMatches,
                buildCommandJson,
                transform,
                cancellationToken);
        }

        return await ExecuteConditionalUpdateAsync(
            actor.TenantId,
            access,
            reserved.Operation!,
            read.Event,
            transform,
            allowReconcile: true,
            cancellationToken);
    }

    private async Task<CalendarOperationResultDto> ReconcileUpdateExistingAsync(
        ResolvedCalendarActor actor,
        CalendarAccess access,
        CalendarOperation operation,
        string eventId,
        CalendarUpdateTransform transform,
        CancellationToken cancellationToken)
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

            return WithOperation(readerFailure(read.Failure, CalendarOutcomes.Ambiguous), operation.Id, eventId);
        }

        if (read.Event is null)
        {
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Failed,
                cancellationToken);
            return WithOperation(AwaitingInput("event"), operation.Id, eventId);
        }

        if (transform.MatchesLive(read.Event))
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

        if (!string.Equals(read.Event.ETag, operation.ExpectedETag, StringComparison.Ordinal))
        {
            await SetOperationStateAsync(
                actor.TenantId,
                operation.Id,
                CalendarOperationStates.Conflict,
                cancellationToken);
            return ConflictResult(operation, CalendarRecoveryActions.Retry);
        }

        return await ExecuteConditionalUpdateAsync(
            actor.TenantId,
            access,
            operation,
            read.Event,
            transform,
            allowReconcile: true,
            cancellationToken);
    }

    private async Task<CalendarOperationResultDto> ExecuteConditionalUpdateAsync(
        Guid tenantId,
        CalendarAccess access,
        CalendarOperation operation,
        GoogleCalendarEvent live,
        CalendarUpdateTransform transform,
        bool allowReconcile,
        CancellationToken cancellationToken)
    {
        var eventId = operation.EventId!;
        var body = BuildUpdatedBody(live, transform);
        try
        {
            var updated = await google.UpdateEventAsync(
                access.AccessToken!,
                access.CalendarId!,
                eventId,
                operation.ExpectedETag!,
                body,
                cancellationToken);
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return SucceededResult(
                operation,
                eventId,
                MapEvent(updated, access.CalendarId!),
                access.SetupFailed);
        }
        catch (CalendarHttpException exception) when (exception.IsConflict)
        {
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Conflict,
                cancellationToken);
            return ConflictResult(operation, CalendarRecoveryActions.Retry);
        }
        catch (CalendarHttpException exception) when (exception.IsNotAvailable)
        {
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Failed,
                cancellationToken);
            return WithOperation(AwaitingInput("event"), operation.Id, eventId);
        }
        catch (CalendarHttpException exception) when (exception.IsAuthorization)
        {
            await SetOperationStateAsync(
                tenantId,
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
        catch (CalendarHttpException exception) when (exception.IsRateLimited)
        {
            await SetOperationStateAsync(
                tenantId,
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
        catch (CalendarHttpException exception) when (exception.StatusCode == 400)
        {
            await SetOperationStateAsync(
                tenantId,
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
        catch (CalendarHttpException exception) when (exception.IsTransient || exception.StatusCode == 408)
        {
            LogCalendarFailure(logger, tenantId, "provider_failure", null);
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Ambiguous,
                cancellationToken);
            return allowReconcile
                ? await ReconcileUpdateAfterUnknownAsync(tenantId, access, operation, transform, cancellationToken)
                : OperationFailure(
                    CalendarOutcomes.Ambiguous,
                    "provider_failure",
                    CalendarRecoveryActions.Retry,
                    operation.Id,
                    eventId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCalendarFailure(
                logger,
                tenantId,
                exception is HttpRequestException ? "provider_failure" : "internal",
                null);
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Ambiguous,
                cancellationToken);
            return allowReconcile
                ? await ReconcileUpdateAfterUnknownAsync(tenantId, access, operation, transform, cancellationToken)
                : OperationFailure(
                    CalendarOutcomes.Ambiguous,
                    "provider_failure",
                    CalendarRecoveryActions.Retry,
                    operation.Id,
                    eventId);
        }
    }

    private async Task<CalendarOperationResultDto> ReconcileUpdateAfterUnknownAsync(
        Guid tenantId,
        CalendarAccess access,
        CalendarOperation operation,
        CalendarUpdateTransform transform,
        CancellationToken cancellationToken)
    {
        var eventId = operation.EventId!;
        var read = await ReadEventAsync(access, eventId, cancellationToken);
        if (read.Failure is not null)
        {
            return WithOperation(readerFailure(read.Failure, CalendarOutcomes.Ambiguous), operation.Id, eventId);
        }

        if (read.Event is null)
        {
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Failed,
                cancellationToken);
            return WithOperation(AwaitingInput("event"), operation.Id, eventId);
        }

        if (transform.MatchesLive(read.Event))
        {
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return SucceededResult(
                operation,
                eventId,
                MapEvent(read.Event, access.CalendarId!),
                access.SetupFailed);
        }

        if (!string.Equals(read.Event.ETag, operation.ExpectedETag, StringComparison.Ordinal))
        {
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Conflict,
                cancellationToken);
            return ConflictResult(operation, CalendarRecoveryActions.Retry);
        }

        return await ExecuteConditionalUpdateAsync(
            tenantId,
            access,
            operation,
            read.Event,
            transform,
            allowReconcile: false,
            cancellationToken);
    }

    private static JsonObject BuildUpdatedBody(
        GoogleCalendarEvent live,
        CalendarUpdateTransform transform)
    {
        var body = (JsonObject)live.Raw.DeepClone();
        foreach (var field in ReadOnlyEventFields)
        {
            body.Remove(field);
        }

        transform.ApplyToBody(body);
        return body;
    }

    private static bool RemindersMatch(
        GoogleEventReminders? live,
        bool clear,
        int? popupMinutes)
    {
        if (live is not { UseDefault: false })
        {
            return false;
        }

        return clear
            ? live.Overrides.Count == 0
            : live.Overrides.Any(reminder =>
                reminder.Method == "popup" && reminder.Minutes == popupMinutes);
    }

    private async Task<CalendarOperationResultDto> ReserveResolvedCancelAsync(
        ResolvedCalendarActor actor,
        CalendarAccess access,
        string eventId,
        string expectedETag,
        string calendarId,
        CancellationToken cancellationToken)
    {
        var command = new CalendarCancelEventCommand(calendarId, eventId, expectedETag);
        var commandJson = JsonSerializer.Serialize(command, CalendarJson.Options);
        var reserved = await ReserveActorOperationAsync(
            actor,
            CalendarOperationKinds.CancelEvent,
            commandJson,
            calendarId,
            eventId,
            expectedETag,
            parentOperationId: null,
            operation => JsonEquals(operation.AuthorizedCommand, commandJson),
            cancellationToken);
        if (reserved.IntentConflict)
        {
            return ConflictResult(reserved.Operation!, CalendarRecoveryActions.Retry);
        }

        if (!reserved.Inserted)
        {
            return await ReconcileCancelExistingAsync(
                actor.TenantId,
                access,
                reserved.Operation!,
                cancellationToken);
        }

        if (string.IsNullOrEmpty(expectedETag))
        {
            await SetOperationStateAsync(
                actor.TenantId,
                reserved.Operation!.Id,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return SucceededResult(reserved.Operation!, eventId, null, access.SetupFailed);
        }

        return await ExecuteFrozenCancelAsync(
            actor.TenantId,
            access,
            reserved.Operation!.Id,
            eventId,
            expectedETag,
            allowReconcile: true,
            cancellationToken);
    }

    private async Task<CalendarOperationResultDto> ReconcileCancelExistingAsync(
        Guid tenantId,
        CalendarAccess access,
        CalendarOperation operation,
        CancellationToken cancellationToken)
    {
        var eventId = operation.EventId!;
        if (string.Equals(operation.State, CalendarOperationStates.Succeeded, StringComparison.Ordinal))
        {
            return SucceededResult(operation, eventId, null, access.SetupFailed);
        }

        if (string.Equals(operation.State, CalendarOperationStates.Conflict, StringComparison.Ordinal))
        {
            return ConflictResult(operation, CalendarRecoveryActions.Retry);
        }

        var expectedETag = operation.ExpectedETag ?? string.Empty;
        if (expectedETag.Length == 0)
        {
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return SucceededResult(operation, eventId, null, access.SetupFailed);
        }

        var read = await ReadEventAsync(access, eventId, cancellationToken);
        if (read.Failure is not null)
        {
            if (read.Failure.Outcome == CalendarOutcomes.Ambiguous)
            {
                await SetOperationStateAsync(
                    tenantId,
                    operation.Id,
                    CalendarOperationStates.Ambiguous,
                    cancellationToken);
            }

            return WithOperation(readerFailure(read.Failure, CalendarOutcomes.Ambiguous), operation.Id, eventId);
        }

        if (read.Event is null)
        {
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return SucceededResult(operation, eventId, null, access.SetupFailed);
        }

        if (!string.Equals(read.Event.ETag, expectedETag, StringComparison.Ordinal))
        {
            await SetOperationStateAsync(
                tenantId,
                operation.Id,
                CalendarOperationStates.Conflict,
                cancellationToken);
            return ConflictResult(operation, CalendarRecoveryActions.Retry);
        }

        return await ExecuteFrozenCancelAsync(
            tenantId,
            access,
            operation.Id,
            eventId,
            expectedETag,
            allowReconcile: true,
            cancellationToken);
    }

    private async Task<CalendarOperationResultDto> ExecuteFrozenCancelAsync(
        Guid tenantId,
        CalendarAccess access,
        Guid operationId,
        string eventId,
        string expectedETag,
        bool allowReconcile,
        CancellationToken cancellationToken)
    {
        try
        {
            await google.DeleteEventAsync(
                access.AccessToken!,
                access.CalendarId!,
                eventId,
                expectedETag,
                cancellationToken);
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return new CalendarOperationResultDto(
                CalendarOutcomes.Succeeded,
                null,
                access.SetupFailed ? CalendarRecoveryActions.EnableCalendarNotifications : null,
                operationId,
                eventId,
                null,
                [$"calendar:operation:{operationId:D}"]);
        }
        catch (CalendarHttpException exception) when (exception.IsConflict)
        {
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Conflict,
                cancellationToken);
            return CancelConflict(operationId, eventId);
        }
        catch (CalendarHttpException exception) when (exception.IsNotAvailable)
        {
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return new CalendarOperationResultDto(
                CalendarOutcomes.Succeeded,
                null,
                access.SetupFailed ? CalendarRecoveryActions.EnableCalendarNotifications : null,
                operationId,
                eventId,
                null,
                [$"calendar:operation:{operationId:D}"]);
        }
        catch (CalendarHttpException exception) when (exception.IsAuthorization)
        {
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Failed,
                cancellationToken);
            return OperationFailure(
                CalendarOutcomes.AwaitingAuthorization,
                "unauthorized",
                CalendarRecoveryActions.ReconnectGoogle,
                operationId,
                eventId);
        }
        catch (CalendarHttpException exception) when (exception.IsRateLimited)
        {
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Failed,
                cancellationToken);
            return OperationFailure(
                CalendarOutcomes.Failed,
                "rate_limited",
                CalendarRecoveryActions.Retry,
                operationId,
                eventId);
        }
        catch (CalendarHttpException exception) when (exception.StatusCode == 400)
        {
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Failed,
                cancellationToken);
            return OperationFailure(
                CalendarOutcomes.Failed,
                "invalid_input",
                CalendarRecoveryActions.Retry,
                operationId,
                eventId);
        }
        catch (CalendarHttpException exception) when (exception.IsTransient || exception.StatusCode == 408)
        {
            LogCalendarFailure(logger, tenantId, "provider_failure", null);
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Ambiguous,
                cancellationToken);
            return allowReconcile
                ? await ReconcileFrozenCancelAfterUnknownAsync(
                    tenantId,
                    access,
                    operationId,
                    eventId,
                    expectedETag,
                    cancellationToken)
                : OperationFailure(
                    CalendarOutcomes.Ambiguous,
                    "provider_failure",
                    CalendarRecoveryActions.Retry,
                    operationId,
                    eventId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogCalendarFailure(
                logger,
                tenantId,
                exception is HttpRequestException ? "provider_failure" : "internal",
                null);
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Ambiguous,
                cancellationToken);
            return allowReconcile
                ? await ReconcileFrozenCancelAfterUnknownAsync(
                    tenantId,
                    access,
                    operationId,
                    eventId,
                    expectedETag,
                    cancellationToken)
                : OperationFailure(
                    CalendarOutcomes.Ambiguous,
                    "provider_failure",
                    CalendarRecoveryActions.Retry,
                    operationId,
                    eventId);
        }
    }

    private async Task<CalendarOperationResultDto> ReconcileFrozenCancelAfterUnknownAsync(
        Guid tenantId,
        CalendarAccess access,
        Guid operationId,
        string eventId,
        string expectedETag,
        CancellationToken cancellationToken)
    {
        var read = await ReadEventAsync(access, eventId, cancellationToken);
        if (read.Failure is not null)
        {
            return WithOperation(readerFailure(read.Failure, CalendarOutcomes.Ambiguous), operationId, eventId);
        }

        if (read.Event is null)
        {
            await SetOperationStateAsync(
                tenantId,
                operationId,
                CalendarOperationStates.Succeeded,
                cancellationToken);
            return new CalendarOperationResultDto(
                CalendarOutcomes.Succeeded,
                null,
                null,
                operationId,
                eventId,
                null,
                [$"calendar:operation:{operationId:D}"]);
        }

        if (!string.Equals(read.Event.ETag, expectedETag, StringComparison.Ordinal))
        {
            return CancelConflict(operationId, eventId);
        }

        return await ExecuteFrozenCancelAsync(
            tenantId,
            access,
            operationId,
            eventId,
            expectedETag,
            allowReconcile: false,
            cancellationToken);
    }

    private static CalendarOperationResultDto CancelConflict(Guid operationId, string eventId) =>
        new(
            CalendarOutcomes.Conflict,
            "conflict",
            CalendarRecoveryActions.Retry,
            operationId,
            eventId,
            null,
            [$"calendar:operation:{operationId:D}"]);

    private async Task<BulkReservation> ReserveBulkOperationsAsync(
        ResolvedCalendarActor actor,
        Guid parentId,
        string parentCommand,
        string calendarId,
        IReadOnlyList<BulkSelection> selected,
        Func<CalendarOperation, bool> intentMatches,
        CancellationToken cancellationToken) =>
        await WriteAsync(actor.TenantId, async (db, token) =>
        {
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "VitreumCalendarOperations"
                    ("Id","TenantId","OwnerUserId","SourceTurnId","StepIndex","Kind","AuthorizedCommand","CalendarId","EventId","ExpectedETag","State","ParentOperationId","OriginConversationId","OriginMessageId")
                VALUES
                    ({parentId},{actor.TenantId},{actor.OwnerUserId},{actor.SourceTurnId},{actor.StepIndex},{CalendarOperationKinds.CancelBulk},CAST({parentCommand} AS jsonb),{calendarId},NULL,NULL,'pending',NULL,{actor.ConversationId},{actor.MessageId})
                ON CONFLICT DO NOTHING
                """, token);
            CalendarOperation? parent;
            if (actor.SourceTurnId is Guid turnId && actor.StepIndex is int stepIndex)
            {
                parent = await db.CalendarOperations.SingleOrDefaultAsync(
                    item =>
                        item.TenantId == actor.TenantId &&
                        item.OwnerUserId == actor.OwnerUserId &&
                        item.SourceTurnId == turnId &&
                        item.StepIndex == stepIndex,
                    token);
            }
            else
            {
                parent = await db.CalendarOperations.SingleOrDefaultAsync(
                    item =>
                        item.TenantId == actor.TenantId &&
                        item.OwnerUserId == actor.OwnerUserId &&
                        item.Id == parentId,
                    token);
            }

            if (parent is null)
            {
                throw new InvalidOperationException("Bulk calendar operation was not persisted.");
            }

            if (inserted == 0)
            {
                var matches = string.Equals(parent.Kind, CalendarOperationKinds.CancelBulk, StringComparison.Ordinal) &&
                              intentMatches(parent);
                return new BulkReservation(parent, false, !matches);
            }

            foreach (var item in selected)
            {
                var childId = Guid.NewGuid();
                var etag = item.Absent ? string.Empty : item.ETag ?? string.Empty;
                var command = JsonSerializer.Serialize(
                    new CalendarCancelEventCommand(calendarId, item.EventId, etag),
                    CalendarJson.Options);
                var state = item.Absent
                    ? CalendarOperationStates.Succeeded
                    : CalendarOperationStates.Pending;
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "VitreumCalendarOperations"
                        ("Id","TenantId","OwnerUserId","SourceTurnId","StepIndex","Kind","AuthorizedCommand","CalendarId","EventId","ExpectedETag","State","ParentOperationId","OriginConversationId","OriginMessageId")
                    VALUES
                        ({childId},{actor.TenantId},{actor.OwnerUserId},NULL,NULL,{CalendarOperationKinds.CancelEvent},CAST({command} AS jsonb),{calendarId},{item.EventId},{etag},{state},{parentId},{actor.ConversationId},{actor.MessageId})
                    """, token);
            }

            return new BulkReservation(parent, true, false);
        }, cancellationToken);

    private async Task<IReadOnlyList<CalendarOperation>> ReadChildrenAsync(
        Guid tenantId,
        Guid parentId,
        CancellationToken cancellationToken) =>
        await ReadAsync(tenantId, async (db, token) =>
            await db.CalendarOperations.AsNoTracking()
                .Where(item => item.TenantId == tenantId && item.ParentOperationId == parentId)
                .OrderBy(item => item.EventId)
                .ToListAsync(token), cancellationToken);

    private async Task<CalendarBulkCancelResultDto> ReplayBulkAsync(
        ResolvedCalendarActor actor,
        CalendarAccess access,
        CalendarOperation parent,
        CancellationToken cancellationToken)
    {
        var children = await ReadChildrenAsync(actor.TenantId, parent.Id, cancellationToken);
        var items = new List<CalendarBulkCancelItemDto>();
        foreach (var child in children)
        {
            var result = await ResumeChildCancelAsync(actor.TenantId, access, child, cancellationToken);
            items.Add(new CalendarBulkCancelItemDto(
                child.EventId ?? string.Empty,
                result.Outcome,
                result.Category,
                child.Id));
        }

        return await CompleteBulkAsync(actor.TenantId, parent, items, cancellationToken);
    }

    private async Task<CalendarOperationResultDto> ResumeChildCancelAsync(
        Guid tenantId,
        CalendarAccess access,
        CalendarOperation child,
        CancellationToken cancellationToken)
    {
        if (string.Equals(child.State, CalendarOperationStates.Succeeded, StringComparison.Ordinal))
        {
            return SucceededResult(child, child.EventId, null, access.SetupFailed);
        }

        if (string.Equals(child.State, CalendarOperationStates.Conflict, StringComparison.Ordinal))
        {
            return ConflictResult(child, CalendarRecoveryActions.Retry);
        }

        return await ReconcileCancelExistingAsync(tenantId, access, child, cancellationToken);
    }

    private async Task<CalendarBulkCancelResultDto> CompleteBulkAsync(
        Guid tenantId,
        CalendarOperation parent,
        IReadOnlyList<CalendarBulkCancelItemDto> items,
        CancellationToken cancellationToken)
    {
        var aggregate = items.All(item => item.Outcome == CalendarOutcomes.Succeeded)
            ? CalendarOutcomes.Succeeded
            : items.Any(item => item.Outcome == CalendarOutcomes.Ambiguous)
                ? CalendarOutcomes.Ambiguous
                : items.Any(item => item.Outcome == CalendarOutcomes.AwaitingAuthorization)
                    ? CalendarOutcomes.AwaitingAuthorization
                    : items.Any(item => item.Outcome == CalendarOutcomes.Conflict)
                        ? CalendarOutcomes.Conflict
                        : CalendarOutcomes.Failed;
        var state = aggregate switch
        {
            CalendarOutcomes.Succeeded => CalendarOperationStates.Succeeded,
            CalendarOutcomes.Ambiguous => CalendarOperationStates.Ambiguous,
            CalendarOutcomes.Conflict => CalendarOperationStates.Conflict,
            _ => CalendarOperationStates.Failed
        };
        await SetOperationStateAsync(tenantId, parent.Id, state, cancellationToken);
        return new CalendarBulkCancelResultDto(
            aggregate,
            parent.Id,
            items,
            [$"calendar:operation:{parent.Id:D}"]);
    }

    private static bool BulkIntentMatches(
        CalendarBulkCancelCommand stored,
        string calendarId,
        string[] explicitIds,
        string? timeMin,
        string? timeMax,
        string? summaryContains)
    {
        if (!string.Equals(stored.CalendarId, calendarId, StringComparison.Ordinal))
        {
            return false;
        }

        if (explicitIds.Length > 0)
        {
            return stored.EventIds.Count == explicitIds.Length &&
                   stored.EventIds.Order(StringComparer.Ordinal)
                       .SequenceEqual(explicitIds.Order(StringComparer.Ordinal), StringComparer.Ordinal);
        }

        return string.Equals(stored.TimeMin, timeMin, StringComparison.Ordinal) &&
               string.Equals(stored.TimeMax, timeMax, StringComparison.Ordinal) &&
               string.Equals(stored.SummaryContains, summaryContains, StringComparison.Ordinal);
    }

    private static T? Deserialize<T>(string json) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, CalendarJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
