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

public sealed record InstagramConnectionInvitation(string Id, string? AccountId, string? LoginMethod, string Status,
    string InviteUrl, string ExpiresAt, string? UsedAt, string CreatedAt);
public sealed record InstagramConnectionInvitationPage(IReadOnlyList<InstagramConnectionInvitation> Items, string? NextCursor, bool HasMore);
public sealed record InstagramConnectionInvitationRequest(Guid RequestId, InstagramConnectionLogin Login = InstagramConnectionLogin.Instagram,
    int ExpiresInDays = 7, bool Reconnect = false);
public sealed record InstagramConnectionInvitationRevokeRequest(Guid RequestId);
public sealed record InstagramConnectionInvitationReceipt(string? Id, string State);
public sealed record InstagramBusinessPartner(string BusinessId, string? Name, IReadOnlyList<string> Tasks);
public sealed record InstagramConnectedPage(string Id, string? Name, string? BusinessId, string? BusinessName,
    string? InstagramAccountId, string? InstagramUsername);
public sealed record InstagramBusinessPartnerList(InstagramConnectedPage Page, IReadOnlyList<InstagramBusinessPartner> Items);
public sealed record InstagramBusiness(string Id, string? Name, string? VerificationStatus, string? CreatedAt,
    decimal? AdvertiserCount);
public sealed record InstagramBusinessPage(IReadOnlyList<InstagramBusiness> Items, string? NextCursor, bool HasMore);
public sealed record InstagramPageUser(string Id, string? Name, IReadOnlyList<string> Tasks);
public sealed record InstagramConnectionAdAccount(string? Id, string PlatformAdAccountId, string? Name, string? Currency,
    bool Selected, bool? Selectable, string? UnusableReason, string? BillingStatus);
public sealed record InstagramConnectionAdAccountMeta(string? CachedAt, bool PlatformStale, bool Stale, string? StaleSince);
public sealed record InstagramConnectionAdAccountPage(IReadOnlyList<InstagramConnectionAdAccount> Items,
    InstagramConnectionAdAccountMeta Meta);
