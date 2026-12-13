using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed record InstagramPublishRequest(Guid RequestId, InstagramPost Post);
public sealed record InstagramPublishReceipt(string State);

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

    private static bool ValidPost(InstagramPost? post) =>
        post is { Media.Count: >= 1 and <= 10 } && Enum.IsDefined(post.Kind) &&
        post.Text?.Length is not > 2200 && post.Media.All(item => item is not null &&
            Uri.TryCreate(item.Url, UriKind.Absolute, out var url) &&
            url.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(url.UserInfo) &&
            (item.ContentType is "image/jpeg" or "image/png" or "video/mp4" or "video/quicktime"));
}
