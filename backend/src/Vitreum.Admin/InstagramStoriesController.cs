using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramStoryItem(string Id, string? MediaType, string? MediaProductType, string? MediaUrl,
    string? Permalink, string? ThumbnailUrl, string? Timestamp, string? Username, bool Expired,
    IReadOnlyList<InstagramMetricValue> Metrics);

[ApiController]
[Route("api/admin/instagram/stories")]
public sealed class InstagramStoriesController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public async Task<ActionResult<InstagramStoryItem[]>> List([FromQuery] InstagramStoryFeed feed = InstagramStoryFeed.Story,
        [FromQuery] bool includeExpired = false, [FromQuery] int? retainedLimit = null, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new AccountStories(feed, includeExpired, retainedLimit), cancellationToken: cancellationToken);
            return result.RequirePayload<InstagramProviderListAccountStoriesResponse>().Data.Select(story => new InstagramStoryItem(
                story.Id, story.MediaType, story.MediaProductType, HttpsUrl(story.MediaUrl), HttpsUrl(story.Permalink),
                HttpsUrl(story.ThumbnailUrl), story.Timestamp, story.Username, story.Expired == true,
                story.Metrics?.Where(metric => metric.Value.ValueKind == JsonValueKind.Number && metric.Value.TryGetDecimal(out _))
                    .Select(metric => new InstagramMetricValue(metric.Key, metric.Value.GetDecimal())).ToArray() ?? [])).ToArray();
        }
        catch (SocialProviderException error)
        {
            return StatusCode(error.Code switch
            {
                "instagram_story_invalid_query" or "invalid_request" => 400,
                "instagram_connection_required" or "reconnect_required" => 409,
                "insufficient_permissions" or "platform_not_supported" => 403,
                "rate_limited" => 429,
                _ => 503
            });
        }
    }

    private static string? HttpsUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0
            ? uri.AbsoluteUri : null;
}