public sealed record InstagramBusinessPartnerShareRequest(Guid RequestId, string BusinessId, IReadOnlyList<string>? Tasks = null);
public sealed record InstagramBusinessPartnerShareReceipt(string? Id, string State);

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

    [HttpGet("invitations")]
    public async Task<ActionResult<InstagramConnectionInvitationPage>> Invitations([FromQuery] string? cursor = null,
        [FromQuery] int limit = 50, CancellationToken cancellationToken = default)
    {
        var result = await Read(new ConnectionInvitations(), new(cursor, limit), cancellationToken);
        if (result.Error is not null) return result.Error;
        var page = result.Data!.RequirePayload<InstagramProviderListConnectionInvitesResponse>();
        return new InstagramConnectionInvitationPage(page.Data.Where(invite => invite.Platform == "instagram")
            .Select(Invitation).ToArray(), page.Pagination.NextCursor, page.Pagination.HasMore);
    }

    [HttpGet("invitations/{invitationId}")]
    public async Task<ActionResult<InstagramConnectionInvitation>> InvitationDetails(string invitationId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(invitationId) || invitationId.Length > 255) return BadRequest();
        var result = await Read(new ConnectionInvitation(invitationId), new(), cancellationToken);
        return result.Error is not null ? result.Error : Invitation(result.Data!.RequirePayload<InstagramProviderConnectInvite>());
    }

    [HttpGet("business-partners")]
    public async Task<ActionResult<InstagramBusinessPartnerList>> ListBusinessPartners(CancellationToken cancellationToken)
    {
        var result = await Read(new BusinessPartners(), new(), cancellationToken);
        if (result.Error is not null) return result.Error;
        var page = result.Data!.RequirePayload<InstagramProviderListBusinessPartnersResponse>();
        var connected = page.Page;
        return new InstagramBusinessPartnerList(new InstagramConnectedPage(connected.Id, connected.Name,
            connected.Business?.Id, connected.Business?.Name, connected.InstagramAccount?.Id,
            connected.InstagramAccount?.Username),
            page.Data.Select(partner => new InstagramBusinessPartner(partner.BusinessId, partner.Name, partner.Tasks)).ToArray());
    }

    [HttpGet("businesses")]
    public async Task<ActionResult<InstagramBusinessPage>> ListBusinesses([FromQuery] string? cursor = null,
        [FromQuery] int limit = 50, CancellationToken cancellationToken = default)
    {
        var result = await Read(new Businesses(), new(cursor, limit), cancellationToken);
        if (result.Error is not null) return result.Error;
        var page = result.Data!.RequirePayload<InstagramProviderListBusinessesResponse>();
        return new InstagramBusinessPage(page.Data.Select(business => new InstagramBusiness(business.Id, business.Name,
            business.VerificationStatus, business.CreatedAt, business.AdvertiserCount)).ToArray(),
            page.Pagination.NextCursor, page.Pagination.HasMore);
    }

    [HttpGet("businesses/{businessId}/pages/{pageId}/users")]
    public async Task<ActionResult<IReadOnlyList<InstagramPageUser>>> ListBusinessPageUsers(string businessId, string pageId,
        CancellationToken cancellationToken)
    {
        if (!ValidMetaIdentifier(businessId) || !ValidMetaIdentifier(pageId)) return BadRequest();
        var result = await Read(new PageUsers(pageId, businessId), new(), cancellationToken);
        if (result.Error is not null) return result.Error;
        var page = result.Data!.RequirePayload<InstagramProviderListPageUsersResponse>();
        return page.Data.Select(user => new InstagramPageUser(user.Id, user.Name, user.Tasks)).ToArray();
    }

    [HttpGet("ad-accounts")]
    public async Task<ActionResult<InstagramConnectionAdAccountPage>> ListConnectionAdAccounts(
        [FromQuery] bool? selectedOnly = null, [FromQuery] string? adAccountId = null, [FromQuery] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        if (adAccountId is not null && (string.IsNullOrWhiteSpace(adAccountId) || adAccountId.Length > 200) ||
            limit is < 1 or > 1000)
            return BadRequest();
        var result = await Read(new ConnectionAdAccounts(selectedOnly, adAccountId, limit), new(), cancellationToken);
        if (result.Error is not null) return result.Error;
        var page = result.Data!.RequirePayload<InstagramProviderListConnectionAdAccountsResponse>();
        return new InstagramConnectionAdAccountPage(page.Data.Select(account => new InstagramConnectionAdAccount(
            account.Id, account.PlatformAdAccountId, account.Name, account.Currency, account.Selected,
            account.Selectable, account.UnusableReason, account.BillingStatus?.Value)).ToArray(),
            new InstagramConnectionAdAccountMeta(page.Meta.CachedAt, page.Meta.PlatformStale, page.Meta.Stale,
                page.Meta.StaleSince));
    }

    [HttpPost("business-partners")]
    [Consumes("application/json")]
    public async Task<ActionResult<InstagramBusinessPartnerShareReceipt>> CreateBusinessPartnerShare(
        InstagramBusinessPartnerShareRequest request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, cancellationToken);
        if (principal is null) return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() != "same-origin") return StatusCode(403);
        if (request.RequestId == Guid.Empty || !ValidMetaIdentifier(request.BusinessId)) return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.business-partner:{request.RequestId:N}",
                new ShareBusinessPartner(request.BusinessId, request.Tasks), cancellationToken);
            return new InstagramBusinessPartnerShareReceipt(result.ResourceId, result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(error.Code switch
            {
                "instagram_business_share_invalid" or "instagram_business_page_invalid" or
                    "instagram_business_ad_filter_invalid" or "instagram_business_page_not_found" or
                    "invalid_request" or "resource_not_found" or "provider_not_found" => 400,
                "instagram_connection_required" or "reconnect_required" or "command_intent_conflict" => 409,
                "insufficient_permissions" or "platform_not_supported" or "provider_credentials_invalid" => 403,
                "rate_limited" or "provider_rate_limited" => 429,
                _ => 503
            });
        }
    }

    [HttpPost("invitations")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramConnectionInvitationReceipt>> CreateInvitation(InstagramConnectionInvitationRequest request,
        CancellationToken cancellationToken) => WriteInvitation(request.RequestId,
            new CreateConnectionInvitation(request.Login, request.ExpiresInDays, request.Reconnect), cancellationToken);

    [HttpPost("invitations/{invitationId}/revoke")]
    [Consumes("application/json")]
    public Task<ActionResult<InstagramConnectionInvitationReceipt>> RevokeInvitation(string invitationId,
        InstagramConnectionInvitationRevokeRequest request, CancellationToken cancellationToken) =>
        WriteInvitation(request.RequestId, new RevokeConnectionInvitation(invitationId), cancellationToken);

    private async Task<ActionResult<InstagramConnectionInvitationReceipt>> WriteInvitation(Guid requestId, InstagramCommand command, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var principal = await sessions.ResolveAsync(Request, ct);
        if (principal is null) return Unauthorized();
        if (Request.Headers["Sec-Fetch-Site"].ToString() != "same-origin") return StatusCode(403);
        if (requestId == Guid.Empty || command is CreateConnectionInvitation create &&
            (!Enum.IsDefined(create.Login) || create.ExpiresInDays is < 1 or > 30) ||
            command is RevokeConnectionInvitation revoke && (string.IsNullOrWhiteSpace(revoke.InvitationId) || revoke.InvitationId.Length > 255))
            return BadRequest();
        try
        {
            var result = await operations.ExecuteAsync(principal.Value.TenantId,
                $"admin.customer.connection-invitation:{command.GetType().Name}:{requestId:N}", command, ct);
            return new InstagramConnectionInvitationReceipt(result.ResourceId, result.State);
        }
        catch (SocialProviderException error)
        {
            return StatusCode(error.Code switch
            {
                "instagram_connection_required" or "reconnect_required" or "instagram_invitation_not_pending" or "invalid_resource_state" => 409,
                "insufficient_permissions" => 403,
                "rate_limited" or "provider_rate_limited" => 429,
                _ => 503
            });
        }
    }

    private static InstagramConnectionInvitation Invitation(InstagramProviderConnectInvite invite) => new(
        invite.Id, invite.AccountId, invite.LoginMethod, invite.Status.Value, invite.InviteUrl, invite.ExpiresAt, invite.UsedAt, invite.CreatedAt);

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
                "instagram_business_share_invalid" or "instagram_business_page_invalid" or
                    "instagram_business_ad_filter_invalid" or "invalid_request" => 400,
                "instagram_business_page_not_found" or "resource_not_found" or "provider_not_found" => 404,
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
    private static bool ValidMetaIdentifier(string? value) =>
        value is { Length: >= 1 and <= 200 } && value[0] != '0' && value.All(char.IsAsciiDigit);
}
