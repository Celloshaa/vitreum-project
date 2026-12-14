using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramPublishedMediaRow(string Id, string? Caption, string? PublishedAt, string? Username,
    string? MediaType, string? MediaProductType, string? Thumbnail, string? MediaUrl, string? Permalink,
    decimal? Likes, decimal? Comments, decimal? Shares);

[ApiController]
[Route("api/admin/instagram/published-media")]
public sealed class InstagramPublishedMediaController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet("posts")]
    public Task<ActionResult<SocialPage<InstagramPublishedMediaRow>>> Posts([FromQuery] string? cursor,
        [FromQuery] int limit = 25, CancellationToken cancellationToken = default) =>
        List(new AccountPosts(), cursor, limit, 100, result =>
        {
            var page = result.RequirePayload<InstagramProviderListAccountPostsResponse>();
            return new(page.Data.Select(post => new InstagramPublishedMediaRow(post.Id, post.Message, post.CreatedTime,
                null, post.MediaType, null, post.Picture, null, post.Permalink, post.LikeCount, post.CommentCount, post.ShareCount)).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }, cancellationToken);

    [HttpGet("photo-tags")]
    public Task<ActionResult<SocialPage<InstagramPublishedMediaRow>>> PhotoTags([FromQuery] string? cursor,
        [FromQuery] int limit = 25, CancellationToken cancellationToken = default) =>
        List(new AccountMentions(), cursor, limit, 50, result =>
        {
            var page = result.RequirePayload<InstagramProviderListAccountMentionsResponse>();
            return new(page.Data.Select(post => new InstagramPublishedMediaRow(post.Id, post.Caption, post.Timestamp,
                post.Username, post.MediaType, post.MediaProductType, post.ThumbnailUrl, post.MediaUrl, post.Permalink,
                post.LikeCount, post.CommentsCount, null)).ToArray(), page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }, cancellationToken);

    private async Task<ActionResult<SocialPage<InstagramPublishedMediaRow>>> List(InstagramRead read, string? cursor, int limit,
        int maxLimit, Func<InstagramProviderResult, SocialPage<InstagramPublishedMediaRow>> map, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (limit < 1 || limit > maxLimit || cursor is { Length: > 4096 })
            return BadRequest();
        try
        {
            return map(await operations.ReadAsync(principal.Value.TenantId, read, new(cursor, limit), cancellationToken));
        }
        catch (SocialProviderException error)
        {
            return StatusCode(error.Code switch
            {
                "instagram_connection_required" or "reconnect_required" => 409,
                "insufficient_permissions" or "platform_not_supported" => 403,
                "rate_limited" => 429,
                _ => 503
            });
        }
    }
}
