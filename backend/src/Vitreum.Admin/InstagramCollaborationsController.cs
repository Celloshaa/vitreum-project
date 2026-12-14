using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramCollaborationInvite(string MediaId, string? OwnerUsername, string? Caption, string? MediaUrl);
public sealed record InstagramCollaborationDecision(Guid RequestId, bool? Accept);
public sealed record InstagramPostCollaborator(string Id, string? Username, string? InviteStatus);
public sealed record InstagramCollaborationPost(string Id, string Caption, string CreatedTime, string? MediaType,
    string? ThumbnailUrl, string? Permalink, decimal? Comments, decimal? Likes);

[ApiController]
[Route("api/admin/instagram/collaborations")]
public sealed class InstagramCollaborationsController(
    VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet("invites")]
    public async Task<ActionResult<SocialPage<InstagramCollaborationInvite>>> Invites([FromQuery] string? cursor,
        [FromQuery] int limit = 25, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (cursor?.Length > 4096 || limit is < 1 or > 50)
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new CollaborationInvites(), new(cursor, limit), cancellationToken);
            if (result.Payload is not InstagramProviderListCollaborationInvitesResponse page)
                return StatusCode(503);
            return new SocialPage<InstagramCollaborationInvite>(page.Data.Select(row =>
                new InstagramCollaborationInvite(row.MediaId, row.MediaOwnerUsername, row.Caption, row.MediaUrl)).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpPost("invites/{mediaId}/response")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> Respond(string mediaId,
        [FromBody] InstagramCollaborationDecision decision, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (decision.RequestId == Guid.Empty || decision.Accept is not { } accept || !ValidMediaId(mediaId))
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.collaboration:{decision.RequestId:N}",
                new RespondToCollaborationInvite(mediaId, accept), cancellationToken);
            return new InstagramPublishReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("posts")]
    public async Task<ActionResult<SocialPage<InstagramCollaborationPost>>> Posts([FromQuery] string? cursor,
        [FromQuery] int limit = 25, CancellationToken cancellationToken = default)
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
            var result = await operations.ReadAsync(principal.Value.TenantId, new AccountPosts(), new(cursor, limit), cancellationToken);
            if (result.Payload is not InstagramProviderListAccountPostsResponse page || page.Data.Any(post => post.Platform != "instagram"))
                return StatusCode(503);
            return new SocialPage<InstagramCollaborationPost>(page.Data.Select(post =>
                new InstagramCollaborationPost(post.Id, post.Message, post.CreatedTime, post.MediaType, post.Picture,
                    post.Permalink, post.CommentCount, post.LikeCount)).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("posts/{mediaId}/collaborators")]
    public async Task<ActionResult<InstagramPostCollaborator[]>> PostCollaborators(string mediaId, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidMediaId(mediaId))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new PostCollaborators(mediaId), cancellationToken: cancellationToken);
            if (result.Payload is not InstagramProviderListPostCollaboratorsResponse collaborators)
                return StatusCode(503);
            return collaborators.Data.Select(row => new InstagramPostCollaborator(row.Id, row.Username, row.InviteStatus)).ToArray();
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    private bool CrossSite() => Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";

    private static bool ValidMediaId(string value) => value.Length is >= 1 and <= 32 && value.All(char.IsAsciiDigit);

    private static int ProviderStatus(string code) => code switch
    {
        "command_intent_conflict" or "instagram_connection_required" or "reconnect_required" => 409,
        "instagram_collaboration_invites_require_facebook_login" or "instagram_business_account_unresolved" or
            "platform_not_supported" or "insufficient_permissions" => 403,
        "resource_not_found" => 404,
        "rate_limited" => 429,
        _ => 503
    };
}
