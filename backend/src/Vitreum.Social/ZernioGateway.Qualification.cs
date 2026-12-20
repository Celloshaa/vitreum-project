using System.Text.Json;

namespace Vitreum.Social;

// Full provider schemas stay inside this existing internal operator gateway, never in tenant application contracts.
internal partial interface IZernioGateway
{
    InstagramProviderResult CreateAccountLeadForm(string accountId, InstagramProviderLeadFormRequestOption1 request, string commandIdentity, bool stage = false);
    InstagramProviderResult CreateLeadFormTestLead(string formId, InstagramProviderCreateLeadFormTestLeadRequest request, string commandIdentity);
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
}
