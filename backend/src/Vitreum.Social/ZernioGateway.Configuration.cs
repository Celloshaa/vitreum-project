using System.Text.Json;

namespace Vitreum.Social;

internal partial interface IZernioGateway
{
    InstagramProviderResult CreateProfile(InstagramProviderCreateProfileRequest request, string commandIdentity);
    InstagramProviderResult ReadConnectionSettings();
    InstagramProviderResult UpdateConnectionSettings(InstagramProviderUpdateConnectionSettingsRequest request);
    InstagramProviderResult ListOAuthApps(SocialPageRequest page);
    InstagramProviderResult ListConnectionDomains(SocialPageRequest page);
}

internal sealed record ZernioProfileFilter(string? Name = null, string? ExternalId = null, bool IncludeOverLimit = false,
    bool IncludeAccounts = false, bool IncludeQueues = false);

internal sealed partial class ZernioRestV2Gateway
{
    // Zernio: createProfile — POST /profiles. Creates a workspace isolation/retention profile with its external identity and settings.
    // Use: explicit operator provisioning beyond automatic tenant onboarding; full team authority and stable idempotency key required.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createProfile
    public InstagramProviderResult CreateProfile(InstagramProviderCreateProfileRequest request, string commandIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        return ProjectProviderResponse("createProfile", _client.Send<JsonElement>(HttpMethod.Post, "/profiles", "createProfile", request, commandIdentity));
    }

    // Zernio: getConnectionSettings — GET /connections/settings. Reads all official connection welcome/branding settings.
    // Use: operator inspection without losing theme details in the legacy onboarding summary; full workspace authority required.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getConnectionSettings
    public InstagramProviderResult ReadConnectionSettings() => ProjectProviderResponse("getConnectionSettings",
        _client.Send<JsonElement>(HttpMethod.Get, "/connections/settings", "getConnectionSettings"));

    // Zernio: updateConnectionSettings — PATCH /connections/settings. Changes the official connection welcome screen and theme.
    // Use: explicit operator configuration, including provider-supported accessibility/layout options; never a tenant-controlled global setting.
    // Ref: https://zernio.com/openapi-v2.json — operationId=updateConnectionSettings
    public InstagramProviderResult UpdateConnectionSettings(InstagramProviderUpdateConnectionSettingsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.WelcomeScreen);
        return ProjectProviderResponse("updateConnectionSettings", _client.Send<JsonElement>(HttpMethod.Patch,
            "/connections/settings", "updateConnectionSettings", request));
    }

    // Zernio: listOAuthApps — GET /connections/oauth-apps. Reads workspace-owned OAuth app configuration, cursor and limit.
    // Use: operator diagnostics with complete provider records; secrets remain in this internal boundary, never URLs/logs or customer responses.
    // Ref: https://zernio.com/openapi-v2.json — operationId=listOAuthApps
    public InstagramProviderResult ListOAuthApps(SocialPageRequest page)
    {
        page.Validate();
        return ProjectProviderResponse("listOAuthApps", _client.Send<JsonElement>(HttpMethod.Get, WithPage("/connections/oauth-apps", page), "listOAuthApps"));
    }

    // Zernio: listConnectionDomains — GET /connections/domains. Reads branded connection domains and DNS/verification state.
    // Use: authorized operator connection recovery with complete cursor/limit support; team/domain ownership still enforced by Zernio.
    // Ref: https://zernio.com/openapi-v2.json — operationId=listConnectionDomains
    public InstagramProviderResult ListConnectionDomains(SocialPageRequest page)
    {
        page.Validate();
        return ProjectProviderResponse("listConnectionDomains", _client.Send<JsonElement>(HttpMethod.Get, WithPage("/connections/domains", page), "listConnectionDomains"));
    }
}
