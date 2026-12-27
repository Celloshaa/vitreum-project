using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.Identity;

namespace Vitreum.Admin;

public sealed record CalendarErrorDto(string Code, string Message);

public sealed record CalendarErrorEnvelopeDto(CalendarErrorDto Error);

[ApiController]
[Route("api/calendar")]
public sealed class CalendarController(
    VitreumRequestSession sessions,
    CalendarService calendar) : AbpControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult<CalendarStatusDto>> Status(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        return await calendar.GetStatusAsync(principal.Value, cancellationToken);
    }

    [HttpPost("recover")]
    public async Task<ActionResult<CalendarStatusDto>> Recover(
        [FromBody] RecoverCalendarRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.RecoverAsync(principal.Value, request.CalendarId, cancellationToken);
        }
        catch (BusinessException exception)
        {
            return Error(400, exception.Code ?? "calendar.invalid_calendar_id", CalendarMessages.InvalidInput);
        }
    }

    [HttpGet("events")]
    public async Task<ActionResult<CalendarEventListDto>> ListEvents(
        [FromQuery] string? timeMin,
        [FromQuery] string? timeMax,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.ListEventsAsync(
                OwnerActor(principal.Value),
                timeMin,
                timeMax,
                cancellationToken);
        }
        catch (CalendarAccessException exception)
        {
            return AccessError(exception);
        }
        catch (CalendarScopeException)
        {
            return StatusCode(403);
        }
    }

    [HttpPost("events")]
    public async Task<ActionResult<CalendarOperationResultDto>> CreateEvent(
        [FromBody] CreateCalendarEventRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.CreateEventAsync(
                OwnerActor(principal.Value, request.CommandId),
                request,
                cancellationToken);
        }
        catch (CalendarScopeException)
        {
            return StatusCode(403);
        }
    }

    [HttpGet("events/{eventId}")]
    public async Task<ActionResult<CalendarOperationResultDto>> GetEvent(
        string eventId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.GetEventAsync(OwnerActor(principal.Value), eventId, cancellationToken);
        }
        catch (CalendarScopeException)
        {
            return StatusCode(403);
        }
    }

    [HttpPost("events/{eventId}/reschedule")]
    public async Task<ActionResult<CalendarOperationResultDto>> RescheduleEvent(
        string eventId,
        [FromBody] RescheduleCalendarEventRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.RescheduleEventAsync(
                OwnerActor(principal.Value, request.CommandId),
                eventId,
                request,
                cancellationToken);
        }
        catch (CalendarScopeException)
        {
            return StatusCode(403);
        }
    }

    [HttpPost("events/{eventId}/note")]
    public async Task<ActionResult<CalendarOperationResultDto>> UpdateEventNote(
        string eventId,
        [FromBody] UpdateCalendarEventNoteRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.UpdateEventNoteAsync(
                OwnerActor(principal.Value, request.CommandId),
                eventId,
                request,
                cancellationToken);
        }
        catch (CalendarScopeException)
        {
            return StatusCode(403);
        }
    }

    [HttpPost("events/{eventId}/reminders")]
    public async Task<ActionResult<CalendarOperationResultDto>> UpdateEventReminders(
        string eventId,
        [FromBody] UpdateCalendarEventRemindersRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.UpdateEventRemindersAsync(
                OwnerActor(principal.Value, request.CommandId),
                eventId,
                request,
                cancellationToken);
        }
        catch (CalendarScopeException)
        {
            return StatusCode(403);
        }
    }

    [HttpPost("events/{eventId}/cancel")]
    public async Task<ActionResult<CalendarOperationResultDto>> CancelEvent(
        string eventId,
        [FromBody] CancelCalendarEventRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.CancelEventAsync(
                OwnerActor(principal.Value, request.CommandId),
                eventId,
                request.CommandId,
                cancellationToken);
        }
        catch (CalendarScopeException)
        {
            return StatusCode(403);
        }
    }

    [HttpPost("events/cancel-bulk")]
    public async Task<ActionResult<CalendarBulkCancelResultDto>> CancelBulk(
        [FromBody] CancelBulkCalendarEventsRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await PrincipalAsync(cancellationToken);
        if (principal is null)
        {
            return Unauthorized();
        }

        if (CrossSite())
        {
            return StatusCode(403);
        }

        try
        {
            return await calendar.CancelBulkAsync(
                OwnerActor(principal.Value, request.CommandId),
                request,
                cancellationToken);
        }
        catch (CalendarScopeException)
        {
            return StatusCode(403);
        }
    }

    private async Task<VitreumPrincipal?> PrincipalAsync(CancellationToken cancellationToken) =>
        await sessions.ResolveAsync(Request, cancellationToken);

    private bool CrossSite() =>
        Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static CalendarActor OwnerActor(VitreumPrincipal principal, Guid? commandId = null) =>
        new(principal.TenantId, principal.UserId, IsOwner: true, CommandId: commandId);

    private static ObjectResult AccessError(CalendarAccessException exception)
    {
        var status = exception.Outcome switch
        {
            CalendarOutcomes.AwaitingAuthorization => 403,
            CalendarOutcomes.Conflict or CalendarOutcomes.Ambiguous => 409,
            CalendarOutcomes.Failed => 503,
            _ => 400
        };
        return new ObjectResult(new CalendarErrorEnvelopeDto(
            new CalendarErrorDto(
                CalendarMessages.CodeFor(exception.Outcome),
                CalendarMessages.For(exception.Outcome))))
        {
            StatusCode = status
        };
    }

    private static ObjectResult Error(int status, string code, string message) =>
        new(new CalendarErrorEnvelopeDto(new CalendarErrorDto(code, message)))
        {
            StatusCode = status
        };
}

internal static class CalendarMessages
{
    internal const string InvalidInput = "Enter the missing calendar details and try again.";
    internal const string Reconnect = "Reconnect your Google account to use Calendar.";
    internal const string Recover = "Check the app-created calendar in Google Calendar, then recover its calendar ID.";
    internal const string Setup = "Enable the Vitreum calendar and its notifications in Google Calendar.";
    internal const string Conflict = "The calendar event changed in Google Calendar. Review it before trying again.";
    internal const string Ambiguous = "The calendar action could not be confirmed. Review Google Calendar before retrying.";
    internal const string Unavailable = "Calendar is unavailable right now. Please try again later.";
    internal const string OwnerFollowUp = "The business owner needs to review this calendar request.";

    internal static string CodeFor(string outcome) => outcome switch
    {
        CalendarOutcomes.AwaitingAuthorization => "calendar.reconnect_required",
        CalendarOutcomes.AwaitingInput => "calendar.invalid_input",
        CalendarOutcomes.Conflict => "calendar.conflict",
        CalendarOutcomes.Ambiguous => "calendar.unconfirmed",
        _ => "calendar.provider_unavailable"
    };

    internal static string For(string outcome) => outcome switch
    {
        CalendarOutcomes.AwaitingAuthorization => Reconnect,
        CalendarOutcomes.AwaitingInput => InvalidInput,
        CalendarOutcomes.Conflict => Conflict,
        CalendarOutcomes.Ambiguous => Ambiguous,
        _ => Unavailable
    };
}
