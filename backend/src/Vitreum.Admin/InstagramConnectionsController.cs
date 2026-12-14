using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramConnectionActivity(string? FirstMessageAt, string? LastMessageAt, string? FirstCommentAt, string? LastCommentAt);
public sealed record InstagramConnectionDetails(string Id, string Username, string? DisplayName, string PlatformUserId,
    string Status, string PlatformStatus, bool Active, bool Enabled, bool NeedsReconnection, string? ParkedAt,
    string? TokenExpiresAt, string? RateLimitedUntil, decimal? FollowersCount, string? FollowersLastUpdated,
    string? ProfilePicture, string? ProfileUrl, string CreatedAt, string UpdatedAt,
    IReadOnlyList<string>? RequestedScopeAreas, IReadOnlyList<string>? Permissions,
    string? ProfileName, InstagramConnectionActivity? InboundActivity);
public sealed record InstagramConnectionPage(IReadOnlyList<InstagramConnectionDetails> Items, string? NextCursor, bool HasMore);
public sealed record InstagramConnectionHealth(string Id, string Username, string? DisplayName, string Status,
    bool NeedsReconnect, bool TokenValid, string? TokenExpiresAt, bool CanPost, bool CanFetchAnalytics,
    bool AnalyticsSupported, IReadOnlyList<string> Issues, string? DisconnectReason, string? UnhealthySince,
    InstagramConnectionActivity? InboundActivity);
public sealed record InstagramConnectionHealthSummary(long Total, long Healthy, long Warning, long Error,
    long NeedsReconnect, string Precision);
public sealed record InstagramConnectionHealthPage(IReadOnlyList<InstagramConnectionHealth> Items, string? NextCursor,
    bool HasMore, InstagramConnectionHealthSummary? Summary);

[ApiController]
[Route("api/admin/instagram/connections")]
public sealed class InstagramConnectionsController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet("current")]
    public async Task<ActionResult<InstagramConnectionDetails>> Current(CancellationToken cancellationToken)
    {
        var result = await Read(new AccountConnection(), new(), cancellationToken);
        return result.Error is not null ? result.Error : Details(result.Data!.RequirePayload<InstagramProviderAccount>());
    }

    [HttpGet]
    public async Task<ActionResult<InstagramConnectionPage>> List([FromQuery] string? status = null,
        [FromQuery] string? search = null, [FromQuery] bool excludeHidden = false, [FromQuery] bool includeOverLimit = false,
        [FromQuery] string? cursor = null, [FromQuery] int limit = 50, CancellationToken cancellationToken = default)
    {
        if (status is not (null or "connected" or "disconnected" or "parked") ||
            search is { Length: < 1 or > 100 } || search is not null && string.IsNullOrWhiteSpace(search))
            return BadRequest();
        var result = await Read(new AccountConnections(status, search, excludeHidden, includeOverLimit), new(cursor, limit), cancellationToken);
        if (result.Error is not null) return result.Error;
        var page = result.Data!.RequirePayload<InstagramProviderListAccountsResponse>();
        return new InstagramConnectionPage(page.Data.Select(Details).ToArray(), page.Pagination.NextCursor, page.Pagination.HasMore);
    }

    [HttpGet("health")]
    public async Task<ActionResult<InstagramConnectionHealthPage>> Health([FromQuery] string? status = null,
        [FromQuery] bool includeSummary = false, [FromQuery] string? cursor = null, [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
    {
        if (status is not (null or "healthy" or "warning" or "error")) return BadRequest();
        var result = await Read(new AccountHealth(status, includeSummary), new(cursor, limit), cancellationToken);
        if (result.Error is not null) return result.Error;
        var page = result.Data!.RequirePayload<InstagramProviderListAccountHealthResponse>();
        return new InstagramConnectionHealthPage(page.Data.Select(account => new InstagramConnectionHealth(
            account.Id, account.Username, account.DisplayName, account.Status.Value, account.NeedsReconnect,
            account.TokenValid, account.TokenExpiresAt, account.CanPost, account.CanFetchAnalytics, account.AnalyticsSupported,
            account.Issues, account.DisconnectReason, account.UnhealthySince, Activity(account.InboundActivity))).ToArray(),
            page.Pagination.NextCursor, page.Pagination.HasMore, page.Summary is { } summary ? new(
                summary.Total, summary.Healthy, summary.Warning, summary.Error, summary.NeedsReconnect, summary.Precision.Value) : null);
    }

    private async Task<(InstagramProviderResult? Data, ActionResult? Error)> Read(InstagramRead request, SocialPageRequest page, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, ct);
        if (principal is null) return (null, Unauthorized());
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site") return (null, StatusCode(403));
        if (page.Size is < 1 or > 100 || page.Cursor is { Length: 0 or > 4096 }) return (null, BadRequest());
        try { return (await operations.ReadAsync(principal.Value.TenantId, request, page, ct), null); }
        catch (SocialProviderException error)
        {
            return (null, StatusCode(error.Code switch
            {
                "instagram_connection_required" or "reconnect_required" => 409,
                "insufficient_permissions" => 403,
                "rate_limited" or "provider_rate_limited" => 429,
                _ => 503
            }));
        }
    }

    private static InstagramConnectionDetails Details(InstagramProviderAccount account) => new(
        account.Id, account.Username, account.DisplayName, account.PlatformUserId, account.Status.Value,
        account.PlatformStatus.Value, account.IsActive, account.IsEnabled, account.NeedsReconnection, account.ParkedAt,
        account.TokenExpiresAt, account.RateLimitedUntil, account.FollowersCount, account.FollowersLastUpdated,
        account.ProfilePicture, account.ProfileUrl, account.CreatedAt, account.UpdatedAt, account.RequestedScopeAreas,
        account.Permissions, account.Profile?.Name, Activity(account.InboundActivity));
    private static InstagramConnectionActivity? Activity(InstagramProviderAccountInboundActivity? activity) => activity is null ? null : new(
        activity.FirstMessageAt, activity.LastMessageAt, activity.FirstCommentAt, activity.LastCommentAt);
}
