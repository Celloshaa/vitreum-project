using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Vitreum.Social;

internal sealed partial class ZernioRestV2Gateway
{
    private static readonly JsonSerializerOptions ConnectionJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    // Zernio: createConnection — POST /connections. Starts managed Instagram OAuth for the
    // tenant-owned profile; Facebook Login supports account selection. Custom apps are a
    // separate setup. Expected identity is checked again by Vitreum before binding.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createConnection
    public InstagramConnectionSession StartInstagramConnection(string profileId, string redirectUrl,
        string? reconnectAccountId, string? expectedPlatformUserId, InstagramConnectionOptions options)
    {
        ValidateConnectionOptions(options);
        EnsureConfiguredConnectionExperience();
        var login = options.Login switch
        {
            InstagramConnectionLogin.Instagram => "instagram_login",
            InstagramConnectionLogin.Facebook => "facebook_login",
            null => _contract.InstagramLoginMethod,
            _ => throw new ZernioGatewayException("connection_options_invalid")
        };
        if (options.ForceReauth == true && login != "instagram_login")
            throw new ZernioGatewayException("connection_options_invalid");
        var body = Compact(new Dictionary<string, object?>
        {
            ["platform"] = "instagram", ["profileId"] = profileId, ["redirectUrl"] = redirectUrl,
            ["reconnectAccountId"] = reconnectAccountId, ["expectedPlatformUserId"] = expectedPlatformUserId,
            ["loginMethod"] = login, ["hostedSelection"] = options.HostedSelection,
            ["forceReauth"] = options.ForceReauth, ["expectedUsername"] = options.ExpectedUsername,
            ["scopes"] = options.Scopes ?? InstagramScopes, ["welcome"] = options.Welcome,
            ["brandName"] = options.BrandName, ["primaryColor"] = options.PrimaryColor,
            ["logoUrl"] = options.LogoUrl,
            ["welcomeTheme"] = options.WelcomeTheme is null ? null : Compact(JsonSerializer.Deserialize<Dictionary<string, object?>>(
                JsonSerializer.Serialize(options.WelcomeTheme, ConnectionJsonOptions))!)
        });
        var result = ProjectConnection(_client.Send<InstagramProviderConnection>(HttpMethod.Post,
            "/connections", "createConnection", body), profileId);
        if (!Uri.TryCreate(result.AuthUrl, UriKind.Absolute, out var url) || url.Scheme != "https")
            throw new ZernioGatewayException("provider_contract", providerCode: "invalid_auth_url");
        if (_contract.ConnectDomainHost is not null && !string.Equals(url.Host, _contract.ConnectDomainHost, StringComparison.OrdinalIgnoreCase))
            throw new ZernioGatewayException("provider_contract", providerCode: "connect_domain_auth_url_mismatch");
        return result;
    }

    // Zernio: getConnection — GET /connections/{connectionId}. Reads OAuth progress and
    // selection options; profile/platform ownership is verified before exposing the result.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getConnection
    public InstagramConnectionSession ReadInstagramConnection(string profileId, string connectionId) =>
        ProjectConnection(_client.Send<InstagramProviderConnection>(HttpMethod.Get,
            ConnectionPath(connectionId), "getConnection"), profileId, connectionId);

