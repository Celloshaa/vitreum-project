using System.Text.Json;

namespace Vitreum.Social;

// Host-only provider administration, like automation authoring. Provider bookkeeping remains transient transport data:
// no arbitrary metadata enters Admin/application commands, ETOs, chat memory or a second canonical store.
internal partial interface IZernioGateway
{
    InstagramProviderResult CreateInstagramPostDefinition(string profileId, string accountId, InstagramProviderCreatePostRequest request, string commandIdentity);
    InstagramProviderResult UpdateInstagramPostDefinition(string profileId, string accountId, string postId, InstagramProviderUpdatePostRequest request, string commandIdentity);
    InstagramProviderResult ValidateInstagramPostDefinition(string profileId, string accountId, InstagramProviderValidatePostRequest request);
}

internal sealed partial class ZernioRestV2Gateway
{
    // Zernio: createPost — POST /posts. Creates a draft, scheduled or immediate Instagram post with provider bookkeeping.
    // Use: explicitly authorized workspace operations, including native metadata; customer/AI publishing stays on IInstagramOperatingPlane.
    // Requires an owned posting-enabled Instagram destination and stable key; provider enforces media/account limits.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createPost
    public InstagramProviderResult CreateInstagramPostDefinition(string profileId, string accountId, InstagramProviderCreatePostRequest request, string commandIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        if (request.ProfileId != profileId || request.Platforms is not [{ Option2: { } destination }] ||
            destination.Platform != "instagram" || destination.AccountId != accountId)
            throw new ArgumentException("One explicit Instagram profile/account destination is required.");
        RequirePublishingScope(profileId, accountId);
        var result = ProjectProviderResponse("createPost", _client.Send<JsonElement>(HttpMethod.Post, "/posts", "createPost", request, commandIdentity));
        RequirePostScope(result.RequirePayload<InstagramProviderPost>(), profileId, accountId);
        return result;
    }

    // Zernio: updatePost — PATCH /posts/{postId}. Updates draft/scheduled content or published-post external correlation.
    // Use: workspace provider bookkeeping/metadata without introducing a canonical arbitrary-data bag. Ownership preflight is mandatory;
    // published content restrictions remain provider-enforced and all mutations carry the caller's stable retry identity.
    // Ref: https://zernio.com/openapi-v2.json — operationId=updatePost
    public InstagramProviderResult UpdateInstagramPostDefinition(string profileId, string accountId, string postId, InstagramProviderUpdatePostRequest request, string commandIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        RequirePublishingScope(profileId, accountId);
        var id = OperatorResourceId(postId);
        var current = ProjectProviderResponse("getPost", _client.Send<JsonElement>(HttpMethod.Get, $"/posts/{id}", "getPost"));
        RequirePostScope(current.RequirePayload<InstagramProviderPost>(), profileId, accountId, postId);
        if (request.Platforms is not null && (request.Platforms is not [{ Option2: { } destination }] ||
            destination.Platform != "instagram" || destination.AccountId != accountId))
            throw new ArgumentException("An update cannot change the authorized Instagram destination.");
        var result = ProjectProviderResponse("updatePost", _client.Send<JsonElement>(HttpMethod.Patch, $"/posts/{id}", "updatePost", request, commandIdentity));
        RequirePostScope(result.RequirePayload<InstagramProviderPost>(), profileId, accountId, postId);
        return result;
    }

    // Zernio: validatePost — POST /posts/validations. Checks the complete post definition without publishing.
    // Use: workspace preflight including native bookkeeping; requires the same explicit Instagram destination as publishing.
    // Ref: https://zernio.com/openapi-v2.json — operationId=validatePost
    public InstagramProviderResult ValidateInstagramPostDefinition(string profileId, string accountId, InstagramProviderValidatePostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ProfileId != profileId || request.Platforms is not [{ Option2: { } destination }] ||
            destination.Platform != "instagram" || destination.AccountId != accountId)
            throw new ArgumentException("One explicit Instagram profile/account destination is required.");
        RequirePublishingScope(profileId, accountId);
        var result = ProjectProviderResponse("validatePost", _client.Send<JsonElement>(HttpMethod.Post, "/posts/validations", "validatePost", request));
        if (result.RequirePayload<InstagramProviderPostValidation>().Destinations is not [{ Platform: "instagram" } confirmed] || confirmed.AccountId != accountId)
            throw new ZernioGatewayException("provider_contract", providerCode: "post_validation_scope_mismatch");
        return result;
    }

    private static void RequirePublishingScope(string profileId, string accountId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(accountId);
    }

    private static void RequirePostScope(InstagramProviderPost post, string profileId, string accountId, string? postId = null)
    {
        if (string.IsNullOrWhiteSpace(post.Id) || postId is not null && post.Id != postId || post.ProfileId != profileId ||
            post.Platforms is not [{ Option2: { Platform: "instagram" } destination }] || destination.AccountId != accountId)
            throw new ZernioGatewayException("provider_contract", providerCode: "post_scope_mismatch");
    }
}
