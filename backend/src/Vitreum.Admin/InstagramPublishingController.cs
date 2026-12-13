using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record InstagramPublishRequest(Guid RequestId, InstagramPost Post);
public sealed record InstagramPublishReceipt(string State);
public sealed record InstagramPostUsage(DateOnly Date, long Limit, long Used, long Remaining, DateTimeOffset ResetsAt);
public sealed record InstagramPublishingQuota(bool CanPostMore, decimal Used, decimal Limit, decimal WindowSeconds);
public sealed record InstagramHashtagPost(string Id, string? Caption, string? MediaType, string? MediaProductType,
    string? MediaUrl, string? ThumbnailUrl, string? Permalink, string? Timestamp, decimal? LikeCount, decimal? CommentsCount);
public sealed record InstagramHashtagResult(string Id, string Name, long? RecentlySearchedCount, long WeeklySearchLimit,
    IReadOnlyList<InstagramHashtagPost> Top, IReadOnlyList<InstagramHashtagPost> Recent);

[ApiController]
[Route("api/admin/instagram/posts")]
public sealed class InstagramPublishingController(
    VitreumRequestSession sessions,
    AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SocialPage<InstagramResource>>> List(
        [FromQuery] string? cursor,
        [FromQuery] int size = 25,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (size is < 1 or > 100 || cursor?.Length > 4096)
            return BadRequest();
        try
        {
            return await operations.ListPostsAsync(principal.Value.TenantId, new(cursor, size), cancellationToken);
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpPost]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> Publish(
        [FromBody] InstagramPublishRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || !ValidPost(request.Post))
            return BadRequest();

        try
        {
            var result = await operations.PublishAsync(
                principal.Value.TenantId, $"admin.customer.publish:{request.RequestId:N}", request.Post, cancellationToken);
            return new InstagramPublishReceipt(result.State);
        }
        catch (SocialProviderException error) when (error.Code is "command_intent_conflict" or "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Details?.RefusedBeforeExecution == true)
        {
            return BadRequest();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpGet("daily-usage")]
    public async Task<ActionResult<InstagramPostUsage>> DailyUsage(
        [FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new DailyUsage(date), cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderAccountDailyPostUsage usage)
                return StatusCode(503);
            return new InstagramPostUsage(usage.Date, usage.Limit, usage.Used, usage.Remaining, usage.ResetsAt);
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpGet("publishing-quota")]
    public async Task<ActionResult<InstagramPublishingQuota>> PublishingQuota(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new PublishingLimits(), cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderPublishingLimits { Option1: { Platform: "instagram" } quota })
                return StatusCode(503);
            return new InstagramPublishingQuota(quota.CanPostMore, quota.QuotaUsage, quota.QuotaTotal, quota.QuotaDurationSeconds);
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    [HttpGet("hashtag-research")]
    public async Task<ActionResult<InstagramHashtagResult>> HashtagResearch(
        [FromQuery] string hashtag, [FromQuery] int limit = 24, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        var term = hashtag?.Trim();
        if (term?.StartsWith('#') == true)
            term = term[1..];
        if (term is null || term.Length is < 1 or > 100 || !term.EnumerateRunes().All(ch => ch.Value == '_' || System.Text.Rune.IsLetterOrDigit(ch)) ||
            limit is < 1 or > 50)
            return BadRequest();

        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new HashtagPosts(term), new(Size: limit), cancellationToken);
            if (result.Payload is not InstagramProviderInstagramHashtagResearch research)
                return StatusCode(503);
            return new InstagramHashtagResult(research.Hashtag.Id, research.Hashtag.Name, research.RecentlySearchedCount,
                research.WeeklySearchLimit, research.TopMedia.Select(HashtagPost).ToArray(), research.RecentMedia.Select(HashtagPost).ToArray());
        }
        catch (SocialProviderException error) when (error.Code == "instagram_connection_required")
        {
            return Conflict();
        }
        catch (SocialProviderException error) when (error.Code is "instagram_business_account_unresolved" or "platform_not_supported" or "insufficient_permissions")
        {
            return StatusCode(403);
        }
        catch (SocialProviderException error) when (error.Code is "instagram_hashtag_search_limit_reached" or "rate_limited")
        {
            return StatusCode(429);
        }
        catch (SocialProviderException)
        {
            return StatusCode(503);
        }
    }

    private static InstagramHashtagPost HashtagPost(InstagramProviderInstagramHashtagMedia post) => new(
        post.Id, post.Caption, post.MediaType, post.MediaProductType, post.MediaUrl, post.ThumbnailUrl, post.Permalink,
        post.Timestamp, post.LikeCount, post.CommentsCount);

    private static bool ValidPost(InstagramPost? post) =>
        post is { Media.Count: >= 1 and <= 10 } && Enum.IsDefined(post.Kind) &&
        post.Text?.Length is not > 2200 && post.Media.All(item => item is not null &&
            Uri.TryCreate(item.Url, UriKind.Absolute, out var url) &&
            url.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(url.UserInfo) &&
            (item.ContentType is "image/jpeg" or "image/png" or "video/mp4" or "video/quicktime"));
}
