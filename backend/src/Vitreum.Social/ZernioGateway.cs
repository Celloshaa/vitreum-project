using System.Net;
using System.Text.Json;

namespace Vitreum.Social;

internal interface IZernioGateway
{
    string CreateProfile(string name, string idempotencyKey);

    string GetInstagramAuthorizationUrl(
        string profileId,
        string redirectUrl,
        string? reconnectAccountId,
        string? expectedPlatformUserId);

    InstagramConnectedAccount? GetInstagramAccount(string profileId, string accountId);

    void DisconnectAccount(string accountId);
}

internal sealed class ZernioGatewayException : Exception
{
    internal ZernioGatewayException(
        string code,
        HttpStatusCode? statusCode = null,
        string? providerCode = null,
        string? providerRequestId = null,
        bool retryable = false,
        JsonElement? providerError = null,
        string? operationId = null,
        Exception? innerException = null,
        TimeSpan? retryAfter = null,
        string? providerSubcode = null,
        string? providerType = null,
        string? providerMessage = null)
        : base(providerMessage ?? code, innerException)
    {
        RetryAfter = retryAfter;
        Code = code;
        StatusCode = statusCode;
        ProviderCode = providerCode;
        ProviderRequestId = providerRequestId;
        Retryable = retryable;
        ProviderError = providerError;
        OperationId = operationId;
        ProviderSubcode = providerSubcode;
        ProviderType = providerType;
        ProviderMessage = providerMessage;
    }

    internal TimeSpan? RetryAfter { get; }
    internal string Code { get; }
    internal HttpStatusCode? StatusCode { get; }
    internal string? ProviderCode { get; }
    internal string? ProviderSubcode { get; }
    internal string? ProviderType { get; }
    internal string? ProviderMessage { get; }
    internal string? ProviderRequestId { get; }
    internal bool Retryable { get; }
    internal JsonElement? ProviderError { get; }
    internal string? OperationId { get; }
}

internal sealed class ZernioRestV2Gateway : IZernioGateway, IZernioConnectionAdministration
{
    private static readonly string[] InstagramScopes =
    [
        "posting",
        "analytics",
        "comments",
        "messaging",
        "comments_read",
        "messaging_read"
    ];

    private readonly ZernioV2Client _client;
    private readonly ZernioV2Contract _contract;
    private readonly object _connectionExperienceLock = new();
    private bool _connectionExperienceReady;

    public ZernioRestV2Gateway(ZernioV2Client client, ZernioV2Contract contract)
    {
        _client = client;
        _contract = contract;
    }

    public string CreateProfile(string name, string idempotencyKey)
    {
        var profile = _client.Send<ZernioProfileDto>(
            HttpMethod.Post,
            "/profiles",
            "createProfile",
            new { name },
            idempotencyKey);

        return !string.IsNullOrWhiteSpace(profile.Id)
            ? profile.Id
            : throw new ZernioGatewayException("provider_contract", providerCode: "missing_profile_id");
    }

