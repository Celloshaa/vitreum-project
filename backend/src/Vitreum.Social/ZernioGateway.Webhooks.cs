namespace Vitreum.Social;

// Internal provider administration surface: never registered as a tenant HTTP controller.
internal partial interface IZernioGateway
{
    InstagramProviderResult ListWebhooks(SocialPageRequest page);
    InstagramProviderResult CreateWebhook(InstagramProviderCreateWebhookRequest request, string commandIdentity);
    InstagramProviderResult GetWebhook(string webhookId);
    InstagramProviderResult UpdateWebhook(string webhookId, InstagramProviderUpdateWebhookRequest request);
    InstagramProviderResult DeleteWebhook(string webhookId);
    InstagramProviderResult GetWebhookCredentials(string webhookId);
}

internal sealed partial class ZernioRestV2Gateway
{
    // Zernio: listWebhooks — GET /webhooks.
    // Use: Lists team webhook subscriptions for ingress configuration and recovery; team-scoped credential required.
    // Ref: https://zernio.com/openapi-v2.json — operationId=listWebhooks
    public InstagramProviderResult ListWebhooks(SocialPageRequest page)
    {
        page.Validate();
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Get, WithPage("/webhooks", page), "listWebhooks");
        return ProjectProviderResponse("listWebhooks", response);
    }

    // Zernio: createWebhook — POST /webhooks.
    // Use: Creates signed, account/profile-filtered ingress subscriptions; requires team access and a stable command identity.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createWebhook
    public InstagramProviderResult CreateWebhook(InstagramProviderCreateWebhookRequest request, string commandIdentity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        ArgumentNullException.ThrowIfNull(request);
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Post, "/webhooks", "createWebhook", request, commandIdentity);
        return ProjectProviderResponse("createWebhook", response);
    }

    // Zernio: getWebhook — GET /webhooks/{webhookId}.
    // Use: Inspects subscription configuration for operator diagnostics; team-scoped credential required.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getWebhook
    public InstagramProviderResult GetWebhook(string webhookId)
    {
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Get, $"/webhooks/{OperatorResourceId(webhookId)}", "getWebhook");
        return ProjectProviderResponse("getWebhook", response);
    }

    // Zernio: updateWebhook — PATCH /webhooks/{webhookId}.
    // Use: Updates ingress event/resource filters, activation and signing configuration; team operator only.
    // Ref: https://zernio.com/openapi-v2.json — operationId=updateWebhook
    public InstagramProviderResult UpdateWebhook(string webhookId, InstagramProviderUpdateWebhookRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Patch, $"/webhooks/{OperatorResourceId(webhookId)}", "updateWebhook", request);
        return ProjectProviderResponse("updateWebhook", response);
    }

    // Zernio: deleteWebhook — DELETE /webhooks/{webhookId}.
    // Use: Removes an obsolete ingress subscription, not provider history; team operator only.
    // Ref: https://zernio.com/openapi-v2.json — operationId=deleteWebhook
    public InstagramProviderResult DeleteWebhook(string webhookId)
    {
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Delete, $"/webhooks/{OperatorResourceId(webhookId)}", "deleteWebhook");
        return ProjectProviderResponse("deleteWebhook", response);
    }

    // Zernio: getWebhookCredentials — GET /webhooks/{webhookId}/credentials.
    // Use: Recovers signing credentials for configured ingress; secret-bearing response stays in the operator boundary.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getWebhookCredentials
    public InstagramProviderResult GetWebhookCredentials(string webhookId)
    {
        var response = _client.Send<System.Text.Json.JsonElement>(HttpMethod.Get, $"/webhooks/{OperatorResourceId(webhookId)}/credentials", "getWebhookCredentials");
        return ProjectProviderResponse("getWebhookCredentials", response);
    }

    private static string OperatorResourceId(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 255) throw new ArgumentException("Invalid provider resource identifier.");
        return Uri.EscapeDataString(id);
    }
}
