using Microsoft.AspNetCore.Mvc;
using Vitreum.Identity;
using Vitreum.Social;
using Volo.Abp.AspNetCore.Mvc;

namespace Vitreum.Admin;

public sealed record InstagramAccountPermissionStatus(string Scope, bool Granted, bool Required);
public sealed record InstagramAccountHealthReport(string Status, bool TokenValid, string? TokenExpiresAt, bool CanPost,
    bool AnalyticsSupported, bool CanFetchAnalytics, bool NeedsReconnect, bool MessagingRestricted, string? MessagingPausedUntil,
    bool PublishingBlocked, string? PublishingRestriction, string? LastAnalyticsSyncAt, IReadOnlyList<string> Issues,
    IReadOnlyList<string> MissingPermissions, IReadOnlyList<string> Recommendations, IReadOnlyList<InstagramAccountPermissionStatus> Permissions);
public sealed record InstagramAccountFeature(string Name, bool Available, string? UnavailableReason, IReadOnlyList<string>? Options = null);
public sealed record InstagramMissingCapability(string Capability, string Reason, IReadOnlyList<string> Scopes);
public sealed record InstagramPublishingCapabilities(
    IReadOnlyList<string> PostTypes, long? MaxTextLength, string? TextCounting, long? MaxTextBytes,
    long? MaxMedia, long? MaxMediaWithVideo, long? MaxFirstCommentLength, long? MaxPollOptions,
    long? MaxPollOptionLength, long? DailyScheduleLimit, long? SchedulingExpirySeconds);
public sealed record InstagramAccountCapabilityReport(string? AccountType, bool Usable, string? UnusableReason,
    InstagramPublishingCapabilities Publishing, IReadOnlyList<InstagramAccountFeature> Features, IReadOnlyList<InstagramMissingCapability> Missing);
public sealed record InstagramDeliverySubscription(bool AppSubscribed, IReadOnlyList<string> SubscribedFields, IReadOnlyList<string> MissingFields);
public sealed record InstagramDeliveryRepairRequest(Guid RequestId);
public sealed record InstagramDeliveryRepairReceipt(string State);