    public string GetInstagramAuthorizationUrl(
        string profileId,
        string redirectUrl,
        string? reconnectAccountId,
        string? expectedPlatformUserId)
    {
        EnsureConfiguredConnectionExperience();

        // expectedPlatformUserId is deliberately enforced by Vitreum after callback. API v2 has
        // no corresponding field and rejects unknown fields.
        _ = expectedPlatformUserId;

        var body = Compact(new Dictionary<string, object?>
        {
            ["platform"] = "instagram",
            ["profileId"] = profileId,
            ["redirectUrl"] = redirectUrl,
            ["reconnectAccountId"] = reconnectAccountId,
            ["scopes"] = InstagramScopes,
            ["loginMethod"] = _contract.InstagramLoginMethod
        });

        var connection = _client.Send<ZernioConnectionDto>(
            HttpMethod.Post,
            "/connections",
            "createConnection",
            body);

        if (string.IsNullOrWhiteSpace(connection.AuthUrl))
        {
            throw new ZernioGatewayException(
                "provider_contract",
                providerCode: "missing_auth_url");
        }

        if (_contract.ConnectDomainHost is { } expectedHost &&
            (!Uri.TryCreate(connection.AuthUrl, UriKind.Absolute, out var authUri) ||
             !string.Equals(authUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
             !string.Equals(authUri.Host, expectedHost, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ZernioGatewayException(
                "provider_contract",
                providerCode: "connect_domain_auth_url_mismatch");
        }

        return connection.AuthUrl;
    }

    public InstagramConnectedAccount? GetInstagramAccount(string profileId, string accountId)
    {
        var escapedAccountId = Uri.EscapeDataString(accountId);
        var account = _client.TryGet<ZernioAccountDto>(
            $"/accounts/{escapedAccountId}",
            "getAccount");

        if (account is null ||
            !string.Equals(account.Platform, "instagram", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(account.ProfileId, profileId, StringComparison.Ordinal))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(account.PlatformUserId) ||
            string.IsNullOrWhiteSpace(account.Username))
        {
            throw new ZernioGatewayException("provider_contract", providerCode: "invalid_account_identity");
        }

        var health = _client.Send<ZernioAccountHealthDto>(
            HttpMethod.Get,
            $"/accounts/{escapedAccountId}/health",
            "getAccountHealth");

        var providerError = health.ProviderError is null
            ? null
            : new ProviderAccountError(
                health.ProviderError.Code,
                health.ProviderError.Subcode,
                health.ProviderError.Error,
                health.ProviderError.Message);

        var healthy =
            string.Equals(account.Status, "connected", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(health.Status, "healthy", StringComparison.OrdinalIgnoreCase) &&
            health.TokenValid &&
            !health.NeedsReconnect;

        return new InstagramConnectedAccount(
            account.Id,
            account.PlatformUserId,
            account.Username,
            healthy,
            new InstagramConnectedAccountHealth(
                health.Status,
                health.TokenValid,
                health.NeedsReconnect,
                providerError));
    }

    public void DisconnectAccount(string accountId)
    {
        try
        {
            _client.Send<JsonElement>(
                HttpMethod.Delete,
                $"/accounts/{Uri.EscapeDataString(accountId)}",
                "deleteAccount",
                idempotencyKey: $"vitreum-disconnect-v2:{accountId}");
        }
        catch (ZernioGatewayException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            // Provider disconnect is already complete.
        }
    }

    public ZernioConnectionState GetConnection(string connectionId)
    {
        var dto = _client.Send<ZernioConnectionDto>(
            HttpMethod.Get,
            $"/connections/{Uri.EscapeDataString(connectionId)}",
            "getConnection");
        EnsureInstagram(dto.Platform, "connection");
        return Map(dto);
    }

    public ZernioConnectionState CompleteConnection(
        string connectionId,
        IReadOnlyList<string> optionIds)
    {
        if (optionIds.Count == 0)
        {
            throw new ArgumentException("At least one provider option id is required.", nameof(optionIds));
        }

        var dto = _client.Send<ZernioConnectionDto>(
            HttpMethod.Post,
            $"/connections/{Uri.EscapeDataString(connectionId)}/complete",
            "completeConnection",
            new { optionIds });
        EnsureInstagram(dto.Platform, "connection");
        return Map(dto);
    }

    public ZernioAccountCapabilities GetAccountCapabilities(string accountId)
    {
        var dto = _client.Send<ZernioAccountCapabilitiesDto>(
            HttpMethod.Get,
            $"/accounts/{Uri.EscapeDataString(accountId)}/capabilities",
            "getAccountCapabilities");

        EnsureInstagram(dto.Platform, "account capabilities");

        return new ZernioAccountCapabilities(
            dto.AccountId,
            dto.Platform,
            dto.Usable,
            dto.UnusableReason,
            dto.Posting.Available,
            dto.Inbox.Messages.Available,
            dto.Inbox.Comments.Available,
            dto.Inbox.Comments.Actions,
            dto.Inbox.Mentions.Available,
            dto.MessagingProfile.Available,
            dto.Analytics.Available);
    }

    public InstagramProviderResult ListProfiles(SocialPageRequest page)
    {
        page.Validate();
        var response = _client.Send<JsonElement>(
            HttpMethod.Get,
            WithPage("/profiles", page),
            "listProfiles");
        return ProjectProviderResponse("listProfiles", response);
    }

    public InstagramProviderResult GetProfile(string profileId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        var response = _client.Send<JsonElement>(
            HttpMethod.Get,
            $"/profiles/{Uri.EscapeDataString(profileId)}",
            "getProfile");
        return ProjectProviderResponse("getProfile", response);
    }

    public InstagramProviderResult UpdateProfile(
        string profileId,
        InstagramProviderUpdateProfileRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        ArgumentNullException.ThrowIfNull(request);
        var response = _client.Send<JsonElement>(
            HttpMethod.Patch,
            $"/profiles/{Uri.EscapeDataString(profileId)}",
            "updateProfile",
            request);
        return ProjectProviderResponse("updateProfile", response);
    }

    public InstagramProviderResult ListAccounts(string profileId, SocialPageRequest page)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        page.Validate();
        var response = _client.Send<JsonElement>(
            HttpMethod.Get,
            WithPage(
                "/accounts",
                page,
                ("profileId", profileId),
                ("platform", "instagram")),
            "listAccounts");
        return ProjectProviderResponse("listAccounts", response);
    }

    public InstagramProviderResult CreateConnectionCode(
        string connectionId,
        InstagramProviderCreateConnectionCodeRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ArgumentNullException.ThrowIfNull(request);
        var response = _client.Send<JsonElement>(
            HttpMethod.Post,
            $"/connections/{Uri.EscapeDataString(connectionId)}/code",
            "createConnectionCode",
            request);
        return ProjectProviderResponse("createConnectionCode", response);
    }

    public ZernioConnectionSettings GetConnectionSettings()
    {
        return Map(_client.Send<ZernioConnectionSettingsDto>(
            HttpMethod.Get,
            "/connections/settings",
            "getConnectionSettings"));
    }

    public ZernioConnectionSettings ApplyConfiguredBranding()
    {
        var branding = _contract.Branding;
        var theme = Compact(new Dictionary<string, object?>
        {
            ["heading"] = branding.Heading,
            ["trustLine"] = branding.TrustLine,
            ["consentLine"] = branding.ConsentLine,
            ["statusLine"] = branding.StatusLine,
            ["buttonLabel"] = branding.ButtonLabel,
            ["successHeading"] = branding.SuccessHeading,
            ["successBody"] = branding.SuccessBody,
            ["errorHeading"] = branding.ErrorHeading,
            ["errorBody"] = branding.ErrorBody,
            ["primaryColor"] = branding.PrimaryColor,
            ["accentColor"] = branding.AccentColor,
            ["pageColor"] = branding.PageColor,
            ["cardColor"] = branding.CardColor,
            ["textColor"] = branding.TextColor,
            ["termsUrl"] = branding.TermsUrl,
            ["privacyUrl"] = branding.PrivacyUrl
        });

        var welcomeScreen = Compact(new Dictionary<string, object?>
        {
            ["showByDefault"] = branding.ShowByDefault,
            ["brandName"] = branding.BrandName,
            ["logoUrl"] = branding.LogoUrl,
            ["theme"] = theme
        });

        var dto = _client.Send<ZernioConnectionSettingsDto>(
            HttpMethod.Patch,
            "/connections/settings",
            "updateConnectionSettings",
            new { welcomeScreen });
        return Map(dto);
    }

    public ZernioPage<ZernioOAuthApp> ListOAuthApps(string? cursor = null)
    {
        var dto = _client.Send<ZernioListDto<ZernioOAuthAppDto>>(
            HttpMethod.Get,
            WithCursor("/connections/oauth-apps", cursor),
            "listOAuthApps");
        return new ZernioPage<ZernioOAuthApp>(
            dto.Data
                .Where(static item => string.Equals(item.Platform, "instagram", StringComparison.OrdinalIgnoreCase))
                .Select(Map)
                .ToArray(),
            dto.Pagination.NextCursor,
            dto.Pagination.HasMore);
    }

    public ZernioOAuthApp CreateOAuthApp(ZernioOAuthAppWrite request)
    {
        EnsureInstagram(request.Platform, "OAuth app");
        return MapInstagramOAuthApp(_client.Send<ZernioOAuthAppDto>(
            HttpMethod.Post,
            "/connections/oauth-apps",
            "createOAuthApp",
            request));
    }

    public ZernioOAuthApp GetOAuthApp(string appId) =>
        MapInstagramOAuthApp(_client.Send<ZernioOAuthAppDto>(
            HttpMethod.Get,
            $"/connections/oauth-apps/{Uri.EscapeDataString(appId)}",
            "getOAuthApp"));

    public ZernioOAuthApp UpdateOAuthApp(string appId, ZernioOAuthAppUpdate request) =>
        MapInstagramOAuthApp(_client.Send<ZernioOAuthAppDto>(
            HttpMethod.Patch,
            $"/connections/oauth-apps/{Uri.EscapeDataString(appId)}",
            "updateOAuthApp",
            request));

    public ZernioOAuthApp CheckOAuthApp(string appId) =>
        MapInstagramOAuthApp(_client.Send<ZernioOAuthAppDto>(
            HttpMethod.Post,
            $"/connections/oauth-apps/{Uri.EscapeDataString(appId)}/checks",
            "createOAuthAppCheck"));

    public void DeleteOAuthApp(string appId) =>
        _client.SendNoContent(
            HttpMethod.Delete,
            $"/connections/oauth-apps/{Uri.EscapeDataString(appId)}",
            "deleteOAuthApp");

    public ZernioPage<ZernioConnectionInvite> ListConnectionInvites(string? cursor = null)
    {
        var dto = _client.Send<ZernioListDto<ZernioConnectionInviteDto>>(
            HttpMethod.Get,
            WithCursor("/connections/invites", cursor),
            "listConnectionInvites");
        return new ZernioPage<ZernioConnectionInvite>(
            dto.Data
                .Where(static item => string.Equals(item.Platform, "instagram", StringComparison.OrdinalIgnoreCase))
                .Select(Map)
                .ToArray(),
            dto.Pagination.NextCursor,
            dto.Pagination.HasMore);
    }

    public ZernioConnectionInvite CreateConnectionInvite(ZernioConnectionInviteWrite request)
    {
        if (request.LoginMethod is not ("instagram_login" or "facebook_login"))
        {
            throw new ArgumentException("Instagram invite login method is invalid.", nameof(request));
        }

        if (request.ExpiresInDays is < 1 or > 30)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Invite expiry must be between 1 and 30 days.");
        }

        var body = new
        {
            profileId = request.ProfileId,
            platform = "instagram",
            accountId = request.AccountId,
            loginMethod = request.LoginMethod,
            expiresInDays = request.ExpiresInDays
        };
        return MapInstagramInvite(_client.Send<ZernioConnectionInviteDto>(
            HttpMethod.Post,
            "/connections/invites",
            "createConnectionInvite",
            body));
    }

    public ZernioConnectionInvite GetConnectionInvite(string inviteId) =>
        MapInstagramInvite(_client.Send<ZernioConnectionInviteDto>(
            HttpMethod.Get,
            $"/connections/invites/{Uri.EscapeDataString(inviteId)}",
            "getConnectionInvite"));

    public void DeleteConnectionInvite(string inviteId) =>
        _client.SendNoContent(
            HttpMethod.Delete,
            $"/connections/invites/{Uri.EscapeDataString(inviteId)}",
            "deleteConnectionInvite");

    public ZernioPage<ZernioConnectionDomain> ListConnectionDomains(string? cursor = null)
    {
        var dto = _client.Send<ZernioListDto<ZernioConnectionDomainDto>>(
            HttpMethod.Get,
            WithCursor("/connections/domains", cursor),
            "listConnectionDomains");
        return new ZernioPage<ZernioConnectionDomain>(
            dto.Data.Select(Map).ToArray(),
            dto.Pagination.NextCursor,
            dto.Pagination.HasMore);
    }

    public ZernioConnectionDomain CreateConnectionDomain(string hostname) =>
        Map(_client.Send<ZernioConnectionDomainDto>(
            HttpMethod.Post,
            "/connections/domains",
            "createConnectionDomain",
            new { hostname }));

    public ZernioConnectionDomain GetConnectionDomain(string domainId) =>
        Map(_client.Send<ZernioConnectionDomainDto>(
            HttpMethod.Get,
            $"/connections/domains/{Uri.EscapeDataString(domainId)}",
            "getConnectionDomain"));

    public ZernioConnectionDomain UpdateConnectionDomain(string domainId, bool connectEnabled) =>
        Map(_client.Send<ZernioConnectionDomainDto>(
            HttpMethod.Patch,
            $"/connections/domains/{Uri.EscapeDataString(domainId)}",
            "updateConnectionDomain",
            new { connectEnabled }));

    public ZernioConnectionDomain CheckConnectionDomain(string domainId) =>
        Map(_client.Send<ZernioConnectionDomainDto>(
            HttpMethod.Post,
            $"/connections/domains/{Uri.EscapeDataString(domainId)}/checks",
            "createConnectionDomainCheck"));

    public void DeleteConnectionDomain(string domainId) =>
        _client.SendNoContent(
            HttpMethod.Delete,
            $"/connections/domains/{Uri.EscapeDataString(domainId)}",
            "deleteConnectionDomain");

    private void EnsureConfiguredConnectionExperience()
    {
        if (_connectionExperienceReady)
        {
            return;
        }

        lock (_connectionExperienceLock)
        {
            if (_connectionExperienceReady)
            {
                return;
            }

            _ = ApplyConfiguredBranding();
            EnsureConfiguredConnectDomain();
            _connectionExperienceReady = true;
        }
    }

    private void EnsureConfiguredConnectDomain()
    {
        var expectedHost = _contract.ConnectDomainHost;
        if (expectedHost is null)
        {
            throw new ZernioGatewayException(
                "provider_configuration",
                providerCode: "connect_domain_not_configured");
        }

        string? cursor = null;
        do
        {
            var page = ListConnectionDomains(cursor);
            var domain = page.Data.FirstOrDefault(
                item => string.Equals(
                    item.Hostname,
                    expectedHost,
                    StringComparison.OrdinalIgnoreCase));

            if (domain is not null)
            {
                if (!string.Equals(domain.Status, "active", StringComparison.OrdinalIgnoreCase) ||
                    !domain.OwnershipVerified ||
                    !domain.ConnectEnabled)
                {
                    throw new ZernioGatewayException(
                        "provider_configuration",
                        providerCode: "connect_domain_not_ready");
                }

                return;
            }

            cursor = page.HasMore ? page.NextCursor : null;
        }
        while (!string.IsNullOrWhiteSpace(cursor));

        throw new ZernioGatewayException(
            "provider_configuration",
            providerCode: "connect_domain_not_found");
    }

    private static Dictionary<string, object?> Compact(Dictionary<string, object?> values)
    {
        foreach (var key in values.Where(static pair => pair.Value is null).Select(static pair => pair.Key).ToArray())
        {
            values.Remove(key);
        }

        return values;
    }

    private static string WithCursor(string path, string? cursor) =>
        string.IsNullOrWhiteSpace(cursor)
            ? path
            : $"{path}?cursor={Uri.EscapeDataString(cursor)}";

    private static string WithPage(
        string path,
        SocialPageRequest page,
        params (string Key, string? Value)[] filters)
    {
        var query = new List<string>
        {
            $"limit={page.Size.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
        };
        if (!string.IsNullOrWhiteSpace(page.Cursor))
        {
            query.Add($"cursor={Uri.EscapeDataString(page.Cursor)}");
        }

        foreach (var (key, value) in filters)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                query.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value)}");
            }
        }

        return $"{path}?{string.Join("&", query)}";
    }

    private static InstagramProviderResult ProjectProviderResponse(string operationId, JsonElement response) =>
        new(
            operationId,
            InstagramProviderResponseRegistry.DeserializeResponse(operationId, response),
            ResourceId(response));

    private static string? ResourceId(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object &&
            value.TryGetProperty("data", out var data) &&
            data.ValueKind == JsonValueKind.Object)
        {
            value = data;
        }

        foreach (var key in new[] { "id", "jobId", "uploadId", "windowId", "connectionId", "profileId", "accountId" })
        {
            if (value.ValueKind == JsonValueKind.Object &&
                value.TryGetProperty(key, out var property) &&
                property.ValueKind == JsonValueKind.String)
            {
                return property.GetString();
            }
        }

        return null;
    }

    private static ZernioConnectionState Map(ZernioConnectionDto dto) =>
        new(dto.Id, dto.Platform, dto.ProfileId, dto.Status, dto.AuthUrl, dto.AccountIds);

    private static ZernioConnectionSettings Map(ZernioConnectionSettingsDto dto) =>
        new(dto.WelcomeScreen.ShowByDefault, dto.WelcomeScreen.BrandName, dto.WelcomeScreen.LogoUrl);

    private static ZernioOAuthApp Map(ZernioOAuthAppDto dto) =>
        new(dto.Id, dto.Platform, dto.Label, dto.ClientId, dto.Status, dto.RedirectUri, dto.CallbackOnConnectDomain);

    private static ZernioOAuthApp MapInstagramOAuthApp(ZernioOAuthAppDto dto)
    {
        EnsureInstagram(dto.Platform, "OAuth app");
        return Map(dto);
    }

    private static ZernioConnectionInvite Map(ZernioConnectionInviteDto dto) =>
        new(dto.Id, dto.Platform, dto.ProfileId, dto.AccountId, dto.LoginMethod, dto.Status, dto.InviteUrl, dto.ExpiresAt);

    private static ZernioConnectionInvite MapInstagramInvite(ZernioConnectionInviteDto dto)
    {
        EnsureInstagram(dto.Platform, "connection invite");
        return Map(dto);
    }

    private static ZernioConnectionDomain Map(ZernioConnectionDomainDto dto) =>
        new(
            dto.Id,
            dto.Hostname,
            dto.Status,
            dto.ConnectEnabled,
            dto.OwnershipVerified,
            dto.Records.Select(static record =>
                new ZernioDnsRecord(record.Type, record.Name, record.Host, record.Value)).ToArray());

    private static void EnsureInstagram(string platform, string resource)
    {
        if (!string.Equals(platform, "instagram", StringComparison.OrdinalIgnoreCase))
        {
            throw new ZernioGatewayException(
                "provider_contract",
                providerCode: $"unexpected_{resource.Replace(' ', '_')}_platform");
        }
    }

    private sealed class ZernioProfileDto
    {
        public string Id { get; set; } = string.Empty;
    }
}
