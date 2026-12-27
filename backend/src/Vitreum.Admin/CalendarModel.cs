using System.Text.Json;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace Vitreum.Admin;

public static class CalendarOperationKinds
{
    public const string Provision = "calendar.provision";
    public const string CreateEvent = "calendar.create_event";
    public const string RescheduleEvent = "calendar.reschedule_event";
    public const string UpdateEventNote = "calendar.update_event_note";
    public const string UpdateEventReminders = "calendar.update_event_reminders";
    public const string ClearEventReminders = "calendar.clear_event_reminders";
    public const string CancelEvent = "calendar.cancel_event";
    public const string CancelBulk = "calendar.cancel_bulk";
}

public static class CalendarOperationStates
{
    public const string Pending = "pending";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const string Ambiguous = "ambiguous";
    public const string Conflict = "conflict";
    public const string SetupFailed = "setup_failed";
}

public static class CalendarOutcomes
{
    public const string Succeeded = SelectedNodeOutcomes.Succeeded;
    public const string NoOp = SelectedNodeOutcomes.NoOp;
    public const string AwaitingInput = SelectedNodeOutcomes.AwaitingInput;
    public const string AwaitingAuthorization = SelectedNodeOutcomes.AwaitingAuthorization;
    public const string Failed = SelectedNodeOutcomes.Failed;
    public const string Ambiguous = SelectedNodeOutcomes.Ambiguous;
    public const string Conflict = "conflict";
}

public static class CalendarRecoveryActions
{
    public const string None = "none";
    public const string ReconnectGoogle = "reconnect_google";
    public const string RecoverCalendarId = "recover_calendar_id";
    public const string EnableCalendarNotifications = "enable_calendar_notifications";
    public const string OwnerFollowUp = "owner_follow_up";
    public const string Retry = "retry";
}

public sealed class CalendarAccessException : Exception
{
    public CalendarAccessException(string outcome, string recovery)
        : base("Calendar access is not available.")
    {
        Outcome = outcome;
        Recovery = recovery;
    }

    public string Outcome { get; }

    public string Recovery { get; }
}

public sealed record CalendarStatusDto(
    string State,
    bool CalendarGranted,
    string? AppCalendarId,
    string RecoveryAction,
    IReadOnlyList<string> GrantedScopes);

public sealed record CalendarEventDateTimeDto(
    string? Date,
    string? DateTime,
    string? TimeZone);

public sealed record CalendarEventReminderDto(
    string Method,
    int Minutes);

public sealed record CalendarEventRemindersDto(
    bool? UseDefault,
    IReadOnlyList<CalendarEventReminderDto> Overrides);

public sealed record CalendarEventDto(
    string EventId,
    string? CalendarId,
    string Summary,
    string? Description,
    CalendarEventDateTimeDto Start,
    CalendarEventDateTimeDto End,
    CalendarEventRemindersDto? Reminders);

public sealed record CalendarEventListDto(
    string CalendarId,
    IReadOnlyList<CalendarEventDto> Events);

public sealed record CalendarOperationResultDto(
    string Outcome,
    string? Category,
    string? Recovery,
    Guid? OperationId,
    string? EventId,
    CalendarEventDto? Event,
    IReadOnlyList<string> ResultReferences,
    IReadOnlyList<string>? MissingFields = null);

public sealed record CalendarBulkCancelItemDto(
    string EventId,
    string Outcome,
    string? Category,
    Guid? OperationId);

public sealed record CalendarBulkCancelResultDto(
    string Outcome,
    Guid? OperationId,
    IReadOnlyList<CalendarBulkCancelItemDto> Items,
    IReadOnlyList<string> ResultReferences,
    IReadOnlyList<string>? MissingFields = null);

public sealed record CreateCalendarEventRequest(
    Guid? CommandId,
    string? Summary,
    string? StartDateTime,
    string? StartDate,
    string? EndDateTime,
    string? EndDate,
    int? DurationMinutes,
    string? TimeZone,
    string? Note,
    int? ReminderMinutes,
    bool? ClearReminders);

public sealed record RescheduleCalendarEventRequest(
    Guid? CommandId,
    string? StartDateTime,
    string? StartDate,
    string? EndDateTime,
    string? EndDate,
    int? DurationMinutes,
    string? TimeZone);

public sealed record UpdateCalendarEventNoteRequest(
    Guid? CommandId,
    string? Note);

public sealed record UpdateCalendarEventRemindersRequest(
    Guid? CommandId,
    int? PopupMinutes);

public sealed record CancelCalendarEventRequest(
    Guid? CommandId);

public sealed record CancelBulkCalendarEventsRequest(
    Guid? CommandId,
    IReadOnlyList<string>? EventIds,
    string? TimeMin,
    string? TimeMax,
    string? SummaryContains);

public sealed record RecoverCalendarRequest(
    string? CalendarId);

internal sealed record CalendarCreateEventCommand(
    string CalendarId,
    string Summary,
    string? Description,
    CalendarEventDateTimeDto Start,
    CalendarEventDateTimeDto End,
    bool ReminderSpecified,
    bool ClearReminders,
    int? PopupMinutes);

