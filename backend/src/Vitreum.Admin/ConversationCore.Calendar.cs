using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.AI;
using Vitreum.AI;
using Vitreum.Identity;

namespace Vitreum.Admin;

public sealed record CalendarNodeToolResult(
    string Outcome,
    string? Category,
    string? Recovery,
    Guid? OperationId,
    string? EventId,
    CalendarEventDto? Event,
    CalendarEventListDto? Events,
    IReadOnlyList<string> ResultReferences,
    IReadOnlyList<string>? MissingFields);

public sealed partial class ConversationCore
{
    private async Task<CalendarNodeOutput> RunCalendarNodeAsync(
        CalendarActor actor,
        string resourceId,
        ConversationView view,
        PersonalizationSnapshot policy,
        CancellationToken cancellationToken)
    {
        var requirements = new AiChatRequirements(
            RequiresText: true,
            RequiresStructuredJson: true,
            ImageCount: view.Images.Count);
        var resolved = chatClients.Resolve(AiChatActions.Calendar, requirements);
        var state = new CalendarNodeState(calendar, actor, cancellationToken);
        var completionTool = CreateCompletionTool(state.Complete,
            "Finish with the actual calendar outcome or necessary clarification.", view.IsKbChat);
        var tools = new List<AITool> { completionTool };
        if (actor.IsOwner)
        {
            tools.Add(AIFunctionFactory.Create(
                (Func<Task<CalendarStatusDto>>)state.GetStatusAsync,
                "calendar_get_status", "Read the owner's Google Calendar connection status; do not create an appointment.", PromptJson));
            tools.Add(BuildCalendarTool(
                nameof(CalendarNodeState.ListEventsAsync),
                "calendar_list_events",
                state,
                policy));
        }

        tools.Add(BuildCalendarTool(
            nameof(CalendarNodeState.GetEventAsync),
            "calendar_get_event",
            state,
            policy));
        tools.Add(BuildCalendarTool(
            nameof(CalendarNodeState.CreateEventAsync),
            "calendar_create_event",
            state,
            policy));
        tools.Add(BuildCalendarTool(
            nameof(CalendarNodeState.CancelEventAsync),
            "calendar_cancel_event",
            state,
            policy));
        tools.Add(BuildCalendarTool(
            nameof(CalendarNodeState.RescheduleEventAsync),
            "calendar_reschedule_event",
            state,
            policy));
        tools.Add(BuildCalendarTool(
            nameof(CalendarNodeState.UpdateEventNoteAsync),
            "calendar_update_event_note",
            state,
            policy));
        tools.Add(BuildCalendarTool(
            nameof(CalendarNodeState.UpdateEventRemindersAsync),
            "calendar_update_event_reminders",
            state,
            policy));
        tools.Add(BuildCalendarTool(
            nameof(CalendarNodeState.ClearEventRemindersAsync),
            "calendar_clear_event_reminders",
            state,
            policy));

        var instructions = policy.ComposeReplyInstructions(PersonalizationInstructionKeys.Calendar) + "\n" + SelectedNodeResultContract;
        try
        {
            var (result, _) = await RunStructuredAsync<SelectedNodeResult>(
                resolved,
                instructions,
                BuildNodeMessages(view),
                tools,
                null,
                null,
                "conversation.calendar",
                actor.TenantId,
                actor.IsOwner ? actor.OwnerUserId : null,
                resourceId,
                cancellationToken,
                configureToolOptions: options =>
                {
                    options.Tools = state.HasCompletedWrite ? [completionTool] : tools;
                },
                completedToolResult: () => state.CompletedResult);
            return new CalendarNodeOutput(result, state.ResultReferences);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ConversationModelException)
        {
            throw;
        }
        catch (Exception exception)
        {
            var classification = AiFailureClassifier.Classify(exception, resolved.Profile.Provider);
            if (classification.IsInputCapacity)
            {
                throw new NodeCapacityException();
            }

            LogSafeFailure("conversation.calendar", actor.TenantId, resourceId, "node_failed", exception);
            var failure = ToNodeFailure(classification);
            return new CalendarNodeOutput(
                new SelectedNodeResult
                {
                    Outcome = SelectedNodeOutcomes.Failed,
                    Failure = failure
                },
                []);
        }
    }

