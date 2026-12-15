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
    InstagramProviderResult CreateWebhookTest(string webhookId, InstagramProviderCreateWebhookTestRequest request);
    InstagramProviderResult CreateWebhookRedelivery(string webhookId, string deliveryId, string commandIdentity);
    InstagramProviderResult ListTeamWebhookDeliveries(SocialPageRequest page, ZernioWebhookDeliveryFilter? filter = null);
    InstagramProviderResult ListWebhookDeliveries(string webhookId, SocialPageRequest page, ZernioWebhookDeliveryFilter? filter = null);
    InstagramProviderResult GetAutomationSettings();
    InstagramProviderResult UpdateAutomationSettings(bool commentLinkTrackingEnabled);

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

    // Zernio: createWebhookTest — POST /webhooks/{webhookId}/tests. Sends one signed test, without retries.
    // Use: operator ingress diagnostics. v2 always sends webhook.test; delivered=false is a failed delivery even with HTTP 200.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createWebhookTest
    public InstagramProviderResult CreateWebhookTest(string webhookId, InstagramProviderCreateWebhookTestRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ProjectProviderResponse("createWebhookTest", _client.Send<System.Text.Json.JsonElement>(HttpMethod.Post,
            $"/webhooks/{OperatorResourceId(webhookId)}/tests", "createWebhookTest", request));
    }

    // Zernio: createWebhookRedelivery — POST /webhooks/{webhookId}/deliveries/{deliveryId}/redeliveries.
    // Use: replay a retained failed delivery after repair; identity includes both webhook and delivery, plus a stable retry key.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createWebhookRedelivery
    public InstagramProviderResult CreateWebhookRedelivery(string webhookId, string deliveryId, string commandIdentity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        return ProjectProviderResponse("createWebhookRedelivery", _client.Send<System.Text.Json.JsonElement>(HttpMethod.Post,
            $"/webhooks/{OperatorResourceId(webhookId)}/deliveries/{OperatorResourceId(deliveryId)}/redeliveries",
            "createWebhookRedelivery", idempotencyKey: commandIdentity));
    }

    // Zernio: listTeamWebhookDeliveries — GET /webhook-deliveries. Reads team-wide attempts, filters and optional payloads.
    // Use: authorized owner/admin ingress recovery; 30-day maximum window, restricted keys omit inaccessible groups.
    // Ref: https://zernio.com/openapi-v2.json — operationId=listTeamWebhookDeliveries
    public InstagramProviderResult ListTeamWebhookDeliveries(SocialPageRequest page, ZernioWebhookDeliveryFilter? filter = null) =>
        ReadWebhookDeliveries("/webhook-deliveries", "listTeamWebhookDeliveries", page, filter, 30);

    // Zernio: listWebhookDeliveries — GET /webhooks/{webhookId}/deliveries. Reads one subscription's attempts.
    // Use: authorized owner/admin repair evidence; 7-day maximum query window, retain the same filters with the cursor.
    // Ref: https://zernio.com/openapi-v2.json — operationId=listWebhookDeliveries
    public InstagramProviderResult ListWebhookDeliveries(string webhookId, SocialPageRequest page, ZernioWebhookDeliveryFilter? filter = null)
    {
        if (filter?.WebhookId is not null) throw new ArgumentException("Webhook filter belongs to the team-wide read.");
        return ReadWebhookDeliveries($"/webhooks/{OperatorResourceId(webhookId)}/deliveries", "listWebhookDeliveries", page, filter, 7);
    }

    // Zernio: getAutomationSettings — GET /automations/settings. Reads comment DM link-click tracking policy.
    // Use: workspace automation diagnostics; team/workspace credential determines the settings scope.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getAutomationSettings
    public InstagramProviderResult GetAutomationSettings() => ProjectProviderResponse("getAutomationSettings",
        _client.Send<System.Text.Json.JsonElement>(HttpMethod.Get, "/automations/settings", "getAutomationSettings"));

    // Zernio: updateAutomationSettings — PATCH /automations/settings. Toggles tracked redirects in comment automation DMs.
    // Use: explicit owner/admin automation policy changes; does not send a message or rewrite existing messages.
    // Ref: https://zernio.com/openapi-v2.json — operationId=updateAutomationSettings
    public InstagramProviderResult UpdateAutomationSettings(bool commentLinkTrackingEnabled) => ProjectProviderResponse("updateAutomationSettings",
        _client.Send<System.Text.Json.JsonElement>(HttpMethod.Patch, "/automations/settings", "updateAutomationSettings",
            new InstagramProviderUpdateAutomationSettingsRequest { CommentLinkTrackingEnabled = commentLinkTrackingEnabled }));

    private InstagramProviderResult ReadWebhookDeliveries(string path, string operation, SocialPageRequest page,
        ZernioWebhookDeliveryFilter? filter, int maximumDays)
    {
        page.Validate();
        filter ??= new();
        if (filter.Status is not (null or "success" or "failed") || filter.Event?.Length > 100 || filter.EventId?.Length > 200 ||
            filter.From is { } from && filter.To is { } to && (to <= from || to - from > TimeSpan.FromDays(maximumDays)))
            throw new ArgumentException("Invalid webhook delivery filter or retention window.");
        var url = WithPage(path, page, ("fromDate", filter.From?.ToString("O")), ("toDate", filter.To?.ToString("O")),
            ("status", filter.Status), ("event", filter.Event), ("eventId", filter.EventId),
            ("include", filter.IncludePayload ? "payload" : null), ("webhookId", filter.WebhookId));
        return ProjectProviderResponse(operation, _client.Send<System.Text.Json.JsonElement>(HttpMethod.Get, url, operation));
    }

    private static string OperatorResourceId(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 255) throw new ArgumentException("Invalid provider resource identifier.");
        return Uri.EscapeDataString(id);
    }
}

internal sealed record ZernioWebhookDeliveryFilter(DateTimeOffset? From = null, DateTimeOffset? To = null,
    string? Status = null, string? Event = null, string? EventId = null, bool IncludePayload = false, string? WebhookId = null);
