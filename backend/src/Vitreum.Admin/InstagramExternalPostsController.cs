using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramExternalMedia(string Type, string? Url, string? Thumbnail, string? AltText, string? Status, string? UnavailableReason);
public sealed record InstagramExternalPostRow(string Id, string PlatformPostId, string? Permalink, string? Caption, bool ContentNotRetained,
    string PublishedAt, string? MediaType, string? MediaProductType, string? Thumbnail, bool? AiGenerated, bool? SharedToFeed, string? AudioType,
    IReadOnlyList<InstagramExternalMedia> Media);
public sealed record InstagramExternalPostsPage(IReadOnlyList<InstagramExternalPostRow> Items, string? NextCursor,
    long? Total, bool TotalIsLowerBound);
public sealed record InstagramExternalPostsSyncRequest(Guid RequestId, string? PostId, string? Url);
public sealed record InstagramExternalPostsSyncReceipt(string State, string? JobId);
public sealed record InstagramExternalPostsSyncReport(string State, decimal Done, decimal Total, decimal? PostsFound,
    decimal? PostsSynced, bool? Found, bool? Skipped, string? PlatformPostId, string? Permalink, IReadOnlyList<string> ErrorCodes);

[ApiController]
[Route("api/admin/instagram/external-posts")]
public sealed class InstagramExternalPostsController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<InstagramExternalPostsPage>> List([FromQuery] string? cursor,
        [FromQuery] bool includeTotal = false, [FromQuery] int limit = 25, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (cursor?.Length > 4096 || limit is < 1 or > 100)
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new ExternalPosts(includeTotal), new(cursor, limit), cancellationToken);
            var page = result.RequirePayload<InstagramProviderListExternalPostsResponse>();
            return new InstagramExternalPostsPage(page.Data.Select(post => new InstagramExternalPostRow(
                post.Id, post.PlatformPostId, post.PlatformPostUrl, post.Content, post.ContentNotRetained == true, post.PublishedAt,
                post.MediaType, post.MediaProductType, post.ThumbnailUrl, post.IsAiGenerated, post.IsSharedToFeed, post.MediaAudioType,
                post.MediaItems.Select(media => new InstagramExternalMedia(media.Type, media.Url, media.Thumbnail, media.AltText,
                    media.MediaStatus, media.UnavailableReason)).ToArray())).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null, page.Pagination.Total?.Count,
                page.Pagination.Total?.Precision.Value == "atLeast");
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpPost("syncs")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramExternalPostsSyncReceipt>> Sync([FromBody] InstagramExternalPostsSyncRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || request.PostId is not null && request.Url is not null ||
            request.PostId is { } postId && !ValidId(postId))
            return BadRequest();
        var url = request.Url is null ? null : InstagramPostLink(request.Url);
        if (request.Url is not null && url is null)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.external-sync:{request.RequestId:N}",
                new SyncExternalPosts(request.PostId, url), cancellationToken);
            return new InstagramExternalPostsSyncReceipt(result.State, result.ResourceId);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("syncs/{jobId}")]
    public async Task<ActionResult<InstagramExternalPostsSyncReport>> Status(string jobId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidId(jobId))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new ExternalPostsSyncStatus(jobId), cancellationToken: cancellationToken);
            var job = result.RequirePayload<InstagramProviderJob>().ExternalPostsSyncJob;
            if (job is null)
                return StatusCode(503);
            return new InstagramExternalPostsSyncReport(job.Status.Value, job.Progress.Done, job.Progress.Total,
                job.Result?.Synced.PostsFound, job.Result?.Synced.PostsSynced, job.Result?.Found, job.Result?.Synced.Skipped,
                job.Result?.Post?.PlatformPostId, job.Result?.Post?.PlatformPostUrl, job.Errors.Select(error => error.Code).ToArray());
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    private bool CrossSite() => Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static bool ValidId(string id) =>
        id.Length is >= 1 and <= 128 && id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-');

    internal static string? InstagramPostLink(string value)
    {
        value = value.Trim();
        if (value.Length is 0 or > 4096)
            return null;
        var address = value.Contains("://", StringComparison.Ordinal) ? value : "https://" + value;
        return Uri.TryCreate(address, UriKind.Absolute, out var url) && url.Scheme == "https" && url.IsDefaultPort &&
               string.IsNullOrEmpty(url.UserInfo) && (url.Host == "instagram.com" || url.Host.EndsWith(".instagram.com", StringComparison.Ordinal)) &&
               url.AbsolutePath != "/" ? url.GetLeftPart(UriPartial.Path) : null;
    }

    private static int ProviderStatus(string code) => code switch
    {
        "instagram_external_sync_not_found" or "resource_not_found" or "job_not_found" => 404,
        "instagram_connection_required" or "reconnect_required" or "command_intent_conflict" => 409,
        "insufficient_permissions" => 403,
        "rate_limited" => 429,
        _ => 503
    };
}
