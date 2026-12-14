using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramCommentAutomationSummary(string Id, string Name, string Status);
public sealed record InstagramAutomationKeywordMiss(string? Text, string? Author, string? Reason, string? At);
public sealed record InstagramCommentAutomationDetail(string Id, string Name, string Status, decimal? UnmatchedComments,
    IReadOnlyList<InstagramAutomationKeywordMiss> RecentMisses);
public sealed record InstagramCommentAutomationRun(string Id, string Status, string StartedAt, string? EndedAt,
    string? Commenter, string? Outcome, string? ExitReason);
public enum InstagramAutomationAction { Activate, Pause, Delete, Duplicate, ManualRun, StopEnrollment, TakeOver, Enroll }
public sealed record InstagramAutomationActionRequest(Guid RequestId, InstagramAutomationAction? Action, string? CopyName,
    InstagramAutomationRewind? Rewind = null, string? ConversationId = null, string? ContactId = null, string? Text = null, IReadOnlyList<string>? ContactIds = null, IReadOnlyList<string>? ChannelIds = null);
public sealed record InstagramAutomationActionReceipt(string State, string? ResourceId);
public sealed record InstagramKeywordAutomationRequest(Guid RequestId, string? PostId, string? Name,
    IReadOnlyList<string>? Keywords, string? DirectMessage);