    private static AIFunction BuildCalendarTool(
        string methodName,
        string toolName,
        CalendarNodeState state,
        PersonalizationSnapshot policy)
    {
        var method = typeof(CalendarNodeState).GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.Public)
            ?? throw new InvalidOperationException($"Missing calendar tool method '{methodName}'.");
        return AIFunctionFactory.Create(
            method,
            state,
            toolName,
            policy.OperatorInstruction(PersonalizationInstructionKeys.ToolPrefix + toolName),
            PromptJson);
    }

    private sealed class CalendarNodeState(
        CalendarService calendar,
        CalendarActor actor,
        CancellationToken cancellationToken)
    {
        private CalendarOperationResultDto? _writeResult;
        private string? _writeSignature;
        private bool _writeConflict;
        private CalendarOperationResultDto? _readResult;
        private CalendarOperationResultDto? _readFailure;
        private CalendarEventListDto? _eventList;
        private CalendarStatusDto? _status;
        private readonly List<string> _references = [];

        public IReadOnlyList<string> ResultReferences => _references;
        public bool HasCompletedWrite => _writeResult is not null;
        public SelectedNodeResult? CompletedResult { get; private set; }

        public void Complete(SelectedNodeResult result)
        {
            CompleteResult(result);
            CompletedResult = result;
        }

        public async Task<CalendarStatusDto> GetStatusAsync()
        {
            if (!actor.IsOwner)
            {
                throw new CalendarScopeException("Calendar status is available only to its owner.");
            }
            _status = await calendar.GetStatusAsync(new VitreumPrincipal(actor.OwnerUserId, actor.TenantId), cancellationToken);
            return _status;
        }

        public async Task<CalendarNodeToolResult> ListEventsAsync(string? timeMin, string? timeMax)
        {
            if (!actor.IsOwner)
            {
                return ToToolResult(ScopeFailure());
            }

            try
            {
                _eventList = await calendar.ListEventsAsync(actor, timeMin, timeMax, cancellationToken);
                return new CalendarNodeToolResult(
                    CalendarOutcomes.Succeeded,
                    null,
                    null,
                    null,
                    null,
                    null,
                    _eventList,
                    [],
                    null);
            }
            catch (CalendarAccessException exception)
            {
                _readFailure = AccessFailure(exception);
                return ToToolResult(_readFailure);
            }
            catch (CalendarScopeException)
            {
                _readFailure = ScopeFailure();
                return ToToolResult(_readFailure);
            }
        }

        public async Task<CalendarNodeToolResult> GetEventAsync(string? eventId)
        {
            return await ReadOperationAsync(
                () => calendar.GetEventAsync(actor, eventId, cancellationToken));
        }

        public async Task<CalendarNodeToolResult> CreateEventAsync(
            string? summary,
            string? startDateTime,
            string? startDate,
            string? endDateTime,
            string? endDate,
            int? durationMinutes,
            string? timeZone,
            string? note,
            int? reminderMinutes,
            bool? clearReminders)
        {
            var request = new CreateCalendarEventRequest(
                CommandId: null,
                summary,
                startDateTime,
                startDate,
                endDateTime,
                endDate,
                durationMinutes,
                timeZone,
                note,
                reminderMinutes,
                clearReminders);
            return await WriteOperationAsync(
                "calendar_create_event:" + JsonSignature(request),
                () => calendar.CreateEventAsync(actor, request, cancellationToken));
        }

        public async Task<CalendarNodeToolResult> CancelEventAsync(string? eventId)
        {
            return await WriteOperationAsync(
                "calendar_cancel_event:" + (eventId ?? string.Empty),
                () => calendar.CancelEventAsync(actor, eventId, cancellationToken: cancellationToken));
        }

        public async Task<CalendarNodeToolResult> RescheduleEventAsync(
            string? eventId,
            string? startDateTime,
            string? startDate,
            string? endDateTime,
            string? endDate,
            int? durationMinutes,
            string? timeZone)
        {
            var request = new RescheduleCalendarEventRequest(
                CommandId: null,
                startDateTime,
                startDate,
                endDateTime,
                endDate,
                durationMinutes,
                timeZone);
            return await WriteOperationAsync(
                "calendar_reschedule_event:" + (eventId ?? string.Empty) + ":" + JsonSignature(request),
                () => calendar.RescheduleEventAsync(actor, eventId, request, cancellationToken));
        }

        public async Task<CalendarNodeToolResult> UpdateEventNoteAsync(string? eventId, string? note)
        {
            var request = new UpdateCalendarEventNoteRequest(CommandId: null, note);
            return await WriteOperationAsync(
                "calendar_update_event_note:" + (eventId ?? string.Empty) + ":" + (note ?? string.Empty),
                () => calendar.UpdateEventNoteAsync(actor, eventId, request, cancellationToken));
        }

        public async Task<CalendarNodeToolResult> UpdateEventRemindersAsync(
            string? eventId,
            int? popupMinutes)
        {
            var request = new UpdateCalendarEventRemindersRequest(CommandId: null, popupMinutes);
            return await WriteOperationAsync(
                "calendar_update_event_reminders:" + (eventId ?? string.Empty) + ":" + (popupMinutes?.ToString(CultureInfo.InvariantCulture) ?? "clear"),
                () => calendar.UpdateEventRemindersAsync(actor, eventId, request, cancellationToken));
        }

        public async Task<CalendarNodeToolResult> ClearEventRemindersAsync(string? eventId)
        {
            return await WriteOperationAsync(
                "calendar_clear_event_reminders:" + (eventId ?? string.Empty),
                () => calendar.ClearEventRemindersAsync(actor, eventId, commandId: null, cancellationToken));
        }

        public void CompleteResult(SelectedNodeResult result)
        {
            var outcome = result.Outcome;
            if (!SelectedNodeOutcomes.IsKnown(outcome))
            {
                throw InvalidModel("Calendar node returned an unknown outcome.");
            }

            result.Outcome = outcome;
            if (_writeConflict)
            {
                result.Outcome = SelectedNodeOutcomes.AwaitingInput;
                result.MissingFields = ["calendar_review"];
                result.Failure = new NodeFailure
                {
                    Category = "conflict",
                    Certainty = "known",
                    Recovery = CalendarRecoveryActions.Retry
                };
                SetClarification(result);
                ValidateNodeResponse(result.Response);
                return;
            }

            if (_writeResult is not null)
            {
                ApplyOperationResult(result, _writeResult, forceSucceeded: true);
                ValidateNodeResponse(result.Response);
                return;
            }

            if (_readResult is not null)
            {
                ApplyOperationResult(result, _readResult, forceSucceeded: true);
                ValidateNodeResponse(result.Response);
                return;
            }

            if (_readFailure is not null)
            {
                ApplyOperationResult(result, _readFailure, forceSucceeded: false);
                ValidateNodeResponse(result.Response);
                return;
            }

            if (_eventList is not null || _status is not null)
            {
                if (outcome is SelectedNodeOutcomes.Failed or SelectedNodeOutcomes.Ambiguous or SelectedNodeOutcomes.Cancelled)
                {
                    throw InvalidModel("Calendar node reported failure after successfully listing events.");
                }

                ValidateNodeResponse(result.Response);
                return;
            }

            if (outcome is SelectedNodeOutcomes.Succeeded or SelectedNodeOutcomes.NoOp)
            {
                throw InvalidModel("Calendar node must call a calendar tool before reporting success.");
            }

            if (outcome == SelectedNodeOutcomes.AwaitingAuthorization &&
                result.MissingFields is not { Count: > 0 })
            {
                result.MissingFields = [actor.IsOwner ? "authorization" : "owner_follow_up"];
            }
            else if (outcome == SelectedNodeOutcomes.AwaitingInput &&
                     result.MissingFields is not { Count: > 0 })
            {
                result.MissingFields = ["calendar_input"];
            }

            ValidateNodeResponse(result.Response);
        }

        private void ApplyOperationResult(
            SelectedNodeResult result,
            CalendarOperationResultDto operation,
            bool forceSucceeded)
        {
            var mapped = MapOutcome(operation);
            if (forceSucceeded && mapped == SelectedNodeOutcomes.Succeeded)
            {
                result.Outcome = SelectedNodeOutcomes.Succeeded;
                result.MissingFields = null;
                result.Failure = operation.Recovery is null
                    ? null
                    : new NodeFailure
                    {
                        Category = "setup_failed",
                        Certainty = "known",
                        Recovery = operation.Recovery
                    };
                if (operation.Recovery is not null)
                {
                    SetClarification(result);
                }

                return;
            }

            result.Outcome = mapped;
            result.MissingFields = operation.MissingFields is { Count: > 0 }
                ? new List<string>(operation.MissingFields)
                : mapped switch
                {
                    SelectedNodeOutcomes.AwaitingAuthorization =>
                        new List<string> { actor.IsOwner ? "authorization" : "owner_follow_up" },
                    SelectedNodeOutcomes.AwaitingInput => new List<string> { "calendar_review" },
                    _ => null
                };
            result.Failure = mapped == SelectedNodeOutcomes.Succeeded
                ? null
                : new NodeFailure
                {
                    Category = operation.Category ?? operation.Outcome,
                    Certainty = operation.Outcome == CalendarOutcomes.Ambiguous ? "unknown" : "known",
                    Recovery = operation.Recovery ?? CalendarRecoveryActions.Retry
                };
            if (mapped is SelectedNodeOutcomes.AwaitingInput or SelectedNodeOutcomes.AwaitingAuthorization)
            {
                SetClarification(result);
            }
        }

        private static void SetClarification(SelectedNodeResult result)
        {
            // Operation state and reply text have separate owners. An absent reply
            // is completed by the existing response node, not fabricated here.
            if (!string.IsNullOrWhiteSpace(result.Response?.Text))
            {
                result.Response.Disposition = NodeResponseDispositions.Clarify;
            }
            else
            {
                result.Response = null;
            }
        }

        private async Task<CalendarNodeToolResult> ReadOperationAsync(
            Func<Task<CalendarOperationResultDto>> action)
        {
            if (_writeResult is not null)
            {
                return ToToolResult(new CalendarOperationResultDto(
                    CalendarOutcomes.Conflict,
                    "conflict",
                    CalendarRecoveryActions.Retry,
                    null,
                    null,
                    null,
                    [],
                    ["calendar_review"]));
            }

            try
            {
                var result = await action();
                _readResult = result;
                return ToToolResult(result);
            }
            catch (CalendarAccessException exception)
            {
                _readFailure = AccessFailure(exception);
                return ToToolResult(_readFailure);
            }
            catch (CalendarScopeException)
            {
                _readFailure = ScopeFailure();
                return ToToolResult(_readFailure);
            }
        }

        private async Task<CalendarNodeToolResult> WriteOperationAsync(
            string signature,
            Func<Task<CalendarOperationResultDto>> action)
        {
            if (_writeResult is not null)
            {
                if (string.Equals(_writeSignature, signature, StringComparison.Ordinal))
                {
                    return ToToolResult(_writeResult);
                }

                _writeConflict = true;
                return ToToolResult(new CalendarOperationResultDto(
                    CalendarOutcomes.Conflict,
                    "conflict",
                    CalendarRecoveryActions.Retry,
                    null,
                    null,
                    null,
                    [],
                    ["calendar_review"]));
            }

            _writeSignature = signature;
            CalendarOperationResultDto result;
            try
            {
                result = await action();
            }
            catch (CalendarAccessException exception)
            {
                result = AccessFailure(exception);
            }
            catch (CalendarScopeException)
            {
                result = ScopeFailure();
            }

            _writeResult = result;
            foreach (var reference in result.ResultReferences)
            {
                if (!_references.Contains(reference, StringComparer.Ordinal))
                {
                    _references.Add(reference);
                }
            }

            return ToToolResult(result);
        }

        private CalendarOperationResultDto AccessFailure(CalendarAccessException exception)
        {
            var recovery = exception.Recovery;
            if (!actor.IsOwner &&
                exception.Outcome is CalendarOutcomes.AwaitingAuthorization
                    or CalendarOutcomes.Conflict
                    or CalendarOutcomes.Ambiguous)
            {
                recovery = CalendarRecoveryActions.OwnerFollowUp;
            }

            return new CalendarOperationResultDto(
                exception.Outcome,
                exception.Outcome == CalendarOutcomes.AwaitingAuthorization ? "unauthorized" : null,
                recovery,
                null,
                null,
                null,
                [],
                exception.Outcome == CalendarOutcomes.AwaitingAuthorization
                    ? [actor.IsOwner ? "authorization" : "owner_follow_up"]
                    : ["calendar_review"]);
        }

        private static CalendarOperationResultDto ScopeFailure() =>
            new(
                CalendarOutcomes.AwaitingAuthorization,
                "unauthorized",
                CalendarRecoveryActions.OwnerFollowUp,
                null,
                null,
                null,
                [],
                ["owner_follow_up"]);

        private static SelectedNodeOutcome MapOutcome(CalendarOperationResultDto operation)
        {
            var outcome = operation.Outcome?.Trim().ToLowerInvariant();
            return outcome switch
            {
                CalendarOutcomes.Succeeded => SelectedNodeOutcomes.Succeeded,
                CalendarOutcomes.NoOp => SelectedNodeOutcomes.NoOp,
                CalendarOutcomes.AwaitingInput => SelectedNodeOutcomes.AwaitingInput,
                CalendarOutcomes.AwaitingAuthorization => SelectedNodeOutcomes.AwaitingAuthorization,
                CalendarOutcomes.Ambiguous => SelectedNodeOutcomes.AwaitingInput,
                CalendarOutcomes.Conflict => SelectedNodeOutcomes.AwaitingInput,
                CalendarOutcomes.Failed when string.Equals(operation.Category, "invalid_input", StringComparison.Ordinal) =>
                    SelectedNodeOutcomes.AwaitingInput,
                _ => SelectedNodeOutcomes.Failed
            };
        }

        private static CalendarNodeToolResult ToToolResult(CalendarOperationResultDto result) =>
            new(
                result.Outcome,
                result.Category,
                result.Recovery,
                result.OperationId,
                result.EventId,
                result.Event,
                null,
                result.ResultReferences,
                result.MissingFields);

        private static string JsonSignature(object value) =>
            System.Text.Json.JsonSerializer.Serialize(value, PromptJson);
    }

    private sealed record CalendarNodeOutput(
        SelectedNodeResult Result,
        IReadOnlyList<string> ResultReferences);

    private static string? PersonalizationCapabilityFor(string capability) => capability switch
    {
        ConversationCapabilities.KnowledgeAnswer => PersonalizationCapabilities.KnowledgeRead,
        ConversationCapabilities.KnowledgeUpdate => PersonalizationCapabilities.KnowledgeUpdate,
        ConversationCapabilities.Calendar => PersonalizationCapabilities.Calendar,
        ConversationCapabilities.Settings => PersonalizationCapabilities.Settings,
        ConversationCapabilities.Handoff => PersonalizationCapabilities.Handoff,
        _ => null
    };

    private static bool IsCapabilityAllowed(string capability, PersonalizationSnapshot policy) =>
        PersonalizationCapabilityFor(capability) is { } key &&
        policy.AllowedCapabilities.Contains(key, StringComparer.Ordinal);
}