    // Zernio: completeConnection — POST /connections/{connectionId}/complete. Selects up to
    // 25 provider-returned accounts during awaiting_selection; never selects arbitrary team IDs.
    // Ref: https://zernio.com/openapi-v2.json — operationId=completeConnection
    public InstagramConnectionSession SelectInstagramConnection(string profileId, string connectionId, IReadOnlyList<string> optionIds)
    {
        if (optionIds is null || optionIds.Count is < 1 or > 25 || optionIds.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 2048) ||
            optionIds.Distinct(StringComparer.Ordinal).Count() != optionIds.Count)
            throw new ZernioGatewayException("connection_selection_invalid");
        var current = ReadInstagramConnection(profileId, connectionId);
        if (current.Status == "connected") return current; // completed retry: never repeat a provider write
        if (current.Status != "awaiting_selection" || current.Options is null ||
            optionIds.Any(id => !current.Options.Any(x => x.Id == id)))
            throw new ZernioGatewayException("connection_selection_invalid");
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(optionIds.Order(StringComparer.Ordinal)))));
        return ProjectConnection(_client.Send<InstagramProviderConnection>(HttpMethod.Post,
            ConnectionPath(connectionId) + "/complete", "completeConnection", new { optionIds },
            $"vitreum-connection:{connectionId}:{digest}"), profileId, connectionId);
    }

    // Zernio: createConnectionCode — POST /connections/{connectionId}/code. Exchanges an
    // intercepted OAuth code/state in the request body only. Provider does not enforce expected
    // identity here: Vitreum must independently verify it before binding. Never persist these values.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createConnectionCode
    public InstagramConnectionSession SubmitInstagramConnectionCode(string profileId, string connectionId, string code, string state)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 4096 || string.IsNullOrWhiteSpace(state) || state.Length > 4096)
            throw new ZernioGatewayException("connection_code_invalid");
        var current = ReadInstagramConnection(profileId, connectionId);
        if (current.Status == "connected") return current;
        if (current.Status != "awaiting_authorization") throw new ZernioGatewayException("connection_state_invalid");
        return ProjectConnection(_client.Send<InstagramProviderConnection>(HttpMethod.Post,
            ConnectionPath(connectionId) + "/code", "createConnectionCode", new { code, state },
            $"vitreum-connection-code:{connectionId}"), profileId, connectionId);
    }

    private static string ConnectionPath(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 2048) throw new ZernioGatewayException("connection_id_invalid");
        return "/connections/" + Uri.EscapeDataString(id);
    }

    private static InstagramConnectionSession ProjectConnection(InstagramProviderConnection item, string profileId, string? connectionId = null)
    {
        if (item.Platform != "instagram" || item.ProfileId != profileId || string.IsNullOrWhiteSpace(item.Id) ||
            (connectionId is not null && item.Id != connectionId))
            throw new ZernioGatewayException("connection_scope_mismatch");
        return new(item.Id, item.ProfileId, item.Status.Value, item.AuthUrl, item.AccountIds,
            item.Options?.Select(x => new InstagramConnectionChoice(x.Id, x.Name, x.Kind.Value, x.Detail, x.PictureUrl,
                x.Metadata.Username, x.Metadata.InstagramAccountId, x.Metadata.AccountId, x.Metadata.Followers,
                x.Metadata.Category, x.Metadata.Tasks)).ToArray(), item.Error?.Code, item.Error?.Message, item.CreatedAt, item.ExpiresAt);
    }

    private static void ValidateConnectionOptions(InstagramConnectionOptions options)
    {
        static bool Text(string? value, int maximum) => value is null || (!string.IsNullOrWhiteSpace(value) && value.Length <= maximum);
        static bool Color(string? value) => value is null || Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        static bool Allowed(string? value, params string[] choices) => value is null || choices.Contains(value, StringComparer.Ordinal);
        var theme = options.WelcomeTheme;
        if (!Text(options.ExpectedUsername, 100) || !Text(options.BrandName, 60) || !Color(options.PrimaryColor) ||
            !Text(options.LogoUrl, 2048) || (options.Scopes is not null && (options.Scopes.Count == 0 ||
            options.Scopes.Distinct(StringComparer.Ordinal).Count() != options.Scopes.Count || options.Scopes.Any(x => !InstagramScopes.Contains(x)))) ||
            ((theme is not null || options.BrandName is not null || options.PrimaryColor is not null || options.LogoUrl is not null) && options.Welcome != true) ||
            (options.LogoUrl is not null && !Https(options.LogoUrl)) ||
            (theme is not null && (!Text(theme.Heading, 120) || !Text(theme.TrustLine, 200) || !Text(theme.ConsentLine, 200) ||
                !Text(theme.StatusLine, 200) || !Text(theme.ButtonLabel, 30) || !Color(theme.PrimaryColor) || !Color(theme.AccentColor) ||
                !Color(theme.PageColor) || !Color(theme.CardColor) || !Color(theme.TextColor) || theme.CornerRadius is < 0 or > 24 ||
                !Text(theme.TermsUrl, 2048) || !Text(theme.PrivacyUrl, 2048) || !Allowed(theme.Font, "sans", "serif", "mono") ||
                !Allowed(theme.BannerStyle, "waves", "solid", "plain", "halftone") ||
                !Allowed(theme.TrustLineIcon, "shield", "lock", "link", "check", "user", "sparkles", "none") ||
                !Allowed(theme.ConsentLineIcon, "shield", "lock", "link", "check", "user", "sparkles", "none") ||
                (theme.Hide is not null && (theme.Hide.Count > 6 || theme.Hide.Any(x => !Allowed(x, "heading", "trustLine", "consentLine", "statusLine", "successBody", "errorBody")))) ||
                (theme.TermsUrl is not null && !Https(theme.TermsUrl)) || (theme.PrivacyUrl is not null && !Https(theme.PrivacyUrl)))))
            throw new ZernioGatewayException("connection_options_invalid");
    }
    private static bool Https(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo);
}