[ApiController]
[Route("api/admin/instagram/automations")]
public sealed partial class InstagramAutomationsController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SocialPage<InstagramCommentAutomationSummary>>> List([FromQuery] string? cursor,
        [FromQuery] string? search, [FromQuery] int limit = 25,
        [FromQuery] InstagramAutomationKind? kind = null, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (cursor?.Length > 4096 || search?.Length is < 2 or > 100 || limit is < 1 or > 100 || (kind.HasValue && !Enum.IsDefined(kind.Value)))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new CommentAutomations(search, kind ?? InstagramAutomationKind.Comment), new(cursor, limit), cancellationToken);
            var page = result.RequirePayload<InstagramProviderListAutomationsResponse>();
            return new SocialPage<InstagramCommentAutomationSummary>(
                page.Data.Select(row => new InstagramCommentAutomationSummary(row.Id, row.Name, row.Status)).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpPost]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> CreateKeywordAutomation(
        [FromBody] InstagramKeywordAutomationRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || request.PostId is not { } postId || !ValidId(postId) ||
            request.Name is not { Length: <= 200 } name || string.IsNullOrWhiteSpace(name) ||
            request.DirectMessage is not { Length: <= 1000 } message || string.IsNullOrWhiteSpace(message) ||
            request.Keywords is not { Count: >= 1 and <= 25 } words ||
            words.Any(word => string.IsNullOrWhiteSpace(word) || word.Length > 100))
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.automation:{request.RequestId:N}",
                new CreateKeywordCommentAutomation(postId, name.Trim(),
                    words.Select(word => word.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), message.Trim()), cancellationToken);
            return new InstagramPublishReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("{automationId}")]
    public async Task<ActionResult<InstagramCommentAutomationDetail>> Detail(string automationId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidId(automationId))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new CommentAutomation(automationId, true),
                cancellationToken: cancellationToken);
            var item = result.RequirePayload<InstagramProviderAutomation>();
            return new InstagramCommentAutomationDetail(item.Id, item.Name, item.Status, item.KeywordMisses?.Total,
                item.KeywordMisses?.Samples.Select(row => new InstagramAutomationKeywordMiss(
                    row.CommentText, row.CommenterName, row.ExcludedBy, row.At)).ToArray() ?? []);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("{automationId}/runs")]
    public async Task<ActionResult<SocialPage<InstagramCommentAutomationRun>>> Runs(string automationId, [FromQuery] string? cursor,
        [FromQuery] InstagramAutomationRunStatus? status, [FromQuery] int limit = 25,
        [FromQuery] DateTimeOffset? since = null, [FromQuery] bool checks = false, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidId(automationId) || cursor?.Length > 4096 || limit is < 1 or > 100 ||
            (status.HasValue && !Enum.IsDefined(status.Value)))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new CommentAutomationRuns(automationId, status, since, checks),
                new(cursor, limit), cancellationToken);
            var page = result.RequirePayload<InstagramProviderListAutomationRunsResponse>();
            return new SocialPage<InstagramCommentAutomationRun>(page.Data.Select(row => new InstagramCommentAutomationRun(
                row.Id, row.Status.Value, row.StartedAt, row.EndedAt, row.Subject?.Handle ?? row.Subject?.Name,
                row.Comment?.Outcome.Value, row.ExitReason)).ToArray(), page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpPost("{automationId}/actions")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramAutomationActionReceipt>> Change(string automationId,
        [FromBody] InstagramAutomationActionRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || !ValidId(automationId) ||
            request.CopyName is { } copyName && (request.Action != InstagramAutomationAction.Duplicate ||
                                                string.IsNullOrWhiteSpace(copyName) || copyName.Length > 200))
            return BadRequest();
        if (request.Rewind is not null && request.Action != InstagramAutomationAction.Activate ||
            request.Rewind?.WindowHours is < 1 or > 168 ||
            request.ConversationId is not null && (!ValidId(request.ConversationId) || request.Action != InstagramAutomationAction.ManualRun) ||
            request.ContactId is not null && (!ValidId(request.ContactId) || request.Action is not (InstagramAutomationAction.ManualRun or InstagramAutomationAction.StopEnrollment)) ||
            request.Text is not null && (request.Text.Length > 4096 || request.Action != InstagramAutomationAction.ManualRun))
            return BadRequest();
        if (request.ContactIds is not null && (request.Action != InstagramAutomationAction.Enroll || request.ContactIds.Count is < 1 or > 5000 || request.ContactIds.Any(id => !ValidId(id))) ||
            request.ChannelIds is not null && (request.Action != InstagramAutomationAction.Enroll || request.ChannelIds.Count > 5000 || request.ChannelIds.Any(id => !ValidId(id))))
            return BadRequest();
        InstagramCommand? command = request.Action switch
        {
            InstagramAutomationAction.Activate => new ActivateCommentAutomation(automationId, request.Rewind),
            InstagramAutomationAction.Pause => new PauseCommentAutomation(automationId),
            InstagramAutomationAction.Delete => new DeleteCommentAutomation(automationId),
            InstagramAutomationAction.Duplicate => new DuplicateCommentAutomation(automationId, request.CopyName),
            InstagramAutomationAction.ManualRun when (request.ConversationId is null) != (request.ContactId is null) =>
                new StartAutomationManualRun(automationId, request.ConversationId, request.ContactId, request.Text),
            InstagramAutomationAction.StopEnrollment when request.ContactId is not null => new RemoveAutomationEnrollment(automationId, request.ContactId),
            InstagramAutomationAction.TakeOver => new TakeOverAutomation(automationId),
            InstagramAutomationAction.Enroll when request.ContactIds is not null => new EnrollAutomationContacts(automationId, request.ContactIds, request.ChannelIds),
            _ => null
        };
        if (command is null)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.automation:{request.RequestId:N}",
                command, cancellationToken);
            return new InstagramAutomationActionReceipt(result.State, result.ResourceId);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    private bool CrossSite() => Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static bool ValidId(string id) =>
        id.Length is >= 1 and <= 128 && id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');

    private static int ProviderStatus(string code) => code switch
    {
        "instagram_automation_not_found" or "instagram_post_not_found" or "resource_not_found" => 404,
        "instagram_connection_required" or "command_intent_conflict" or "invalid_resource_state" => 409,
        "insufficient_permissions" => 403,
        "rate_limited" => 429,
        _ => 503
    };
}