internal sealed record CalendarRescheduleEventCommand(
    string CalendarId,
    string EventId,
    string ExpectedETag,
    CalendarEventDateTimeDto Start,
    CalendarEventDateTimeDto End);

internal sealed record CalendarUpdateNoteCommand(
    string CalendarId,
    string EventId,
    string ExpectedETag,
    string? Description);

internal sealed record CalendarUpdateRemindersCommand(
    string CalendarId,
    string EventId,
    string ExpectedETag,
    bool Clear,
    int? PopupMinutes);

internal sealed record CalendarCancelEventCommand(
    string CalendarId,
    string EventId,
    string ExpectedETag);

internal sealed record CalendarProvisionCommand(
    string GoogleSubject);

internal sealed record CalendarBulkCancelCommand(
    string CalendarId,
    IReadOnlyList<string> EventIds,
    string? TimeMin,
    string? TimeMax,
    string? SummaryContains);

internal static class CalendarJson
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

internal sealed class CalendarConnection : Entity
{
    private CalendarConnection()
    {
    }

    internal CalendarConnection(
        Guid tenantId,
        Guid userId,
        string googleSubject,
        IReadOnlyList<string> grantedScopes)
    {
        TenantId = tenantId;
        UserId = userId;
        GoogleSubject = googleSubject;
        GrantedScopes = grantedScopes.ToArray();
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string GoogleSubject { get; private set; } = string.Empty;

    public string[] GrantedScopes { get; private set; } = [];

    public string? ProtectedRefreshToken { get; private set; }

    public string? AppCalendarId { get; private set; }

    public Guid? CalendarCreateOperationId { get; private set; }

    public override object[] GetKeys() => [TenantId, UserId];

    internal void ApplyGrant(
        string googleSubject,
        IReadOnlyList<string> grantedScopes,
        string? protectedRefreshToken)
    {
        if (!string.Equals(GoogleSubject, googleSubject, StringComparison.Ordinal))
        {
            GoogleSubject = googleSubject;
            AppCalendarId = null;
            CalendarCreateOperationId = null;
            ProtectedRefreshToken = protectedRefreshToken;
        }
        else if (protectedRefreshToken is not null)
        {
            ProtectedRefreshToken = protectedRefreshToken;
        }

        GrantedScopes = grantedScopes.ToArray();
    }

    internal void SetRefreshToken(string protectedRefreshToken)
    {
        ProtectedRefreshToken = protectedRefreshToken;
    }

    internal void SetGrantedScopes(IReadOnlyList<string> grantedScopes)
    {
        GrantedScopes = grantedScopes.ToArray();
    }

    internal void SetAppCalendar(string calendarId, Guid? operationId = null)
    {
        AppCalendarId = calendarId;
        if (operationId is not null)
        {
            CalendarCreateOperationId = operationId;
        }
    }

    internal void SetProvisioningOperation(Guid operationId)
    {
        CalendarCreateOperationId = operationId;
    }
}

internal sealed class CalendarOperation : Entity<Guid>, IMultiTenant
{
    private CalendarOperation()
    {
    }

    internal CalendarOperation(
        Guid id,
        Guid tenantId,
        Guid ownerUserId,
        string kind,
        string authorizedCommand,
        Guid? sourceTurnId = null,
        int? stepIndex = null,
        string? calendarId = null,
        string? eventId = null,
        string? expectedETag = null,
        string state = CalendarOperationStates.Pending,
        Guid? parentOperationId = null,
        Guid? originConversationId = null,
        Guid? originMessageId = null)
        : base(id)
    {
        TenantId = tenantId;
        OwnerUserId = ownerUserId;
        SourceTurnId = sourceTurnId;
        StepIndex = stepIndex;
        Kind = kind;
        AuthorizedCommand = authorizedCommand;
        CalendarId = calendarId;
        EventId = eventId;
        ExpectedETag = expectedETag;
        State = state;
        ParentOperationId = parentOperationId;
        OriginConversationId = originConversationId;
        OriginMessageId = originMessageId;
    }

    public Guid? TenantId { get; private set; }

    public Guid OwnerUserId { get; private set; }

    public Guid? SourceTurnId { get; private set; }

    public int? StepIndex { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public string AuthorizedCommand { get; private set; } = string.Empty;

    public string? CalendarId { get; private set; }

    public string? EventId { get; private set; }

    public string? ExpectedETag { get; private set; }

    public string State { get; private set; } = CalendarOperationStates.Pending;

    public Guid? ParentOperationId { get; private set; }

    public Guid? OriginConversationId { get; private set; }

    public Guid? OriginMessageId { get; private set; }

    internal void SetState(string state)
    {
        State = state;
    }

    internal void SetCalendarId(string calendarId)
    {
        CalendarId = calendarId;
    }

    internal void SetEventId(string eventId)
    {
        EventId = eventId;
    }
}
