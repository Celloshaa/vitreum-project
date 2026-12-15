using System.Text.Json;

namespace Vitreum.Social;

internal partial interface IZernioGateway
{
    InstagramProviderResult CreatePostJob(InstagramProviderCreatePostJobRequestUnion request, string commandIdentity);
    InstagramProviderPostBulkValidationJob ValidatePostCsv(string csv, string commandIdentity);
}

internal sealed partial class ZernioRestV2Gateway
{
    // Zernio: createPostJob — POST /post-jobs. Imports CSV posts, bulk-deletes provider posts or reshuffles a publishing queue.
    // Use: explicit workspace-operator publishing/recovery with a stable retry key and typed job receipt. Workspace/profile access applies;
    // CSV supports at most 5,000 rows, deletion 100 explicit ids or bounded filters. Published copies are only hidden in Zernio.
    // Ref: https://zernio.com/openapi-v2.json — operationId=createPostJob
    public InstagramProviderResult CreatePostJob(InstagramProviderCreatePostJobRequestUnion request, string commandIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        switch (request)
        {
            case { Option1: { } import } when import.Type == "import":
                ValidatePostCsvSize(import.Csv);
                break;
            case { Option2: { } delete } when delete.Type == "delete":
                if (delete.PostIds is { Count: >= 1 and <= 100 } ids && delete.Filters is null && ids.All(id => !string.IsNullOrWhiteSpace(id))) break;
                if (delete.PostIds is null && delete.Filters is { } filters && JsonSerializer.SerializeToElement(filters, ZernioV2Client.JsonOptions).EnumerateObject().Any()) break;
                throw new ArgumentException("Supply explicit post ids or non-empty deletion filters.");
            case { Option3: { } queue } when queue.Type == "queue_reshuffle" && !string.IsNullOrWhiteSpace(queue.ProfileId) && !string.IsNullOrWhiteSpace(queue.QueueId):
                break;
            default:
                throw new ArgumentException("A typed import, deletion or queue reshuffle is required.");
        }
        return ProjectProviderResponse("createPostJob", _client.Send<JsonElement>(HttpMethod.Post, "/post-jobs", "createPostJob", request, commandIdentity));
    }

    // Zernio: validatePostJob — POST /post-jobs/validations. Checks the import CSV asynchronously without creating posts.
    // Use: operator preflight before an explicit bulk import; same profile/account permissions and 5,000-row/25-million-character limit.
    // Stable key required. Follow the returned typed job through getJob; row errors and unknown-column warnings are preserved.
    // Ref: https://zernio.com/openapi-v2.json — operationId=validatePostJob
    public InstagramProviderPostBulkValidationJob ValidatePostCsv(string csv, string commandIdentity)
    {
        ValidatePostCsvSize(csv);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandIdentity);
        var job = _client.Send<InstagramProviderPostBulkValidationJob>(HttpMethod.Post, "/post-jobs/validations", "validatePostJob", new { csv }, commandIdentity);
        if (job.Type != "post_bulk_validation" || string.IsNullOrWhiteSpace(job.Id))
            throw new ZernioGatewayException("provider_contract", providerCode: "post_validation_unconfirmed");
        return job;
    }

    private static void ValidatePostCsvSize(string csv)
    {
        if (string.IsNullOrWhiteSpace(csv) || csv.Length > 25_000_000)
            throw new ArgumentException("CSV must contain 1–25,000,000 characters; provider validates CSV syntax and row count.");
    }
}
