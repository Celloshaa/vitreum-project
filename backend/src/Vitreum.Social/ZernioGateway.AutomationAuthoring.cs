using System.Text.Json;

namespace Vitreum.Social;

// Full provider schemas are confined to explicit workspace-operator authoring, never tenant application contracts or canonical storage.
internal partial interface IZernioGateway
{
    InstagramProviderResult CreateAutomationDefinition(InstagramProviderCreateAutomationRequest request, string commandIdentity);
    InstagramProviderResult UpdateAutomationDefinition(string automationId, InstagramProviderUpdateAutomationRequest request, string? expectedVersion = null);
    InstagramProviderResult StartAutomationRun(string automationId, InstagramProviderStartAutomationRunRequest request, string commandIdentity);
}

internal sealed partial class ZernioRestV2Gateway
{
    // Zernio: createAutomation — POST /automations. Creates event, scheduled, sequence, comment or workflow automation.
    // Use: explicit workspace-operator authoring with full provider graph/steps/limits; stable key required. Inbox/messages permission
    // and supported connected account/trigger are provider prerequisites; this boundary rejects Ads rules, not a second tenant execution path.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createAutomation; GET /automations/catalog is the current validation authority.
    public InstagramProviderResult CreateAutomationDefinition(InstagramProviderCreateAutomationRequest request, string commandIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        var body = JsonSerializer.SerializeToElement(request, ZernioV2Client.JsonOptions);
        if (!body.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(name.GetString()) ||
            !body.TryGetProperty("trigger", out var trigger) || trigger.ValueKind != JsonValueKind.Object ||
            trigger.TryGetProperty("adAccountId", out _) || trigger.TryGetProperty("type", out var type) && type.GetString() == "schedule" && !body.TryGetProperty("subjects", out _))
            throw new ArgumentException("A supported non-Ads automation definition is required.");
        var result = ProjectProviderResponse("createAutomation", _client.Send<JsonElement>(HttpMethod.Post, "/automations", "createAutomation", request, commandIdentity));
        RequireNonAdsAutomation(result.RequirePayload<InstagramProviderAutomation>());
        return result;
    }

    // Zernio: updateAutomation — PATCH /automations/{automationId}. Replaces supplied top-level fields, keeping the rest.
    // Use: workspace-operator graph/steps/limits updates; read current version and send If-Match to reject stale edits. Full account/profile
    // authority required; provider validates the whole definition and kind cannot change. Activate/pause remain their dedicated commands.
    // Ref: https://zernio.com/openapi-v2.json — operationId=updateAutomation
    public InstagramProviderResult UpdateAutomationDefinition(string automationId, InstagramProviderUpdateAutomationRequest request, string? expectedVersion = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!JsonSerializer.SerializeToElement(request, ZernioV2Client.JsonOptions).EnumerateObject().Any())
            throw new ArgumentException("At least one changed field is required.");
        var id = OperatorResourceId(automationId);
        var current = ProjectProviderResponse("getAutomation", _client.Send<JsonElement>(HttpMethod.Get, $"/automations/{id}", "getAutomation"))
            .RequirePayload<InstagramProviderAutomation>();
        if (current.Id != automationId) throw new ZernioGatewayException("provider_contract", providerCode: "automation_scope_mismatch");
        RequireNonAdsAutomation(current);
        var result = ProjectProviderResponse("updateAutomation", _client.Send<JsonElement>(HttpMethod.Patch, $"/automations/{id}", "updateAutomation", request, expectedVersion: expectedVersion));
        if (result.RequirePayload<InstagramProviderAutomation>().Id != automationId)
            throw new ZernioGatewayException("provider_contract", providerCode: "automation_scope_mismatch");
        return result;
    }

    // Zernio: startAutomationRun — POST /automations/{automationId}/run. Starts an active api_call workflow for one conversation/contact.
    // Use: explicit authorized operator invocation, preserving variables and warnings with a stable retry key. Provider verifies the target
    // belongs to the workflow account and trigger/status; phone-number targets require WhatsApp and are outside this Instagram boundary.
    // Ref: https://zernio.com/openapi-v2.json — operationId=startAutomationRun
    public InstagramProviderResult StartAutomationRun(string automationId, InstagramProviderStartAutomationRunRequest request, string commandIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        if (request.To is not null || string.IsNullOrWhiteSpace(request.ConversationId) == string.IsNullOrWhiteSpace(request.ContactId))
            throw new ArgumentException("Exactly one conversation or contact target is required.");
        var result = ProjectProviderResponse("startAutomationRun", _client.Send<JsonElement>(HttpMethod.Post,
            $"/automations/{OperatorResourceId(automationId)}/run", "startAutomationRun", request, commandIdentity));
        var receipt = result.RequirePayload<InstagramProviderStartAutomationRunResponse>();
        if (receipt.AutomationId != automationId || string.IsNullOrWhiteSpace(receipt.RunId))
            throw new ZernioGatewayException("provider_contract", providerCode: "automation_run_unconfirmed");
        return result;
    }

    private static void RequireNonAdsAutomation(InstagramProviderAutomation automation)
    {
        if (automation.Kind.Value is not ("event" or "scheduled" or "sequence" or "comment" or "workflow"))
            throw new ArgumentException("Separate Ads automations are outside this Instagram boundary.");
    }
}
