using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramCommentedMedia(string Id, string Caption, string CreatedTime, decimal CommentCount, string? Permalink);
public sealed record InstagramCommentRow(string Id, string Message, string CreatedTime, string? Author,
    decimal ReplyCount, bool Hidden, bool CanReply, bool CanHide, bool CanDelete, bool CanLike, bool Liked);
public enum InstagramCommentAction { Post, Reply, ReplyPrivately, Hide, Unhide, Delete, Like, Unlike }
public sealed record InstagramCommentChange(Guid RequestId, InstagramCommentAction? Action, string? PostId,
    string? CommentId, string? Text, InstagramInteractiveMessage? Interactive);

[ApiController]
[Route("api/admin/instagram/comments")]
public sealed class InstagramCommentsController(
    VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet("posts")]
    public async Task<ActionResult<SocialPage<InstagramCommentedMedia>>> Posts([FromQuery] string? cursor,
        [FromQuery] long? minimumComments, [FromQuery] DateTimeOffset? since, [FromQuery] InstagramCommentedPostSort? sort,
        [FromQuery] int limit = 25, CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidPage(cursor, limit) || minimumComments is < 0 or > 9_007_199_254_740_991L)
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new CommentedPosts(minimumComments, since, sort),
                new(cursor, limit), cancellationToken);
            if (result.Payload is not InstagramProviderListCommentedPostsResponse page || page.Meta.AccountsFailed > 0)
                return StatusCode(503);
            return new SocialPage<InstagramCommentedMedia>(page.Data.Select(item =>
                new InstagramCommentedMedia(item.Id, item.Content, item.CreatedTime, item.CommentCount, item.Permalink)).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpGet("thread")]
    public async Task<ActionResult<SocialPage<InstagramCommentRow>>> Thread([FromQuery] string? postId,
        [FromQuery] string? parentCommentId, [FromQuery] string? cursor, [FromQuery] int limit = 25,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        if (!ValidPage(cursor, limit) || !ValidId(postId, 256) || parentCommentId is not null && !ValidId(parentCommentId, 768))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new Comments(postId!, parentCommentId),
                new(cursor, limit), cancellationToken);
            if (result.Payload is not InstagramProviderListPostCommentsResponse page)
                return StatusCode(503);
            return new SocialPage<InstagramCommentRow>(page.Data.Select(item =>
                new InstagramCommentRow(item.Id, item.Message, item.CreatedTime, item.FromValue.Username ?? item.FromValue.Name,
                    item.ReplyCount, item.IsHidden ?? false, item.CanReply ?? false, item.CanHide ?? false,
                    item.CanDelete ?? false, item.CanLike ?? false, item.IsLiked ?? false)).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    [HttpPost("actions")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramPublishReceipt>> Change([FromBody] InstagramCommentChange change,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (CrossSite())
            return StatusCode(403);
        var text = change.Text?.Trim() ?? "";
        if (change.RequestId == Guid.Empty || text.Length > 2200 ||
            change.Interactive is not null && change.Action != InstagramCommentAction.ReplyPrivately)
            return BadRequest();
        InstagramCommand? command = change switch
        {
            { Action: InstagramCommentAction.Post, PostId: var id } when ValidId(id, 256) && text.Length > 0 =>
                new Comment(id!, text),
            { CommentId: { } id } when ValidId(id, 768) => change.Action switch
            {
                InstagramCommentAction.Reply when text.Length > 0 => new ReplyComment(id, text),
                InstagramCommentAction.ReplyPrivately when text.Length > 0 => new PrivateReply(id, text, change.Interactive),
                InstagramCommentAction.Hide => new ModerateComment(id, Hidden: true),
                InstagramCommentAction.Unhide => new ModerateComment(id, Hidden: false),
                InstagramCommentAction.Delete => new DeleteComment(id),
                InstagramCommentAction.Like => new ModerateComment(id, Liked: true),
                InstagramCommentAction.Unlike => new ModerateComment(id, Liked: false),
                _ => null
            },
            _ => null
        };
        if (command is null)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.comments.change:{change.RequestId:N}",
                command, cancellationToken);
            return new InstagramPublishReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error));
        }
    }

    private bool CrossSite() => Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site";
    private static bool ValidId(string? value, int maximum) =>
        value is { Length: > 0 } && value.Length <= maximum &&
        value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' or '.' or ':' or '%');
    private static bool ValidPage(string? cursor, int limit) => cursor?.Length is not > 4096 && limit is >= 1 and <= 100;
    private static int ProviderStatus(SocialProviderException error) => error.Code switch
    {
        "command_intent_conflict" or "instagram_connection_required" or "reconnect_required" => 409,
        "instagram_comment_not_found" or "resource_not_found" => 404,
        "instagram_comment_scope_mismatch" => 503,
        "insufficient_permissions" or "platform_beta_restricted" or "instagram_likes_require_facebook_login" => 403,
        "rate_limited" => 429,
        _ => error.Details?.RefusedBeforeExecution == true ? 400 : 503
    };
}
