using System.Text.Json.Serialization;

namespace Vitreum.Social;

internal interface IZernioConnectionAdministration
{
    ZernioConnectionState GetConnection(string connectionId);
    ZernioConnectionState CompleteConnection(string connectionId, IReadOnlyList<string> optionIds);
    ZernioAccountCapabilities GetAccountCapabilities(string accountId);

    InstagramProviderResult ListProfiles(SocialPageRequest page, ZernioProfileFilter? filter = null);
    InstagramProviderResult GetProfile(string profileId);
    InstagramProviderResult UpdateProfile(string profileId, InstagramProviderUpdateProfileRequest request);
    InstagramProviderResult ListAccounts(string profileId, SocialPageRequest page);
    InstagramProviderResult CreateConnectionCode(string connectionId, InstagramProviderCreateConnectionCodeRequest request);

    ZernioConnectionSettings GetConnectionSettings();
    ZernioConnectionSettings ApplyConfiguredBranding();

    ZernioPage<ZernioOAuthApp> ListOAuthApps(string? cursor = null);
    ZernioOAuthApp CreateOAuthApp(ZernioOAuthAppWrite request);
    ZernioOAuthApp GetOAuthApp(string appId);
    ZernioOAuthApp UpdateOAuthApp(string appId, ZernioOAuthAppUpdate request);
    ZernioOAuthApp CheckOAuthApp(string appId);
    void DeleteOAuthApp(string appId);

    ZernioPage<ZernioConnectionInvite> ListConnectionInvites(string? cursor = null);
    ZernioConnectionInvite CreateConnectionInvite(ZernioConnectionInviteWrite request);
    ZernioConnectionInvite GetConnectionInvite(string inviteId);
    void DeleteConnectionInvite(string inviteId);

    ZernioPage<ZernioConnectionDomain> ListConnectionDomains(string? cursor = null);
    ZernioConnectionDomain CreateConnectionDomain(string hostname);
    ZernioConnectionDomain GetConnectionDomain(string domainId);
    ZernioConnectionDomain UpdateConnectionDomain(string domainId, bool connectEnabled);
    ZernioConnectionDomain CheckConnectionDomain(string domainId);
    void DeleteConnectionDomain(string domainId);
}

internal sealed record ZernioConnectionState(
    string Id,
    string Platform,
    string ProfileId,
    string Status,
    string? AuthUrl,
    IReadOnlyList<string> AccountIds);

internal sealed record ZernioAccountCapabilities(
    string AccountId,
    string Platform,
    bool Usable,
    string? UnusableReason,
    bool PostingAvailable,
    bool MessagingAvailable,
    bool CommentsAvailable,
    IReadOnlyList<string> CommentActions,
    bool MentionsAvailable,
    bool MessagingProfileAvailable,
    bool AnalyticsAvailable);

internal sealed record ZernioConnectionSettings(
    bool ShowByDefault,
    string? BrandName,
    string? LogoUrl);

internal sealed record ZernioOAuthApp(
    string Id,
    string Platform,
    string Label,
    string ClientId,
    string Status,
    string RedirectUri,
    bool CallbackOnConnectDomain);

internal sealed record ZernioOAuthAppWrite(
    string Label,
    string Platform,
    string ClientId,
    string ClientSecret,
    IReadOnlyList<string> ScopeAreas,
    bool CallbackOnConnectDomain,
    string? MetaAppId = null,
    string? MetaAppSecret = null);

internal sealed record ZernioOAuthAppUpdate(
    string? Label = null,
    string? ClientSecret = null,
    IReadOnlyList<string>? ScopeAreas = null,
    bool? CallbackOnConnectDomain = null,
    string? MetaAppId = null,
    string? MetaAppSecret = null);

internal sealed record ZernioConnectionInvite(
    string Id,
    string Platform,
    string ProfileId,
    string? AccountId,
    string? LoginMethod,
    string Status,
    string InviteUrl,
    DateTimeOffset ExpiresAt);

