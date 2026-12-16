using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramMentionRow(string Id, string? Type, string? Content, bool ContentNotRetained,
    string? Permalink, string? Author, string? AuthorPicture, string PublishedAt, string? MediaId, string? CommentId);
public sealed record InstagramMentionSyncRequest(Guid RequestId);
public sealed record InstagramMentionReplyRequest(Guid RequestId, string Text, string? Cursor, bool OldestFirst = false, int Limit = 50);
public sealed record InstagramMediaMentionReplyRequest(Guid RequestId, string Text, string? CommentId = null);
public sealed record InstagramMentionReceipt(string State, string? ResourceId);
public sealed record InstagramMentionSyncReport(string State, decimal Done, decimal Total, IReadOnlyList<string> ErrorCodes);

[ApiController]
[Route("api/admin/instagram/mentions")]
public sealed class InstagramMentionsController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public Task<ActionResult<SocialPage<InstagramMentionRow>>> List([FromQuery] string? cursor, [FromQuery] bool oldestFirst = false,
        [FromQuery] int limit = 50, CancellationToken cancellationToken = default) =>
        ForTenant(ValidPage(cursor, limit), async tenantId =>
        {
            var result = await operations.ReadAsync(tenantId, new Mentions(oldestFirst), new(cursor, limit), cancellationToken);
            var page = result.RequirePayload<InstagramProviderListMentionsResponse>();
            return new SocialPage<InstagramMentionRow>(page.Data.Select(item => new InstagramMentionRow(item.Id, item.Type?.Value,
                item.ContentNotRetained == true ? null : item.Content, item.ContentNotRetained == true, item.Permalink,
                item.AuthorUsername ?? item.AuthorName, item.AuthorPicture,
                item.PublishedAt, item.MediaId, item.CommentId)).ToArray(), page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }, cancellationToken);

    [HttpGet("live/{mentionId}")]
    public Task<ActionResult<InstagramLiveMention>> ReadLive(string mentionId, [FromQuery] InstagramMentionKind? kind,
        CancellationToken cancellationToken) =>
        ForTenant(ValidId(mentionId) && kind.HasValue && Enum.IsDefined(kind.Value), async tenantId =>
        {
            var result = await operations.ReadAsync(tenantId, new AccountMention(mentionId, kind.GetValueOrDefault()), cancellationToken: cancellationToken);
            return result.RequirePayload<InstagramLiveMention>();
        }, cancellationToken);

    [HttpPost("{mentionId}/replies")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramMentionReceipt>> Reply(string mentionId, [FromBody] InstagramMentionReplyRequest request,
        CancellationToken cancellationToken) =>
        Write(request.RequestId, ValidId(mentionId) && ValidPage(request.Cursor, request.Limit) &&
            !string.IsNullOrWhiteSpace(request.Text) && request.Text.Length <= 2200,
            new ReplyMention(mentionId, request.Text, request.Cursor, request.OldestFirst, request.Limit), cancellationToken);

    [HttpPost("media/{mediaId}/replies")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramMentionReceipt>> CreateMediaMentionReply(string mediaId,
        [FromBody] InstagramMediaMentionReplyRequest request, CancellationToken cancellationToken) =>
        WriteMediaMention(request.RequestId, ValidId(mediaId) && !string.IsNullOrWhiteSpace(request.Text) &&
            request.Text.Length <= 2200 && (request.CommentId is null || ValidId(request.CommentId)),
            new ReplyMediaMention(mediaId, request.Text, request.CommentId), cancellationToken);

    [HttpPost("syncs")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramMentionReceipt>> Sync([FromBody] InstagramMentionSyncRequest request,
        CancellationToken cancellationToken) => Write(request.RequestId, true, new SyncMentions(), cancellationToken);

    [HttpGet("syncs/{jobId}")]
    public Task<ActionResult<InstagramMentionSyncReport>> Status(string jobId, CancellationToken cancellationToken) =>
        ForTenant(ValidId(jobId), async tenantId =>
        {
            var result = await operations.ReadAsync(tenantId, new MentionsSyncStatus(jobId), cancellationToken: cancellationToken);
            var job = result.RequirePayload<InstagramProviderJob>().MentionsSyncJob ?? throw new SocialProviderException("instagram_mention_sync_not_found");
            return new InstagramMentionSyncReport(job.Status.Value, job.Progress.Done, job.Progress.Total,
                job.Errors.Select(error => error.Code).ToArray());
        }, cancellationToken);

    private Task<ActionResult<InstagramMentionReceipt>> Write(Guid id, bool valid, InstagramCommand command, CancellationToken cancellationToken) =>
        ForTenant(valid && id != Guid.Empty, async tenantId =>
        {
            var result = await operations.ExecuteAsync(tenantId, $"admin.customer.mentions:{id:N}", command, cancellationToken);
            return new InstagramMentionReceipt(result.State, result.ResourceId);
        }, cancellationToken);

    private Task<ActionResult<InstagramMentionReceipt>> WriteMediaMention(Guid id, bool valid, InstagramCommand command,
        CancellationToken cancellationToken) =>
        ForTenant(valid && id != Guid.Empty, async tenantId =>
        {
            var result = await operations.ExecuteAsync(tenantId, $"admin.customer.media-mentions:{id:N}", command, cancellationToken);
            return new InstagramMentionReceipt(result.State, result.ResourceId);
        }, cancellationToken);

    private async Task<ActionResult<T>> ForTenant<T>(bool valid, Func<Guid, Task<T>> action, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (!valid)
            return BadRequest();
        try
        {
            return Ok(await action(principal.Value.TenantId));
        }
        catch (SocialProviderException error)
        {
            return StatusCode(error.Code switch
            {
                "instagram_mention_invalid_reply" or "invalid_request" => 400,
                "instagram_mention_not_found" or "instagram_mention_sync_not_found" or "job_not_found" or "resource_not_found" or "provider_not_found" => 404,
                "insufficient_permissions" or "platform_not_supported" or "provider_credentials_invalid" => 403,
                "instagram_connection_required" or "reconnect_required" or "command_intent_conflict" => 409,
                "rate_limited" or "provider_rate_limited" => 429,
                _ => 503
            });
        }
    }

    private static bool ValidId(string value) =>
        value.Length is >= 1 and <= 256 && value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' or ':');

    private static bool ValidPage(string? cursor, int limit) => cursor is not { Length: > 4096 } && limit is >= 1 and <= 100;
}
