using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramAccountPermission(string Scope, bool Granted, bool Required);
public sealed record InstagramAccountHealthReport(string Status, bool TokenValid, string? TokenExpiresAt, bool CanPost,
    bool AnalyticsSupported, bool CanFetchAnalytics, bool NeedsReconnect, bool MessagingRestricted, string? MessagingPausedUntil,
    bool PublishingBlocked, string? PublishingRestriction, string? LastAnalyticsSyncAt, IReadOnlyList<string> Issues,
    IReadOnlyList<string> MissingPermissions, IReadOnlyList<string> Recommendations, IReadOnlyList<InstagramAccountPermission> Permissions);

[ApiController]
[Route("api/admin/instagram/account-health")]
public sealed class InstagramAccountHealthController(VitreumRequestSession sessions, AdminInstagramOperations operations) : AbpControllerBase
{
    [HttpGet]
    public Task<ActionResult<InstagramAccountHealthReport>> Get(CancellationToken cancellationToken) =>
        Read(new BoundAccountHealth(), cancellationToken);

    [HttpPost("checks")]
    public Task<ActionResult<InstagramAccountHealthReport>> Check(CancellationToken cancellationToken) =>
        Read(new CheckAccountHealth(), cancellationToken);

    private async Task<ActionResult<InstagramAccountHealthReport>> Read(InstagramRead request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, request, cancellationToken: cancellationToken);
            return result.Payload switch
            {
                InstagramProviderAccountHealth stored => new InstagramAccountHealthReport(
                    stored.Status.Value, stored.TokenValid, stored.TokenExpiresAt, stored.CanPost, stored.AnalyticsSupported,
                    stored.CanFetchAnalytics, stored.NeedsReconnect, stored.MessagingRestriction is not null,
                    stored.MessagingRestriction?.PausedUntil, stored.PublishingRestriction?.BlocksPublishNow == true,
                    stored.PublishingRestriction?.Reason.Value, stored.AnalyticsSync?.LastSyncedAt, stored.Issues, [], [], []),
                InstagramProviderAccountHealthCheck live => new InstagramAccountHealthReport(
                    live.Status.Value, live.TokenStatus.Valid, live.TokenStatus.ExpiresAt, live.Permissions.CanPost,
                    live.Permissions.AnalyticsSupported, live.Permissions.CanFetchAnalytics, !live.TokenStatus.Valid,
                    live.MessagingRestriction is not null, live.MessagingRestriction?.PausedUntil,
                    live.PublishingRestriction?.BlocksPublishNow == true, live.PublishingRestriction?.Reason.Value,
                    live.AnalyticsSync?.LastSyncedAt, live.Issues, live.Permissions.MissingRequired, live.Recommendations,
                    live.Permissions.Posting.Select(scope => new InstagramAccountPermission(scope.Scope, scope.Granted, scope.Required))
                        .Concat(live.Permissions.Analytics.Select(scope => new InstagramAccountPermission(scope.Scope, scope.Granted, scope.Required)))
                        .Concat(live.Permissions.Optional.Select(scope => new InstagramAccountPermission(scope.Scope, scope.Granted, scope.Required)))
                        .Distinct().ToArray()),
                _ => StatusCode(503)
            };
        }
        catch (SocialProviderException error)
        {
            return StatusCode(error.Code switch
            {
                "instagram_connection_required" or "reconnect_required" => 409,
                "insufficient_permissions" => 403,
                "rate_limited" => 429,
                _ => 503
            });
        }
    }
}