internal sealed record ZernioConnectionInviteWrite(
    string ProfileId,
    string LoginMethod,
    string? AccountId = null,
    int ExpiresInDays = 7);

internal sealed record ZernioConnectionDomain(
    string Id,
    string Hostname,
    string Status,
    bool ConnectEnabled,
    bool OwnershipVerified,
    IReadOnlyList<ZernioDnsRecord> Records);

internal sealed record ZernioDnsRecord(string Type, string Name, string Host, string Value);

internal sealed record ZernioPage<T>(IReadOnlyList<T> Data, string? NextCursor, bool HasMore);

internal sealed class ZernioConnectionDto
{
    public string Id { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string ProfileId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? AuthUrl { get; set; }
    public List<string> AccountIds { get; set; } = [];
}

internal sealed class ZernioAccountDto
{
    public string Id { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string ProfileId { get; set; } = string.Empty;
    public string PlatformUserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

internal sealed class ZernioAccountHealthDto
{
    public string Status { get; set; } = string.Empty;
    public bool NeedsReconnect { get; set; }
    public bool TokenValid { get; set; }
    public ZernioProviderErrorDto? ProviderError { get; set; }
}

internal sealed class ZernioProviderErrorDto
{
    public string Code { get; set; } = string.Empty;
    public string Error { get; set; } = string.Empty;
    public string? Message { get; set; }
    public string? Subcode { get; set; }
}

internal sealed class ZernioAccountCapabilitiesDto
{
    public string AccountId { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public bool Usable { get; set; }
    public string? UnusableReason { get; set; }
    public ZernioAvailabilityDto Posting { get; set; } = new();
    public ZernioInboxCapabilitiesDto Inbox { get; set; } = new();
    public ZernioAvailabilityDto MessagingProfile { get; set; } = new();
    public ZernioAvailabilityDto Analytics { get; set; } = new();
}

internal class ZernioAvailabilityDto
{
    public bool Available { get; set; }
}

internal sealed class ZernioInboxCapabilitiesDto
{
    public ZernioAvailabilityDto Messages { get; set; } = new();
    public ZernioCommentCapabilitiesDto Comments { get; set; } = new();
    public ZernioAvailabilityDto Mentions { get; set; } = new();
}

internal sealed class ZernioCommentCapabilitiesDto : ZernioAvailabilityDto
{
    public List<string> Actions { get; set; } = [];
}

internal sealed class ZernioConnectionSettingsDto
{
    public ZernioWelcomeScreenDto WelcomeScreen { get; set; } = new();
}

internal sealed class ZernioWelcomeScreenDto
{
    public bool ShowByDefault { get; set; }
    public string? BrandName { get; set; }
    public string? LogoUrl { get; set; }
}

internal sealed class ZernioOAuthAppDto
{
    public string Id { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public bool CallbackOnConnectDomain { get; set; }
}

internal sealed class ZernioConnectionInviteDto
{
    public string Id { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string ProfileId { get; set; } = string.Empty;
    public string? AccountId { get; set; }
    public string? LoginMethod { get; set; }
    public string Status { get; set; } = string.Empty;
    public string InviteUrl { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
}

internal sealed class ZernioConnectionDomainDto
{
    public string Id { get; set; } = string.Empty;
    public string Hostname { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool ConnectEnabled { get; set; }
    public bool OwnershipVerified { get; set; }
    public List<ZernioDnsRecordDto> Records { get; set; } = [];
}

internal sealed class ZernioDnsRecordDto
{
    public string Type { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

internal sealed class ZernioListDto<T>
{
    public List<T> Data { get; set; } = [];
    public ZernioPaginationDto Pagination { get; set; } = new();
}

internal sealed class ZernioPaginationDto
{
    public string? NextCursor { get; set; }
    public bool HasMore { get; set; }
}