public sealed record InstagramAccountSettingsRequest(Guid RequestId, string? DisplayName = null, string? Username = null);
public sealed record InstagramAccountSettingsReceipt(string State);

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

    [HttpGet("capabilities")]
    public async Task<ActionResult<InstagramAccountCapabilityReport>> Capabilities(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new AccountCapabilities(), cancellationToken: cancellationToken);
            var account = result.RequirePayload<InstagramProviderAccountCapabilities>();
            var posting = account.Posting;
            return new InstagramAccountCapabilityReport(account.AccountType?.Value, account.Usable, account.UnusableReason?.Value, new(
                posting.PostTypes.Select(post => post.Type).ToArray(), posting.Text?.MaxLength, posting.Text?.Counting.Value,
                posting.Text?.MaxBytes, posting.Media.MaxItems, posting.Media.MaxItemsWithVideo, posting.FirstComment.MaxLength,
                posting.Polls.MaxOptions, posting.Polls.OptionMaxLength, posting.Scheduling?.DailyCap, posting.Scheduling?.FailsAfterSeconds),
                [
                    new("Publishing", posting.Available, posting.UnavailableReason?.Value),
                    new("First comments", posting.FirstComment.Available, posting.FirstComment.UnavailableReason?.Value),
                    new("Polls", posting.Polls.Available, posting.Polls.UnavailableReason?.Value),
                    new("Custom thumbnails", posting.Thumbnails.Available, posting.Thumbnails.UnavailableReason?.Value),
                    new("Edit post details", posting.MetadataEdits.Available, posting.MetadataEdits.UnavailableReason?.Value),
                    new("Direct messages", account.Inbox.Messages.Available, account.Inbox.Messages.UnavailableReason?.Value),
                    new("Comments", account.Inbox.Comments.Available, account.Inbox.Comments.UnavailableReason?.Value,
                        account.Inbox.Comments.Actions.Select(action => action.Value).ToArray()),
                    new("Mentions", account.Inbox.Mentions.Available, account.Inbox.Mentions.UnavailableReason?.Value),
                    new("Messaging profile", account.MessagingProfile.Available, account.MessagingProfile.UnavailableReason?.Value,
                        account.MessagingProfile.Fields),
                    new("Analytics", account.Analytics.Available, account.Analytics.UnavailableReason?.Value, account.Analytics.Metrics),
                    new("Ads", account.Ads.Available, account.Ads.UnavailableReason?.Value,
                        account.Ads.AdsPlatform is { } adsPlatform ? [adsPlatform] : null)
                ],
                account.Missing.Select(item => new InstagramMissingCapability(item.Capability, item.Reason.Value, item.Scopes)).ToArray());
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("event-delivery")]
    public async Task<ActionResult<InstagramDeliverySubscription>> ReadEventDelivery(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId, new WebhookSubscription(), cancellationToken: cancellationToken);
            var subscription = result.RequirePayload<InstagramProviderWebhookSubscription>().Option2;
            if (subscription is null)
                return StatusCode(503);
            return new InstagramDeliverySubscription(subscription.AppSubscribed, subscription.SubscribedFields, subscription.MissingFields);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpPost("event-delivery/repairs")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramDeliveryRepairReceipt>> RepairEventDelivery(
        [FromBody] InstagramDeliveryRepairRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty)
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId, $"admin.customer.event-delivery-repair:{request.RequestId:N}",
                new RepairWebhookSubscription(), cancellationToken);
            return new InstagramDeliveryRepairReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpPatch("settings")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramAccountSettingsReceipt>> UpdateSettings(
        [FromBody] InstagramAccountSettingsRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (request.RequestId == Guid.Empty || (request.DisplayName is null && request.Username is null) ||
            request.DisplayName is { } display && (string.IsNullOrWhiteSpace(display) || display.Length > 255) ||
            request.Username is { } username && (string.IsNullOrWhiteSpace(username) || username.Length > 255))
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.account-settings:{request.RequestId:N}",
                new UpdateAccountSettings(request.DisplayName, request.Username), cancellationToken);
            return new InstagramAccountSettingsReceipt(result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    [HttpGet("contacts/{userId}")]
    public async Task<ActionResult<InstagramInboxContact>> Contact(string userId, [FromQuery] bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null)
            return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
            return StatusCode(403);
        if (userId.Length is < 1 or > 30 || !userId.All(char.IsAsciiDigit))
            return BadRequest();
        try
        {
            var result = await operations.ReadAsync(principal.Value.TenantId,
                new AccountRelationship(UserId: userId, Refresh: refresh), cancellationToken: cancellationToken);
            var contact = result.RequirePayload<InstagramProviderAccountRelationship>();
            return new InstagramInboxContact(contact.Username, contact.Name, contact.IsFollower, contact.IsFollowedByAccount,
                contact.FollowerCount, contact.IsVerified, contact.UnavailableReason);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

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
                    live.Permissions.Posting.Select(scope => new InstagramAccountPermissionStatus(scope.Scope, scope.Granted, scope.Required))
                        .Concat(live.Permissions.Analytics.Select(scope => new InstagramAccountPermissionStatus(scope.Scope, scope.Granted, scope.Required)))
                        .Concat(live.Permissions.Optional.Select(scope => new InstagramAccountPermissionStatus(scope.Scope, scope.Granted, scope.Required)))
                        .Distinct().ToArray()),
                _ => StatusCode(503)
            };
        }
        catch (SocialProviderException error)
        {
            return StatusCode(ProviderStatus(error.Code));
        }
    }

    private static int ProviderStatus(string code) => code switch
    {
        "instagram_connection_required" or "reconnect_required" or "command_intent_conflict" => 409,
        "instagram_webhook_subscription_unavailable" => 422,
        "insufficient_permissions" => 403,
        "rate_limited" or "provider_rate_limited" => 429,
        _ => 503
    };
}
