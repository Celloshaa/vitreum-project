using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramTrackingWindow(string Id, string PostId, string PlatformPostId, string Status, string StartsAt,
    string EndsAt, string? FinalReadAt, string? CompletionReason, string RequestedBy, string? UpdatedAt, IReadOnlyList<InstagramMetricValue> Metrics);
public sealed record InstagramTrackingRequest(Guid RequestId, string? PostId, string? Url, int? Days, string? RequestedBy, bool NativeId = false);
public sealed record InstagramTrackingCancellation(Guid RequestId);
public sealed record InstagramTrackingReceipt(string State, string? WindowId, string? ImportJobId);

[ApiController]
[Route("api/admin/instagram/tracking")]
public sealed class InstagramTrackingController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public Task<ActionResult<SocialPage<InstagramTrackingWindow>>> List([FromQuery] string? cursor,
        [FromQuery] InstagramPostWindowStatus? status, [FromQuery] int limit = 25, CancellationToken cancellationToken = default) =>
        ForTenant(cursor?.Length is not > 4096 && limit is >= 1 and <= 100, async tenantId =>
        {
            var result = await operations.ReadAsync(tenantId, new PostWindows(status), new(cursor, limit), cancellationToken);
            var page = result.RequirePayload<InstagramProviderListPostWindowsResponse>();
            return new SocialPage<InstagramTrackingWindow>(page.Data.Select(View).ToArray(),
                page.Pagination.HasMore ? page.Pagination.NextCursor : null);
        }, cancellationToken);

    [HttpGet("{windowId}")]
    public Task<ActionResult<InstagramTrackingWindow>> Get(string windowId, CancellationToken cancellationToken) =>
        ForTenant(ValidId(windowId), async tenantId =>
        {
            var result = await operations.ReadAsync(tenantId, new PostWindow(windowId), cancellationToken: cancellationToken);
            return View(result.RequirePayload<InstagramProviderPostWindow>());
        }, cancellationToken);

    [HttpPost]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramTrackingReceipt>> Open([FromBody] InstagramTrackingRequest request, CancellationToken cancellationToken)
    {
        var url = request.Url is null ? null : InstagramExternalPostsController.InstagramPostLink(request.Url);
        var label = request.RequestedBy?.Trim() ?? "vitreum";
        var validPost = request.PostId is { } id && ValidId(id);
        return ForTenant(request.RequestId != Guid.Empty && (request.Url is null ? validPost : request.PostId is null && url is not null) &&
            request.Days is not (< 1 or > 90) && label.Length is >= 1 and <= 100, async tenantId =>
        {
            var result = await operations.ExecuteAsync(tenantId, $"admin.customer.post-tracking:{request.RequestId:N}",
                new CreatePostWindow(request.PostId, url, request.Days, label, request.NativeId), cancellationToken);
            return new InstagramTrackingReceipt(result.State, result.State == "succeeded" ? result.ResourceId : null,
                result.State == "awaiting_post_sync" ? result.ResourceId : null);
        }, cancellationToken);
    }

    [HttpPost("{windowId}/cancellation")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramTrackingReceipt>> Cancel(string windowId, [FromBody] InstagramTrackingCancellation request,
        CancellationToken cancellationToken) =>
        ForTenant(ValidId(windowId) && request.RequestId != Guid.Empty, async tenantId =>
        {
            var result = await operations.ExecuteAsync(tenantId, $"admin.customer.post-tracking-cancel:{request.RequestId:N}",
                new DeletePostWindow(windowId), cancellationToken);
            return new InstagramTrackingReceipt(result.State, result.ResourceId, null);
        }, cancellationToken);

    private static InstagramTrackingWindow View(InstagramProviderPostWindow window) =>
        new(window.Id, window.PostId, window.PlatformPostId, window.Status.Value, window.StartsAt, window.EndsAt, window.FinalReadAt,
            window.CompletionReason?.Value, window.RequestedBy, window.Latest?.SyncedAt,
            window.Latest is { } metrics
                ? [new("views", metrics.Views), new("likes", metrics.Likes), new("comments", metrics.Comments),
                    new("shares", metrics.Shares), new("saves", metrics.Saves)]
                : []);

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
                "instagram_tracking_window_invalid" or "instagram_tracking_status_invalid" => 400,
                "instagram_tracking_post_not_found" or "instagram_tracking_window_not_found" or "provider_not_found" => 404,
                "instagram_connection_required" or "command_intent_conflict" or "provider_conflict" => 409,
                "provider_credentials_invalid" => 403,
                "provider_rate_limited" => 429,
                _ => 503
            });
        }
    }

    private static bool ValidId(string value) =>
        value.Length is >= 1 and <= 256 && value.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' or ':');
}
