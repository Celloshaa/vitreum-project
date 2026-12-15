using System.Text.Json;

namespace Vitreum.Social;

// Full provider schemas stay inside this existing internal operator gateway, never in tenant application contracts.
internal partial interface IZernioGateway
{
    InstagramProviderResult CreateAccountLeadForm(string accountId, InstagramProviderLeadFormRequestOption1 request, string commandIdentity, bool stage = false);
    InstagramProviderResult CreateLeadFormTestLead(string formId, InstagramProviderCreateLeadFormTestLeadRequest request, string commandIdentity);
    InstagramProviderResult GetAutomationCatalog();
    InstagramProviderResult ListAutomationTemplates(SocialPageRequest page, bool providerTemplates = false);
    InstagramProviderResult GetAutomationTemplate(string templateId);
    InstagramProviderResult CreateAutomationDryRun(string automationId, InstagramProviderCreateAutomationDryRunRequest request);
    InstagramProviderResult GetAutomationDryRunSample(string automationId);
}

internal sealed partial class ZernioRestV2Gateway
{
    // Zernio: createAccountLeadForm — POST /accounts/{accountId}/lead-forms?stage={bool}. Creates a Meta Page lead form (or stages it).
    // Use: authorized Instagram business administration; Instagram must use Facebook Login with Page access/ads:write. No separate Ads connection required.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createAccountLeadForm
    public InstagramProviderResult CreateAccountLeadForm(string accountId, InstagramProviderLeadFormRequestOption1 request, string commandIdentity, bool stage = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        if (request.Platform != "meta" || string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200 ||
            !Uri.TryCreate(request.PrivacyPolicyUrl, UriKind.Absolute, out var privacy) ||
            privacy.Scheme is not ("http" or "https") || request.Questions is not { Count: > 0 } ||
            request.Questions.Any(question => string.IsNullOrWhiteSpace(question.Type)))
            throw new ArgumentException("A Meta lead form requires a name, privacy policy and typed questions.");
        var response = ProjectProviderResponse("createAccountLeadForm", _client.Send<JsonElement>(HttpMethod.Post,
            $"/accounts/{OperatorResourceId(accountId)}/lead-forms?stage={stage.ToString().ToLowerInvariant()}",
            "createAccountLeadForm", request, commandIdentity));
        var receipt = response.RequirePayload<InstagramProviderCreateAccountLeadFormResponseUnion>();
        if ((!stage && (receipt.Option1 is not { } form || form.Platform.Value != "meta" ||
                (request.PageId is not null && form.PageId != request.PageId))) || (stage && receipt.Option2 is null))
            throw new ZernioGatewayException("provider_contract", providerCode: "lead_form_unconfirmed");
        return response;
    }

    // Zernio: createLeadFormTestLead — POST /lead-forms/{formId}/test-leads. Creates a Meta sample lead for integration qualification.
    // Use: explicitly authorized QA only, on the connection that owns the form; one test lead per form until deleted; stable idempotency key required.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createLeadFormTestLead
    public InstagramProviderResult CreateLeadFormTestLead(string formId, InstagramProviderCreateLeadFormTestLeadRequest request, string commandIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.AccountId);
        if (request.FieldData is not null && (request.FieldData.Count == 0 || request.FieldData.Any(field =>
                string.IsNullOrWhiteSpace(field.Name) || field.Values is not { Count: > 0 })))
            throw new ArgumentException("Test answers require question keys and at least one value.");
        var response = ProjectProviderResponse("createLeadFormTestLead", _client.Send<JsonElement>(HttpMethod.Post,
            $"/lead-forms/{OperatorResourceId(formId)}/test-leads", "createLeadFormTestLead", request, commandIdentity));
        if (response.RequirePayload<InstagramProviderCreateLeadFormTestLeadResponse>().FormId != formId)
            throw new ZernioGatewayException("provider_contract", providerCode: "lead_form_test_unconfirmed");
        return response;
    }

    // Zernio: getAutomationCatalog — GET /automations/catalog. Reads provider validation schema and supported triggers/steps.
    // Use: operator authoring/validation diagnostics; always fetch the current representation instead of exposing an ETag cache to application code.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getAutomationCatalog
    public InstagramProviderResult GetAutomationCatalog() => ProjectProviderResponse("getAutomationCatalog",
        _client.Send<JsonElement>(HttpMethod.Get, "/automations/catalog", "getAutomationCatalog"));

    // Zernio: listAutomationTemplates — GET /automations/templates. Lists team templates, or provider templates with source=zernio.
    // Use: operator automation setup without copying provider definitions into canonical storage; team access, cursor/limit 1–100.
    // Ref: https://zernio.com/openapi-v2.json — operationId=listAutomationTemplates
    public InstagramProviderResult ListAutomationTemplates(SocialPageRequest page, bool providerTemplates = false)
    {
        page.Validate();
        return ProjectProviderResponse("listAutomationTemplates", _client.Send<JsonElement>(HttpMethod.Get,
            WithPage("/automations/templates", page, ("source", providerTemplates ? "zernio" : null)), "listAutomationTemplates"));
    }

    // Zernio: getAutomationTemplate — GET /automations/templates/{templateId}. Reads one team/provider automation template including inputs.
    // Use: internal authoring/diagnostics; execution still requires the bound Instagram account and supported kind, not an Ads connection.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getAutomationTemplate
    public InstagramProviderResult GetAutomationTemplate(string templateId) => ProjectProviderResponse("getAutomationTemplate",
        _client.Send<JsonElement>(HttpMethod.Get, $"/automations/templates/{OperatorResourceId(templateId)}", "getAutomationTemplate"));

    // Zernio: createAutomationDryRun — POST /automations/{automationId}/dry-runs. Evaluates a sample without claiming, sending or writing.
    // Use: authorized operator qualification of saved Instagram automations, preserving provider decision/reason/steps; provider access to the automation required.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createAutomationDryRun
    public InstagramProviderResult CreateAutomationDryRun(string automationId, InstagramProviderCreateAutomationDryRunRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ProjectProviderResponse("createAutomationDryRun", _client.Send<JsonElement>(HttpMethod.Post,
            $"/automations/{OperatorResourceId(automationId)}/dry-runs", "createAutomationDryRun", request));
    }

    // Zernio: getAutomationDryRunSample — GET /automations/{automationId}/dry-runs/sample. Reads the saved trigger's appropriate sample.
    // Use: internal diagnostics before a side-effect-free dry run; requires access to the saved automation, never a customer-supplied foreign id.
    // Ref: https://zernio.com/openapi-v2.json — operationId=getAutomationDryRunSample
    public InstagramProviderResult GetAutomationDryRunSample(string automationId) => ProjectProviderResponse("getAutomationDryRunSample",
        _client.Send<JsonElement>(HttpMethod.Get, $"/automations/{OperatorResourceId(automationId)}/dry-runs/sample", "getAutomationDryRunSample"));
}
